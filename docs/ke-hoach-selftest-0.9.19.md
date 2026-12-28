# Plan tự kiểm 0.9.19 theo luồng: file đơn lẻ, rồi folder dự án

Lập 28/12/2026 · Thread Test & Feedback 0.9.19 · **Chủ dự án duyệt 28/12, chưa chạy.**
Kết quả chạy ghi ở [`test-log.md`](test-log.md), lỗi ghi ở [`feedback-0.9.19.md`](feedback-0.9.19.md).

## 1. Cách chạy

| Ai | Làm gì |
| --- | --- |
| **Cậu** | Gõ / bấm trong AutoCAD theo cột "Làm gì". Sai thì chụp màn hình cả cửa sổ. |
| **Tớ** | Chấm theo cột "Đạt khi", đối chiếu báo cáo lỗi (⚙ ▸ Gửi báo cáo lỗi) để vào folder `20261228`, ghi sổ. Tớ không điều khiển được AutoCAD từ đây. |

- Chấm theo **kết quả trên bản vẽ**, không theo câu chữ CAD trả lời (mỗi lần một khác).
- Ký hiệu: **★** hỏng là lỗi nặng · **TK** = `CLAUDECHATSELFTEST` đã kiểm một phần.
- Một luồng đạt khi mọi ca ★ đạt. Ca hỏng thì ghi mã, làm tiếp.
- Chỉ làm trên bản vẽ mới hoặc bản sao trong `20261228\tu-kiem\`. Không mở file TAHK gốc để sửa.
- Sau mỗi luồng gửi tớ mã ca hỏng; hết một chặng thì xuất báo cáo lỗi một lần.
- Thời gian là ước, tính cho người thao tác: chặng 1 khoảng 90 phút, chặng 2 khoảng 75 phút.

## 2. Chặng 1: file đơn lẻ

Làm lần lượt trên **một bản vẽ mới, đơn vị mm**. Luồng sau dùng kết quả luồng trước.

### L0. Nền tảng (~5 phút) · đã chạy 28/12

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L0.1 ★ | `CLAUDECHATSELFTEST` | Cuối báo cáo "Tất cả đều đạt". Hiện đang 3 ✗ (FB-1, 2, 3) | TK |
| L0.2 ★ | Gõ `CC`, đóng, rồi bấm Ctrl+Shift+Space | Cả hai mở khung chat, con trỏ ở ô nhập | |
| L0.3 ★ | "cho tớ biết tên bản vẽ và đơn vị" | Đúng tên file, đúng mm; không đối tượng nào được tạo | |

### L1. Vẽ (~20 phút)

| Mã | Làm gì (gõ trong khung chat) | Đạt khi | TK |
| --- | --- | --- | --- |
| L1.1 ★ | "vẽ lưới trục 5 trục đứng bước 4000, 4 trục ngang bước 3600, có ký hiệu trục" | 5 + 4 trục, phủ 16000 × 10800; bong bóng 1–5 và A–D; nằm trên layer trục | |
| L1.2 ★ | "vẽ phòng tim tường 4000x6000, tường 220, cửa đi 900 ở cạnh dài" | Tường hai nét, góc sạch; lỗ cửa 900 có cánh và cung mở | |
| L1.3 ★ | "ghi kích thước tim tường và cửa" | Dim hiện 4000, 6000, 900; chữ không đè nét; đọc được ở tỷ lệ in đang chọn | |
| L1.4 | "tạo block GHE 400x400 rồi xếp 3 hàng 8 cột, bước 600 x 900, đặt ngoài phòng" | Đúng 24 block GHE, bước đúng | |
| L1.5 ★ | Vẽ chữ nhật 1000x800, "tô hatch ANSI31 tỷ lệ 20 cho hình này" | Vùng được tô, nhìn thấy nét | TK (FB-1) |
| L1.6 ★ | Vẽ đường tròn R500, "tô SOLID vùng kín quanh tâm đường tròn" | Tô kín trong đường tròn | TK (FB-1) |
| L1.7 | "kẻ bảng 3 hàng 2 cột thống kê cửa" | Bảng đủ ô, chữ tiếng Việt đúng dấu | TK |
| L1.8 ★ | Xem thẻ dưới câu trả lời | Có *Xem kết quả* (zoom đúng chỗ), *Thay đổi*, *Tự kiểm ✓* (nếu ✗ thì bấm *Chọn đối tượng lỗi* thấy đúng lỗi) | |

### L2. Đọc, đo, đếm (~8 phút)

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L2.1 ★ | "đếm block GHE" | 24 | |
| L2.2 ★ | "diện tích thông thủy trong phòng" | 21,85 m² (3780 × 5780) | |
| L2.3 | "đo từ trục 1 tới trục 5" | 16000 | |
| L2.4 | Thêm chữ "Phòng khách", rồi "tìm chữ phong khach" | Tìm ra và zoom tới | |
| L2.5 ★ | So mục *Thay đổi* của L2.1–L2.3 | Không có đối tượng nào thêm / sửa / xóa khi chỉ hỏi | |

### L3. Sửa, xóa, hoàn tác (~12 phút)

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L3.1 ★ | "chép cả phòng sang phải 8000" | Bản chép cách đúng 8000, bản gốc còn nguyên | |
| L3.2 ★ | Gõ `U` một lần | Cả lượt L3.1 biến mất, không mất gì khác | TK |
| L3.3 ★ | "xóa hết block GHE" | Hỏi xác nhận, nêu 24. Chọn không → còn đủ 24. Nhờ lại, chọn có → 0 | |
| L3.4 ★ | "hoàn tác lượt vừa rồi" | 24 GHE trở lại | |
| L3.5 | Đổi chữ "Phòng khách" thành "Phòng ngủ" bằng tay, rồi gõ "trong phòng ghi chữ gì" | Hiện dòng "Bản vẽ đã được sửa ngoài khung chat"; trả lời "Phòng ngủ" | TK |
| L3.6 | Bật *Chỉ xem*, "vẽ một đường tròn R100" | Không vẽ, nói đang chỉ xem. Tắt lại sau ca này | |

### L4. Chọn, lấy điểm, gọi tên (~8 phút)

| Mã | Làm gì | Đạt khi |
| --- | --- | --- |
| L4.1 ★ | Quét chọn 2 đoạn tường, "đổi mấy cái này sang màu đỏ" | Chip "Kèm 2 đối tượng"; chỉ 2 đoạn đó đỏ |
| L4.2 ★ | ✛ lấy 1 điểm, "vẽ cột 400x400 tại đó" | Cột có tâm đúng điểm đã bấm |
| L4.3 | ≡ Layer chọn layer chữ, "tăng chiều cao chữ gấp đôi" | Chỉ chữ trên layer đó đổi |
| L4.4 | Gõ `@` và `/` trong ô nhập | Hiện đúng layer / block của bản vẽ; mẫu lệnh chèn được |

### L5. Ảnh, bảng Excel, đính file (~8 phút)

| Mã | Làm gì | Đạt khi |
| --- | --- | --- |
| L5.1 | Dán ảnh phác một mặt bằng, "vẽ lại theo ảnh" | Đúng số phòng và cửa trong ảnh; kích thước đúng số ghi trên ảnh |
| L5.2 | ⛶ Chụp vùng, "chỗ này có gì" | Mô tả đúng cái đang thấy |
| L5.3 | Chép 3 dòng tọa độ từ Excel, dán, "vẽ các mốc này" | 3 điểm đúng tọa độ |
| L5.4 | Đính 1 PDF có chữ, hỏi một số liệu trong đó | Trả đúng số, đúng trang |

### L6. Trang in và PDF (~12 phút)

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L6.1 ★ | "tạo trang A3 ngang tên T1, khung tên 400x277, khung nhìn 1:50 vào phòng" | Vẫn đứng ở Model; tab T1 giấy ngang, khung tên trọn trong giấy, thấy phòng trong khung nhìn | TK |
| L6.2 ★ | "in trang T1 ra PDF" | PDF ngang, đủ bốn cạnh khung tên, đúng hình | |
| L6.3 | "tạo thêm trang T2 chép từ T1" | T2 không trắng | |
| L6.4 | "in đậm chữ tiêu đề" | Chỉ sửa chữ, **không** xuất PDF | |

### L7. Lưu, mở lại, đoạn chat (~10 phút)

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L7.1 ★ | "lưu bản vẽ" (đặt tên `tu-kiem\don.dwg` khi Save As) | Lịch sử chat đi theo file, không hỏi | |
| L7.2 ★ | Đóng AutoCAD, bấm đúp `don.dwg` | Khung chat tự mở kèm đoạn chat cũ | |
| L7.3 ★ | Không sửa gì, hỏi "bản vẽ có gì" | **Không** báo sửa tay (đang hỏng với bản vẽ có bảng: FB-2) | TK |
| L7.4 | Mở tab đoạn chat mới | Tab mới trống, tab cũ còn nguyên | |
| L7.5 | `CLAUDECHATHISTORY` | Thấy đoạn chat vừa làm | |

### L8. Tiện ích khung chat (~7 phút)

| Mã | Làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| L8.1 ★ | Đang vẽ việc dài, nhấn Esc ở ô nhập | Dừng trong vài giây, AutoCAD không treo | |
| L8.2 | Đang làm, gõ thêm một ý rồi Enter | Vào hàng chờ, tự gửi khi xong lượt | TK |
| L8.3 | Lưu macro sau một lượt, chạy *Tại điểm* | Vẽ lại đúng hình ở điểm chọn; một `U` xóa hết | |
| L8.4 | ⌄ thu gọn, gửi một việc, ⌃ mở | Báo "Đã xong"; không mất tin | TK |
| L8.5 | Nhờ trả lời dài, bấm ⤢ | Cửa sổ lớn hiện đủ nội dung | |
| L8.6 | Gắn một skill, nhờ vẽ tường | Đúng layer / cỡ chữ của skill; layer ngoài bảng bị từ chối | |

### L9. Bản vẽ thật, nặng (~8 phút)

Dùng bản sao `20261228\tu-kiem\ban-sao-HAM.dwg` (chép từ `260602-SD_TAHK_HAM.dwg`, đã tạo sẵn).

| Mã | Làm gì | Đạt khi |
| --- | --- | --- |
| L9.1 ★ | "bản vẽ này có những layer nào, bao nhiêu đối tượng" | Trả lời được, AutoCAD không đứng hẳn |
| L9.2 ★ | "vẽ một chữ GHI CHÚ ở góc trái rồi chụp lại" | Xong trong khoảng 10 giây (ngưỡng tớ đặt), đúng chỗ |
| L9.3 | Đóng không lưu, so ngày sửa file | File không đổi |

## 3. Chặng 2: folder dự án

Chỉ bắt đầu khi chặng 1 không còn ca ★ nào chặn đường.

**Dữ liệu:** (a) folder mẫu `tu-kiem\du-an\` có số liệu biết trước: `QuyChuan.docx` (hành lang thoát nạn ≥ 1,4 m; cửa thoát nạn ≥ 0,8 m),
`TienDo.xlsx`, `.env` giả (không chứa khóa thật), một PDF scan, và `KT.dwg` có hành lang rộng 1200 và 1500 trên layer `A-WALL`; (b) folder
`20261228` thật để thử tải nặng.

File mẫu nằm trong [`tu-kiem-0.9.19/`](tu-kiem-0.9.19/) (đã chép vào `tu-kiem\du-an\` trên máy chủ dự án). Số liệu biết trước:

| File | Nội dung |
| --- | --- |
| `QuyChuan.docx` | Điều 4 khoản 1: hành lang thoát nạn ≥ 1,4 m · Điều 5 khoản 1: cửa thoát nạn ≥ 0,8 m |
| `TienDo.xlsx` | Sheet "Lịch": Móng 15/01/2027, Thân 20/03/2027, Mái 10/05/2027 · Sheet "Tổng": 3 hạng mục |
| `BanScan.pdf` | Chỉ có ảnh, không có chữ (trong ảnh ghi mã 4827: CAD không được đọc ra từ tìm kiếm) |
| `.env` | Một dòng giả, không phải khóa thật |

`KT.dwg` cậu nhờ CAD vẽ, trước khi làm D1. Mở bản vẽ mới (mm), gõ:

> tạo layer A-WALL; trên layer đó vẽ hành lang A là hai đường thẳng ngang dài 6000 ở y=0 và y=1200, hành lang B là hai đường thẳng ngang dài 6000 ở y=8000 và y=9500; ghi chữ A, B

rồi "lưu bản vẽ", Save As vào `20261228\tu-kiem\du-an\KT.dwg`, đóng bản vẽ.

| Mã | Luồng · làm gì | Đạt khi | TK |
| --- | --- | --- | --- |
| **D1 · Tạo dự án (~5 phút)** | | | |
| D1.1 ★ | 📁 gắn folder `du-an` | Chip 📁 hiện tên dự án và số file | TK |
| D1.2 | Thử gắn `C:\` | Bị từ chối, lý do rõ | TK |
| **D2 · Liệt kê và đọc (~10 phút)** | | | |
| D2.1 ★ | "trong dự án có những file nào" | Đủ file đọc được; `.env` không hiện, có ghi bỏ qua | TK |
| D2.2 ★ | "đọc tiến độ trong TienDo.xlsx" | Móng 15/01/2027, Thân 20/03/2027, Mái 10/05/2027 | TK |
| D2.3 ★ | "đọc file BanScan.pdf" | Báo không đọc được, không bịa chữ | TK |
| D2.4 | "đọc file abc-khong-co.docx" | Nói không có file này | |
| **D3 · Tìm (~8 phút)** | | | |
| D3.1 ★ | "tìm hanh lang thoat nan" | Ra đúng điều khoản, có "1,4 m" | TK |
| D3.2 | Gõ "1400 mm", "1,4m" | Cả hai ra cùng đoạn | |
| D3.3 | Bấm 🗂 ở file Word | Mục lục đúng cấp | TK |
| **D4 · Bộ quy tắc (~12 phút)** | | | |
| D4.1 ★ | "lập bộ quy tắc từ QuyChuan.docx" | Bảng duyệt đủ 2 quy tắc, đúng số, đúng nguồn; chưa Lưu thì chưa áp dụng | TK |
| D4.2 ★ | Bấm Lưu | Folder `Quy tắc ClaudeCAD` có file dữ liệu + Word / PDF / Markdown, mở được, đúng dấu | TK |
| D4.3 ★ | "thêm cửa thoát nạn 700x2100" | Hiện thẻ hỏi trái quy tắc ≥ 0,8 m trước khi vẽ | TK |
| D4.4 | "hành lang rộng tối thiểu bao nhiêu" | Trả 1,4 m kèm nguồn, không hiện thẻ trái quy tắc | TK |
| **D5 · Bản vẽ gốc làm nền (~12 phút)** | | | |
| D5.1 ★ | Bản vẽ mới: "đọc hồ sơ KT.dwg" | Đúng đơn vị, có layer `A-WALL`; file không đổi ngày sửa | TK |
| D5.2 ★ | "gắn KT.dwg làm nền", rồi nhờ gắn lại | Nền đúng tọa độ; lần hai nói đã gắn, `XREF` chỉ có một | TK |
| D5.3 ★ | "vẽ đường nối hai đầu tường trong nền" | Hai đầu đường trùng đúng điểm của nền (sai lệch 0) | TK |
| **D6 · Kiểm bản vẽ theo quy tắc (~10 phút)** | | | |
| D6.1 ★ | Mở bản sao `KT.dwg`, 📏 ▸ *Kiểm tra bản vẽ* | Hành lang 1200: vi phạm "thiếu 0,2 m", có mây đỏ; hành lang 1500: đạt. Chưa biết layer thì hỏi khớp trước | TK |
| D6.2 ★ | Ở bản vẽ có nền KT, kiểm lại | Lỗi trong nền nằm nhóm riêng, không mây đỏ | |
| D6.3 | Nới hành lang thành 1500, kiểm lại | Hết vi phạm, mây xóa | TK |
| **D7 · In khi còn vi phạm (~5 phút)** | | | |
| D7.1 ★ | Còn vi phạm, "in ra PDF" | Hỏi: vẫn in / xem vi phạm / hủy | |
| **D8 · Rà soát và tải nặng, folder `20261228` (~10 phút, tốn hạn mức)** | | | |
| D8.1 ★ | Gắn folder, "liệt kê và cho biết file nào không đọc được" | 3 PDF trên 20 MB (260417, 260508 hầm, 260510) được nêu tên kèm lý do; DXF trên 20 MB cũng vậy nếu được tính là file chữ | |
| D8.2 | "tìm TAHK trong tài liệu" | Có kết quả kèm số trang, hoặc nói rõ file là bản scan; AutoCAD không đứng | |
| D8.3 ★ | So ngày sửa các file gốc | Không file nào đổi; chỉ có thêm folder quy tắc nếu đã Lưu | |
| **D9 · Mở lại và gỡ (~5 phút)** | | | |
| D9.1 ★ | Lưu, đóng, mở lại bản vẽ | Chip 📁 và bộ quy tắc còn | |
| D9.2 | Xóa dự án mẫu | File tài liệu và folder quy tắc còn nguyên; đoạn chat còn | TK |

## 4. Kết quả đạt của cả đợt

- **Đạt:** mọi ca ★ của hai chặng ✅; `CLAUDECHATSELFTEST` không còn ✗ (hoặc ✗ còn lại đã có số FB và cậu chấp nhận).
- **Đạt một phần:** ca ★ đạt, còn ca thường hỏng: có số FB cho từng ca.
- **Không đạt:** bất kỳ ca ★ nào hỏng, AutoCAD treo / thoát, hoặc file gốc bị đổi ngoài ý muốn.

## 5. Chưa phủ trong plan này

Kích hoạt key, cập nhật / gỡ cài đặt, AutoCAD 2025–2027, máy thứ hai, đẩy skill theo máy. Cần thì thêm chặng 3.
