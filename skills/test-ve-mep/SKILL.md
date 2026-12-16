---
name: test-ve-mep
description: Kiểm tra lại (test lại) một việc vẽ điện nước (MEP) đã báo xong trước đó, đối chiếu với chuẩn của skill ve-mep - layer E-* / P-*, khoảng cách tuyến tới tường, đầu tuyến chạm thiết bị, chữ và ghi chú theo tỷ lệ in, không đụng nền kiến trúc A-*. Dùng khi người dùng nói "test lại bản vẽ điện nước", "kiểm tra lại MEP vừa làm", "rà lại theo chuẩn MEP", "check lại tuyến dây/ống" - sau khi task đã xong, không phải lúc đang vẽ. Chỉ đọc, không sửa.
---

# Test lại bản vẽ điện nước (theo chuẩn `ve-mep`)

Dùng khi người dùng muốn **kiểm tra lại** một việc vẽ / sửa MEP **đã báo xong trước đó** — không phải lúc đang vẽ
(lúc đó bước Tự kiểm của `ve-mep` đã tự chạy rồi). Chỉ đọc, không sửa, không purge, không lưu file. Tìm thấy lỗi thì
hỏi người dùng trước khi sửa; sửa bằng các lệnh vẽ bình thường, không phải việc của skill này.

## Điều kiện

Cần skill `ve-mep` **đang bật cùng đoạn chat** (xem danh sách ✦ Skill, bấm + nếu chưa) — các mã `LAYER_UNKNOWN` /
`TEXT_HEIGHT` / `DIM_STYLE` của `verify_drawing` chỉ áp dụng khi skill đó có mặt. Thiếu thì báo rõ và dừng lại,
không tự ý bật hộ.

## Bước 1: Xác định phạm vi test

- Người dùng chỉ rõ (quét chọn, nói "khu vực vừa vẽ", đưa handle) → dùng đúng phạm vi đó.
- Không chỉ rõ: xem báo cáo cuối lượt gần nhất (số đối tượng, layer) để khoanh vùng bằng `list_entities`
  (`layers: ["E-*", "P-*"]`, hoặc `window` quanh khu vực đó); không có gì để khoanh vùng thì hỏi lại một câu ngắn.
- Gom handle vào một danh sách; quá khoảng 500 đối tượng thì hỏi lại có chắc muốn test hết không (dễ tốn token).

## Bước 2: Đo bằng `verify_drawing`

- Gọi `verify_drawing` với `handles` là danh sách đã gom (bắt buộc truyền `handles`: không truyền thì công cụ chỉ
  kiểm lượt hiện tại, không phải việc cũ). Đối tượng có `handles` tường minh **không bao giờ bị tự sửa**.
- Đọc hết các mã liên quan: `GAP` / `OVERSHOOT` / `OPEN_POLY` (đầu tuyến hở), `LAYER_0` / `LAYER_UNKNOWN`,
  `PROP_OVERRIDE`, `TEXT_HEIGHT`, `TEXT_OVERLAP`, `DIM_STYLE`, `ZERO_LEN` / `DUPLICATE` / `OVERLAP`, `STRAY`.

## Bước 3: Kiểm phần máy không đo hết trong `verify_drawing` (đối chiếu mục 2–5 của `ve-mep`)

- `measure_distance` khoảng cách tuyến tới mặt trong tường đúng mục 3 của `ve-mep` (dây điện 50, ống cấp 100, ống
  thoát 150, máng cáp 300, trừ khi người dùng đã đổi thông số trong đoạn chat); hai tuyến song song cách nhau ≥ 100.
- `get_entity` đầu / cuối mỗi tuyến, so với điểm chèn (`positions` đã dùng) của block thiết bị gần nhất — phải
  trùng, không hở.
- `find_text` ghi chú đường kính ống / tiết diện dây đúng mẫu ("D110", "CV 2x2.5mm² + E2.5 - PVC D20"...); ống thoát
  có ghi "i = 2%".
- `count_entities` (`types: ["INSERT"]`, lọc layer) so với bảng thiết bị nếu người dùng đã yêu cầu lập bảng.
- `list_entities` (`layers: ["A-*"]`, `window` quanh khu vực test) — không có gì mới nằm trên layer kiến trúc, MEP
  không được sửa nền kiến trúc.
- `capture_view` phạm vi test — nhìn lỗi máy không đo được: tuyến cắt chéo phòng, thiết bị chèn lệch vị trí, thiếu
  mũi tên độ dốc ống thoát.

## Bước 4: Báo cáo về khung chat (bắt buộc)

Test xong phải gửi báo cáo ngay trong khung chat, kể cả khi không có lỗi. Báo cáo gồm:

1. **Các phần đã test** — phạm vi (khu vực, layer, số đối tượng) và từng hạng mục ở bước 2 và bước 3: đã kiểm, hay
   không kiểm được kèm lý do (ví dụ: không có cửa trong phạm vi, chưa lập bảng). Không bỏ sót hạng mục nào.
2. **Đạt** — các hạng mục không có lỗi.
3. **Lỗi cần sửa** — mã lỗi, handle, vị trí, cách sửa gợi ý (tra bảng mục "Kiểm tra trước khi báo xong" của `ve-mep`).
4. **Cần người xem** — nhận xét từ `capture_view` mà máy không đo được.

Hỏi người dùng có muốn Claude sửa ngay không (từng lỗi, hoặc "sửa hết"); chưa được đồng ý thì không tự sửa gì. Kết
thúc bằng một dòng tổng: "Đã test N đối tượng: X đạt · Y lỗi · Z cần xem thêm."
