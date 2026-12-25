# Lời gửi khách: ClaudeCAD 0.9.19

*Chép phần dưới đường kẻ để gửi. Soạn 25/12/2026. Chỉ gửi sau khi bản 0.9.19 đã mở cho mọi máy.*

---

**ClaudeCAD 0.9.19 có gì mới**

**Chạy ổn định hơn**
- Sửa lỗi AutoCAD có thể treo khi thoát, hoặc khi dừng trợ lý.
- AutoCAD bớt đứng khi bản vẽ có gắn bản vẽ nền lớn.
- Khung chat tự mở lại cùng AutoCAD nếu lần trước đang mở.

**Trang in và PDF**
- Tạo trang A3 ngang thì giấy ra ngang, khung tên nằm gọn trong giấy.
- PDF ra đúng hướng, giống trang trên màn hình.
- Trang đã bị xoay dọc: nhắn "kiểm tra và sửa giấy các trang in", CAD hỏi trước rồi mới sửa.

**Vẽ và lưu**
- Tô hatch không còn báo lỗi; bắt điểm được trên bản vẽ nền.
- Không lưu được file thì CAD nói rõ lý do.
- Tìm chữ trong bản vẽ không cần gõ dấu.

**Khung chat**
- Tin dài có nút **⤢ Mở rộng**, cuộn tới đâu cũng thấy.
- Đổi tên hoặc dời file bản vẽ vẫn tìm lại được đoạn chat cũ.
- Không còn tự hỏi về đoạn chat của bản vẽ chưa lưu.

**Cần biết trước khi cập nhật**
- **Đoạn chat của bản vẽ chưa lưu sẽ tự xóa sau 14 ngày và không lấy lại được.** Lần mở AutoCAD đầu tiên sau khi cập nhật sẽ xóa ngay các đoạn đã quá
  14 ngày. Muốn giữ đoạn nào thì mở nó ra chép lại trước khi cập nhật. Đoạn chat của bản vẽ đã lưu vẫn còn nguyên.
- Tự bấm Plot một trang do CAD tạo thì đặt *Plot offset* X = 0, Y = 0.
- Máy có dùng **Dự án**: bộ quy tắc nhập từ Word có khoảng số lẻ (ví dụ "từ 0,9 đến 1,2 m") có thể đã lưu sai số, nên mở ra kiểm hoặc nhập lại. Lần
  đầu mở Dự án sau cập nhật sẽ chậm hơn một lúc vì CAD đọc lại tài liệu.

**Cách cập nhật:** lưu bản vẽ, đóng AutoCAD, tải bộ cài và chạy đè lên bản cũ. Không phải kích hoạt lại.
Tải: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe
