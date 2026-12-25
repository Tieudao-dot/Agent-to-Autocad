# Kế hoạch: kênh thử trước khi phát hành rộng

*Soạn 02/12/2026, thread Gộp nhánh & phát hành, theo yêu cầu của chủ dự án (qua luồng chính). **Chủ dự án duyệt bản
đầy đủ 02/12.** Phần CI đã code trên `claude/release` (`bundle/release-channel.mjs`, `.github/workflows/build.yml`,
test `agent/test/release-channel.test.ts`); phần máy chủ (3.2) chuyển thread Bảo mật.*

**Vấn đề.** Từ 0.9.6 tới 0.9.12, bản nào cũng phát hành thẳng cho mọi máy khi chưa thử trên AutoCAD thật. Hiện merge
`main` có số phiên bản mới là mọi máy khách được báo cập nhật ngay.

**Mục tiêu.** Bản mới ra dưới dạng **bản thử**: chỉ máy cậu chọn mới được báo. Cậu thử xong, bấm một lần là **mở cho
mọi máy**. Bộ cài mở rộng là đúng file đã thử, không build lại.

---

## 1. Tóm tắt

| Bước | Ai làm | Việc | Máy khách thường | Máy thử |
| --- | --- | --- | --- | --- |
| 1 | Thread phát hành | Merge `main` với số mới (vd. 0.9.13). CI đăng **bản thử** (GitHub gọi là *Pre-release*) | Không thấy gì | Chưa thấy gì |
| 2 | Cậu | Trong Sheet, cột **Cập nhật lên bản** của máy thử: chọn 0.9.13 | Không thấy gì | Thẻ "Có phiên bản 0.9.13 cho máy này" + nút **Tải về** |
| 3 | Cậu | Cài và thử theo checklist | Không thấy gì | Chạy bản thử |
| 4a | Cậu nói "mở rộng" → thread phát hành | Chạy CI ở chế độ **mở rộng** cho 0.9.13 (không build lại) | Được báo có bản 0.9.13 | — |
| 4b | Nếu thử lỗi | Sửa, ra bản thử số mới 0.9.14; 0.9.13 mãi là bản thử, không bao giờ mở rộng | Không thấy gì | Chọn 0.9.14 để thử lại |

---

## 2. Vì sao làm được với rất ít thay đổi (đã kiểm trong code `main` @ `1c0a93b`)

- **Máy khách thường chỉ biết bản "latest".** Plugin đọc `releases/latest/download/latest.json`
  (`UpdateService.ManifestUrl`, cấu hình lúc build). GitHub không tính bản *Pre-release* là "latest", nên file này vẫn
  là của bản chính thức gần nhất.
- **Máy thử nhận bản qua Sheet.** Cột **Cập nhật lên bản** + **Kiểu thông báo** có từ 0.9.9; plugin tự ghép link
  `releases/download/v<số>/ClaudeCAD-Setup.exe` (`NoticeLogic.DownloadUrl`). Link này chạy được với cả bản *Pre-release*.
- **Kết luận: plugin không phải sửa.** Máy thử cần đang chạy 0.9.10 trở lên để có thẻ Tải về; máy cũ hơn thì tải bằng
  link trực tiếp.

Chưa kiểm được bằng chạy thật (repo chưa từng có bản *Pre-release*): nguồn danh sách bản của máy chủ
(`releases.atom`) theo tài liệu GitHub là **có** liệt kê cả bản *Pre-release*. Kế hoạch coi là có; lần chạy thử đầu
tiên sẽ xác nhận.

---

## 3. Thay đổi cần làm

### 3.1. CI (`.github/workflows/build.yml`) — thread phát hành

- Merge `main` có số mới → đăng Release với `prerelease: true`, không đặt làm "latest". Mô tả có dòng đầu
  "BẢN THỬ, chưa mở cho mọi máy".
- Thêm chế độ **mở rộng** cho `workflow_dispatch`: nhập số phiên bản → kiểm Release đó tồn tại, đang là bản thử, và số
  lớn hơn bản "latest" hiện tại → bỏ cờ *Pre-release*, đặt làm "latest", bỏ dòng "BẢN THỬ". Không build, chạy khoảng
  1 phút.
