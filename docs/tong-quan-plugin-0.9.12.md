# Tổng quan plugin ClaudeCAD 0.9.12

*Soạn ngày 02/12/2026 theo `main` @1c0a93b (bản 0.9.12). Viết cho chủ plugin, không cần biết lập trình. Thay cho bản
tổng quan 0.9.8.*

## 1. Tóm tắt

| | |
| --- | --- |
| Phiên bản | **0.9.12**, đang phát hành từ 01/12/2026 (link, mã SHA-256 ở mục 9) |
| Bản trước | 0.9.11 (01/12), 0.9.10 (30/11), 0.9.9 (29/11, đăng lại 30/11), 0.9.8 (25/11) |
| Máy chủ Google | Đang chạy bản có thời hạn sử dụng (thread bảo mật kiểm ngày 02/12: chữ ký khớp) |
| AutoCAD | 2022–2027, một bộ cài chung. 2027 có trong danh sách nhưng chưa thử trên máy thật |
| Thử thật | **Từ 0.9.6 tới 0.9.12 chưa bản nào được thử trên AutoCAD / Windows thật** (danh sách ở mục 9) |

**Điểm mới so với 0.9.8:**

1. **10 lệnh vẽ 2D mới** (0.9.9): stretch / break / lengthen / align, match properties, draw order, overkill, tường đôi
   nét, lưới trục có bong bóng, ghi chú thêm (dim cung, dấu tâm, field diện tích, đánh số), divide / measure, group /
   region, nhập file (Excel / CSV, ảnh, DWG / DXF). Hatch bằng điểm bên trong vùng kín; undo N lượt. Tự kiểm lên
   **16 mã lỗi**.
2. **Quản lý thiết bị bản 2** (0.9.9 đăng lại 30/11, hoàn chỉnh ở 0.9.10): chọn bản cập nhật và kiểu thông báo cho
   từng máy, thẻ **"Có phiên bản X" + nút Tải về**, gửi tin nhắn tới từng máy, máy hỏi trạng thái **mỗi giờ**, báo khi
   gỡ cài đặt, Sheet có trang Phiên bản / Tổng quan / Nhật ký, tô màu máy lâu không dùng, email tóm tắt thứ Hai.
3. **Skill mẫu hỏi thông số trước khi vẽ** (0.9.11): Claude liệt kê thông số kèm giá trị mẫu, chờ người dùng xác nhận
   rồi mới vẽ. Thông số đã xác nhận được lưu theo đoạn chat; công cụ vẽ và tự kiểm dùng giá trị đó thay bảng skill.
4. **Thời hạn sử dụng cho từng máy** (0.9.12): 3 / 7 / 15 / 30 ngày hoặc vĩnh viễn; thẻ ⏳ báo trước; hết hạn thì khung
   chat khóa đúng giờ, kể cả khi mất mạng.

Nâng cấp từ 0.9.5 trở lên **không phải kích hoạt lại**. Skill, macro, mẫu lệnh, lịch sử chat được giữ.

**Chi phí mỗi lượt chat** (phần danh sách lệnh gửi cho Claude, có cache): 0.9.6 thêm ~9 %; 0.9.9 thêm ~13,8 % (~4 nghìn
token); 0.9.11 thêm ~350 token. Danh sách lệnh hiện là **103 lệnh / 134.468 ký tự**, sát ngưỡng 135.000 ký tự mà test đặt
ra: muốn thêm lệnh phải rút gọn mô tả trước.

## 2. Plugin làm gì

ClaudeCAD thêm một khung chat (palette) vào AutoCAD. Người dùng gõ yêu cầu bằng tiếng Việt, ví dụ *"vẽ mặt bằng phòng
4×6 m, tường 220, cửa đi 900"*. Claude đọc bản vẽ đang mở rồi vẽ, sửa, đo hoặc trả lời ngay trên bản vẽ đó.

**Cách chạy:** plugin (C# / WPF trong AutoCAD) gom ngữ cảnh → gửi cho trợ lý (tiến trình Node chạy cạnh AutoCAD,
dùng Claude Agent SDK) → Claude chọn lệnh → plugin thực hiện lệnh trong AutoCAD và trả kết quả lại.

### 2.1 Vẽ, sửa, đo

| Nhóm | Có gì |
| --- | --- |
| Lệnh cho Claude | **103 lệnh**: đường, polyline, cung, tròn, elip, spline, hatch; chữ, mtext, bảng, 8 loại kích thước, mleader; block, thuộc tính, block động; layer, kiểu chữ, kiểu dim; fillet / chamfer, offset, trim / extend, di chuyển / xoay / sao chép / mirror / array / xóa; layout, viewport, in PDF; xref; zoom, lưu; lệnh gộp nhiều thao tác một lần (batch) để vẽ nhanh. Cộng 10 lệnh mới ở mục 2.2 |
| Hiểu bản vẽ | Đọc layer, đối tượng, đơn vị; đo khoảng cách, diện tích; đếm; tìm chữ |
| Chọn đối tượng | Lọc theo layer, loại, màu, **tên block**, **chữ có chứa…** (0.9.9); quét window / crossing |
| Tự nhìn bản vẽ | Sau việc vẽ lớn, Claude có thể tự chụp vùng vừa vẽ để soát (chữ đè, ký hiệu lệch). Tắt ở ⚙ ▸ **Tự kiểm tra bằng ảnh** |
| Biết phần sửa tay | Người dùng sửa tay giữa các lượt thì khung chat báo *"✎ Bản vẽ đã được sửa ngoài khung chat…"*, Claude đọc lại các đối tượng đó trước khi làm tiếp |

### 2.2 Lệnh vẽ 2D mới (0.9.9)

