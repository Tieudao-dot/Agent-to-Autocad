# FB-18: rà soát thư mục tự đọc tiếp tới hết

Nguồn: thread QnA chuyển 23/12/2026 (bên đó gọi là FB-17). Nguyên văn.

**Chủ dự án gặp:** thông báo "CHƯA ĐỌC TỚI (hết mức đọc một lượt: 400.000 ký tự, 15 ảnh; nhắn "đọc tiếp" để đọc nốt)".
**Chủ dự án muốn:** plugin **tự xử lý cho tới khi đọc hết các file**. Chỉ file không đọc được vì lý do kỹ thuật mới báo, và báo rõ lý do.

## Hiện trạng (QnA đọc origin/claude/thu-muc-lam-viec)
- `Core/FolderReview.cs`: `MaxCharsPerTurn = 400_000`, `MaxImagesPerTurn = 15`. Hết mức thì đặt `_budget`, dừng ở trạng thái "paused".
- Dòng 307: `next` = "mời khách nhắn \"đọc tiếp\"". Dòng 328: in "CHƯA ĐỌC TỚI … nhắn \"đọc tiếp\"".
- `agent/src/tools/folder.ts:75`: mô tả tool dặn Claude chờ tin "đọc tiếp" của khách.
- Mức đọc mỗi lượt là để tránh tràn ngữ cảnh (400k ký tự cỡ 100k+ token). Không nên chỉ nâng mức; cần **tự chạy nhiều lượt nối tiếp**.

## Yêu cầu
1. **Tự đọc tiếp:** hết mức một lượt mà sổ còn file "chưa tới lượt" thì plugin tự gửi lượt kế tiếp (tin tự động, đánh dấu rõ) cho tới khi sổ hết file. Khách không phải gõ gì.
2. **Giữ ngữ cảnh gọn giữa các lượt:**
   - mỗi lượt Claude ghi kết luận gọn theo từng file vừa đọc;
   - ngữ cảnh gần đầy thì tự nén (cơ chế "Nén ngay" sẵn có) rồi đọc tiếp;
   - không đọc lại file đã đọc trọn.
3. **Tiến độ** trong thẻ rà soát: "Đang đọc 120/340 file · lượt 3". Có nút **Dừng**; dừng rồi thì "đọc tiếp" vẫn chạy được như hiện nay.
4. **Chỉ báo file lỗi kỹ thuật, kèm lý do và cách xử lý**, gom ở cuối:
   - PDF scan: cần PDF có chữ hoặc Word / Excel;
   - .doc / .xls / .ppt: mở và Lưu thành bản mới;
   - file quá 20 MB (bản vẽ quá 100 MB);
   - file có mật khẩu hoặc hỏng;
   - file đang mở ở chương trình khác (đã thử lại vẫn khóa);
   - file ẩn / chứa khóa (không đọc vì an toàn);
   - thư mục quá 2000 file hoặc sâu quá 12 cấp.
5. **Báo xong một lần** khi hết sổ: tổng số file, số đọc trọn, đọc thiếu phần nào, số không đọc được (kèm lý do), rồi mới đưa kết luận. Không báo "mới là một phần" ở từng lượt.
6. **Chặn vô hạn:**
   - lượt không đọc thêm được file nào thì dừng và báo;
   - tối đa 20 lượt tự chạy (khoảng 8 triệu ký tự); quá thì dừng, báo còn bao nhiêu file.
7. **Token:** trước khi tự chạy quá 3 lượt, thẻ hiện một dòng ước tính (số file, dung lượng chữ). Không chặn.
8. **Cập nhật kèm:**
   - mô tả tool `folder_review`;
   - câu báo ở FolderReview.cs dòng 307 / 328 (tiếng Việt);
   - `FolderReviewTests` (thay assert "đọc tiếp", thêm test tự đọc tiếp / dừng / chặn vô hạn);
   - checklist thử thật, `bo-cai/README.md`.

## Tự kiểm
1. Thư mục khoảng 1,5 triệu ký tự + 30 ảnh, nhờ "rà soát cả thư mục".
   - Đúng: tự chạy nhiều lượt, không phải gõ "đọc tiếp"; thẻ hiện tiến độ; xong báo một lần.
2. Thư mục có 1 PDF scan, 1 .doc, 1 file 25 MB, 1 file đang mở bằng Excel.
   - Đúng: cuối báo cáo liệt kê đúng 4 file, mỗi file có lý do và cách xử lý.
3. Bấm Dừng giữa chừng rồi nhắn "đọc tiếp".
   - Đúng: đọc nốt, không đọc lại file đã xong.
4. Thư mục toàn file lỗi.
   - Đúng: dừng sau 1 lượt, không lặp.