- Chế độ `release: true` hiện có giữ nguyên (đường dự phòng), trừ khi số đó đã có Release (xem ngay dưới).
- **Bổ sung 24/12/2026: số đã có Release thì CI không bao giờ đăng lại.** Tạo Release bằng tay trên GitHub cũng đẩy tag
  `v<số>`, và tag này tự sinh một run CI. Trước đây run đó đăng thẳng cho mọi máy, đè lên bản thử vừa tạo. Nay mọi run
  có thể đăng đều phải qua một bước hỏi GitHub trước (`release-channel.mjs publish-mode`):

  | Run sinh ra từ | Số chưa có Release | Số đã có Release (bản thử hay chính thức) |
  | --- | --- | --- |
  | Push `main` | Đăng bản thử | Không đăng, run xanh |
  | Push tag `v*` | Đăng chính thức | Không đăng, run xanh, log ghi lý do |
  | Chạy tay `release: true` | Đăng chính thức | Từ chối, run đỏ |

  GitHub không trả lời rõ thì run đỏ, không đăng. Chỉ còn `promote` mở được một bản thử cho mọi máy.
- Test: tách phần quyết định "đăng kiểu gì / có được mở rộng không" ra script nhỏ có test, như đã làm với
  `release-highlights.mjs`.

### 3.2. Máy chủ (`Code.gs.template`) — chuyển thread Bảo mật

- **Lỗi sẽ gặp nếu không sửa:** `refreshVersions` lấy bản cao nhất trong danh sách làm "Bản mới nhất" (Tổng quan B4).
  Khi có bản thử 0.9.13: Tổng quan và email thứ Hai coi 0.9.13 là mới nhất, và máy dưới **Phiên bản tối thiểu** bị
  nhắc lên thẳng bản thử.
- **Sửa:** "Bản mới nhất" lấy từ `latest.json` của bản "latest" (đúng nguồn mà plugin đọc). Trang **Phiên bản** vẫn
  liệt kê đủ để cậu chọn được bản thử, và ghi chú "bản thử" cho bản cao hơn bản mới nhất.
- Cậu dán `Code.gs` mới một lần (thread Bảo mật gửi hướng dẫn có link từng bước).

### 3.3. Plugin

Không đổi.

### 3.4. Tài liệu

`bo-cai/README.md` (mục cập nhật), `CLAUDE.md` (mục Git và phát hành: merge `main` = bản thử; mở rộng cần cậu đồng ý),
sổ lưu trữ bộ cài ghi thêm trạng thái "bản thử / đã mở rộng".

---

## 4. Quy ước số phiên bản

- Vẫn giữ: **không đăng lại bộ cài dưới số đã phát hành**. Bản thử cũng tính là đã dùng số đó.
- Bản thử dùng số `X.Y.Z` bình thường (plugin và Sheet chỉ nhận dạng này). Bản thử lỗi thì bỏ số đó, bản sửa lấy số kế
  tiếp. Lịch sử phiên bản sẽ có số bị nhảy; `bo-cai/README.md` ghi rõ số nào chỉ là bản thử.

---

## 5. Tương thích và rủi ro

- **Máy cài bản cũ:** không đổi gì. Máy dưới 0.9.10 không có thẻ Tải về theo máy, nên không làm máy thử qua Sheet được
  (vẫn cài tay bằng link).
- **Máy thử dùng `CLAUDECHATUPDATE`:** lệnh này chỉ biết bản "latest", sẽ báo "là bản mới nhất". Máy thử phải dùng nút
  **Tải về** trên thẻ.
- **Quay lại bản cũ khi bản thử lỗi:** cài đè bộ cài bản cũ lên. Tớ chưa kiểm bộ cài có cho cài lùi không; sẽ ghi vào
  mục thử thật.
- **Giữa lúc sửa CI và lúc dán `Code.gs`:** nếu ra bản thử khi máy chủ chưa cập nhật thì gặp lỗi ở 3.2. Thứ tự làm:
  máy chủ trước, rồi mới ra bản thử đầu tiên.
- **Ai biết link vẫn tải được bản thử.** Trang Releases công khai, bản thử hiện ở đó với nhãn *Pre-release*. Kênh thử
  chỉ ngăn việc **tự báo cập nhật**, không giấu file.
- **Nhánh khác tách từ `main`:** `main` sẽ chứa code đang thử. Chấp nhận được vì `main` vốn là nhánh gộp.
- **Bước mở rộng chưa chạy thật lần nào** cho tới bản thử đầu tiên; lần đầu tớ sẽ kiểm Release, `latest.json` và tag
  ngay sau khi chạy.

---

## 6. Ước tính

