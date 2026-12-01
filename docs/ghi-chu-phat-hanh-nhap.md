# Ghi chú phát hành ClaudeCAD 0.9.10

*Soạn 30/11/2026 trên nhánh `claude/release`. Bản 0.9.10 thay cho 0.9.9: cùng tính năng, số phiên bản mới.*

**Vì sao có 0.9.10:** bản 0.9.9 được đăng hai lần cùng số (29/11 từ `main` @ `3ffb990`, rồi 30/11 ghi đè bằng bản có
"Quản lý thiết bị bản 2" từ `main` @ `1123803`). Máy cài bản ngày 29/11 tự báo là 0.9.9 nên máy chủ và
`CLAUDECHATUPDATE` đều coi là mới nhất: máy đó không có thẻ "Có phiên bản X" / nút Tải về và không bao giờ được báo
cập nhật. Khách đã gặp lỗi này. Số mới 0.9.10 làm mọi máy 0.9.9 (cả hai bản) và cũ hơn đều được báo cập nhật.
Từ nay không đăng lại bộ cài dưới số phiên bản đã phát hành.

So với bản 0.9.9 ngày 30/11, plugin có thêm hai bản sửa nhỏ từ `claude/device-management` @ `10e8cd6`:

- Thẻ "Có phiên bản X" chỉ hiện nút **Tải về** khi bộ cài của bản đó có thật trên trang phát hành; nếu chủ plugin gõ
  một số phiên bản chưa phát hành thì thẻ ghi rõ "chưa tải được" thay vì mở trang lỗi. Mất mạng / không kiểm được thì
  nút vẫn hiện.
- `CLAUDECHATUPDATE` luôn đọc lại thông tin bản mới lúc tải, không dùng bản đã nhớ từ lần kiểm trước (tránh báo sai
  checksum khi file trên trang phát hành đã đổi).

Máy chủ kích hoạt có bản sửa "số phiên bản trong
Sheet giữ dạng chữ" (`46e9a94`, đã triển khai riêng).

Phần dưới đây là ghi chú của 0.9.9, giữ lại vì là nội dung tính năng của bản này.

---

# (Nội dung 0.9.9)

*Soạn 29/11/2026 trên nhánh `claude/release`. Nội dung từ nhánh `claude/tu-kiem-tra` @ `e010074`. Chi tiết kỹ thuật:
[`ke-hoach-nang-cap-tool-2d.md`](ke-hoach-nang-cap-tool-2d.md) mục 8. Bản này phát hành khi chưa có bộ cài thử và
chưa thử trên AutoCAD thật (xem cuối file).*

*Phát hành lại 30/11/2026: thêm "Quản lý thiết bị bản 2" từ nhánh `claude/device-management` @ `9db7375`
([`ke-hoach-quan-ly-thiet-bi-v2.md`](ke-hoach-quan-ly-thiet-bi-v2.md)), vẫn giữ số 0.9.9 theo quyết định của chủ dự
án. Hệ quả đã biết: máy cài 0.9.9 bản ngày 29/11 không được báo cập nhật (trùng số) và phải tải lại bộ cài để có phần
mới; có hai bộ cài khác nhau cùng tên 0.9.9, phân biệt bằng SHA-256.*

---

## A. Điểm mới so với v0.9.8 (viết cho người dùng)

### 1. Claude sửa hình 2D được nhiều hơn

- **Kéo giãn, cắt đứt, nối dài / rút ngắn, căn chỉnh** (STRETCH, BREAK, LENGTHEN, ALIGN).
- **Chép thuộc tính** từ đối tượng này sang đối tượng khác (MATCHPROP).
- **Đổi thứ tự hiển thị** (DRAWORDER), ví dụ đưa hatch ra sau chữ.
- **Dọn nét trùng** (OVERKILL).

### 2. Vẽ nhanh hơn cho kiến trúc

- **Tường đôi nét** theo đường tim, nhiều đoạn một lần; góc và chỗ giao chữ T / L / chữ thập tự sạch.
- **Lưới trục có bong bóng** 1, 2, 3… / A, B, C… theo tỷ lệ in.
- **Hatch bằng điểm bên trong** vùng kín, plugin tự tìm biên.

### 3. Ghi chú, chia đều, nhóm

- Dim độ dài cung, dấu tâm, dung sai ± cho dim, chữ diện tích tự cập nhật khi sửa hình, đánh số tự động (phòng, cột).
- **Chia đều / chia theo bước** (DIVIDE / MEASURE) bằng điểm hoặc block.
- **Group và region** (cộng / trừ / giao vùng, có diện tích).

### 4. Nhập file

- Bảng tọa độ `.csv` / `.xlsx` (đổi trục VN-2000, trừ gốc), ảnh raster, ghép bản vẽ `.dwg` / `.dxf` khác.

### 5. Chọn và hoàn tác

