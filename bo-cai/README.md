# Bộ cài ClaudeCAD

## Tải bộ cài (luôn là bản mới nhất)

**[⬇ ClaudeCAD-Setup.exe](https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe)**

- Link này không đổi: mỗi khi plugin có bản mới, link tự trỏ sang bộ cài mới. Không cần đăng nhập GitHub.
- Các bản trước và file khác (`ClaudeCAD-<version>.zip`, `install.ps1`, `latest.json`): [trang phát hành](https://github.com/Tieudao-dot/Agent-to-Autocad/releases).
- File bộ cài không nằm trực tiếp trong thư mục này vì GitHub không nhận file lớn hơn 100 MB trong repo (bộ cài khoảng 140 MB vì kèm sẵn Node.js và Claude Code). CI tự build và đăng bộ cài mỗi khi có phiên bản mới trên `main`.

## Kiểm tra file tải về

Trang [phát hành](https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest) ghi kích thước và mã SHA-256 của `ClaudeCAD-Setup.exe`. Nếu bộ cài báo "The source file is corrupted", mở PowerShell trong thư mục chứa file và chạy `Get-FileHash .\ClaudeCAD-Setup.exe` — mã khác với trang phát hành nghĩa là file tải về bị hỏng: tải lại vào ổ máy (không chạy từ ổ mạng / USB), hoặc tạm tắt phần mềm diệt virus khi cài.

## Cài đặt (4 bước)

1. Tải `ClaudeCAD-Setup.exe` ở link trên.
2. Chạy file. Nếu Windows hiện "Windows protected your PC" → **More info → Run anyway** (bộ cài chưa ký số). Không cần quyền admin, không cần cài Node.js hay Claude Code. Nên đóng AutoCAD trước khi cài.
3. **Kích hoạt:** bộ cài hiện **mã máy** và dòng *"Liên hệ Zalo owner: 0344644415"*; yêu cầu được gửi tự động cho chủ plugin (email + một dòng **Chờ duyệt** trong bảng thiết bị của chủ plugin). Hai cách: **(a)** chờ chủ plugin duyệt — bấm **Next** cài tiếp không cần key, sau khi được duyệt mở AutoCAD là tự dùng được (hoặc bấm **Kiểm tra lại** trong khung chat để dùng ngay); **(b)** nhận **key** qua Zalo, dán vào ô **Key kích hoạt** rồi bấm **Next**. Máy đã kích hoạt rồi (cài đè, cập nhật) thì không hỏi lại.
4. Trang cuối bộ cài: giữ ô **Đăng nhập Claude ngay** rồi bấm **Finish** → trình duyệt mở trang cấp quyền, bấm **đồng ý** bằng tài khoản Claude Pro/Max (một cửa sổ đen hiện lên và tự đóng khi xong). Không cần mở AutoCAD. Máy đã đăng nhập sẵn thì ô này không hiện. Sau đó mở AutoCAD 2022–2027 là dùng được (nếu bỏ qua bước này, lần đầu mở AutoCAD plugin tự mở trang đăng nhập).

Sau khi cài: gõ `CLAUDECHATSELFTEST` để tự kiểm tra (báo cáo ✓/✗ mở trong Notepad). *(Chưa phát hành, nhánh `claude/feedback-0.9.18`: lệnh này chạy thêm 59 mục tự kiểm Thư mục làm việc: đọc file, tìm kiếm, bộ quy tắc, rà soát; dấu – là mục không chạy được trên máy đó.)* Mở khung chat: `CLAUDECHAT`, `CC` hoặc **Ctrl+Shift+Space**.

## Cập nhật

- Khung chat tự kiểm tra bản mới mỗi ngày và báo trong chat. Gõ `CLAUDECHATUPDATE` để tải; bản mới được cài khi đóng AutoCAD.
- Từ plugin 0.9.9, chủ plugin chọn được **bản cho từng máy** và **kiểu thông báo** trong Google Sheet: khung chat có thể hiện thẻ **"Có phiên bản X"** với nút **Tải về** (mở trình duyệt tải bộ cài của đúng bản đó) và **Để sau**, chỉ báo không nút, hoặc không báo gì.
- **Bản thử (từ sau 0.9.12):** bản mới được đăng trước dưới dạng **bản thử** (trên trang Releases có nhãn *Pre-release*).
  Chỉ máy chủ plugin chọn ở cột **Cập nhật lên bản** mới được báo; các máy khác không thấy gì, `CLAUDECHATUPDATE` và link
  `releases/latest/...` vẫn là bản chính thức trước đó. Thử xong, chủ plugin cho **mở cho mọi máy** (cùng bộ cài đã thử,
  không build lại) thì mọi máy mới được báo. Bản thử lỗi thì không mở; bản sửa lấy số kế tiếp. Chi tiết:
  [`docs/ke-hoach-kenh-thu.md`](../docs/ke-hoach-kenh-thu.md).
- Hoặc tải lại `ClaudeCAD-Setup.exe` ở link trên và chạy đè. Skill cậu đã thêm/sửa, macro, mẫu lệnh, lịch sử chat đều được giữ nguyên.
- **Đóng AutoCAD trước khi chạy đè.** Bộ cài tới 0.9.6 nếu gặp AutoCAD đang mở sẽ hiện hộp tiếng Anh *"Setup was unable to automatically close all applications"*: đóng hết cửa sổ AutoCAD (nếu vẫn báo, mở Task Manager và End task `acad.exe`, `node.exe` của ClaudeCAD) rồi bấm **Try again**; đừng bấm *Ignore*. Từ 0.9.7, bộ cài tự nhắc bằng tiếng Việt ("đóng AutoCAD rồi bấm Retry") và tự dừng tiến trình trợ lý còn sót.

## Cài cho nhiều máy

- Cài ngầm, không hỏi gì: `ClaudeCAD-Setup.exe /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX` (key của đúng máy đó; mỗi máy vẫn cần bấm **Đăng nhập Claude** một lần).
- Hoặc bằng PowerShell: giải nén `ClaudeCAD-<version>.zip`, đặt `install.ps1` cạnh thư mục `ClaudeCAD.bundle`, chạy `powershell -ExecutionPolicy Bypass -File install.ps1`.

## Duyệt và quản lý thiết bị (chủ plugin)

- Mỗi máy chạy bộ cài (hoặc mở khung chat khi chưa kích hoạt) tự hiện thành một dòng **Chờ duyệt** trong Google Sheet **"ClaudeCAD – Thiết bị"** của chủ plugin, kèm email **"[ClaudeCAD] Yêu cầu kích hoạt: <tên máy> (<user>)"** có mã máy và **KEY** dự phòng.
- **Cho dùng:** đổi ô **Trạng thái** của dòng đó thành `Active` → lần mở AutoCAD kế tiếp máy đó tự dùng được (hoặc bấm **Kiểm tra lại** để dùng ngay), **không cần key**. Hoặc gửi KEY trong email qua Zalo.
- **Chống spam:** tối đa 30 máy mới mỗi giờ được thêm vào bảng, 10 email mỗi giờ và 40 email mỗi ngày; máy đã `Active` xin lại không gửi email thừa; tên máy gửi lên không chạy được như công thức trong bảng.
- **Không né được lệnh khóa:** link máy chủ nằm sẵn trong plugin (xóa file cấu hình không tắt được kiểm tra); chỉnh lùi đồng hồ máy để kéo dài 7 ngày cũng bị phát hiện.
- ⚠️ **Đừng đổi tên trang "Thiết bị" và đừng đổi chữ tiêu đề cột.** Máy chủ 0.9.9 tìm cột theo tiêu đề nên kéo đổi thứ tự / chèn cột được (thiếu cột hay trang thì máy chủ dừng và email báo); máy chủ cũ hơn đọc cột theo vị trí, nên với nó đừng chèn / đổi thứ tự cột trước cột "Ghi chú". Chia sẻ bảng tính thì chỉ cho quyền **Người xem**: người có quyền sửa xem được khóa bí mật trong Apps Script.
- **Ngưng cho dùng:** đổi thành `Disabled` → máy bị khóa ở lần kiểm tra kế tiếp (plugin kiểm tra mỗi lần mở AutoCAD và mỗi giờ — plugin trước 0.9.9: ~6 giờ/lần; máy cố tình ngắt mạng cũng chỉ dùng thêm tối đa 7 ngày). Đổi lại `Active` là máy dùng tiếp ngay, không cần key mới.
- Cột **Lần cuối dùng** và **Phiên bản** cho biết máy nào còn đang dùng plugin.
- **Thời hạn sử dụng** (máy chủ + plugin 0.9.12): cột **Thời hạn** ▾ `3 / 7 / 15 / 30 ngày / Vĩnh viễn` (trống = vĩnh viễn), đếm từ lúc chọn; chọn lại = gia hạn. Máy chủ tự ghi **Ngày bắt đầu** (sửa tay được), **Hết hạn**, **Còn lại (ngày)**. Khung chat báo trước khi còn 15 / 7 / 3 / 1 ngày; hết hạn thì khóa chat (kể cả mất mạng) tới khi gia hạn. Chi tiết: [`activation/README.md`](../activation/README.md#thời-hạn-sử-dụng-cho-từng-máy-máy-chủ--plugin-0912).
- **Quản lý thiết bị bản 2** (máy chủ + plugin 0.9.9): cột **Cập nhật lên bản** (bản cho riêng một máy), **Kiểu thông báo** (`Không báo` / `Chỉ báo` / `Báo + nút Tải về`, áp cho cả bản mới nhất tự động), **Thông báo** (tin nhắn hiện một lần trong khung chat máy đó), **Đã gỡ lúc**; máy lâu không dùng tự tô vàng (≥ 7 ngày) / đỏ (≥ 30 ngày); trang **Tổng quan** (phiên bản tối thiểu, đếm máy), **Phiên bản**, **Nhật ký**; email tóm tắt thứ Hai 8:00. Cách bật một lần trên Google và chi tiết: [`activation/README.md`](../activation/README.md#quản-lý-thiết-bị-bản-2-máy-chủ--plugin-099).
- Key chỉ dùng được trên đúng máy có mã đó. Cài lại Windows / thay mainboard thì mã máy đổi, máy xin duyệt lại như máy mới.
- Máy không có mạng, cài máy chủ kích hoạt + bảng thiết bị, tạo key bằng tay: [`activation/README.md`](../activation/README.md).

## Khi có lỗi trên máy khác

Người dùng máy đó bấm **⚙ ▸ Gửi báo cáo lỗi** (hoặc nút cùng tên trên thẻ lỗi) → file `ClaudeCAD-baocao-<tên máy>-<ngày giờ>.zip` hiện trên Desktop → gửi file đó cho người hỗ trợ. Nên gõ `CLAUDECHATSELFTEST` trước để báo cáo có kết quả tự kiểm tra mới nhất.

File gồm: thông tin máy / AutoCAD / plugin, trạng thái trợ lý và tài khoản, log 3 ngày gần đây, kết quả tự kiểm tra, log cài đặt. **Không** có lịch sử chat, bản vẽ, ghi chú dự án; API key và token trong log được che.

## Đổi tài khoản AI

**⚙ ▸ Tài khoản AI**: dòng "Đang dùng: …" cho biết tài khoản hiện tại.

- **Đổi tài khoản**: đăng xuất rồi đăng nhập tài khoản Claude khác trên trình duyệt.
- **Đăng xuất**: đăng xuất trên máy này (cả Claude Code nếu máy có dùng).
- **Dùng API key**: dán API key Anthropic (console.anthropic.com, trả theo lượng dùng). Key được lưu mã hóa cho riêng tài khoản Windows đó và được ưu tiên hơn tài khoản Claude; **Xóa key đã lưu** để quay lại tài khoản Claude.

Chỉ dùng được Claude (tài khoản Pro/Max/Team hoặc API key Anthropic); plugin không chạy với ChatGPT hay Gemini.

## Gỡ cài đặt

Windows **Settings → Apps → ClaudeCAD for AutoCAD → Uninstall** (hoặc `install.ps1 -Uninstall`). Từ bộ cài 0.9.9, gỡ xong bộ cài báo về Google Sheet của chủ plugin (cột **Đã gỡ lúc**, chỉ là ghi chú; không có mạng thì bỏ qua, chờ tối đa vài giây). Dữ liệu của cậu (lịch sử chat, macro, mẫu lệnh) nằm trong `%LocalAppData%\ClaudeCAD` và `%AppData%\ClaudeCAD`, xóa tay nếu không cần nữa.

## Thư mục làm việc (đang làm, chưa phát hành)

> **Bộ cài thử 0.9.16.7 (23/12/2026, chỉ artifact CI, không phải bản phát hành; thay 0.9.16.6):** gồm mọi thứ của 0.9.16.6 + FB-15 đợt 2 (khớp đối tượng
> của quy tắc với layer / block) + FB-18 (rà soát thư mục tự đọc tiếp tới hết) + FB-19 (mọi bộ quy tắc của dự án tự bật, nhãn .doc / .dwg) + FB-20 (tự nén
> phiên dài). Trang cài đặt vẫn tiếng Anh. Tải: https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51239809320/artifacts/17624187544 (cần đăng nhập
> tài khoản có quyền repo đó; hết hạn 23/03/2027). Thử theo `docs/checklist-thu-that.md` mục AA–AN và O.

> **Bộ cài thử 0.9.16.6 (22/12/2026, chỉ artifact CI, không phải bản phát hành; thay 0.9.16.5):** gồm mọi thứ của 0.9.16.5 + FB-12 (lịch sử chat đi
> theo bản vẽ) + FB-13 (thêm bộ quy tắc từ file) + FB-14 (popup 2 phần, popup làm xong) + FB-15 đợt 1 (kiểm cả bản vẽ theo quy tắc trước khi báo xong)
> + FB-16 (trang mới không gán máy in, chỉ in khi được yêu cầu). Trang cài đặt vẫn tiếng Anh. Tải:
> https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51067398106/artifacts/17550109054 (cần đăng nhập tài khoản có quyền repo đó; hết hạn
> 22/03/2027). Thử theo `docs/checklist-thu-that.md` mục AA–AK.

> **Bộ cài thử 0.9.16.5 (22/12/2026, chỉ artifact CI, không phải bản phát hành; thay 0.9.16.4):** gồm mọi thứ của 0.9.16.4 + FB-7 (thêm loại file) +
> FB-8 (rà soát mọi file) + FB-9 (cửa sổ lớn ⤢) + FB-10 (popup hỏi) + FB-11 (thông báo tiếng Việt; trang cài đặt vẫn tiếng Anh). Tải:
> https://github.com/truongbk/agent-to-autocad-ci/actions/runs/51013524934/artifacts/17527832376 (cần đăng nhập tài khoản có quyền repo đó; hết hạn
> 22/03/2027). Thử theo `docs/checklist-thu-that.md` mục AA–AE.

> **Bộ cài thử 0.9.16.4 (22/12/2026, chỉ artifact CI, không phải bản phát hành; thay 0.9.16.3):** gồm mọi thứ của 0.9.16.3 + FB-6
> (thứ tự ưu tiên mới, hỏi trước khi vẽ trái quy tắc) + bảo vệ bộ quy tắc trong thư mục dùng chung. Tự bật Thư mục làm việc. Tải ở
> https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50977002152 (mục *Artifacts* → `ClaudeCAD-0.9.16.4`, cần đăng nhập
> tài khoản có quyền repo đó; hết hạn 22/03/2027). Plugin coi 0.9.16.4 như 0.9.16. Thử theo `docs/checklist-thu-that.md` mục Z trước,
> rồi W, X, Y và R, T, U, V.
>
> **Bộ cài thử 0.9.16.3 (21/12/2026, chỉ artifact CI, không phải bản phát hành):** gồm mọi thứ của 0.9.16.2 + cách gọi "CAD",
> khung chat gọn (FB-1/2), bộ quy tắc (FB-3/4/5, mục lục). Tự bật Thư mục làm việc. Tải ở trang
> https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50846225606 (mục *Artifacts* → `ClaudeCAD-0.9.16.3`, cần đăng
> nhập tài khoản có quyền repo đó; hết hạn 21/03/2027). Plugin coi 0.9.16.3 như 0.9.16. Thử theo `docs/checklist-thu-that.md`
> mục R, T, U, V, W, X, Y.
>
> **Bộ cài thử 0.9.16.2 (19/12/2026, chỉ artifact CI, không phải bản phát hành):** dựng từ nhánh này + tự bật Thư mục làm việc
> (`-p:FolderTrialOn=true`). Tải ở trang https://github.com/truongbk/agent-to-autocad-ci/actions/runs/50475408969 (mục
> *Artifacts* → `ClaudeCAD-0.9.16.2`, cần đăng nhập tài khoản có quyền repo đó). Plugin coi 0.9.16.2 như 0.9.16: không bị kéo về
> bản cũ, vẫn nhận 0.9.17 sau này. Thử theo `docs/checklist-thu-that.md` mục R, T, U, V.

Sau bộ cài thử 0.9.16.2 (21/12, chưa có trong bộ cài nào): khung chat gọi phía AI là **CAD** (tài khoản / đăng nhập / hạn mức
vẫn ghi Claude); khung chat gọn hơn: gợi ý bước tiếp và chip mỗi thứ một hàng ngang cuộn được (‹ ›), thanh 📏 quy tắc thành
chip 📏, thanh trên còn 2 dòng, dòng mờ "Đang dùng: skill · quy tắc" ở đầu vùng chat. Thử theo checklist mục W.
Bộ quy tắc (FB-3 + FB-4, 21/12): **lưu trong thư mục dự án**, thư mục **Quy tắc ClaudeCAD** của thư mục đầu tiên (chỗ duy nhất
plugin ghi vào thư mục dự án): `<tên bộ>.quytac.json` + bản xem `.docx` / `.pdf` / `.md`, ghi lại mỗi lần Lưu, dự phòng trong
`%AppData%`; mở bản vẽ mới / máy khác gắn thư mục đó thì tự thấy các bộ quy tắc nhưng không tự áp dụng (chỉ ghi chú); tên bộ trùng
thì báo ngay dưới ô tên; bộ quy tắc thắng skill ở cùng thông số (chiều cao chữ); gợi ý layer theo bảng layer chuẩn; thẻ bản
vẽ gốc báo lệch bộ quy tắc; `CLAUDECHATSELFTEST` có mục bộ quy tắc. Thử theo checklist mục X.
Mục lục tài liệu + bộ quy tắc từ chat (FB-5, 21/12): ô 🔍 Tìm có 🗂 Mục lục (Chương / Mục / Điều / 3.2.1, có trang); CAD có
`folder_outline` để đọc đúng điều khoản và `propose_rule_set` để đề xuất bộ quy tắc từ chat (plugin dò câu gốc + số trong file,
mở bảng duyệt; chỉ áp dụng khi Lưu). Thử theo checklist mục Y.
Có từ bộ cài thử 0.9.16.4 (22/12): (1) bộ quy tắc trong thư mục dùng chung bị máy khác sửa phải xem lại trước khi dùng,
không ghi đè file trùng tên của bạn; (2) FB-6: thứ tự **bộ quy tắc > bản vẽ gốc > câu chat > skill** và thẻ hỏi trước khi vẽ
trái quy tắc / bản vẽ gốc. Thử theo checklist X6e, X6f và mục Z.

Nhánh `claude/thu-muc-lam-viec` (13/12/2026), kế hoạch `docs/ke-hoach-thu-muc-lam-viec.md`; từ 19/12 gộp thêm nhánh thử
"Tìm theo từ khóa & Bộ quy tắc" và đang làm "Bản vẽ gốc" theo `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`. **Mặc định TẮT**
trên mọi máy; chủ plugin bật từng máy (trang Sheet riêng, có chữ ký số). Bộ cài thử cho máy của chủ dự án có thể dựng với
`-p:FolderTrialOn=true` để tự bật (chỉ khi chủ dự án yêu cầu; bộ cài thường không có cờ này). Khi bật:

- Nút **📁** ở hàng nút dưới ô nhập: menu **dự án** (dự án mới, thêm / bỏ thư mục, tối đa 10 thư mục, 🔍 Tìm trong dự án).
  Chip *"📁 tên dự án · N file"* (✕ để bỏ). Nhiều bản vẽ dùng chung một dự án; **đoạn chat mới giữ dự án** (phạm vi tick
  thì bỏ). Đoạn chat cũ đã gắn một thư mục tự thành dự án một thư mục.
- **🔍 Tìm trong dự án:** tìm không dấu / viết tắt / cách nói cùng nghĩa, kết quả theo điều / khoản / trang / dòng Excel,
  bấm để mở file, tick để gửi Claude hoặc *Tạo quy tắc*.
- **Bản vẽ gốc (đang làm, G1 xong):** `.dwg` / `.dxf` trong dự án hiện loại `cad`. *"Đọc file HaTang.dwg"*: Claude lấy hồ sơ
  (đơn vị, phạm vi, layer, chiều cao chữ, block, đường chính) và tọa độ đối tượng, đọc ở nền **chỉ đọc**, không mở lên màn
  hình, không chèn vào bản vẽ đang mở, tối đa 100 MB. `CLAUDECHATSELFTEST` có mục tự kiểm phần này. *"Lấy chuẩn của HaTang.dwg cho dự án, tỷ lệ 1:500"*: thẻ **Chuẩn từ bản vẽ
  gốc** (layer, màu / nét đúng như file, cỡ chữ quy ra mm trên giấy, chỗ lệch với skill); bấm *Dùng làm chuẩn dự án* thì công
  cụ vẽ theo bảng đó (skill vẫn thắng khi khác), hoặc *Thêm cỡ chữ vào bộ quy tắc*. *"Gắn HaTang.dwg làm nền"*: gắn dạng overlay tại 0,0, tự đổi
  đơn vị (mét → mm), layer nền khóa + xám; Claude đọc và bắt điểm vào nét trong nền (`"HaTang|handle"`), Tự kiểm báo phần
  mới nằm ngoài phạm vi nền. File nền không bao giờ bị ghi. Thử theo mục V.
- **Bộ quy tắc:** Claude đề xuất quy tắc từ điều khoản đã tick (kèm nguồn), chủ dự án duyệt trong bảng; quy tắc đo được
  (rộng, dài, bán kính, diện tích, cao chữ…) được kiểm sau lượt vẽ và bằng nút *Kiểm tra bản vẽ*.
- **Chọn phạm vi:** bấm chip *"📁 tên · N file"* mở bảng cây thư mục: tick thư mục con (lấy cả nhánh) hoặc tick từng file
  rồi *Áp dụng*; chip thành *"📁 tên · chọn 3/40 file"*. Claude chỉ thấy và đọc được các file đã tick (plugin chặn file ngoài
  phạm vi). *Cả thư mục* bỏ giới hạn; *Chọn thư mục khác…* đổi thư mục. Phạm vi lưu theo đoạn chat; đoạn chat mới hoặc đổi
  thư mục thì về cả thư mục. Cũng có thể gắn thẳng một thư mục con, hoặc ghi tên file trong tin nhắn để Claude chỉ mở file đó.
- Lần đầu gắn thư mục có câu báo: nội dung file Claude đọc được gửi tới Claude; Claude chỉ đọc, không sửa, không xóa file.
- Claude đọc được: txt, md, csv, docx, xlsx (từng sheet), PDF có chữ (theo trang) và ảnh (png, jpg, bmp, gif, tif). Ảnh
  được thu nhỏ / nén như ảnh đính kèm trong chat (cạnh dài ≤ 1568 px, ~1,3–1,6k token mỗi ảnh), tối đa 5 ảnh mỗi lượt.
  PDF scan báo *"chưa đọc được"*, không đoán nội dung. Mỗi file Claude mở hiện một dòng *"✓ Đọc file — tên file"* trong phần thao tác của lượt.
- Không chọn được: cả ổ đĩa, thư mục Windows, Program Files, ProgramData, AppData, gốc thư mục người dùng / Documents /
  Desktop, thư mục plugin. Không đọc: file ẩn, `.env`, `*.pem`, `*.key`, `*.pfx`, `id_rsa*`, file trên 20 MB, file qua
  liên kết (symlink / junction) ra ngoài thư mục. Tối đa 2.000 file, sâu 12 cấp; tối đa 30 lần đọc lẻ mỗi lượt.
- **Bớt câu hỏi vặt (FB-26, 23/12, chưa phát hành, có trong bản thử 0.9.16.9):** việc nhỏ và vừa CAD tự quyết, ghi ở báo cáo cuối; ⚙ ▸ *Hỏi kỹ* để quay về hỏi nhiều. Xem `docs/spec-muc-do-cau-hoi.md`.
- **Tự động làm (FB-24, 23/12, chưa phát hành, có trong bản thử 0.9.16.9):** ô tick cạnh Gửi; duyệt kế hoạch xong thì CAD không hỏi nữa, kể cả xóa / sửa
  nhiều đối tượng; các điều đã tự quyết liệt kê ở báo cáo cuối. Mặc định tắt. Xem `docs/spec-tu-dong-lam.md`.
- **Cửa sổ lớn ⤢ và popup hỏi (FB-9, FB-10, 22/12, chưa phát hành):** thẻ, bảng, câu trả lời dài mở được trong cửa sổ lớn; CAD phải dừng chờ thì có
  popup hỏi từng câu.
- **Rà soát kỹ (FB-8, 22/12, chưa phát hành):** câu nhờ rà soát / kiểm tra / đọc tài liệu, lập quy tắc thì plugin lần lượt phát nội dung
  MỌI file cho CAD, CAD không được chọn file và không được kết thúc khi còn file. Mỗi lượt đọc tối đa 400.000 ký tự và 15 ảnh; hết mức thì
  dừng, nhắn *"đọc tiếp"* để đọc nốt. Plugin tự hiện bảng: đọc trọn, đọc thiếu, không xem được (kèm lý do), chưa đọc tới, đủ tên file.
- Tính năng tắt: nút 📁 ẩn hẳn; tắt giữa đoạn chat thì nút mất ngay và Claude bị từ chối nếu thử đọc.
- Thư viện đọc PDF: **PdfPig 0.1.16** (giấy phép Apache-2.0). Bộ cài thêm vài DLL `UglyToad.PdfPig*.dll` (và với AutoCAD
  2022–2024 vài DLL `System.Memory`…) cạnh `ClaudeCAD.Plugin.dll`. Thử theo phần R của
  [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md).

## Gửi file vào khung chat (đang làm, chưa phát hành)

Nhánh `claude/gui-file-khung-chat` (16/12/2026, tách từ `claude/deploy-product`), kế hoạch
[`docs/ke-hoach-gui-file-khung-chat.md`](../docs/ke-hoach-gui-file-khung-chat.md). Đính kèm **từng file** vào một tin nhắn
(khác "Thư mục làm việc": gắn cả thư mục cho đoạn chat). **Bật cho mọi máy** như gửi ảnh, không qua ô bật / tắt trên Sheet.

- Nút **📎** cạnh nút ▨ Ảnh, kéo thả vào khung chat, hoặc copy file trong File Explorer rồi Ctrl+V. Chip *"📄 tên · N trang"*
  (PDF) / *"· N sheet"* (Excel) có ✕.
- Đọc được: **.docx, .xlsx, .pdf có chữ, .csv, .txt, .md**; từ FB-7 (22/12, chưa phát hành) thêm .xlsm, .docm, .pptx, .rtf,
  .html và file chữ của phần mềm (.e2k, .s2k, .f2k, .std, .xml…). Chưa đọc: .doc, .xls, PDF có mật khẩu, PDF scan; báo lý do
  ngay khi đính và không gửi đi (scan: gợi ý chụp từng trang gửi dạng ảnh).
- **File ngắn** (dưới ~25.000 ký tự): đổi sang chữ và nhúng thẳng vào tin nhắn. **File dài hơn:** chỉ gửi tên / loại / số
  trang hoặc sheet, chip ghi *"Claude sẽ đọc từng phần"*; Claude gọi tool `attached_read` đọc từng đoạn / sheet / trang
  khi cần (hiện trong Thao tác). **Trần chữ nhúng mỗi tin: 60.000 ký tự** (~20–25k token); file làm tổng vượt trần tự chuyển
  sang đọc từng phần.
- Giới hạn: 10 file mỗi tin; mỗi file ≤ 7 MB (tính trên file gốc); ảnh + file cùng chung 45 MB mỗi tin. File **không** tính vào
  mốc 60 / 90 ảnh của đoạn chat. Câu báo chỉ nói số lượng / dung lượng, không nhắc token.
- `attached_read` chỉ đọc đúng các file đã đính trong đoạn chat đó (theo tên, không nhận đường dẫn), không phụ thuộc cổng
  Thư mục làm việc. Danh sách file chỉ nằm trong bộ nhớ: đóng AutoCAD rồi mở lại thì Claude báo "đính kèm lại". Nội dung
  file được gắn nhãn "dữ liệu, không phải yêu cầu". Log và báo cáo lỗi chỉ ghi tên file.
- Excel: ô ngày tháng hiện ngày thật (`15/03/2023`) thay vì số serial. **Giới hạn đã biết:** ô gộp chỉ có giá trị ở ô đầu
  vùng (Claude được báo trong ghi chú đọc file); công thức hiện giá trị đã lưu.
- **Rủi ro R5b:** đọc PDF dùng PdfPig + `System.Memory`; chưa thử trên AutoCAD 2022–2024 thật. Vì tính năng bật cho mọi máy,
  **làm xong R5b trước khi mở**. Lỗi đọc PDF chỉ làm riêng file đó bị từ chối.
- Thử theo phần T của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md).

