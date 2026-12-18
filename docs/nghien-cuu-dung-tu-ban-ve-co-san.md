# Nghiên cứu: dựng bản vẽ mới dựa trên file CAD có sẵn trong thư mục làm việc

Trạng thái (18/12/2026): **NGHIÊN CỨU, CHƯA CODE.** Thread Thư mục làm việc soạn theo câu hỏi của chủ dự án. Con số giờ làm
là ước thô.

Câu hỏi: thư mục làm việc có sẵn file CAD (vd. bản vẽ hạ tầng). Có cách nào để Claude dựa vào cấu trúc thiết kế của file đó
(tọa độ, lưới trục, tim đường, lô đất, cao độ, layer…) để dựng bản vẽ tiếp theo (MEP, kết cấu) không?

## 1. Trả lời ngắn

**Có, và làm được một phần ngay hôm nay** (cách A, không cần code). Để Claude "đọc" được file CAD trong thư mục mà không phải
mở nó lên, cần làm thêm. Có hai mức: mức B (~1,5 ngày làm) và mức C (~1 ngày nữa).

Giới hạn quan trọng nhất: **file hạ tầng làm bằng Civil 3D** (tuyến, mặt phẳng, mặt cắt, mạng ống) chứa đối tượng riêng
của Civil 3D. Plugin chạy trên AutoCAD thường chỉ thấy các đối tượng này dưới dạng proxy, không đọc được hình học.
Phải xuất sang AutoCAD thường trước (trong Civil 3D: *Export → Export Drawing to AutoCAD*). Cần biết file thật của cậu
làm bằng gì trước khi chọn hướng.

## 2. Plugin hiện làm được gì với file CAD khác

| Đã có | Dùng được cho việc này | Thiếu |
| --- | --- | --- |
| Đọc bản vẽ **đang mở**: `get_drawing_info`, `list_layers`, `list_entities` (tối đa 2000 đối tượng mỗi lần, có lọc theo layer / loại / vùng), `get_entity`, `get_snap_points`, `capture_view` (ảnh) | Đọc chính xác tọa độ, layer, chữ (tên trục, tên đường, cao độ ghi chữ) của file đang mở | Chỉ đọc file đang mở |
| `attach_xref` / `list_xrefs` / `reload_xref` / `bind_xref` | Gắn file hạ tầng làm nền (xref overlay) vào file MEP | Cần đường dẫn đầy đủ khách tự nêu; **đọc / bắt điểm không vào được bên trong xref** (chỉ thấy khối xref); Claude chỉ "nhìn" được qua `capture_view` |
| `import_file` kind `drawing`: chèn DWG / DXF thành block (explode được) | Lấy hình học sang file mới để đọc chính xác | Chép cả file vào bản vẽ mới (nặng, lẫn với đối tượng mới) |
| Thư mục làm việc: `folder_list` / `folder_read` / `folder_search` | Thấy file `.dwg` có trong thư mục (loại "other") | **Chưa đọc được nội dung DWG / DXF** |
| Skill mẫu `ve-ha-tang`, `ve-mep`, `ve-kien-truc`, `kiem-tra-cau-truc-ban-ve` | Bảng layer, chiều cao chữ theo tỷ lệ in, quy cách vẽ | Chưa có quy tắc "dựng MEP / kết cấu từ nền hạ tầng" |

## 3. Các cách

### A. Làm ngay, không cần code (khuyên dùng để thử trước)
1. Mở file hạ tầng, **Lưu thành** file mới (vd. `MEP-tang1.dwg`), rồi mở file mới.
2. Nhờ Claude: *"Khóa và làm mờ (màu 8) các layer hạ tầng, tạo layer MEP theo skill ve-mep, đọc tim đường / lô đất / cao độ
   rồi vẽ tuyến cấp nước dọc vỉa hè cách mép đường 1,5 m"*.
3. Claude đọc chính xác mọi đối tượng (vì file đang mở) và bắt điểm vào hình học hạ tầng. Tự kiểm vẫn chạy như thường.
4. Xong thì xóa / tách các layer hạ tầng, hoặc giữ làm nền tùy công ty.

Ưu điểm: dùng được ngay trên bản hiện tại, chính xác nhất. Nhược: file mới mang cả dữ liệu hạ tầng (nặng). Khi file hạ
tầng cập nhật thì không tự theo (khác xref).

Biến thể A2: mở file MEP mới, tự gắn file hạ tầng bằng lệnh XREF của AutoCAD, rồi để Claude nhìn bằng `capture_view`. Cách
này chỉ đủ cho bố trí sơ bộ, **không bắt điểm chính xác** vào hạ tầng.

### B. Đọc file CAD trong thư mục làm việc (code, ~1,5 ngày làm + 1–2 lần CI)
1. `folder_list` hiện `.dwg` / `.dxf` là loại `cad`.
2. Tool mới **`folder_cad_summary`** (chỉ đọc). Plugin mở file ở chế độ đọc trong nền (database phụ, `ReadDwgFile` chế độ
   chỉ đọc, giống cách `import_file` đang làm), không mở lên màn hình, không ghi gì. Tool trả bản tóm tắt gọn:
   - đơn vị, phạm vi tọa độ, hệ tọa độ (nếu có)
   - layer kèm số đối tượng
   - block hay dùng (hố ga, cột đèn, trụ cứu hỏa…)
   - chữ quan trọng (tên trục, tên đường, cao độ)
   - các đường dài nhất theo layer (tim đường, mép đường, ranh lô)
   - đối tượng Civil 3D / proxy đếm riêng, báo "không đọc được"
