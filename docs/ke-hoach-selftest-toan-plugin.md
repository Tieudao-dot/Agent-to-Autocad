# Kế hoạch: bài tự kiểm rà soát toàn bộ tính năng plugin

Ngày lập: 24/12/2026 · Thread: Feedback 0.9.18 · Nhánh: `claude/feedback-0.9.18` · Trạng thái: **KẾ HOẠCH, chưa viết code**.

Chủ dự án yêu cầu: "tiếp tục lên plan selftest để rà soát tính năng của plugin. lên plan càng chi tiết càng tốt".

Nguồn để lập: code `main` 0.9.18 (`SelfTest.cs`, `ChatController.SelfTest.cs`, `Core/SelfTestRules.cs`, danh sách lệnh trong `agent/src/tools`),
`docs/tong-quan-du-an.md` mục 5, mục lục `docs/checklist-thu-that.md` (A–BA), và 12 lỗi FB-1…FB-12 tìm ra ngày 24/12
(`docs/feedback-0.9.18.md`). Tớ chưa đọc phần cài đặt của từng lệnh vẽ; chỗ nào là giả định tớ ghi "(cần xác nhận khi viết)".

---

## 1. Mục tiêu

1. Một lệnh (`CLAUDECHATSELFTEST`) chạy trên máy thật trả lời được: **tính năng nào của plugin đang chạy đúng, tính năng nào hỏng, tính năng nào
   không kiểm được trên máy này và vì sao**.
2. Bắt được đúng loại lỗi đã lọt ra ngoài ở 0.9.18: tờ in trắng (FB-1 / FB-2), mất lịch sử chat (FB-3 / FB-8 / FB-11), AutoCAD đơ (FB-5 / FB-6),
   số báo sai (FB-7 / FB-10 / FB-12), và chính bài tự kiểm báo sai (FB-9).
3. Thay được phần lớn `docs/checklist-thu-that.md` (hiện 48 mục lớn, tổng thời gian thử tay khoảng 12 giờ) bằng máy tự chạy; phần còn phải
   nhìn bằng mắt thì ghi rõ là phần nào.
4. Không tốn token Claude khi chạy mặc định. Phần cần Claude thật là tùy chọn, có báo trước chi phí.

## 2. Hiện trạng

| Phần | Số mục | Chạy ở đâu | Ghi chú |
| --- | --- | --- | --- |
| `SelfTest.cs` (trong AutoCAD, bản vẽ tạm) | 17 | AutoCAD thật | Phiên bản, vẽ bằng API, lưu, đọc DWG gốc, bộ quy tắc mẫu, gắn nền, nhóm hoàn tác, sự kiện sửa tay, snapshot, chụp ảnh ẩn, danh sách layer, bản sao phiên bản, tab chỉ xem, block lồng nhau, phím tắt, bản vẽ người dùng không bị đụng |
| Giao diện (`UiSelfChecks` + theme + thanh trạng thái + palette) | khoảng 7 | AutoCAD thật | Style, thu gọn, hàng chờ gửi, skill theo đoạn chat, theme, icon, palette |
| `FolderSelfTest` (nhánh này, chưa phát hành) | 59 | Trong và ngoài AutoCAD | Thư mục làm việc, tìm kiếm, bộ quy tắc, luồng trọn vẹn |
| Test lõi / trợ lý / UI trên CI | 890 / 38 file / 12 file | CI | Không chạy trên máy khách, không thấy AutoCAD thật |

**Khoảng trống chính:**

- Khoảng **110 lệnh CAD** khai báo ở trợ lý (đếm `cadTool` trong `agent/src/tools`): bài tự kiểm hiện chỉ đi qua vài lệnh (chụp ảnh, gắn nền).
  Vẽ, sửa, chú thích, block, layer, style, layout, in, xref gần như chưa có mục nào chạy trên AutoCAD thật.
- **Trang in (layout):** không mục nào kiểm hướng giấy, khung nhìn, hay in ra PDF có hình. Đây là lỗi FB-1.
- **Lịch sử chat theo bản vẽ:** không mục nào lưu / đóng / mở lại để kiểm chat còn không.
- **Hiệu năng:** không đo thời gian, không ngưỡng.
- **Trợ lý (sidecar):** chỉ có một mục "sidecar sẵn sàng", lại báo ✗ khi chạy sớm (FB-9).
- **Độ tin của chính bài tự kiểm:** 6 mục ✗ trên 0.9.18, ít nhất 1 mục sai chắc chắn.

## 3. Nguyên tắc thiết kế (rút từ FB-9 và lần thử máy thật 24/12)

1. **Ba kết quả, không phải hai:** ✓ đạt · ✗ lỗi · – không chạy được (kèm lý do). Thêm **⚠ chậm** khi đúng nhưng vượt ngưỡng thời gian.
   Mục không đủ điều kiện (tính năng tắt, chưa đăng nhập, không có mạng) phải ra "–", không bao giờ ra ✗.
2. **Mỗi mục khai báo điều kiện cần** (cần bản vẽ tạm / cần trợ lý / cần mạng / cần khung chat đã mở). Bộ chạy kiểm điều kiện trước rồi mới chạy.
3. **Chờ sẵn sàng thay vì chạy sớm:** mục phụ thuộc trợ lý, theme, thanh trạng thái phải chờ tín hiệu sẵn sàng tới hạn (vd. 20 giây) rồi mới kết
   luận. Bài 24/12 chạy lúc AutoCAD mới mở 12 giây nên 4 mục chưa rõ đúng sai.
4. **Không đọc sau khi đã xóa:** mỗi mục tự tạo, tự kiểm, tự dọn dữ liệu của mình; không dùng lại dữ liệu mục trước đã dọn (lỗi "Biên bản snapshot").
5. **Không đụng bản vẽ, dự án, lịch sử chat, cài đặt của người dùng.** Mọi thứ làm trên bản vẽ tạm và thư mục tạm; cuối bài so lại trạng thái đầu.
   Riêng dấu hiệu "Drawing1 handle 244→245" ở FB-9 phải tìm ra nguyên nhân trước (đợt 0).
6. **Chạy trong chính AutoCAD đang mở.** Máy màn hình 150 % không mở được AutoCAD thứ hai (hộp thoại độ phân giải chặn), nên không dựa vào việc
   mở thêm AutoCAD.
