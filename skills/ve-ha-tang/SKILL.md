---
name: ve-ha-tang
description: Chuẩn vẽ hạ tầng / quy hoạch của người dùng - layer tim đường, mép đường, vỉa hè, bó vỉa, cống, ranh giới; quy ước ghi cao độ và lý trình (Km0+125.50); vẽ tuyến bằng polyline qua điểm tọa độ thực (VN-2000, đổi trục X/Y); bảng tọa độ bằng add_table. Dùng khi được yêu cầu vẽ đường giao thông, tuyến đường, mặt cắt ngang, vỉa hè, cống thoát nước, hố ga, ranh giới lô đất, mốc tọa độ, cao độ, lý trình, quy hoạch. Use for roads, alignments, chainage, levels, drainage networks, plot boundaries and coordinate tables.
---

# Vẽ hạ tầng / quy hoạch theo chuẩn

> Khung chuẩn mẫu, **số liệu chưa được duyệt theo chuẩn công ty** — người dùng điền chuẩn riêng. Luôn theo đúng nội dung hiện có của file này.

Quy ước hệ thống vẫn là **mm**; tọa độ thực tính bằng **mét** phải nhân 1000. Tỷ lệ in mặc định 1:500 cho mặt bằng tuyến.

## 1. Quy trình chuẩn bị (luôn làm trước khi vẽ)

1. Gọi `get_drawing_info` và `list_layers`. Xem `extents` để biết bản vẽ đang dùng tọa độ thực (số rất lớn) hay tọa độ cục bộ.
2. **Hỏi thông số trước lần vẽ đầu tiên trong đoạn chat: chỉ hỏi thông số chính (gốc tọa độ và mặt cắt đường).** Số liệu trong file này là số mẫu, chưa được duyệt theo chuẩn công ty, nên thông số chính là ngoại lệ của quy tắc "skill có sẵn giá trị thì cứ vẽ". Thông số phụ thì dùng luôn giá trị mẫu, không hỏi:
   - Sau bước 1, **trước khi tạo layer hay vẽ bất cứ gì**, gọi `ask_user` **một lần** với các thông số chính bên dưới, mỗi thông số một câu, giá trị mẫu là lựa chọn đầu tiên, rồi **kết thúc lượt, không vẽ**.
   - Thông số phụ: dùng giá trị mẫu và gọi `record_decision` **một lần** cho cả nhóm (basis `skill`, source là tên skill này) để người dùng thấy trong báo cáo cuối. Người dùng bật "Hỏi kỹ" thì hỏi luôn cả nhóm này trong cùng lần gọi `ask_user`.
   - Chỉ hỏi thông số người dùng **chưa nêu**. Không hỏi lại giá trị đã có trong yêu cầu, trong dòng `[Tỷ lệ in người dùng chọn …]`, trong `[Ghi chú dự án …]`, hoặc đã xác nhận trước đó trong đoạn chat này. Không còn thông số nào cần hỏi thì vẽ luôn.
   - Đã xác nhận thì dùng cho cả đoạn chat, không hỏi lại mỗi lượt. Người dùng nói "vẽ theo mẫu" / "không cần hỏi" thì dùng giá trị mẫu và không hỏi nữa trong đoạn chat đó.
   - Việc lớn có thẻ kế hoạch (`propose_plan`): đưa danh sách thông số vào phần giả định của kế hoạch thay cho câu hỏi riêng; người dùng bấm *Làm* là đã xác nhận.
   - Không hỏi khi chỉ đọc, đo, xem, hoặc sửa nhỏ đối tượng đã có (dời, xóa, đổi nội dung chữ).
   - Người dùng đổi một giá trị nằm trong bảng layer hoặc bảng chữ / kích thước của file này (hoặc Ghi chú dự án khác bảng): **trước khi vẽ** gọi `set_chat_standard` với đúng các giá trị đã đổi, ví dụ `{"layers": [{"name": "C-ROAD-CL", "color": 3}], "gap_mm": 20}`. Từ đó tới hết đoạn chat, công cụ vẽ và `verify_drawing` dùng giá trị này thay cho bảng, không báo lệch. Layer mới ngoài bảng chỉ ghi được khi người dùng đã gõ tên layer đó. Nhắc người dùng một lần: muốn dùng lâu dài thì bấm **Sửa** skill để cập nhật bảng.

   Thông số chính (hỏi):

   ```text
   1. Tọa độ: VN-2000 tọa độ thực, hay trừ một điểm gốc (mặc định: gốc = điểm đầu tuyến)
   2. Mặt cắt đường: mặt đường rộng 7.5 m; vỉa hè mỗi bên rộng bao nhiêu?
   ```

   Thông số phụ (dùng giá trị mẫu, ghi vào báo cáo):

   ```text
   - Tỷ lệ in: 1:500
   - Cọc lý trình: mỗi 50 m, lý trình 0 tại điểm đầu tuyến
   - Layer: bảng mẫu C-* (tim đường, mép đường, bó vỉa, vỉa hè, cống, ranh giới...)
   - Chữ trên giấy (bảng chữ ở mục 2): lý trình / cao độ / tên mốc 2.5 mm, tên tuyến 3.5 mm, tiêu đề 5.0 mm, chữ kích thước 2.5 mm (ở 1:500 là 1250 / 1750 / 2500 / 1250); lý trình dạng Km0+125.50, cao độ dạng +12.350
   ```
