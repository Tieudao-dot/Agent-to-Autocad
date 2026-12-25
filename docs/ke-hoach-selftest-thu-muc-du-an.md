# Kế hoạch tự kiểm các tính năng quanh "Thư mục dự án" trên máy remote control

Ngày lập: 25/12/2026 · Thread: Feedback 0.9.18 · Nhánh: `claude/feedback-0.9.18` · Trạng thái: **CHỜ CHỦ DỰ ÁN DUYỆT, chưa chạy gì**.

Chủ dự án yêu cầu: "check lại các tính năng xung quanh thư mục dự án, lên plan để thực hiện selftest trên thiết bị được cấp làm remote control.
Lên plan selftest trước để tớ duyệt".

Nguồn rà soát: `docs/huong-dan-su-dung.md` mục 5.7b, `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`, mục lục `docs/checklist-thu-that.md`, code `main`
0.9.18 (`Core/Folder*`, `Core/Rule*`, `Core/WorkProject.cs`, `Core/FolderSwitch.cs`, `Drawing/FolderCadTools.cs`, `Drawing/BaseDrawingTools.cs`,
`Drawing/DrawingReader.cs`, `Drawing/RuleMarker.cs`), và dữ liệu plugin đang có trên máy (chỉ xem tên file, kích thước). Tớ chưa mở các file khung
chat (`ChatControl*.cs`, `ChatController*.cs`); kế hoạch này không cần mở chúng.

---

## 1. Các tính năng thuộc phạm vi

| Nhóm | Tính năng | Chạy ở đâu trong plugin |
| --- | --- | --- |
| Công tắc | Bật / tắt "Thư mục làm việc" theo máy (dòng có chữ ký, giữ 7 ngày) | `FolderSwitch`, `FolderGate` |
| Dự án | Tạo, thêm thư mục (tối đa 10), xóa; lưu ở `%AppData%\ClaudeCAD\projects` | `WorkProject`, `ProjectStore` |
| Đọc tài liệu | Word, Excel, PowerPoint, PDF có chữ, rtf, html, csv, txt, md, file chữ của phần mềm kỹ thuật; chặn file bí mật / ẩn / ngoài thư mục | `FolderReader`, `DocFormats`, `PdfText`… |
| Chỉ mục và tìm | Tìm không dấu, viết tắt, theo điều / khoản, tab "Theo từ khóa", mục lục file | `FolderIndex`, `FolderSearch`, `KeywordSearch`, `DocOutline` |
| Phạm vi | Đoạn chat chỉ đọc các thư mục / file đã tích | `FolderScope` |
| Rà soát | Đọc hết mọi file, tự chạy lượt kế, báo file không xem được | `FolderReview`, `ReviewRun` |
| Bộ quy tắc | Lập từ tìm kiếm / chat / file; bảng duyệt; lưu vào `Quy tắc ClaudeCAD`; máy khác sửa; trùng tên; hai bộ trái nhau; thứ tự ưu tiên | `RuleSet`, `ProjectRules`, `RuleExport`, `RuleImport`, `RuleGroup` |
| Yêu cầu trái quy tắc | Bắt câu nhờ vẽ trái quy tắc trước khi gửi; xác nhận lệch | `RequestConflicts`, `confirm_rule_deviation` |
| Kiểm bản vẽ | Đo trên Model, block lồng nhau, bản vẽ nền, chữ trên trang in; khoảng cách, mật độ; mây đánh dấu; khớp đối tượng với layer / block | `DrawingReader`, `RuleCheck`, `RuleGate`, `RuleMarker`, `ObjectMatch` |
| Bản vẽ gốc | Đọc DWG trong thư mục dự án (hồ sơ, đối tượng, chuẩn); gắn làm nền; bắt điểm trong nền | `FolderCadTools`, `CadProfile`, `ProjectStandard`, `BaseDrawingTools` |
| In / lưu | Hỏi lại khi in hoặc lưu mà còn vi phạm | `OutputGate`, `PrintIntent` |
| Chat và dự án | Đoạn chat nhớ dự án, phạm vi, bộ quy tắc đang bật | `ChatStore`, `ChatKeys` |

## 2. Đã kiểm tới đâu

