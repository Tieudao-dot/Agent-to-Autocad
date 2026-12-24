# Nghiên cứu: gộp nhánh thử "Tìm theo từ khóa & Bộ quy tắc" với kho, và nền cho "Hồ sơ bản vẽ gốc"

Trạng thái (18/12/2026): **NGHIÊN CỨU, không sửa code tính năng, không push bản gộp.** Thread Thư mục làm việc làm theo tin
chuyển việc của thread Deploy Product (chủ dự án yêu cầu 18/12). Việc đẩy nhánh thử hay không vẫn chờ chủ dự án quyết.

## 1. Đã kiểm gì
Gộp thử `claude/tim-kiem-bo-quy-tac` @968b9c2 vào kho `claude/deploy-product` @7eb5a4c trên một bản nháp (đã xóa, không push):
- Đúng 7 file xung đột như thread Deploy Product báo.
- Tớ ghép tay cả 7 file theo cách ở mục 2, rồi chạy trên máy cloud (Linux, .NET SDK 8):

| Kiểm | Kết quả trên bản ghép thử |
| --- | --- |
| `dotnet test plugin/ClaudeCAD.Core.Tests` | 520/520 đạt |
| Build plugin net48 | 0 lỗi |
| Build plugin net8.0-windows | 0 lỗi |
| Build `ClaudeCAD.UI.Tests` | 0 lỗi (chạy test UI cần Windows) |
| `npm test` (trợ lý) | 358 đạt, 0 trượt |

Chưa kiểm được ở đây: build net10, test UI WPF, bước đọc PDF net48, bộ cài (cần CI Windows); và mọi thứ trên AutoCAD thật.
Hơn 30 file git tự gộp không gây lỗi build hay test nào, nhưng test không phủ hết hành vi giao diện.

## 2. Cách sửa từng xung đột (đã thử, build + test đạt)
1. **`Core/FolderReader.cs`** — không phải viết lại. Giữ cấu trúc của nhánh thử (`SharedStrings()` + `SheetRows()`), giữ
   nguyên khối ngày / giờ của kho (`XlsxDateStyles`, `IsDateFormat`, `SerialToDate`), rồi:
   - `SheetRows(entry, shared, dateStyles, out merged)`: thêm đoạn đổi ô ngày (`SerialToDate`) và đếm ô gộp vào trong hàm này.
   - Chỗ đọc sheet gọi `XlsxDateStyles(zip)` rồi `SheetRows(…, out merged)`; dòng ghi chú ô gộp của kho giữ nguyên.
   - `ReadXlsxRows` (chỉ mục) cũng gọi `XlsxDateStyles(zip)`: **chỉ mục và cửa sổ Tìm ra ngày thật, không ra số serial**.
   - `ReadFile(full, part, sheet, page)` của kho git đã tự giữ; `FileAttachments.cs` gọi được.
   - Nên thêm 1 test lõi: file Excel có ô ngày → `ReadXlsxRows` trả `dd/MM/yyyy` (hiện chưa có test nào bắt lỗi này).
2. **`ChatController.Folder.cs` khối 1 (`AddFolderToPayload`)** — thứ tự đúng:
   `_folderTools?.NewTurn(); _attachedTools?.NewTurn();` **rồi mới** `if (!FolderGate.Enabled) return;` và phần `CurrentFolders()`
   của nhánh thử. Đặt `_attachedTools?.NewTurn()` sau lệnh thoát sớm thì máy tắt Thư mục làm việc không đếm lại số lần đọc
   file đính kèm mỗi lượt (đọc được vài lượt rồi bị từ chối).
3. **`ChatController.Folder.cs` khối 2** — giữ cả hai khối (file đính kèm của kho + tìm kiếm của nhánh thử).
4. **`ChatController.Sending.cs`** — giữ một dòng `_transcript.WorkScope = null;` (vị trí của kho).
5. **`UI/ChatControl.cs`** — `_folderBtn.Click += FolderButtonClicked()` (nhánh thử) + mảng nút có `_addFile` (kho).
6. **`ClaudeCAD.Core.Tests.csproj`** — giữ cả 6 dòng `Compile`.
7. **`docs/checklist-thu-that.md`, `docs/test-log.md`** — đổi chữ mục của nhánh thử (S1–S16) thành chữ kế tiếp chưa dùng
   (sau T. Gửi file là U), sửa các chỗ tài liệu khác nhắc "S1…S16".

## 3. Việc phải làm trước khi nhánh thử về `main` (không hiện thành xung đột)
- **Cờ `FolderTrialOn`** (csproj, mặc định `true`) gọi `FolderGate.Set(true)` lúc khởi động (`ChatController.Folder.cs`), trong khi
  kho đã có công tắc Sheet gọi `FolderGate.Set(FolderEnabled)` (`Sidecar/Activation.cs`). Hai nơi cùng đặt cổng: máy chưa được
  bật trên Sheet vẫn thấy 📁 cho tới lần kiểm tra đầu. Phải đổi mặc định thành `false` (hoặc bỏ cờ) trước khi vào `main`.
