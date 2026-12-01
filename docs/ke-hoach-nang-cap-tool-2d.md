# Kế hoạch: nâng cấp tool vẽ 2D (10 mục)

Thread "Tự kiểm trước khi báo xong" (gói "Công cụ vẽ & tự kiểm"), 29/11/2026. Yêu cầu của chủ dự án qua thread QnA,
luồng chính chuyển. Không làm 3D. Chủ dự án đã duyệt (mục 7); đang làm theo đợt ở mục 4.

Nền: `main` @77713d4 có 92 tool, danh sách tool gửi Claude mỗi lượt khoảng 117 nghìn ký tự (~30 nghìn token, có
cache).

## 1. Nguyên tắc

- **Không làm phình danh sách tool.** Tool gần nhau gộp bằng tham số `kind`. Việc chỉ là thêm lựa chọn cho tool có sẵn
  thì thêm tham số, không tạo tool mới.
- **Giữ nguyên tool cũ:** tham số cũ, macro và mẫu lệnh đã lưu chạy như trước.
- **Mọi tool mới dùng được trong `batch_execute`**, nhận bắt điểm (`{"snap": ...}`), và đi qua áp chuẩn layer /
  `verify_drawing` như tool vẽ hiện có.
- **Phần tính toán thuần** viết ở `Core/` để test trên Linux (tường, lưới trục, đánh số, chia đều, overkill, align,
  đọc CSV). Phần gọi AutoCAD chỉ build được trên CI; chạy thật phải thử trên AutoCAD (checklist).

## 2. Từng mục: làm bằng tool nào

| # | Mục | Cách làm | Tool |
| --- | --- | --- | --- |
| 1 | stretch, break, lengthen, align | **1 tool mới** `edit_geometry`, `kind`: `stretch` (cửa sổ crossing + dời: chỉ đỉnh nằm trong cửa sổ đi theo), `break` (tại 1 điểm hoặc bỏ đoạn giữa 2 điểm), `lengthen` (`delta` / `total` / `percent` ở đầu gần điểm chọn), `align` (1–2 cặp điểm nguồn → đích, tùy chọn co giãn) | mới |
| 1 | matchprop | `match_properties`: chép layer, màu, nét, lineweight, tỷ lệ nét; chữ thì cả style / chiều cao; dim thì dim style | mới |
| 1 | draw order | `set_draw_order`, `kind`: `front` / `back` / `above` / `below` (so với một đối tượng) | mới |
| 1 | overkill | `overkill_entities`: xóa bản trùng, gộp đoạn thẳng trùng phương chồng lên nhau, xóa đoạn dài 0. Dùng lại luật `DUPLICATE` / `ZERO_LEN` của `verify_drawing` | mới |
| 2 | Hatch bằng điểm bên trong | `draw_hatch` thêm `inside_points: [[x, y], ...]`. Plugin tự tìm biên như HATCH pick point (`Editor.TraceBoundary`, có đảo bên trong). Tùy chọn `keep_boundary` để giữ lại polyline biên | thêm tham số |
| 3 | Tường đôi nét | `draw_wall`: đường tim (điểm hoặc handle polyline), `thickness`, `justify` (tim / trái / phải), nhiều đoạn một lần. Plugin tự xử lý giao chữ T / L / chữ thập bằng cách hợp vùng (`Region` union) rồi trả về nét tường sạch | mới |
| 3 | Lưới trục có bong bóng | `draw_grid`: bước trục theo X / Y, ký hiệu `1, 2, 3…` / `A, B, C…`, đầu bong bóng (một / hai đầu), đường kính, layer trục / ký hiệu theo skill | mới |
| 4 | Chọn mạnh hơn | Đã có: lọc `window` / `crossing` / màu / layer / loại (`list_entities`, `count_entities`); giao điểm (`get_snap_points`, snap `int`). **Thêm** vào bộ lọc chung: `block` (tên block, có `*`), `text_contains` | thêm tham số |
| 5 | Undo nhiều bước | `undo_last_turn` thêm `turns: N`: hoàn tác N lượt chat gần nhất, mỗi lượt vẫn là một lần U. Từ chối khi giữa các lượt người dùng đã sửa tay (như nút Hoàn tác lượt này) | thêm tham số |
| 6 | Dim độ dài cung, center mark | **1 tool mới** `add_annotation_extra`, `kind`: `arc_length`, `center_mark` (dấu tâm, có hoặc không đường tâm), `area_field` (MText chứa field diện tích của một polyline / hatch, tự cập nhật khi sửa hình, đơn vị m²), `numbering` (đánh số tự động: tại các điểm, hoặc tâm các polyline kín như phòng / cột, có tiền tố, số bắt đầu, bước) | mới |
| 6 | Dung sai | Tham số `tolerance: {"upper", "lower"}` cho các `add_dim_*` (dung sai ±). Khung dung sai hình học (FCF) không làm | thêm tham số |
| 7 | Divide / measure | `divide_curve`, `kind`: `divide` (chia N phần) / `measure` (mỗi đoạn dài L). Đặt điểm hoặc block, block xoay theo đường | mới |
| 8 | Group, region | **1 tool mới** `combine_entities`, `kind`: `group` / `ungroup` / `region` (tạo region từ biên kín) / `union` / `subtract` / `intersect`. Trả diện tích sau khi cộng / trừ | mới |
| 9 | Nhập dữ liệu | **1 tool mới** `import_file`, `kind`: `points` (file `.csv` / `.xlsx`: cột X, Y, (Z), (tên), vẽ điểm / polyline / block, đổi trục và trừ gốc như skill hạ tầng), `image` (chèn ảnh raster, giữ tỷ lệ), `drawing` (ghép `.dwg` / `.dxf` khác: chèn dạng block hoặc nổ ra). Bảng Excel dán vào khung chat vẫn dùng được như hiện nay | mới |
| 10 | verify_drawing kiểm thêm | Đã có: `OPEN_POLY` (polyline gần khép), `DUPLICATE` (nét trùng y hệt). **Thêm 2 mã:** `OVERLAP` (hai đoạn thẳng trùng phương chồng một phần) và `NONZERO_Z` (đối tượng của lượt có Z / elevation khác 0) → 16 mã | thêm mã |