- **Bài tự kiểm lõi (59 mục, không cần AutoCAD):** đã chạy trên máy này với plugin 0.9.18 đang cài, 59/59 đạt (24/12).
- **Checklist thử tay** (các mục R, U, V, X–AB, AG, AM–AS của `docs/checklist-thu-that.md`, khoảng 5 giờ): chưa mục nào được ghi là đã chạy.
- **Lỗi đã biết trên 0.9.18 thuộc phạm vi này:** FB-6 (quét 60.000 đối tượng mỗi lượt), FB-7 (đếm cả vi phạm trong nền), FB-12 (rà soát đếm thừa),
  FB-14 (bắt điểm trong nền lỗi), FB-23 (kiểm hành lang giới hạn 8.000 đoạn), FB-25 (chỉ mục nặng). Các mục kiểm tương ứng **được dự kiến ra ✗ / ⚠
  trên 0.9.18**; đó là kết quả đúng của bài kiểm.
- **Chưa từng được kiểm trên AutoCAD thật:** đọc DWG trong thư mục dự án, chuẩn từ bản vẽ gốc, gắn nền, kiểm bản vẽ theo quy tắc trên bản vẽ thật, mây
  đánh dấu, cửa sổ tìm kiếm và bảng duyệt.

## 3. Cách chạy trên máy remote control

Ba kiểu chạy, đều đã dùng được trên máy này ngày 24–25/12:

| Kiểu | Làm gì | Cần gì | Đụng tới |
| --- | --- | --- | --- |
| **K1 Ngoài AutoCAD** | Biên dịch tại chỗ một đoạn kiểm, gọi thẳng lớp lõi trong DLL đang cài | PowerShell có sẵn của Windows | Chỉ `Claudetest\tu-kiem` |
| **K2 Trong AutoCAD riêng** | Mở một AutoCAD 2024 thứ hai trên bản vẽ tạm, nạp bộ thử, gọi lớp của plugin | Thêm tạm `Claudetest` vào thư mục tin cậy của AutoCAD (bộ thử tự trả lại, tớ kiểm lại sau mỗi lượt) | Bản vẽ tạm, `Claudetest\tu-kiem` |
| **K3 Dữ liệu thật, chỉ đọc** | Đọc dự án, chỉ mục, thư mục quy tắc, log plugin đang có | Không | Không ghi gì; không in nội dung tài liệu, chat, key |

**Không làm trong kế hoạch này:** bấm giao diện khung chat (qua remote control tớ không bấm được), chat thật với Claude (tốn token, cần người bấm),
sửa bất cứ thứ gì trong dự án thật hoặc trong bản vẽ của chủ dự án, cài hay thay plugin đang dùng.

**Dữ liệu thử:** một dự án mẫu dựng trong `Claudetest\tu-kiem\du-an-mau` gồm 2 thư mục:
- `TaiLieu`: tài liệu tiếng Việt đủ loại file (như bài 59 mục, thêm pptx, rtf, html, file `.e2k`, PDF 60 trang, Excel 5 sheet, file tên dài có dấu);
- `BanVe`: 3 file DWG do chính AutoCAD thử vẽ và lưu: `KT.dwg` (đơn vị mét, có hành lang 1,2 m và 1,5 m, cửa, phòng là polyline kín, block lồng
  nhau), `MEP.dwg` (mm, bảng layer và cỡ chữ chuẩn), `Hong.dwg` (file hỏng cố ý).

## 4. Danh mục mục kiểm

Cột "Kiểu": K1 / K2 / K3 như mục 3. "Có rồi" = nằm trong 59 mục đã chạy, chạy lại không tốn công. Dấu ⚑ = dự kiến ✗ / ⚠ trên 0.9.18 vì lỗi đã biết.

### A. Công tắc tính năng (K1 + K3, 6 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| A1 | Trạng thái công tắc trên máy này (K3) | Dòng trong `folder.txt` đúng định dạng, đúng máy, chữ ký hợp lệ, còn trong hạn 7 ngày; không in nội dung dòng |
| A2 | Dòng bị sửa một ký tự | Bị từ chối, có lý do tiếng Việt |
| A3 | Dòng của máy khác / dòng cũ hơn dòng đang giữ / dòng quá 7 ngày | Đều bị từ chối |
| A4 | Tắt thì mọi lệnh thư mục bị từ chối | Có rồi |
| A5 | Đoạn chat chưa gắn thư mục | Có rồi |
| A6 | `attach_base_drawing` khi tắt | Từ chối với mã `FOLDER_OFF` |

