# Sổ lưu trữ bộ cài ClaudeCAD

Ghi mọi bộ cài đã build: nguồn, link, hạn tải, trạng thái và cách cài đúng cho từng bản. **Mới nhất ở trên cùng.**

## Kho chính đã công khai trở lại (kiểm 25/12/2026)

- Thread lưu trữ kiểm ngày 25/12/2026: kho `Tieudao-dot/Agent-to-Autocad` ở chế độ **công khai**; link
  `releases/download/v0.9.19/ClaudeCAD-Setup.exe`, `releases/latest/download/ClaudeCAD-Setup.exe` và `latest.json` đều
  **tải được khi không đăng nhập**. Client lại tải được bằng link, máy khách lại đọc được `latest.json`.
- Giai đoạn kho riêng tư (khoảng 21–24/12/2026; chủ dự án xác nhận giữ riêng tư ngày 22/12): các link này trả 404 khi
  chưa đăng nhập, bộ cài phải giao bằng tệp. Các ghi chú "cần đăng nhập vì kho riêng tư" ở mục v0.9.16 / v0.9.18 bên
  dưới là của giai đoạn đó.
- Các **kho CI riêng tư** (`truongbk/agent-to-autocad-ci`, `deptraibietdesign-coder/claudecad-ci`) vẫn riêng tư: bộ cài
  thử ở đó vẫn cần đăng nhập, không đưa client.

## ⚠️ 23/12/2026 — đã xóa toàn bộ artifact CI của kho chính

- Theo yêu cầu chủ dự án, luồng chính đã xóa **toàn bộ artifact CI** trên kho chính `Tieudao-dot/Agent-to-Autocad`
  lúc khoảng 14:15 UTC ngày 23/12/2026: 366 artifact, khoảng 58 GB, tạo từ 05/11 đến 16/12. Lý do: kho vượt dung lượng
  lưu trữ Actions, CI kho chính bị chặn.
- Hệ quả: **mọi bộ cài thử dạng artifact / run của kho chính trong sổ không còn tải được** (các bản thử 0.9.4–0.9.8,
  bộ cài 11/11, 15/11…). Từng mục bên dưới đã ghi chú.
- **Trang Releases không đổi:** các bản chính thức từ v0.9.3 vẫn còn đủ tệp (cần đăng nhập vì kho riêng tư).
- Thread lưu trữ đã kiểm 23/12: kho chính còn 0 artifact, bản mới nhất vẫn là v0.9.16.

## Quy tắc ghi link tải (bắt buộc với mọi bản)

- **Chỉ ghi / gửi link tải trực tiếp:** bấm vào là trình duyệt tải ngay tệp `ClaudeCAD-Setup.exe`, không qua trang
  GitHub nào. Dạng: `https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v<phiên bản>/ClaudeCAD-Setup.exe`, hoặc link luôn trỏ bản mới nhất
  `https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe`.
- **Không** ghi / gửi link trang GitHub (trang phát hành, trang run CI, trang artifact, trang repo).
- Bộ cài thử trên CI không có link tải trực tiếp (phải đăng nhập GitHub): chỉ ghi **nguồn** (run, artifact id) để tra
  cứu nội bộ, không đưa cho client. Bản giao client phải là bản phát hành có link tải trực tiếp.
- Link không được chứa key, mã máy, token, email, số điện thoại hay địa chỉ máy chủ kích hoạt.
- **Hướng dẫn từng bước:** bước nào cũng có link `https://…` mở thẳng trang cần làm (trang không có link cố định thì
  đưa link gần nhất + ghi bấm vào đâu), ghi kết quả đúng trông thế nào và cách / link tự kiểm. Áp dụng cả khi gửi lại
  hướng dẫn cũ.
- **Không đăng lại bộ cài dưới số phiên bản đã phát hành** (bài học v0.9.9): bản sửa luôn mang số mới.
- **Số bản thử cũng không dùng lại** (bài học 0.9.18.1 ngày 24–25/12): thread nào dựng bản thử thì **xem bảng tóm tắt
  của sổ này trước khi lấy số**. Số bản thử đã dùng sau v0.9.18: 0.9.18.1, .2, .3, .4 → số trống kế tiếp: **0.9.18.5**. Số 0.9.19 đã dùng cho bản ứng viên rc-0.9.19 (25/12).
