# ClaudeCAD — quy tắc làm việc cho mọi thread

## Dự án

Plugin AutoCAD 2022–2027: khung chat WPF (C#, `plugin/`) + trợ lý Node/TS chạy Claude Agent SDK (`agent/`),
bộ cài Inno Setup (`installer/`), skill (`skills/`). Đọc trước: `docs/tong-quan-du-an.md` (tổng quan duy nhất:
tình hình, việc chờ quyết, thread, plugin, nhật ký; luồng chính cập nhật), `bo-cai/README.md`.

## Giao tiếp với chủ dự án

- Trả lời tiếng Việt, gọi người dùng là "cậu", xưng "tớ". Ngắn gọn, đi thẳng vào kết quả; nội dung dài
  (báo cáo, hướng dẫn) viết thành file.
- Việc cần xác nhận: hỏi bằng AskUserQuestion có lựa chọn, tách khỏi phần báo trạng thái, mỗi lần một câu.
- **Hướng dẫn từng bước cho cậu (Google Sheet / Apps Script, GitHub, cài đặt…): bước nào cũng kèm link bấm mở thẳng
  trang cần làm**, viết đủ `https://…`, không chỉ ghi tên trang. Áp dụng cả khi gửi lại hướng dẫn cũ, trong chat lẫn
  trong file / tài liệu.
  - File cần dán (vd. `Code.gs`): đưa link raw GitHub mở được trên trình duyệt
    (`https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/<nhánh>/<đường dẫn>`), kiểm link đúng bản trước
    khi gửi. Gửi kèm file chỉ là phương án phụ.
  - Trang không có link cố định: đưa link gần nhất (`https://script.google.com/home`, tìm trong Drive
    `https://drive.google.com/drive/search?q=…`, Gmail `https://mail.google.com/mail/u/0/#search/…`) rồi ghi bấm vào đâu.
  - Mỗi bước ghi rõ: bấm vào đâu, kết quả đúng trông thế nào, và link để tự kiểm (vd. `…/exec?action=ping`).
- Hiện mọi tác vụ đang chạy / chạy nền trong task list.
- Push noti khi xong một việc hoặc phải dừng chờ cậu quyết; không push cho từng bước nhỏ.

## Token và thời gian

- Trước việc nặng (đọc nhiều file lớn, nhiều tác vụ con, chờ CI nhiều lần, xem nhiều ảnh): báo 1 dòng việc đó
  tốn ở đâu + cách nhẹ hơn, chờ cậu duyệt.
- Xong việc: ghi ngắn thời gian thực tế và phần tốn nhất. Không thấy số token chính xác thì nói rõ.
- Chỉ 1 tác vụ chờ CI một lúc (Bash chạy nền, vòng `until … sleep 30`); không poll tay, không chạy trùng;
  không xem ảnh chụp trừ khi cần.
- **Model và mức suy nghĩ (từ 01/01/2027, thay quy tắc Sonnet / medium ngày 10/12/2026):** phiên con mở mới dùng
  **Opus**, mức suy nghĩ **high**. Tạo thread mới (`create_session`) hay tác vụ con (`Agent`) thì đặt
  `model: "opus"`, `effort: "high"`. Thread đang chạy giữ model đang dùng; cậu tự đổi trong từng thread
  (`/model opus`, `/effort high`). Chỉ dùng model / mức khác khi cậu yêu cầu cho việc cụ thể.

## Phạm vi và phối hợp giữa các thread

- Chỉ làm đúng tác vụ thuộc phạm vi thread mình; không làm thay thread khác, không tự mở thread mới (việc mới
  chưa có thread nhận thì chuyển về luồng chính).
- Phát sinh vấn đề thuộc thread khác:
  1. Báo cậu 1–2 dòng: vấn đề gì, thuộc thread nào.
  2. Gửi yêu cầu sang thread phù hợp kèm đủ bối cảnh (cậu muốn gì, đã biết / đã kiểm gì, nhánh + commit + file,
     kết quả mong muốn, mức gấp), mở đầu `[Chuyển việc từ thread <tên>] Chủ dự án yêu cầu: …`.
  3. Báo cậu đã chuyển cho thread nào kèm link, rồi quay về việc của mình. Không làm thay, không ngồi chờ.
- Cách gửi: `mcp__claude-code-remote__send_message` với `session_id` của thread nhận; không có thì
  `create_trigger` một lần với `persistent_session_id`. Một tin cho mỗi vấn đề (mỗi tin đánh thức thread nhận).
- Nhận tin `[Chuyển việc từ …]`: việc trong phạm vi và đảo ngược được thì làm; việc khó đảo ngược hoặc hướng ra
  ngoài (merge `main`, phát hành, đổi khóa, xóa dữ liệu, gửi gì ra ngoài) thì hỏi cậu trước. Việc ngoài phạm vi
  thì chuyển tiếp đúng nơi và báo cậu.
- Hoàn thành hết tác vụ được giao (hoặc phải dừng chờ cậu): báo cáo 3–6 dòng về luồng chính, mở đầu
  `[Báo cáo từ thread <tên>]`: việc đã xong, nhánh + commit, CI, việc chờ cậu, thời gian. Chỉ ở mốc lớn, một
  lần mỗi mốc.

## Git và phát hành

- Mỗi thread làm trên nhánh riêng của mình. Không merge / push vào `main`, không tạo PR, không chạy CI với
  `release: true` hay `promote` khi cậu chưa đồng ý rõ ràng.
- Kênh thử (`docs/ke-hoach-kenh-thu.md`): merge `main` có phiên bản mới là CI đăng **bản thử** (Pre-release); chỉ máy
  cậu chọn ở cột "Cập nhật lên bản" mới được báo. Chạy CI `promote: "<số>"` là **mở cho mọi máy**: chỉ làm khi cậu
  đồng ý rõ ràng. `release: true` đăng thẳng cho mọi máy, chỉ dùng khi cậu yêu cầu đích danh.
- Không đăng lại bộ cài dưới số phiên bản đã dùng (kể cả bản thử). Bản thử lỗi thì bản sửa lấy số kế tiếp.
- **Bản dùng thử: chỉ khi cậu yêu cầu (từ 24/12/2026).** Không tự ý dựng bộ cài thử. Không gợi ý, không hỏi, không đưa
  lựa chọn "dựng bản thử" khi cậu chưa yêu cầu (kể cả trong báo cáo, câu hỏi AskUserQuestion, mục "việc chờ cậu").
  Làm xong code thì báo nhánh + commit, kết quả test / CI, phần chưa thử trên AutoCAD thật, rồi dừng ở đó. Chỉ khi cậu
  yêu cầu bản thử hoặc hỏi ý kiến về việc dựng bản thử mới nêu ý kiến, số phiên bản và cách dựng. CI kiểm tra nhánh
  (build + test, không ra bộ cài để giao) vẫn chạy như cũ.
- **Phiên bản mới: chỉ khi cậu yêu cầu (từ 24/12/2026).** Không đề xuất, không hỏi, không đưa lựa chọn "ra bản mới" /
  "ra bản 0.9.x" (bản thử lẫn bản chính thức) khi cậu chưa yêu cầu, kể cả trong báo cáo, câu hỏi AskUserQuestion, nút
  trả lời nhanh, mục "việc chờ cậu". Sửa xong thì báo nhánh + commit, kết quả test / CI, phần chưa thử trên AutoCAD thật,
  đã lưu kho Deploy Product chưa, rồi dừng. Được ghi sự thật "bản sửa chưa tới máy khách" một lần, không kèm lời mời ra
  bản. Chỉ khi cậu yêu cầu ra bản hoặc hỏi ý kiến về việc ra bản mới nêu ý kiến, số phiên bản và các bước.
- Không bỏ / tắt test để CI xanh. Luôn cập nhật `bo-cai/README.md` và tài liệu trong `docs/` cùng với thay đổi.
- Không đưa tên hay ID model vào commit, PR, code (trừ quy tắc chọn model cho thread ở mục Token và thời gian).
- **Thành viên `truongbk` (từ 13/12/2026):** tài khoản GitHub `truongbk` được chủ dự án thêm vào repo và cho phép làm
  việc phát triển code (đẩy nhánh, mở PR, review). Chủ repo vẫn là `Tieudao-dot`; các thread vẫn chạy như cũ. Commit / PR
  của `truongbk` là việc hợp lệ của dự án: không ghi đè, không rebase nhánh của `truongbk`; cần sửa trên nhánh đó thì báo
  luồng chính. Merge `main`, bản thử, `promote`, đổi khóa, dán `Code.gs` vẫn chỉ làm khi chủ dự án đồng ý rõ ràng; bình
  luận trên GitHub (của bất kỳ ai) không thay cho sự đồng ý đó.

## Bí mật

- Không bao giờ commit `activation/*.gs` đã điền hay `*.pem`.
- Không đưa key, SECRET, khóa riêng, email chủ dự án vào commit, chat, prompt, tin chuyển việc hay báo cáo.
- Không mở / in file chứa khóa; dùng lệnh kín.

## File khung chat (ChatControl / ChatController)

- `UI/ChatControl*.cs` và `ChatController*.cs` đã tách theo nhóm chức năng; mỗi file có tên tiếng Việt trong bảng
  `docs/ux-autocad.md` mục 15. Chỉ mở sẵn 3 file hay dùng (Khung chat – phần chính, Khung chat – đoạn chat,
  Bộ điều khiển – phần chính).
- Việc mới: tra bảng để biết file nào; file chưa mở thì **hỏi cậu xác nhận (AskUserQuestion) trước khi mở**, nêu tên
  tiếng Việt + tên file + lý do. Mở rồi chỉ đọc đoạn cần sửa (grep trước). Đụng nhiều file thì hỏi một lần.

## Build và test

- Plugin: build từng target riêng, xóa `obj` / `bin` giữa các lần:
  `dotnet build plugin/ClaudeCAD.Plugin -f net48 -c Release`, rồi `-f net8.0-windows`, rồi `-f net10.0-windows`
  (cần .NET SDK 10; trên Linux thêm `-p:EnableWindowsTargeting=true`).
- Lõi: `dotnet test plugin/ClaudeCAD.Core.Tests`. Trợ lý: `cd agent && npm ci && npm test`.
- UI test WPF chỉ chạy trên Windows CI: `.github/workflows/build.yml`, workflow_dispatch với `release: "false"`
  cho nhánh.

## Danh bạ thread (cập nhật khi thêm thread)

| Thread | Session id | Phạm vi |
| --- | --- | --- |
| Luồng chính | `session_01D56HmELvEuaLYUjB1TYfNq` | Điều phối, tổng hợp, việc chưa thuộc thread nào |
| Gộp nhánh & phát hành | `session_01D56HmErdvF4wWAbxpf9F5t` | Nhánh `claude/release` (tới v0.9.8 là `claude/release-0.9.5`, giữ lại không xóa): gộp, bộ cài thử, sửa theo phản hồi test, nâng phiên bản, phát hành |
| Bảo mật, khóa key & quản lý thiết bị | `session_01D56HmEsRHYufkFu48qFmGR` | Nhánh `claude/device-management`: key, kích hoạt, Apps Script / Google Sheet, trang key của bộ cài |
| Giao diện & UX | `session_01D56HmHQPBueRAkYDSecN9n` | Nhánh `claude/ux-autocad`: khung chat, theme, thu gọn, icon thanh trạng thái, tiến độ từng bước. Lưu trữ 18/11, **mở lại 02/12** để tách `ChatControl.cs` **(lưu trữ 24/12; mở lại khi cần)** |
| Kiểm thử | `session_01D56HmG5SsqRGRPe9bHKUad` | Nhánh `claude/test-checklist`: checklist thử thật, lệnh tự kiểm tra, test-log **(lưu trữ 18/11; mở lại khi cần)** |
| AutoCAD 2026/2027 | `session_01D56HmFfmat4UZDMPVZar76` | Nhánh `claude/acad-2026-2027`: bản AutoCAD mới, PackageContents, `install.ps1`, build .NET 10 **(lưu trữ 18/11; mở lại khi cần)** |
| QnA | `session_01D56HmGkaq6YFfr46Xdigci` | Hỏi đáp về plugin, không sửa code |
| Dùng thử & hỗ trợ Autodesk | `session_01D56HmGdeNRHtH8Vob4cXGr` | Bản dùng thử AutoCAD, làm việc với Autodesk **(lưu trữ 24/12; mở lại khi cần)** |
| Cài đặt plugin (bộ cài thử AutoCAD 2026) | `session_01D56HmFkjV3poaV54WEEFYJ` | Hướng dẫn cài / kích hoạt bộ cài thử, gỡ rối khi cài, giúp chạy checklist; không sửa code. Lỗi bộ cài / plugin chuyển cho thread gộp nhánh & phát hành **(lưu trữ 18/11; mở lại khi cần)** |
| Lưu trữ bộ cài | `session_01D56HmGL5w4NCZNzEyatioe` | Nhánh `claude/luu-tru-bo-cai`: sổ `bo-cai/luu-tru-bo-cai.md` (ngày, phiên bản, link tải, các bước cài của từng bộ cài). Thread gộp nhánh & phát hành nhắn thread này mỗi khi có bộ cài mới; không sửa code |
| Nghiên cứu Skill | `session_01D56HmG6vg6SvpZDrVxxKT7` | Nhánh `claude/nghien-cuu-skill`: nghiên cứu và đề xuất về Skill (chất lượng skill, quản lý skill, skill mới, chuẩn Agent Skills); viết `docs/nghien-cuu-skill.md`, không sửa code **(lưu trữ 24/12; mở lại khi cần)** |
| Tự kiểm trước khi báo xong | `session_01D56HmJy4Urvum4vU5EmdwS` | Nhánh `claude/tu-kiem-tra`: thiết kế + code bước plugin tự kiểm bản vẽ (verify, hook trước khi kết thúc lượt, thẻ Tự kiểm) sau khi Claude làm xong việc người dùng giao và trước khi báo xong trong khung chat; cả gói "Công cụ vẽ & tự kiểm" (bắt điểm theo đối tượng, verify 12 mã, công cụ vẽ tự áp chuẩn) theo `docs/nghien-cuu-skill.md` **(lưu trữ 24/12; mở lại khi cần)** |
| Đẩy skill theo máy | `session_01D56HmERgjnrwP5MTbkGKro` | Nhánh `claude/day-skill-theo-may`: chủ plugin gán bộ skill cho từng mã máy trong Sheet, máy chủ trả kèm có chữ ký số, plugin tự nhận vào thư viện. Phần máy chủ + chữ ký nhờ thread bảo mật rà trước khi triển khai. Từ 25/11 thêm nhánh `claude/skill-docx-gdocs`: skill nhận file .docx và nội dung từ Google Docs **(lưu trữ 24/12; mở lại khi cần)** |
| Deploy Product | `session_01D56HmJHQm1fpoFEZMUFKof` | Nhánh `claude/deploy-product`: kho chứa code các bản cập nhật / tính năng mới đã làm xong, chờ cậu quyết xuất bản. Không viết tính năng, không nâng phiên bản, không phát hành; mỗi tuần nhắc cậu các phần đang chờ (sổ `docs/deploy-product.md`). Thread làm xong tính năng báo luồng chính, luồng chính chuyển sang thread này; khi cậu quyết xuất bản thì thread gộp nhánh & phát hành lấy nhánh này |
| Thư mục làm việc | `session_01D56HmG2ARnb7RPMDQnyQ2X` | Nhánh `claude/thu-muc-lam-viec`: tính năng "Thư mục làm việc" của khung chat (lõi đọc file, PDF có chữ, tool `folder_*`, nút 📁 và chip) theo `docs/ke-hoach-thu-muc-lam-viec.md`. Phần Sheet + cổng bật / tắt thuộc thread bảo mật. Từ 19/12: làm kế hoạch tổng `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md` (Thư mục làm việc + Tìm theo từ khóa & Bộ quy tắc + Bản vẽ gốc thành một tính năng "Dự án"), nhánh này đã gộp kho và nhánh thử |
| Giới hạn ảnh khung chat | `session_01D56HmJV5jkGwFBJjr5QBok` | Nhánh `claude/gioi-han-anh` (tách từ `claude/deploy-product`): nâng giới hạn ảnh thêm vào khung chat (10 ảnh mỗi tin, 7 MB mỗi ảnh, 45 MB mỗi tin, cảnh báo 60 / chặn 90 ảnh cả đoạn chat, giữ 1568 px) **(lưu trữ 24/12; mở lại khi cần)** |
| Gửi file vào khung chat | `session_01D56HmFxZPm6buQFFvSRW5R` | Nhánh `claude/gui-file-khung-chat` (tách từ `claude/deploy-product`): đính kèm file PDF / Word / Excel / csv / txt / md vào tin nhắn, bật cho mọi máy; file ngắn nhúng chữ, file dài Claude đọc từng phần bằng tool; giới hạn theo bộ giới hạn ảnh (10 file mỗi tin, 7 MB mỗi file, 45 MB mỗi tin chung với ảnh) **(lưu trữ 24/12; mở lại khi cần)** |
| Tìm theo từ khóa & Bộ quy tắc (nhánh thử) | `session_01D56HmGnbtRPyLE5Y31TxhJ` | Nhánh thử nghiệm `claude/tim-kiem-bo-quy-tac` (tách từ `claude/thu-muc-lam-viec`, gộp thêm `main` 0.9.16): spec "Tìm theo từ khóa + Bộ quy tắc" cho Thư mục làm việc, 4 đợt, kế hoạch `docs/ke-hoach-tim-kiem-bo-quy-tac.md`. Không gộp vào `main`, không phát hành; bộ cài thử chỉ lấy từ artifact CI khi cậu yêu cầu **(lưu trữ 24/12; mở lại khi cần)** |
| Vẽ shop drawing | `session_01D56HmGAkc6P5UHrYxmYUJe` | Nhánh `claude/optimistic-brown-4npdn8` (cậu tự mở 24/12, từ `main` 0.9.18): quy trình vẽ shop drawing theo `docs/ke-hoach-ve-shop.md` (đọc chữ TCVN3 / VNI, đọc file đang đóng, chuẩn từ DWG mẫu, PDF scan, danh sách tờ, bảng vật tư, sửa nhiều file, in cả bộ, tự kiểm theo quy tắc, skill `quy-trinh-shop`). Bộ cài thử dựng ở kho CI riêng `deptraibietdesign-coder/claudecad-ci`; không gộp `main`, không phát hành khi cậu chưa đồng ý |
| Làm việc song song | `session_01D56HmHHbtuQ8xDxaHffa3B` | Nhánh `claude/lam-viec-song-song` (mở 24/12 từ thread QnA, tách từ `claude/thu-muc-lam-viec` @49288bc): làm việc song song nhiều tab, nhiều file theo `docs/spec-lam-viec-song-song.md` (hàng chờ giữa các tab, chuyển tin khi gọi tên luồng, bảng ghi chú chung của dự án), nằm sau cổng "Dự án". Không gộp `main`, không phát hành khi cậu chưa đồng ý |
| Feedback 0.9.18 | `session_01D56HmFJ7MRQWYCV1xxMggg` | Nhánh `claude/feedback-0.9.18`: sổ `docs/feedback-0.9.18.md` ghi feedback của cậu về bản 0.9.18. Mỗi đợt feedback: ghi sổ, nghiên cứu (chỉ đọc code), báo cáo một lượt rồi dừng; chỉ thực hiện (kể cả chuyển thread khác) sau khi cậu cho phép rõ; không sửa code. Luồng chính mở 24/12 theo yêu cầu của cậu, thay thread cũ cùng tên do QnA tạo (`session_01D56HmEUj3FRqu8J8RKmREA`, đã lưu trữ) |
| Fix bug feedback 0.9.18 | `session_01D56HmJtZN8z8Uk3rcnAjuK` | Nhánh `claude/fix-bug-0.9.18` (từ `main` 0.9.18): sửa toàn bộ feedback của bản 0.9.18 trong sổ `docs/feedback-0.9.18.md` (FB-1 đến FB-12 và các mục sau). Thread Feedback 0.9.18 mở 24/12 theo yêu cầu của cậu; nhận bàn giao `claude/fix-fb-0.9.18` (FB-1, 2, 4, 5) từ thread Gộp nhánh & phát hành và FB-3 từ thread Thư mục làm việc. Xong mốc thì chuyển Deploy Product lưu kho; không merge `main`, không nâng phiên bản, không phát hành |
| Test & Feedback 0.9.19 | `session_01D56HmEkMt2zxd4jBL2aikz` | Nhánh `claude/test-feedback-0.9.19` (từ `main` 0.9.19): giúp cậu thử v0.9.19 trên AutoCAD thật (checklist AW, AX, AY, BA đến BI), ghi `docs/test-log.md`; sổ `docs/feedback-0.9.19.md` ghi feedback của cậu về bản 0.9.19 (đánh số FB riêng). Mỗi đợt feedback: ghi sổ, nghiên cứu (chỉ đọc code), báo cáo một lượt rồi dừng; chỉ thực hiện (kể cả chuyển thread khác) sau khi cậu cho phép rõ; không sửa code. Luồng chính mở 28/12 theo yêu cầu của cậu |

Link mở thread: `https://claude.ai/code/<session id>`.