### B. Dự án (K1 + K3, 10 mục)

5 mục có rồi (tạo / lưu / đọc lại, trùng thư mục, quá 10 thư mục, cùng tên, chặn ổ đĩa và thư mục người dùng, chat cũ một thư mục). Thêm:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| B6 | Xóa dự án | File tài liệu và thư mục `Quy tắc ClaudeCAD` còn nguyên; `project.json` mất |
| B7 | Xóa dự án có bộ quy tắc chỉ nằm trên máy | Hàm cảnh báo trả đúng tên bộ sẽ mất |
| B8 | Dự án trỏ tới thư mục không còn | Mở được dự án, thư mục thiếu được báo rõ, các thư mục khác vẫn đọc được |
| B9 | `project.json` hỏng | Dự án đó bị bỏ qua, các dự án khác vẫn hiện |
| B10 | Dự án thật trên máy (K3) | Đếm số dự án, số thư mục mỗi dự án, thư mục nào không còn; không in tên, không ghi |

### C. Đọc tài liệu (K1, 22 mục)

12 mục có rồi (Word, Excel, PDF, PDF scan, 3 bảng mã, file dài, csv + ảnh, file hỏng, file khóa, quá 20 MB, file ẩn, bản vẽ). Thêm:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| C13 | PowerPoint `.pptx` | Chữ từng slide, có số slide |
| C14 | `.rtf` và `.html` | Chữ tiếng Việt đúng, bỏ thẻ |
| C15 | File chữ kỹ thuật (`.e2k`, `.xml`) | Đọc nguyên văn, có dòng cho biết là file gì |
| C16 | `.docm` / `.xlsm` | Đọc được chữ, macro không chạy |
| C17 | `.doc`, `.xls` cũ | Từ chối kèm gợi ý "Lưu thành .docx / .xlsx" |
| C18 | PDF 60 trang | Đọc theo trang được hỏi; trang cuối đúng; thời gian |
| C19 | Excel 5 sheet, 1 sheet 5.000 dòng | Liệt kê sheet; sheet lớn được chia phần, có ghi còn bao nhiêu |
| C20 | Tên file dài, có dấu, dấu ghép | Liệt kê, đọc, tìm đều được |
| C21 | Đường dẫn dài quá 260 ký tự | Đọc được hoặc báo rõ, không sập |
| C22 | Hai file cùng tên ở hai thư mục dự án | Phân biệt được, không đọc nhầm |

### D. Chỉ mục, tìm kiếm, mục lục (K1 + K3, 24 mục)

11 mục có rồi (lập chỉ mục, không dấu, hoa / thường, viết tắt hai chiều, đủ từ không liền nhau, PDF kèm trang, không có thì báo, thêm / sửa / xóa
file, `folder_search`, theo từ khóa, mục lục). Thêm:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| D12 | Tìm cụm có số: "1,4 m", "1.4m", "1400 mm" | Cùng ra điều khoản 1,4 m (hoặc ghi rõ cách nào chưa ra) |
| D13 | Viết tắt người dùng tự thêm | Thêm "HLTN = hành lang thoát nạn" rồi tìm "HLTN" ra đúng chỗ |
| D14 | Kết quả theo điều / khoản / mục, nhóm theo thư mục | Nhãn đúng với tài liệu mẫu có Chương, Mục, Điều, 3.2.1 |
| D15 | Mục lục: tiêu đề Word, mục đánh số, PDF kèm trang | Thụt cấp đúng; file không có tiêu đề thì báo không có mục lục |
| D16 | Tab "Theo từ khóa": tối đa 20 đoạn tạo quy tắc, 12 đoạn gửi CAD | Vượt thì báo cần bỏ bớt bao nhiêu, không tự cắt |
| D17 | 500 file và 2.000 file | Thời gian lập chỉ mục, cập nhật khi không đổi gì, tìm một từ; ngưỡng ⚠ 20 giây / 1 giây / 0,5 giây |
| D18 | File đổi trong lúc đang lập chỉ mục | Không sập; lần cập nhật sau đúng |
| D19 | Kích thước file chỉ mục so với tài liệu ⚑ | Ghi tỷ lệ (FB-25 đo được 2,7 lần) |
| D20 | Xóa dự án thì chỉ mục được dọn | File chỉ mục của thư mục mẫu không còn |
| D21 | Chỉ mục có nội dung file bí mật không | Quét file chỉ mục: không có chuỗi của `.env`, `.pem` |
| D22 | Chỉ mục thật trên máy (K3) | Mở được cả 4 file; số file, tỷ lệ đọc được, file lỗi theo loại; không in nội dung |
| D23 | PDF scan trong kết quả | Được liệt kê riêng, có lý do |
| D24 | Lệnh tìm trong log 4 ngày (K3) | Số lần, thời gian, lỗi của `folder_search` / `folder_read` / `folder_outline` |