3. Tạo trong **một `batch_execute`** các layer còn thiếu theo bảng mục 2.
4. **Gốc tọa độ**: tọa độ VN-2000 cỡ hàng trăm nghìn – hàng triệu mét (×1000 thành 10⁸–10⁹ mm). Vẽ theo tọa độ thực hay trừ điểm gốc: theo câu trả lời về tọa độ ở bước 2. Nếu dùng gốc cục bộ, ghi một dòng `add_text` ở góc bản vẽ: "Gốc tọa độ: X = …, Y = … (VN-2000)".
5. **Đổi trục**: trong VN-2000, X là hướng Bắc, Y là hướng Đông. Trong AutoCAD: x_cad = Y × 1000, y_cad = X × 1000 (trừ gốc nếu có). Luôn nhắc lại quy ước này trong câu trả lời đầu tiên khi nhận bảng tọa độ.
6. **Danh mục trước khi vẽ:** ghi ngắn số đối tượng dự kiến theo layer, ví dụ "C-ROAD-CL: 1 tim tuyến, C-ROAD-EDGE: 2, C-STATION: 9 vạch + 9 chữ, C-COORD: 5 mốc + 1 bảng". Lúc kiểm tra truyền đúng danh mục này làm `expect` của `verify_drawing`.

## 2. Bảng layer chuẩn

| Layer | Nội dung | Màu | Linetype | Lineweight |
| --- | --- | --- | --- | --- |
| `C-ROAD-CL` | tim đường | 1 (đỏ) | CENTER | 0.25 |
| `C-ROAD-EDGE` | mép mặt đường | 7 | CONTINUOUS | 0.50 |
| `C-CURB` | bó vỉa | 7 | CONTINUOUS | 0.35 |
| `C-SIDEWALK` | mép vỉa hè, hatch vỉa hè | 8 | CONTINUOUS | 0.25 |
| `C-DRAIN` | cống, hố ga | 5 | DASHED | 0.35 |
| `C-BOUND` | ranh giới lô / chỉ giới | 6 | PHANTOM | 0.50 |
| `C-COORD` | mốc tọa độ, bảng tọa độ | 3 | CONTINUOUS | 0.18 |
| `C-STATION` | vạch và chữ lý trình | 2 | CONTINUOUS | 0.18 |
| `C-LEVEL` | ký hiệu và chữ cao độ | 2 | CONTINUOUS | 0.18 |
| `C-TEXT` | ghi chú chung | 7 | CONTINUOUS | 0.18 |

### Chữ và kích thước theo tỷ lệ in

> Khung mặc định, **chưa phải chuẩn công ty**: sửa số theo chuẩn của cậu, giữ nguyên tiêu đề mục, cột `Trên giấy` và dòng `Chữ kích thước` để plugin đọc được.

Chiều cao **trên giấy** cố định; chiều cao **trong model** = chiều cao giấy × mẫu số tỷ lệ in. Chữ không ghi chiều cao thì công cụ vẽ lấy dòng "Tên mốc, bảng tọa độ, ghi chú".

| Loại | Trên giấy | 1:200 | 1:500 | 1:1000 |
| --- | --- | --- | --- | --- |
| Tiêu đề (tên bản vẽ, tên bảng) | 5.0 mm | 1000 | 2500 | 5000 |
| Tên tuyến, tên đường | 3.5 mm | 700 | 1750 | 3500 |
| Lý trình, tên cọc | 2.5 mm | 500 | 1250 | 2500 |
| Cao độ | 2.5 mm | 500 | 1250 | 2500 |
| Tên mốc, bảng tọa độ, ghi chú | 2.5 mm | 500 | 1250 | 2500 |
| Chữ kích thước | 2.5 mm | dim style scale 200 | scale 500 | scale 1000 |

