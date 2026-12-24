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
| 3 | 4b Sửa nhiều file | Code xong, có test phần chạy lần lượt; chưa thử trên AutoCAD thật; giữ hay bỏ chờ phép đo |
| 3 | 6 Kích thước, ký hiệu trỏ tờ; 7 giao cắt; 13b đổi font | Code xong, có test phần tính; chưa thử trên AutoCAD thật |
| 4 | 8 Lần sửa, in cả bộ; phần nhiều file của 5 | Code xong, có test; phần in qua AutoCAD chưa thử thật |
| 5 | 9 Kiểm cả bộ, 10 sổ trình duyệt, nối góp ý với tờ | Code xong, có test; chưa thử trên AutoCAD thật |
| Hoàn thiện | Soát lại 14 việc so với kế hoạch (24/12, sau bộ cài 0.9.18.3) | Code xong, có test; **chưa có trong bộ cài nào** |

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

Tám bước, không chứa số liệu (có test canh). Thêm chi tiết khi các việc của đợt sau xong.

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

## Đợt 3

### 4b. Sửa file đang đóng

- `folder_edit` (`Core/FolderTools.Edit.cs`, `Core/SheetBatch.cs`, `Drawing/SheetFileEditor.cs`): `plan` chỉ đọc và liệt kê; thẻ hỏi do plugin tự ghi danh
  sách file; `run` chỉ chạy đúng kế hoạch đã hiện trên thẻ, một lần đồng ý chạy một kế hoạch.
- Mỗi file: kiểm có ai đang mở không → chép bản cũ vào `Shop ClaudeCAD\Bản sao\<ngày giờ>` → ghi ra file tạm → đọc lại so với bản cũ (chỉ được khác đúng
  chỗ đã duyệt) → mới thay file. Lỗi ở bước nào thì file gốc còn nguyên. `restore` lấy lại bản cũ.
- Tạo file mới từ file khung tên, gắn mặt bằng chung làm nền. Không bao giờ ghi đè file đã có.

### 6. Kích thước và ký hiệu

- `dim_chain`: chuỗi kích thước theo trục / tường. Kích thước đi theo hình khi lệnh của plugin sửa hình. AutoCAD .NET không có cách gắn
  kích thước liên kết (DIMASSOC) từ code, nên người dùng tự kéo hình bằng tay thì phải bảo "cập nhật kích thước".
- `sheet_ref`: ký hiệu cắt / chi tiết nhớ khung tên của tờ đích, không nhớ chữ. Đổi số tờ thì ký hiệu trong bản vẽ đang mở đổi theo;
  ở file khác thì `folder_sheets` báo lệch, `folder_edit` sửa.

### 7. Giao cắt

- `find_crossings`: hai nhóm layer, đi vào block và nền. Chỉ xét mặt bằng; cao độ là chữ ghi gần đó.

### 13b. Đổi font cũ

- `convert_fonts`: xem trước, hỏi, rồi đổi trong một lần hoàn tác. Còn một chữ không chắc bảng mã thì giữ nguyên cả kiểu chữ đó.

## Đợt 4

- **Lần sửa:** `folder_sheets` `revise` chỉ tăng đúng tờ được nêu; `shop_table` kind `revisions`; `draw_revcloud` có `rev`. Khung tên khác danh sách thì báo.
- **In cả bộ:** `folder_plot` theo thứ tự danh sách, từng PDF hoặc gộp. Bản vẽ đang làm in như `plot_pdf`; file khác in bằng lệnh Publish của AutoCAD nên
  không chuyển cửa sổ, lượt chat không bị dừng. Gộp xong đếm lại số trang. Thiếu tờ thì không gộp, nêu tên file.
  Trang chưa đặt sẵn để in ra PDF, hoặc khung tên nằm trong Model: plugin chép file ra thư mục tạm của máy, đặt khổ giấy và bảng nét in trên bản chép rồi in bản đó;
  file gốc không bị ghi. Mỗi tờ dùng bảng nét in của chính nó, đổi chung bằng `plot_style`.
