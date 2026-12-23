# Kế hoạch: Tìm theo từ khóa + Bộ quy tắc (nhánh thử)

- Nhánh: `claude/tim-kiem-bo-quy-tac`, tách từ `claude/thu-muc-lam-viec` @02ccccf. **Nhánh thử, không gộp vào `main`.**
- Spec: "Spec tìm theo từ khóa trong thư mục làm việc ClaudeCAD" — https://claude.ai/artifact/6WmwC2VM3W5GMM6V4epXiY
  (spec tự ghi là "ý tưởng để thảo luận"; các điểm "Đã chốt" trong spec giữ nguyên).
- Trạng thái: **kế hoạch, chưa code** (16/12/2026). 9 câu mở đã có trả lời (mục 5); cậu duyệt 16/12 và giao chạy hết kế hoạch, tự quyết điểm nhỏ; đợt 0–4 đã code (mục 6), chờ thử trên AutoCAD thật.
- Bộ cài thử: chỉ khi cậu yêu cầu, CI `release: "false"` cho nhánh, lấy bộ cài từ artifact, cài tay. Không lên Releases,
  không `promote`, không báo máy khách. Không hợp thì xóa nhánh.

## 0. Hiện trạng code (đã đọc)

| Phần | Có gì | Thiếu so với spec |
| --- | --- | --- |
| `Core/FolderReader.cs` | Đọc txt/md/csv, docx (qua `DocxToMarkdown`), xlsx, pdf có chữ (`PdfText`), ảnh; chặn `..`, symlink, file khóa; `Search` khớp đúng chữ, không phân biệt hoa thường; `MaxFiles 300`, `MaxSearchFiles 60`, `MaxSearchHits 40` | Không bỏ dấu, không chỉ mục, không cắt theo điều / khoản, đọc lại file mỗi lần tìm |
| `Core/FolderScope.cs` | Phạm vi tick thư mục con / file theo đoạn chat | — |
| `Core/FolderTools.cs` + `agent/src/tools/folder.ts` | 3 tool chỉ đọc `folder_list / folder_read / folder_search` cho Claude | Chưa có ô tìm cho người dùng; tìm chỉ qua Claude (tốn lượt) |
| `ChatController.Folder.cs`, `UI/ChatControl.Folder.cs` | **Một** thư mục gắn theo đoạn chat (`_transcript.WorkFolder`), chip 📁, bảng tick | Spec cần nhiều thư mục |
| `Core/FolderGate.cs` | Cổng mặc định TẮT; **không chỗ nào trong plugin gọi `FolderGate.Set`** (chỉ test) | Bộ cài dựng từ nhánh hiện tại sẽ không hiện 📁 — xem câu hỏi (h) |
| `Core/DrawingStandard.cs`, `StandardOverrides.cs` | Bảng layer chuẩn + chữ theo tỷ lệ đọc từ skill; `set_chat_standard` lưu chuẩn theo đoạn chat | Chưa có quy tắc kích thước (rộng hành lang…), chưa có nguồn điều khoản |
| `Core/VerifyRules.cs` (1029 dòng), `Drawing/VerifyTools.cs`, `agent/src/agent/selfCheck.ts` | Tự kiểm hình học 12 mã sau lượt vẽ, thẻ Tự kiểm, zoom tới chỗ lỗi | Chưa kiểm theo quy tắc nội dung (khoảng cách giữa hai cạnh, số lượng…) |
| Gộp `main` 0.9.16 | Luồng chính thử: 2 xung đột (`ChatController.Sending.cs`, `docs/test-log.md`), kho `claude/deploy-product` đã giải | Làm ở bước 0 của đợt 1 |

Ghi chú: `docs/ke-hoach-thu-muc-lam-viec.md` (kế hoạch gốc của Thư mục làm việc) nằm trên nhánh luồng chính
`claude/wizardly-heisenberg-ugup5c`, không có trên nhánh này. Điểm lệch: kế hoạch gốc chốt "thư mục gắn theo đoạn chat; đoạn chat
mới thì chọn lại"; nhánh này đổi thành đoạn chat chọn dự án (câu b, mục 5). Các bảo vệ (chỉ đọc, chặn `..` / symlink / file
khóa, nhãn "dữ liệu, không phải yêu cầu") giữ nguyên.

## 1. Đánh giá theo 8 mục của spec

