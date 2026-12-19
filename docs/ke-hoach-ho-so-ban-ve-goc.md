# Kế hoạch: "Hồ sơ bản vẽ gốc" — dựng bản vẽ mới trên nền bản vẽ CAD cũ

> **Đã thay bằng `docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md` (19/12/2026).** File này giữ để đối chiếu.

Trạng thái (18/12/2026): **CHƯA TRIỂN KHAI, chờ chủ dự án duyệt.** Thread Thư mục làm việc soạn. Chưa có dòng code nào;
giờ làm và token là ước thô. Nghiên cứu nền: `docs/nghien-cuu-dung-tu-ban-ve-co-san.md`.

## 1. Chủ dự án muốn gì (đã nói 18/12)
- Lưu bản vẽ cũ vào thư mục làm việc. Claude **đọc file đó như đọc tài liệu**, sinh ra hiểu biết về file: file để làm gì,
  cấu trúc thiết kế, quy chuẩn đang dùng.
- Theo yêu cầu, Claude **vẽ các phần tiếp theo của dự án** (vd. MEP, kết cấu) trên nền file gốc, **sát phạm vi nhất có thể**.
- Quy tắc **tuân thủ hoàn toàn** các tài liệu quy tắc đang áp dụng.
- Mọi file đều vẽ bằng AutoCAD thường (không có đối tượng Civil 3D).

## 2. Thao tác của khách sau khi làm xong
1. Bấm 📁, gắn thư mục có `HaTang.dwg` (và các tài liệu quy tắc nếu có).
2. Gõ *"Đọc file HaTang.dwg"*. Dòng thao tác hiện *"✓ Phân tích bản vẽ — HaTang.dwg"*. File không mở lên màn hình, không bị sửa.
3. Claude trả một thẻ **Hồ sơ bản vẽ gốc** để khách xem và sửa:
   - *File này là gì:* loại bản vẽ, đơn vị, phạm vi tọa độ, tỷ lệ suy ra.
   - *Cấu trúc:* lưới trục, tim đường, ranh, cao độ, block hay dùng và vị trí.
   - *Quy chuẩn rút ra:* bảng layer (tên, màu, nét, dùng cho gì), chiều cao chữ, dim, cách đặt tên.
   - *Chỗ file cũ lệch tài liệu quy tắc* (nếu đoạn chat đã có skill quy tắc).
4. Khách bấm **Dùng làm chuẩn cho đoạn chat** (hoặc **Lưu thành skill** để dùng lại cho dự án).
5. Gõ *"Dựng tuyến cấp nước theo file gốc"*. Claude gắn file gốc làm nền đúng tọa độ, bắt điểm vào nét gốc, vẽ phần mới theo
   hồ sơ + quy chuẩn. Tự kiểm cuối lượt báo cả chỗ vẽ ra ngoài phạm vi nền.

## 3. Thiết kế

### Đợt 1 — Đọc bản vẽ trong thư mục và sinh hồ sơ
- `folder_list` hiện `.dwg` / `.dxf` là loại `cad`.
- Tool mới **`folder_cad_profile`** (chỉ đọc). Plugin mở file bằng database phụ ở chế độ đọc (`ReadDwgFile`
  `OpenForReadAndAllShare` / `DxfIn`, cách `import_file` đang dùng), **không chèn vào bản vẽ, không ghi gì**. Trả về số liệu
  đã tóm tắt, không phải danh sách đối tượng thô:
  - đơn vị (INSUNITS), phạm vi, số đối tượng theo loại
  - bảng layer: màu, linetype, lineweight, số đối tượng, loại đối tượng chủ yếu
  - text style, dim style, các chiều cao chữ đang dùng và số lần
  - block: tên, số lần chèn, attribute
  - chữ tiêu biểu theo layer (tên trục, tên đường, cao độ), có giới hạn
  - các đường dài nhất theo layer, kèm tọa độ đầu / cuối
  - xref của file đó; đối tượng proxy đếm riêng
- Tool **`folder_cad_entities`**: liệt kê đối tượng của file đó theo layer / loại / vùng (dạng của `list_entities`, có giới
  hạn) khi Claude cần tọa độ chính xác.
- Phần tính toán tóm tắt đặt trong `Core/` (không phụ thuộc AutoCAD) để có test lõi. Phần đọc database ở `Drawing/`.
- Giới hạn cỡ file riêng cho DWG / DXF (đề xuất 100 MB, vì 20 MB quá nhỏ với bản vẽ thật). Đếm vào số lần đọc mỗi lượt;
  trong phạm vi đã tick; cổng tắt thì từ chối; log chỉ ghi tên file; kết quả gắn nhãn dữ liệu.
