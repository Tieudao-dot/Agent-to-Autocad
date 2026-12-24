# FB-26: giảm câu hỏi vặt, phân mức độ vấn đề

Nguồn: thread QnA chuyển 23/12/2026 (chủ dự án xem bảng mức độ rồi bảo làm). Code 23/12/2026, chưa phát hành. Dùng chung mục "CAD đã tự quyết" với `docs/spec-tu-dong-lam.md`.

| Mức | Khi nào | CAD làm gì |
| --- | --- | --- |
| 1. Nhỏ | Sửa lại dễ, không đổi kết quả chính: tên layer, màu, kiểu chữ, vị trí nhãn, thứ tự vẽ, làm tròn | Tự quyết, không nhắc |
| 2. Vừa | Ảnh hưởng kết quả nhưng có căn cứ để chọn, hoặc sửa nhanh: kích thước phụ, hai cách vẽ tương đương, tỉ lệ, khổ giấy, khớp layer / block khi đoán khá chắc | Tự quyết, ghi vào "CAD đã tự quyết" |
| 3. Lớn | Chọn sai phải làm lại nhiều, hoặc không có căn cứ: nhịp, chiều cao tầng, yêu cầu hai nghĩa, không rõ vùng làm việc | Hỏi, gom mọi câu vào một popup |
| 4. Nghiêm trọng | Khó đảo ngược, trái điều đã chốt: xóa / sửa trên 20 đối tượng, trái quy tắc, hai bộ trái nhau, ghi đè file, in | Luôn hỏi |

- Mặc định: mức 1–2 tự làm, 3–4 hỏi. Tick **Tự động**: cả bốn mức tự làm. ⚙ ▸ **Hỏi kỹ** (theo máy, mặc định tắt): chỉ mức 1 tự làm. Tick Tự động thì Hỏi kỹ không có tác dụng.
- Căn cứ: bộ quy tắc > chuẩn bản vẽ gốc > chat và kế hoạch đã duyệt > skill > cách làm thông dụng + hiện trạng bản vẽ (giả định).

## Cách làm
- Phân mức nằm trong prompt (mục 10); mỗi câu của `ask_user` có `level`. Câu CAD tự ghi là mức vừa thì trợ lý không hiện popup mà bắt tự quyết và gọi `record_decision`; quên ghi thì bị giữ
  lại một lần trước khi kết thúc lượt. Câu không ghi mức vẫn hiện.
- Các chốt mức 4 không đổi: vẫn là chốt cứng của trợ lý / plugin, không dựa vào phân mức của CAD.
- Khớp đối tượng "khá chắc" = AI và phép đoán theo tên layer / block cùng chỉ ra một chỗ, AI không lấy thêm layer / block lạ. Không chắc thì vẫn hỏi. Phần tự khớp chỉ dùng trong phiên, không ghi
  vào bộ quy tắc; cậu trả lời ở menu 📏 thì theo cậu.
- Lượt dừng ở câu hỏi hoặc kế hoạch: các điều đã quyết đi theo sang lượt sau, ghi chung ở báo cáo cuối.
- **Ba skill mẫu (chủ dự án chọn 23/12: "Chỉ hỏi thông số chính"):** trước lần vẽ đầu tiên chỉ hỏi kiến trúc: tường, cột; MEP: khoảng cách tuyến, ký hiệu thiết bị; hạ tầng: gốc tọa độ, mặt cắt
  đường. Thông số khác dùng số mẫu và ghi trong báo cáo. Máy đã sửa skill mẫu thì giữ bản của người dùng, vẫn hỏi như trong bản đó.
- Giới hạn: việc xếp mức do CAD đánh giá, máy không kiểm được CAD xếp đúng hay sai.