7. **Mục nào cũng nói được "sai ở đâu":** lời báo lỗi ghi giá trị mong đợi và giá trị thực, bằng tiếng Việt, không chỉ tên ngoại lệ.
8. **Tách lõi khỏi AutoCAD khi được:** phần không cần AutoCAD viết ở `Core/` theo cú pháp C# 5 như `FolderSelfTest`, để chạy được trên máy khách với
   DLL đang cài mà không cần mở AutoCAD (đã làm được 24/12: 59/59 mục trong 1,2 giây).
9. **Một mục lỗi không chặn mục sau; một nhóm treo không treo cả bài:** mỗi mục có hạn thời gian; quá hạn ghi ✗ "quá hạn N giây" rồi đi tiếp.
10. **Không in bí mật:** báo cáo không chứa key, nội dung chat, nội dung tài liệu, đường dẫn dự án thật của người dùng.

## 4. Năm tầng kiểm

| Tầng | Cần gì | Tốn token | Chạy mặc định | Ví dụ |
| --- | --- | --- | --- | --- |
| **T0 Lõi** | Chỉ DLL plugin | Không | Có | Đọc file, tìm kiếm, bộ quy tắc, giấy phép, logic cập nhật |
| **T1 AutoCAD** | AutoCAD + bản vẽ tạm | Không | Có | Gọi thẳng từng lệnh vẽ / sửa qua bộ điều phối lệnh, đọc lại cơ sở dữ liệu bản vẽ để so |
| **T2 Trợ lý** | Tiến trình trợ lý (Node) chạy | Không | Có (tự bỏ qua nếu trợ lý chưa chạy) | Bắt tay, phiên bản giao thức, danh sách lệnh hai phía khớp nhau, khởi động lại |
| **T3 Claude thật** | Đã đăng nhập + mạng | **Có** (ước dưới 30 nghìn token mỗi lần, cần đo) | **Không**, chỉ khi người dùng chọn | Một lượt vẽ nhỏ từ đầu tới cuối, thẻ hỏi, thẻ xác nhận |
| **T4 Mắt người** | Người ngồi máy | Không | Không tự động được | Màu theme có dễ nhìn không, bong bóng thông báo, kéo thả, phím tắt thật |

T4 không vào bài tự kiểm: bài tự kiểm in ra **danh sách ngắn các việc còn phải nhìn bằng mắt** (ước 10–15 mục, lấy từ checklist) để người thử
biết còn gì.

## 5. Cách chạy và báo cáo

- **Ba chế độ** (hỏi bằng tùy chọn dòng lệnh của `CLAUDECHATSELFTEST`, mặc định = Nhanh):
  - **Nhanh** (mục tiêu dưới 60 giây): T0 rút gọn + các mục T1 / T2 quan trọng nhất của mỗi nhóm (ước 120 mục).
  - **Đầy đủ** (mục tiêu dưới 8 phút): mọi mục T0 + T1 + T2 (ước 430 mục).
  - **Theo nhóm:** gõ mã nhóm (vd. `J` = trang in) để chạy riêng một nhóm khi đang sửa lỗi.
  - **Có Claude** (tùy chọn thêm): chạy nhóm T3, in ước tính token trước và chờ đồng ý.
- **Chạy ngoài AutoCAD:** một file script (`tools/tu-kiem-ngoai-autocad.ps1`, PowerShell 5.1 có sẵn trên Windows) nạp DLL đang cài và chạy toàn bộ
  T0. Dùng khi AutoCAD không mở được hoặc khi hỗ trợ từ xa.
- **Báo cáo** ghi vào thư mục log của plugin, hai file cùng tên:
  - `.txt` cho người đọc: tóm tắt đầu trang (số ✓ ✗ – ⚠, thời gian, phiên bản AutoCAD / plugin / Windows, tỷ lệ màn hình), rồi từng nhóm; mục ✗
    được gom lên đầu kèm "mong đợi / thực tế".
  - `.json` cho máy đọc: mã mục, kết quả, thời gian, chi tiết. Dùng để so hai lần chạy (bản trước / bản sau) và để gắn vào gói báo cáo lỗi.
- **So với lần trước:** cuối báo cáo có mục "Khác lần chạy trước": mục mới hỏng, mục vừa hết hỏng, mục chậm đi quá 50 %.
- **Mã mục ổn định** (vd. `J07`): tài liệu, sổ feedback và commit sửa lỗi dẫn chiếu được tới đúng mục.

## 6. Kết cấu code đề xuất

- `plugin/ClaudeCAD.Plugin/SelfTest/` (thư mục mới): mỗi nhóm một file, cùng một giao diện chung (tên nhóm, tầng, điều kiện, danh sách mục).
  `SelfTest.cs` hiện tại thành bộ chạy: đăng ký nhóm, kiểm điều kiện, đo giờ, hạn thời gian, gom báo cáo.
- Nhóm T0 đặt ở `Core/` (không tham chiếu AutoCAD), có test lõi chạy cùng trên CI như `FolderSelfTestTests`: mỗi nhóm 3 test chuẩn
  (mọi mục đạt · thiếu điều kiện thì ra "–" · có mục hỏng thì báo đúng và giữ dữ liệu để xem).
- Nhóm T1 gọi lệnh qua **bộ điều phối lệnh** (`Drawing/ToolDispatcher.cs`) với tham số như trợ lý gửi, không gọi tắt vào hàm bên trong: như vậy
  kiểm luôn phần đọc tham số, khóa bản vẽ, transaction, nhóm hoàn tác.
- Một **bộ dựng bản vẽ mẫu** dùng chung: tạo bản vẽ tạm có sẵn lưới trục, tường, cửa, chữ, kích thước, 2 block (1 lồng nhau, 1 có thuộc tính),
  2 layout, 1 bản vẽ nền gắn dạng xref đơn vị mét. Mỗi nhóm lấy bản sao riêng để không ảnh hưởng nhau.
- Quy tắc ✓ / ✗ đặt ở `Core/SelfTestRules.cs` (đã có) để test được trên CI mà không cần AutoCAD.

## 7. Danh mục mục kiểm

Ký hiệu cột Tầng: T0–T3 như mục 4. "FB-n" = mục này sinh ra từ lỗi đó. Số mục là ước lượng khi lập kế hoạch.