- **Số phiên bản `0.9.16.1`** ở `agent/package.json`, `package-lock.json`, `agent/src/index.ts`, `bundle/PackageContents.xml`,
  csproj: do thread Gộp nhánh & phát hành đặt lại khi ra bản.
- **Đổi mô hình dữ liệu:** nhánh thử thay "một thư mục mỗi đoạn chat" (`WorkFolder`) bằng "dự án nhiều thư mục"
  (`ProjectId`). Mở đoạn chat cũ thì `WorkFolder` bị chuyển thành dự án một thư mục và **xóa `WorkFolder`**: máy quay về bản
  cũ sẽ mất thư mục đã gắn (gắn lại là xong, không mất file). Đoạn chat mới **giữ dự án** của đoạn chat trước, khác điều đã
  chốt ở kế hoạch gốc ("đoạn chat mới thì chọn lại"). Đây là quyết định sản phẩm của chủ dự án, không phải lỗi gộp.
- Checklist R8 / R12 (đoạn chat mới thì hết thư mục) phải viết lại nếu nhận mô hình dự án.

## 4. Đề xuất ai làm, thứ tự, ước lượng
| # | Việc | Ai | Ước |
| --- | --- | --- | --- |
| 0 | Chủ dự án quyết: có đẩy nhánh thử không, và nhận mô hình "dự án" (đoạn chat mới giữ dự án) hay giữ "chọn lại" | Chủ dự án | — |
| 1 | Nhánh thử tự gộp kho `claude/deploy-product` vào mình theo mục 2, thêm test ô ngày trong chỉ mục | Thread Tìm kiếm & Bộ quy tắc (chủ nhánh, hiểu `FolderIndex`) | ~1,5 giờ |
| 2 | Tắt mặc định `FolderTrialOn`, đổi chữ mục checklist, sửa R8 / R12 | cùng thread | ~1 giờ |
| 3 | CI Windows `release: "false"` trên nhánh thử | cùng thread | 1–2 lần, ~25 phút mỗi lần |
| 4 | Kho gộp xuôi nhánh thử | Thread Deploy Product | ~15 phút |
| 5 | Thử thật trên AutoCAD (phần R + mục của nhánh thử + T. Gửi file) | Chủ dự án | ~1 giờ |

Nếu chủ dự án muốn thread Thư mục làm việc làm bước 1–3 thay: làm được (bản ghép thử đã chạy), nhưng nên để chủ nhánh
làm vì phần chỉ mục / dự án là code của thread đó.
Nếu chủ dự án **không** đẩy nhánh thử: không phải làm gì; kho giữ nguyên, bản chụp `claude/deploy-product-tim-kiem` để đó.

## 5. "Hồ sơ bản vẽ gốc" đứng trên nền nào
Kế hoạch: `docs/ke-hoach-ho-so-ban-ve-goc.md`. Kết luận sau khi đọc nhánh thử:
- **Hai việc bổ sung nhau, không trùng.** Kế hoạch nhánh thử ghi rõ *không làm* "`.dwg` trong thư mục làm tài liệu tham chiếu".
  Ngược lại nhánh thử đã có đúng thứ kế hoạch của tớ còn thiếu: **Bộ quy tắc** (`RuleSet`, `RuleCheck`): quy tắc có nguồn điều
  khoản, loại "đo được" thì **máy tự kiểm** sau lượt vẽ (rộng cửa, cao chữ, số lượng trên layer…), loại "ghi chú" thì nhắc
  Claude. Đây là cách ép "tuân thủ tài liệu quy tắc" mạnh hơn skill.
- **Đợt 1 (đọc DWG, sinh hồ sơ): không phụ thuộc mô hình.** Viết trong file mới (`Core/CadProfile.cs`,
  `Drawing/FolderCadTools.cs`, tool riêng), chỉ dùng hàm kiểm đường dẫn có ở cả hai nền; **không sửa `FolderReader.cs` hay
  khối xung đột của `ChatController.Folder.cs`** (chỉ thêm một nhánh rẽ tool). Làm trên nền nào cũng chuyển sang nền kia được.
- **Đợt 2 (hồ sơ thành quy chuẩn): phụ thuộc quyết định ở mục 4 bước 0.**
  - Nhận nhánh thử: quy chuẩn rút từ file gốc đi vào **Bộ quy tắc của dự án** (kèm ánh xạ layer đã có sẵn), dùng lại bảng duyệt
    và máy kiểm của nhánh thử. Bỏ nút "Dùng làm chuẩn cho đoạn chat" trong kế hoạch.
  - Không nhận: làm như kế hoạch hiện tại (`propose_skill` + chuẩn theo đoạn chat).
- **Đợt 3 (gắn nền, bắt điểm trong xref):** đụng `XrefTools`, `QueryTools`, `SnapTools`, `VerifyRules`; không đụng các file
  đang xung đột. Nhánh thử có sửa phần tự kiểm sau lượt nên cần gộp trước rồi mới làm.
- **Thứ tự đề xuất:** chủ dự án quyết nhánh thử → (nếu nhận) nhánh thử gộp kho, CI xanh, vào kho → thread này tách nhánh
  mới từ kho để làm Hồ sơ bản vẽ gốc. Làm sớm hơn trên nền cũ thì đợt 2 phải viết lại.
