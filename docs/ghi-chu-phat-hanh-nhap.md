# Ghi chú phát hành ClaudeCAD 0.9.14

*Soạn 08/12/2026 trên nhánh `claude/release`, từ gói `claude/deploy-product-build1` @ `4b323d0` của thread Deploy
Product (các phần 1, 2, 3, 7, 8, 9, 10, 11 trong [`deploy-product.md`](deploy-product.md); phần 5, sửa bộ cài khi AutoCAD
vừa đóng, để lại kho). Chủ dự án chọn phát hành **chính thức cho mọi máy**, không qua bước bản thử, khi chưa thử trên
AutoCAD thật (xem cuối file).*

---

## A. Điểm mới so với v0.9.13 (viết cho người dùng)

### 1. Mỗi lượt chat tốn ít token hơn nữa

- Claude chỉ nhận đầy đủ 31 lệnh hay dùng; hơn 70 lệnh ít dùng chỉ gửi tên, lần đầu cần trong đoạn chat thì Claude tự
  nạp. Mỗi request từ khoảng 29,4 nghìn (0.9.13) xuống khoảng 14,4 nghìn token (ước).
- Bỏ các lần gọi phụ của trợ lý: lượt nhỏ tốn ít hơn khoảng 34 %.
- Lệnh đọc bản vẽ và lệnh sửa trả kết quả gọn hơn: rà soát một file lớn từ khoảng 97,1 nghìn xuống khoảng 63,9 nghìn
  token.
- Lần đầu dùng một lệnh ít dùng trong đoạn chat có thể chậm thêm vài giây. Không đổi tên lệnh; macro, skill, bản vẽ cũ
  không ảnh hưởng.

### 2. Nút "Nén ngay" cho đoạn chat dài

- Đoạn chat trên 600 nghìn token có nút **Nén ngay** để thu gọn lịch sử, chat tiếp không phải mở đoạn mới.

### 3. Kiểm tra cập nhật

- ⚙ ▸ Trợ giúp có nút **⟳ Kiểm tra cập nhật**; hỏi Claude "có bản mới chưa?" trong chat cũng được.

### 4. Skill mẫu thứ 4: "Kiểm tra cấu trúc bản vẽ"

- Skill `kiem-tra-cau-truc-ban-ve` (nhãn Default): Claude rà soát file DWG (layout, xref, layer kể cả file vài trăm
  layer, block, style / font, đối tượng lạc, layer 0, chính tả tên tờ) rồi báo cáo lại. Chỉ đọc, không sửa bản vẽ.

### 5. Chữ đúng cỡ theo tỷ lệ in cho skill MEP và hạ tầng

- `ve-mep` và `ve-ha-tang` có bảng chiều cao chữ theo tỷ lệ in như skill kiến trúc; Tự kiểm báo chữ / dim sai cỡ với
  cả 3 skill mẫu.

### 6. Lưu ý khi nâng cấp từ v0.9.13

- Cập nhật như thường; không phải kích hoạt lại. Skill mẫu mới và bản mẫu cập nhật tự vào máy ở lần mở AutoCAD đầu
  tiên (skill mẫu bạn đã sửa được giữ nguyên).
- Bộ cài giữ nguyên cách xử lý khi AutoCAD đang mở như 0.9.13.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.14**`.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

```markdown
### Điểm mới
- **Mỗi lượt chat tốn ít token hơn nữa:** mỗi request giảm khoảng một nửa so với 0.9.13 (Claude chỉ nhận đủ các lệnh hay dùng, lệnh ít dùng tự nạp khi cần); kết quả đọc / sửa bản vẽ gọn hơn.
- **Nút "Nén ngay"** cho đoạn chat dài trên 600 nghìn token.
- **⟳ Kiểm tra cập nhật** trong ⚙ ▸ Trợ giúp; hỏi Claude "có bản mới chưa?" cũng được.
- **Skill mẫu mới "Kiểm tra cấu trúc bản vẽ":** rà soát layout, xref, layer, block, style, đối tượng lạc rồi báo cáo; chỉ đọc.
- **Chữ đúng cỡ theo tỷ lệ in** cho skill MEP và hạ tầng.

Nâng cấp từ 0.9.13 không phải kích hoạt lại. Phần mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- 8 phần của gói: checklist phần M, N, O, P, Q, I14 / I15, K-34, và gọi skill `kiem-tra-cau-truc-ban-ve` trên một file
  DWG nhiều layer ([`deploy-product.md`](deploy-product.md)).
- Lỗi thì bản sửa lấy số 0.9.15 (không đăng lại số đã dùng).

## Bước phát hành (thread gộp nhánh & phát hành)

1. Nâng 0.9.14 trên `claude/release` (từ `claude/deploy-product-build1` @ `4b323d0`); CI `release: "false"` xanh.
2. Chủ dự án đồng ý → PR + merge `main` → CI đăng v0.9.14 dạng bản thử (kênh thử) → ngay sau đó CI `promote: "0.9.14"`
   mở cho mọi máy (cùng bộ cài), theo yêu cầu đích danh của chủ dự án.
3. Gửi thread lưu trữ bộ cài link tải + kích thước + SHA-256; báo luồng chính và thread Deploy Product.
