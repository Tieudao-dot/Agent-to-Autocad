# Ghi chú phát hành ClaudeCAD 0.9.19

*Soạn 25/12/2026 trên nhánh `claude/ung-vien-0.9.19`, kéo thẳng từ `claude/deploy-product` @ `5671fbf` (= `main` 0.9.18 + bản vá lỗi treo +
`claude/fix-bug-0.9.18` @ `5098ac7`) rồi nâng số. Nội dung = bộ cài thử 0.9.18.4 + nút "⤢ Mở rộng" + bỏ thẻ tự hỏi đoạn chat của bản vẽ chưa lưu.
Trạng thái lúc soạn: **bản ứng viên**, chưa có trên `main`, chưa thử trên AutoCAD thật. Các số 0.9.16.1 đến 0.9.16.9 và 0.9.18.1 đến 0.9.18.4 đã dùng
cho bản thử, không dùng lại. Lời gửi khách: [`cap-nhat-0.9.19-gui-khach.md`](cap-nhat-0.9.19-gui-khach.md).*

---

## A. Điểm mới so với v0.9.18 (viết cho người dùng)

### 1. AutoCAD ổn định và đỡ đứng hơn

- Sửa lỗi AutoCAD có thể treo khi thoát, hoặc khi dừng / khởi động lại trợ lý (có từ 0.9.1).
- AutoCAD bớt đứng khi CAD làm việc trên bản vẽ có gắn bản vẽ nền lớn, khi đọc file .dwg trong thư mục và khi trả lời dài.
- Khung chat tự mở lại nếu lần trước đang mở; tắt được ở ⚙ ▸ *Tự mở khi mở AutoCAD*.

### 2. Trang in và PDF

- Trang A3 ngang do CAD tạo không còn ra giấy dọc; khung tên không còn tràn mép giấy vì lề. Trang đã tạo sai sửa được, CAD hỏi trước.
- Xuất PDF ra đúng hướng và đúng phần giấy thấy trên tab.
- CAD nhìn được trang in (khung tên, hình trong khung nhìn) mà không cần mở tab.
- Trang mới vẫn không gán máy in. Tự bấm Plot trang do CAD tạo thì đặt *Plot offset* X, Y = 0.

### 3. Vẽ và lưu

- Tô hatch hết báo lỗi; bắt điểm được trên đối tượng của bản vẽ nền; gắn lại cùng bản vẽ nền không còn ra hai nền chồng nhau.
- File chỉ đọc, đang mở ở nơi khác hoặc thiếu thư mục: báo đúng lý do thay vì treo.
- Tìm chữ trong bản vẽ không cần gõ dấu. "In đậm", "in hoa" không bị hiểu là yêu cầu in.
- Mở lại file không còn báo nhầm đối tượng của trang in đã xóa là "sửa tay".

### 4. Khung chat

- Tin và thẻ dài có nút **⤢ Mở rộng** theo khi cuộn và ở cuối tin.
- Đổi tên hoặc dời file bản vẽ: plugin nhận ra và hỏi có dùng lại đoạn chat cũ không.
- Không còn tự hỏi về đoạn chat của bản vẽ chưa lưu. Tìm lại ở ⚙ ▸ **Trợ giúp** ▸ *Tìm đoạn chat cũ*.

### 5. "Dự án" (chỉ máy được bật trong Google Sheet)

- PDF đọc đúng từng dòng nên tìm được theo điều khoản và có mục lục; tìm "1400 mm" ra cả "1,4 m".
- Nhập bộ quy tắc có khoảng số thập phân ("từ 0,9 đến 1,2 m") ra đúng số.
- Vi phạm trong bản vẽ nền được ghi tách; "cửa thoát nạn 700x2100" được so với quy tắc chiều rộng.

### 6. Lưu ý khi nâng cấp từ v0.9.18

- Cập nhật như thường; không phải kích hoạt lại, không cần dán lại `Code.gs`.
- **Đoạn chat của bản vẽ chưa lưu tự xóa sau 14 ngày kể từ tin cuối, xóa là mất hẳn.** Lần mở AutoCAD đầu tiên sau khi cập nhật dọn ngay các đoạn đã
  quá hạn. Đoạn chat của bản vẽ đã lưu không bị đụng tới.
- Bộ quy tắc đã nhập từ bảng Word / `.md` bằng 0.9.18 mà có khoảng số thập phân: số sai đã lưu không tự sửa, cần mở ra kiểm hoặc nhập lại (FB-35).
- Lần đầu dùng "Dự án" sau khi cập nhật, chỉ mục tài liệu được dựng lại nên chậm hơn một lúc (FB-36).
- Biên bản bản vẽ do 0.9.18 ghi không dùng lại: lần mở đầu tiên của mỗi bản vẽ không so được "sửa tay" với lần trước (FB-10).
- Nhật ký của plugin quá 14 ngày tự xóa.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.19**`.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

```markdown
### Điểm mới
- **Ổn định hơn:** sửa lỗi AutoCAD có thể treo khi thoát hoặc khi dừng trợ lý; AutoCAD bớt đứng khi có bản vẽ nền lớn.
- **Trang in và PDF:** trang A3 ngang không còn ra dọc, khung tên không tràn giấy, PDF ra đúng hướng; CAD nhìn được trang in.
- **Vẽ và lưu:** tô hatch hết báo lỗi, bắt điểm trong bản vẽ nền, báo rõ lý do khi file không lưu được.
- **Khung chat:** nút "⤢ Mở rộng" cho tin dài; tự mở lại cùng AutoCAD; tìm lại đoạn chat khi file đổi tên.
- **"Dự án"** (máy được bật): đọc PDF theo từng dòng, tìm số theo đơn vị khác, nhập đúng khoảng số thập phân.

### Lưu ý
- Đoạn chat của bản vẽ **chưa lưu** tự xóa sau 14 ngày; lần mở AutoCAD đầu tiên sau cập nhật dọn ngay các đoạn quá hạn.
- Bộ quy tắc nhập bằng 0.9.18 có khoảng số thập phân: mở ra kiểm hoặc nhập lại.
```

---

## Chưa thử trên AutoCAD thật

- Toàn bộ bản sửa của 0.9.19: [`checklist-thu-that.md`](checklist-thu-that.md) mục AF, AR, AW, AX, AY, BA đến BI. Bộ cài thử 0.9.18.4 (thiếu nút "⤢ Mở rộng" và
  phần đoạn chat chưa lưu) đã giao chủ dự án, chưa có kết quả thử.
- FB-19 (token tăng nhanh khi chat dài) chưa sửa. Tính năng vẽ shop (bản thử 0.9.18.3) không có trong bản này.
- Lỗi thì bản sửa lấy số 0.9.20 (không đăng lại số đã dùng).
