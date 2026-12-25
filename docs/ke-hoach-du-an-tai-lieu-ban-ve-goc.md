# Kế hoạch tổng: "Dự án" — tài liệu, bộ quy tắc và bản vẽ gốc

Trạng thái (19/12/2026): **G0 XONG** (@48c821e, CI Windows xanh run 50462155377 trên `truongbk/agent-to-autocad-ci`); **G1 XONG** (@b0f42a0, CI xanh run 50464139872); **G2 XONG** (@24bbf5e, CI xanh run 50465842642); **G3 XONG** (@e5d94bf, CI xanh run 50467833870); **G4 XONG** (tài liệu, bàn giao). Chờ ra bản thử và thử thật (mục 5 + checklist R, T, U, V). G2 không cần mở `ChatController.TurnHost.cs` (nạp chuẩn ở `ChatController.Sending.cs`) và không sửa `ChatControl.Skills.cs` (thẻ nằm ở file mới, dùng lại `Card` / `PlaceCard`). Chủ dự án duyệt 19/12. Thread Thư mục làm việc soạn sau khi chủ dự án
nói (19/12): coi cả chuỗi là một tính năng mới, khớp code, sửa conflict và làm phần mới; lên plan chi tiết, cẩn thận.
Giờ làm là ước theo tốc độ thật của thread này ở các đợt trước; token không đo được chính xác.

Thay cho: `docs/ke-hoach-ho-so-ban-ve-goc.md` (kế hoạch riêng phần bản vẽ gốc, viết trước khi biết nhánh thử). Nền:
`docs/nghien-cuu-gop-tim-kiem-bo-quy-tac.md` (đã ghép thử 7 xung đột), `docs/nghien-cuu-dung-tu-ban-ve-co-san.md`,
`docs/ke-hoach-tim-kiem-bo-quy-tac.md` (trên nhánh thử).

## 1. Tính năng sau khi xong

Một **dự án** gom ba thứ, dùng cho nhiều bản vẽ và nhiều đoạn chat:

| Thành phần | Khách làm gì | Nguồn code |
| --- | --- | --- |
| Tài liệu | Gắn tới 10 thư mục; tick thư mục con / file; Claude đọc Word, Excel, PDF có chữ, txt, ảnh; ô **Tìm** không dấu theo điều / khoản | Kho + nhánh thử (đã có) |
| Bộ quy tắc | Claude đề xuất quy tắc từ điều khoản kèm nguồn, khách duyệt; quy tắc đo được thì máy kiểm sau lượt vẽ và bằng nút **Kiểm tra bản vẽ** | Nhánh thử (đã có) |
| Bản vẽ gốc | *"Đọc file HaTang.dwg"* → thẻ **Hồ sơ bản vẽ gốc**; duyệt thành chuẩn của dự án; *"Dựng MEP theo file gốc"* → gắn nền đúng tọa độ, bắt điểm vào nét gốc | **Mới** |

Giữ nguyên: chỉ đọc (kể cả bản vẽ gốc), mặc định tắt và bật từng máy trên Sheet, chặn thư mục hệ thống và file chứa khóa,
log chỉ ghi tên file, nội dung file là dữ liệu chứ không phải yêu cầu.

### Luồng dùng (ví dụ hạ tầng → MEP)
1. 📁 → tạo dự án "Khu A", gắn thư mục `TaiLieu` (quy chuẩn, thuyết minh) và `BanVe` (có `HaTang.dwg`).
2. Ô Tìm: "khoảng cách hố ga" → tick điều khoản → **Tạo quy tắc** → duyệt bảng → bộ quy tắc "Khu A".
3. *"Đọc file HaTang.dwg"* → thẻ hồ sơ: đơn vị mét, phạm vi, 42 layer, tim đường ở `C-ROAD-CL`, chữ cao 2.5 / 3.5…;
   danh sách chỗ lệch với bộ quy tắc. Bấm **Dùng làm chuẩn dự án**.
4. Mở bản vẽ MEP trống: *"Dựng tuyến cấp nước dọc vỉa hè theo file gốc"* → Claude gắn `HaTang.dwg` làm nền (overlay, đúng
   tọa độ, đổi mét ↔ mm), bắt điểm vào tim / mép đường trong nền, vẽ trên layer theo chuẩn.
5. Cuối lượt: Tự kiểm hình học + kiểm quy tắc đo được + cảnh báo vẽ ra ngoài phạm vi nền hoặc lên layer của nền.

## 2. Quyết định áp dụng (theo ý chủ dự án "coi như tính năng mới"; sửa nếu cậu muốn khác)
1. **Nhận mô hình dự án của nhánh thử:** nhiều thư mục, đoạn chat mới **giữ** dự án. Đoạn chat cũ có một thư mục tự thành dự
   án một thư mục.
2. **Thứ tự ưu tiên khi mâu thuẫn:** tin nhắn của khách → bộ quy tắc / skill từ tài liệu quy tắc → chuẩn rút từ bản vẽ gốc.
   Thẻ hồ sơ liệt kê chỗ bản vẽ gốc lệch, không tự chọn im lặng.
3. **Cờ `FolderTrialOn` tắt mặc định** trên nhánh gộp: cổng chỉ do công tắc Sheet bật. Bộ cài thử cho máy cậu vẫn dựng
   được bằng `-p:FolderTrialOn=true` khi cậu yêu cầu.
4. **Số phiên bản giữ `0.9.16`** (trả lại số của `main`; nhánh thử đang là 0.9.16.1). Nâng số là việc của thread phát hành.
5. **Giới hạn cỡ file:** tài liệu 20 MB như cũ; riêng DWG / DXF 100 MB.
6. **Toàn bộ làm trên nhánh `claude/thu-muc-lam-viec`.** Không push nhánh khác, không `main`, không PR, không phát hành.

## 3. Giai đoạn và cổng kiểm

Mỗi giai đoạn kết thúc bằng một cổng: test lõi + test trợ lý + build net48 / net8 ở máy cloud, rồi **một** lần CI Windows
`release: "false"`. Cổng đỏ quá 2 lần sửa: dừng, báo cậu kèm phương án. Không bỏ / tắt test.

### G0 — Khớp code (ước ~1,5 giờ + 1–2 CI)
| # | Việc | Chi tiết |
| --- | --- | --- |
| 0.1 | Gộp kho `claude/deploy-product` @7eb5a4c vào nhánh | Mang về `main` 0.9.16, bản sửa bộ cài, Gửi file, công tắc Sheet. Nhánh này là tổ tiên của phần 2 trong kho nên gộp xuôi |
| 0.2 | Gộp `claude/tim-kiem-bo-quy-tac` @968b9c2 | 7 xung đột, ghép theo `docs/nghien-cuu-gop-tim-kiem-bo-quy-tac.md` mục 2 (đã thử: lõi 520/520, trợ lý 358, build đạt) |
| 0.3 | `FolderReader.cs` | Giữ `SharedStrings` + `SheetRows` của nhánh thử; đưa xử lý ô ngày / ô gộp của kho vào `SheetRows`; `ReadXlsxRows` (chỉ mục) cũng đổi ngày. **Test mới:** Excel có ô ngày → đọc, gửi file và chỉ mục đều ra `dd/MM/yyyy` |
| 0.4 | `ChatController.Folder.cs` | `_attachedTools?.NewTurn()` đứng trước lệnh thoát sớm theo cổng. **Test mới** cho thứ tự này nếu tách được phần lõi; không thì ghi vào checklist thử thật |
| 0.5 | Cờ và số phiên bản | `FolderTrialOn` mặc định `false`; 8 file về `0.9.16`; `npm test` (test phiên bản) phải đạt |
| 0.6 | Tài liệu | Đổi mục S1–S16 của nhánh thử thành U; viết lại R8 / R12 theo mô hình dự án; bảng file khung chat `docs/ux-autocad.md` §15 thêm các file mới của nhánh thử nếu thiếu |
| 0.7 | Rà phần git tự gộp | Đọc diff của 6 file rủi ro nhất: `ChatStore.cs`, `FolderTools.cs`, `ChatController.Ipc.cs`, `ChatControl.Folder.cs`, `protocol.ts`, `build.yml`. Tìm hàm bị nhân đôi, nhánh rẽ tool bị mất, bước CI bị rơi (đọc PDF net48) |
| **Cổng G0** | CI xanh đủ: lõi, UI, 3 bản build, đọc PDF net48, bộ cài | Báo cậu + thread Deploy Product + thread Tìm kiếm & Bộ quy tắc (nhánh + commit) |

### G1 — Đọc bản vẽ trong thư mục, sinh hồ sơ (ước ~3 giờ + 1 CI)
| # | Việc | Chi tiết |
| --- | --- | --- |
| 1.1 | `Core/CadProfile.cs` (mới, không phụ thuộc AutoCAD) | Nhận danh sách đối tượng trung tính (loại, layer, màu, điểm, chữ, cao chữ, tên block) + bảng layer / style; trả hồ sơ: đơn vị, phạm vi, layer (màu, nét, số đối tượng, loại chủ yếu), chiều cao chữ và số lần, dim style, block và số lần chèn, chữ tiêu biểu theo layer, đường dài nhất theo layer, số proxy. Có giới hạn kích thước kết quả |
| 1.2 | Test lõi `CadProfileTests` | Dữ liệu dựng tay: đếm đúng, xếp hạng đúng, cắt đúng giới hạn, đơn vị, bản vẽ rỗng, tọa độ lớn (VN-2000) |
| 1.3 | `Drawing/FolderCadTools.cs` (mới) | Mở DWG / DXF bằng database phụ chỉ đọc (cách `import_file` đang dùng), **không chèn, không ghi**; duyệt model space thành đối tượng trung tính; giới hạn số đối tượng và thời gian, quá thì trả phần đã đọc kèm ghi chú |
| 1.4 | Hai tool | `folder_cad_profile(path)` và `folder_cad_entities(path, layers?, types?, window?, limit?)`. Đường dẫn ảo của dự án, đi qua kiểm đường dẫn + phạm vi tick + cổng + số lần đọc mỗi lượt như `folder_read`. `folder_list` hiện loại `cad` |
| 1.5 | Trợ lý | Khai báo 2 tool trong `agent/src/tools/folder.ts` (chỉ khi đoạn chat có dự án, nạp qua ToolSearch), nhãn dữ liệu, dòng thao tác *"Phân tích bản vẽ — tên file"*; test trợ lý |
| 1.6 | Tự kiểm tra trên máy thật | Thêm một mục vào lệnh `CLAUDECHATSELFTEST`: tự tạo một DWG nhỏ trong thư mục tạm, đọc lại bằng 1.3, so số đối tượng. **Đây là cách duy nhất kiểm phần đọc DWG**, vì CI không có AutoCAD |
| **Cổng G1** | CI xanh | Báo cậu. Lúc này đã dùng được: *"Đọc file X.dwg"* trả hồ sơ dạng chữ trong chat |

### G2 — Hồ sơ thành chuẩn của dự án (ước ~3 giờ + 1 CI)
Bản vẽ gốc cho ra hai loại chuẩn, đi vào hai chỗ đã có máy ép:

| Loại | Ví dụ | Đi vào | Máy ép bằng |
| --- | --- | --- | --- |
| Chuẩn trình bày | Bảng layer (màu, nét), chiều cao chữ, dim | **Chuẩn dự án** (mới): `standard.md` trong thư mục dự án, định dạng bảng mà `DrawingStandard.Parse` đọc được | Công cụ vẽ từ chối layer ngoài bảng; chữ tự lấy chiều cao; Tự kiểm (có sẵn) |
| Quy tắc đo được | Bán kính hố ga, bề rộng vỉa hè, cao chữ theo layer | **Bộ quy tắc của dự án** (`RuleSet`), nguồn ghi `HaTang.dwg · layer …` | `RuleCheck` sau lượt và nút Kiểm tra bản vẽ (có sẵn) |

| # | Việc | Chi tiết |
| --- | --- | --- |
| 2.1 | `Core/ProjectStandard.cs` (mới) + test | Hồ sơ → Markdown bảng layer / bảng chữ; lưu / đọc `standard.md` của dự án; gộp với chuẩn của skill theo thứ tự ở mục 2.2 (skill và giá trị khách chốt trong chat thắng) |
| 2.2 | Nối vào lượt chat | Chỗ nạp chuẩn của lượt (`LoadStandard` trong `ChatController.TurnHost.cs`, gọi ở `ChatController.Sending.cs`): thêm chuẩn dự án làm lớp nền. Cần mở `ChatController.TurnHost.cs` (file khung chat chưa mở) |
| 2.3 | So lệch | `Core`: so chuẩn rút từ bản vẽ với skill + bộ quy tắc đang bật → danh sách lệch (layer khác màu / nét, chữ khác chiều cao, số khác quy tắc). Test lõi |
| 2.4 | Thẻ hồ sơ | Thẻ trong khung chat: tóm tắt, chỗ lệch, nút **Dùng làm chuẩn dự án**, **Thêm vào bộ quy tắc** (mở bảng duyệt `RuleReviewWindow` có sẵn), **Bỏ qua**. Dùng lại khung thẻ chung trong `ChatControl.Skills.cs` (file khung chat chưa mở) |
| 2.5 | Tool `propose_cad_standard` | Claude gửi hồ sơ đã diễn giải (layer nào dùng cho gì) để hiện thẻ 2.4; plugin chỉ nhận layer / số có thật trong hồ sơ máy đọc (Claude không bịa được layer) |
| 2.6 | Hướng dẫn hệ thống | Đoạn ngắn "Dựng từ bản vẽ gốc": đọc hồ sơ trước, không sửa nền, hỏi thông số thiết kế còn thiếu thay vì tự đặt. Kiểm ngân sách token của prompt (test `promptSize`) |
| **Cổng G2** | CI xanh, có test UI thẻ hồ sơ | Báo cậu |