### A. Môi trường và cài đặt (T0 / T1, ước 18 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| A01 | Phiên bản AutoCAD, bản build plugin (net48 / net8 / net10) | Bản build khớp đời AutoCAD đang chạy |
| A02 | Thư mục cài `ClaudeCAD.bundle` | Đủ `PackageContents.xml`, DLL plugin, thư viện đi kèm (PdfPig…), Node, mã trợ lý; khai báo trong `PackageContents.xml` có đời AutoCAD này |
| A03 | Phiên bản các file khớp nhau | DLL, trợ lý, `PackageContents.xml` cùng số phiên bản |
| A04 | Thư mục dữ liệu `%LocalAppData%\ClaudeCAD` | Ghi / đọc / xóa được file thử ở `chats`, `logs`, `index`, bản sao lưu |
| A05 | File cài đặt | Đọc được, không hỏng; giá trị lạ được thay bằng mặc định chứ không làm sập |
| A06 | Giấy phép | Trạng thái (đã kích hoạt / chờ duyệt / bị khóa / hết hạn), chữ ký hợp lệ, khớp mã máy. **Không in key** |
| A07 | Giấy phép sai | Giấy phép mẫu sai chữ ký, sai mã máy, hết hạn đều bị từ chối (dữ liệu mẫu công khai, không dùng khóa riêng) |
| A08 | Màn hình | Ghi độ phân giải, tỷ lệ phóng (vd. 150 %); cảnh báo nếu cửa sổ nổi của plugin có thể tràn màn hình |
| A09 | Thư viện skill | Thư mục skill có, 3 skill mẫu còn nguyên hoặc ghi "khách đã sửa" |
| A10 | Phông chữ cho PDF bộ quy tắc | Có phông tiếng Việt; không có thì "–" kèm tên phông cần cài |
| A11 | Đồng hồ máy | Lệch quá 5 phút so với giờ máy chủ (khi có mạng) thì ⚠, vì ảnh hưởng giấy phép |
| A12 | Quyền ghi thư mục tạm của bài kiểm | Tạo / xóa được |
| A13–A18 | Các lệnh đã đăng ký: `CLAUDECHAT`, `CC`, `CLAUDECHATRESTART`, `CLAUDECHATUPDATE`, `CLAUDECHATSELFTEST`, `CLAUDECHATHISTORY`, `CLAUDECHATLOG` | AutoCAD nhận ra từng lệnh |

### B. Vòng đời plugin và khung chat (T1, ước 14 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| B01 | Mở khung chat | Palette tạo được, hiện, có đúng tab |
| B02 | Đóng rồi mở lại | Tin nhắn còn đủ, kích thước / vị trí giữ nguyên |
| B03 | Khung chat tự lên khi AutoCAD khởi động (FB-4) | Đọc log lần khởi động gần nhất: thời gian từ lúc nạp plugin tới lúc palette hiện; quá 10 giây thì ⚠ |
| B04 | Đổi bản vẽ đang mở | Khung chat chuyển đúng đoạn chat của bản vẽ đó |
| B05 | Phím tắt | Trạng thái bật / tắt đúng với cài đặt (bấm thật thuộc T4) |
| B06 | Icon thanh trạng thái | Có icon, đúng trạng thái; chờ sẵn sàng tới 20 giây (FB-9) |
| B07 | Theme | Màu khung chat khớp theme AutoCAD hiện tại; đổi theme thử rồi trả lại |
| B08 | Thu gọn / mở rộng | Đã có, giữ nguyên |
| B09 | Hàng chờ gửi | Đã có, giữ nguyên |
| B10 | Vị trí cửa sổ nổi (thẻ hỏi, cửa sổ tìm kiếm, bảng duyệt) | Mở thử ngoài màn hình rồi đóng; tọa độ tính ra nằm trong vùng nhìn thấy ở tỷ lệ màn hình hiện tại |
| B11 | Chế độ "Chỉ xem" | Bật thì mọi lệnh ghi bị từ chối (xem nhóm M), tắt thì ghi lại được |
| B12 | `CLAUDECHATLOG` | Đường dẫn log tồn tại, file hôm nay ghi được |
| B13 | Gói báo cáo lỗi | Tạo được file .zip; **quét bên trong không có nội dung chat, bản vẽ, key** |
| B14 | Nhãn tiếng Việt | Mọi lệnh CAD đều có nhãn tiếng Việt hiển thị trong khung chat (so danh sách lệnh với bảng nhãn) |

### C. Vẽ hình (T1, 14 lệnh, ước 34 mục)

Lệnh: `draw_line`, `draw_polyline`, `draw_circle`, `draw_arc`, `draw_ellipse`, `draw_spline`, `draw_rectangle`, `draw_polygon`, `draw_point`,
`draw_xline`, `draw_ray`, `draw_hatch`, `draw_wipeout`, `draw_revcloud`.

Với **mỗi lệnh** kiểm 2 mục cố định:
1. *Đúng hình:* gọi với tham số chuẩn, đọc lại đối tượng từ bản vẽ: đúng loại, đúng tọa độ (sai số 0,001), đúng layer / màu / kiểu nét được yêu cầu.
2. *Tham số sai:* thiếu tham số bắt buộc, số âm, điểm trùng nhau → trả lỗi rõ ràng bằng tiếng Việt, **không** tạo đối tượng rác, không làm sập.

Mục riêng: polyline có cung (bulge) và khép kín; cung theo 3 điểm và theo tâm + góc; hatch theo biên kín và báo lỗi khi biên hở; chữ nhật / đa
giác có xoay; hình ở tọa độ rất lớn (hạ tầng, tọa độ VN2000 cỡ 10⁶) không mất độ chính xác.

### D. Chú thích (T1, 12 lệnh + lệnh phụ, ước 30 mục)

Lệnh: `add_text`, `add_mtext`, 8 lệnh kích thước (`add_dim_linear`, `_aligned`, `_angular`, `_radial`, `_diameter`, `_ordinate`, `_continue`,
`_baseline`), `add_mleader`, `add_table`, `add_annotation_extra`, `edit_text`, `find_text`.

- Chữ tiếng Việt có dấu ghi vào và đọc lại đúng nguyên văn (cả chữ một dòng, nhiều dòng, ô bảng, thuộc tính block).
- Giá trị kích thước đo được khớp khoảng cách thật; kích thước nối tiếp / đường gốc bám đúng kích thước trước.
- Cỡ chữ theo tỷ lệ in: tỷ lệ 1:100 thì chữ 2,5 mm trên giấy = 250 trong mô hình.
- Bảng: số hàng / cột, nội dung ô, ô gộp (cần xác nhận khi viết).
- `find_text` tìm không dấu / có dấu; `edit_text` sửa nhiều chữ một lần và hoàn tác được bằng một lần U.

### E. Sửa hình (T1, 22 lệnh, ước 52 mục)