- Đọc file lớn chạy trên luồng chính AutoCAD (API bắt buộc). Có giới hạn thời gian; quá thì trả phần đã đọc, kèm ghi chú.

### Đợt 2 — Hồ sơ thành quy chuẩn được ép bằng máy
- Claude viết hồ sơ thành Markdown theo đúng định dạng bảng layer / bảng chữ mà `DrawingStandard.Parse` đọc được, rồi gọi
  **`propose_skill`** (thẻ nháp skill có sẵn). Khách xem, sửa, bấm thêm. Không làm cơ chế duyệt mới.
- Thêm nút **Dùng làm chuẩn cho đoạn chat** trên thẻ đó: áp chuẩn cho riêng đoạn chat này mà không lưu vào thư viện skill.
- Khi đã có chuẩn: công cụ vẽ từ chối layer ngoài bảng, chữ tự lấy chiều cao × tỷ lệ in, Tự kiểm báo sai (cơ chế có sẵn).
- **Thứ tự ưu tiên khi mâu thuẫn (đề xuất, cần chủ dự án chốt):** tin nhắn của khách → skill tài liệu quy tắc của công ty →
  hồ sơ rút từ file gốc. Claude liệt kê chỗ file gốc lệch tài liệu quy tắc trong thẻ hồ sơ, không tự chọn im lặng.
- Thêm phần "Dựng từ bản vẽ gốc" vào hướng dẫn hệ thống (ngắn): đọc hồ sơ trước, gắn nền, không sửa nền, hỏi thông số
  thiết kế còn thiếu thay vì tự đặt.

### Đợt 3 — Gắn nền và bám sát
- `attach_xref` nhận file **trong thư mục làm việc** (đường dẫn tương đối, kiểm như `folder_read`). Mặc định overlay tại
  0,0, tỷ lệ tự đổi theo đơn vị hai file (mét ↔ mm), layer nền khóa và làm mờ.
- `list_entities` / `get_snap_points` / `get_entity` có tùy chọn `xref: "<tên>"`: đọc và bắt điểm **bên trong nền**, tọa độ đã
  đổi về bản vẽ đang mở. Cú pháp bắt điểm `{"snap": …}` dùng được với đối tượng trong nền.
- Tự kiểm thêm 2 mã: đối tượng mới nằm ngoài phạm vi nền (cảnh báo, có ngưỡng); đối tượng mới nằm trên layer của nền.
- Không bind, không detach nền nếu khách không yêu cầu.

## 4. Hạng mục và ước lượng
| | Việc | Giờ | Ghi chú |
| --- | --- | --- | --- |
| 1a | Lõi tóm tắt hồ sơ (`Core/`) + test lõi | ~4 | |
| 1b | Đọc DWG / DXF trong nền, hai tool, phía trợ lý + test | ~5 | Rủi ro: file lớn, thời gian đọc |
| 2a | Hồ sơ → `propose_skill`, nút "Dùng làm chuẩn cho đoạn chat", hướng dẫn hệ thống | ~4 | Mở file khung chat thẻ skill (hỏi trước theo `docs/ux-autocad.md` §15) |
| 2b | Báo chỗ lệch giữa file gốc và skill quy tắc | ~2 | |
| 3a | `attach_xref` từ thư mục, đổi đơn vị, khóa / làm mờ nền | ~3 | |
| 3b | Đọc và bắt điểm trong xref | ~6 | Phần khó nhất: đổi tọa độ, xref lồng nhau |
| 3c | Hai mã Tự kiểm mới | ~3 | Phối hợp thread Tự kiểm trước khi báo xong |
| 4 | Tài liệu, checklist thử thật, test-log | ~2 | |
| 5 | CI Windows 3–4 lần | ~1,5 giờ chờ | |

Tổng ~29 giờ làm (3–4 ngày). Có thể dừng sau mỗi đợt: đợt 1 + 2 đã cho "đọc file gốc, sinh quy chuẩn, vẽ theo chuẩn" (khách
vẫn Lưu thành file mới để bám nét); đợt 3 mới cho "bám nền mà file sạch".

