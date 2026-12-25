# Sổ feedback bản 0.9.18

Feedback của chủ dự án về bản **0.9.18** đã phát hành (`main` @3289957). Thread Feedback 0.9.18 ghi sổ, nhánh
`claude/feedback-0.9.18`.

## Quy tắc gửi

- Ghi sổ **không** có nghĩa là đi làm. Mục mới luôn ở trạng thái **CHƯA GỬI**.
- Chỉ chuyển sang thread khác khi chủ dự án cho phép rõ (nêu số FB hoặc "gửi hết"). Gửi xong đổi thành
  **ĐÃ GỬI <ngày>**.
- Phần chưa phát hành (nhánh đang làm) ghi rõ "không thuộc 0.9.18".
- Thread này không sửa code sản phẩm, trừ khi chủ dự án yêu cầu đích danh (24/12: bài tự kiểm Thư mục làm việc, xem cuối sổ).
  Không chạy CI phát hành, không đụng `main`.

## Bảng tóm tắt

Chủ dự án dặn 24/12: các mục tìm được khi thử trên máy (FB-6 trở đi) **tổng hợp, lưu tại thread này**; chưa gửi thread nào cho tới khi
chủ dự án nêu số FB.

| Số | Ngày | Tóm tắt | Thread nên nhận | Ước giờ | Trạng thái |
| --- | --- | --- | --- | --- | --- |
| FB-1 | 24/12 | Các tờ layout plugin tạo ra hiện trắng | Gộp nhánh & phát hành | 1–2 giờ | ĐÃ SỬA MỘT PHẦN 24/12: còn lỗi giấy dọc, đã gửi sửa tiếp |
| FB-2 | 24/12 | Plugin không nhìn được trang giấy nên không tự phát hiện tờ trắng (tớ tách từ FB-1) | Gộp nhánh & phát hành | 3–5 giờ | ĐÃ SỬA 24/12, chưa thử AutoCAD thật |
| FB-3 | 24/12 | Lưu bản vẽ, mở lại thì khung chat trống như file mới | Thư mục làm việc | 2–3 giờ | ĐÃ SỬA 24/12, chưa thử AutoCAD thật |
| FB-4 | 24/12 | Mở file từ thư mục (AutoCAD khởi động mới) thì khung chat không tự hiện | Gộp nhánh & phát hành | 1–2 giờ | ĐÃ SỬA 24/12, chưa thử AutoCAD thật |
| FB-5 | 24/12 | AutoCAD lag, có lúc không di được chuột, không bấm được tab khác khi plugin đang làm | Gộp nhánh & phát hành | 4–6 giờ (bỏ đợt 2 sau khi đọc log) | ĐÃ SỬA 24/12, chưa thử AutoCAD thật |
| FB-6 | 24/12 | Sau mỗi lượt vẽ, plugin quét tới 60.000 đối tượng để kiểm quy tắc | Gộp nhánh & phát hành | 3–4 giờ | ĐÃ GỬI 24/12 |
| FB-7 | 24/12 | Số "vi phạm quy tắc" gồm cả lỗi nằm trong bản vẽ nền | Thư mục làm việc | 1–2 giờ | ĐÃ GỬI 24/12 |
| FB-8 | 24/12 | Mở file đã lưu mà chưa có chat thì hiện popup hỏi dùng chat của các bản vẽ chưa lưu | Thư mục làm việc | 1 giờ | ĐÃ GỬI 24/12 |
| FB-9 | 24/12 | Lệnh tự kiểm báo lỗi sai | Gộp nhánh & phát hành | 1–2 giờ | ĐÃ GỬI 24/12 |
| FB-10 | 24/12 | Mở lại file, plugin báo 137 đối tượng "sửa tay" | Gộp nhánh & phát hành | 1–2 giờ | ĐÃ GỬI 24/12 |
| FB-11 | 24/12 | Bản vẽ tạm Drawing2 / Drawing3 bị ghi chat như file đã lưu | Thư mục làm việc | 1 giờ | ĐÃ GỬI 24/12 |
| FB-12 | 24/12 | Báo cáo rà soát đếm cả thư mục quy tắc của plugin và thư mục ẩn vào số "file không xem được" | Thư mục làm việc | 1 giờ | ĐÃ GỬI 24/12 |
| FB-13 | 24/12 | `plot_pdf` lỗi 6/11 lần và mỗi lần mất khoảng 29 giây | Fix bug feedback 0.9.18 | 2–4 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-14 | 24/12 | Bắt điểm trong bản vẽ nền (`get_snap_points`) lỗi 9/10 lần | Fix bug feedback 0.9.18 | 2–3 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-15 | 24/12 | Trợ lý nạp 19 skill không liên quan CAD của Claude Code | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-16 | 24/12 | File chat rác: chat rỗng, chat của bài tự kiểm, chat "Drawing1" mồ côi | Fix bug feedback 0.9.18 | 2–3 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-17 | 24/12 | Log không bao giờ được dọn (khoảng 1–1,5 MB mỗi ngày) | Fix bug feedback 0.9.18 | 1 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-18 | 24/12 | Bộ cài kèm cả script đo đạc nội bộ (`agent/dist/dev`) | Gộp nhánh & phát hành | 1 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-19 | 24/12 | Token mỗi tin tăng gấp 3 trong 3 ngày khi đoạn chat dài ra | Cần nghiên cứu | chưa ước | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-20 | 24/12 | Claude gọi lệnh sai lặp lại theo cùng một kiểu (5 kiểu) | Cần nghiên cứu | 3–5 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-21 | 24/12 | Lời từ chối khi đính kèm .dwg / .heic / .webp / file không đuôi chưa chỉ đường | Fix bug feedback 0.9.18 | 1 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-22 | 24/12 | `save_drawing` lỗi thì báo "internal plugin error", không nói vì sao | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-23 | 24/12 | Kiểm hành lang: quá 8.000 đoạn thì không kiểm, thời gian tăng theo bình phương | Cần nghiên cứu | 3–5 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-24 | 24/12 | So phiên bản bỏ qua số thứ tư và coi "-beta" như bản chính | Gộp nhánh & phát hành | 1 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-25 | 24/12 | Chỉ mục tài liệu: file chữ thường nặng gấp 2,7 lần tài liệu, cần kiểm việc dọn | Cần nghiên cứu | 1–2 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-26 | 24/12 | `draw_hatch` lỗi 8/8 cách gọi trên bản vẽ mới (mẫu inch) | Fix bug feedback 0.9.18 | 2–3 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-27 | 24/12 | `find_text` phân biệt dấu: gõ "phong khach" không ra "Phòng khách" | Fix bug feedback 0.9.18 | 1 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-28 | 24/12 | Trang in: `create_layout` nhận máy in / khổ giấy nhưng không dùng; `list_layouts` không cho biết hướng giấy, lề | Fix bug feedback 0.9.18 | 2 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-29 | 24/12 | Bản vẽ mới từ mẫu inch: plugin chỉ cảnh báo cho Claude, không đề nghị đổi sang mm | Cần nghiên cứu | 2–3 giờ | ĐÃ GỬI 24/12 (Fix bug feedback 0.9.18) |
| FB-30 | 25/12 | Bản vẽ chưa lưu: gắn cùng một file nền lần hai thì bị gắn trùng (hai nền chồng nhau) | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18) |
| FB-31 | 25/12 | Hồ sơ bản vẽ gốc báo phạm vi nhỏ hơn thật khi có polyline kín, block, chữ | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18) |
| FB-32 | 25/12 | File không tồn tại nhưng plugin báo "file ẩn hoặc file chứa khóa / mật khẩu" | Fix bug feedback 0.9.18 | 0,5 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18) |
| FB-33 | 25/12 | Câu "in đậm chữ tiêu đề" bị hiểu là yêu cầu in ra giấy / PDF | Fix bug feedback 0.9.18 | 0,5 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18) |
| FB-34 | 25/12 | Vi phạm nằm trong nền: quy tắc mật độ vẫn tính cho bản vẽ đang mở, mây đánh dấu khoanh cả vi phạm trong nền | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 25/12, chủ dự án chọn "Tách hẳn phần nền" |
| FB-35 | 25/12 | Nhập bộ quy tắc: "từ 0,9 đến 1,2 m" thành **9–12 m** (số thập phân trong khoảng bị nhân 10) | Fix bug feedback 0.9.18 | 0,5–1 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18), **nặng** |
| FB-36 | 25/12 | PDF: cả trang bị nối thành một dòng, mất điều khoản, mục lục; chữ cuối dòng dính chữ đầu dòng sau | Fix bug feedback 0.9.18 | 3–5 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18), **nặng** |
| FB-37 | 25/12 | Mục lục: tiêu đề "3." xếp ngang cấp với "3.2" | Fix bug feedback 0.9.18 | 0,5 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18), nhẹ |
| FB-38 | 25/12 | Tìm số: tài liệu ghi "1,4 m" thì gõ "1,4m", "1400 mm" không ra | Fix bug feedback 0.9.18 | 1–2 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18), cải thiện |
| FB-39 | 25/12 | "thêm cửa thoát nạn 700x2100" trái quy tắc ≥ 0,8 m nhưng không bị hỏi lại | Fix bug feedback 0.9.18 | 1 giờ | ĐÃ GỬI 25/12 (Fix bug feedback 0.9.18), cải thiện |

**25/12: đã gửi FB-35 đến FB-39 và phần còn hở của FB-33 cho thread "Fix bug feedback 0.9.18"** theo lời chủ dự án "Chuyển cả năm mục".

**25/12: FB-30 đến FB-34 đã sửa trên nhánh `claude/fix-bug-0.9.18` @ `71eb410`** (đọc từ sổ của nhánh đó, thread chưa nhắn báo cáo): CI Windows
lõi 979/979, giao diện 105/105, trợ lý 433 đạt / 12 bỏ qua. Chưa thử trên AutoCAD thật. FB-33 còn hở câu "tạo trang in A3" (xem Đợt E).

**25/12: đã gửi FB-30 đến FB-34 cho thread "Fix bug feedback 0.9.18"** theo lời chủ dự án "chuyển hết đến nhánh sửa đi"; thread đó báo kết quả về
thread này. Lúc gửi, nhánh sửa đang ở `c569bfc` và chưa có mục nào trong năm mục được sửa.

**25/12: chủ dự án yêu cầu "sửa hoàn thiện các phần này đi"** cho 8 mục còn hở một phần (FB-1, 9, 10, 13, 15, 16, 25, 26). Đã gửi thread "Fix
bug feedback 0.9.18" kèm bằng chứng và việc cần làm của từng mục; chờ thread đó báo về. FB-19 (chưa sửa) và FB-24 (không sửa có chủ ý) không nằm
trong yêu cầu này.

