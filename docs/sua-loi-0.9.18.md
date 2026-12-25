# Sổ sửa lỗi bản 0.9.18 (nhánh `claude/fix-bug-0.9.18`)

Lời chủ dự án, số đo và kết quả thử trên AutoCAD thật nằm ở `docs/feedback-0.9.18.md` (nhánh `claude/feedback-0.9.18`, do thread
Feedback ghi). Sổ này ghi nguyên nhân, cách sửa và test của từng mục.

Nhánh này gộp `claude/fix-fb-0.9.18` (FB-1, 2, 4, 5), `claude/thu-muc-lam-viec` (FB-3, 7, 8, 11, 12), bài tự kiểm Thư mục làm việc
(`claude/feedback-0.9.18`, 71ba787), rồi sửa thêm FB-1, 6, 9, 10. **Chưa mục nào được thử trên AutoCAD thật.**

| Số | Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- | --- |
| FB-1 | Giấy A3 ngang bị xoay dọc; lề 7,5 / 20 mm khi trang chưa gán máy in; `plot_pdf` coi `landscape` là góc xoay. 8 trang ngày 24/12 khớp với hai lỗi đầu: xem ghi chú FB-1 | Đặt hướng giấy theo khổ yêu cầu; gốc (0,0) của trang mới trùng góc giấy; báo nội dung tràn giấy; `repair_layouts` với `fix_paper`; `plot_pdf` ra đúng hướng và đúng phần giấy thấy trên tab | `Feedback0918Tests` | AW, BB1 |
| FB-2 | Chỉ chụp được Model | `capture_view` có `layout` | `Feedback0918Tests` | AW |
| FB-3 | Đoạn chat lưu theo đường dẫn file | Nhận ra file đổi tên bằng mã trong DWG, chỉ hỏi | `ChatKeysTests` | AF5, AF7–AF9 |
| FB-4 | Plugin không tự mở khung chat | Nhớ trạng thái, tự mở lại | `Feedback0918Tests`, UI test | AY |
| FB-5 | Chụp dựng cả bản vẽ nền; đọc DWG thư mục liền một mạch; regen lặp | Chỉ dựng phần nhìn thấy, đọc từng đoạn, gộp regen | `Feedback0918Tests` | AX |
| FB-6 | Mỗi lần kiểm quy tắc mở lại từng đối tượng của bản vẽ nền | Nhớ phần đã đọc của nền; đọc lại khi danh sách đối tượng hoặc file nền đổi | `XrefReadCacheTests` | BB2 |
| FB-7 | Đếm chung lỗi trong nền | Ghi tách của bản vẽ / trong nền | `RuleScopeTests` | AF, AR10 |
| FB-8 | Hỏi về mọi đoạn chat của bản chưa lưu | Chỉ hỏi khi trùng mã bản vẽ | `ChatKeysTests` | AF10 |
| FB-9 | "Biên bản" đọc cỡ file sau khi đã xóa; "Phiên Claude" lỗi khi chưa gửi tin nào; theme / icon chưa dựng xong lúc AutoCAD vừa mở; gắn nền cùng lỗi với FB-14; "Drawing1" (244 → 245): AutoCAD tự ghi biến `MARKUPASSISTMODE` | Đọc trước khi xóa; ghi "–" thay vì ✗ khi chưa kiểm được; ghi transaction rồi mới đọc nền | `SelfTestNotRunTests` | BB3 |
| FB-10 | **Đã xác định (25/12, trên máy chủ dự án).** Xóa một trang in, AutoCAD không báo xóa từng đối tượng trên trang; biên bản cập nhật theo sự kiện nên giữ lại chúng, lần mở sau báo là "xóa tay" | Cuối mỗi lượt đối chiếu biên bản với bản vẽ, bỏ đối tượng không còn; bỏ `BlockBegin` / `BlockEnd`; biên bản của bản trước không dùng nữa | `SnapshotVersionTests` | BB4, BB5, BE1 |
| FB-11 | Bản vẽ tạm bị coi là đã có tên | Tên không có thư mục thì không tính là file đã lưu | `ChatKeysTests` | AF11 |
| FB-12 | Đếm cả thư mục plugin, file ẩn, file khóa | Nêu riêng, không tính "không xem được" | `FolderReviewTests`; bài tự kiểm "Rà soát cả thư mục" đã siết theo cách đếm mới | AR10, BA1 |

