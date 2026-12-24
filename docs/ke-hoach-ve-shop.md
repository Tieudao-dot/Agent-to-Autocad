# Vẽ shop drawing: kế hoạch và sổ thực hiện

Bản kế hoạch gốc: tab "Kế hoạch ClaudeCAD" (chủ dự án giữ). File này ghi cách làm thật và trạng thái từng việc.
Nhánh: `claude/optimistic-brown-4npdn8`, tách từ 0.9.18 (b5eb90a). `main` không đổi. CI và bộ cài thử chạy ở kho
`deptraibietdesign-coder/claudecad-ci`.

## Đã chốt với chủ dự án

- Sửa file đang đóng phải hỏi trước và giữ bản sao.
- Việc 4b (sửa lần lượt nhiều file) chỉ giữ nếu đỡ công hơn khách làm tay, đo bằng bộ mẫu thật cuối đợt 3.
- Excel và PDF lưu ở một thư mục con trong thư mục dự án; hỏi trước khi ghi đè.
- Quy trình riêng cho cơ điện, kết cấu, kiến trúc, hạ tầng để giai đoạn sau.

## Trạng thái

| Đợt | Việc | Trạng thái |
| --- | --- | --- |
| 1 | 13a Đọc chữ TCVN3 / VNI | Code xong, có test; chưa thử trên AutoCAD thật |
| 1 | 14 Trang in, khung tên của file đang đóng | Code xong, có test; chưa thử trên AutoCAD thật |
| 1 | 2 Rút đủ chuẩn từ DWG mẫu | Code xong, có test; chưa thử trên AutoCAD thật |
| 1 | 3 Chụp trang in | Code xong; chưa thử trên AutoCAD thật |
| 1 | 1 Skill quy trình shop (khung) | Code xong, có test |
| 2 | 12 PDF scan, phần đọc của 11 | Code xong, có test; chưa thử với file thật |
| 2 | 4a Danh sách tờ, 5 đánh số + khối lượng | Code xong, có test phần tính; chưa thử trên AutoCAD thật |
| 3 | 4b, 6, 7, 13b | Chưa làm |
| 4 | 8, phần nhiều file của 5 | Chưa làm |
| 5 | 9, 10, phần nối tờ của 11 | Chưa làm |

## Đợt 1

### 13a. Chữ font cũ

- `Core/LegacyVietnamese.cs`: nhận bảng mã theo **font của text style** (`.Vn…` = TCVN3, `VNI-…` = VNI), đổi ra Unicode khi đọc.
  MText đổi font giữa dòng thì đổi theo từng đoạn. Không chắc thì giữ nguyên chữ và báo, không đoán.
- `Drawing/LegacyText.cs` nối vào mọi chỗ đọc chữ của bản vẽ đang mở; `Drawing/FolderCadTools.cs` cho file đang đóng.
- `edit_text` ghi ngược về đúng mã của font cũ; font không có ký tự đó thì báo lỗi, không ghi chữ hỏng. Đổi hẳn font là việc 13b.

### 14. Trang in, khung tên của file đang đóng

- `folder_cad_profile` có thêm `sheets`: từng trang in theo thứ tự tab, khổ giấy, tỷ lệ khung nhìn, khung tên (số tờ, tên tờ, mọi ô).
  Khung tên nằm trong mô hình thì ở `title_blocks_in_model`.
- Nhận khung tên theo tên ô / câu nhắc của block. Khung tên vẽ bằng chữ rời thì trả chữ và báo là không đoán.
- `folder_cad_entities` nhận `layout` để đọc đối tượng của một trang.

### 2. Rút chuẩn

- `folder_cad_standard` nhận thêm `dim_styles`, `title_block`, `symbols`. Tỷ lệ khung nhìn và mẫu đánh số do plugin tự lấy.
- Plugin chỉ giữ thứ có thật trong file. Vẫn phải bấm duyệt trên thẻ mới có hiệu lực.
- Lưu chung file chuẩn dự án cũ, ở các mục có đuôi "(chuẩn dự án)". Bản 0.9.18 đọc file này vẫn được, chỉ bỏ qua các mục mới.

### 3. Chụp trang in

