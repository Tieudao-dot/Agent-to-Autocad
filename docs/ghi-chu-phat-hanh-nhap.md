# Ghi chú phát hành ClaudeCAD 0.9.12

*Soạn 01/12/2026 trên nhánh `claude/release`. Nội dung từ nhánh `claude/device-management` @ `70d0028` (code tới
`3cf4e31`). Chi tiết: [`ke-hoach-thoi-han-thiet-bi.md`](ke-hoach-thoi-han-thiet-bi.md) và
[`activation/README.md`](../activation/README.md). Bản này chưa có bộ cài thử và chưa thử trên AutoCAD thật (xem cuối
file).*

---

## A. Điểm mới so với v0.9.11 (viết cho người dùng)

### 1. Thời hạn sử dụng cho từng máy

- Chủ plugin đặt được thời hạn dùng cho từng máy: 3 / 7 / 15 / 30 ngày hoặc vĩnh viễn. Máy không được đặt thời hạn thì
  dùng như trước, không giới hạn.
- Khung chat báo trước bằng thẻ ⏳ khi còn 15 / 7 / 3 / 1 ngày, mỗi mốc một lần.
- Hết hạn thì khung chat khóa với câu "Hết thời hạn sử dụng… để gia hạn", đúng giờ, kể cả khi đang mở AutoCAD hay mất
  mạng. Bản vẽ và AutoCAD không bị ảnh hưởng, chỉ khung chat ClaudeCAD ngừng nhận tin.
- Chủ plugin gia hạn là máy mở lại ở lần kiểm tra kế tiếp (mỗi giờ, hoặc bấm **Kiểm tra lại**).
- ⚙ hiện số ngày còn lại.

### 2. Riêng chủ plugin

- Trong Google Sheet: cột **Thời hạn** ▾ `3 / 7 / 15 / 30 ngày / Vĩnh viễn` (trống = vĩnh viễn), đếm từ lúc chọn; chọn
  lại là gia hạn. Máy chủ tự ghi **Ngày bắt đầu** (sửa tay được), **Hết hạn**, **Còn lại (ngày)**.
- Cần máy chủ đã cập nhật `Code.gs` có phần thời hạn (xem `activation/README.md`). Máy chủ mới vẫn chạy với plugin cũ:
  máy cài bản ≤ 0.9.11 hết hạn vẫn bị khóa ở lần kiểm tra trực tuyến kế tiếp, nhưng không có thẻ đếm ngày.

### 3. Lưu ý khi nâng cấp từ v0.9.11

- Cập nhật như thường; không phải kích hoạt lại. Skill, macro, lịch sử chat được giữ nguyên.
- Máy chưa được đặt thời hạn không thấy gì thay đổi.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi nhãn dòng 0.9.12 thành bản phát hành.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

*Khi phát hành, CI (`bundle/release-highlights.mjs`) lấy khối markdown đầu tiên của mục C này nối vào dưới phần link
tải + SHA-256. Chỉ lấy khi dòng tiêu đề đầu file ghi đúng số phiên bản đang phát hành; thiếu mục C hoặc khối rỗng thì
mô tả giữ như CI tự sinh.*

```markdown
### Điểm mới
- **Thời hạn sử dụng cho từng máy:** chủ plugin đặt được 3 / 7 / 15 / 30 ngày hoặc vĩnh viễn cho từng máy. Khung chat báo trước khi còn 15 / 7 / 3 / 1 ngày; hết hạn thì khung chat khóa cho tới khi được gia hạn. ⚙ hiện số ngày còn lại.
- Máy không được đặt thời hạn dùng như trước, không có gì thay đổi.

Nâng cấp từ 0.9.11 không phải kích hoạt lại. Phần mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Thời hạn sử dụng (thẻ ⏳, khóa đúng giờ, khóa khi mất mạng, gia hạn) chưa chạy trên máy thật; CI chỉ build và chạy
  test lõi / giao diện, phần máy chủ chạy bằng Apps Script giả lập. Thử theo `test-log.md` K-25 … K-29 (dùng mốc
  `3 ngày` và sửa tay Ngày bắt đầu lùi để thử nhanh).
- Các mục của 0.9.8 – 0.9.11 cũng chưa thử.

## Rủi ro đã biết

- Đây là phần khóa máy: nếu có lỗi trong cách tính hạn thì máy khách có thể bị khóa nhầm. Máy không đặt thời hạn đi
  theo nhánh cũ (không có dòng thời hạn) nên không bị ảnh hưởng; nên thử K-25 … K-29 trên một máy trước khi đặt thời
  hạn cho máy khách.
- Người rành kỹ thuật xóa file trạng thái thì được thêm tối đa 7 ngày (giống lệnh Disabled hiện nay).

## Bước phát hành (thread gộp nhánh & phát hành)

1. Gộp `claude/device-management` @ `70d0028`, nâng phiên bản lên 0.9.12 (số mới; không đăng lại số đã phát hành).
2. CI `release: "false"` xanh trên commit cuối của `claude/release`, rồi PR + merge `main` (CI tự phát hành) sau khi
   chủ dự án đồng ý trực tiếp.
3. Gửi thread lưu trữ bộ cài link tải trực tiếp + kích thước + SHA-256; báo luồng chính và thread bảo mật.