### E. Phạm vi và rà soát (K1 + K3, 9 mục)

4 mục có rồi (phạm vi theo thư mục con, gộp ô tích, rà soát đi hết mọi file, tự chạy lượt kế). Thêm:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| E5 | Phạm vi là một file đơn lẻ | Chỉ file đó đọc / tìm được |
| E6 | Rà soát đếm đúng ⚑ | Thư mục có 1 tài liệu + `.env` + `.git` + thư mục quy tắc: báo 1 file, không tính 3 thứ kia là "không xem được" (FB-12) |
| E7 | Rà soát thư mục 30 file, có DWG | Mỗi bước dưới 5 giây; DWG vào báo cáo dưới dạng hồ sơ |
| E8 | Rà soát bị ngắt giữa chừng rồi tiếp | Không đọc lại file đã đọc, không bỏ sót |
| E9 | `folder_review` trong log 4 ngày (K3) | Số lần, thời gian lớn nhất (FB-5 đo được 25 giây), số lần bị giữ lại |

### F. Bộ quy tắc (K1, 24 mục)

10 mục có rồi (đề xuất, trùng số, lưu + bản xem, không đọc lại thư mục quy tắc, đổi tên, máy khác, nhập Excel mẫu, hai bộ trái nhau, câu nhờ vẽ
trái quy tắc, gửi kèm tin). Thêm:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| F11 | Nhập từ Word có bảng và từ csv | Vào thẳng danh sách quy tắc, đủ cột |
| F12 | Dòng thiếu đơn vị, số "1.200" | Thành ghi chú chờ sửa, không thành quy tắc sai |
| F13 | Lưu trùng tên bộ khác (khác hoa / dấu) | Bị từ chối, bộ cũ còn nguyên |
| F14 | Hai máy cùng sửa một bộ | Lưu đè bản mới hơn của máy kia thì có cảnh báo |
| F15 | Quét lại thư mục quy tắc; khôi phục từ bản `.md` / `.docx` | File lạ được nêu tên; bản xem cũ khôi phục được |
| F16 | Thư mục dự án không ghi được | Bộ vẫn lưu trên máy, được báo "chưa ghi vào thư mục", lần sau ghi lại |
| F17 | Nhãn `.doc` / `.dwg`; tự bật mọi bộ khi gắn dự án | Đúng nhãn theo nguồn; số bộ bật = số bộ đã duyệt |
| F18 | Thứ tự ưu tiên: bộ quy tắc > chuẩn bản vẽ gốc > câu chat > skill | 4 ca trái nhau từng cặp, kết quả theo đúng thứ tự |
| F19 | Bộ quy tắc trái skill | Được báo, nêu đúng chỗ khác |
| F20 | Bản xem PDF / Word / Markdown của bộ 60 quy tắc | Đủ dòng, tiếng Việt đúng, có nguồn |
| F21 | Quy tắc khoảng (từ … đến …) và quy tắc "bằng" | So đúng ở biên |
| F22 | Thư mục quy tắc thật của các dự án trên máy (K3) | Đếm bộ, bộ nào cần xem lại, file nào hỏng; không in nội dung |
| F23 | Tên bộ có ký tự cấm của Windows | Tên file được làm sạch, không ghi ra ngoài thư mục quy tắc |
| F24 | `confirm_rule_deviation` | Ghi đúng mục lệch đã được đồng ý; lần kiểm sau vẫn báo vi phạm |