Dim style `HT-500` (thay số 500 theo tỷ lệ): `create_dim_style` với `{"name": "HT-500", "scale": 500, "text_height": 2.5, "arrow": "closed_filled", "arrow_size": 2, "decimals": 0}`.

## 3. Tuyến đường

- Tim tuyến: `draw_polyline` qua các điểm tọa độ (đã đổi trục, ×1000), layer `C-ROAD-CL`. Đoạn cong nằm ngang: dùng `bulges` (bulge = tan(góc ở tâm / 4), dấu dương khi cong phải theo chiều đi).
- Mép đường, bó vỉa, vỉa hè: **luôn** `offset_entity` từ tim tuyến về hai phía (không tự tính tọa độ mép, đoạn cong sẽ lệch) theo mặt cắt (ví dụ đường B = 7.5 m: mép đường ±3750, bó vỉa ±3750, mép vỉa hè ±(3750 + bề rộng hè)).
- Vỉa hè: hatch `AR-CONC` scale 50 hoặc `ANSI37` scale 500, layer `C-SIDEWALK`.

## 4. Lý trình

- Ghi dạng `Km0+125.50` (km + mét, 2 chữ số thập phân). Lý trình 0 tại điểm đầu tuyến (hoặc theo người dùng).
- Vạch lý trình mỗi 50 m (cọc chẵn) và tại điểm đầu/cuối, đỉnh cong: đoạn ngắn 2000 vuông góc tim tuyến, layer `C-STATION`; chữ cao theo dòng "Lý trình, tên cọc" của bảng chữ mục 2 (1250 ở 1:500), xoay song song vạch.
- Tính vị trí: dùng `get_entity` của tim tuyến (vertices) để tính chiều dài cộng dồn; với đoạn thẳng nội suy tuyến tính. Trung điểm vạch lý trình phải nằm **đúng trên** tim tuyến.

## 5. Cao độ

- Ghi `+12.350` (mét, 3 chữ số thập phân, có dấu + / −). Ký hiệu: tam giác đều cạnh 750 đỉnh chạm điểm + đường nằm ngang, chữ cao theo dòng "Cao độ" của bảng chữ mục 2 (1250 ở 1:500), layer `C-LEVEL`. Có thể `define_block` `C-CAODO` với attribute `CAO_DO`.
- Cao độ thiết kế và tự nhiên ghi hai dòng: thiết kế trên, tự nhiên dưới (trong ngoặc).

## 6. Bảng tọa độ

`add_table` layer `C-COORD`, title "BẢNG TỌA ĐỘ MỐC", cột: `Điểm | X (m) | Y (m)` (giá trị VN-2000 gốc, 3 chữ số thập phân, **không** đổi trục trong bảng), `col_widths` [3000, 6000, 6000] cho 1:500 (nhân theo tỷ lệ khác), text_height theo dòng "Tên mốc, bảng tọa độ, ghi chú" (1250 ở 1:500). Mỗi mốc trên bản vẽ: `draw_circle` R500 + `add_text` tên mốc cao theo cùng dòng đó (1250 ở 1:500), layer `C-COORD`.

Ví dụ (gốc cục bộ X0 = 1 234 000, Y0 = 567 000; điểm M1 X = 1 234 012.500, Y = 567 045.250 → x_cad = 45 250, y_cad = 12 500):

```json
{"calls": [
  {"tool": "draw_circle", "params": {"layer": "C-COORD", "center": [45250, 12500], "radius": 500}},
  {"tool": "add_text", "params": {"layer": "C-COORD", "position": [46000, 13000], "text": "M1", "height": 1250}},
  {"tool": "add_table", "params": {"layer": "C-COORD", "position": [60000, 30000], "title": "BẢNG TỌA ĐỘ MỐC", "col_widths": [3000, 6000, 6000], "text_height": 1250,
    "data": [["Điểm", "X (m)", "Y (m)"], ["M1", "1234012.500", "567045.250"]]}}
]}
```

## 7. Kiểm tra trước khi báo xong (bắt buộc, mỗi lượt có vẽ hoặc sửa)

Ngưỡng khe hở: 10 mm

Kiểm bằng **số đo của công cụ**, không chỉ nhìn ảnh. Plugin bắt buộc bước này: lượt có vẽ / sửa mà chưa
`verify_drawing` thì chưa được báo xong.