**Tổng:** 10 tool mới (92 → 102) và 6 chỗ thêm tham số.

## 3. Token tăng thêm mỗi lượt

| | Ký tự | Token (ước tính) |
| --- | --- | --- |
| Hiện nay (92 tool) | ~117 000 | ~30 000 |
| 10 tool mới (~1 300 ký tự / tool, mô tả gọn) | +13 000 | +3 300 |
| Tham số thêm cho tool cũ | +2 000 | +500 |
| **Sau nâng cấp** | **~132 000 (+13 %)** | **~34 000** |

Phần này nằm trong prompt cache, nên lượt sau trả khoảng 10 % giá. Nếu làm mỗi lệnh thành một tool riêng (~25 tool)
thì tăng khoảng 28 %. Có test chặn danh sách tool vượt ngưỡng, để lần sau thêm tool không phình âm thầm.

## 4. Chia đợt

| Đợt | Mục | Việc | Công | CI |
| --- | --- | --- | --- | --- |
| 1 | 1, 2, 4, 5 | `edit_geometry`, `match_properties`, `set_draw_order`, `overkill_entities`, hatch bằng điểm, bộ lọc, undo nhiều bước | 3,5–4 ngày | 1–2 lượt |
| 2 | 3 | `draw_wall`, `draw_grid` (phần khó nhất: giao T / L), cập nhật skill kiến trúc dùng 2 tool này | 1,5–2 ngày | 1 lượt |
| 3 | 6, 7, 8, 9 | `add_annotation_extra`, dung sai dim, `divide_curve`, `combine_entities`, `import_file` | 3–3,5 ngày | 1–2 lượt |
| 4 | 10 | `OVERLAP`, `NONZERO_Z`, tài liệu, checklist | 0,5 ngày | 1 lượt |
| | | **Tổng** | **8,5–10 ngày công** | **4–6 lượt (~8 phút / lượt)** |

Mỗi đợt:
- Build đủ net48 / net8 / net10 (xóa `obj` / `bin` giữa các lần).
- Chạy test lõi + trợ lý.
- 1 lượt CI Windows với `release: "false"`.
- Commit, push nhánh.
- Báo cáo về luồng chính.

Không merge `main`, không phát hành.

## 5. Test

