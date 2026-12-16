# Tổng quan dự án ClaudeCAD

*Cập nhật: 08/12/2026 (giờ Việt Nam). Luồng chính cập nhật mục "Tình hình" và "Nhật ký" khi có mốc mới.*

File này là tổng quan duy nhất của dự án. Nó gộp các file cũ `plugin-tong-quan.md` và `ke-hoach-gop-nhanh.md`.

## 1. Tình hình (08/12/2026)

- **Bản chính thức: v0.9.15** (08/12/2026, mở cho mọi máy ngay theo quyết định của cậu). PR [Tieudao-dot/Agent-to-Autocad#21](https://github.com/Tieudao-dot/Agent-to-Autocad/pull/21), `main` @d611963. CI: bản sửa 48006655441, nâng số 48008755041, `main` 48009789399, promote 48011230149, đều xanh.
  - Link tải: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.15/ClaudeCAD-Setup.exe
  - SHA-256: `4D87C08A9DEAD6CFAA80F6466260AE5B600ADB06F838A1510A8729E908D9D0FB` (141 564 166 byte).
  - So với 0.9.14: sửa lỗi phiên chat không mở được khi ⚙ ▸ Model chọn Sonnet 5.5 ("Fallback model cannot be the same as the main model"; lỗi có từ 0.9.9). Thử thật: mục D-4 trong `docs/test-log.md`.
  - **Chưa phần nào của 0.9.14 và 0.9.15 được thử trên AutoCAD thật.** Lỗi thì bản sửa là 0.9.16.
- **Bản trước: v0.9.14** (08/12/2026, mọi máy; PR #20, `main` @9a5e6b7): https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.14/ClaudeCAD-Setup.exe. So với 0.9.13: giảm token đợt 3, 4a, T4, 4b; nút "Nén ngay" khi đoạn chat vượt 600k token; "Kiểm tra cập nhật ngay"; skill `kiem-tra-cau-truc-ban-ve`; bảng chữ theo tỷ lệ in cho skill MEP / hạ tầng; tách file khung chat.
- **Bản thử:** hiện không có.
- **Kho Deploy Product** (`claude/deploy-product` @127bc97 = `main` 0.9.15 @d611963 + 1 phần chờ, đồng bộ 10/12; CI Windows xanh run 48451281035; sổ `docs/deploy-product.md` trên nhánh đó): 10 dòng đã chuyển sang "Đã xuất bản". **Còn chờ: phần 5**, bộ cài không chặn nâng cấp ngay sau khi đóng AutoCAD và đề nghị đóng AutoCAD (thử thật: AC-1…AC-5 trong `docs/test-log.md`). Thread Deploy Product nhắc cậu thứ Năm hằng tuần 8:43.
  - **Bẫy khi gộp `main`:** `main` mang commit revert phần bộ cài (@29f6c38, vào qua PR #20). Gộp `main` vào nhánh còn giữ phần bộ cài sẽ gỡ phần đó mà không báo xung đột. Kho đã revert lại (@9277e3e) nên an toàn (đã kiểm 10/12: gộp `main` 0.9.15 về kho không mất phần bộ cài). Ai làm tiếp bộ cài thì tách nhánh từ kho, hoặc revert lại @29f6c38 nếu tách từ `main`.
- **Các bản từ 29/11:**

  | Bản | Ngày | Nội dung chính |
  | --- | --- | --- |
  | 0.9.9 | 29/11, đăng lại 30/11 | Nâng cấp tool vẽ 2D (10 tool mới, tự kiểm 16 mã); bản đăng lại thêm Quản lý thiết bị bản 2 |
  | 0.9.10 | 30/11 | Cùng nội dung 0.9.9 đăng lại, số mới để máy đã cài 0.9.9 được báo cập nhật |
  | 0.9.11 | 01/12 | 3 skill mẫu hỏi thông số trước khi vẽ; thông số đã xác nhận giữ theo từng đoạn chat |
  | 0.9.12 | 01/12 | Thời hạn sử dụng cho từng máy (3 / 7 / 15 / 30 ngày hoặc vĩnh viễn), thẻ ⏳, khóa khi hết hạn |
  | 0.9.13 | 02/12 (thử), 04/12 (mọi máy) | Giảm token đợt 1, kênh thử, sửa lỗi Disabled |
  | 0.9.14 | 08/12 (mọi máy) | Giảm token đợt 3 / 4a / T4 / 4b, nút Nén ngay, Kiểm tra cập nhật ngay, skill kiểm tra cấu trúc bản vẽ, bảng chữ MEP / hạ tầng, tách file khung chat |
  | 0.9.15 | 08/12 (mọi máy) | Sửa lỗi chọn Model = Sonnet 5.5 không mở được phiên chat |
- **Máy chủ Google:** đang chạy bản 04/12 (Quản lý thiết bị bản 2, thời hạn, kênh thử, công thức theo ngôn ngữ bảng tính). Ô B4 trang Tổng quan = 0.9.13. `?action=ping` trả `ready:true`. Bí mật nằm riêng trong `BiMat.gs`.
- **Đã thử trên máy thật (04/12, cậu báo đạt):** phần bảo mật và quản lý thiết bị, phần A–F của bài thử.
- **Chưa thử trên AutoCAD thật:** phần vẽ, tự kiểm, skill từ 0.9.6 tới 0.9.15. Mới qua test tự động và CI Windows.
- **Sổ bộ cài:** [`bo-cai/luu-tru-bo-cai.md`](../bo-cai/luu-tru-bo-cai.md).
- **Tính năng đầy đủ ở 0.9.12:** [`tong-quan-plugin-0.9.12.md`](tong-quan-plugin-0.9.12.md).

## 2. Việc còn mở

| # | Việc | Ai làm / chờ gì |
| --- | --- | --- |
| 2 | **Thử 0.9.14 / 0.9.15 trên máy thật** (mở cho mọi máy 08/12, chưa qua thử): D-4 (chọn từng model trong ⚙ rồi gửi tin), K-34, checklist M / N / O / P / Q, I14 / I15, lướt lại khung chat. Lỗi thì báo để sửa ở 0.9.16. **Phần 5 của kho (bộ cài, AC-1…AC-5) còn chờ cậu quyết xuất bản** | Cậu; thread Deploy Product nhắc hằng tuần |
| 2a | **Kiểm Sheet đã nhận 0.9.15:** ô B4 trang Tổng quan còn ghi 0.9.13 lúc 08/12 (máy chủ đọc GitHub tối đa 6 giờ/lần, khi có máy gọi về). Chưa đổi thì chạy `kiemTra` | Cậu kiểm lại sau 6 tiếng |
| 2b | **Đoạn chat của bản vẽ chưa lưu không đi theo file** sau khi lưu và mở lại (khóa tạm `unsaved:…`; luồng chính thấy khi đọc code, chưa thử thật) | Chưa giao, chờ cậu quyết |
| 6 | **AutoCAD 2027:** ghi là hỗ trợ, chưa thử trên máy thật | Khi có máy / bản dùng thử |
| 7 | **Chuẩn vẽ công ty** để thay số khung trong 3 skill mẫu (không bắt buộc: skill đã hỏi thông số trước khi vẽ) | Cậu gửi cho thread nghiên cứu Skill |
| 8 | **Sao lưu Sheet và bảo vệ khóa riêng** | Chưa làm, chờ cậu quyết |
| 9 | **Làm rối DLL, ký số bộ cài** | Cậu chưa chọn làm |
| 10 | **Trang giới thiệu cho khách** (https://claude.ai/artifact/UwUE8EbEpk68yetVsAopu5): đang riêng tư, cậu bấm Share thì khách mới xem được; chưa có thông tin liên hệ | Cậu (nếu muốn) |
| 11 | **Hướng dẫn sử dụng:** rà lại theo giao diện thật | Sau khi thử thật |

**Bỏ theo quyết định của cậu 08/12** (việc tồn của các bản từ 0.9.13 trở về trước, không theo dõi nữa): thử 0.9.13 phần L, K-30, K-31; thử thật các bản 0.9.6–0.9.12 (đẩy skill, tự kiểm, bắt điểm, cài đè, skill .docx / Google Docs, tool 2D phần J, quản lý thiết bị K-17…K-23, thời hạn K-25…); bài thử bảo mật 0.9.12 phần G (K-5, K-6) và các mục K-8, K-11, K-13, K-15, K-16, K-23, K-24, K-32. Bảng trên chỉ còn việc của bản mới nhất và việc không gắn với phiên bản.

Đã xong, bỏ khỏi bảng: lỗi `#ERROR!` trang Tổng quan của Sheet (sửa 04/12, cậu dán `Code.gs` và báo đạt), lỗi máy Disabled (sửa trong 0.9.13), ghi "Đã gỡ lúc", Quản lý thiết bị bản 2, nâng cấp tool 2D, tách file khung chat, bảng chữ MEP / hạ tầng.

## 3. Chi phí khi dùng

- Phần cố định gửi kèm mỗi request (danh sách tool): 0.9.12 khoảng 44k token; 0.9.13 (bản chính thức) khoảng 29,4k (−33 %); bản trong kho Deploy Product khoảng 14,4k (−67 % so với 0.9.12). Phần này có cache nên chi phí thật thấp hơn số token.
- Tự kiểm có thể thêm tối đa 2 vòng sửa mỗi lượt khi bản vẽ có lỗi.

## 4. Các thread (rà soát 23/11/2026)

| Thread | Phạm vi | Nhánh | Đã làm | Trạng thái | Chi phí* |
| --- | --- | --- | --- | --- | --- |
| [Luồng chính](https://claude.ai/code/session_01D56HmELvEuaLYUjB1TYfNq) | Điều phối, tổng hợp | `claude/wizardly-heisenberg-ugup5c` | Tính năng tới 0.9.3, rà soát, tổng quan, giao việc 0.9.6 / 0.9.7, hướng dẫn cập nhật máy chủ Google | Rảnh | ~$456 |
| [Gộp nhánh & phát hành](https://claude.ai/code/session_01D56HmErdvF4wWAbxpf9F5t) | Gộp, bộ cài thử, phát hành | `claude/release` (từ 25/11; tới v0.9.8 là `claude/release-0.9.5`, giữ lại không xóa) | Phát hành v0.9.5, **v0.9.6, v0.9.7** | Xong | ~$62 |
| [Bảo mật, khóa key & thiết bị](https://claude.ai/code/session_01D56HmEsRHYufkFu48qFmGR) | Key, kích hoạt, Apps Script / Sheet | `claude/device-management` | Khóa key, quản lý thiết bị, tách `BiMat.gs`, rà bảo mật đẩy skill | **Chờ cậu:** mã máy Disabled | ~$92 |
| [Đẩy skill theo máy](https://claude.ai/code/session_01D56HmERgjnrwP5MTbkGKro) | Gán skill theo mã máy | `claude/day-skill-theo-may` | Đẩy skill, nhãn, giữ bản gốc khi sửa (đã vào 0.9.6) | Xong. Dòng "chờ đồng ý" trên thread là tin cũ | ~$13 |
| [Tự kiểm trước khi báo xong](https://claude.ai/code/session_01D56HmJy4Urvum4vU5EmdwS) | Tự kiểm bản vẽ, bắt điểm, áp chuẩn | `claude/tu-kiem-tra` | 14 mã, bắt điểm, áp chuẩn lúc vẽ (đã vào 0.9.6) | Xong | ~$21 |
| [Deploy Product](https://claude.ai/code/session_01D56HmJHQm1fpoFEZMUFKof) | Kho chứa code chờ xuất bản, nhắc cậu mỗi tuần | `claude/deploy-product` | Tạo 03/12; 08/12: 8 phần đã ra ở 0.9.14 (nhánh `claude/deploy-product-build1` @4b323d0); kho @127bc97 còn phần 5 (bộ cài) chờ; sổ `docs/deploy-product.md` | Phần 5 chờ cậu quyết. Nhắc cậu thứ Năm hằng tuần 8:43 | — |
| [Nghiên cứu Skill](https://claude.ai/code/session_01D56HmG6vg6SvpZDrVxxKT7) | Nghiên cứu, đề xuất về Skill | `claude/nghien-cuu-skill` | `docs/nghien-cuu-skill.md`, viết lại 3 skill mẫu, bảng chữ MEP / hạ tầng (03/12, @7aefee9) | Xong, chờ gộp vào 0.9.14. Chuẩn công ty: khi cậu có thì thay số khung | ~$9 |
| [Lưu trữ bộ cài](https://claude.ai/code/session_01D56HmGL5w4NCZNzEyatioe) | Sổ `bo-cai/luu-tru-bo-cai.md` | `claude/luu-tru-bo-cai` | Ghi đủ tới v0.9.7 | Xong | ~$9 |
| [QnA](https://claude.ai/code/session_01D56HmGkaq6YFfr46Xdigci) | Hỏi đáp về plugin, không sửa code | — | Chuyển lỗi cài đè (→ 0.9.7) | Rảnh | ~$19 |
| [Dùng thử & Autodesk](https://claude.ai/code/session_01D56HmGdeNRHtH8Vob4cXGr) | Bản dùng thử AutoCAD, case Autodesk 26568211 | — | Bản dùng thử từ 10/11, khoảng 30 ngày | Rảnh | ~$1 |
| [Giao diện & UX](https://claude.ai/code/session_01D56HmHQPBueRAkYDSecN9n) | Khung chat, theme, tiến độ từng bước | `claude/ux-autocad` | Giao diện tới 0.9.5 (đã gộp) | Tách `ChatControl.cs` + `ChatController.cs` xong 03/12 (@a162854), chờ gộp | ~$11 |
| Cài đặt plugin, Kiểm thử, AutoCAD 2026/2027 | — | (đã gộp) | — | Đã lưu trữ 18/11 | ~$16 |

\* Số hệ thống ghi nhận cho từng thread, quy đổi theo giá API. Tổng cộng khoảng **$709**; luồng chính chiếm ~64 % vì ngữ cảnh dài.
Việc mới nên làm ở thread ngắn.

Project "Agent to AutoCAD Full" chạy riêng, nằm ngoài danh sách này. Quy tắc làm việc và danh bạ thread: [`CLAUDE.md`](../CLAUDE.md).
Sửa tiếp thì làm trên nhánh mới tách từ `main` (v0.9.7).

## 5. Plugin làm gì

ClaudeCAD thêm khung chat (palette) vào AutoCAD. Người dùng gõ yêu cầu bằng tiếng Việt, ví dụ "vẽ mặt bằng phòng 4×6 m, tường
220, cửa đi 900". Claude đọc bản vẽ đang mở rồi vẽ, sửa, đo hoặc trả lời ngay trên bản vẽ. Mọi thay đổi của một lượt gộp
thành một bước hoàn tác.

| Nhóm | Chi tiết |
| --- | --- |
| Vẽ và sửa | Hơn 90 lệnh cho Claude:<br>• hình học: đường, polyline, cung;<br>• chú thích: chữ, kích thước, hatch;<br>• tổ chức bản vẽ: block, layer, style;<br>• chỉnh sửa: fillet / chamfer, di chuyển / xoay / sao chép / xóa;<br>• zoom…<br><br>Có lệnh gộp nhiều thao tác một lần để vẽ nhanh.<br>• Từ 0.9.6: bắt điểm theo đối tượng (đầu, giữa, tâm, giao…), không vẽ lên layer 0 / layer ngoài chuẩn, tự tạo layer chuẩn, chiều cao chữ theo tỷ lệ in |
| Hiểu bản vẽ | Đọc layer, đối tượng, đơn vị; đo, đếm; biết người dùng đã sửa tay gì giữa các lượt |
| Theo chuẩn công ty | Skill là file `.md` mô tả quy chuẩn. Có 3 skill mẫu: kiến trúc, MEP, hạ tầng (tự cập nhật nếu khách chưa sửa). Mỗi đoạn chat chọn skill riêng. Từ 0.9.6: chủ plugin đẩy skill tới từng máy qua Sheet; nhãn Admin / Default / You |
| Tự kiểm (0.9.6) | Trước khi báo xong, Claude đo lại bản vẽ theo 14 mã lỗi (điểm không khớp, layer / thuộc tính, chữ / dim, hình học, thiếu / thừa), tự sửa tối đa 2 vòng; còn lỗi thì liệt kê. Thẻ Tự kiểm trong khung chat |
| Nhập yêu cầu | • `/` chọn mẫu lệnh, `@` gọi tên layer / block;<br>• chọn đối tượng hoặc lấy điểm trên bản vẽ;<br>• đính ảnh phác thảo, chụp vùng bản vẽ;<br>• giới hạn layer được sửa |
| Macro | Lưu một lượt vẽ ưng ý rồi chạy lại mà không cần Claude, không tốn token |
| An toàn | • Hỏi trước khi xóa / sửa nhiều đối tượng (có xem trước); việc nhiều bước thì trình kế hoạch trước.<br>• Hoàn tác cả lượt bằng một lần U.<br>• Lưu bản sao DWG 30 phút một lần, giữ 10 bản.<br>• Chế độ "Chỉ xem".<br>• Dữ liệu bản vẽ không bao giờ được coi là lệnh |
| Giao diện | • Màu và font theo theme AutoCAD.<br>• Hàng nút icon có tooltip.<br>• Thu gọn còn ô nhập; tự mở lại khi cần xác nhận.<br>• Icon và bong bóng thông báo trên thanh trạng thái.<br>• Gửi thêm ý khi Claude đang làm; Esc để dừng.<br>• Hiện tiến độ từng bước |
| Tài khoản AI | Claude Pro / Max hoặc API key Anthropic; xem hạn mức đã dùng |

**Cách chạy:**
1. Plugin gom ngữ cảnh: bản vẽ, đối tượng đang chọn, layer, ghi chú dự án, skill, phần đã sửa tay.
2. Plugin gửi ngữ cảnh qua named pipe cho trợ lý. Trợ lý là một tiến trình Node chạy cạnh AutoCAD, dùng Claude Agent SDK.
3. Trợ lý chuyển từng lệnh Claude chọn về cho plugin.
4. Plugin thực hiện lệnh trong AutoCAD và trả kết quả lại.

| Thành phần | Công nghệ |
| --- | --- |
| Plugin | C# / WPF. Ba bản build:<br>• .NET Framework 4.8: AutoCAD 2022–2024 (R24.1–R24.3);<br>• .NET 8: AutoCAD 2025–2026 (R25.0–R25.1);<br>• .NET 10: AutoCAD 2027 (R26.0) |
| Trợ lý | Node.js + TypeScript, Claude Agent SDK. Node đi kèm bộ cài |
| Bộ cài | `ClaudeCAD-Setup.exe` (Inno Setup), một bộ chung cho 2022–2027. Có trang kích hoạt và trang đăng nhập Claude. Cài ngầm: `/VERYSILENT /KEY=<key>` |
| Kích hoạt | • Mỗi máy có mã `CC-XXXX-XXXX-XXXX`, được cấp giấy phép có chữ ký số.<br>• Chủ plugin duyệt hoặc khóa từng máy trong Google Sheet "Thiết bị" (Active / Disabled / Chờ duyệt).<br>• Máy chủ: Apps Script, gồm `Code.gs` (không bí mật) + `BiMat.gs` (bí mật) |

**Lệnh:**
- `CLAUDECHAT` (tắt `CC`, hoặc `Ctrl+Shift+Space`): mở khung chat;
- `CLAUDECHATRESTART`: khởi động lại trợ lý;
- `CLAUDECHATUPDATE`: cập nhật;
- `CLAUDECHATSELFTEST`: tự kiểm tra;
- `CLAUDECHATLOG`: mở log.

Khi lỗi, vào ⚙ ▸ *Gửi báo cáo lỗi* để tạo file .zip (không chứa nội dung chat, bản vẽ hay key).

**Dữ liệu:** lịch sử chat, cài đặt, macro và các bản sao lưu nằm trên máy (`%LocalAppData%\ClaudeCAD`). API key được mã hóa
theo tài khoản Windows. Chỉ nội dung yêu cầu và dữ liệu bản vẽ cần cho lượt đó được gửi tới Claude.

**Kiểm thử tự động:**
- 264 test lõi, 186 test trợ lý, UI test WPF trên Windows;
- build cả 3 bản .NET và bộ cài mỗi lần CI chạy.

**Giới hạn:**
- Cần mạng và phụ thuộc hạn mức tài khoản Claude.
- Không chạy trên AutoCAD LT.
- AutoCAD sau 2027 sẽ không tự nạp cho tới khi được khai báo.
- Nhiều mục chỉ kiểm được trên AutoCAD thật (theme, thanh trạng thái, chọn đối tượng, phím tắt, kích hoạt). Các mục này còn
  "chưa chạy" trong `test-log.md`.

## 6. Lịch sử phiên bản

| Phiên bản | Nội dung | Trạng thái |
| --- | --- | --- |
| 0.4 – 0.9.3 | Khung chat 20+ tính năng, skill, macro, phiên bản 30 phút, ghi nhận sửa tay, chọn layer, báo cáo lỗi, tài khoản AI, đăng nhập trong bộ cài | Đã phát hành (v0.9.3 ngày 09/11) |
| 0.9.5 | • Khóa key theo máy + quản lý thiết bị.<br>• ~30 bản sửa sau rà soát, rồi 3 đợt sửa tiếp.<br>• Skill theo đoạn chat.<br>• Giao diện kiểu AutoCAD.<br>• AutoCAD 2026 / 2027.<br>• Checklist thử thật + tự kiểm tra mở rộng | Đã phát hành 18/11 |
| 0.9.6 | • Đẩy skill theo máy, nhãn Admin / Default / You.<br>• Tự kiểm bản vẽ 14 mã, bắt điểm theo đối tượng, áp chuẩn lúc vẽ.<br>• 3 skill mẫu viết lại + tự cập nhật. Chi tiết: [`tong-quan-plugin-0.9.6.md`](tong-quan-plugin-0.9.6.md) | **Đã phát hành 22/11** (PR #7, `main` @8e38ee5, run 45034681870). Chưa thử trên AutoCAD thật |
| 0.9.7 | Bộ cài: khi cài đè mà AutoCAD đang mở thì hỏi Thử lại / Hủy, dừng tiến trình của plugin. Plugin và trợ lý giống 0.9.6 | Đã phát hành 22/11 (PR #8). Chưa thử trên Windows thật |
| 0.9.12 | Thời hạn sử dụng cho từng máy (thread bảo mật, `claude/device-management` @70d0028) | Đã phát hành 01/12 (PR #17, `main` @1c0a93b), không qua bộ cài thử. Chưa thử trên máy thật (K-25 … K-29). Máy chủ Google: cậu tự dán theo hướng dẫn thread bảo mật |
| 0.9.11 | 3 skill mẫu hỏi thông số trước khi vẽ; tool `set_chat_standard` (thông số đã xác nhận theo đoạn chat, công cụ vẽ + `verify_drawing` dùng thay bảng skill); system prompt thêm ngoại lệ. Danh sách tool 134.468 / 135.000 ký tự | Đã phát hành 01/12 (PR #16, `main` @b27fff1), không qua bộ cài thử. Chưa thử trên AutoCAD thật (checklist phần K) |
| 0.9.10 | Như 0.9.9 + nút Tải về chỉ hiện khi bộ cài có thật, lệnh CLAUDECHATUPDATE đọc latest.json mới. Ra số mới để mọi máy 0.9.9 được báo cập nhật | Đã phát hành 30/11 (PR #15, `main` @220e1bc). Chưa thử trên AutoCAD thật |
| 0.9.9 | 10 tool vẽ 2D mới (92 → 102): stretch / break / lengthen / align, matchprop, draw order, overkill, tường đôi, lưới trục, ghi chú thêm, divide / measure, group / region, nhập file; hatch bằng điểm; undo N lượt; `verify_drawing` 16 mã. Kế hoạch: [`ke-hoach-nang-cap-tool-2d.md`](ke-hoach-nang-cap-tool-2d.md) | Đăng 29/11 (PR #11); đăng lại 30/11 (PR #12, `main` @1123803) có thêm Quản lý thiết bị bản 2. Không qua bộ cài thử. Chưa thử trên AutoCAD thật (checklist phần J) |
| 0.9.8 | Skill từ .docx; skill từ Google Docs qua Sheet (máy chủ chỉ xem Drive); sửa skill chọn cách mở (Word / ứng dụng khác, popup Tạo skill mới); nút ⌄ xem skill. Chi tiết: [`tong-quan-plugin-0.9.8.md`](tong-quan-plugin-0.9.8.md) | Đã phát hành 25/11 (PR #9). Chưa thử trên AutoCAD thật |

## 7. Tài liệu khác

- `bo-cai/README.md`: cài đặt và lịch sử phiên bản cho người dùng.
- `huong-dan-su-dung.md`: hướng dẫn sử dụng cho người dùng cuối (bản nháp, chưa đối chiếu giao diện thật).
- `checklist-thu-that.md`: checklist thử trên AutoCAD thật.
- `test-log.md`: kết quả kiểm thử.
- `autocad-2026-2027.md`: chi tiết hỗ trợ AutoCAD 2026 / 2027.
- `ux-autocad.md`: thiết kế giao diện.
- `palette-features.md`: từng tính năng khung chat.
- `skills/README.md`: cách viết skill.
- `trang-thai/*.md`: trạng thái từng nhánh lúc gộp.

## 8. Nhật ký hằng ngày

*Dòng mới thêm lên đầu, giữ 14 ngày gần nhất.*

| Ngày | Tình hình |
| --- | --- |
| 16/12 | Kho `claude/deploy-product` đã nhận phần chờ thứ 4 "3 skill test lại": merge @501a628, đầu nhánh @f22258c, phiên bản vẫn 0.9.15. Luồng chính đã kiểm: CI Windows `release:false` run 49690867539 = success trên @d46eb24, commit sau đó chỉ đổi sổ `docs/deploy-product.md`; @89749af nằm trong kho; không còn dấu xung đột. Test trợ lý 341 đạt / 12 bỏ qua (trước 3) là số thread báo; 9 bỏ qua thêm là 3 kiểm tra dành cho skill vẽ tự bỏ qua với 3 skill chỉ đọc mới (đã xem `agent/test/skills.test.ts`), không test nào của skill vẽ bị tắt. Kho có 4 phần chờ: bản sửa bộ cài, Thư mục làm việc, giới hạn ảnh, 3 skill test lại. Thread "Gửi file vào khung chat" tách nhánh từ kho @d46eb24 nên đã có cả 4 phần. |
| 16/12 | QnA chuyển việc mới cậu đã chốt phạm vi: "gửi file PDF / Word / Excel vào khung chat" (bật cho mọi máy; file dưới ~25.000 ký tự nhúng chữ, dài hơn Claude đọc từng phần bằng tool; 10 file mỗi tin, 7 MB mỗi file, 45 MB mỗi tin chung với ảnh, không đếm vào mốc 60 / 90; PDF scan chỉ báo chưa đọc được). Luồng chính kiểm trên kho: `FolderReader` chia đoạn 25.000 ký tự, trần 20 MB; `PdfText` nhận biết scan và mật khẩu; kéo thả file không phải ảnh đang bị bỏ qua; bộ đọc xlsx chưa xử lý ô ngày tháng và ô gộp. Cậu chọn "Mở thread mới": thread "Gửi file vào khung chat" (`session_01D56HmFxZPm6buQFFvSRW5R`, Sonnet / medium), nhánh `claude/gui-file-khung-chat` tách từ kho @48b1836. Ước 4–6 giờ + 1–2 vòng CI. Lưu ý: tính năng bật mọi máy nên rủi ro thư viện PDF đụng DLL AutoCAD 2022–2024 (R5b) chạm mọi máy; thread phải hỏi cậu về trần tổng ký tự nhúng mỗi tin (10 file ngắn có thể tới 250.000 ký tự). |
| 16/12 | Thread Nghiên cứu Skill báo xong việc cậu giao trực tiếp: 3 skill "test lại" nhãn Default (`test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang`) và `docs/bo-test-dim.md`. Nhánh `claude/nghien-cuu-skill` @89749af (tách từ `main` @d611963), 14 file, +412 / −10; code chỉ thêm 3 tên vào `SkillStore.BuiltinNames`; không đụng `installer/`, `activation/`, không đổi phiên bản. Luồng chính đã kiểm: CI Windows `release:false` run 49688338006 = success đúng @89749af; gộp thử vào kho @48b1836 có 1 xung đột ở `bo-cai/README.md` (giữ cả hai bên). Số test (lõi 369/369, trợ lý 315 đạt / 12 bỏ qua) là số thread báo, luồng chính không chạy lại. Đã chuyển thread Deploy Product gộp vào kho thành phần chờ thứ 4; chưa ra bản, chưa thử trên AutoCAD thật. |
| 15/12 | Cậu quyết: chưa ra bản 0.9.16. Kho `claude/deploy-product` @48b1836 giữ 3 phần chờ (bản sửa bộ cài, "Thư mục làm việc" kèm đọc ảnh + chọn phạm vi, giới hạn ảnh khung chat); không thread nào đang chạy. |
| 15/12 | Phần chọn phạm vi đọc của "Thư mục làm việc" đã vào kho `claude/deploy-product` @48b1836 (merge @69f9621). Xung đột ở `ChatController.Sending.cs` đã gộp giữ cả hai bên (đặt lại bộ đếm ảnh + xóa phạm vi khi bắt đầu đoạn chat mới). CI Windows 49451959304 xanh ở @a8a0750; commit sau đó chỉ sửa sổ. Phiên bản vẫn 0.9.15, chưa ra bản. Kho vẫn 3 phần chờ: bản sửa bộ cài, "Thư mục làm việc", giới hạn ảnh. |
| 15/12 | "Thư mục làm việc": cậu yêu cầu trực tiếp ở thread đó thêm chọn phạm vi đọc. Xong trên `claude/thu-muc-lam-viec` @02ccccf (code @ddddac9), CI Windows 49450134670 xanh. Bấm chip 📁 mở cây thư mục, tick thư mục con / từng file; plugin chặn file ngoài phạm vi ở cả 3 tool `folder_*`; phạm vi lưu theo đoạn chat. Phiên bản vẫn 0.9.15. Gộp thử với kho có 2 xung đột do kho vừa nhận giới hạn ảnh: `ChatController.Sending.cs` (giữ cả hai bên) và `docs/test-log.md`. Đã chuyển sang Deploy Product kèm cách gộp. |
| 15/12 | "Giới hạn ảnh khung chat" đã vào kho `claude/deploy-product` @bcb54b5 (merge @3e3aa7d, không xung đột). CI Windows 49448760775 xanh ở @338ee95; commit sau đó chỉ sửa sổ. Phiên bản vẫn 0.9.15, chưa ra bản. Kho có 3 phần chờ cậu quyết xuất bản: bản sửa bộ cài, "Thư mục làm việc", giới hạn ảnh. Còn phải thử thật checklist phần S. |
| 15/12 | "Giới hạn ảnh khung chat" xong trên `claude/gioi-han-anh` @61b5fa5 (code @7c8644a), CI Windows 49446802042 xanh; @61b5fa5 chỉ sửa test-log. 10 ảnh mỗi tin, ≤ 7 MB mỗi ảnh (JPEG giảm chất lượng dần thay vì báo lỗi), ≤ 45 MB mỗi tin, cả đoạn chat cảnh báo 60 / chặn 90 (đếm cả `capture_view`, `folder_read`), giữ 1568 px; hằng số ở `Core/ImageLimits.cs`. Phiên bản vẫn 0.9.15, không đụng bộ cài. Thread báo cậu đã quyết: không thêm trần dung lượng cả đoạn chat (thread đo CLI của SDK tự nén ảnh còn ~0,3–0,7 MB), không nhắc token; code không có đường Bedrock. Còn phải thử thật checklist phần S. Đã chuyển sang Deploy Product. |
| 15/12 | Việc mới từ QnA: nâng giới hạn ảnh khung chat theo mức cậu chốt 15/12 (5 → 10 ảnh mỗi tin; 3,5 → 7 MB mỗi ảnh; ≤ 45 MB mỗi tin; cảnh báo 60 / chặn 90 ảnh cả đoạn chat; giữ 1568 px). Đã đối chiếu tài liệu vision của Anthropic: 10 MB mỗi ảnh sau base64, 100 / 600 ảnh mỗi request, 128 MB mỗi request. Điểm hở: giới hạn theo số ảnh không chặn được trần 128 MB khi nhiều ảnh nặng; thread sẽ kiểm và báo phương án. Cậu chọn mở thread mới: "Giới hạn ảnh khung chat" `session_01D56HmJV5jkGwFBJjr5QBok`, nhánh `claude/gioi-han-anh` tách từ kho, Sonnet / medium; được mở file khung chat cần thiết. |
| 13/12 | Bước thử đọc PDF trên .NET Framework 4.8 đã vào kho `claude/deploy-product` @b081f57 (merge @11d0802, gộp sạch). CI Windows 49094994310 xanh ở @4b0763c, bước "PDF reading on .NET Framework 4.8" đạt ngay trên kho; commit sau đó chỉ sửa sổ. Phiên bản vẫn 0.9.15, chưa ra bản; kho vẫn 2 phần chờ. Còn phải thử trên AutoCAD 2022 thật (checklist R5b). |
| 13/12 | "Thư mục làm việc": test đọc PDF trên .NET Framework 4.8 ĐẠT trên CI (run 49092578787, nhánh `claude/thu-muc-lam-viec` @51352d7). Bước CI mới chạy chương trình thử `plugin/ClaudeCAD.Net48Probe`: nạp DLL net48 của bundle như AutoCAD, không binding redirect, đọc PDF có chữ đúng theo trang, PDF scan báo chưa đọc được. DLL đi kèm: System.Memory 4.0.2.0, System.Buffers 4.0.4.0, System.Numerics.Vectors 4.1.5.0, System.Runtime.CompilerServices.Unsafe 6.0.1.0, Microsoft.Bcl.HashCode 6.0.0.0. Vẫn phải thử trên AutoCAD 2022 thật: AutoCAD có nạp sẵn các DLL này ở phiên bản khác không (checklist R5b). Đã chuyển phần bổ sung sang Deploy Product. |
| 13/12 | "Thư mục làm việc": cậu hỏi đã thử trên máy ảo chưa. Mới chạy trên máy Windows của CI (không có AutoCAD); test lõi chỉ chạy .NET 8 nên thư viện PDF chưa từng chạy trên .NET Framework 4.8. Cậu yêu cầu thêm test đọc PDF trên .NET Framework 4.8 vào CI, trọng tâm AutoCAD 2022. Đã giao thread "Thư mục làm việc" (nhánh `claude/thu-muc-lam-viec`); test đỏ thì báo kèm phương án, không tắt test. |
| 13/12 | "Thư mục làm việc" kèm đọc ảnh đã vào kho `claude/deploy-product` @63562d5 (merge @7b600af, gộp sạch, không đụng `installer/` / `activation/`). CI Windows 49087419440 xanh ở @db88ce9; commit sau đó chỉ sửa sổ. Phiên bản vẫn 0.9.15, chưa ra bản. Kho có 2 phần chờ cậu quyết xuất bản: bản sửa bộ cài và "Thư mục làm việc". Chưa kiểm chứng: PdfPig / `System.Memory` trên AutoCAD 2022–2024, token khi đọc ảnh; khi xuất bản phải dán `Code.gs` mới. |
| 13/12 | "Thư mục làm việc": đọc ảnh xong trên `claude/thu-muc-lam-viec` @acfcf9e (code @6e21b33), CI Windows 49086313555 xanh (lõi 419/419). `folder_read` trả ảnh png / jpg / bmp / gif / tif, thu nhỏ cạnh dài ≤ 1568 px, tối đa 5 ảnh mỗi lượt. Kho đã gộp bản trước (@dcd09c4, CI 49086179150); đã chuyển phần đọc ảnh cho thread Deploy Product gộp tiếp. |
| 13/12 | "Thư mục làm việc": cậu chọn làm bổ sung đọc ảnh cho `folder_read` ngay trong đợt 1. Đã giao thread "Thư mục làm việc"; xong sẽ chuyển tiếp vào kho. |
| 13/12 | "Thư mục làm việc": phần plugin xong trên `claude/thu-muc-lam-viec` @761f2b8, CI Windows 49084870791 xanh (lõi 416/416, UI 32/32). PDF dùng PdfPig 0.1.16 (Apache-2.0). Đã chuyển cả hai nhánh cho thread Deploy Product gộp vào kho (xung đột duy nhất ở `docs/test-log.md`). Còn mở: `folder_read` chưa đọc ảnh (lệch plan đợt 1, chờ cậu quyết); rủi ro `System.Memory` trên AutoCAD 2022–2024 cần thử thật. |
| 13/12 | "Thư mục làm việc": phần plugin đã đẩy lên `claude/thu-muc-lam-viec` (@b61e2ed), CI Windows lần 3 đang chạy (49084870791; hai lần đầu đỏ do lỗi chỉ lộ trên Windows, đã sửa). **Cậu quyết: CI xanh thì đưa vào kho Deploy Product, chưa ra bản thử.** |
| 13/12 | Cậu thêm tài khoản GitHub `truongbk` vào repo, cho phép làm việc phát triển code. Cách chạy thread giữ nguyên; chủ repo vẫn là `Tieudao-dot`; merge `main` / phát hành vẫn do cậu quyết (quy tắc ở `CLAUDE.md`, mục Git và phát hành). |
| 13/12 | "Thư mục làm việc": thread bảo mật xong E + F trên `claude/device-management` (code @1254a51, tài liệu @a9a85d0, CI Windows 49083760458 xanh). Trang Sheet riêng "Thư mục làm việc", dòng có chữ ký `CCF1`, `Core/FolderSwitch.cs` gọi `FolderGate.Set`; "bật" giữ tối đa 7 ngày khi mất mạng. Chờ cậu dán `Code.gs` sau khi có bản thử (K-35 / K-36). Phần plugin (thread "Thư mục làm việc") đang làm. |
| 13/12 | Cậu duyệt plan "Thư mục làm việc", bảo triển khai. Mở thread mới "Thư mục làm việc" (`session_01D56HmG2ARnb7RPMDQnyQ2X`, nhánh `claude/thu-muc-lam-viec` từ `main` 0.9.15) làm A–D + G; thread bảo mật làm E + F (Sheet, chữ ký, cổng `FolderGate`). Cậu cho phép thread mới mở các file khung chat cần thiết. Gộp `main` / bản thử sẽ hỏi cậu khi code xong. |
| 13/12 | Tính năng "Thư mục làm việc" (QnA chuyển): plan lưu ở `docs/ke-hoach-thu-muc-lam-viec.md`, **chưa triển khai**, chờ cậu xác nhận ở luồng chính và chọn thread làm phần plugin. |
| 10/12 | Đổi quy tắc: mọi thread và tác vụ con mặc định Sonnet, mức suy nghĩ medium (CLAUDE.md). Thread đang chạy cậu tự đổi bằng `/model sonnet`, `/effort medium`. |
| 10/12 | Deploy Product nhắc tuần: không có phần mới; còn 1 phần chờ (bộ cài, phần 5). Kho gộp `main` 0.9.15: `claude/deploy-product` @127bc97, khác `main` đúng 4 file của phần bộ cài, CI 48451281035 xanh, trợ lý 312 đạt + 3 bỏ qua. Phần bộ cài không bị gỡ khi gộp. Thử thật 0.9.14 / 0.9.15 vẫn chưa ai làm. Nhắc kế tiếp: thứ Năm 17/12. |
| 08/12 | Cậu quyết **bỏ các việc tồn của bản cũ** (từ 0.9.13 trở về trước): thử thật 0.9.6–0.9.13, bài thử bảo mật 0.9.12 phần G và các mục K chưa thử. Mục "Việc còn mở" chỉ giữ việc của bản mới nhất (0.9.14 / 0.9.15) và việc không gắn với phiên bản. Sheet lúc này còn ghi B4 = 0.9.13, cậu kiểm lại sau 6 tiếng. |
| 08/12 | **v0.9.15 phát hành chính thức cho mọi máy** (cậu chọn "chính thức luôn" ở thread Gộp nhánh & phát hành): sửa lỗi trùng model dự phòng @39c5485 (`session.ts` + `agent/test/fallbackModel.test.ts`; trùng thì lấy model mặc định làm dự phòng, vẫn trùng thì bỏ dự phòng), nâng số @0329e25, PR #21 → `main` @d611963; CI 48006655441, 48008755041, 48009789399, promote 48011230149, đều xanh. Bộ cài 141 564 166 byte, SHA-256 `4D87C08A…D9D0FB`. Luồng chính đối chiếu trên GitHub: `releases/latest` = v0.9.15, không phải Pre-release, `latest.json` = 0.9.15, mã băm khớp. Sổ bộ cài đã ghi (`claude/luu-tru-bo-cai` @9959194). Chờ cậu thử D-4 trên AutoCAD thật. |
| 08/12 | **Lỗi máy khách:** thẻ đỏ "Fallback model cannot be the same as the main model", phiên chat không mở được khi ⚙ ▸ Model chọn Sonnet 5.5 (model dự phòng mặc định cũng là Sonnet 5.5; `agent/src/index.ts:83`, `agent/src/agent/session.ts:216-217`). Có từ ít nhất 0.9.9, không phải do 0.9.14. Gỡ tạm: chọn Mặc định / Opus 5.5 rồi Thử lại. QnA phát hiện, luồng chính đối chiếu code; cậu đồng ý giao sửa ngay. Đã giao thread Gộp nhánh & phát hành: sửa + test + CI, rồi hỏi cậu kiểu ra 0.9.15. |
| 08/12 | Deploy Product dọn kho sau 0.9.14: `claude/deploy-product` @229d6d2 = `main` 0.9.14 + phần 5 (bộ cài), CI 47996261625 xanh, trợ lý 303 đạt + 3 bỏ qua; sổ chuyển 10 dòng sang "Đã xuất bản". **Bẫy:** `main` có commit revert phần bộ cài (@29f6c38), gộp `main` vào nhánh còn giữ bộ cài sẽ gỡ im lặng phần đó; kho đã revert lại (@9277e3e). Làm tiếp bộ cài thì tách nhánh từ kho. |
| 08/12 | **v0.9.14 phát hành chính thức cho mọi máy** (thread Gộp nhánh & phát hành; cậu xác nhận trực tiếp ở thread đó): `claude/deploy-product-build1` @4b323d0 + nâng số → PR #20 → `main` @9a5e6b7; CI nhánh 47993156026, `main` 47994255114, promote 47995515273, đều xanh. Bộ cài 141 553 387 byte, SHA-256 `74C03FA6…4151EC`. Luồng chính đối chiếu trên GitHub: `releases/latest` = v0.9.14, không phải Pre-release, `latest.json` = 0.9.14, mã băm bộ cài khớp. 8 phần chưa thử AutoCAD thật. Thread Lưu trữ bộ cài đã ghi sổ (`claude/luu-tru-bo-cai` @cf1e166); đã nhắn Deploy Product. |
| 08/12 | Trên thread Deploy Product, cậu chọn **build 0.9.14 từ 8 phần của kho** (1, 2, 3, 7, 8, 9, 10, 11; để lại phần 5 bộ cài) và **phát hành chính thức cho mọi máy, không qua bản thử**. Nhánh `claude/deploy-product-build1` @4b323d0 (revert phần installer @29f6c38), CI 47990712925 xanh, test trợ lý 293 đạt + 3 bỏ qua (ít hơn kho 10 test vì `installer-acad.test.ts` đi theo phần 5). Đã bàn giao thread Gộp nhánh & phát hành. Luồng chính đã đối chiếu: câu trả lời "Chính thức luôn cho mọi máy" có trong nhật ký thread Deploy Product; khác biệt giữa nhánh build và kho chỉ gồm installer, test của installer và tài liệu. |
| 08/12 | Deploy Product nhận **phần 11** (giảm token đợt 4b): merge `claude/tu-kiem-tra` @587328c (chứa @8df4e63 + ghi chú hủy đo, chỉ tài liệu), merge commit @df04946, kho @0ac3199, CI 47977855624 xanh, không đổi phiên bản. Kho nay **11 phần** chờ, 9 phần có code chưa thử máy thật (thêm checklist phần Q, TOK-1…6). `npm run measure-real` nằm trong kho nhưng chưa chạy, không cần key. Nhắc tuần: thứ Năm 10/12. |
| 08/12 | Cậu đồng ý **chuyển gói giảm token 4b vào kho Deploy Product** (phần 11): `claude/tu-kiem-tra` @66d0b13 + @8df4e63 (kết quả lệnh sửa không lặp handle, log `turn:`, checklist phần Q, script đo để lại chưa chạy). Đã giao thread Deploy Product gộp + chạy CI một lần; không nâng phiên bản, không phát hành. Chờ báo cáo. |
| 08/12 | Cậu **hủy việc đo bằng API thật**: không nhập key, không tạo biến `CLAUDECAD_MEASURE_API_KEY`, không đào sâu thêm hướng giảm token. Đã báo thread Tự kiểm dừng chờ; script `npm run measure-real` để lại chưa chạy. Phương án tắt dòng attribution của SDK (C-1) chỉ ghi nhận, không làm. Phần đã xong (@66d0b13 + @8df4e63) nằm trên `claude/tu-kiem-tra`, chưa vào kho Deploy Product, chờ cậu quyết. |
| 08/12 | Tự kiểm xong 3 hướng mới, `claude/tu-kiem-tra` @66d0b13 (CI 47973294081 xanh) + @8df4e63 (script đo API thật, chưa CI). **Kết quả lệnh sửa không lặp handle:** sửa 180 chữ 73,2k → 71,0k (−3,1 %). **Log `turn:`** + `npm run read-usage` + checklist phần Q để đo token suy nghĩ. **Cache giữa các bản vẽ:** phần cố định ~13,8k giống từng byte trừ một dòng header theo đoạn chat nằm trước điểm cache; chưa xác nhận API có tính dòng này không; phương án C-1 (tắt header, ước 16k–26k mỗi đoạn chat mới) chờ số thật và chờ duyệt. `npm run measure-real` viết sẵn, **chờ cậu nhập key** `CLAUDECAD_MEASURE_API_KEY`. Chưa chuyển kho Deploy Product (chờ đo xong, hỏi cậu một lần). |
| 08/12 | Cậu chọn **đo token thật trên đám mây** (API thật, bản vẽ giả lập, không phát hành bản thử). Key của Claude API không nhập được qua form kín; cậu tự nhập vào biến môi trường `CLAUDECAD_MEASURE_API_KEY` của môi trường "Mặc định" (mọi thread đọc được; khuyên key riêng, hạn mức thấp, xóa sau khi đo). Thread Tự kiểm viết sẵn chế độ đo API thật, **chưa chạy** tới khi luồng chính báo key đã có; trần chi khoảng 5 USD. |
| 08/12 | Luồng chính nêu 6 hướng giảm token ngoài T1–T9 (bớt số lần gọi mỗi lượt; sửa hàng loạt theo bộ lọc; kết quả lệnh sửa không lặp handle; đo token suy nghĩ trên máy thật; kiểm cache dùng chung giữa các bản vẽ; dọn kết quả đọc cũ). Cậu chọn làm trước **3 hướng**: kết quả lệnh sửa không lặp handle (code), chuẩn bị đo token suy nghĩ (bổ sung log + cách đọc), kiểm cache giữa các bản vẽ (chỉ kiểm, chưa sửa). Đã giao thread Tự kiểm. Lưu ý: bản 0.9.13 đã phát hành **không có** dòng log `usage`, nên đo thật cần bản mới cài trên máy cậu (chờ cậu chọn cách). |
| 07/12 | Cậu đồng ý chuyển T4 vào kho. Deploy Product nhận **phần 10**: merge @2ca2c1f, kho @8541bab, CI 47842408628 xanh, không đổi phiên bản. Kho nay **10 phần** chờ. Skill `kiem-tra-cau-truc-ban-ve` đổi 1 dòng (dặn dùng `all_layers`), sha256 nay 73d95ef6… thay cho 0ffb9dfb… (đã báo cậu, chờ cậu có ý kiến). |
| 07/12 | Tự kiểm xong **T4**: `claude/tu-kiem-tra` @0a4441d (đã gộp kho @432704b), CI 47839399400 xanh. Đo: rà soát file lớn 97,1k → 63,9k (−34 %), sửa 180 chữ −2 %. Lõi 366/366, trợ lý 296 đạt + 3 bỏ qua sẵn có. Checklist phần P. **Chưa vào kho Deploy Product**: chờ cậu đồng ý chuyển. |
| 07/12 | Cậu duyệt **T4** (kết quả lệnh đọc bản vẽ gọn hơn: `list_layers` bỏ trường mặc định, `list_entities` mặc định 50 + làm tròn, bảng theo layer lấy 30 dòng lớn nhất, `list_block_defs` gọn). Đã giao thread Tự kiểm, nhánh `claude/tu-kiem-tra`, theo quy tắc thường (quyền tự chấp thuận đã hết). Chưa duyệt: T3, T6, T7, T8, T9. Ghi nhận khi đọc code (chưa thử thật): chat tạo trên bản vẽ chưa lưu không đi theo file sau khi lưu và mở lại (thuộc thread UX, chưa giao). |
| 07/12 | Cậu yêu cầu **hoãn, luồng chính không tự giao việc nữa**: chỉ giao khi cậu nói rõ. Quyền tự chấp thuận tới 22:00 coi như hết. Giảm token còn T3, T4, T6, T7, T8, T9 chưa làm, chờ cậu chọn. |
| 07/12 | Deploy Product nhận **phần 9** (4a + nút Nén ngay): merge @49e49b6, kho @432704b, CI 47824221985 xanh, không đổi phiên bản. Kho nay **9 phần** chờ cậu quyết xuất bản. Deploy Product không có tác vụ tự chấp thuận. |
| 07/12 | Tự kiểm xong **đợt 4a** (3873e3a, CI 47819532614 xanh; request phụ SDK 38→0, lượt nhỏ −34 %, sửa 180 chữ −31 %, chat 12 lượt −26 %) và **nút [Nén ngay]** khi hội thoại >600k token (5372299 + fad39f2, CI 47821984369 xanh), nhánh `claude/tu-kiem-tra` @d0641da. Cậu tự chấp thuận tới 22:00: mở `ChatController.Ipc.cs`, `ChatController.Sending.cs`, `UI/ChatControl.Compact.cs`; tạo `ChatController.Compact.cs`; 2 lần CI release:"false". Luồng chính (tự duyệt) chuyển vào kho Deploy Product làm phần 9. Chưa thử máy thật (checklist N, O). |
| 07/12 | Cậu yêu cầu: hội thoại vượt 600k token thì khung chat hiện thông báo đề nghị nén kèm nút **[Nén ngay]** (gửi `/compact`). Đã giao thread Tự kiểm, làm sau đợt 4a, cùng nhánh `claude/tu-kiem-tra`; xong chuyển vào kho Deploy Product. Nén tự động (4c) vẫn chưa duyệt. |
| 07/12/2026 | Thread Tự kiểm xong đo + kế hoạch giảm token đợt 4 (`claude/tu-kiem-tra` @e77502e, `docs/ke-hoach-giam-token-dot-4.md`): request phụ của SDK ~1/3 chi phí lượt nhỏ; kết quả lệnh đọc ~1/2 chi phí rà soát; lịch sử chat không tự nén (ngưỡng 967k). Chủ dự án **duyệt đợt 4a** (T1 đặt `title`, T2 tắt `promptSuggestions`, T5 `edit_text` nhiều handle; ước lượt nhỏ −34 %, sửa hàng loạt −35 %); **chưa duyệt** 4b, 4c, skill gọn. Đã giao thread Tự kiểm code 4a. |
| 07/12/2026 | Chủ dự án hỏi còn chỗ giảm token không; chọn **đo + lập kế hoạch đợt 4, chưa code**. Đã giao thread Tự kiểm (`claude/tu-kiem-tra`): đo phần thay đổi theo lượt (kết quả tool, ảnh, lịch sử chat, preamble, skill) trên máy chủ giả, viết `docs/ke-hoach-giam-token-dot-4.md`, chờ chủ dự án duyệt. |
| 07/12/2026 | Chủ dự án (qua thread QnA) yêu cầu thêm skill **`kiem-tra-cau-truc-ban-ve`** (rà soát cấu trúc file DWG, chỉ đọc) vào nhóm Default, giữ nguyên bản gốc (4975 byte, sha256 0ffb9dfb…; luồng chính đã kiểm hash khớp). Đã chuyển thread Nghiên cứu Skill: merge kho vào nhánh, thêm skill, cập nhật test / README, CI, rồi gộp vào kho Deploy Product. **Xong ở thread Skill:** `claude/nghien-cuu-skill` @d183815 (đã chứa kho), hash khớp, CI Windows xanh run 47803553221; 3 test chỉ dành cho skill vẽ bỏ qua với skill chỉ đọc này. Đã chuyển kho gộp làm phần 8. **Đã vào kho:** `claude/deploy-product` @e1e76dc, CI Windows xanh run 47805883454; kho có 8 phần chờ. Chủ dự án chọn "giữ nguyên, chờ thêm", chưa xuất bản. |
| 07/12/2026 | Thread Bảo mật xong **"Kiểm tra cập nhật ngay"** (công cụ `check_updates` + ⚙ ▸ Trợ giúp ▸ ⟳ Kiểm tra cập nhật; máy chủ Google không đổi): `claude/device-management` @90e599a (code @b097379), CI Windows xanh run 47738831830, chưa thử thật (K-34). Đã chuyển sang kho Deploy Product làm phần thứ 7; chưa nâng phiên bản. **Chưa gộp được:** xung đột code với bản đã tách file khung chat (kho @1fda92f vẫn sạch); đã chuyển lại thread Bảo mật để merge kho vào nhánh và áp lại 5 chỗ theo file đã tách. **Đã áp lại:** `claude/device-management` @f8f3607, CI Windows xanh run 47740610992; chuyển thread Deploy Product gộp. **Đã vào kho:** `claude/deploy-product` @d5d5b01, CI Windows xanh run 47743225518; kho nay có 7 phần chờ, số phiên bản không đổi. |
| 04/12/2026 | Soạn báo cáo chi tiết cho chủ dự án dạng trang xem trước: tính năng plugin 0.9.13, quản lý thiết bị, bảo mật, phần đã / chưa thử thật, 6 phần trong kho Deploy Product. Trang riêng tư: https://claude.ai/artifact/SrW7xtE55TyZ5Vf9QcHGgy (nguồn: `docs/tong-quan-plugin-0.9.12.md`, `docs/deploy-product.md`, `docs/test-log.md`). |
| 04/12 | Thread bảo mật ghi K-33 đạt (@de7340d); kho Deploy Product gộp bản sửa công thức máy chủ (@594e074, trợ lý 277/277, không cần CI Windows). Kho có 6 phần chờ |
| 04/12 | Cậu dán `Code.gs` bản sửa công thức (@7a4bae4), chạy `kiemTra`, Phiên bản mới và báo "mọi thứ đều oke": trang Tổng quan hết `#ERROR!`, B4 = 0.9.13. Ping từ cloud `ready:true`. Nhờ thread bảo mật ghi K-33 |
| 04/12 | Thread bảo mật tìm ra nguyên nhân `#ERROR!` trang Tổng quan: bảng tính ngôn ngữ Việt Nam đọc công thức với `;` và `\\`, máy chủ luôn ghi `,`; cột "Còn lại (ngày)" và tô màu có thể cũng hỏng. Sửa @7a4bae4 (`Code.gs.template` tự dò dấu, viết lại ô lỗi, `kiemTra` ghi B4 + lần đọc GitHub vào nhật ký), chỉ ảnh hưởng hiển thị. Chờ cậu dán `Code.gs` + `kiemTra` + Phiên bản mới, kiểm K-33 |
| 04/12 | Cậu gửi ảnh trang Tổng quan của Sheet: B4 vẫn 0.9.12 (chưa tới lượt làm mới 6 giờ; hướng dẫn chạy `caiDat`); các ô công thức B7–B9, D7, H7, L7, A13 hiện `#ERROR!`, B10 đúng. Nghi công thức ghi bằng dấu phẩy không hợp ngôn ngữ bảng tính; chỉ ảnh hưởng phần thống kê hiển thị. Giao thread bảo mật tìm nguyên nhân và sửa `Code.gs.template` |
| 04/12 | Thread bảo mật ghi thêm K-32 (kênh thử) đạt theo cậu báo trực tiếp ở thread đó: trang Phiên bản có bản thử 0.9.13, máy được chọn thấy thẻ Tải về, cài 0.9.13 xong dùng ổn (`claude/device-management` @aa224bd). Thread lưu trữ bộ cài đã ghi sổ 0.9.13 (@539e860). Nhờ thread Deploy Product gộp dòng K-32 vào kho |
| 04/12 | Kho Deploy Product @1c262d2 đã có bản sửa bộ cài (merge `claude/release` @c22a70a, một xung đột tài liệu đã ghép) và ghi 0.9.13 là bản chính thức. CI Windows xanh run 47278565024, trợ lý 272/272. Kho có 5 phần chờ; 4 phần có code đều chưa thử thật |
| 04/12 | Thread Gộp nhánh & phát hành báo: cậu cũng yêu cầu phát hành 0.9.13 trực tiếp ở thread đó; lượt promote của thread (run 47277900608) báo đã mở rồi, không đổi gì. Thread có thêm bản sửa bộ cài "không chặn nâng cấp ngay sau khi đóng AutoCAD, đề nghị đóng AutoCAD" (cậu duyệt), `claude/release` @c22a70a, CI xanh run 47276690130; cậu dặn chưa ra 0.9.14. Chuyển vào kho Deploy Product |
| 04/12 | Cậu yêu cầu "public version 0.9.13". Chạy CI `promote: "0.9.13"` (run 47277619480, xanh): v0.9.13 thành bản chính thức, `releases/latest` và `latest.json` ghi 0.9.13, máy chủ ping `ready:true`. Không build lại, cùng bộ cài bản thử. Báo thread lưu trữ bộ cài ghi sổ |
| 04/12 | Thread bảo mật ghi kết quả thử thật vào `docs/test-log.md` (`claude/device-management` @72a04e1, chỉ tài liệu): ✅ 20 mục K của phần A–F; K-5, K-6, K-13 giữ chưa chạy. Chuyển commit vào kho Deploy Product |
| 04/12 | Cậu báo đã chạy bài thử bảo mật trên máy thật, "không vấn đề gì": phần A–F đạt, phần G (máy thứ hai) chưa làm; không nói rõ bản 0.9.12 hay 0.9.13, không kèm ảnh. Lỗi cũ Disabled coi như không tái hiện. Chuyển thread bảo mật ghi `docs/test-log.md` |
| 03/12 | Kho Deploy Product sẵn sàng: `claude/deploy-product` @90bf9b7 = `main` @56de15a + giảm token đợt 3 + tách file khung chat và quy tắc + bảng chữ MEP / hạ tầng. CI Windows xanh (run 47030056403), trợ lý 262/262, không đổi số phiên bản. Một xung đột ở dòng "Bản kế tiếp" của `bo-cai/README.md`, đã ghép. Cả 3 phần chưa thử AutoCAD thật |
| 03/12 | Cậu yêu cầu tạo thread **Deploy Product**: kho chứa code các bản cập nhật / tính năng mới (`claude/deploy-product`), chưa lên phiên bản mới; khoảng mỗi tuần nhắc cậu các phần đang chờ để cậu cân nhắc xuất bản. Đã tạo thread + lịch nhắc thứ Năm 8:43 (giờ Việt Nam, lần đầu 10/12). Việc đầu: gom giảm token đợt 3, tách file khung chat + quy tắc, bảng chữ MEP / hạ tầng. Từ nay phần nào xong thì luồng chính chuyển vào kho này, không ra bản thử ngay |
| 03/12 | Bảng chữ theo tỷ lệ in cho skill MEP / hạ tầng xong (`claude/nghien-cuu-skill` @7aefee9, CI Windows xanh run 47026432650; lõi 349, trợ lý 255). MEP 1:50 / 1:100 / 1:200, hạ tầng 1:200 / 1:500 / 1:1000; số liệu khung mặc định, chưa phải chuẩn công ty. Thử thật: checklist I14 / I15, test-log TK-14 / TK-15. Chưa gộp `main`; đi cùng bản thử 0.9.14 |
| 03/12 | Cậu hỏi bảng chữ cho skill MEP / hạ tầng: chưa làm (trước đó chờ chuẩn công ty). Giao thread Nghiên cứu Skill thêm bảng chữ theo tỷ lệ in (số liệu khung mặc định) vào `ve-mep`, `ve-ha-tang` trên `claude/nghien-cuu-skill`, không gộp `main`; đi cùng bản thử 0.9.14 |
| 03/12 | Tách `ChatController.cs` xong (`claude/ux-autocad` @77919c7, CI Windows xanh run 47024049312): 9 file partial, 263 thành viên trước / sau không đổi. Cậu yêu cầu trực tiếp trên thread Giao diện & UX quy tắc file khung chat (tên tiếng Việt, mở sẵn 3 file, hỏi trước khi mở file khác): `docs/ux-autocad.md` mục 15 + `CLAUDE.md` @a162854, mới có trên nhánh đó. Chưa gộp `main` |
| 03/12 | Cậu yêu cầu tách tiếp `ChatController.cs` (3.158 dòng). Giao thread Giao diện & UX, cùng nhánh `claude/ux-autocad`, cùng cách (chỉ di chuyển code, CI Windows, không gộp `main`) |
| 02/12 | Tách `ChatControl.cs` xong (`claude/ux-autocad` @753b8f9, CI Windows xanh run 46929708426): 12 file partial, 293 thành viên trước / sau không đổi, chỉ di chuyển code. Chưa gộp `main`; đi cùng một bản thử sau 0.9.13. Thread đề xuất tách tiếp `ChatController.cs` |
| 02/12 | Cậu yêu cầu tách `ChatControl.cs` (3.635 dòng) luôn, không chờ thử thật. Mở lại thread Giao diện & UX, giao tách bằng `partial class` trên `claude/ux-autocad` từ `main` @56de15a: chỉ di chuyển code, build 3 target + CI Windows, không merge `main`, không nâng phiên bản |
| 02/12 | Giảm token P3 xong (`claude/tu-kiem-tra` @c47b430, CI xanh run 46927393655; lõi 347, trợ lý 262): 31 tool luôn gửi, 77 tool nạp khi cần; phần cố định mỗi request 107.596 → 52.528 ký tự (~14,4k token, −67 % so với 0.9.12); cache không vỡ; dự phòng về P1 nếu API từ chối. Thử thật phần M (M1–M5). Cậu chọn: thử xong 0.9.13 trước rồi mới ra bản thử 0.9.14 |
| 02/12 | Cậu yêu cầu làm luôn giảm token đợt 3 (P3: hoãn nạp tool ít dùng, ước ~14k token mỗi request), không chờ phần L. Giao thread Tự kiểm; ra bản thử 0.9.14 khi cậu đồng ý |
| 02/12 | **Bản thử v0.9.13** đăng qua kênh thử (PR #19, `main` @56de15a, run 46859666654; lõi 347, trợ lý 255): giảm token P1 + sửa Disabled. Pre-release, latest vẫn 0.9.12. SHA-256 449FE062…8C913C33. **Chờ cậu:** chọn 0.9.13 cho máy thử, thử L1–L5 + K-30 … K-32; đạt thì đồng ý promote |
| 02/12 | Cậu đã dán `Code.gs` mới (kênh thử + sửa Disabled) và đồng ý ra **bản thử 0.9.13** (giảm token P1 + sửa Disabled). Thread bảo mật kiểm máy chủ thật, thread phát hành gộp + đăng Pre-release; mở cho mọi máy vẫn hỏi cậu |
| 02/12 | **Kênh thử đã vào `main`** (PR #18, @528f356, CI xanh run 46850816115, không phát hành; lõi 347, trợ lý 251): merge `main` có số mới = Release *Pre-release* (bản thử), máy được chọn trong Sheet mới nhận; `promote: "X.Y.Z"` mở cho mọi máy. Hướng dẫn: `docs/ke-hoach-kenh-thu.md`. **Chờ cậu:** dán `Code.gs` mới (mục 10) rồi đồng ý ra bản thử 0.9.13 (giảm token P1 + sửa Disabled) |
| 02/12 | Lỗi "Disabled vẫn dùng được": thread bảo mật rà xong (`claude/device-management` c1468f4, kèm kênh thử phía máy chủ 4052261; lõi 347, trợ lý 238; CI xanh). Nguyên nhân 18/11 nhiều khả năng là chu kỳ kiểm tra 6 giờ của bản ≤ 0.9.8. Lỗi thật đã sửa: mã máy 2 dòng thì Disabled ở dòng dưới bị bỏ qua; đang dùng mà lần kiểm tra trước > 15 phút thì hỏi lại; thêm chẩn đoán (⚙, status-check.txt, log). Đi cùng bản thử 0.9.13. **Chờ cậu:** dán Code.gs mới một lần trước bản thử đầu tiên |
| 02/12 | Giảm token P1 xong (`claude/tu-kiem-tra` @6bd47ec, CI xanh run 46845303672; lõi 345, trợ lý 238): phần cố định mỗi request 160.149 → 107.596 ký tự (−33 %, ~43,8k → ~29,4k token ước); danh sách tool theo test 134.468 → 81.432 / ngưỡng mới 100.000 (dư ~20 lệnh). Kế hoạch `docs/ke-hoach-giam-token-tool.md`. Cậu chọn: giữ trên nhánh, là bản đầu tiên đi qua kênh thử (thử L1–L5 trên máy cậu trước khi mở cho khách). P3 (hoãn nạp tool ít dùng) làm sau |
| 02/12 | Cậu chọn làm 3 cải thiện: (1) giảm token mỗi lượt + mở chỗ lệnh mới (danh sách tool 134.468 / 135.000 ký tự) → thread Tự kiểm; (2) kênh thử trước khi phát hành rộng → thread phát hành chủ trì, thread bảo mật phần máy chủ / plugin; (3) lỗi "Disabled vẫn dùng được" → thread bảo mật rà code + chẩn đoán. (1), (2) trình kế hoạch cho cậu duyệt trước khi code |
| 02/12 | Runbook chạy thử bảo mật + quản lý thiết bị xong: `docs/chay-thu-bao-mat-0.9.12.md` (`claude/device-management` @a4a8866), 7 phần ~1 giờ 45 phút. **Chờ cậu chạy** và báo kết quả cho thread bảo mật |
| 02/12 | Cậu yêu cầu (qua QnA) chạy thử bảo mật + quản lý thiết bị trên máy thật (K-1 … K-29). Thread Kiểm thử đang lưu trữ nên giao thread bảo mật soạn runbook có link từng bước rồi ghi kết quả vào test-log. Chưa làm (chỉ ghi lại): làm rối mã DLL, ký số bộ cài, bảo vệ khóa riêng trong Apps Script, sao lưu Sheet tự động |
| 02/12 | Viết tổng quan tính năng plugin ở bản 0.9.12: [`tong-quan-plugin-0.9.12.md`](tong-quan-plugin-0.9.12.md) (thay bản 0.9.8) |
| 02/12 | Máy chủ Google đã chạy bản có thời hạn sử dụng (thread bảo mật kiểm: chữ ký CCT1 khớp; `claude/device-management` 02/12). Còn chờ cậu thử K-25 … K-29 trên một máy |
| 01/12 | **Phát hành v0.9.12** (PR #17, `main` @1c0a93b, run 46678382891; lõi 345, trợ lý 234): thời hạn sử dụng cho từng máy. Cậu chọn phát hành luôn (thread phát hành khuyên thử trước vì là phần khóa máy). SHA-256 3B4DF1EE…74671EBD. **Chờ cậu:** dán máy chủ Google mới; thử K-25 … K-29 trên một máy trước khi đặt thời hạn cho khách |
| 01/12 | **Phát hành v0.9.11** (PR #16, `main` @b27fff1, run 46608181598): skill mẫu hỏi thông số + `set_chat_standard`. SHA-256 01A0AC59…86EADFD3. Không qua bộ cài thử, chưa thử AutoCAD thật. Máy đang đặt "Cập nhật lên bản" = 0.9.10 trong Sheet vẫn được nhắc 0.9.10 |
| 01/12 | Thread Tự kiểm xong 2 chỗ code cho skill hỏi thông số (`claude/tu-kiem-tra` @947173b, CI xanh run 46603119540; lõi 339, trợ lý 228): tool mới `set_chat_standard` lưu thông số đã xác nhận theo đoạn chat, `verify_drawing` + công cụ vẽ dùng giá trị này; system prompt thêm ngoại lệ. +~350 token/lượt. **Đã phát hành v0.9.11** |
| 01/12 | 3 skill mẫu hỏi thông số trước khi vẽ: xong (`claude/nghien-cuu-skill` @358bc07, CI xanh run 46599648424), chưa gộp / phát hành. Cậu chọn sửa thêm 2 chỗ code rồi phát hành 0.9.11: `verify_drawing` nhận thông số đã xác nhận trong chat; system prompt thêm ngoại lệ cho skill yêu cầu hỏi (giao thread Tự kiểm) |
| 01/12 | Cậu yêu cầu: dùng skill mẫu nào (kiến trúc / MEP / hạ tầng) thì Claude phải hỏi thông số trước rồi mới vẽ. Giao thread nghiên cứu Skill sửa SKILL.md, không merge `main` |
| 30/11 | Cậu đặt trong Sheet: đích 0.9.10, kiểu thông báo "Báo + nút tải về". Sheet hiện 0.9.9 lúc đầu vì máy chủ đọc danh sách bản từ GitHub tối đa 6 giờ/lần (chạy `caiDat` để đọc ngay) |
| 30/11 | **Phát hành v0.9.10** (PR #15, `main` @220e1bc, run 46358099249; lõi 323, trợ lý 222) thay 0.9.9: khách báo có thông báo bản mới mà không có nút Tải về; máy cài 0.9.9 ngày 29/11 không bao giờ được cập nhật vì trùng số. Quy ước mới: không đăng lại bộ cài dưới số đã phát hành. **Chờ cậu:** đổi "Cập nhật lên bản" / phiên bản tối thiểu trong Sheet từ 0.9.9 sang 0.9.10 nếu có |
| 30/11 | Sửa máy chủ kích hoạt: Google Sheets tự đổi số phiên bản "0.9.8" thành ngày, nay giữ dạng chữ (PR #14, `main` @9c087c0, CI xanh run 46352151791, không phát hành). Chỉ `Code.gs.template` + test |
| 30/11 | Quy tắc mới trong `CLAUDE.md` (9705fd0, thread bảo mật): hướng dẫn từng bước cho cậu luôn kèm link `https://…` ở từng bước, file cần dán đưa link raw GitHub, mỗi bước có cách tự kiểm. Đã nhắn mọi thread áp dụng ngay; đã gộp vào `main` (PR #13, @6b65f7b, CI xanh run 46343282161, không phát hành) |
| 30/11 | **Đăng lại v0.9.9** có Quản lý thiết bị bản 2 (PR #12, `main` @1123803; run 46340274817 ghi đè file + mô tả Release, không xóa Release / tag; tag v0.9.9 vẫn trỏ 3ffb990). Lõi 322, trợ lý 221. SHA-256 mới 6E49B722…A98CA0EF. Máy chủ Google đã cập nhật bản 2. Chưa thử trên AutoCAD thật |
| 30/11 | Cậu chọn đưa "Quản lý thiết bị bản 2" vào và phát hành lại 0.9.9 (không làm 0.9.10). Giao thread gộp nhánh & phát hành; xóa Release / tag cũ và merge `main` sẽ hỏi cậu trước |
| 29/11 | **Phát hành v0.9.9** (PR #11, `main` @3ffb990, run 46294416824): 10 tool vẽ 2D mới, `verify_drawing` 16 mã. Không qua bộ cài thử. Mô tả Release tự có "Điểm mới" (lần đầu). Tải: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.9/ClaudeCAD-Setup.exe (SHA-256 842EE931…436CB76A). Chưa thử trên AutoCAD thật |
| 29/11 | Nâng cấp tool vẽ 2D xong 4 đợt (`claude/tu-kiem-tra` @e010074, CI xanh). Cậu chọn phát hành chính thức luôn (bỏ bộ cài thử); thread gộp nhánh & phát hành nhận việc |
| 29/11 | Cậu yêu cầu (qua QnA) 10 nâng cấp tool vẽ 2D, không làm 3D. Giao thread tự kiểm; cậu duyệt kế hoạch 4 đợt, đang làm đợt 1 (sửa hình, hatch bằng điểm, bộ lọc, undo N lượt) |
| 29/11 | Thread bảo mật xong "Quản lý thiết bị bản 2" (`claude/device-management` @a50617e, CI xanh run 46285667392). Cậu chọn để sau, chưa gộp vào 0.9.9 |
| 25/11 | Xong 2 cải thiện phát hành (PR #10, `main` @77713d4, CI xanh run 45564468349, không phát hành bản mới): CI tự nối "Điểm mới" vào mô tả Release (`bundle/release-highlights.mjs`, trợ lý 198 test); nhánh phát hành đổi thành `claude/release`, nhánh cũ giữ |
| 25/11 | Rà cải thiện. Cậu chọn: CI tự đưa "Điểm mới" lên trang Release + đổi tên nhánh phát hành (giao thread gộp nhánh). Để sau: kênh thử beta theo máy, tách `ChatControl.cs`, `/compact` các thread dài |
| 25/11 | **Phát hành v0.9.8** (PR #9, `main` @0f728f9, run 45556187621): skill từ .docx, skill từ Google Docs qua Sheet, sửa skill chọn cách mở, nút ⌄ xem skill. Tải: https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.8/ClaudeCAD-Setup.exe (SHA-256 1E294C87…ADE6CCA0). Chưa thử trên AutoCAD thật. Báo cáo: [`tong-quan-plugin-0.9.8.md`](tong-quan-plugin-0.9.8.md) |
| 25/11 | Thread đẩy skill thêm nút ⌄ xem nội dung skill ngay trong danh sách (chỉ xem; yêu cầu từ QnA). `claude/skill-docx-gdocs` @2164323, CI xanh run 45546116459. Chưa có trong bộ cài thử 0.9.8 lần 2; cậu chọn gộp luôn lúc phát hành 0.9.8 (không build lại bộ cài thử) |
| 25/11 | Bộ cài thử 0.9.8 lần 2 (run 45540291856, `claude/release-0.9.5` @bca3934; lõi 278, trợ lý 192): có .docx, Google Docs, sửa skill chọn cách mở. Thay lần 1. Chờ cậu thử |
| 25/11 | Sửa skill chọn cách mở code xong (@dd83838, CI xanh run 45538946273). Cậu yêu cầu build bộ cài thử để thử; đã giao thread gộp nhánh |
| 25/11 | Cậu duyệt kế hoạch "sửa skill: chọn cách mở" (Word / ứng dụng khác; skill Default / Admin lưu thành skill mới qua popup). Thread đẩy skill làm, ~3 ngày công |
| 25/11 | Bộ cài thử 0.9.8 (run 45534974010, `claude/release-0.9.5` @dfa8fab; lõi 270, trợ lý 192). Chưa phát hành. Chờ cậu thử 5 mục (.docx, hộp thoại tên / mô tả, Google Docs, sửa doc, cài đè khi AutoCAD mở) |
| 25/11 | Cậu cập nhật máy chủ Google cho 0.9.8: dán Code.gs, khai `oauthScopes` (Drive chỉ xem), chạy `kiemTra`, tạo Phiên bản mới |
| 25/11 | Skill .docx / Google Docs code xong (`claude/skill-docx-gdocs` @b2452fa). Rà bảo mật xong: máy chủ chỉ xin quyền xem Drive (`drive.readonly`). Chờ cậu cập nhật máy chủ Google và quyết phát hành 0.9.8 |
| 25/11 | Cậu duyệt kế hoạch skill .docx / Google Docs: .docx thiếu tên / mô tả thì hỏi; ảnh bị bỏ và báo số ảnh; Google Docs chỉ qua Sheet (máy chủ ký rồi đẩy), phiên bản theo giờ sửa cuối của doc |
| 25/11 | Cậu yêu cầu (qua QnA) skill nhận file .docx và nội dung từ link Google Docs. Giao thread đẩy skill, nhánh mới `claude/skill-docx-gdocs`. Google Docs ưu tiên đi qua kênh đẩy skill có chữ ký; phần máy chủ nhờ thread bảo mật rà |
| 23/11 | Viết lại tổng quan theo bản v0.9.7. Không còn thread nào đang chạy việc; còn chờ cậu: thử thật, mã máy Disabled, chuẩn công ty |
| 22/11 | **Phát hành v0.9.7** (PR #8, `main` @6e90240): bộ cài hỏi Thử lại / Hủy khi cài đè lúc AutoCAD đang mở (lỗi QnA chuyển sang). Chưa thử trên Windows thật |
| 22/11 | **Phát hành v0.9.6** (PR #7, `main` @8e38ee5). Cậu chọn phát hành ngay, bỏ qua thử thật. Trước đó có 2 bộ cài thử (run 45011984540, rồi 45019784560 có thêm "giữ bản gốc khi sửa skill") |
| 22/11 | Cậu cập nhật máy chủ Google cho 0.9.6: tách BiMat, dán `Code.gs` mới, chạy `kiemTra`, tạo Phiên bản mới cùng link; `ping` trả `ready:true` |
| 22/11 | Code xong 3 nhóm cho 0.9.6: đẩy skill theo máy (rà bảo mật xong), tự kiểm đợt 2 (14 mã, bắt điểm, áp chuẩn), 3 skill mẫu viết lại + tự cập nhật. Gói "Công cụ vẽ & tự kiểm" giao cho thread Tự kiểm thay vì mở thread mới |
| 18/11 | **Phát hành v0.9.5**: cậu merge PR #5, CI tự phát hành (run 44319064734). Code giống hệt bộ cài 11/11 đã thử, chỉ khác số phiên bản. AutoCAD 2027 ghi là hỗ trợ (chưa thử thật). BiMat để sau |
| 17/11 | Cậu đã thử bộ cài 11/11 (run 43000757496): làm việc ổn, sẽ cài cho client. BiMat + ghi "Đã gỡ lúc" để sau, giữ ở `claude/device-management`, đang gỡ khỏi nhánh phát hành. Phát hành chính thức và các quyết định để sau |
| 15/11 | Thread bảo mật làm tính năng ghi "Đã gỡ lúc" và tách bí mật máy chủ (`53bb1bf`). Thread gộp nhánh đã gộp vào `claude/release-0.9.5` (`76f1cce`) và build bộ cài thử mới, run 43665981360. Chờ cậu cập nhật máy chủ Google rồi thử theo checklist A, H, I |
| 11/11 | Gộp xong 5 nhánh vào `claude/release-0.9.5`, đổi cặp khóa kích hoạt, có bộ cài thử cuối (run 43000757496). Mở thread cài đặt plugin. Chờ cậu thử trên AutoCAD 2026 |