| Lệnh | Làm gì |
| --- | --- |
| `edit_geometry` | **stretch** (kéo giãn theo cửa sổ), **break** (cắt đoạn), **lengthen** (kéo dài / rút ngắn), **align** (căn theo 2 cặp điểm) |
| `match_properties` | Chép layer / màu / nét / lineweight từ một đối tượng sang các đối tượng khác |
| `set_draw_order` | Đưa lên trên / xuống dưới (hatch nằm dưới nét, chữ nằm trên) |
| `overkill_entities` | Xóa nét trùng, nét chồng một phần, gộp đoạn thẳng nối tiếp |
| `draw_wall` | **Tường đôi nét** có độ dày: góc vát đúng mọi góc, giao chữ T / X / L sạch, phòng kín thành polyline kín. Chỉ tường thẳng |
| `draw_grid` | **Lưới trục**: nhãn 1, 2, 3… / A, B, C… (bỏ I, O), bong bóng ở đầu / cuối / cả hai, cỡ theo tỷ lệ in, layer theo bảng skill |
| `add_annotation_extra` | Dim **độ dài cung**, **dấu tâm**, **field diện tích** tự cập nhật (m²), **đánh số tự động** phòng / cột theo thứ tự trái→phải hoặc trên→dưới |
| `divide_curve` | Chia đều điểm hoặc block dọc một đường (divide / measure), block xoay theo đường |
| `combine_entities` | Group / ungroup; region; cộng / trừ / giao region (tính diện tích phức tạp) |
| `import_file` | Vẽ điểm từ bảng tọa độ `.csv` / `.txt` / `.xlsx`; chèn ảnh raster; ghép file `.dwg` / `.dxf` thành block hoặc nổ ra |

**Tham số mới cho lệnh cũ:**

- **Hatch bằng điểm bên trong** vùng kín (như HATCH pick point), không cần chỉ biên.
- **Dung sai** cho kích thước thẳng / căn thẳng.
- **Hoàn tác N lượt** gần nhất (`undo_last_turn` có số lượt). Sửa tay hoặc lệnh khác chen vào thì đếm lại từ 0.

### 2.3 Bắt điểm, áp chuẩn và thông số theo đoạn chat

- **Bắt điểm theo đối tượng** (0.9.6): Claude đặt điểm bằng cách bám vào hình có sẵn (đầu mút, trung điểm, tâm, giao
  điểm, vuông góc, gần nhất, điểm chèn) thay vì tự tính tọa độ. Có lệnh `get_snap_points` để xem các điểm bắt được.
- **Áp chuẩn lúc vẽ** (khi đoạn chat dùng skill có *Bảng layer chuẩn*):
  - từ chối vẽ lên layer `0` hoặc layer ngoài bảng, trừ khi người dùng tự nêu tên layer đó, chọn bằng nút **Layer**
    hoặc ghi trong Ghi chú dự án;
  - layer chuẩn còn thiếu thì tự tạo đúng màu / nét / lineweight;
  - chữ không ghi chiều cao thì lấy theo bảng chữ của skill × tỷ lệ in;
  - macro không bị áp chuẩn.
- **Thông số đã xác nhận trong đoạn chat** (0.9.11, lệnh `set_chat_standard`, không sửa bản vẽ):
  - Người dùng đổi cỡ chữ, chữ dim, màu / nét layer, khe hở hoặc tỷ lệ so với bảng skill thì Claude lưu lại cho đoạn
    chat đó (mở lại chat vẫn còn; bấm **Đoạn chat mới** thì xóa).
  - Công cụ vẽ và tự kiểm dùng giá trị đã lưu thay bảng skill, nên không bị báo lỗi thừa.
  - Chỉ đè bảng skill đã có. Layer mới vẫn phải do người dùng gõ tên. Ô **Tỷ lệ** trên khung chat luôn thắng.

### 2.4 Nhập yêu cầu

| Cách | Chi tiết |
| --- | --- |
| Chọn đối tượng ⬚ | Quét chọn trên bản vẽ, gửi kèm tin. Có danh sách layer của vùng chọn để bỏ tick, nút **→ Cả layer** |
| Lấy điểm ✛ | Bấm điểm trên bản vẽ, tọa độ chèn vào ô nhập |
| Chọn layer ≡ | Lọc, tick layer cần sửa; Claude phân biệt sửa *thuộc tính layer* hay *đối tượng trên layer* |
| Mẫu lệnh `/` và `@` | `/` chọn mẫu lệnh (lưới trục, mặt bằng, diện tích…); `@` chèn đúng tên layer, block, kiểu chữ, kiểu dim, layout |
| Đính kèm | Ảnh phác thảo / scan (Ctrl+V hoặc kéo thả), **Chụp** vùng đang xem, dán bảng Excel |
| Ghi chú dự án ✎ | Ô *Dự án* (chung cho cả thư mục) và *Riêng bản vẽ này*, gửi kèm mọi tin; mâu thuẫn với skill thì theo ghi chú |
| Tỷ lệ in | Chọn 1:20 … 1:1000; Claude chỉnh chiều cao chữ và dim theo tỷ lệ |

### 2.5 An toàn bản vẽ

| Cơ chế | Cách hoạt động |
| --- | --- |
| Thẻ xác nhận | Trước khi xóa theo điều kiện hoặc sửa hơn 20 đối tượng, Claude dừng hỏi. Thẻ ghi to số đối tượng, nút **⌖ Xem trên bản vẽ**, rồi **Đồng ý / Hủy** |
| Kế hoạch trước việc lớn | Việc khoảng trên 50 đối tượng: thẻ **Kế hoạch** với các bước, kích thước, giả định; chọn **Làm / Sửa kế hoạch / Bỏ**. Khi làm thì hiện tiến độ *"Bước 3/7"* |
| Hoàn tác | Mọi thay đổi của một lượt (kể cả phần tự sửa của Tự kiểm) là một bước: gõ `U` một lần. Từ 0.9.9 nhờ Claude hoàn tác N lượt gần nhất |
| Phiên bản DWG | Trước khi chat sửa bản vẽ, nếu bản sao gần nhất cũ hơn 30 phút thì lưu một bản sao. Giữ 10 bản |
| Chỉ xem | Nút **🔒 Chỉ xem**: Claude chỉ đọc, đo, trả lời |
| Chữ trong bản vẽ | Nội dung có sẵn trong bản vẽ không bao giờ được coi là lệnh cho Claude |