## FB-13 đến FB-29

Lời chủ dự án và số đo: `docs/feedback-0.9.18.md` @a3f8132 (nhánh `claude/feedback-0.9.18`). **Chưa mục nào thử trên AutoCAD thật.**

| Số | Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- | --- |
| FB-13 | In "theo trang" mà vẫn đặt canh giữa + co vừa giấy; theo hiểu biết về AutoCAD thì kiểu in này không nhận hai thiết lập đó, khớp với việc `extents` in được | Theo trang thì in 1:1, không canh giữa; máy in / khổ khác của trang thì in đúng vùng giấy; nhận `scale` dạng số; lỗi in nói rõ bước hỏng | – | BC1 |
| FB-14 | Đối tượng trong nền thuộc cơ sở dữ liệu của file nền, nhưng lệnh bắt điểm tra handle trong bản vẽ đang mở | Tìm trong đúng block nền mà `list_base_entities` đã đọc | Mục "Gắn bản vẽ gốc làm nền" của `CLAUDECHATSELFTEST` | BC2, BB3 |
| FB-15 | `skills` của SDK không chặn skill có sẵn của Claude Code | `CLAUDE_CODE_DISABLE_BUNDLED_SKILLS=1` (18 → 3) và `skillOverrides` tắt nốt `design`, `doctor`, `plugin-authoring` (3 → 0) | `shipped.test.ts`: chạy phiên SDK thật, chỉ còn skill của plugin | log `init … skills=` |
| FB-16 | Chỉ mở bản vẽ cũng ghi file chat | Không tạo file khi chưa có gì để nhớ. File rỗng của bản trước: tự xóa lúc AutoCAD mở, chỉ khi không có tin, ghi chú, dự án, skill, chế độ… nào và cũ hơn một ngày. Chat có nội dung giữ nguyên, tìm bằng `CLAUDECHATHISTORY` | `Feedback0918SecondTests` | BC6 |
| FB-17 | Không có chỗ dọn | Xóa nhật ký quá 14 ngày lúc AutoCAD mở | như trên | – |
| FB-18 | `dist/dev` nằm trong bản dựng | Bỏ `src/dev` khỏi bản dựng cho bộ cài; script vẫn chạy được khi phát triển | `shipped.test.ts` | – |
| FB-19 | Chưa nghiên cứu xong | **Chưa sửa.** FB-15 bớt được một phần nhỏ | – | – |
| FB-20 | Mô tả lệnh không nói trước điều kiện | Mô tả `edit_text`, `set_chat_standard`, `set_entity_props`, `create_layout` nói rõ; `erase_entities` bỏ qua handle đã xóa. Luật chặn layer ngoài chuẩn giữ nguyên | – | BC5 |
| FB-21 | Thiếu gợi ý | Chỉ đường cho .dwg / .dxf, ảnh điện thoại, thư, file không đuôi, file nén | `FileAttachmentsTests` | – |
| FB-22 | AutoCAD hiện hộp thoại / trả lỗi chung chung khi file không ghi được | Kiểm trước: chỉ đọc, đang mở ở nơi khác, thiếu thư mục, đường dẫn chưa đủ; báo đúng lý do | `SaveCheckTests` | BC3 |
| FB-23 | So từng cặp đường | Chỉ so các đường gần nhau (lưới ô); giới hạn 8.000 → 40.000 đoạn. Kết quả trùng cách cũ trên dữ liệu ngẫu nhiên | `Feedback0918SecondTests` | – |
| FB-24 | Bỏ số thứ tư và hậu tố là cách plugin viết sẵn, khớp quy tắc "bản sửa lấy số kế tiếp" | **Không đổi code**; ghi vào `docs/ke-hoach-kenh-thu.md` | – | – |
| FB-25 | Chỉ mục có được xóa khi không dự án nào dùng thư mục (`FolderIndex.Forget`); file ghi chữ thường | Nén gzip, file của bản trước tự đổi sang dạng nén. Đo 500 file (1.962 KB chữ): 2.256 KB → 632 KB; giải nén 19 ms. Nội dung và kết quả tìm không đổi. Ghi vào mục Dữ liệu và quyền riêng tư | `Feedback0918SecondTests`, bài tự kiểm Thư mục làm việc | – |
| FB-26 | Đặt tỷ lệ / góc trước khi hatch có mẫu; diễn đàn Autodesk nêu cùng lỗi InvalidInput (**chưa xác nhận trên AutoCAD**) | Đúng thứ tự mẫu của Autodesk: thêm vào không gian → mẫu → (tỷ lệ, góc) → Associative → biên → `EvaluateHatch`; không đặt gì trước mẫu | Mục "Tô hatch" của `CLAUDECHATSELFTEST`: gọi đúng `draw_hatch`, 4 kiểu biên × 4 kiểu mẫu, bản vẽ mm và inch (32 lần) | BC4 |
| FB-27 | So đúng từng dấu | Không thấy gì và câu tìm không có dấu thì tìm lại bỏ dấu | `Feedback0918SecondTests` | BC5 |
| FB-28 | Thiếu thông tin trang | `list_layouts` / `create_layout` có hướng giấy và lề; nói rõ khi `device` không được dùng | `Feedback0918SecondTests` | – |
| FB-29 | Bản vẽ trống theo mẫu inch | CAD được dặn hỏi người dùng đổi sang mm trước khi vẽ; gắn nền có đơn vị inch thì nhắc đo thử | `Feedback0918SecondTests` | BC5 |

