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
| 2 | 4a, 5, 12, phần đọc của 11 | Chưa làm |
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

## Cần chủ dự án thử trên AutoCAD thật

1. DWG có chữ `.VnTime` / `VNI-Times`: hỏi "đọc các ghi chú trong bản vẽ", chữ phải đúng tiếng Việt; sửa một ghi chú, chữ trên bản vẽ không vỡ.
2. File shop đang đóng trong thư mục dự án: hỏi "file này có những tờ nào", số tờ / tên tờ / tỷ lệ phải khớp.
3. Rút chuẩn từ file mẫu: thẻ có kiểu kích thước, khung tên, tỷ lệ, mẫu đánh số.
4. "Chụp trang in … cho tớ xem": ảnh phải giống tờ in ra, có khung tên.