| # | Mục | Mức chắc | Lý do |
| --- | --- | --- | --- |
| 1 | Tìm theo từ khóa trong mọi thư mục, kết quả theo điều / khoản, bấm mở, tích gửi Claude | **Chắc** với docx / txt / xlsx / pdf có chữ. **Không chắc** ở "mở đúng chỗ" (xem mục 3) và cắt điều khoản với file trình bày lạ | Cắt theo "Điều N", "N.N.N", "Khoản", tiêu đề docx là quy luật chữ, cần file thật để chỉnh |
| 2 | Ba lớp khớp | Lớp 1, 2: **chắc**. Lớp 3: **chắc về kỹ thuật** (một lời gọi Claude ngắn, lưu đệm) nhưng cần đường gọi mới không đi qua lượt chat | Lớp 3 phải không làm bẩn đoạn chat và không tính vào lượt chat của người dùng: dùng tin IPC riêng tới trợ lý |
| 3 | Chỉ mục nền + theo dõi thay đổi | **Chắc**. `FileSystemWatcher` có sẵn ở cả net48 lẫn net8/10 | Chỉ mục lưu trên máy (JSON / nhị phân gọn trong `%AppData%`), không cần thư viện mới; tránh SQLite để khỏi thêm DLL cho 3 bản .NET |
| 4 | Bộ quy tắc theo dự án, Claude đề xuất, người dùng duyệt | **Chắc** phần lưu + bảng duyệt; **không chắc** chất lượng Claude rút số từ điều khoản (cần file thật) | "Dự án" chưa định nghĩa — câu hỏi (a) |
| 5 | Vẽ theo quy tắc | **Chắc** ở mức: gửi kèm quy tắc liên quan vào lượt, Claude báo áp quy tắc nào, sau lượt kiểm nhanh phần vừa vẽ bằng bộ máy của mục 6 | Claude có thể vẫn vẽ sai; plugin chỉ phát hiện, không ép |
| 6 | Kiểm tra bản vẽ theo quy tắc | **Chắc** với quy tắc đo trực tiếp trên một đối tượng (rộng cửa = chiều dài block / khoảng mở, cao chữ, số lượng đối tượng trên layer). **Không chắc** với "chiều rộng hành lang" (bản vẽ không có đối tượng "hành lang"; phải dò khoảng cách giữa hai đường tường song song). **Không làm được** quy tắc cần hiểu không gian (đường thoát nạn, khoảng cách tới lối ra theo lối đi thật) | Rủi ro cao nhất; phạm vi đợt 4 phải bó vào vài loại phép đo, các quy tắc khác hiện "không kiểm được" đúng như spec cho phép |
| 7 | Khớp tên layer | **Chắc** ở mức gợi ý: bỏ dấu + viết tắt + bảng layer chuẩn có sẵn (`DrawingStandard`) + người dùng chọn layer trong bảng duyệt; lưu ánh xạ theo dự án | Đoán tự động 100% là không làm được (tên layer mỗi công ty một kiểu) |
| 8 | Giao diện: thanh bộ quy tắc, nút Kiểm tra bản vẽ, nút Tạo quy tắc, panel duyệt | **Chắc**, nhưng "khung riêng bên cạnh" cho bảng duyệt: palette AutoCAD hẹp → đề xuất cửa sổ WPF nổi (không chặn AutoCAD) thay vì chia đôi palette | Sẽ chạy UI test WPF trên CI Windows |

Không làm trong nhánh này (trừ khi cậu đổi ý): OCR PDF scan (xem câu hỏi d), file `.doc` / `.xls` đời cũ, `.dwg` trong thư mục
làm tài liệu tham chiếu, điều khiển Word / Excel qua COM (xem câu hỏi c).

## 2. Các đợt

Ước giờ là giờ làm của tớ (đọc code, viết, test Linux, sửa theo CI). **Số vòng CI** là số lần chạy CI Windows
(`release: "false"`, mỗi lần ~35–50 phút chờ, chạy nền một tác vụ). Không đo được số token chính xác; chỗ tốn nhất ghi
trong từng đợt.

### Đợt 0 — chuẩn bị nhánh (1–2 giờ, 1 vòng CI)

**Tiến độ 16/12/2026:** đã gộp `main` @bcad2ce (giải `ChatController.Sending.cs`: giữ cả `WorkFolder` / `WorkScope = null` lẫn
`ImageTotal = 0` / `SetChatImageCount(0)`; `docs/test-log.md`: giữ cả hai phần theo ngày). Ảnh của `folder_read` đã tính vào số ảnh
đoạn chat (`ImageLimits.ResultHasImage` đọc `image_base64`, đường `HandleToolCall` chung). Cờ build `FolderTrialOn` (csproj, mặc
định `true` trên nhánh) → `FOLDER_TRIAL_ON` → `InitFolder` gọi `FolderGate.Set(true)`; test lõi không dùng cờ nên vẫn kiểm cổng mặc
định tắt. Chưa nâng số phiên bản (0.9.16.1 chỉ khi cậu yêu cầu dựng bộ cài). Linux: `npm test` 322 đạt / 0 fail / 12 bỏ qua;
không có .NET SDK (mạng chặn tải) nên build + test C# kiểm trên CI Windows.
**Đợt 0 xong:** CI Windows run 49785672674 @10c60ba xanh — trợ lý 322 đạt / 0 fail / 12 bỏ qua, lõi 442/442, UI 37/37, đọc
PDF net48 PASS, build 3 bản, có artifact bộ cài (chưa nâng số, chưa cài thử).

- Gộp `main` @bcad2ce vào nhánh, giải 2 xung đột theo cách kho `claude/deploy-product` đã làm (khối "đoạn chat mới" giữ cả
  `ImageTotal = 0` / `SetChatImageCount(0)` lẫn `WorkScope = null`; `docs/test-log.md` giữ cả hai phần).
- Công tắc bật tính năng theo câu trả lời (h). Nâng số phiên bản theo câu trả lời (f) — **chỉ khi cậu duyệt**.
- Xong khi: build 3 target, `dotnet test` lõi, `npm test` trợ lý xanh trên Linux; CI Windows xanh, đọc số `# pass / # fail`.

### Đợt 1 — nhiều thư mục + chỉ mục + lớp 1, 2 + ô tìm / kết quả (14–18 giờ, 2–3 vòng CI)

Phạm vi:
- Mô hình thư mục theo câu trả lời (b): danh sách thư mục thay cho một thư mục (giữ đọc được đoạn chat cũ chỉ có `WorkFolder`).
- `Core/FolderIndex.cs` (mới): cắt file thành **đoạn** (điều / khoản / mục / trang / dòng Excel) kèm vị trí (trang pdf,
  đoạn thứ mấy trong docx, sheet + dòng xlsx); lưu chỉ mục trên máy theo thư mục (khóa = đường dẫn + cỡ + giờ sửa).
  Chạy nền, ưu tiên thấp, tìm được ngay trên phần đã xong; `FileSystemWatcher` đọc lại đúng file đổi.
