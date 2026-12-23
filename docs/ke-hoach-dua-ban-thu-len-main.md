# Kế hoạch đưa source bản thử lên `main` để ra phiên bản mới

Luồng chính viết 23/12/2026 theo yêu cầu của chủ dự án: "build source code bản thử lên nhánh main để ra version mới,
vẫn giữ bản thử để test sau này, nghiên cứu để giảm rủi ro, conflict, lỗi". Tài liệu này chỉ là kết quả nghiên cứu;
chưa gộp, chưa đẩy gì.

## 1. Kết luận ngắn

- **Không có xung đột.** `main` (@bcad2ce, v0.9.16) nằm trọn trong nhánh bản thử `claude/thu-muc-lam-viec` (@49288bc):
  nhánh đi trước 184 commit, không đi sau commit nào. Đưa lên `main` là kéo thẳng (fast-forward), không cần sửa tay.
- **Khối lượng lớn:** 275 file, +33.203 / −851 dòng (plugin 198 file, trợ lý 38 file, test 63 file +9.189 dòng).
  Không file nào bị xóa.
- **Rủi ro chính không nằm ở việc gộp** mà ở bốn chỗ: chưa thử trên AutoCAD thật, bản chính thức chạy ở cấu hình khác
  bản thử, CI kho chính đang bị chặn, kho đang riêng tư. Chi tiết ở mục 3.
- Phiên bản mới: **0.9.17** (các số 0.9.16.1 đến 0.9.16.9 đã dùng cho bản thử, không dùng lại).

## 2. Những gì sẽ vào `main`

Nhánh bản thử đã chứa sẵn các nhánh khác, nên chỉ cần lấy một nhánh:

| Nhánh | Đã nằm trong nhánh bản thử? |
| --- | --- |
| `claude/release` (bộ cài tiếng Việt, bước in mã SHA-256) | Có |
| `claude/tim-kiem-bo-quy-tac` (tìm theo từ khóa, bộ quy tắc) | Có |
| `claude/device-management` (công tắc Bật / Tắt theo máy trong Sheet) | Có, `Code.gs.template` giống hệt |
| `claude/deploy-product` (kho) | Thiếu 2 commit, chỉ là ghi chú trong `docs/deploy-product.md` |

Nội dung: tính năng "Dự án" (thư mục làm việc, tìm kiếm, bộ quy tắc, bản vẽ gốc), FB-1 đến FB-26, kiểm bản vẽ theo
quy tắc (FB-15 đợt 1 đến 4), nhiều tab chat, "Tự động làm", chốt in / lưu, bộ cài tiếng Việt.

Thư mục nhạy cảm có thay đổi so với `main`: `installer/` (3 file), `activation/` (2 file: README và
`Code.gs.template` +119 dòng), `.github/workflows/build.yml` (+35 dòng), `bundle/make-bundle.mjs` (+5 dòng).

## 3. Rủi ro và cách giảm