Sửa thêm cho mục cũ:

- **FB-6:** nạp lại nền có thể giữ nguyên handle, nên bản sửa trước có thể dùng dữ liệu cũ của nền. Dấu nhận biết nay gồm cả mã đối tượng của phiên.
- **FB-10:** bỏ `BlockBegin` / `BlockEnd` khỏi biên bản.
- **FB-13, thời gian in khoảng 28 giây:** không thấy chỗ nào trong `PlotPdf` chờ hay đặt hạn thời gian (`BACKGROUNDPLOT` = 0, in thẳng). Các lần lỗi
  InvalidInput trả về sau 17–40 ms, tức đã qua bước gán máy in và nạp danh sách khổ giấy; vậy phần lâu nằm ở lúc AutoCAD kiểm và in ra PDF. In tay qua
  COM, không qua plugin, cũng khoảng 35 giây. Nghi do AutoCAD / trình điều khiển PDF / máy in mạng của Windows, **chưa xác nhận**. Log nay có dòng
  `plot_pdf '…': … ms (…)` ghi thời gian từng bước; lần in thật kế tiếp sẽ chỉ ra bước nào giữ. Tớ không rút ngắn được gì trong code.

**25/12:** chủ dự án yêu cầu hoàn thiện 8 mục còn hở (FB-1, 9, 10, 13, 15, 16, 25, 26); bảng và ghi chú đã cập nhật theo đợt này.

## FB-30 đến FB-34 (25/12)

Bằng chứng: `docs/feedback-0.9.18.md` @46c6c02 (nhánh `claude/feedback-0.9.18`), mục "Đợt thử thứ tư", chạy trên plugin 0.9.18. **Bản sửa chưa thử trên AutoCAD thật.**