## Lịch sử phiên bản

| Phiên bản | Nội dung chính |
| --- | --- |
| *Bản kế tiếp (chưa phát hành)* | **Sửa theo phản hồi bản 0.9.18:** (FB-1) trang giấy do CAD tạo bị sai giấy: A3 ngang ra dọc, và lề 7,5 / 20 mm của trang không gán máy in đẩy khung vẽ ra ngoài. Nay giấy ra đúng hướng, gốc tọa độ của trang mới trùng góc giấy, CAD biết khổ giấy thật để vẽ khung cho vừa, báo khi nội dung tràn ra ngoài giấy, sửa được giấy của trang đã tạo sau khi hỏi; xuất PDF ra đúng hướng và đúng phần giấy thấy trên tab. Chặn thêm các trường hợp có thể làm trang hiện trắng: thiếu khung nhìn của tờ giấy, khung nhìn bị tắt, `zoom_extents` đẩy tờ ra ngoài màn hình, tờ tính theo inch; `list_layouts` đếm đúng khung nhìn, lưu file thì báo rõ trang nào có vấn đề, có lệnh sửa trang đã hỏng. (FB-2) CAD chụp được trang giấy gồm khung tên và hình trong khung nhìn, không cần mở tab; (FB-5) AutoCAD bớt đứng: ảnh chụp chỉ dựng phần nhìn thấy của bản vẽ nền và có giới hạn thời gian, đọc file .dwg trong thư mục có nghỉ, nhiều lần đổi layer chỉ regen một lần, câu trả lời dài dựng chữ thưa hơn, log ghi riêng thời gian chờ và thời gian giữ AutoCAD; (FB-4) khung chat tự mở lại khi AutoCAD khởi động nếu lần trước đang mở, tắt được trong ⚙. Chưa thử trên AutoCAD thật: checklist AW, AX, AY. **Sửa CI (không đổi gì trong plugin):** số phiên bản đã có Release thì CI không đăng lại, dù run sinh ra từ `main`, từ tag hay chạy tay; chỉ `promote` mở được bản thử cho mọi máy. Trước đây tạo Release bản thử bằng tay sẽ sinh một run có thể mở bản đó cho mọi máy. Cách đăng bản thử bằng tay: [`docs/ke-hoach-kenh-thu.md`](../docs/ke-hoach-kenh-thu.md) mục 8.1. **Tìm lại đoạn chat khi bản vẽ đổi tên ngoài AutoCAD:** mở file đã đổi tên, dời chỗ hoặc bản chép thì plugin nhận ra bằng mã nhận dạng trong DWG và hỏi có dùng lại đoạn chat cũ không (không tự gắn). Lệnh `CLAUDECHATHISTORY` liệt kê các đoạn chat gần đây của mọi bản vẽ, đoạn có thể là của bản đang mở đứng trước. Chưa thử trên AutoCAD thật (`docs/checklist-thu-that.md` AF5, AF7–AF9). **Sửa theo lần thử 0.9.18:** số vi phạm quy tắc ghi tách của bản vẽ và trong bản vẽ nền; mở file đã lưu không còn hỏi về đoạn chat Drawing1 không liên quan; bản vẽ chưa lưu không bị ghi chat như file đã lưu; báo cáo rà soát không tính thư mục của plugin, file ẩn, file chứa khóa là "không xem được". Chưa thử trên AutoCAD thật (AF10, AF11, AR10). **Sửa thêm:** (FB-6) kiểm quy tắc sau mỗi lượt không đọc lại bản vẽ nền chưa đổi; (FB-9) lệnh tự kiểm không báo lỗi sai; (FB-10) mở lại file bớt báo nhầm đối tượng "sửa tay" (nguyên nhân chưa xác định chắc). Chưa thử trên AutoCAD thật (checklist BB). Chi tiết: [`docs/sua-loi-0.9.18.md`](../docs/sua-loi-0.9.18.md). |
| **0.9.18** | **(Số 0.9.17 chỉ dùng cho bản ứng viên `rc-0.9.17` ở kho CI riêng, không phát hành; 0.9.18 là bản dựng lại có địa chỉ cập nhật trỏ về kho chính.)** **Tính năng "Dự án" (thư mục làm việc, tìm kiếm, bộ quy tắc, bản vẽ gốc) — mặc định TẮT trên mọi máy:** chủ plugin bật từng máy ở trang "Thư mục làm việc" của Google Sheet (cần `Code.gs` mới); cài đè lên bản thử thì "Dự án" tắt cho tới khi Sheet ghi `Bật`, dữ liệu trong `%AppData%` giữ nguyên. Kèm các phần dưới. **Popup câu hỏi / đã xong tự mở rộng theo nội dung**, phần giải thích được ưu tiên chỗ, có thanh kéo để chia lại. **Bộ cài hiển thị hoàn toàn bằng tiếng Việt (FB-11):** mọi trang, nút, hộp báo của bộ cài và trình gỡ cài đặt dùng file ngôn ngữ riêng `installer/Vietnamese.isl` (tự soạn, không lấy bản cộng đồng), tiếng Việt là ngôn ngữ duy nhất; tên hiển thị khi gỡ cài đặt là "ClaudeCAD cho AutoCAD"; các hộp hỏi (AutoCAD đang mở, thiếu Node.js, chưa nhập key, không thấy AutoCAD) có nút tiếng Việt cố định chứ không theo ngôn ngữ Windows. Test tĩnh `agent/test/installer-vi.test.ts`. Chưa chạy thử trên Windows thật (xem `docs/test-log.md` D-5). **Kiểm tra bản vẽ sâu hơn:** kiểm cả trong block lồng nhau, bản vẽ nền (chỉ báo) và trang in; thêm phép đo khoảng cách giữa đối tượng và mật độ theo diện tích phòng; nhờ CAD in / lưu khi còn vi phạm thì hỏi trước, tự lưu thì lưu ngay rồi báo. **Xóa được dự án** trong menu 📁 (có hỏi lại; file tài liệu và thư mục quy tắc giữ nguyên). **Tìm trong dự án có thêm tab "Theo từ khóa":** tích nhiều từ khóa và cụm từ liên quan có trong tài liệu, xem và bỏ bớt đoạn rồi tạo quy tắc hoặc gửi CAD; tích quá mức thì báo, không tự cắt. **Nhiều đoạn chat (tab) trên một bản vẽ:** ＋ mở đoạn mới mà không mất đoạn cũ; bấm để chuyển, bấm đúp để đổi tên, ✕ để xóa (có hỏi lại); còn nguyên khi mở lại AutoCAD và khi Save As. **Cài đè khi AutoCAD vừa đóng không còn bị chặn nhầm:** bộ cài chỉ tính AutoCAD của chính tài khoản Windows đang cài (AutoCAD của tài khoản khác không còn chặn), tự chờ tới 30 giây cho AutoCAD tắt hẳn (dòng "Đang chờ AutoCAD đóng…"), và hộp báo ghi rõ AutoCAD nào (PID, tài khoản, đường dẫn) với 3 nút **Đóng AutoCAD giúp tôi** / **Thử lại** / **Hủy**. "Đóng AutoCAD giúp tôi" yêu cầu AutoCAD đóng như khi bấm ✕ (AutoCAD tự hỏi lưu bản vẽ); chỉ khi AutoCAD vẫn không đóng sau 60 giây và cậu chọn **Buộc dừng AutoCAD** mới dừng hẳn. Cài ngầm (`/VERYSILENT`) không bao giờ tự tắt AutoCAD. Thử theo `docs/test-log.md` AC-1 … AC-5. **Công tắc bật / tắt "Thư mục làm việc" cho từng máy (phần máy chủ + kiểm tra chữ ký):** chủ plugin bật từng máy ở trang **Thư mục làm việc** trong Google Sheet (mặc định **Tắt**, không thêm cột vào trang Thiết bị); giá trị có chữ ký số (dòng `CCF1`), máy nhận ở lần kiểm tra kế tiếp, khách không tự bật được bằng cách sửa file. Chưa có tác dụng với khách cho tới khi tính năng thư mục của thread "Thư mục làm việc" vào bản phát hành. Cách dán `Code.gs`: [`activation/README.md`](../activation/README.md#bật--tắt-thư-mục-làm-việc-cho-từng-máy-máy-chủ--plugin-0916). |
| **0.9.16** | **Giới hạn ảnh khung chat nâng lên:** 10 ảnh mỗi tin (trước 5), mỗi ảnh ≤ 7 MB (trước 3,5 MB; PNG không vừa thì tự chuyển JPEG giảm chất lượng dần), ≤ 45 MB mỗi tin; cả đoạn chat cảnh báo ở 60 ảnh, chặn ở 90 kèm gợi ý Nén ngay. **Bản sửa CI:** bước Sidecar kiểm mã thoát từng lệnh nên `npm test` fail thì job đỏ thật; test skill đọc `SKILL.md` đổi CRLF thành LF. **3 skill mẫu mới để test lại bản vẽ (nhãn Default):** `test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang` để test lại bản vẽ (nhãn Default):** `test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang`. Vẽ xong, bật skill test cùng skill vẽ tương ứng rồi gõ "test lại bản vẽ": Claude đo lại các đối tượng của việc vừa làm theo chuẩn của skill vẽ (điểm khớp, layer, chữ / Dim theo tỷ lệ, cộng phần riêng từng bộ môn: lỗ cửa và bề dày tường; khoảng cách tuyến và đầu tuyến chạm thiết bị; tim tuyến, lý trình, cao độ, tọa độ mốc), chỉ báo không tự sửa, và luôn gửi báo cáo về khung chat: các phần đã test, phần đạt, lỗi cần sửa kèm handle, phần cần người xem. Muốn sửa thì Claude hỏi trước. |
| **0.9.15** | **Sửa lỗi chọn model trong ⚙:** chọn model trùng với model dự phòng của trợ lý (vd. Sonnet) thì mọi tin nhắn báo thẻ đỏ *"Không khởi tạo được phiên Claude: Fallback model cannot be the same as the main model"* (lỗi có từ 0.9.9). Nay trợ lý tự đổi model dự phòng sang model mặc định, hoặc chạy không có dự phòng nếu hai model trùng nhau; đổi model giữa đoạn chat cũng không còn lỗi. Cách gỡ tạm trên bản cũ: ⚙ ▸ Model chọn *Mặc định* rồi gửi lại. |
| **0.9.14** | **Mỗi lượt chat còn tốn ít token hơn nữa:** mỗi lần gọi, Claude chỉ nhận đầy đủ 31 lệnh hay dùng (đọc bản vẽ, vẽ / sửa cơ bản, tự kiểm, batch, các thẻ); hơn 70 lệnh ít dùng (dim góc / bán kính, hatch, block, layout, xref, style, mảng, tường đôi, nhập file…) chỉ gửi tên, lần đầu cần trong đoạn chat thì Claude tự nạp. Mỗi request từ ~29,4k (0.9.13) xuống ~14,4k token (ước), tức khoảng 1/3 so với 0.9.12. Lần đầu dùng một lệnh ít dùng trong đoạn chat có thể chậm thêm vài giây. Không đổi tên lệnh; macro, skill và bản vẽ cũ không ảnh hưởng. Thử theo phần M của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Bảng chữ theo tỷ lệ in cho skill MEP và hạ tầng:** `ve-mep` (1:50 / 1:100 / 1:200: tiêu đề 5.0 mm, ghi chú tuyến 2.5 mm, tên mạch / nhãn thiết bị 2.0 mm, bảng thiết bị 2.5 mm, chữ kích thước 2.5 mm) và `ve-ha-tang` (1:200 / 1:500 / 1:1000: tiêu đề 5.0 mm, tên tuyến 3.5 mm, lý trình / cao độ / tên mốc / bảng tọa độ 2.5 mm, chữ kích thước 2.5 mm) có bảng chữ như skill kiến trúc. Chữ không ghi chiều cao tự tính theo tỷ lệ in, và Tự kiểm báo chiều cao chữ / dim style sai với cả 3 skill mẫu. Số liệu là khung mặc định, chưa phải chuẩn công ty; câu hỏi thông số trước khi vẽ có thêm dòng chiều cao chữ. **Hỏi Claude về bản cập nhật:** khách hỏi *"có bản mới không"* thì Claude kiểm tra ngay (công cụ `check_updates`) và trả lời đúng như thẻ cập nhật, theo Kiểu thông báo chủ plugin chọn (`Không báo` thì không lộ số bản, không bao giờ đưa link). ⚙ ▸ Trợ giúp ▸ **⟳ Kiểm tra cập nhật** làm cùng việc; máy nhận ngay thay đổi trên Sheet. Tối đa 1 lần mỗi phút. **Skill mẫu mới `kiem-tra-cau-truc-ban-ve` (nhãn Default):** rà soát / audit cấu trúc file DWG-DXF rồi báo cáo (tổng quan, layout và bộ tờ, xref, quét đủ cả file vài trăm layer không tràn dữ liệu, block, style và font, đối tượng lạc, layer 0, lỗi chính tả tên tờ). Skill **chỉ đọc**, không sửa, không purge, không lưu file; mọi thao tác xóa / sửa hàng loạt phải hỏi trước. Giữ nguyên văn bản chủ dự án gửi. Có sẵn trong thư viện, **không tự dùng**: bấm **+** khi cần, hoặc gõ "kiểm tra bản vẽ", "audit", "báo cáo layer". Máy đã cài nhận skill này khi cài bản cập nhật. **Giảm token đợt 4a:** trợ lý thôi gửi hai request phụ ở mỗi lượt (đặt tên phiên, đoán câu tiếp theo); nút gợi ý bước tiếp vẫn có, do Claude tạo. Sửa nhiều chữ cùng một kiểu (ví dụ "đổi tất cả tên phòng thành cao 350") giờ là một lệnh thay vì một lệnh cho mỗi chữ. Lượt chat nhỏ rẻ hơn khoảng 1/3, sửa hàng loạt rẻ hơn khoảng 1/3 (ước). Thử theo phần N của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Nén hội thoại dài:** khi một cuộc chat vượt khoảng 600k token, khung chat hiện một dòng đề nghị kèm nút **Nén ngay**. Bấm nút thì Claude tóm tắt phần cũ (khung chat vẫn hiện đủ lịch sử, thông số đã chọn vẫn giữ); trong lúc nén ô nhập bị khóa; xong báo "Đã nén: …k → …k token". Mỗi lần vượt ngưỡng chỉ hiện một lần. Thử theo phần O của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Kết quả lệnh đọc bản vẽ gọn hơn:** danh sách layer bỏ các thuộc tính đang ở mặc định, danh sách đối tượng mặc định 50 (Claude lấy thêm khi cần) với số làm tròn 0,1, bảng số đối tượng theo layer chỉ liệt kê 30 layer nhiều nhất kèm một dòng tổng phần còn lại, danh sách block gọn hơn. Rà soát file lớn rẻ hơn khoảng 1/3 (ước). Số chính xác vẫn lấy được khi Claude đọc từng đối tượng. Thử theo phần P của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Sửa hàng loạt gọn hơn:** khi sửa / xóa / di chuyển nhiều đối tượng, Claude chỉ nhận lại số đối tượng đã sửa thay vì cả danh sách mã đối tượng nó vừa gửi (khung chat vẫn hiện và link đủ các đối tượng). Sửa 180 chữ rẻ hơn khoảng 3% (ước). **Log đo token:** mỗi lượt chat, log ghi thêm một dòng số (số request, cache, kích thước chữ Claude viết, model / mức suy nghĩ), không ghi nội dung chat, để đo phần suy nghĩ và cache trên máy thật qua ⚙ ▸ Gửi báo cáo lỗi. Thử theo phần Q của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). |
| **0.9.13** | **Mỗi lượt chat tốn ít token hơn:** danh sách lệnh gửi kèm mỗi lần Claude gọi lệnh gọn lại (bỏ phần giải thích lặp lại ở từng lệnh, giải thích một lần trong hướng dẫn của Claude): mỗi request từ ~43,8k xuống ~29,4k token (ước, −33%), nên hạn mức Claude dùng chậm hơn và còn chỗ cho khoảng 20 lệnh mới. Không đổi tên lệnh hay cách dùng; macro, skill và bản vẽ cũ không ảnh hưởng. Thử theo phần L của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Lệnh Disabled có hiệu lực nhanh hơn:** máy đang dùng hỏi lại chủ plugin khi lần kiểm tra trước đã quá 15 phút (trước: mỗi giờ), nên đổi `Disabled` là máy đang chat bị khóa trong vài phút. ⚙ ▸ Hướng dẫn bắt đầu ghi lần kiểm tra gần nhất thành công / thất bại và lý do. Không dán lại được mã miễn kiểm tra cũ sau khi bị khóa. Máy chủ: mã máy có 2 dòng trên Sheet thì dòng nào Disabled là khóa. |
| **0.9.12** | **Thời hạn sử dụng cho từng máy:** chủ plugin chọn `3 / 7 / 15 / 30 ngày / Vĩnh viễn` ở cột **Thời hạn** trong Google Sheet (đếm từ lúc chọn, chọn lại là gia hạn). Khung chat báo trước bằng thẻ ⏳ khi còn 15 / 7 / 3 / 1 ngày (mỗi mốc một lần); hết hạn thì khóa chat với câu *"Hết thời hạn sử dụng… để gia hạn"*, đúng giờ kể cả khi đang mở AutoCAD hay mất mạng; gia hạn trên Sheet là mở lại ở lần kiểm tra kế tiếp. ⚙ hiện số ngày còn lại. |
| **0.9.11** | **3 skill mẫu hỏi thông số trước khi vẽ:** với `ve-kien-truc`, `ve-mep`, `ve-ha-tang`, trước lần vẽ đầu tiên trong đoạn chat Claude gửi một danh sách ngắn các thông số chính (tỷ lệ in, tường, layer, chữ, dim… tùy skill) kèm giá trị mẫu, chờ cậu trả lời "ok" hoặc sửa dòng cần đổi rồi mới vẽ. Thông số đã có trong yêu cầu, thanh Tỷ lệ, Ghi chú dự án hoặc đã xác nhận trong đoạn chat thì không hỏi lại. Máy đã cài nhận bản mẫu mới ở lần mở AutoCAD đầu tiên sau khi cập nhật; nếu cậu từng sửa skill mẫu thì phần sửa nằm ở skill riêng `<tên>-sua`, skill đó không có bước hỏi này. **Tự kiểm theo thông số đã chọn:** cậu đổi cỡ chữ, chữ kích thước hay layer khi trả lời thì Claude ghi lại cho cả đoạn chat (bước *Lưu thông số đã xác nhận*); lệnh vẽ và Tự kiểm dùng số đó thay cho bảng mẫu nên không còn báo lệch "chiều cao chữ" / "dim style" / "layer ngoài chuẩn". Mở lại đoạn chat vẫn còn; Đoạn chat mới thì hỏi lại. Thử theo phần K của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). |
| **0.9.10** | **Bản thay cho 0.9.9, cùng tính năng, số phiên bản mới.** Bản 0.9.9 từng được đăng hai lần cùng số (29/11 và 30/11): máy cài bản ngày 29/11 thiếu phần quản lý thiết bị bản 2 (thẻ "Có phiên bản X" với nút **Tải về**, tin nhắn của chủ plugin) và không được báo cập nhật vì trùng số. Với 0.9.10, mọi máy đang chạy 0.9.9 hay cũ hơn đều được báo cập nhật và nhận đủ tính năng. Kèm hai bản sửa nhỏ: nút **Tải về** chỉ hiện khi bộ cài của bản đó có thật trên trang phát hành (không thì thẻ ghi rõ lý do); `CLAUDECHATUPDATE` luôn đọc lại thông tin bản mới lúc tải nên không báo sai checksum. |
| **0.9.9** | **Thêm lệnh sửa 2D cho Claude:** kéo giãn (STRETCH), cắt đứt (BREAK), nối dài / rút ngắn (LENGTHEN), căn chỉnh theo 1–2 cặp điểm (ALIGN), chép thuộc tính (MATCHPROP), đổi thứ tự hiển thị (DRAWORDER: hatch / wipeout ra sau chữ), dọn nét trùng (OVERKILL). **Hatch bằng điểm bên trong** vùng kín (tự tìm biên như HATCH pick point). **Chọn theo tên block và theo chữ** trong bản vẽ. **Hoàn tác nhiều lượt** ("hoàn tác 3 lượt vừa rồi"), mỗi lượt vẫn là một lần U; không làm khi giữa các lượt cậu đã sửa tay. **Tường đôi nét** theo đường tim, nhiều đoạn một lần, góc và giao chữ T / L / chữ thập tự sạch. **Lưới trục có bong bóng** 1, 2, 3… / A, B, C… theo tỷ lệ in. **Ghi chú thêm:** dim độ dài cung, dấu tâm, dung sai ± cho dim, chữ diện tích tự cập nhật khi sửa hình, đánh số tự động (phòng, cột). **Chia đều / chia theo bước** (DIVIDE / MEASURE) bằng điểm hoặc block. **Group và region** (cộng / trừ / giao vùng, có diện tích). **Nhập file:** bảng tọa độ .csv / .xlsx (đổi trục VN-2000, trừ gốc), ảnh raster, ghép bản vẽ .dwg / .dxf khác. **Tự kiểm thêm 2 lỗi:** nét thẳng chồng lên nhau một phần, đối tượng có cao độ Z khác 0. Thử theo phần J của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **Quản lý thiết bị bản 2:** chủ plugin chọn **bản cập nhật cho từng máy** và **Kiểu thông báo** (`Không báo` / `Chỉ báo` / `Báo + nút Tải về`) trong Google Sheet; khung chat hiện thẻ **"Có phiên bản X"** với nút **Tải về** / **Để sau** (link tải do plugin tự ghép, luôn là trang phát hành của dự án), máy dưới **phiên bản tối thiểu** luôn được nhắc. **Tin nhắn của chủ plugin** tới từng máy, hiện một lần. Plugin hỏi trạng thái **mỗi giờ** (trước ~6 giờ), nên lệnh `Disabled` có hiệu lực nhanh hơn. Gỡ cài đặt báo về Sheet (cột **Đã gỡ lúc**). Mọi thông báo đều có chữ ký số của chủ plugin. |
| **0.9.8** | **Skill từ file Word:** **+ Add skill** nhận `.docx`, tự chuyển sang `SKILL.md` (tiêu đề, danh sách, bảng, đậm / nghiêng; bảng có cột Layer tự thành **Bảng layer chuẩn**), hỏi Tên + Mô tả khi file chưa có phần đầu, báo phần bị bỏ (ảnh, hộp chữ, ô gộp, chú thích). **Xem skill ngay trong danh sách:** nút **⌄** ở mỗi skill mở khung xem nội dung đã định dạng (tiêu đề, danh sách, bảng layer), có thanh cuộn, chỉ xem. **Sửa skill chọn cách mở:** nút **Sửa** có menu **▾** (ứng dụng mặc định / Chọn ứng dụng khác… / Word, nhớ lựa chọn); skill You lưu là ghi đè; skill Default / Admin mở bản sao, lưu xong hỏi Tên + Mô tả để **tạo skill mới** (thay cho việc tự chép sang `<tên>-sua`), bản gốc giữ nguyên; mở bằng Word thì plugin tự chuyển qua lại và kiểm lại bảng layer. **Skill soạn trên Google Docs:** chủ plugin dán link doc vào trang **Skill** của Google Sheet; máy chủ đọc doc bằng tài khoản chủ plugin (doc không cần chia sẻ), phiên bản tự theo giờ sửa doc, ký số rồi đẩy tới máy được gán. Máy khách không tự tải link. Máy chủ phải cập nhật `Code.gs` và cấp thêm quyền xem Drive (xem `activation/README.md`). |
| **0.9.7** | **Cài đè khi AutoCAD đang mở:** bộ cài nhắc bằng tiếng Việt "đóng AutoCAD rồi bấm Retry" thay cho hộp lỗi tiếng Anh của Windows, và tự dừng tiến trình trợ lý của ClaudeCAD còn chạy (không đụng Node.js khác trên máy). |
| **0.9.6** | **Chủ plugin đẩy skill tới từng máy theo mã máy:** hai trang mới trong Google Sheet là **Skill** (nội dung) và **Gán skill** (Mã máy · Tên skill · Thêm / Ẩn / Xóa). Máy được chọn tự nhận skill ở lần kiểm tra trạng thái kế tiếp, không cần gửi file hay cài lại. Gói skill có chữ ký số và chống gửi lại gói cũ. Danh sách Skill có nhãn **Admin** / **Default** / **You**; skill Admin không tự bật; khách bấm **Sửa** trên skill Default / Admin thì plugin chép thành bản riêng `<tên>-sua` (nhãn You), bản gốc giữ nguyên và vẫn nhận cập nhật, đoạn chat đang dùng tự chuyển sang bản sửa (sửa thẳng file gốc ngoài plugin cũng được tách như vậy); trùng tên thì lưu cả hai (`<tên>-admin`). Máy chủ phải cập nhật Apps Script trước khi phát hành (xem `activation/README.md`). **Tự kiểm trước khi báo xong:** vẽ / sửa xong, Claude phải đo lại bản vẽ thật bằng lệnh *Tự kiểm bản vẽ* trước khi báo xong: khe hở ≤ 10 mm ở đầu nét (skill đổi được ngưỡng), nét thừa qua giao điểm, polyline khép mà chưa đóng, đối tượng dài 0 hoặc trùng nhau, cung cửa không chạm, đối tượng trên layer 0, chữ / dim đè nhau, đối tượng lạc xa, thiếu / thừa so với dự kiến; theo bảng của skill: layer ngoài chuẩn, màu / nét gán riêng, chiều cao chữ, dim style. Lỗi an toàn (nối khe hở, đóng polyline, xóa bản trùng) tự sửa ngay, chỉ trên đối tượng của lượt đó, vẫn hoàn tác bằng một lần U. Mọi lỗi khác Claude phải sửa (tối đa 2 vòng); còn lỗi thì liệt kê trong câu trả lời. **Bắt điểm:** Claude vẽ điểm bằng tham chiếu tới đối tượng có sẵn (đầu, giữa, tâm, giao, vuông góc, gần nhất, điểm chèn) thay vì tự tính tọa độ, nên cánh cửa, cung cửa, đầu tuyến khớp đúng. **Áp chuẩn lúc vẽ:** với skill có bảng layer chuẩn, plugin không cho vẽ lên layer 0 / layer ngoài bảng (trừ khi cậu tự nêu tên layer đó), tự tạo layer chuẩn còn thiếu đúng màu / nét / lineweight, chữ không ghi chiều cao lấy theo bảng chữ × tỷ lệ in; thêm skill có bảng sai định dạng thì báo ngay. 3 skill mẫu viết lại theo cách dựng hình bằng offset / trim và bắt điểm. Dưới câu trả lời có thẻ **Tự kiểm ✓ / ✗**, nút **Chọn đối tượng lỗi**. Thử theo phần I của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **3 skill mẫu viết lại** (`ve-kien-truc`, `ve-mep`, `ve-ha-tang`): danh sách chuẩn bị trước khi vẽ, dựng hình bằng offset / trim, bắt buộc tự kiểm sau khi vẽ. **Skill mẫu tự cập nhật:** máy đã cài nhận bản mẫu mới ở lần mở AutoCAD đầu tiên sau khi cập nhật, nếu cậu chưa sửa skill đó; skill cậu đã sửa hoặc tự thêm được giữ nguyên. Mô tả bản phát hành trên GitHub mở đầu bằng link tải trực tiếp. |
| **0.9.5** *(gồm cả phần từng ghi là 0.9.4, chưa từng phát hành riêng; **nâng cấp từ 0.9.3 phải kích hoạt máy**)* | **Khóa bằng key theo máy + quản lý thiết bị:** bộ cài hiện mã máy + "Liên hệ Zalo owner: 0344644415", tự gửi email cho chủ plugin (tên máy, user Windows, mã máy, key) và thêm máy vào Google Sheet **"ClaudeCAD – Thiết bị"** (Chờ duyệt / Active / Disabled, lần cuối dùng, phiên bản). Chủ plugin đổi ô Trạng thái thành `Active` là máy tự kích hoạt (nút **Kiểm tra lại**, không cần key); đổi `Disabled` là máy bị khóa từ xa ở lần kiểm tra kế tiếp (mỗi lần mở AutoCAD và ~6 giờ/lần, câu trả lời có chữ ký số; mất mạng dùng tối đa 7 ngày). Key qua Zalo vẫn dùng được làm dự phòng, vĩnh viễn cho máy đó; cập nhật không hỏi lại; plugin kiểm tra giấy phép mỗi lần mở AutoCAD (chép thư mục / cài bằng .zip cũng bị hỏi key), thẻ **🔒 Kích hoạt** trong khung chat. Kèm 30 bản sửa sau đợt rà soát toàn dự án: xóa/sửa hàng loạt luôn hỏi xác nhận, tự gửi lại không nhầm bản vẽ, macro bo góc đúng đường, Claude chỉ đọc thư mục skill, báo cáo lỗi không lẫn nội dung chat, không vẽ trùng khi lệnh nặng, cuộc chat dài mở nhanh, cài ngầm `/VERYSILENT /KEY=` chạy được. **Skill theo từng đoạn chat:** + Add skill chọn nhiều file cùng lúc (vào thư viện và dùng luôn), danh sách Skill có phần *Đang dùng* (nút −) và *Thư viện* (nút +), chat mới dùng skill của chat gần nhất, bỏ ô Chuẩn. Chạy bền hơn: lỗi plugin không làm AutoCAD đóng đột ngột, khởi động lại trợ lý không sót tiến trình, ⚙ mở nhanh hơn, bộ cài không treo ở trang cuối. **Hỗ trợ AutoCAD 2026 và 2027** (vẫn một bộ cài chung 2022–2027): 2026 dùng chung bản .NET 8 với 2025, 2027 có bản .NET 10 riêng (2027 chưa thử trên AutoCAD thật). **Giao diện theo phong cách AutoCAD:** khung chat lấy màu và font từ chính theme palette của AutoCAD (giống Properties, Layer) thay vì màu tự đặt; đổi Color theme trong AutoCAD thì khung chat đổi ngay. Cỡ chữ theo AutoCAD đến khi cậu tự chọn cỡ. **Lớp vỏ kiểu palette AutoCAD:** góc vuông, tin nhắn dạng khối phẳng, thanh công cụ là hàng icon, mọi nút có tooltip giải thích ngắn; ⚙ thành lưới 2 cột với nhóm thu gọn; thanh **hạn mức** dưới thanh công cụ; thẻ xác nhận in to số đối tượng + nút *Xem trên bản vẽ*; thẻ lỗi gọn. **Gửi thêm ý khi CAD đang làm:** gõ rồi Enter, tin tự gửi khi lượt xong (có nút Bỏ). Dòng "đang làm" có thời gian + số thao tác, **Esc** trong ô nhập để dừng. **Thu gọn khung chat (nút ⌄):** palette co lại chỉ còn ô nhập, Enter gửi nhanh; lượt xong hiện một dòng báo, bấm để mở rộng và xem lại nguyên đoạn chat; khi Claude cần cậu đồng ý thì palette tự mở. **Icon ClaudeCAD trên thanh trạng thái AutoCAD** (góc dưới bên phải): chấm xanh khi CAD đang làm, chấm vàng khi cần cậu xem, bấm để mở khung chat; lượt xong lúc khung chat đóng / tự ẩn thì có bong bóng báo. Hàng nút dưới ô nhập (Chọn đối tượng, Lấy điểm, Ảnh, Chụp) cũng thành icon có tooltip. **Thẻ "Bắt đầu" mới:** 3 bước đánh số (Kích hoạt → Đăng nhập Claude → Thử một yêu cầu mẫu), bước nào xong có ✓, bước cần làm có sẵn nút. **Xem CAD đang làm bước nào:** trong lúc chạy, danh sách bước (✓ xong · ● đang chạy · ⚠ lỗi) mở sẵn ngay trên câu trả lời, xong lượt tự thu gọn. **Tiến độ theo kế hoạch:** bấm *Làm* trên thẻ kế hoạch thì thấy "Bước 3/7: Vẽ tường" với ✓ bước đã xong / ● đang làm / ○ chưa làm, cả khi thu gọn khung chat. **Tự kiểm tra mở rộng:** `CLAUDECHATSELFTEST` kiểm thêm bản plugin có đúng với đời AutoCAD không, đọc theme palette của AutoCAD, style giao diện, icon thanh trạng thái, thu gọn / mở lại không mất tin nhắn, hàng chờ gửi, skill của đoạn chat, và xác nhận bản vẽ đang mở không bị đụng tới. **Checklist thử thật** một lượt ~20 phút: [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). |
| 0.9.3 | **Đăng nhập Claude ngay trong bộ cài** (ô "Đăng nhập Claude ngay" ở trang cuối — trình duyệt mở, bấm đồng ý, không cần mở AutoCAD); lần đầu mở AutoCAD mà chưa đăng nhập thì plugin **tự mở** trang đăng nhập; bộ cài bỏ ~2.200 file `.map` không cần thiết (nhẹ hơn, ít bị diệt virus quét chặn); chữ trong ⚙ và bảng chọn layer không còn bị cắt; trang phát hành ghi kích thước + SHA-256 của bộ cài. |
| 0.9.2 | **Toast** thông báo ngay trong khung chat; **giới hạn sử dụng AI** báo thẳng trong cuộc chat (cảnh báo khi sắp hết, thẻ khi hết với giờ làm mới và nút tự gửi lại); **Gửi báo cáo lỗi** (một file .zip trên Desktop: thông tin máy, log, tự kiểm tra, log cài đặt — không có chat, bản vẽ, API key); bộ cài luôn ghi log cài đặt; mục **Tài khoản AI** trong ⚙: xem đang dùng tài khoản nào, **Đổi tài khoản**, **Đăng xuất**, **Dùng API key** (lưu mã hóa). |
| 0.9.1 | Cài 3 bước: kèm Node.js, nút **Đăng nhập Claude** ngay trong khung chat (không cần cài Claude Code / mở terminal), tự thêm thư mục plugin vào danh sách tin cậy của AutoCAD (hết cảnh báo SECURELOAD), thẻ **Bắt đầu** lần đầu mở AutoCAD, link tải cố định. |
| 0.9.0 | Lệnh `CLAUDECHATSELFTEST`; so biên bản lúc AutoCAD rảnh, lưu phiên bản nhanh, bản vẽ lớn cập nhật dần, macro chạy theo lô; sửa 14 lỗi từ lượt soát code thứ ba. |
| 0.8.0 | Chọn layer rồi chat chỉnh sửa: layer của vùng chọn (bỏ tick, → Cả layer), nút **Layer**. |
| 0.7.0 | Claude biết phần cậu sửa tay (kể cả lần mở sau / máy khác); lịch sử phiên bản 30 phút một lần, giữ 10 bản, mở tab chỉ xem. |
| 0.6.0 | Claude tự nhìn bản vẽ, nút Chụp, gợi ý bước tiếp theo, macro, lưu mẫu lệnh, tạo skill từ cuộc chat, Chỉ xem, ghi chú dự án, gõ `@`, phím tắt, thẻ kế hoạch, bảng Thay đổi. |
| 0.5.0 | **+ Add skill** và quản lý skill trên khung chat. |
| 0.4.0 | Khung chat 20 tính năng (chọn đối tượng/điểm, ảnh, Excel, mẫu `/`, lịch sử theo bản vẽ, hoàn tác lượt, …). |
| 0.3.0 | AutoCAD 2022–2025, bộ cài, cập nhật tự động. |