- `Core/TextMatch.cs` (mới): bỏ dấu tiếng Việt (kể cả "đ"), hoa thường, gộp khoảng trắng; từ điển viết tắt mặc định
  (PCCC, TCVN, QCVN, …) + người dùng thêm dòng (lưu cạnh cài đặt).
- Thay `FolderReader.Search` bằng tìm trên chỉ mục (tool `folder_search` cho Claude cũng hưởng: nhanh hơn, có điều khoản).
- Ô tìm + danh sách kết quả: nhóm theo thư mục, nguồn (thư mục / file / điều / trang), loại khớp, ô tích, "Gửi cho Claude"
  (chèn đoạn đã tích vào tin như dữ liệu, kèm `DataNotice`), bấm dòng → mở file / mở thư mục chứa file (cách mở theo câu (c)).
- Cập nhật kết quả khi ngừng gõ ~300 ms.

File sẽ đụng: `Core/FolderReader.cs`, `Core/FolderTools.cs`, mới `Core/FolderIndex.cs`, `Core/TextMatch.cs`,
`ChatController.Folder.cs`, `UI/ChatControl.Folder.cs`, có thể `ChatController.Sending.cs` (gửi đoạn đã tích) và
`ChatControl.cs` (chỗ đặt ô tìm), `Core/ChatStore.cs` (lưu danh sách thư mục), `agent/src/tools/folder.ts`, test lõi + UI test,
`docs/ux-autocad.md`, `docs/huong-dan-su-dung.md`, `bo-cai/README.md`.

Xong khi: tìm "phong chay" ra "phòng cháy" và "PCCC"; 300 file docx/pdf chỉ mục xong không treo AutoCAD; sửa / thêm / xóa
một file thì chỉ mục đổi đúng file đó; mở lại đoạn chat không quét lại từ đầu; test lõi cho cắt điều khoản, bỏ dấu, viết tắt,
chỉ mục tăng dần.

Cách thử: test lõi với bộ file mẫu (tự tạo + file thật cậu gửi, câu (e)); UI test WPF ô tìm; thử tay trên máy thử.

Rủi ro: cắt điều khoản sai với văn bản trình bày lạ (cần file thật); thư mục lớn (vài nghìn file) → giữ giới hạn số file,
báo rõ phần bỏ qua; PDF đọc chậm trên net48 (đã có bộ dò `ClaudeCAD.Net48Probe`).

Tốn nhất: đọc / sửa file khung chat và chờ CI UI test.

### Đợt 2 — lớp 3 + "dự án" + bộ quy tắc (14–19 giờ, 2–3 vòng CI)

Phạm vi:
- Lớp 3: tin IPC mới plugin → trợ lý "gợi ý cách diễn đạt" (một lời gọi Claude ngắn, model nhẹ, không vào lịch sử chat),
  chỉ khi gõ xong / Enter; lưu đệm theo từ khóa; mất mạng → chỉ lớp 1, 2 kèm một dòng báo. Người dùng bỏ tích gợi ý không muốn.
  Kết quả lớp 3 ghi "khớp theo nghĩa".
- "Dự án" theo câu trả lời (a); bộ quy tắc lưu theo dự án.
- Nút **Tạo quy tắc**: đoạn đã tích → Claude đề xuất bảng (đối tượng, thông số, điều kiện + giá trị + đơn vị, phạm vi, nguồn,
  loại đo được / ghi chú) qua một tool có schema chặt (không để Claude trả chữ tự do); hai điều khoản khác số → hiện cả hai.
- **Bảng duyệt quy tắc**: cửa sổ nổi, sửa số, xóa dòng, chọn đối tượng / layer, lưu; bấm nguồn → mở lại đoạn gốc.

File sẽ đụng: mới `Core/RuleSet.cs` (mô hình + lưu + kiểm giá trị), `Core/SynonymCache.cs`; mới `UI/RuleReviewWindow.cs`;
`ChatController.Folder.cs` (hoặc file mới `ChatController.Rules.cs`), `ChatController.Ipc.cs`, `agent/src/ipc/protocol.ts`,
agent: handler gợi ý từ đồng nghĩa + tool `propose_rules`; `docs/ipc-protocol.md`.

Xong khi: gõ "lối thoát" có thêm kết quả "đường thoát nạn" ghi "khớp theo nghĩa"; lần thứ hai không gọi Claude; tạo được bộ quy
tắc từ 3–5 điều khoản thật, sửa / lưu / mở lại được; quy tắc lưu đúng dự án.

Rủi ro: Claude rút sai số / đơn vị → bảng duyệt bắt buộc, không áp quy tắc chưa duyệt; chi phí lớp 3 (nhỏ, một lời gọi / từ khóa mới).

Tốn nhất: thiết kế tool đề xuất quy tắc và thử với điều khoản thật.

### Đợt 3 — khớp layer + vẽ theo quy tắc + thanh bộ quy tắc (8–12 giờ, 2 vòng CI)

Phạm vi:
- Khớp đối tượng quy tắc ↔ layer: bỏ dấu + viết tắt + bảng layer chuẩn của skill (`DrawingStandard`) + chọn tay trong bảng
  duyệt; lưu ánh xạ theo dự án.