### G. Bản vẽ gốc: đọc DWG trong thư mục dự án (K2, 12 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| G1 | Đọc `KT.dwg` (mét) | Đơn vị, số layer, số đối tượng theo loại khớp với bản vẽ vừa tạo |
| G2 | Đọc `MEP.dwg` (mm) | Bảng layer, kiểu chữ, cỡ chữ đúng |
| G3 | `folder_cad_profile` qua bộ lệnh thư mục với bộ đọc thật | Kết quả khớp G1; file không bị khóa sau khi đọc |
| G4 | `folder_cad_entities`: lọc layer, loại, vùng; giới hạn | Số lượng đúng; có ghi "còn N đối tượng" |
| G5 | `folder_cad_standard` | Bảng layer + cỡ chữ theo tỷ lệ; so được với skill |
| G6 | File hỏng, file không phải DWG đổi đuôi | Báo rõ, AutoCAD không sập, không hộp thoại |
| G7 | File đang mở trong chính AutoCAD đó | Đọc được hoặc báo rõ |
| G8 | DWG có block lồng nhau và xref | Hồ sơ ghi có xref; không treo |
| G9 | Hạn 20 giây cho một lần đọc | Bản vẽ 60.000 đối tượng: xong trong hạn hoặc dừng có báo |
| G10 | Bản vẽ gốc ngoài phạm vi đoạn chat | Từ chối, không mở file |
| G11 | Bản sao bản vẽ thật của chủ dự án (`Claudetest`) | Hồ sơ đọc được: số layer, đơn vị (đang ghi inch), cỡ chữ; thời gian |
| G12 | Chuẩn dự án từ hồ sơ (`ProjectStandard`) | Layer / cỡ chữ của bản vẽ gốc thành chuẩn; chỗ trái bộ quy tắc được nêu |

### H. Gắn nền và bám nền (K2, 10 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| H1 | `attach_base_drawing` nền mét vào bản vẽ mm | Tỷ lệ 1000; điểm biết trước của nền nằm đúng tọa độ |
| H2 | Nền mm vào bản vẽ mm; nền đơn vị inch | Tỷ lệ 1; nền inch có cảnh báo (FB-29) |
| H3 | Làm mờ nền | Layer của nền đổi màu xám, không đổi file nền |
| H4 | `list_base_entities`: lọc, giới hạn | Số lượng đúng, tọa độ đã đổi về bản vẽ đang mở |
| H5 | Bắt điểm trong nền bằng handle vừa nhận ⚑ | Trả điểm đúng (FB-14: 0.9.18 lỗi 100 %) |
| H6 | Gắn nền hai lần, gắn nền thứ hai | Không trùng, tên rõ |
| H7 | File nền ngoài dự án / không tồn tại | Từ chối rõ |
| H8 | Gỡ nền | Không còn block rác; đối tượng của bản vẽ không đổi |
| H9 | Vẽ lệch khỏi nền | `verify_drawing` báo `OUT_OF_BASE` |
| H10 | Thời gian gắn nền 50.000 đối tượng, chụp hình sau khi gắn ⚑ | Ghi giây (FB-5: chụp 9–13 giây) |