### G3 — Gắn nền và bám sát (ước ~4 giờ + 1–2 CI; rủi ro cao nhất)
| # | Việc | Chi tiết |
| --- | --- | --- |
| 3.1 | `attach_xref` từ dự án | Nhận đường dẫn ảo trong dự án (kiểm như `folder_read`); overlay tại 0,0; tỷ lệ theo đơn vị hai file; layer nền khóa + làm mờ. Hàm đổi đơn vị đặt ở `Core` + test |
| 3.2 | Đọc trong nền | `list_entities` / `get_entity` thêm `xref: "<tên>"`: duyệt định nghĩa block của xref, đổi tọa độ theo phép biến đổi của tham chiếu. Phép biến đổi (dời, xoay, tỷ lệ) ở `Core` + test |
| 3.3 | Bắt điểm trong nền | `get_snap_points` và cú pháp `{"snap": …}` nhận đối tượng trong nền (định danh `tên-xref|handle`). Đụng `SnapRules` / `SnapTools` |
| 3.4 | Hai mã Tự kiểm | `OUT_OF_BASE`: đối tượng mới nằm ngoài phạm vi nền quá ngưỡng (cảnh báo). `ON_BASE_LAYER`: đối tượng mới nằm trên layer của nền (lỗi). Lõi trong `VerifyRules` + test |
| 3.5 | An toàn nền | Không bind / detach nếu khách không yêu cầu; file nguồn không bao giờ bị ghi |
| 3.6 | Tự kiểm tra trên máy thật | Thêm mục vào `CLAUDECHATSELFTEST`: gắn DWG tạm làm nền, đọc một điểm trong nền, so tọa độ |
| **Cổng G3** | CI xanh | Báo cậu |

### G4 — Tài liệu và bàn giao (ước ~1 giờ + 1 CI nếu có sửa code)
- `bo-cai/README.md`: mục tính năng viết lại theo mô hình dự án + bản vẽ gốc.
- `docs/checklist-thu-that.md`: mục mới **V. Bản vẽ gốc** theo tiêu chí ở mục 5; sửa R theo dự án.
- `docs/test-log.md`, `docs/ux-autocad.md` §15 (file mới), cập nhật trạng thái các file kế hoạch.
- Báo cáo luồng chính; báo thread Deploy Product nhánh + commit để đưa vào kho; báo thread Tìm kiếm & Bộ quy tắc rằng
  nhánh của họ đã được gộp vào đây (tránh làm trùng).

**Tổng ước:** ~12–13 giờ làm của thread + 5–7 lần CI (mỗi lần ~25 phút chờ). Có thể dừng sau bất kỳ cổng nào.

## 4. File sẽ đụng
- **Mới:** `Core/CadProfile.cs`, `Core/ProjectStandard.cs`, `Drawing/FolderCadTools.cs`, test tương ứng; có thể thêm
  `ChatController.Base.cs` / `UI/ChatControl.Base.cs` cho thẻ hồ sơ để không phình file cũ.
- **Sửa (xung đột G0):** `Core/FolderReader.cs`, `ChatController.Folder.cs`, `ChatController.Sending.cs`, `UI/ChatControl.cs`,
  `ClaudeCAD.Core.Tests.csproj`, `docs/checklist-thu-that.md`, `docs/test-log.md`.
- **Sửa (tính năng mới):** `Core/FolderTools.cs`, `Drawing/XrefTools.cs`, `QueryTools.cs`, `SnapTools.cs`, `Core/SnapRules.cs`,
  `Core/VerifyRules.cs`, `Drawing/VerifyTools.cs`, `SelfTest.cs`, `agent/src/tools/folder.ts`, `advanced.ts`, `query.ts`,
  `snap.ts`, `agent/src/agent/systemPrompt.ts`.
- **File khung chat cần mở thêm** (theo `docs/ux-autocad.md` §15, xin phép một lần): `ChatController.TurnHost.cs` (nạp
  chuẩn của lượt), `ChatControl.Skills.cs` (khung thẻ chung), `ChatController.SelfTest.cs` (mục tự kiểm tra mới), và các
  file nhánh thử đã thêm (`ChatController.Rules.cs`).
- **Không đụng:** `installer/ClaudeCAD.iss`, `installer/acad-check.ps1`, `activation/`, quyền Read / Glob / Grep trong
  `agent/src/agent/session.ts`.

## 5. Tiêu chí xong (thử trên AutoCAD thật, sau khi có bộ cài thử)
1. Tạo dự án 2 thư mục; đoạn chat mới vẫn còn dự án. 2. Tìm không dấu ra đúng điều khoản; Excel có ô ngày hiện ngày.
3. Máy tắt tính năng: không có 📁, nhưng kéo thả file vào chat vẫn đọc được qua nhiều lượt. 4. *"Đọc file X.dwg"*: thẻ hồ sơ
đúng số layer, đơn vị, phạm vi; file gốc không đổi ngày sửa. 5. Dùng làm chuẩn dự án: vẽ layer ngoài bảng bị từ chối, chữ
đúng chiều cao. 6. Có bộ quy tắc lệch với bản vẽ gốc: thẻ liệt kê chỗ lệch. 7. *"Dựng … theo file gốc"*: nền đúng tọa độ, nét
mới trùng điểm đầu / cuối nét gốc (đo sai lệch 0). 8. Hai file khác đơn vị: nền đúng kích thước. 9. Vẽ ra ngoài nền / lên layer
nền: Tự kiểm báo. 10. Nền không bị sửa, không bị bind. 11. `CLAUDECHATSELFTEST` qua hai mục mới. 12. DWG 50 MB: đọc xong hoặc
báo rõ đã cắt. 13. Tắt tính năng giữa chừng: mọi tool mới bị từ chối.

## 6. Rủi ro và cách giảm
| Rủi ro | Mức | Giảm bằng |
| --- | --- | --- |
| Không có AutoCAD để chạy: phần đọc DWG, xref, bắt điểm trong nền chỉ biên dịch được, chưa chạy lần nào | **Cao** | Tách tối đa logic sang `Core` có test; phần AutoCAD mỏng; mục `CLAUDECHATSELFTEST` để cậu kiểm bằng một lệnh; mọi lỗi đọc DWG trả thông báo, không làm sập AutoCAD |
| Bốn khối chưa thử thật chồng nhau (Thư mục, Gửi file, Tìm kiếm & Bộ quy tắc, Bản vẽ gốc) | **Cao** | Dừng được sau mỗi cổng; đề xuất ra bản thử sau G0 hoặc G1 để thử song song khi tớ làm tiếp |
| Git tự gộp 30+ file có lỗi hành vi mà test không bắt | Trung bình | Việc 0.7 rà tay 6 file; test UI; checklist |
| Bắt điểm trong xref lồng nhau, xref xoay / tỷ lệ | Trung bình | Chỉ hỗ trợ xref một cấp ở đợt này, báo rõ khi gặp lồng |
| DWG lớn làm treo AutoCAD khi đọc (API phải chạy luồng chính) | Trung bình | Giới hạn số đối tượng + thời gian, 100 MB, trả phần đã đọc |
| Claude diễn giải sai bản vẽ gốc | Trung bình | Bước khách duyệt; plugin chỉ nhận layer / số có thật trong hồ sơ máy đọc |
| Prompt hệ thống dài thêm, tốn token mỗi lượt | Thấp | Tool mới nạp qua ToolSearch; đoạn hướng dẫn ≤ ~80 token; test `promptSize` |
| Thread Tìm kiếm & Bộ quy tắc tiếp tục sửa nhánh của họ song song | Trung bình | Báo họ ngay sau G0; sửa tiếp thì làm trên nhánh này hoặc tớ gộp thêm |

## 7. Giới hạn nói trước
- "Tuân thủ hoàn toàn" = máy ép được layer, màu / nét, chiều cao chữ, dim, hở nét, phạm vi nền, và quy tắc đo trên **một
  đối tượng** (rộng, dài, bán kính, đường kính, diện tích, cao chữ). Quy tắc cần hiểu không gian (bề rộng hành lang, độ
  dốc, cao độ mặt cắt) vẫn chỉ nhắc Claude. Plugin phát hiện và báo, không chặn Claude vẽ sai từ đầu.
- Không đọc đối tượng proxy / Civil 3D, file có mật khẩu, file hỏng; xref lồng nhau chỉ một cấp.
- Không làm trong kế hoạch này: OCR PDF scan, `.doc` / `.xls` cũ, tự động thiết kế MEP / kết cấu không có chỉ dẫn (cần skill
  quy tắc thiết kế của công ty).
- Thử thật do cậu làm; tớ không có cách nào chạy AutoCAD.

## 8. Báo cáo và dừng
- Sau mỗi cổng: báo cậu 3–6 dòng (việc xong, commit, CI, việc kế) + push noti; báo luồng chính ở G0 và G4.
- Dừng và hỏi cậu khi: CI đỏ quá 2 lần sửa không rõ nguyên nhân; phải đổi quyết định ở mục 2; phải đụng file ở dòng "Không
  đụng"; phát hiện lỗi trong code của thread khác mà sửa là đổi hành vi của họ.

## 9. Đã làm (19/12/2026)

| Cổng | Commit | CI Windows (`truongbk/agent-to-autocad-ci`) | Ghi chú |
| --- | --- | --- | --- |
| G0 Khớp code | @48c821e | run 50462155377 xanh | 7 xung đột; `FolderTrialOn` tắt mặc định; 0.9.16; installer / activation không đổi |
| G1 Đọc bản vẽ | @b0f42a0 | run 50464139872 xanh | `folder_cad_profile`, `folder_cad_entities`; phạm vi bỏ điểm chèn xref (lỗi test bắt được) |
| G2 Hồ sơ → chuẩn dự án | @24bbf5e | run 50465842642 xanh | `folder_cad_standard` + thẻ duyệt; `standard.md` của dự án nạp sau skill; không cần sửa `ChatController.TurnHost.cs`, `ChatControl.Skills.cs` |
| G3 Gắn nền, bám sát | @e5d94bf | run 50467833870 xanh | `attach_base_drawing`, `list_base_entities`, bắt điểm `NEN|handle`, Tự kiểm `OUT_OF_BASE`; bỏ `ON_BASE_LAYER` (AutoCAD không cho vẽ lên layer xref) |

Khác kế hoạch: `list_base_entities` luôn có (đọc được cả xref khách tự gắn), chỉ `attach_base_drawing` cần dự án. Chưa làm:
so bản vẽ gốc với quy tắc kích thước trong Bộ quy tắc (G2 chỉ so với skill); xref lồng nhau. CI repo chính bị GitHub chặn
vì thanh toán tài khoản Tieudao-dot: phải sửa trước khi phát hành. Chưa thử trên AutoCAD thật.

## 10. Phản hồi chờ làm (sổ việc)

Chỉ ghi lại; **không code, không build cho tới khi chủ dự án yêu cầu rõ ràng**. Trước khi làm: báo chi phí token.

### FB-1 (21/12/2026) — ĐÃ LÀM 21/12 (gộp trong FB-2; chờ thử trên AutoCAD thật). Gợi ý bước tiếp và thanh chức năng xếp ngang, cuộn ngang

Nguồn: ảnh khung chat bản thử 0.9.16.2 (chuyển từ thread QnA). Hiện các nút gợi ý bước tiếp, chip `📁 <thư mục> · N file ✕`,
nút `🔍 Tìm trong dự án ↗` xếp dọc mỗi thứ một dòng, chiếm khoảng nửa palette.

Yêu cầu:
1. Gợi ý bước tiếp thành một hàng ngang.
2. Chip thư mục, "Tìm trong dự án", chip đính kèm (ảnh / file / vùng chọn) gộp một hàng ngang; tổng tối đa 2 hàng.
3. Cuộn ngang khi thiếu chỗ: mũi tên `<` `>` hai đầu, chỉ hiện khi còn nội dung bị che phía đó; cuộn bằng lăn chuột
   (Shift + lăn hoặc lăn khi trỏ trên hàng) và kéo cảm ứng; không dùng thanh cuộn ngang mặc định của Windows.
4. Chữ dài trên chip gợi ý: một dòng, cắt "…", tooltip đủ câu.
5. Giữ chức năng: bấm gợi ý gửi đúng câu; ✕ bỏ thư mục; "Tìm trong dự án" mở như cũ.
6. Đúng theme sáng / tối AutoCAD, cùng cỡ chữ khung chat.

Tự kiểm: (1) ≥ 3 gợi ý nằm một hàng, chip thư mục + "Tìm trong dự án" một hàng khác; (2) thu hẹp palette hiện `>`, bấm
cuộn phải thì hiện `<`, về đầu thì `<` ẩn; (3) tooltip đủ câu khi chip bị cắt; (4) bấm gợi ý gửi đúng câu.

Ghi chú: gợi ý bước tiếp và chip đính kèm có từ trước tính năng Thư mục → đối chiếu thread Giao diện & UX
(`claude/ux-autocad`) tránh sửa lệch. Kích thước nút `<` `>`: thread đề xuất, chủ dự án duyệt.

### FB-2 (21/12/2026): thu gọn khung chat, dành chỗ cho vùng trò chuyện. ĐÃ LÀM 21/12 (chờ thử trên AutoCAD thật, checklist W)

Nguồn: ảnh khung chat bản thử 0.9.16.2. Palette hẹp: phía trên 4 dòng (trạng thái 2 dòng, thanh công cụ tự xuống dòng
thành 2 dòng) cộng thanh 📏 quy tắc; phía dưới 3 gợi ý + chip thư mục + "Tìm trong dự án", mỗi thứ một dòng. Vùng tin nhắn
chỉ còn vài dòng. Cậu đã chọn: phía dưới làm theo phương án A của FB-1; phía trên thu gọn; skill và quy tắc đang dùng hiện
thành dòng mờ ở đầu vùng trò chuyện, rê chuột mới hiện rõ. Cậu đã cho mở các file: ChatControl.Tools.cs, ChatControl.Folder.cs,
ChatControl.Attachments.cs, ChatControl.Parts.cs, ChatControl.Skills.cs (chỉ hàm `SetSkills`).

Kế hoạch (FB-1 gộp vào đây):

