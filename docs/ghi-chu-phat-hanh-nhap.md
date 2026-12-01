# Ghi chú phát hành ClaudeCAD 0.9.11

*Soạn 01/12/2026 trên nhánh `claude/release`. Nội dung từ nhánh `claude/tu-kiem-tra` @ `947173b` (đã gồm
`claude/nghien-cuu-skill` @ `358bc07`). Chi tiết kỹ thuật: [`ke-hoach-tu-kiem.md`](ke-hoach-tu-kiem.md) mục 11 và
[`nghien-cuu-skill.md`](nghien-cuu-skill.md) mục 9. Bản này phát hành khi chưa có bộ cài thử và chưa thử trên AutoCAD
thật (xem cuối file).*

---

## A. Điểm mới so với v0.9.10 (viết cho người dùng)

### 1. Ba skill mẫu hỏi thông số trước khi vẽ

- Với `ve-kien-truc`, `ve-mep`, `ve-ha-tang`: trước lần vẽ đầu tiên trong đoạn chat, Claude gửi một danh sách ngắn các
  thông số chính (tỷ lệ in, tường, layer, chữ, dim… tùy skill) kèm giá trị mẫu.
- Bạn trả lời "ok" hoặc sửa dòng cần đổi, rồi Claude mới vẽ.
- Thông số đã có trong yêu cầu, ô Tỷ lệ, Ghi chú dự án, hoặc đã xác nhận trong đoạn chat thì không hỏi lại.

### 2. Lệnh vẽ và Tự kiểm theo thông số bạn đã chọn

- Bạn đổi cỡ chữ, chữ kích thước hay layer khi trả lời thì Claude ghi lại cho cả đoạn chat (bước *Lưu thông số đã xác
  nhận*).
- Lệnh vẽ và Tự kiểm dùng số đó thay cho bảng mẫu của skill, nên không còn báo lệch "chiều cao chữ", "dim style" hay
  "layer ngoài chuẩn" vì bạn chọn khác mẫu.
- Mở lại đoạn chat thì thông số vẫn còn; bấm **Đoạn chat mới** thì Claude hỏi lại.
- Ô **Tỷ lệ** trên khung chat luôn được ưu tiên hơn tỷ lệ nói trong chat.

### 3. Lưu ý khi nâng cấp từ v0.9.10

- Cập nhật như thường; không phải kích hoạt lại. Skill, macro, lịch sử chat được giữ nguyên.
- Máy đã cài nhận 3 skill mẫu bản mới ở lần mở AutoCAD đầu tiên sau khi cập nhật, nếu bạn chưa sửa skill mẫu đó. Nếu
  bạn từng sửa skill mẫu thì phần sửa nằm ở skill riêng `<tên>-sua`; skill riêng đó không có bước hỏi thông số.
- Mỗi lượt gửi cho Claude dài hơn khoảng 350 token (có cache).

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.11**`.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

*Khi phát hành, CI (`bundle/release-highlights.mjs`) lấy khối markdown đầu tiên của mục C này nối vào dưới phần link
tải + SHA-256. Chỉ lấy khi dòng tiêu đề đầu file ghi đúng số phiên bản đang phát hành; thiếu mục C hoặc khối rỗng thì
mô tả giữ như CI tự sinh.*

```markdown
### Điểm mới
- **3 skill mẫu hỏi thông số trước khi vẽ** (kiến trúc, MEP, hạ tầng): Claude gửi danh sách ngắn các thông số chính kèm giá trị mẫu, bạn trả lời "ok" hoặc sửa dòng cần đổi rồi Claude mới vẽ. Thông số đã có thì không hỏi lại.
- **Lệnh vẽ và Tự kiểm theo thông số bạn đã chọn:** đổi cỡ chữ, chữ kích thước hay layer trong chat thì Claude ghi lại cho cả đoạn chat; Tự kiểm không còn báo lệch vì bạn chọn khác bảng mẫu.

Nâng cấp từ 0.9.10 không phải kích hoạt lại. Phần mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Phần hỏi thông số và lưu thông số theo đoạn chat chưa chạy trên AutoCAD thật; CI chỉ build và chạy test lõi / giao
  diện. Thử theo phần K của [`checklist-thu-that.md`](checklist-thu-that.md) (K1–K6), ghi kết quả vào `test-log.md`
  (TS-1 … TS-6).
- Các mục của 0.9.8 – 0.9.10 cũng chưa thử: `test-log.md` S-8 … S-11, I-6, 2D-1 …, phần quản lý thiết bị bản 2.

## Giới hạn đã biết

- Danh sách lệnh gửi Claude: 103 lệnh / 134.468 ký tự, sát ngưỡng 135.000 ký tự của test. Thêm lệnh mới ở bản sau cần
  rút gọn mô tả lệnh hoặc xem lại ngưỡng.

## Bước phát hành (thread gộp nhánh & phát hành)

1. Gộp `claude/tu-kiem-tra` @ `947173b`, nâng phiên bản lên 0.9.11 (số mới; không đăng lại số đã phát hành).
2. CI `release: "false"` xanh trên commit cuối của `claude/release`, rồi PR + merge `main` (CI tự phát hành) sau khi
   chủ dự án đồng ý trực tiếp.
3. Gửi thread lưu trữ bộ cài link tải trực tiếp + kích thước + SHA-256; báo luồng chính.
