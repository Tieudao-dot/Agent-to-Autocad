# Deploy Product — kho code chờ phát hành

Nhánh `claude/deploy-product` gom code các bản cập nhật / tính năng mà các thread đã làm xong, CI xanh, **chưa lên
phiên bản mới**. Khi chủ dự án quyết xuất bản, thread Gộp nhánh & phát hành lấy nhánh này để nâng số phiên bản và
phát hành.

- Nền: `main` @3289957 (thêm 1 commit chỉ sửa `CLAUDE.md` sau @b5eb90a; bản chính thức **0.9.18**, mở cho mọi máy 24/12/2026: chủ dự án yêu cầu và tự sửa Release bằng tay, `releases/latest` = v0.9.18, tag `v0.9.18` @3a56282; 3 commit sau tag chỉ sửa CI / tài liệu kênh thử). **Chưa thử trên AutoCAD thật; "Dự án" (Thư mục làm việc) mặc định tắt; kho riêng tư nên bộ cài giao tệp tay.** Trước đó `main` @bcad2ce (bản chính thức **0.9.16**, 16/12/2026 — promote run 49710076853; trước đó **0.9.15**, 08/12/2026 — sửa lỗi chọn model trùng model dự phòng; trước đó 0.9.14 mở cho mọi máy 08/12, bản thử run 47994255114, `promote` run 47995515273).
- Nhánh kho hiện có **2 phần chờ chủ dự án yêu cầu**: bản sửa lỗi treo (`claude/fix-sidecar-deadlock` @0589984) và bản sửa phản hồi 0.9.18 FB-1 … FB-29, trừ FB-19 chưa làm (`claude/fix-bug-0.9.18` @0a9ba70). Kho = `main` @3289957 + 2 phần này + sổ.
- Sau 08/12 kho đã gộp `main` @9a5e6b7 (0.9.14) và **revert lại cái revert bộ cài** (@9277e3e), nên kho = `main` +
  phần 5. Lần sau gộp kho vào nhánh phát hành thì phần bộ cài không bị mất im lặng nữa — đây là bẫy: nhánh build
  mang commit revert phần 5 lên `main`, nên nếu không revert lại thì mọi lần gộp `main` sẽ gỡ phần 5 đi.
- **Quyết định của chủ dự án 24/12/2026 ("Chờ gom feedback", chọn ở luồng chính):** bản vá lỗi treo không xuất bản riêng; kho gom thêm các bản sửa feedback 0.9.18: FB-1, FB-2, FB-4, FB-5 (thread Gộp nhánh & phát hành) và FB-3 (thread Thư mục làm việc); sổ feedback: `docs/feedback-0.9.18.md` trên nhánh `claude/feedback-0.9.18`. Các phần trong kho **chờ chủ dự án yêu cầu**: không nâng phiên bản, không merge `main`.
- **Dặn của chủ dự án 24/12/2026 (nguyên văn): "không ra bản thử vội. khi nào tớ yêu cầu mới đề xuất ra version mới".** Thread này không dựng, không gợi ý bản thử; không đề xuất, không hỏi, không đưa lựa chọn ra bản mới (bản thử lẫn chính thức) trong báo cáo, câu hỏi hay lời nhắc. Lời nhắc hằng tuần chỉ liệt kê phần đang chờ (tên, nhánh, commit, đã kiểm gì). Chỉ nêu ý kiến, số phiên bản, các bước khi cậu ấy yêu cầu hoặc hỏi.
- Số phiên bản trên nhánh: không đổi so với `main`.
- Cập nhật sổ lần cuối: 25/12/2026 (nhận bản FB đợt 3).

## Đang chờ phát hành

| Ngày nhận | Tính năng (cho người dùng) | Nhánh @ commit gốc | CI | Thử AutoCAD thật | Rủi ro / lưu ý | Bước thử thật |
| --- | --- | --- | --- | --- | --- | --- |

| 24/12/2026 | **Sửa lỗi AutoCAD có thể treo khi thoát, hoặc khi dừng / khởi động lại trợ lý.** Lỗi có từ 0.9.1 và đang có trong 0.9.18: hai phần của plugin chờ khóa của nhau. Người dùng không thấy gì mới, chỉ hết treo. | `claude/fix-sidecar-deadlock` @0589984 (2 commit: `81c4391` sửa + test + tài liệu, `0589984` test có hạn giờ; tách từ `main` @3289957; bản sửa gốc `d14e1fd` trên `claude/lam-viec-song-song`, cùng nội dung) | **Chưa có CI Windows đầy đủ trên repo chính** (bị chặn thanh toán). Thread nguồn báo: Linux lõi 890/890, trợ lý 431 đạt / 0 fail / 12 bỏ qua, build 3 target 0 lỗi; Windows ở repo CI riêng (chỉ test, run 51565629735 của `truongbk/agent-to-autocad-ci`): code cũ treo trên .NET Framework 4.8 / .NET 8 / .NET 10, bản sửa không treo. Tớ chỉ tự chạy được trợ lý trên Linux sau gộp: 443 test = 431 đạt / 0 fail / 12 bỏ qua; số lõi và Windows là theo báo, tớ không đọc được log repo riêng. Test UI chưa chạy cho nhánh này. | **Chưa** (D-6) | **Thấp về phạm vi, cao về giá trị.** Sửa 1 dòng trong `Sidecar/SidecarManager.cs` (sự kiện `Exited` chạy `OnExited` qua `Task.Run` để không giữ khóa của `Process`), kèm test chống tái phát `SidecarManagerTests.cs`. Rủi ro còn lại: `OnExited` nay chạy trên luồng khác nên thứ tự so với `Stop()` có thể đổi; chưa thử trên AutoCAD thật. Thread phát hành đề nghị đưa vào bản sửa gần nhất khi chủ dự án quyết xuất bản. | D-6 trong [`test-log.md`](test-log.md) |
| 25/12/2026 | **Bản sửa theo phản hồi 0.9.18: FB-1 đến FB-29** (bản đợt 3, thay bản đợt 2 @fb8566f trong kho). Đợt 1: tờ layout trắng + lệnh `repair_layouts` (FB-1), `capture_view` chụp trang giấy (FB-2), bản vẽ đổi tên vẫn tìm lại đoạn chat (FB-3), khung chat tự mở lại (FB-4), AutoCAD bớt đứng (FB-5), FB-6 … FB-12. Đợt 2: FB-13, 14, 15, 16, 17, 18, 20, 21, 22, 23, 26, 27, 28, 29 và vá lại FB-6. Đợt 3: hoàn thiện FB-1, 9, 10, 13, 15, 16, 25, 26. **FB-24 không đổi code** (chỉ tài liệu). **FB-19 (token mỗi tin tăng dần) CHƯA làm.** Chi tiết từng mục: sổ `docs/sua-loi-0.9.18.md`. | `claude/fix-bug-0.9.18` @0a9ba70 (code @f332ffc, commit sau chỉ tài liệu; từ `main` @3289957) | **Chưa có CI trên repo chính** (bị chặn). Theo báo (repo CI riêng): run 51697837167 @f332ffc xanh, lõi 954/954, UI 105/105, trợ lý 433 đạt / 0 fail / 12 bỏ qua; run 51697837113 = @f332ffc + bản vá treo, xanh, lõi 957/957, UI 105/105. **Tớ tự kiểm:** code @0a9ba70 = @f332ffc; code kho sau gộp đúng bằng @f332ffc + 3 file của bản vá treo (trùng tổ hợp của run 51697837113); trợ lý trên Linux 445 = 433 đạt / 0 fail / 12 bỏ qua; `version` vẫn 0.9.18. Tớ không đọc được log hai run kia. | **Chưa thử gì trên AutoCAD thật** | **Trung bình–cao.** Đụng rộng, nhiều mục sửa một lúc. **Chờ AutoCAD thật mới kết luận được** (theo thread nguồn): FB-1 (trang trắng), FB-9 (mục "Drawing1"), FB-10 (137 đối tượng "sửa tay"), FB-13 (in theo trang và 28 giây mỗi lần in), FB-26 (tô hatch). Không đụng `installer/`, `activation/`. | AF, AR, AW, AX, AY, BA, BB, BC, BD trong [`checklist-thu-that.md`](checklist-thu-that.md); sổ [`sua-loi-0.9.18.md`](sua-loi-0.9.18.md) |
CI Windows của cả nhánh sau khi gộp: xanh, run 49716282742 (@589b8c9, kho = `main` 0.9.16 + phần bộ cài + Thư mục làm việc + gửi file; số test thật: trợ lý 351 đạt / 0 fail / 12 bỏ qua, lõi 487/487, UI 43/43). Lần trước: 49697975771 (@e49719e, kho = `main` 0.9.15 + phần bộ cài + Thư mục làm việc kèm chọn phạm vi đọc + giới hạn ảnh + 3 skill test lại + gửi file vào khung chat + bản sửa CI/CRLF); số test thật trong log: trợ lý 363 = 351 đạt / 0 fail / 12 bỏ qua, lõi 487/487, UI 43/43. Lần trước: 49695342138 (còn 3 fail CRLF), 49690867539, 49451959304, 49448760775, 49094994310, 49087419440, 49086179150, 48451281035, 47996261625, 47977855624, 47842408628, 47824221985, 47805883454, 47743225518, 47278565024, 47030056403.