| # | Việc | File |
| --- | --- | --- |
| 1 | Viên gạch mới `HScrollRow`: một hàng ngang không xuống dòng, ẩn thanh cuộn Windows; mũi tên `‹` `›` ở hai đầu, chỉ hiện khi còn nội dung bị che phía đó; bấm thì cuộn khoảng 80% bề rộng; lăn chuột trên hàng (có hay không Shift) cuộn ngang; kéo cảm ứng (`PanningMode`). Hàng tự ẩn khi không có nội dung | `UI/HScrollRow.cs` (file mới) |
| 2 | **Dưới, hàng 1, gợi ý bước tiếp:** `_suggestions` đổi từ WrapPanel sang hàng ngang trong `HScrollRow`; mỗi gợi ý một dòng, cắt "…" ở khoảng 220 px, tooltip đủ câu; bấm gửi đúng câu, chuột phải đưa vào ô nhập (giữ như cũ) | `ChatControl.cs`, `ChatControl.Tools.cs` |
| 3 | **Dưới, hàng 2, chip:** `_chips` cũng thành hàng ngang cuộn được, gồm chip đối tượng chọn, layer, 📁 dự án ✕, 🔍 Tìm, **📏 quy tắc**, ảnh, file | `ChatControl.cs`, `ChatControl.Attachments.cs` |
| 4 | **Chip 📏 thay thanh quy tắc ở trên:** chữ "📏 PCCC · 7" (mờ khi đang tắt, "📏 Chưa có quy tắc" khi chưa có). Bấm mở menu: ☑ Bật quy tắc · Sửa… · Đổi bộ quy tắc ▸ · Kiểm tra bản vẽ. Bỏ thanh `_ruleBar`; giữ nguyên sự kiện cho bộ điều khiển và các hàm cho test (`RuleBarVisible`, `RuleBarText`, `ClickCheckDrawingForTest`) | `ChatControl.Folder.cs`, `ChatControl.cs` |
| 5 | **Trên, thu gọn còn 2 dòng một hàng:** dòng 1 là trạng thái một dòng (cắt "…") cùng ■ ⤓ ⊞ ⌄ ⚙; dòng "Lượt vừa rồi…" chuyển vào tooltip của dòng trạng thái. Dòng 2 là thanh công cụ (Tỷ lệ, ≡, ＋, ✦, ▷, ✎, ⟲, Sửa được) đặt trong `HScrollRow`, không xuống dòng; nút "🔓 Sửa được" rút còn biểu tượng 🔓, khi bật Chỉ xem vẫn hiện "🔒 Chỉ xem" cho dễ thấy. Hạn mức vẫn chỉ hiện khi có số | `ChatControl.cs`, `ChatControl.Tools.cs` |
| 6 | **Dòng mờ "đang dùng" ở đầu vùng trò chuyện:** một dòng mờ (khoảng 45%), ví dụ "✦ chuan-nha-pho, mep-ha-tang · 📏 PCCC dự án A (7)". Rê chuột thì rõ hẳn và xuống dòng hiện đủ danh sách; bấm phần skill mở bảng ✦. Ẩn khi không dùng skill hay quy tắc nào. Cập nhật mỗi khi bật / bỏ skill (gọi từ `SetSkills`) và đổi bộ quy tắc | `ChatControl.cs`, `ChatControl.Skills.cs` (1 dòng), `ChatControl.Folder.cs` |
| 7 | Chế độ thu gọn ⌄: hai hàng mới và dòng mờ ẩn / hiện đúng; sửa luôn lỗi cũ là khi mở rộng lại, hàng gợi ý trống vẫn chiếm chỗ | `ChatControl.Compact.cs` (cần hỏi mở) hoặc xử lý trong `HScrollRow` (tự ẩn khi trống) |
| 8 | Test: sửa `ImageLimitUiTests` (10 ảnh nằm một hàng cuộn được, thay cho xuống 2–3 dòng); `SearchRulesUiTests.RuleBarFollowsFeatureAndRuleSet` chạy với chip 📏; thêm test UI: mũi tên hiện / ẩn theo vị trí cuộn, tooltip gợi ý, dòng mờ cập nhật theo skill / quy tắc, tổng chiều cao phần trên + dưới ở bề rộng 360 px nhỏ hơn hẳn trước | `ClaudeCAD.UI.Tests` |
| 9 | Tài liệu: `docs/ux-autocad.md` (bố cục mới, thêm `HScrollRow.cs` vào bảng §15), `docs/checklist-thu-that.md` (bước tự kiểm của FB-1 và FB-2), `bo-cai/README.md`, `docs/test-log.md` | docs |

Kích thước nút `‹` `›` đề xuất: rộng 18 px, cao bằng chip (khoảng 22 px), chữ 12, nền chip, đặt đè lên mép hàng; cậu duyệt khi làm.

Chi phí ước tính: đọc từng đoạn của 6 file UI, viết khoảng 300–400 dòng; build net48 + net8; CI trên repo truongbk 1–2 lần
(khoảng 25 phút mỗi lần) cho UI test. Rủi ro: thread Giao diện & UX (`claude/ux-autocad`, đang lưu trữ) cũng sửa các file
này; khi làm phải đối chiếu nhánh đó trước để không sửa lệch nhau.

Đã làm (21/12, cậu báo "làm luôn"): đủ 9 bước. Khác kế hoạch: mũi tên ‹ › nằm đè hai đầu hàng, rộng 18 px, cao bằng hàng
(nền như thanh, viền một phía); bước 7 xử lý trong `HScrollRow` (hàng tự ẩn khi trống) nên không mở `ChatControl.Compact.cs`.
File: `UI/HScrollRow.cs`, `UI/ChatControl.Layout.cs` (mới), `ChatControl.cs`, `.Tools.cs`, `.Folder.cs`, `.Attachments.cs`
(1 dòng), `.Skills.cs` (1 dòng). Test: `LayoutUiTests` (6 test), sửa `ImageLimitUiTests` (10 ảnh một hàng cuộn được),
`FileAttachUiTests` (kiểu panel). Thử thật: checklist mục W.

### FB-20 (23/12/2026): tự nén phiên dài, không cần xác nhận. ĐÃ CODE 23/12 (chờ thử thật, checklist O)

Nguồn: thread QnA chuyển. Chi tiết: `docs/ke-hoach-giam-token-dot-4.md` §8. Trả lời popup đúng lúc đang nén cũng được giữ lại và gửi khi nén xong.

### FB-19 (23/12/2026): tự bật mọi bộ quy tắc của dự án, nhãn .doc / .dwg, tắt bớt bằng ô tích. ĐÃ CODE 23/12 (chờ thử thật, checklist AN)

Nguồn: thread QnA chuyển. Nguyên văn yêu cầu và tiêu chí: `docs/spec-tu-bat-bo-quy-tac.md`. **Đảo lại quy ước FB-4 R5** (gắn dự án thì không tự bật bộ nào). Hai bộ
trái nhau thì hỏi bằng popup trước khi vẽ (QnA đặt, cậu chưa chốt). Token ước (không phải số đo): 250.000–350.000; CI 1–2 lần.

### FB-18 (23/12/2026): rà soát thư mục tự đọc tiếp tới hết, không bắt nhắn "đọc tiếp". ĐÃ CODE 23/12 (chờ thử thật, checklist AM)

Nguồn: thread QnA chuyển (bên đó gọi là FB-17). Nguyên văn yêu cầu và tiêu chí: `docs/spec-ra-soat-tu-doc-tiep.md`. Tóm tắt: hết mức một lượt thì plugin tự gửi
lượt kế, tự nén khi ngữ cảnh gần đầy, thẻ tiến độ có nút Dừng, tối đa 20 lượt, chỉ báo file lỗi kỹ thuật kèm cách xử lý, báo xong một lần.
Token ước để làm (không phải số đo): 200.000–300.000; CI 1–2 lần. Khi dùng: 20 lượt là khoảng 8 triệu ký tự, có thể hết hạn mức tài khoản giữa chừng.

### FB-17 (23/12/2026): tab luồng chat, đóng tab thì nén và chuyển ngữ cảnh. Đợt 1 (tab) đã làm: mục 30; đợt 2 (nén và chuyển) chờ cậu yêu cầu

Nguồn: thread QnA chuyển (bên đó gọi là FB-16). Nguyên văn yêu cầu và tiêu chí: `docs/spec-tab-luong-chat.md`. Tóm tắt: nút ＋ mở luồng mới, tab cũ còn;
✕ hỏi *Nén và chuyển sang luồng khác* / *Xóa hẳn*; nén xong thì nối bản tóm tắt vào luồng nhận rồi xóa luồng gốc; bộ tab đi theo bản vẽ. Mỗi lúc vẫn chỉ
một luồng chạy. Trước khi code cần trình kế hoạch và token.

### FB-16 (22/12/2026): trang (layout) mới không gán máy in, chỉ in / xuất PDF khi cậu yêu cầu. ĐÃ CODE 22/12 (chờ thử thật, checklist AK)

Nguồn: thread QnA chuyển (bên đó gọi là FB-14). Kiểm lại code: `create_layout` chỉ gán `DWG To PDF.pc3` khi AI truyền khổ giấy hoặc máy in (không phải mọi
lần như QnA ghi); không truyền thì trang lấy máy in mặc định của AutoCAD, máy đó cũng có thể là PDF. Vì vậy phải đặt rõ None ở cả hai trường hợp.

| # | Kế hoạch |
| --- | --- |
| 1 | Tạo trang: đặt máy in = None; chỉ đặt khổ giấy khi cậu nói. Chép từ trang có sẵn (`copy_from`) thì giữ thiết lập của trang đó |
| 2 | Hướng dẫn cho CAD: tạo trang, sắp viewport, khung tên không phải yêu cầu in |
| 3 | Chốt ở plugin: tin của cậu không có ý in / xuất PDF thì `plot_pdf` bị từ chối, CAD hỏi bằng popup; cậu đồng ý mới in |
| 4 | Lúc in mới chọn `DWG To PDF.pc3` hoặc máy in cậu nói, báo đường dẫn file |
| 5 | Tạo trang xong ghi "Trang mới chưa gán máy in; bảo tớ khi cần in / xuất PDF" |

Cần thử thật: khổ giấy (A1, A3) đặt được khi máy in là None tới mức nào, vì danh sách khổ giấy của AutoCAD phụ thuộc máy in.
Token ước (không phải số đo): 80.000–120.000; CI 1 lần.

### FB-15 (22/12/2026): kiểm tra bản vẽ theo bộ quy tắc trước khi báo xong. ĐỢT 1 (22/12), ĐỢT 2, 3, 4 (23/12) ĐÃ CODE (chờ thử thật, checklist AI, AL, AR, AS); đợt 5 chờ duyệt

Nguồn: thread QnA chuyển. Nguyên văn: `docs/spec-kiem-tra-ban-ve.md`. Đã đối chiếu code: đang có dung sai 0,5 % (`RuleCheck.Tolerance`), sau lượt vẽ
chỉ kiểm phần vừa vẽ và chỉ quy tắc theo từng đối tượng, giới hạn 60 000 đối tượng, hook Tự kiểm tối đa 2 vòng sửa. Cần FB-14 trước.

| Đợt | Nội dung | Token ước (không phải số đo) |
| --- | --- | --- |
| 1 | Bỏ dung sai; kiểm đủ quy tắc trước khi báo xong; popup Sửa tất cả / Chọn từng cái / Giữ nguyên; kiểm lại; mây đỏ `CLAUDECAD-KIEMTRA` | 300.000–400.000 |
| 2 | Bảng khớp đối tượng với layer / block: AI đoán, popup xác nhận, lưu theo dự án | 250.000–350.000 |
| 3 | Block lồng nhau, xref, layout; kiểm khi in / lưu | 300.000–400.000 |
| 4 | Khoảng cách giữa đối tượng; mật độ theo diện tích | 250.000–350.000 |
| 5 | Đường đi thực / thoát nạn: rủi ro cao, cần bản vẽ thật của cậu | 400.000–600.000 |

Điểm cần kiểm khi làm: AutoCAD có cho hủy lệnh lưu từ popup không (đợt 3); kiểm cả bản vẽ trước mỗi lần báo xong có chậm không (đợt 1).

### FB-14 (22/12/2026): popup 2 phần cho mọi câu hỏi, xác nhận và thông báo làm xong. ĐÃ CODE 22/12 (chờ thử thật, checklist AH)

Nguồn: thread QnA chuyển (bên đó gọi là FB-12). Nguyên văn: `docs/spec-kiem-tra-ban-ve.md`. Dùng lại cửa sổ của FB-9 và FB-10: trên là giải thích
(cuộn được, có ⤢), dưới là câu hỏi + nút, luôn thấy. Popup làm xong chờ bấm Đóng hoặc Esc. Ba đề xuất QnA chưa hỏi cậu: gộp popup làm xong liên tiếp,
popup câu hỏi luôn nằm trên, ô tắt popup làm xong trong ⚙. Token ước: 200.000–300.000; CI 1–2 lần.

### FB-13 (22/12/2026): thêm bộ quy tắc từ file, dễ thấy cách gắn bộ quy tắc. ĐÃ CODE 22/12 (chờ thử thật, checklist AG)

Nguồn: thread QnA chuyển (bên đó gọi là FB-11). Hiện plugin chỉ nhận `<tên>.quytac.json` do chính nó tạo; file tiêu chuẩn Word / Excel / PDF cậu tự
đặt vào thư mục dự án không thành bộ quy tắc và plugin không nói rõ điều đó.