| Phần | Thời gian | Lượt CI |
| --- | --- | --- |
| CI + script + test + tài liệu (thread phát hành) | khoảng 1,5 giờ | 2 lượt `release: "false"` (~10 phút mỗi lượt) |
| Máy chủ + test (thread Bảo mật) | khoảng 1 giờ | 1 lượt |
| Cậu dán `Code.gs` | khoảng 5 phút | — |

**Chi phí token:** tớ không thấy số chính xác. Ước ngang một đợt phát hành thường của thread này; phần tốn nhất là sửa
`build.yml` + chờ CI, và phần `Code.gs` của thread Bảo mật (file lớn).

---

## 7. Phương án nhẹ hơn

**Chỉ đổi quy trình, không code.** Bản thử là bộ cài lấy từ lượt CI của nhánh (như các "bộ cài thử" trước 0.9.9); cậu
tải file từ trang lượt CI và cài tay lên máy thử; thử xong mới merge `main`.

- Được: không sửa CI, không sửa máy chủ, làm được ngay.
- Mất: máy thử không có thẻ báo trong khung chat; tải file từ trang CI phải đăng nhập GitHub và file hết hạn sau 90
  ngày; bản phát hành là bản build lại từ `main`, không phải đúng file đã thử.

**Phương án giữa.** Làm phần CI (3.1), chưa làm máy chủ (3.2). Chỉ an toàn khi ô **Phiên bản tối thiểu** để trống;
Tổng quan và email thứ Hai sẽ ghi sai "bản mới nhất" trong lúc có bản thử.

---

## 8. Cách chạy (sau khi gộp `main`)

**Ra bản thử:** merge `main` có số mới như trước. CI đăng Release `vX.Y.Z` có nhãn *Pre-release*, tên "ClaudeCAD vX.Y.Z
(bản thử)", mô tả mở đầu bằng dòng **BẢN THỬ**.

**Cậu chọn máy thử** (sau khi máy chủ đã dán `Code.gs` có phần 3.2):

1. Mở bảng thiết bị: <https://drive.google.com/drive/search?q=ClaudeCAD> → mở bảng tính **ClaudeCAD – Thiết bị** → trang
   **Thiết bị**.
2. Ở dòng của máy thử, cột **Cập nhật lên bản**: chọn `X.Y.Z`. Cột **Kiểu thông báo**: để trống hoặc `Báo + nút Tải về`.
3. Trên máy thử: mở AutoCAD (hoặc ⚙ → **Kiểm tra lại**). Đúng: khung chat có thẻ "Có phiên bản X.Y.Z cho máy này" với nút
   **Tải về**. Tự kiểm bản thử có trên GitHub: <https://github.com/Tieudao-dot/Agent-to-Autocad/releases> (có nhãn
   *Pre-release*).
4. Máy khác không thấy gì. Tự kiểm: <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json>
   vẫn ghi bản chính thức cũ.

**Mở cho mọi máy:** cậu đồng ý thì thread phát hành chạy CI với `promote: "X.Y.Z"` (hoặc cậu tự chạy: mở
<https://github.com/Tieudao-dot/Agent-to-Autocad/actions/workflows/build.yml> → **Run workflow** → ô *Open the test
release…* gõ `X.Y.Z` → **Run workflow**). Lượt chạy chỉ khoảng 1 phút, không build. Nó từ chối nếu bản đó không phải bản
thử, thiếu bộ cài, hoặc không mới hơn bản chính thức hiện tại. Đúng: link
<https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json> ghi `X.Y.Z`; lượt CI tự kiểm điều
này ở bước **Verify**.

### 8.1. Đăng bản thử bằng tay (khi CI kho chính không chạy được)

Dùng khi bộ cài được dựng ở kho CI riêng, như v0.9.18. Thread phát hành đưa trước: số `X.Y.Z`, commit, 4 file, SHA-256
và phần mô tả có dòng **BẢN THỬ**.

1. Thread phát hành kiểm commit sẽ gắn tag **đã có bước hỏi GitHub trước** ở mục 3.1 (tìm `publish-mode` trong
   `.github/workflows/build.yml` của commit đó). Run của tag chạy theo `build.yml` của chính commit được gắn tag; commit
   chưa có bước này thì run của tag có thể mở bản thử cho mọi máy.
2. Mở <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/new>. **Choose a tag**: gõ `vX.Y.Z` → **Create new tag**.
   **Target**: chọn nhánh hoặc commit được giao. Điền tên "ClaudeCAD vX.Y.Z (bản thử)", dán mô tả, kéo thả đủ 4 file:
   `ClaudeCAD-Setup.exe`, `ClaudeCAD-X.Y.Z.zip`, `latest.json`, `install.ps1`.
   Tên phải đúng từng chữ: máy có sẵn file cùng tên thì trình duyệt lưu thành `latest (1).json`, GitHub đổi thành `latest.1.json` và link cập nhật báo 404 (gặp ở v0.9.19).
