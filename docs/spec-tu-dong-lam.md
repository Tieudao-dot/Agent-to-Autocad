# FB-24: ô tick "Tự động làm" cạnh nút Gửi

Nguồn: thread QnA chuyển 23/12/2026. **Chủ dự án xác nhận 23/12 ("Làm luôn, tự quyết hết"); code xong cùng ngày, chưa phát hành.** Số FB là của sổ thread này.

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

## 5. Cách làm (23/12/2026)
- File: `Core/AutoDecide.cs` (dòng quyết định, danh sách của lượt), `ChatController.AutoDecide.cs`, `UI/ChatControl.AutoDecide.cs`; trợ lý: `agent/src/agent/autoDecide.ts`, tool `record_decision`.
- Tin mang `context.auto_decide`: `true` khi bật; `false` đúng một lần ở tin đầu sau khi tắt; không có gì nếu chưa từng bật. Mọi nhánh mới nằm sau cờ này nên tắt thì các chốt chạy như cũ.
- **Hai bộ quy tắc trái nhau, tiêu chí cố định:** bộ lấy từ tài liệu trước bộ chỉ lấy từ bản vẽ; cùng loại thì bộ lưu sau cùng; vẫn bằng nhau thì bộ đứng trước trong danh sách. Chỗ cậu đã
  chọn từ trước thì theo cậu. Phần tự chọn không lưu, bỏ tick thì hỏi lại.
- Khớp đối tượng CAD tự đoán: chỉ dùng trong phiên, không ghi vào bộ quy tắc vì chưa ai xác nhận. Đối tượng đã đoán ở lượt trước không ghi lại ở báo cáo lượt sau.
- Xóa / sửa trên 20: trợ lý đếm đối tượng có sẵn thật sự đã đổi (lệnh lỗi không tính, đối tượng vẽ trong lượt không tính), cộng dồn cả lượt.
- `ask_user` không hiện popup; CAD phải ghi lại bằng `record_decision`, quên thì bị giữ lại một lần trước khi kết thúc lượt.
- Vi phạm quy tắc: CAD tự sửa phần do lượt này gây ra (dặn tối đa 2 vòng); phần còn lại chỉ liệt kê, có nút *Xem vi phạm* để sửa / giữ như thường. Vi phạm có sẵn từ trước không tự sửa.
- In / lưu khi cậu đã yêu cầu mà bản vẽ còn vi phạm: làm luôn, ghi số vi phạm. Cậu chưa yêu cầu in / lưu thì vẫn hỏi (mục 6).
- Kế hoạch: các điều đã quyết trước khi đưa kế hoạch đi theo sang báo cáo của lượt làm. Bấm *Bỏ* kế hoạch thì xóa.
- Ô tick khóa trong lúc lượt đang chạy (muốn ngừng thì ■ Dừng). *Thử lại* sau khi bỏ tick: tin quay về ô nhập để gửi lại, vì tin cũ đã bỏ qua bước hỏi.
- Lượt lỗi hoặc bị dừng: mục "CAD đã tự quyết" vẫn ghi trong khung chat.
- Nhãn trên khung chat dùng "CAD" (quy ước 21/12) nên mục báo cáo tên là "CAD đã tự quyết".
- Giới hạn: phần "AI không hỏi bằng chữ trong câu trả lời" và "ghi đủ mọi giả định" dựa vào lời dặn, máy chỉ kiểm được các câu gọi qua `ask_user`.

## 6. Chốt in / lưu / ghi file theo công cụ (23/12/2026, luồng chính yêu cầu)

Trước đó chỗ này dựa vào dò chữ trong câu xác nhận do AI viết: câu tiếng Anh hoặc có kèm đối tượng thì lọt, và AI gọi thẳng `save_drawing` thì không có gì chặn. `plot_pdf` thì đã có chốt
riêng ở plugin từ FB-16 (mọi chế độ).

| Công cụ đưa ra ngoài bản vẽ | Làm gì | Khi tự động (với `save_drawing`: mọi chế độ) |
| --- | --- | --- |
| `plot_pdf` | In / xuất PDF | Chỉ chạy khi đã yêu cầu; ghi vào file có sẵn do AI chỉ định thì phải được đồng ý ghi đè |
| `save_drawing` | Lưu; có `path` là Save As | Chỉ chạy khi đã yêu cầu; lưu sang file khác thì tên file phải có trong tin / kế hoạch / thẻ; file đã có thì phải được đồng ý ghi đè |

Đã rà mọi công cụ của trợ lý: không còn công cụ nào khác ghi file hay in (không có xuất DXF, WBLOCK ra file). Hai công cụ trên không chạy được trong `batch_execute`. Bộ quy tắc, chuẩn bản vẽ gốc,
skill, macro chỉ ghi khi người dùng bấm nút. Bản sao phiên bản và biên bản là của plugin, AI không gọi được. Một test quét thư mục `Drawing`: file mới có lệnh ghi ra ngoài thì test đỏ.

- **Chặn ở plugin** (`Core/OutputGate.cs`), trước khi công cụ chạy, theo tên công cụ.
- **"Đã yêu cầu"** = tin của lượt có câu yêu cầu rõ (`PrintIntent`, `SaveIntent`); hoặc kế hoạch / thẻ vừa bấm đồng ý có bước đó; hoặc thẻ vừa đồng ý gắn đúng công cụ đó. Đọc chữ của
  **người dùng** và chữ họ đã bấm đồng ý, không đọc chữ AI tự viết. Chọn cách này vì cờ gắn với việc người dùng gửi / bấm nên AI không tự đặt được; câu không rõ thì hỏi.
- Bị chặn thì AI hỏi bằng thẻ xác nhận; trợ lý nhớ công cụ vừa bị chặn nên thẻ kế tiếp luôn hiện, dù viết bằng chữ gì hay có kèm đối tượng. Đồng ý in không có nghĩa là đồng ý lưu.
- Dò chữ vẫn giữ làm lớp phụ, thêm tiếng Anh và DXF / DWG, bỏ ngoại lệ "có kèm đối tượng".
- **Tắt Tự động làm (chủ dự án chọn 23/12 "Chặn cứng mọi chế độ"):** `save_drawing` có cùng chốt như khi bật. `plot_pdf` vẫn dùng chốt FB-16: chưa yêu cầu in thì không in.
- Chỗ lệch còn lại: khi tắt, `plot_pdf` ghi vào một file PDF có sẵn do AI chỉ định thì không hỏi ghi đè; khi bật thì có hỏi. Chưa đổi, chờ chủ dự án.
- Chọn *Vẫn lưu* ở popup vi phạm (FB-15 đợt 3) thì lệnh đã được phép chạy tiếp, không hỏi lại. Người dùng tự lưu bằng Ctrl+S / lệnh AutoCAD: không đụng tới. Macro người dùng tự bấm: không chặn.
- Thẻ gắn công cụ in / lưu mà câu chữ không nói tới việc đó thì plugin thêm "(CAD sẽ lưu bản vẽ)" / "(CAD sẽ in / xuất PDF)".