- **Đã phát hành 08/12/2026:** thread Gộp nhánh & phát hành nâng số từ nhánh này → `claude/release` @329dc06
  (lõi 366, trợ lý 293 + 3 skip, CI run 47993156026) → PR #20 → `main` @9a5e6b7 → bản thử run 47994255114 →
  `promote` run 47995515273. `releases/latest` = v0.9.14, `latest.json` = 0.9.14. Bộ cài:
  https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/ClaudeCAD-Setup.exe
  (141.553.387 byte, SHA-256 `74C03FA61580D5483935B5E702EAA4AD88B5384CA622536809EEBFE48D4151EC`).
  Việc thử thật vẫn chưa làm: checklist phần M, N, O, P, Q, I14 / I15, K-34 và skill audit trên file DWG nhiều layer.

## Vấn đề đã biết

**(Đã sửa và đã phát hành trong 0.9.16, 16/12/2026: từ `main` 0.9.16, CI Windows bắt được lỗi `npm test` thật.)** Bước `npm test` trên CI Windows
không làm job đỏ khi test fail, và 3 test skill fail vì CRLF. Phát hiện 16/12/2026 (thread "Gửi file vào khung chat" báo, thread
này kiểm lại ở log CI). Khi ghi kết quả test, lấy số từ dòng `# pass / # fail / # skipped` trong log, không dựa vào màu của bước.

- **Triệu chứng (trước khi sửa):** job `windows` xanh nhưng log có `# fail 3`: test `the layer table keeps the machine-readable format`
  của `ve-kien-truc`, `ve-mep`, `ve-ha-tang` (`agent/test/skills.test.ts`). File skill checkout trên Windows có CRLF, test tách dòng
  bằng `'\n'` nên dòng bảng còn `\r` cuối. Shell mặc định `pwsh` không dừng khi `npm test` trả mã lỗi trong khối `run:` nhiều dòng.
  Có ở mọi run Windows từ 47030056403 (03/12) tới 49695342138, nên không do phần nào đang chờ gây ra.
- **Bản sửa (nhánh `claude/gui-file-khung-chat`, thread "Gửi file vào khung chat", chủ dự án chọn 16/12):** `da5b625` — bước Sidecar của
  `build.yml` kiểm `$LASTEXITCODE` sau từng lệnh `npm ci` / `npm test` / `npm run build`; `2010e7e` — `skills.test.ts` đổi CRLF thành LF
  khi đọc `SKILL.md` (3 chỗ, bộ đọc lúc chạy cũng làm vậy). Không nới kiểm tra, không skip, không `.gitattributes`. Đã gộp vào kho (merge
  commit ngay sau @11889d9). Nhánh nguồn: run 49695224772 @da5b625 **đỏ đúng bước Sidecar** (bước CI đã bắt được lỗi), run 49696075716 @2010e7e
  xanh, 351 đạt / 0 fail / 12 bỏ qua.
- **Còn lại:** không còn. "CI xanh" của `main` từ 0.9.16 là CI bắt lỗi thật; các lần "CI xanh" của `main` và kho trước 16/12 chỉ nghĩa là job xanh.

## LƯU ĐỂ NGHIÊN CỨU, chưa quyết xuất bản: Tìm theo từ khóa & Bộ quy tắc (nhánh thử)

**Cập nhật 24/12/2026: mục này đã có kết quả.** Chủ dự án quyết đẩy (19/12 duyệt kế hoạch tổng, 23/12 "Lưu và đẩy main"); tính năng nằm trong 0.9.18 (mở cho mọi máy 24/12), cờ `FolderTrialOn` mặc định `false`. Phần dưới giữ lại làm hồ sơ. Các nhánh bản chụp `claude/deploy-product-tim-kiem`, `claude/deploy-product-build1`, `claude/deploy-product-build2` **chưa xóa**: chủ dự án chưa đồng ý.

**Không nằm trong 3 phần đang chờ ở trên** và **không gộp vào dòng chính của kho**. Chủ dự án (18/12/2026): "lưu lại … cho tớ để nghiên cứu xem có nên đẩy không".
Theo lời dặn 17/12, thread này không hỏi cậu ấy về mục này; chỉ lưu và ghi sổ. Quyết định xuất bản (hay không) là của cậu ấy.

