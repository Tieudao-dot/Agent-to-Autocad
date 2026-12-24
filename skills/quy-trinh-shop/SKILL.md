---
name: quy-trinh-shop
description: "Quy trình làm một bộ bản vẽ shop (shop drawing) 2D từ đầu tới lúc trình duyệt: đọc bản mẫu, chốt chuẩn, lập danh sách tờ, dựng tờ, tự kiểm, in, sửa theo góp ý. Dùng khi người dùng nói 'vẽ shop', 'shop drawing', 'bản vẽ thi công chi tiết', 'triển khai shop', 'lập bộ bản vẽ', 'danh mục bản vẽ', 'trình duyệt', 'sửa theo góp ý tư vấn'. Dùng cho mọi bộ môn; số liệu lấy từ bản mẫu và quy tắc của dự án."
---

# Quy trình vẽ shop

Skill này chỉ nói **làm gì trước, làm gì sau**. Nó không có số liệu nào: layer, cỡ chữ, khung tên, tỷ lệ, cách đánh số đều lấy từ bản mẫu, bộ quy tắc của dự án, hoặc người dùng. Thiếu thì hỏi, không tự đặt.

Nguyên tắc chung:

- Mỗi lần chỉ làm một bước, xong thì báo ngắn và nói bước tiếp theo. Người dùng muốn vào thẳng một bước thì làm bước đó, không bắt đi từ đầu.
- Nói rõ đã đọc file nào, tờ nào, và chỗ nào chưa đọc được.
- Không in, không lưu, không ghi đè file khi người dùng chưa yêu cầu.
- Hỏi gộp bằng một lần `ask_user`, chỉ hỏi điều làm thay đổi bản vẽ.

## Bước 1: Đọc bản mẫu

1. `folder_list` để biết có những file nào. Chưa gắn thư mục dự án thì nhờ người dùng bấm 📁, hoặc làm với bản vẽ đang mở (`get_drawing_info`, `list_layouts`, `list_layers`, `list_styles`, `list_block_defs`).
2. Hỏi người dùng file nào là **mẫu đã được duyệt** nếu tên file không nói rõ. Không lấy bừa một file làm mẫu.
3. `folder_cad_profile` cho file mẫu. Xem: đơn vị, layer, cỡ chữ, kiểu kích thước đang dùng, và mục `sheets` (khổ giấy, tỷ lệ khung nhìn, khung tên, số tờ, tên tờ).
4. Có tài liệu chỉ dẫn, yêu cầu trình duyệt, quy định đánh số thì đọc bằng `folder_review` hoặc `folder_search`, rồi đề xuất bộ quy tắc bằng `propose_rule_set`.

Báo lại ngay, không tự xử lý, khi:

- `title_note` cho biết khung tên là chữ rời hoặc không nhận ra ô số tờ: hỏi người dùng số tờ và tên tờ nằm ở đâu.
- Có ghi chú chữ font cũ không rõ bảng mã: đưa vài ví dụ, hỏi người dùng nội dung đúng.
- Bản vẽ không đặt đơn vị, hoặc đọc chưa hết.

## Bước 2: Chốt chuẩn

1. Gọi `folder_cad_standard` một lần với: `layers`, `texts` + `scale`, `dim_styles`, `title_block`, `symbols`. Chỉ đưa thứ có trong file mẫu; ô khung tên nào plugin đã tự nhận đúng thì không cần ghi `tags`.
2. Kết thúc lượt, nhờ người dùng xem thẻ. **Chuẩn chỉ có hiệu lực khi người dùng bấm "Dùng làm chuẩn dự án".**
3. Bản mẫu trái bộ quy tắc của dự án thì bộ quy tắc thắng; nói rõ chỗ lệch.

Dự án đã có chuẩn (dòng `[Chuẩn từ bản vẽ gốc …]`) thì dùng luôn, không rút lại trừ khi người dùng đưa mẫu mới.

## Bước 3: Lập danh sách tờ

