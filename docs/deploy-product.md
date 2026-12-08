# Deploy Product — kho code chờ phát hành

Nhánh `claude/deploy-product` gom code các bản cập nhật / tính năng mà các thread đã làm xong, CI xanh, **chưa lên
phiên bản mới**. Khi chủ dự án quyết xuất bản, thread Gộp nhánh & phát hành lấy nhánh này để nâng số phiên bản và
phát hành.

- Nền: `main` @56de15a (bản chính thức 0.9.13, mở cho mọi máy 04/12/2026 — CI `promote` run 47277619480).
- Số phiên bản trên nhánh: không đổi so với `main`.
- Cập nhật sổ lần cuối: 08/12/2026.

## Đang chờ phát hành

| Ngày nhận | Tính năng (cho người dùng) | Nhánh @ commit gốc | CI | Thử AutoCAD thật | Rủi ro / lưu ý | Bước thử thật |
| --- | --- | --- | --- | --- | --- | --- |
| 03/12/2026 | **Mỗi lượt chat tốn ít token hơn nữa.** Claude chỉ nhận đầy đủ 31 lệnh hay dùng; 77 lệnh ít dùng (hatch, block, layout, xref, dim góc…) chỉ gửi tên, cần thì tự nạp. Mỗi request ước từ ~29,4k xuống ~14,4k token, hạn mức Claude dùng chậm hơn. | `claude/tu-kiem-tra` @c47b430 | Xanh, run 46927393655 | Chưa | **Trung bình.** Đổi cách Claude nhận lệnh: lần đầu dùng một lệnh ít dùng trong đoạn chat có thể chậm vài giây; nếu Claude không tự nạp được thì lệnh đó coi như không dùng được. Chưa mở cho khách khi M1–M3 chưa đạt. Không đổi tên lệnh; macro, skill, bản vẽ cũ không ảnh hưởng. | Phần M (M1–M5) của [`checklist-thu-that.md`](checklist-thu-that.md); kế hoạch [`ke-hoach-giam-token-tool.md`](ke-hoach-giam-token-tool.md) §7 |
| 03/12/2026 | **Dọn code khung chat (người dùng không thấy gì thay đổi).** Hai file lớn của khung chat tách thành 12 + 9 file nhỏ, chỉ di chuyển code; thread làm việc về sau đọc ít hơn, tốn ít token hơn. Kèm quy tắc mở file khung chat trong `CLAUDE.md`. | `claude/ux-autocad` @a162854 | Xanh, run 46929708426, 47024049312 | Chưa | **Thấp–trung bình.** Không đổi hành vi, nhưng chạm toàn bộ khung chat nên cần lướt lại các thao tác chính (gửi tin, lịch sử, thu gọn, ⚙, skill) một lần trên AutoCAD thật. | [`ux-autocad.md`](ux-autocad.md) mục 13–15; phần B–D của [`checklist-thu-that.md`](checklist-thu-that.md) |
| 03/12/2026 | **Chữ đúng cỡ theo tỷ lệ in cho bản vẽ MEP và hạ tầng.** Skill `ve-mep` (1:50 / 1:100 / 1:200) và `ve-ha-tang` (1:200 / 1:500 / 1:1000) có bảng chiều cao chữ như skill kiến trúc; chữ không ghi chiều cao tự tính theo tỷ lệ, Tự kiểm báo chữ / dim sai cỡ. | `claude/nghien-cuu-skill` @7aefee9 | Xanh, run 47026432650 | Chưa | **Thấp.** Số liệu là khung mặc định, chưa phải chuẩn công ty: nên rà lại số trước khi mở cho khách. Máy từng sửa skill mẫu thì bản sửa (`<tên>-sua`) không nhận bảng mới. | I14, I15 của [`checklist-thu-that.md`](checklist-thu-that.md) |