- **Cập nhật 19/12/2026 (theo báo của thread Thư mục làm việc, tớ đã kiểm ở git):** chủ dự án duyệt kế hoạch tổng `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md` (trên nhánh `claude/thu-muc-lam-viec`): Thư mục làm việc + Tìm theo từ khóa & Bộ quy tắc + Bản vẽ gốc là **một tính năng**. Nhánh `claude/thu-muc-lam-viec` @306a0eb (code @48c821e) đã gộp kho @7eb5a4c và nhánh thử @968b9c2, giải 7 xung đột; `FolderTrialOn` mặc định tắt, số phiên bản về 0.9.16, `installer/` và `activation/` giống hệt kho; kho là tổ tiên nên **gộp xuôi được** (25 commit). Tiếp 19/12: nhánh lên @e2f0b44, thread báo xong G0–G4 (thêm phần Bản vẽ gốc), CI repo riêng run 50467833870 xanh; vẫn chứa kho, cờ thử tắt, 0.9.16, `installer/` + `activation/` không đổi. **Chưa gộp vào kho:** chưa ai yêu cầu, và chủ dự án dặn 17/12 để yên. CI của bản này chạy ở repo riêng `truongbk/agent-to-autocad-ci` (run 50462155377, thread báo lõi 521/521, UI 50/50, trợ lý 358; tớ không đọc được log repo đó) vì CI repo chính đang bị GitHub chặn do thanh toán (run 19/12 trên repo chính = failure). Khi gộp vào kho, tớ không chạy được CI ở repo chính cho tới khi việc đó được gỡ.
- **Bản chụp nguyên trạng:** nhánh `claude/deploy-product-tim-kiem` trỏ đúng `claude/tim-kiem-bo-quy-tac` @968b9c2 (thread `session_01D56HmGnbtRPyLE5Y31TxhJ`).
  Code cuối @bec8224, hai commit sau (`602f654`, `968b9c2`) chỉ là tài liệu. Không sửa code nên không chạy CI mới. Kế hoạch đầy đủ:
  [`ke-hoach-tim-kiem-bo-quy-tac.md`](ke-hoach-tim-kiem-bo-quy-tac.md) (chỉ có trên nhánh bản chụp; mục 7 = sửa theo rà code, mục 8 = bộ cài thử).
- **Làm được gì cho người dùng:**
  - **Tìm theo từ khóa trong tài liệu dự án**, 3 lớp, và **dự án nhiều thư mục** (không còn một thư mục theo đoạn chat); chỉ mục chữ thuần lập nền, lưu ở `%LOCALAPPDATA%\ClaudeCAD\index`.
  - **Bộ quy tắc** từ tài liệu + **kiểm bản vẽ theo quy tắc** (khớp layer, vẽ theo quy tắc, thanh bộ quy tắc, kiểm sau mỗi lượt vẽ).
  - **Lời hỏi một lần của Claude ngoài đoạn chat** (cách nói cùng nghĩa, đề xuất quy tắc).
  - Hai cửa sổ mới: tìm (`FolderSearchWindow`) và rà quy tắc (`RuleReviewWindow`).
- **Quy mô (đo lại bằng git, phần RIÊNG của tính năng, đã trừ nội dung `main` 0.9.16):** 40 file, +5.326 / −115 dòng; riêng code 33 file +4.923 / −108; 6 file test +976;
  16 commit riêng (không merge); 34 commit hơn `main`, 17 commit hơn kho @4c5d821. File code mới: `Core/FolderIndex.cs`, `WorkProject.cs`, `RuleSet.cs`, `RuleCheck.cs`,
  `TextMatch.cs`, `ChatController.Rules.cs`, `UI/FolderSearchWindow.cs`, `UI/RuleReviewWindow.cs`, `agent/src/agent/ask.ts` và test đi kèm.
- **Test (đọc từ log CI run 49802237394 @bec8224, `release: "false"`, job xanh):** trợ lý 341 test = 329 đạt / 0 fail / 12 bỏ qua; lõi .NET 475/475; UI 44/44. Bộ cài thử **0.9.16.1** là
  artifact của run này (không Release, không tag): `ClaudeCAD-Setup.exe` 143.062.487 byte, SHA-256 `08dd893b84721dd94ca93a8f19fad1377a1d836b9e02678794a26753e9a2e6de`,
  https://github.com/Tieudao-dot/Agent-to-Autocad/actions/runs/49802237394 (artifact tự hết hạn khoảng 16/03/2027).
- **Phụ thuộc:** tách từ `claude/thu-muc-lam-viec` @02ccccf (đã gộp `main` 0.9.16), dùng chung cổng `FolderGate`. Phải đi **sau hoặc cùng "Thư mục làm việc"**; không build riêng được.
  Với "gửi file vào khung chat" thì độc lập về tính năng nhưng cùng đụng khung chat và `FolderReader`.
- **Việc phải làm nếu quyết đẩy:**
  1. Bỏ cờ build `FolderTrialOn` (`ClaudeCAD.Plugin.csproj` → `FOLDER_TRIAL_ON`, mặc định BẬT trên nhánh này, ghi rõ trong csproj là **không bao giờ đưa về `main`**) và đưa cổng về công tắc bật / tắt theo Sheet.
  2. Đưa số phiên bản về số chính thức: `0.9.16.1` đang ở 8 file (`agent/package.json` + lock, `agent/src/index.ts`, `bo-cai/README.md`, `bundle/PackageContents.xml`, `installer/ClaudeCAD.iss`,
     `ClaudeCAD.Plugin.csproj`, test `TrialVersionTests.cs`).
  3. Giải xung đột khi gộp vào kho (tớ thử bằng `git merge-tree` theo báo của luồng chính, chưa ghi gì): `docs/checklist-thu-that.md`, `docs/test-log.md`, `ClaudeCAD.Core.Tests.csproj`,
     `ChatController.Folder.cs`; cần xem thêm `ChatController.Sending.cs`, `Core/FolderReader.cs`, `UI/ChatControl.cs`.
  4. Chạy lại CI trên bản gộp, cập nhật README / hướng dẫn, và nhắc cậu ấy **gửi file tài liệu / bản vẽ thật** (câu e của kế hoạch) trước khi xuất bản.
- **Rủi ro và phần chưa biết:** chưa thử AutoCAD thật (mục S1–S16 của checklist + gõ tiếng Việt trong hai cửa sổ mới, B14); mới thử bằng file tự tạo, chưa có tài liệu / bản vẽ thật nên cách cắt điều khoản
  và dò hành lang chưa kiểm chứng; phần code viết rất nhanh so với ước lượng 53–75 giờ của kế hoạch nên nên đọc kỹ trước khi tin; "rộng" của cửa / block hình chữ L là gần đúng; mở PDF đúng trang chưa làm;
  chưa dùng bảng layer chuẩn của skill khi gợi ý layer; lệnh tự kiểm tra chưa có mục cho tính năng mới. Đoạn chat cũ có thư mục làm việc bị viết lại thành dự án một thư mục (bản plugin cũ mở lại sẽ không thấy thư mục).
- **4 điểm chờ chủ dự án quyết (mục D của kế hoạch):** (1) nâng mức 300 file / thư mục, 5 cấp, 4.000 đoạn mỗi file, 5.000 dòng Excel? (2) lời hỏi phụ dùng model của đoạn chat hay model rẻ hơn?
  (3) lập chỉ mục nền ngay khi mở đoạn chat hay chỉ khi mở cửa sổ Tìm? (4) xóa file chỉ mục (chữ thuần của tài liệu) khi bỏ thư mục khỏi dự án / tắt tính năng?
