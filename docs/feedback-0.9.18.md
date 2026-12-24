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
| FB-4 | 24/12 | Mở file từ thư mục (AutoCAD khởi động mới) thì khung chat không tự hiện | Gộp nhánh & phát hành | 1–2 giờ | CHƯA GỬI |
| FB-5 | 24/12 | AutoCAD lag, có lúc không di được chuột, không bấm được tab khác khi plugin đang làm | Gộp nhánh & phát hành | Đợt 1: 4–6 giờ; đợt 2: 4–6 giờ | CHƯA GỬI |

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
- **Bổ sung 24/12:** chủ dự án nhờ khung chat lưu file sau khi báo xong, rồi mở file từ thư mục thì vẫn trắng. `SaveDrawing`
  (`Drawing/ViewTools.cs`) lưu nguyên trạng, không kiểm các tờ, nên tờ hỏng nằm luôn trong file; file mở ra ở tab
  đang mở lúc lưu. Chưa biết tab Model còn hình không.
- **Yêu cầu sửa thêm (tớ tự đặt):** trước khi lưu, kiểm các tờ đủ viewport giấy; thiếu thì sửa hoặc báo rõ, không báo xong.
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

### FB-4 — Khung chat không tự hiện khi AutoCAD khởi động mới

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** "tớ yêu cầu khung chat lưu file làm việc đó sau khi báo làm xong 1 lượng task file đó tớ mở từ folder
  lưu trữ file thì hiển thị lên bị trắng như vậy, mất luôn cả phần khung chat"
- **Hiện trạng:** `PluginApp.cs` `Initialize` chỉ in dòng "Gõ CLAUDECHAT để mở khung chat"; khung chat tự mở đúng một lần
  sau khi cài (`ScheduleFirstStart`). Lần sau phải gõ `CC` / `CLAUDECHAT` hoặc bấm biểu tượng ở thanh trạng thái.
- **Chưa chắc:** "mất khung chat" là không thấy khung (mục này) hay có khung nhưng trống (FB-3).
- **Yêu cầu sửa (tớ tự đặt):** lần trước khung chat đang mở thì lần khởi động sau tự mở lại; có ô tắt trong ⚙.
- **Rủi ro:** thấp. AutoCAD khởi động thêm trợ lý nên có thể chậm hơn một chút.
- **Cách tự kiểm:** để khung chat mở, đóng AutoCAD, mở file .dwg từ thư mục: khung chat hiện kèm đoạn chat cũ.
- **Ước giờ:** 1–2 giờ.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Trạng thái:** CHƯA GỬI

### FB-5 — AutoCAD lag khi plugin đang làm

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** "plugin làm việc khiến autocad khá lag. Đôi lúc đang thực hiện task tớ không di chuyển được chuột và
  không click vào các page khác trong file được. cải thiện được vấn đề hiệu năng làm việc này không"
- **Hiện trạng (đọc code, chưa đo trên máy thật):** AutoCAD chỉ cho sửa bản vẽ trên luồng chính, cũng là luồng nhận chuột.
  Mọi lệnh của plugin chạy ở đó (`Drawing/MainThread.cs`, `ToolDispatcher.ExecuteOnMain`). Chỗ có thể giữ luồng lâu:
  1. `batch_execute` tới 500 lệnh trong một transaction, không nghỉ giữa chừng (`ToolDispatcher.ExecuteBatch`); trợ lý được
     dặn gộp mọi việc trên 3 đối tượng vào một lệnh này.
  2. Regen cả bản vẽ sau từng lệnh đổi layer (`LayerTools.cs`, `EditTools.cs` `NeedsRegen`), lệnh `regen`, và khi trợ lý tự
     chuyển qua từng tờ (`set_current_layout`).
  3. Bản sao phiên bản: bản vẽ có thay đổi chưa lưu thì chép cả bản vẽ bằng `Wblock` lúc bắt đầu lượt, tối đa 30 phút một
     lần (`DrawingHistory.PrepareVersion`). Đã lưu thì chỉ chép file, rất nhanh.
  4. Cuối lượt: ghi snapshot, `verify_drawing` (tối đa 5000 đối tượng), `capture_view`.
  5. Khung chat dựng lại toàn bộ câu trả lời mỗi 150 ms khi chữ đang chạy (`ChatControl.AssistantView.cs`), cùng luồng đó.
- **Yêu cầu sửa (tớ tự đặt):**
  - Đợt 1: ghi log riêng thời gian chờ và thời gian chạy từng lệnh; gộp regen, chỉ làm một lần; nhường khi chuột / phím vừa
    hoạt động; khung chat dựng lại thưa hơn khi câu trả lời dài; hạn chế trợ lý tự chuyển tờ và regen từng tờ.
  - Đợt 2: chia `batch_execute` thành phần nhỏ, nghỉ giữa các phần cho AutoCAD nhận chuột; vẫn hoàn tác được cả lượt.
- **Giới hạn:** không hết hẳn. Một lệnh nặng đơn lẻ (regen file lớn, in PDF, chép bản vẽ) vẫn giữ AutoCAD tới khi xong.
- **Rủi ro:** đợt 1 thấp đến vừa. Đợt 2 vừa đến cao: người dùng có thể sửa tay xen giữa một lệnh đang làm dở.
- **Lưu ý:** nhánh `claude/lam-viec-song-song` (không thuộc 0.9.18) cũng sửa `ToolDispatcher.cs`; làm cùng lúc sẽ đụng nhau.
  Nhánh đó cho đổi bản vẽ mà không dừng lượt, không giảm lag.
- **Cách tự kiểm:** cùng một việc, cùng một file: so thời gian giữ luồng dài nhất trong log trước và sau; rê chuột, bấm tab khác
  trong lúc vẽ 300 đối tượng.
- **Cần thêm:** log của máy chủ dự án (`CLAUDECHATLOG`), cỡ file và số đối tượng.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Trạng thái:** CHƯA GỬI