- **Lõi (Linux):**
  - Hình tường và giao T / L trên dữ liệu hình học thuần.
  - Thứ tự ký hiệu trục (A…Z, AA…), đánh số.
  - Vị trí chia đều / theo bước trên line / cung / polyline.
  - Ma trận align.
  - Overkill trùng phương.
  - Đọc CSV / XLSX (dấu phẩy thập phân, cột thiếu).
  - 2 mã verify mới.
- **Trợ lý:**
  - Schema từng tool và từng `kind`.
  - Mọi tool mới có handler C#; có nhãn tiếng Việt trong danh sách bước.
  - Test ngưỡng kích thước danh sách tool.
- **Checklist thử thật:** thêm phần J, mỗi tool 1 bước ★ / ○, vì phần gọi AutoCAD không chạy được trên CI.

## 6. Rủi ro

- **Hợp vùng tường** dựa vào `Region` của AutoCAD: chắc tay với tường thẳng. Tường cong làm sau nếu cần.
- **`TraceBoundary`** (hatch bằng điểm) cần vùng kín nhìn thấy được trên màn hình. Không tìm được biên thì báo lỗi rõ
  và gợi ý `boundary_points`.
- **Field diện tích** chỉ tự cập nhật khi AutoCAD regen (`REGEN` / mở lại bản vẽ), như field bình thường.
- **Nhập file:** chỉ đọc file người dùng đưa đường dẫn. Ảnh và DWG ghép vào gắn theo đường dẫn tuyệt đối, nên chuyển
  bản vẽ sang máy khác thì phải mang theo file ảnh.
- **Undo nhiều bước:** chỉ hoàn tác các lượt liền nhau không có sửa tay xen giữa; có sửa tay thì báo người dùng tự gõ U.

## 7. Quyết định của chủ dự án (29/11/2026)

1. "Undo N thao tác" là hoàn tác **N lượt chat** gần nhất. Giữ quy ước một lần U cho mỗi lượt.
2. Làm trên nhánh **`claude/tu-kiem-tra`**, cập nhật theo `main` @77713d4. Không tách nhánh mới.
3. **Đã duyệt** kế hoạch, làm cả 4 đợt theo thứ tự ở mục 4.

## 8. Đã làm

### Đợt 1 (29/11/2026)

- **Tool mới:** `edit_geometry` (`stretch`, `break`, `lengthen`, `align`), `match_properties`, `set_draw_order`,
  `overkill_entities` (`Drawing/EditTools.cs`). Phần tính toán ở `Core/EditRules.cs`.
- **Tham số thêm:**
  - `draw_hatch.inside_points` / `keep_boundary` (`Editor.TraceBoundary`).
  - Bộ lọc chung thêm `blocks` / `text_contains`.
  - `undo_last_turn.turns`: plugin đếm số lượt liền nhau có thể hoàn tác. Lệnh khác hoặc sửa tay đưa về 0; mỗi `U`
    trừ 1.
- **Khác kế hoạch:**
  - `stretch` chỉ nhận `displacement` (bỏ `from` / `to`); `lengthen` dùng `point` làm điểm chọn đầu.
  - `overkill_entities` lọc bằng `handles` hoặc `layers` (+ `types`).
  - Lý do: mỗi tham số điểm thêm khoảng 300 ký tự schema.
- **Kích thước danh sách tool:** 96 tool, 124 689 ký tự (+6,5 % so với `main`). Test `tools2d.test.ts` chặn ở
  135 000 ký tự.
- **Test:** lõi 291/291, trợ lý 205/205, build net48 / net8 / net10 đạt. CI Windows run 46290158181 xanh. Thử thật: checklist
  phần J (J1–J11).

### Đợt 2 (29/11/2026)

- **`draw_wall`** (`Drawing/WallGridTools.cs`, phần tính ở `Core/WallGridRules.cs`):
  - Mỗi tuyến tường thành đường bao có góc vát đúng với mọi góc, giới hạn 4 × độ dày ở góc rất nhọn.
  - Các tuyến chạm đầu nhau (đúng 2 đầu tại một điểm, cùng độ dày) được nối thành một, kể cả thành phòng kín.
  - Mọi đường bao hợp vùng bằng `Region`, nên giao T / X sạch. Kết quả ghép lại thành polyline kín.
  - Chỉ tường thẳng; polyline có đoạn cong bị từ chối.