- **Để đọc:** kế hoạch (trên nhánh `claude/deploy-product-tim-kiem`): https://github.com/Tieudao-dot/Agent-to-Autocad/blob/claude/deploy-product-tim-kiem/docs/ke-hoach-tim-kiem-bo-quy-tac.md ;
  checklist mục S: https://github.com/Tieudao-dot/Agent-to-Autocad/blob/claude/deploy-product-tim-kiem/docs/checklist-thu-that.md ;
  trang run tải bộ cài thử: https://github.com/Tieudao-dot/Agent-to-Autocad/actions/runs/49802237394 .

## Nhánh gói bản mới số 2 `claude/deploy-product-build2` (16/12/2026)

Chủ dự án chọn build **phần 3 (giới hạn ảnh khung chat) + phần 4 (3 skill test lại) + bản sửa CI/CRLF**, trên `main` 0.9.15. Chưa bàn giao cho
thread phát hành (chủ dự án chưa nói bàn giao).

- **Vì sao không có phần 5 (gửi file):** phần 5 gọi trực tiếp `FolderReader`, `FolderTools`, `FolderGate` của Thư mục làm việc và còn **sửa**
  `FolderReader.cs` + `ChatController.Folder.cs`, lại dùng `ImageLimits` của phần 3. Cherry-pick riêng lên `main` ra 10 xung đột (2 file modify/delete
  vì `FolderReader.cs`, `ChatController.Folder.cs` chưa có ở `main`). Phần 5 đọc PDF qua PdfPig nên nếu lấy phần 5 thì **PdfPig đi theo và bật cho mọi máy**
  (khác Thư mục làm việc mặc định tắt): rủi ro `System.Memory` trên AutoCAD 2022–2024 áp cho mọi máy. Vì vậy phần 5 đi cùng phần 2, sau khi thử PdfPig.
- **Cách dựng:** từ `main` @d611963: merge `claude/nghien-cuu-skill` (phần 4, sạch) + cherry-pick **riêng** 3 commit của phần 3 (`bd81e45`, `7c8644a`,
  `61b5fa5`; nhánh nguồn tách từ kho nên gộp thẳng sẽ kéo 39 commit gồm cả bộ cài và Thư mục làm việc) + 2 commit CI/CRLF (`da5b625`, `2010e7e`).
- **Bẫy đã gỡ khi dựng:** vùng ngữ cảnh của kho chứa tài liệu Thư mục làm việc (mục R, mục README, dòng test-log); "giữ cả hai bên" sẽ làm tài liệu của tính năng
  không có trong gói lọt vào. Chỉ lấy đúng dòng mà commit phần 3 thêm; trong `ChatController.Sending.cs` bỏ dòng `WorkFolder`, giữ hai dòng ảnh. Mục "Giới hạn ảnh"
  trong README và bước S5 sửa chữ cho khớp (đếm `folder_read` "khi có Thư mục làm việc, chưa nằm trong bản này").
- **Kiểm:** không đụng `installer/`, `activation/`, `bundle/`, `package.json`; số phiên bản vẫn 0.9.15; không có `FolderReader` / `FolderGate` / `WorkFolder` /
  `attached_read` trong code thêm vào. CI Windows `release: "false"`: **xanh, run 49704447723 (@d9c9c32)**, số thật đọc từ log: trợ lý 329 test = 317 đạt /
  0 fail / 12 bỏ qua; lõi 383/383; UI 35/35.
- **Thử thật cần làm:** phần S của `docs/checklist-thu-that.md` (giới hạn ảnh); gọi 3 skill test lại sau khi vẽ. Số "90 ảnh chưa chạm trần 128 MB mỗi request" vẫn là số
  đo của thread kia, chưa kiểm trên máy khách.
- **Đã phát hành 16/12/2026 thành 0.9.16** (thread Gộp nhánh & phát hành): nâng số `d7f2aed` từ build2 @d9c9c32, CI nhánh 49707277137 xanh, PR #22 → `main` @bcad2ce;
  bản thử run 49708521419, `promote` run 49710076853; `releases/latest` và `latest.json` = 0.9.16; bộ cài 141.551.775 byte.
- **Gộp `main` về kho (16/12):** xung đột có chủ đích vì phần ảnh nằm ở `main` dưới dạng cherry-pick (hash khác kho). 3 file code (`ChatController.Sending.cs`,
  `Core/ChatStore.cs`, `UI/ChatControl.Attachments.cs`): giữ phía kho vì đó là dạng đã có thêm gửi file (`FileNames`, file dùng chung mốc 45 MB); đã kiểm từng khối là
  cùng một dòng ở dạng cũ / mới, không mất thay đổi nào của `main`. Phần còn lại của bản gộp so với kho chỉ là số phiên bản 0.9.16. README: bỏ đoạn "3 skill test lại"
  khỏi dòng "Bản kế tiếp", xóa mục "Giới hạn ảnh" cũ bị lặp, checklist xóa mục S lặp.
- **Việc nhớ khi phát hành Thư mục làm việc:** mục "Giới hạn ảnh khung chat" trong `bo-cai/README.md` (và bước S5) đang ghi ảnh `folder_read` "khi có tính năng Thư mục làm việc (chưa nằm trong bản này)"; sửa lại cho đúng khi tính năng đó lên.

## Đã xuất bản

