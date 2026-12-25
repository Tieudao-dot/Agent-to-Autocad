# Ghi chú phát hành ClaudeCAD 0.9.18

*Soạn 23/12/2026 trên nhánh `claude/release`, kéo thẳng từ `claude/thu-muc-lam-viec` @ `49288bc` (đã chứa `main`
v0.9.16, bộ cài tiếng Việt, tìm kiếm / bộ quy tắc, công tắc theo máy) rồi nâng số (0.9.17 chỉ dùng cho bản ứng viên `rc-0.9.17` dựng ở kho CI riêng, địa chỉ cập nhật trỏ nhầm về kho đó, nên không phát hành; 0.9.18 là bản dựng lại với địa chỉ trỏ về kho chính). Kế hoạch:
`docs/ke-hoach-dua-ban-thu-len-main.md` (nhánh `claude/wizardly-heisenberg-ugup5c`). Đây là **bản thử** (Pre-release) trên `main`:
chưa mở cho mọi máy, chưa thử trên AutoCAD thật. Các số 0.9.16.1 đến 0.9.16.9 và 0.9.18.1 đến 0.9.18.4 đã dùng cho bản thử, không dùng lại.*

---

## A. Điểm mới so với v0.9.16 (viết cho người dùng)

### 1. "Dự án": thư mục làm việc, tìm kiếm, bộ quy tắc, bản vẽ gốc

- **Mặc định TẮT trên mọi máy.** Chủ plugin bật từng máy ở trang **Thư mục làm việc** của Google Sheet (cột Bật / Tắt,
  chỉ đúng chữ `Bật` mới là bật). Cần dán `Code.gs` mới trước ([`activation/README.md`](../activation/README.md)).
- Cài đè lên bản thử: "Dự án" tắt cho tới khi Sheet ghi `Bật` cho máy đó. Dữ liệu trong `%AppData%` giữ nguyên.
- Khi bật: tạo / xóa dự án trong menu 📁, tìm trong tài liệu dự án (kể cả theo từ khóa), tạo bộ quy tắc, kiểm bản vẽ
  theo quy tắc (cả block lồng nhau, bản vẽ nền, trang in).

### 2. Chat và bộ cài

- Nhiều đoạn chat (tab) trên một bản vẽ; popup câu hỏi / đã xong tự mở rộng theo nội dung; chốt hỏi trước khi in / lưu
  khi còn vi phạm.
- Bộ cài hiển thị hoàn toàn bằng tiếng Việt, kể cả hộp báo và trình gỡ cài đặt; cài đè khi AutoCAD vừa đóng không còn
  bị chặn nhầm.

### 3. Lưu ý khi nâng cấp từ v0.9.16

- Cập nhật như thường; không phải kích hoạt lại.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.18**` (thêm câu mở đầu về "Dự án" mặc định tắt).

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

```markdown
### Điểm mới
- **"Dự án" (thư mục làm việc, tìm kiếm, bộ quy tắc, bản vẽ gốc):** mặc định tắt; chủ plugin bật từng máy trong Google Sheet.
- **Nhiều đoạn chat (tab)** trên một bản vẽ; popup câu hỏi tự mở rộng theo nội dung.
- **Bộ cài hoàn toàn bằng tiếng Việt;** cài đè khi AutoCAD vừa đóng không còn bị chặn nhầm.

Bản thử, chưa thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Cả khối "Dự án" ở hai trạng thái Tắt và Bật; bộ cài tiếng Việt (D-5 trong [`test-log.md`](test-log.md)); cài đè khi
  AutoCAD vừa đóng (AC-1 đến AC-5).
- Lỗi thì bản sửa lấy số 0.9.19 (không đăng lại số đã dùng).