- Vẽ theo quy tắc: khi bộ quy tắc bật, mỗi lượt gửi kèm **chỉ quy tắc liên quan** (lọc theo từ trong tin + layer đang dùng),
  dặn Claude báo trước sẽ áp quy tắc nào và cuối lượt ghi quy tắc nào đạt / chưa đạt (theo cách `set_chat_standard` đang làm).
- **Thanh bộ quy tắc** đầu khung chat: tên bộ, bật / tắt, đổi bộ, mở bảng duyệt, nút **Kiểm tra bản vẽ** (đợt 4 mới chạy thật).

File sẽ đụng: `Core/RuleSet.cs`, `Core/DrawingStandard.cs` (dùng lại, ít sửa), `ChatController.Sending.cs` (gắn quy tắc vào
tin), `ChatControl.cs` (chỗ đặt thanh), agent: prompt hệ thống / `chatStandard`.

Xong khi: bật bộ "PCCC dự án A", nhờ vẽ hành lang → Claude nêu quy tắc 1,4 m, vẽ đủ rộng, tin cuối ghi đạt / chưa đạt.

Rủi ro: thêm chữ vào mỗi lượt → tăng token; giới hạn số quy tắc gửi kèm (vd. 15 dòng).

### Đợt 4 — bộ máy kiểm tra bản vẽ theo quy tắc (16–24 giờ, 3–4 vòng CI, rủi ro cao)

Phạm vi (bó lại, mở rộng sau khi có bản vẽ thật):
- Loại phép đo làm trong đợt này: (1) kích thước một đối tượng (dài, rộng block cửa, bán kính, diện tích polyline kín);
  (2) chiều cao chữ / kích thước trên layer; (3) đếm đối tượng trên layer / trong vùng; (4) khoảng cách thông thủy giữa hai
  đường song song trên cùng layer (hành lang, cầu thang) — phần khó nhất, dò cặp cạnh song song gần nhau.
- Quy tắc loại "ghi chú", quy tắc thiếu layer, phép đo ngoài 4 loại trên → mục "không kiểm được".
- Kết quả: tin nhắn tổng (đạt / vi phạm / không kiểm được), danh sách vi phạm nhóm theo quy tắc, mỗi dòng có số đo so với yêu
  cầu + điều khoản gốc, bấm → zoom (dùng lại cơ chế zoom của thẻ Tự kiểm); nút "Nhờ Claude sửa" chỉ chạy khi người dùng bấm.
- Kiểm cả bản vẽ hoặc một vùng chọn. Sau lượt vẽ (đợt 3) gọi kiểm nhanh phần vừa vẽ.

File sẽ đụng: mới `Core/RuleCheck.cs` (thuần hình học, test được trên Linux, dùng lại `VShape` / `Geometry`), mới
`Drawing/RuleCheckTools.cs` (đọc đối tượng từ bản vẽ), `ChatController.Drawing.cs`, `UI/ChatControl.AssistantView.cs`
hoặc thẻ mới, test lõi nhiều ca hình học.

Xong khi: trên 2–3 bản vẽ thật, mọi vi phạm của 4 loại phép đo được báo đúng (không sót trên bộ ca thử), báo sai < vài dòng,
phần không kiểm được liệt kê riêng.

Rủi ro: bản vẽ thật vẽ tường bằng line rời / block / hatch → dò hành lang sai; bản vẽ lớn chậm (phải chạy theo lô, không treo
AutoCAD). Có thể phải dừng ở 3 loại phép đo đầu nếu loại (4) không đạt.

## 3. Tổng chi phí

| Đợt | Giờ | Vòng CI |
| --- | --- | --- |
| 0 | 1–2 | 1 |
| 1 | 14–18 | 2–3 |
| 2 | 14–19 | 2–3 |
| 3 | 8–12 | 2 |
| 4 | 16–24 | 3–4 |
| **Tổng** | **53–75** | **10–13** |

So với ước thô 50–65 giờ của QnA: cao hơn ở đợt 1 (đổi mô hình một thư mục → nhiều thư mục, mở file đúng chỗ) và đợt 4
(dò hành lang). Không đo được số token; phần tốn nhất là đọc / sửa file khung chat, chờ CI Windows và thử đợt 4 trên bản vẽ thật.

## 4. Câu hỏi còn mở (hỏi cậu từng câu)

a) "Dự án" là gì và lưu bộ quy tắc ở đâu.
b) Mô hình thư mục: nhiều thư mục theo dự án hay giữ một thư mục theo đoạn chat (chốt 13/12).
c) Mở Word / Excel đúng chỗ: "mở file + chép cụm từ để Ctrl+F" hay điều khiển Word / Excel.
d) PDF scan xử lý tới đâu.
e) 5–10 file thật + 2–3 bản vẽ thật.
f) Số phiên bản cho bộ cài thử.
g) Cổng bật / tắt theo máy có áp cho tính năng mới không.
h) Công tắc bật tính năng cho bản thử.
i) Mở các file khung chat chưa mở sẵn (một lần, kèm danh sách).

Câu trả lời ghi vào mục 5 khi có.

## 5. Đã chốt

1. Nhánh `claude/tim-kiem-bo-quy-tac` tách từ `claude/thu-muc-lam-viec` @02ccccf.
2. Gộp `main` 0.9.16 (@bcad2ce) vào nhánh mới (chỉ đổi nhánh mới).
3. Làm cả 4 đợt.
4. Không gộp vào `main`; bộ cài riêng chỉ khi cậu yêu cầu (CI `release: "false"`, artifact, cài tay).
5. Kế hoạch trước, code sau.

Cậu trả lời 16/12/2026 (câu a–i ở mục 4):