| Ngày phát hành | Phiên bản | Tính năng | Nhánh @ commit gốc |
| --- | --- | --- | --- |
| 24/12/2026 | **0.9.18** (mở cho mọi máy 24/12/2026) | Bản sửa bộ cài (không chặn nhầm khi AutoCAD vừa đóng, nút Đóng AutoCAD giúp tôi) | `claude/release` @c22a70a, qua `claude/thu-muc-lam-viec` @49288bc |
| 24/12/2026 | **0.9.18** (mở cho mọi máy 24/12/2026) | Thư mục làm việc / "Dự án" (đọc file, ảnh, PDF, chọn phạm vi) + Tìm theo từ khóa & Bộ quy tắc + Bản vẽ gốc (một tính năng theo kế hoạch tổng 19/12) | `claude/thu-muc-lam-viec` @49288bc |
| 24/12/2026 | **0.9.18** (mở cho mọi máy 24/12/2026) | Gửi file vào khung chat (Word / Excel / PDF / csv / txt / md) | `claude/gui-file-khung-chat` @fac9da9, qua `claude/thu-muc-lam-viec` @49288bc |
| 16/12/2026 | **0.9.16** | Giới hạn ảnh khung chat: 10 ảnh/tin, 7 MB/ảnh (quá thì tự giảm chất lượng JPEG), cảnh báo 60 / chặn 90 ảnh mỗi đoạn chat | `claude/gioi-han-anh` @61b5fa5 (3 commit riêng, cherry-pick vào build2) |
| 16/12/2026 | **0.9.16** | 3 skill mẫu "test lại" (Default): `test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang` | `claude/nghien-cuu-skill` @89749af |
| 16/12/2026 | **0.9.16** | Bản sửa CI Windows (bước Sidecar bắt lỗi thật khi `npm test` fail) + 3 test CRLF | `claude/gui-file-khung-chat` @2010e7e (2 commit `da5b625`, `2010e7e`) |
| 08/12/2026 | **0.9.14** | Giảm token đợt 3: 31 lệnh hay dùng gửi đủ, 77 lệnh ít dùng nạp khi cần | `claude/tu-kiem-tra` @c47b430 |
| 08/12/2026 | **0.9.14** | Dọn code khung chat (tách 2 file lớn thành 21 file; người dùng không thấy gì) | `claude/ux-autocad` @a162854 |
| 08/12/2026 | **0.9.14** | Bảng chữ theo tỷ lệ in cho skill `ve-mep` / `ve-ha-tang` | `claude/nghien-cuu-skill` @7aefee9 |
| 08/12/2026 | **0.9.14** | Ghi kết quả thử thật bảo mật 04/12 (K-32, phần A–F) — chỉ tài liệu | `claude/device-management` @de7340d |
| 08/12/2026 | **0.9.14** | Máy chủ ghi công thức theo ngôn ngữ bảng tính (Tổng quan không còn `#ERROR!`) | `claude/device-management` @7a4bae4 |
| 08/12/2026 | **0.9.14** | Kiểm tra cập nhật ngay: `check_updates` + ⚙ ▸ Trợ giúp ▸ ⟳ Kiểm tra cập nhật | `claude/device-management` @f8f3607 |
| 08/12/2026 | **0.9.14** | Skill mẫu thứ 4 `kiem-tra-cau-truc-ban-ve` (rà soát DWG, chỉ đọc) | `claude/nghien-cuu-skill` @d183815 |
| 08/12/2026 | **0.9.14** | Giảm token đợt 4a + nút **Nén ngay** cho đoạn chat trên 600k token | `claude/tu-kiem-tra` @d0641da |
| 08/12/2026 | **0.9.14** | Giảm token T4: kết quả lệnh đọc bản vẽ gọn hơn (file lớn 97,1k → 63,9k) | `claude/tu-kiem-tra` @0a4441d |
| 08/12/2026 | **0.9.14** | Giảm token đợt 4b: kết quả lệnh sửa không lặp danh sách handle | `claude/tu-kiem-tra` @587328c |

## Nhật ký gộp

