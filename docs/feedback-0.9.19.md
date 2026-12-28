# Sổ feedback bản 0.9.19

Feedback của chủ dự án về bản **0.9.19** đã phát hành (`main` @3929565, Release v0.9.19 ngày 25/12). Thread
Test & Feedback 0.9.19 ghi sổ, nhánh `claude/test-feedback-0.9.19`. Kết quả chạy checklist ghi ở
[`test-log.md`](test-log.md); các bước thử ở [`checklist-thu-that.md`](checklist-thu-that.md).

## Quy tắc

- Đánh số **FB-1, FB-2…** riêng của 0.9.19, không nối tiếp số của 0.9.18. Lỗi tìm thấy khi test cũng ghi thành một mục FB.
- Mỗi đợt: ghi sổ, nghiên cứu (chỉ đọc code), báo cáo một lượt rồi dừng.
- Ghi sổ **không** có nghĩa là đi làm. Mục mới luôn ở trạng thái **CHƯA GỬI**.
- **28/12:** mục mới phải liệt kê cho chủ dự án check trước, duyệt mục nào mới gửi mục đó.
- Chỉ chuyển sang thread khác khi chủ dự án cho phép rõ (nêu số FB hoặc "gửi hết"). Gửi xong đổi thành
  **ĐÃ GỬI <ngày>**.
- Thread này không sửa code plugin / trợ lý, không đụng `main`, không chạy CI phát hành.

## Bảng tổng hợp

| Số | Ngày | Tóm tắt | Thread nên nhận | Ước giờ | Trạng thái |
| --- | --- | --- | --- | --- | --- |
| FB-1 | 28/12 | `CLAUDECHATSELFTEST` báo tô hatch 0/32: 24 cách do chính bài kiểm đọc sai tên kết quả, 8 cách "theo điểm" chưa rõ | Fix bug feedback 0.9.18 | 0,5–1 giờ (bài kiểm); phần "theo điểm" chưa ước | ĐÃ GỬI 28/12, chưa cho sửa (chờ chủ dự án check) |
| FB-2 | 28/12 | Lưu, mở lại không sửa gì: bảng (Table) bị báo "sửa tay" 1 | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 28/12, chưa cho sửa (chờ chủ dự án check) |
| FB-3 | 28/12 | Không đọc được theme palette của AutoCAD, khung chat dùng màu dự phòng (đã có từ 0.9.18) | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 28/12, chưa cho sửa (chờ chủ dự án check) |
| FB-4 | 28/12 | Plugin không nhận ra thay đổi do chính CAD làm: báo nhầm là sửa tay, mất thẻ *Thay đổi*, tự kiểm có lần "kiểm 0" | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI CHI TIẾT 28/12, **chưa cho sửa** (chờ chủ dự án check), **nặng** |
| FB-5 | 28/12 | Link nằm trong chữ đậm hiện mã thô `[Tường 220](handle:425)`, không bấm được | Fix bug feedback 0.9.18 | 0,5–1 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-6 | 28/12 | Hỏi trước khi in nhưng ghi lý do "sửa / xóa nhiều đối tượng" | Fix bug feedback 0.9.18 | 0,5 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-7 | 28/12 | `plot_pdf` vẫn mất 28,9 giây cho một trang A3 đơn giản (FB-13 của 0.9.18) | Fix bug feedback 0.9.18 | chưa ước | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-8 | 28/12 | AutoCAD chưa chạy, mở file .dwg từ thư mục: chỉ hiện Drawing1 trống | chưa rõ (có thể không do plugin) | chưa ước | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-9 | 28/12 | Liệt kê dự án không cảnh báo file quá 20 MB sẽ không đọc / không tìm được | Fix bug feedback 0.9.18 | 0,5–1 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-10 | 28/12 | CAD viết "công cụ kiểm tra không đo hành lang trong nền" trong khi plugin báo đúng lỗi đó ngay bên dưới | Fix bug feedback 0.9.18 | 0,5–1 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-11 | 28/12 | In khi còn vi phạm: phải xác nhận hai lần liên tiếp | Fix bug feedback 0.9.18 | 1 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |
| FB-12 | 28/12 | Lập bộ quy tắc: layer nêu trong tin rơi vào cột Phạm vi, cột Layer trống | Fix bug feedback 0.9.18 | 0,5–1 giờ | ĐÃ GỬI 28/12, chờ chủ dự án cho bắt đầu sửa |

## Chi tiết theo đợt

<!--
## Đợt 1 — <ngày giờ>

### FB-1 — <tên ngắn>

- **Ngày giờ:**
- **Lời chủ dự án:** (nguyên văn)
- **Ảnh / log:**
- **Đã thấy trong code:** (file:dòng)
- **Phỏng đoán:** (chưa kiểm được thì ghi ở đây)
- **Yêu cầu sửa:** (điểm tự chọn ghi "tớ tự đặt")
- **Cách tự kiểm:**
- **Ước giờ:**
- **Thread nên nhận:**
- **Trạng thái:** CHƯA GỬI
-->

