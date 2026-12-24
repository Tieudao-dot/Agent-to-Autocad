---
name: ve-mep
description: Chuẩn vẽ điện nước (MEP) của người dùng - layer hệ điện E-* (chiếu sáng, ổ cắm, máng cáp) và cấp thoát nước P-* (cấp nước, thoát nước, thông hơi), nguyên tắc đi tuyến song song tường với offset chuẩn, ký hiệu thiết bị dạng block, ghi chú đường kính ống / tiết diện dây bằng multileader. Dùng khi được yêu cầu vẽ hoặc sửa bản vẽ điện, chiếu sáng, ổ cắm, công tắc, tủ điện, máng cáp, cấp nước, thoát nước, ống, thiết bị vệ sinh, MEP. Use for electrical, lighting, power, cable tray, plumbing, water supply and drainage drawings.
---

# Vẽ điện nước (MEP) theo chuẩn

> Khung chuẩn mẫu, **số liệu chưa được duyệt theo chuẩn công ty** — người dùng điền chuẩn riêng vào các bảng. Luôn theo đúng nội dung hiện có của file này.

Quy ước: mm, WCS, tỷ lệ in mặc định 1:100. Bản vẽ MEP thường vẽ trên nền kiến trúc có sẵn — **không sửa đối tượng kiến trúc** (layer `A-*`).

## 1. Quy trình chuẩn bị (luôn làm trước khi vẽ)

1. Gọi `get_drawing_info`, `list_layers`, `list_block_defs` để biết nền kiến trúc, layer và block ký hiệu đã có.
2. **Hỏi thông số trước lần vẽ đầu tiên trong đoạn chat: chỉ hỏi thông số chính (khoảng cách tuyến và ký hiệu thiết bị).** Số liệu trong file này là số mẫu, chưa được duyệt theo chuẩn công ty, nên thông số chính là ngoại lệ của quy tắc "skill có sẵn giá trị thì cứ vẽ". Thông số phụ thì dùng luôn giá trị mẫu, không hỏi:
   - Sau bước 1, **trước khi tạo layer hay vẽ bất cứ gì**, gọi `ask_user` **một lần** với các thông số chính bên dưới, mỗi thông số một câu, giá trị mẫu là lựa chọn đầu tiên, rồi **kết thúc lượt, không vẽ**.
   - Thông số phụ: dùng giá trị mẫu và gọi `record_decision` **một lần** cho cả nhóm (basis `skill`, source là tên skill này) để người dùng thấy trong báo cáo cuối. Người dùng bật "Hỏi kỹ" thì hỏi luôn cả nhóm này trong cùng lần gọi `ask_user`.
   - Chỉ hỏi thông số người dùng **chưa nêu**. Không hỏi lại giá trị đã có trong yêu cầu, trong dòng `[Tỷ lệ in người dùng chọn …]`, trong `[Ghi chú dự án …]`, hoặc đã xác nhận trước đó trong đoạn chat này. Không còn thông số nào cần hỏi thì vẽ luôn.
   - Đã xác nhận thì dùng cho cả đoạn chat, không hỏi lại mỗi lượt. Người dùng nói "vẽ theo mẫu" / "không cần hỏi" thì dùng giá trị mẫu và không hỏi nữa trong đoạn chat đó.
   - Việc lớn có thẻ kế hoạch (`propose_plan`): đưa danh sách thông số vào phần giả định của kế hoạch thay cho câu hỏi riêng; người dùng bấm *Làm* là đã xác nhận.
   - Không hỏi khi chỉ đọc, đo, xem, hoặc sửa nhỏ đối tượng đã có (dời, xóa, đổi nội dung chữ).
   - Người dùng đổi một giá trị nằm trong bảng layer hoặc bảng chữ / kích thước của file này (hoặc Ghi chú dự án khác bảng): **trước khi vẽ** gọi `set_chat_standard` với đúng các giá trị đã đổi, ví dụ `{"layers": [{"name": "E-LIGHT", "color": 4}]}`. Từ đó tới hết đoạn chat, công cụ vẽ và `verify_drawing` dùng giá trị này thay cho bảng, không báo lệch. Layer mới ngoài bảng chỉ ghi được khi người dùng đã gõ tên layer đó. Nhắc người dùng một lần: muốn dùng lâu dài thì bấm **Sửa** skill để cập nhật bảng.

   Thông số chính (hỏi):

   ```text
   1. Khoảng cách tuyến tới mặt trong tường: dây điện 50, ống cấp 100, ống thoát 150, máng cáp 300
   2. Ký hiệu thiết bị: dùng block có sẵn trong bản vẽ (nếu có) hay vẽ block mẫu (E-DEN, E-OCAM, E-CTAC...)
   ```

   Thông số phụ (dùng giá trị mẫu, ghi vào báo cáo):

   ```text
   - Tỷ lệ in: 1:100
   - Layer: bảng mẫu E-* (điện) và P-* (cấp thoát nước)
   - Ống thoát nước: độ dốc i = 2%
   - Chữ trên giấy (bảng chữ ở mục 2): ghi chú tuyến 2.5 mm, tên mạch / nhãn thiết bị 2.0 mm, tiêu đề 5.0 mm, chữ kích thước 2.5 mm (ở 1:100 là 250 / 200 / 500 / 250)
   ```