| 04/12/2026 | **Chỉ tài liệu, người dùng không thấy gì thay đổi.** Ghi kết quả bài thử bảo mật chủ dự án chạy trên máy thật 04/12: phần A–F đạt (K-1…K-4, K-7, K-9, K-10, K-12, K-14, K-17…K-22, K-25…K-29), lỗi Disabled cũ không tái hiện; phần G (K-5, K-6) chưa làm. Thêm K-32 (kênh thử): máy được chọn thấy thẻ Tải về bản thử 0.9.13, cài xong dùng ổn. | `claude/device-management` @de7340d | Không cần (chỉ tài liệu) | Không cần | **Không có.** Đúng 6 file tài liệu, không có code. | Không cần |
| 04/12/2026 | **Cài bản mới ngay sau khi vừa đóng AutoCAD không còn bị chặn nhầm.** Bộ cài chỉ tính AutoCAD của chính tài khoản Windows đang cài, tự chờ tới 30 giây cho AutoCAD tắt hẳn (có dòng "Đang chờ AutoCAD đóng…"), hộp báo ghi rõ AutoCAD nào và có nút đề nghị **Đóng AutoCAD giúp tôi**. | `claude/release` @c22a70a | Xanh, run 47276690130 (nhánh nguồn) và 47278565024 (trên kho) | **Chưa** — chưa chạy bộ cài trên Windows thật | **Trung bình.** Đổi bộ cài: nếu phần chờ / đóng AutoCAD sai thì có thể chặn cài hoặc cài lúc AutoCAD còn mở. Bộ cài đổi thì bản sau phải lấy số mới. | AC-1…AC-5 trong [`test-log.md`](test-log.md) (mục bộ cài, ngay sau I-6); kế hoạch [`ke-hoach-bo-cai-acad-dang-mo.md`](ke-hoach-bo-cai-acad-dang-mo.md) |
| 04/12/2026 | **Trang Tổng quan của Google Sheet không còn báo `#ERROR!`.** Máy chủ ghi công thức theo ngôn ngữ của bảng tính, nên bảng tính đặt ngôn ngữ Việt Nam cũng đọc được (trước đây Tổng quan hiện `#ERROR!`). Chỉ phần máy chủ, không đụng plugin. | `claude/device-management` @de7340d (bản sửa @7a4bae4) | Không cần CI Windows (không đổi plugin / bộ cài); test trợ lý 277/277 đạt trên kho | **Đã chạy thật rồi:** chủ dự án dán `Code.gs` lên máy chủ Google 04/12, chạy `kiemTra`, báo đạt (K-33) | **Thấp.** Máy chủ thật đang chạy bản này từ 04/12, nên phần này không cần chờ bản plugin mới; đưa vào kho chỉ để code trong repo khớp máy chủ đang chạy. | K-33 trong [`test-log.md`](test-log.md) (đã đạt) |
| 07/12/2026 | **Hỏi được "có bản mới chưa?" ngay trong chat.** Claude có công cụ tra cập nhật, và ⚙ ▸ Trợ giúp có nút **⟳ Kiểm tra cập nhật**: hỏi ngay chủ plugin và trang phát hành rồi hiện lại thẻ cập nhật, không phải đợi chu kỳ. Claude nói đúng như thẻ (máy đặt kiểu `Không báo` thì không lộ số bản, không bao giờ có link). Tối đa 1 lần mỗi phút. Máy chủ Google không đổi. | `claude/device-management` @f8f3607 (code @b097379, áp lại lên bản đã tách file) | Xanh, run 47740610992 (nhánh nguồn) và 47743225518 (trên kho); test trợ lý 278/278 đạt trên kho | **Chưa** | **Trung bình.** Chạm `ChatController` / `UpdateService` và phần thẻ cập nhật; chạy ngoài luồng chính AutoCAD nên cần xem có kẹt / chậm khi mạng tệ. Lần gộp đầu (07/12) phải dừng vì xung đột với bản tách file khung chat, thread Bảo mật đã áp lại. | K-34 trong [`test-log.md`](test-log.md); kế hoạch [`ke-hoach-kiem-tra-cap-nhat.md`](ke-hoach-kiem-tra-cap-nhat.md) |
| 07/12/2026 | **Skill mẫu thứ 4: "Kiểm tra cấu trúc bản vẽ".** Claude rà soát file DWG (layout, xref, layer — kể cả file vài trăm layer, block, style / font, đối tượng lạc, layer 0, chính tả tên tờ) rồi báo cáo lại; chỉ đọc, không sửa gì trong bản vẽ. Nằm sẵn trong thư viện như 3 skill mẫu kia, không tự bật. | `claude/nghien-cuu-skill` @d183815 | Xanh, run 47803553221 (nhánh nguồn) và 47805883454 (trên kho); test trợ lý 283 đạt + 3 bỏ qua | **Chưa** | **Thấp.** Chỉ thêm skill chỉ đọc + tên trong `SkillStore.BuiltinNames`; bộ cài vẫn chép cả thư mục `skills/`. 3 test bỏ qua là 3 kiểm tra dành riêng cho skill *vẽ* (quy trình chuẩn bị, mục tự kiểm, bảng layer) nên không áp cho skill này; 3 skill vẽ vẫn chạy đủ. | Gọi skill trên một file DWG nhiều layer, xem báo cáo và đọc được bao nhiêu % số tờ |
| 07/12/2026 | **Chat tốn ít token hơn nữa + nút "Nén ngay" cho đoạn chat dài.** Bỏ hẳn các lần gọi phụ của trợ lý (đặt tên phiên cố định, tắt phần gợi ý câu hỏi — nút *Bước tiếp theo* vẫn còn): lượt nhỏ giảm ~34 %, sửa 180 chữ ~31 %, đoạn chat 12 lượt ~26 %; sửa chữ nhiều đối tượng gom thành một lệnh. Đoạn chat vượt 600k token thì có thẻ nhắc kèm nút **Nén ngay**: bấm là trợ lý tự thu gọn hội thoại, ô nhập khóa trong lúc nén. | `claude/tu-kiem-tra` @d0641da (đợt 4a @3873e3a, Nén ngay @5372299 + @fad39f2) | Xanh, run 47819532614 và 47821984369 (nhánh nguồn) và 47824221985 (trên kho); test trợ lý 292 đạt + 3 bỏ qua trên kho | **Chưa** | **Trung bình.** Đổi cách trợ lý chạy một lượt và thêm luồng nén hội thoại (file mới `ChatController.Compact.cs`, sửa `ChatController.Ipc.cs` / `Sending.cs`, `UI/ChatControl.Compact.cs`): cần xem lượt chat vẫn trả lời đủ, nút Bước tiếp theo còn chạy, và lúc nén không kẹt ô nhập. | Phần N (đợt 4a) và phần O (Nén ngay) của [`checklist-thu-that.md`](checklist-thu-that.md); kế hoạch [`ke-hoach-giam-token-dot-4.md`](ke-hoach-giam-token-dot-4.md) |
| 07/12/2026 | **Lệnh đọc bản vẽ trả kết quả gọn hơn, rà soát file lớn đỡ tốn token.** Danh sách layer bỏ các trường mặc định; danh sách đối tượng trả 50 dòng mỗi lần (xem thêm được, tối đa 2000) với số làm tròn 0,1 và ghi chú "còn nữa"; thống kê chỉ nêu 30 layer lớn nhất (muốn đủ thì có `all_layers`); danh sách block cắt bớt tag. Rà soát một file lớn: 97,1k → 63,9k token (−34 %); sửa 180 chữ −2 %. | `claude/tu-kiem-tra` @0a4441d | Xanh, run 47839399400 (nhánh nguồn) và 47842408628 (trên kho); test trợ lý 296 đạt + 3 bỏ qua trên kho | **Chưa** | **Trung bình.** Đổi dạng kết quả của các lệnh đọc bản vẽ: cần xem Claude vẫn đọc đủ (bản vẽ nhiều layer / nhiều đối tượng) và không bỏ sót vì bị cắt trang. | Phần P (T4-1…T4-5) của [`checklist-thu-that.md`](checklist-thu-that.md) |
| 08/12/2026 | **Kết quả lệnh sửa gọn hơn (giảm token đợt 4b).** Khi Claude đã tự gửi danh sách đối tượng cần sửa, kết quả trả về không lặp lại danh sách handle đó nữa; khung chat, Tự kiểm và macro vẫn nhận kết quả đủ như cũ. Đo bằng API giả: sửa 180 chữ 73,2k → 71,0k token (−3,1 %). Thêm dòng log `turn:` mỗi lượt và `npm run read-usage` để tự xem lượt nào tốn bao nhiêu. | `claude/tu-kiem-tra` @587328c (phần chính @66d0b13; @8df4e63 + @587328c là script đo + tài liệu) | Xanh, run 47973294081 (nhánh nguồn, trên @66d0b13) và 47977855624 (trên kho); test trợ lý 303 đạt + 3 bỏ qua trên kho | **Chưa** | **Thấp–trung bình.** Chỉ đổi phần trợ lý (không đụng C#): cần xem Claude vẫn biết đúng đối tượng nào đã sửa, Tự kiểm và macro không hụt dữ liệu. Script `npm run measure-real` (đo bằng API thật) nằm đó nhưng **chưa chạy** — chủ dự án đã hủy việc đo đó, không cần key. | Phần Q (TOK-1…TOK-6) của [`checklist-thu-that.md`](checklist-thu-that.md) |
CI Windows của cả nhánh sau khi gộp: xanh, run 47977855624 (@4aea883). Lần trước: 47842408628, 47824221985, 47805883454, 47743225518, 47278565024, 47030056403.

## Nhánh gói bản mới `claude/deploy-product-build1` (08/12/2026)

Chủ dự án chọn build bản mới với các phần 1, 2, 3, 7, 8, 9, 10, 11 của bảng dưới (đánh số theo thứ tự vào kho);
**phần 5 (bộ cài không chặn khi AutoCAD vừa đóng) để lại kho, chưa build**.

- Nhánh: `claude/deploy-product-build1`, tách từ `claude/deploy-product` @0ac3199, rồi revert đúng phần bộ cài
  (`installer/ClaudeCAD.iss` về bản 0.9.13, bỏ `installer/acad-check.ps1`, `agent/test/installer-acad.test.ts`,
  `docs/ke-hoach-bo-cai-acad-dang-mo.md`, bỏ đoạn bộ cài trong `bo-cai/README.md` và `docs/progress.md`).
- Phần 2 (tách file khung chat) **buộc phải có**: phần 9 (nút Nén ngay) viết trên bản đã tách, bỏ phần 2 là phải viết
  lại phần 9. Người dùng không thấy gì khác vì phần 2 chỉ di chuyển code.
- Phần 3 giữ trong gói theo quyết định của chủ dự án 08/12: gỡ ra không sạch vì test của phần 3 và phần 8 nằm chung
  `plugin/ClaudeCAD.Core.Tests/DrawingStandardTests.cs`.
- Phần 4 và 6 là tài liệu + `Code.gs` của máy chủ Google (máy chủ thật đã chạy từ 04/12, bộ cài không chép file này),
  nên để lại trong gói cho gọn.
- Bộ cài giữ nguyên hành vi 0.9.13, nên **không cần chạy AC-1…AC-5** cho bản này. Việc thử thật cần làm:
  phần M, N, O, P, Q, I14 / I15, K-34 và gọi skill `kiem-tra-cau-truc-ban-ve` trên một file DWG nhiều layer.
- CI Windows trên nhánh build: xanh, run 47990712925 (@1fdbcbf). Test trợ lý 293 đạt + 3 bỏ qua (10 test của bộ cài
  đi theo phần 5).
- **Chủ dự án quyết 08/12 (yêu cầu đích danh):** 0.9.14 phát hành **chính thức cho mọi máy**, không qua bước bản thử.
  Tớ đã nêu rủi ro (8 phần chưa thử trên AutoCAD thật; lỗi thì bản sửa phải lấy số 0.9.15) và cậu ấy chọn vậy.
- Số phiên bản chưa đổi trên nhánh này; thread Gộp nhánh & phát hành nâng số 0.9.14 và phát hành.

## Đã xuất bản

| Ngày phát hành | Phiên bản | Tính năng | Nhánh @ commit gốc |
| --- | --- | --- | --- |
| *(chưa có)* | | | |

## Nhật ký gộp

| Ngày | Việc | Kết quả |
| --- | --- | --- |
| 04/12/2026 | Merge `claude/device-management` @72a04e1 (6 file tài liệu, không có code) | Không xung đột; `docs/test-log.md` tự gộp được, giữ cả phần bảo mật (K-…) và phần của kho (TK-14 / TK-15, phần M). Không chạy CI / test vì chỉ tài liệu. |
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
- **Nhắc hằng tuần:** cập nhật sổ, báo chủ dự án các phần mới đang chờ (làm được gì, rủi ro, đã thử thật chưa) để cân
  nhắc xuất bản; không có gì mới thì báo 1 dòng. Không tự phát hành.
- **Khi chủ dự án quyết xuất bản:** bàn giao nhánh + sổ này cho thread Gộp nhánh & phát hành; phát hành xong thì
  chuyển các dòng sang mục "Đã xuất bản".