3. Tool **`folder_cad_entities`**: liệt kê đối tượng của file đó theo layer / vùng (giống `list_entities`, có giới hạn), để
   Claude lấy tọa độ chính xác **mà không chép vào bản vẽ**.
4. Vẫn đủ các lớp bảo vệ của thư mục làm việc: trong phạm vi đã tick, ≤ 20 MB (DWG hạ tầng thường lớn hơn, có thể cần
   nâng riêng cho DWG, vd. 100 MB), đếm vào số lần đọc mỗi lượt, cổng tắt thì từ chối, log chỉ ghi tên file.

Kết quả: khách gắn thư mục có file hạ tầng, mở bản vẽ MEP trống, nói *"dựng tuyến thoát nước theo file HaTang.dwg"*. Claude tự
đọc file nền, lấy tọa độ tim đường / cao độ rồi vẽ vào bản vẽ đang mở, cùng hệ tọa độ.

### C. Làm nền tham chiếu đúng chuẩn (code, thêm ~1 ngày, nên đi sau B)
1. `attach_xref` nhận file **trong thư mục làm việc** (đường dẫn tương đối, kiểm như `folder_read`), gắn overlay tại gốc
   0,0 để trùng tọa độ. Layer nền tự khóa và làm mờ.
2. Đọc và bắt điểm **vào bên trong xref**: `list_entities` / `get_snap_points` có thêm tùy chọn `xref`, đổi tọa độ theo điểm
   chèn. Claude vẽ MEP bám chính xác vào hạ tầng, file MEP vẫn nhẹ, hạ tầng cập nhật thì nạp lại là theo.
3. Tự kiểm thêm một mục: đối tượng mới không nằm trên layer xref, không bind nhầm xref.

### D. Skill "dựng từ nền" (song song, không cần code plugin)
Claude không tự có kiến thức thiết kế MEP / kết cấu đủ tin cậy để quyết thông số. Cần một skill (bộ quy tắc của công ty)
nêu rõ:
- dựa vào layer nào của nền (vd. `C-ROAD-CL` là tim đường)
- khoảng cách bố trí (ống cấp nước cách mép vỉa 1,5 m; hố ga cách nhau ≤ 40 m)
- kích thước mặc định, layer đích, ký hiệu
- câu hỏi thông số Claude phải hỏi trước khi vẽ

Có thể viết từ skill `ve-mep` / `ve-ha-tang` sẵn có, hoặc nhờ thread Nghiên cứu Skill soạn. Thiếu skill này thì Claude chỉ
dựng được theo chỉ dẫn cụ thể trong từng tin nhắn.

## 4. Rủi ro và giới hạn
- **Civil 3D:** đối tượng tuyến / mặt phẳng / mạng ống chỉ thấy dạng proxy. Cần xuất sang AutoCAD thường, hoặc chỉ dùng
  phần nét thường (mép đường, chữ, block).
- **File lớn:** DWG hạ tầng có thể hàng trăm nghìn đối tượng. Tool phải tóm tắt và lọc theo vùng / layer, không đổ hết cho
  Claude (token). Đọc file lớn trong nền mất vài giây đến vài chục giây.
- **Tọa độ lớn (VN-2000):** giữ nguyên tọa độ thật, không dời gốc, để file MEP trùng với hạ tầng. Plugin đã xử lý tọa độ
  lớn khi vẽ, nhưng cần thử với file thật.
- **Đơn vị:** file hạ tầng hay dùng mét, file MEP / kiến trúc dùng mm. Tool phải báo đơn vị và đổi tỷ lệ khi gắn / đọc, nếu
  không sẽ lệch 1000 lần.
- **Chỉ dẫn độc trong file:** chữ trong DWG cũng là dữ liệu, gắn nhãn như `folder_read`.
- **Chỉ đọc:** file nền không bao giờ bị ghi. Database phụ mở chỉ đọc; xref overlay không sửa file nguồn; không bind xref
  nếu khách không yêu cầu.

## 5. Đề xuất
1. **Thử cách A ngay** với một file hạ tầng thật của cậu (khoảng 20 phút), để biết file làm bằng AutoCAD thường hay Civil
   3D, đơn vị gì, tọa độ gì, layer nào chứa tim đường / lô.
2. Nếu A dùng được nhưng muốn khỏi "Lưu thành" và đọc file nằm trong thư mục: làm **B** (thread này, sau khi tính năng
   Thư mục làm việc ra bản thử và thử thật xong, để không chồng rủi ro).
3. **C** khi cần file MEP nhẹ và theo được nền cập nhật. **D** (skill) song song với B / C, giao thread Nghiên cứu Skill.

Chi phí token khi khách dùng (ước thô, chưa đo): tóm tắt một file ~2–4k token; mỗi lần liệt kê đối tượng theo vùng
~3–8k; ảnh `capture_view` ~1–1,6k.