3. Tạo trong **một `batch_execute`** các layer còn thiếu theo bảng mục 2.
4. Nếu thiếu block ký hiệu cần dùng (mục 4), vẽ và `define_block` một lần rồi mới chèn.
5. Đọc vị trí tường cần bám tuyến bằng `list_entities` (`layers: ["A-WALL"]`) trước khi tính tọa độ tuyến.
6. **Danh mục trước khi vẽ:** ghi ngắn số thiết bị và tuyến dự kiến theo layer, ví dụ "E-LIGHT: 4 đèn + 1 tuyến dây, E-SWITCH: 1, E-TEXT: 1 mleader". Lúc kiểm tra truyền đúng danh mục này làm `expect` của `verify_drawing`.

## 2. Bảng layer chuẩn

| Layer | Nội dung | Màu | Linetype | Lineweight |
| --- | --- | --- | --- | --- |
| `E-LIGHT` | đèn, dây chiếu sáng | 2 (vàng) | CONTINUOUS | 0.25 |
| `E-POWER` | ổ cắm, dây động lực | 1 (đỏ) | CONTINUOUS | 0.25 |
| `E-SWITCH` | công tắc | 2 | CONTINUOUS | 0.25 |
| `E-PANEL` | tủ / bảng điện | 6 | CONTINUOUS | 0.35 |
| `E-TRAY` | máng / thang cáp | 4 | CONTINUOUS | 0.35 |
| `E-TEXT` | ghi chú điện | 7 | CONTINUOUS | 0.18 |
| `P-SUPL` | ống cấp nước | 5 (xanh dương) | CONTINUOUS | 0.35 |
| `P-HOT` | ống nước nóng | 1 | DASHED | 0.35 |
| `P-DRAIN` | ống thoát nước | 3 (xanh lá) | DASHED | 0.35 |
| `P-VENT` | ống thông hơi | 8 | HIDDEN | 0.25 |
| `P-FIXT` | thiết bị vệ sinh, van, phễu thu | 7 | CONTINUOUS | 0.25 |
| `P-TEXT` | ghi chú cấp thoát nước | 7 | CONTINUOUS | 0.18 |

### Chữ và kích thước theo tỷ lệ in

> Khung mặc định, **chưa phải chuẩn công ty**: sửa số theo chuẩn của cậu, giữ nguyên tiêu đề mục, cột `Trên giấy` và dòng `Chữ kích thước` để plugin đọc được.

Chiều cao **trên giấy** cố định; chiều cao **trong model** = chiều cao giấy × mẫu số tỷ lệ in. Chữ không ghi chiều cao thì công cụ vẽ lấy dòng "Ghi chú tuyến".