- **(a) Dự án** = một bộ do người dùng đặt tên, gồm các thư mục tài liệu + bộ quy tắc + bảng ánh xạ layer; lưu trên máy
  (`%AppData%`), nhiều bản vẽ dùng chung được.
- **(b) Mô hình thư mục:** đoạn chat chọn một dự án; dự án chứa nhiều thư mục; tìm từ khóa chạy trên mọi thư mục của dự án.
  Đoạn chat cũ chỉ có `WorkFolder` tự thành dự án một thư mục. Nút 📁 mở danh sách dự án + thư mục.
- **(c) Mở đúng chỗ:** mở file bằng chương trình mặc định + chép cụm từ vào clipboard + báo "Điều …, trang … — Ctrl+F, Ctrl+V";
  PDF mở đúng trang nếu trình đọc hỗ trợ. Không điều khiển Word / Excel.
- **(d) PDF scan:** chỉ báo rõ + liệt kê file scan trong chỉ mục, gợi ý tự chuyển sang bản có chữ. Không OCR.
- **(e) File thật:** chưa có; tớ làm trước với file tự tạo. **Trước khi xuất bản phiên bản mới phải nhắc cậu bổ sung file tài
  liệu + bản vẽ thật để hoàn thiện** (cắt điều khoản, đợt 4).
- **(f) Số phiên bản bộ cài thử:** `0.9.16.1` (plugin so 3 số đầu nên coi bằng 0.9.16: không bị kéo về, vẫn nhận 0.9.17 sau
  này). Trước khi dùng phải kiểm bộ cài Inno + `PackageContents.xml` nhận số 4 phần; chỉ nâng số khi cậu yêu cầu dựng bộ cài.
  Luồng chính đọc code `main` (chưa chạy thử), cần kiểm khi dựng: CI lấy số từ `agent/package.json` mà `0.9.16.1` không phải
  semver (npm có thể từ chối → giữ `package.json` 0.9.16, đặt số 4 phần chỗ khác, hoặc trình cậu phương án khác); 3 chỗ chỉ nhận
  đúng 3 số: `bundle/release-channel.mjs` (`VERSION`), `Core/Notice.cs` (`VersionRx`), máy chủ `Code.gs.template` (`VERSION_RE`,
  cột phiên bản trên Sheet) — xem plugin gửi số nào về máy chủ.
- **(g) Cổng theo máy:** tính năng mới đi chung cổng Thư mục làm việc (`FolderGate`); không thêm cột Sheet / dòng ký.
- **(h) Công tắc bản thử:** cờ lúc build chỉ ở nhánh này, bộ cài thử tự bật cổng. Không đụng Sheet / Apps Script. Nếu sau này
  gộp thì bỏ cờ, dùng công tắc Sheet của thread Bảo mật.
- **(i) Mở file khung chat:** đồng ý cả 7 file `ChatControl.Folder.cs`, `ChatController.Folder.cs`, `ChatController.Sending.cs`,
  `ChatController.Ipc.cs`, `ChatController.Drawing.cs`, `ChatControl.AssistantView.cs`, `ChatControl.Parts.cs` (chỉ đọc đoạn cần
  sửa, grep trước); file khác vẫn hỏi lại.

## 6. Đã làm (16/12/2026, cậu giao "chạy hết, không nghiêm trọng thì tự quyết")

Máy cloud cài được .NET SDK 8 / 10 qua apt nên build + test C# chạy ngay trên Linux; CI Windows chạy cho UI test và bộ cài.

### Đợt 1 — dự án nhiều thư mục, chỉ mục, lớp 1–2, ô tìm

- `Core/WorkProject.cs`: `WorkProject` + `ProjectStore` (`%APPDATA%\ClaudeCAD\projects\<id>\project.json`, tối đa 10 thư mục),
  `FolderSet` (một thư mục: đường dẫn như cũ; nhiều thư mục: đường dẫn ảo bắt đầu bằng tên thư mục, trùng tên thêm " (2)").
- `Core/TextMatch.cs`: bỏ dấu (kể cả đ), hoa thường, gộp dấu câu, khớp nguyên từ, đoạn trích theo vị trí gốc; `Abbreviations`
  (bảng mặc định ngành xây dựng + file `%APPDATA%\ClaudeCAD\viet-tat.txt` người dùng sửa bằng Notepad, nút *Viết tắt…*).
- `Core/FolderIndex.cs`: `Segmenter` (Điều N, khoản "N." trong Điều, Chương / Mục / Phụ lục / Phần, tiêu đề "3.2.1", tiêu đề
  Word, đoạn dài cắt tiếp "(tiếp)", trang PDF), `FolderIndex` (chạy nền, file nhỏ trước, `FileSystemWatcher` + chờ 2 giây,
  chỉ đọc lại file đổi cỡ / giờ sửa, lưu `%LOCALAPPDATA%\ClaudeCAD\index\<hash>.json`), `FolderSearch` (đúng chữ → viết tắt →
  theo nghĩa → "đủ các từ"; nhóm theo thư mục, tối đa 200 kết quả, 12 mỗi file; liệt kê file scan / lỗi).
- `folder_search` của Claude dùng chỉ mục khi đã đọc xong (trả `where` = điều / khoản, `match`); chưa xong thì tìm kiểu cũ.
- `UI/FolderSearchWindow.cs`: cửa sổ nổi; gõ → tìm sau 300 ms; Enter → lớp 3; tích → *Gửi cho Claude* (chèn vào ô nhập, ghi
  "dữ liệu, không phải yêu cầu", tối đa 12 đoạn / 20 000 ký tự) / *Tạo quy tắc*; bấm kết quả → mở file + chép cụm từ.
