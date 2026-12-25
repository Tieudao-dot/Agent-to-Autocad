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

## Bước 5. Đăng cho mọi máy

Cậu đã chọn **mở cho mọi máy** (25/12/2026). Đăng xong thì mọi máy khách được báo có bản mới, và máy nào cập nhật thì **lần mở AutoCAD đầu tiên xóa hẳn các đoạn chat của bản vẽ chưa lưu đã
quá 14 ngày**, không lấy lại được. Bản này chưa thử trên AutoCAD thật.

1. Ở cuối trang: **không** chọn *Set as a pre-release*, chọn **Set as the latest release**.
2. Nhìn lại lần cuối: tag `v0.9.19`, Target `main`, đủ 4 file. Bấm **Publish release**.

## Bước 6. Tự kiểm (2 phút)

1. <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest>: mở ra **ClaudeCAD v0.9.19**, nhãn *Latest*, mục Assets có đủ 4 file (GitHub tự thêm 2 dòng *Source code*, bỏ qua).
2. <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json>: file tải về, mở bằng Notepad, ghi `"version": "0.9.19"`. Còn ghi 0.9.18 thì chờ vài phút rồi tải lại.
3. <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe>: trình duyệt bắt đầu tải file khoảng 144 MB (thấy tải là được, có thể hủy).

## Bước 7. Google Sheet

Mở bảng "ClaudeCAD – Thiết bị": <https://drive.google.com/drive/search?q=ClaudeCAD>. Không cần dán lại `Code.gs`.

1. Trang **Thiết bị**, cột **Cập nhật lên bản**: máy nào còn ghi `0.9.18` hay bản cũ hơn thì **không** được nhắc bản mới. Xóa trống ô đó, hoặc chọn `0.9.19`. (Danh sách thả xuống tự có 0.9.19 trong
   vòng 6 giờ; muốn ngay thì gõ `0.9.19` vào cột A của trang **Phiên bản**.)
2. Cột **Kiểu thông báo**: để trống thì khách chỉ thấy một dòng nhắc mỗi ngày; chọn `Báo + nút Tải về` thì khách thấy thẻ có nút tải. `Không báo` thì máy đó không thấy gì.
3. Trang **Tổng quan**, ô B4 (bản mới nhất) tự đổi thành 0.9.19 trong vòng 6 giờ.
4. Gửi khách nội dung ở <https://github.com/Tieudao-dot/Agent-to-Autocad/blob/main/docs/cap-nhat-0.9.19-gui-khach.md>.

## Sau khi đăng

- Trang <https://github.com/Tieudao-dot/Agent-to-Autocad/actions> tự hiện một lượt chạy cho `v0.9.19`: bình thường. Lượt đó chỉ build và test; thấy Release đã có thì không đăng hay sửa gì. Lượt `main` ghi
  *Cancelled* là do thread phát hành chủ động dừng, cứ để yên.
- Nhắn "đã đăng 0.9.19" ở thread Gộp nhánh & phát hành (<https://claude.ai/code/session_01D56HmErdvF4wWAbxpf9F5t>) để được kiểm file và link.
- Đăng nhầm cách: sửa ở <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/edit/v0.9.19>. Đừng xóa rồi tạo lại Release hay tag.
- **Muốn dừng lại sau khi đã mở** (máy thử gặp lỗi): vào <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/edit/v0.9.19>, chọn **Set as a pre-release**, bấm **Update release**. Máy chưa cập nhật sẽ
  không được nhắc 0.9.19 nữa; máy đã cập nhật giữ nguyên 0.9.19.