- Chọn đối tượng **theo tên block** và **theo chữ** trong bản vẽ.
- **Hoàn tác nhiều lượt** ("hoàn tác 3 lượt vừa rồi"). Plugin không làm khi giữa các lượt bạn đã sửa tay.

### 6. Tự kiểm thêm 2 lỗi

- Nét thẳng chồng lên nhau một phần; đối tượng có cao độ Z khác 0. Hai lỗi này Claude phải sửa, plugin không tự sửa.

### 7. Thông báo cập nhật và tin nhắn từ chủ plugin (quản lý thiết bị bản 2)

- Khung chat hiện thẻ **"Có phiên bản X"** với nút **Tải về** / **Để sau** khi chủ plugin báo có bản mới cho máy đó.
  Link tải do plugin tự ghép, luôn là trang phát hành của dự án.
- Chủ plugin gửi được **tin nhắn tới từng máy**; mỗi tin hiện một lần.
- Plugin hỏi trạng thái **mỗi giờ** (trước khoảng 6 giờ), nên lệnh khóa / mở máy có hiệu lực nhanh hơn.
- Gỡ cài đặt báo về cho chủ plugin (cột **Đã gỡ lúc** trong bảng thiết bị).
- Mọi thông báo đều có chữ ký số của chủ plugin.
- Riêng chủ plugin: trong Google Sheet chọn **bản cập nhật cho từng máy**, **Kiểu thông báo** (`Không báo` / `Chỉ báo`
  / `Báo + nút Tải về`) và **phiên bản tối thiểu**. Cần máy chủ đã cập nhật `Code.gs` bản 2 (xem `activation/README.md`).

### 8. Lưu ý khi nâng cấp từ v0.9.8

- Cập nhật như thường; không phải kích hoạt lại. Skill, macro, lịch sử chat được giữ nguyên.
- 3 skill mẫu có bản mới (dùng tường đôi nét, lưới trục, 2 lỗi tự kiểm mới). Máy đã cài nhận bản mới ở lần mở
  AutoCAD đầu tiên nếu bạn chưa sửa skill đó; skill đã sửa được giữ nguyên.
- Danh sách lệnh gửi cho Claude mỗi lượt dài hơn khoảng 14 % (khoảng 4 nghìn token, có cache), nên mỗi lượt tốn hạn
  mức hơn một chút.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Đã đổi dòng "Bản kế tiếp" thành `**0.9.9**`.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

*Khi phát hành, CI (`bundle/release-highlights.mjs`) lấy khối markdown đầu tiên của mục C này nối vào dưới phần link
tải + SHA-256. Chỉ lấy khi dòng tiêu đề đầu file ghi đúng số phiên bản đang phát hành; thiếu mục C hoặc khối rỗng thì
mô tả giữ như CI tự sinh.*

```markdown
### Điểm mới
- **Bản thay cho 0.9.9, cùng tính năng.** Bản 0.9.9 từng được đăng hai lần cùng số; máy cài bản ngày 29/11 thiếu thẻ "Có phiên bản mới" / nút Tải về và không được báo cập nhật. Cài 0.9.10 là có đủ.
- **Nút Tải về** chỉ hiện khi bộ cài có thật trên trang phát hành; lệnh cập nhật luôn đọc lại thông tin bản mới lúc tải.
- Tính năng của 0.9.9 vẫn nguyên: lệnh sửa hình 2D, tường đôi nét, lưới trục, hatch bằng điểm bên trong, nhập file, hoàn tác nhiều lượt, tự kiểm 16 lỗi, thông báo và tin nhắn từ chủ plugin.

Nâng cấp từ 0.9.8 / 0.9.9 không phải kích hoạt lại. Các lệnh 2D mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Phần gọi AutoCAD của 10 lệnh mới chưa chạy trên AutoCAD thật lần nào; CI chỉ build và chạy test lõi / giao diện.
  Thử theo phần J của [`checklist-thu-that.md`](checklist-thu-that.md) (J1–J23), ghi kết quả vào `test-log.md` (2D-1 …).
- Quản lý thiết bị bản 2 (thẻ cập nhật, tin nhắn, báo gỡ cài đặt) chưa thử trên máy thật; các mục thử nằm trong
  `test-log.md`.
- Các mục của 0.9.8 cũng chưa thử: `test-log.md` S-8 … S-11, I-6.

## Bước phát hành 0.9.10 (thread gộp nhánh & phát hành)

1. Nâng phiên bản lên 0.9.10 trên `claude/release` (từ `main` @ `9c087c0`); CI `release: "false"` xanh.
2. PR + merge `main` sau khi chủ dự án đồng ý trực tiếp; số mới nên CI tự phát hành, tag `v0.9.10` trỏ đúng commit.
3. Gửi thread lưu trữ bộ cài link tải + kích thước + SHA-256; báo luồng chính và thread bảo mật.