| Ngày | Việc | Kết quả |
| --- | --- | --- |
| 04/12/2026 | Merge `claude/device-management` @72a04e1 (6 file tài liệu, không có code) | Không xung đột; `docs/test-log.md` tự gộp được, giữ cả phần bảo mật (K-…) và phần của kho (TK-14 / TK-15, phần M). Không chạy CI / test vì chỉ tài liệu. |
| 16/12/2026 | Merge `claude/gui-file-khung-chat` @fac9da9 (Gửi file vào khung chat; tách từ kho @d46eb24), merge commit | Gộp sạch, không xung đột; 26 file, không đụng `installer/`, `activation/`; phiên bản 0.9.15; phần bộ cài còn nguyên. **Số test ghi theo hai nơi để khỏi nhầm:** Linux tại chỗ (thread này chạy) 363 test = **351 đạt / 0 fail / 12 bỏ qua**; CI Windows (đọc từ log): run 49695342138, trợ lý 348 đạt / 3 fail / 12 bỏ qua, lõi 487/487, UI 43/43. Hai con số lệch nhau đúng 3 test CRLF đã biết. |
| 25/12/2026 | Merge `claude/fix-bug-0.9.18` @0a9ba70 (đợt 3), thay bản @fb8566f | Nối thẳng sau bản trong kho (2 commit, 18 file, +482 / −50). 1 xung đột như các lần trước: `bo-cai/README.md` dòng "Bản kế tiếp", dồn thành một dòng = đoạn vá treo + dòng của nhánh. Sau gộp, code kho = @f332ffc + 3 file vá treo. Trợ lý trên Linux 433 đạt / 0 fail / 12 bỏ qua. |
| 24/12/2026 | Merge `claude/fix-bug-0.9.18` @fb8566f (đợt 2: FB-13 … FB-29), thay bản @93797d2 | Nối thẳng sau bản trong kho (3 commit, 39 file, +640 / −89). 1 xung đột như lần trước: `bo-cai/README.md` dòng "Bản kế tiếp", dồn thành một dòng = đoạn vá treo + dòng của nhánh. Sau gộp, code kho = @8e649cd + 3 file vá treo. Trợ lý trên Linux 433 đạt / 0 fail / 12 bỏ qua. |
| 24/12/2026 | Merge `claude/fix-bug-0.9.18` @93797d2 (FB-1 … FB-12; thread "Fix bug feedback 0.9.18", `session_01D56HmJtZN8z8Uk3rcnAjuK`, chưa có trong danh bạ `CLAUDE.md`) | Đã kiểm trước khi gộp: nhánh chứa @1020980, @52ad5f1, @f2c014f, @15f6fc3, @849172e; không chứa bản vá treo; code @93797d2 = @849172e. 1 xung đột: `bo-cai/README.md` dòng "Bản kế tiếp", dồn thành một dòng = đoạn vá treo + toàn bộ dòng của nhánh mới. `ClaudeCAD.Core.Tests.csproj` git tự gộp (XML hợp lệ, không trùng dòng). Sau gộp, code kho = @849172e + 3 file vá treo. |
| 24/12/2026 | Merge `claude/fix-fb-0.9.18` @f2c014f (FB-1, FB-2, FB-4, FB-5) | 2 xung đột như thread nguồn báo trước, đều chỉ thêm dòng: `bo-cai/README.md` dòng "Bản kế tiếp" (giữ đủ 3 đoạn: vá treo, phản hồi 0.9.18, FB-3, quanh nội dung gốc của `main`) và `ClaudeCAD.Core.Tests.csproj` (giữ cả 3 dòng Sidecar và 4 dòng mới; đã kiểm XML hợp lệ). File FB-3 và nhánh này cùng sửa mà git tự gộp: `docs/checklist-thu-that.md`, `docs/huong-dan-su-dung.md`, `plugin/ClaudeCAD.UI.Tests/AskUiTests.cs` (file test UI này chưa được biên dịch ở dạng đã gộp). Trợ lý trên Linux 431 đạt / 0 fail / 12 bỏ qua. Số phiên bản vẫn 0.9.18. |
| 24/12/2026 | Merge `claude/thu-muc-lam-viec` @15f6fc3 (FB-3, chỉ `bo-cai/README.md`) | 1 xung đột một dòng như thread nguồn báo trước: dòng "Bản kế tiếp" (bản vá treo thêm ở đầu, FB-3 thêm ở cuối). Giữ cả hai đoạn quanh nội dung gốc của `main`; đã kiểm bằng cách tách đúng phần đầu / phần cuối so với bản `main`. Không đổi code nên không chạy lại test. |
| 24/12/2026 | Merge `claude/thu-muc-lam-viec` @3c3dabd (FB-3) | Gộp sạch, không xung đột; 12 file. Sau gộp kho khác `main` 16 file (5 của bản vá treo + 12 của FB-3, trùng `docs/test-log.md`) + sổ. Trợ lý trên Linux 431 đạt / 0 fail / 12 bỏ qua; lõi / UI / Windows chưa được thread này kiểm. Số phiên bản vẫn 0.9.18. |
| 24/12/2026 | Ghi quyết định "Chờ gom feedback" (luồng chính báo) | Bản vá lỗi treo tiếp tục chờ trong kho; kho chờ nhận FB-1, FB-2, FB-4, FB-5 và FB-3. Chỉ ghi sổ, không gộp gì mới. |
| 24/12/2026 | Merge `claude/fix-sidecar-deadlock` @0589984 (kéo theo `main` @3289957, chỉ thêm 1 commit `CLAUDE.md`) | Gộp sạch, không xung đột; 5 file. Sau gộp kho khác `main` đúng 5 file đó + sổ. Trợ lý trên Linux 431 đạt / 0 fail / 12 bỏ qua. Không chạy được CI Windows trên repo chính; test lõi .NET và UI chưa được thread này kiểm. Số phiên bản vẫn 0.9.18. |
| 24/12/2026 | Gộp `main` @b5eb90a về kho; 0.9.18 thành bản chính thức | Gộp sạch, không xung đột (3 commit chỉ sửa `build.yml`, `bundle/release-channel.mjs`, test, tài liệu kênh thử). Đã kiểm ở nguồn: `releases/latest` = v0.9.18, `prerelease=false`, tag `v0.9.18` @3a56282, `package.json` = 0.9.18. Sổ đổi 3 dòng từ "bản thử" sang "mở cho mọi máy 24/12". Không chạy CI (repo chính còn bị chặn). Các nhánh bản chụp giữ nguyên. |
| 24/12/2026 | Gộp `main` @3a56282 (0.9.18) về kho | Gộp sạch, không xung đột. Đã kiểm ở nguồn: `package.json` trên `main` = 0.9.18; release v0.9.18 có `prerelease=true`, đăng 24/12; `releases/latest` vẫn v0.9.16. Sau gộp, kho chỉ khác `main` ở file sổ này. Không chạy CI (repo chính còn bị chặn thanh toán). Trạng thái ghi trong sổ: đã lên `main`, đang là bản thử, chưa mở cho mọi máy. |
| 24/12/2026 | Nhắc hằng tuần (chỉ ghi sổ, không hỏi chủ dự án theo dặn 17/12) | `main` vẫn @bcad2ce, bản chính thức vẫn v0.9.16; kho khớp `main`, không có phần mới được chuyển vào kho. **Ghi nhận ngoài kho:** nhánh `claude/release` @3a56282 đang ở số **0.9.18** (0.9.17 chỉ là bản ứng viên `rc-0.9.17` ở repo CI riêng), dựng thẳng từ `claude/thu-muc-lam-viec` @49288bc nên đã chứa cả 3 phần đang chờ của kho (bộ cài, Thư mục làm việc, gửi file) + Tìm kiếm & Bộ quy tắc + Bản vẽ gốc + các cổng lưu / in / ghi đè PDF; **chưa lên `main`, chưa có tag v0.9.17 / v0.9.18**. Kho không nằm trên đường phát hành này (release chỉ thiếu 2 commit sổ của kho). CI repo chính vẫn failure (22–23/12). Khi 0.9.18 lên `main`, thread này gộp `main` về kho và chuyển 3 phần sang "Đã xuất bản". |
| 19/12/2026 | Nhận báo cáo G0 của thread Thư mục làm việc (nhánh @306a0eb đã gộp kho + nhánh thử) | Chỉ ghi sổ, **không gộp**. Đã kiểm: kho là tổ tiên, chứa @968b9c2, cờ thử tắt, phiên bản 0.9.16, `installer/` + `activation/` không khác kho. CI repo chính đang lỗi (thanh toán), bản này chạy CI ở repo riêng. |
| 18/12/2026 | Lưu bản chụp nhánh tìm kiếm & bộ quy tắc để chủ dự án nghiên cứu | Nhánh `claude/deploy-product-tim-kiem` = `claude/tim-kiem-bo-quy-tac` @968b9c2, **không gộp vào kho**, không sửa code, không CI mới. Đã kiểm lại ở nguồn: đầu nhánh, 34 / 17 commit hơn `main` / kho, cờ `FolderTrialOn`, 0.9.16.1 ở 8 file, CI 49802237394 (341 = 329 đạt / 0 fail / 12 bỏ qua, lõi 475, UI 44). Mục riêng "LƯU ĐỂ NGHIÊN CỨU". |
| 17/12/2026 | Nhắc hằng tuần | Kho @f8418ee đã khớp `main` @bcad2ce (0.9.16) và mọi nhánh nguồn (0 commit chưa gộp). Chờ phát hành: 3 phần (bản sửa bộ cài, Thư mục làm việc, gửi file). Không có phần mới từ 16/12. |
| 16/12/2026 | Gộp `main` @bcad2ce (0.9.16) về kho, merge commit @10afcb7 | 5 file xung đột: 3 code + 2 tài liệu, tất cả do phần ảnh vào `main` bằng cherry-pick; giải như mục "Nhánh gói bản mới số 2". Sau gộp so với kho chỉ khác số phiên bản (6 file). Phần bộ cài còn nguyên. CI Windows (đọc từ log): run 49716282742 (@589b8c9), trợ lý 363 = 351 đạt / 0 fail / 12 bỏ qua, lõi 487/487, UI 43/43. |
| 16/12/2026 | Dựng nhánh gói số 2 `claude/deploy-product-build2` (phần 3 + 4 + CI/CRLF trên `main` 0.9.15) | Xem mục "Nhánh gói bản mới số 2". CI xanh, run 49704447723; trợ lý 317 đạt / 0 fail / 12 bỏ qua, lõi 383/383, UI 35/35. Chưa bàn giao. |
| 16/12/2026 | Merge `claude/gui-file-khung-chat` @2010e7e (bản sửa CI che test fail + 3 test CRLF; 2 commit sau @fac9da9) | Gộp sạch, không xung đột; 3 file, +8 / −3 (`build.yml`, `skills.test.ts`, 1 dòng `test-log.md`). Trên Linux: 363 test = 351 đạt / 0 fail / 12 bỏ qua. CI Windows (đọc từ log): run 49697975771 (@e49719e), job xanh và **lần đầu `# fail 0` thật**: trợ lý 363 = 351 đạt / 0 fail / 12 bỏ qua, lõi 487/487, UI 43/43. |
| 16/12/2026 | Nhận báo lỗi CI giấu test fail trên Windows; kiểm lại log và ghi mục "Vấn đề đã biết" | Xác nhận ở log run 49690867539: `# fail 3`, job vẫn xanh vì pwsh không dừng khi `npm test` lỗi. Có ở mọi run Windows từ 47030056403 nên không do phần nào trong kho; thread này không sửa (test và `build.yml` thuộc thread khác), đã báo luồng chính. |
| 16/12/2026 | Merge `claude/nghien-cuu-skill` @89749af (3 skill test lại; tách từ `main` @d611963, kho đã chứa `main` này), merge commit @501a628 | 1 xung đột tài liệu duy nhất, đúng như luồng chính dự báo: `bo-cai/README.md` dòng "Bản kế tiếp" — ghép nội dung kho đang có (bộ cài, Thư mục làm việc, giới hạn ảnh) với dòng 3 skill test thành một dòng. `docs/checklist-thu-that.md`, `docs/huong-dan-su-dung.md` tự gộp. Không đụng `installer/`, `activation/`; phiên bản vẫn 0.9.15; phần bộ cài còn nguyên. Test trợ lý 341 đạt + 12 bỏ qua; CI Windows: xanh, run 49690867539 (@d46eb24). |
| 15/12/2026 | Merge `claude/thu-muc-lam-viec` @02ccccf (chọn phạm vi đọc; code @ddddac9), merge commit @69f9621 | **1 xung đột code, đúng như luồng chính dự báo** (kho vừa nhận giới hạn ảnh): `ChatController.Sending.cs`, chỗ bắt đầu đoạn chat mới — kho thêm `_transcript.ImageTotal = 0;` + `Ui.SetChatImageCount(0);`, nhánh thêm `_transcript.WorkScope = null;`, hai bên độc lập nên **giữ cả ba dòng** theo hướng dẫn. `docs/test-log.md` giữ dòng cả hai bên. `Core/ChatStore.cs` tự gộp (hai tính năng thêm trường riêng: `WorkScope` / `work_scope` và `ImageTotal` / `images_total`, serialize độc lập). Không đụng `installer/`, `activation/`; phiên bản vẫn 0.9.15; phần bộ cài còn nguyên. Test trợ lý 328 đạt + 3 bỏ qua. **Test lõi .NET và build không chạy được tại chỗ (không có .NET SDK), chỉ dựa vào CI Windows:** **xanh, run 49451959304 (@a8a0750)** — build 3 target + test lõi + test UI đều qua, nên hai tính năng cùng thêm trường vào `ChatStore` không đụng nhau. |
| 15/12/2026 | Merge `claude/gioi-han-anh` @61b5fa5 (giới hạn ảnh khung chat; tách thẳng từ kho @b081f57) | Gộp sạch bằng merge commit (không xung đột, vốn fast-forward được); 17 file, không đụng `installer/`, `activation/`, số phiên bản vẫn 0.9.15; `ClaudeCAD.Core.Tests.csproj` chỉ thêm 1 dòng `Compile` cho `ImageLimits.cs`. Phần bộ cài còn nguyên. Test trợ lý 328 đạt + 3 bỏ qua; CI Windows: xanh, run 49448760775 (@338ee95). |
| 13/12/2026 | Merge `claude/thu-muc-lam-viec` @51352d7 (thử đọc PDF trên .NET Framework 4.8 trong CI) | Gộp sạch, không xung đột; 5 file chỉ thêm (`build.yml` +9 dòng, `plugin/ClaudeCAD.Net48Probe/`, 1 dòng `test-log.md`, bước R5b ở checklist), không đổi code tính năng, không đụng `installer/` / `activation/`. Nhánh nguồn CI xanh run 49092578787 (@42a76ad). Bước mới chạy sau bước bundle nên cần chạy lại CI trên kho (phần bộ cài vẫn nằm đó): **xanh, run 49094994310 (@4b0763c), bước "PDF reading on .NET Framework 4.8" = success trên kho**. |
| 13/12/2026 | Merge `claude/thu-muc-lam-viec` @acfcf9e (phần bổ sung đọc ảnh, nối thẳng sau @761f2b8) | Gộp sạch, không xung đột; 11 file, không đụng `installer/`, `activation/`. Nhánh nguồn CI xanh run 49086313555 (lõi 419/419). Test trợ lý 326 đạt + 3 bỏ qua. Đã sửa dòng "Thư mục làm việc" trong sổ: bỏ ghi chú "chưa đọc ảnh", ghi commit mới. |
| 13/12/2026 | Merge `claude/thu-muc-lam-viec` @761f2b8 rồi `claude/device-management` @a9a85d0 ("Thư mục làm việc") | Nhánh thư mục gộp sạch. Nhánh Bảo mật có 2 xung đột tài liệu: `bo-cai/README.md` (hai dòng "Bản kế tiếp") ghép thành một dòng chứa cả phần bộ cài và phần công tắc; `docs/test-log.md` giữ dòng của cả hai bên. Không xung đột code. Kiểm sau gộp: phần bộ cài vẫn còn (`installer/acad-check.ps1`, `agent/test/installer-acad.test.ts`), `installer/*.iss` chỉ khác `main` ở phần bộ cài (nhánh thư mục không sửa), số phiên bản vẫn 0.9.15. Test trợ lý 325 đạt + 3 bỏ qua; CI Windows xanh, run 49086179150 — lần đầu hai nhánh chạy cùng nhau. |
| 10/12/2026 | Gộp `main` @d611963 (0.9.15) vào kho — nhắc hằng tuần | Xung đột chỉ ở tài liệu: `bo-cai/README.md` giữ cả dòng "Bản kế tiếp" (bộ cài) và dòng 0.9.15 của `main`; `docs/progress.md` lấy mục 0.9.15 của `main`. Phần bộ cài **không bị gỡ** lần này — cách revert lại revert (@9277e3e) có tác dụng. Test trợ lý 312 đạt + 3 bỏ qua; CI Windows xanh, run 48451281035. |
| 08/12/2026 | Gộp `main` @9a5e6b7 (0.9.14) vào kho + revert lại cái revert bộ cài (@9277e3e) | Xung đột chỉ ở tài liệu: `docs/deploy-product.md` giữ bản của kho; `bo-cai/README.md` dựng lại dòng "Bản kế tiếp" chỉ chứa phần bộ cài (dòng 0.9.14 giữ nguyên của `main`). Phần 5 (3 file + `installer/ClaudeCAD.iss`) đã về. Test trợ lý 303 đạt + 3 bỏ qua; CI Windows xanh, run 47996261625. |
| 08/12/2026 | Tách nhánh gói bản mới `claude/deploy-product-build1` @4b323d0 từ kho @0ac3199 và bàn giao | Chủ dự án chọn build phần 1, 2, 3, 7, 8, 9, 10, 11 (kèm tài liệu 4, 6); **phần 5 (bộ cài) để lại kho, chưa build** — revert đúng phần installer trên nhánh build, xung đột chỉ ở tài liệu. CI nhánh build xanh, run 47990712925; test trợ lý 293 đạt + 3 bỏ qua. Chủ dự án yêu cầu đích danh: 0.9.14 phát hành **chính thức cho mọi máy**, không qua bản thử (tớ đã nêu rủi ro). Đã bàn giao cho thread Gộp nhánh & phát hành. |
| 08/12/2026 | Merge `claude/tu-kiem-tra` @587328c (giảm token đợt 4b) | Gộp tiến thẳng, không xung đột (nhánh nguồn đã gộp kho @8541bab trước). Kiểm trước khi gộp: đầu nhánh chứa @8df4e63 và phần thêm sau đó (@587328c) chỉ sửa `docs/ke-hoach-giam-token-dot-4.md`. `agent/package.json` thêm 2 script đo, không chạm `version`. Test trợ lý 303 đạt + 3 bỏ qua. |
| 07/12/2026 | Merge `claude/tu-kiem-tra` @0a4441d (giảm token T4: kết quả lệnh đọc bản vẽ gọn hơn) | Gộp tiến thẳng, không xung đột (nhánh nguồn đã gộp kho @432704b trước). `skills/kiem-tra-cau-truc-ban-ve/SKILL.md` đổi 1 dòng (dặn dùng `all_layers`) nên sha256 khác bản phần 8: nay `73d95ef6…`. Test trợ lý 296 đạt + 3 bỏ qua. |
| 07/12/2026 | Merge `claude/tu-kiem-tra` @d0641da (giảm token đợt 4a + nút Nén ngay) | Gộp tiến thẳng, không xung đột (nhánh nguồn đã gộp kho @e1e76dc trước). Dòng "Bản kế tiếp" của `bo-cai/README.md` họ đã ghép sẵn. Test trợ lý 292 đạt + 3 bỏ qua. |
| 07/12/2026 | Merge `claude/nghien-cuu-skill` @d183815 (skill `kiem-tra-cau-truc-ban-ve`) | Gộp tiến thẳng, không xung đột; sha256 file skill khớp bản nguồn (`0ffb9dfb…`) **lúc đó**; từ 07/12 (phần 10) file skill thêm một dòng dặn dùng `all_layers`, sha256 nay là `73d95ef6…` nên hash cũ không còn khớp. Sửa `docs/huong-dan-su-dung.md`: "từ bản 0.9.14" → "từ bản kế tiếp". Test trợ lý 283 đạt + 3 bỏ qua. |
| 07/12/2026 | Merge `claude/device-management` @f8f3607 ("Kiểm tra cập nhật ngay", đã áp lại lên bản tách file) | Gộp tiến thẳng, không xung đột. Rà lại `bo-cai/README.md` (dòng "Bản kế tiếp" đã gộp sẵn) và `docs/progress.md`: bỏ số 0.9.14 ở dòng thử thật K-34 vì số phiên bản do thread phát hành quyết. Test trợ lý 278/278 đạt. |
| 07/12/2026 | Thử merge `claude/device-management` @90e599a ("Kiểm tra cập nhật ngay") — **dừng, chưa gộp** | Xung đột code không tự xử lý: nhánh nguồn làm trên `main` chưa tách file khung chat, kho đã rút 5838 dòng khỏi `ChatController.cs` / `UI/ChatControl.cs` sang các file nhỏ, nên git để cả hai file thành một khối xung đột. Thay đổi thực chất nhỏ (ChatController +115/−6, ChatControl +3). Đã `git merge --abort`, báo luồng chính. |
| 04/12/2026 | Merge `claude/device-management` @de7340d (công thức theo ngôn ngữ bảng tính + tài liệu K-33) | Không xung đột. Test trợ lý 277/277 đạt. Không chạy CI Windows vì không đổi plugin / bộ cài. |
| 04/12/2026 | Merge `claude/device-management` @aa224bd (3 commit tiếp, chỉ sửa 1 dòng K-32 trong `docs/test-log.md`) | Không xung đột. Không chạy CI / test vì chỉ tài liệu. |
| 04/12/2026 | Merge `claude/release` @c22a70a (bộ cài không chặn khi AutoCAD vừa đóng) | 1 xung đột ở `bo-cai/README.md` (hai dòng "Bản kế tiếp"): ghép nội dung cả hai vào một dòng. `docs/test-log.md`, `docs/progress.md` tự gộp được. Không xung đột code. |
| 04/12/2026 | 0.9.13 thành bản chính thức (CI `promote` run 47277619480, `releases/latest` = v0.9.13): sửa cách ghi trên nhánh | `bo-cai/README.md` bỏ ghi chú *(bản thử, chỉ máy được chọn)* ở dòng 0.9.13; cập nhật `docs/ghi-chu-phat-hanh-nhap.md`, `docs/ke-hoach-bo-cai-acad-dang-mo.md` mục Phát hành và dòng "Nền" của sổ này. Không đổi số phiên bản ở file code nào. |
| 03/12/2026 | Tạo nhánh từ `main` @56de15a; merge commit lần lượt `claude/tu-kiem-tra`, `claude/ux-autocad`, `claude/nghien-cuu-skill` | 1 xung đột ở `bo-cai/README.md` (hai dòng "Bản kế tiếp"): ghép nội dung cả hai vào một dòng, bỏ chữ "dự kiến bản thử 0.9.14" vì số phiên bản do thread phát hành quyết. Không xung đột code. Test trợ lý 262/262 đạt; test lõi .NET không chạy được tại chỗ (mạng chặn tải .NET SDK), dựa vào CI Windows: xanh, run 47030056403 (@7fc14f7). |