**24/12, 21:27: thread "Fix bug feedback 0.9.18" báo đã sửa xong trên nhánh `claude/fix-bug-0.9.18` @ fb8566f**, trừ FB-19 (chưa sửa), FB-24
(không đổi code, ghi vào tài liệu) và FB-25 (chỉ ghi tài liệu). Nguyên nhân, cách sửa và test của từng mục: `docs/sua-loi-0.9.18.md` trên nhánh
đó. CI Windows (kho CI riêng) @8e649cd: lõi 950/950, giao diện 105/105, trợ lý 433 đạt / 12 bỏ qua, dựng 3 bản 0 lỗi. **Chưa mục nào được thử
trên AutoCAD thật.** Cột "Trạng thái" ở bảng trên là tình trạng lúc gửi.

**24/12, 21:15: đã gửi FB-13 đến FB-29 cho thread "Fix bug feedback 0.9.18"** theo lời chủ dự án "Chuyển FB-13 đến FB-29"; thread đó báo
kết quả theo số FB về thread này.

**Từ 24/12 (tối): toàn bộ FB-1 đến FB-12 do thread "Fix bug feedback 0.9.18" sửa** (`session_01D56HmJtZN8z8Uk3rcnAjuK`, nhánh
`claude/fix-bug-0.9.18`, tách từ `main` 0.9.18). Chủ dự án: "mở sub-thread từ nhánh chính để Fix bug feedback version 0.9.18 đi. Gửi toàn bộ
feedback trên sang cho thread đó fix". Cột "Thread nên nhận" và "Trạng thái" ở bảng trên là tình trạng trước lúc đó; hai thread cũ (Gộp nhánh &
phát hành, Thư mục làm việc) đã được nhắn ngừng nhận mục FB mới và bàn giao nhánh + commit (`claude/fix-fb-0.9.18`, `claude/thu-muc-lam-viec`)
cho thread mới.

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
- **Đối chiếu log trợ lý 24/12 (UTC):** 09:44 tạo 7 tờ, lệnh dài đúng bằng chỉ có `name` (không `activate`); 10:19–10:20 chép / xóa để
  đổi khổ, cũng không có dấu hiệu mở tờ; 10:25 lưu; 10:42 chủ dự án báo trắng. Khớp với nguyên nhân trên, chưa rõ hỏng ở bước tạo
  hay bước chép. 11:18 tạo lại 8 tờ, lệnh dài đúng bằng `name` + khổ A3 + `activate: true`; 11:20 lưu. **Nếu file lưu 11:20 vẫn trắng
  thì nguyên nhân trên chưa đủ.**
- **Chủ dự án trả lời 24/12:** file lưu 11:20 UTC **vẫn trắng**. Các tờ đó có vẻ được mở ngay khi tạo (`activate: true`), nên thiếu viewport
  giấy **không đủ** giải thích. Nguyên nhân của lần này chưa biết.
- **Lỗi thứ hai, thấy rõ trong code:** `ZoomExtents` (`Drawing/ViewTools.cs`) luôn lấy phạm vi của Model rồi đặt cho khung nhìn đang mở. Đang ở tờ
  giấy thì khung nhìn bị đẩy tới tọa độ của Model, tờ 420 × 297 mm có thể nằm ngoài màn hình và trông trắng. Log 10:42: trợ lý mở lần
  lượt 8 tờ và gọi `zoom_extents` ở từng tờ. Không giải thích được lần 11:20 (không có `zoom_extents` sau khi tạo lại).
- **Hướng cần kiểm tiếp:** khung nhìn của tờ, viewport tắt hoặc sai tâm, nền đã gỡ lúc 10:28 (`detach_xref`), đang mở nhầm file cũ. Cần ảnh
  tab bị trắng và file DXF của bản vẽ.
- **Yêu cầu sửa thêm (tớ tự đặt):** trước khi lưu, kiểm các tờ đủ viewport giấy; thiếu thì sửa hoặc báo rõ, không báo xong.
- **Yêu cầu sửa (tớ tự đặt):** mở tờ mới một lần rồi trả về tab cũ; `add_viewport` bảo đảm tờ đã khởi tạo trước khi
  thêm (làm ngoài transaction); `list_layouts` đếm đúng.
- **Rủi ro:** vừa. Đổi tab làm màn hình nháy; đổi tab trong lúc có transaction dễ lỗi.
- **Cách tự kiểm:** trên AutoCAD thật: tạo tờ mới, thêm viewport, mở tab thấy đủ khung tên và hình; `list_layouts` = 1.
- **Ước giờ:** 1–2 giờ.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Đọc file DXF chủ dự án gửi 24/12 (8 tờ):**
  - Cả 8 tờ đều đủ viewport giấy, đủ khung tên và chữ, layer không tắt / đóng băng, viewport nhìn đúng chỗ có hình trong Model. Không viewport nào
    có cờ tắt (nhóm 90, 0x20000). Hai giả thuyết "thiếu viewport giấy" và "viewport bị lưu ở trạng thái tắt" **đều không đúng** với file này.
  - **Lỗi chắc chắn, chưa ai sửa:** giấy nằm **dọc** (`PlotRotation` = 90, giới hạn trang 297 × 420) trong khi khung tên vẽ ngang 400 × 277, nên khoảng
    một phần ba tờ nằm ngoài giấy. `SetUpSheet` (`Drawing/LayoutTools.cs`) đặt khổ giấy mà không đặt hướng giấy; nhánh sửa cũng chưa có.
  - Tờ SD có một viewport thừa nhìn cả Model, có vẻ do lần thử `MVIEW`.
  - Dữ liệu **không giải thích** được trắng cả trang: `ZOOM E` ở tờ SD đã tính đúng phạm vi khung tên. Cần ảnh màn hình; nghi phần hiển thị hoặc mở nhầm file.
- **Ảnh màn hình 24/12:** tờ SD hiện đủ khung tên và hình, giấy dọc, khung tên tràn ra ngoài. Khớp file DXF. Tờ này không còn trắng; chưa biết
  các tờ kia trên màn hình ra sao (theo dữ liệu thì phải hiện).
- **Hai điểm phải sửa kèm hướng giấy:** 1. chưa gán máy in thì lề trang là 7,5 / 20 mm, gốc tọa độ không ở góc giấy, nên xoay ngang xong khung tên vẫn
  tràn mép trên 10 mm; 2. `plot_pdf` với `landscape: true` đặt góc 90 trên khổ 420 × 297 vốn đã ngang, và không truyền thì giữ góc 90 của tờ:
  cả hai có thể ra PDF dọc, cắt khung tên (suy từ code, chưa in thử).
- **Thử trên AutoCAD 2024 thật 24/12 (Remote Control, trên bản sao, file gốc không đụng):** mở file lưu 18:20 từ đĩa, đặt 8 tờ thành `DWG To PDF.pc3`,
  `ISO_full_bleed_A3_(420.00_x_297.00_MM)`, `PlotRotation` = 0, in PDF cả 8 tờ. Các tờ đã xem (SD, 01, 02, MC) có khung tên nằm gọn trong giấy, đủ
  hình. Mọi viewport báo đang bật sau khi mở tab. **Không tờ nào trắng**, nên file không hỏng; lỗi thật là hướng giấy và lề giấy.
- **Trạng thái:** ĐÃ SỬA MỘT PHẦN 24/12/2026, nhánh `claude/fix-fb-0.9.18` @f2c014f. **Chưa coi là xong.**
- **Đã sửa:** tờ mới / tờ chép luôn có viewport giấy; viewport thêm vào tờ không đang mở được kiểm và bật lên; `zoom_extents` ở tờ giấy
  lấy phạm vi của tờ; tờ mới đổi sang mm; `list_layouts` và `save_drawing` báo tờ hỏng; lệnh mới `repair_layouts`.
- **Đọc lại log 24/12 (chủ dự án gửi lại đúng file cũ, giống từng byte):** 8 tờ được tạo lần lượt, mỗi tờ có vẻ kèm `activate`, rồi một `batch_execute`
  duy nhất. Tờ tạo cuối (tên 13 ký tự, dài nhất) là tờ đang mở lúc đó. Nếu giả thuyết dưới đúng thì riêng tờ này phải hiện hình.
  Giả thuyết dưới **không** giải thích được nếu cả khung tên cũng mất, vì khung tên không nằm trong viewport.
- **Giả thuyết khớp nhất cho lần 11:18:** log có 8 lệnh tạo tờ rồi một `batch_execute` lớn sau cùng; viewport thêm vào các tờ không
  đang mở có thể bị lưu ở trạng thái tắt. Chờ chủ dự án thử `MVIEW` → `ON` → `ALL`, hoặc file DXF.

### FB-2 — Plugin không nhìn được trang giấy

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** (cùng ảnh FB-1; tớ tách riêng)
- **Hiện trạng:** `Drawing/CaptureTools.cs` `Capture.Render` chỉ vẽ Model space.
- **Có sẵn để dùng lại:** nhánh `claude/optimistic-brown-4npdn8` (không thuộc 0.9.18) commit a8cbf73, `capture_view` hiện tờ như khi in.
- **Yêu cầu sửa (tớ tự đặt):** `capture_view` chụp được layout; trước mắt trợ lý không đoán nguyên nhân khi chưa
  kiểm được.
- **Rủi ro:** vừa đến cao (vẽ viewport ngoài màn hình phải thử trên AutoCAD thật).
- **Cách tự kiểm:** chụp một tờ có khung tên và viewport, ảnh khớp với tab trên màn hình.
- **Ước giờ:** 3–5 giờ.
- **Thread nên nhận:** Gộp nhánh & phát hành.
- **Trạng thái:** ĐÃ SỬA 24/12/2026, nhánh `claude/fix-fb-0.9.18`: `capture_view` có `layout`. Trùng việc với a8cbf73, khi gộp phải chọn một cách.

### FB-3 — Lưu bản vẽ, mở lại thì khung chat trống

- **Ngày:** 24/12/2026
- **Lời chủ dự án:** "Tại sao lưu file vào rồi mở lên lại ra file mới"; hỏi lại thì chọn "Khung chat trống" (bản vẽ mở đúng).
- **Hiện trạng:** đoạn chat lưu trên máy theo đường dẫn bản vẽ (`Core/ChatKeys.cs` `For`). Bản chưa lưu dùng khóa tạm.
  - Từ 0.9.17 trở về trước: lưu Drawing1 thành A.dwg thì lịch sử không đi theo. Đã sửa ở mục FB-12 của
    `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`, có từ 0.9.18 (`ChatController.DrawingKey.cs`), checklist AF.
  - Còn hở ở 0.9.18: đổi tên file ngoài AutoCAD, hoặc mở bản sao mang tên khác, thì không có thẻ hỏi dùng lại.
    `OfferOldChats` và `ShowOldChats` chỉ tìm file cùng tên, đoạn chat của bản chưa lưu và đoạn chat bị lưu đè.
  - Máy khác hoặc tài khoản Windows khác: không có lịch sử (đã ghi "không xử lý").