1. **`verify_drawing`** (không cần `handles`), truyền danh mục ở mục 1 làm `expect`, ví dụ
   `{"expect": {"C-ROAD-CL": 1, "C-ROAD-EDGE": 2, "C-STATION": 18, "C-COORD": 11}}`. Công cụ đo đối tượng của lượt, lỗi an toàn tự sửa (nối khe hở ≤ ngưỡng, đóng polyline,
   xóa bản trùng / dài 0). Ngưỡng khe hở lấy từ dòng trên.
2. **Sửa mọi lỗi còn lại** rồi gọi lại `verify_drawing`:

| Mã | Sửa thế nào |
| --- | --- |
| `GAP` / `OVERSHOOT` | đầu nét hở hoặc thừa: `extend_entities` / `trim_entities`, hoặc vẽ lại đầu nét bằng bắt điểm `{"snap": "end", "of": ...}` |
| `OPEN_POLY` | `edit_polyline` với `closed: true` |
| `ARC_MISMATCH` | vẽ lại cung với tâm / đầu cung bắt `end` vào đúng đối tượng |
| `LAYER_0` / `LAYER_UNKNOWN` | `set_entity_props` sang layer đúng của bảng mục 2 |
| `PROP_OVERRIDE` | `set_entity_props` với `color` / `linetype` / `lineweight` = `"bylayer"` |
| `TEXT_HEIGHT` | `edit_text` về chiều cao theo bảng chữ × tỷ lệ in |
| `TEXT_OVERLAP` | `move_entities` chữ / dim cho khỏi chồng |
| `STRAY` / `COUNT` | xem lại tọa độ / danh mục: vẽ thêm phần thiếu, xóa phần thừa |
| `OVERLAP` | gộp các nét chồng nhau bằng `overkill_entities` với các handle được báo |
| `NONZERO_Z` | vẽ lại bằng điểm 2 tọa độ `[x, y]` (bản vẽ 2D giữ Z = 0) |

3. **Kiểm thêm phần máy không đo được:**
   - **Tọa độ:** `get_entity` vài mốc (đầu, cuối, một điểm giữa): tâm vòng mốc đúng tọa độ đã đổi trục, ×1000, trừ
     gốc. `measure_distance` giữa hai mốc = khoảng cách tính từ tọa độ gốc (sai lệch < 1 mm). Giá trị trong bảng tọa
     độ là giá trị VN-2000 gốc, không đổi trục.
   - Tim tuyến là **một** polyline liền; `measure_distance` từ tim tới mép đường = nửa bề rộng mặt cắt; vạch lý trình
     vuông góc tim tuyến; chiều dài tim tuyến khớp lý trình cuối; số mốc = số dòng bảng tọa độ.
   - Định dạng `Km0+125.50` và `+12.350` đúng số chữ số.
4. **Nhìn lại:** `capture_view` với các handle vừa vẽ.

Tối đa **2 vòng** sửa; vẫn còn lỗi thì không nói "xong", mà liệt kê từng lỗi còn lại (handle, lỗi gì, vị trí) để
người dùng quyết.

## 8. Lỗi hay gặp (tránh từ đầu)

- Quên đổi trục X/Y hoặc quên ×1000 → tuyến xoay 90° hoặc nhỏ 1000 lần; kiểm bằng khoảng cách hai mốc (mục 7, bước 3).
- Quên trừ gốc cục bộ ở một vài điểm → điểm đó văng rất xa; kiểm bằng đối tượng nằm xa tuyến.
- Tự tính tọa độ mép đường ở đoạn cong → mép không song song tim; luôn dùng `offset_entity`.
- Vẽ tim tuyến thành nhiều đoạn rời → lý trình cộng dồn sai; vẽ một polyline, hoặc `join_entities`.
- Bulge sai dấu → đường cong ngược chiều; so `capture_view` với hướng rẽ của tuyến.
- Ghi lý trình / cao độ sai số chữ số thập phân.

## 9. Báo cáo cuối lượt

> Đã vẽ: tuyến dài 412.35 m, 9 cọc lý trình, 5 mốc + bảng tọa độ (C-ROAD-CL 1, C-ROAD-EDGE 2, C-STATION 18, C-COORD 11) — đúng danh mục.
> Quy ước: gốc X0 = …, Y0 = …, đã đổi trục X/Y.
> Tự kiểm: layer ✓ · tọa độ ✓ · điểm khớp ✓ · hình học ✓ · chữ ✓ · thiếu/thừa ✓.
> Gõ U một lần để hoàn tác cả lượt.

Có lỗi chưa sửa được thì thay ✓ bằng ✗ và ghi rõ lỗi ngay bên dưới.