### 2.6 Sau mỗi câu trả lời

- **Xem kết quả (N):** zoom và tô sáng phần vừa vẽ / sửa.
- **Thay đổi: Thêm · Sửa · Xóa** theo layer; bấm để zoom.
- **Tự kiểm ✓ / ✗**, nút **Chọn đối tượng lỗi** (mục 5).
- **Thao tác (N):** từng thao tác, thời gian, lỗi.
- Nút gợi ý bước tiếp theo; **💾 Lưu macro**; **Hoàn tác lượt này**.

### 2.7 Tiện ích khác

- **Macro:** lưu một lượt vẽ ưng ý, chạy lại không cần Claude (không tốn hạn mức), chạy **📍 Tại điểm** khác.
- **Mỗi bản vẽ một cuộc chat**, nhớ qua các lần mở AutoCAD (bản vẽ phải được lưu). **Chat mới** mở đoạn mới.
- **Theo dõi và dừng:** dòng *"● Đang làm · thời gian · số thao tác"*, danh sách bước ✓ / ● / ⚠; **Esc** hoặc nút ■ để dừng.
- **Gửi thêm ý khi Claude đang làm:** tin chờ, tự gửi khi lượt xong (có nút **Bỏ**).
- **Thu gọn khung chat ⌄:** còn ô nhập; tự mở lại khi cần người dùng quyết.
- **Icon trên thanh trạng thái AutoCAD:** chấm xanh khi đang làm, chấm vàng khi cần xem, bong bóng khi lượt xong.
- **Giao diện theo theme AutoCAD:** màu, font, cỡ chữ lấy theo palette của AutoCAD.
- **Tạo skill từ cuộc chat**, sửa và gửi lại tin cuối, xuất cuộc chat ra `.md`.
- **Tài khoản AI:** Claude Pro / Max / Team hoặc API key Anthropic (lưu mã hóa). Thanh hạn mức, thẻ hết hạn mức có
  **Tự gửi lại lúc …**. Không chạy với ChatGPT hay Gemini.
- **Gửi báo cáo lỗi:** một file `.zip` trên Desktop (thông tin máy, log, tự kiểm tra), không có chat, bản vẽ, key.

### 2.8 Lệnh gõ trong AutoCAD

| Lệnh | Việc |
| --- | --- |
| `CC`, `CLAUDECHAT`, Ctrl+Shift+Space | Mở khung chat |
| `CLAUDECHATRESTART` | Khởi động lại trợ lý |
| `CLAUDECHATUPDATE` | Tải bản mới nhất (cài khi đóng AutoCAD). Từ 0.9.10 đọc đúng file phiên bản mới |
| `CLAUDECHATSELFTEST` | Tự kiểm tra plugin trên bản vẽ tạm, báo cáo ✓ / ✗ trong Notepad |
| `CLAUDECHATLOG` | Mở thư mục log |

## 3. Cài đặt, kích hoạt, cập nhật

### 3.1 Bộ cài

- Một file `ClaudeCAD-Setup.exe` (~141,5 MB), kèm sẵn Node.js và Claude Code. Không cần quyền admin.
- Bộ cài chưa ký số: Windows hiện *"Windows protected your PC"* thì bấm **More info → Run anyway**.
- Hai trang cần chú ý: **Kích hoạt** và **Đăng nhập Claude ngay** (trang cuối).
- Cài ngầm nhiều máy: `ClaudeCAD-Setup.exe /VERYSILENT /KEY=<key của đúng máy đó>`.
- **Cài đè khi AutoCAD đang mở** (0.9.7): hộp tiếng Việt *Retry / Cancel*; bộ cài tự dừng tiến trình trợ lý của
  ClaudeCAD còn chạy, không đụng Node.js khác trên máy.
- **Gỡ cài đặt** (0.9.9): bộ cài báo về máy chủ, cột **Đã gỡ lúc** trong Sheet ghi giờ gỡ (chỉ ghi chú, không khóa).

| AutoCAD | Bản build của plugin |
| --- | --- |
| 2022, 2023, 2024 | .NET Framework 4.8 |
| 2025, 2026 | .NET 8 |
| 2027 (chưa thử máy thật) | .NET 10 |

Không chạy trên AutoCAD LT.

### 3.2 Kích hoạt theo máy

| Bước | Chi tiết |
| --- | --- |
| Mã máy | Mỗi máy có mã `CC-XXXX-XXXX-XXXX`. Cài lại Windows / thay mainboard thì mã đổi, máy xin duyệt lại |
| Xin duyệt | Bộ cài hiện mã máy và dòng liên hệ Zalo của chủ plugin; tự gửi yêu cầu: một dòng **Chờ duyệt** trong Sheet và một email (kèm KEY dự phòng) |
| Duyệt qua Sheet (khuyên dùng) | Đổi ô **Trạng thái** thành `Active`. Lần kiểm tra kế tiếp máy tự dùng được, hoặc khách bấm **Kiểm tra lại**. Không cần key |
| Gửi key qua Zalo | Khách dán key vào ô **Key kích hoạt** (bộ cài hoặc thẻ 🔒 trong khung chat). Key chỉ dùng trên đúng máy đó |
| Khóa máy | Đổi thành `Disabled`: máy bị khóa ở lần kiểm tra kế tiếp, khung chat hiện thẻ **🔒 tạm khóa**. Đổi lại `Active` là dùng tiếp |
| Kiểm tra định kỳ | Mỗi lần mở AutoCAD và **mỗi giờ** một lần (từ 0.9.9; trước là 6 giờ). Câu trả lời có chữ ký số |
| Mất mạng | Dùng tối đa **7 ngày** từ lần kiểm tra thành công gần nhất, rồi tự khóa. Vặn lùi đồng hồ cũng bị phát hiện |
| Máy không có mạng | Chạy hàm `taoKeyThuCong` trong Apps Script: email về có KEY và **mã cho máy không có mạng**. Máy này không bị khóa từ xa; chỉ cấp cho máy thật sự không có mạng |