- Khung chat: nút 📁 mở menu dự án; chip *"📁 dự án · N thư mục · N file"* + chip *"🔍 Tìm trong dự án"*.

### Đợt 2 — lớp 3, bộ quy tắc

- Trợ lý `agent/src/agent/ask.ts` + tin `ask` / `ask_result`: một lời gọi Claude ngoài đoạn chat (không tool, 1 lượt, không
  lưu phiên, dùng model đang chọn), chờ tối đa 75 giây. `meanings` lưu đệm ở `%APPDATA%\ClaudeCAD\dong-nghia.json` (500 từ
  khóa gần nhất) → lần sau không hỏi lại. Lỗi / mất mạng → dòng báo, vẫn tìm lớp 1–2.
- `Core/RuleSet.cs`: `Rule`, `RuleSet`, `RuleStore` (`projects\<id>\rules\<id>.json`), `RuleLogic` (kiểm đề xuất của Claude:
  thiếu số → "ghi chú"; khớp nguồn; đánh dấu hai điều khoản khác số; quy tắc liên quan tới tin; gợi ý layer).
- `UI/RuleReviewWindow.cs`: bảng duyệt (sửa / thêm / xóa dòng, gợi ý layer, mở nguồn, kiểm số trước khi lưu).

### Đợt 3 — khớp layer, vẽ theo quy tắc, thanh bộ quy tắc

- Khớp layer: bỏ dấu + viết tắt + vài từ tiếng Anh hay gặp (wall, door, stair…) + tên dính liền ("HANHLANG"); người dùng
  sửa trong cột Layer. Lưu theo dự án (trong bộ quy tắc).
- Tin gửi Claude: `context.rules` chỉ gồm tối đa 15 quy tắc liên quan (từ đối tượng / layer có trong tin); sidecar thêm dòng
  dặn Claude báo trước quy tắc sẽ áp và ghi đạt / chưa đạt cuối tin.
- Thanh *"📏 Bộ quy tắc"* đầu khung chat: bật / tắt, *Đổi ▾*, *Sửa*, *Kiểm tra bản vẽ*.

### Đợt 4 — kiểm bản vẽ theo quy tắc

- `Core/RuleCheck.cs` (thuần hình học, test trên Linux): 4 loại phép đo như kế hoạch. Khoảng thông thủy: cặp đoạn song song
  đối diện gần nhất mỗi phía, bỏ khoảng < max(35 % yêu cầu, 300 mm) (hai mặt một bức tường), chồng nhau ≥ min(1 m, ½ yêu cầu),
  tối đa 4000 đoạn (hơn thì báo chọn vùng). Đơn vị theo INSUNITS; chiều cao chữ theo ô Tỷ lệ.
- *Kiểm tra bản vẽ*: đối tượng đang chọn, không chọn gì thì cả model (tối đa 60 000 đối tượng). Thẻ kết quả: tóm tắt, dòng vi
  phạm bấm để phóng tới, *Phóng tới tất cả*, *Nhờ Claude sửa* (chỉ chèn yêu cầu vào ô nhập), *Chi tiết* (không kiểm được, lưu ý).
- Sau lượt có vẽ: kiểm nhanh các đối tượng của lượt; chỉ hiện thẻ khi có vi phạm. *(Sau sửa A2, mục 7: chỉ quy tắc đo từng đối tượng; đếm / lối đi / khoảng thông thủy để nút Kiểm tra bản vẽ.)*

### Kiểm thử

Linux: lõi 464/464, `npm test` 328 đạt / 0 fail / 12 bỏ qua, build 3 bản. CI Windows run 49793262040 @69d52e8 xanh (UI 43/43).
Thử tay trên AutoCAD: mục S của `docs/checklist-thu-that.md` (chưa làm).

### Tự quyết (không nghiêm trọng)

1. Đoạn chat mới **giữ** dự án của đoạn chat trước (phạm vi tick vẫn bỏ). Kế hoạch gốc chọn lại thư mục; với dự án nhiều
   thư mục thì chọn lại mỗi lần phiền hơn.
2. ✕ trên chip = bỏ dự án khỏi đoạn chat; dự án, chỉ mục, bộ quy tắc vẫn giữ để dùng lại.
3. "Một vùng" khi kiểm bản vẽ = các đối tượng đang chọn (không thêm lệnh quét vùng riêng).
4. "Gửi cho Claude" chèn đoạn trích vào ô nhập để cậu thấy đúng chữ sẽ gửi (không gửi ngầm).
5. Sửa viết tắt bằng file văn bản mở trong Notepad (không làm bảng riêng).
6. Chỉ mục lưu JSON (không SQLite) để không thêm DLL cho 3 bản .NET.

### Chưa làm / giới hạn

- Chưa thử trên AutoCAD thật; chưa có file tài liệu / bản vẽ thật (câu e): cách cắt điều khoản và dò hành lang mới thử trên
  mẫu tự tạo. **Trước khi xuất bản phải nhắc cậu gửi file thật.**
- Chưa dùng bảng layer chuẩn của skill (`DrawingStandard`) khi gợi ý layer.
- Mở PDF đúng trang: chưa (chỉ báo số trang trong thông báo).
- Cửa / block: "rộng" = cạnh lớn của khung bao (gồm cung mở cửa) — gần đúng.
- Lệnh tự kiểm tra (`CLAUDECHATSELFTEST`) chưa có mục cho tính năng mới.

## 7. Sửa theo rà code của luồng chính (16/12/2026, `10c60ba..69d52e8`)