- **Khối lượng nhiều file:** `folder_quantities`. Nền dùng chung tính một lần. Có file chưa đọc hết thì không ra số tổng.

## Đợt 5

- **Kiểm cả bộ:** `folder_check` gom theo từng tờ, kèm quy tắc và nguồn. Câu kết luận do plugin viết; chưa có quy tắc thì ghi rõ không kết luận đạt.
  Phần lỗi vẽ chung của file lớn được chia ô mà kiểm, tối đa 40 giây mỗi file; không kịp thì báo tên file. Báo cả chuỗi kích thước không còn khớp hình.
- **Quy tắc về tờ:** `sheet_rules`, lưu ở `Quy tắc ClaudeCAD\Quy tắc về tờ.quytac-to.json`, kèm chuẩn layer / cỡ chữ. File riêng nên bản 0.9.18 không đọc và không làm hỏng.
  Máy khác phải duyệt lại mới dùng.
- **Sổ trình duyệt:** `folder_sheets` `submit` / `result` / `log`, xuất Excel.
- **Góp ý trên PDF:** `markups` cho biết trang nào là tờ nào theo số tờ ở góc khung tên; không chắc thì báo, không đoán.
  `folder_sheets` `comments` đưa góp ý vào sổ, `comment` ghi đã sửa / không sửa (`Core/ShopComments.cs`). Góp ý còn mở hiện trong `folder_check`.
- **Nhiều máy cùng làm:** `Core/ShopMerge.cs`. Khóa file `danh-sach-to.shop.json.lock` lúc ghi; máy ghi lúc mất mạng, hoặc bị dịch vụ đồng bộ đè, thì lần sau tự gộp theo từng tờ, từng lần sửa,
  từng góp ý (so với bản chung trước đó, không so đồng hồ). Cùng một chỗ ghi khác nhau: giữ cả hai trong mục `conflicts`, người dùng chọn bằng action `settle`. Mỗi máy đều cần bản plugin có phần này.
- **Nhắc trước khi in:** `folder_plot` nêu góp ý còn mở, lần sửa chưa ghi, kích thước lệch của đúng các tờ sẽ in; còn thì chưa in, người dùng chọn cứ in mới truyền `print_anyway`.
- **Xong góp ý, duyệt một lần:** `finish_comments` (`Core/CommentFinish.cs`, `Drawing/CommentTools.cs`): lần sửa, khung tên, bảng, mây, sổ góp ý. Lần sửa chưa trình thì dùng tiếp. Tờ ở file đang đóng: khung tên hỏi riêng.
- **Tới chỗ góp ý:** `go_to_comment`, hoặc bấm liên kết `gopy:<số>` trong khung chat. Vị trí tính theo tỷ lệ trang PDF, khung đỏ tạm 8 giây, không vẽ gì vào bản vẽ.
- **Hồ sơ mỗi lần trình:** `folder_submit` (`Core/FolderTools.Submit.cs`): `Shop ClaudeCAD\Trình duyệt\<ngày>` gồm PDF in mới, DWG kèm nền và ảnh, `Phieu trinh.xlsx` (phiếu và danh mục), `ho-so.json` (dấu SHA-256).
  Gom ở thư mục tạm, đủ hết mới đổi tên và ghi sổ trình duyệt; file để chỉ đọc. `list` báo file nào bị sửa hoặc mất. Bản vẽ gắn nền bằng đường dẫn đầy đủ thì bản DWG trong hồ sơ vẫn trỏ về file gốc.
