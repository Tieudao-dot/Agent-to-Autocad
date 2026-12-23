# Lưu bản thử v0.9.18 vào Releases của kho chính (làm tay, khoảng 10 phút)

Luồng chính viết 23/12/2026. Phiên làm việc của Claude không được phép tạo Release (GitHub trả 403), nên bước này cậu
làm trên trình duyệt. Sau khi cậu xong, luồng chính kiểm lại rồi thread Gộp nhánh & phát hành mới kéo `main`.

## Bước 1. Tải bốn file về máy

Mở <https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.18> (đăng nhập tài khoản có quyền vào kho này),
kéo xuống mục **Assets**, bấm lần lượt bốn file:

| File | Kích thước (byte) | SHA-256 |
| --- | --- | --- |
| `ClaudeCAD-Setup.exe` | 143386994 | `FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292` |
| `ClaudeCAD-0.9.18.zip` | 207888678 | `5DC458A0C9270D32B2E0C4E6F96F26F204BB6E9DD5BC481E6BA78DF09055F791` |
| `latest.json` | 227 | `FA91D669EA6EB39C67BA5843A3FA1EF49507F9316DA33CFEE29FEDD5EECBD6ED` |
| `install.ps1` | 8571 | `00D4DE92CD6E72BD16B0B07D3A39C12D797395469886928D449E804B9B8F5787` |

Không tải `release-notes.md` (không thuộc bộ file của Release). Không đổi tên file. Đúng khi thư mục tải về có đủ bốn
file với kích thước như bảng.

## Bước 2. Mở trang tạo Release đã điền sẵn