| # | Kế hoạch |
| --- | --- |
| 1 | Menu 📏 luôn có *Thêm bộ quy tắc từ file…*: chọn file trong dự án, CAD đọc trọn file đó, đề xuất bảng có dò câu gốc, cậu duyệt rồi Lưu |
| 2 | Excel đúng cột chuẩn (đối tượng, thông số, điều kiện, giá trị, đơn vị, layer): vào thẳng bảng duyệt, không tốn token; kèm file Excel mẫu |
| 3 | Mất `.quytac.json` mà còn bản xem `.md` / `.docx` plugin từng xuất: nhận lại, vẫn phải duyệt |
| 4 | Chưa có bộ nào: nói rõ nơi plugin tìm, 3 cách tạo bộ, nút *Quét lại thư mục* |
| 5 | Gắn dự án: thẻ "Dự án có N bộ quy tắc", mỗi bộ một nút *Dùng*; vẫn không tự bật. Đổi chữ menu thành *Chọn bộ quy tắc cho bản vẽ này…* |
| 6 | Bộ từ máy khác: ghi rõ lý do và nút *Xem lại và dùng* mở thẳng bảng duyệt |
| 7 | Test, hướng dẫn sử dụng, checklist |

Còn thiếu: cậu đang có loại file quy tắc gì (QnA đã hỏi); có file mẫu thật thì chỉnh bước 1, 2 sát hơn.
Chi phí ước (không phải số đo): 150.000–200.000 token; CI 1–2 lần.

### FB-12 (22/12/2026): LỖI, mở lại bản vẽ thì mất lịch sử chat, skill, dự án, bộ quy tắc. ĐÃ SỬA 22/12 (chờ thử thật, checklist AF)

Nguồn: thread QnA chuyển (bên đó gọi là FB-10). Đã kiểm lại trong code: trạng thái đoạn chat lưu theo đường dẫn bản vẽ; bản chưa lưu dùng khóa tạm
theo phiên AutoCAD, và không có chỗ nào đổi khóa khi Save / Save As. Vẽ trên Drawing1 rồi Save thành A.dwg thì mở lại A.dwg là trống. Lỗi có từ trước
tính năng Thư mục (cả ở `main`). Đóng / mở lại một bản đã có tên và không đổi chỗ thì theo code vẫn còn lịch sử, cần thử thật.

