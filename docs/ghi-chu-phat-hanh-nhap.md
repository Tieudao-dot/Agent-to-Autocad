# Ghi chú phát hành ClaudeCAD 0.9.13

*Soạn 02/12/2026 trên nhánh `claude/release`. Bản đầu tiên đi qua kênh thử ([`ke-hoach-kenh-thu.md`](ke-hoach-kenh-thu.md)):
merge `main` đăng **bản thử** (Pre-release), chỉ máy chủ plugin chọn mới được báo. Thử đạt và chủ dự án đồng ý thì
mới mở cho mọi máy. Nội dung từ `claude/tu-kiem-tra` @ `6bd47ec` (giảm token P1,
[`ke-hoach-giam-token-tool.md`](ke-hoach-giam-token-tool.md)) và `claude/device-management` @ `c1468f4` (sửa lỗi Disabled,
đã có trên `main`).*

---

## A. Điểm mới so với v0.9.12 (viết cho người dùng)

### 1. Mỗi lượt chat tốn ít token hơn

- Danh sách lệnh gửi kèm mỗi lần Claude gọi lệnh gọn lại: mỗi request từ khoảng 43,8 nghìn xuống khoảng 29,4 nghìn
  token (ước, giảm khoảng 33 %), nên hạn mức Claude dùng chậm hơn.
- Không đổi tên lệnh hay cách dùng; macro, skill và bản vẽ cũ dùng như trước.

### 2. Lệnh khóa máy (Disabled) có hiệu lực nhanh hơn

- Máy đang dùng hỏi lại chủ plugin khi lần kiểm tra trước đã quá 15 phút (trước: mỗi giờ), nên đổi `Disabled` là máy
  đang chat bị khóa trong vài phút.
- ⚙ ▸ Hướng dẫn bắt đầu ghi lần kiểm tra gần nhất và lý do khi không kiểm được.
- Không dán lại được mã miễn kiểm tra cũ sau khi bị khóa.

### 3. Lưu ý khi nâng cấp từ v0.9.12

- Cập nhật như thường; không phải kích hoạt lại.

---

## B. Dòng "Lịch sử phiên bản" trong `bo-cai/README.md`

Dòng `0.9.13` từng ghi *(bản thử, chỉ máy được chọn)*. Đã bỏ phần ghi chú đó ngày 04/12/2026 khi 0.9.13 mở cho mọi máy.

---

## C. Mô tả bản phát hành trên GitHub Releases (CI tự nối vào cuối mô tả)

*CI (`bundle/release-highlights.mjs`) lấy khối markdown đầu tiên của mục C nối vào dưới phần link tải + SHA-256; bản
thử còn có dòng **BẢN THỬ** ở đầu (CI tự thêm, tự bỏ khi mở cho mọi máy).*

```markdown
### Điểm mới
- **Mỗi lượt chat tốn ít token hơn:** danh sách lệnh gửi cho Claude gọn lại, mỗi request giảm khoảng 33 %, nên hạn mức dùng chậm hơn. Không đổi cách dùng.
- **Lệnh khóa máy có hiệu lực nhanh hơn:** máy đang dùng tự hỏi lại khi lần kiểm tra trước đã quá 15 phút.

Nâng cấp từ 0.9.12 không phải kích hoạt lại.
```

---

## Thử trên máy được chọn (trước khi mở cho mọi máy)

- Giảm token: phần L của [`checklist-thu-that.md`](checklist-thu-that.md) (L1–L5).
- Sửa Disabled: đổi máy thử sang `Disabled` trong Sheet khi đang chat → trong vài phút khung chat khóa; đổi lại `Active`
  → bấm **Kiểm tra lại** là dùng tiếp ([`chay-thu-bao-mat-0.9.12.md`](chay-thu-bao-mat-0.9.12.md)).
- Kênh thử: máy khác không được báo 0.9.13; `CLAUDECHATUPDATE` trên máy khác vẫn báo 0.9.12 là mới nhất.

## Bước phát hành (thread gộp nhánh & phát hành)

1. Gộp `6bd47ec`, nâng 0.9.13; CI `release: "false"` xanh.
2. Máy chủ thật đã lên `Code.gs` có kênh thử (thread Bảo mật kiểm); chủ dự án đồng ý → PR + merge `main` → CI đăng
   Pre-release v0.9.13. Kiểm: nhãn Pre-release, `releases/latest/download/latest.json` vẫn 0.9.12, bộ cài tải được.
3. Chủ dự án chọn 0.9.13 cho máy thử, thử các mục trên.
4. Đạt và chủ dự án đồng ý → CI `promote: "0.9.13"`. Lỗi → bản sửa lấy số 0.9.14.