- Ô Trạng thái chỉ nhận `Active` / `Disabled`; gõ sai gì cũng coi là Chờ duyệt (máy bị khóa).
- Tên máy, user Windows do máy kia tự khai: xác nhận người xin qua Zalo trước khi duyệt.

### 3.3 Thời hạn sử dụng cho từng máy (0.9.12)

| Chủ plugin làm trên Sheet | Máy khách thấy gì |
| --- | --- |
| Cột **Thời hạn** ▾: `3 ngày` / `7 ngày` / `15 ngày` / `30 ngày` / `Vĩnh viễn` | Bắt đầu đếm từ lúc chọn |
| Để trống | Như trước: dùng vĩnh viễn |
| Đổi mốc, hoặc **chọn lại đúng mốc cũ** | Tính lại từ hôm đổi, tức là **gia hạn** |
| Sửa tay ô **Ngày bắt đầu** | Hết hạn tính lại theo ngày đã sửa |
| — | Thẻ ⏳ báo trước, mỗi mốc **một lần**: máy 30 ngày báo khi còn 15, 7, 3, 1 ngày; máy 7 ngày báo khi còn 3, 1 ngày… ⚙ hiện số ngày còn lại |
| — | **Hết hạn → khung chat khóa đúng giờ**, kể cả đang mở AutoCAD hay mất mạng: *"Hết thời hạn sử dụng… để gia hạn"*. Bản vẽ và AutoCAD không bị ảnh hưởng |
| Gia hạn | Máy mở lại ở lần kiểm tra kế tiếp (mỗi giờ, hoặc bấm **Kiểm tra lại**) |

- Máy chủ tự ghi **Ngày bắt đầu**, **Hết hạn**, **Còn lại (ngày)** (tô cam khi còn ≤ 3 ngày, đỏ khi hết hạn). Hết hạn
  **không đổi** ô Trạng thái.
- Email thứ Hai có thêm mục "Sắp hết hạn (≤ 7 ngày)" và "Đã hết hạn"; trang Nhật ký ghi mỗi lần đổi thời hạn.
- Máy cài bản ≤ 0.9.11: hết hạn vẫn bị khóa ở lần kiểm tra trực tuyến kế tiếp, nhưng không có thẻ đếm ngày.
- ⚠️ Đây là phần khóa máy và **chưa thử trên máy thật**: thử K-25 … K-29 trên một máy của chủ plugin trước khi đặt hạn
  cho máy khách (dùng mốc `3 ngày` và sửa tay Ngày bắt đầu lùi để thử nhanh).

### 3.4 Cập nhật plugin và thông báo theo máy (0.9.9 – 0.9.10)

- **Tự cập nhật chung:** khung chat tự kiểm tra bản mới nhất trên GitHub (`latest.json`); lệnh `CLAUDECHATUPDATE` tải
  và cài khi đóng AutoCAD.
- **Chủ plugin chọn cho từng máy** trong Sheet:
  - **Cập nhật lên bản** ▾ (danh sách các bản đã phát hành, máy chủ tự đọc từ GitHub tối đa 6 giờ / lần);
  - **Kiểu thông báo** ▾, áp cho cả bản đã chọn lẫn bản mới nhất tự động:

| Kiểu thông báo | Máy khách thấy |
| --- | --- |
| Để trống | Bản đã chọn: thẻ "Có phiên bản X" + nút **Tải về**. Bản mới nhất: dòng ghi chú + gợi ý gõ `CLAUDECHATUPDATE` |
| `Không báo` | Không hiện gì (vẫn kiểm tra ngầm) |
| `Chỉ báo` | Thẻ "Có phiên bản X", không có nút |
| `Báo + nút Tải về` | Thẻ + nút **Tải về** và **Để sau** |

- Nút **Tải về** mở trình duyệt tải bộ cài; **chỉ hiện khi bộ cài của bản đó có thật** trên GitHub (0.9.10). Link tải
  do plugin **tự ghép** từ số phiên bản, cố định repo dự án; máy chủ không gửi link.
- **Phiên bản tối thiểu** (ô B3 trang Tổng quan): máy chạy bản thấp hơn thì thẻ nhắc nổi bật hơn (chỉ nhắc, không khóa).
- **Tin nhắn tới từng máy:** gõ vào cột **Thông báo** (tối đa 500 ký tự, chữ thường, không link bấm được). Máy hiện tin
  **một lần**; cột **Thông báo đã gửi lúc** ghi giờ gửi. Sửa nội dung là tin mới.
- Quy ước từ 30/11: **không đăng lại bộ cài dưới số đã phát hành** (vụ 0.9.9 đăng 2 lần khiến máy cài bản đầu không
  được báo cập nhật).

## 4. Skill

Skill là file `.md` mô tả chuẩn vẽ: bảng layer, chiều cao chữ, quy cách, quy trình. Claude vẽ theo skill đang dùng.
Skill có thể soạn bằng **Word** (khách) hoặc **Google Docs** (chủ plugin, qua Sheet); plugin vẫn lưu thành `SKILL.md`.

### 4.1 Thư viện và skill theo từng đoạn chat

- **Thư viện:** mọi skill đã có trên máy.
- **Mỗi đoạn chat có bộ skill riêng.** Nút ✦ **Skill (N)** có phần *Đang dùng* (✓, nút **−**) và *Thư viện* (nút **+**).
  Mỗi skill có nút **⌄** (xem) và **Sửa ▾**.