| Loại | Trên giấy | 1:50 | 1:100 | 1:200 |
| --- | --- | --- | --- | --- |
| Tiêu đề (tên bản vẽ, tên hệ thống) | 5.0 mm | 250 | 500 | 1000 |
| Ghi chú tuyến (đường kính ống, loại dây, độ dốc) | 2.5 mm | 125 | 250 | 500 |
| Tên mạch, nhãn thiết bị (attribute `KY_HIEU`) | 2.0 mm | 100 | 200 | 400 |
| Bảng thiết bị | 2.5 mm | 125 | 250 | 500 |
| Chữ kích thước | 2.5 mm | dim style scale 50 | scale 100 | scale 200 |

Dim style `ME-100` (thay số 100 theo tỷ lệ): `create_dim_style` với `{"name": "ME-100", "scale": 100, "text_height": 2.5, "arrow": "closed_filled", "arrow_size": 2, "decimals": 0}`.

## 3. Nguyên tắc đi tuyến

- Tuyến ống / dây đi **song song tường**, cách mặt trong tường: dây điện âm tường 50, ống cấp nước 100, ống thoát 150, máng cáp 300 (tính tới tim tuyến). Ưu tiên `offset_entity` từ nét tường trong (đúng khoảng cách, luôn song song), rồi `trim_entities` / `extend_entities` hai đầu tới tuyến hoặc thiết bị cần nối. Chỉ tự tính tọa độ khi không có nét tường để bám.
- Rẽ góc 90°; tránh cắt chéo phòng. Hai tuyến song song cách nhau tối thiểu 100.
- Ống thoát nước có độ dốc: ghi "i = 2%" và mũi tên chiều dốc cạnh tuyến.
- Đường dây từ công tắc tới đèn: polyline, có thể bo cung nhẹ (bulge 0.2) cho dễ đọc.
- **Đầu tuyến phải chạm thiết bị:** đỉnh đầu / cuối của dây, ống lấy đúng **điểm chèn** của block thiết bị (tọa độ trong `positions` đã dùng, hoặc đọc lại bằng `get_entity`), không ước lượng. Ống nhánh nối vào ống chính phải có đỉnh nằm đúng trên ống chính.

## 4. Ký hiệu thiết bị (block)

| Block | Hình vẽ (gốc block tại tâm) | Layer chèn |
| --- | --- | --- |
| `E-DEN` | đèn: vòng tròn R150 + hai đường chéo dài 300 | `E-LIGHT` |
| `E-DEN-ONG` | đèn tuýp: hình chữ nhật 1200x100 | `E-LIGHT` |
| `E-OCAM` | ổ cắm: nửa vòng tròn R120 + đoạn thẳng 240 | `E-POWER` |
| `E-CTAC` | công tắc: vòng tròn R60 (tô SOLID) + đoạn chéo 200 | `E-SWITCH` |
| `E-TU` | tủ điện: chữ nhật 600x200, hatch ANSI31 scale 5 | `E-PANEL` |
| `P-VAN` | van: hai tam giác đối đỉnh 200x150 | `P-FIXT` |
| `P-PTSAN` | phễu thu sàn: vòng tròn R100 + chữ thập | `P-FIXT` |

Mỗi block có attribute `KY_HIEU` (cao theo dòng "Tên mạch, nhãn thiết bị" của bảng chữ mục 2: 200 ở 1:100; invisible = false) nếu cần đánh số (ví dụ "Đ1", "OC2"). Vẽ hình bằng `batch_execute`, rồi `define_block` với `base_point` ở tâm; chèn hàng loạt bằng `insert_block` với `positions`.

## 5. Ghi chú

