# Sổ feedback bản 0.9.18

Feedback của chủ dự án về bản **0.9.18** đã phát hành (`main` @3289957). Thread Feedback 0.9.18 ghi sổ, nhánh
`claude/feedback-0.9.18`.

## Quy tắc gửi

- Ghi sổ **không** có nghĩa là đi làm. Mục mới luôn ở trạng thái **CHƯA GỬI**.
- Chỉ chuyển sang thread khác khi chủ dự án cho phép rõ (nêu số FB hoặc "gửi hết"). Gửi xong đổi thành
  **ĐÃ GỬI <ngày>**.
- Phần chưa phát hành (nhánh đang làm) ghi rõ "không thuộc 0.9.18".
- Thread này không sửa code, không build, không chạy CI, không đụng `main`.

## Bảng tóm tắt

| Số | Ngày | Tóm tắt | Thread nên nhận | Ước giờ | Trạng thái |
| --- | --- | --- | --- | --- | --- |
| FB-1 | 24/12 | Các tờ layout plugin tạo ra hiện trắng | Gộp nhánh & phát hành | 1–2 giờ | CHƯA GỬI |
| FB-2 | 24/12 | Plugin không nhìn được trang giấy nên không tự phát hiện tờ trắng (tớ tách từ FB-1) | Gộp nhánh & phát hành | 3–5 giờ | CHƯA GỬI |
| FB-3 | 24/12 | Lưu bản vẽ, mở lại thì khung chat trống như file mới | Thư mục làm việc | 2–3 giờ | CHƯA GỬI, chờ cậu thử `CLAUDECHATHISTORY` |

## Chi tiết

<!--
Mẫu một mục:

### FB-1 — <tên ngắn>

- **Ngày:**
- **Lời chủ dự án:**
- **Hiện trạng:** (file:dòng; chưa chắc thì ghi đã kiểm ở đâu)
- **Yêu cầu sửa:** (điểm tự chọn ghi "tớ tự đặt")
- **Cách tự kiểm:**
- **Ước giờ:**
- **Thread nên nhận:**
- **Trạng thái:** CHƯA GỬI
-->

### FB-1 — Các tờ layout tạo ra hiện trắng

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** "tại sao lại trả ra kết quả như thế này ở các page con" (kèm ảnh câu trả lời: 8 tờ MAI.TAHK khổ A3 trắng).
- **Hiện trạng:** `Drawing/LayoutTools.cs`: `CreateLayout` chỉ mở tờ mới khi `activate` = true (mặc định false);
  `AddViewport` thêm thẳng viewport vào tờ chưa từng mở; `ListLayouts` luôn trừ 1 viewport giấy.
- **Nguyên nhân (suy từ code, chưa thử trên AutoCAD thật):** tờ chưa mở lần nào thì chưa có viewport giấy; viewport
  mô hình thêm vào đầu tiên bị AutoCAD coi là viewport giấy, nên tờ trắng. `list_layouts` cũng đếm thiếu 1 ở tờ đó.
  Câu "16 đối tượng layer 0 bị xóa là khung nhìn giấy" trong câu trả lời không đúng: `DrawingHistory.cs` bỏ qua mọi
  `Viewport` khi ghi sửa tay.
- **Yêu cầu sửa (tớ tự đặt):** mở tờ mới một lần rồi trả về tab cũ; `add_viewport` bảo đảm tờ đã khởi tạo trước khi
  thêm (làm ngoài transaction); `list_layouts` đếm đúng.
- **Rủi ro:** vừa. Đổi tab làm màn hình nháy; đổi tab trong lúc có transaction dễ lỗi.
- **Cách tự kiểm:** trên AutoCAD thật: tạo tờ mới, thêm viewport, mở tab thấy đủ khung tên và hình; `list_layouts` = 1.
- **Ước giờ:** 1–2 giờ.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Trạng thái:** CHƯA GỬI

### FB-2 — Plugin không nhìn được trang giấy

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** (cùng ảnh FB-1; tớ tách riêng)
- **Hiện trạng:** `Drawing/CaptureTools.cs` `Capture.Render` chỉ vẽ Model space.
- **Yêu cầu sửa (tớ tự đặt):** `capture_view` chụp được layout; trước mắt trợ lý không đoán nguyên nhân khi chưa
  kiểm được.
- **Rủi ro:** vừa đến cao (vẽ viewport ngoài màn hình phải thử trên AutoCAD thật).
- **Cách tự kiểm:** chụp một tờ có khung tên và viewport, ảnh khớp với tab trên màn hình.
- **Ước giờ:** 3–5 giờ.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Trạng thái:** CHƯA GỬI

### FB-3 — Lưu bản vẽ, mở lại thì khung chat trống

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** "Tại sao lưu file vào rồi mở lên lại ra file mới"; hỏi lại thì chọn "Khung chat trống" (bản vẽ mở đúng).
- **Hiện trạng:** đoạn chat lưu trên máy theo đường dẫn bản vẽ (`Core/ChatKeys.cs` `For`). Bản chưa lưu dùng khóa tạm.
  - Từ 0.9.17 trở về trước: lưu Drawing1 thành A.dwg thì lịch sử không đi theo. Đã sửa ở mục FB-12 của
    `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`, có từ 0.9.18 (`ChatController.DrawingKey.cs`), checklist AF.
  - Còn hở ở 0.9.18: đổi tên file ngoài AutoCAD, hoặc mở bản sao mang tên khác, thì không có thẻ hỏi dùng lại.
    `OfferOldChats` và `ShowOldChats` chỉ tìm file cùng tên, đoạn chat của bản chưa lưu và đoạn chat bị lưu đè.
  - Máy khác hoặc tài khoản Windows khác: không có lịch sử (đã ghi "không xử lý").
- **Chưa biết:** máy đang chạy bản nào, file có đổi tên hay không.
- **Yêu cầu sửa (tớ tự đặt):** `CLAUDECHATHISTORY` có thêm mục xem mọi đoạn chat gần đây; nhận ra file đổi tên bằng mã
  nhận dạng trong DWG (FINGERPRINTGUID). Chỉ hỏi, không tự gắn, vì các file tạo từ cùng một file gốc có thể trùng mã.
- **Rủi ro:** thấp đến vừa.
- **Cách tự kiểm:** checklist AF1, AF2, AF6; thêm: đổi tên file trong Windows rồi mở, có thẻ hỏi dùng lại.
- **Ước giờ:** 2–3 giờ.
- **Thread nên nhận:** Thư mục làm việc (thread đã làm mục FB-12 cũ).
- **Trạng thái:** CHƯA GỬI