- **Đối chiếu log trợ lý 24/12:** từ 09:05 UTC máy chạy 0.9.18. Sau khi lưu 10:25 và mở lại AutoCAD (10:31), tin 10:42 nối lại đúng phiên
  cũ, nên lần đó đoạn chat **không mất**. Khả năng chính của lần đó là khung chat không tự hiện (FB-4).
- **Yêu cầu sửa (tớ tự đặt):** `CLAUDECHATHISTORY` có thêm mục xem mọi đoạn chat gần đây; nhận ra file đổi tên bằng mã
  nhận dạng trong DWG (FINGERPRINTGUID). Chỉ hỏi, không tự gắn, vì các file tạo từ cùng một file gốc có thể trùng mã.
- **Rủi ro:** thấp đến vừa.
- **Cách tự kiểm:** checklist AF1, AF2, AF6; thêm: đổi tên file trong Windows rồi mở, có thẻ hỏi dùng lại.
- **Ước giờ:** 2–3 giờ.
- **Thread nên nhận:** Thư mục làm việc (thread đã làm mục FB-12 cũ).
- **Trạng thái:** ĐÃ SỬA 24/12/2026 trên nhánh `claude/thu-muc-lam-viec` (b99f9ec, d2d43cf), chưa gộp `main`.
- **Thread báo:** test lõi 890/890, UI 103/103, trợ lý 431 đạt / 12 bỏ qua; CI đỏ ở bước tải file lên vì hết dung lượng lưu trữ
  (CI chạy ở kho khác, thread này chưa tự xem được). Chưa thử thật: checklist AF5, AF7, AF8, AF9.
- **Kèm theo:** sửa luôn test `release-channel` đỏ trên Windows (CRLF), việc chủ dự án từng để sau; chỉ đổi file test.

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
- **Trạng thái:** ĐÃ SỬA 24/12/2026, nhánh `claude/fix-fb-0.9.18`: khung chat tự mở lại, ô "Tự mở khi mở AutoCAD" trong ⚙.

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
- **Trạng thái:** ĐÃ SỬA 24/12/2026, nhánh `claude/fix-fb-0.9.18`: chụp chỉ dựng vùng nhìn, giới hạn khoảng 4 giây; đọc DWG từng đoạn có nghỉ
  (mở file vẫn một lần liền); regen gộp; chữ dài dựng thưa hơn; log tách thời gian chờ / giữ. Không làm: nhường khi chuột vừa động.
- **Đo từ log trợ lý 24/12 (giờ UTC; thời gian gồm cả chờ và chạy; 358 lệnh, tổng khoảng 226 giây trên 3089 giây các lượt):**

  | Lệnh | Số lần | Lâu nhất | Tổng |
  | --- | --- | --- | --- |
  | `capture_view` | 12 | 13,2 s | 89 s |
  | `folder_review` | 41 | 24,9 s (bản 0.9.16.9); 10,7 s (0.9.18) | 81 s |
  | `verify_drawing` | 51 | 1,6 s | 17 s |
  | `create_layout` + `delete_layout` | 64 | 2,0 s | 17 s |
  | `batch_execute` | 31 | 0,9 s | 1,5 s |

  - 8 / 12 lần `capture_view` mất 9,4–13,2 s, đều sau khi gắn bản vẽ nền (09:37); 4 lần còn lại dưới 1 s. Code thêm cả
    model space, gồm cả nền, vào thiết bị vẽ ngoài màn hình ở mỗi lần chụp (`CaptureTools.cs` `Render`).
  - `folder_review` đọc DWG trên luồng chính (`FolderCadTools.ReadCad`); log không ghi file nào là DWG.
  - Dự đoán ban đầu "vẽ gộp là chỗ nặng nhất" **sai**: `batch_execute` nhanh. **Bỏ đợt 2.**
  - Log này không đo: chép phiên bản đầu lượt, snapshot cuối lượt, dựng chữ khung chat.
- **Thứ tự sửa mới (tớ tự đặt):** 1. `capture_view` chỉ dựng đối tượng trong vùng chụp, có giới hạn thời gian; 2. đọc DWG khi
  rà soát thư mục thì nghỉ giữa các file / các phần; 3. các việc còn lại của đợt 1.

### FB-6 đến FB-11 — Thử plugin trên máy chủ dự án (24/12/2026)

- **Lời chủ dự án:** "việc cấp quyền này để cậu test lại tính năng đã thực hiện rồi kiểm tra vấn đề và list ra báo cáo về thread này để check
  lại plugin và fix lỗi. thực hiện nghiên cứu lại với cả plugin"
- **Môi trường:** AutoCAD 2024 (R24.3), plugin 0.9.18.0, Windows. Nguồn: log 21–24/12, `CLAUDECHATSELFTEST` trong một AutoCAD riêng (1 lần chạy
  đủ), code `main`. Các bản sửa FB-1 đến FB-5 chưa có trên máy này nên chưa thử được.
- **FB-6.** `DrawingReader.Read` mở tới `MaxCheckEntities` = 60000 đối tượng trên luồng chính, gồm cả bản vẽ nền, sau mỗi lượt có vẽ, và thêm
  một lần trong `verify_drawing` (`ChatController.RuleGate.cs`). Log 0.9.18: lần nào cũng chạm 60000; từ lúc đóng nhóm hoàn tác tới lúc
  kiểm xong mất 2,0 giây (16:52) rồi tăng dần tới 3,8 giây (17:22) dù số đối tượng không đổi. Khoảng này gồm cả phần tính ở nền, chưa tách.
  Chạm trần nghĩa là phần nền chưa được đọc hết. Đề xuất: nhớ kết quả đọc nền, chỉ đọc lại phần đã đổi.
- **FB-7.** `FinishTurn` đếm mọi vi phạm chưa bỏ qua, không trừ loại `ReadOnly` (trong nền, không sửa được ở bản vẽ này). Con số 234 / 278 / 300 vì vậy
  không cho biết bao nhiêu là của bản vẽ. Tỷ lệ thật chưa đếm. Đề xuất: ghi tách "của bản vẽ" và "trong nền".
- **FB-8.** `OfferOldChats` hỏi về mọi đoạn chat `unsaved:` khi mở file đã lưu mà chưa có lịch sử. Thấy thật: mở bản sao mới thì hiện popup 6 đoạn chat
  Drawing1 không liên quan. Đề xuất: chỉ hỏi khi bản vẽ vừa lưu lần đầu, hoặc dùng mã nhận dạng của FB-3.
- **FB-9.** Tự kiểm: 6 mục không đạt. Chắc chắn báo sai: "Biên bản (snapshot)", vì `SelfTest` gọi `Reset` xóa file rồi mới đọc dung lượng. Chưa rõ: gắn nền
  (có vẻ chưa thấy tham chiếu trong transaction chưa ghi), theme palette, icon thanh trạng thái, phiên Claude, "Drawing1 bị đụng tới"; bài
  chạy lúc AutoCAD vừa mở 12 giây nên cần chạy lại khi đã rảnh.
- **FB-10.** Log 17:37:57 sau khi mở lại file: "137 changed objects". Từ lần lưu 17:25 log chỉ thấy một lần gỡ nền. Có thể là báo sai, và trợ lý đã dựa vào danh sách
  này để giải thích sai ở FB-1. Chưa rõ nguyên nhân.
- **FB-11.** Log "chat follows the drawing: first save → Drawing2.dwg", file chat khóa `drawing2.dwg`: bản vẽ chưa lưu có lúc bị coi là đã có tên
  (`IsNamedDrawing`). Mới thấy khi mở file bằng lệnh tự động. Rủi ro lẫn chat giữa các phiên.
- **Sửa lại chẩn đoán FB-4:** ở cả 4 lần mở AutoCAD trên 0.9.18 có trong log, khung chat tự lên trong khoảng 2 giây (AutoCAD tự gọi lại `CLAUDECHAT`).
- **Sửa lại chẩn đoán FB-3:** lần 17:32 AutoCAD mở ra Drawing1 trống nên khung chat cũng trống; 17:37 mở đúng file thì 36 tin cũ còn đủ.
- **Không phải lỗi plugin:** in PDF bản vẽ này khoảng 35 giây mỗi tờ kể cả khi in ngoài plugin. Báo "không thấy bản mới" (404) là do kho riêng tư, đã biết.
- **Đã gửi 24/12** theo lời chủ dự án "Chuyển cả FB-6 đến FB-12": FB-6, FB-9, FB-10 cho thread Gộp nhánh & phát hành; FB-7, FB-8, FB-11
  (và FB-12) cho thread Thư mục làm việc. Hai thread báo lại thread này khi xong.
- **Thấy một lần:** `save_drawing` lỗi "Error saving the document" ngày 21/12 (0.9.16.x), chưa lặp lại.

### FB-12 — Báo cáo rà soát đếm thừa "file không xem được"

- **Ngày:** 24/12/2026 (tìm ra khi viết bài tự kiểm Thư mục làm việc)
- **Hiện trạng:** `Core/FolderReview.cs` `Result` / `Report`: tổng số "file" = file đã vào sổ + mọi thứ bị bỏ qua, gồm cả **thư mục** `Quy tắc ClaudeCAD/`
  do chính plugin tạo, thư mục ẩn (`.git/`…) và file bí mật. Thử: thư mục có 1 tài liệu + `.env` + `.git/` + thư mục quy tắc ra
  "4 file · không xem được 3". Log máy chủ dự án 24/12: "đã đọc 22/28 file, 6 không xem được".
- **Vì sao đáng sửa:** người đọc hiểu là 6 tài liệu của mình không đọc được, trong khi một phần là thư mục của plugin và thư mục ẩn.
- **Yêu cầu sửa (tớ tự đặt):** không tính thư mục quy tắc của plugin vào tổng; thư mục ẩn / file bí mật ghi ở dòng riêng "bỏ qua theo quy định",
  không gộp vào "không xem được". Vẫn nêu đủ tên như hiện nay.
- **Rủi ro:** thấp. **Ước giờ:** 1 giờ. **Thread nên nhận:** Thư mục làm việc.
- **Trạng thái:** ĐÃ GỬI 24/12 (thread Thư mục làm việc)

## Kết quả đợt 1 (24/12/2026)

- Thread báo test đạt cho cả hai nhánh: lõi 898/898, UI 105/105, trợ lý 431 đạt / 12 bỏ qua / 0 lỗi (nhánh `claude/fix-fb-0.9.18`). CI ở kho
  khác, thread này chưa tự xem được. Phần đụng AutoCAD mới biên dịch, chưa chạy thật.
- Thử gộp (không ghi): `claude/fix-fb-0.9.18` với `claude/thu-muc-lam-viec` chỉ đụng `bo-cai/README.md`; với nhánh vẽ shop đụng 4 file, với nhánh
  làm việc song song đụng 5 file.

