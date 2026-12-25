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
| FB-9 | "Biên bản" đọc cỡ file sau khi đã xóa; "Phiên Claude" lỗi khi chưa gửi tin nào; theme / icon chưa dựng xong lúc AutoCAD vừa mở; gắn nền cùng lỗi với FB-14 | Đọc trước khi xóa; ghi "–" thay vì ✗ khi chưa kiểm được; ghi transaction rồi mới đọc nền | `SelfTestNotRunTests` | BB3 |
| FB-10 | **Chưa xác định chắc.** Nghi: dấu nhận dạng đối tượng gồm khung bao AutoCAD tính lại khi mở file và tên tạm `*U…` của block động | Lấy dữ liệu gốc của chữ, block, kích thước; biên bản đổi sang phiên bản 2; log ghi số đối tượng đổi theo loại | `SnapshotVersionTests` | BB4, BB5 |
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

## Ghi chú và điểm còn hở

- **FB-1, 8 trang trắng ngày 24/12:** theo bằng chứng của thread Feedback (file DXF đủ khung nhìn, khung tên; trên bản sao trong AutoCAD 2024 chỉ đổi
  máy in, khổ và hướng giấy thì 5 trang đã xem hiện đủ), nguyên nhân khớp nhất là **giấy dọc + lề**, không cần giả thuyết khác. Chưa ai làm lại được đúng
  cảnh trắng cả trang trên màn hình. Test lõi dùng đúng số của file đó: khung tên 400 × 277 trên giấy 0.9.18 bị báo xoay sai, trên giấy sau khi sửa thì
  nằm trọn. `CLAUDECHATSELFTEST` làm lại cả hai cảnh trong AutoCAD (tạo đúng → làm hỏng như 0.9.18 → sửa) và so vị trí giấy với LIMMIN / LIMMAX; khác nhau là ✗.
  Phần lề và hướng PDF lấy từ commit 1020980 của thread Gộp nhánh & phát hành.
- **FB-1, bảng đè mặt bằng (tờ 01, 02), cắt bóng trục (tờ 02):** không do lề: đổi lề hay hướng giấy dời cả trang, không dời bảng so với khung nhìn. Đây là
  cách CAD xếp trang. Bóng trục bị cắt có vẻ do mép khung nhìn (suy luận, chưa xem được file). CAD nay được dặn nhìn lại hai điểm này sau khi làm trang.
- **FB-4:** log 0.9.18 cho thấy trên máy chủ dự án AutoCAD tự gọi lại `CLAUDECHAT`, khi đó phần tự mở mới không làm gì. Giữ lại cho máy
  không tự gọi lại. Trên máy tự gọi lại, ô "Tự mở khi mở AutoCAD" tắt đi nhiều khả năng không chặn được: lệnh `CLAUDECHAT` mở
  thẳng khung chat, không xem ô đó (đọc code, AY3 sẽ cho biết).
- **FB-6:** lần kiểm đầu của mỗi bản vẽ vẫn đọc đủ. Log `rule read: … reused from xrefs, … ms` cho biết có nhanh hơn không.
- **FB-9, "Drawing1 bị đụng tới" (244 → 245):** đã rà mọi chỗ ghi vào bản vẽ: mở khung chat và chạy tự kiểm **không ghi gì** vào bản vẽ đang mở (không layer,
  RegApp, dictionary hay xrecord; mã nhận dạng của FB-3 chỉ đọc `FINGERPRINTGUID` có sẵn, không ghi). Vậy nhiều khả năng AutoCAD tự lấy một handle, **chưa xác nhận**.
  Mục tự kiểm nay tra handle mới thuộc về cái gì: không có đối tượng nào ở đó và DBMOD không đổi thì đạt (có ghi chú); có đối tượng thì ✗ kèm tên loại và nơi chứa.
- **FB-10:** `CLAUDECHATSELFTEST` có mục "Lưu, mở lại không sửa gì": chữ canh giữa / phải, chữ nhiều dòng, 3 loại kích thước, bảng, đối tượng trên trang chưa
  mở; phải ra 0 đối tượng sửa tay, và nêu khung bao của loại nào bị AutoCAD tính lại khác đi (cho biết nghi ngờ ban đầu đúng hay sai). Phần tính dấu nhận dạng
  cần AutoCAD nên không tái hiện được bằng test lõi. Số tính toán lệch 1e-9 không còn bị làm tròn sang số khác.
- **FB-10:** lần mở đầu sau khi cập nhật, biên bản cũ chỉ so được số đối tượng theo layer (không báo sửa tay theo từng đối tượng).
- **Test CRLF `release-channel`:** nhánh có kèm d2d43cf (1 dòng trong file test, từ thread Thư mục làm việc), dù chủ dự án từng chọn để sau.
- `capture_view` trang giấy (FB-2) trùng việc với commit a8cbf73 của nhánh vẽ shop; khi gộp hai nhánh phải chọn một cách.
- **CI Windows** (kho `truongbk/agent-to-autocad-ci`, thread Gộp nhánh & phát hành chạy, luồng chính đọc log và báo lại; thread này không tự xem được):
  - run 51597211049, @849172e: dựng net48, net8, net10 0 lỗi; lõi 926/926, UI 105/105, trợ lý 431 đạt / 12 bỏ qua / 0 lỗi.
  - run 51597214421, @849172e gộp `claude/fix-sidecar-deadlock` @0589984: lõi 929/929, UI 105/105, trợ lý 431 / 12 / 0, dựng 0 lỗi.
  - run 51602866666, @8e649cd (có FB-13 đến FB-29): lõi 950/950, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; test trợ lý trên checkout CRLF cũng xanh.
  - run 51602867036, @8e649cd gộp `claude/fix-sidecar-deadlock` @0589984: lõi 953/953, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - run 51697837167, @f332ffc (đợt 25/12): lõi 954/954, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi; test trợ lý trên checkout CRLF cũng xanh.
  - run 51697837113, @f332ffc gộp `claude/fix-sidecar-deadlock` @0589984: lõi 957/957, UI 105/105, trợ lý 433 / 12 / 0, dựng 0 lỗi.
  - Hai run đầu đặt `core.autocrlf false`, nên chưa chứng minh gì về test CRLF của `release-channel`.
  - CI kho chính (run 51596207460) không khởi động vì lỗi thanh toán / hạn mức của tài khoản.
- Nhánh này **không gồm** bản vá AutoCAD treo khi dừng trợ lý (`claude/fix-sidecar-deadlock`).