- Đường kính ống: `add_mleader` chữ "D110", "D90 i=2%", "PPR D25", cao theo dòng "Ghi chú tuyến" của bảng chữ mục 2 (250 ở 1:100), layer `P-TEXT`, mũi tên chạm tuyến ống.
- Dây điện: `add_mleader` "CV 2x2.5mm² + E2.5 - PVC D20", layer `E-TEXT`.
- Tên mạch cạnh đèn/ổ cắm: `add_text` cao theo dòng "Tên mạch, nhãn thiết bị" (200 ở 1:100), ví dụ "L1", "P2".
- Bảng thiết bị: `add_table` (chữ theo dòng "Bảng thiết bị", tiêu đề bảng theo dòng "Tiêu đề") cột [STT, Ký hiệu, Tên thiết bị, Đơn vị, Số lượng]; đếm số lượng bằng `count_entities` với `types: ["INSERT"]` và lọc layer.

## 6. Ví dụ ngắn: 4 đèn trong phòng 4x6 m (trục [0,0]–[4000,6000])

Sau quy trình chuẩn bị và có block `E-DEN`:

```json
{"tool": "insert_block", "params": {"name": "E-DEN", "layer": "E-LIGHT", "positions": [[1000,1500],[3000,1500],[1000,4500],[3000,4500]]}}
```

Rồi nối dây bằng một `batch_execute` các `draw_polyline` trên `E-LIGHT`, mỗi tuyến đi qua đúng các điểm chèn [1000,1500] → [3000,1500] → [3000,4500] → [1000,4500]; ghi `add_mleader` loại dây. Sau đó làm đủ mục 7 rồi báo cáo theo mục 9.

## 7. Kiểm tra trước khi báo xong (bắt buộc, mỗi lượt có vẽ hoặc sửa)

Ngưỡng khe hở: 10 mm

Kiểm bằng **số đo của công cụ**, không chỉ nhìn ảnh. Plugin bắt buộc bước này: lượt có vẽ / sửa mà chưa
`verify_drawing` thì chưa được báo xong.

1. **`verify_drawing`** (không cần `handles`), truyền danh mục ở mục 1 làm `expect`, ví dụ
   `{"expect": {"E-LIGHT": 5, "E-SWITCH": 1, "E-TEXT": 1}}`. Công cụ đo đối tượng của lượt, lỗi an toàn tự sửa (nối khe hở ≤ ngưỡng, đóng polyline,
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
   - Khoảng cách tuyến tới mặt trong tường đúng mục 3 (`measure_distance`); hai tuyến song song cách nhau ≥ 100; ống
     thoát có ghi độ dốc.
   - Không có đối tượng mới nào trên layer `A-*` (không sửa nền kiến trúc); số trong bảng thiết bị (nếu có) khớp
     `count_entities` với `types: ["INSERT"]`.
4. **Nhìn lại:** `capture_view` với các handle vừa vẽ.

Tối đa **2 vòng** sửa; vẫn còn lỗi thì không nói "xong", mà liệt kê từng lỗi còn lại (handle, lỗi gì, vị trí) để
người dùng quyết.

## 8. Lỗi hay gặp (tránh từ đầu)

- Dây / ống dừng cách thiết bị vài mm vì tọa độ ước lượng → đầu tuyến bắt điểm chèn block `{"snap": "ins", "of": <handle block>}`.
- Tuyến tự tính tọa độ không song song tường → `offset_entity` từ nét tường.
- Chèn block thiết bị lên layer `0` hoặc layer của block → luôn ghi `layer` khi `insert_block`.
- Vẽ đè hoặc sửa nhầm đối tượng kiến trúc `A-*` → chỉ đọc nền kiến trúc.
- Đếm thiết bị bằng mắt rồi ghi vào bảng → đếm bằng `count_entities`.
- Chạy lại cả batch khi một lệnh lỗi → thiết bị bị chèn hai lần; chỉ chạy lại các lệnh lỗi.

## 9. Báo cáo cuối lượt

> Đã vẽ: 4 đèn, 1 tuyến dây, 1 ghi chú (E-LIGHT 5, E-TEXT 1) — đúng danh mục.
> Tự kiểm: layer ✓ · điểm khớp ✓ · hình học ✓ · chữ ✓ · thiếu/thừa ✓.
> Gõ U một lần để hoàn tác cả lượt.

Có lỗi chưa sửa được thì thay ✓ bằng ✗ và ghi rõ lỗi ngay bên dưới.
