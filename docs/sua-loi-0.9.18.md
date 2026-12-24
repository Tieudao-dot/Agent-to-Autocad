# Sổ sửa lỗi bản 0.9.18 (nhánh `claude/fix-bug-0.9.18`)

Lời chủ dự án, số đo và kết quả thử trên AutoCAD thật nằm ở `docs/feedback-0.9.18.md` (nhánh `claude/feedback-0.9.18`, do thread
Feedback ghi). Sổ này ghi nguyên nhân, cách sửa và test của từng mục.

Nhánh này gộp `claude/fix-fb-0.9.18` (FB-1, 2, 4, 5), `claude/thu-muc-lam-viec` (FB-3, 7, 8, 11, 12), bài tự kiểm Thư mục làm việc
(`claude/feedback-0.9.18`, 71ba787), rồi sửa thêm FB-1, 6, 9, 10. **Chưa mục nào được thử trên AutoCAD thật.**

| Số | Nguyên nhân | Cách sửa | Test đã thêm | Thử thật |
| --- | --- | --- | --- | --- |
| FB-1 | Giấy A3 ngang bị xoay dọc; lề 7,5 / 20 mm khi trang chưa gán máy in; `plot_pdf` coi `landscape` là góc xoay. **Vì sao 8 trang trắng cả trang thì chưa rõ** | Đặt hướng giấy theo khổ yêu cầu; gốc (0,0) của trang mới trùng góc giấy; báo nội dung tràn giấy; `repair_layouts` với `fix_paper`; `plot_pdf` ra đúng hướng và đúng phần giấy thấy trên tab | `Feedback0918Tests` | AW, BB1 |
| FB-2 | Chỉ chụp được Model | `capture_view` có `layout` | `Feedback0918Tests` | AW |
| FB-3 | Đoạn chat lưu theo đường dẫn file | Nhận ra file đổi tên bằng mã trong DWG, chỉ hỏi | `ChatKeysTests` | AF5, AF7–AF9 |
| FB-4 | Plugin không tự mở khung chat | Nhớ trạng thái, tự mở lại | `Feedback0918Tests`, UI test | AY |
| FB-5 | Chụp dựng cả bản vẽ nền; đọc DWG thư mục liền một mạch; regen lặp | Chỉ dựng phần nhìn thấy, đọc từng đoạn, gộp regen | `Feedback0918Tests` | AX |
| FB-6 | Mỗi lần kiểm quy tắc mở lại từng đối tượng của bản vẽ nền | Nhớ phần đã đọc của nền; đọc lại khi danh sách đối tượng hoặc file nền đổi | `XrefReadCacheTests` | BB2 |
| FB-7 | Đếm chung lỗi trong nền | Ghi tách của bản vẽ / trong nền | `RuleScopeTests` | AF, AR10 |
| FB-8 | Hỏi về mọi đoạn chat của bản chưa lưu | Chỉ hỏi khi trùng mã bản vẽ | `ChatKeysTests` | AF10 |
| FB-9 | "Biên bản" đọc cỡ file sau khi đã xóa; "Phiên Claude" lỗi khi chưa gửi tin nào; theme / icon chưa dựng xong lúc AutoCAD vừa mở; gắn nền đọc trong transaction chưa ghi (suy đoán) | Đọc trước khi xóa; ghi "–" thay vì ✗ khi chưa kiểm được; ghi transaction rồi mới đọc nền | `SelfTestNotRunTests` | BB3 |
| FB-10 | **Chưa xác định chắc.** Nghi: dấu nhận dạng đối tượng gồm khung bao AutoCAD tính lại khi mở file và tên tạm `*U…` của block động | Lấy dữ liệu gốc của chữ, block, kích thước; biên bản đổi sang phiên bản 2; log ghi số đối tượng đổi theo loại | `SnapshotVersionTests` | BB4, BB5 |
| FB-11 | Bản vẽ tạm bị coi là đã có tên | Tên không có thư mục thì không tính là file đã lưu | `ChatKeysTests` | AF11 |
| FB-12 | Đếm cả thư mục plugin, file ẩn, file khóa | Nêu riêng, không tính "không xem được" | `FolderReviewTests`; bài tự kiểm "Rà soát cả thư mục" đã siết theo cách đếm mới | AR10, BA1 |

## Ghi chú và điểm còn hở

- **FB-1:** phần lề và hướng PDF lấy từ commit 1020980 của thread Gộp nhánh & phát hành. Cách dời gốc trang (plot offset) và cách in
  phần giấy trên tab dựa vào tài liệu AutoCAD, **chưa chạy thật**; bài tự kiểm in thêm vị trí giấy do AutoCAD báo để đối chiếu.
- **FB-4:** log 0.9.18 cho thấy trên máy chủ dự án AutoCAD tự gọi lại `CLAUDECHAT`, khi đó phần tự mở mới không làm gì. Giữ lại cho máy
  không tự gọi lại. Trên máy tự gọi lại, ô "Tự mở khi mở AutoCAD" tắt đi nhiều khả năng không chặn được: lệnh `CLAUDECHAT` mở
  thẳng khung chat, không xem ô đó (đọc code, AY3 sẽ cho biết).
- **FB-6:** lần kiểm đầu của mỗi bản vẽ vẫn đọc đủ. Log `rule read: … reused from xrefs, … ms` cho biết có nhanh hơn không.
- **FB-9:** riêng mục "Drawing1 bị đụng tới" (handle 244 → 245) chưa rõ nguyên nhân, vẫn ghi ✗ và nhắc chạy lại.
- **FB-10:** lần mở đầu sau khi cập nhật, biên bản cũ chỉ so được số đối tượng theo layer (không báo sửa tay theo từng đối tượng).
- **Test CRLF `release-channel`:** nhánh có kèm d2d43cf (1 dòng trong file test, từ thread Thư mục làm việc), dù chủ dự án từng chọn để sau.
- `capture_view` trang giấy (FB-2) trùng việc với commit a8cbf73 của nhánh vẽ shop; khi gộp hai nhánh phải chọn một cách.
- **CI Windows** (kho `truongbk/agent-to-autocad-ci`, thread Gộp nhánh & phát hành chạy, luồng chính đọc log và báo lại; thread này không tự xem được):
  - run 51597211049, @849172e: dựng net48, net8, net10 0 lỗi; lõi 926/926, UI 105/105, trợ lý 431 đạt / 12 bỏ qua / 0 lỗi.
  - run 51597214421, @849172e gộp `claude/fix-sidecar-deadlock` @0589984: lõi 929/929, UI 105/105, trợ lý 431 / 12 / 0, dựng 0 lỗi.
  - Hai run đặt `core.autocrlf false`, nên chưa chứng minh gì về test CRLF của `release-channel`.
  - CI kho chính (run 51596207460) không khởi động vì lỗi thanh toán / hạn mức của tài khoản.
- Nhánh này **không gồm** bản vá AutoCAD treo khi dừng trợ lý (`claude/fix-sidecar-deadlock`).