| Số | Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- | --- |
| FB-30 | Bản vẽ chưa lưu có `Database.Filename` là file mẫu, nên ghép sai đường dẫn nền và không nhận ra nền đã gắn | So theo file AutoCAD thật sự nạp cho nền; nền chưa nạp mới ghép đường dẫn | `Feedback0918SecondTests`; mục "Gắn bản vẽ gốc làm nền" của `CLAUDECHATSELFTEST` | BF1 |
| FB-31 | Phạm vi chỉ tính từ điểm đầu / cuối / điểm chèn | Lấy khung bao thật khi đọc file, trừ đường thẳng, đường tròn, điểm (đã đủ số); bỏ xref, proxy, XLINE / RAY, khung bao rỗng | `Feedback0918SecondTests` | BF2 |
| FB-32 | Mọi lỗi đọc thuộc tính, kể cả file không có, bị coi là "ẩn" | Chắc chắn không có file thì báo không có; tên thuộc loại bị chặn vẫn nhận cùng một câu dù có hay không; không đủ quyền vẫn là không đọc được | `Feedback0918SecondTests` | BF3 |
| FB-33 | "in" đứng đầu câu luôn là lệnh in | Xét chữ đứng sau: in đậm / nghiêng / hoa / thường là kiểu chữ, có dấu lẫn không dấu. "in dầm", "in hoá đơn", "in thường ngày" vẫn là lệnh in. Bổ sung: "tạo trang in A3" là danh từ, không phải lệnh in | `PrintIntentTests` | – |
| FB-34 | Quy tắc mật độ luôn tính cho bản vẽ đang mở, kể cả khi phòng và thiết bị đều ở nền; mây khoanh cả vi phạm trong nền | Theo lựa chọn của chủ dự án "Tách hẳn phần nền": mây chỉ khoanh vi phạm của bản vẽ đang mở; phòng ở nền mà bản vẽ này chưa có thiết bị loại đó thì xếp "trong nền", có ít nhất một thì tính cho bản vẽ; phòng vẽ ở bản vẽ này luôn tính cho bản vẽ | `RuleScopeTests` (Density…, Marks…) | BF4 |

- **FB-31, thời gian đọc:** 0.9.18 đọc 60.000 nét trong 0,2 giây. Nay polyline, chữ, block phải hỏi thêm khung bao, **chưa đo** trên AutoCAD (BF2); giới hạn thời gian đọc có sẵn vẫn giữ.
- **FB-33, "in dam" gõ không dấu:** có thể là "in đậm" hoặc "in dầm"; coi là kiểu chữ, CAD sẽ hỏi lại nếu người dùng thật sự muốn in.

## FB-35 đến FB-39 (25/12)

Bằng chứng: `docs/feedback-0.9.18.md` @c8a489c (nhánh `claude/feedback-0.9.18`), mục "Đợt E". **Bản sửa chưa thử trên máy Windows / AutoCAD thật.**

| Số | Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- | --- |
| FB-35 | Dò khoảng trên chữ đã bỏ dấu phẩy: "0,9" thành 9 | Dò trên chữ còn nguyên dấu phẩy / chấm; nhận thêm "0,9 – 1,2 m", "0,9 m đến 1,2 m". Hai đầu khác đơn vị thì để làm ghi chú, không đoán. Kèm lỗi cùng chỗ: "≤ 12,5 m2" nhập lại bị thành ghi chú vì số 2 của "m2" | `Feedback0918ThirdTests`: nhập khoảng, xuất `.md` / `.docx` rồi nhập lại ra đúng số | BG1 |
| FB-36 | Lấy nguyên chữ của trang PDF, không có xuống dòng | Ghép chữ thành dòng theo vị trí trên trang: câu bị ngắt dòng được nối lại có dấu cách, tiêu đề điều khoản đứng riêng, hàng của bảng nằm trên một dòng, hai cột đọc lần lượt. Chỉ mục cũ tự lập lại | `Feedback0918ThirdTests` (Pdf…); xem tay hai PDF in từ Chromium và LibreOffice | BG2 |
| FB-37 | "3. Quy định…" rơi vào nhánh "tiêu đề khác", cấp 2 | Tiêu đề đánh một số là cấp 1 | `Feedback0918ThirdTests` | BG3 |
| FB-38 | Dò số theo đúng chữ gõ vào | Số kèm đơn vị dài được tìm cả các cách viết khác: liền / cách, chấm / phẩy, m / cm / mm. Kết quả ghi "cùng số đo" và xếp sau kết quả đúng chữ | `Feedback0918ThirdTests` (Search…) | BG4 |
| FB-39 | Chỉ so chiều rộng khi câu có chữ "rộng" | Cửa đi / cửa sổ ghi "700x2100": số đầu là chiều rộng, so với quy tắc chiều rộng của loại cửa đó | `Feedback0918ThirdTests` (DoorSize…) | BG5 |

