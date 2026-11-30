# Ghi chú phát hành ClaudeCAD 0.9.9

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
- **Claude sửa hình 2D:** kéo giãn, cắt đứt, nối dài / rút ngắn, căn chỉnh, chép thuộc tính, đổi thứ tự hiển thị, dọn nét trùng.
- **Tường đôi nét** theo đường tim (góc và chỗ giao tự sạch), **lưới trục có bong bóng**, **hatch bằng điểm bên trong**.
- **Ghi chú thêm:** dim độ dài cung, dấu tâm, dung sai, chữ diện tích tự cập nhật, đánh số tự động; chia đều / chia theo bước; group và region.
- **Nhập file:** bảng tọa độ .csv / .xlsx, ảnh, ghép bản vẽ .dwg / .dxf.
- **Chọn theo tên block và theo chữ; hoàn tác nhiều lượt.**
- **Tự kiểm thêm 2 lỗi:** nét chồng một phần, đối tượng có Z khác 0.
- **Thông báo từ chủ plugin:** thẻ "Có phiên bản mới" với nút Tải về, tin nhắn tới từng máy; trạng thái máy được kiểm tra mỗi giờ.

Nâng cấp từ 0.9.8 không phải kích hoạt lại. Các lệnh mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.

Bản 0.9.9 này đăng lại ngày 30/11 (thêm phần thông báo từ chủ plugin). Máy đã cài 0.9.9 ngày 29/11 cần tải lại bộ cài để có phần mới.
```

---

## Chưa thử trên AutoCAD thật

- Phần gọi AutoCAD của 10 lệnh mới chưa chạy trên AutoCAD thật lần nào; CI chỉ build và chạy test lõi / giao diện.
  Thử theo phần J của [`checklist-thu-that.md`](checklist-thu-that.md) (J1–J23), ghi kết quả vào `test-log.md` (2D-1 …).
- Quản lý thiết bị bản 2 (thẻ cập nhật, tin nhắn, báo gỡ cài đặt) chưa thử trên máy thật; các mục thử nằm trong
  `test-log.md`.
- Các mục của 0.9.8 cũng chưa thử: `test-log.md` S-8 … S-11, I-6.

## Bước phát hành lại (thread gộp nhánh & phát hành)

1. Gộp `claude/device-management` @ `9db7375` vào `claude/release`, giữ số 0.9.9; CI `release: "false"` xanh.
2. Chủ dự án xác nhận máy chủ Google đã cập nhật bản 2, rồi mới merge `main`.
3. Release v0.9.9 đã có nên CI trên `main` không tự phát hành lại; cần một bước đăng lại do chủ dự án đồng ý trực tiếp.
4. Gửi thread lưu trữ bộ cài link tải + kích thước + SHA-256 mới (thay dòng v0.9.9 cũ); báo luồng chính.
