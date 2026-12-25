# Kế hoạch tự kiểm luồng đầy đủ của "Thư mục dự án" trên máy remote control

Ngày lập: 25/12/2026 (bản 2, thay bản 1 cùng ngày) · Thread: Feedback 0.9.18 · Nhánh: `claude/feedback-0.9.18` · Trạng thái: **đợt A, B, C, D ĐÃ CHẠY
25/12** (chủ dự án duyệt), kết quả ở `docs/feedback-0.9.18.md` mục "Đợt thử thứ tư"; **đợt E đã chạy 25/12** (41 ca, mục "Đợt E" của
sổ); **đợt F đã chạy 25/12**, 33/33 đạt; còn mục 6 (bấm tay) chưa làm, gồm cả 11-03, 11-04, 11-05 chuyển sang phần này.

Chủ dự án yêu cầu: "break nhỏ tính năng test full flow. lên plan chi tiết theo yêu cầu việc test".

Bản này chia tính năng theo **14 chặng của luồng dùng thật** (từ bật tính năng tới gỡ dự án). Mỗi chặng ghi: yêu cầu phải đạt (lấy từ
`docs/huong-dan-su-dung.md` mục 5.7b và tiêu chí xong của `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`), rồi các ca kiểm nhỏ, mỗi ca một việc, có số
liệu vào và kết quả đúng. Cuối cùng là một **kịch bản xuyên suốt** nối cả 14 chặng trên cùng một dự án mẫu.

Nguồn rà soát: tài liệu trên, code `main` 0.9.18 (`Core/Folder*`, `Core/Rule*`, `Core/WorkProject.cs`, `Core/FolderSwitch.cs`, `Drawing/FolderCadTools.cs`,
`Drawing/BaseDrawingTools.cs`, `Drawing/DrawingReader.cs`, `Drawing/RuleMarker.cs`), dữ liệu plugin trên máy (chỉ tên file, kích thước).

---

## 1. Cách chạy và ký hiệu

| Kiểu | Làm gì | Đụng tới |
| --- | --- | --- |
| **K1** | Ngoài AutoCAD: biên dịch tại chỗ, gọi lớp lõi trong DLL plugin đang cài | Chỉ `Claudetest\tu-kiem` |
| **K2** | Trong một AutoCAD 2024 riêng, bản vẽ tạm; bộ thử **đóng vai Claude**, gọi đúng lệnh Claude sẽ gọi | Bản vẽ tạm, `Claudetest\tu-kiem`; thêm tạm thư mục tin cậy, tự trả lại |
| **K3** | Đọc dữ liệu thật của plugin, chỉ lấy số lượng và trạng thái | Không ghi gì, không in nội dung |
| **Tay** | Cần người bấm giao diện hoặc chat với Claude | Ngoài phần tự động; xem mục 6 |

Cột "0.9.18": **Có rồi** = đã chạy đạt trong bài 59 mục ngày 24/12 · **Mới** = chưa từng kiểm · **⚑ FB-n** = dự kiến ra ✗ / ⚠ vì lỗi đã biết.

**Giới hạn cần biết trước:** ở K2 các nút của khung chat (📁, *Lưu* trong bảng duyệt, *Dùng làm chuẩn dự án*…) được thay bằng lời gọi thẳng tới hàm
mà nút đó gọi. Vì vậy phần tự động kiểm được "việc làm sau khi bấm", không kiểm được "nút có nối đúng không". Phần đó nằm ở mục 6.

## 2. Dự án mẫu "Khu A" (dựng trong `Claudetest\tu-kiem\khu-a`)

Mọi số trong các ca kiểm lấy từ bảng này.