- **FB-35, bộ quy tắc đã nhập bằng 0.9.18:** số sai đã lưu trong bộ thì **không tự sửa được**. Bộ nào nhập từ bảng Word / `.md` có khoảng số thập phân cần mở ra kiểm lại hoặc nhập lại.
- **FB-36:** PDF scan vẫn không đọc được. PDF có bố cục lạ (chữ xoay, bảng mỗi ô nhiều dòng) có thể còn ghép chưa đúng; 20 file PDF thật của chủ dự án chưa được chạy qua bản sửa.
  Bộ quy tắc cũ có câu gốc chép từ chữ dính vẫn dò ra trong file (có test).
- **FB-39:** chỉ áp cho cửa. Kích thước "700x2100" của vật khác không rõ số nào là chiều rộng nên không hỏi; kiểm bản vẽ sau lượt vẽ vẫn bắt.

## Nút "⤢ Mở rộng" (25/12, chưa có số FB)

Nguồn: chủ dự án báo qua thread QnA: tin dài thì nút mở cửa sổ lớn nằm tít trên cùng, khó dùng; icon phải đi kèm chữ. **Chưa thử trên AutoCAD thật.**

| Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- |
| Nút chỉ có ở dòng tên "CAD" đầu tin / góc trên của thẻ; trả lời xong khung chat đứng ở cuối tin | Nút ghi "⤢ Mở rộng". Đầu tin cuộn khuất thì nút theo ở góc phải trên vùng đang xem; có thêm nút ở hàng nút cuối tin và cuối thẻ dài. Vùng chat hẹp dưới 320 thì chỉ còn icon, có tooltip | `CardWindowUiTests`: tin dài, khung hẹp, thẻ dài (chạy trên CI Windows) | BH |

- Điều kiện hiện như cũ: tin có bảng hoặc dài quá nửa vùng chat. Thẻ vẫn luôn có nút ở góc; nút theo và nút cuối chỉ có khi thẻ dài quá nửa vùng chat.
- Nút theo có nền đặc, nằm trên phần chữ của dòng đầu đang thấy; khung hẹp thì icon nằm gọn trong lề.
- Bấm đúp vào lề trống quanh tin cũng mở. Bấm đúp vào phần chữ vẫn là chọn từ để chép.

## Bỏ thẻ tự hỏi đoạn chat của bản vẽ chưa lưu (25/12, bên QnA gọi là FB-24)

Nguồn: chủ dự án báo qua thread QnA: khách thấy phiền vì plugin cứ hỏi lại danh sách bản vẽ chưa lưu. **Chưa thử trên AutoCAD thật.**

| Việc | Cách làm | Test | Thử thật |
| --- | --- | --- | --- |
| Không tự hỏi nữa | FB-8 đã bỏ phần lớn (chỉ còn hỏi khi trùng mã bản vẽ); nay bỏ hẳn. Tìm lại bằng `CLAUDECHATHISTORY` hoặc ⚙ ▸ Trợ giúp ▸ *Tìm đoạn chat cũ* | `ChatKeysTests` | BI1, BI3 |
| Lưu lần đầu thì chat theo file | Đọc lại code: đã có từ trước (kể cả khi lưu lúc đóng bản vẽ), không phải sửa | `ChatKeysTests` có sẵn | BI2 |
| Dọn đoạn chat cũ của bản vẽ chưa lưu | Chủ dự án chọn: tự xóa sau 14 ngày kể từ tin cuối, xét mỗi lần mở AutoCAD. Không đụng bản vẽ đã lưu, bản vẽ trong AutoCAD đang chạy, file không đọc được | `ChatKeysTests` | BI4 |
| File cùng tên / đổi tên | Vẫn hỏi, nhưng một lần cho mỗi bản vẽ, tính từ lúc thẻ hiện | – | BI5 |

- **Xóa là mất hẳn:** quá 14 ngày thì `CLAUDECHATHISTORY` cũng không tìm lại được. Danh sách đoạn chat cũ có ghi điều này. Lần mở AutoCAD đầu tiên sau khi cập nhật sẽ dọn ngay các đoạn đã quá hạn.