1. Hỏi một lần: bộ này là **một file nhiều tờ** hay **mỗi tờ một file**. Bộ có sẵn thì xem file mẫu mà biết, chỉ xác nhận lại.
2. `folder_sheets` action `scan`: plugin đọc khung tên của cả bộ. Trả `more` thì gọi tiếp tới khi `done`, chưa xong thì chưa kết luận thiếu tờ. Chưa có dự án thì dùng `shop_table` kind `sheets` cho bản vẽ đang mở.
3. Báo đủ mục `issues` và file chưa đọc được. Đối chiếu với danh mục bản vẽ nếu có. Không tự đổi số tờ.
4. Tờ cần thêm: đề xuất số và tên theo cách đánh số đã chốt; người dùng đồng ý thì ghi bằng `folder_sheets` action `plan`.
5. Bảng danh mục trên bản vẽ: `shop_table` kind `sheets`, to `drawing`. Không tự gõ bảng.

## Bước 4: Vẽ và dựng tờ

1. Việc lớn thì `propose_plan` trước: tờ nào, vẽ gì, layer nào, lấy hình nền từ đâu.
2. Hình vẽ nằm trong mô hình, tỷ lệ 1:1. Cần bám bản thiết kế thì `attach_base_drawing` rồi bắt điểm vào nền, không gõ lại tọa độ.
3. Có skill của bộ môn (kiến trúc, cơ điện, hạ tầng…) thì theo skill đó để vẽ hình; chuẩn dự án và bộ quy tắc vẫn đứng trên.
4. Dựng trang: `create_layout` (chép từ trang mẫu nếu có), chèn khung tên của chuẩn, điền ô bằng `update_sheet`, `add_viewport` đúng tỷ lệ đã chốt và khóa khung nhìn.
5. Cỡ chữ và kích thước theo **mm trên giấy** của chuẩn, nhân với tỷ lệ của khung nhìn sẽ thấy nó.
6. Đánh số cửa, thiết bị, cấu kiện: `number_blocks`. Đã có số thì chỉ điền ô trống, muốn đánh lại hết phải hỏi.
7. Kích thước theo trục, tường: `dim_chain`. Ký hiệu cắt, chi tiết: `sheet_ref`, chỉ trỏ tới tờ có trong danh sách (tờ chưa vẽ thì thêm bằng `plan` trước).
8. Hai hệ chồng nhau trên mặt bằng: `find_crossings`. Nói rõ chỉ xét mặt bằng, cao độ là chữ ghi gần đó, không thay cho dò va chạm 3D.
9. Khối lượng, thống kê: `shop_table` kind `quantities`; không tự cộng nhẩm. Nói lại mọi mục trong `notes` (đối tượng ẩn, nền chưa tính, diện tích có thể trùng). Sửa hình xong thì cập nhật bảng bằng refresh. Cả bộ nhiều file: `folder_quantities`; còn file chưa đọc được thì chưa có số tổng, nêu tên file.

Bộ mỗi tờ một file: tạo file mới từ file khung tên và sửa khung tên file đang đóng bằng `folder_edit`. Lập kế hoạch, hỏi, người dùng đồng ý mới chạy; báo file nào chưa sửa được.

## Bước 5: Tự kiểm

1. `verify_drawing` cho phần vừa vẽ; sửa hết lỗi.
2. `capture_view` với `layout` cho **từng tờ vừa dựng**: hình có nằm trọn trong khung nhìn không, chữ có đọc được và đè nhau không, khung tên đã điền đủ chưa. Cần xem rõ khung tên thì phóng to bằng `p1` / `p2` (mm trên giấy).
3. So ô khung tên với danh sách tờ: số tờ, tên tờ, tỷ lệ phải trùng với khung nhìn chính.
4. Có nhiều nét trùng, nét dài 0 ở các file đang đóng: đề nghị `folder_edit` với `fix_safe` (chỉ lỗi chắc chắn), hỏi bằng thẻ rồi mới `run`. Lỗi khác vẫn phải mở file ra sửa.
5. Trước khi trình: `folder_check` cho cả bộ. Đọc lại nguyên câu `conclusion`, không tự nói là đạt. Nêu phần chưa có quy tắc và phần phải kiểm bằng mắt. Thiếu quy tắc về tờ thì đề nghị lấy từ tài liệu của dự án (`sheet_rules`), không tự đặt số.
5. Quy tắc không đo được trên bản vẽ 2D thì ghi là **cần kiểm bằng mắt**, không ghi là đạt. Dự án chưa có bộ quy tắc thì nói rõ là chưa kiểm theo quy định của dự án.