| # | Rủi ro | Cách giảm |
| --- | --- | --- |
| R1 | **Chưa thử trên AutoCAD thật.** Từ 0.9.6 tới nay chưa bản nào được thử thật; kết quả thử 0.9.16.8 / 0.9.16.9 chưa có. | Lên `main` dưới dạng **bản thử** (Pre-release), **không `promote`**. Chỉ mở cho mọi máy sau khi cậu thử và đồng ý. |
| R2 | **Bản chính thức khác cấu hình bản thử.** Bản thử luôn bật "Dự án". Bản chính thức mặc định **TẮT** "Dự án" trên mọi máy; cậu bật từng máy ở trang "Thư mục làm việc" của Sheet. Cấu hình tắt chưa từng chạy trên máy thật (CI có test ở trạng thái tắt). | Dựng **bản ứng viên 0.9.17 ở đúng cấu hình chính thức** trước khi đụng `main`; cậu thử cả hai trạng thái Tắt và Bật. |
| R3 | **Trang "Thư mục làm việc" cần `Code.gs` mới.** Nếu máy chủ chưa có bản mới thì plugin coi là tắt: không lỗi, nhưng không máy nào dùng được "Dự án". | Cậu tự dán `Code.gs` (file có khóa riêng, chỉ cậu dán). Hướng dẫn ở `activation/README.md`, mục "Bật / tắt Thư mục làm việc". |
| R4 | **CI kho chính bị chặn vì thanh toán GitHub** (hai lần chạy gần nhất 19/12 và 22/12 hỏng, 0 bước). Đẩy lên `main` lúc này sẽ không sinh bộ cài. | Trước khi đẩy `main`: chạy thử một lần CI `release: "false"` trên nhánh phát hành ở kho chính. Còn chặn thì dựng ở kho CI riêng từ cùng commit. |
| R5 | **Kho riêng tư:** máy khách không đọc được `latest.json`, không tự báo bản mới, nút "Tải về" hỏng. Bản 0.9.17 cũng trỏ về kho này. | Không đổi trong đợt này (cậu đã chọn giao tệp tay). Giao file kèm mã SHA-256. |
| R6 | **Cờ bật sẵn của bản thử lọt vào `main`.** | Trên nhánh, `FolderTrialOn` mặc định `false`; commit bật cờ chỉ nằm ở các nhánh `trial/…` của kho CI riêng. Kiểm lại bằng lệnh trước khi đẩy. |
| R7 | **Hai bộ cài cùng số 0.9.17 nhưng khác nội dung** (một bản dựng ở kho CI riêng, một bản ở kho chính). | Chỉ một bản được giao: bản ứng viên chỉ để thử; bản giao đi là bản dựng cuối cùng, ghi rõ mã SHA-256 trong sổ bộ cài. |
| R8 | **Khó quay lui.** `main` không có bảo vệ nhánh. | Điểm quay lui đã có: tag `v0.9.16` @bcad2ce. Lỗi sau khi lên `main` thì sửa bằng phiên bản kế tiếp, không ghi đè lịch sử. |
| R9 | **Cài đè lên máy đang dùng bản thử:** sau khi cài 0.9.17, "Dự án" tắt cho tới khi Sheet ghi `Bật`. Dữ liệu trong `%AppData%` giữ nguyên. | Ghi rõ trong ghi chú phát hành; bật máy thử trong Sheet trước khi cài. |

## 4. Giữ bản thử để dùng sau

- Nhánh `claude/thu-muc-lam-viec` giữ nguyên, tiếp tục là nơi làm và thử tính năng.
- Các nhánh `trial/0.9.16.N` và pre-release `trial-0.9.16.8`, `trial-0.9.16.9` trên kho CI riêng giữ nguyên, không xóa.
- Cách dựng bản thử (`-p:FolderTrialOn=true`) vẫn nằm trong mã nguồn, mặc định tắt. Bản thử về sau đánh số
  `0.9.17.N`.

## 5. Các bước đề xuất

| Bước | Ai làm | Việc |
| --- | --- | --- |
| 1 | Thread Gộp nhánh & phát hành | Kéo `claude/release` lên đầu nhánh bản thử (@49288bc); nâng số 0.9.17 ở 5 file; ghi chú phát hành; cập nhật `bo-cai/README.md`. |
| 2 | Thread Gộp nhánh & phát hành | CI đầy đủ ở cấu hình chính thức (cờ thử tắt) trên kho CI riêng: test, build ba đời AutoCAD, bộ cài. Đây là bản ứng viên. |
| 3 | Luồng chính | Kiểm: nhánh phát hành = nhánh bản thử + đúng các file nâng số; cờ thử tắt; số test trong log; mã SHA-256. |
| 4 | Thread Gộp nhánh & phát hành | Thử một lần CI `release: "false"` ở kho chính để biết còn bị chặn không. |
| 5 | Thread Gộp nhánh & phát hành | Kéo thẳng `main` tới đúng commit đã kiểm (không tạo PR, không commit gộp). CI kho chính chạy được thì tự đăng **bản thử** v0.9.17. |
| 6 | Cậu | Thử trên máy thật: trạng thái Tắt, rồi Bật trong Sheet. |
| 7 | Cậu quyết | `promote` (mở cho mọi máy) hoặc giao tệp tay. Chỉ làm khi cậu đồng ý rõ ràng. |

## 6. Việc cần cậu

- Chọn cách đi (luồng chính hỏi trong chat).
- Thanh toán GitHub của tài khoản `Tieudao-dot`: <https://github.com/settings/billing>. Chưa xử lý thì kho chính không
  dựng được bộ cài.
- Dán `Code.gs` mới nếu máy chủ chưa có trang "Thư mục làm việc": mở <https://script.google.com/home>, làm theo
  `activation/README.md`.
