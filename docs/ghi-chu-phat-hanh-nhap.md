# Ghi chú phát hành ClaudeCAD 0.9.16

*Soạn 16/12/2026 trên nhánh `claude/release`, từ gói `claude/deploy-product-build2` @ `d9c9c32` của thread Deploy
Product (dựng từ `main` @ `d611963`, v0.9.15). Chủ dự án chọn phát hành **chính thức cho mọi máy**, không qua bước
bản thử, khi chưa thử trên AutoCAD thật (xem cuối file).*

---

## A. Điểm mới so với v0.9.15 (viết cho người dùng)

### 1. Gửi được nhiều ảnh và ảnh lớn hơn trong khung chat

- Mỗi tin gửi tối đa **10 ảnh** (trước 5), mỗi ảnh tới **7 MB** (trước 3,5 MB), tổng ≤ 45 MB mỗi tin. Ảnh PNG quá
  lớn tự chuyển JPEG giảm chất lượng dần thay vì báo lỗi.
- Cả đoạn chat: cảnh báo khi chạm 60 ảnh, chặn ở 90 ảnh kèm gợi ý **Nén ngay**.

### 2. Ba skill mẫu "test lại bản vẽ"

- `test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang` (nhãn Default, không tự bật): bật cùng skill vẽ tương ứng rồi
  gõ "test lại bản vẽ"; Claude đo lại các đối tượng vừa vẽ theo chuẩn của skill vẽ, chỉ báo cáo, không tự sửa.

### 3. Lưu ý khi nâng cấp từ v0.9.15

- Cập nhật như thường; không phải kích hoạt lại. Bộ cài giữ nguyên.
- Bản sửa CI (chỉ ảnh hưởng người phát triển): `npm test` fail thì build đỏ thật.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.16**` (thêm giới hạn ảnh + bản sửa CI); mục "Giới hạn ảnh khung chat" đổi
tiêu đề thành "phát hành trong 0.9.16".

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

```markdown
### Điểm mới
- **Gửi nhiều ảnh hơn, ảnh lớn hơn:** 10 ảnh mỗi tin, mỗi ảnh tới 7 MB (PNG quá lớn tự chuyển JPEG); cả đoạn chat cảnh báo ở 60 ảnh, chặn ở 90 kèm gợi ý Nén ngay.
- **3 skill mẫu "test lại bản vẽ"** (kiến trúc, MEP, hạ tầng): đo lại các đối tượng vừa vẽ theo chuẩn của skill vẽ, chỉ báo cáo.

Nâng cấp từ 0.9.15 không phải kích hoạt lại. Phần mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Phần S của [`checklist-thu-that.md`](checklist-thu-that.md) (giới hạn ảnh) và gọi 3 skill test lại.
- Số "90 ảnh chưa chạm trần 128 MB mỗi request" là số đo của thread giới hạn ảnh, chưa kiểm trên máy khách.
- Lỗi thì bản sửa lấy số 0.9.17 (không đăng lại số đã dùng).

## Bước phát hành (thread gộp nhánh & phát hành)

1. Nâng 0.9.16 trên `claude/release` (từ `claude/deploy-product-build2` @ `d9c9c32`); CI `release: "false"` xanh.
2. Chủ dự án chọn "Chính thức luôn" → PR + merge `main` → CI đăng v0.9.16 dạng bản thử → CI `promote: "0.9.16"`.
3. Gửi thread lưu trữ bộ cài link tải + kích thước + SHA-256; báo luồng chính và thread Deploy Product.
