# Ghi chú phát hành ClaudeCAD 0.9.9

*Soạn 29/11/2026 trên nhánh `claude/release`. Nội dung từ nhánh `claude/tu-kiem-tra` @ `e010074`. Chi tiết kỹ thuật:
[`ke-hoach-nang-cap-tool-2d.md`](ke-hoach-nang-cap-tool-2d.md) mục 8. Bản này phát hành khi chưa có bộ cài thử và
chưa thử trên AutoCAD thật (xem cuối file).*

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

### 7. Lưu ý khi nâng cấp từ v0.9.8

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

Nâng cấp từ 0.9.8 không phải kích hoạt lại. Các lệnh mới chưa được thử trên AutoCAD thật; gặp lỗi xin báo lại.
```

---

## Chưa thử trên AutoCAD thật

- Phần gọi AutoCAD của 10 lệnh mới chưa chạy trên AutoCAD thật lần nào; CI chỉ build và chạy test lõi / giao diện.
  Thử theo phần J của [`checklist-thu-that.md`](checklist-thu-that.md) (J1–J23), ghi kết quả vào `test-log.md` (2D-1 …).
- Các mục của 0.9.8 cũng chưa thử: `test-log.md` S-8 … S-11, I-6.

## Bước phát hành (thread gộp nhánh & phát hành)

1. Gộp `claude/tu-kiem-tra` @ `e010074`, nâng phiên bản lên 0.9.9.
2. CI `release: "false"` xanh trên commit cuối của `claude/release`, rồi PR + merge `main` (CI tự phát hành) sau khi
   chủ dự án đồng ý trực tiếp.
3. Gửi thread lưu trữ bộ cài link tải trực tiếp + kích thước + SHA-256; báo luồng chính và thread tự kiểm.