- `capture_view` nhận `layout`. Plugin in trang ra PDF tạm bằng đúng mã của `plot_pdf`, rồi dựng ảnh bằng bộ đọc PDF có sẵn của
  Windows (`Core/PdfRaster.cs`, chạy qua Windows PowerShell ở tiến trình riêng). File tạm bị xóa ngay.
- `p1` / `p2` (mm trên giấy) phóng to một vùng, ví dụ khung tên.
- Máy công ty chặn PowerShell, hoặc Windows cũ hơn 10: báo rõ, dùng số liệu thay cho ảnh.

### 1. Skill `quy-trinh-shop`

Bảy bước, không chứa số liệu (có test canh). Thêm chi tiết khi các việc của đợt sau xong.

## Đợt 2

### 12. PDF scan và phần đọc của 11

- `folder_read` / `attached_read` với `look`: dựng trang PDF thành ảnh để đọc (`region` để phóng to). Chữ đọc được lưu lại bằng `save_text`
  nên lần sau tìm được bằng `folder_search`; kết quả luôn ghi rõ là chữ đọc từ ảnh.
- `markups`: liệt kê ghi chú người duyệt viết trên PDF, kèm trang, người viết, vùng (`Core/PdfLook.cs`).

### 4a. Danh sách tờ, khung tên

- `folder_sheets` (`Core/FolderTools.Sheets.cs`): quét khung tên mọi DWG / DXF của dự án. Bản vẽ đang mở thì đọc phần đang có trên màn hình.
  Mỗi lần gọi khoảng 60 giây, còn file thì gọi tiếp. Báo số trùng, thiếu, tỷ lệ lệch khung nhìn, file không đọc được.
- Danh sách lưu ở `Shop ClaudeCAD\danh-sach-to.shop.json` trong thư mục đầu của dự án + một bản trên máy (`Core/ShopData.cs`); đọc bản mới hơn.
- `update_sheet`: sửa ô khung tên, đổi tên tab, cập nhật luôn bảng danh mục trong bản vẽ.

### 5. Đánh số, khối lượng, Excel

- `shop_table`: bảng danh mục hoặc khối lượng do plugin tính (`Core/Quantities.cs`), trả lời trong chat hoặc chèn vào bản vẽ. Bảng nhớ
  cách tính trong chính nó nên cập nhật lại được. Đọc chưa hết bản vẽ thì không ra số.
- Mặc định không tính đối tượng ẩn, bản vẽ nền, bên trong block; bỏ gì đều báo.
- `number_blocks`: đánh số ký hiệu theo hàng hoặc cột.
- `export_excel` (`Core/XlsxWriter.cs`): chỉ chạy khi người dùng yêu cầu, ghi vào `Shop ClaudeCAD`, đã có thì hỏi.
- `plot_pdf` của bản vẽ thuộc dự án: mặc định vào `Shop ClaudeCAD`, đã có thì hỏi. Bản vẽ ngoài dự án như cũ.

## Cần chủ dự án thử trên AutoCAD thật

1. DWG có chữ `.VnTime` / `VNI-Times`: hỏi "đọc các ghi chú trong bản vẽ", chữ phải đúng tiếng Việt; sửa một ghi chú, chữ trên bản vẽ không vỡ.
2. File shop đang đóng trong thư mục dự án: hỏi "file này có những tờ nào", số tờ / tên tờ / tỷ lệ phải khớp.
3. Rút chuẩn từ file mẫu: thẻ có kiểu kích thước, khung tên, tỷ lệ, mẫu đánh số.
4. "Chụp trang in … cho tớ xem": ảnh phải giống tờ in ra, có khung tên.
5. "Lập danh sách tờ của dự án": số tờ, tên tờ khớp; đổi một ô khung tên chưa lưu rồi hỏi lại, phải thấy ô mới.
6. "Lập bảng khối lượng cửa, đặt vào bản vẽ": số khớp đếm tay. Thêm một cửa rồi "cập nhật bảng". Bấm U một lần là bảng về như trước.
7. "Xuất bảng ra Excel": mở được bằng Excel, lần hai phải hỏi ghi đè.
8. PDF scan và PDF có góp ý: hỏi nội dung, so với bản gốc.