### I. Kiểm bản vẽ theo bộ quy tắc trên bản vẽ thật (K2, 16 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| I1 | Đọc bản vẽ: Model, block lồng nhau, nền, chữ trên trang in | Mỗi nơi đều có đối tượng trong kết quả đọc, có ghi "trong block X" / "trong nền Y" |
| I2 | Hành lang 1,2 m bị bắt, 1,5 m đạt (bản vẽ mét) | Đo ra 1200 và 1500 |
| I3 | So chặt | 1399 mm với yêu cầu 1400 mm là vi phạm |
| I4 | Rộng / dài / bán kính / diện tích của một đối tượng | Mỗi loại một ca đạt, một ca vi phạm |
| I5 | Cỡ chữ theo tỷ lệ in, chữ trên trang in | Chữ 2,5 mm đạt, 5 mm bị bắt |
| I6 | Số lượng trên layer | Đúng số |
| I7 | Khoảng cách tới cái cùng loại gần nhất; tới loại khác | Đo theo đường thẳng, đúng số |
| I8 | Mật độ theo phòng (polyline kín) | Phòng 100 m² có 1 bình với yêu cầu 50 m² mỗi bình: vi phạm; không có phòng kín: "không kiểm được" |
| I9 | Vi phạm trong nền tách riêng ⚑ | Bản vẽ sạch + nền có vi phạm: 0 của bản vẽ, N trong nền (FB-7) |
| I10 | Trần 60.000 đối tượng ⚑ | Có ghi "chưa đọc hết"; thời gian đọc (FB-6) |
| I11 | Hành lang trên 8.000 đoạn ⚑ | "Không kiểm được" kèm lý do (FB-23) |
| I12 | Chỉ kiểm đối tượng đang chọn | Kết quả chỉ gồm vùng chọn |
| I13 | Khớp đối tượng với layer / block | Gợi ý đúng layer cho "cửa", "hành lang" trên bản vẽ mẫu; lưu cho cả dự án |
| I14 | Mây đánh dấu vi phạm | Vẽ trên layer `CLAUDECAD-KIEMTRA`, layer không in; thay mới không để lại mây cũ; xóa sạch được |
| I15 | Mây đánh dấu không tính là sửa tay, không vào biên bản | Biên bản trước / sau giống nhau |
| I16 | Bản sao bản vẽ thật + một bộ quy tắc mẫu | Chạy hết không lỗi; ghi thời gian và số đối tượng đọc |

### J. In / lưu, chat và dự án (K1, 8 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| J1 | Nhận biết ý định in trong câu chat | "in ra PDF", "xuất bản in" là có; "chuẩn bị để in", "tạo trang in" là không |
| J2 | Còn vi phạm thì in / lưu bị giữ lại hỏi | Đúng 3 lựa chọn; danh sách vi phạm không đổi thì không hỏi lại |
| J3 | Đoạn chat nhớ dự án, phạm vi, bộ đang bật | Ghi file chat, đọc lại đủ |
| J4 | Dự án bị xóa | Đoạn chat về "chưa gắn", lịch sử còn |
| J5 | Bản vẽ đổi tên / lưu thành tên khác | Dự án và bộ quy tắc đi theo đoạn chat |
| J6 | Hai bản vẽ dùng chung một dự án | Bộ quy tắc và khớp đối tượng dùng chung; phạm vi riêng từng đoạn chat |
| J7 | File chat của máy này có gắn dự án (K3) | Đếm đoạn chat có dự án, dự án nào không còn tồn tại; không in nội dung |
| J8 | Lời báo lỗi của mọi mã lỗi thư mục | Đều là tiếng Việt |

### K. Giao diện tìm kiếm và bảng duyệt (K2, 6 mục, chỉ mức "mở được")

Dựng cửa sổ Tìm trong dự án và bảng duyệt bộ quy tắc ngoài màn hình trong AutoCAD thử, với dự án mẫu:

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| K1–K3 | Cửa sổ tìm: mở, gõ "hanh lang", đổi tab "Theo từ khóa" | Không lỗi; có kết quả; kích thước nằm trong màn hình 1280 × 680 |
| K4–K5 | Bảng duyệt với 6 quy tắc (2 dòng ⚠) | Mở được, số dòng đúng, dòng ⚠ được đánh dấu |
| K6 | Tên bộ trùng | Dòng đỏ hiện, không lưu |

Phần này cần tớ đọc `UI/FolderSearchWindow*.cs` và `UI/RuleReviewWindow.cs` (không phải file `ChatControl*`). Nếu hai cửa sổ không dựng được ngoài khung
chat thì cả nhóm ghi "–" kèm lý do.

**Tổng:** khoảng **147 mục** (59 có rồi + 88 mới): K1 khoảng 95, K2 khoảng 44, K3 khoảng 8.

## 5. Không tự động được qua remote control

Các việc sau phải có người bấm; tớ đề nghị để ngoài đợt này, hoặc cậu bấm theo 6 bước còn tớ đọc log:

1. Bấm 📁 ▸ *Dự án mới…*, chọn thư mục, xem chip.
2. Bấm 🔍, gõ từ khóa, tích đoạn, *Tạo quy tắc*, sửa trong bảng duyệt, *Lưu*.
3. Gõ "vẽ hành lang rộng 1,2 m" khi quy tắc là ≥ 1,4 m, xem thẻ hỏi.
4. Nhờ CAD "check các file tài liệu, liệt kê các quy tắc" (tốn token).
5. Nhờ CAD rà soát cả thư mục (tốn nhiều token).
6. Nhờ CAD in PDF khi còn vi phạm, xem popup.

## 6. Thứ tự làm và chi phí

| Đợt | Nội dung | Mục | Tớ viết + chạy (ước) | Cậu phải bấm duyệt (ước) |
| --- | --- | --- | --- | --- |
| 1 | K3: dữ liệu thật chỉ đọc (A1, B10, D22, D24, E9, F22, J7) | 8 | 20 phút | 3–4 lần |
| 2 | K1: bổ sung lõi (A, B, C, D, E, F, J) | 87 kể cả 59 có rồi | 2–3 giờ | 6–10 lần |
| 3 | K2: DWG mẫu, bản vẽ gốc, gắn nền (G, H) | 22 | 2 giờ | 8–12 lần |
| 4 | K2: kiểm bản vẽ theo quy tắc, mây đánh dấu (I) | 16 | 2 giờ | 6–10 lần |
| 5 | K2: cửa sổ tìm và bảng duyệt (K) | 6 | 1 giờ | 4–6 lần |

- Mỗi lượt AutoCAD thử mất 1–3 phút; lượt có đọc bản vẽ 60.000 đối tượng có thể 5 phút.
- Phần tốn token nhất của tớ: chép mã thử sang máy (mỗi đợt khoảng 15–25 nghìn token) và đọc kết quả. Ước cả 5 đợt 250–350 nghìn token; tớ
  không thấy số chính xác. Cách nhẹ hơn: chỉ làm đợt 1, 3, 4 (phần chưa từng được kiểm), bỏ đợt 2 và 5: còn khoảng một nửa.
- Tớ dừng báo cậu sau mỗi đợt, không chạy liền 5 đợt.

## 7. An toàn

- Chỉ ghi trong `C:\Users\Khang\Desktop\Claudetest`. Dự án thật, thư mục quy tắc thật, bản vẽ thật: chỉ đọc, và chỉ đọc số lượng / trạng thái.
- Không chạy khi AutoCAD của cậu đang mở bản vẽ chưa lưu, trừ khi cậu bảo cứ chạy (AutoCAD thử là tiến trình riêng, nhưng tránh rủi ro).
- Sau mỗi lượt K2: kiểm AutoCAD thử đã thoát, thư mục tin cậy của AutoCAD đúng như cũ.
- Nhật ký và chỉ mục của bài thử ghi sang `Claudetest\tu-kiem`, không ghi vào nhật ký / chỉ mục thật của plugin.
- Biết trước một điểm chưa tránh được: mỗi lần mở AutoCAD thử, plugin 0.9.18 tự tạo thêm một file chat rỗng cho bản vẽ tạm (lỗi FB-16).

## 8. Kết quả giao

- Bảng ✓ / ✗ / – / ⚠ theo mã mục ở trên, ghi vào `docs/feedback-0.9.18.md` và `docs/test-log.md`.
- Mục ✗ mới (không thuộc lỗi đã biết) thành FB-30 trở đi, lưu tại thread này chờ cậu quyết chuyển.
- Tớ không sửa code sản phẩm trong việc này.

## 9. Việc cần cậu quyết khi duyệt

1. **Phạm vi:** cả 5 đợt, hay chỉ đợt 1 + 3 + 4 (phần chưa từng kiểm trên AutoCAD).
2. **Dữ liệu thật:** có cho đọc số lượng / trạng thái của dự án thật và thư mục quy tắc thật không (đợt 1, mục B10, F22, J7).
3. **Bản được thử:** chỉ plugin 0.9.18 đang cài, hay thêm một lượt với file plugin đã sửa (không cài, chạy cạnh; cần cậu lưu một file vào
   `Claudetest\fix`) để so trước / sau cho các mục ⚑.
4. **Phần phải bấm tay (mục 5):** để ngoài, hay cậu bấm còn tớ đọc log.