## Đợt 1 — 28/12/2026 (tự kiểm trên máy thật)

Nguồn: báo cáo lỗi chủ dự án xuất lúc 09:40 ngày 28/12 (`selftest-20261228-093939.txt`, `claudecad-20261228.log`).
ClaudeCAD 0.9.19.0, AutoCAD 2024 (net48).

### FB-1 — Tự kiểm báo tô hatch 0/32

- **Đã thấy trong code:** `Drawing/DrawTools.cs` `HatchSelfTest` đọc `r["handle"]`, còn `DrawHatch` trả `handles` (danh sách,
  `Acad.Handles`, `Drawing/Acad.cs:32`). Nên 24 cách (chữ nhật, polyline, đường tròn × 4 kiểu × mm / inch) ném
  `KeyNotFoundException` **sau khi** `DrawHatch` đã chạy xong; bước kiểm số vòng và diện tích không bao giờ chạy.
- **8 cách "theo điểm":** `DrawHatch` báo "không có vùng kín quanh [20500, 400]" (`TraceBoundary` không trả gì).
  **Phỏng đoán:** đường bao mới thêm, chưa commit nên chưa "đang thấy trên màn hình". Chưa biết tô theo điểm khi dùng
  thật có lỗi không.
- **Hệ quả:** FB-26 của 0.9.18 chưa được xác nhận trên AutoCAD thật; log 25/12 không có lượt tô hatch nào. Cần chạy BC4.
- **Thử khi dùng thật 28/12 (L1.5, L1.6):** tô ANSI31 cho chữ nhật và SOLID cho đường tròn qua khung chat đều được. **Tô theo điểm hỏng cả khi dùng thật:** `draw_hatch` báo
  "không có vùng kín quanh [37000, 400]" dù điểm nằm giữa đường tròn; CAD phải làm lại bằng biên. Có thể do đường tròn nằm ngoài
  màn hình lúc đó (phỏng đoán); bài tự kiểm thì đã đặt khung nhìn trùm lên hình mà vẫn hỏng.
- **Yêu cầu sửa (tớ tự đặt):** bài kiểm đọc đúng `handles`; tìm nguyên nhân nhánh "theo điểm".
- **Cách tự kiểm:** `CLAUDECHATSELFTEST` ra 32/32.
- **Trạng thái:** CHƯA GỬI

### FB-2 — Bảng bị báo "sửa tay" sau khi lưu, mở lại

- **Báo cáo:** "18 đối tượng, báo sửa tay 1 (modified Table 1) · khung bao khác sau khi mở lại: không có".
- **Đã thấy trong code:** `Drawing/DrawingHistory.cs:503` so Table theo vị trí, góc xoay, bề rộng, số hàng, số cột, chữ từng ô.
- **Phỏng đoán:** một trong các giá trị đó (nghi bề rộng) bị AutoCAD tính lại khi mở file. Chưa xác định được giá trị nào.
- **Ảnh hưởng:** người dùng có bảng trong bản vẽ có thể bị báo đã sửa tay dù không sửa.
- **Cách tự kiểm:** dòng "Lưu, mở lại không sửa gì" ra 0; bước BB4, BB5.
- **Trạng thái:** CHƯA GỬI

### FB-3 — Không đọc được theme palette của AutoCAD

- **Báo cáo:** "không đọc được theme palette của AutoCAD (COLORTHEME = 0 (tối)) → khung chat dùng màu dự phòng".
- **Đã thấy:** hai báo cáo 0.9.18 ngày 25/12 cũng có đúng dòng ✗ này, nên không phải lỗi mới của 0.9.19.
- **Chưa biết:** nguyên nhân (chưa đọc hết `UI/AcadTheme.cs`), và màu khung chat có lệch thấy được bằng mắt không.
- **Trạng thái:** CHƯA GỬI

### FB-4 — Plugin không nhận ra thay đổi do chính CAD làm

- **Tái hiện 28/12, 100 %:** `Drawing3` (mở qua COM) và `Drawing4` (mở bằng nút ＋ như người dùng). Vẽ một hình, nhắn tin kế tiếp là có
  "✎ Bản vẽ đã được sửa ngoài khung chat từ lượt chat trước: thêm 1". Lặp lại 3/3 lượt vẽ trên `Drawing4`. Không ai sửa tay.
- **Ba triệu chứng thấy được:**
  1. Đối tượng CAD vừa vẽ bị báo là sửa tay (`DrawingHistory.cs:145`).
  2. Thẻ *Thay đổi: Thêm · Sửa · Xóa* không hiện dưới câu trả lời (`ChatController.cs:319`).
  3. `verify_drawing` gọi ngay sau khi vẽ mà không nêu đối tượng thì "kiểm 0" (lượt vẽ phòng, ghi chữ): nó lấy danh sách từ
     `TurnChanges()` (`Drawing/VerifyTools.cs:27`, `:83`), cùng nguồn với thẻ. Khi danh sách rỗng thì tự sửa cũng tắt.
     Kiểm theo bộ quy tắc sau lượt cũng đọc nguồn này (`ChatController.RuleGate.cs:90`); thử D5–D6 ngày 28/12
     thì kiểm theo bộ quy tắc vẫn chạy đúng, nên phần này không thấy hỏng.
