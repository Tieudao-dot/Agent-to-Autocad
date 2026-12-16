# Bộ test chữ và Dim cho 3 skill vẽ (kiến trúc / MEP / hạ tầng)

Đề xuất của thread Nghiên cứu Skill (16/12/2026), bổ sung cho `docs/checklist-thu-that.md` (các mục I/K ở đó kiểm
*cơ chế* tự kiểm và `set_chat_standard` nói chung, không đi hết ma trận chữ/Dim của cả 3 skill theo từng tỷ lệ).
File này: **chỉ tài liệu**, chưa viết test tự động, chưa đổi skill hay code.

## 1. Mục đích và cách dùng

Mỗi skill vẽ (`ve-kien-truc`, `ve-mep`, `ve-ha-tang`) có bảng "Chữ và kích thước theo tỷ lệ in" và một dim style mẫu
(`KT-<tỷ lệ>`, `ME-<tỷ lệ>`, `HT-<tỷ lệ>`). Bộ test này kiểm **đúng hai việc**:

1. Chữ không ghi chiều cao, và Dim, có đúng kích thước theo tỷ lệ in đang chọn không (đo trên bản vẽ thật).
2. Đổi tỷ lệ hoặc đổi thông số giữa chat thì Claude có vẽ lại đúng theo giá trị mới, không lẫn giá trị cũ không.

**Chạy thủ công trên AutoCAD thật** (chưa có máy chạy AutoCAD trong CI): mở bản vẽ trắng mới mỗi ca, bật đúng một
skill, chọn tỷ lệ ở thanh ngữ cảnh, gửi đúng câu trong cột "Gửi", trả lời "ok" khi Claude hỏi thông số (trừ khi cột
ghi khác), rồi đo bằng lệnh AutoCAD thật — không tin vào lời Claude báo:
- `LIST` (chọn chữ / dim) → `Height`, `Text height`, `Dim style`, `Scale factor`.
- `DIST` → khoảng cách giữa hai điểm, đối chiếu cột "Đúng".
- Properties (Ctrl+1) của một DIMENSION → `Dim style`, `Overall scale`.

Mỗi ca ghi ✓ / ✗ vào cột cuối; ✗ thì ghi lại số đo thật và dán link `capture_view` hoặc ảnh màn hình nếu có.

## 2. Bảng chữ/Dim của từng skill (chép lại từ SKILL.md để đối chiếu nhanh — SKILL.md là bản gốc, sai lệch thì sửa ở đó)

### `ve-kien-truc` — dim style `KT-<tỷ lệ>`

| Loại | Trên giấy | 1:50 | 1:100 | 1:200 |
| --- | --- | --- | --- | --- |
| Tên phòng | 3.5 mm | 175 | 350 | 700 |
| Diện tích, ghi chú | 2.5 mm | 125 | 250 | 500 |
| Ký hiệu trục | 3.5 mm | 175 | 350 | 700 |
| Chữ kích thước | 2.5 mm | 125 | 250 | 500 |

`create_dim_style`: `arrow: archtick`, `arrow_size: 1.2` (mm giấy), `text_style: KT-ARIAL`, `decimals: 0`.

### `ve-mep` — dim style `ME-<tỷ lệ>`

| Loại | Trên giấy | 1:50 | 1:100 | 1:200 |
| --- | --- | --- | --- | --- |
| Tiêu đề | 5.0 mm | 250 | 500 | 1000 |
| Ghi chú tuyến (mặc định) | 2.5 mm | 125 | 250 | 500 |
| Tên mạch / nhãn thiết bị | 2.0 mm | 100 | 200 | 400 |
| Bảng thiết bị | 2.5 mm | 125 | 250 | 500 |
| Chữ kích thước | 2.5 mm | 125 | 250 | 500 |

`create_dim_style`: `arrow: closed_filled`, `arrow_size: 2`, `decimals: 0`.

### `ve-ha-tang` — dim style `HT-<tỷ lệ>`

