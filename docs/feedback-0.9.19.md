# Sổ feedback bản 0.9.19

Feedback của chủ dự án về bản **0.9.19** đã phát hành (`main` @3929565, Release v0.9.19 ngày 25/12). Thread
Test & Feedback 0.9.19 ghi sổ, nhánh `claude/test-feedback-0.9.19`. Kết quả chạy checklist ghi ở
[`test-log.md`](test-log.md); các bước thử ở [`checklist-thu-that.md`](checklist-thu-that.md).

## Quy tắc

- Đánh số **FB-1, FB-2…** riêng của 0.9.19, không nối tiếp số của 0.9.18. Lỗi tìm thấy khi test cũng ghi thành một mục FB.
- Mỗi đợt: ghi sổ, nghiên cứu (chỉ đọc code), báo cáo một lượt rồi dừng.
- Ghi sổ **không** có nghĩa là đi làm. Mục mới luôn ở trạng thái **CHƯA GỬI**.
- Chỉ chuyển sang thread khác khi chủ dự án cho phép rõ (nêu số FB hoặc "gửi hết"). Gửi xong đổi thành
  **ĐÃ GỬI <ngày>**.
- Thread này không sửa code plugin / trợ lý, không đụng `main`, không chạy CI phát hành.

## Bảng tổng hợp

| Số | Ngày | Tóm tắt | Thread nên nhận | Ước giờ | Trạng thái |
| --- | --- | --- | --- | --- | --- |
| FB-1 | 28/12 | `CLAUDECHATSELFTEST` báo tô hatch 0/32: 24 cách do chính bài kiểm đọc sai tên kết quả, 8 cách "theo điểm" chưa rõ | Fix bug feedback 0.9.18 | 0,5–1 giờ (bài kiểm); phần "theo điểm" chưa ước | CHƯA GỬI |
| FB-2 | 28/12 | Lưu, mở lại không sửa gì: bảng (Table) bị báo "sửa tay" 1 | Fix bug feedback 0.9.18 | 1–2 giờ | CHƯA GỬI |
| FB-3 | 28/12 | Không đọc được theme palette của AutoCAD, khung chat dùng màu dự phòng (đã có từ 0.9.18) | Fix bug feedback 0.9.18 | 1–2 giờ | CHƯA GỬI |
| FB-4 | 28/12 | Việc CAD vừa vẽ bị báo là "sửa ngoài khung chat" ở tin kế tiếp, gần như mọi lượt vẽ | Fix bug feedback 0.9.18 | 2–3 giờ | CHƯA GỬI, **nặng**, cần thử lại bằng tay |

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

### FB-4 — Việc CAD vừa vẽ bị báo là "sửa ngoài khung chat"

- **Thấy khi tự chạy L1–L4 (28/12):** sau hầu hết lượt vẽ, tin kế tiếp hiện "✎ Bản vẽ đã được sửa ngoài khung chat từ lượt chat
  trước", với số trùng đúng số đối tượng CAD vừa vẽ: 45 (lưới trục), 3 (phòng), 5 (dim), 24 (ghế), xóa 24, thêm 24… Không ai sửa tay.
  Lượt vẽ rồi bị `U` thì không báo.
- **Ảnh hưởng:** CAD được bảo đọc lại đối tượng của chính nó (tốn thêm token), và sửa tay thật bị lẫn vào.
- **Đã thấy trong code:** `Drawing/DrawingHistory.cs:145` chỉ bỏ qua thay đổi của CAD khi `TurnDb` đúng bản vẽ **và** bản vẽ không nằm
  trong `_userCommand`. `_userCommand` được thêm ở `CommandWillStart`, chỉ gỡ ở `CommandEnded / Cancelled / Failed`.
- **Phỏng đoán:** một lệnh có bắt đầu mà không có sự kiện kết thúc, nên bản vẽ bị coi là "đang chạy lệnh của người dùng" mãi.
- **Chưa loại trừ:** bản vẽ thử do tớ mở qua COM (`Documents.Add`), có thể chính cách mở này gây ra. **Thử lại bằng tay:** mở bản vẽ mới
  bằng nút New, nhờ vẽ một hình, nhắn thêm một tin; có dòng ✎ là lỗi thật với mọi người dùng.
- **Trạng thái:** CHƯA GỬI