## Ghi chú và điểm còn hở

- **FB-1, 8 trang ngày 24/12 (đã làm lại được 25/12 trên máy chủ dự án, plugin 0.9.18):** `create_layout` khổ A3 trên bản vẽ mẫu inch ra giấy 420 × 297 với
  `PlotRotation` 90, lề 7,5 / 20. Trên màn hình tờ giấy đứng dọc, khung tên và hình tràn ra ngoài mép phải, nửa trên trống: **không phải trắng cả trang**. Đúng hai lỗi đã
  sửa (hướng giấy, lề). LIMMIN / LIMMAX của trang thật (−20; −7,5 đến 277; 412,5) khớp công thức vị trí giấy của plugin; số này nằm trong test lõi.
  `CLAUDECHATSELFTEST` làm lại trong AutoCAD: trang kiểu mẫu inch (đơn vị inch, xoay 90) → tạo đúng → làm hỏng như 0.9.18 → sửa. Trang vừa tạo có thể còn giữ
  LIMMIN / LIMMAX của mẫu, nên số cũ của mẫu (0;0 đến 12;9) ghi "chưa cập nhật", không tính là lỗi.
  Phần lề và hướng PDF lấy từ commit 1020980 của thread Gộp nhánh & phát hành.
- **FB-1, bảng đè mặt bằng (tờ 01, 02), cắt bóng trục (tờ 02):** không do lề: đổi lề hay hướng giấy dời cả trang, không dời bảng so với khung nhìn. Đây là
  cách CAD xếp trang. Bóng trục bị cắt có vẻ do mép khung nhìn (suy luận, chưa xem được file). CAD nay được dặn nhìn lại hai điểm này sau khi làm trang.
- **FB-4:** log 0.9.18 cho thấy trên máy chủ dự án AutoCAD tự gọi lại `CLAUDECHAT`, khi đó phần tự mở mới không làm gì. Giữ lại cho máy
  không tự gọi lại. Trên máy tự gọi lại, ô "Tự mở khi mở AutoCAD" tắt đi nhiều khả năng không chặn được: lệnh `CLAUDECHAT` mở
  thẳng khung chat, không xem ô đó (đọc code, AY3 sẽ cho biết).
- **FB-6:** lần kiểm đầu của mỗi bản vẽ vẫn đọc đủ. Log `rule read: … reused from xrefs, … ms` cho biết có nhanh hơn không.
- **FB-9, "Drawing1 bị đụng tới" (244 → 245):** không phải plugin. Thử thật 25/12: AutoCAD tự ghi biến hệ thống `MARKUPASSISTMODE` vào bản vẽ mới khi chuyển sang bản
  vẽ khác rồi quay lại, DBMOD vẫn 0. Mục tự kiểm nay coi biến hệ thống AutoCAD tự ghi là đạt và nêu tên biến; đối tượng khác thì vẫn ✗ kèm tên loại. Bản vẽ trống bị
  AutoCAD tự đóng khi mở bản vẽ khác cũng không còn tính là lỗi.
- **FB-10:** bằng chứng: biên bản thật 739 mục, bản vẽ 618 đối tượng, 121 mục thừa đúng là nội dung của 8 trang in đã xóa. Nghi ngờ ban đầu của tớ (khung bao tính lại khi
  mở file) **sai**: mở lại, đi qua 8 trang, regen đều ra 0 đối tượng lệch. Phần đổi dấu nhận dạng sang dữ liệu gốc vẫn giữ, không phải thứ chữa lỗi này. Tự kiểm có mục
  "Xóa trang in rồi ghi biên bản" và "Lưu, mở lại không sửa gì".