| Mục | Kết luận | Đã sửa | Test |
| --- | --- | --- | --- |
| A1 tìm cùng lúc → NullReference | Đúng | Chữ bỏ dấu + bảng vị trí + nhãn bỏ dấu tạo thành một gói, gán một lần (`IndexSegment.Fold()`); nhãn không bỏ dấu lại mỗi lượt tìm | `A1_ParallelSearchesOnFreshSegmentsNeverThrow` |
| A2 kiểm sau lượt chỉ thấy nét mới | Đúng | Sau lượt chỉ kiểm quy tắc đo từng đối tượng; quy tắc đếm / khoảng thông thủy ghi "cần cả bản vẽ: bấm Kiểm tra bản vẽ" (`RuleCheck.Run perObjectOnly`) | `A2_QuickCheckAfterTurnSkipsCountAndGapRules` |
| A3 thiếu báo file chưa đọc | Đúng | `FolderIndex.ListingTruncated`, `IndexedFile.Cut` (file quá 4 000 đoạn / Excel quá 5 000 dòng); cửa sổ tìm hiện ⚠ "Chưa tìm đủ…", dòng trạng thái ghi "CHỈ đọc 300 file đầu…", `folder_search` trả `coverage`. Chưa nâng mức 300 / 4 000 (mục D) | `A3_TruncatedListingAndCutFilesAreReported`, UI `SearchWindowWarnsWhenNotAllFiles…` |
| A4 cửa sổ tìm theo đoạn chat đang mở; cổng tắt | Đúng | Hook gắn dự án + đoạn chat lúc mở; đổi đoạn chat sang dự án khác / bỏ dự án thì đóng cửa sổ; cổng tắt: đóng cửa sổ tìm + bảng duyệt, `FolderIndex.StopAll()`, hook và `ProposeRules` / `AskAsync` từ chối | (bộ điều khiển cần AutoCAD; thử tay S) |
| A5 hỏi Claude lặp / không hủy được | Đúng | Mỗi loại một lời gọi một lúc (`AskBusy`); tin `ask_cancel` khi hủy / quá giờ, trợ lý dừng lời gọi; cửa sổ nhớ từ khóa hỏi lỗi, Enter lại không hỏi; bấm Tạo quy tắc khi đang chờ → thông báo | trợ lý `ask_cancel…`, UI `…AsksMeaningsOnce` |
| A6 đo "rộng" sai; INSUNITS 0 | Đúng | LINE không có "rộng" (dùng "dài"); polyline kín: bề rộng nhỏ nhất của bao lồi (xoay đúng; hình L theo bao lồi); INSUNITS = 0 luôn có lời nhắc đặt INSUNITS 6 / 5 | `A6_WidthUsesConvexHullAndLinesHaveNoWidth` |
| A7 chữ dạng NFD | Đúng | `TextMatch.Fold` bỏ dấu tổ hợp (không thành ngắt từ); `Segmenter` chuẩn hóa dòng về dạng dựng sẵn trước khi nhận "Điều" | `A7_DecomposedVietnameseFoldsAndSegments` |
| A8 chữ nguồn không hiện khi duyệt | Đúng | Cột "Chữ nguồn" (sửa được) trong bảng duyệt; `RuleLogic.Clean` bỏ xuống dòng / tab, đổi `[ ]` thành `( )` ở đối tượng, thông số, phạm vi, nguồn, chữ nguồn trước khi vào prompt | `A8_PromptTextHasNoNewlinesOrBrackets`, UI có cột |
| B9 `_again` đọc ngoài khóa | Đúng | Cờ `_running`; vòng lặp kiểm `_again` trong khóa trước khi thôi chạy | `B9_StartWhileRunningIndexesLaterChanges` |
| B10 trang PDF; "2.5 m" thành đề mục | Đúng | Chữ ngoài điều khoản tách theo trang; mỗi khúc lấy trang của vị trí khúc; `NumRx` cần chữ (không phải đơn vị / số) sau số | `B10_PdfPagesWithoutArticlesAndDecimalLines` |
| B11 file bị khóa; ghi chỉ mục; `.tmp`; mất project.json | Đúng (trừ xóa chỉ mục: mục D) | Lỗi IO / quyền → `Ticks = -1` để lần sau đọc lại; ghi chỉ mục tối đa 15 giây một lần; `SafeFile` (tệp tạm tên riêng + `File.Replace`) cho chỉ mục, dự án, bộ quy tắc | `B11_SafeFileWritesAndReplaces` |
| B12 bản vẽ sai sau lượt; O(n²) luồng chính; chọn lỗi | Đúng | Kiểm sau lượt dùng bản vẽ của lượt (`turnStartDoc`); đọc đối tượng ở luồng chính, đo ở luồng nền; chọn lỗi thì thẻ ghi "cả bản vẽ (không đọc được phần đang chọn)" | (cần AutoCAD; thử tay S13–S14) |
| B13 thư mục hỏng đổi tên nhánh; chip ghi đè; nguồn trùng tên | Đúng | `FoldersOf` giữ mọi thư mục để đặt tên nhánh, bỏ qua thư mục hỏng khi liệt kê / tìm; việc nền của đoạn chat trước không ghi chip; nhãn nguồn = đường dẫn ảo (có thư mục) · điều khoản | `B13_BrokenFolderKeepsAliasesOfOthers` |
| B14 cửa sổ không chặn trong AutoCAD | Hợp lý, chưa thử được | Mở bằng `Application.ShowModelessWindow` (chủ = cửa sổ AutoCAD, nhận phím); ngoài AutoCAD thì `Show`. **Phải thử trên máy thật**: gõ chữ tiếng Việt trong ô tìm, cửa sổ không tụt ra sau AutoCAD | thử tay S2 |
| B15 thay đổi với người chỉ dùng một thư mục | Đúng — chủ ý | Xem dưới | — |