Chi tiết từng tính năng: [`docs/palette-features.md`](../docs/palette-features.md). Danh sách cần thử trên AutoCAD thật: [`docs/test-log.md`](../docs/test-log.md).

**Tải bộ cài thử từ GitHub Actions (CI):** mỗi lượt CI Windows có 2 artifact. `BoCai-ClaudeCAD-Setup-<số bản>.exe` là bộ cài, tải về là file .exe chạy thẳng (SHA-256 in ở dòng "Installer:" trong log và phần tóm tắt của lượt chạy). `ClaudeCAD-<số bản>` là một file zip ~340 MB gói đủ zip cập nhật, bộ cài, `latest.json`, `install.ps1`: phải giải nén, chạy thẳng file zip này sẽ báo "This app can't run on your PC". Phát hành trên Releases không đổi.

Sổ lưu trữ các bộ cài đã build (nguồn, link, hạn tải, trạng thái, cách cài từng bản): [`bo-cai/luu-tru-bo-cai.md`](luu-tru-bo-cai.md).

## Giới hạn ảnh khung chat (phát hành trong 0.9.16)

Nhánh `claude/gioi-han-anh` (15/12/2026, tách từ `claude/deploy-product`). Mức chủ dự án chốt:

- **10 ảnh mỗi tin** (trước 5). Ảnh thứ 11 bị từ chối: *"Tối đa 10 ảnh mỗi tin nhắn."*
- **Mỗi ảnh ≤ 7 MB dữ liệu** (trước 3,5 MB). File gốc lớn bao nhiêu cũng nhận: plugin thu nhỏ về cạnh dài 1568 px (giữ
  nguyên), PNG nếu ≤ 7 MB, không thì JPEG 85, vẫn quá thì giảm chất lượng dần (70 / 55 / 40 / 25 / 10) thay vì báo lỗi.
