# FB-17: tab luồng chat, đóng tab thì nén và chuyển ngữ cảnh

Nguồn: thread QnA chuyển 23/12/2026 (bên đó gọi là FB-16). **Đợt 1 (tab: mục 3.1–3.5, 3.9) đã làm 23/12/2026; ✕ chỉ có xóa hẳn. Đợt 2 (nén và chuyển: 3.6–3.8) chờ chủ dự án yêu cầu.** Nguyên văn; số FB bên dưới là số của QnA
(FB-8 = FB-10, FB-10 = FB-12, FB-12 = FB-14 ở sổ việc của thread này).

## 1. Hiện trạng
Đọc trên nhánh claude/thu-muc-lam-viec:
- Mỗi bản vẽ có một đoạn chat: một file `chats/chat-<sha1>.json` (Core/ChatStore.cs), một phiên Claude.
- `NewChat()` (ChatController.Sending.cs) xóa sạch đoạn cũ, không hỏi.
- "Nén ngay" gửi /compact (session.ts `compact()`, COMPACT_INSTRUCTIONS). Lệnh này thay lịch sử ngay trong phiên đó, không trả bản tóm tắt ra ngoài.
- Có sẵn kênh gọi phụ `ask` / `ask_result` (ChatController.Rules.cs).

## 2. Spec chủ dự án đã chốt
1. Thanh tab. Nút ＋ mở tab mới, tab cũ vẫn còn, bấm để chuyển.
2. Mỗi tab có nút ✕.
3. Bấm ✕ mở popup chỉ có 2 nút: "Nén và chuyển sang luồng khác" / "Xóa hẳn". Không có nút "chỉ đóng".
4. Nén và chuyển xong thì **xóa luồng gốc**.
5. Luồng nhận do chủ dự án chọn trong popup: các tab đang mở + "Luồng mới". Chỉ có một tab khác thì chọn sẵn tab đó.
6. Chuyển thẳng, không xem trước. Bản tóm tắt được nối vào luồng nhận thành tin "📦 Ngữ cảnh chuyển từ luồng <tên>" (thu gọn được). Claude của luồng nhận đọc tin này như lịch sử.
7. Bộ tab gắn theo bản vẽ: mở lại AutoCAD vẫn còn, Save As thì đi theo (cùng FB-10).
8. Tab mới kế thừa skill, dự án và bộ quy tắc của tab đang mở.

## 3. Việc phải làm
1. **ChatStore nhiều luồng mỗi bản vẽ.**
   - Mỗi luồng có: id, tên, lịch sử, phiên Claude, skill, dự án, bộ quy tắc, Confirmed, WorkScope, file đính kèm, và luồng nào đang mở.
   - Đoạn chat cũ tự thành luồng 1, giữ bản sao file cũ trước khi chuyển. Có test.
2. **Thanh tab** (mới: UI/ChatControl.Tabs.cs).
   - Cuộn ngang khi nhiều tab.
   - Dấu ⏳ khi đang chạy, ⏸ khi có câu hỏi chờ.
   - Bấm đúp để đổi tên; tên tab dạng "số · việc" (FB-25, 23/12).
3. **＋ thay cho NewChat:** tạo luồng mới (có kế thừa), không xóa luồng cũ.
4. **Chuyển tab:** lưu luồng đang mở, nạp luồng kia, nối lại phiên bằng `switch_session` sẵn có (ChatController.Ipc.cs, agent/src/index.ts).
5. **Popup ✕:** dùng kiểu popup chung (FB-8 / FB-12).
6. **Nén để chuyển:** tạo bản tóm tắt qua kênh `ask`, dùng câu dặn như COMPACT_INSTRUCTIONS. Không dùng /compact của chính phiên đó.
7. **Nối vào luồng nhận:**
   - Thêm tin vào lịch sử luồng nhận và đưa bản tóm tắt vào phiên Claude ở tin kế tiếp, đánh dấu là dữ liệu ngữ cảnh.
   - Chọn "Luồng mới" thì tạo luồng mới mang sẵn bản tóm tắt.
8. **Xóa luồng gốc:** chỉ xóa sau khi nối thành công. Nén lỗi thì không xóa, báo lỗi, cho bấm lại.
9. **Save As / đổi đường dẫn** mang theo cả bộ tab (ChatController.DrawingKey.cs, cùng FB-10).
10. **Test và tài liệu:**
    - test lõi, test trợ lý, UI test thanh tab + popup;
    - cập nhật checklist thử thật, bo-cai/README.md, hướng dẫn sử dụng.

Ước: 8–12 giờ làm của thread, cộng 2 vòng CI.

## 4. QnA tự đặt (chủ dự án có thể sửa)
- Đóng tab đang chạy: hỏi dừng lượt trước.
- Đóng tab cuối: danh sách luồng nhận chỉ có "Luồng mới"; khung chat không bao giờ trống tab.
- Luồng dưới 2 tin: bỏ bước nén, chuyển nguyên văn.
- Tối đa 10 tab mỗi bản vẽ.
- "Xóa hẳn" không hỏi thêm lần nữa.
- Popup ghi một dòng: "Lịch sử luồng này sẽ bị xóa, chỉ giữ bản tóm tắt".

## 5. Tiêu chí xong (thử trên AutoCAD thật)
1. Chat 3 câu, bấm ＋: tab 1 còn; tab 2 trống, có sẵn skill / dự án / bộ quy tắc.
2. Chuyển qua lại giữa các tab: mỗi tab đủ lịch sử, Claude nhớ đúng ngữ cảnh của tab đó.
3. ✕ → Nén và chuyển sang tab 2: tab 1 mất; tab 2 có tin 📦; hỏi "luồng trước làm gì" thì Claude trả lời đúng.
4. ✕ → Nén và chuyển sang "Luồng mới": có tab mới mang bản tóm tắt.
5. ✕ → Xóa hẳn: tab mất, không chuyển gì.
6. Rút mạng rồi Nén và chuyển: báo lỗi, luồng gốc còn nguyên.
7. Đóng / mở AutoCAD: đủ tab và lịch sử; bản vẽ cũ thành tab 1, không mất gì.
8. Save As: bộ tab đi theo.

## 6. Rủi ro
- Luồng gốc bị xóa, chi tiết bản tóm tắt không giữ thì mất hẳn.
- Bản tóm tắt không được xem trước, nên sai sót chỉ lộ ra khi làm tiếp.
- Mỗi lần nén tốn một lượt Claude đọc cả luồng.
- Chuyển dữ liệu cũ phải giữ đúng đoạn chat hiện có.