- Đoạn chat mới dùng skill của đoạn chat gần nhất.
- Có thể nhờ *"tạo skill từ cuộc chat này"*: Claude soạn bản nháp để xem / sửa rồi thêm vào plugin.

### 4.2 Thêm skill: file `.md` hoặc Word `.docx`

Bấm **＋ Add skill**, chọn một hoặc nhiều file. Trùng tên skill đã có thì plugin hỏi có thay không.

| File Word `.docx` | Chi tiết |
| --- | --- |
| Giữ được | Tiêu đề (Heading 1–6); chữ đậm / nghiêng; danh sách; bảng; chữ của link; tracked changes lấy bản đã chấp nhận |
| Bảng layer | Bảng có cột **Layer** tự thành **Bảng layer chuẩn**, nên áp chuẩn và tự kiểm vẫn chạy |
| Bị bỏ, có báo | Ảnh / hình vẽ, hộp chữ, chú thích, công thức. Ô gộp được tách ra |
| Chưa có phần đầu | Plugin mở hộp thoại **Tên** + **Mô tả** (20–1024 ký tự) |
| Giới hạn | File tối đa 10 MB; kết quả tối đa 45.000 ký tự. File `.doc` cũ: lưu lại thành `.docx` |

### 4.3 Xem và sửa skill

- **Xem ⌄:** nội dung skill hiện ngay trong danh sách (Markdown đã định dạng), chỉ xem.
- **Sửa ▾:** mở bằng ứng dụng mặc định, ứng dụng khác, hoặc Word (plugin chuyển qua lại `.md` ↔ `.docx` và kiểm lại
  bảng layer khi lưu). Plugin nhớ lựa chọn.

| Skill | Lưu thì sao |
| --- | --- |
| **You** | Ghi thẳng vào skill đó, Claude dùng bản mới từ tin tiếp theo |
| **Default / Admin** | Plugin mở **bản sao**, bản gốc không bị ghi. Lưu xong hiện hộp **"Tạo skill mới"** (Tên gợi ý `<tên>-sua`, Mô tả lấy từ bản gốc). Đoạn chat hiện tại chuyển sang skill mới |

Sửa thẳng file gốc ngoài plugin (Explorer, Notepad…) thì phần sửa chuyển sang `<tên>-sua`, bản gốc được khôi phục.

### 4.4 Nhãn

| Nhãn | Nghĩa |
| --- | --- |
| **Admin** | Chủ plugin gửi tới máy đó qua Google Sheet (nội dung dán thẳng hoặc link Google Docs) |
| **Default** | 3 skill mẫu đi kèm plugin |
| **You** | Khách tự thêm, hoặc skill mới tạo từ bản sửa của skill Default / Admin |

### 4.5 Đẩy skill theo máy

- Nhập skill vào trang **Skill** của Sheet, rồi gán cho từng mã máy ở trang **Gán skill** với **Thêm / Ẩn / Xóa**.
- Máy khách tự nhận ở lần kiểm tra kế tiếp (mở AutoCAD, mỗi giờ, hoặc **Kiểm tra lại**), có toast báo.
- Chỉ máy **Active** nhận. Mỗi máy tối đa **20 skill**, mỗi skill **45.000 ký tự**, tổng **400 KB**.
- Gói skill có **chữ ký số** và **chống gửi lại gói cũ**. Skill mới gửi tới **không tự bật**: khách bấm **+** để dùng.
- Trùng tên với skill của khách: giữ cả hai, bản của chủ plugin ở `<tên>-admin`.
- **Ẩn:** skill biến khỏi danh sách, Claude không nạp nữa. Chọn lại **Thêm** là hiện lại.
- **Soạn trên Google Docs:** dán link doc vào ô Nội dung; máy chủ đọc doc (quyền chỉ xem Drive), ký số rồi đẩy đi.
  **Máy khách không bao giờ tự tải link.** Phiên bản tự theo giờ sửa cuối của doc.

### 4.6 Skill mẫu

| Skill | Dùng cho |
| --- | --- |
| `ve-kien-truc` | Mặt bằng kiến trúc: trục, cột, tường 220 / 110, cửa, kích thước, tên phòng. Hướng dẫn dùng `draw_wall` / `draw_grid` |
| `ve-mep` | Điện (chiếu sáng, ổ cắm, máng cáp) và cấp thoát nước |
| `ve-ha-tang` | Đường, lý trình, cao độ, cống, ranh giới, bảng tọa độ |

- **Hỏi thông số trước khi vẽ** (0.9.11): trước lần vẽ đầu trong đoạn chat, Claude đọc bản vẽ rồi gửi danh sách thông
  số đánh số kèm giá trị mẫu (kiến trúc 7 dòng, MEP 6, hạ tầng 6 kể cả gốc tọa độ) và **chờ người dùng trả lời**.
  - Không hỏi lại thông số đã có trong yêu cầu, ô Tỷ lệ, Ghi chú dự án hoặc đã xác nhận.
  - Người dùng nói *"vẽ theo mẫu"* thì thôi hỏi. Việc lớn thì câu hỏi nằm trong thẻ Kế hoạch. Chỉ đọc / sửa nhỏ thì
    không hỏi.
  - Giá trị đổi được lưu theo đoạn chat (mục 2.3).
- Có danh mục chuẩn bị, dựng hình bằng offset / trim / bắt điểm, kiểm tra trước khi báo xong, lỗi hay gặp, mẫu báo cáo.
- **Số liệu vẫn là số mẫu**, chưa theo chuẩn công ty. Skill mẫu có sẵn trong thư viện nhưng **không tự dùng**.
- **Tự cập nhật:** lần mở AutoCAD đầu sau khi cập nhật, skill mẫu khách chưa sửa được thay bằng bản mới. Bản `<tên>-sua`
  khách đã sửa trước đây **không có** bước hỏi thông số.
- Bảng chữ theo tỷ lệ in hiện chỉ có ở skill kiến trúc, nên kiểm chiều cao chữ / dim chưa chạy với MEP và hạ tầng.