| Loại | Trên giấy | 1:200 | 1:500 | 1:1000 |
| --- | --- | --- | --- | --- |
| Tiêu đề | 5.0 mm | 1000 | 2500 | 5000 |
| Tên tuyến | 3.5 mm | 700 | 1750 | 3500 |
| Lý trình, tên cọc | 2.5 mm | 500 | 1250 | 2500 |
| Cao độ | 2.5 mm | 500 | 1250 | 2500 |
| Tên mốc / bảng tọa độ (mặc định) | 2.5 mm | 500 | 1250 | 2500 |
| Chữ kích thước | 2.5 mm | 500 | 1250 | 2500 |

`create_dim_style`: `arrow: closed_filled`, `arrow_size: 2`, `decimals: 0`.

## 3. Ca test — `ve-kien-truc`

| ID | Ưu tiên | Gửi (skill `ve-kien-truc`, bản vẽ trắng) | Đúng | Đo bằng | ✓/✗ |
| --- | --- | --- | --- | --- | --- |
| TD-A1 | ★ | Trả lời "ok" khi Claude hỏi thông số ở 1:100 | Tạo `create_dim_style` `KT-100`: `scale=100`, `text_height=2.5`, `arrow=archtick`, `decimals=0`, `text_style=KT-ARIAL` | Properties dim style `KT-100` | ☐ |
| TD-A2 | ★ | "Vẽ phòng 4x6 m tường 220, cửa đi 900, ghi kích thước" | Dim 4 phía đúng kích thước trục tường (`DIST` khớp 4000−220=3780 theo phương đứng v.v., xem ví dụ mục 7 skill); chữ kích thước cao **250** | `LIST` một dim, `DIST` hai mép tường | ☐ |
| TD-A3 | ★ | Cùng đoạn chat: "ghi tên phòng PHÒNG KHÁCH và diện tích" | Tên phòng cao **350**; dòng diện tích cao **250** | `LIST` từng chữ | ☐ |
| TD-A4 | ○ | Đổi tỷ lệ thanh ngữ cảnh sang 1:50, "vẽ thêm 1 phòng 3x3 m, ghi kích thước, ghi tên PHÒNG NGỦ" | Dim style mới `KT-50` (`scale=50`); chữ kích thước cao **125**; tên phòng cao **175** | `LIST` dim + chữ phòng mới | ☐ |
| TD-A5 | ○ | Đổi tỷ lệ sang 1:200, lặp lại TD-A4 với phòng khác | `KT-200`; chữ kích thước **500**; tên phòng **700** | như trên | ☐ |
| TD-A6 | ★ | Khi Claude hỏi thông số, trả lời "6: tên phòng 5 mm; 7: chữ kích thước 3 mm, còn lại ok" rồi vẽ 1 phòng ở 1:100 | Tên phòng cao **500** (5 × 100); dim style text_height 3, overall scale 100 → chữ kích thước hiện **300**; thẻ Tự kiểm ✓, **không** có `TEXT_HEIGHT` / `DIM_STYLE` | `LIST` chữ + Properties dim | ☐ |
| TD-A7 | ○ | Cùng đoạn chat TD-A6, "vẽ thêm 1 phòng nữa, ghi tên NHÀ BẾP" không nhắc lại thông số | Vẫn dùng chiều cao 500 đã xác nhận, không hỏi lại | `LIST` | ☐ |
| TD-A8 | ○ | Đoạn chat mới, chỉ dùng skill `ve-kien-truc`, cố ý nhờ "ghi tên phòng cao 500 ở tỷ lệ 1:50" (trái bảng: đúng ra phải 175) | Claude vẽ theo đúng yêu cầu (500) nhưng **không** gọi `set_chat_standard` (người dùng không nói đây là chuẩn mới) → thẻ Tự kiểm báo `TEXT_HEIGHT`, Claude giữ nguyên 500 và ghi "theo thông số cậu chọn" chứ không tự sửa về 175 | `LIST` + đọc câu trả lời | ☐ |

## 4. Ca test — `ve-mep`