- **`draw_grid`:**
  - Nhãn 1, 2, 3… / A, B, C… (bỏ I, O, sau Z là AA). Bong bóng ở đầu / cuối / cả hai.
  - Kích thước mặc định theo tỷ lệ in: vòng 8 mm, chữ 3.5 mm, trục vượt 15 mm trên giấy.
  - Layer trục / ký hiệu lấy theo bảng layer của skill (tên có AXIS / GRID / TRUC, và TAG).
- **Skill `ve-kien-truc`** hướng dẫn dùng `draw_wall` / `draw_grid`.
- **Kích thước danh sách tool:** 98 tool, 127 697 ký tự (+9,1 % so với `main`).
- **Test:** lõi 301/301, trợ lý 207/207, build 3 target đạt. Thử thật: checklist J12–J14.

### Đợt 3 (29/11/2026)

- **`add_annotation_extra`** (`Drawing/AnnotateImportTools.cs`):
  - `arc_length`: `ArcDimension`.
  - `center_mark`: dấu chữ thập + đường tâm, bằng line.
  - `area_field`: MText có field `AcObjProp … .Area` đổi ra m². Field lỗi thì ghi số tại thời điểm vẽ và báo
    `field: false`.
  - `numbering`: tâm polyline kín / tâm tròn / điểm chèn block; thứ tự as_given / left_to_right / top_to_bottom.
- **Dung sai:** `tolerance` chỉ cho `add_dim_linear` / `add_dim_aligned`. Kế hoạch là mọi `add_dim_*`; thu hẹp để
  danh sách tool không phình thêm khoảng 1 nghìn ký tự.
- **`divide_curve`:** điểm hoặc block xoay theo đường.
- **`combine_entities`:** group / ungroup / region / union / subtract / intersect.
- **`import_file`:**
  - Bảng tọa độ `.csv` / `.txt` / `.xlsx`, đọc bằng `Core/ImportRules.cs`, không cần thư viện ngoài.
  - Ảnh raster gắn theo đường dẫn.
  - `.dwg` / `.dxf` ghép thành block, hoặc nổ ra.
- **Lược bớt khỏi schema để gọn** (plugin vẫn nhận): `digits` / `size` của ghi chú, `x_column` / `y_column` / `z_column`
  / `name_column` của nhập điểm.
- **Kích thước danh sách tool:** 102 tool, 133 166 ký tự (+13,8 % so với `main`, kế hoạch ước +13 %).
- **Test:** lõi 310/310, trợ lý 211/211, build 3 target đạt. Thử thật: checklist J15–J21.

### Đợt 4 (29/11/2026)

- **`verify_drawing` lên 16 mã:**
  - `OVERLAP`: các đoạn thẳng cùng layer, trùng phương, chồng một phần. Dùng lại luật của `overkill_entities`; bản
    trùng y hệt vẫn là `DUPLICATE`. Gợi ý sửa là gọi `overkill_entities`.
  - `NONZERO_Z`: đối tượng của lượt có Z khác 0, theo extents.
  - Cả 2 mã không tự sửa.
- **"Polyline gần khép mà chưa khép"** đã có từ trước (`OPEN_POLY`, ngưỡng khe hở của skill).
- **3 skill mẫu:** thêm cách sửa 2 mã mới. `skills.test.ts` kiểm cả tên các tool mới khi skill nhắc tới.
- **Tài liệu:** hướng dẫn sử dụng có mục các lệnh mới; checklist J22–J23.
- **Test:** lõi 313/313, trợ lý 211/211, build 3 target đạt. CI Windows: đợt 2 + 3 run 46291625364, đợt 4 run 46292458914,
  đều xanh.
- **Phát hành:** v0.9.9 (29/11/2026), thread Gộp nhánh & phát hành gộp qua `claude/release` → `main` @3ffb990.

### Tổng kết

| | Trước (`main` @77713d4) | Sau |
| --- | --- | --- |
| Số tool | 92 | 102 (+10) |
| Danh sách tool gửi Claude mỗi lượt | 117 036 ký tự | 133 244 ký tự (+13,8 %, ~+4 nghìn token, có cache) |
| Mã `verify_drawing` | 14 | 16 |
| Test lõi / trợ lý | 278 / 198 | 313 / 211 |

Việc còn lại: thử thật trên AutoCAD theo checklist phần J (J1–J23). Phần gọi AutoCAD của các tool mới chưa chạy được
trên CI.