### 4.7 Skill tốt nên có

Quy trình chuẩn bị (kèm bước hỏi thông số); **Bảng layer chuẩn** đúng định dạng; bảng **Chữ và kích thước theo tỷ lệ
in**; cách dựng hình; ví dụ hoàn chỉnh; mục kiểm tra trước khi báo xong (có thể ghi `Ngưỡng khe hở: <số> mm`); lỗi hay
gặp; mẫu báo cáo cuối lượt. Chi tiết: `skills/README.md`.

## 5. Tự kiểm bản vẽ

**Luồng một lượt:** Claude vẽ / sửa → định báo xong → plugin chặn lại nếu chưa chạy *Tự kiểm bản vẽ*
(`verify_drawing`) → còn lỗi thì Claude sửa → tối đa **2 vòng** → cuối lượt có thẻ **Tự kiểm**, ví dụ
*"Tự kiểm: 24 đối tượng · 0 lỗi ✓"*. Còn lỗi thì Claude phải liệt kê trong câu trả lời.

- Chỉ kiểm đối tượng của lượt đó và vùng lân cận. Không kiểm khi lượt chỉ hỏi / đo, khi **Chỉ xem**, hoặc khi bấm **Dừng**.
- Lỗi an toàn tự sửa ngay, chỉ trên đối tượng của lượt đó, vẫn hoàn tác bằng một lần `U`.
- So với bảng skill **đã đè thông số người dùng xác nhận trong chat** (0.9.11).

**16 mã lỗi:**

| Mã | Dò gì | Tự sửa |
| --- | --- | --- |
| `GAP` | Hai đầu nét gần chạm mà không chạm (mặc định dưới 10 mm, skill / chat đổi được ngưỡng) | Có |
| `OVERSHOOT` | Đầu nét vượt qua nét khác một đoạn ngắn | Không |
| `OPEN_POLY` | Polyline đầu ≈ cuối mà chưa đóng | Có |
| `ZERO_LEN` | Nét / cung dài bằng 0 | Có |
| `DUPLICATE` | Hai đối tượng trùng y hệt | Có |
| `OVERLAP` (0.9.9) | Đoạn thẳng cùng layer, cùng phương, chồng một phần (gợi ý dùng `overkill_entities`) | Không |
| `NONZERO_Z` (0.9.9) | Đối tượng có cao độ Z khác 0 | Không |
| `ARC_MISMATCH` | Đầu cung không chạm nét nào (cung cửa không chạm mép lỗ) | Không |
| `LAYER_0` | Đối tượng trên layer `0` hoặc `Defpoints` | Không |
| `TEXT_OVERLAP` | Chữ / dim đè nhau | Không |
| `STRAY` | Đối tượng lạc xa cụm chính | Không |
| `COUNT` | Số đối tượng theo layer khác với số Claude khai trước khi vẽ | Không |
| `LAYER_UNKNOWN` | Layer ngoài bảng chuẩn | Không |
| `PROP_OVERRIDE` | Màu / nét gán riêng cho đối tượng, khác layer | Không |
| `TEXT_HEIGHT` | Chiều cao chữ sai so với bảng chữ × tỷ lệ in | Không |
| `DIM_STYLE` | Kiểu kích thước sai tỷ lệ / chiều cao chữ dim | Không |

4 mã cuối chỉ chạy khi skill đang dùng có bảng chuẩn. Thiết kế đầy đủ: `docs/ke-hoach-tu-kiem.md`.

## 6. Máy chủ Google

Máy chủ kích hoạt là một **Google Apps Script gắn với Google Sheet "ClaudeCAD – Thiết bị"**, chạy trên tài khoản
Google của chủ plugin.

### 6.1 Các trang trong Sheet

| Trang | Có gì | Chủ plugin làm gì |
| --- | --- | --- |
| **Thiết bị** | Mã máy · Thiết bị · User Windows · Ngày xin · Ngày kích hoạt · Trạng thái · Lần cuối dùng · Phiên bản · Ghi chú · Cập nhật lên bản · Kiểu thông báo · Thông báo · Thông báo đã gửi lúc · Đã gỡ lúc · Thời hạn · Ngày bắt đầu · Hết hạn · Còn lại (ngày) | Duyệt / khóa, chọn bản cập nhật, kiểu thông báo, gửi tin, đặt thời hạn. Máy lâu không dùng tự tô **vàng** (≥ 7 ngày) / **đỏ** (≥ 30 ngày) |
| **Skill** | Tên · Phiên bản · Nội dung SKILL.md · Ghi chú | Mỗi dòng một skill: dán toàn bộ file, hoặc đúng một link Google Docs. Nội dung dán thẳng: sửa thì tăng Phiên bản |
| **Gán skill** | Mã máy · Tên skill · Hành động · Ghi chú | Mỗi dòng một skill cho một máy: **Thêm / Ẩn / Xóa** |
| **Phiên bản** (0.9.9) | Danh sách các bản đã phát hành | Máy chủ tự điền từ GitHub (tối đa 6 giờ / lần). Muốn đọc ngay: chạy hàm `caiDat` |
| **Tổng quan** (0.9.9) | Số máy theo trạng thái, theo phiên bản; máy ở bản cũ; máy lâu không dùng. Ô **Phiên bản tối thiểu** (B3), **Bản mới nhất** (B4) | Xem nhanh; đặt phiên bản tối thiểu |
| **Nhật ký** (0.9.9) | Giờ, mã máy, cột, cũ → mới; xin key, kích hoạt, thông báo đã gửi, gỡ cài đặt, đổi thời hạn | Xem lại lịch sử (giữ 5.000 dòng mới nhất) |

