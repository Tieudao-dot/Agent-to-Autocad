# Tạo Release v0.9.19 (cậu tự làm, khoảng 10 phút)

`main` đã lên 0.9.19 lúc 25/12/2026 (commit `3929565`). Tự kiểm: <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/main/agent/package.json>, dòng 3 ghi `"version": "0.9.19"`.

**Trước khi đăng xong, đừng bấm chạy lại CI ở kho chính và đừng đẩy thêm gì vào `main`:** CI kho chính đã chạy lại được, thấy số 0.9.19 chưa có Release thì nó tự đăng một bản thử, trùng việc với cậu.

## Bước 1. Tải 4 file

Đăng nhập GitHub bằng tài khoản có quyền vào kho CI, rồi bấm từng link (trang báo 404 là chưa đăng nhập đúng tài khoản):

1. <https://github.com/truongbk/agent-to-autocad-ci/releases/download/rc-0.9.19/ClaudeCAD-Setup.exe> (143.936.493 byte)
2. <https://github.com/truongbk/agent-to-autocad-ci/releases/download/rc-0.9.19/ClaudeCAD-0.9.19.zip> (208.144.380 byte)
3. <https://github.com/truongbk/agent-to-autocad-ci/releases/download/rc-0.9.19/latest.json> (227 byte)
4. <https://github.com/truongbk/agent-to-autocad-ci/releases/download/rc-0.9.19/install.ps1> (8.571 byte)

Đúng: thư mục Downloads có đủ 4 file, **đúng tên như trên**. Tên bị thêm số, ví dụ `latest (1).json`, thì xóa bản cũ và đổi lại cho đúng. Không giải nén file zip.

Kiểm file (nên làm): mở PowerShell, dán
`cd $HOME\Downloads; Get-FileHash ClaudeCAD-Setup.exe, ClaudeCAD-0.9.19.zip, latest.json | Format-List Hash`. Ba mã phải lần lượt là:

```
7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794
EB802FF79C88BF0FAF816172C1B0708E6A263A56033770C967A374B8D113CE79
CF14B49222F4188F71F78A158243219B850F18C9DB25FA4AD94E8A188C8BE396
```

## Bước 2. Mở trang tạo Release (đã điền sẵn)

<https://github.com/Tieudao-dot/Agent-to-Autocad/releases/new?tag=v0.9.19&target=main&title=ClaudeCAD%20v0.9.19>

Đúng: ô tag ghi `v0.9.19` (kèm dòng báo tag sẽ được tạo khi đăng), **Target** là `main`, tiêu đề là `ClaudeCAD v0.9.19`. Ô tag còn trống thì bấm **Choose a tag**, gõ
`v0.9.19`, bấm **Create new tag: v0.9.19 on publish**.

**Đừng tạo tag `v0.9.19` riêng ở chỗ khác:** tag có mà Release chưa có thì CI tự mở bản đó cho mọi máy. Làm đúng trang trên thì tag và Release được tạo cùng lúc.

## Bước 3. Dán mô tả

Chép cả khung dưới, dán vào ô mô tả lớn:

```markdown
ClaudeCAD 0.9.19

Tải trực tiếp (bấm là tải): https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.19/ClaudeCAD-Setup.exe

Hướng dẫn cài: https://github.com/Tieudao-dot/Agent-to-Autocad/blob/main/bo-cai/README.md

Kiểm tra file tải về (PowerShell: Get-FileHash .\ClaudeCAD-Setup.exe):
- ClaudeCAD-Setup.exe: 143936493 bytes
- SHA-256: 7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794

### Điểm mới
- **Ổn định hơn:** sửa lỗi AutoCAD có thể treo khi thoát hoặc khi dừng trợ lý; AutoCAD bớt đứng khi có bản vẽ nền lớn.
- **Trang in và PDF:** trang A3 ngang không còn ra dọc, khung tên không tràn giấy, PDF ra đúng hướng; CAD nhìn được trang in.
- **Vẽ và lưu:** tô hatch hết báo lỗi, bắt điểm trong bản vẽ nền, báo rõ lý do khi file không lưu được.
- **Khung chat:** nút "⤢ Mở rộng" cho tin dài; tự mở lại cùng AutoCAD; tìm lại đoạn chat khi file đổi tên.
- **"Dự án"** (máy được bật): đọc PDF theo từng dòng, tìm số theo đơn vị khác, nhập đúng khoảng số thập phân.

### Lưu ý
- Đoạn chat của bản vẽ **chưa lưu** tự xóa sau 14 ngày; lần mở AutoCAD đầu tiên sau cập nhật dọn ngay các đoạn quá hạn.
- Bộ quy tắc nhập bằng 0.9.18 có khoảng số thập phân: mở ra kiểm hoặc nhập lại.
```