Lệnh: `move_`, `copy_`, `rotate_`, `scale_`, `mirror_entities`, `offset_entity`, `array_rect`, `array_polar`, `fillet_`, `chamfer_`, `explode_`,
`join_`, `erase_entities`, `set_entity_props`, `edit_polyline`, `edit_geometry`, `match_properties`, `set_draw_order`, `overkill_entities`,
`trim_entities`, `extend_entities`, `divide_curve`, `combine_entities`.

Mỗi lệnh 2 mục cố định như nhóm C (đúng kết quả / tham số sai), cộng:
- Handle không tồn tại, handle của đối tượng đã xóa, handle thuộc bản vẽ nền (chỉ đọc) → từ chối rõ ràng.
- Đối tượng trên layer khóa / layer không được phép sửa → từ chối, không sửa một phần.
- `erase_entities` nhiều đối tượng: vượt ngưỡng thì phải đi qua bước xác nhận (xem nhóm M).
- `trim` / `extend` khi không có giao điểm: báo lỗi, hình giữ nguyên.
- `overkill_entities`: xóa đúng đường trùng, không xóa đường chỉ gần nhau.
- Sau mỗi lệnh sửa: số đối tượng trong bản vẽ thay đổi đúng bằng số mong đợi (bắt lỗi tạo thừa / xóa thừa).

### F. Layer và kiểu (T1, 8 lệnh, ước 16 mục)

`create_layer`, `list_layers`, `set_current_layer`, `set_layer_props`, `create_text_style`, `create_dim_style`, `set_current_styles`, `list_styles`.
Tạo trùng tên; tên có dấu tiếng Việt và ký tự cấm; đổi màu / kiểu nét / khóa / tắt; layer hiện hành trả lại đúng sau mỗi mục; danh sách layer
cho `@` khớp bản vẽ.

### G. Block (T1, 8 lệnh, ước 18 mục)

`define_block`, `insert_block`, `list_block_defs`, `get_block_attributes`, `set_block_attributes`, `get_dynamic_props`, `set_dynamic_props`,
`reset_dynamic_block`. Định nghĩa trùng tên; chèn có tỷ lệ / xoay; thuộc tính tiếng Việt; block lồng nhau; block động (cần một file mẫu có block
động đi kèm bài kiểm, cần xác nhận khi viết).

### H. Đọc bản vẽ, đo, bắt điểm (T1, 10 lệnh, ước 26 mục)

`get_drawing_info`, `list_entities`, `count_entities`, `get_entity`, `find_text`, `measure_distance`, `measure_area`, `get_bounding_box`,
`get_snap_points`, `list_base_entities`.

- Đếm theo loại / layer khớp bản vẽ mẫu; lọc theo vùng.
- Đo khoảng cách, diện tích hình biết trước (chữ nhật 4000×6000 → 24 m²); diện tích polyline có cung.
- Bắt điểm: đầu mút, trung điểm, tâm, giao điểm; bắt điểm trong bản vẽ nền có đổi đơn vị mét → mm.
- Bản vẽ đơn vị mét / mm / inch: `get_drawing_info` báo đúng, các lệnh đo quy đổi đúng.
- Kết quả gọn: danh sách dài bị cắt có ghi "còn N đối tượng nữa", không âm thầm bỏ.
- Bản vẽ trống: mọi lệnh đọc trả kết quả rỗng hợp lệ, không lỗi.

### I. Khung nhìn, lưu, dọn, hoàn tác (T1, 6 lệnh, ước 14 mục)

`zoom_extents`, `zoom_window`, `regen`, `save_drawing`, `purge_unused`, `undo_last_turn`.
- `zoom_extents` ở Model và **ở trang in** (FB-1: trước đây luôn lấy phạm vi của Model).
- `save_drawing`: lưu bản vẽ tạm đã có tên; bản vẽ chưa có tên thì báo rõ; file chỉ đọc thì báo rõ (lỗi "Error saving the document" 21/12).
- `purge_unused` không xóa thứ đang dùng.
- `undo_last_turn`: xem nhóm M.

### J. Trang in và in PDF (T1, 8 lệnh, ước 30 mục) — sinh từ FB-1, FB-2

`list_layouts`, `create_layout`, `set_current_layout`, `delete_layout`, `add_viewport`, `set_viewport`, `plot_pdf`, `list_plot_media`.

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| J01 | Tạo trang A3 ngang | Khổ giấy 420×297, **hướng giấy ngang** (`PlotRotation` 0) |
| J02 | Tạo trang A3 dọc, A1, A4 | Hướng giấy khớp yêu cầu ở cả 4 hướng xoay |
| J03 | Khung tên nằm trong giấy | Hộp bao khung tên nằm trọn trong vùng in được (đã trừ lề) |
| J04 | Khung nhìn nằm trong giấy | Mọi viewport nằm trong vùng in; không có viewport ngoài giấy |
| J05 | Khung nhìn có hình | Vùng mô hình mà viewport nhìn vào có đối tượng; viewport đang bật |
| J06 | Tỷ lệ khung nhìn | 1:100 đặt vào thì đọc lại đúng 1:100 |
| J07 | In PDF ra file | File PDF tạo được; **kích thước trang PDF đúng khổ và đúng hướng** |
| J08 | PDF không trắng | Trang PDF có nội dung vẽ (đếm phần tử vẽ / chữ trong PDF bằng thư viện đọc PDF đang có), khung tên xuất hiện |
| J09 | In khi máy không có máy in mặc định | Thiết bị "None": lề 7,5 / 20 mm không làm lệch hình ra ngoài giấy |
| J10 | Chụp hình trang in | `capture_view` trên layout trả ảnh không rỗng (FB-2) |
| J11 | `zoom_extents` trên trang in | Sau lệnh, toàn bộ giấy nằm trong màn hình |
| J12 | Xóa trang đang hiện hành / trang cuối cùng | Từ chối đúng hoặc chuyển sang trang khác, không sập |
| J13 | Tên trang trùng, tên có dấu, tên quá dài | Xử lý rõ ràng |
| J14 | Chỉ in khi được yêu cầu | Lượt không có ý định in thì `plot_pdf` bị giữ lại (quy tắc "chỉ in khi yêu cầu") |
| J15 | Thời gian in một tờ | Ghi số giây; trên bản vẽ mẫu nhỏ quá 15 giây thì ⚠ |

Còn lại (J16–J30): nhiều viewport trên một tờ, viewport khóa, layer đóng băng theo viewport, danh sách khổ giấy khớp thiết bị, in nhiều tờ một lần.

### K. Bản vẽ nền và xref (T1, 9 lệnh, ước 20 mục)