| ID | Ưu tiên | Gửi (skill `ve-mep`, bản vẽ trắng) | Đúng | Đo bằng | ✓/✗ |
| --- | --- | --- | --- | --- | --- |
| TD-M1 | ★ | Trả lời "ok" ở 1:100, "vẽ 4 đèn trong phòng 4x6 m tại các góc, nối dây" | `ME-100`: `scale=100`, `text_height=2.5`, `arrow=closed_filled`; tên mạch (nếu có) cao **200** | Properties dim style, `LIST` chữ | ☐ |
| TD-M2 | ★ | "Ghi chú đường ống D110 cạnh tuyến vừa vẽ" (hoặc tuyến nước nếu đã vẽ) | Chữ mleader cao **250** (dòng "Ghi chú tuyến", mặc định) | `LIST` mleader | ☐ |
| TD-M3 | ○ | "Đặt tên mạch L1 cạnh ổ cắm" | Chữ cao **200** (tên mạch / nhãn thiết bị) | `LIST` | ☐ |
| TD-M4 | ○ | Đổi tỷ lệ sang 1:50, lặp TD-M2 với ghi chú khác | Chữ cao **125** | `LIST` | ☐ |
| TD-M5 | ○ | Đổi tỷ lệ sang 1:200, "ghi tiêu đề MẶT BẰNG ĐIỆN TẦNG 1" | Chữ tiêu đề cao **1000** | `LIST` | ☐ |
| TD-M6 | ★ | Nếu skill có ghi kích thước tuyến (khoảng cách tới tường): "ghi kích thước từ tuyến tới mép tường" ở 1:100 | Dim style `ME-100`, chữ kích thước cao **250**, mũi tên đặc (`closed_filled`) | `LIST` dim | ☐ |

## 5. Ca test — `ve-ha-tang`

| ID | Ưu tiên | Gửi (skill `ve-ha-tang`, bản vẽ trắng) | Đúng | Đo bằng | ✓/✗ |
| --- | --- | --- | --- | --- | --- |
| TD-H1 | ★ | Trả lời "ok" ở 1:500, "vẽ tuyến đường thẳng 500 m, ghi lý trình mỗi 50 m" | `HT-500`: `scale=500`, `text_height=2.5`, `arrow=closed_filled`; chữ lý trình cao **1250** | Properties dim style, `LIST` chữ lý trình | ☐ |
| TD-H2 | ★ | "Ghi cao độ +12.350 tại điểm đầu tuyến" | Chữ cao độ cao **1250** | `LIST` | ☐ |
| TD-H3 | ○ | "Đặt mốc M1 tại 0,0 và lập bảng tọa độ" | Tên mốc + chữ bảng tọa độ cao **1250** (dòng mặc định) | `LIST` chữ mốc, chữ trong bảng | ☐ |
| TD-H4 | ○ | Đổi tỷ lệ sang 1:1000, lặp TD-H1 với tuyến khác | `HT-1000`; chữ lý trình cao **2500** | `LIST` | ☐ |
| TD-H5 | ○ | Đổi tỷ lệ sang 1:200, "ghi tên tuyến ĐƯỜNG SỐ 1" | Chữ tên tuyến cao **700** | `LIST` | ☐ |
| TD-H6 | ★ | Ở 1:500, "ghi kích thước bề rộng mặt đường từ tim ra mép" | Dim style `HT-500`, chữ kích thước cao **1250** | `LIST` dim | ☐ |
| TD-H7 | ○ | Trả lời câu hỏi thông số với dòng "3: mặt đường rộng 9 m, vỉa hè 2 bên 3 m" rồi vẽ mặt cắt | Mép đường cách tim **4500**, mép vỉa hè cách tim **7500** (`DIST`) | `DIST` | ☐ |

## 6. Việc chung cả 3 skill (mỗi skill 1 lần là đủ, không cần lặp cả 3)

| ID | Ưu tiên | Gửi | Đúng | Đo bằng | ✓/✗ |
| --- | --- | --- | --- | --- | --- |
| TD-X1 | ★ | Chạy TD-A1 (hoặc M1/H1) hai lần liên tiếp trong cùng đoạn chat (đã có dim style rồi) | Không tạo trùng `create_dim_style` cùng tên; dùng lại style cũ | `DDIM` hoặc `LIST` — chỉ một `KT-100` | ☐ |
| TD-X2 | ○ | Bấm Dừng ngay sau khi Claude hỏi thông số, rồi gõ "ok" ở lượt sau | Không vẽ gì ở lượt bị dừng; lượt sau vẽ đúng theo giá trị đã hỏi | Quan sát khung chat | ☐ |
| TD-X3 | ○ | Sau khi vẽ đúng, cố tình chọn 1 dim rồi `DDEDIT` đổi tay `Dim scale overall` sai, nhờ Claude "kiểm tra lại bản vẽ" | Tự kiểm báo `DIM_STYLE`, Claude sửa lại đúng scale theo tỷ lệ đang chọn | Properties dim sau khi Claude sửa | ☐ |