## Bước 6: In

1. Chỉ in khi người dùng yêu cầu. Nói trước: in tờ nào, thứ tự nào, lưu ở đâu.
2. Một trang: `plot_pdf`. Cả bộ, từng PDF hoặc gộp một PDF: `folder_plot`, xem `plan` trước. Mục `before_print` có gì thì báo và hỏi sửa trước hay cứ in, không tự chọn. File đã có thì hỏi trước khi ghi đè; thiếu file nào thì nêu tên.
3. Báo tên file đã in và tờ nào chưa in được.
4. Cần file Excel (danh mục, khối lượng): `export_excel` sau khi có bảng.

## Bước 7: Sửa theo góp ý

1. Góp ý nằm trên PDF: đưa vào sổ bằng `folder_sheets` action `comments` với pdf; plugin nối từng góp ý với tờ và nhớ tới khi xử lý xong. Xem kỹ một góp ý bằng `folder_read`. PDF scan thì xem từng trang bằng look. Góp ý có `sheet` là "?" thì xem khung tên của trang đó hoặc hỏi. Nêu cách sửa từng góp ý trước khi làm. Góp ý không rõ thì hỏi, không đoán.
2. Tìm chỗ: `go_to_comment` mở đúng tờ, đúng chỗ. Khi liệt kê góp ý cho người dùng thì viết dạng liên kết `[góp ý 3](gopy:3)` để họ bấm tới.
3. Chỉ sửa đúng tờ có góp ý, rồi làm lại bước 5 cho phần đã sửa.
4. Sửa và kiểm xong: `finish_comments` action `plan` (số góp ý, đã sửa gì, đối tượng đã sửa). Plugin gom lần sửa, khung tên, bảng, mây và sổ góp ý vào một thẻ; người dùng đồng ý một lần thì gọi `run`. Lần sửa chưa trình thì được dùng tiếp, không tăng số cho từng góp ý. Tờ nằm ở file đang đóng thì khung tên của nó hỏi riêng bằng `folder_edit`.
5. Góp ý không sửa: ghi vào sổ bằng `folder_sheets` action `comment`, status `rejected`, kèm lý do người dùng đưa. Góp ý còn mở sẽ hiện trong `folder_check` và trước khi in.
6. Kết quả có `conflicts` (hai máy ghi khác nhau): đưa cả hai bản cho người dùng chọn rồi mới gọi action `settle`.

## Bước 8: Theo dõi trình duyệt

1. Cần gom hồ sơ để gửi: `folder_submit` action `plan` (hỏi ngày, nơi nhận), báo mục `notes`, hỏi bằng thẻ rồi mới `run`; sổ trình duyệt được ghi luôn, không gọi `submit` thêm lần nữa. Xem lại hồ sơ cũ: `list`.
2. Người dùng tự gửi rồi mới báo: `folder_sheets` action `submit` (tờ nào, ngày nào, gửi ai). Có trả lời: action `result`. Ngày và kết quả lấy từ người dùng, không tự đặt.
3. Xem tình trạng cả bộ: action `board` (bảng hiện sẵn trong khung chat, không chép lại). Xem sổ đầy đủ: action `log`. Cần file thì `export_excel`.
4. Cần biết từ lần trình trước đã đổi gì: `folder_submit` action `compare` (mặc định hồ sơ mới nhất so với bản vẽ bây giờ). Tờ trong `changed_without_revision` thì nhắc người dùng ghi lần sửa; tờ chưa so được thì nói là chưa so được.
5. Tờ bị trả lại thì quay về bước 7.