`attach_xref`, `list_xrefs`, `reload_xref`, `detach_xref`, `bind_xref`, `attach_base_drawing`, `folder_cad_profile`, `folder_cad_entities`,
`folder_cad_standard`.
- Gắn nền đơn vị mét vào bản vẽ mm: tỷ lệ 1000, bắt điểm đúng; gắn rồi **đọc lại ngay trong cùng lượt** (FB-9 "chưa gắn nền nào").
- File nền không tồn tại / đang mở ở chỗ khác / là chính bản vẽ này → báo rõ.
- Gỡ nền: không để lại block rác; `snapshot` sau gỡ nền không báo hàng trăm đối tượng "sửa tay" (FB-10).
- Đọc DWG đang đóng trong thư mục dự án: hồ sơ, đối tượng, chuẩn layer; file DWG hỏng / đời mới hơn AutoCAD → báo rõ.

### L. Lệnh gộp `batch_execute` (T1, ước 12 mục)

Thứ tự thực hiện; lệnh bị cấm trong gộp bị từ chối; một thao tác lỗi giữa chừng → cả gộp hoàn lại hay giữ phần trước (khẳng định đúng theo thiết
kế hiện tại, cần xác nhận khi viết); tham chiếu kết quả thao tác trước; 200 thao tác trong một gộp dưới 2 giây; gộp rỗng.

### M. An toàn bản vẽ (T1, ước 28 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| M01 | Một lượt = một lần U | Lượt gồm 10 lệnh ghi; một lần U đưa bản vẽ về đúng trạng thái trước lượt (so số đối tượng + handle) |
| M02 | U hai lượt liên tiếp | Đúng thứ tự, không lẫn |
| M03 | Có sửa tay giữa hai lượt | `undo_last_turn` từ chối hoàn tác lượt cũ, nói rõ lý do |
| M04 | Dấu đánh dấu vi phạm quy tắc | Tính là một bước hoàn tác riêng, số bước U báo đúng |
| M05 | "Chỉ xem": **mọi** lệnh ghi | Duyệt toàn bộ danh sách lệnh có cờ ghi: lệnh nào cũng bị từ chối, bản vẽ không đổi |
| M06 | Giới hạn layer được sửa | Lệnh ghi lên layer ngoài danh sách bị từ chối; layer người dùng gọi tên trong tin thì được |
| M07 | Xác nhận trước khi xóa / sửa nhiều | Vượt ngưỡng → sinh yêu cầu xác nhận; từ chối thì không đổi gì |
| M08 | Bản sao phiên bản | Tạo trước lần ghi đầu của lượt; giữ tối đa 10 bản; bản cũ nhất bị xóa đúng |
| M09 | Mở phiên bản ở tab chỉ xem | Đã có, giữ nguyên |
| M10 | Ghi nhận sửa tay | Vẽ tay 3 đối tượng → báo đúng 3, đúng loại |
| M11 | Không báo nhầm sửa tay (FB-10) | Lưu, đóng, mở lại không sửa gì → 0 đối tượng "sửa tay". Lặp lại sau gỡ nền, sau `purge`, sau `regen` |
| M12 | Bản vẽ người dùng không bị đụng | So trạng thái đầu / cuối: số đối tượng, handle kế tiếp, cờ "chưa lưu", tab hiện hành, layer hiện hành |
| M13 | Bài kiểm không để lại rác | Không còn bản vẽ tạm đang mở, thư mục tạm, chỉ mục, đoạn chat thử |

Còn lại (M14–M28): lỗi giữa lượt thì transaction hoàn lại sạch; khóa bản vẽ được nhả sau lỗi; lệnh ghi khi người dùng đang ở giữa một lệnh
AutoCAD khác; hai bản vẽ mở cùng lúc thì lượt chỉ ghi vào bản vẽ của lượt.

### N. Tự kiểm bản vẽ `verify_drawing` (T1 + T0, ước 30 mục)

- Với **mỗi mã lỗi** (tài liệu ghi 14 mã): dựng một bản vẽ nhỏ cố ý có đúng lỗi đó → `verify_drawing` phải báo đúng mã, đúng đối tượng; dựng bản
  đúng → không báo. Hai mục mỗi mã = 28 mục.
- `set_chat_standard`: giá trị xác nhận trong chat thắng bảng của skill; ô Tỷ lệ của khung chat thắng giá trị trong chat.
- Tối đa 2 vòng tự sửa; còn lỗi thì liệt kê.

### O. Kiểm theo bộ quy tắc trong AutoCAD (T1, ước 22 mục) — sinh từ FB-6, FB-7

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| O01 | Kiểm hành lang mẫu trên bản vẽ thật | 1,2 m bị bắt, 1,5 m đạt (hiện đã có một mục) |
| O02 | Tách vi phạm "của bản vẽ" và "trong nền" (FB-7) | Bản vẽ sạch + nền có 5 vi phạm → báo 0 của bản vẽ, 5 trong nền |
| O03 | Chạm trần 60.000 đối tượng (FB-6) | Bản vẽ mẫu 70.000 đối tượng: báo cáo nói rõ "chưa đọc hết", không âm thầm bỏ |
| O04 | Thời gian kiểm sau lượt (FB-6) | 10.000 / 60.000 đối tượng: ghi số giây; quá 1 giây / 3 giây thì ⚠ |
| O05 | Không đọc lại nền khi nền không đổi | Lượt thứ hai trên cùng bản vẽ nhanh hơn lượt đầu (sau khi FB-6 được sửa) |
| O06 | Đối tượng trong block lồng nhau, trên trang in | Đã có, giữ nguyên |
| O07 | Mây đánh dấu vi phạm | Vẽ đúng chỗ, xóa sạch khi vi phạm hết; không tính là đối tượng của người dùng |
| O08 | Khớp đối tượng của quy tắc với layer / block | Quy tắc chưa biết layer → "không kiểm được"; khớp xong → kiểm |
| O09 | Kiểm khi in / lưu | Có vi phạm thì hỏi trước khi in |

Còn lại (O10–O22): khoảng cách giữa đối tượng, mật độ, cỡ chữ theo tỷ lệ in trên bản vẽ thật, bỏ qua vi phạm đã được người dùng chấp nhận.