## Đợt thử thứ hai theo kế hoạch tự kiểm (24/12/2026, tối) — FB-13 đến FB-25

Chủ dự án yêu cầu: "sau đó dùng remote control để test theo file đó. ghi lại bug hoặc các case tính năng có thể cải thiện thành list feedback tiếp
theo gửi về thread này để nhiên cứu". File kế hoạch: `docs/ke-hoach-selftest-toan-plugin.md`.

**Đã thử (máy chủ dự án, plugin 0.9.18.0, không mở thêm AutoCAD, không đụng bản vẽ đang mở):**

| Nhóm trong kế hoạch | Cách thử | Kết quả |
| --- | --- | --- |
| A. Môi trường | Liệt kê thư mục cài, thư mục dữ liệu, màn hình | Đủ file, 3 bản build cùng 0.9.18.0; màn hình hiệu dụng 1280×720 (150 %) → FB-18 |
| P. Lịch sử chat | Đọc 30 file chat (chỉ khóa, tên, số tin; không đọc nội dung) | → FB-16, bổ sung FB-11 |
| M. Snapshot, bản sao phiên bản | Đọc 6 snapshot, 11 bản sao | Bản sao đúng thiết kế; → bổ sung FB-10 |
| X / R. Hiệu năng, trợ lý | Thống kê 845 lần gọi lệnh trong log 21–24/12 và log trợ lý | → FB-13, 14, 15, 19, 20, 22, bổ sung FB-5 |
| W. Cập nhật | Gọi hàm so phiên bản, đọc manifest | Đúng với 7/8 ca → FB-24 |
| U. File đính kèm | 24 đuôi file, giới hạn ảnh, PDF in từ AutoCAD | Giới hạn ảnh đúng; PDF in từ AutoCAD đọc được chữ (981 và 3.099 ký tự) → FB-21 |
| B. Cửa sổ nổi | Tính kích thước popup trên màn hình 1280×680 | 560×300 và 860×544: vừa màn hình; 5 vị trí đã lưu đều nằm trong màn hình |
| Y. Lời báo lỗi | 12 loại lỗi | Đều ra tiếng Việt → FB-22 |
| X. Tốc độ lõi | Kiểm hành lang 500–16.000 đường; lập chỉ mục 500 file | → FB-23, FB-25 |

**Chưa thử được:** các nhóm cần chạy lệnh bên trong AutoCAD (C–L lệnh vẽ / sửa / block / layer, J trang in, N tự kiểm bản vẽ, O quy tắc trên bản vẽ
thật, Q giao diện, S Claude thật). Lý do: AutoCAD duy nhất đang mở giữ bản vẽ gốc chưa lưu của chủ dự án; AutoCAD đặt `SECURELOAD=1` nên nạp một
DLL thử từ `Claudetest` phải thêm thư mục tin cậy (đổi cài đặt bảo mật của AutoCAD, tớ không tự làm); màn hình 150 % có lúc chặn AutoCAD thứ hai.

### FB-13 — `plot_pdf` lỗi 6/11 lần, mỗi lần khoảng 29 giây

- **Số liệu:** log 21–24/12: 11 lần gọi, 6 lần lỗi. Thời gian trung vị 28,7 giây, lớn nhất 28,9 giây (gần như mọi lần đều xấp xỉ 28,7 giây, giống chạm
  một hạn thời gian; chưa xác nhận). Lỗi: 5 lần "AutoCAD không nhận hình này (InvalidInput). Kiểm tra điểm / kích thước…", 1 lần "parameter 'scale'
  must be a string".
- **Vì sao đáng sửa:** hơn nửa số lần in thất bại; câu báo lỗi nói về "điểm / kích thước" trong khi đây là lệnh in, nên Claude không biết sửa gì.
  Liên quan FB-1 (hướng giấy, lề) nhưng là lỗi riêng.
- **Cần nghiên cứu:** `InvalidInput` phát ra ở bước nào của `PlotPdf` (`Drawing/LayoutTools.cs`); vì sao mọi lần đều mất khoảng 29 giây (in thử ngoài
  plugin trên bản vẽ này mất khoảng 35 giây mỗi tờ); nhận `scale` dạng số.

### FB-14 — Bắt điểm trong bản vẽ nền lỗi 9/10 lần

- **Số liệu:** `get_snap_points` 10 lần, 9 lần lỗi `ENTITY_NOT_FOUND`: "nền … không có đối tượng <handle> (lấy từ list_base_entities…)".
  `measure_distance` 1 lần lỗi cùng kiểu. Trong khi `list_base_entities` 31 lần đều thành công.
- **Suy đoán (chưa kiểm):** handle mà `list_base_entities` trả về không dùng lại được ở `get_snap_points` (khác nền, nền đã gắn lại, hoặc handle
  bị rút gọn / đổi dạng khi gửi cho Claude).
- **Vì sao đáng sửa:** đây là đường chính để vẽ bám theo bản vẽ nền; lỗi thì Claude phải ước lượng tọa độ.

### FB-15 — Trợ lý nạp 19 skill không liên quan CAD

- **Số liệu:** dòng khởi tạo phiên trong log trợ lý liệt kê 22 skill: 3 skill của dự án và 19 skill có sẵn của Claude Code (nghiên cứu sâu, thiết
  kế, biểu đồ, rà soát code, lịch hẹn, vòng lặp, viết plugin…). Số lệnh mỗi phiên: 115–126.
- **Vì sao đáng sửa:** mô tả 19 skill này nằm trong lời nhắc của mọi lượt (tốn token), và Claude có thể kích hoạt nhầm một skill không dành cho
  AutoCAD.
- **Cần nghiên cứu:** tắt skill có sẵn khi tạo phiên trong `agent/src/agent/session.ts`, chỉ để skill của plugin.

### FB-16 — File chat rác

- **Số liệu (30 file chat):** 13 file có 0 tin (chỉ mở bản vẽ, chưa chat); trong đó có chat của chính bài tự kiểm (`selftest.dwg`,
  `version-copy.dwg`) và của bản vẽ tạm `Drawing2.dwg`, `Drawing3.dwg` mang khóa kiểu file (bằng chứng thêm cho FB-11). 15 chat "Drawing1" kiểu
  chưa lưu, 8 cái có nội dung (nhiều nhất 66, 45, 38 tin) không còn gắn với bản vẽ nào. Còn một file sao lưu `.truoc-khi-co-tab` 224 KB.
- **Vì sao đáng sửa:** chat rỗng và chat mồ côi là nguồn của popup FB-8; chat dài trên bản vẽ chưa lưu thì người dùng khó tìm lại.
- **Yêu cầu (tớ tự đặt):** không ghi file khi đoạn chat chưa có tin; bài tự kiểm dọn chat của bản vẽ thử; có chỗ xem / gắn lại / xóa chat mồ côi.

### FB-17 — Log không được dọn

- **Số liệu:** log plugin 0,7–1,4 MB mỗi ngày, log trợ lý 50–130 KB mỗi ngày; 4 ngày = 4,1 MB. Trong code không thấy chỗ nào xóa log cũ (chỉ có chỗ
  gom log vào gói báo cáo lỗi).
- **Yêu cầu:** giữ N ngày gần nhất (vd. 14) hoặc giới hạn tổng dung lượng.

### FB-18 — Bộ cài kèm script đo đạc nội bộ

