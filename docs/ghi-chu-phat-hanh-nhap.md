# Ghi chú phát hành ClaudeCAD 0.9.15

*Soạn 08/12/2026 trên nhánh `claude/release`, từ `main` @ `9a5e6b7` (v0.9.14) + bản sửa `39c5485`. Chủ dự án chọn
phát hành **chính thức cho mọi máy**, không qua bước bản thử.*

---

## A. Điểm mới so với v0.9.14 (viết cho người dùng)

### 1. Sửa lỗi chọn model trong ⚙

- Chọn trong ⚙ ▸ Model đúng model mà trợ lý dùng làm dự phòng (vd. Sonnet) thì mọi tin nhắn báo thẻ đỏ *"Không khởi
  tạo được phiên Claude: Fallback model cannot be the same as the main model"*. Lỗi có từ 0.9.9.
- Nay trợ lý tự lấy model mặc định làm dự phòng; nếu vẫn trùng thì chạy không có dự phòng. Đổi model giữa đoạn chat
  cũng không còn lỗi.
- Cách gỡ tạm trên bản cũ: ⚙ ▸ Model chọn *Mặc định* rồi gửi lại.

### 2. Lưu ý khi nâng cấp từ v0.9.14

- Cập nhật như thường; không phải kích hoạt lại. Bộ cài giữ nguyên cách xử lý khi AutoCAD đang mở.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.15**`.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

```markdown
### Điểm mới
- **Sửa lỗi chọn model trong ⚙:** chọn model trùng với model dự phòng của trợ lý (vd. Sonnet) không còn báo "Fallback model cannot be the same as the main model"; đổi model giữa đoạn chat cũng không còn lỗi.

Nâng cấp từ 0.9.14 không phải kích hoạt lại.
```

---

## Chưa thử trên AutoCAD thật

- Mục D-4 trong [`test-log.md`](test-log.md): chọn từng model trong ⚙ ▸ Model rồi gửi tin, kể cả đổi giữa đoạn chat.
- Lỗi thì bản sửa lấy số 0.9.16 (không đăng lại số đã dùng).

## Bước phát hành (thread gộp nhánh & phát hành)

1. Nâng 0.9.15 trên `claude/release`; CI `release: "false"` xanh.
2. Chủ dự án đồng ý → PR + merge `main` → CI đăng v0.9.15 dạng bản thử → ngay sau đó CI `promote: "0.9.15"` mở cho mọi
   máy (cùng bộ cài), theo lựa chọn "chính thức luôn" của chủ dự án.
3. Gửi thread lưu trữ bộ cài link tải + kích thước + SHA-256; báo luồng chính.