### P. Lịch sử chat theo bản vẽ (T1 + T0, ước 24 mục) — sinh từ FB-3, FB-8, FB-11

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| P01 | Bản vẽ chưa lưu | Khóa chat dạng "chưa lưu", không theo tên file |
| P02 | Bản vẽ tạm Drawing2 / Drawing3 mở bằng lệnh tự động (FB-11) | Vẫn là "chưa lưu" |
| P03 | Lưu lần đầu | Chat đi theo sang khóa của file; khóa cũ không còn |
| P04 | Đóng, mở lại file (FB-3) | Đủ số tin như trước khi đóng |
| P05 | "Lưu thành" tên khác | Chat đi theo đúng quy tắc đã thiết kế (cần xác nhận khi viết) |
| P06 | Đổi tên / chuyển thư mục file ngoài AutoCAD | Nhận ra nhờ mã nhận dạng bản vẽ, chat còn |
| P07 | Mở file đã lưu, chưa có chat (FB-8) | **Không** hỏi dùng chat của các bản vẽ chưa lưu không liên quan |
| P08 | Hai bản sao của cùng một file | Không lẫn chat của nhau |
| P09 | Nhiều đoạn chat (tab) trên một bản vẽ | Tạo, đổi tên, đóng, mở lại: thứ tự và nội dung giữ nguyên |
| P10 | File chat hỏng | Khung chat vẫn mở, báo rõ, giữ bản hỏng để cứu, không ghi đè |
| P11 | Nén hội thoại | Sau nén: tin gần nhất còn, bản tóm tắt có, số token ước giảm |
| P12 | Ghi chat khi tắt AutoCAD đột ngột | File chat ghi theo kiểu "ghi file tạm rồi đổi tên", không để file dở |

Còn lại (P13–P24): skill theo đoạn chat, phạm vi thư mục theo đoạn chat, ghi chú dự án, quyết định đã ghi (`record_decision`) còn sau khi mở lại.

### Q. Giao diện (T1, ước 26 mục)

Dùng cách "dò" đã có (`ProbeForSelfTest`): dựng khung chat thử ngoài màn hình, bơm dữ liệu, đọc lại trạng thái.
- Hiển thị tin người dùng / trợ lý / thẻ lệnh / thẻ tự kiểm / thẻ vi phạm / thẻ làm xong: bơm mỗi loại một tin, đếm đúng số phần tử.
- Markdown: bảng, danh sách, mã, liên kết hiển thị không lỗi; chữ tiếng Việt dài không tràn.
- Ô nhập: `/` hiện mẫu lệnh, `@` hiện layer / block của bản vẽ tạm; dán ảnh; kéo file vào.
- Giới hạn ảnh / file: 10 ảnh mỗi tin, 7 MB mỗi ảnh, 45 MB mỗi tin; vượt thì báo đúng câu.
- Thẻ hỏi (`ask_user`), thẻ xác nhận, thẻ kế hoạch, bảng duyệt bộ quy tắc, cửa sổ tìm trong dự án: mở, điền thử, đóng; kết quả trả về đúng.
- Thu gọn khi đang có thẻ chờ trả lời → tự mở lại.
- Cửa sổ lớn ⤢: mở / đóng, nội dung đồng bộ.
- Mọi chuỗi hiển thị là tiếng Việt (quét các chuỗi tiếng Anh còn sót trong bảng nhãn).

### R. Trợ lý — tiến trình Node (T2, ước 20 mục)

| Mã | Mục kiểm | Khẳng định |
| --- | --- | --- |
| R01 | Tiến trình trợ lý | Đang chạy, đúng Node đi kèm bộ cài; chờ sẵn sàng tới 20 giây (FB-9) |
| R02 | Bắt tay qua named pipe | Phiên bản giao thức hai phía khớp |
| R03 | Thời gian phản hồi | Một lệnh hỏi–đáp rỗng dưới 200 ms |
| R04 | **Danh sách lệnh khớp hai phía** | Mọi lệnh trợ lý khai báo đều có bên plugin, và ngược lại; lệch thì nêu tên từng lệnh |
| R05 | Nhóm lệnh nạp sẵn / nạp khi cần | Lệnh ít dùng tìm được qua bước tìm lệnh |
| R06 | Trợ lý gọi một lệnh đọc | `get_drawing_info` đi trọn vòng trợ lý → plugin → AutoCAD → trợ lý, không qua Claude |
| R07 | Khởi động lại (`CLAUDECHATRESTART`) | Trợ lý lên lại dưới 15 giây, phiên cũ đóng sạch, không còn tiến trình mồ côi |
| R08 | Trợ lý chết giữa chừng | Plugin nhận ra, báo rõ, AutoCAD không treo |
| R09 | Trạng thái tài khoản | Đã đăng nhập / chưa (không gọi Claude, không in thông tin tài khoản) |
| R10 | Kiểm cập nhật | Kênh thử / kênh chính đọc đúng; lỗi 404 đã biết được ghi là "–", không phải ✗ |
| R11 | Log trợ lý | Ghi được, không chứa nội dung chat |
| R12 | Kích thước lời nhắc hệ thống | Số token ước của phần cố định nằm trong ngưỡng đã đặt (bắt việc phình lời nhắc) |

Còn lại (R13–R20): hàng chờ tin nhắn, dừng bằng Esc, tin gửi thêm khi đang chạy, đếm token của lượt.

### S. Claude thật (T3, tùy chọn, ước 8 mục, có tốn token)

Mỗi lần chạy in trước ước tính token và chờ đồng ý.
- S01: lượt "vẽ hình chữ nhật 1000×500 tại gốc" → có đúng một hình chữ nhật đúng kích thước; thẻ Tự kiểm xuất hiện; một lần U xóa sạch.
- S02: lượt chỉ hỏi ("bản vẽ có bao nhiêu layer?") → không lệnh ghi nào được gọi.
- S03: yêu cầu xóa nhiều → thẻ xác nhận xuất hiện, bài kiểm tự bấm "không", bản vẽ không đổi.
- S04: yêu cầu mơ hồ → thẻ hỏi xuất hiện.
- S05: lượt có skill → lời nhắc có nội dung skill (đọc từ log, không in nội dung).
- S06: ghi số token vào / ra, thời gian lượt; so với lần chạy trước.
- S07: hết hạn mức / mất mạng giả lập → lời báo tiếng Việt đúng, không treo.
- S08: dừng giữa lượt → bản vẽ ở trạng thái nhất quán, U vẫn đúng.

### T. Thư mục làm việc, tìm kiếm, bộ quy tắc (T0, 59 mục đã có + ước 12 mục thêm)