CI Windows sau khi sửa: run 49799250124 @9b7f672 xanh (trợ lý 329 / 0 fail / 12 bỏ qua, lõi 474/474, UI 44/44).

B15 — chủ ý (ghi rõ): đoạn chat cũ có `WorkFolder` được viết lại thành dự án một thư mục (bản plugin cũ mở lại đoạn chat đó sẽ
không thấy thư mục: chấp nhận vì là nhánh thử); mở đoạn chat có dự án là lập chỉ mục nền (tối đa 300 file, 20 MB mỗi file) và
để bản chữ thuần ở `%LOCALAPPDATA%\ClaudeCAD\index`; `folder_search` khi chỉ mục xong trả `where` / `page` thay cho `part`
(Claude đọc tiếp bằng `page`, tool mô tả đã ghi). Ba điểm này chờ cậu quyết ở mục D nếu muốn đổi.

**Mục D — cần cậu quyết (tớ không tự đổi):**
1. Nâng mức 300 file / thư mục, 5 cấp, 4 000 đoạn / file, 5 000 dòng Excel?
2. Lời hỏi một lần (cách nói cùng nghĩa, đề xuất quy tắc) dùng model của đoạn chat (như hiện nay) hay model khác rẻ hơn?
3. Lập chỉ mục nền ngay khi mở đoạn chat (như hiện nay) hay chỉ khi mở cửa sổ Tìm?
4. Xóa file chỉ mục (chữ thuần của tài liệu) khi bỏ thư mục khỏi dự án / tắt tính năng?

## 8. Bộ cài thử 0.9.16.1 (16/12/2026, chủ dự án chọn "Dựng ngay")

Số `0.9.16.1` đặt ở `agent/package.json` (+ lock), `agent/src/index.ts`, `ClaudeCAD.Plugin.csproj`, `bundle/PackageContents.xml`,
`installer/ClaudeCAD.iss` (test `version.test.ts` kiểm cả 4 chỗ khớp nhau). Cách chọn và vì sao không lệch với 0.9.16 chính thức:

- `npm ci` / `npm test` nhận `0.9.16.1` (đã chạy thử trên Linux); CI lấy số từ `package.json` → artifact `ClaudeCAD-0.9.16.1`,
  Setup.exe ghi phiên bản 0.9.16.1 (Inno nhận 4 số).
- Plugin so bản chỉ theo 3 số đầu (`UpdateLogic.IsNewer` / `Trim3`): 0.9.16 chính thức **không** kéo máy thử về, 0.9.17 sau này
  **vẫn** được báo; máy 0.9.16 không bị gợi ý lên bản thử (test `TrialVersionTests`).
- Máy chủ kích hoạt nhận `ver` = `ToString(3)` = `0.9.16` → cột phiên bản trên Sheet ghi 0.9.16 (không trống, không sai dạng);
  `Code.gs` không đổi. Riêng lúc gỡ cài, bộ cài gửi `0.9.16.1` → máy chủ bỏ trống phiên bản ở dòng gỡ (chấp nhận, chỉ bản thử).
- `bundle/release-channel.mjs` (chỉ dùng cho `promote` / `main`) và `Notice.cs` (số bản trong thông báo của chủ plugin) không chạy
  với số của máy thử → không đổi.
- Không lên Releases, không tag, không `promote`, không báo máy khách: chỉ CI `release: "false"` và artifact.

Kết quả: CI run 49802237394 @bec8224 xanh (trợ lý 329 / 0 fail / 12 bỏ qua, lõi 475/475, UI 44/44). Artifact `ClaudeCAD-0.9.16.1`
(347 661 702 byte) trên trang https://github.com/Tieudao-dot/Agent-to-Autocad/actions/runs/49802237394 (artifact GitHub tự xóa
sau thời hạn lưu của repo). `ClaudeCAD-Setup.exe` 143 062 487 byte, SHA-256
`08dd893b84721dd94ca93a8f19fad1377a1d836b9e02678794a26753e9a2e6de`.

## 9. FB-21: tab "Theo từ khóa" (23/12/2026)

Spec: `docs/spec-tim-theo-tu-khoa.md`. Code: `Core/KeywordSearch.cs`, `UI/FolderSearchWindow.Keywords.cs`.

- Cụm từ liên quan: rút từ chỉ mục có sẵn, 2–6 chữ, chứa từ khóa hoặc phần đầu / đuôi từ 2 chữ của từ khóa ("thoát nạn" trong "lối thoát nạn"); không vượt dấu câu và số,
  vượt được một lần xuống dòng (PDF); không bắt đầu / kết thúc bằng hư từ; từ 2 lần; tối đa 30. Mảnh gần như luôn đi cùng một cụm dài hơn (từ 80 % số lần) thì bỏ.
- "Số chỗ" = số điều / khoản chứa từ đó, giống cách đếm ở tab "Theo file" nhưng không giới hạn 12 chỗ mỗi file.
- Danh sách hiện tối đa 300 đoạn (có báo). Mức gửi: 20 đoạn mỗi lần tạo quy tắc; 12 đoạn và khoảng 20.000 ký tự mỗi lần gửi CAD. Quá mức thì báo, áp cho cả hai tab và
  mục lục (trước đây tự cắt không báo).
- Tài liệu không dấu: bộ lọc hư từ so chữ có dấu nên không lọc được, có thể ra vài cụm thừa.