- **Máy chủ tìm cột theo tên tiêu đề** (0.9.9): chèn hay đổi thứ tự cột không làm đọc nhầm. Đừng đổi chữ ở dòng tiêu đề.
- **Số phiên bản giữ dạng chữ** (30/11): Sheet không còn tự đổi "0.9.8" thành ngày tháng.
- **Email tóm tắt thứ Hai 8:00:** máy mới, máy lâu không dùng, máy ở bản cũ, máy đã gỡ, máy sắp / đã hết hạn. Bật một
  lần bằng hàm `batEmailHangTuan`.
- Chống spam: tối đa 30 máy mới mỗi giờ, 10 email mỗi giờ, 40 email mỗi ngày.

⚠️ **Ai sửa được bảng tính hoặc doc Google Docs đã gán là đẩy được chỉ dẫn / tin nhắn tới máy khách.** Chia sẻ Sheet
chỉ quyền **Người xem**; chỉ dùng doc do chính tài khoản chủ plugin tạo, chia sẻ **Hạn chế**.

### 6.2 Các file Apps Script

| File | Chứa gì | Khi nâng cấp |
| --- | --- | --- |
| `BiMat.gs` | Phần bí mật của máy chủ | **Không đụng tới.** Không chia sẻ, không đưa lên GitHub |
| `Code.gs` | Phần xử lý, không chứa bí mật | Dán đè nguyên văn bản mới từ repo (`activation/apps-script/Code.gs.template`) |
| `appsscript.json` | Khai các quyền hẹp: bảng tính này, gửi email, **chỉ xem** Drive, gọi dịch vụ ngoài, **trình kích hoạt** (0.9.9, cho email thứ Hai) | Chỉ thêm / sửa khóa `oauthScopes` |

Nâng cấp máy chủ: thay `Code.gs` → Lưu → chạy `kiemTra` → **Triển khai → Quản lý việc triển khai → ✏️ → Phiên bản
mới**. Link máy chủ giữ nguyên. Đừng bấm "Tùy chọn triển khai mới". Kiểm: mở link máy chủ thêm `?action=ping`, phải thấy
`"ready":true`. Hướng dẫn từng bước có link: `activation/README.md`.

Đã cập nhật: 0.9.8 (25/11), quản lý thiết bị bản 2 (30/11), sửa số phiên bản dạng chữ (30/11), thời hạn sử dụng (đã
chạy, kiểm 02/12).

## 7. Bảo mật và giới hạn

### 7.1 Những gì được bảo vệ

- **Giấy phép theo máy, có chữ ký số.** Chép thư mục plugin sang máy khác vẫn bị hỏi kích hoạt.
- **Mọi thứ máy chủ gửi xuống đều có chữ ký** và chống gửi lại bản cũ: trạng thái, gói skill, thông báo / tin nhắn
  (0.9.9), thời hạn (0.9.12).
- **Plugin không nhận link từ máy chủ:** link tải bộ cài do plugin tự ghép từ số phiên bản; tin nhắn hiện chữ thường.
- **Link máy chủ nằm sẵn trong plugin;** chống vặn lùi đồng hồ để kéo dài 7 ngày mất mạng hay thời hạn.
- **Máy khách không tải link Google Docs**; chỉ máy chủ đọc, bằng quyền chỉ xem Drive.
- **File Word được kiểm trước khi chuyển** (chặn nội dung lạ, giới hạn kích thước).
- **API key của khách** lưu mã hóa theo tài khoản Windows. Báo cáo lỗi che key và mã đăng nhập.
- **Dữ liệu bản vẽ không phải lệnh:** chữ có sẵn trong bản vẽ không điều khiển được Claude. Claude chỉ được đọc thư mục skill.

### 7.2 Giới hạn đã biết

| Giới hạn | Ý nghĩa |
| --- | --- |
| Mã nguồn đang công khai | Người biết lập trình có thể sửa mã bỏ bước kiểm tra rồi tự build lại. Khóa máy, thời hạn chỉ chặn được người dùng thông thường |
| Người rành kỹ thuật | Xóa file trạng thái thì được thêm tối đa 7 ngày (với Disabled và cả thời hạn) |
| Ai sửa được bảng tính / doc đã gán | Đẩy được chỉ dẫn cho Claude và tin nhắn tới máy khách |
| Mã máy không phải bí mật | Người biết mã máy Active tải được skill gán cho máy đó: không đưa dữ liệu riêng vào skill |
| Tin "đã gỡ" | Có thể bị giả mạo, nên chỉ là ghi chú, không khóa |
| Danh sách lệnh | 134.468 / 135.000 ký tự: thêm lệnh mới phải rút gọn mô tả trước |
| Cần mạng và hạn mức | Phụ thuộc hạn mức tài khoản Claude; mỗi lượt tốn hơn bản 0.9.8 khoảng 15 % phần danh sách lệnh |
| Kiểm thật | Mọi phần từ 0.9.6 mới qua test tự động và CI (mục 9) |

## 8. Lệnh của chủ plugin trong Apps Script

| Hàm | Khi nào chạy |
| --- | --- |
| `kiemTra` | Sau mỗi lần dán `Code.gs` mới, **trước** khi tạo Phiên bản mới: tự dựng trang / cột còn thiếu và tự kiểm |
| `caiDat` | Dựng lại các trang (giữ dữ liệu), đọc ngay danh sách phiên bản từ GitHub |
| `batEmailHangTuan` / `tatEmailHangTuan` | Bật / tắt email tóm tắt thứ Hai |
| `taoKeyThuCong` | Cấp key thủ công, kèm mã cho máy không có mạng |

## 9. Bộ cài 0.9.12