- **FB-10:** lần mở đầu sau khi cập nhật không so với biên bản cũ (có thể chứa đối tượng của trang đã xóa), nên sửa tay trước lúc cập nhật không được báo một lần đó.
- **Test CRLF `release-channel`:** nhánh có kèm d2d43cf (1 dòng trong file test, từ thread Thư mục làm việc), dù chủ dự án từng chọn để sau.
- `capture_view` trang giấy (FB-2) trùng việc với commit a8cbf73 của nhánh vẽ shop; khi gộp hai nhánh phải chọn một cách.
- **CI Windows** (kho `truongbk/agent-to-autocad-ci`, thread Gộp nhánh & phát hành chạy, luồng chính đọc log và báo lại; thread này không tự xem được):
  - run 51597211049, @849172e: dựng net48, net8, net10 0 lỗi; lõi 926/926, UI 105/105, trợ lý 431 đạt / 12 bỏ qua / 0 lỗi.
  - run 51597214421, @849172e gộp `claude/fix-sidecar-deadlock` @0589984: lõi 929/929, UI 105/105, trợ lý 431 / 12 / 0, dựng 0 lỗi.
  - run 51602866666, @8e649cd (có FB-13 đến FB-29): lõi 950/950, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; test trợ lý trên checkout CRLF cũng xanh.
  - run 51602867036, @8e649cd gộp `claude/fix-sidecar-deadlock` @0589984: lõi 953/953, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51697837167, @f332ffc (đợt 25/12): lõi 954/954, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; test trợ lý trên checkout CRLF cũng xanh.
  - run 51697837113, @f332ffc gộp `claude/fix-sidecar-deadlock` @0589984: lõi 957/957, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51703611611, @408b135 (FB-1, 9, 10 theo nguyên nhân thật): lõi 955/955, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; checkout CRLF cũng xanh.
  - run 51703611699, @408b135 gộp `claude/fix-sidecar-deadlock` @0589984: lõi 958/958, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51712034975, @71eb410 (FB-30 đến FB-34): lõi 979/979, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; checkout CRLF cũng xanh.
  - run 51712034966, @71eb410 gộp `claude/fix-sidecar-deadlock` @0589984: lõi 982/982, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51715620373 và 51715620482, @4ebd73f (FB-35 đến FB-39; run sau gộp `claude/fix-sidecar-deadlock`): **đỏ 1 test lõi**, `Pdf_LinesAreKept…`. Lỗi ở test: dùng thư mục
    Temp, trên Windows nằm trong vùng plugin cấm đọc; đã đổi chỗ thư mục test. Đối chứng của thread Gộp nhánh (run 51716112998, chỉ đổi dòng đó): lõi 1029/1029, UI 105/105.
    Phần còn lại xanh: trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51716232494: test lõi chạy thêm trên .NET Framework 4.8: 1028/1029, test PDF đạt hết. Hỏng `XrefName_CleanAndUnique` (tên file có "|" gây lỗi trên .NET 4.8; tên file thật trên Windows không có ký tự này), đã sửa.
  - run 51716780694, @5bab44a (sau khi sửa test): lõi 1029/1029, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; checkout CRLF cũng xanh.
  - run 51716780577, @5bab44a gộp `claude/fix-sidecar-deadlock` @0589984: lõi 1032/1032, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51716793497, @5bab44a, test lõi trên .NET Framework 4.8 (test sửa nhỏ ở kho CI để biên dịch được): 1029/1029.
  - run 51766881182, @7671876 (nút "⤢ Mở rộng"): lõi 1029/1029, UI 108/108, trợ lý 433 / 12 / 0, dựng 0 lỗi; checkout CRLF cũng xanh.
  - run 51766880943, @7671876 gộp `claude/fix-sidecar-deadlock` @0589984: lõi 1032/1032, UI 108/108, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51767455879, @cf69a9f (bỏ thẻ tự hỏi đoạn chat chưa lưu): lõi 1030/1030, UI 108/108, trợ lý 433 / 12 / 0, dựng 0 lỗi; checkout CRLF cũng xanh.
  - run 51767456346, @cf69a9f gộp `claude/fix-sidecar-deadlock` @0589984: lõi 1033/1033, UI 108/108, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - Hai run đầu đặt `core.autocrlf false`, nên chưa chứng minh gì về test CRLF của `release-channel`.
  - CI kho chính (run 51596207460) không khởi động vì lỗi thanh toán / hạn mức của tài khoản.
- Nhánh này **không gồm** bản vá AutoCAD treo khi dừng trợ lý (`claude/fix-sidecar-deadlock`).