Đã có 59 mục (`Core/FolderSelfTest.cs`). Thêm: DWG thật trong thư mục dự án (hồ sơ, đối tượng, chuẩn layer bằng bộ đọc của AutoCAD); mục rà soát
siết lại sau khi FB-12 được sửa; thư mục 2.000 file (thời gian lập chỉ mục, ngưỡng); thư mục trên ổ mạng chậm (giả lập bằng hạn thời gian); đổi
dự án giữa chừng khi đang lập chỉ mục.

### U. File đính kèm và nhập file (T0 / T1, ước 20 mục)

Đọc chữ từ `.docx`, `.pdf`, `.xlsx`, `.pptx`, `.rtf`, `.csv`, `.txt`, `.md`, `.html` (mỗi loại một file mẫu tiếng Việt); file ngắn nhúng chữ, file dài
đọc từng phần bằng `attached_read`; giới hạn 10 file / 7 MB / 45 MB chung với ảnh; ảnh lớn thu về 1568 px; `import_file` đưa bảng Excel thành bảng
AutoCAD; file bị khóa, file giả đuôi, file 0 byte.

### V. Skill và macro (T0 / T1, ước 22 mục)

- Skill: quét thư viện; skill mẫu tự cập nhật khi khách chưa sửa và giữ nguyên khi đã sửa; gói skill có chữ ký hợp lệ được nhận, sai chữ ký bị từ
  chối (dữ liệu mẫu công khai); nhãn Admin / Default / You; skill ẩn; sửa skill trong khung chat; skill trái bộ quy tắc được báo.
- Macro: lưu một lượt 5 lệnh thành macro; chạy lại trên bản vẽ tạm **khi trợ lý đang tắt** → ra đúng 5 đối tượng; macro có lệnh không còn tồn tại
  → báo rõ; một lần U xóa cả lượt macro.
- Mẫu lệnh `/`: đủ mẫu, chèn đúng chữ.

### W. Kích hoạt và cập nhật (T0, ước 16 mục)

Logic chọn kênh (bản thử chỉ báo cho máy được chọn, bản chính cho mọi máy); so phiên bản (0.9.9 < 0.9.10); trang phát hành không có bộ cài → "–";
giấy phép sắp hết hạn → cảnh báo trước N ngày; máy bị khóa → khung chat khóa đúng chỗ, bản vẽ vẫn mở được; công tắc tính năng (Thư mục làm việc)
theo máy. Không gọi máy chủ thật ở chế độ mặc định; có một mục T2 "gọi `ping` máy chủ kích hoạt" khi có mạng.

### X. Hiệu năng (T1, ước 14 mục, kết quả ✓ hoặc ⚠, không ✗) — sinh từ FB-5, FB-6

| Mã | Đo gì | Ngưỡng ⚠ đề xuất (cần cậu duyệt) |
| --- | --- | --- |
| X01 | `capture_view` bản vẽ 1.000 đối tượng | 2 giây |
| X02 | `capture_view` bản vẽ có nền 50.000 đối tượng | 5 giây (FB-5 đo được 9–13 giây) |
| X03 | Kiểm quy tắc sau lượt, 60.000 đối tượng | 3 giây (FB-6 đo được 2,0–3,8 giây) |
| X04 | `verify_drawing` 5.000 đối tượng | 2 giây |
| X05 | `list_entities` 10.000 đối tượng | 1 giây |
| X06 | `batch_execute` 200 thao tác | 2 giây |
| X07 | Tạo + xóa một trang in | 3 giây |
| X08 | `folder_review` một bước | 5 giây (FB-5 đo được tới 25 giây) |
| X09 | Lập chỉ mục 500 file | 20 giây |
| X10 | Thời gian **luồng chính bị chiếm liên tục** dài nhất trong cả bài | 1 giây (đây là thứ làm "không di được chuột") |
| X11 | Mở khung chat lần đầu | 2 giây |
| X12 | Khởi động trợ lý | 10 giây |
| X13 | Bộ nhớ AutoCAD tăng sau cả bài | 200 MB |
| X14 | Số handle / đối tượng rác còn lại sau bài | 0 |

X10 cần một bộ đo nhỏ gắn vào luồng chính trong lúc bài chạy; đây là mục duy nhất đo trực tiếp triệu chứng người dùng thấy.

### Y. Tiếng Việt và lời báo lỗi (T0, ước 10 mục)

Mỗi mã lỗi của lệnh có câu tiếng Việt (không lộ tên ngoại lệ tiếng Anh ra khung chat); số dùng dấu phẩy thập phân; ngày giờ kiểu Việt Nam; tên
file có dấu, dấu ghép (NFC / NFD), bảng mã cũ TCVN3 / VNI (nếu đã có trong bản đang kiểm).

### Z. Bất biến cuối bài (T1, 6 mục)

Bản vẽ người dùng nguyên vẹn (M12) · không còn bản vẽ tạm · không còn thư mục / chỉ mục / chat thử · cổng tính năng và cài đặt về như cũ · không
còn tiến trình con · log không có lỗi mới ngoài các lỗi bài kiểm cố ý tạo.

**Tổng ước:** khoảng **530 mục** (T0 khoảng 170, T1 khoảng 320, T2 khoảng 30, T3 8). Con số sẽ đổi khi viết.

## 8. Đối chiếu với checklist thử tay

| Mục checklist | Tự kiểm thay được | Còn phải thử tay |
| --- | --- | --- |
| A (cài đặt, key), B (đăng nhập) | Trạng thái sau cài (nhóm A, W) | Chạy bộ cài, nhập key, đăng nhập trình duyệt |
| C, J, L, M, P, Q (vẽ / sửa, lệnh) | Gần hết (nhóm C–L) | Chất lượng câu trả lời của Claude |
| D, E (xác nhận, hoàn tác) | Hết (nhóm M) | Không |
| F, W, AC, AD, AH, AT (giao diện) | Cấu trúc, vị trí, trạng thái (nhóm B, Q) | Đẹp / dễ đọc, bong bóng thông báo, kéo thả thật |
| G, K (skill, macro) | Phần lớn (nhóm V) | Skill hỏi thông số qua Claude |
| H (AutoCAD 2026 / 2027) | Hết, nếu chạy bài trên các bản đó | Cần máy có các bản AutoCAD đó |
| I, AI, AL, AR, AS (tự kiểm, quy tắc) | Hết (nhóm N, O) | Không |
| N, O (token, nén) | Một phần (nhóm P, R, S) | Đo token thật |
| R, U, V, X–AB, AG, AM–AQ (thư mục, tìm kiếm, bộ quy tắc) | Hết phần lõi (nhóm T) | Thao tác trên cửa sổ, câu trả lời của Claude |
| S, T, AA (ảnh, file) | Hết (nhóm U, Q) | Không |
| AF, AO (lịch sử chat, tab) | Hết (nhóm P) | Không |
| AK (in) | Hết (nhóm J) | Nhìn bản in giấy |
| AU, AV (tự động làm, bớt câu hỏi) | Logic quyết định (T0) | Hành vi với Claude thật |

