# Deploy Product — kho code chờ phát hành

Nhánh `claude/deploy-product` gom code các bản cập nhật / tính năng mà các thread đã làm xong, CI xanh, **chưa lên
phiên bản mới**. Khi chủ dự án quyết xuất bản, thread Gộp nhánh & phát hành lấy nhánh này để nâng số phiên bản và
phát hành.

- Nền: `main` @d611963 (bản chính thức **0.9.15**, 08/12/2026 — sửa lỗi chọn model trùng model dự phòng; trước đó 0.9.14 mở cho mọi máy 08/12, bản thử run 47994255114, `promote` run 47995515273).
- Nhánh kho hiện có **3 phần chờ**: bản sửa bộ cài (phần 5, chủ dự án để lại khi build 0.9.14), **Thư mục làm việc** (13/12, chưa ra bản) và **giới hạn ảnh khung chat** (15/12).
- Sau 08/12 kho đã gộp `main` @9a5e6b7 (0.9.14) và **revert lại cái revert bộ cài** (@9277e3e), nên kho = `main` +
  phần 5. Lần sau gộp kho vào nhánh phát hành thì phần bộ cài không bị mất im lặng nữa — đây là bẫy: nhánh build
  mang commit revert phần 5 lên `main`, nên nếu không revert lại thì mọi lần gộp `main` sẽ gỡ phần 5 đi.
- Số phiên bản trên nhánh: không đổi so với `main`.
- Cập nhật sổ lần cuối: 15/12/2026.

## Đang chờ phát hành

| Ngày nhận | Tính năng (cho người dùng) | Nhánh @ commit gốc | CI | Thử AutoCAD thật | Rủi ro / lưu ý | Bước thử thật |
| --- | --- | --- | --- | --- | --- | --- |

