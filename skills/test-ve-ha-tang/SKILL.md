---
name: test-ve-ha-tang
description: Kiểm tra lại (test lại) một việc vẽ hạ tầng / quy hoạch đã báo xong trước đó, đối chiếu với chuẩn của skill ve-ha-tang - layer C-*, tim tuyến và mặt cắt đường, lý trình, cao độ, tọa độ mốc và bảng tọa độ, chữ theo tỷ lệ in. Dùng khi người dùng nói "test lại bản vẽ hạ tầng", "kiểm tra lại tuyến vừa vẽ", "rà lại theo chuẩn hạ tầng", "check lại lý trình / tọa độ" - sau khi task đã xong, không phải lúc đang vẽ. Chỉ đọc, không sửa.
---

# Test lại bản vẽ hạ tầng (theo chuẩn `ve-ha-tang`)

Dùng khi người dùng muốn **kiểm tra lại** một việc vẽ / sửa hạ tầng **đã báo xong trước đó** — không phải lúc đang
vẽ (lúc đó bước Tự kiểm của `ve-ha-tang` đã tự chạy rồi). Chỉ đọc, không sửa, không purge, không lưu file. Tìm thấy
lỗi thì hỏi người dùng trước khi sửa; sửa bằng các lệnh vẽ bình thường, không phải việc của skill này.

## Điều kiện

Cần skill `ve-ha-tang` **đang bật cùng đoạn chat** (xem danh sách ✦ Skill, bấm + nếu chưa) — các mã `LAYER_UNKNOWN` /
`TEXT_HEIGHT` / `DIM_STYLE` của `verify_drawing` chỉ áp dụng khi skill đó có mặt. Thiếu thì báo rõ và dừng lại,
không tự ý bật hộ.

## Bước 1: Xác định phạm vi test

- Người dùng chỉ rõ (quét chọn, nói "tuyến vừa vẽ", đưa handle) → dùng đúng phạm vi đó.
- Không chỉ rõ: xem báo cáo cuối lượt gần nhất (số đối tượng, layer) để khoanh vùng bằng `list_entities`
  (`layers: ["C-*"]`, hoặc `window` quanh khu vực đó); không có gì để khoanh vùng thì hỏi lại một câu ngắn.
- Gom handle vào một danh sách; quá khoảng 500 đối tượng thì hỏi lại có chắc muốn test hết không (dễ tốn token).
- Hỏi (nếu đoạn chat chưa có): gốc tọa độ cục bộ X0 / Y0 và mặt cắt đường đã chốt, để có số đối chiếu ở bước 3.

## Bước 2: Đo bằng `verify_drawing`

- Gọi `verify_drawing` với `handles` là danh sách đã gom (bắt buộc truyền `handles`: không truyền thì công cụ chỉ
  kiểm lượt hiện tại, không phải việc cũ). Đối tượng có `handles` tường minh **không bao giờ bị tự sửa**.
- Đọc hết các mã liên quan: `GAP` / `OVERSHOOT` / `OPEN_POLY` (mép đường, bó vỉa, cống không nối), `LAYER_0` /
  `LAYER_UNKNOWN`, `PROP_OVERRIDE`, `TEXT_HEIGHT`, `TEXT_OVERLAP`, `DIM_STYLE`, `ZERO_LEN` / `DUPLICATE` / `OVERLAP`,
  `STRAY` (thường là điểm quên trừ gốc hoặc quên đổi trục).

## Bước 3: Kiểm phần máy không đo hết trong `verify_drawing` (đối chiếu mục 3–6 của `ve-ha-tang`)

- **Tim tuyến:** `list_entities` (`layers: ["C-ROAD-CL"]`) — mỗi tuyến là **một** polyline liền, không đứt đoạn.
- **Mặt cắt:** `measure_distance` từ tim tới mép đường, bó vỉa, mép vỉa hè đúng mặt cắt đã chốt (mặc định mặt đường
  7.5 m: mép đường cách tim 3750, trừ khi người dùng đã đổi).
- **Lý trình:** `get_entity` vài vạch lý trình — trung điểm nằm đúng trên tim tuyến, vạch vuông góc tim; chiều dài tim
  tuyến (`length` của `list_entities`) khớp lý trình cuối; `find_text` "Km" — định dạng `Km0+125.50`, 2 chữ số thập phân.
- **Cao độ:** `find_text` "+" / "-" trên layer `C-LEVEL` — định dạng `+12.350`, 3 chữ số thập phân.
- **Tọa độ:** `get_entity` vài mốc (đầu, cuối, một điểm giữa) — tâm vòng mốc đúng tọa độ đã đổi trục (x_cad = Y,
  y_cad = X), ×1000, trừ gốc; `measure_distance` giữa hai mốc = khoảng cách tính từ tọa độ gốc (sai lệch < 1 mm).
- **Bảng tọa độ:** `count_entities` (`layers: ["C-COORD"]`, `types: ["CIRCLE"]`) = số dòng mốc trong bảng; giá trị
  trong bảng là VN-2000 gốc, không đổi trục.
- `capture_view` phạm vi test — nhìn lỗi máy không đo được: đường cong ngược chiều, tuyến xoay 90°, đối tượng văng
  xa, chữ lý trình không song song vạch.

## Bước 4: Báo cáo về khung chat (bắt buộc)

Test xong phải gửi báo cáo ngay trong khung chat, kể cả khi không có lỗi. Báo cáo gồm:

1. **Các phần đã test** — phạm vi (khu vực, layer, số đối tượng) và từng hạng mục ở bước 2 và bước 3: đã kiểm, hay
   không kiểm được kèm lý do (ví dụ: không có cửa trong phạm vi, chưa lập bảng). Không bỏ sót hạng mục nào.
2. **Đạt** — các hạng mục không có lỗi.
3. **Lỗi cần sửa** — mã lỗi, handle, vị trí, cách sửa gợi ý (tra bảng mục "Kiểm tra trước khi báo xong" của `ve-ha-tang`).
4. **Cần người xem** — nhận xét từ `capture_view` mà máy không đo được.

Hỏi người dùng có muốn Claude sửa ngay không (từng lỗi, hoặc "sửa hết"); chưa được đồng ý thì không tự sửa gì. Kết
thúc bằng một dòng tổng: "Đã test N đối tượng: X đạt · Y lỗi · Z cần xem thêm."