- Kèm kích thước + SHA-256 để người nhận kiểm tra tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` trong PowerShell.

## Ghi chú chung

- **Bộ cài thử (trên CI):** chỉ để thử nội bộ, cần đăng nhập GitHub và **tự hết hạn** (ngày hết hạn ghi ở từng
  mục). Bản nào đã lỡ giao client thì chủ dự án nên giữ một bản trên máy.
- **Bản phát hành chính thức:** không hết hạn; **từ khi repo riêng tư phải đăng nhập GitHub có quyền mới tải được**
  (xem cảnh báo đầu sổ). Link luôn trỏ bản mới nhất:
  https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe
- Liên hệ kích hoạt / cấp key: **liên hệ chủ plugin** (sổ này không ghi key, số điện thoại, email hay địa chỉ máy chủ
  kích hoạt).

**Trạng thái:** ✅ dùng được · 🧪 thử nội bộ (chưa phát hành) · 🔁 thay thế (đã có bản mới hơn thay) · ⏸ tạm hoãn · ⛔ không dùng.

## Bảng tóm tắt

| Bộ cài | Phiên bản | Trạng thái | Nguồn | Hạn tải |
| --- | --- | --- | --- | --- |
| **v0.9.19 — 25/12/2026** | 0.9.19 | ✅ **dùng được — bản chính thức mới nhất** (mở cho mọi máy 25/12/2026; không có vẽ shop) | `main` @ `3929565`, tag `v0.9.19` | không hết hạn |
| Bản ứng viên rc-0.9.19 — 25/12/2026 | 0.9.19 | 🔁 đã thành v0.9.19 trên kho chính (cùng tệp, cùng SHA-256) | `claude/ung-vien-0.9.19` @ `6d3eb47`; `rc/0.9.19` @ `cd7e1c3` (repo CI riêng), run 51769118730 | không tự hết hạn |
| Bộ cài thử 0.9.18.4 — 25/12/2026 (bản vá + FB-1…39) | 0.9.18.4 | 🔁 thay thế bởi v0.9.19 (gồm hết nội dung) (pre-release ở kho CI riêng tư `truongbk`, không phát hành; không có vẽ shop) | `claude/ban-thu-0.9.18.4`; `trial/0.9.18.4` @ `a000017` (repo CI riêng), run 51739583550 | không tự hết hạn |
| Bộ cài thử 0.9.18.1 — 25/12/2026 (bản vá + FB-1…39) | 0.9.18.1 ⚠️ trùng số với bản thử vẽ shop 24/12 | ⛔ **không dùng** — đã thay bằng 0.9.18.4 (cùng mã nguồn, đổi số) | `claude/ban-thu-0.9.18.1` @ `ab30160`; `trial/0.9.18.1` @ `98a6cdc` (repo CI riêng), run 51726577870 | không tự hết hạn |
| Bộ cài thử 0.9.18.3 — 24/12/2026 (vẽ shop) | 0.9.18.3 | 🧪 **bản thử riêng** (pre-release ở kho CI riêng tư, không phát hành) — bản thử nên dùng | `claude/optimistic-brown-4npdn8` @ `f2c2311`, run 51516955665 | không tự hết hạn |
| Bộ cài thử 0.9.18.2 — 24/12/2026 (vẽ shop) | 0.9.18.2 | 🔁 thay thế bởi bộ cài thử 0.9.18.3 | run 51515677316 | không tự hết hạn |
| Bộ cài thử 0.9.18.1 — 24/12/2026 (vẽ shop) | 0.9.18.1 | 🔁 thay thế bởi bộ cài thử 0.9.18.3 (chỉ đợt 1 + phần PDF) | run 51512049835 | không tự hết hạn |
| v0.9.18 — 24/12/2026 | 0.9.18 | 🔁 thay thế bởi v0.9.19 (vẫn tải được) | `main` @ `3a56282`, tag `v0.9.18`; dựng ở kho CI `rc/0.9.18` @ `e7effc7`, run 51341768077 | không hết hạn |
| Bản ứng viên rc-0.9.18 — 23/12/2026 | 0.9.18 | 🔁 đã thành bản thử v0.9.18 trên kho chính (cùng tệp, cùng SHA-256) | tag `rc-0.9.18` (repo CI riêng) | không tự hết hạn |
| Bản ứng viên rc-0.9.17 — 23/12/2026 | 0.9.17 | ⛔ **không giao đi** (địa chỉ cập nhật trỏ kho CI) | `rc/0.9.17` @ `b53474f` (repo CI riêng), run 51337230655 | — |
| Bộ cài thử 0.9.16.9 — 23/12/2026 | 0.9.16.9 | 🧪 **bản thử riêng** (trang Releases của repo CI riêng tư, không báo máy khách) | `claude/thu-muc-lam-viec` @ `08204ca`, `trial/0.9.16.9` @ `9bd3e7a` (repo CI riêng), run 51310850198 | không tự hết hạn |
| Bộ cài thử 0.9.16.8 — 23/12/2026 | 0.9.16.8 | 🔁 thay thế bởi bộ cài thử 0.9.16.9 (vẫn còn link) | `claude/thu-muc-lam-viec` @ `171fc0e`, tag `trial-0.9.16.8` (repo CI riêng), run 51283925414 | không tự hết hạn |
| Bộ cài thử 0.9.16.7 — 23/12/2026 | 0.9.16.7 | 🔁 thay thế bởi bộ cài thử 0.9.16.8 (artifact vẫn còn) | `trial/0.9.16.7` @ `6860ca3` (repo CI riêng), run 51239809320 | 23/03/2027 |
| Bộ cài thử 0.9.16.6 — 22/12/2026 | 0.9.16.6 | 🔁 thay thế bởi bộ cài thử 0.9.16.7; artifact đã xóa 23/12 | `trial/0.9.16.6` @ `c6e1a84` (repo CI riêng), run 51067398106 | đã xóa 23/12/2026 |
| Bộ cài thử 0.9.16.5 — 22/12/2026 | 0.9.16.5 | 🔁 thay thế bởi bộ cài thử 0.9.16.6; artifact đã xóa 23/12 | `trial/0.9.16.5` @ `c3f7bcb` (repo CI riêng), run 51013524934 | đã xóa 23/12/2026 |
| Bộ cài thử 0.9.16.4 — 22/12/2026 | 0.9.16.4 | 🔁 thay thế bởi bộ cài thử 0.9.16.5; artifact đã xóa 23/12 | `trial/0.9.16.4` @ `e3f7414` (repo CI riêng), run 50977002152 | đã xóa 23/12/2026 |
| Bộ cài thử 0.9.16.3 — 21/12/2026 | 0.9.16.3 | 🔁 thay thế bởi bộ cài thử 0.9.16.4; artifact đã xóa 23/12 | `trial/0.9.16.3` @ `924f07a` (repo CI riêng), run 50846225606 | đã xóa 23/12/2026 |
| Bộ cài thử 0.9.16.2 — 19/12/2026 | 0.9.16.2 | 🔁 thay thế bởi bộ cài thử 0.9.16.3; artifact đã xóa 23/12 | `trial/0.9.16.2` @ `f4dcf86` (repo CI riêng), run 50475408969 | đã xóa 23/12/2026 |
| v0.9.16 — 16/12/2026 | 0.9.16 | 🔁 thay thế bởi v0.9.18 (vẫn tải được) | `main` @ `bcad2ce`, tag `v0.9.16` | không hết hạn |
| v0.9.15 — 08/12/2026 | 0.9.15 | 🔁 thay thế bởi v0.9.16 (vẫn tải được) | `main` @ `d611963`, tag `v0.9.15` | không hết hạn |
| v0.9.14 — 08/12/2026 | 0.9.14 | 🔁 thay thế bởi v0.9.15 (vẫn tải được) | `main` @ `9a5e6b7`, tag `v0.9.14`, run 47994255114 + promote 47995515273 | không hết hạn |
| v0.9.13 — thử 02/12, chính thức 04/12/2026 | 0.9.13 | 🔁 thay thế bởi v0.9.14 (vẫn tải được) | `main` @ `56de15a`, tag `v0.9.13`, run 46859666654 (đăng thử) + 47277619480 (mở cho mọi máy) | không hết hạn |
| v0.9.12 — 01/12/2026 | 0.9.12 | 🔁 thay thế bởi v0.9.13 (vẫn tải được) | `main` @ `1c0a93b`, tag `v0.9.12`, run 46678382891 | không hết hạn |
| v0.9.11 — 01/12/2026 | 0.9.11 | 🔁 thay thế bởi v0.9.12 (vẫn tải được) | `main` @ `b27fff1`, tag `v0.9.11`, run 46608181598 | không hết hạn |
| v0.9.10 — 30/11/2026 | 0.9.10 | 🔁 thay thế bởi v0.9.11 (vẫn tải được) | `main` @ `220e1bc`, tag `v0.9.10`, run 46358099249 | không hết hạn |
| v0.9.9 (đăng lại) — 30/11/2026 | 0.9.9 | 🔁 thay thế bởi v0.9.10 (vẫn tải được) | `main` @ `1123803`, run 46340274817 | không hết hạn |
| v0.9.9 (bản đầu) — 29/11/2026 | 0.9.9 | ⛔ đã bị thay, **không còn tải được** (SHA-256 `842EE931…`) | `main` @ `3ffb990`, run 46294416824 | — |
| v0.9.8 — 25/11/2026 | 0.9.8 | 🔁 thay thế bởi v0.9.9 (vẫn tải được) | `main` @ `0f728f9`, tag `v0.9.8`, run 45556187621 | không hết hạn |
| Bản thử 0.9.8 (lần 2) — 25/11/2026 | 0.9.8 | 🔁 thay thế bởi v0.9.8 | `claude/release-0.9.5` @ `bca3934`, run 45540291856 | đã xóa 23/12/2026 |
| Bản thử 0.9.8 (lần 1) — 25/11/2026 | 0.9.8 | 🔁 thay thế (bởi bản thử lần 2, rồi v0.9.8) | `dfa8fab`, run 45534974010 | đã xóa 23/12/2026 |
| v0.9.7 — 22/11/2026 | 0.9.7 | 🔁 thay thế bởi v0.9.8 (vẫn tải được) | `main` @ `6e90240`, tag `v0.9.7`, run 45036552875 | không hết hạn |
| v0.9.6 — 22/11/2026 | 0.9.6 | 🔁 thay thế bởi v0.9.7 (vẫn tải được) | `main` @ `8e38ee5`, tag `v0.9.6`, run 45034681870 | không hết hạn |
| Bản thử 0.9.6 (lần 2) — 22/11/2026 | 0.9.6 | 🔁 thay thế bởi v0.9.6 (cùng code) | `claude/release-0.9.5` @ `5fe6adc`, run 45019784560 | đã xóa 23/12/2026 |
| Bản thử 0.9.6 (lần 1) — 22/11/2026 | 0.9.6 | 🔁 thay thế (bởi bản thử lần 2, rồi v0.9.6) | `23e8ed6`, run 45011984540 | đã xóa 23/12/2026 |
| Bản thử 22/11/2026 (`5838cf1`) | 0.9.5 trong bộ cài (nội dung mới hơn v0.9.5) | 🔁 thay thế bởi bản thử 0.9.6 | `claude/release-0.9.5` @ `5838cf1`, run 45007148184 | đã xóa 23/12/2026 |
| v0.9.5 — 18/11/2026 | 0.9.5 | 🔁 thay thế bởi v0.9.6 (vẫn tải được) | `main` @ `fc06894`, tag `v0.9.5`, run 44319064734 | không hết hạn |
| 11/11/2026 | 0.9.4 trong csproj, nội dung tích hợp 0.9.5 | 🔁 thay thế bởi v0.9.5 (cùng code), đã giao client | `claude/release-0.9.5` @ `7f1a278`, run 43000757496 | đã xóa 23/12/2026 |
| 15/11/2026 | như trên + BiMat | ⏸ tạm hoãn, không giao | `76f1cce`, run 43665981360 | đã xóa 23/12/2026 |
| Trước 11/11/2026 | thử 0.9.4 / 0.9.5 | ⛔ không dùng | run 42993287282 trở về trước | đã xóa 23/12/2026 |
| v0.9.3 — 09/11/2026 | 0.9.3 | 🔁 thay thế bởi v0.9.5 (vẫn tải được) | tag `v0.9.3` @ `47baddb` | không hết hạn |


## Cài bản đang dùng — v0.9.19 (25/12/2026), từng bước

> Kho chính đã công khai trở lại: link dưới đây tải được không cần đăng nhập (kiểm 25/12/2026). Bản 0.9.19 **chưa thử
> trên AutoCAD thật**; bộ cài bằng tiếng Việt nên tên nút ở bước 3–5 có thể khác chữ ghi dưới đây.
> ⚠️ **Báo trước cho khách:** lần mở đầu sau khi cài, 0.9.19 **xóa hẳn đoạn chat của bản vẽ chưa lưu đã quá 14 ngày**.

Link tự kiểm "bản mới nhất là bản nào": https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/latest.json — mở trên trình duyệt, dòng
`"version"` phải là `"0.9.19"`.

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Bấm link, trình duyệt tải ngay tệp `ClaudeCAD-Setup.exe`; lưu vào ổ máy (vd. thư mục Downloads), không chạy từ ổ mạng / USB | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.19/ClaudeCAD-Setup.exe | Tệp `ClaudeCAD-Setup.exe` ~137 MB trong Downloads | Mở PowerShell trong thư mục chứa tệp, gõ `Get-FileHash .\ClaudeCAD-Setup.exe` → phải ra `7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794` (ra mã khác là tệp hỏng hoặc bộ cài cũ: tải lại) |
| 2 | Đóng hẳn AutoCAD (mọi cửa sổ) | — (trên máy) | Không còn biểu tượng AutoCAD trên thanh tác vụ | Quên đóng thì bộ cài hiện hộp tiếng Việt "AutoCAD đang mở…": đóng AutoCAD rồi bấm **Retry** |
| 3 | Bấm đúp `ClaudeCAD-Setup.exe`. Nếu hiện "Windows protected your PC" → bấm **More info** → **Run anyway** | — (tệp vừa tải) | Cửa sổ bộ cài "ClaudeCAD" mở ra | Báo "The source file is corrupted" → tệp hỏng: làm lại bước 1 |
| 4 | **Trang Kích hoạt** (chỉ máy mới / nâng từ 0.9.3; máy đã kích hoạt thì bộ cài bỏ qua trang này). Hai cách: (a) để trống ô key → **Next** → **Yes**; (b) dán key chủ plugin gửi vào ô **Key kích hoạt** → **Next** | Chủ plugin xem yêu cầu trong Gmail: https://mail.google.com/mail/u/0/#search/%5BClaudeCAD%5D+Y%C3%AAu+c%E1%BA%A7u+k%C3%ADch+ho%E1%BA%A1t (mở thư "[ClaudeCAD] Yêu cầu kích hoạt: <tên máy>") | Trang hiện mã máy `CC-…`; bấm Next thì sang trang tiếp, không báo lỗi | Chủ plugin mở Sheet "Thiết bị": https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → bấm tệp **ClaudeCAD – Thiết bị** → trang **Thiết bị**: có dòng mới **Chờ duyệt** đúng tên máy |
| 5 | **Trang cuối:** giữ ô **Đăng nhập Claude ngay** → **Finish** → trình duyệt mở trang cấp quyền → bấm **đồng ý** bằng tài khoản Claude Pro / Max | Trang tự mở; nếu không mở: đăng nhập trước tại https://claude.ai/login rồi mở AutoCAD (plugin tự mở lại trang cấp quyền) | Cửa sổ đen hiện lên rồi tự đóng. Máy đã đăng nhập sẵn thì ô này không hiện | Xem gói tài khoản tại https://claude.ai/settings/billing — phải là Pro / Max / Team |
| 6 | Mở AutoCAD 2022–2027 | — (trên máy) | Không có cảnh báo "load this plugin?"; khung chat ClaudeCAD tự mở | Bấm ⚙ trong khung chat → dòng phiên bản ghi **0.9.19** |
| 7 | Chỉ khi thấy thẻ 🔒 **Kích hoạt** (đã chọn cách (a) ở bước 4): chủ plugin mở Sheet, ở dòng của máy đổi ô **Trạng thái** thành `Active`; người dùng bấm **Kiểm tra lại** trong khung chat | Sheet: https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → tệp **ClaudeCAD – Thiết bị** → trang **Thiết bị** | Khung chat báo "Chủ plugin đã duyệt máy này", thẻ **Bắt đầu** hiện ra | Gõ thử một câu trong khung chat → Claude trả lời, không bị chặn |
| 8 | Gõ lệnh `CLAUDECHATSELFTEST` ở dòng lệnh AutoCAD | — (trong AutoCAD) | Notepad mở báo cáo tự kiểm | Dòng cuối "Tất cả đều đạt."; có dòng ✗ thì chép nguyên dòng đó gửi người hỗ trợ |
| 9 | Mở khung chat khi cần: gõ `CC` (hoặc `CLAUDECHAT`, **Ctrl+Shift+Space**) | — (trong AutoCAD) | Khung chat mở, con trỏ ở ô nhập | — |

**Máy đang chạy bản cũ (kể cả 0.9.9 cài ngày 29/11):** khung chat báo có bản 0.9.19 (bấm **Tải về**), hoặc bấm **⟳ Kiểm tra cập nhật**;
hoặc làm lại bước 1–3 (cài đè, không kích hoạt lại). Tự kiểm: ⚙ ghi **0.9.19**.

**Cài ngầm cho IT:** tải tệp ở bước 1, chạy `ClaudeCAD-Setup.exe /VERYSILENT /KEY=<key của đúng máy>`; mỗi máy vẫn
phải đăng nhập Claude một lần (bước 5). Tự kiểm: bước 6 và 8.

**Gỡ cài đặt:** nhấn **Win+R**, gõ `ms-settings:appsfeatures` → Enter → tìm **ClaudeCAD for AutoCAD** → **⋯** →
**Uninstall**. Kết quả đúng: ClaudeCAD biến khỏi danh sách; mở AutoCAD không còn khung chat. Bản 0.9.9 trở lên tự báo về Sheet
khi gỡ: tự kiểm ở Sheet https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B.


**Tính năng "Dự án" (có từ 0.9.18):** mặc định TẮT. Chủ plugin bật cho từng máy ở trang **Thư mục làm việc** của Sheet
(https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → bấm tệp **ClaudeCAD – Thiết bị** → trang **Thư mục làm việc**; cần `Code.gs` mới).
Kết quả đúng: mở lại AutoCAD, khung chat có mục Dự án.
---

## v0.9.19 — 25/12/2026 (phát hành chính thức, mở cho mọi máy)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ✅ **Dùng được — bản chính thức mới nhất**, mở cho mọi máy từ 25/12/2026 11:22 UTC (chủ dự án tự đăng). Thread lưu trữ đã kiểm 25/12: bản mới nhất là v0.9.19, không Pre-release; `latest.json` ghi 0.9.19; tải được khi không đăng nhập. **Chưa thử trên AutoCAD thật** |
| Ngày phát hành | 25/12/2026 (11:22 UTC) |
| Ngày thử / giao | Cài đè 0.9.18 → 0.9.18.4 → 0.9.19 trên Windows của CI: đạt / — |
| Phiên bản | **0.9.19** (⚙ ghi 0.9.19) |
| Nguồn | `main` @ `3929565`, tag `v0.9.19`. Đúng 4 tệp của bản ứng viên `rc-0.9.19` (mã nguồn `claude/ung-vien-0.9.19` @ `6d3eb47`; dựng ở kho CI riêng, `rc/0.9.19` @ `cd7e1c3`, run 51769118730) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.19/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập). Link "bản mới nhất" `releases/latest/download/ClaudeCAD-Setup.exe` giờ tải bản này |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 936 493 byte · SHA-256 `7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794`. `ClaudeCAD-0.9.19.zip`: 208 144 380 byte · SHA-256 `EB802FF79C88BF0FAF816172C1B0708E6A263A56033770C967A374B8D113CE79` (cả hai khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.19.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.19/ClaudeCAD-0.9.19.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.19/install.ps1. Trang phát hành còn 3 tệp trùng do tải lên hai lần (`ClaudeCAD-Setup.1.exe`, `install.1.ps1`, `latest.1.json`, nội dung y hệt bản không có `.1`) — không dùng các tệp `.1` |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.18; bộ cài thử 0.9.18.4 (0.9.19 gồm hết nội dung của nó) |

**Gồm (so với v0.9.18):** bản vá lỗi AutoCAD treo khi dừng trợ lý; FB-1 đến FB-39 (trừ FB-19); nút **"⤢ Mở rộng"**; bỏ
thẻ tự hỏi về đoạn chat của bản vẽ chưa lưu.

⚠️ **Lưu ý cho khách:** lần mở đầu sau khi cài, bản này **xóa hẳn đoạn chat của bản vẽ chưa lưu đã quá 14 ngày**.
⚠️ **Không có tính năng vẽ shop** (máy đang cài bản thử vẽ shop 0.9.18.3 mà cài bản này thì mất phần vẽ shop).

**Cài đặt:** xem mục "Cài bản đang dùng — v0.9.19, từng bước" ở đầu sổ. Nâng từ 0.9.18: đóng AutoCAD, cài đè, không phải
kích hoạt lại.

---

## Bản ứng viên rc-0.9.19 — 25/12/2026 (đã thành v0.9.19)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Đã thành bản chính thức v0.9.19 trên kho chính** (25/12, cùng tệp, cùng SHA-256) — dùng mục v0.9.19 ở trên. Pre-release ở kho CI riêng tư `truongbk/agent-to-autocad-ci` |
| Ngày build | 25/12/2026 (10:28 UTC) |
| Ngày thử / giao | Cài đè 0.9.18 → 0.9.18.4 → 0.9.19 trên Windows của CI: đạt. **Chưa thử trên AutoCAD thật** / — |
| Phiên bản | **0.9.19** |
| Nguồn | `claude/ung-vien-0.9.19` @ `6d3eb47` của kho chính; nhánh dựng `rc/0.9.19` @ `cd7e1c3` ở kho CI riêng. CI run **51769118730** |
| Link tải | Trang tải: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.19` → mục **Assets** → bấm `ClaudeCAD-Setup.exe`. **Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền** (chỉ dùng cho chủ dự án, không đưa client). Khi phát hành chính thức sẽ đổi sang link kho chính |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 936 493 byte · SHA-256 `7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794`. `ClaudeCAD-0.9.19.zip`: 208 144 380 byte · SHA-256 `EB802FF79C88BF0FAF816172C1B0708E6A263A56033770C967A374B8D113CE79`. Kèm `latest.json`, `install.ps1` (số thread phát hành gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Không tự hết hạn (tệp trên Releases của kho CI) |
| Thay bản nào | Chưa thay bản phát hành nào. Kế tiếp bộ cài thử 0.9.18.4 |

**Gồm:** mọi thứ của bộ cài thử 0.9.18.4 (bản vá treo AutoCAD, FB-1…FB-39 trừ FB-19) + nút **"⤢ Mở rộng"** + bỏ thẻ tự hỏi
về đoạn chat của bản vẽ chưa lưu (các đoạn đó tự xóa sau 14 ngày).

⚠️ **Không có tính năng vẽ shop.** Máy đang cài bản thử vẽ shop 0.9.18.3 mà cài bản này thì mất phần vẽ shop.

**Cài đặt (từng bước):**

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Đăng nhập tài khoản GitHub có quyền vào kho CI riêng | https://github.com/login | Góc phải trang hiện ảnh đại diện | — |
| 2 | Mở trang tải, mục **Assets**, bấm **ClaudeCAD-Setup.exe** | `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.19` | Tải tệp 143 936 493 byte (trang 404 = chưa đăng nhập đúng tài khoản) | `Get-FileHash .\ClaudeCAD-Setup.exe` → `7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794` |
| 3 | Đóng hết AutoCAD, chạy tệp (Windows cảnh báo thì bấm **More info → Run anyway**), cài đè | — (trên máy) | Cài xong, không phải kích hoạt lại | Win+R → `ms-settings:appsfeatures` → dòng "ClaudeCAD cho AutoCAD" ghi **0.9.19** |
| 4 | Mở AutoCAD, gõ `CLAUDECHATSELFTEST` | — (trong AutoCAD) | Notepad mở báo cáo | Dòng cuối "Tất cả đều đạt." |

---

## Bộ cài thử 0.9.18.4 — 25/12/2026 (bản vá treo AutoCAD + FB-1…FB-39, bản thử nên dùng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế bởi v0.9.19** (bản chính thức 25/12, gồm hết nội dung bản này). Bản thử, không phải bản phát hành. Pre-release ở kho CI riêng tư `truongbk/agent-to-autocad-ci`, không báo máy khách. Bản cho người dùng vẫn là **v0.9.18** |
| Ngày build | 25/12/2026 (06:38 UTC) |
| Ngày thử / giao | Cài đè 0.9.18 → 0.9.18.4 trên Windows của CI: đạt. **Chưa thử trên AutoCAD thật** / — (không giao client) |
| Phiên bản | **0.9.18.4** (dựng lại bản 0.9.18.1 ngày 25/12 dưới số mới vì trùng số; chủ dự án chọn) |
| Nguồn | `claude/ban-thu-0.9.18.4` của kho chính — giống hệt bản 0.9.18.1 ngày 25/12, chỉ đổi số; nhánh dựng `trial/0.9.18.4` @ `a000017` ở kho CI riêng. CI run **51739583550** |
| Link tải | Trang tải: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.4` → mục **Assets** → bấm `ClaudeCAD-Setup.exe`. **Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền** (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 939 184 byte · SHA-256 `BAFBC5AD42DAAFCAC4538E733E16579DA0CCABDC18A752E6BE59DB9E33009B52` (số thread phát hành gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Không tự hết hạn (tệp trên Releases của kho CI) |
| Thay bản nào | Bộ cài thử 0.9.18.1 ngày 25/12. Không thay bản phát hành nào; các bản thử vẽ shop 0.9.18.1–0.9.18.3 ngày 24/12 không đổi |

**Gồm (so với v0.9.18):** bản vá lỗi AutoCAD treo khi dừng trợ lý; FB-1 đến FB-39 (trừ FB-19). "Dự án" theo công tắc trong
Sheet như 0.9.18.

⚠️ **Không có tính năng vẽ shop.** Máy đang cài bản thử vẽ shop 0.9.18.3 mà cài bản này thì **mất phần vẽ shop**.

**Cài đặt (từng bước):**

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Đăng nhập tài khoản GitHub có quyền vào kho CI riêng | https://github.com/login | Góc phải trang hiện ảnh đại diện | — |
| 2 | Mở trang tải, mục **Assets**, bấm **ClaudeCAD-Setup.exe** | `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.4` | Tải tệp 143 939 184 byte (trang 404 = chưa đăng nhập đúng tài khoản) | `Get-FileHash .\ClaudeCAD-Setup.exe` → `BAFBC5AD42DAAFCAC4538E733E16579DA0CCABDC18A752E6BE59DB9E33009B52` |
| 3 | Đóng hết AutoCAD, chạy tệp (Windows cảnh báo thì bấm **More info → Run anyway**), cài đè lên 0.9.18 | — (trên máy) | Cài xong, không phải kích hoạt lại | Win+R → `ms-settings:appsfeatures` → dòng "ClaudeCAD cho AutoCAD" ghi **0.9.18.4** |
| 4 | Mở AutoCAD, gõ `CLAUDECHATSELFTEST` | — (trong AutoCAD) | Notepad mở báo cáo | Dòng cuối "Tất cả đều đạt." |

---

## Bộ cài thử 0.9.18.1 — 25/12/2026 (⛔ không dùng — đã thay bằng 0.9.18.4)

> ⚠️ **Trùng số phiên bản:** đã có một bộ cài thử **khác** cũng mang số 0.9.18.1 — bản thử vẽ shop ngày 24/12 ở kho CI
> `deptraibietdesign-coder/claudecad-ci` (mục ngay dưới). Hai tệp khác nhau, **phân biệt bằng SHA-256**: bản 25/12 này là
> `0053E0D1…BEBA654E`, bản vẽ shop 24/12 là `7829A0C1…AAC25BBD`. **Đã xử lý 25/12:** chủ dự án chọn dựng lại dưới số 0.9.18.4 (mục trên); dùng 0.9.18.4.

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ⛔ **Không dùng — đã thay bằng 0.9.18.4** (trùng số với bản thử vẽ shop 24/12; cùng mã nguồn). Tệp vẫn còn ở Releases của kho CI, tên đã sửa thành "đã thay bằng 0.9.18.4, không dùng" |
| Ngày build | 25/12/2026 (04:52 UTC) |
| Ngày thử / giao | Đã thử cài đè 0.9.18 → 0.9.18.1 trên Windows của CI: đạt. **Chưa thử trên AutoCAD thật** / — (không giao client) |
| Phiên bản | **0.9.18.1** |
| Nguồn | `claude/ban-thu-0.9.18.1` @ `ab30160` của kho chính (= `claude/deploy-product` @ `d1d983c` + số phiên bản); nhánh dựng `trial/0.9.18.1` @ `98a6cdc` ở kho CI riêng. CI run **51726577870** |
| Link tải | Trang tải: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.1` → mục **Assets** → bấm `ClaudeCAD-Setup.exe`. **Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền** (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 933 353 byte · SHA-256 `0053E0D1166A314BEF3DAC2CBCDF8B551B63EFC3221D78BC113D4F0ABEBA654E` (số thread phát hành gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Không tự hết hạn (tệp trên Releases của kho CI) |
| Thay bản nào | Không thay bản phát hành nào |

**Gồm (so với v0.9.18):** bản vá lỗi AutoCAD treo khi dừng trợ lý; FB-1 đến FB-39 (trừ FB-19). "Dự án" vẫn theo công tắc
trong Sheet như 0.9.18.

**Cài đặt (từng bước):**

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Đăng nhập tài khoản GitHub có quyền vào kho CI riêng | https://github.com/login | Góc phải trang hiện ảnh đại diện | — |
| 2 | Mở trang tải, mục **Assets**, bấm **ClaudeCAD-Setup.exe** | `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.1` | Tải tệp 143 933 353 byte (trang 404 = chưa đăng nhập đúng tài khoản) | `Get-FileHash .\ClaudeCAD-Setup.exe` → `0053E0D1166A314BEF3DAC2CBCDF8B551B63EFC3221D78BC113D4F0ABEBA654E` |
| 3 | Đóng hết AutoCAD, chạy tệp (Windows cảnh báo thì bấm **More info → Run anyway**), cài đè lên 0.9.18 | — (trên máy) | Cài xong, không phải kích hoạt lại | Win+R → `ms-settings:appsfeatures` → dòng "ClaudeCAD cho AutoCAD" ghi **0.9.18.1** |
| 4 | Mở AutoCAD, gõ `CLAUDECHATSELFTEST` | — (trong AutoCAD) | Notepad mở báo cáo | Dòng cuối "Tất cả đều đạt." |

---

## Bộ cài thử 0.9.18.1 – 0.9.18.3 — 24/12/2026 (tính năng vẽ shop drawing, bản thử riêng)

Cả ba là **pre-release ở kho CI riêng tư** `deptraibietdesign-coder/claudecad-ci` (kho khác với kho CI của các bộ cài thử
0.9.16.x), **không phải bản phát hành**, không báo máy khách, **chưa thử trên AutoCAD thật**. Bản cho người dùng lúc đó là
v0.9.18. Thông tin do thread "Vẽ shop drawing" gửi; thread lưu trữ không vào được kho CI đó nên chưa tự tải kiểm.

| Bản | Trạng thái | Nguồn | Trang tải (đăng nhập tài khoản GitHub có quyền; mục **Assets** → `ClaudeCAD-Setup.exe`) | `ClaudeCAD-Setup.exe` |
| --- | --- | --- | --- | --- |
| **0.9.18.3** | 🧪 **bản thử nên dùng** — đủ 5 đợt vẽ shop | Mã nguồn `f2c2311` (nhánh `claude/optimistic-brown-4npdn8` của kho chính), CI run **51516955665** (xanh) | `https://github.com/deptraibietdesign-coder/claudecad-ci/releases/tag/trial-0.9.18.3` | 144 030 990 byte · SHA-256 `50D2246F886630AA9F35AFF6D70778C5419915E8BB86F5ED3073E4266C1F1DB7` |
| 0.9.18.2 | 🔁 thay thế bởi 0.9.18.3 | CI run 51515677316 (xanh); commit nguồn: chưa có | `https://github.com/deptraibietdesign-coder/claudecad-ci/releases/tag/trial-0.9.18.2` | 144 038 822 byte · SHA-256 `A8677812F18ABB8808A2FBE52F21FFDAE59F63DBAF8B474EE61E0790D9A04D7F` |
| 0.9.18.1 | 🔁 thay thế bởi 0.9.18.3 — chỉ có đợt 1 và phần PDF | CI run 51512049835 (xanh); commit nguồn: chưa có | `https://github.com/deptraibietdesign-coder/claudecad-ci/releases/tag/trial-0.9.18.1` | 143 421 602 byte · SHA-256 `7829A0C17A1C8552F0863689885F67CED8A18DB3DA6DCC65AFC7040EAAC25BBD` |

Hạn tải: không tự hết hạn (tệp trên trang Releases của kho CI). Không đưa client.

**Gồm (so với v0.9.18):** bộ tính năng vẽ shop drawing — danh sách tờ, sửa khung tên cả bộ (có bản sao để lấy lại), in cả
bộ gộp PDF, kích thước theo trục, ký hiệu chi tiết theo tờ, thống kê xuất Excel, soát va chạm ống, kiểm bộ trước khi
trình, bảng lần sửa, đọc góp ý trong PDF, đổi chữ TCVN3 sang Unicode; skill `quy-trinh-shop`.

**Cài đặt 0.9.18.3 (từng bước)** — theo `docs/huong-dan-thu-shop.md` trên nhánh `claude/optimistic-brown-4npdn8`
(`https://github.com/Tieudao-dot/Agent-to-Autocad/blob/claude/optimistic-brown-4npdn8/docs/huong-dan-thu-shop.md`, có cả 13 việc thử):

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Đăng nhập tài khoản GitHub có quyền xem kho CI riêng | https://github.com/login | Góc phải trang hiện ảnh đại diện | — |
| 2 | Mở trang tải, mục **Assets**, bấm **ClaudeCAD-Setup.exe** | `https://github.com/deptraibietdesign-coder/claudecad-ci/releases/tag/trial-0.9.18.3` | Tải tệp 144 030 990 byte. Trang báo 404 = chưa đăng nhập đúng tài khoản | `Get-FileHash .\ClaudeCAD-Setup.exe` → `50D2246F886630AA9F35AFF6D70778C5419915E8BB86F5ED3073E4266C1F1DB7` |
| 3 | Đóng AutoCAD, chạy tệp. Windows cảnh báo thì bấm **More info → Run anyway** | — (trên máy) | Bộ cài chạy xong | — |
| 4 | Mở AutoCAD, gõ `CLAUDECHATSELFTEST` | — (trong AutoCAD) | Notepad mở báo cáo | Báo cáo ghi phiên bản **0.9.18.3** và các dòng ✓ |
| 5 | Về bản chính thức khi thử xong: gỡ bản thử trong Settings → Apps (Win+R → `ms-settings:appsfeatures`), rồi cài lại v0.9.18 | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.18/ClaudeCAD-Setup.exe | Cài xong | ⚙ ghi **0.9.18** |

⚠️ **Chỉ thử trên bản sao** của một dự án cũ, không thử trên bộ đang làm (bản này sửa nhiều file DWG cùng lúc).

---

## v0.9.18 — 24/12/2026 (phát hành chính thức, mở cho mọi máy)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.19 (25/12/2026); vẫn tải được. Đăng dạng bản thử 24/12/2026 02:27 UTC, mở cho mọi máy cùng ngày (chủ dự án tự sửa Release bằng tay). Chưa thử trên AutoCAD thật |
| Ngày đăng | 24/12/2026 (02:27 UTC) |
| Ngày thử / giao | Chưa thử trên AutoCAD thật / — |
| Phiên bản | **0.9.18** (⚙ ghi 0.9.18). Số 0.9.17 chỉ dùng cho bản ứng viên rc-0.9.17 ở kho CI, không phát hành |
| Nguồn | Tag `v0.9.18` @ `3a56282` (= `claude/release`; `main` nay @ `b5eb90a`, thêm 3 commit chỉ sửa workflow / tài liệu). Dựng ở kho CI riêng tư, nhánh `rc/0.9.18` @ `e7effc7` (thêm 1 commit chỉ sửa `build.yml`), CI run **51341768077** |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.18/ClaudeCAD-Setup.exe — **kho riêng tư: phải đăng nhập tài khoản GitHub có quyền mới tải được; máy khách không tải được, phải giao tệp tay** |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 386 994 byte · SHA-256 `FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292`. `ClaudeCAD-0.9.18.zip`: 207 888 678 byte · SHA-256 `5DC458A0C9270D32B2E0C4E6F96F26F204BB6E9DD5BC481E6BA78DF09055F791` (cả hai khớp mã GitHub ghi cho tệp) |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.16; bản ứng viên rc-0.9.18 (cùng tệp) và các bộ cài thử 0.9.16.x |

**Gồm (so với v0.9.16):** tính năng **"Dự án"** (thư mục làm việc / dự án / bản vẽ gốc) — **mặc định TẮT**, bật cho từng
máy ở trang Sheet "Thư mục làm việc", cần `Code.gs` mới; nhiều tab chat; bộ cài tiếng Việt. Cài đè lên bộ cài thử
0.9.16.x thì "Dự án" tắt cho tới khi Sheet ghi Bật.

**Cài đặt (từng bước):**

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1 | Trên trình duyệt đã đăng nhập GitHub có quyền vào kho, bấm link để tải `ClaudeCAD-Setup.exe`; lưu vào ổ máy | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.18/ClaudeCAD-Setup.exe | Tệp ~137 MB trong Downloads (chưa đăng nhập thì gặp trang 404) | `Get-FileHash .\ClaudeCAD-Setup.exe` → `FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292` |
| 2 | Đóng AutoCAD, bấm đúp `ClaudeCAD-Setup.exe`, cài đè (không phải kích hoạt lại) | — (trên máy) | Bộ cài tiếng Việt chạy xong, không hỏi key | AutoCAD còn mở thì bộ cài nhắc: đóng rồi bấm **Retry** |
| 3 | Mở AutoCAD | — (trên máy) | Khung chat tự mở | Bấm ⚙ → phiên bản ghi **0.9.18** |
| 4 | Muốn dùng "Dự án": chủ plugin bật cho máy đó ở trang **Thư mục làm việc** của Sheet | https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → bấm tệp **ClaudeCAD – Thiết bị** → trang **Thư mục làm việc** | Ô của máy ghi Bật | Mở lại AutoCAD: khung chat có mục Dự án |
| 5 | Quay lại bản chính thức nếu cần | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.16/ClaudeCAD-Setup.exe | Cài đè xong | ⚙ ghi **0.9.16** |

---

## Bản ứng viên rc-0.9.18 — 23/12/2026 (pre-release ở repo CI riêng tư)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Đã thành bản thử v0.9.18 trên kho chính** (24/12, cùng tệp, cùng SHA-256) — dùng mục v0.9.18 ở trên. Pre-release trên repo CI riêng tư `truongbk/agent-to-autocad-ci` |
| Ngày ghi sổ | 23/12/2026 (ngày build chính xác, commit nguồn, CI run: **chưa có** — luồng chính chưa gửi) |
| Phiên bản | **0.9.18** |
| Nguồn | Tag `rc-0.9.18` trên repo CI riêng tư |
| Link tải | Trang tải (suy từ tên tag, thread lưu trữ chưa mở được để kiểm): `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.18` → mục **Assets** → `ClaudeCAD-Setup.exe`. Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền; không đưa client |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 386 994 byte · SHA-256 `FE9674F91625BBC3187582DDA9FDA8BF1D9F409AB80DF0B8DA673090417F1292` (số luồng chính gửi, thread lưu trữ chưa tự tải kiểm) |
| Thay bản nào | Thay bản ứng viên rc-0.9.17. Không thay bản phát hành nào |

**Cài đặt:** đóng AutoCAD → chạy `ClaudeCAD-Setup.exe` cài đè → mở AutoCAD → ⚙ ghi 0.9.18.

---

## Bản ứng viên rc-0.9.17 — 23/12/2026 (không giao đi)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ⛔ **Không giao đi:** địa chỉ cập nhật trong bản này trỏ về kho CI. Thay bằng rc-0.9.18 |
| Ngày build | 23/12/2026 (khoảng 12:55 UTC) |
| Phiên bản | 0.9.17 |
| Nguồn | Nhánh `rc/0.9.17` @ `b53474f` (chỉ ở repo CI riêng tư `truongbk/agent-to-autocad-ci`) = `claude/release` @ `bdce31c` + 1 commit chỉ sửa `build.yml`; cấu hình chính thức, không bật cờ thử. CI run **51337230655**, tag `rc-0.9.17` (pre-release) |
| Link tải | **Không giao đi.** Trang: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.17` (kho riêng tư, phải đăng nhập tài khoản có quyền) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 379 182 byte · SHA-256 `544FDADB7BA11BC9E75492D7C199C1870D4931890196C5BF58D3DC32FA195D63` (luồng chính kiểm từ log CI và mã GitHub ghi cho tệp; thread lưu trữ chưa tự tải kiểm) |

---

## Bộ cài thử 0.9.16.9 — 23/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🧪 **Bản thử — không phát hành cho người dùng.** Đăng ở trang Releases của **repo CI riêng tư**, không báo máy khách. Bản cho người dùng lúc đó là v0.9.16 |
| Ngày build | 23/12/2026 |
| Ngày thử / giao | — / — (không giao client) |
| Phiên bản | **0.9.16.9** (plugin coi như 0.9.16) |
| Nguồn | `claude/thu-muc-lam-viec` @ `08204ca` của repo chính; nhánh dựng `trial/0.9.16.9` @ `9bd3e7a` ở repo CI riêng tư `truongbk/agent-to-autocad-ci`, tag `trial-0.9.16.9`. CI run **51310850198** (xanh) |
| Link tải | Trang tải: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.16.9` → mục **Assets** → bấm `ClaudeCAD-Setup.exe` (tải thẳng tệp `.exe`). **Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền** (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 377 863 byte · SHA-256 `2AF26A1EBBB044C2597826ABC3760AE87DEBCDB1F56B7CAE5D5BC00CF40D747E` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Không tự hết hạn (tệp trên Releases) |
| Thay bản nào | Bộ cài thử 0.9.16.8. Không thay bản phát hành nào |

**Khác 0.9.16.8:** popup cân đối hơn; ô **Tự động làm**; tên tab dạng "số · việc"; bớt câu hỏi vặt; chốt xác nhận khi
in / lưu / ghi đè file.

**Cài đặt:** như bộ cài thử 0.9.16.8: đóng AutoCAD → chạy `ClaudeCAD-Setup.exe` vừa tải (cài đè, không kích hoạt lại)
→ mở AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.8 — 23/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.9 (23/12); link vẫn còn. Bản thử ở trang Releases của repo CI riêng tư, không báo máy khách |
| Ngày build | 23/12/2026 |
| Ngày thử / giao | — / — (không giao client) |
| Phiên bản | **0.9.16.8** (plugin coi như 0.9.16) |
| Nguồn | `claude/thu-muc-lam-viec` @ `171fc0e` của repo chính; dựng ở repo CI riêng tư `truongbk/agent-to-autocad-ci`, tag `trial-0.9.16.8`. CI run **51283925414** (xanh) |
| Link tải | Trang tải: `https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.16.8` → mục **Assets** → bấm `ClaudeCAD-Setup.exe` (tải thẳng tệp `.exe`, không phải giải nén). **Kho riêng tư: phải đăng nhập tài khoản GitHub có quyền** (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 378 105 byte · SHA-256 `68AF4A7FB0CED680EFCD0301587CD9612B47B4799A7FBA81E5DF02254D7555BA` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Không tự hết hạn (tệp trên Releases, khác artifact CI) |
| Thay bản nào | Bộ cài thử 0.9.16.7. Không thay bản phát hành nào |

**Khác 0.9.16.7:** nhiều tab chat cho mỗi bản vẽ; tab "Theo từ khóa" trong Tìm trong dự án; xóa dự án; kiểm tra bản vẽ
trong block / nền / trang in và khi in / lưu; đo khoảng cách và mật độ; **bộ cài tiếng Việt**.

**Cài đặt:** đóng AutoCAD → chạy `ClaudeCAD-Setup.exe` vừa tải (cài đè, không kích hoạt lại) → mở AutoCAD →
`CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.7 — 23/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.8 (23/12). Bản thử riêng, chỉ artifact CI (artifact vẫn còn), không lên Releases |
| Ngày build | 23/12/2026 |
| Ngày thử / giao | Chưa thử trên AutoCAD thật / — (không giao client) |
| Phiên bản | **0.9.16.7** (plugin coi như 0.9.16) |
| Nguồn | Nhánh `trial/0.9.16.7` @ `6860ca3` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci`, dựng từ `claude/thu-muc-lam-viec` @ `b147e47` của repo chính. CI run **51239809320** (xanh), artifact `ClaudeCAD-0.9.16.7` id **17624187544** (~349 MB) |
| Link tải | **Không có link tải trực tiếp.** Artifact ở `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51239809320/artifacts/17624187544`; chỉ tài khoản GitHub có quyền vào repo riêng tư đó mới tải được (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 288 016 byte · SHA-256 `8D6B2173980AD3D5526E40ED6BA3D7E3B52297C0C0612BEB9D82639097A530D6` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | **23/03/2027** |
| Thay bản nào | Bộ cài thử 0.9.16.6. Không thay bản phát hành nào |

**Khác 0.9.16.6:** khớp đối tượng của quy tắc với layer / block (FB-15 đợt 2); rà soát thư mục tự đọc tiếp (FB-18);
mọi bộ quy tắc tự bật, có nhãn `.doc` / `.dwg` (FB-19); tự nén phiên chat dài (FB-20). Trang cài đặt của bộ cài vẫn
tiếng Anh.

**Cài đặt:** như bộ cài thử 0.9.16.6: đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` cài đè → mở
AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.6 — 22/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.7 (23/12). Bản thử riêng, chỉ artifact CI, không lên Releases |
| Ngày build | 22/12/2026 |
| Ngày thử / giao | Chưa thử trên AutoCAD thật / — (không giao client) |
| Phiên bản | **0.9.16.6** (plugin coi như 0.9.16) |
| Nguồn | Nhánh `trial/0.9.16.6` @ `c6e1a84` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci`, dựng từ `claude/thu-muc-lam-viec` @ `77fa8e2` của repo chính. CI run **51067398106** (xanh), artifact `ClaudeCAD-0.9.16.6` id **17550109054** (~348 MB) |
| Link tải | ⛔ **Artifact đã bị xóa ngày 23/12/2026 theo yêu cầu chủ dự án (thông quota repo CI) — link không còn dùng được.** Trước đó: **Không có link tải trực tiếp.** Artifact ở `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51067398106/artifacts/17550109054`; chỉ tài khoản GitHub có quyền vào repo riêng tư đó mới tải được (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 288 286 byte · SHA-256 `A550F5F9776FB892E6CC9D94C386FDB8F19555C28BF53D6B757820489458F50F` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc 22/03/2027) |
| Thay bản nào | Bộ cài thử 0.9.16.5. Không thay bản phát hành nào |

**Khác 0.9.16.5:** lịch sử chat theo từng bản vẽ (FB-12); thêm bộ quy tắc từ file (FB-13); popup 2 phần (FB-14); kiểm
quy tắc trước khi báo xong, đợt 1 (FB-15); trang mới không gán máy in (FB-16). Trang cài đặt của bộ cài vẫn tiếng Anh.

**Cài đặt:** như bộ cài thử 0.9.16.5: đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` cài đè → mở
AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.5 — 22/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.6 (22/12). Bản thử riêng, chỉ artifact CI, không lên Releases |
| Ngày build | 22/12/2026 |
| Ngày thử / giao | Chưa thử trên AutoCAD thật / — (không giao client) |
| Phiên bản | **0.9.16.5** (plugin coi như 0.9.16) |
| Nguồn | Nhánh `trial/0.9.16.5` @ `c3f7bcb` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci`, dựng từ `claude/thu-muc-lam-viec` @ `a49f17d` của repo chính. CI run **51013524934** (xanh), artifact id **17527832376** |
| Link tải | ⛔ **Artifact đã bị xóa ngày 23/12/2026 theo yêu cầu chủ dự án (thông quota repo CI) — link không còn dùng được.** Trước đó: **Không có link tải trực tiếp.** Artifact ở `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51013524934/artifacts/17527832376`; chỉ tài khoản GitHub có quyền vào repo riêng tư đó mới tải được (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 211 619 byte · SHA-256 `1CA2764861D1396B2920A9736A956006C26B8D5C0D28C0709AE6D366E8E0DA7D` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc 22/03/2027) |
| Thay bản nào | Bộ cài thử 0.9.16.4. Không thay bản phát hành nào |

**Khác 0.9.16.4:** nhận thêm loại file mới (FB-7); rà soát mọi file trong thư mục (FB-8); cửa sổ lớn (FB-9); popup hỏi
(FB-10); thông báo tiếng Việt (FB-11; trang cài đặt của bộ cài vẫn tiếng Anh).

**Cài đặt:** như bộ cài thử 0.9.16.4: đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` cài đè → mở
AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.4 — 22/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.5 (22/12). Bản thử riêng, chỉ artifact CI, không lên Releases |
| Ngày build | 22/12/2026 |
| Ngày thử / giao | — / — (không giao client) |
| Phiên bản | **0.9.16.4** (plugin coi như 0.9.16) |
| Nguồn | Nhánh `trial/0.9.16.4` @ `e3f7414` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci` = `claude/thu-muc-lam-viec` @ `0571a97` của repo chính + số phiên bản + tự bật Thư mục làm việc. CI run **50977002152** |
| Link tải | ⛔ **Artifact đã bị xóa ngày 23/12/2026 theo yêu cầu chủ dự án (thông quota repo CI) — link không còn dùng được.** Trước đó: **Không có link tải trực tiếp.** Artifact `ClaudeCAD-0.9.16.4` (~348 MB) ở trang run `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50977002152` → mục **Artifacts**; chỉ tài khoản có quyền vào repo riêng tư đó mới tải được (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 169 668 byte · SHA-256 `5621CA74BBED9F4D19FE1098D50CAD1D52989E94CA3D87F4C90C6FBEDDE9444D`. Bundle zip SHA-256 `5FD76E98E27069E097ADEC5FE9ADAD655D41670B2EABFD4D8588190F77CDA595` (số thread Thư mục làm việc gửi, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc 22/03/2027) |
| Thay bản nào | Bộ cài thử 0.9.16.3. Không thay bản phát hành nào |

**Khác 0.9.16.3:** thứ tự ưu tiên bộ quy tắc > bản vẽ gốc > câu chat > skill, Claude hỏi trước khi vẽ trái quy tắc
(FB-6); bảo vệ bộ quy tắc trong thư mục dùng chung.

**Cài đặt:** như bộ cài thử 0.9.16.2: đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` cài đè → mở
AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.3 — 21/12/2026 (Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.4 (22/12). Bản thử riêng, chỉ artifact CI, không lên Releases |
| Ngày build | 21/12/2026 |
| Ngày thử / giao | — / — (không giao client) |
| Phiên bản | **0.9.16.3** (plugin coi như 0.9.16) |
| Nguồn | Nhánh `trial/0.9.16.3` @ `924f07a` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci` = `claude/thu-muc-lam-viec` @ `f8b4c44` của repo chính + số 0.9.16.3 + tự bật Thư mục làm việc. CI run **50846225606** |
| Link tải | ⛔ **Artifact đã bị xóa ngày 23/12/2026 theo yêu cầu chủ dự án (thông quota repo CI) — link không còn dùng được.** Trước đó: **Không có link tải trực tiếp.** Artifact `ClaudeCAD-0.9.16.3` (~348 MB) ở trang run `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50846225606` → mục **Artifacts**; chỉ tài khoản có quyền vào repo riêng tư đó mới tải được (chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | Bundle zip SHA-256 `7188C3CAF0D0327AAF37831690D8184090F51DE3297DD64AACE4D0FDB8742B95` (số thread Thư mục làm việc gửi). `ClaudeCAD-Setup.exe`: 143 149 830 byte · SHA-256 `6474469772306CAC3A1EEA9081DE5E565E4F1E53DF2F9E0E7CFBA98D70C5432C` (lấy từ log CI, thread lưu trữ chưa tự tải kiểm) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc 21/03/2027) |
| Thay bản nào | Bộ cài thử 0.9.16.2. Không thay bản phát hành nào |

**Khác 0.9.16.2:** cách gọi "CAD"; khung chat gọn hơn (FB-1/2); bộ quy tắc lưu trong thư mục dự án, nhận file
`.docx` / `.pdf` / `.md`, có mục lục, đề xuất quy tắc từ đoạn chat (FB-3/4/5).

**Cài đặt:** như bộ cài thử 0.9.16.2 (dưới đây): đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` cài đè
→ mở AutoCAD → `CLAUDECHAT`.

---

## Bộ cài thử 0.9.16.2 — 19/12/2026 (tính năng Thư mục làm việc, bản thử riêng)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bộ cài thử 0.9.16.3 (21/12). Bản thử riêng, chỉ artifact CI, không lên Releases |
| Ngày build | 19/12/2026 |
| Ngày thử / giao | — / — (không giao client) |
| Phiên bản | **0.9.16.2** (plugin coi như 0.9.16: không bị kéo về bản cũ, vẫn nhận 0.9.17 khi có) |
| Nguồn | Nhánh `trial/0.9.16.2` @ `f4dcf86` **chỉ có ở repo CI riêng tư** `truongbk/agent-to-autocad-ci`, **không có ở repo chính** = `claude/thu-muc-lam-viec` @ `2504ddc` của repo chính + 1 commit đổi số phiên bản và bật `-p:FolderTrialOn=true` trong `build.yml`. Dựng ở repo CI riêng vì CI repo chính đang bị GitHub chặn (thanh toán). CI run **50475408969** (xanh): lõi 575/575, UI 51/51, trợ lý 361 đạt / 0 lỗi / 12 bỏ qua (373); bước Release và job promote bị bỏ qua |
| Link tải | ⛔ **Artifact đã bị xóa ngày 23/12/2026 theo yêu cầu chủ dự án (thông quota repo CI) — link không còn dùng được.** Trước đó: **Không có link tải trực tiếp.** Artifact `ClaudeCAD-0.9.16.2` (347 824 935 byte) ở trang run `https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50475408969` → mục **Artifacts**; **chỉ tài khoản có quyền vào repo riêng tư đó mới tải được** (ngoại lệ quy tắc link, chỉ dùng cho chủ dự án, không đưa client) |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 143 098 280 byte · SHA-256 `69E65BFC2C8C516296432D53AFBCD3B76DFD18C707B7C55000D2E953AE0B85F0` (luồng chính tải artifact về tự tính). Bundle `ClaudeCAD-0.9.16.2.zip`: SHA-256 `D3A76FBD79EDFEFF0B64F79C34631D3BC9F116B85D3847301FC9413DBFC08AE2` |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc 19/03/2027) |
| Thay bản nào | Không thay bản nào |

**Gồm (so với v0.9.16):** tính năng **Thư mục làm việc / dự án / bản vẽ gốc**, tự bật trong bản này (công tắc ở Sheet
không tắt được).

**Cài đặt (bản thử):** đóng AutoCAD → giải nén artifact → chạy `ClaudeCAD-Setup.exe` đè lên 0.9.16 → mở AutoCAD → gõ
`CLAUDECHAT`. Máy đã kích hoạt không hỏi lại key. Thử theo `docs/checklist-thu-that.md` mục R, T, U, V trên nhánh
`claude/thu-muc-lam-viec`.

---

## v0.9.16 — 16/12/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.18 (24/12/2026); vẫn tải được (cần đăng nhập vì kho riêng tư) |
| Ngày phát hành | 16/12/2026 (03:26 UTC) |
| Ngày thử | Chưa thử trên AutoCAD thật |
| Ngày giao | — |
| Phiên bản | **0.9.16** (⚙ ghi 0.9.16) |
| Nguồn | `main` @ `bcad2ce` (PR #22 từ `claude/release`, commit `d7f2aed`), tag `v0.9.16` |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.16/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập). |
| Kiểm tra tệp | 141 551 775 byte · SHA-256 `0BFC7A98781F32CBA2A875949DF649C52D2071E3FED302C72826FAAD6FEDBA37` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.16.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.16/ClaudeCAD-0.9.16.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.16/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.15 |

**Gồm (so với v0.9.15):** nâng giới hạn ảnh trong khung chat (10 ảnh mỗi tin, 7 MB mỗi ảnh); 3 skill mẫu được test lại
trên bản vẽ; sửa CI (lỗi test npm giờ làm hỏng bước build).

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên. Nâng cấp: cài đè,
không phải kích hoạt lại.

---

## v0.9.15 — 08/12/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.16 (16/12/2026); vẫn tải được. Đã mở cho mọi máy |
| Ngày phát hành | 08/12/2026 (07:30 UTC) |
| Ngày thử | Chưa thử trên AutoCAD thật |
| Ngày giao | — |
| Phiên bản | **0.9.15** (⚙ ghi 0.9.15) |
| Nguồn | `main` @ `d611963` (PR #21 từ `claude/release`, commit `0329e25`), tag `v0.9.15` |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.15/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 564 166 byte · SHA-256 `4D87C08A9DEAD6CFAA80F6466260AE5B600ADB06F838A1510A8729E908D9D0FB` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.15.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.15/ClaudeCAD-0.9.15.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.15/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.14 |

**Gồm (so với v0.9.14):** sửa lỗi "Fallback model cannot be the same as the main model" khi model chọn trong ⚙ trùng
model dự phòng.

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên. Nâng cấp: cài đè,
không phải kích hoạt lại.

---

## v0.9.14 — 08/12/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.15 (08/12/2026); vẫn tải được. Mở cho mọi máy ngay, **không qua thử**, theo yêu cầu đích danh của chủ dự án. Đã kiểm 08/12: bản mới nhất là v0.9.14, `latest.json` ghi 0.9.14 |
| Ngày phát hành | 08/12/2026 |
| Ngày thử | **Chưa thử trên AutoCAD thật** (checklist M, N, O, P, Q, I14 / I15; test-log K-34) |
| Ngày giao | — |
| Phiên bản | **0.9.14** (⚙ ghi 0.9.14) |
| Nguồn | `claude/deploy-product-build1` @ `4b323d0` + nâng số → `claude/release` @ `329dc06` → PR #20 → `main` @ `9a5e6b7`; tag `v0.9.14` trỏ `9a5e6b7`. CI nhánh run 47993156026; CI main (đăng bản thử) run **47994255114**; CI mở cho mọi máy (promote) run **47995515273** — đều xanh |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 553 387 byte · SHA-256 `74C03FA61580D5483935B5E702EAA4AD88B5384CA622536809EEBFE48D4151EC` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.14.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/ClaudeCAD-0.9.14.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.13 |

**Gồm (so với v0.9.13):** giảm token (mỗi lần gửi ~29,4k → ~14,4k); nút **Nén ngay**; nút **⟳ Kiểm tra cập nhật**;
skill mẫu thứ 4 `kiem-tra-cau-truc-ban-ve`; bảng chữ theo tỷ lệ in cho `ve-mep` / `ve-ha-tang`. Bộ cài giữ như 0.9.13
(bản sửa nhắc "AutoCAD đang mở" chưa vào).

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên. Nâng từ 0.9.13: cài đè, không phải kích hoạt lại.

---

## v0.9.13 — bản thử 02/12, chính thức 04/12/2026

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.14 (08/12/2026); vẫn tải được. Đăng dạng bản thử 02/12/2026 (Pre-release), **mở cho mọi máy 04/12/2026** theo yêu cầu chủ dự án (CI `promote: "0.9.13"`, run **47277619480**, xanh, không build lại). Đã kiểm 04/12: bản mới nhất là v0.9.13, không còn nhãn Pre-release; `latest.json` ghi 0.9.13 |
| Ngày phát hành | Thử 02/12/2026 (10:24 UTC) → chính thức 04/12/2026 (~05:58 UTC) |
| Ngày thử / giao | Đã cài thử trên máy chủ dự án qua thẻ **Tải về** (thread bảo mật ghi test-log K-32) / — |
| Phiên bản | **0.9.13** (⚙ ghi 0.9.13) |
| Nguồn | `main` @ `56de15a` (PR #19 từ `claude/release` @ `b2376d0`, gồm `claude/tu-kiem-tra` @ `6bd47ec`), tag `v0.9.13` trỏ `56de15a`. CI đăng run **46859666654** (xanh); CI nhánh run 46857880127 (xanh) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.13/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 516 539 byte · SHA-256 `449FE062355A6A9D623D7E196369090ABF4B7E5A7C648A1C64907D508C913C33` (khớp mã GitHub ghi cho tệp). **Cùng một bộ cài với lúc thử, không đăng lại** |
| Hạn tải | Không hết hạn |
| Thay bản nào | v0.9.12 |

**Gồm (so với v0.9.12):** giảm token đợt 1 (phần cố định mỗi lần gửi giảm 33 %); kênh thử (bản mới đăng thử trước, chỉ máy được chọn ở cột "Cập nhật lên bản" mới được báo); sửa lỗi máy `Disabled` vẫn dùng được.

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên.

**Cách nhận khi còn là bản thử (02–04/12, lưu lại để tham khảo):**

| # | Làm gì (bấm vào đâu) | Link | Kết quả đúng | Tự kiểm |
| --- | --- | --- | --- | --- |
| 1a | **Cách 1 — qua Sheet (chỉ máy được chọn):** chủ plugin mở Sheet, ở dòng của máy cần thử chọn **0.9.13** trong cột **"Cập nhật lên bản"** | https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → bấm tệp **ClaudeCAD – Thiết bị** → trang **Thiết bị** | Ô hiện `0.9.13` | Trên máy đó mở AutoCAD: khung chat hiện thẻ **"Có phiên bản 0.9.13"** với nút **Tải về** → bấm, đóng AutoCAD để cài |
| 1b | **Cách 2 — tải tay:** bấm link, lưu `ClaudeCAD-Setup.exe` vào ổ máy | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.13/ClaudeCAD-Setup.exe | Tệp ~141 MB trong Downloads | `Get-FileHash .\ClaudeCAD-Setup.exe` → `449FE062355A6A9D623D7E196369090ABF4B7E5A7C648A1C64907D508C913C33` |
| 2 | Đóng AutoCAD, bấm đúp `ClaudeCAD-Setup.exe`, cài đè (không phải kích hoạt lại) | — (trên máy) | Bộ cài chạy xong, không hỏi key | AutoCAD còn mở thì bộ cài nhắc bằng tiếng Việt: đóng rồi bấm **Retry** |
| 3 | Mở AutoCAD | — (trên máy) | Khung chat tự mở | Bấm ⚙ → phiên bản ghi **0.9.13** |
| 4 | Quay lại bản chính thức nếu cần | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/ClaudeCAD-Setup.exe | Cài đè xong | ⚙ ghi **0.9.12** |

---

## v0.9.12 — 01/12/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.13 (04/12/2026); vẫn tải được |
| Ngày phát hành | 01/12/2026 (15:31 UTC) |
| Ngày thử | **Chưa thử trên máy thật** (test-log K-25 … K-29). Không có bộ cài thử trước |
| Ngày giao | — |
| Phiên bản | **0.9.12** (⚙ ghi 0.9.12) |
| Nguồn | `main` @ `1c0a93b` (PR #17 từ `claude/release` @ `173a1e8`, gộp `claude/device-management` @ `70d0028`), tag `v0.9.12` trỏ `1c0a93b`. CI phát hành run **46678382891** (xanh); CI nhánh run 46676470788 (xanh) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 530 961 byte · SHA-256 `3B4DF1EE452FD644F4AAE0404703033D7E4DB9B0798D365E33BDF94374671EBD` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.12.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/ClaudeCAD-0.9.12.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.11 |

**Gồm (so với v0.9.11): thời hạn sử dụng cho từng máy** — chủ plugin đặt 3 / 7 / 15 / 30 ngày hoặc vĩnh viễn; thẻ báo
trước khi còn 15 / 7 / 3 / 1 ngày; hết hạn thì khóa khung chat (kể cả khi mất mạng); ⚙ hiện số ngày còn lại. Máy không
đặt thời hạn thì không đổi gì.

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên. Nâng từ 0.9.11: cài đè, không phải kích hoạt lại.

---

## v0.9.11 — 01/12/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.12 (01/12/2026); vẫn tải được |
| Ngày phát hành | 01/12/2026 (08:42 UTC) |
| Ngày thử | **Phần mới chưa thử trên AutoCAD thật** (checklist phần K, K1–K6; test-log TS-1…6). Không có bộ cài thử trước |
| Ngày giao | — |
| Phiên bản | **0.9.11** (⚙ ghi 0.9.11) |
| Nguồn | `main` @ `b27fff1` (PR #16 từ `claude/release` @ `75bba97`, gộp `claude/tu-kiem-tra` @ `947173b`), tag `v0.9.11` trỏ `b27fff1`. CI phát hành run **46608181598** (xanh); CI nhánh run 46606641764 (xanh) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.11/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 515 482 byte · SHA-256 `01A0AC591D0512392A18DC9ADF4940453E5C1466D04565A1BDF2A39D86EADFD3` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.11.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.11/ClaudeCAD-0.9.11.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.11/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.10 |

**Gồm (so với v0.9.10):** 3 skill mẫu (kiến trúc, MEP, hạ tầng) **hỏi thông số trước khi vẽ**; lệnh vẽ và Tự kiểm dùng
thông số người dùng đã xác nhận trong đoạn chat.

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên. Nâng từ 0.9.10: cài đè, không phải kích hoạt lại.

---

## v0.9.10 — 30/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.11 (01/12/2026); vẫn tải được |
| Ngày phát hành | 30/11/2026 (05:21 UTC) |
| Ngày thử | **Chưa thử trên AutoCAD thật** |
| Ngày giao | — |
| Phiên bản | **0.9.10** (⚙ ghi 0.9.10) |
| Nguồn | `main` @ `220e1bc` (PR #15 từ `claude/release` @ `61a6c12`, gồm `claude/device-management` @ `cc05160`), tag `v0.9.10` trỏ đúng `220e1bc`. CI phát hành run **46358099249** (xanh); CI nhánh run 46357150744 (xanh) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.10/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 516 536 byte · SHA-256 `9D016A773718B887DE717FF449CFA480604003E657ADFCFD8EF131E3CB7FB166` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.10.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.10/ClaudeCAD-0.9.10.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.10/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.9 bản 29/11 và v0.9.9 bản đăng lại 30/11 |

**Gồm:** cùng tính năng 0.9.9 (lệnh vẽ / sửa 2D mới + quản lý thiết bị bản 2), mang **số mới để mọi máy 0.9.9 / cũ hơn
được báo cập nhật**. Thêm 2 bản sửa: nút **Tải về** chỉ hiện khi bộ cài có thật; `CLAUDECHATUPDATE` đọc `latest.json`
mới lúc tải.

**Lý do phát hành:** 0.9.9 bị đăng hai lần cùng số nên máy cài bản 29/11 không được báo cập nhật (khách đã báo lỗi).
**Quy ước từ nay: không đăng lại bộ cài dưới số đã phát hành.**

**Cài đặt:** như mục "Cài bản đang dùng" ở đầu sổ, thay link tải và SHA-256 bằng số ở bảng trên.

---

## v0.9.9 (đăng lại) — 30/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.10 (30/11/2026); vẫn tải được |
| Ngày phát hành | Đăng lại 30/11/2026 (tệp cập nhật 02:28 UTC), ghi đè bản 29/11 trên cùng trang phát hành, **cùng số phiên bản 0.9.9** |
| Ngày thử | **Chưa thử trên AutoCAD thật** (checklist phần J; quản lý thiết bị bản 2) |
| Ngày giao | — |
| Phiên bản | **0.9.9** (⚙ ghi 0.9.9) |
| Nguồn | `main` @ `1123803` (PR #12 từ `claude/release` @ `0debbe8`, gộp `claude/device-management` @ `9db7375`). CI đăng lại run **46340274817** (chạy tay trên `main`, chế độ phát hành, xanh); CI nhánh run 46339071316 (xanh). Tag `v0.9.9` vẫn trỏ `3ffb990` (không xóa tag) — **phân biệt hai bản bằng SHA-256** |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/ClaudeCAD-Setup.exe (link không đổi, tải bản đăng lại 30/11) |
| Kiểm tra tệp | **141 503 962 byte · SHA-256 `6E49B722A5CA9787E1EEC1BC86B14A7A5B35987563E0303AAED4128DA98CA0EF`** (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.9.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/ClaudeCAD-0.9.9.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.9 bản đầu (29/11) |

**Thêm so với bản 29/11 — quản lý thiết bị bản 2:** thẻ **"Có phiên bản X"** với nút Tải về / Để sau; chủ plugin gửi
tin nhắn tới từng máy; kiểm tra trạng thái máy mỗi giờ; báo về khi gỡ cài đặt. Còn lại như bản 29/11 (dưới đây).

**Cài đặt:** như bản 29/11. Lưu ý:

- ⚠️ **Máy đã cài 0.9.9 ngày 29/11 sẽ không được báo cập nhật** (trùng số phiên bản): phải tải lại bộ cài theo link
  trên và cài đè.
- Đóng AutoCAD trước (còn mở thì bộ cài nhắc bằng tiếng Việt → đóng AutoCAD, bấm **Retry**); cài đè không phải kích
  hoạt lại.
- Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` phải ra `6E49B722…98CA0EF`. Ra `842EE931…` là bộ cài 29/11 cũ.

---

## v0.9.9 (bản đầu) — 29/11/2026 (đã bị thay)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ⛔ **Đã bị thay** bởi bản đăng lại 30/11 (cùng số 0.9.9); tệp trên trang phát hành đã bị ghi đè, **không còn tải được** |
| Ngày phát hành | 29/11/2026 (18:26 UTC) |
| Ngày thử | **Phần gọi AutoCAD của các lệnh mới chưa chạy trên AutoCAD thật** (checklist phần J, J1–J23). Không có bộ cài thử trước |
| Ngày giao | — |
| Phiên bản | **0.9.9** (⚙ ghi 0.9.9) |
| Nguồn | `main` @ `3ffb990` (PR #11 từ `claude/release` @ `7024778`, gộp `claude/tu-kiem-tra` @ `e010074`), tag `v0.9.9`. CI phát hành run **46294416824** (xanh); CI nhánh run 46293595865 (xanh) |
| Link tải | Không còn: link `https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/ClaudeCAD-Setup.exe` giờ tải bản đăng lại 30/11 |
| Kiểm tra tệp | 141 496 337 byte · SHA-256 `842EE9310D97DF4CA1832A5427E98A3B78F42E6E8E881B5F7B0810F8436CB76A` (khớp mã GitHub ghi cho tệp) |
| Hạn tải | — (đã bị ghi đè 30/11) |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.8 |

**Gồm (so với v0.9.8):**

- Lệnh vẽ / sửa 2D mới cho Claude: kéo giãn, cắt đứt, nối dài, căn chỉnh, chép thuộc tính, thứ tự hiển thị, dọn nét
  trùng, tường đôi nét, lưới trục, ghi chú thêm, chia đều, group / region, nhập file.
- Hatch bằng điểm bên trong; chọn đối tượng theo block / chữ; hoàn tác nhiều lượt; tự kiểm 16 mã.

**Cài đặt:** như [bản 11/11](#cài-đặt-bản-1111). Khác / lưu ý:

- Đóng AutoCAD, chạy `ClaudeCAD-Setup.exe` đè lên bản cũ (AutoCAD còn mở thì bộ cài nhắc bằng tiếng Việt → đóng
  AutoCAD, bấm **Retry**).
- Nâng từ 0.9.8: không phải kích hoạt lại. Máy mới / nâng từ 0.9.3: làm trang Kích hoạt.
- Mở AutoCAD → ⚙ ghi **0.9.9**.
- Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.

---

## v0.9.8 — 25/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.9 (29/11/2026); vẫn tải được |
| Ngày phát hành | 25/11/2026 (05:58 UTC) |
| Ngày thử | **Chưa thử trên AutoCAD thật** (test-log S-8 … S-11, I-6) |
| Ngày giao | — |
| Phiên bản | **0.9.8** (⚙ ghi 0.9.8) |
| Nguồn | `main` @ `0f728f9` (PR #9 từ `claude/release-0.9.5` @ `1a57a11`), tag `v0.9.8`. CI phát hành run **45556187621** (xanh); CI nhánh trước khi gộp run 45555107660 (xanh) |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.8/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập). Link "bản mới nhất" `releases/latest/download/ClaudeCAD-Setup.exe` giờ tải bản này |
| Kiểm tra tệp | 141 456 276 byte · SHA-256 `1E294C8775953F895DA6B009940C37481C22792975D95056D5F4D574ADE6CCA0` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.8.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.8/ClaudeCAD-0.9.8.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.8/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.7 và hai bộ cài thử 0.9.8 |

**Gồm (so với v0.9.7):**

- **+ Add skill** nhận tệp Word `.docx` (tự chuyển sang `SKILL.md`).
- Chủ plugin soạn skill trên Google Docs, đẩy tới máy được gán.
- Nút **Sửa** chọn cách mở (ứng dụng mặc định / ứng dụng khác / Word); sửa skill Default / Admin thì tạo skill mới.
- Nút **⌄** xem nội dung skill ngay tại chỗ — **mới, không có trong hai bộ cài thử**.

**Cài đặt:** như [bản 11/11](#cài-đặt-bản-1111). Khác / lưu ý:

- Đóng AutoCAD, chạy `ClaudeCAD-Setup.exe` đè lên bản cũ. AutoCAD còn mở thì bộ cài nhắc bằng tiếng Việt: đóng
  AutoCAD rồi bấm **Retry**.
- Nâng từ 0.9.7 (hoặc bản thử 0.9.8): không phải kích hoạt lại. Máy mới / nâng từ 0.9.3: làm trang Kích hoạt.
- Mở AutoCAD → ⚙ ghi **0.9.8**.
- Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.

---

## Bản thử 0.9.8 (lần 2) — 25/11/2026 (thay thế)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.8 (25/11; bản phát hành có thêm nút ⌄ xem skill). Chưa phát hành, không giao client |
| Ngày build | 25/11/2026 |
| Ngày thử / giao | — / — |
| Phiên bản | **0.9.8** (⚙ ghi 0.9.8) |
| Nguồn | Nhánh `claude/release-0.9.5` @ `bca3934` (đã gộp `claude/skill-docx-gdocs` @ `dd83838`). CI `release: false` run **45540291856**, artifact `ClaudeCAD-0.9.8` id **14988664201** (339 850 784 byte cả gói) |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: **Không có link tải trực tiếp** (bản thử trên CI, cần đăng nhập GitHub). Tra nội bộ bằng run / artifact id ở trên |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 141 457 468 byte · SHA-256 `529B8D12C8AC76073AB592E2925FB0B4515B77C48768FE9EC3928E06B261BB7F` (thread lưu trữ tải gói về tự tính, 25/11) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: 23/02/2027) |
| Thay bản nào | Thay bản thử 0.9.8 lần 1 (`dfa8fab`, run 45534974010). Không thay bản phát hành nào |

**Khác lần 1:**

- Nút **Sửa** có menu ▾: ứng dụng mặc định / Chọn ứng dụng khác… / Word. Mở bằng Word thì tự chuyển `.md` ↔ `.docx`.
- Skill **You**: lưu là ghi đè. Skill **Default / Admin**: lưu thì hỏi **"Tạo skill mới"** (Tên + Mô tả), thay cho
  việc chép sang `<tên>-sua`.
- Còn lại như lần 1: + Add skill nhận `.docx`, trang Skill của Sheet nhận link Google Docs.

**Cài đặt:** như lần 1 (dưới đây): tải gói, giải nén, chạy `ClaudeCAD-Setup.exe` đè lên bản đang cài (AutoCAD mở thì
bộ cài nhắc bằng tiếng Việt → đóng AutoCAD, bấm **Retry**); không kích hoạt lại; ⚙ ghi 0.9.8.

---

## Bản thử 0.9.8 (lần 1) — 25/11/2026 (thay thế)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bản thử 0.9.8 lần 2 (`bca3934`). Chưa phát hành, không giao client |
| Ngày build | 25/11/2026 |
| Ngày thử / giao | — / — |
| Phiên bản | **0.9.8** (⚙ ghi 0.9.8) |
| Nguồn | Nhánh `claude/release-0.9.5` @ `dfa8fab` (main v0.9.7 + `claude/skill-docx-gdocs` @ `c8d12a9`). CI `release: false` run **45534974010**, artifact `ClaudeCAD-0.9.8` id **14987282622** (339 786 417 byte cả gói) |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: **Không có link tải trực tiếp** (bản thử trên CI, cần đăng nhập GitHub). Tra nội bộ bằng run / artifact id ở trên |
| Kiểm tra tệp | **Chưa có** kích thước / SHA-256 của `ClaudeCAD-Setup.exe` (máy cloud của cả thread phát hành lẫn thread lưu trữ bị chặn mạng tới máy chủ lưu artifact). Ai tải được gói thì tính bằng `Get-FileHash` rồi bổ sung |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: 23/02/2027) |
| Thay bản nào | Không thay bản phát hành nào |

**Gồm (so với v0.9.7):**

- **+ Add skill** nhận tệp Word `.docx`: tự chuyển sang `SKILL.md`, hỏi Tên + Mô tả khi thiếu, báo phần bị bỏ.
- Trang Skill của Sheet nhận link Google Docs: máy chủ đọc, ký số, đẩy tới máy được gán.

**Cài đặt:**

1. Đăng nhập GitHub, tải gói artifact theo run / artifact id ở trên, giải nén ra ổ máy.
2. Chạy `ClaudeCAD-Setup.exe` đè lên bản đang cài. AutoCAD đang mở thì bộ cài hiện hộp tiếng Việt: đóng AutoCAD
   rồi bấm **Retry**. Không phải kích hoạt lại (máy mới: làm trang Kích hoạt như [bản 11/11](#cài-đặt-bản-1111)).
3. Mở AutoCAD → ⚙ ghi **0.9.8**.
4. Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` (chưa có số để so — ghi lại số này vào sổ).

---

## v0.9.7 — 22/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.8 (25/11/2026); vẫn tải được |
| Ngày phát hành | 22/11/2026 (15:14 UTC) |
| Ngày thử | Plugin giống 0.9.6; phần bộ cài mới **chưa thử trên Windows thật** (test-log I-6) |
| Ngày giao | — |
| Phiên bản | **0.9.7** (⚙ ghi 0.9.7) |
| Nguồn | `main` @ `6e90240` (PR #8 từ `claude/release-0.9.5` @ `8c788f2`), tag `v0.9.7`. CI main run **45036552875** |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.7/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập). Link "bản mới nhất" `releases/latest/download/ClaudeCAD-Setup.exe` giờ tải bản này |
| Kiểm tra tệp | 141 412 321 byte · SHA-256 `9A7332A264A2261EEEBB895027DF52E78F6CC744D30ACA7858531C1C118B3B5B` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.7.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.7/ClaudeCAD-0.9.7.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.7/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.6 |

**Khác v0.9.6 (chỉ sửa bộ cài):** cài đè khi AutoCAD đang mở thì bộ cài nhắc bằng tiếng Việt; tự dừng tiến trình
trợ lý còn sót trong thư mục plugin. Plugin giống hệt 0.9.6.

**Cài đặt:** như [bản 11/11](#cài-đặt-bản-1111). Khác / lưu ý:

- Chạy `ClaudeCAD-Setup.exe` đè lên bản đang cài: không phải kích hoạt lại.
- Nếu AutoCAD đang mở, bộ cài hiện hộp tiếng Việt **"AutoCAD đang mở… bấm Retry"**: đóng AutoCAD rồi bấm **Retry**.
- Mở AutoCAD → ⚙ ghi **0.9.7**.
- Máy mới hoặc nâng từ 0.9.3: làm trang Kích hoạt như bản 11/11.
- Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.

---

## v0.9.6 — 22/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.7 (22/11/2026, chỉ sửa bộ cài); vẫn tải được |
| Ngày phát hành | 22/11/2026 (14:56 UTC) |
| Ngày thử | Cùng code với bộ cài thử 0.9.6 lần 2 (`5fe6adc`) |
| Ngày giao | — |
| Phiên bản | **0.9.6** |
| Nguồn | `main` @ `8e38ee5` (PR #7 từ `claude/release-0.9.5` @ `6c32102`), tag `v0.9.6`. CI main run **45034681870** |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.6/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập). Link "bản mới nhất" `releases/latest/download/ClaudeCAD-Setup.exe` giờ tải bản này |
| Kiểm tra tệp | 141 432 571 byte · SHA-256 `6D6D4F9AB81BCB2465FBBA404BE0BA1CF138472AF7CA100B76266840F60867DA` (khớp mã GitHub ghi cho tệp) |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.6.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.6/ClaudeCAD-0.9.6.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.6/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Thay bản nào | v0.9.5 và hai bộ cài thử 0.9.6 |

**Gồm (so với v0.9.5):** chủ plugin đẩy skill theo máy (nhãn Admin / Default / You); Claude tự kiểm bản vẽ trước khi
báo xong; 3 skill mẫu viết lại + tự cập nhật nếu người dùng chưa sửa; bấm Sửa trên skill Default / Admin thì chép
sang `<tên>-sua`, bản gốc vẫn nhận cập nhật.

**Cài đặt:** như [bản 11/11](#cài-đặt-bản-1111). Khác / lưu ý:

- **Bắt buộc đóng AutoCAD trước.** AutoCAD còn mở thì bộ cài kẹt ở "Closing applications" với hộp lỗi tiếng Anh:
  đóng AutoCAD rồi bấm **Try again**.
- Chạy `ClaudeCAD-Setup.exe` đè lên bản đang cài (0.9.5 hoặc bản thử 0.9.6): không phải kích hoạt lại.
- Máy mới hoặc nâng từ 0.9.3: làm trang Kích hoạt như bản 11/11.
- Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.

---

## Bản thử 0.9.6 (lần 2) — 22/11/2026 (thay thế)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.6 (cùng code). Chưa từng phát hành, không giao client |
| Ngày build | 22/11/2026 |
| Ngày thử / giao | — / — |
| Phiên bản | **0.9.6** (⚙ ghi 0.9.6) |
| Nguồn | Nhánh `claude/release-0.9.5` @ `5fe6adc` (nội dung 0.9.6). CI `release: false` run **45019784560**, artifact `ClaudeCAD-0.9.6` id **14754005211** (339 745 687 byte cả gói) |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: **Không có link tải trực tiếp** (bản thử trên CI, cần đăng nhập GitHub). Tra nội bộ bằng run / artifact id ở trên |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 141 419 468 byte · SHA-256 `2EE2E290DB5E8D7E39D4FF7D4A2809E7674B736A95B4C247351C0FE66BDBB4D6` (thread phát hành tải về tự tính) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: 20/02/2027) |
| Thay bản nào | Thay bản thử 0.9.6 lần 1 (`23e8ed6`, run 45011984540). Không thay v0.9.5 |

**Khác bản thử 0.9.6 lần 1:** bấm **Sửa** trên skill Default / Admin thì plugin chép sang `<tên>-sua` (nhãn You); bản
gốc giữ nguyên và vẫn nhận cập nhật. Sửa thẳng file mẫu cũng được tách như vậy. Còn lại như lần 1: đẩy skill theo
máy, tự kiểm bản vẽ, skill mẫu mới + tự cập nhật.

**Cài đặt:** như bản thử 0.9.6 lần 1 (dưới đây); chạy `ClaudeCAD-Setup.exe` đè lên bản đang cài (0.9.5 hoặc bản
thử 0.9.6 lần 1) — máy đã kích hoạt không hỏi lại key. Kiểm tệp bằng SHA-256 ở bảng trên.

---

## Bản thử 0.9.6 (lần 1) — 22/11/2026 (thay thế)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bản thử 0.9.6 lần 2 (`5fe6adc`). Chưa phát hành, không giao client |
| Ngày build | 22/11/2026 |
| Ngày thử / giao | — / — |
| Phiên bản | **0.9.6** (⚙ trong khung chat ghi 0.9.6) |
| Nguồn | Nhánh `claude/release-0.9.5` @ `23e8ed6` (tên nhánh cũ, nội dung 0.9.6). CI `release: false` run **45011984540**, artifact `ClaudeCAD-0.9.6` id **14750885454** (339 741 644 byte cả gói: `ClaudeCAD-Setup.exe`, `ClaudeCAD-0.9.6.zip`, `install.ps1`, `latest.json`) |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: **Không có link tải trực tiếp** (bản thử trên CI, cần đăng nhập GitHub). Tra nội bộ bằng run / artifact id ở trên |
| Kiểm tra tệp | `ClaudeCAD-Setup.exe`: 141 426 439 byte · SHA-256 `26C532D45014B429EA7EEDE7112410EBC2606CCEC86175E67193C1528090E4DD` (thread phát hành tải về tự tính) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: 20/02/2027) |
| Thay bản nào | Thay bản thử 22/11 (`5838cf1`, run 45007148184). Không thay v0.9.5 |

**Gồm (so với v0.9.5):**

- Chủ plugin đẩy skill theo máy (nhãn Admin / Default / You).
- Claude tự kiểm bản vẽ trước khi báo xong (bắt điểm theo đối tượng, `verify_drawing`).
- 3 skill mẫu viết lại + tự cập nhật trên máy đã cài nếu người dùng chưa sửa.

**Cài đặt (bản thử 0.9.6):**

1. Đăng nhập GitHub, tải gói artifact theo run / artifact id ở trên, giải nén ra ổ máy.
2. Đóng AutoCAD.
3. Chạy `ClaudeCAD-Setup.exe` đè lên bản 0.9.5 đang cài — máy đã kích hoạt không hỏi lại key. Máy mới: làm như
   [bản 11/11](#cài-đặt-bản-1111) (trang Kích hoạt, đăng nhập Claude).
4. Mở AutoCAD → khung chat tự mở; ⚙ ghi phiên bản 0.9.6.
5. Kiểm tệp: `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.

Cài ngầm và gỡ cài đặt: như bản 11/11.

---

## Bản thử 22/11/2026 — skill mẫu mới (chưa phát hành)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi bản thử 0.9.6 (22/11, `23e8ed6`). Chưa từng phát hành, không giao client |
| Ngày build | 22/11/2026 |
| Ngày thử / giao | — / — |
| Phiên bản | Bộ cài ghi **0.9.5** (chưa nâng số) nhưng nội dung **khác** bản phát hành v0.9.5 |
| Nguồn | `claude/release-0.9.5` @ `5838cf1`. CI `release: false` run **45007148184**, artifact `ClaudeCAD-0.9.5` id **14748308368** (339 503 313 byte cả gói) |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: **Không có link tải trực tiếp** (bản thử trên CI, cần đăng nhập GitHub). Bản cho người dùng vẫn là v0.9.5 |
| Kiểm tra tệp | Chưa có kích thước / SHA-256 của `ClaudeCAD-Setup.exe` trong gói |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: Theo CI (thường 90 ngày kể từ 22/11/2026)) |
| Thay bản nào | Không thay bản nào |

**Khác v0.9.5:**

- 3 skill mẫu viết lại (`ve-kien-truc`, `ve-mep`, `ve-ha-tang`): danh sách chuẩn bị trước khi vẽ, dựng hình bằng
  offset / trim, bắt buộc tự kiểm sau khi vẽ.
- Skill mẫu tự cập nhật trên máy đã cài nếu người dùng chưa sửa (bản gốc giữ ở `Contents\skills-mau`); skill người
  dùng đã sửa thì giữ nguyên.
- Mô tả trang phát hành do CI sinh mở đầu bằng link tải trực tiếp.

**Cài đặt:** giống [bản 11/11](#cài-đặt-bản-1111); tệp `ClaudeCAD-Setup.exe` lấy bằng cách giải nén artifact (đăng
nhập GitHub). Máy đã kích hoạt thì cài đè không hỏi lại key.

---

## v0.9.5 — 18/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.6 (22/11/2026); vẫn tải được |
| Ngày phát hành | 18/11/2026 |
| Ngày thử | Cùng code với bộ cài 11/11 đã thử ổn ngày 17/11 (chỉ khác số phiên bản) |
| Ngày giao | — (client đang dùng bản 11/11; link "bản mới nhất" giờ tải bản này) |
| Phiên bản | **0.9.5** |
| Nguồn | `main` @ `fc06894` (PR #5 từ `claude/release-0.9.5` @ `02ca9d6`), tag `v0.9.5`. CI main run **44319064734** |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.5/ClaudeCAD-Setup.exe (tải trực tiếp, không cần đăng nhập) |
| Kiểm tra tệp | 141 361 207 byte · SHA-256 `88169253AB4DC8687DB6140F70617256C53993D3D008AEBCF29678B36AFF7840` |
| Tệp khác (cho IT) | `ClaudeCAD-0.9.5.zip`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.5/ClaudeCAD-0.9.5.zip · `install.ps1`: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.5/install.ps1 |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2027 (2027 chưa thử trên máy thật) |
| Bản thử tương đương | `ClaudeCAD-0.9.5` của run 44317706091, artifact 14434370313 — giống hệt bản phát hành về code (cần đăng nhập GitHub, hết hạn theo CI) — **artifact đã xóa 23/12/2026, không còn tải được** |

**Gồm:** kích hoạt theo máy + quản lý thiết bị qua Sheet "Thiết bị" (khóa kích hoạt mới đổi 11/11), giao diện kiểu
AutoCAD, AutoCAD 2022–2027, sửa lỗi parse `install.ps1` của 0.9.3. **Không có** BiMat / "Đã gỡ lúc" (tạm hoãn, xem
bản 15/11).

**Cài đặt:** giống hệt [bản 11/11](#cài-đặt-bản-1111) (cài thường, cài ngầm cho IT, gỡ cài đặt). Khác:

- Bấm link tải là có ngay `ClaudeCAD-Setup.exe`, không cần đăng nhập GitHub, không phải giải nén. Kiểm tra tệp:
  `Get-FileHash .\ClaudeCAD-Setup.exe` so với SHA-256 ở bảng trên.
- Cài bằng PowerShell (`ClaudeCAD-0.9.5.zip` + `install.ps1`) chạy được ở bản này.
- **Nâng cấp từ 0.9.3 phải kích hoạt máy** (0.9.3 không có khóa key): chạy đè bộ cài → trang Kích hoạt → chờ duyệt
  hoặc nhập key như bản 11/11.
- Máy đã cài bộ cài 11/11 và đã kích hoạt: chạy đè không hỏi lại key.

---

## Bộ cài 11/11/2026 — tích hợp 0.9.5 (tên tệp 0.9.4)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.5 (18/11, cùng code, chỉ khác số phiên bản). Máy client đã cài vẫn dùng bình thường |
| Ngày build | 11/11/2026 |
| Ngày thử | 17/11/2026 — thử ổn |
| Ngày giao | 17/11/2026 — đã giao client |
| Phiên bản | Tệp `ClaudeCAD-0.9.4` (~340 MB). Trong csproj / bộ cài là **0.9.4**; nội dung là **bản tích hợp 0.9.5**, chưa phát hành chính thức |
| Nhánh / commit | `claude/release-0.9.5` @ `7f1a278` (*Merge claude/device-management again: activation key pair rotated before release*) |
| Run CI / artifact | Run **43000757496**, artifact id **13847355266** |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: Không có link tải trực tiếp (bản thử trên CI, cần đăng nhập GitHub). Cần cài mới thì dùng link của v0.9.5 (cùng code) |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: 09/02/2027) |
| AutoCAD | 2022–2027 (một bộ cài chung). 2026 dùng bản .NET 8 chung với 2025; 2027 có bản .NET 10 riêng — **2027 chưa thử trên máy thật** |

**Gồm:**

- Khóa key theo máy + quản lý thiết bị qua Google Sheet **"ClaudeCAD – Thiết bị"** (Chờ duyệt / `Active` /
  `Disabled`). Mang **khóa kích hoạt mới đổi ngày 11/11** — các bộ cài build trước đó không dùng chung được.
- Giao diện kiểu AutoCAD (màu / font theo theme palette của AutoCAD, thanh công cụ icon, thu gọn khung chat, icon
  ClaudeCAD trên thanh trạng thái, tiến độ từng bước).
- AutoCAD 2026 / 2027, tự kiểm tra mở rộng (`CLAUDECHATSELFTEST`), sửa lỗi parse của `install.ps1` bản 0.9.3.
- Chi tiết: mục 0.9.5 trong `bo-cai/README.md` tại commit `7f1a278`.

### Cài đặt (bản 11/11)

Theo `bo-cai/README.md` và `docs/checklist-thu-that.md` (phần A) tại commit `7f1a278`.

**Chuẩn bị:** máy Windows 64-bit có AutoCAD bản đầy đủ (không phải LT) 2022–2027. Lấy tệp
`ClaudeCAD-Setup.exe` vào **ổ máy** (không chạy từ ổ mạng / USB): với v0.9.5 bấm link tải trực tiếp; với bản thử
11/11 thì giải nén tệp artifact đã lưu.

1. **Đóng AutoCAD.**
2. Chạy `ClaudeCAD-Setup.exe`. Nếu Windows hiện "Windows protected your PC" → **More info → Run anyway** (bộ cài chưa
   ký số). Không cần quyền admin, không cần cài Node.js hay Claude Code. Nếu báo "The source file is corrupted":
   tải lại vào ổ máy, hoặc tạm tắt phần mềm diệt virus khi cài.
3. **Trang Kích hoạt:** bộ cài hiện **mã máy** `CC-…` và dòng liên hệ chủ plugin; yêu cầu tự gửi cho chủ plugin
   (máy hiện thành dòng **Chờ duyệt** trong Sheet "Thiết bị": https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B → bấm tệp **ClaudeCAD – Thiết bị**). Chọn một trong hai:
   - **(a) Chờ duyệt:** để trống ô key, bấm **Next** → **Yes**, cài tiếp không cần key.
   - **(b) Có key:** dán key do chủ plugin gửi vào ô **Key kích hoạt** rồi bấm **Next**. Key chỉ dùng được trên đúng
     máy có mã đó.
   - Máy đã kích hoạt rồi (cài đè, cập nhật) thì không hỏi lại.
4. **Trang cuối:** giữ ô **Đăng nhập Claude ngay** → **Finish** → trình duyệt mở trang cấp quyền, bấm **đồng ý**
   bằng tài khoản Claude Pro / Max (cửa sổ đen hiện lên và tự đóng; kiểm gói tài khoản ở https://claude.ai/settings/billing). Máy đã đăng nhập sẵn thì ô này không hiện.
   Bỏ qua bước này thì lần đầu mở AutoCAD plugin tự mở trang đăng nhập.
5. **Mở AutoCAD.** Không có cảnh báo "load this plugin?"; khung chat tự mở.
6. **Nếu thấy thẻ 🔒 Kích hoạt** (đã chọn cách (a)): chủ plugin đổi ô **Trạng thái** của máy đó trong Sheet
   "Thiết bị" (https://drive.google.com/drive/search?q=ClaudeCAD%20Thi%E1%BA%BFt%20b%E1%BB%8B) thành `Active` → bấm **Kiểm tra lại** trong khung chat → "Chủ plugin đã duyệt máy này", thẻ **Bắt đầu**
   hiện ra. (Hoặc dán key vào ô key của thẻ 🔒.)
7. Gõ `CC` (hoặc `CLAUDECHAT`, **Ctrl+Shift+Space**) để mở khung chat. Nên gõ `CLAUDECHATSELFTEST` một lần:
   Notepad mở báo cáo, dòng cuối "Tất cả đều đạt."

Ghi chú vận hành:

- Plugin kiểm tra giấy phép mỗi lần mở AutoCAD và ~6 giờ/lần. Chủ plugin đổi `Disabled` → máy bị khóa ở lần kiểm
  tra kế tiếp (mất mạng dùng tối đa 7 ngày); đổi lại `Active` là dùng tiếp, không cần key mới.
- Cài lại Windows / thay mainboard thì mã máy đổi → máy xin duyệt lại như máy mới.
- Cập nhật: chạy đè bộ cài mới; skill đã thêm / sửa, macro, mẫu lệnh, lịch sử chat được giữ nguyên.

### Cài ngầm cho IT (bản 11/11)

- Cài ngầm, không hỏi gì:
  `ClaudeCAD-Setup.exe /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX` — key của **đúng máy đó** (lấy mã máy rồi liên hệ chủ
  plugin). Cài ngầm **không có** trang Kích hoạt: thiếu `/KEY=` thì plugin hỏi key / hiện thẻ 🔒 khi mở AutoCAD
  (chủ plugin duyệt máy trong Sheet là dùng được).
- Mỗi máy vẫn phải **Đăng nhập Claude** một lần (lần đầu mở AutoCAD plugin tự mở trang đăng nhập).
- Cài vào thư mục người dùng: `%AppData%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle` (không cần admin, cài cho
  từng tài khoản Windows).
- Cách khác bằng PowerShell: giải nén `ClaudeCAD-<version>.zip`, đặt `install.ps1` cạnh thư mục `ClaudeCAD.bundle`,
  chạy `powershell -ExecutionPolicy Bypass -File install.ps1` (cách này cũng bị hỏi key trong AutoCAD).

### Gỡ cài đặt (bản 11/11)

- Windows **Settings → Apps → ClaudeCAD for AutoCAD → Uninstall**.
- Gỡ ngầm (IT): `"%AppData%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle\unins000.exe" /VERYSILENT`
  (trình gỡ chuẩn của Inno Setup).
- Bản cài bằng PowerShell: `powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall`.
- Dữ liệu người dùng (lịch sử chat, macro, mẫu lệnh, trạng thái kích hoạt) nằm trong `%LocalAppData%\ClaudeCAD` và
  `%AppData%\ClaudeCAD`, không tự xóa — xóa tay nếu không cần nữa.
- Báo cho chủ plugin để đổi máy đó thành `Disabled` trong Sheet "Thiết bị" nếu ngưng cho dùng hẳn.

---

## Bộ cài 15/11/2026 — tạm hoãn

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ⏸ **Tạm hoãn — không giao client** |
| Ngày build | 15/11/2026 |
| Ngày thử / giao | — / không giao |
| Phiên bản | Như bản 11/11 (0.9.4 trong csproj, tích hợp 0.9.5) + phần BiMat |
| Commit | `76f1cce` |
| Run CI / artifact | Run **43665981360**, artifact id **14142895023** |
| Link tải | ⛔ **Artifact đã xóa 23/12/2026 (dọn dung lượng Actions kho chính) — không còn tải được.** Trước đó: Không có — bản thử trên CI, tạm hoãn, không giao |
| Hạn tải | Đã xóa 23/12/2026 (hạn gốc: chưa ghi (artifact CI thường giữ 90 ngày kể từ ngày build)) |

**Khác bản 11/11:** thêm BiMat và ghi cột "Đã gỡ lúc" vào Sheet "Thiết bị" khi gỡ cài đặt. Phần này được giữ ở nhánh
`claude/device-management` (`53bb1bf`) để làm sau và đang được gỡ khỏi nhánh phát hành — **không dùng bản này**.
Các bước cài giống bản 11/11.

---

## Các bộ cài thử trước 11/11/2026

| Mục | Giá trị |
| --- | --- |
| Trạng thái | ⛔ **Không dùng** |
| Nguồn | Các run CI thử của nhánh gộp, từ run **42993287282** trở về trước — **artifact đã xóa 23/12/2026** |
| Lý do | Mang **khóa kích hoạt cũ** (khóa đổi ngày 11/11): key / duyệt máy từ máy chủ hiện tại không khớp |

Máy nào đã lỡ cài một bản này: cài đè bằng bộ cài 11/11 rồi kích hoạt lại.

---

## v0.9.3 — 09/11/2026 (phát hành chính thức)

| Mục | Giá trị |
| --- | --- |
| Trạng thái | 🔁 **Thay thế** bởi v0.9.5 (18/11/2026); vẫn tải được trên Releases |
| Ngày build / phát hành | 09/11/2026 |
| Phiên bản | 0.9.3 |
| Nguồn | `main`, tag `v0.9.3` @ `47baddb` |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.3/ClaudeCAD-Setup.exe (tải trực tiếp; chỉ dùng khi cần bản cũ) |
| Kiểm tra tệp | 141 265 494 byte · SHA-256 `4B6B9AF1EB83C0251A05989D1D1007ED0BC1D13D6BF974A8F4A88179294D529B` |
| Hạn tải | Không hết hạn |
| AutoCAD | 2022–2025 |

**Khác biệt khi cài so với bản 11/11:**

- **Không có trang Kích hoạt**, không khóa key, không có Sheet "Thiết bị" / thẻ 🔒 — cài xong đăng nhập Claude là dùng.
- Cài 3 bước: chạy `ClaudeCAD-Setup.exe` → trang cuối giữ ô **Đăng nhập Claude ngay** → **Finish** → mở AutoCAD.
- Cài ngầm: `ClaudeCAD-Setup.exe /VERYSILENT` (không có `/KEY=`).
- Chỉ nhận AutoCAD 2022–2025.
- ⚠️ `install.ps1` của bản này có **lỗi parse** (cách cài / gỡ bằng PowerShell không chạy); đã sửa ở bản tích hợp.
  Dùng `ClaudeCAD-Setup.exe` và gỡ qua Windows Settings.