- **Số liệu:** thư mục cài có `agent\dist\dev\` gồm 6 script (chạy khô, đo lời nhắc, đo lượt, đo thật, so bộ nhớ đệm, đọc số token), khoảng 77 KB.
- **Vì sao đáng sửa:** không dùng khi chạy plugin; là công cụ nội bộ nằm trên máy khách.

### FB-19 — Token mỗi tin tăng nhanh khi đoạn chat dài

- **Số liệu (log trợ lý, token đọc từ bộ nhớ đệm chia cho số tin):** 21/12: 0,67 triệu / tin (42 tin); 22/12: 1,38 triệu (45 tin); 23/12: 2,16
  triệu (85 tin); 24/12: 2,53 triệu (39 tin). Token ghi bộ nhớ đệm ngày 23/12: 4,25 triệu. Lời nhắc cố định của một đoạn chat mới khoảng 27 nghìn
  token. Một lượt 24/12 gồm 16 lần gọi mô hình.
- **Cần nghiên cứu:** phần nào làm ngữ cảnh mỗi lần gọi lớn dần (lịch sử chat 119–170 tin, kết quả lệnh đọc, ảnh chụp); gợi ý "Nén ngay" có hiện
  đúng lúc không; FB-15 góp bao nhiêu.

#### FB-19: kết quả nghiên cứu (25/12/2026) — TẠM GÁC theo lời chủ dự án ("tạm thời bỏ qua fb này")

Nguồn: log trợ lý 24/12 (39 tin, 330 lần gọi mô hình), `Core/CompactAdvice.cs`, `agent/src/agent/session.ts`, `docs/ke-hoach-giam-token-dot-4.md`.

- **Nguyên nhân:** token đọc lại của một tin = số lần gọi mô hình trong tin × kích thước hội thoại lúc đó. Plugin chỉ tự nén khi hội thoại vượt
  **600k token** (`CompactAdvice.Threshold`, do chủ dự án chọn 07/12, giữ khi làm nén tự động 23/12), nên đoạn chat thường nằm ở 250–600k. Ngày
  24/12 có đúng một lần nén: 609.769 → 9.074 token; sau 1,5 giờ đã lên lại 450k.
- **Số đo 24/12:** mỗi tin gọi mô hình trung vị 5 lần, nhiều nhất 34 lần (riêng tin đó đọc lại 17,4 triệu token, 18 % cả ngày). Hội thoại lớn thêm
  trung vị 14k token mỗi tin. Một lượt rà soát thư mục làm hội thoại tăng 297k token trong một tin. Phần cố định (lời nhắc + mô tả lệnh, khoảng
  27k) chỉ chiếm 9 % token đọc lại.
- **Tính lại trên log 24/12 với ngưỡng thấp hơn** (mô phỏng thô, chưa chạy thật): 400k → giảm 35 %, nén 2 lần; 300k → 47 %, 3 lần; 200k → 59 %,
  4 lần; 150k → 68 %, 6 lần; 100k → 70 %, 8 lần; 60k → 75 %, 18 lần. Chỉ bỏ nội dung rà soát mà giữ 600k: giảm 6 %.
- **Cách xử lý đề xuất:** hạ ngưỡng tự nén xuống 150k–200k (đổi một hằng số, kèm test và tài liệu). Rủi ro: Claude quên chi tiết cũ thường hơn;
  hướng dẫn nén hiện đã giữ thông số đã xác nhận, ghi chú rà soát, handle chính. Việc phụ: ghi log kích thước kết quả từng lệnh để biết 14k mỗi
  tin đến từ lệnh nào; bớt lệnh gọi lặp (FB-20) và skill thừa (FB-15).
- **Quyết định:** chủ dự án chưa chọn ngưỡng, tạm gác. Chưa gửi thread nào.

### FB-20 — Claude gọi lệnh sai lặp lại theo cùng kiểu

Từ 845 lần gọi (31 lần lỗi) và các dòng cảnh báo:
1. `set_chat_standard` 3/7 lần bị từ chối: ghi layer mà người dùng chưa nhắc tới.
2. `LAYER_NOT_IN_STANDARD` 3 lần (`set_entity_props`, `import_file`): layer có sẵn trong bản vẽ nhưng không có trong bảng layer của skill.
3. `edit_text` 8 lần bị dừng vì "cần xác nhận": Claude gọi sửa trước khi xin xác nhận.
4. `erase_entities` 3/14 lần dùng handle đã xóa.
5. Tạo / xóa trang in lặp lại: `create_layout` 56 lần, `delete_layout` 43 lần trong 4 ngày.

Mỗi kiểu là một lượt gọi thừa (tốn thời gian và token). Cần nghiên cứu: sửa mô tả lệnh / lời nhắc, hay để plugin tự xử lý (vd. layer đã có trong
bản vẽ thì cho phép kèm cảnh báo).

### FB-21 — Lời từ chối khi đính kèm file chưa chỉ đường

- `.dwg`, `.dxf`: "chưa hỗ trợ loại file", trong khi plugin đọc được bản vẽ qua thư mục dự án / Bản vẽ gốc. Nên chỉ sang cách đó.
- `.heic`, `.webp` (ảnh điện thoại), `.msg`, `.eml`: không có gợi ý chuyển đổi.
- File không có đuôi: câu báo ghi `loại file ""`.
- Câu cho `.zip`: "…dùng các file bên trong rồi gửi lại" lặp ý.

### FB-22 — `save_drawing` lỗi không nói vì sao

- Log 21/12: "save_drawing: internal plugin error COMException: Error saving the document" (tiếng Anh, gửi cho Claude). Hàm đổi lời báo lỗi coi mọi
  `COMException` là "Windows hoặc AutoCAD đang bận, thử lại sau vài giây", có thể sai khi file chỉ đọc hoặc đang bị khóa.
- **Yêu cầu:** trước khi lưu kiểm file chỉ đọc / đang mở ở nơi khác / chưa có tên và báo đúng lý do.

### FB-23 — Kiểm hành lang: giới hạn 8.000 đoạn, thời gian tăng theo bình phương

- **Đo trên máy chủ dự án (lõi 0.9.18):** 2.000 đường 18 ms; 4.000 đường 70 ms; 8.000 đường 277 ms (gấp đôi số đường thì gấp 4 thời gian);
  16.000 đường: không kiểm, ghi "không kiểm được" (`RuleCheck.MaxSegments` = 8000).
- **Vì sao đáng nghiên cứu:** bản vẽ thật có nền thường vượt 8.000 đoạn trên layer tường, khi đó quy tắc bị bỏ (có ghi lý do). Dùng lưới ô để tìm
  đường gần nhau sẽ bỏ được giới hạn này. Liên quan FB-6.

### FB-24 — So phiên bản

- 0.9.18 → 0.9.18.1: **không** coi là mới hơn (số thứ tư bị bỏ). Bản thử trước đây từng đánh số bốn phần (0.9.16.x).
- 0.9.18 → 0.9.19-beta: coi là mới hơn (hậu tố bị bỏ).
- Có thể là chủ ý (bản sửa luôn lấy số kế tiếp); cần xác nhận và ghi vào tài liệu.

### FB-25 — Chỉ mục tài liệu

- **Đo:** 500 file chữ (khoảng 2 MB) → lập chỉ mục 0,36 giây, cập nhật khi không đổi gì 25 ms; file chỉ mục 5,4 MB (gấp 2,7 lần), dạng JSON chữ
  thường trong `%LocalAppData%\ClaudeCAD\index`. Trên máy thật đang có một file chỉ mục 5,1 MB từ 23/12.
- **Cần kiểm:** chỉ mục có bị xóa khi xóa dự án / bỏ thư mục không (chưa kiểm); tài liệu "Dữ liệu và quyền riêng tư" đã nói nội dung tài liệu
  được chép vào đây chưa.

### Bổ sung cho các mục cũ

- **FB-5:** tính cả 4 ngày, `capture_view` 39 lần, trung vị 9,7 giây, lớn nhất 31,7 giây, tổng 355 giây = khoảng 60 % tổng thời gian chạy lệnh
  (khoảng 590 giây). Có 1 cảnh báo "capture: SetViewFromViewport failed".
- **FB-9:** bài tự kiểm cũ để lại file chat cho `selftest.dwg` và `version-copy.dwg` (xem FB-16).
- **FB-10:** snapshot của bản vẽ MAI là loại đầy đủ (739 đối tượng: 295 chữ, 186 đường, 150 polyline, 45 kích thước, 40 chữ nhiều dòng, 8 `BlockBegin`
  + 8 `BlockEnd`…). Chữ ký của mỗi đối tượng gồm cả hộp bao; nghi hộp bao của chữ / kích thước / đối tượng trên trang in chưa mở đổi sau khi mở lại
  file. `BlockBegin` / `BlockEnd` không phải đối tượng vẽ, không nên nằm trong snapshot.
- **FB-11:** có file chat khóa kiểu file cho `Drawing2.dwg`, `Drawing3.dwg`.

## Đợt thử thứ ba: chạy lệnh trong một AutoCAD riêng (24/12/2026, 20:55–21:05) — FB-26 đến FB-29

Chủ dự án đồng ý ("Thử trong AutoCAD riêng"). Cách làm: biên dịch một file thử trong `Claudetest`, thêm tạm thư mục đó vào thư mục tin cậy của
AutoCAD, mở một AutoCAD 2024 thứ hai trên bản vẽ tạm `Drawing1`, gọi lệnh qua đúng bộ điều phối lệnh của plugin 0.9.18.0 (116 lệnh đăng ký) với
tham số như trợ lý gửi, không qua Claude. Hai lượt: lượt 1 khoảng 150 lần gọi (bị chạy chồng hai lần do script thừa một dòng trống, nên chỉ dùng
các kết quả không phụ thuộc thứ tự); lượt 2 khoảng 75 lần gọi, chạy sạch. Sau khi thử: thư mục tin cậy đã trả về như cũ, AutoCAD và bản vẽ gốc
của chủ dự án không bị đụng (giờ sửa file vẫn 18:20:56).

**Giới hạn của đợt này:** bản vẽ tạm theo mẫu inch mặc định của AutoCAD, không phải bản vẽ thật; bộ thử tự đóng vai "lượt chat" nên chưa đi qua
giới hạn layer, chuẩn của skill, bước xin xác nhận; `attach_base_drawing` không thử được vì cần dự án (thử bằng `attach_xref`); chưa thử giao diện
và Claude thật.

**Chạy đúng:**

| Nhóm | Kết quả |
| --- | --- |
| C. Vẽ hình | 13/14 lệnh vẽ đúng (trừ hatch, FB-26); tham số sai đều bị từ chối bằng câu tiếng Việt rõ; tọa độ 586123,456 / 2345678,123 giữ đủ số lẻ |
| D. Chú thích | Chữ, chữ nhiều dòng, 5 loại kích thước, mũi tên ghi chú, bảng đều tạo được; tiếng Việt đọc lại đúng; số đo kích thước đúng (4000; 7211,1) |
| E. Sửa hình | Dời, chép, xoay, phóng, đối xứng, offset, 2 loại mảng, bo góc, vát góc, phá khối, nối, đổi màu, sửa polyline, xóa, cắt, kéo dài: đúng. Handle không có / đã xóa: báo rõ. Layer khóa: từ chối cả sửa lẫn vẽ |
| H. Đọc, đo | Khoảng cách 4000; diện tích 24 m² và 6 m²; hộp bao, đếm, liệt kê có ghi "còn 103 đối tượng"; bắt điểm trên đối tượng của bản vẽ: đúng |
| F, G. Layer, kiểu, block | Đúng; tên layer có dấu được; ký tự cấm bị từ chối; block trùng tên được báo |
| L. Lệnh gộp | 200 đường trong 13 ms; lệnh hỏng giữa chừng không làm hỏng lệnh trước / sau; lệnh cấm trong gộp bị từ chối |
| M. An toàn | **Một lần U đưa bản vẽ về đúng trước lượt** (13 → 8 đối tượng, hình đã dời về chỗ cũ). **"Chỉ xem": cả 78 lệnh ghi đều bị từ chối** |
| N. Tự kiểm bản vẽ | Bắt đúng đường trùng, polyline hở 3 mm, cao độ Z khác 0, đoạn chồng nhau; mặc định tự sửa 2 loại đầu |
| X. Tốc độ | Hầu hết lệnh dưới 20 ms; chụp hình bản vẽ nhỏ 0,04–0,46 giây |

### FB-26 — `draw_hatch` lỗi mọi cách gọi

- **Thử:** 8 cách (theo hình chữ nhật, polyline kín, đường tròn, theo điểm; mẫu ANSI31, SOLID, không đưa mẫu; có / không tỷ lệ). **Cả 8 đều lỗi**
  "AutoCAD không nhận hình này (InvalidInput)…", lặp lại ở cả hai lượt.
- **Chưa biết:** có lỗi trên bản vẽ đơn vị mm không (bản vẽ thử theo mẫu inch). Log 4 ngày của máy này không có lần gọi `draw_hatch` nào.
- **Cần làm:** thử lại trên bản vẽ mm; nếu vẫn lỗi thì đây là lệnh hỏng hoàn toàn.

### FB-27 — `find_text` phân biệt dấu

- "phong khach" → 0 kết quả; "Phòng khách" → tìm thấy. Tìm trong tài liệu của Thư mục làm việc đã không phân biệt dấu, tìm chữ trên bản vẽ thì chưa.

### FB-28 — Thông tin trang in chưa đủ cho Claude

- `create_layout` với `device` "DWG To PDF.pc3" và `media` khổ A3 tràn lề: trang tạo ra vẫn ghi máy in "None", khổ giấy thành "ISO_A3" (không
  phải khổ đã đưa). Có thể là chủ ý ("trang mới không gán máy in") nhưng khi đó hai tham số này gây hiểu nhầm.
- `list_layouts` trả tên, máy in, khổ giấy, kích thước giấy, số khung nhìn, số đối tượng; **không có hướng giấy, lề, vùng in được**. Thiếu các số
  này thì Claude không tự thấy được tình huống FB-1 (giấy dọc, khung tên ngang).

### FB-29 — Bản vẽ mới từ mẫu inch

- `Drawing1` mặc định của máy này là mẫu inch (`INSUNITS` = 1). `get_drawing_info` trả một câu cảnh báo tiếng Anh cho Claude ("…Coordinates are
  still interpreted as drawing units = mm") rồi vẽ tiếp theo mm. Bản vẽ làm ra vì vậy mang đơn vị inch dù nội dung là mm.
- Bản sao bản vẽ của chủ dự án khi gắn làm nền được báo "units: inch, mm_per_unit: 25.4". Rủi ro (chưa kiểm): gắn bản vẽ như vậy vào một bản vẽ mm
  thì bị phóng 25,4 lần; mẫu hatch và kiểu nét cũng theo bộ inch.
- **Cần nghiên cứu:** khi bắt đầu trên bản vẽ trống đơn vị không phải mm, hỏi người dùng có đổi sang mm không.

### Bổ sung có bằng chứng cho các mục cũ

- **FB-2 (xác nhận trên 0.9.18):** khi đang ở trang in, `capture_view` trả đúng tấm ảnh của Model (hai ảnh trùng nhau từng byte), `zoom_extents`
  trả phạm vi của Model. Plugin 0.9.18 không nhìn thấy trang giấy.
- **FB-13 (đã khoanh được chỗ lỗi):** trên trang A3 vừa tạo, `plot_pdf` lỗi "InvalidInput" sau 17–40 ms ở 3 cách gọi dùng vùng in mặc định (theo
  trang): chỉ đưa trang + file; thêm máy in + khổ giấy; thêm tỷ lệ 1:1. Đổi `area` thành `extents` thì in được, PDF đúng A3 ngang (1191 × 842
  điểm). Tức là **in theo trang (vùng in mặc định) đang hỏng**; `scale` dạng số bị từ chối vì đòi chuỗi. Mỗi lần in thành công mất **28,6 giây
  dù bản vẽ chỉ có 8 đối tượng**, nên thời gian không do bản vẽ nặng (in tay ngoài plugin trên máy này cũng khoảng 35 giây mỗi tờ: nghi do máy /
  trình điều khiển PDF, cần đo riêng).
- **FB-14 (tái hiện 100 %):** gắn nền, gọi `list_base_entities` nhận handle dạng `NEN|3CA`, đưa ngay handle đó cho `get_snap_points` và cho bắt
  điểm trong `measure_distance`: cả hai báo "nền NEN không có đối tượng 3CA". Lặp lại với tên nền có dấu cách, ngoặc và tiếng Việt. Không cần nạp
  lại nền mới lỗi. (Thử với `attach_xref`; `attach_base_drawing` cần dự án nên chưa thử.)
- **FB-22 (nặng hơn đã ghi):** đặt file thành chỉ đọc rồi gọi `save_drawing`: **lệnh không bao giờ trả về** (chờ hơn 4 phút, log không có dòng
  kết thúc; nhiều khả năng AutoCAD đang hiện hộp thoại báo file chỉ đọc). Trong khung chat thì lượt sẽ treo cho tới khi người dùng thấy hộp thoại.
- **FB-16:** mỗi lần mở AutoCAD thử lại sinh thêm file chat rỗng cho `Drawing1`, `t1.dwg`, `t2.dwg`.

## FB-1, FB-9, FB-10: nghiên cứu tiếp (25/12/2026)

Chủ dự án yêu cầu: "nghiên cứu sửa tiếp các fb1, fb9, fb10".

**Tình trạng code:** thread "Fix bug feedback 0.9.18" đã đẩy `f332ffc` (25/12, 07:54) cho cả ba mục: test lõi dùng đúng số của bản vẽ ngày 24/12
(khung tên 400 × 277), `CLAUDECHATSELFTEST` làm lại cảnh giấy hỏng rồi sửa (FB-1); mục tự kiểm tra xem handle mới thuộc về đối tượng nào (FB-9); mục
"Lưu, mở lại không sửa gì" (FB-10). Phần còn hở của cả ba là **nguyên nhân gốc chưa được xác nhận trên AutoCAD**, không phải thiếu code.

**Tìm thêm được từ dữ liệu đang có:**

- **FB-10:** trong file DXF chủ dự án gửi, **125 / 239 chữ một dòng được canh giữa hoặc canh phải** (đều dùng phông TrueType). Con số này sát với 137 đối
  tượng bị báo "sửa tay" (bản vẽ lúc đó nhiều chữ hơn lúc xuất DXF). Khớp với nghi ngờ của thread sửa: hộp bao của chữ canh lề được AutoCAD tính lại
  khi mở file. Không nhóm nào khác (layer, loại, trang in) cho đúng 137.
- **FB-9:** trong hai lần tớ chạy lệnh ở AutoCAD riêng, đối tượng đầu tiên tạo trên `Drawing1` đều nhận handle **244**, dù plugin đã nạp, khung chat đã
  mở và đã có lệnh đọc bản vẽ. Tức là mở khung chat và đọc bản vẽ **không** lấy handle; handle 244 → 245 chỉ mất trong lúc chạy bài tự kiểm (bài này
  tạo bản vẽ khác, đổi qua lại giữa các bản vẽ, mở bản sao ở tab chỉ xem). Thu hẹp nghi vấn về việc đổi bản vẽ hiện hành hoặc một bước của bài tự kiểm.
- **FB-1:** chưa có gì mới. Cảnh "trắng cả trang trên màn hình" chưa ai làm lại được.

**Ba phép thử sẽ cho câu trả lời dứt khoát** (chạy trên plugin 0.9.18 đang cài, trong một AutoCAD riêng, không cần bản sửa):

1. FB-9: ghi số handle kế tiếp của `Drawing1` trước và sau từng việc (tạo bản vẽ mới rồi quay lại; mở và đóng một bản vẽ chỉ xem; chạy
   `CLAUDECHATSELFTEST`), rồi tra đối tượng mang handle 244 là loại gì, nằm ở đâu.
2. FB-10: mở bản sao bản vẽ của chủ dự án, lấy biên bản ngay khi vừa mở; đi qua mọi trang in và regen; lấy biên bản lần hai rồi so; lưu, mở lại, so lần
   ba. In ra số đối tượng lệch theo loại và hộp bao trước / sau của vài đối tượng mẫu.
3. FB-1: trên bản vẽ mới, tạo trang đúng như 0.9.18 làm (khung tên 400 × 277, khung nhìn), rồi cho AutoCAD chụp chính tab trang in thành ảnh để
   xem có trắng thật không; đọc hướng giấy, giới hạn giấy.

**Đã chạy cả ba phép thử (25/12, 08:26–08:31)** sau khi chủ dự án chia sẻ lại `Claudetest`: AutoCAD 2024 riêng, plugin 0.9.18.0 đang cài, bản sao
bản vẽ thật. AutoCAD của chủ dự án lúc đó không mở; thư mục tin cậy đã trả lại như cũ.

- **FB-9: đã xác định, không phải plugin.** `Drawing1` mới có handle kế tiếp 244. Gọi lệnh đọc bản vẽ: vẫn 244. Tạo một bản vẽ mới, chuyển sang rồi
  quay lại: 245, cờ "đã sửa" (DBMOD) vẫn 0. Handle 244 là bản ghi biến hệ thống `MARKUPASSISTMODE` (`AcDbDictionaryVar` trong từ điển biến của bản vẽ)
  do AutoCAD tự ghi khi bản vẽ bị bỏ kích hoạt. Plugin không đặt biến này. Bài tự kiểm cần coi trường hợp này là đạt.
- **FB-10: tìm ra nguyên nhân thật, khác với nghi ngờ trước.** Mở bản sao, lấy biên bản ngay; đi qua 8 trang in + regen; lấy lại: **0 đối tượng lệch**
  (618 đối tượng). Vậy chữ canh lề không phải thủ phạm. Biên bản plugin đang lưu của bản vẽ này (ghi 18:21 ngày 24/12) lại có **739** mục: 618 mục
  trùng bản vẽ, **121 mục thừa** gồm 56 chữ, 32 đường, 9 chữ nhiều dòng, 8 polyline, 8 `BlockBegin`, 8 `BlockEnd`, handle 1C06…22BB, nằm ngay trước 8
  trang in hiện tại và có đúng thành phần của 8 trang đó. Tức là 8 trang đã bị xóa rồi tạo lại (log 24/12: tạo trang 35 lần, xóa 29 lần); khi xóa
  trang, biên bản trong phiên không gỡ các đối tượng của trang (AutoCAD không báo xóa từng đối tượng). Lần mở sau, plugin dựng biên bản mới, không
  thấy các mục cũ, nên báo chúng là "sửa tay". Đây là lỗi thật của plugin, và bản sửa hiện có (đổi cách tính dấu nhận dạng) chưa chữa đúng chỗ.
- **FB-1: tái hiện được trên bản vẽ mới.** `create_layout` của 0.9.18 với khổ A3 ngang cho ra giấy 420 × 297 nhưng **xoay 90°** (máy in None, lề
  7,5 / 20). Ảnh AutoCAD tự chụp tab trang in của bản vẽ thật: tờ giấy đứng dọc, khung tên và hình nằm ngang ở nửa dưới và tràn khỏi mép phải
  khoảng 40 %, nửa trên trống. Trang không trắng hẳn; nội dung nằm lệch khỏi giấy. `zoom_extents` của plugin khi ở trang in không đổi khung nhìn.
  Ảnh: `Claudetest\tu-kiem\fb1-*.png` (8 ảnh).

Đã gửi cả ba kết quả cho thread "Fix bug feedback 0.9.18" (25/12) kèm việc cần sửa: gỡ mục của trang đã xóa khỏi biên bản và đối chiếu lại trước khi
ghi (FB-10); coi bản ghi biến hệ thống của AutoCAD là đạt (FB-9); kiểm hướng giấy sau khi tạo trang và việc chữa 8 trang cũ (FB-1).

## Đợt thử thứ tư: luồng đầy đủ "Thư mục dự án" (25/12/2026, 09:33–09:39) — FB-30 đến FB-34

Chạy theo `docs/ke-hoach-selftest-thu-muc-du-an.md`, bốn đợt A, B, C, D, trên plugin **0.9.18.0 đang cài**, trong AutoCAD 2024 riêng, dự án mẫu
"Khu A". Bộ thử gọi thẳng các lệnh Claude dùng; **không bấm giao diện, không chat với Claude, không thử bản đã sửa**.

### Kết quả

| Đợt | Nội dung | Kết quả |
| --- | --- | --- |
| A | Dựng dự án mẫu, kiểm dữ liệu mẫu | 4/4 đạt |
| B | Số liệu thật của plugin, chỉ đếm | 5 mục đọc được |
| C | 41 ca trong AutoCAD (kế hoạch ghi nhầm là 40) | 35 đạt · 5 hỏng · 1 không kiểm được |
| D | Kịch bản xuyên suốt, 25 điểm dừng kiểm | 21 đạt · 2 hỏng · 1 bỏ (phụ thuộc) · 1 chỉ ghi nhận |

Ca không đạt:

| Mã | Chuyện gì | Thuộc |
| --- | --- | --- |
| 8-03, 8-04, ĐK 11 (kéo theo ĐK 12 bỏ) | Không bắt điểm được vào nét của nền: `KT\|7E không thuộc nền KT` | FB-14 (đã sửa trên nhánh sửa, chưa thử) |
| 7-01 | Hồ sơ báo phạm vi 65 × 52 m, hình thật rộng khoảng 70 × 52,5 m | **FB-31** |
| 8-08 | Gắn `KT.dwg` lần hai ra thêm nền `KT-2` | **FB-30** |
| 10-10, ĐK 16 | Vi phạm "thiếu bình chữa cháy" nằm hẳn trong nền vẫn tính cho bản vẽ | **FB-34** |
| 10-15 | 9.000 đoạn tường: không kiểm được vì quá 8.000 | FB-23 (đã sửa trên nhánh sửa, chưa thử) |

Lưu ý khi đọc số liệu: ca 10-05 lần đầu hỏng vì trang in của bản vẽ mẫu dùng inch (lỗi dữ liệu thử); đổi trang in sang mm chạy lại thì đạt. File
`GhiChu.pptx` mẫu thiếu một phần, cũng do bộ thử.

### Phần chạy tốt

- Đọc bản vẽ gốc: file gốc không đổi, không bị khóa; file rác bị từ chối sau 7 ms, không hộp thoại; 60.000 đối tượng đọc trong 0,2 giây; bản sao bản vẽ
  thật đọc trong 0,3 giây.
- Gắn nền: mét vào mm đúng tỷ lệ 1000, inch vào mm đúng 25,4; vẽ ngoài nền thì Tự kiểm báo; vẽ lên layer nền bị từ chối; nền 60.000 đối tượng gắn 0,14
  giây, chụp hình 1,1 giây.
- Kiểm quy tắc: hành lang, cửa (cả trong block lồng nhau), đầu báo, bình chữa cháy, chữ đều đo đúng; 1,399 m bị bắt với quy tắc ≥ 1,4 m; mây đánh dấu
  không in, không nhân đôi, xóa sạch được; 60.000 đối tượng đọc 0,23 giây và đo 0,04 giây (nét đơn giản, bản vẽ thật có thể lâu hơn).
- Luồng nối nhau: tìm → đọc → đề xuất → lưu bộ quy tắc (4 file) → chuẩn dự án → gắn nền → vẽ → kiểm → mây → sửa → in → lưu → mở lại còn đủ dự án, phạm
  vi, bộ quy tắc → xóa dự án, tài liệu còn nguyên, chỉ mục được dọn.

### Số liệu thật (đợt B)

- Công tắc: hợp lệ, đang bật. 7 dự án, không thư mục nào mất; 2 dự án không có thư mục nào.
- 4 file chỉ mục, tổng khoảng 5,1 MB cho 1,35 GB tài liệu. 143 file: 68 đọc được chữ, 75 bỏ qua (phần lớn là bản vẽ và loại file khác). Tỷ lệ 2,7 lần
  của FB-25 chỉ gặp ở file chữ thuần, dữ liệu thật dưới 0,02 lần: FB-25 không gấp.
- 43 file chat, 11 file có dự án, dự án nào cũng còn. Thư mục quy tắc: không file nào hỏng.

### FB-30 — Bản vẽ chưa lưu: gắn cùng file nền hai lần thì bị trùng

- **Bằng chứng:** bản vẽ mới chưa lưu, `attach_base_drawing` `KT.dwg` hai lần ra `KT` và `KT-2` chồng khít. Bản vẽ đã lưu, hoặc lưu rồi đóng mở lại:
  lần hai trả lại nền cũ, đúng.
- **Nguyên nhân:** AutoCAD (REFPATHTYPE = 1) ghi đường dẫn nền dạng tương đối `.\tu-kiem\khu-a\BanVe\KT.dwg`, tính từ thư mục làm việc. Với bản vẽ chưa
  lưu, `Database.Filename` là file mẫu `acadiso.dwt`, nên `XrefFullPath` (`Drawing/BaseDrawingTools.cs`) ghép ra đường dẫn sai và không nhận ra nền cũ.
- **Ảnh hưởng:** hay gặp, vì luồng thường là mở bản vẽ trống rồi gắn nền. Hai nền chồng nhau làm số vi phạm trong nền nhân đôi và lệnh đọc nền phải nói tên.
- **Hướng sửa:** so theo đường dẫn thật của cơ sở dữ liệu nền (`GetXrefDatabase(false).Filename`), chỉ ghép tay khi nền chưa nạp.

### FB-31 — Hồ sơ bản vẽ gốc báo phạm vi nhỏ hơn thật

- **Bằng chứng:** phòng là polyline kín từ (60, 10) tới (70, 20), hồ sơ báo x lớn nhất là 65 (điểm chèn của bình chữa cháy).
- **Nguyên nhân:** `CadProfile.Bounds` chỉ lấy điểm đầu và điểm cuối. Polyline kín có hai điểm trùng nhau; block và chữ chỉ có điểm chèn.
- **Ảnh hưởng:** Claude hiểu sai kích thước mặt bằng khi bản vẽ dùng polyline kín cho tường / ranh giới. Phạm vi lúc gắn nền thì đúng (tính cách khác).
- **Hướng sửa:** lấy khung bao thật của từng đối tượng lúc đọc (`GeometricExtents`), vẫn bỏ qua xref và đối tượng lỗi.

### FB-32 — File không tồn tại báo thành "file chứa khóa / mật khẩu"

- **Bằng chứng:** `folder_read`, `folder_cad_profile`, `attach_base_drawing` với tên file không có đều trả "File này không được đọc (file ẩn hoặc file chứa
  khóa / mật khẩu)".
- **Nguyên nhân:** `FolderReader.IsHidden` coi mọi lỗi đọc thuộc tính, kể cả file không có, là "ẩn".
- **Ảnh hưởng:** Claude gõ sai tên sẽ báo khách một lý do sai thay vì xem lại danh sách.
- **Hướng sửa:** kiểm file có tồn tại trước, báo "không có file này, xem lại folder_list". File bị chặn thật vẫn giữ câu cũ để không lộ tên.

### FB-33 — "in đậm" bị hiểu là yêu cầu in

- **Bằng chứng:** `PrintIntent.Asked("in đậm chữ tiêu đề")` trả về có.
- **Nguyên nhân:** chữ "in" đứng đầu câu luôn được coi là lệnh in; chỉ xét từ đứng trước, không xét từ đứng sau.
- **Ảnh hưởng:** nhẹ. Lượt đó `plot_pdf` không còn bị chặn; chỉ in thật nếu Claude tự gọi lệnh in.
- **Hướng sửa:** loại "in đậm", "in nghiêng", "in hoa", "in thường" (cần thêm test cho cả câu không dấu "in dam").

### FB-34 — Vi phạm nằm trong nền

1. **Quy tắc mật độ** (ví dụ 1 bình / 50 m²): phòng và bình đều nằm trong nền nhưng vẫn tính là vi phạm của bản vẽ đang mở. Code cố ý làm vậy vì người dùng
   có thể thêm thiết bị vào bản vẽ này; nhưng bản vẽ trống vừa gắn nền đã bị báo 1 vi phạm.
2. **Mây đánh dấu** khoanh cả vi phạm trong nền: kịch bản D có 6 mây, 4 mây thuộc nền, là chỗ không sửa được ở bản vẽ này.

Nhánh sửa đã tách riêng số đếm (FB-7) nhưng hai chỗ này chưa đổi.

**Chủ dự án chọn 25/12: "Tách hẳn phần nền".** Mây chỉ khoanh vi phạm của bản vẽ đang mở. Quy tắc mật độ: phòng nằm trong nền và bản vẽ đang mở chưa có
thiết bị nào của loại đó thì xếp vào "trong nền", chỉ liệt kê; đã đặt thêm thiết bị loại đó, hoặc phòng vẽ ở bản vẽ đang mở, thì vẫn tính cho bản vẽ.

### Chưa kiểm được trong đợt này

- Nút bấm và thẻ của khung chat, việc giữ lệnh in / lưu lại để hỏi (8 bước tay ở mục 6 của kế hoạch).
- 10-12: chỉ xác nhận mây không lọt vào lần kiểm sau; chưa kiểm mây có bị ghi vào biên bản sửa tay không.
- ĐK 12, vẽ ống bám tim đường: đường vòng theo tọa độ không chạy vì bộ thử đọc sai tên trường. ĐK 14 chưa kiểm hoàn tác một lần; ĐK 22 chưa kiểm báo "sửa tay".
- Đợt E và F (92 ca ngoài AutoCAD) chưa duyệt, chưa chạy. Bản đã sửa trên nhánh `claude/fix-bug-0.9.18` chưa thử.

### Dấu vết để lại trên máy

- Thư mục tin cậy đã trả lại, không còn AutoCAD chạy, bản vẽ gốc của chủ dự án không bị mở. File thử nằm trong `Claudetest\probe5` và `Claudetest\tu-kiem`.
- Plugin 0.9.18 tự ghi **16 file chat rỗng** (0 tin) vào thư mục chat thật vì các bản vẽ tạm (FB-16); nhiều hơn mức kế hoạch đã báo.
- `folder.txt` (công tắc) được plugin tự làm mới lúc 09:38 khi AutoCAD thử hỏi máy chủ như mọi lần khởi động; trạng thái vẫn là bật. Bộ thử không ghi file này.

## Đợt E: phần lõi của "Thư mục dự án" (25/12/2026, 10:01) — FB-35 đến FB-39

Chạy trên máy Windows của chủ dự án với plugin 0.9.18.0 đang cài, **ngoài AutoCAD**, chỉ ghi trong `Claudetest`. Công tắc, chỉ mục, file chat, dự án thật
trước và sau y nguyên. Kế hoạch có 48 ca; 4 ca đã có kết quả từ đợt D, 3 ca (11-03, 11-04, 11-05) nằm trong khung chat phải bấm tay, còn **41 ca: 35 đạt, 4 hỏng,
2 chỉ ghi nhận**. Thêm 3 ca ngoài kế hoạch: 3-08b đạt, 6-08b hỏng, 4-11b ghi nhận.

| Ca hỏng | Chuyện gì | Mục |
| --- | --- | --- |
| 6-08, 6-08b | Khoảng "từ 0,9 đến 1,2 m" nhập thành 9–12 m | **FB-35** |
| 4-11 | PDF có 4 tiêu đề, chỉ nhận 2 tiêu đề đứng đầu trang | **FB-36** |
| 4-10 | "3." và "3.2" cùng cấp trong mục lục | **FB-37** |
| 11-01 | "in đậm chữ tiêu đề" và "tạo trang in A3" bị coi là yêu cầu in | FB-33 |

Cùng bộ thử này chạy với lõi mới nhất của nhánh sửa (`7a95575`, ở máy tạm Linux): "in đậm" đã đúng, còn lại vẫn hỏng như trên.

### FB-35 — Số thập phân trong khoảng giá trị bị nhân 10 khi nhập (nặng)

- **Bằng chứng:** bảng Word có ô điều kiện "từ 0,9 đến 1,2 m" nhập ra `9–12 m`. Bản xem `.md` và `.docx` do chính plugin ghi cũng viết kiểu này, nên khôi phục
  bộ quy tắc từ bản xem cũng sai y như vậy. Khoảng số nguyên ("15 đến 18 cm") thì đúng, và test hiện có chỉ thử số nguyên.
- **Nguyên nhân:** `Core/RuleImport.cs`, hàm `Condition`, dò khoảng trên chữ đã qua `TextMatch.Fold`. Hàm đó bỏ dấu phẩy: "0,9" thành "0 9" rồi bị đọc là 9.
- **Ảnh hưởng:** số sai âm thầm, không cảnh báo, sau đó dùng để kiểm bản vẽ. Không ảnh hưởng: quy tắc một giá trị ("≥ 1,4 m"), bảng tách cột *Giá trị* / *Đến*
  (file Excel mẫu), quy tắc do Claude đề xuất, file dữ liệu `.quytac.json`.
- **Hướng sửa:** dò khoảng trên chữ gốc (chỉ hạ chữ thường, bỏ dấu tiếng Việt, giữ `,` và `.`); thêm test khoảng thập phân và test xuất rồi nhập lại.

### FB-36 — PDF bị nối thành một dòng mỗi trang (nặng)

- **Bằng chứng:** PDF tự dựng có 4 tiêu đề, nhận 2. Thử thêm ở máy tạm hai PDF tiếng Việt in từ trình duyệt và từ LibreOffice: cả "Điều 4", "Điều 5" đều mất, mọi
  kết quả tìm chỉ về "Chương 2"; tìm "Phần mở đầu" ra 0 dù có trong file; chữ dính nhau ("công trình cóhành lang", "1,4 mtrên").
- **Dữ liệu thật:** 20 file PDF đọc được trên máy chủ dự án, 188 đoạn, **không đoạn nào** có nhãn điều khoản hay tiêu đề. Số này chỉ đếm nhãn, không mở nội dung,
  nên chưa loại trừ khả năng các file đó vốn không có điều khoản.
- **Nguyên nhân:** `Core/PdfText.cs` lấy `GetPage(n).Text` của PdfPig; thuộc tính này nối chữ theo thứ tự trong file, không có xuống dòng. Bộ cắt đoạn thì chỉ
  nhận "Điều N", "3.2.1" ở đầu dòng.
- **Ảnh hưởng:** quy chuẩn thường ở dạng PDF. Mất tìm theo điều khoản, mất mục lục, nguồn của quy tắc chỉ tới trang; Claude cũng đọc phải chữ dính.
- **Hướng sửa:** ghép chữ theo dòng (PdfPig có sẵn bộ tách chữ theo bố cục, thư viện đó đã nằm trong bản cài). Để ý PDF nhiều cột, bảng, và phải lập lại chỉ mục cũ.

### FB-37 — Mục lục: "3." ngang cấp "3.2"

`Core/DocOutline.cs`, `LevelOf`: tiêu đề Word đánh số một cấp ("3. Quy định trình bày") rơi vào nhánh "tiêu đề khác", cấp 2, bằng cấp của "3.2".

### FB-38 — Tìm số phải gõ đúng cách viết

Tài liệu ghi "1,4 m": gõ "1,4 m", "1.4 m" ra; "1,4m", "1.4m", "1400 mm", "140 cm" không ra. Gợi ý: tách số và đơn vị khi dò, và thử thêm cách viết quy đổi m / cm / mm.

### FB-39 — Kích thước viết "700x2100" không được so với quy tắc

"vẽ cửa thoát nạn rộng 700", "0.7m", "70 cm" đều bị hỏi lại đúng; "thêm cửa thoát nạn 700x2100" thì không, dù rộng 700 < 800. Lỗi vẫn được bắt khi kiểm bản vẽ sau lượt vẽ.

### Phần chạy tốt

- Công tắc: sửa một ký tự, đổi máy, dòng cũ, quá 7 ngày, lùi đồng hồ đều bị từ chối.
- Chỉ mục: 1.990 file lập trong khoảng 1 giây, tìm dưới 0,05 giây; sửa file giữa lúc lập vẫn đúng; không lọt nội dung file bí mật; quá 2.000 file thì báo chưa tìm đủ.
- Bộ quy tắc: trùng tên, thiếu đơn vị, "1.200" mơ hồ, thư mục không ghi được, 60 quy tắc, dạng khoảng và dạng bằng đều đúng.
- Thứ tự ưu tiên đúng: bộ quy tắc > bản vẽ gốc > câu chat > skill.
- Lưu bản vẽ sang tên khác, hai bản vẽ chung dự án, hai máy sửa cùng bộ, ngắt rồi rà soát tiếp, xóa dự án đều giữ đủ dữ liệu.

## Đợt F: chạy lại các ca đã đạt (25/12/2026, 10:10)

Máy Windows của chủ dự án, plugin 0.9.18.0 đang cài, ngoài AutoCAD. Kế hoạch có 44 ca, 11 ca đã chạy lại trong đợt C và D, còn 33 ca: **33/33 đạt**, không có mục mới.

- Bài 59 mục có sẵn trên máy (phủ cả 44 ca): 59/59 đạt, 1,2 giây.
- 13 ca chính chạy thêm trên dự án mẫu "Khu A" mới: 13/13 đạt. Gồm PDF 60 trang ra đúng trang 37, 12 kiểu đường dẫn thoát ra ngoài, 6 cách gõ tên file bí mật, giới hạn
  30 lần đọc, phạm vi của đoạn chat, hai bộ quy tắc trái nhau.
- Cùng hai bộ thử này với lõi của nhánh sửa (`7a95575`, máy tạm Linux): bài 59 mục 58 đạt, 1 mục chỉ chạy trên Windows; 13/13 đạt. Chưa thấy bản sửa làm hỏng ca nào.
- Dữ liệu thật không đổi: 59 file chat, 7 dự án, không mở AutoCAD.

Còn lại của kế hoạch: 8 bước bấm tay ở mục 6 (gồm việc giữ lệnh in / lưu khi còn vi phạm) và thử bản đã sửa trên AutoCAD thật.

## Bài tự kiểm "Thư mục làm việc" (24/12/2026)

Chủ dự án yêu cầu: "viết thêm selftest test chi tiết tính năng thư mục làm việc đi, trong đó có tìm kiếm, quy tắc và luồng làm việc".

- **Code (nhánh `claude/feedback-0.9.18`, chưa gộp `main`):** `plugin/ClaudeCAD.Plugin/Core/FolderSelfTest.cs` (bài kiểm, không cần AutoCAD),
  `SelfTest.cs` (lệnh `CLAUDECHATSELFTEST` chạy thêm bài này, báo cáo có dấu "–" cho mục không chạy được), test lõi
  `plugin/ClaudeCAD.Core.Tests/FolderSelfTestTests.cs`.
- **Cách làm:** dựng dự án mẫu 2 thư mục trong thư mục người dùng (`ClaudeCAD-tu-kiem`, ngoài %TEMP% vì vùng đó bị chặn), chạy 59 mục, xóa
  khi mọi mục đạt. Không đụng dự án thật, không bật / tắt công tắc tính năng của máy. Máy đang tắt tính năng thì các mục cần lệnh thư mục ghi "–".
- **59 mục:** dựng dự án mẫu (1) và 12 nhóm: dự án (5) · bật / tắt (2) · liệt kê (3) · đọc file: Word, Excel, PDF, PDF scan, 3 bảng mã, file dài,
  csv và ảnh, file hỏng, file đang bị khóa, file quá 20 MB, file ẩn của Windows, bản vẽ (12) · chặn đọc ra ngoài (3) · phạm vi (2) · chỉ mục và tìm kiếm: không dấu, viết tắt,
  đủ các từ, số trang PDF, thêm / sửa / xóa file, lệnh `folder_search`, tìm theo từ khóa, mục lục (11) · bộ quy tắc: đề xuất, trùng số, lưu, đổi tên,
  máy khác, nhập Excel, hai bộ trái nhau, câu nhờ vẽ trái quy tắc, gửi kèm tin (10) · kiểm hình theo quy tắc (5) · rà soát cả thư mục (2) · luồng trọn
  vẹn hỏi → tìm → đọc → lập quy tắc → lưu → nhờ vẽ → kiểm → sửa (1) · an toàn dữ liệu (2).
- **Kết quả trong phiên làm việc (Linux, .NET 8):** 58 mục đạt, 1 mục không chạy (thuộc tính ẩn của Windows). Cả bộ test lõi 890/890.
  Dựng được plugin bản net48 và net8; **chưa dựng bản net10** (phiên này không có SDK 10) và **chưa chạy trong AutoCAD**.
- **Không kiểm được ở bài này:** giao diện (nút 📁, chip, cửa sổ tìm kiếm, bảng duyệt), đọc DWG thật, câu trả lời của Claude, công tắc trong Google Sheet.
- **Kết quả với lõi 0.9.18:** không mục nào lộ lỗi chức năng; tìm ra một điểm trình bày (FB-12).
- **Chạy trên máy chủ dự án với plugin 0.9.18 đang cài (24/12, 20:20):** chép `FolderSelfTest.cs` sang `C:\Users\Khang\Desktop\Claudetest`
  (4 phần, mã băm khớp bản gốc), biên dịch bằng trình biên dịch có sẵn của Windows với `ClaudeCAD.Plugin.dll` 0.9.18.0 trong thư mục cài (không cần
  SDK, không mở AutoCAD). **59/59 mục đạt, không mục nào bị bỏ**, 1,2 giây; mục "file ẩn của Windows" chạy thật và đạt; PDF bộ quy tắc đọc lại đúng
  tiếng Việt (máy có phông). Nhật ký và chỉ mục thật của plugin không bị ghi (đặt tạm sang `Claudetest\tu-kiem`); cổng tính năng trở lại tắt.
  Báo cáo: `Claudetest\tu-kiem\ket-qua.txt`.
  - Mục rà soát trên máy thật ghi "đã đọc 11/19 file, 8 không xem được" trong khi dự án mẫu chỉ có 13 file nhìn thấy: khớp với FB-12.
  - Chưa làm: chạy bài này qua lệnh `CLAUDECHATSELFTEST` trong AutoCAD (bản 0.9.18 đang cài chưa có bài này).