## 5. Điều chưa làm được / giới hạn (nói trước)
- **"Hiểu file để làm gì" là suy luận** từ tên layer, chữ, hình học: có thể sai. Vì vậy có bước khách duyệt hồ sơ.
- **"Tuân thủ hoàn toàn" chỉ ép bằng máy được với:** layer, màu / nét theo layer, chiều cao chữ, dim, hở nét, phạm vi nền.
  Quy tắc thiết kế (khoảng cách bố trí, kích thước, độ dốc…) Claude làm theo skill nhưng **chưa có máy kiểm lại**. Muốn ép
  quy tắc nào thì phải thêm mã Tự kiểm riêng cho quy tắc đó (ngoài kế hoạch này).
- Tài liệu quy tắc chỉ được ép khi đã là **skill** (+ Thêm skill, nhận file Word). Để trong thư mục thì Claude chỉ đọc tham khảo.
- Không đọc đối tượng proxy / Civil 3D; file có mật khẩu; file hỏng.
- Không AutoCAD thật trên máy cloud: phần đọc DWG, xref chỉ kiểm được bằng build + test lõi + thử thật của chủ dự án.
  CI không mở được DWG (không có AutoCAD), nên **rủi ro phát hiện muộn cao hơn phần Thư mục làm việc**.

## 6. Tiêu chí xong (thử trên bản thử, AutoCAD thật)
1. Gắn thư mục có DWG: `folder_list` thấy file loại `cad`. 2. *"Đọc file X.dwg"*: có thẻ hồ sơ, số layer / đơn vị / phạm vi đúng
với file. 3. File gốc không đổi ngày sửa. 4. Bấm dùng làm chuẩn: vẽ lên layer ngoài bảng bị từ chối; chữ đúng chiều cao.
5. Có skill quy tắc + file gốc lệch chuẩn: thẻ hồ sơ liệt kê chỗ lệch. 6. *"Dựng … theo file gốc"*: nền gắn đúng tọa độ, nét
mới trùng điểm đầu / cuối nét gốc (đo sai lệch 0). 7. Hai file khác đơn vị (m / mm): nền đúng kích thước. 8. Vẽ ra ngoài phạm vi
nền: Tự kiểm báo. 9. Nền không bị sửa, không bị bind. 10. DWG 50 MB: đọc xong trong giới hạn thời gian hoặc báo rõ.
11. Tắt tính năng: các tool mới bị từ chối.

## 7. Phối hợp
- Thread Tự kiểm trước khi báo xong: hai mã Tự kiểm mới và bắt điểm trong xref (đụng `VerifyRules` / `SnapRules`).
- Thread Nghiên cứu Skill: mẫu skill "dựng từ nền" cho MEP / kết cấu (quy tắc thiết kế của công ty).
- Thread Deploy Product / Gộp nhánh & phát hành: gộp và ra bản thử khi chủ dự án quyết.
- Nên làm **sau khi Thư mục làm việc đã ra bản thử và thử thật** (phần R), để lỗi nền không lẫn với lỗi mới.

## 7b. Cập nhật 18/12: phụ thuộc nhánh thử "Tìm theo từ khóa & Bộ quy tắc"
Xem `docs/nghien-cuu-gop-tim-kiem-bo-quy-tac.md` mục 5. Nhánh thử đã có **Bộ quy tắc** (quy tắc đo được thì máy tự kiểm) và
mô hình **dự án nhiều thư mục**. Nếu chủ dự án nhận nhánh thử: đợt 2 đưa quy chuẩn rút từ file gốc vào Bộ quy tắc của dự án
thay cho `propose_skill`, và giới hạn "quy tắc thiết kế chưa có máy kiểm" ở mục 5 giảm đi (các quy tắc đo trên một đối tượng
được kiểm). Đợt 1 không đổi. Nên bắt đầu code sau khi có quyết định đó.

## 8. Cần chủ dự án chốt trước khi code
1. Thứ tự ưu tiên khi file gốc mâu thuẫn tài liệu quy tắc (đề xuất: tài liệu quy tắc thắng).
2. Làm cả 3 đợt, hay dừng sau đợt 2 để thử trước.
3. Giới hạn cỡ file DWG (đề xuất 100 MB).
4. Làm ngay, hay chờ Thư mục làm việc thử thật xong.
5. Một file hạ tầng thật (hoặc file mẫu tương tự) để thử: không có thì chỉ kiểm được bằng file tự dựng.
6. Có nhận nhánh thử "Tìm theo từ khóa & Bộ quy tắc" không (quyết định nền của đợt 2).