Ước lượng: thời gian thử tay giảm từ khoảng 12 giờ xuống khoảng 2–3 giờ (chưa đo, sẽ đo sau đợt 3).

## 9. Lộ trình

Ước giờ là giờ làm việc của thread (viết + test lõi + sửa theo CI), chưa gồm thời gian chờ thử trên AutoCAD thật.

| Đợt | Nội dung | Mục | Ước giờ | Kết quả để nghiệm thu |
| --- | --- | --- | --- | --- |
| **0. Nền móng** | Bộ chạy mới (điều kiện, ✓ ✗ – ⚠, hạn thời gian, chờ sẵn sàng, mã mục, báo cáo txt + json, so lần trước); bộ dựng bản vẽ mẫu; sửa 6 mục ✗ của FB-9; tìm nguyên nhân "handle 244→245"; script chạy ngoài AutoCAD | 24 mục cũ chạy trên bộ chạy mới | 8–10 | Chạy 3 lần liên tiếp trên máy thật ra cùng kết quả, không ✗ giả |
| **1. Lỗi đã lọt** | Nhóm J (trang in), P (lịch sử chat), O (quy tắc trong AutoCAD), X (hiệu năng), M11 (sửa tay giả) | khoảng 100 | 12–15 | Trên 0.9.18 chưa sửa: các mục ứng với FB-1…FB-11 phải ra ✗ / ⚠. Trên nhánh đã sửa: ra ✓ |
| **2. Lệnh CAD** | Nhóm C, D, E, F, G, H, I, K, L | khoảng 220 | 18–24 | Mỗi lệnh trong danh sách có ít nhất 2 mục; R04 xanh |
| **3. An toàn, tự kiểm, trợ lý** | Nhóm M (còn lại), N, R, A, B, Z | khoảng 110 | 10–14 | "Chỉ xem" duyệt hết lệnh ghi; 14 mã lỗi tự kiểm đều có mục |
| **4. Phần còn lại** | Nhóm Q, T (thêm), U, V, W, Y | khoảng 90 | 10–12 | Đối chiếu checklist mục 8 hoàn tất, danh sách T4 in ở cuối báo cáo |
| **5. Claude thật** | Nhóm S | 8 | 4–6 | Chạy được khi chọn, in chi phí trước |
| | **Tổng** | khoảng 530 | **62–81** | |

Thứ tự này đặt "lỗi đã lọt" trước "phủ rộng": đợt 1 đồng thời là bài nghiệm thu cho thread "Fix bug feedback 0.9.18".

## 10. Cách tự kiểm tra chính bài tự kiểm

- **Thử đột biến:** với mỗi nhóm, cố ý làm hỏng một chỗ trong sản phẩm (trên nhánh nháp, không commit) và xem bài có bắt được không. Ghi tỷ lệ bắt
  được vào `docs/test-log.md`. Mục không bắt được lỗi nào là mục vô dụng, phải viết lại.
- **Chạy lặp:** mỗi đợt chạy bài 3 lần liên tiếp trên máy thật; mục lúc ✓ lúc ✗ là lỗi của bài kiểm, phải sửa trước khi giao.
- **Chạy lúc AutoCAD vừa mở và lúc đã rảnh:** hai kết quả phải giống nhau (bài học FB-9).
- **Chạy trên bản đã biết có lỗi:** 0.9.18 đang cài là mốc; bài mới phải chỉ ra đúng các lỗi FB đã biết.
- **CI:** nhóm T0 chạy trong test lõi mỗi lần CI; nhóm T1 không chạy được trên CI (không có AutoCAD), nên quy tắc ✓ / ✗ của chúng đặt ở
  `SelfTestRules` và được test riêng.

## 11. Rủi ro và điều chưa chắc

| Rủi ro | Mức | Cách giảm |
| --- | --- | --- |
| Bài kiểm làm hỏng / đổi bản vẽ người dùng | Cao nếu xảy ra | Chỉ làm trên bản vẽ tạm; M12 so trạng thái; đợt 0 phải giải thích được "handle 244→245" trước khi thêm mục |
| Bài chạy lâu, AutoCAD đơ trong lúc chạy | Trung bình | Chế độ Nhanh dưới 60 giây; hiện tiến độ; cho phép Esc dừng giữa hai mục |
| ✗ giả làm mất lòng tin | Trung bình | Nguyên tắc 1–4, chạy lặp, mục phụ thuộc thời điểm phải chờ sẵn sàng |
| In PDF phụ thuộc máy (thiết bị in, phông) | Trung bình | Dùng thiết bị có sẵn của AutoCAD (`DWG To PDF.pc3`); thiếu thì "–" |
| Block động, bảng, một số lệnh ít dùng khó dựng mẫu bằng code | Thấp | Kèm một file DWG mẫu nhỏ trong bộ cài (cần cậu duyệt việc thêm file) |
| File `SelfTest/` lớn dần, khó bảo trì | Thấp | Mỗi nhóm một file; mục cố định sinh từ bảng (lệnh + tham số + kết quả mong đợi) thay vì viết tay từng mục |
| Ngưỡng hiệu năng sai với máy yếu | Thấp | ⚠ không phải ✗; ngưỡng đọc từ một bảng, chỉnh được |
| Tớ chưa đọc phần cài đặt của từng lệnh | — | Các chỗ ghi "(cần xác nhận khi viết)"; số mục là ước lượng |

Điều kiện để thử trên máy thật: các nhóm T1 / T2 chỉ chạy được khi DLL có bài kiểm mới nằm trên máy có AutoCAD. Nhóm T0 chạy được ngay với DLL
đang cài theo cách đã làm 24/12.

## 12. Việc cần cậu quyết

1. Duyệt phạm vi và thứ tự các đợt (mục 9), hoặc chỉ định đợt làm trước.
2. Ai viết: thread này (hiện chỉ được sửa code khi cậu yêu cầu đích danh), thread "Fix bug feedback 0.9.18", hay thread Kiểm thử (đang lưu trữ).
3. Ngưỡng hiệu năng ở nhóm X.
4. Có cho thêm một file DWG mẫu nhỏ vào bộ cài để kiểm block động / bảng hay không.
5. Nhóm S (Claude thật, tốn token): có làm không.
