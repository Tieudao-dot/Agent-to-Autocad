# FB-21: Tìm trong dự án: thêm tab "Theo từ khóa" để gom đoạn và tạo quy tắc

Nguồn: thread QnA chuyển 23/12/2026. **Chủ dự án xác nhận "Làm luôn" 23/12/2026; đã làm.** Nguyên văn yêu cầu, số FB là của sổ thread này.

## Chủ dự án đã chốt (theo QnA)
1. Từ khóa ở tab 2 gồm hai nhóm. A: từ khách gõ + cách nói cùng nghĩa / viết tắt. B: cụm từ liên quan tìm thấy trong tài liệu (gõ "lối thoát nạn" ra "chiều rộng lối
   thoát nạn", "cửa thoát nạn").
2. Cụm từ liên quan do plugin tự rút, chạy trên máy, không hỏi CAD.
3. Tích từ khóa xong thì xem và bỏ bớt đoạn trước, rồi mới bấm Tạo quy tắc.

## Yêu cầu
1. Hai tab trong vùng kết quả: "Theo file" (giữ nguyên) và "Theo từ khóa". Đổi tab không tìm lại. Tiêu đề tab ghi số lượng.
2. Tab "Theo từ khóa": chỉ tính file tài liệu, không tính bản vẽ. Nhóm A: mỗi từ / biến thể một dòng, kèm số chỗ và số file. Nhóm B: cụm 2–6 chữ chứa hoặc đứng sát từ khóa,
   xuất hiện từ 2 lần, bỏ trùng do khác dấu / hoa thường, xếp theo số lần, tối đa khoảng 30 cụm (QnA đặt). Mỗi dòng có ô tích; "Chọn hết / Bỏ hết" theo nhóm.
3. Tích nhiều từ khóa thì hiện danh sách đoạn: mọi đoạn chứa ít nhất một từ đã tích, không lặp, gom theo file; ghi file · điều / khoản + trích đoạn, tô đậm từ khóa; tích sẵn hết;
   bấm vào đoạn mở file như tab 1.
4. Tạo quy tắc và Gửi cho CAD dùng chung nút hiện có, chạy trên các đoạn đang tích của tab đang mở. Luồng duyệt giữ nguyên.
5. Vượt mức trần số đoạn thì báo số đoạn và mời bỏ bớt, không tự cắt im lặng.
6. Bộ quy tắc tạo ra mang nhãn ".doc" và tự bật (FB-19).
7. Test lõi phần rút cụm từ (có dấu / không dấu, bỏ trùng, đếm); UI test 2 tab + chọn nhiều + danh sách đoạn; checklist thử thật, hướng dẫn sử dụng, kế hoạch tìm kiếm, README bộ cài.

## Tự kiểm
1. Tìm "lối thoát nạn" trong dự án có QCVN 06: tab "Theo file" như cũ; tab "Theo từ khóa" có nhóm A và B, mỗi dòng có số chỗ.
2. Tích 3 từ khóa: danh sách đoạn hiện ra, không lặp, tích sẵn, từ khóa tô đậm.
3. Bỏ tích 2 đoạn, bấm Tạo quy tắc: CAD chỉ nhận các đoạn còn tích; duyệt xong có bộ quy tắc nhãn .doc.
4. Dự án có .dwg chứa chữ trùng từ khóa: tab 2 không tính bản vẽ.
5. Tích quá nhiều đoạn: báo vượt mức, không tự cắt.