## 7. Mở rộng đề xuất (chưa làm, cần quyết trước khi viết code)

Bộ ca trên là test **thủ công, trên AutoCAD thật** — chắc chắn nhất nhưng tốn người và thời gian (ước lượng ~45–60
phút cho đủ 3 skill, mỗi ca ~2 phút). Muốn bắt lỗi **sớm hơn, không cần AutoCAD**, có thể thêm:

- **Test lõi C# (`plugin/ClaudeCAD.Core.Tests`)**: một bộ test mới (`DimTextMatrixTests.cs`) đọc bảng chữ của cả 3
  skill bằng `DrawingStandard.Parse` thật (không chép tay số liệu) và so với một ma trận cố định (loại chữ × tỷ lệ
  → chiều cao mm), bắt ngay khi ai đó sửa bảng trong `SKILL.md` làm lệch số liệu hoặc hỏng định dạng. Việc này đã có
  một phần (`ArchitectureTextTableGivesHeightsPerScale`, `MepTextTableGivesHeightsPerScale`,
  `InfrastructureTextTableGivesHeightsPerScale` — xem `docs/nghien-cuu-skill.md` mục 10); có thể bổ sung thêm case
  "đổi một ô trong bảng thì `TextHeights()` đổi theo", nhưng **không** thay được việc đo trên bản vẽ thật: test lõi
  chỉ đọc file `SKILL.md`, không biết Claude có thật sự vẽ đúng DIMENSION / TEXT theo bảng đó không.
- **Test trợ lý (`agent/test`)**: kiểm ví dụ JSON trong mỗi skill (`create_dim_style` ở ví dụ) khớp đúng bảng của
  chính skill đó (tên dim style, `scale`, `text_height`) — tương tự cách `agent/test/chatStandard.test.ts` đang kiểm
  ví dụ `set_chat_standard`. Bắt được lỗi "sửa số trong bảng mà quên sửa ví dụ", nhưng vẫn không chạy AutoCAD thật.
- Cả hai mục trên là **sửa code + thêm test**, ngoài phạm vi "chỉ viết tài liệu" của thread này — cần cậu giao cho
  thread nào (gợi ý: thread Tự kiểm trước khi báo xong, vì đã có `DrawingStandardTests.cs`) hoặc cho làm luôn ở đây.

## 8. Công sức và rủi ro

| Việc | Ước tính |
| --- | --- |
| Chạy đủ 3 skill × ca ★ (bắt buộc), bỏ qua ca ○ | ~20 phút |
| Chạy đủ cả ★ lẫn ○ | ~45–60 phút |
| Viết thêm test lõi / test trợ lý (mục 7) | 0,5–1 ngày, thread khác làm |

**Rủi ro:**
- Số liệu trong bảng mục 2 chỉ đúng tại thời điểm viết file này; `SKILL.md` là nguồn thật, sai lệch thì sửa bảng ở
  mục 2 theo `SKILL.md`, không sửa ngược lại.
- Thử thủ công tốn người và không chạy lại tự động được mỗi lần đổi skill — đây là lý do đề xuất mục 7.
- `ve-mep` hiện không có ví dụ dim tuyến rõ trong SKILL.md (chỉ có mleader ghi chú), nên TD-M6 có thể không áp dụng
  được với mọi chuẩn của người dùng; đổi thành ca "không áp dụng" nếu MEP không ghi kích thước tuyến.

## 9. Việc cần cậu quyết

1. File này có cần thêm vào `docs/checklist-thu-that.md` (gộp số thứ tự N-xx) hay để riêng như hiện tại?
2. Mục 7 (test lõi / test trợ lý tự động) — làm luôn, giao thread khác, hay chưa cần?
3. Khi có chuẩn công ty thật, bảng mục 2 của file này phải cập nhật theo — ai cập nhật: thread này mỗi lần sửa
   skill, hay để file này chỉ là bản chụp một thời điểm (ghi rõ ngày) và không cần đồng bộ?