## Cách hoạt động của thread

- **Nhận phần mới:** luồng chính nhắn `[Chuyển việc từ thread Luồng chính]` kèm nhánh + commit + số run CI. Thread này
  merge bằng merge commit (không squash, không rebase nhánh của thread khác), chạy test, chạy CI Windows với
  `release: "false"`, rồi ghi 1 dòng vào bảng "Đang chờ phát hành".
- **Xung đột:** ở tài liệu / `CLAUDE.md` thì giữ nội dung cả hai bên; ở code thì dừng, báo luồng chính.
- **Không làm:** viết tính năng, sửa lỗi của thread khác, đổi số phiên bản, merge / push `main`, tạo PR, chạy CI
  `release: true` hay `promote`.
- **Dặn của chủ dự án 17/12/2026:** để nguyên 3 phần đang chờ, **không hỏi thêm có xuất bản không**; khi nào cần cậu ấy sẽ tự báo. Các lần nhắc hằng tuần
  chỉ cập nhật sổ và báo 1–2 dòng cho luồng chính (không dùng câu hỏi chọn, không bàn giao, không phát hành), trừ khi có phần mới phải đưa vào kho hoặc có việc phải chờ cậu ấy quyết.
- **Nhắc hằng tuần:** cập nhật sổ, báo chủ dự án các phần mới đang chờ (làm được gì, rủi ro, đã thử thật chưa) để cân
  nhắc xuất bản; không có gì mới thì báo 1 dòng. Không tự phát hành.
- **Khi chủ dự án quyết xuất bản:** bàn giao nhánh + sổ này cho thread Gộp nhánh & phát hành; phát hành xong thì
  chuyển các dòng sang mục "Đã xuất bản".