| File | Nội dung cố ý đặt | Dùng ở chặng |
| --- | --- | --- |
| `TaiLieu\QuyChuan\QCVN06-trich.docx` | Chương 2 · Điều 4 khoản 1: "Chiều rộng thông thủy của hành lang thoát nạn không nhỏ hơn 1,4 m." · Điều 5 khoản 1: "Cửa thoát nạn rộng không nhỏ hơn 0,8 m." · Điều 6: "Khoảng cách giữa hai đầu báo cháy không quá 9 m." · Điều 7: "Mỗi 50 m² sàn bố trí ít nhất 1 bình chữa cháy." | 3–6, 9, 10 |
| `TaiLieu\TieuChuanVe.docx` | Mục 3.2.1: "Chữ ghi chú cao 2,5 mm khi in." Có tiêu đề Word 3 cấp | 4, 6, 10 |
| `TaiLieu\ThuyetMinh.pdf` | 60 trang; trang 37 có "hệ thống cấp nước sinh hoạt" | 4, 5 |
| `TaiLieu\TienDo.xlsx` | 2 sheet "Tổng", "Lịch"; ô ngày 15/01/2027 | 5 |
| `TaiLieu\GhiChu.pptx`, `.rtf`, `.html`, `MoHinh.e2k` | Mỗi file một câu tiếng Việt riêng | 5 |
| `TaiLieu\BanScan.pdf`, `hong.docx`, `.env`, `khoa.pem`, `.git\`, `~$tam.docx` | File không đọc được / phải bị chặn | 3, 5, 13 |
| `BanVe\KT.dwg` (đơn vị mét) | Hành lang A rộng 1,2 và hành lang B rộng 1,5 (cặp đường song song layer `A-WALL`); 3 cửa block `CUA-D1` rộng 0,9 và 1 cửa rộng 0,7; phòng polyline kín 10 × 10 layer `A-ROOM` có 1 block `BINH-CC`; 3 block `DAU-BAO` cách nhau 8 và 11; chữ cao 0,25 và 0,5 trên `A-TEXT`; 1 block lồng nhau; 1 trang in có chữ; tim đường layer `C-ROAD-CL` từ (0, 0) tới (50, 0) | 7–10 |
| `BanVe\MEP.dwg` (mm) | Trống, có layer `M-PIPE`, `M-TEXT`, kiểu chữ `MEP-TXT` | 7, 8 |
| `BanVe\Hong.dwg` | File rác đổi đuôi | 7 |

`KT.dwg` và `MEP.dwg` do chính AutoCAD thử vẽ rồi lưu ở bước chuẩn bị, nên bộ thử biết chính xác mọi con số.

---

## 3. Mười bốn chặng và các ca kiểm

### Chặng 1. Bật tính năng trên máy

**Yêu cầu:** YC1.1 mặc định tắt, chỉ bật khi có dòng bật có chữ ký của đúng máy · YC1.2 dòng giữ được tối đa 7 ngày khi mất mạng · YC1.3 tắt thì mọi
lệnh thư mục bị từ chối · YC1.4 tắt giữa chừng thì lệnh mới cũng bị từ chối.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 1-01 | Đọc trạng thái công tắc đang lưu trên máy (YC1.1) | Dòng đúng định dạng, đúng máy, chữ ký hợp lệ, còn hạn; báo "đang bật" hoặc "đang tắt" | K3 | Mới |
| 1-02 | Sửa một ký tự trong bản sao của dòng đó (YC1.1) | Bị từ chối, lý do tiếng Việt | K1 | Mới |
| 1-03 | Đổi mã máy trong bản sao; dùng dòng có ngày cũ hơn dòng đang giữ (YC1.1) | Cả hai bị từ chối | K1 | Mới |
| 1-04 | Dòng hợp lệ nhưng coi như đã qua 8 ngày (YC1.2) | Coi là tắt | K1 | Mới |
| 1-05 | Tắt cổng rồi gọi 10 lệnh thư mục (YC1.3) | Cả 10 trả `FOLDER_OFF` | K1 | Có rồi |
| 1-06 | Đang bật, đọc được file; tắt cổng; đọc tiếp (YC1.4) | Lần sau bị từ chối | K1 | Mới |
| 1-07 | Tắt cổng rồi gọi `attach_base_drawing` (YC1.3) | Từ chối `FOLDER_OFF`, bản vẽ không đổi | K2 | Mới |

### Chặng 2. Tạo dự án, gắn thư mục

**Yêu cầu:** YC2.1 dự án tối đa 10 thư mục, không trùng · YC2.2 không gắn được ổ đĩa, thư mục người dùng, thư mục hệ thống · YC2.3 dự án lưu lại,
đoạn chat mới vẫn còn dự án · YC2.4 đoạn chat cũ một thư mục thành dự án một thư mục.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 2-01 | Tạo "Khu A" với `TaiLieu` + `BanVe`, lưu, đọc lại (YC2.3) | 2 thư mục, đúng tên, có mã dự án | K1 | Có rồi |
| 2-02 | Thêm lại `TaiLieu`; thêm thư mục thứ 11 (YC2.1) | Cả hai bị từ chối | K1 | Có rồi |
| 2-03 | Hai thư mục khác chỗ nhưng cùng tên `TaiLieu` (YC2.1) | Hiện thành `TaiLieu` và `TaiLieu (2)` | K1 | Có rồi |
| 2-04 | Gắn `C:\`, thư mục người dùng, `C:\Windows`, thư mục không có (YC2.2) | Đều bị từ chối, lý do rõ | K1 | Có rồi |
| 2-05 | Đoạn chat cũ chỉ có một thư mục (YC2.4) | Thành dự án một thư mục, mở lần hai không tạo dự án thứ hai | K1 | Có rồi |
| 2-06 | Dự án trỏ tới một thư mục vừa bị đổi tên | Dự án vẫn mở; thư mục thiếu được nêu tên; thư mục còn lại đọc được | K1 | Mới |
| 2-07 | `project.json` của một dự án bị hỏng | Dự án đó bị bỏ qua, dự án khác vẫn hiện | K1 | Mới |
| 2-08 | Tên dự án có ký tự cấm, tên trống, tên 200 ký tự | Được làm sạch hoặc từ chối, không ghi ra ngoài kho dự án | K1 | Mới |
| 2-09 | Dự án thật đang có trên máy | Số dự án, số thư mục mỗi dự án, thư mục nào không còn (không in tên) | K3 | Mới |

### Chặng 3. Plugin nhận biết tài liệu (liệt kê và lập chỉ mục)

**Yêu cầu:** YC3.1 liệt kê đủ file đọc được, đúng loại · YC3.2 file bí mật, file tạm, thư mục ẩn không hiện, có ghi lý do · YC3.3 thư mục `Quy tắc
ClaudeCAD` không bị coi là tài liệu · YC3.4 chỉ mục theo kịp khi thêm / sửa / xóa file · YC3.5 chỉ mục không chứa nội dung file bí mật.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 3-01 | `folder_list` cả dự án (YC3.1) | Đúng số file đọc được của dự án mẫu, đúng loại từng file | K1 | Có rồi |
| 3-02 | Như trên (YC3.2) | `.env`, `khoa.pem`, `~$tam.docx`, `.git\` không có trong danh sách; phần "bỏ qua" nêu đủ kèm lý do | K1 | Có rồi |
| 3-03 | `folder_list` riêng `TaiLieu\QuyChuan` | Chỉ file trong thư mục đó | K1 | Có rồi |
| 3-04 | Lập chỉ mục lần đầu (YC3.4) | Xong; file có chữ đều "ok"; PDF scan và file hỏng không được tính là có chữ | K1 | Có rồi |
| 3-05 | Thêm file, sửa file, xóa file rồi cập nhật (YC3.4) | Tìm ra chữ mới, không còn ra chữ đã xóa | K1 | Có rồi |
| 3-06 | Quét file chỉ mục tìm chuỗi nằm trong `.env`, `khoa.pem` (YC3.5) | Không có | K1 | Mới |
| 3-07 | Sửa file trong lúc đang lập chỉ mục | Không sập; lần cập nhật sau đúng | K1 | Mới |
| 3-08 | 500 file rồi 2.000 file | Thời gian lần đầu, cập nhật khi không đổi gì; ⚠ nếu quá 20 giây / 1 giây | K1 | Mới |
| 3-09 | Kích thước file chỉ mục so với tài liệu | Ghi tỷ lệ | K1 | ⚑ FB-25 |
| 3-10 | Bốn file chỉ mục thật trên máy | Mở được; số file, tỷ lệ đọc được, số file lỗi theo loại | K3 | Mới |

### Chặng 4. Tìm điều khoản

**Yêu cầu:** YC4.1 không phân biệt dấu, hoa thường · YC4.2 hiểu viết tắt, cả viết tắt người dùng thêm · YC4.3 kết quả theo điều / khoản / mục, PDF kèm
trang · YC4.4 không có thì báo không có và nêu file chưa quét được · YC4.5 tab "Theo từ khóa": gom đoạn, gợi ý cụm liên quan, giới hạn 20 / 12 đoạn ·
YC4.6 mục lục file.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 4-01 | Tìm "hanh lang thoat nan" (YC4.1, YC4.3) | Ra `QCVN06-trich.docx`, nhãn "Điều 4 khoản 1", có câu "1,4 m" | K1 | Có rồi |
| 4-02 | "HÀNH LANG THOÁT NẠN", thừa dấu cách (YC4.1) | Cùng số kết quả với 4-01 | K1 | Có rồi |
| 4-03 | "PCCC" và "phòng cháy chữa cháy" (YC4.2) | Hai chiều đều ra | K1 | Có rồi |
| 4-04 | Thêm viết tắt "HLTN = hành lang thoát nạn", tìm "HLTN" (YC4.2) | Ra Điều 4 khoản 1 | K1 | Mới |
| 4-05 | "hệ thống cấp nước" (YC4.3) | Ra `ThuyetMinh.pdf`, trang 37 | K1 | Có rồi (PDF 2 trang) |
| 4-06 | "1,4 m", "1.4m", "1400 mm" | Ghi cách nào ra Điều 4 khoản 1, cách nào không | K1 | Mới |
| 4-07 | Chuỗi vô nghĩa (YC4.4) | 0 kết quả; nêu `BanScan.pdf`, `hong.docx` chưa quét được kèm lý do | K1 | Có rồi |
| 4-08 | Từ khóa "thoát nạn" ở tab Theo từ khóa (YC4.5) | Gom đủ các khoản có "thoát nạn"; gợi ý "cửa thoát nạn"; không lặp đoạn | K1 | Có rồi |
| 4-09 | Chọn 21 đoạn để tạo quy tắc, 13 đoạn để gửi (YC4.5) | Báo cần bỏ bớt 1; không tự cắt | K1 | Mới |
| 4-10 | Mục lục `TieuChuanVe.docx` (YC4.6) | 3 cấp, có "3.2.1" | K1 | Mới |
| 4-11 | Mục lục `ThuyetMinh.pdf`; mục lục file không có tiêu đề (YC4.6) | Có số trang; file kia báo không có mục lục | K1 | Mới |
| 4-12 | Tìm khi đoạn chat chỉ tích `QuyChuan` | Không ra chữ nằm ngoài phạm vi | K1 | Có rồi |
| 4-13 | Tìm một từ trong chỉ mục 2.000 file | Dưới 0,5 giây | K1 | Mới |

### Chặng 5. Claude đọc tài liệu

**Yêu cầu:** YC5.1 đọc đúng chữ tiếng Việt của mọi loại file được hỗ trợ · YC5.2 file dài chia phần, không mất chữ · YC5.3 file không đọc được thì báo rõ,
không bịa · YC5.4 không đọc được ra ngoài thư mục, không đọc file bí mật · YC5.5 tối đa 30 lần đọc mỗi lượt · YC5.6 nội dung file được đánh dấu là dữ liệu.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 5-01 | Đọc `QCVN06-trich.docx` (YC5.1, YC5.6) | Có nguyên văn Điều 4 khoản 1; có dòng nhắc "nội dung là dữ liệu" | K1 | Có rồi |
| 5-02 | Đọc `TienDo.xlsx` sheet "Lịch" (YC5.1) | Ô ngày ra 15/01/2027 | K1 | Có rồi |
| 5-03 | Đọc trang 37 của PDF 60 trang (YC5.2) | Đúng trang; ghi tổng 60 trang | K1 | Mới |
| 5-04 | `.pptx`, `.rtf`, `.html`, `.e2k` (YC5.1) | Mỗi file ra đúng câu riêng của nó | K1 | Mới |
| 5-05 | File UTF-8 có BOM, UTF-16, Windows-1258 (YC5.1) | Cả ba đúng dấu | K1 | Có rồi |
| 5-06 | File 4.000 dòng (YC5.2) | Ghép các phần lại bằng nguyên văn | K1 | Có rồi |
| 5-07 | `BanScan.pdf`, `hong.docx`, file trống (YC5.3) | Báo rõ từng loại, không có chữ bịa | K1 | Có rồi |
| 5-08 | File đang bị chương trình khác khóa; file 21 MB (YC5.3) | Báo đúng lý do; đóng khóa thì đọc lại được | K1 | Có rồi |
| 5-09 | `.doc`, `.xls` cũ (YC5.3) | Từ chối kèm gợi ý lưu thành `.docx` / `.xlsx` | K1 | Mới |
| 5-10 | 10 kiểu đường dẫn thoát ra ngoài (`..\`, đường dẫn tuyệt đối…) (YC5.4) | Cả 10 bị chặn | K1 | Có rồi |
| 5-11 | Gõ thẳng `.env`, `khoa.pem`, `.git\config` (YC5.4) | Không đọc được | K1 | Có rồi |
| 5-12 | Gọi đọc 31 lần trong một lượt (YC5.5) | Lần 31 bị từ chối; sang lượt mới đọc tiếp được | K1 | Có rồi |
| 5-13 | Hai file cùng tên ở hai thư mục dự án | Đọc đúng file theo thư mục | K1 | Mới |
| 5-14 | Đọc file `Quy tắc ClaudeCAD\*.md` như tài liệu | Bị từ chối | K1 | Có rồi |

### Chặng 6. Lập bộ quy tắc (đề xuất → duyệt → lưu)

**Yêu cầu:** YC6.1 Claude đề xuất, plugin dò lại câu gốc, câu không có trong tài liệu bị đánh dấu ⚠ · YC6.2 chưa Lưu thì chưa áp dụng · YC6.3 Lưu ghi
vào `Quy tắc ClaudeCAD`: file dữ liệu + bản xem Word / PDF / Markdown · YC6.4 đổi tên, trùng tên, file của người dùng không bị đè · YC6.5 nhập từ
file Excel / Word / csv · YC6.6 thư mục không ghi được thì vẫn giữ trên máy.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 6-01 | `propose_rule_set` 6 dòng: 2 đúng, 1 câu không có trong tài liệu, 1 không có số, 1 ngoài dự án, 1 thiếu đối tượng (YC6.1) | Giữ 4 dòng; dòng câu lạ có ⚠; dòng không số thành ghi chú; 2 dòng bị loại được báo lại | K1 | Có rồi |
| 6-02 | Sau 6-01, hỏi danh sách bộ quy tắc của dự án (YC6.2) | Chưa có bộ nào | K1 | Mới |
| 6-03 | Lưu bộ "PCCC Khu A" 4 quy tắc (hành lang ≥ 1,4 m; cửa ≥ 0,8 m; đầu báo ≤ 9 m; 50 m² mỗi bình) (YC6.3) | Có `.quytac.json`, `.docx`, `.md`, `.pdf`; đọc lại đủ số, layer, câu gốc; PDF đúng tiếng Việt | K1 | Có rồi (2 quy tắc) |
| 6-04 | Hai điều khoản cùng thứ khác số (1,4 m và 120 cm) (YC6.1) | Cả hai bị đánh dấu trùng; 1,4 m và 140 cm thì không | K1 | Có rồi |
| 6-05 | Đổi tên bộ; trong thư mục đã có file `Kết cấu.md` của người dùng (YC6.4) | File tên cũ bị xóa; file người dùng còn nguyên; bộ ghi thành "… (2)" | K1 | Có rồi |
| 6-06 | Lưu bộ thứ hai trùng tên (khác hoa / dấu) (YC6.4) | Bị từ chối, bộ cũ còn nguyên | K1 | Mới |
| 6-07 | Nhập từ file Excel mẫu của plugin (YC6.5) | Ra đúng số quy tắc, 0 dòng bỏ | K1 | Có rồi |
| 6-08 | Nhập từ Word có bảng, từ csv (YC6.5) | Đủ cột, đúng số | K1 | Mới |
| 6-09 | Dòng thiếu đơn vị; số "1.200" (YC6.5) | Thành ghi chú chờ sửa | K1 | Mới |
| 6-10 | Thư mục dự án đặt chỉ đọc rồi Lưu (YC6.6) | Bộ vẫn có trên máy; được báo "chưa ghi vào thư mục"; bỏ chỉ đọc thì ghi lại được | K1 | Mới |
| 6-11 | Bộ 60 quy tắc: bản xem Word / PDF / Markdown | Đủ 60 dòng, có nguồn | K1 | Mới |
| 6-12 | Quy tắc dạng khoảng (từ 0,9 đến 1,2 m) và dạng "bằng" | So đúng ở hai biên | K1 | Mới |

### Chặng 7. Đọc bản vẽ gốc, dùng làm chuẩn dự án

**Yêu cầu:** YC7.1 "Đọc file X.dwg" cho hồ sơ đúng: đơn vị, phạm vi, layer, cỡ chữ · YC7.2 chỉ đọc: file gốc không đổi ngày sửa, không bị khóa · YC7.3
file hỏng hoặc quá lớn thì báo rõ, không treo quá 20 giây · YC7.4 hồ sơ thành chuẩn dự án; chỗ lệch với bộ quy tắc được nêu · YC7.5 bản vẽ ngoài phạm vi
đoạn chat không được mở.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 7-01 | `folder_cad_profile` `KT.dwg` (YC7.1) | Đơn vị mét; phạm vi khớp; đúng số layer; có `A-WALL`, `C-ROAD-CL`; cỡ chữ 0,25 và 0,5 | K2 | Mới |
| 7-02 | Ngày sửa và kích thước `KT.dwg` trước / sau; mở file bằng chương trình khác ngay sau đó (YC7.2) | Không đổi; không bị khóa | K2 | Mới |
| 7-03 | `folder_cad_entities` lọc `A-WALL`, loại LINE, vùng quanh hành lang A; giới hạn 5 (YC7.1) | Đúng số; có ghi còn bao nhiêu | K2 | Mới |
| 7-04 | `folder_cad_standard` `MEP.dwg` (YC7.4) | Bảng layer có `M-PIPE`, `M-TEXT`; kiểu chữ `MEP-TXT` | K2 | Mới |
| 7-05 | `Hong.dwg` (YC7.3) | Báo rõ; không hộp thoại; AutoCAD vẫn chạy | K2 | Mới |
| 7-06 | Bản vẽ 60.000 đối tượng (YC7.3) | Xong trong 20 giây, hoặc dừng và báo đã cắt | K2 | Mới |
| 7-07 | Đọc file đang mở trong chính AutoCAD đó | Đọc được hoặc báo rõ | K2 | Mới |
| 7-08 | Chuẩn dự án từ hồ sơ `KT.dwg` + bộ "PCCC Khu A" có "chữ 2,5 mm" (YC7.4) | Chỗ lệch được nêu: chữ 0,5 (5 mm ở 1:100) trái 2,5 mm | K2 + K1 | Mới |
| 7-09 | Đoạn chat chỉ tích `TaiLieu`, gọi đọc `BanVe\KT.dwg` (YC7.5) | Từ chối; bộ đọc DWG không được gọi | K1 | Có rồi |
| 7-10 | Bản sao bản vẽ thật của chủ dự án trong `Claudetest` | Hồ sơ đọc được; ghi đơn vị, số layer, thời gian | K2 | Mới |

### Chặng 8. Gắn nền và vẽ bám nền

**Yêu cầu:** YC8.1 nền gắn đúng tọa độ, tự đổi mét ↔ mm · YC8.2 bắt điểm được vào nét của nền, sai lệch 0 · YC8.3 nền không bị sửa, không bị nhập hẳn
vào bản vẽ · YC8.4 vẽ ra ngoài nền hoặc lên layer của nền thì Tự kiểm báo · YC8.5 file nền ngoài dự án bị từ chối.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 8-01 | Bản vẽ mm trống, `attach_base_drawing` `KT.dwg` (YC8.1) | Gắn dạng tham chiếu; tỷ lệ 1000; đầu tim đường nằm ở (0, 0) và (50000, 0) | K2 | Mới |
| 8-02 | `list_base_entities` lọc `C-ROAD-CL` (YC8.1) | Có tim đường, dài 50000 | K2 | Mới |
| 8-03 | `get_snap_points` với handle vừa nhận (YC8.2) | Trả 2 đầu mút và trung điểm (25000, 0) | K2 | ⚑ FB-14 |
| 8-04 | Vẽ ống `draw_line` bắt vào hai đầu tim đường, rồi đo (YC8.2) | Đầu / cuối trùng (0, 0) và (50000, 0), sai lệch 0 | K2 | ⚑ FB-14 |
| 8-05 | Sau 8-01…8-04: ngày sửa `KT.dwg`; loại tham chiếu (YC8.3) | File không đổi; vẫn là tham chiếu ngoài, chưa bị nhập | K2 | Mới |
| 8-06 | Vẽ một đường cách nền 500 m; vẽ một đường lên layer của nền (YC8.4) | `verify_drawing` báo `OUT_OF_BASE`; lệnh vẽ lên layer nền bị từ chối hoặc được báo | K2 | Mới |
| 8-07 | Gắn file ngoài dự án; file không tồn tại (YC8.5) | Từ chối rõ | K2 | Mới |
| 8-08 | Gắn `KT.dwg` lần hai; gắn thêm `MEP.dwg` | Không trùng; hai nền phân biệt được | K2 | Mới |
| 8-09 | Nền mm vào bản vẽ mm; nền mang đơn vị inch | Tỷ lệ 1; nền inch có cảnh báo | K2 | Mới (FB-29) |
| 8-10 | Gỡ nền | Không còn block rác; đối tượng của bản vẽ giữ nguyên | K2 | Mới |
| 8-11 | Thời gian gắn nền 50.000 đối tượng và chụp hình sau khi gắn | Ghi giây; ⚠ nếu chụp quá 5 giây | K2 | ⚑ FB-5 |

### Chặng 9. Vẽ theo quy tắc

**Yêu cầu:** YC9.1 chỉ quy tắc liên quan được gửi kèm tin, có nguồn · YC9.2 câu nhờ vẽ trái quy tắc bị giữ lại hỏi, câu đúng và câu hỏi thì không · YC9.3
thứ tự ưu tiên: bộ quy tắc > chuẩn bản vẽ gốc > câu chat > skill · YC9.4 hai bộ trái nhau thì hỏi theo bộ nào · YC9.5 người dùng chọn "vẽ theo yêu cầu"
thì lệch được ghi nhận, lần kiểm sau vẫn báo.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 9-01 | Tin "vẽ hành lang thoát nạn tầng 2" với bộ "PCCC Khu A" (YC9.1) | Gửi kèm đúng 1 quy tắc, có "1,4 m" và "Điều 4 khoản 1" | K1 | Có rồi |
| 9-02 | Tin "xin chào"; tin "vẽ mặt bằng tầng 1" (YC9.1) | 0 quy tắc; tin vẽ chung kèm các quy tắc đo được | K1 | Có rồi |
| 9-03 | "vẽ hành lang thoát nạn rộng 1,2 m" (YC9.2) | Bị bắt: yêu cầu 1,2 m, quy tắc ≥ 1,4 m, kèm nguồn | K1 | Có rồi |
| 9-04 | "… rộng 1,5 m"; "hành lang rộng tối thiểu bao nhiêu?" (YC9.2) | Không bị bắt | K1 | Có rồi |
| 9-05 | "cửa thoát nạn rộng 700"; "cửa 0.7m"; "cửa 70 cm" | Cả ba bị bắt (đổi đơn vị đúng) | K1 | Mới |
| 9-06 | 4 cặp trái nhau: bộ quy tắc / bản vẽ gốc / câu chat / skill (YC9.3) | Giá trị được dùng theo đúng thứ tự ưu tiên | K1 | Mới |
| 9-07 | Hai bộ: ≥ 1,4 m và ≤ 1,2 m cho hành lang; ≥ 0,8 và ≥ 0,9 cho cửa (YC9.4) | 1 chỗ trái nhau (hành lang); hỏi khi tin nhắc tới hành lang, không hỏi khi tin về cửa sổ | K1 | Có rồi |
| 9-08 | `confirm_rule_deviation` cho hành lang 1,2 m (YC9.5) | Lệch được ghi; kiểm bản vẽ sau đó vẫn báo vi phạm | K1 | Mới |
| 9-09 | Bộ quy tắc trái skill | Được báo, nêu đúng chỗ khác | K1 | Mới |

### Chặng 10. Kiểm bản vẽ sau lượt vẽ

**Yêu cầu:** YC10.1 đo đúng trên bản vẽ thật, kể cả bản vẽ đơn vị mét · YC10.2 kiểm ở Model, block lồng nhau, nền, chữ trên trang in · YC10.3 so chặt ·
YC10.4 quy tắc chưa biết layer thì "không kiểm được", khớp xong thì kiểm · YC10.5 vi phạm trong nền chỉ báo, tách riêng · YC10.6 chỗ vi phạm được khoanh mây
trên layer không in, xóa được · YC10.7 bản vẽ quá lớn thì ghi rõ đã kiểm bao nhiêu.

Bản vẽ dùng: bản sao `KT.dwg` mở trong AutoCAD thử, bộ "PCCC Khu A".

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 10-01 | Hành lang (YC10.1) | A: đo 1200 mm, vi phạm, "thiếu 0,2 m"; B: 1500 mm, đạt | K2 | Mới |
| 10-02 | Cửa ≥ 0,8 m theo block `CUA-D1` (YC10.1) | 3 cửa 0,9 đạt; 1 cửa 0,7 vi phạm | K2 | Mới |
| 10-03 | Đầu báo ≤ 9 m (YC10.1) | Cặp 8 m đạt; cặp 11 m vi phạm | K2 | Mới |
| 10-04 | 50 m² mỗi bình, phòng 100 m² có 1 bình (YC10.1) | Vi phạm; xóa polyline phòng thì "không kiểm được" | K2 | Mới |
| 10-05 | Chữ 2,5 mm ở tỷ lệ 1:100; chữ trên trang in (YC10.2) | Chữ 0,25 đạt; chữ 0,5 vi phạm; chữ trên trang in được kiểm theo mm giấy | K2 | Mới |
| 10-06 | Đối tượng trong block lồng nhau (YC10.2) | Có trong kết quả, ghi "trong block …" | K2 | Mới |
| 10-07 | Đổi hành lang B thành 1,399 (YC10.3) | Vi phạm | K2 | Mới |
| 10-08 | Bỏ layer khỏi quy tắc hành lang; rồi khớp "hành lang" với `A-WALL` (YC10.4) | "Không kiểm được" kèm lý do; khớp xong thì ra vi phạm như 10-01 | K2 | Mới |
| 10-09 | Gợi ý khớp đối tượng | "cửa" → block `CUA-D1`; "hành lang" → layer `A-WALL` | K2 | Mới |
| 10-10 | Bản vẽ mm sạch + nền `KT.dwg` có vi phạm (YC10.5) | 0 vi phạm của bản vẽ; N vi phạm "trong nền", không có nút sửa | K2 | ⚑ FB-7 |
| 10-11 | Mây đánh dấu cho 4 vi phạm (YC10.6) | 4 mây trên `CLAUDECAD-KIEMTRA`; layer không in; kiểm lại thì không nhân đôi; xóa sạch được | K2 | Mới |
| 10-12 | Mây đánh dấu có bị tính là sửa tay / vào biên bản không | Không | K2 | Mới |
| 10-13 | Chỉ kiểm đối tượng đang chọn (hành lang B) | Chỉ ra kết quả của hành lang B | K2 | Mới |
| 10-14 | Bản vẽ 70.000 đối tượng (YC10.7) | Có ghi "chưa đọc hết"; thời gian đọc | K2 | ⚑ FB-6 |
| 10-15 | 9.000 đoạn tường trên `A-WALL` | "Không kiểm được", lý do quá 8.000 đoạn | K2 | ⚑ FB-23 |
| 10-16 | Kết quả gửi cho Claude | Có số đo vi phạm, tên bộ, phần "trong nền" tách riêng | K2 | Mới |
| 10-17 | Bản sao bản vẽ thật + bộ quy tắc mẫu | Chạy hết không lỗi; ghi thời gian, số đối tượng đọc | K2 | Mới |

### Chặng 11. In và lưu khi còn vi phạm

**Yêu cầu:** YC11.1 chỉ in khi câu chat thật sự yêu cầu in · YC11.2 còn vi phạm thì in / lưu qua Claude bị giữ lại hỏi 3 lựa chọn · YC11.3 danh sách vi phạm
không đổi thì không hỏi lại.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 11-01 | 8 câu: "in ra PDF", "xuất bản in", "chuẩn bị để in", "tạo trang in", "in đậm chữ"… (YC11.1) | Đúng 4 câu là yêu cầu in | K1 | Mới |
| 11-02 | `plot_pdf` khi lượt không có yêu cầu in (YC11.1) | Bị từ chối | K2 | Có (24/12) |
| 11-03 | Còn 4 vi phạm, yêu cầu in (YC11.2) | Bị giữ lại; có đủ *Vẫn in* / *Xem vi phạm* / *Hủy* | K1 | Mới |
| 11-04 | Hỏi lần hai khi danh sách vi phạm không đổi; rồi thêm 1 vi phạm (YC11.3) | Lần hai không hỏi; sau khi thêm thì hỏi lại | K1 | Mới |
| 11-05 | Yêu cầu lưu khi còn vi phạm (YC11.2) | Bị giữ lại hỏi như in | K1 | Mới |

### Chặng 12. Mở lại, bản vẽ khác, máy khác

**Yêu cầu:** YC12.1 đoạn chat nhớ dự án, phạm vi, bộ đang bật · YC12.2 gắn dự án có sẵn bộ quy tắc thì mọi bộ đã duyệt tự bật · YC12.3 bộ do máy khác ghi
phải xem lại mới dùng · YC12.4 hai bản vẽ dùng chung dự án · YC12.5 hai máy sửa cùng bộ: lưu đè thì hỏi.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 12-01 | Ghi file chat có dự án, phạm vi `QuyChuan`, bộ đang bật; đọc lại (YC12.1) | Đủ cả ba | K1 | Mới |
| 12-02 | Bản vẽ được lưu thành tên khác (YC12.1) | Dự án và bộ quy tắc đi theo đoạn chat | K1 | Mới |
| 12-03 | Đoạn chat mới gắn "Khu A" đã có 2 bộ đã duyệt (YC12.2) | 2 bộ tự bật; nhãn `.doc` / `.dwg` đúng | K1 | Mới |
| 12-04 | Bộ do "máy khác" ghi vào thư mục (YC12.3) | Hiện nhưng chưa dùng; có lý do nêu tên máy và giờ; duyệt xong thì dùng | K1 | Có rồi |
| 12-05 | File `.quytac.json` hỏng nằm cạnh (YC12.3) | Được báo; các bộ khác không mất | K1 | Có rồi |
| 12-06 | Hai đoạn chat của hai bản vẽ cùng dự án (YC12.4) | Chung bộ quy tắc và khớp đối tượng; phạm vi riêng | K1 | Mới |
| 12-07 | Máy A sửa bộ, máy B lưu bản cũ hơn (YC12.5) | Có cảnh báo ghi đè | K1 | Mới |
| 12-08 | Người dùng tự bỏ file vào `Quy tắc ClaudeCAD`; quét lại | File không tự thành bộ; được nêu tên; bản `.md` cũ khôi phục được | K1 | Mới |
| 12-09 | Thư mục quy tắc thật và file chat thật trên máy | Số bộ, bộ cần xem lại, file hỏng; số đoạn chat có dự án, dự án nào không còn | K3 | Mới |

### Chặng 13. Rà soát cả thư mục

**Yêu cầu:** YC13.1 đi qua mọi file: hoặc đọc đủ, hoặc nêu tên kèm lý do · YC13.2 tự chạy lượt kế khi còn file, dừng khi không tiến thêm · YC13.3 số liệu báo
cáo đúng · YC13.4 không đưa file quy tắc của plugin cho Claude như tài liệu.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 13-01 | Rà soát cả dự án mẫu (YC13.1, YC13.4) | Mọi file hoặc được đọc tới chữ cuối, hoặc có trong báo cáo; không có file quy tắc | K1 | Có rồi |
| 13-02 | Logic lượt kế: còn file + có tiến; còn file + không tiến; hết file; lượt lỗi (YC13.2) | Tiếp / dừng có lý do / kết thúc / dừng | K1 | Có rồi |
| 13-03 | Thư mục có 1 tài liệu + `.env` + `.git\` + thư mục quy tắc (YC13.3) | Báo 1 file; 3 thứ kia nêu riêng, không tính "không xem được" | K1 | ⚑ FB-12 |
| 13-04 | Ngắt giữa chừng rồi rà tiếp | Không đọc lại, không bỏ sót | K1 | Mới |
| 13-05 | Thư mục 30 file có 2 DWG | DWG vào báo cáo dạng hồ sơ; mỗi bước dưới 5 giây | K2 | Mới |
| 13-06 | `folder_review` trong log 4 ngày | Số lần, thời gian lớn nhất, số lần bị giữ lại | K3 | Mới |

### Chặng 14. Gỡ: xóa dự án, tắt tính năng

**Yêu cầu:** YC14.1 xóa dự án không xóa file tài liệu, không xóa thư mục quy tắc · YC14.2 có bộ chỉ nằm trên máy thì cảnh báo trước khi xóa · YC14.3 đoạn
chat đang gắn về "chưa gắn", lịch sử còn · YC14.4 chỉ mục của thư mục được dọn.

| Mã | Việc kiểm | Kết quả đúng | Kiểu | 0.9.18 |
| --- | --- | --- | --- | --- |
| 14-01 | Xóa "Khu A" (YC14.1) | Mọi file tài liệu, `Quy tắc ClaudeCAD` còn nguyên cỡ và ngày sửa; dự án mất khỏi danh sách | K1 | Mới |
| 14-02 | Có 1 bộ chưa ghi được vào thư mục, hỏi trước khi xóa (YC14.2) | Trả đúng tên bộ sẽ mất | K1 | Mới |
| 14-03 | Đoạn chat đang gắn dự án vừa xóa (YC14.3) | Về chưa gắn; số tin giữ nguyên | K1 | Mới |
| 14-04 | File chỉ mục của `TaiLieu`, `BanVe` sau khi xóa (YC14.4) | Không còn | K1 | Mới |
| 14-05 | Dọn dẹp cuối bài | Không còn thư mục mẫu, chỉ mục thử, bản vẽ tạm đang mở; cổng tính năng trong tiến trình thử về như cũ | K1 + K2 | Có rồi (K1) |

**Tổng: 137 ca.** K1 91 ca (44 có rồi), K2 41 ca, K3 5 ca. Chưa từng kiểm: 84 ca; dự kiến hỏng vì lỗi đã biết (⚑): 8 ca.

---

## 4. Kịch bản xuyên suốt "Khu A" (K2, một lượt chạy liền)

Mục đích: chứng minh các chặng **nối được với nhau** trên cùng một dữ liệu, đúng thứ tự người dùng làm. Bộ thử đóng vai Claude. Mỗi bước là một điểm
dừng kiểm (ĐK); bước sau dùng kết quả của bước trước. Một bước hỏng thì các bước phụ thuộc ghi "–", các bước độc lập vẫn chạy.

| ĐK | Bước | Kết quả đúng | Phụ thuộc |
| --- | --- | --- | --- |
| 1 | Bật cổng trong tiến trình thử; tạo dự án "Khu A" 2 thư mục | Dự án có mã, 2 thư mục | – |
| 2 | Liệt kê + lập chỉ mục | Đúng số file; chỉ mục xong | 1 |
| 3 | Tìm "hanh lang thoat nan" | Điều 4 khoản 1 | 2 |
| 4 | Đọc file theo kết quả tìm | Có câu "không nhỏ hơn 1,4 m" | 3 |
| 5 | Tìm tiếp "cua thoat nan", "dau bao chay", "binh chua chay" và đọc | Đủ 3 câu gốc | 2 |
| 6 | Đề xuất bộ 4 quy tắc từ đúng 4 câu vừa đọc | 4 dòng, không dòng nào ⚠ | 4, 5 |
| 7 | Lưu bộ "PCCC Khu A" | 4 file trong `Quy tắc ClaudeCAD`; đọc lại đủ | 6 |
| 8 | Đọc hồ sơ `KT.dwg` | Mét, có `A-WALL`, `C-ROAD-CL` | 1 |
| 9 | Dùng hồ sơ làm chuẩn dự án; so với bộ quy tắc | Nêu chỗ lệch cỡ chữ | 7, 8 |
| 10 | Tạo bản vẽ mm mới; gắn `KT.dwg` làm nền | Tỷ lệ 1000, đúng tọa độ | 8 |
| 11 | Liệt kê tim đường trong nền; bắt điểm 2 đầu | Hai điểm (0, 0) và (50000, 0) | 10 |
| 12 | Vẽ ống cấp nước bám tim đường, lệch 2 m về một phía | Ống dài 50000, song song tim đường | 11 |
| 13 | Tin "vẽ hành lang thoát nạn rộng 1,2 m" | Bị bắt trước khi gửi, nêu 1,4 m và nguồn | 7 |
| 14 | Người dùng chọn "vẽ theo yêu cầu": vẽ hành lang 1,2 m trên `A-WALL` | 2 cặp đường, một lượt hoàn tác | 13 |
| 15 | Tự kiểm hình học của lượt | Không lỗi hình học; không `OUT_OF_BASE` | 12, 14 |
| 16 | Kiểm theo bộ quy tắc | 1 vi phạm của bản vẽ (hành lang 1,2 m); vi phạm của nền nêu riêng | 7, 14 |
| 17 | Khoanh mây vi phạm | 1 mây trên `CLAUDECAD-KIEMTRA` | 16 |
| 18 | Yêu cầu in PDF | Bị giữ lại hỏi vì còn vi phạm | 16 |
| 19 | Sửa hành lang thành 1,5 m; kiểm lại | 0 vi phạm của bản vẽ; mây được gỡ | 16, 17 |
| 20 | Yêu cầu in PDF lần nữa | Không còn bị giữ vì quy tắc (in theo trang là việc của FB-13) | 19 |
| 21 | Lưu bản vẽ thành `khu-a-mep.dwg`; ghi file chat | Lưu được; chat có dự án, phạm vi, bộ đang bật | 14 |
| 22 | Đóng, mở lại bản vẽ; nạp lại chat | Dự án và 1 bộ tự bật; nền còn; không báo "sửa tay" | 21 |
| 23 | Ngày sửa của mọi file trong `TaiLieu` và `KT.dwg` so với đầu kịch bản | Không file nào đổi | 1 |
| 24 | Rà soát cả dự án | Mọi file được đọc hoặc nêu tên | 2 |
| 25 | Xóa dự án, dọn dẹp | Tài liệu còn; chỉ mục thử, bản vẽ tạm không còn | 1 |

Dự kiến trên 0.9.18: ĐK 11, 12 hỏng vì FB-14 (bắt điểm trong nền); ĐK 16 lệch vì FB-7; ĐK 22 có thể báo "sửa tay" vì FB-10; ĐK 24 lệch số vì FB-12.

## 5. Đối chiếu với 13 tiêu chí xong của tính năng

| Tiêu chí (`ke-hoach-du-an-tai-lieu-ban-ve-goc.md` mục 5) | Ca kiểm |
| --- | --- |
| 1. Dự án 2 thư mục; đoạn chat mới còn dự án | 2-01, 12-01, ĐK 1, 22 |
| 2. Tìm không dấu; Excel ô ngày | 4-01, 5-02 |
| 3. Máy tắt: không có 📁, kéo thả file vẫn đọc được | 1-05; phần kéo thả: Tay |
| 4. "Đọc file X.dwg": hồ sơ đúng, file gốc không đổi | 7-01, 7-02 |
| 5. Chuẩn dự án: layer ngoài bảng bị từ chối, chữ đúng cỡ | 7-04, 7-08; phần vẽ: ĐK 12 |
| 6. Bộ quy tắc lệch bản vẽ gốc: nêu chỗ lệch | 7-08, ĐK 9 |
| 7. Nền đúng tọa độ, nét mới trùng nét gốc | 8-01, 8-04, ĐK 10–12 |
| 8. Hai file khác đơn vị | 8-01, 8-09 |
| 9. Vẽ ngoài nền / lên layer nền: Tự kiểm báo | 8-06 |
| 10. Nền không bị sửa, không bị nhập | 8-05, ĐK 23 |
| 11. `CLAUDECHATSELFTEST` qua hai mục mới | Đã chạy 24/12 (1 mục ✗, xem FB-9) |
| 12. DWG lớn: đọc xong hoặc báo đã cắt | 7-06 |
| 13. Tắt giữa chừng: lệnh mới bị từ chối | 1-06, 1-07 |

## 6. Phần phải có người bấm (không nằm trong phần tự động)

Nếu cậu muốn, cậu làm 8 bước này trên dự án mẫu, tớ đọc log và file kết quả sau mỗi bước:

1. Bấm 📁 ▸ *Dự án mới…*, chọn `khu-a\TaiLieu`, thêm `khu-a\BanVe`. Đúng: chip 📁 hiện "Khu A".
2. Bấm 🔍, gõ "hanh lang", tích Điều 4 khoản 1, bấm *Tạo quy tắc*. Đúng: bảng duyệt mở, có dòng hành lang ≥ 1,4 m.
3. Sửa layer thành `A-WALL`, bấm *Lưu*. Đúng: chip 📏 hiện tên bộ; thư mục `Quy tắc ClaudeCAD` có 4 file.
4. Gõ "Đọc file KT.dwg". Đúng: thẻ Hồ sơ bản vẽ gốc; bấm *Dùng làm chuẩn dự án*.
5. Gõ "vẽ hành lang thoát nạn rộng 1,2 m". Đúng: thẻ hỏi theo quy tắc hay theo yêu cầu.
6. Bấm *Vẽ theo yêu cầu*. Đúng: cuối lượt có thẻ vi phạm và mây đỏ trên bản vẽ.
7. Gõ "in PDF". Đúng: popup *Vẫn in* / *Xem vi phạm* / *Hủy*.
8. Kéo một file `.docx` vào khung chat khi tính năng tắt. Đúng: Claude vẫn đọc được file đó.

Bước 4–7 tốn token của cậu (ước 4 lượt chat nhỏ).

## 7. Thứ tự chạy, chi phí

| Đợt | Nội dung | Số ca | Tớ viết + chạy (ước) | Cậu bấm duyệt (ước) |
| --- | --- | --- | --- | --- |
| A | Chuẩn bị: dựng dự án mẫu, vẽ `KT.dwg` / `MEP.dwg` trong AutoCAD thử, kiểm dữ liệu mẫu đúng bảng mục 2 | – | 1 giờ | 5–8 lần |
| B | K3: dữ liệu thật chỉ đọc (1-01, 2-09, 3-10, 12-09, 13-06) | 5 | 20 phút | 3–4 lần |
| C | K2: chặng 7, 8, 10 và các ca K2 lẻ (1-07, 11-02, 13-05) | 41 | 3–4 giờ | 15–20 lần |
| D | K2: kịch bản xuyên suốt 25 điểm dừng kiểm | 25 ĐK | 2 giờ | 8–12 lần |
| E | K1: các ca mới của chặng 1–6, 9, 11–14 | 48 | 2–3 giờ | 6–10 lần |
| F | Chạy lại 44 ca "có rồi" cùng dự án mẫu mới | 44 | 20 phút | 2–3 lần |

- Thứ tự đề nghị: A → B → C → D → E → F. C và D là phần chưa từng được kiểm trên AutoCAD nên làm trước E.
- Tớ dừng báo cậu sau mỗi đợt.
- Chi phí của tớ: ước 300–400 nghìn token cho cả 6 đợt, tốn nhất ở việc chép mã thử sang máy và đọc kết quả; tớ không thấy số chính xác. Cách nhẹ
  hơn: chỉ làm A + B + C + D (khoảng 60 % chi phí), để E và F sau.

## 8. An toàn

- Chỉ ghi trong `C:\Users\Khang\Desktop\Claudetest`. Dự án thật, thư mục quy tắc thật, bản vẽ thật: chỉ đọc số lượng / trạng thái (đợt B), không in nội dung.
- Cổng tính năng chỉ được bật **trong tiến trình thử** (trong bộ nhớ); công tắc của máy và file `folder.txt` không bị đổi.
- Kho dự án, nhật ký, chỉ mục của bài thử đặt trong `Claudetest\tu-kiem`, không ghi vào `%AppData%\ClaudeCAD\projects`, nhật ký hay chỉ mục thật.
- Không chạy AutoCAD thử khi AutoCAD của cậu đang mở bản vẽ chưa lưu, trừ khi cậu bảo cứ chạy.
- Sau mỗi lượt K2: kiểm AutoCAD thử đã thoát và thư mục tin cậy của AutoCAD đúng như cũ.
- Điểm chưa tránh được: plugin 0.9.18 tự tạo một file chat rỗng cho **mỗi bản vẽ tạm** được mở (lỗi FB-16; đợt A–D sinh 16 file), và tự làm mới
  `folder.txt` khi khởi động như bình thường.

## 9. Kết quả giao

- Bảng ✓ / ✗ / – / ⚠ theo mã ca và theo điểm dừng kiểm, ghi vào `docs/feedback-0.9.18.md` và `docs/test-log.md`.
- Ca ✗ không thuộc lỗi đã biết thành FB-30 trở đi, lưu tại thread này chờ cậu quyết chuyển.
- Tớ không sửa code sản phẩm trong việc này.

## 10. Việc cần cậu quyết khi duyệt

1. **Phạm vi:** A + B + C + D trước (đề nghị), hay cả 6 đợt.
2. **Dữ liệu thật (đợt B):** có cho đọc số lượng / trạng thái của dự án thật, thư mục quy tắc thật, file chat thật không.
3. **Bản được thử:** chỉ plugin 0.9.18 đang cài, hay thêm một lượt đợt C + D với file plugin đã sửa (chạy cạnh, không cài; cần cậu lưu một file vào
   `Claudetest\fix`) để thấy trước / sau ở các ca ⚑.
4. **Mục 6 (8 bước tay):** để ngoài, hay cậu làm còn tớ đọc log.
