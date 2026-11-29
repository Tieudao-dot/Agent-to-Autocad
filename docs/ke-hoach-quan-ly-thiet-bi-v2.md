# Kế hoạch: nâng cấp quản lý thiết bị (bản 2)

Yêu cầu của chủ dự án, chuyển từ thread QnA ngày 29/11/2026 (kèm bổ sung cột "Kiểu thông báo" cùng ngày). Thread làm: **Bảo mật, khóa key & quản lý thiết bị**
(nhánh `claude/device-management`, dựa trên `main` @77713d4). **Đã duyệt** (29/11, nguyên 9 đề xuất) và **đã code** trên nhánh; cách dùng chính thức ở [`activation/README.md`](../activation/README.md#quản-lý-thiết-bị-bản-2-máy-chủ--plugin-099).

## 1. Tóm tắt cho chủ dự án

Sau khi làm xong, trong Google Sheet cậu sẽ có thêm:

| Cậu làm gì | Máy khách thấy gì |
| --- | --- |
| Chọn **"Cập nhật lên bản"** cho một máy (danh sách thả xuống các bản đã phát hành) | Khung chat hiện thẻ **"Có phiên bản X cho máy này"**, có hoặc không có nút **Tải về** tùy cột "Kiểu thông báo" |
| Chọn **"Kiểu thông báo"** cho một máy: `Không báo` / `Chỉ báo` / `Báo + nút Tải về` (để trống = như hiện nay) | Quyết định máy đó thấy thông báo phiên bản thế nào, áp cho **cả** bản cậu chọn **lẫn** thông báo bản mới nhất tự động |
| Đặt **"Phiên bản tối thiểu"** chung (trang Tổng quan) | Máy chạy bản thấp hơn thì thẻ nhắc cập nhật nổi bật hơn (mặc định chỉ nhắc, không khóa) |
| Gõ tin vào cột **"Thông báo"** của một máy | Khung chat máy đó hiện tin nhắn của cậu một lần; bảng ghi lại giờ đã gửi |
| Không làm gì | Máy lâu không dùng tự tô **vàng** (≥ 7 ngày) / **đỏ** (≥ 30 ngày); mỗi thứ Hai cậu nhận **email tóm tắt** |
| Mở trang **Tổng quan** | Số máy theo trạng thái, theo phiên bản, danh sách máy đang ở bản cũ |
| Mở trang **Nhật ký** | Ai / lúc nào đổi Trạng thái, phiên bản, thông báo; các lần xin key, kích hoạt, gỡ cài đặt |
| Máy gỡ ClaudeCAD | Cột **"Đã gỡ lúc"** ghi giờ gỡ (chỉ ghi chú, không khóa) |
| — | Máy hỏi lại trạng thái **mỗi 1 giờ** thay vì 6 giờ, nên lệnh Disabled / thông báo đến nhanh hơn |

Cơ chế **tự cập nhật chung** hiện có (latest.json, báo bản mới nhất mỗi ngày, lệnh `CLAUDECHATUPDATE` tải và cài khi
đóng AutoCAD) **vẫn chạy**, nhưng **cách hiển thị trên từng máy do cột "Kiểu thông báo" quyết định**. Nếu bản cậu chọn
trùng bản mới nhất, khung chat chỉ hiện **một** thẻ.

## 2. Các quyết định cần cậu chốt (đã điền sẵn đề xuất)

| # | Câu hỏi | Đề xuất | Phương án khác |
| --- | --- | --- | --- |
| Q1 | Danh sách phiên bản trong ô thả xuống lấy từ đâu? | **Tự lấy từ trang phát hành GitHub** của dự án (máy chủ đọc tối đa 6 giờ/lần, ghi vào trang ẩn "Phiên bản") | Cậu tự gõ danh sách vào trang "Phiên bản" |
| Q2 | Máy dưới **phiên bản tối thiểu** thì sao? | **Chỉ nhắc** (thẻ màu cam mỗi lần mở AutoCAD, có nút Tải về) | Khóa khung chat tới khi cập nhật (như Disabled, có nút Tải về) |
| Q3 | Chu kỳ máy hỏi lại trạng thái | **1 giờ** (thêm 1 lần lúc mở AutoCAD, nút Kiểm tra lại) | 30 phút / 2 giờ / giữ 6 giờ |
| Q4 | Thẻ "Có phiên bản X" hiện bao lâu? | **Mỗi lần mở AutoCAD tới khi máy chạy đúng bản X**; nút "Để sau" ẩn tới lần mở sau | Chỉ hiện một lần |
| Q5 | Email tóm tắt | **Thứ Hai 8:00** (giờ Việt Nam): máy mới, máy lâu không dùng, máy ở bản cũ, máy đã gỡ | Ngày / giờ khác; không gửi |
| Q6 | Mốc tô màu "lâu không dùng" | **Vàng ≥ 7 ngày, đỏ ≥ 30 ngày** | Mốc khác |
| Q8 | Máy để `Không báo` nhưng đang **dưới phiên bản tối thiểu** thì sao? | **Vẫn nhắc** (kiểu `Chỉ báo`, không nút), vì đặt bản tối thiểu là cậu muốn máy đó phải biết | Tuân theo `Không báo` (không nhắc gì) |
| Q9 | Máy để `Không báo` / `Chỉ báo`: lệnh `CLAUDECHATUPDATE` (người dùng tự gõ để tải bản mới) còn dùng được không? | **Vẫn dùng được** (người dùng chủ động gõ); chỉ bỏ câu gợi ý "Gõ CLAUDECHATUPDATE để tải" trong thông báo | Chặn lệnh, báo "Liên hệ chủ plugin để cập nhật" |
| Q7 | Làm một đợt hay hai đợt? | **Một đợt**: cậu thao tác trên Google **một lần** | Hai đợt: đợt 1 chỉ máy chủ (tô màu, Tổng quan, Nhật ký, email, báo gỡ phía máy chủ) dùng được ngay; đợt 2 phần cần bản plugin mới |

## 3. Thiết kế

### 3.0. Nền: bảng "chịu lỗi" (làm trước, cần cho mọi mục)

Bảng sẽ có thêm nhiều cột, nên máy chủ **tìm cột theo tên tiêu đề** thay vì theo vị trí. Chèn cột, kéo đổi thứ tự cột
không còn làm máy chủ đọc nhầm. Thiếu trang "Thiết bị" thì **báo lỗi** (email cho chủ plugin, tối đa 1 lần / 6 giờ) thay
vì tự tạo trang trống làm khóa nhầm mọi máy. (Đây là phần "bảng chịu lỗi" cậu tạm dừng ngày 10/11.)

Cột mới của trang "Thiết bị" (thêm sau "Ghi chú"; `caiDat` tự thêm tiêu đề, không đụng dữ liệu cũ):

| Cột | Ai ghi | Ghi chú |
| --- | --- | --- |
| Cập nhật lên bản | Chủ plugin (thả xuống) | Trống = không yêu cầu |
| Kiểu thông báo | Chủ plugin (thả xuống) | `Không báo` / `Chỉ báo` / `Báo + nút Tải về`; trống = như hiện nay |
| Thông báo | Chủ plugin | Tối đa 500 ký tự, chữ thường (không chạy công thức, không link bấm được) |
| Thông báo đã gửi lúc | Máy chủ | Ghi khi tin được gửi tới máy lần đầu; sửa nội dung Thông báo = tin mới |
| Đã gỡ lúc | Máy chủ (bộ cài báo) | Chỉ ghi chú; máy chạy lại thì xóa trống |

"Lần cuối dùng" chuyển sang ghi **kiểu ngày giờ thật** (hiển thị như cũ) để tô màu và so ngày được; giá trị chữ cũ
được đổi một lần khi chạy `caiDat` / `kiemTra`.

### 3.1. (A + 5 + 7) Thông báo có chữ ký gửi tới từng máy

Câu trả lời `?action=status` của máy **Active** có thêm trường `notice` khi có việc cần báo:

```
CCN1|<mã máy>|<yyyyMMddHHmmss>|base64url(JSON)|<chữ ký>
JSON: { "v": 1,
        "mode":    "" | "none" | "notify" | "download",
        "pin":     "0.9.9" | null,
        "update":  { "version": "0.9.9", "min": "0.9.8" } | null,
        "message": { "id": "<sha256 nội dung>", "text": "…" } | null }
```

- `mode` = cột "Kiểu thông báo" (`""` trống, `none` Không báo, `notify` Chỉ báo, `download` Báo + nút Tải về). Máy
  Active có `mode` khác trống luôn nhận một dòng CCN1 (kể cả khi không có bản cần báo), để máy biết kiểu hiện; dòng này
  được lưu và kiểm lại chữ ký mỗi lần mở AutoCAD, nên máy mất mạng vẫn theo đúng kiểu đã chọn. Máy **không tự đổi được**
  kiểu (có chữ ký); xóa file lưu thì máy quay về mặc định "như hiện nay" tới lần kiểm tra kế tiếp.

- Cùng khóa RSA, cùng cách ký với CCL1 / CCS1 / CCP1. Tiền tố nằm trong phần được ký nên không dùng lẫn được.
- **Plugin không nhận link từ máy chủ**: chỉ nhận số phiên bản (kiểm `^\d+\.\d+\.\d+$`) rồi **tự ghép** link cố định
  `https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v<X>/ClaudeCAD-Setup.exe`. Không thể bị lừa mở link lạ.
- Tin nhắn hiện dạng **chữ thường** (không markdown, không link bấm được), tối đa 500 ký tự, mỗi `id` hiện một lần
  (lưu ở `%LocalAppData%\ClaudeCAD\notice.txt`, cùng chống phát lại theo thời điểm như gói skill).
- Máy chủ chỉ gửi `update` khi bản máy đang chạy (cột Phiên bản, từ tham số `ver`) **khác** bản được chọn, hoặc
  **thấp hơn** phiên bản tối thiểu. Plugin bản cũ không biết `notice` thì bỏ qua, không lỗi.
- Phiên bản tối thiểu: một ô trên trang **Tổng quan** (mặc định trống = tắt).
- *(Thêm khi code)* `pin` = bản chọn ở "Cập nhật lên bản", gửi cả khi máy đã chạy đúng bản đó: máy được chủ plugin chọn
  bản riêng thì **không** bị nhắc bản mới nhất (latest.json) chồng lên. Dưới bản tối thiểu: dùng bản chọn nếu đủ cao,
  không thì bản mới nhất.

**Cột "Kiểu thông báo" áp cho cả hai nguồn** (bản chọn ở "Cập nhật lên bản" và bản mới nhất từ latest.json):

| Kiểu | Bản cậu chọn | Bản mới nhất tự động (latest.json) |
| --- | --- | --- |
| Trống | Thẻ "Có phiên bản X" + nút **Tải về** | Như hiện nay: dòng ghi chú + "Gõ CLAUDECHATUPDATE để tải" |
| `Không báo` | Không hiện gì | Không hiện gì (vẫn kiểm tra ngầm, ghi log) |
| `Chỉ báo` | Thẻ "Có phiên bản X cho máy này", **không có nút** | Thẻ "Có phiên bản X", không nút, không gợi ý lệnh |
| `Báo + nút Tải về` | Thẻ + nút **Tải về** bản X | Thẻ + nút **Tải về** bản mới nhất |

Thẻ có nút **Tải về** (mở trình duyệt tải bộ cài; bộ cài ≥ 0.9.7 tự hỏi đóng AutoCAD) và nút **Để sau**. Bản chọn trùng
bản mới nhất thì chỉ một thẻ. Dưới bản tối thiểu: thẻ "Máy này cần cập nhật lên bản X" (xem Q8 khi kiểu là `Không báo`).
Lệnh `CLAUDECHATUPDATE`: xem Q9.

### 3.2. (9) Chu kỳ kiểm tra 1 giờ

Đổi `TimeSpan.FromHours(6)` thành 1 giờ. Ước tính tải máy chủ: 100 máy × 24 lần / ngày = 2.400 lần gọi, mỗi lần ~1 giây,
trong giới hạn Apps Script miễn phí (giới hạn chạy đồng thời 30). "Lần cuối dùng" vẫn chỉ ghi tối đa 30 phút / lần / máy.

### 3.3. (1) Tô màu + (5) email tóm tắt hằng tuần

- Định dạng có điều kiện trên trang "Thiết bị" theo cột "Lần cuối dùng" (vàng ≥ 7 ngày, đỏ ≥ 30 ngày), `caiDat` tạo.
- Email thứ Hai: dùng **trình kích hoạt theo giờ** của Apps Script, cậu bật **một lần** bằng hàm `batEmailHangTuan`.
  Cần thêm quyền `script.scriptapp` vào `appsscript.json` (Google hỏi quyền lại một lần).

### 3.4. (4) Trang "Tổng quan"

Toàn **công thức của Google Sheets** (COUNTIF / QUERY) nên tự cập nhật, máy chủ không phải tính: số máy theo Trạng
thái, theo phiên bản, danh sách máy ở bản cũ hơn bản mới nhất / dưới bản tối thiểu, máy lâu không dùng. Ô **"Phiên bản
tối thiểu"** và **"Bản mới nhất"** (máy chủ điền từ trang phát hành) nằm ở đây.

### 3.5. (6) Trang "Nhật ký"

- Sửa tay trong bảng (Trạng thái, Cập nhật lên bản, Thông báo): trình kích hoạt `onEdit` ghi **giờ, mã máy, cột, cũ → mới**.
  Google chỉ cho biết người sửa khi cùng tổ chức; với Gmail thường ghi "chủ bảng tính".
- Máy chủ ghi: máy mới xin key, kích hoạt bằng key, thông báo đã gửi, bản cập nhật đã báo, đã gỡ cài đặt.
- Giữ 5.000 dòng mới nhất (tự xóa dòng cũ).

### 3.6. (8) Báo khi gỡ cài đặt

Làm lại phần đã hoãn (`53bb1bf`) trên nền mới: bộ cài báo `?action=uninstall` sau khi gỡ (chờ tối đa ~8 giây, không có
mạng thì bỏ qua); máy chủ ghi cột "Đã gỡ lúc" + Nhật ký, **không đổi Trạng thái**, chỉ máy đã có dòng, tối đa 1 lần /
30 phút / máy; máy chạy lại thì xóa trống.

## 4. Bảo mật

- Mọi thứ máy chủ gửi xuống máy khách đều **có chữ ký**; máy khách kiểm mã máy, chữ ký, thời điểm tăng dần.
- Link tải do plugin tự ghép từ số phiên bản, cố định repo dự án; không có link nào từ Sheet tới thẳng máy khách.
- Tin nhắn hiện dạng chữ thường. Ai **sửa được bảng tính** là gửi được tin tới máy khách (như đẩy skill): chỉ chia sẻ quyền
  **Người xem**.
- Giá trị do máy gửi lên vẫn qua `cellText` (chống chèn công thức).
- Tin "đã gỡ" giả mạo được (link máy chủ nằm trong bộ cài) nên chỉ là ghi chú.

## 5. Việc phải làm và ước tính

| Phần | Nội dung | Ước tính |
| --- | --- | --- |
| Máy chủ | Cột theo tiêu đề, cột mới, trang Phiên bản / Tổng quan / Nhật ký, CCN1, onEdit, email tuần, uninstall, test VM | ~4 giờ |
| Plugin | Nhận + kiểm CCN1, Kiểu thông báo áp cho cả cập nhật chung, thẻ cập nhật / tin nhắn, chống trùng, chu kỳ 1 giờ, test lõi | ~3,5 giờ |
| Bộ cài | Báo gỡ cài đặt | ~30 phút |
| Tài liệu | `activation/README.md`, `bo-cai/README.md`, `docs/huong-dan-su-dung.md`, test-log | ~1 giờ |
| CI | 2 lần chờ CI Windows | ~40 phút chờ |

Tốn nhất: sửa `Code.gs.template` (file lớn, nhiều chỗ), test VM cho từng trang mới, 2 lần chờ CI.

**Phối hợp:**
- Thẻ trong khung chat dùng kiểu thẻ có sẵn; phần cập nhật chung (`UpdateService`) chỉ thêm điều kiện theo Kiểu thông báo. Sau khi xong, báo thread **Giao diện & UX** để chỉnh giao diện nếu cần.
- Thread **đẩy skill** cũng sửa `Code.gs.template`, nên làm trên `main` mới nhất để ít xung đột.
- Phát hành plugin mới do thread **Gộp nhánh & phát hành** làm khi cậu đồng ý.

## 6. Việc của chủ dự án trên Google (một lần, sau khi code xong)

1. Dán `Code.gs` mới (không đụng `BiMat.gs`).
2. `appsscript.json`: thêm quyền `script.scriptapp` (tớ gửi file mẫu để so).
3. Chạy `kiemTra` (Google hỏi quyền lại một lần) → tự tạo cột / trang mới, tô màu, Tổng quan.
4. Chạy `batEmailHangTuan` một lần.
5. Quản lý triển khai → **Phiên bản mới**.

Phần máy chủ tương thích ngược: plugin cũ vẫn chạy bình thường, chỉ không hiện thẻ cập nhật / tin nhắn cho tới khi
máy cài bản plugin mới.