- **Tổng dữ liệu ảnh mỗi tin ≤ 45 MB** (= 60 triệu ký tự base64, dưới trần 64 Mi ký tự mỗi dòng của đường IPC).
- **Cả đoạn chat:** cảnh báo khi chạm 60 ảnh, chặn ở 90, kèm nút **Nén ngay**. Đếm cả ảnh các lượt trước, ảnh
  `capture_view` của Tự kiểm và ảnh `folder_read` khi có tính năng Thư mục làm việc (chưa nằm trong bản này); lưu cùng đoạn chat; về 0 sau Nén ngay hoặc
  Đoạn chat mới. Không có dòng nhắc token (chủ dự án chọn chỉ báo ngưỡng số lượng / dung lượng).
- Từ 4 ảnh trong một tin, chip ảnh chỉ còn ảnh thu nhỏ + ✕ (kích thước trong tooltip) để 10 chip vừa 2–3 hàng.
- Đã đo (15/12, máy chủ giả): bộ Claude Code đi kèm SDK tự nén lại ảnh trước khi gửi (PNG lớn hơn ~0,3 MB thành JPEG
  ~0,3–0,7 MB), nên 90 ảnh trong lịch sử ≈ 60 MB, dưới trần 128 MB mỗi request; plugin không có đường Amazon Bedrock.
- Thử theo phần S của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md).