| | |
| --- | --- |
| Nguồn | `main` @1c0a93b (PR [Tieudao-dot/Agent-to-Autocad#17](https://github.com/Tieudao-dot/Agent-to-Autocad/pull/17)) |
| CI | Run [46678382891](https://github.com/Tieudao-dot/Agent-to-Autocad/actions/runs/46678382891) (phát hành, xanh); CI nhánh run 46676470788 xanh |
| Link tải | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/ClaudeCAD-Setup.exe |
| Trang phát hành | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/tag/v0.9.12 |
| Kích thước `Setup.exe` | 141.530.961 byte |
| SHA-256 | `3B4DF1EE452FD644F4AAE0404703033D7E4DB9B0798D365E33BDF94374671EBD` |
| Test tự động | Lõi 345, trợ lý 234 |

Kiểm file tải về: mở PowerShell trong thư mục chứa file, chạy `Get-FileHash .\ClaudeCAD-Setup.exe`, so với mã trên.

### Chưa thử trên máy thật

| Bản | Mục | Hướng dẫn thử |
| --- | --- | --- |
| 0.9.12 | Thời hạn: thẻ ⏳, khóa đúng giờ, khóa khi mất mạng, gia hạn | `docs/test-log.md` K-25 … K-29 |
| 0.9.11 | Skill mẫu hỏi thông số → trả lời đổi cỡ chữ → vẽ → tự kiểm không báo lỗi thừa | `docs/checklist-thu-that.md` phần K (K1–K6), `docs/test-log.md` TS-1 … TS-6 |
| 0.9.9 – 0.9.10 | Quản lý thiết bị bản 2: thẻ "Có phiên bản X" + Tải về, tin nhắn, kiểm tra mỗi giờ, báo gỡ | `docs/test-log.md` K-17 … K-23 |
| 0.9.9 | 10 lệnh vẽ 2D mới, hatch bằng điểm, undo N lượt, 2 mã tự kiểm mới | `docs/checklist-thu-that.md` phần J (J1–J23) |
| 0.9.8 | Skill từ `.docx`, Sửa ▾, Mở bằng Word, nút ⌄, skill từ Google Docs | `skills/README.md`, `activation/README.md` |
| 0.9.6 – 0.9.7 | Đẩy skill theo máy; tự kiểm, bắt điểm, áp chuẩn; cài đè khi AutoCAD đang mở | `docs/ke-hoach-day-skill.md` mục 6, checklist phần I, test-log I-6 |
| Chung | Lượt thử đầy đủ (~20 phút): cài + kích hoạt, đăng nhập, vẽ, xác nhận, hoàn tác, giao diện, skill / macro, AutoCAD 2026 / 2027 | `docs/checklist-thu-that.md` phần A–H |

## 10. Lịch sử phiên bản

| Phiên bản | Nội dung chính | Trạng thái |
| --- | --- | --- |
| **0.9.12** | Thời hạn sử dụng cho từng máy (3 / 7 / 15 / 30 ngày / vĩnh viễn), thẻ ⏳, khóa đúng giờ | Đang phát hành (01/12/2026, PR #17) |
| **0.9.11** | Skill mẫu hỏi thông số trước khi vẽ; `set_chat_standard` (thông số đã xác nhận theo đoạn chat) | Phát hành 01/12/2026 (PR #16) |
| **0.9.10** | Như 0.9.9 + nút Tải về chỉ hiện khi bộ cài có thật; `CLAUDECHATUPDATE` đọc file phiên bản mới. Ra số mới để máy 0.9.9 được báo cập nhật | Phát hành 30/11/2026 (PR #15) |
| **0.9.9** | 10 lệnh vẽ 2D mới, tự kiểm 16 mã (29/11). Đăng lại 30/11 có thêm quản lý thiết bị bản 2 | Phát hành 29/11 và 30/11/2026 (PR #11, #12) |
| **0.9.8** | Skill từ `.docx`; skill soạn trên Google Docs qua Sheet; Sửa ▾ chọn cách mở; nút ⌄ xem skill | Phát hành 25/11/2026 (PR #9) |
| **0.9.7** | Cài đè khi AutoCAD đang mở: hộp tiếng Việt Retry / Cancel | Phát hành 22/11/2026 (PR #8) |
| **0.9.6** | Đẩy skill theo máy, nhãn Admin / Default / You; tự kiểm 14 mã; bắt điểm; áp chuẩn lúc vẽ; skill mẫu tự cập nhật | Phát hành 22/11/2026 (PR #7) |
| **0.9.5** | Khóa key theo máy + quản lý thiết bị trên Google Sheet; ~30 bản sửa sau rà soát; skill theo đoạn chat; AutoCAD 2026 / 2027; giao diện kiểu palette AutoCAD | Phát hành 18/11/2026 |
| 0.9.3 | Đăng nhập Claude ngay trong bộ cài; bộ cài nhẹ hơn | Phát hành 09/11/2026 |
| 0.9.0 – 0.9.2 | `CLAUDECHATSELFTEST`; toast; báo hạn mức; Gửi báo cáo lỗi; cài 3 bước kèm Node.js | Đã phát hành |
| 0.3.0 – 0.8.0 | Bộ cài + cập nhật tự động; khung chat; + Add skill; macro, mẫu lệnh, Chỉ xem, ghi chú dự án; biết phần sửa tay; chọn layer rồi chat | Đã phát hành |

## 11. Việc còn mở

| Việc | Tình trạng |
| --- | --- |
| Thử thật 0.9.6 – 0.9.12 | Chưa làm (danh sách ở mục 9). Ưu tiên K-25 … K-29 (thời hạn) trước khi đặt hạn cho khách |
| Máy đã đổi `Disabled` vẫn dùng được (từ 18/11) | Còn gặp thì gửi mã máy `CC-…` cho thread bảo mật |
| Số liệu chuẩn công ty cho 3 skill mẫu | Không bắt buộc; gửi tài liệu chuẩn cho thread nghiên cứu Skill khi muốn. Kèm bảng chữ theo tỷ lệ in cho MEP và hạ tầng |
| Danh sách lệnh sát ngưỡng 135.000 ký tự | Rút gọn mô tả trước lần thêm lệnh kế tiếp |
| Thử key K-5 … K-16; AutoCAD 2027 trên máy thật | Chưa làm |
| Kênh thử beta theo máy; tách `ChatControl.cs` | Để sau |