| # | Kế hoạch |
| --- | --- |
| 1 | Bắt sự kiện lưu xong của AutoCAD: lưu lần đầu thì chuyển hẳn trạng thái sang tên mới; Save As thì chép, bản cũ giữ nguyên. File đích đã có lịch sử riêng thì hỏi, không đè |
| 2 | Save As: hai bản không được dùng chung một phiên trí nhớ của AI (trả lời bên này lẫn sang bên kia); tách phiên cho bản mới |
| 3 | Mở file chưa có trạng thái mà có file cùng tên ở chỗ khác: thẻ hỏi *Dùng lịch sử đó* / *Bỏ qua*, không tự gắn (hai dự án có thể cùng có "mat-bang.dwg") |
| 4 | `Z:\` và `\\server\share` cùng một file thì cùng một khóa; vẫn đọc được trạng thái lưu theo khóa cũ |
| 5 | Chuyển kèm phiên bản bản vẽ (nút lịch sử phiên bản cũng lưu theo khóa này) |
| 6 | Ghi lịch sử lỗi: báo một dòng trong khung chat |
| 7 | Tìm lại các đoạn chat đã mất do lỗi này (lưu dưới khóa tạm): danh sách để cậu chọn gắn vào bản vẽ đang mở, nếu file còn trên máy |
| 8 | Test lõi, test UI, checklist |

Chi phí ước (không phải số đo): 120.000–180.000 token; CI 1–2 lần. File cần mở thêm sẽ hỏi khi bắt đầu.

### FB-11 (22/12/2026): mọi chữ người dùng thấy phải là tiếng Việt. ĐÃ LÀM phần plugin + trợ lý 22/12 (checklist AE); bộ cài: thread phát hành

Nguồn: thread QnA chuyển (bên đó gọi là FB-9; số này đã dùng cho cửa sổ lớn ⤢). QnA rà code, chưa chạy thử: còn 5 chỗ lọt tiếng Anh.

| # | Chỗ | Kế hoạch | Ai làm |
| --- | --- | --- | --- |
| 1 | Lỗi lệnh ở mục Thao tác | Dịch thẳng các câu lỗi sang tiếng Việt (AI đọc được); giữ nguyên mã lỗi; sửa test nào đang so câu tiếng Anh | thread này |
| 2 | Lỗi .NET / Windows ghép nguyên văn | Một hàm chung đổi theo loại lỗi (không có quyền, file đang mở, không tìm thấy, hết chỗ, mất mạng…), chi tiết gốc chỉ vào log | thread này |
| 3 | Lỗi phiên Claude / SDK | Thêm bản dịch lỗi hay gặp; lỗi lạ hiện câu chung kèm cách xử lý, chi tiết vào log | thread này |
| 4 | Bộ cài (`installer/ClaudeCAD.iss`) | Ngôn ngữ tiếng Việt cho Inno Setup, tên gỡ cài đặt | thread Gộp nhánh & phát hành (thread này không được sửa file đó) |
| 5 | "ClaudeCAD self-test", "ClaudeCAD — macro" | Sửa thẳng | thread này |
| 6 | Chặn tái phát | Test quét câu hiển thị không dấu tiếng Việt, có danh sách ngoại lệ (tên riêng, tên lệnh, đuôi file) | thread này |

Ngoài tầm plugin: SmartScreen, trang đăng nhập Claude, cảnh báo trình duyệt: chỉ bù bằng hướng dẫn.
Tự kiểm: vẽ lên layer khóa; mở file đang bị giữ / không có quyền; bộ cài; model không dùng được. Tất cả báo tiếng Việt.
Chi phí ước (không phải số đo): 150.000–200.000 token, phần lớn ở mục 1; CI một lần.

### FB-10 (22/12/2026): popup hỏi từng câu khi lượt dừng chờ người dùng. ĐÃ LÀM 22/12 (chờ thử thật, checklist AD)

Nguồn: thread QnA chuyển (bên đó gọi là FB-8; số này đã dùng cho việc rà soát mọi file). Làm sau FB-9 vì dùng chung cửa sổ.

Yêu cầu: lượt phải dừng chờ (xác nhận xóa / sửa nhiều, kế hoạch, hỏi thông số, trái quy tắc, hai điều khoản mâu thuẫn) thì mở popup trên AutoCAD,
không chặn bản vẽ, viền cam, icon ❓ / ⚠. Mỗi lần một câu, có "Câu 2/4"; tiêu đề, lý do dừng, nút lựa chọn (đề xuất đứng đầu), ô "Khác…", "Xem chi
tiết ⤢", "Xem trên bản vẽ". Trạng thái "⏸ Đang chờ cậu trả lời"; AutoCAD ở nền thì nháy taskbar / thông báo Windows; đóng popup thì khung chat còn thẻ
"Có 1 câu hỏi đang chờ". Trả lời trong popup như bấm trên thẻ, có ghi lịch sử. Câu hỏi bâng quơ cuối câu trả lời không mở popup.

Tự kiểm: xóa > 20 đối tượng có popup kèm số lượng; đóng rồi mở lại được từ thẻ; ba thông số hỏi lần lượt 1/3, 2/3, 3/3 rồi vẽ tiếp; AutoCAD ở nền có
báo; "cần gì thêm không?" không có popup.

| # | Kế hoạch | File |
| --- | --- | --- |
| 1 | Hàng đợi câu hỏi (thuần logic, test được): một câu mỗi lần, đếm n/m, hủy khi bấm Dừng / đổi bản vẽ / đổi đoạn chat | `Core/` mới |
| 2 | Popup dùng khung cửa sổ của FB-9 | mới |
| 3 | Nối 3 nguồn có sẵn: `request_confirmation`, `propose_plan`, thẻ trái quy tắc | điều khiển + các file thẻ |
| 4 | Công cụ mới `ask_user` cho CAD (1–4 câu, mỗi câu 2–4 lựa chọn): hiện CAD hỏi thông số bằng chữ thường nên plugin không biết là đang chờ. Dặn CAD dùng công cụ này khi thiếu thông số hoặc hai điều khoản mâu thuẫn | trợ lý + plugin |
| 5 | Trạng thái chờ, nháy taskbar, thẻ "đang chờ" | phần chính, thông báo Windows có sẵn |
| 6 | Test lõi, trợ lý, UI; tài liệu; CI | tests, docs |

Cần chốt khi làm: gõ trả lời ở ô nhập khi popup đang mở thì tính là trả lời câu đang hỏi (đề xuất).
Chi phí ước (không phải số đo), khi làm ngay sau FB-9: thêm khoảng 150.000–200.000 token; CI 1–2 lần. File khung chat cần mở thêm sẽ hỏi khi bắt đầu.

### FB-9 (22/12/2026): nút ⤢ mở thẻ trong cửa sổ lớn. ĐÃ LÀM 22/12 (chờ thử thật, checklist AC)

Nguồn: thread QnA chuyển (bên đó gọi là FB-7; số này đã dùng cho việc thêm loại file). Palette hẹp nên thẻ và bảng dài khó đọc.

Yêu cầu: thẻ kế hoạch, bộ quy tắc, chuẩn bản vẽ gốc, kết quả Kiểm tra bản vẽ, đề xuất skill, câu trả lời có bảng hoặc cao quá nửa khung chat có
icon ⤢. Bấm mở cửa sổ lớn: đổi kích thước, phóng toàn màn hình, bảng cuộn ngang / dọc, Ctrl + lăn hoặc A− / A+ đổi cỡ chữ, theo theme, copy được
chữ, đóng bằng ✕ / Esc, nhớ vị trí và kích thước. Nút hành động dùng được trong cửa sổ, hai nơi cập nhật cùng nhau. Không chặn AutoCAD; mỗi thẻ
một cửa sổ, bấm lại thì đưa lên trước.

| # | Kế hoạch | File |
| --- | --- | --- |
| 1 | Cửa sổ dùng chung `CardWindow` (không chặn AutoCAD, nhớ vị trí, cỡ chữ, theme) | mới |
| 2 | ⤢ cho thẻ: CHUYỂN chính thẻ đang có sang cửa sổ, chỗ cũ hiện dòng "Đang mở ở cửa sổ lớn"; đóng thì trả về. Chỉ có một thẻ thật nên nút bấm và trạng thái không thể lệch nhau, khác "hai nơi cùng hiện" ở yêu cầu 4 | mới + các file thẻ |
| 3 | Câu trả lời: dựng lại từ chữ gốc trong cửa sổ, bảng đủ cột có cuộn ngang; đang trả lời dở thì cập nhật theo | file câu trả lời |
| 4 | Bảng 📋 rà soát (FB-8) cũng có ⤢. Bảng duyệt quy tắc đã là cửa sổ riêng: chỉ thêm phóng to và cỡ chữ | file lịch sử, `RuleReviewWindow` |
| 5 | UI test (mở, bấm nút trong cửa sổ, đóng, một thẻ một cửa sổ, đổi theme), tài liệu, CI | tests, docs |

File khung chat cần cậu cho mở: ChatControl.AssistantView, .Skills, .History, .BaseDrawing, .Folder. Trước khi sửa phải đối chiếu nhánh `claude/ux-autocad`.
Chi phí ước (không phải số đo): khoảng 150.000–250.000 token, phần lớn là đọc các file khung chat; CI Windows 1–2 lần, khoảng 12 phút mỗi lần.

### FB-8 (22/12/2026): rà soát phải qua mọi file, không bỏ sót theo cảm tính. ĐÃ LÀM 22/12 (chờ thử thật, checklist AB)

Yêu cầu của cậu: đọc kỹ, bắt buộc xem hết file trong thư mục, file không xem / không xem được phải báo rõ lý do. Cậu chọn: đọc trọn khi rà
soát; câu tra cứu thì máy quét chữ mọi file. Chi tiết: mục 18.

### FB-7 (22/12/2026): mở rộng loại file đọc được. ĐỢT 1 ĐÃ LÀM 22/12 (chờ thử thật, checklist AA); đợt 2, 3 chờ cậu báo

Danh sách và phân đợt: `docs/nghien-cuu-duoi-file-xay-dung.md`. Chi tiết đã làm: mục 17.

### FB-6 (22/12/2026) — ĐÃ LÀM 22/12 (chờ thử thật, checklist Z). Đổi thứ tự ưu tiên: bộ quy tắc > bản vẽ gốc > câu chat > skill

Chuyển từ thread QnA; chủ dự án duyệt làm cả P1–P7 ngày 22/12. Chi tiết: mục 14.

## 11. Bộ quy tắc: cải tiến 21/12/2026 (FB-3). ĐÃ LÀM 21/12 (chờ thử trên AutoCAD thật, checklist mục X)

Cậu chọn (21/12): việc 1, 2, 3, 4, 5 trong bảng rà bộ quy tắc, và thêm **thư mục file quy tắc trong thư mục dự án**. Đã
chốt: plugin được ghi vào **đúng một thư mục con** của dự án (mọi file khác vẫn chỉ đọc); file trong đó là **bản xem** (máy
vẫn dùng dữ liệu gốc trong `%AppData%`, sửa trong bảng duyệt); xuất **cả .md, .docx, .pdf**.

| # | Việc | Chi tiết | File chính |
| --- | --- | --- | --- |
| Q1 | Quy tắc dự án thắng skill | Câu dặn AI kèm bộ quy tắc: cùng đối tượng + thông số thì theo quy tắc dự án, không theo chuẩn skill, và nói rõ chỗ lệch. Plugin tự so quy tắc "chữ cao" với bảng chữ theo tỷ lệ của skill (tỷ lệ in đang chọn); lệch thì gửi kèm dòng "Lệch skill: …" và hiện một thông báo | `agent/src/agent/content.ts`, `ChatController.Rules.cs`, mới `Core/RuleSkillConflicts.cs` |
| Q2 | Gợi ý layer dùng bảng layer chuẩn | *Gợi ý layer* trong bảng duyệt dùng thêm bảng layer chuẩn (skill + chuẩn từ bản vẽ gốc `standard.md`): tên layer → "dùng cho"; layer có trong chuẩn và có trong bản vẽ được xếp trước | `Core/RuleSet.cs` (`SuggestLayers`), `ChatController.Rules.cs` |
| Q3 | Bản vẽ gốc so với bộ quy tắc | Thẻ "Chuẩn từ bản vẽ gốc" thêm mục "Lệch bộ quy tắc": cỡ chữ trong bản vẽ gốc (đổi ra mm giấy theo tỷ lệ) trái quy tắc "chữ cao" của bộ đang bật | `Core/ProjectStandard.cs`, `ChatController.BaseDrawing.cs` |
| Q4 | Tự kiểm có mục bộ quy tắc | `CLAUDECHATSELFTEST` thêm: lưu / đọc bộ quy tắc trong thư mục tạm, kiểm một hình mẫu theo quy tắc, xuất 3 file rồi đọc lại (.docx bằng bộ đọc thư mục, .pdf bằng PdfPig, có chữ tiếng Việt) | `SelfTest.cs` |
| Q5 | Spec | `docs/spec.md` thêm mục "Bộ quy tắc dự án": chỗ lưu, trường, tạo / duyệt, vẽ, kiểm, quan hệ với skill và bản vẽ gốc, thư mục file quy tắc | docs |
| Q6 | **Thư mục file quy tắc** | Thư mục `Quy tắc ClaudeCAD` trong **thư mục đầu tiên** của dự án. Lần đầu lưu bộ quy tắc của dự án: hỏi cậu một lần (Đồng ý / Không, nhớ theo dự án). Mỗi lần *Lưu* trong bảng duyệt: ghi `<tên bộ>.md`, `.docx`, `.pdf` (tiêu đề, dự án, ngày, bảng quy tắc: đối tượng, thông số, điều kiện, giá trị, đơn vị, layer, loại, nguồn, chữ nguồn; dòng cuối "Bản xem do ClaudeCAD tạo, sửa trong bảng duyệt"). Đổi tên bộ thì xóa 3 file tên cũ; xóa bộ thì xóa 3 file của nó. **Chỉ ghi / xóa đúng các file plugin đã tạo** (ghi tên trong dữ liệu bộ quy tắc), không đụng file khác. Thư mục này không vào chỉ mục tìm / không cho AI đọc (tránh quy tắc lặp lại chính nó). Ghi lỗi (ổ mạng mất, chỉ đọc) thì bộ quy tắc vẫn lưu trong `%AppData%`, báo một dòng | mới `Core/RuleExport.cs` (md, docx tự viết bằng zip; pdf bằng PdfPig + phông Arial / Segoe UI của Windows), `ChatController.Rules.cs`, `Core/FolderReader.cs` (bỏ qua thư mục này) |
| Q7 | Tên bộ quy tắc sửa được, báo trùng | Ô tên trong bảng duyệt (đã có) kiểm khi *Lưu*: trùng tên bộ khác của dự án (không phân biệt hoa / dấu) hoặc trùng tên file sau khi bỏ ký tự cấm → dòng đỏ ngay dưới ô tên "Trùng tên với bộ "…" — sửa tên rồi Lưu", ô tên được chọn sẵn để gõ lại, không lưu | `UI/RuleReviewWindow.cs`, `ChatController.Rules.cs` |
| Q8 | Mở file từ khung chat | Menu chip 📏 thêm: *Mở thư mục quy tắc*, *Mở file quy tắc ▸ .docx / .pdf / .md* (mở bằng chương trình mặc định) | `UI/ChatControl.Folder.cs`, `ChatController.Rules.cs` |
| Q9 | Test + tài liệu | Lõi: xuất 3 dạng rồi đọc lại (tiếng Việt), đặt tên file an toàn, chỉ xóa file của mình, kiểm trùng tên, lệch skill, gợi ý layer theo chuẩn, lệch bản vẽ gốc. UI: dòng báo trùng tên. Trợ lý: câu ưu tiên. Checklist mục X, hướng dẫn sử dụng, bo-cai/README, ux-autocad | tests, docs |

Đổi nguyên tắc: tài liệu tính năng ghi rõ "Thư mục làm việc chỉ đọc, **trừ** thư mục `Quy tắc ClaudeCAD` do plugin tạo
khi cậu đồng ý". Rủi ro: PDF tiếng Việt cần phông có sẵn trên Windows (không có thì bỏ PDF, báo một dòng); thư mục dự án trên
ổ mạng / Drive có thể chậm hoặc chỉ đọc.

Chi phí ước tính: khoảng 900–1 200 dòng code + test, 3–4 giờ làm, CI trên repo truongbk 2 lần (khoảng 12 phút mỗi lần).

Đã làm (21/12, cậu báo "Bắt đầu FB-3"): đủ Q1–Q9. Thêm ngoài kế hoạch: sửa lỗi cũ trong gợi ý layer ("cửa" bỏ dấu trùng
"của" nằm trong danh sách từ thừa nên đối tượng "cửa …" không bao giờ được gợi ý layer cửa). Chưa làm: xóa bộ quy tắc (chưa có
nút xóa bộ trong plugin, nên chưa có đường xóa file theo bộ). File: mới `Core/RuleExport.cs`, `Core/RuleSkillConflicts.cs`;
`Core/RuleSet.cs`, `Core/WorkProject.cs`, `Core/ProjectStandard.cs`, `Core/FolderTools.cs`, `Core/FolderReader.cs`,
`ChatController.Rules.cs`, `ChatController.BaseDrawing.cs`, `ChatController.Sending.cs` (1 dòng), `UI/RuleReviewWindow.cs`,
`UI/ChatControl.Folder.cs`, `SelfTest.cs`, `agent/src/agent/content.ts`, `agent/src/ipc/protocol.ts`. Test: `RuleExportTests`
(17), `RulePriorityTests` (5), 2 UI test, 1 test trợ lý.

## 12. Bộ quy tắc lưu trong thư mục dự án (FB-4, 21/12/2026). ĐÃ LÀM 21/12 (chờ thử thật, checklist X)

Cậu yêu cầu (21/12): bộ quy tắc tạo xong phải lưu vào thư mục con của thư mục dự án (ý A); mở bản vẽ mới, gắn thư mục dự án
thì quy tắc tự được đọc vào nhưng **không tự áp dụng** cho bản vẽ, chỉ hiện thông báo các bộ quy tắc dự án đang có.

| # | Việc | Chi tiết |
| --- | --- | --- |
| R1 | Chỗ lưu chính = thư mục dự án | Mỗi bộ: `<thư mục đầu tiên>\Quy tắc ClaudeCAD\<tên bộ>.quytac.json` (dữ liệu máy đọc) + `.docx` / `.pdf` / `.md` (bản xem). Bỏ câu hỏi "có tạo thư mục không" của FB-3 |
| R2 | Đọc từ thư mục | Bộ quy tắc của dự án = các `*.quytac.json` trong thư mục `Quy tắc ClaudeCAD` của **mọi** thư mục dự án (thêm một thư mục đã có quy tắc là có luôn) + bản dự phòng trong `%AppData%`; trùng mã thì lấy bản sửa sau cùng. File lỗi / quá 1 MB bị bỏ qua, có ghi log. Nội dung chỉ là dữ liệu (đã làm sạch trước khi gửi CAD như hiện nay) |
| R3 | Dự phòng `%AppData%` | Mỗi lần Lưu ghi cả bản trong `%AppData%`. Thư mục dự án không ghi được (ổ mạng mất, chỉ đọc) thì vẫn lưu trên máy + báo; lần lưu sau ghi lại vào thư mục |
| R4 | Chuyển bộ cũ | Bộ quy tắc đang chỉ có trong `%AppData%` (tạo trước FB-4) tự được ghi sang thư mục dự án ở lần mở dự án đầu tiên |
| R5 | Không tự áp dụng khi gắn dự án | Gắn dự án vào đoạn chat chưa chọn bộ nào (bản vẽ mới, đoạn chat mới): **không** bật bộ nào. Hiện ghi chú trong khung chat: *"Dự án "X" có 2 bộ quy tắc: PCCC tầng hầm (7 quy tắc), Kết cấu (3). Chưa áp dụng cho bản vẽ này — bấm chip 📏 ▸ Đổi bộ quy tắc để chọn."* Đoạn chat cũ đã chọn bộ thì giữ nguyên. Vừa tạo / sửa bộ trong đoạn chat thì bật cho đoạn chat đó như hiện nay |
| R6 | Hai người sửa cùng bộ (thư mục dùng chung) | Bộ quy tắc ghi thêm giờ sửa + tên máy. Lưu mà file trong thư mục đã được sửa sau lúc cậu mở bảng duyệt thì hỏi: *"Bộ này vừa được sửa trên máy Y lúc …; lưu sẽ đè bản đó. Tiếp tục?"* |
| R7 | Test + tài liệu | Lõi: đọc từ nhiều thư mục, trùng mã lấy bản mới, file hỏng bị bỏ, dự phòng khi không ghi được, chuyển bộ cũ, phát hiện bị sửa trước. UI: ghi chú bộ quy tắc khi gắn dự án. Spec 8b, hướng dẫn, checklist X (sửa X1, X6; thêm bước mở bản vẽ mới / máy khác), bo-cai/README |

Chi phí ước tính: khoảng 500–700 dòng code + test, 2–3 giờ, CI trên repo truongbk 1–2 lần.

Đã làm (21/12, cậu báo "Bắt đầu FB-4"): đủ R1–R7. Bỏ câu hỏi "có tạo thư mục không" và cờ `rules_folder` của FB-3. File: mới
`Core/ProjectRules.cs`; `Core/RuleSet.cs` (giờ sửa + máy), `Core/RuleExport.cs`, `Core/WorkProject.cs`, `ChatController.Rules.cs`,
`ChatController.Folder.cs`. Test: `ProjectRulesTests` (8). Đoạn chat mới trên cùng bản vẽ vẫn giữ bộ đang chọn (chỉ bản vẽ mới /
gắn dự án mới là không tự áp dụng).

## 13. Mục lục tài liệu + bộ quy tắc từ chat (FB-5, 21/12/2026). ĐÃ LÀM 21/12 (chờ thử thật, checklist Y)

Cậu hỏi (21/12): sao không liệt kê được mục lục; nhờ CAD "check tài liệu, liệt kê quy tắc cần lưu ý" thì cơ chế thế nào. Hiện
CAD chỉ có `folder_list` / `folder_search` / `folder_read` (tối đa 30 lần mỗi lượt), không có mục lục; danh sách CAD viết
trong chat không thành bộ quy tắc. Cậu chọn làm cả A và B.

| # | Việc | Chi tiết |
| --- | --- | --- |
| A1 | Mục lục trong lõi | `FolderIndex.Outline(file)`: cây Chương / Mục / Phần / Phụ lục → Điều → tiêu đề đánh số (3.2.1) / tiêu đề Markdown (docx Heading), mỗi dòng: nhãn, tiêu đề ngắn, trang (PDF). Lấy từ chỉ mục có sẵn (không đọc lại file). File không có tiêu đề nào: báo "không có mục lục nhận được" + số trang / đoạn |
| A2 | Công cụ `folder_outline` cho CAD | `folder_outline(path?)`: một file → cây đầy đủ (tối đa ~300 dòng); không có path → mỗi file vài dòng cấp cao nhất. Chỉ đọc, theo phạm vi tick, chung giới hạn 30 lần. Câu dặn CAD: tài liệu dài thì xem mục lục trước rồi `folder_read` đúng trang / phần |
| A3 | Mục lục trong ô 🔍 Tìm | Bấm 🗂 cạnh tên file trong kết quả (hoặc ô tìm trống chọn file) → khung *Mục lục* thụt lề theo cấp; bấm một dòng → hiện đoạn đó, tích được để *Gửi cho CAD* / *Tạo quy tắc* như kết quả tìm |
| B1 | Công cụ `propose_rule_set` cho CAD | Sau khi đọc tài liệu, CAD gửi bảng quy tắc (cùng schema chặt như nút *Tạo quy tắc*: đối tượng, thông số, điều kiện, giá trị, đơn vị, loại, file nguồn + vị trí + câu gốc). Plugin kiểm lại từng dòng (đơn vị, số), **dò câu gốc trong file nguồn**: không thấy thì dòng có ⚠ "không thấy câu này trong file". Rồi mở **bảng duyệt** (tên bộ gợi ý, cậu sửa / xóa / chọn layer) → *Lưu* vào thư mục dự án như FB-4. Chưa Lưu thì không áp dụng. Không có dự án / tính năng tắt: công cụ từ chối |
| B2 | Câu dặn CAD | Khi người dùng nhờ liệt kê / lập quy tắc từ tài liệu: liệt kê trong chat kèm nguồn, rồi gọi `propose_rule_set` một lần (không tự lưu, không tự áp dụng); nói người dùng duyệt bảng |
| B3 | Test + tài liệu | Lõi: mục lục từ docx / pdf / md / văn bản QCVN mẫu, không tiêu đề, giới hạn dòng; kiểm dòng đề xuất + dò câu gốc. Trợ lý: hai công cụ mới (chỉ có khi có dự án, parity với plugin). UI: khung mục lục, bảng duyệt mở từ chat có ⚠. Hướng dẫn, checklist mục Y, spec 8b, bo-cai/README |

Chi phí ước tính: khoảng 700–900 dòng code + test, 3–4 giờ, CI trên repo truongbk 2 lần. Rủi ro: tài liệu trình bày tiêu đề lạ
(không "Điều", không đánh số) thì mục lục nghèo — cần file thật của cậu để chỉnh (đã ghi từ 16/12).

Đã làm (21/12, cậu báo "Bắt đầu FB-5"): đủ A1–A3, B1–B3. Thêm khi làm: dò câu gốc đòi **mọi con số** của câu phải có trong
file (CAD đổi "1,4 m" thành "1,2 m" là bị ⚠), không chỉ đếm từ. Giới hạn: `propose_rule_set` tối đa 2 lần mỗi lượt, 60 dòng.
File: mới `Core/DocOutline.cs` (+ `RuleSourceCheck`); `Core/FolderIndex.cs` (`Find`, `IndexAt`), `Core/FolderTools.cs`,
`UI/FolderSearchWindow.cs`, `UI/ToolLabels.cs`, `ChatController.Folder.cs`, `ChatController.Rules.cs`,
`agent/src/tools/folder.ts`, `agent/src/agent/systemPrompt.ts`. Test: `DocOutlineTests` (4), 2 test kịch bản, 1 UI test, test
trợ lý cập nhật danh sách công cụ.

## 14. Thứ tự ưu tiên mới (FB-6, 22/12/2026). ĐÃ LÀM 22/12 (chờ thử thật, checklist Z)

Hiện tại: câu chat → bộ quy tắc (thắng skill) → skill → chuẩn bản vẽ gốc (skill thắng). Cậu chốt thứ tự mới:
**1. Bộ quy tắc dự án** (đúng quy chuẩn trước hết) → **2. Chuẩn từ bản vẽ gốc** (layer, chữ, trình bày) → **3. Câu chat** (vẽ
gì, ở đâu, bao nhiêu) → **4. Skill** (lấp chỗ ba nguồn trên không nói, và để Tự kiểm). Câu chat trái quy tắc: **hỏi trước, chưa
vẽ**; mỗi lần trái là một lần hỏi.

| # | Việc | Chi tiết |
| --- | --- | --- |
| P1 | Chuẩn bản vẽ gốc thắng skill | Đảo `ProjectStandard.WithProject`: `standard.md` của dự án đè skill ở cùng layer / loại chữ, skill chỉ bổ sung chỗ thiếu; sau đó bộ quy tắc đè cả hai (`RuleSkillConflicts`, đã có). Thẻ "Chuẩn từ bản vẽ gốc" đổi chữ: phần lệch skill ghi "bản vẽ gốc thắng skill". Tự kiểm dùng chuẩn đã gộp theo thứ tự mới |
| P2 | Câu dặn AI | `systemPrompt` + phần kèm bộ quy tắc (`content.ts`): thứ tự 1→4; câu chat không tự đè bộ quy tắc / bản vẽ gốc; skill chỉ dùng khi ba nguồn trên không nói và để kiểm lại |
| P3 | **Chốt cứng phía plugin khi câu chat trái quy tắc** | Trước khi gửi tin: plugin dò trong câu chat cặp *đối tượng + thông số + số + đơn vị* khớp một quy tắc đo được đang bật (vd. "hành lang rộng 1,2 m" ↔ "hành lang · chiều rộng ≥ 1,4 m"). Trái thì **không gửi, không vẽ**; hiện thẻ: yêu cầu (1,2 m), quy tắc bị trái (tên bộ, đối tượng, thông số, ≥ 1,4 m), nguồn (file + điều khoản), 2 nút **Vẽ theo quy tắc** (gửi tin với số của quy tắc) / **Vẽ theo yêu cầu (trái quy tắc)** (gửi tin kèm dòng "người dùng chọn trái quy tắc … lần này"). Không nhớ lựa chọn cho lần sau |
| P4 | Lưới an toàn phía AI | Câu chat trái quy tắc mà plugin không dò được (cách nói lạ): AI được dặn gọi công cụ mới `confirm_rule_deviation` (yêu cầu, quy tắc, giá trị) → plugin hiện **cùng thẻ** và kết thúc lượt, chưa vẽ. Kiểm nhanh sau lượt + *Kiểm tra bản vẽ* vẫn báo vi phạm khi đã chọn trái |
| P5 | *(Đề xuất của QnA, cậu chưa chốt)* Hỏi tương tự khi câu chat trái **chuẩn bản vẽ gốc** | Ví dụ bản vẽ gốc chữ ghi chú 3,5 mm, câu chat "ghi chú cao 2,5": thẻ hỏi giống P3 (chỉ cỡ chữ + layer — phần máy đọc được) |
| P6 | Câu chung chung vẫn kéo quy tắc | Hiện quy tắc chỉ gửi khi câu có tên đối tượng / layer, nên "vẽ mặt bằng tầng 1" có thể không kèm quy tắc nào. Sửa: câu có ý vẽ / sửa mà không khớp quy tắc nào thì vẫn gửi các quy tắc đo được của bộ (tối đa 15, gọn) + danh sách đối tượng còn lại |
| P7 | Test + tài liệu | Lõi: thứ tự gộp chuẩn (bản vẽ gốc > skill, quy tắc > tất cả), dò câu chat trái quy tắc (m / cm / mm, dấu phẩy, "≥"/"tối thiểu", không trái thì không hỏi, câu không số thì không hỏi), P6. UI: thẻ 2 nút gửi đúng câu. Trợ lý: câu dặn + công cụ mới. Spec 8b, hướng dẫn, checklist mục Z (5 bước tự kiểm của QnA), bo-cai/README |

Chi phí ước tính: khoảng 800–1 100 dòng code + test, 3–5 giờ, CI trên repo truongbk 2 lần (P5 thêm khoảng 1 giờ). Rủi ro: dò
câu chat bằng quy luật chữ sẽ sót cách nói lạ (P4 đỡ phần này nhưng phụ thuộc AI tự gọi); cần câu chat thật của cậu để chỉnh.

## 15. Sửa theo rà code của luồng chính (22/12/2026): file quy tắc dùng chung

Luồng chính (cậu chọn "Gửi thread sửa"): từ FB-4, người khác có quyền ghi thư mục dùng chung sửa được bộ quy tắc đang bật ở máy
này và nội dung mới đi thẳng vào tin gửi AI mà người dùng máy này chưa xem. Cách chọn:
- **So băm nội dung** (tên + quy tắc, không tính giờ / máy / tên file) giữa bản trong thư mục và bản `%AppData%` (= bản máy này
  đã lưu / duyệt), thay cho chỉ so `updated_by`: máy khác lưu lại y nguyên thì không làm phiền; máy này chưa từng duyệt (bộ do máy
  khác tạo) cũng tính là cần xem lại. Lệch → `ReviewReason`: không gửi kèm, không kiểm; chip ⚠, thông báo một lần mỗi nội dung.
- **Duyệt = mở bảng duyệt rồi Lưu.** Không sửa gì thì chỉ chép bản thư mục làm bản đã duyệt trên máy (không ghi lại thư mục
  chung, không đổi giờ / máy của người kia). Chọn bộ chưa duyệt ở *Đổi bộ quy tắc* thì bảng duyệt mở ngay. *Xuất file* bị chặn
  khi bộ chưa duyệt (không ghi nội dung người khác dưới tên máy này).
- **Không ghi đè file không phải của bộ:** tên file đã có (file người dùng / bộ khác) → `<tên> (2)`, `(3)`….
- Tài liệu ghi rõ FB-4 ghi vào thư mục dự án không hỏi lần đầu.
Test: `ProjectRulesTests` +3 (máy khác sửa / chưa duyệt / chỉ đổi giờ; JSON hỏng / quá cỡ / bị xóa; không đè file trùng tên),
UI +1 (chip ⚠). Checklist X6e, X6f.

## 16. FB-6: đã làm và khác kế hoạch (22/12/2026)

Đủ P1–P7. Khác / rõ thêm so với mục 14:
- Bản vẽ gốc thắng theo từng ô: ô nào bản vẽ gốc không có (vd. lineweight) thì lấy của skill.
- Giá trị chốt trong chat (`set_chat_standard`) giờ đứng dưới bản vẽ gốc và bộ quy tắc; công cụ báo lại cho AI giá trị nào không áp.
- "Vẽ theo quy tắc" gửi nguyên câu của người dùng kèm lựa chọn, không sửa chữ trong câu.
- Khi AI tự hỏi (P4), mọi lệnh vẽ bị khóa tới hết lượt, không chỉ dặn AI dừng.
- Bộ dò chỉ nhận cụm rõ ràng: đối tượng khớp cả cụm (hoặc hai từ đầu của cụm từ ba từ), thông số đứng sát số, cùng một vế câu. Các
  cách nói khác để AI hỏi. Cỡ chữ < 20 hiểu là mm trên giấy, từ 20 trở lên là chiều cao trong bản vẽ (cần có tỷ lệ in).
- Bản vẽ gốc chỉ so được cỡ chữ và layer. Chuẩn bản vẽ gốc giờ được gửi kèm mỗi tin (tối đa 3 000 ký tự, khoảng 1 000 token ước).

## 17. FB-7 đợt 1: đã làm (22/12/2026)

- **Một bảng đuôi file duy nhất** `Core/DocFormats.cs`, dùng chung cho thư mục dự án, file đính kèm, ô Tìm và hộp chọn file.
- **Office:** `.xlsm` `.xltx` `.xltm`, `.docm` `.dotx` `.dotm` (macro không được mở hay chạy); `.pptx` `.pptm` `.ppsx` `.potx` (`Core/PptxText.cs`:
  tiêu đề, chữ, bảng, ghi chú người nói; ảnh và biểu đồ chỉ đếm). File có mật khẩu: báo rõ.
- **`.rtf`** (`Core/RtfText.cs`, kể cả phông tiếng Việt cũ bảng mã 1258), **`.html` `.htm`** (`Core/HtmlText.cs`, không tải gì từ mạng).
- **File chữ của phần mềm (loại `data`):** `.e2k` `.$et` `.s2k` `.$2k` `.f2k` `.std` `.mgt` `.inp` `.xer` `.xml` `.geojson` `.kml` `.pnt` `.nez` `.ies` `.lin`
  `.pat` `.lsp` `.scr`. Đọc nguyên văn, chưa tóm tắt. File nhị phân trùng đuôi bị từ chối. Ô Tìm cắt theo dòng, tối đa 800 khúc mỗi file.
- **Bản vẽ:** `.dwt` `.dws` đọc như `.dwg` (`folder_cad_profile` / `folder_cad_entities`); gắn nền vẫn chỉ `.dwg`.
- **Loại không đọc được** (Revit, `.edb`, `.sdb`, `.doc`, `.xls`…): báo cách xuất sang loại đọc được.
- File trước đây bị bỏ qua trong chỉ mục tự được đọc lại khi loại file đổi.

Giới hạn: dung lượng giữ như cũ (đính kèm 7 MB, thư mục 20 MB, Word 10 MB, bản vẽ 100 MB). Chữ phông TCVN3 / VNI ra ký tự lạ như `.docx`
hiện nay. File `data` vẫn hiện trong danh sách chọn file của khung mục lục (không có mục lục để xem).

## 18. FB-8: rà soát mọi file (22/12/2026)

Trước đây: lời dặn AI là "chỉ đọc file cần thiết", mỗi lượt 30 lần đọc và 5 ảnh, chỉ thấy 300 file / 5 cấp, tìm chữ khi chưa xong chỉ mục chỉ
quét 60 file đầu; file ẩn / lỗi chỉ được đếm số. Nay:

| Việc | Cách làm |
| --- | --- |
| AI không chọn file | `folder_review`: plugin xếp thứ tự (tài liệu, số liệu, bản vẽ, ảnh) và phát nội dung từng phần cho tới hết |
| Không dừng giữa chừng | Hook kết thúc lượt chặn khi câu nhờ là rà soát mà chưa chạy, hoặc sổ còn file; quá 3 lần không tiến triển thì cho dừng và plugin tự báo file chưa đọc |
| Báo cáo không qua lời AI | Plugin hiện bảng từ sổ, có tên mọi file: đọc trọn · đọc thiếu phần nào · không xem được vì sao · chưa đọc tới |
| Không cắt ngầm | Excel đọc mọi sheet, PDF mọi trang (trang ảnh ghi số trang), Word / PowerPoint ghi số ảnh chưa xem, bản vẽ gửi mọi chữ |
| Đổi giữa chừng | File thêm / sửa trong lúc rà soát được đọc; file bị xóa được báo; file đang mở ở chương trình khác thử lại lượt sau |
| Mức đọc | 400.000 ký tự (ước 145.000 token) + 15 ảnh mỗi lượt; "đọc tiếp" đọc nốt, không đọc lại file cũ |
| Tra cứu | Chờ chỉ mục tối đa 25 giây rồi quét mọi file; trả đủ danh sách file có kết quả; plugin hiện file không quét được |
| Giới hạn liệt kê | 2.000 file, 12 cấp; vượt thì ghi rõ trong báo cáo |

Sửa kèm: PDF có 3 trang đầu là ảnh không còn bị coi nhầm là bản scan.

Giới hạn: máy bảo đảm mọi nội dung đều được ĐƯA cho AI, không bảo đảm AI hiểu đúng hết. Bản vẽ: đọc layer, block, mọi chữ, số liệu tổng hợp;
chưa xem hình từng đối tượng. Bấm Dừng giữa chừng thì không có bảng báo cáo. File đính kèm trong tin nhắn chỉ được dặn đọc hết, chưa có sổ.
Nhận ra câu "rà soát" bằng mẫu câu + lời dặn AI; cách nói lạ có thể lọt. Đoạn chat dài bị nén: AI có thể phải đọc lại (`restart`).

## 19. FB-9: cửa sổ lớn cho thẻ (22/12/2026)

- `UI/CardWindow.cs` (`CardWindow`, `WindowTools`), `UI/ChatControl.Expand.cs`, `Core/WindowPlacement.cs` (nhớ chỗ trong `%LocalAppData%\ClaudeCAD\windows.json`,
  luôn kéo về trong màn hình).
- ⤢ có ở: kế hoạch, bản nháp skill (cửa sổ hiện cả nội dung nháp), chuẩn bản vẽ gốc, trái quy tắc, xác nhận, kết quả Kiểm tra bản vẽ, thông báo trên
  500 ký tự (bảng rà soát 📋; trong khung chat thu còn khoảng 230 px, có cuộn), câu trả lời có bảng hoặc cao quá nửa vùng trò chuyện.
- Khung chat hiện gọn (40 vi phạm, 8 layer…), cửa sổ lớn hiện hết.
- Thẻ chuyển hẳn sang cửa sổ, chỗ cũ còn nút "đang mở ở cửa sổ lớn"; đóng thì về. Đổi đoạn chat / bản vẽ: cửa sổ tự đóng.
- Chữ trên thẻ không bôi đen được (như trước), có nút Copy cả nội dung; câu trả lời và bảng rà soát bôi đen được.
- Bảng duyệt quy tắc: thêm Ctrl + lăn đổi cỡ chữ, nhớ vị trí; không thêm Esc để khỏi mất phần đang sửa.
- Sửa kèm: nhãn "CLAUDE" còn sót trên câu trả lời đổi thành "CAD".

## 20. FB-10: popup hỏi khi lượt dừng chờ (22/12/2026)

- `UI/AskWindow.cs`, `UI/ChatControl.Ask.cs`, `Core/UserQuestions.cs`; công cụ mới `ask_user` (1–8 câu, mỗi câu tối đa 4 lựa chọn), tin `ask_request`.
- Nguồn popup: xác nhận, kế hoạch, trái quy tắc (nút trên popup bấm hộ nút của thẻ), `ask_user`. Chỉ hiện khi lượt đã dừng hẳn; bấm Dừng thì không hiện.
- `ask_user` khóa mọi lệnh tới hết lượt, như `confirm_rule_deviation`. Trả lời xong câu cuối mới gửi một tin "câu hỏi → trả lời".
- Không gán Enter cho nút nào và popup không giành bàn phím khi hiện, để gõ lệnh AutoCAD không thành "Đồng ý".
- Đóng popup: thanh "❓ Có 1 câu hỏi đang chờ" ở cuối vùng trò chuyện. Gõ trả lời ở ô nhập thì coi như đã trả lời, popup đóng; các câu đã
  bấm dở trong popup không được gửi kèm.
- AutoCAD ở nền: nháy taskbar; có thông báo Windows nếu đang bật Thông báo.
- Giới hạn: CAD phải gọi `ask_user` thì plugin mới biết là đang chờ; CAD hỏi bằng chữ thường thì không có popup. Đổi sang bản vẽ khác thì câu hỏi
  bị bỏ (như thẻ trước đây).

## 21. FB-11: mọi chữ người dùng thấy là tiếng Việt (22/12/2026)

- 252 câu lỗi lệnh dịch sang tiếng Việt; tên thông số trong nháy giữ nguyên để AI sửa đúng chỗ.
- `Core/ErrorText.cs`: lỗi .NET / Windows / AutoCAD thành câu tiếng Việt theo loại lỗi; câu gốc chỉ vào log. Mục Thao tác bỏ mã lỗi và tên lệnh nội bộ;
  câu nào còn sót tiếng Anh thì hiện câu theo mã lỗi.
- `agent/src/agent/errorText.ts`: lỗi phiên Claude / SDK / mạng, lỗi lạ có câu chung kèm cách xử lý.
- Test chặn tái phát: `agent/test/vietnamese.test.ts` quét câu ở chỗ hiển thị (theo từng dòng mã; câu viết tách nhiều dòng có thể lọt).
- Còn tiếng Anh có chủ ý, người dùng không thấy: lời dặn AI và ghi chú trong kết quả lệnh.
- Từ mượn giữ nguyên: layer, block, layout, macro, skill, Copy, handle.
- Bộ cài: đã chuyển thread Gộp nhánh & phát hành.

## 22. FB-12: trạng thái đoạn chat đi theo bản vẽ (22/12/2026)

- `Core/ChatKeys.cs` (khóa, chuyển / chép, tìm lại), `ChatController.DrawingKey.cs` (theo dõi lưu), `UI/ChatControl.OldChats.cs` (thẻ chọn).
- Lưu lần đầu: chuyển hẳn. Save As: chép, bản cũ giữ nguyên trạng thái lúc đó; bản mới tách phiên AI ở tin kế tiếp (`switch_session` có `fork`), AI vẫn nhớ
  phần trước. Lệnh SAVE ghi thêm một bản sao (tên bản vẽ đang mở không đổi) thì bản sao không có lịch sử, nhưng mở ra sẽ được hỏi nếu cùng tên file.
- File đích đã có lịch sử riêng: cất riêng, không đè, không hỏi giữa lúc lưu (khác kế hoạch); tìm lại bằng `CLAUDECHATHISTORY`.
- Mở file chưa có lịch sử: hỏi dùng đoạn chat của file cùng tên ở chỗ khác, hoặc của bản vẽ chưa lưu. Bỏ qua thì không hỏi lại bản vẽ đó.
- Lệnh mới `CLAUDECHATHISTORY`: tối đa 20 đoạn chat có thể tìm lại.
- Ổ ánh xạ và `\\server\share` cùng một khóa; dữ liệu khóa cũ tự đổi khi mở.
- Phiên bản bản vẽ (nút Phiên bản): đi theo khi file bị dời; Save As không chép (khác kế hoạch, tránh nhân đôi tới 10 file DWG), bản cũ vẫn giữ.
- Ghi lịch sử lỗi: báo một lần trong khung chat, và báo khi ghi lại được.
- Không xử lý: máy khác hoặc tài khoản Windows khác (lịch sử nằm trên từng máy).

## 23. FB-13: thêm bộ quy tắc từ file, thẻ chọn bộ (22/12/2026)

- `Core/RuleImport.cs` (đọc bảng, file mẫu, tìm bản xem mồ côi), `ChatController.RuleImport.cs`, `UI/ChatControl.RuleSets.cs` (mục menu, thẻ).
- File có bảng đúng cột (Excel, csv, bảng trong Word / Markdown): không gọi AI, vào bảng duyệt; Lưu mới thành bộ quy tắc. Cột bắt buộc: Đối tượng,
  Thông số, và Điều kiện hoặc Giá trị. Điều kiện viết gộp ("≥ 1,4 m", "từ 1 đến 2 m") hay tách cột đều được.
- Không đọc chắc số (thiếu đơn vị, đơn vị lạ, "1.200" không rõ 1200 hay 1,2, không rõ ≥ hay ≤): dòng đó thành ghi chú, giữ nguyên chữ, không đoán.
- File văn bản: điền sẵn câu nhờ CAD đọc vào ô nhập; người dùng bấm Gửi mới tốn token. File ngoài dự án hoặc trong `Quy tắc ClaudeCAD`: báo cần
  chép đi đâu. PDF scan: báo không đọc được.
- Gắn dự án: thẻ thay cho dòng ghi chú; vẫn không tự bật bộ nào. Bộ từ máy khác có nút *Xem lại và dùng* mở bảng duyệt.

## 24. FB-14: popup 2 phần, popup làm xong (22/12/2026)

- `UI/AskWindow.cs` (cửa sổ chung), `UI/ChatControl.Ask.cs` (câu hỏi), `UI/ChatControl.Done.cs` + `ChatController.Done.cs` (làm xong).
- Trên: giải thích, cuộn được. Dưới: câu hỏi + nút, luôn thấy (tối đa 65 % chiều cao). ⤢ phóng to cả popup nên nút vẫn thấy.
- Mọi thẻ cần trả lời đều có popup: xác nhận (kèm danh sách đối tượng theo loại và layer), kế hoạch, trái quy tắc, câu hỏi của CAD (`ask_user` có thêm
  `context`: bảng / trích dẫn), bản nháp skill, chuẩn từ bản vẽ gốc, dùng lại đoạn chat cũ. Ba loại cuối có *Để sau*. Nhiều câu cùng chờ thì hiện lần lượt.
- Làm xong: lượt có vẽ / xuất file, kiểm tra bản vẽ, lưu bộ quy tắc, chuẩn dự án, macro, file mẫu, báo cáo lỗi. Lượt chỉ hỏi đáp thì không hiện.
  Đứng yên tới khi Đóng / Esc; xong liên tiếp thì gộp; nút Hoàn tác tự mất khi bản vẽ có thay đổi khác; tắt được trong ⚙.
- Còn dùng hộp thoại Windows (chặn AutoCAD): hỏi ghi đè / xóa macro, ghi đè skill, lưu đè bộ quy tắc người khác vừa sửa.

## 25. FB-15 đợt 1: kiểm cả bản vẽ theo quy tắc trước khi báo xong (22/12/2026)

- `Core/RuleGate.cs` (phân loại, đánh dấu), `Core/UndoLedger.cs`, `ChatController.RuleGate.cs`, `Drawing/RuleMarker.cs`, `UI/ChatControl.Violations.cs`.
- So chặt: bỏ dung sai 0,5 %, chỉ làm tròn 1 mm / 1 mm². Riêng cỡ chữ in và yêu cầu có phần lẻ (12,5 mm) làm tròn 0,01 mm, vì làm tròn 1 mm sẽ
  cho chữ 2,6 mm đạt yêu cầu 3 mm.
- Lượt có vẽ: `verify_drawing` trả thêm `rules` (số vi phạm) để CAD không viết "xong"; hết lượt plugin tự kiểm lại cả không gian model. Còn vi phạm thì
  hỏi, chưa báo xong. Tách "Do lượt này" / "Đã có từ trước".
- Sửa: lượt 1 CAD nêu cách sửa bằng thẻ kế hoạch, lệnh vẽ bị khóa; bấm *Làm* thì lượt 2 sửa và tự kiểm, bị giữ lại tối đa 2 vòng. Còn sót thì hỏi lại.
- Giữ nguyên: nhớ theo đoạn chat (quy tắc + đối tượng + số đo), chỉ hỏi lại khi vi phạm đổi.
- Đánh dấu: mây đỏ + nhãn trên `CLAUDECAD-KIEMTRA`, không in, tối đa 200 chỗ; đánh dấu cũ bị xóa ở lệnh vẽ đầu tiên của lượt sau hoặc lần kiểm mới. Nằm
  ngoài nhóm hoàn tác của lượt nên **tự gõ U khi còn vi phạm thì lệnh U đầu chỉ bỏ đánh dấu**; nút *Hoàn tác lượt này* tự chạy đủ. *Chỉ xem*: không đánh dấu.
- Lượt dừng để hỏi, bị lỗi hoặc bấm Dừng thì chưa kiểm; lượt sau kiểm cả bản vẽ. Gửi tin mới ngay trong lúc đang kiểm thì lần kiểm đó bị bỏ.
- Chưa có (đợt sau): block lồng nhau, xref, layout, kiểm khi in / lưu, khớp đối tượng theo block.

## 26. FB-16: trang mới không gán máy in, chỉ in khi được yêu cầu (22/12/2026)

- `create_layout`: máy in = None. Có khổ giấy thì tìm khổ cùng kích thước trong danh sách của None; không có thì giữ khổ mặc định và báo CAD. Chép từ
  trang có sẵn thì giữ thiết lập của trang đó.
- `Core/PrintIntent.cs`: `plot_pdf` bị từ chối khi tin của lượt không yêu cầu in / xuất PDF rõ ràng; CAD phải hỏi bằng thẻ xác nhận. Đồng ý thẻ xác nhận
  hoặc kế hoạch có ghi rõ việc in thì được in. "Để in", "khung in", "đọc file PDF" không tính. Macro người dùng tự chạy thì không chặn.
- In mà không nói khổ: theo khổ của trang (trước đây luôn A3); không biết khổ hoặc trang đang xoay thì A3.
- `plot_pdf` chỉ ra file; chưa in được ra máy in giấy (có từ trước).

## 27. FB-15 đợt 2: đối tượng của quy tắc nằm ở layer / block nào (23/12/2026)

- `Core/ObjectMatch.cs`, `ChatController.ObjectMatch.cs`, `UI/ChatControl.ObjectMatch.cs`; loại câu hỏi mới `objects` của kênh `ask` (gửi tên layer / block và
  số lượng, không gửi hình).
- Hỏi khi: quy tắc đo được mà bản vẽ không có gì khớp, hoặc có layer / block mới tên gần với đối tượng. Quy tắc đã ghi layer và có đối tượng thì không hỏi.
- AI đoán, plugin bỏ tên không có trong bản vẽ; AI không trả lời được thì đoán theo tên. Không đoán được thì không hỏi, để ở nhóm "Không kiểm được — chưa xác
  định đối tượng"; tự chọn ở 📏 ▸ *Khớp đối tượng với layer / block…*.
- Popup từng đối tượng: *Đúng* / *Chọn lại* / *Không có trong bản vẽ*; thêm *Đúng hết … đề xuất còn lại* và *Để sau* (ngoài yêu cầu, để đỡ phải bấm nhiều).
- Lưu trong `.quytac.json` (`objects`, `seen_names`). Máy khác nhận bảng khớp mới thì phải xem lại bộ một lần như khi quy tắc bị sửa. "Không có trong bản vẽ"
  chỉ lưu theo đoạn chat của bản vẽ đó; quy tắc "phải có ít nhất" vẫn tính là thiếu.
- Block động lấy tên gốc. Bề rộng block vẫn là khung bao (block xoay chéo đo sai), thuộc tính / tham số động chưa đọc: để đợt 3.

## 28. FB-18: rà soát thư mục tự đọc tiếp tới hết (23/12/2026)

- `Core/ReviewRun.cs` (quyết chạy tiếp / dừng, ước tính), `ChatController.Review.cs`, `UI/ChatControl.Review.cs` (thẻ tiến độ + Dừng).
- Hết mức một lượt (400.000 ký tự, 15 ảnh, giữ nguyên) mà sổ còn file thì plugin tự gửi "[Plugin tự gửi] Đọc tiếp…". File đã đọc không phát lại.
- Trước lượt kế, hội thoại trên 500.000 token hoặc từ 45 ảnh thì tự nén; câu dặn nén giữ đủ ghi chú rà soát. Nén lỗi vẫn đọc tiếp.
- Dừng khi: bấm Dừng, lượt lỗi, hết hạn mức, CAD hỏi cậu, cậu nhắn tin khác, đổi bản vẽ, mất kết nối, lượt không đọc thêm được gì, đủ 20 lượt. Khi đó mới hiện
  bảng 📋 kèm lý do dừng; "đọc tiếp" đọc nốt. Hết sổ thì hiện bảng một lần và popup "Đã rà soát hết thư mục".
- File bị khóa được thử lại một lần cuối đợt rồi mới báo, kèm cách xử lý.
- Sổ rà soát nằm trong bộ nhớ: đóng AutoCAD giữa đợt thì lần sau đọc lại từ đầu (như trước).

## 29. FB-19: mọi bộ quy tắc của dự án tự bật (23/12/2026). Thay quy ước FB-4 R5

- `Core/RuleGroup.cs` (gộp các bộ đang bật, nhãn, chỗ trái nhau); `ChatStore.RulesOff` / `RuleChoices` thay `RuleSetId` / `RulesOn`.
- Lưu danh sách **tắt** thay vì danh sách bật (khác yêu cầu `rule_set_ids`): nhờ vậy bộ tạo sau tự bật ở mọi đoạn chat gắn dự án. Đoạn chat cũ: bộ từng tắt vẫn tắt,
  còn lại bật hết.
- Bộ chưa duyệt trên máy này không tự bật; quy tắc lẻ đang tắt vẫn tắt.
- Nhãn `.doc` / `.dwg`: ghi lúc tạo (`origin`) + suy từ nguồn của các quy tắc; bộ gõ tay không có nguồn thì không nhãn. Đổi nhãn không bắt duyệt lại.
- Nhiều bộ cùng bật: nguồn của mỗi quy tắc ghi thêm "bộ <tên> <nhãn>", nên popup, bảng kiểm, tin gửi AI đều nói rõ của bộ nào.
- Hai bộ **trái nhau** = không có giá trị nào thỏa cả hai (tường = 200 và = 220). Hỏi trước khi vẽ, nhớ theo đoạn chat, đổi ở chip 📏. Chưa chọn thì không kiểm chỗ đó.
  ≥ 1,2 m với ≥ 1,4 m không hỏi: áp cả hai nên số chặt hơn tự thắng.
- Cỡ chữ từ bản vẽ gốc: vào bộ `.dwg` riêng, không trộn vào bộ lấy từ tài liệu.
- Đoạn chat mới vẫn phải gắn lại dự án như trước; gắn xong là các bộ bật.

## 30. FB-17 đợt 1: nhiều đoạn chat (tab) trên một bản vẽ (23/12/2026)

- `Core/ChatTabs.cs`, `ChatController.Tabs.cs`, `UI/ChatControl.Tabs.cs`. Spec: `docs/spec-tab-luong-chat.md`. Chưa có: nén và chuyển ngữ cảnh khi đóng tab (đợt 2),
  chạy nhiều đoạn cùng lúc.
- Lưu: vẫn một file mỗi bản vẽ. Đoạn đang mở nằm ngoài cùng đúng định dạng cũ, các đoạn kia trong `other_tabs`. Save As, dời file, tìm lại đoạn chat dùng nguyên cơ chế FB-12;
  Save As tách phiên AI của mọi tab. Lần đầu bản vẽ có tab thứ hai thì file cũ được chép ra `….json.truoc-khi-co-tab`.
- Plugin bản cũ mở file này chỉ thấy đoạn đang mở, và khi lưu sẽ làm mất các tab kia.
- Theo bản vẽ (dùng chung mọi tab): ghi chú, Chỉ xem, vi phạm đã giữ nguyên, đối tượng xác nhận không có, phiên bản, ngăn xếp hoàn tác. Theo tab: lịch sử, phiên AI, skill, dự án,
  bộ quy tắc, phạm vi đọc, thông số đã chốt.
- Đang chạy, đang nén, đang hoàn tác: không cho chuyển / mở tab.
- Rời tab khi CAD đang chờ trả lời: thẻ và popup không giữ được, chỉ nhớ câu hỏi (dấu ⏸) và nhắc lại khi quay về.
- Tab khác đã sửa bản vẽ: tin kế tiếp ở tab này kèm `other_chat_changed` để CAD đọc lại.
- "Hoàn tác lượt này" còn dùng được khi quay lại tab nếu chưa có gì khác xảy ra trên bản vẽ. Nhờ CAD hoàn tác bằng lời thì tính theo lượt cuối của bản vẽ, kể cả lượt ở tab khác.

## 31. FB-22: xóa dự án (23/12/2026)

- Menu 📁: *Xóa dự án "…"…* và *Xóa dự án khác* (đủ mọi dự án, kể cả ngoài 15 dòng đầu của menu).
- Xóa thư mục riêng của dự án trong `%AppData%` (danh sách, bản dự phòng bộ quy tắc kèm bảng khớp, chuẩn từ bản vẽ gốc) và file chỉ mục của các thư mục không dự án nào khác dùng.
  Không đụng tài liệu, thư mục `Quy tắc ClaudeCAD`, từ điển viết tắt (dùng chung mọi dự án).
- Bộ quy tắc chưa có bản mới nhất trong thư mục dự án thì popup ghi tên và cảnh báo sẽ mất (ngoài yêu cầu).
- Gắn lại thư mục cũ vào dự án mới: các bộ trong `Quy tắc ClaudeCAD` phải duyệt lại một lần, vì dấu đã duyệt nằm trong dữ liệu riêng của dự án cũ.
- Đoạn chat ở bản vẽ khác giữ mã dự án cũ trong file nhưng không tìm thấy dự án nên coi như chưa gắn.

## 32. FB-15 đợt 3: block lồng nhau, nền, trang in; kiểm khi in / lưu (23/12/2026)

- `Drawing/DrawingReader.cs` (đọc mỗi block một lần), `Core/NestedShapes.cs` (suy ra từng chỗ chèn, đổi tọa độ, tính nơi chốn), `ChatController.RuleOutput.cs`.
- Thứ tự đọc: phần vẽ trực tiếp, trang in, trong block, nền sau cùng. Giới hạn 60.000 đối tượng cho cả phần mở lẫn phần suy ra; quá thì ghi "chỉ kiểm được N / M". Block tối đa 8 cấp.
- Layer 0 trong block theo layer chỗ chèn. Tên layer / block trong nền bỏ phần "TÊN-NỀN|" để khớp cùng bảng khớp. Block đã là một "cửa" thì nét bên trong không tính là cửa nữa.
- Vi phạm trong nền: chỉ báo; nhớ "giữ nguyên" theo vị trí vì handle trong nền đổi mỗi lần nạp lại.
- Trang in: chữ (cỡ giấy) và đếm; đếm chỉ dùng trang in khi Model không có đối tượng nào. Vi phạm trên trang in không vẽ mây đỏ.
- **Hủy lệnh lưu từ popup:** AutoCAD có cách chặn lệnh trước khi chạy, nhưng không kiểm chắc được trên Linux / CI và hỏng thì cậu tưởng đã lưu mà chưa. Cậu chọn 23/12: **tự lưu thì lưu
  ngay, báo sau**. CAD in PDF / lưu hộ thì hỏi trước. Tự in bằng lệnh PLOT / EXPORTPDF / PUBLISH cũng chỉ báo sau. Macro không kiểm.
- Chưa có: MINSERT (mảng block) chỉ tính một chỗ; block bị xoay lệch góc thì khung bao hơi lớn; chữ dim chưa kiểm.
- Cần thử thật: `BlockTransform` với block có gốc khác 0,0 (selftest có dòng kiểm), thời gian đọc bản vẽ lớn mỗi lượt / mỗi lần lưu, chuyển layout khi bấm vi phạm.

## 33. FB-15 đợt 4: khoảng cách giữa đối tượng, mật độ (23/12/2026)

- Quy tắc không thêm cột: đối tượng thứ hai đọc từ thông số ("khoảng cách tới **cửa thoát**", "diện tích mỗi cái trong **phòng ngủ**"); popup khớp hỏi cả hai.
- Khoảng cách: tới đối tượng gần nhất, đường thẳng, block lấy điểm chèn; tới tường thì đo vuông góc tới nét. "≤" bỏ qua hai cái chèn trùng chỗ. Chỉ có nét song song thì "khoảng cách" vẫn là
  khoảng thông thủy như trước.
- Mật độ = diện tích cho mỗi cái. "≤ 50 m2": cần ít nhất ⌈diện tích / 50⌉; "≥ 12 m2": tối đa ⌊diện tích / 12⌋, phòng nhỏ hơn vẫn được 1 cái. Thiết bị trong 300 mm ngoài nét phòng tính cho phòng đó
  (mức tớ đặt). Phòng lồng nhau: mỗi phòng đếm riêng.
- Diện tích polyline có cung nay tính cả phần cong (trước đây bỏ qua), nên quy tắc diện tích phòng cũng đúng hơn.
- Phòng không cần thiết bị (WC…) vẫn bị báo thiếu: chọn *Giữ nguyên*.

## 34. FB-23: popup cân đối với nội dung (23/12/2026)

- Cậu gặp: phần câu hỏi và đáp án chiếm gần hết popup, đọc không được kế hoạch. Nguyên nhân: cửa sổ cố định 560×460 và phần dưới được cao tới 65 %.
- `UI/SplitPanel.cs` (chia hai phần, thanh kéo), `UI/AskWindow.cs`, `WindowPlacement.SizeFor`. Áp cho mọi popup dùng AskWindow: câu hỏi, đã xong, trái quy tắc, hỏi trước khi xóa.
- Nội dung ngắn: rộng 560, cao vừa đủ. Dài (trên 460): rộng 860, cao tối đa 80 % vùng làm việc của màn hình chứa AutoCAD. Thiếu chỗ thì phần dưới tối đa 42 %, các lựa chọn tự cuộn; câu hỏi,
  ô "Khác…" và hàng nút luôn thấy. Câu hỏi trên khoảng 10 dòng thì tự cuộn.
- Nhớ: thanh kéo và cỡ chữ theo loại (câu hỏi / đã xong); kích thước chỉ nhớ khi cậu tự kéo, tách popup ngắn và dài. Kích thước nhớ từ bản cũ không dùng nữa.
- AutoCAD tự nhớ kích thước cửa sổ theo loại và áp lại lúc mở; đã tắt phần đó cho các cửa sổ tự nhớ lấy (cần thử thật).

## 35. FB-24: ô tick "Tự động làm" (23/12/2026)

Yêu cầu, cách làm và giới hạn: `docs/spec-tu-dong-lam.md`. Bỏ chốt hỏi khi xóa / sửa trên 20 đối tượng **chỉ khi tick**, chủ dự án xác nhận 23/12. Hàng nút bên trái ô nhập nay cuộn ngang khi khung
chat hẹp, để ô tick và nút Gửi không bị che.

## 36. FB-25: tên tab "số · việc" (23/12/2026)

- Yêu cầu từ thread QnA (chủ dự án chọn "Số + việc"). `Core/ChatTabs.cs` (Number, Topic, DraftName, CadName), `NameTab` trong `ChatController.Tabs.cs`, `ask` loại `title` ở trợ lý.
- Số cấp lúc tạo tab, lưu cùng số lớn nhất từng cấp nên không dùng lại, kể cả sau khi đóng AutoCAD. File cũ: đánh số theo thứ tự.
- CAD đặt tên ở một lời gọi nhỏ riêng, chạy song song với tin đầu; không được thì thử lại ở tin 2, 3 rồi thôi. Tên tối đa 20 ký tự, tab rộng tối đa 150 (trước 130).
- Tab có từ trước: dùng tên rút từ câu đầu; tab chưa quá 3 tin thì tin kế tiếp CAD đặt tên.
- Đặt tên theo bản tóm tắt nhận được khi "Nén và chuyển": chưa làm, vì chuyển ngữ cảnh thuộc FB-17 đợt 2 (chưa duyệt).

## 37. FB-26: giảm câu hỏi vặt (23/12/2026)

Bảng mức, cách làm, giới hạn: `docs/spec-muc-do-cau-hoi.md`.

## 38. Tìm lại đoạn chat khi file đổi tên ngoài AutoCAD (24/12/2026, FB-3 của `docs/feedback-0.9.18.md`)

- Đoạn chat lưu thêm mã nhận dạng trong DWG (FINGERPRINTGUID). Mở bản vẽ chưa có lịch sử mà trùng mã với một đoạn chat cũ thì hỏi, không tự gắn.
- File cũ không còn ở chỗ cũ (đổi tên): luôn hỏi. File cũ còn đó (bản sao): chỉ hỏi khi có tối đa 3 file trùng mã, vì nhiều hơn là các file tạo từ cùng một file mẫu.
- Đoạn chat từ bản trước chưa có mã: vẫn đọc bình thường, được ghi mã ở lần mở bản vẽ kế tiếp. Đổi tên file **trước** lần mở đó thì chưa nhận ra được; tìm bằng `CLAUDECHATHISTORY`.
- `CLAUDECHATHISTORY`: tối đa 20 đoạn có thể là của bản vẽ đang mở, rồi 20 đoạn gần đây của mọi bản vẽ khác.

## 39. Sửa theo lần thử 0.9.18 trên máy thật: FB-7, FB-8, FB-11, FB-12 của `docs/feedback-0.9.18.md` (24/12/2026)

- **FB-7:** số vi phạm ghi tách "của bản vẽ" và "trong bản vẽ nền" ở popup, dòng báo, menu kiểm tra và phần gửi CAD (`violations_left`, `in_attached_drawings`). Kèm theo: mỗi quy tắc liệt kê tối
  đa 50 chỗ của bản vẽ và 50 chỗ trong nền; trước đây chung 50, nền nhiều lỗi có thể che mất lỗi của bản vẽ.
- **FB-8:** chỉ hỏi dùng lại đoạn chat của bản chưa lưu khi nó mang đúng mã DWG của bản vẽ đang mở, và không quá 3 đoạn trùng mã. Đoạn chat cũ chưa có mã thì tìm bằng `CLAUDECHATHISTORY`.
- **FB-11:** bản vẽ chỉ được coi là đã có file khi tên có đủ đường dẫn. Đoạn chat từng bị khóa nhầm theo "drawing2.dwg" được coi là của bản chưa lưu, vẫn tìm lại được. Nguyên nhân AutoCAD báo
  "đã có tên" thì chưa tự tái hiện được.
- **FB-12:** thư mục quy tắc của plugin, file / thư mục ẩn, file chứa khóa, file tạm không tính vào số file rà soát; nêu tên ở mục "Bỏ qua theo quy định". Liên kết (shortcut / junction) và thư mục
  không mở được vẫn tính là không xem được.