- **So hai lần trình:** `folder_submit` action `compare` (`Core/FolderTools.Compare.cs`, `Core/ShopDiff.cs`): hồ sơ với bản vẽ bây giờ hoặc với hồ sơ khác, theo từng tờ, kèm chữ cũ → mới và vùng đổi. Báo tờ đã đổi mà chưa ghi lần sửa, nền đã đổi,
  bản trong hồ sơ bị sửa. Đọc không hết thì báo chưa so được, không kết luận. Không so màu, nét, lực nét, chữ trong bảng.
- **Dọn lỗi an toàn nhiều file:** `folder_edit` với `fix_safe` (`Core/FolderTools.SafeFix.cs`, `Drawing/SheetFileEditor.cs`): chỉ nét trùng hoàn toàn, nét dài gần 0, polyline đã khép mà chưa đóng. Khác màu / nét / bề rộng, layer khóa, đang được
  hatch / kích thước / group dùng hoặc có dữ liệu riêng thì để nguyên. Vẫn qua thẻ, giữ bản sao, đếm lại sau khi ghi.
- **Bảng tình trạng các tờ:** menu 📁 hoặc `folder_sheets` action `board` (`Core/ShopBoard.cs`, `UI/ChatControl.Board.cs`). Suy từ danh sách tờ và các sổ, không đọc bản vẽ, không tốn lượt Claude khi mở từ menu.
- **Giữ lịch sử tờ:** đổi tên, dời hay tạm mất file DWG thì lần sửa và lần trình không mất; thấy lại tờ cùng số thì trả về (`ShopProject.ReturnHistory`).

## Cần chủ dự án thử trên AutoCAD thật

Hướng dẫn từng bước kèm link: `docs/huong-dan-thu-shop.md`.

1. DWG có chữ `.VnTime` / `VNI-Times`: hỏi "đọc các ghi chú trong bản vẽ", chữ phải đúng tiếng Việt; sửa một ghi chú, chữ trên bản vẽ không vỡ.
2. File shop đang đóng trong thư mục dự án: hỏi "file này có những tờ nào", số tờ / tên tờ / tỷ lệ phải khớp.
3. Rút chuẩn từ file mẫu: thẻ có kiểu kích thước, khung tên, tỷ lệ, mẫu đánh số.
4. "Chụp trang in … cho tớ xem": ảnh phải giống tờ in ra, có khung tên.
5. "Lập danh sách tờ của dự án": số tờ, tên tờ khớp; đổi một ô khung tên chưa lưu rồi hỏi lại, phải thấy ô mới.
6. "Lập bảng khối lượng cửa, đặt vào bản vẽ": số khớp đếm tay. Thêm một cửa rồi "cập nhật bảng". Bấm U một lần là bảng về như trước.
7. "Xuất bảng ra Excel": mở được bằng Excel, lần hai phải hỏi ghi đè.
8. PDF scan và PDF có góp ý: hỏi nội dung, so với bản gốc.
9. Trên **bản sao** một bộ nhiều file: "Đổi ngày trong khung tên cả bộ thành …". Thẻ phải ghi đủ file; đồng ý rồi mở vài file kiểm. Bấm giờ, so với làm tay.
10. "Ghi kích thước theo trục phía dưới mặt bằng", rồi "dời trục 2 sang phải 200": kích thước phải đổi theo.
11. "Đặt ký hiệu chi tiết 1 trỏ tới tờ …", đổi số tờ đó: ký hiệu phải đổi theo.
12. "Liệt kê chỗ ống gió cắt ống nước": so với người soát.
13. "In cả bộ, gộp một PDF": đủ tờ, đúng thứ tự, đúng khổ giấy và nét in; cửa sổ bản vẽ đang mở không đổi.
14. "Tính số cửa cả bộ": so với đếm tay, nền chung không bị cộng hai lần.
    (Trước đó: đóng một file có khung tên nằm trong Model rồi in cả bộ, xem khổ giấy và chiều giấy.)
15. "Kiểm cả bộ trước khi trình": lần đầu khi chưa có quy tắc, lần sau khi đã duyệt quy tắc về tờ.