3. Tích **Set as a pre-release** (không chọn *Set as the latest release*), chờ 4 file tải lên xong rồi bấm
   **Publish release**. Đúng: <https://github.com/Tieudao-dot/Agent-to-Autocad/releases> hiện bản mới với nhãn
   *Pre-release*, còn <https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest> vẫn là bản chính thức cũ.
4. Tag vừa tạo tự sinh một run ở <https://github.com/Tieudao-dot/Agent-to-Autocad/actions>: bình thường, run chỉ build và
   test. Không cần chạy lại nếu nó đỏ.

**Riêng v0.9.18:** tag nằm trên `3a56282`, commit chưa có bước hỏi trước. **Đừng xóa rồi tạo lại tag / Release này**, vì
sẽ sinh run mới theo CI cũ. Run cũ của tag (`51491563253`) đã xóa ngày 24/12.

### 8.2. Plugin so số phiên bản thế nào

Plugin chỉ so ba số đầu (`UpdateLogic.IsNewer`): máy đang chạy 0.9.18 **không** thấy 0.9.18.1 là bản mới, và 0.9.19-beta được coi như
0.9.19. Vì vậy bản sửa luôn lấy số kế tiếp (0.9.19), không thêm số thứ tư.

## 9. Bản thử đầu tiên (chủ dự án chọn 02/12)

Phần giảm token P1: nhánh `claude/tu-kiem-tra` @ `6bd47ec` (CI xanh run 46845303672; lõi 345, trợ lý 238; kế hoạch
[`ke-hoach-giam-token-tool.md`](ke-hoach-giam-token-tool.md); thử thật theo phần L của
[`checklist-thu-that.md`](checklist-thu-that.md), L1–L5). Chưa gộp. Thứ tự:

1. Thread Bảo mật xong phần máy chủ (3.2); cậu dán `Code.gs` mới.
2. Gộp kênh thử vào `main` (không đổi số phiên bản, không đăng gì).
3. Khi cậu đồng ý: gộp `6bd47ec`, nâng số 0.9.13, merge `main` → CI đăng bản thử 0.9.13.
4. Cậu chọn 0.9.13 cho máy thử, thử L1–L5; đạt và cậu đồng ý thì chạy `promote: "0.9.13"`.

## 10. Cậu dán `Code.gs` một lần (trước bản thử đầu tiên)

Bản `Code.gs` này gồm cả phần máy chủ của kênh thử (mục 3.2) và bản sửa lỗi "đổi Disabled vẫn dùng được". Nếu thread
Bảo mật đã hướng dẫn và cậu đã dán bản này rồi thì bỏ qua mục này. Khoảng 3 phút, không cần quyền mới.

1. Mở <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/claude/release/activation/apps-script/Code.gs.template>
   → `Ctrl+A` → `Ctrl+C`. (Đúng bản: dòng đầu là chú thích của ClaudeCAD; tớ đã so file này trùng với bản trên nhánh
   `claude/device-management`.)
2. Mở <https://script.google.com/home> → **ClaudeCAD kích hoạt** → file **`Mã.gs`** (tức `Code.gs`) → bấm vào vùng code
   → `Ctrl+A` → `Ctrl+V` → 💾 **Lưu**. Không đụng `BiMat.gs`.
3. Ô chọn hàm cạnh ▶ **Chạy** → **`kiemTra`** → ▶ **Chạy** → chờ **"Đã hoàn tất thực thi"**. Đúng: email "Máy chủ kích hoạt
   hoạt động" về hộp thư (<https://mail.google.com/mail/u/0/#search/ClaudeCAD>); trang **Tổng quan** của bảng thiết bị
   (<https://drive.google.com/drive/search?q=ClaudeCAD>) ô **Bản mới nhất** ghi `0.9.12`.
4. **Triển khai ▾** → **Quản lý triển khai** → ✏️ → **Phiên bản mới** → **Triển khai**. Không bấm "Tùy chọn triển khai
   mới" (URL sẽ đổi). Tự kiểm: mở `URL?action=ping` (URL trong `activation/activation.json`), phải thấy `"ready":true`.

Xong thì báo tớ (hoặc thread Bảo mật). Tớ chỉ đăng bản thử đầu tiên sau khi máy chủ thật đã lên bản này.