Đăng nhập tài khoản `Tieudao-dot`, bấm: [trang tạo Release v0.9.18 đã điền sẵn](https://github.com/Tieudao-dot/Agent-to-Autocad/releases/new?tag=v0.9.18&target=claude%2Frelease&title=ClaudeCAD%20v0.9.18%20%28b%E1%BA%A3n%20th%E1%BB%AD%29&prerelease=1&body=%2A%2AB%E1%BA%A2N%20TH%E1%BB%AC%2A%2A%20%E2%80%94%20ch%C6%B0a%20m%E1%BB%9F%20cho%20m%E1%BB%8Di%20m%C3%A1y.%20Ch%E1%BB%89%20m%C3%A1y%20%C4%91%C6%B0%E1%BB%A3c%20ch%E1%BB%A7%20plugin%20ch%E1%BB%8Dn%20m%E1%BB%9Bi%20nh%E1%BA%ADn%20th%C3%B4ng%20b%C3%A1o%20c%E1%BA%ADp%20nh%E1%BA%ADt%20l%C3%AAn%20b%E1%BA%A3n%20n%C3%A0y.%0A%0AClaudeCAD%200.9.18%0A%0AT%E1%BA%A3i%20tr%E1%BB%B1c%20ti%E1%BA%BFp%20%28b%E1%BA%A5m%20l%C3%A0%20t%E1%BA%A3i%29%3A%20https%3A%2F%2Fgithub.com%2FTieudao-dot%2FAgent-to-Autocad%2Freleases%2Fdownload%2Fv0.9.18%2FClaudeCAD-Setup.exe%0A%0AH%C6%B0%E1%BB%9Bng%20d%E1%BA%ABn%20c%C3%A0i%3A%20https%3A%2F%2Fgithub.com%2FTieudao-dot%2FAgent-to-Autocad%2Fblob%2Fmain%2Fbo-cai%2FREADME.md%0A%0AKi%E1%BB%83m%20tra%20file%20t%E1%BA%A3i%20v%E1%BB%81%20%28PowerShell%3A%20Get-FileHash%20.%5CClaudeCAD-Setup.exe%29%3A%0A-%20ClaudeCAD-Setup.exe%3A%20143386994%20bytes%0A-%20SHA-256%3A%20FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292%0A%0A%23%23%23%20%C4%90i%E1%BB%83m%20m%E1%BB%9Bi%0A-%20%2A%2A%22D%E1%BB%B1%20%C3%A1n%22%20%28th%C6%B0%20m%E1%BB%A5c%20l%C3%A0m%20vi%E1%BB%87c%2C%20t%C3%ACm%20ki%E1%BA%BFm%2C%20b%E1%BB%99%20quy%20t%E1%BA%AFc%2C%20b%E1%BA%A3n%20v%E1%BA%BD%20g%E1%BB%91c%29%3A%2A%2A%20m%E1%BA%B7c%20%C4%91%E1%BB%8Bnh%20t%E1%BA%AFt%3B%20ch%E1%BB%A7%20plugin%20b%E1%BA%ADt%20t%E1%BB%ABng%20m%C3%A1y%20trong%20Google%20Sheet.%0A-%20%2A%2ANhi%E1%BB%81u%20%C4%91o%E1%BA%A1n%20chat%20%28tab%29%2A%2A%20tr%C3%AAn%20m%E1%BB%99t%20b%E1%BA%A3n%20v%E1%BA%BD%3B%20popup%20c%C3%A2u%20h%E1%BB%8Fi%20t%E1%BB%B1%20m%E1%BB%9F%20r%E1%BB%99ng%20theo%20n%E1%BB%99i%20dung.%0A-%20%2A%2AB%E1%BB%99%20c%C3%A0i%20ho%C3%A0n%20to%C3%A0n%20b%E1%BA%B1ng%20ti%E1%BA%BFng%20Vi%E1%BB%87t%3B%2A%2A%20c%C3%A0i%20%C4%91%C3%A8%20khi%20AutoCAD%20v%E1%BB%ABa%20%C4%91%C3%B3ng%20kh%C3%B4ng%20c%C3%B2n%20b%E1%BB%8B%20ch%E1%BA%B7n%20nh%E1%BA%A7m.%0A%0AB%E1%BA%A3n%20th%E1%BB%AD%2C%20ch%C6%B0a%20th%E1%BB%AD%20tr%C3%AAn%20AutoCAD%20th%E1%BA%ADt%3B%20g%E1%BA%B7p%20l%E1%BB%97i%20xin%20b%C3%A1o%20l%E1%BA%A1i.%0A)

Kiểm các ô trên trang (nếu ô nào trống thì điền theo cột "Giá trị đúng"):

| Ô | Giá trị đúng |
| --- | --- |
| **Choose a tag** | `v0.9.18`, dòng dưới ghi "Create new tag: v0.9.18 on publish" |
| **Target** | `claude/release` |
| **Release title** | `ClaudeCAD v0.9.18 (bản thử)` |
| **Describe this release** | bắt đầu bằng dòng **BẢN THỬ** (nội dung ở cuối file này) |
| **Set as a pre-release** | CÓ tick |
| **Set as the latest release** | KHÔNG tick |

Nếu link không điền sẵn: mở <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/new> rồi điền tay theo bảng trên.

## Bước 3. Đính bốn file

Kéo thả bốn file ở bước 1 vào ô **Attach binaries by dropping them here or selecting them**. Chờ cả bốn file hiện tên
kèm kích thước, không còn thanh tiến trình (hai file lớn mất vài phút).

## Bước 4. Đăng

Bấm nút xanh **Publish release**. KHÔNG bấm "Save draft".

Đúng khi trang <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/tag/v0.9.18> hiện nhãn vàng **Pre-release**
và mục Assets có bốn file trên (cộng hai dòng "Source code" do GitHub tự thêm). Trang
<https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest> vẫn phải mở ra **v0.9.16**.

## Bước 5. Báo luồng chính

Nhắn "đã đăng 0.9.18" ở thread Luồng chính. Luồng chính so mã SHA-256 từng file trên Release với bảng ở bước 1, kiểm
tag nằm đúng commit `3a56282`, rồi nhắn thread phát hành kéo `main`.

## Nội dung mô tả (để dán nếu ô mô tả trống)

```
**BẢN THỬ** — chưa mở cho mọi máy. Chỉ máy được chủ plugin chọn mới nhận thông báo cập nhật lên bản này.

ClaudeCAD 0.9.18

Tải trực tiếp (bấm là tải): https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.18/ClaudeCAD-Setup.exe

Hướng dẫn cài: https://github.com/Tieudao-dot/Agent-to-Autocad/blob/main/bo-cai/README.md

Kiểm tra file tải về (PowerShell: Get-FileHash .\ClaudeCAD-Setup.exe):
- ClaudeCAD-Setup.exe: 143386994 bytes
- SHA-256: FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292

### Điểm mới
- **"Dự án" (thư mục làm việc, tìm kiếm, bộ quy tắc, bản vẽ gốc):** mặc định tắt; chủ plugin bật từng máy trong Google Sheet.
- **Nhiều đoạn chat (tab)** trên một bản vẽ; popup câu hỏi tự mở rộng theo nội dung.
- **Bộ cài hoàn toàn bằng tiếng Việt;** cài đè khi AutoCAD vừa đóng không còn bị chặn nhầm.

Bản thử, chưa thử trên AutoCAD thật; gặp lỗi xin báo lại.
```
