# FB-24: ô tick "Tự động làm" cạnh nút Gửi

Nguồn: thread QnA chuyển 23/12/2026. **CHƯA LÀM, chờ chủ dự án xác nhận với thread này.** Số FB là của sổ thread này.

Ý chủ dự án: tick thì chỉ cần đưa yêu cầu và duyệt plan; trong lúc làm có vấn đề phát sinh thì AI tự quyết dựa trên bộ quy tắc và skill đang áp dụng.

## 1. Chủ dự án đã chốt (theo QnA, AskUserQuestion 23/12)
1. Tự quyết tất cả: sau khi duyệt plan không hỏi gì nữa, kể cả xóa / sửa trên 20 đối tượng, yêu cầu trái bộ quy tắc, hai bộ quy tắc trái nhau. Sai thì dựa vào Hoàn tác lượt.
2. Vấn đề quy tắc và skill không nói tới: AI tự chọn theo cách làm thông dụng và theo bản vẽ đang có, làm tiếp, ghi lại giả định trong báo cáo cuối.
3. Ô tick nhớ theo đoạn chat (tab), giữ tới khi bỏ tick; đoạn chat mới mặc định không tick.
4. Duyệt plan như hiện nay: AI vẫn tự quyết khi nào cần đưa plan; ô tick chỉ ảnh hưởng phần sau khi duyệt.

## 2. Yêu cầu
1. Ô tick cạnh nút Gửi, nhãn ngắn, có tooltip. Lưu theo đoạn chat (ChatStore). Tab mới không kế thừa. Khi bật có dấu hiệu rõ trên khung chat.
2. Khi bật, sau khi plan được duyệt (hoặc việc không cần plan), không popup hỏi giữa chừng:
   - `ask_user`: AI không gọi, tự quyết theo mục 3;
   - xóa / sửa trên 20 đối tượng: tự cho qua, ghi vào báo cáo;
   - `confirm_rule_deviation`: làm theo quy tắc, ghi lại chỗ đã đổi so với yêu cầu;
   - hai bộ quy tắc trái nhau: tự chọn theo một tiêu chí cố định (thread chọn, ghi rõ ở đây), ghi lại;
   - khớp đối tượng với layer / block chưa xác nhận: dùng phương án CAD đoán, ghi lại.
3. Căn cứ tự quyết, theo thứ tự: bộ quy tắc đang bật > chuẩn bản vẽ nền > nội dung chat và plan đã duyệt > skill đang áp dụng > cách làm thông dụng + hiện trạng bản vẽ (giả định).
   Dặn rõ trong prompt của lượt.
4. Báo cáo cuối (popup "đã xong"): mục "AI đã tự quyết", mỗi dòng: vấn đề, lựa chọn, căn cứ; dòng giả định đánh dấu riêng; dòng có đối tượng thì bấm xem trên bản vẽ.
5. Vẫn dừng dù đang tự động (QnA đặt): lỗi kỹ thuật không làm tiếp được (mất kết nối, hết hạn mức, tool lỗi lặp lại, AutoCAD bận); việc ngoài bản vẽ chưa được yêu cầu (in PDF, ghi file
   ra ngoài); cần plan mà chưa được duyệt.
6. An toàn tối thiểu (QnA đặt): Hoàn tác lượt gỡ trọn lượt tự động; Tự kiểm và kiểm theo quy tắc trước khi báo xong vẫn chạy, vi phạm còn lại được liệt kê; lần đầu tick ở mỗi đoạn chat có
   một dòng nhắc, không chặn.
7. Dòng Thao tác ghi các quyết định tự động ngay lúc xảy ra. Nút Dừng vẫn dùng được.
8. Test lõi (bật / tắt theo đoạn chat; từng chốt bị bỏ qua khi bật và vẫn hỏi khi tắt), test trợ lý, UI test, checklist, hướng dẫn, README.

## 3. Tự kiểm
1. Không tick, việc thiếu thông tin: popup hỏi như cũ.
2. Tick, việc nhiều bước, duyệt plan: chạy một mạch tới xong; popup "đã xong" có mục "AI đã tự quyết" kèm căn cứ.
3. Tick, yêu cầu tường 150 khi quy tắc ghi 200: vẽ 200, báo cáo ghi theo quy tắc nào.
4. Tick, cần xóa 50 đối tượng: không hỏi; báo cáo ghi số đã xóa; Hoàn tác lượt khôi phục đủ.
5. Tick, thiếu một kích thước không có trong quy tắc / skill: AI tự chọn, đánh dấu "giả định".
6. Đoạn chat mới: ô tick tắt.
7. Tick, rút mạng giữa chừng: dừng và báo lỗi.

## 4. Rủi ro
- Bỏ chốt xóa trên 20 đối tượng là thay đổi về an toàn. Khi ô tick tắt, mọi chốt hiện có phải giữ nguyên.