| 04/12/2026 | **Cài bản mới ngay sau khi vừa đóng AutoCAD không còn bị chặn nhầm.** Bộ cài chỉ tính AutoCAD của chính tài khoản Windows đang cài, tự chờ tới 30 giây cho AutoCAD tắt hẳn (có dòng "Đang chờ AutoCAD đóng…"), hộp báo ghi rõ AutoCAD nào và có nút đề nghị **Đóng AutoCAD giúp tôi**. | `claude/release` @c22a70a | Xanh, run 47276690130 (nhánh nguồn) và 47278565024 (trên kho) | **Chưa** — chưa chạy bộ cài trên Windows thật | **Trung bình.** Đổi bộ cài: nếu phần chờ / đóng AutoCAD sai thì có thể chặn cài hoặc cài lúc AutoCAD còn mở. Bộ cài đổi thì bản sau phải lấy số mới. | AC-1…AC-5 trong [`test-log.md`](test-log.md) (mục bộ cài, ngay sau I-6); kế hoạch [`ke-hoach-bo-cai-acad-dang-mo.md`](ke-hoach-bo-cai-acad-dang-mo.md) |
| 13/12/2026 | **Tính năng mới "Thư mục làm việc": Claude đọc được file trong một thư mục cậu chọn.** Bật bằng nút 📁 trong khung chat; Claude có 3 lệnh **chỉ đọc** (`folder_list` liệt kê, `folder_read` đọc, `folder_search` tìm) để xem tài liệu, bảng, PDF… của dự án rồi dùng làm căn cứ khi vẽ. Không ghi, không xóa, không đọc file ẩn / `.env` / khóa / file trên 20 MB / file qua liên kết ra ngoài thư mục. **Mặc định TẮT trên mọi máy:** chủ plugin bật từng máy ở trang Sheet riêng "Thư mục làm việc" (dòng có chữ ký số); "Bật" giữ tối đa 7 ngày khi máy mất mạng. | `claude/thu-muc-lam-viec` @51352d7 (lõi + 3 lệnh + nút 📁; PdfPig 0.1.16; đọc ảnh bổ sung @6e21b33; thử PDF net48 trong CI) và `claude/device-management` @a9a85d0 (công tắc trên Sheet, `FolderSwitch`) | Xanh: run 49084870791 (nhánh thư mục, @b61e2ed) và 49083760458 (nhánh Bảo mật); trên kho: 49086179150 (@40fbddf, cả hai nhánh gộp cùng nhau). Test trợ lý 326 đạt + 3 bỏ qua; sau khi thêm đọc ảnh: xanh, run 49087419440 (@db88ce9) | **Chưa** | **Trung bình–cao.** (1) Thư viện PDF PdfPig kéo theo `System.Memory`: trên AutoCAD 2022–2024 (net48) có thể vướng phiên bản DLL AutoCAD đã nạp, nghĩa là plugin có thể không nạp được — **thử trên AutoCAD 2022–2024 trước khi xuất bản**. (2) Phần đọc ảnh (bổ sung 13/12) cũng chưa thử thật: `folder_read` trả ảnh png / jpg / bmp / gif / tif cho Claude xem (thu nhỏ, cạnh dài ≤ 1568 px), tối đa 5 ảnh mỗi lượt, dùng đường ảnh sẵn có của `capture_view` nên không đổi giao thức; cần xem ảnh lớn / nhiều ảnh không làm chậm hay tốn token bất ngờ. (3) Khi xuất bản, chủ dự án **phải dán `Code.gs` mới** lên Apps Script (hướng dẫn có link trong `activation/README.md`) thì mới bật được cho máy nào; chưa dán thì tính năng vẫn tắt, không ảnh hưởng gì. DLL PdfPig vào bộ cài qua `bundle/make-bundle.mjs`, **không sửa** `installer/*.iss`. **Đã chạy đạt trên CI (13/12):** đọc PDF trên .NET Framework 4.8 bằng DLL net48 của bundle, nạp như AutoCAD (không binding redirect) — bước "PDF reading on .NET Framework 4.8" trong `build.yml`, chương trình thử `plugin/ClaudeCAD.Net48Probe/` chỉ dùng trong CI, không vào bundle. **Còn phải thử trên AutoCAD 2022 thật:** AutoCAD có nạp sẵn System.Memory / Buffers / Unsafe / Vectors phiên bản khác không (checklist R5b). | Phần R của [`checklist-thu-that.md`](checklist-thu-that.md); K-35 / K-36 trong [`test-log.md`](test-log.md) |
| 15/12/2026 | **Nâng giới hạn ảnh trong khung chat.** Mỗi tin gửi được **10 ảnh** (trước 5), mỗi ảnh tới **7 MB** (trước 3,5 MB) — ảnh PNG không vừa thì tự chuyển JPEG giảm chất lượng dần (85 → 10) thay vì báo lỗi; mỗi tin tối đa 45 MB; cả đoạn chat **cảnh báo ở 60 ảnh, chặn ở 90 ảnh** kèm gợi ý bấm **Nén ngay** (đếm cả ảnh do `capture_view` và `folder_read` tạo ra). Ảnh vẫn thu về cạnh dài 1568 px. | `claude/gioi-han-anh` @61b5fa5 (code @bd81e45 + @7c8644a) | Xanh, run 49446802042 (nhánh nguồn, @7c8644a) và xanh, run 49448760775 (@338ee95) (trên kho); test trợ lý 328 đạt + 3 bỏ qua trên kho; thread báo lõi 437/437, UI 36/36 | **Chưa** | **Trung bình.** Đổi đường gửi ảnh (`ImageLimits.cs` mới; sửa `UI/ImageAttachment.cs`, `ChatControl.Attachments.cs`, `ChatController.Sending.cs` / `.Ipc.cs` / `.Compact.cs`, `Core/ChatStore.cs`). Ảnh các lượt trước được gửi lại mỗi lượt: thread đo CLI của SDK tự nén ảnh còn ~0,3–0,7 MB nên 90 ảnh chưa chạm trần 128 MB mỗi request, nhưng **đó là số đo của thread, chưa kiểm trên máy khách** — nếu sai thì đoạn chat nhiều ảnh có thể báo lỗi request quá lớn. Không đụng `installer/`, `activation/`. | Phần S của [`checklist-thu-that.md`](checklist-thu-that.md) |
CI Windows của cả nhánh sau khi gộp: xanh, run 49448760775 (@338ee95, kho = `main` 0.9.15 + phần bộ cài + Thư mục làm việc + giới hạn ảnh). Lần trước: 49094994310, 49087419440, 49086179150, 48451281035, 47996261625, 47977855624, 47842408628, 47824221985, 47805883454, 47743225518, 47278565024, 47030056403.

- **Đã phát hành 08/12/2026:** thread Gộp nhánh & phát hành nâng số từ nhánh này → `claude/release` @329dc06
  (lõi 366, trợ lý 293 + 3 skip, CI run 47993156026) → PR #20 → `main` @9a5e6b7 → bản thử run 47994255114 →
  `promote` run 47995515273. `releases/latest` = v0.9.14, `latest.json` = 0.9.14. Bộ cài:
  https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/ClaudeCAD-Setup.exe
  (141.553.387 byte, SHA-256 `74C03FA61580D5483935B5E702EAA4AD88B5384CA622536809EEBFE48D4151EC`).
  Việc thử thật vẫn chưa làm: checklist phần M, N, O, P, Q, I14 / I15, K-34 và skill audit trên file DWG nhiều layer.

## Đã xuất bản

| Ngày phát hành | Phiên bản | Tính năng | Nhánh @ commit gốc |
| --- | --- | --- | --- |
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
- **Nhắc hằng tuần:** cập nhật sổ, báo chủ dự án các phần mới đang chờ (làm được gì, rủi ro, đã thử thật chưa) để cân
  nhắc xuất bản; không có gì mới thì báo 1 dòng. Không tự phát hành.
- **Khi chủ dự án quyết xuất bản:** bàn giao nhánh + sổ này cho thread Gộp nhánh & phát hành; phát hành xong thì
  chuyển các dòng sang mục "Đã xuất bản".