## Bước 4. Kéo 4 file vào

Kéo cả 4 file từ Downloads thả vào khung **Attach binaries by dropping them here or selecting them** ở dưới ô mô tả. Chờ tải lên xong hết. Đúng: danh sách có đủ 4 dòng, không còn thanh
chạy. **Đừng bấm đăng khi còn file đang tải.**

## Bước 5. Chọn ai nhận được bản này, rồi đăng

### Cách A: bản thử, chỉ máy cậu chọn được báo

1. Dán thêm dòng này vào **đầu** ô mô tả: `**BẢN THỬ** — chưa mở cho mọi máy. Chỉ máy được chủ plugin chọn mới nhận thông báo cập nhật lên bản này.`
2. Chọn **Set as a pre-release**, bấm **Publish release**.
3. Kiểm: <https://github.com/Tieudao-dot/Agent-to-Autocad/releases> có v0.9.19 với nhãn *Pre-release*, còn
   <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json> vẫn ghi `0.9.18`.
4. Báo cho máy thử: mở Google Sheet "ClaudeCAD – Thiết bị" (<https://drive.google.com/drive/search?q=ClaudeCAD>), ở dòng của máy đó chọn `0.9.19` trong cột
   **Cập nhật lên bản**. Lần mở AutoCAD sau, máy đó hiện thẻ "Có phiên bản 0.9.19 cho máy này". Danh sách chưa có 0.9.19 thì gõ thêm vào cột A của trang **Phiên bản**.
5. Thử xong, muốn mở cho mọi máy: vào <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/edit/v0.9.19>, xóa dòng BẢN THỬ, bỏ *pre-release*, chọn
   **Set as the latest release**, bấm **Update release**. Không phải tải lại file.

### Cách B: mở cho mọi máy ngay

1. Chọn **Set as the latest release** (không chọn *pre-release*), bấm **Publish release**.
2. Kiểm: <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest> hiện **ClaudeCAD v0.9.19** với đủ 4 file, và
   <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json> ghi `0.9.19` (có thể chậm vài phút).
3. Từ lúc này mọi máy khách được báo có bản mới (mỗi máy kiểm một lần mỗi ngày). Gửi khách nội dung ở
   <https://github.com/Tieudao-dot/Agent-to-Autocad/blob/main/docs/cap-nhat-0.9.19-gui-khach.md>.

**Khác nhau quan trọng:** máy nào cài 0.9.19 thì lần mở AutoCAD đầu tiên xóa hẳn các đoạn chat của bản vẽ chưa lưu đã quá 14 ngày, không lấy lại được. Bản này cũng chưa thử trên AutoCAD thật.

## Sau khi đăng

- Trang <https://github.com/Tieudao-dot/Agent-to-Autocad/actions> tự hiện một lượt chạy cho `v0.9.19`: bình thường. Lượt đó chỉ build và test; thấy Release đã có thì không đăng hay sửa gì. Lượt `main` ghi
  *Cancelled* là do thread phát hành chủ động dừng, cứ để yên.
- Nhắn "đã đăng 0.9.19" ở thread Gộp nhánh & phát hành (<https://claude.ai/code/session_01D56HmErdvF4wWAbxpf9F5t>) để được kiểm file và link.
- Đăng nhầm cách: sửa ở <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/edit/v0.9.19>. Đừng xóa rồi tạo lại Release hay tag.