- **Nguyên nhân (bằng chứng mạnh, chưa đo trực tiếp):** cả hai chỗ so bản vẽ bằng `ReferenceEquals(db, …)`. `db` lấy lúc bắt đầu theo dõi bản
  vẽ, vế kia lấy từ `doc.Database` lúc gửi tin. AutoCAD .NET có thể trả hai đối tượng bọc khác nhau cho cùng một bản vẽ, nên phép so luôn
  sai. Hai triệu chứng 1 và 2 chỉ có chung phép so này.
- **Đã bác bỏ:** cờ `_userCommand` bị kẹt (chạy trọn `REGEN` rồi vẫn lỗi; `ChatController.cs:319` không dùng cờ này mà vẫn hỏng); do mở qua COM.
- **Có từ khi nào:** cả hai dòng so đã có trong 0.9.18.
- **Yêu cầu sửa (tớ tự đặt):** so bằng `==` / `Equals` của `Database` thay cho `ReferenceEquals` ở `DrawingHistory.cs:145`, `:596` và
  `ChatController.cs:319`; thêm bài tự kiểm "CAD vẽ thì 0 sửa tay, thẻ Thay đổi có 1".
- **Cách tự kiểm:** làm lại như trên: không có dòng ✎, thẻ hiện "Thêm 1"; sửa tay một chữ thì vẫn báo đúng 1.
- **Trạng thái:** ĐÃ GỬI CHI TIẾT 28/12 sang thread Fix bug feedback 0.9.18, dặn chưa sửa code; chờ chủ dự án check lại

### FB-5 — Link trong chữ đậm hiện mã thô

- **Thấy:** cửa sổ kết quả L5.1 hiện "**[Tường 220](handle:425)** trên layer A-WALL"; link không đậm thì vẫn đúng.
- **Đã thấy trong code:** `UI/MarkdownView.cs:137` in nguyên chữ của đoạn đậm (`new Bold(new Run(i.Text))`), không xử lý link bên trong.

### FB-6 — Lời hỏi trước khi in ghi sai lý do

- **Thấy:** nhờ in T1 ra PDF, thẻ xác nhận ghi "Vì sao dừng: thao tác này sửa / xóa nhiều đối tượng có sẵn". Hỏi trước khi in là đúng thiết kế, chỉ sai lý do.

### FB-7 — In PDF vẫn chậm

- **Thấy:** `plot_pdf` 28 878 ms cho một trang A3 có 1 khung nhìn. FB-13 của 0.9.18 cũng ghi khoảng 29 giây. Log có thời gian từng bước (BD2), chưa đọc.

### FB-8 — Khởi động nguội bằng file .dwg thì file không mở

- **Thấy 2/2 lần** (`don.dwg`, `ban-sao-HAM.dwg`): AutoCAD mở với Drawing1 trống. Mở lại file khi AutoCAD đang chạy thì được ngay.
- **Đã biết:** `acad.exe` được gọi không kèm tên file, trình mở của Autodesk gửi sau. Code plugin không mở / đóng bản vẽ lúc khởi động.
- **Chưa biết:** có do plugin không (cần thử một lần khi tắt plugin). Tớ mở file bằng lệnh `Invoke-Item`, chưa thử bấm đúp bằng chuột.

### FB-9 — Liệt kê dự án không cảnh báo file quá cỡ

- **Thấy (D8.1):** hỏi "file nào không đọc được", CAD không nêu 260417 (21 MB), 260508 hầm (40 MB), 260510 (46 MB); chỉ khi tìm chữ mới nêu. Giới hạn ở
  `Core/FolderReader.cs:74`. Rà soát thư mục (`Core/FolderReview.cs:176`) thì có cảnh báo.

### FB-10 — CAD nói sai về việc kiểm hành lang trong nền

- **Thấy (D5.3):** lời CAD: "Công cụ kiểm tra không đo hành lang nằm trong nền, nên nó không báo lỗi này"; ngay dưới, plugin báo "thiếu 0,2 m (trong nền KT.dwg)".
- **Phỏng đoán:** kết quả kiểm của plugin có sau khi CAD viết xong, CAD không biết.

### FB-11 — Hỏi hai lần trước khi in

- **Thấy (D7.1):** thẻ "Cần xác nhận" (đã nêu hành lang chưa đạt) rồi tới thẻ "Còn 1 vi phạm quy tắc. Vẫn in?". Mỗi thẻ đúng thiết kế, nhưng cùng một ý.

### FB-12 — Layer nêu trong tin không vào cột Layer

- **Thấy (D4.1):** tin "hành lang vẽ trên layer A-WALL", bảng duyệt ghi vào cột Phạm vi "Hành lang vẽ trên layer A-WALL", cột Layer trống; lúc kiểm vẫn phải hỏi khớp đối tượng.
