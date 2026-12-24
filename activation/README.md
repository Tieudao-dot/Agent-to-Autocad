# Kích hoạt ClaudeCAD + quản lý thiết bị (từ v0.9.4)

Mỗi máy muốn dùng ClaudeCAD cần được **chủ plugin cho phép**. Chủ plugin quản lý mọi máy trong một **Google Sheet "ClaudeCAD – Thiết bị"**: thấy máy nào đang dùng, duyệt máy mới (`Active`) hoặc ngưng cho dùng (`Disabled`) chỉ bằng cách đổi một ô. Key gửi qua Zalo vẫn dùng được làm đường dự phòng.

## Luồng hoạt động

1. Người dùng chạy `ClaudeCAD-Setup.exe`. Bộ cài dừng ở trang **Kích hoạt ClaudeCAD**, hiện **mã máy** (`CC-XXXX-XXXX-XXXX`) và dòng "Liên hệ Zalo owner: 0344644415".
2. Cùng lúc đó bộ cài gửi **tên thiết bị, user Windows và mã máy** tới máy chủ kích hoạt của chủ plugin (một Google Apps Script gắn với Google Sheet, chạy trên tài khoản Google của chủ plugin). Máy đó hiện thành một dòng **Chờ duyệt** trong trang **Thiết bị** của Sheet, và chủ plugin nhận **email** (kèm KEY dự phòng). Người dùng không nhận được key.
3. Chủ plugin chọn một trong hai cách:
   - **Duyệt qua Sheet (khuyên dùng):** đổi ô **Trạng thái** của dòng đó thành `Active`. Người dùng bấm **Next** cài tiếp không cần key; lần mở AutoCAD kế tiếp plugin tự hỏi máy chủ, nhận giấy phép và dùng được (đang mở AutoCAD thì bấm **Kiểm tra lại** trên thẻ 🔒 để dùng ngay).
   - **Gửi key qua Zalo:** gửi KEY trong email cho người đó; họ dán vào ô **Key kích hoạt** của bộ cài (hoặc khung chat). Key đúng thì máy nhận giấy phép và dòng trong Sheet tự chuyển thành `Active`.
4. Giấy phép đã ký lưu ở `%LocalAppData%\ClaudeCAD\license.txt`; plugin kiểm tra chữ ký mỗi lần mở AutoCAD. Chép thư mục plugin sang máy khác, hoặc cài bằng `.zip` / `install.ps1`, thì khung chat chỉ hiện thẻ **🔒 Kích hoạt** (thẻ này cũng tự gửi yêu cầu cho chủ plugin, có nút Kiểm tra lại và ô dán key).
5. Plugin **hỏi lại trạng thái** với máy chủ mỗi lần mở AutoCAD và **mỗi giờ** (plugin 0.9.9; bản cũ ~6 giờ/lần) (câu trả lời có chữ ký số, lưu ở `status.txt`). Nhờ đó chủ plugin khóa / mở máy từ xa được, và cột **Lần cuối dùng** + **Phiên bản** trong Sheet luôn mới (ghi tối đa 30 phút/lần).

Cập nhật bản mới, cài đè hay gỡ ra cài lại trên cùng máy đều **không** hỏi lại key. Cài lại Windows hoặc thay mainboard/ổ cứng thì mã máy đổi, máy xin duyệt lại như máy mới.

## Bảng "Thiết bị" — duyệt, khóa, theo dõi (chủ plugin)

Mỗi dòng là một máy: **Mã máy · Thiết bị · User Windows · Ngày xin · Ngày kích hoạt · Trạng thái · Lần cuối dùng · Phiên bản · Ghi chú** (cột Ghi chú để chủ plugin ghi tùy ý, ví dụ tên người dùng thật). Từ máy chủ 0.9.9 có thêm **Cập nhật lên bản · Kiểu thông báo · Thông báo · Thông báo đã gửi lúc · Đã gỡ lúc** (xem mục *Quản lý thiết bị bản 2* bên dưới).

Máy chủ 0.9.9 tìm cột **theo chữ tiêu đề**: kéo đổi thứ tự cột, chèn cột riêng của cậu đều được, nhưng **đừng đổi chữ tiêu đề** của các cột trên. Mất cột chính (Mã máy, Trạng thái…) hoặc đổi tên trang "Thiết bị" thì máy chủ dừng và gửi email báo (tối đa 1 lần / 6 giờ) thay vì đoán; máy khách vẫn chạy tối đa 7 ngày bằng trạng thái đã lưu.

| Muốn | Làm |
| --- | --- |
| Cho máy mới dùng | Đổi **Trạng thái** thành `Active` (chọn trong danh sách thả xuống). Lần mở AutoCAD kế tiếp máy đó tự dùng được (hoặc bấm **Kiểm tra lại** để dùng ngay) — không cần key. |
| Ngưng cho dùng | Đổi thành `Disabled`. Máy đó bị khóa ở lần kiểm tra kế tiếp: khung chat hiện *"Máy này đã bị chủ plugin tạm khóa. Liên hệ Zalo owner: 0344644415"*; trợ lý dừng; key cũ cũng không kích hoạt lại được. |
| Cho dùng lại | Đổi lại thành `Active`. Máy bấm **Kiểm tra lại** (hoặc đợi lần kiểm tra kế tiếp) là dùng tiếp ngay, không cần key mới. |
| Xem máy nào còn dùng | Cột **Lần cuối dùng** (cập nhật mỗi lần máy kiểm tra, tối đa 30 phút/lần) và **Phiên bản**. Từ máy chủ 0.9.9 dòng tự tô **vàng** khi máy ≥ 7 ngày không dùng, **đỏ** khi ≥ 30 ngày. |
| Bỏ một máy khỏi danh sách | Xóa dòng — máy đó quay về "Chờ duyệt" ở lần kiểm tra kế tiếp (bị khóa cho tới khi duyệt lại). |

### Khi nào máy đã đổi `Disabled` vẫn dùng được (rà ngày 02/12/2026)

Đây là thiết kế, không phải lỗi:

| Tình huống | Dùng thêm được bao lâu |
| --- | --- |
| Máy đang mở AutoCAD, chưa tới lần kiểm tra kế tiếp | Plugin ≥ 0.9.13: tối đa **15 phút** nếu đang dùng (mỗi lần gửi tin / chạy macro mà lần kiểm tra trước đã quá 15 phút thì hỏi lại ngay), tối đa 1 giờ nếu để không. 0.9.9–0.9.12: tối đa 1 giờ. ≤ 0.9.8: tối đa ~6 giờ. Mở lại AutoCAD là hỏi ngay |
| Máy không hỏi được máy chủ: mất mạng, mạng công ty chặn `script.google.com`, máy chủ đang lỗi, hoặc **bộ cài thử build trước lần đổi khóa 11/11** (chữ ký không khớp) | Tối đa **7 ngày** kể từ lần kiểm tra thành công gần nhất, rồi tự khóa |
| Máy được cấp **mã miễn kiểm tra** (`taoKeyThuCong`, dòng `CCS1|…|offline|…`) và đang không có mạng | Không giới hạn khi mất mạng (đó là mục đích của mã này); có mạng lại thì khóa ở lần kiểm tra kế tiếp |

Lỗi thật đã sửa:

- **Mã máy có 2 dòng trên Sheet** (dòng chép tay): trước đây máy chủ chỉ đọc dòng đầu, Disabled ở dòng dưới không có tác
  dụng. Từ máy chủ 0.9.13: **dòng nào Disabled là khóa**, và trang Nhật ký ghi "Mã máy có nhiều dòng" một lần.
- **Dán lại mã miễn kiểm tra cũ** sau khi bị Disabled: plugin ≥ 0.9.13 nhớ ngày của trạng thái mới nhất máy chủ đã gửi
  (`status-high.txt` + registry) và từ chối mã miễn kiểm tra cũ hơn ngày đó (chủ plugin tạo mã mới nếu cần).

**Thử thật 04/12/2026:** chủ dự án chạy [`docs/chay-thu-bao-mat-0.9.12.md`](../docs/chay-thu-bao-mat-0.9.12.md) phần A–F, báo
chung đạt: đổi `Disabled` → mở lại AutoCAD là khóa (K-9), key cũ không mở được (K-10), xóa `activation.json` không né được
(K-14); lỗi cũ không tái hiện. Chưa thử: chép giấy phép sang máy khác / mã miễn kiểm tra (K-5, K-6), dòng trùng mã máy
(K-30), hỏi lại khi đang dùng của plugin 0.9.13 (K-31). Kết quả từng mục: [`docs/test-log.md`](../docs/test-log.md).

**Bằng chứng trên máy khách** (plugin ≥ 0.9.13): ⚙ ▸ **Hướng dẫn bắt đầu** → dòng **Kích hoạt** ghi *"kiểm tra gần nhất HH:mm
dd/MM: thành công (active / disabled …)"* hoặc *"thất bại (lý do); thành công gần nhất …"* (lưu ở
`%LocalAppData%\ClaudeCAD\status-check.txt`, không có key). Log (`CLAUDECHATLOG`) có các dòng `status check ok:` /
`status check failed:` / `device status:`.

Lưu ý:

- **Máy mất mạng** (hoặc cố tình chặn mạng) dùng được tối đa **7 ngày** kể từ lần kiểm tra thành công gần nhất, sau đó plugin tự khóa tới khi máy kiểm tra lại được. Vì vậy lệnh `Disabled` chậm nhất 7 ngày là có hiệu lực với mọi máy.
- Trạng thái chỉ nhận `Active` / `Disabled` (không phân biệt hoa thường); mọi giá trị khác — kể cả gõ nhầm — được coi là "Chờ duyệt" (máy bị khóa), nên lỗi gõ không bao giờ mở nhầm quyền.
- Tên thiết bị và user Windows do máy kia **tự khai** — xác nhận người xin qua Zalo trước khi duyệt.

## Quản lý thiết bị bản 2 (máy chủ + plugin 0.9.9)

Kế hoạch đã duyệt: [`docs/ke-hoach-quan-ly-thiet-bi-v2.md`](../docs/ke-hoach-quan-ly-thiet-bi-v2.md).

**Cột mới trên trang "Thiết bị"** (`kiemTra` / `caiDat` tự thêm vào cuối, không đụng dữ liệu cũ):

| Cột | Ai ghi | Dùng thế nào |
| --- | --- | --- |
| **Cập nhật lên bản** | Cậu (thả xuống) | Chọn một bản đã phát hành cho riêng máy đó. Máy chạy bản khác thì khung chat hiện thẻ **"Có phiên bản X cho máy này"**. Trống = không yêu cầu. Đã chọn bản cho máy thì máy đó **không** bị nhắc bản mới nhất chồng lên. |
| **Kiểu thông báo** | Cậu (thả xuống) | Máy đó thấy thông báo phiên bản thế nào, áp cho **cả** bản cậu chọn **lẫn** bản mới nhất tự động (bảng dưới). |
| **Thông báo** | Cậu | Tin nhắn tới máy đó, tối đa 500 ký tự, hiện **một lần** trong khung chat dạng chữ thường (không link bấm được). Sửa nội dung = tin mới. |
| **Thông báo đã gửi lúc** | Máy chủ | Giờ tin được gửi tới máy lần đầu. |
| **Đã gỡ lúc** | Máy chủ | Bộ cài 0.9.9 báo về khi máy gỡ ClaudeCAD (giờ + phiên bản). **Chỉ là ghi chú**, không khóa máy. Máy chạy lại thì ô tự xóa trống. |

| Kiểu thông báo | Bản cậu chọn ("Cập nhật lên bản") | Bản mới nhất tự động |
| --- | --- | --- |
| *(trống)* | Thẻ + nút **Tải về** | Như cũ: dòng ghi chú "Gõ CLAUDECHATUPDATE để tải" (mỗi ngày một lần) |
| `Không báo` | Không hiện gì | Không hiện gì |
| `Chỉ báo` | Thẻ, **không có nút** | Thẻ, không nút, không gợi ý lệnh |
| `Báo + nút Tải về` | Thẻ + nút **Tải về** | Thẻ + nút **Tải về** |

- Thẻ có nút **Tải về** (mở trình duyệt tải `ClaudeCAD-Setup.exe` của đúng bản đó trên trang phát hành GitHub của dự án) và **Để sau** (ẩn tới lần mở AutoCAD sau). Thẻ hiện lại **mỗi lần mở AutoCAD** tới khi máy chạy đúng bản.
- Trước khi hiện nút **Tải về**, plugin hỏi GitHub xem bộ cài của bản đó có thật không. Bản chưa từng phát hành (ví dụ gõ tay `0.9.4` vào trang Phiên bản) → thẻ **không có nút** và ghi "Bộ cài bản X chưa có trên trang phát hành… Liên hệ chủ plugin". Máy không hỏi được (mất mạng) thì vẫn hiện nút.
- Lệnh `CLAUDECHATUPDATE` luôn đọc lại `latest.json` lúc tải (không dùng bản đã nhớ từ lần kiểm tra trong ngày), nên tệp phát hành được thay giữa chừng cũng không báo sai checksum.
- Lệnh `CLAUDECHATUPDATE` vẫn dùng được với mọi kiểu (người dùng tự gõ), chỉ là không được gợi ý.
- **Hỏi Claude / ⟳ Kiểm tra cập nhật** (plugin 0.9.14): khách hỏi Claude "có bản mới không" thì Claude gọi công cụ
  `check_updates`; ⚙ ▸ Trợ giúp ▸ **⟳ Kiểm tra cập nhật** làm cùng việc. Plugin hỏi máy chủ + `latest.json` ngay (tối đa
  1 lần mỗi phút mỗi máy), hiện lại thẻ, và Claude nói **đúng như thẻ**: `Báo + nút Tải về` → số bản + "bấm Tải về ở thẻ";
  `Chỉ báo` → số bản, không link; `Không báo` → chỉ *"Máy này chưa có thông báo cập nhật"*, **không lộ số bản**. Claude
  không bao giờ đưa link tải. Cũng là cách để máy đang dùng nhận ngay thay đổi trên Sheet (không chờ 15 phút / 1 giờ).
- **Phiên bản tối thiểu** (ô **B3** trang **Tổng quan**, trống = tắt): máy chạy bản thấp hơn luôn thấy thẻ cam **"Máy này cần cập nhật lên bản X"**, kể cả khi để `Không báo` (khi đó thẻ không có nút). Chỉ nhắc, không khóa. X là bản cậu chọn cho máy (nếu đủ cao), không thì bản mới nhất chính thức — **không bao giờ tự nhắc lên bản thử**.

**Trang mới** (tự tạo):

- **Phiên bản**: danh sách bản đã phát hành cho ô thả xuống, máy chủ tự đọc từ trang phát hành GitHub (tối đa 6 giờ/lần). Cậu gõ thêm bản vào cột A cũng được, máy chủ gộp lại. **Kênh thử** (máy chủ 0.9.13, [`docs/ke-hoach-kenh-thu.md`](../docs/ke-hoach-kenh-thu.md)): bản đăng dạng *Pre-release* vẫn có trong danh sách, cột B ghi **"bản thử (chưa phát hành rộng)"**; chọn nó ở **Cập nhật lên bản** cho máy thử. Ghi chú cậu tự gõ ở cột B được giữ theo đúng bản.
- **Tổng quan**: phiên bản tối thiểu (B3, cậu điền), bản mới nhất (B4, máy chủ điền từ `latest.json` của bản phát hành chính thức — **không bao giờ là bản thử**; không đọc được thì giữ giá trị cũ), số máy theo trạng thái, theo phiên bản, máy Active chưa ở bản mới nhất, máy lâu không dùng. Toàn công thức Google Sheets, tự cập nhật, ghi theo ngôn ngữ của bảng
  tính (`,` kiểu Hoa Kỳ hoặc `;` kiểu Việt Nam, máy chủ tự dò từ 04/12/2026). B4 làm mới tối đa 6 giờ một lần; muốn ngay thì
  chạy `kiemTra` (hoặc `caiDat`), dòng nhật ký ghi lần đọc GitHub gần nhất thành công hay lỗi.
- **Nhật ký**: giờ · mã máy · sự kiện · chi tiết. Ghi khi cậu sửa tay Trạng thái / Cập nhật lên bản / Kiểu thông báo / Thông báo (cũ → mới), và khi máy xin key, kích hoạt bằng key, được báo phiên bản, nhận thông báo, gỡ cài đặt. Giữ 5.000 dòng mới nhất.

**Email tóm tắt thứ Hai 8:00** (giờ Việt Nam): tổng số máy theo trạng thái, máy mới trong tuần, máy lâu không dùng, máy dưới bản tối thiểu / chưa ở bản mới nhất, máy đã gỡ. Bật một lần bằng hàm **`batEmailHangTuan`** (chạy lại không tạo trùng), tắt bằng **`tatEmailHangTuan`**.

- Plugin 0.9.8 trở về trước vẫn chạy bình thường với máy chủ mới, chỉ không có thẻ cập nhật / tin nhắn.
- **Ai sửa được bảng tính là gửi được tin tới máy khách.** Người khác chỉ nên có quyền **Người xem**.

## Thời hạn sử dụng cho từng máy (máy chủ + plugin 0.9.12)

Kế hoạch đã duyệt: [`docs/ke-hoach-thoi-han-thiet-bi.md`](../docs/ke-hoach-thoi-han-thiet-bi.md). Trang **Thiết bị** có thêm 4 cột ở cuối:

| Cột | Ai ghi | Dùng thế nào |
| --- | --- | --- |
| **Thời hạn** | Cậu (thả xuống) | `3 ngày` / `7 ngày` / `15 ngày` / `30 ngày` / `Vĩnh viễn`. **Trống = vĩnh viễn** (như cũ) |
| **Ngày bắt đầu** | Máy chủ (cậu sửa tay được) | Ghi lúc cậu chọn / đổi Thời hạn, dạng `dd/MM/yyyy HH:mm`. Sửa tay → Hết hạn tính lại |
| **Hết hạn** | Máy chủ | = Ngày bắt đầu + số ngày. Chỉ để xem |
| **Còn lại (ngày)** | Máy chủ (công thức) | Tự đếm lùi mỗi ngày; tô **cam** khi còn ≤ 3 ngày, **đỏ** chữ "Hết hạn" khi hết |

- **Gia hạn:** đổi sang mốc khác, hoặc **chọn lại đúng mốc cũ** → tính lại từ lúc chọn. Chọn `Vĩnh viễn` (hoặc xóa ô) → bỏ giới hạn.
- **Hết hạn:** máy bị khóa chat (thẻ 🔒 *"Hết thời hạn sử dụng ClaudeCAD trên máy này. Liên hệ … để gia hạn."*), ô Trạng
  thái **giữ nguyên** `Active`; key đúng cũng không mở được. Gia hạn trên Sheet → máy mở lại ở lần kiểm tra kế tiếp (mỗi
  giờ, hoặc người dùng bấm **Kiểm tra lại**).
- **Báo trước** trong khung chat (thẻ ⏳, mỗi mốc một lần): máy 30 ngày báo khi còn 15, 7, 3, 1 ngày; 15 ngày: còn 7, 3,
  1; 7 ngày: còn 3, 1; 3 ngày: còn 1. Máy tắt lâu rồi mở lại chỉ thấy một thẻ (mốc gấp nhất).
- Plugin 0.9.12 **khóa đúng giờ** hết hạn kể cả khi AutoCAD đang mở hay máy mất mạng (ngày hết hạn có chữ ký số, lưu trên
  máy). Plugin cũ (≤ 0.9.11) vẫn bị khóa ở lần kiểm tra trực tuyến kế tiếp, nhưng thẻ khóa ghi chung chung và không có thẻ ⏳.
- Trang **Tổng quan** có danh sách *Sắp hết / đã hết thời hạn (≤ 7 ngày)*; **Nhật ký** ghi mỗi lần đổi Thời hạn / Ngày
  bắt đầu và lúc máy hết hạn; email thứ Hai có mục *Sắp hết thời hạn* và *Đã hết thời hạn*.
- Dán nhiều ô Thời hạn cùng lúc cũng được; dòng nào máy chủ chưa kịp điền Ngày bắt đầu thì điền ở lần máy đó kiểm tra.

## Bật / tắt "Thư mục làm việc" cho từng máy (máy chủ + plugin 0.9.16)

Tính năng cho khách gắn một thư mục vào đoạn chat để Claude **đọc** file trong đó (chỉ đọc). **Mặc định TẮT** trên mọi máy;
cậu bật từng máy trên trang riêng của Google Sheet (không thêm cột vào trang Thiết bị).

- Trang **Thư mục làm việc** (máy chủ tạo khi chạy `kiemTra` / `caiDat`): mỗi máy của trang Thiết bị có **một dòng**, 4 cột:
  **Mã máy** (khóa), **Thiết bị** và **Phiên bản** (tự điền từ trang Thiết bị, không sửa), **Bật / Tắt** (cậu chọn trong
  danh sách thả xuống, máy mới luôn là `Tắt`). Máy mới xin kích hoạt có dòng ngay.
- **Tắt khi:** máy chưa có dòng, ô trống, gõ lạ (`bat`, `on`, `1`…), máy không phải Active (Disabled, Chờ duyệt, hết hạn),
  hoặc mã máy có 2 dòng mà một dòng không phải `Bật`. Chỉ đúng chữ `Bật` (không phân biệt hoa thường) mới là bật.
- Máy nhận ở **lần kiểm tra kế tiếp**: mỗi lần mở AutoCAD, hằng giờ (máy đang dùng: tối đa 15 phút), hoặc ngay khi khách bấm
  ⚙ ▸ Trợ giúp ▸ **⟳ Kiểm tra cập nhật** (plugin 0.9.14 trở lên). Đổi sang `Tắt` khi khách đang chat thì nút 📁 mất và
  công cụ bị từ chối ở lần kiểm tra đó.
- **An toàn:** giá trị Bật / Tắt có chữ ký số cùng khóa với giấy phép; khách sửa file trên máy (`%LocalAppData%\ClaudeCAD\folder.txt`)
  không bật được. Plugin cũ (không hỏi) thì máy chủ không gửi gì; máy chủ cũ + plugin mới thì plugin coi là tắt. Mất mạng:
  giữ giá trị lần trước tối đa 7 ngày rồi tự tắt.
- **Nhật ký** ghi mỗi lần đổi ô Bật / Tắt (*"Sửa Thư mục làm việc"*, cũ → mới).

**Dán `Code.gs` mới để có trang này (khoảng 3 phút, không cần quyền mới):**

1. Mở <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/claude/device-management/activation/apps-script/Code.gs.template>
   → `Ctrl+A` → `Ctrl+C`.
2. Mở <https://script.google.com/home> → **ClaudeCAD kích hoạt** → file **`Mã.gs`** → bấm vào vùng code → `Ctrl+A` →
   `Ctrl+V` → 💾 **Lưu**. Không đụng `BiMat.gs`.
3. Ô chọn hàm cạnh ▶ **Chạy** → **`kiemTra`** → ▶ **Chạy**. Đúng khi hiện **"Đã hoàn tất thực thi"** và email
   "Máy chủ kích hoạt hoạt động" về hộp thư (<https://mail.google.com/mail/u/0/#search/ClaudeCAD>).
4. **Triển khai ▾** → **Quản lý triển khai** → ✏️ → **Phiên bản mới** → **Triển khai**. Kiểm `URL?action=ping` thấy `"ready":true`.
5. Tự kiểm: <https://drive.google.com/drive/search?q=ClaudeCAD> → **ClaudeCAD – Thiết bị** → tab **Thư mục làm việc** ở thanh
   dưới cùng: có tiêu đề *Mã máy / Thiết bị / Phiên bản / Bật / Tắt* và mỗi máy một dòng, cột Bật / Tắt toàn `Tắt`.
6. **Bật cho máy thử:** ở dòng của máy đó, ô **Bật / Tắt** bấm ▾ chọn `Bật`; trang **Nhật ký** có dòng *Sửa Thư mục làm việc: Tắt → Bật*.
   Trên máy thử: mở lại AutoCAD (hoặc bấm ⚙ ▸ Trợ giúp ▸ ⟳ Kiểm tra cập nhật) thì nút 📁 hiện.

## Đẩy skill tới từng máy (chủ plugin, từ plugin 0.9.6)

Hai trang trong cùng Google Sheet. `caiDat` / `kiemTra` tự tạo, kèm tiêu đề và ô chọn:

- **Skill**: Tên · Phiên bản · Nội dung SKILL.md · Ghi chú.
  - Mỗi dòng là một skill.
  - Dán **toàn bộ** nội dung file `SKILL.md` vào một ô, gồm cả phần đầu `---` / `name:` / `description:` như trong
    [`skills/README.md`](../skills/README.md).
  - `name` phải trùng cột Tên: chữ thường không dấu, số, gạch nối, tối đa 58 ký tự, không kết thúc bằng `-admin`.
  - Mỗi skill tối đa 45.000 ký tự. Không dùng các tên Windows cấm đặt cho thư mục: `con`, `nul`, `aux`, `prn`,
    `com1`…`com9`, `lpt1`…`lpt9`.
  - **Sửa nội dung thì tăng Phiên bản.**
  - **Soạn trên Google Docs** (từ máy chủ 0.9.8): thay vì dán nội dung, dán **link Google Docs** vào ô Nội dung, ví dụ
    `https://docs.google.com/document/d/…/edit`. Chỉ dán đúng link, không kèm chữ khác.
    - Doc **không cần chia sẻ**: máy chủ đọc bằng tài khoản Google của cậu. Máy khách không bao giờ tự tải link.
    - Đầu doc phải có phần đầu như file `SKILL.md`: dòng `---`, dòng `name: <đúng cột Tên>`, dòng
      `description: …`, dòng `---`. Google Docs có thể đổi `---` thành đường kẻ ngang; máy chủ vẫn nhận.
    - **Phiên bản tự theo giờ sửa cuối của doc**, nên cột Phiên bản bỏ qua với dòng link. Sửa doc xong thì máy được
      gán nhận bản mới ở lần kiểm tra kế tiếp, chậm nhất khoảng 10 phút + chu kỳ kiểm tra. Bản đang sửa dở cũng có
      thể đi luôn, nên soạn xong rồi hãy sửa doc thật.
    - Cột Ghi chú báo "Google Docs, bản sửa lúc …" hoặc lỗi: sai link / chưa có quyền xem, không phải Google Docs,
      thiếu phần đầu, quá dài.
    - Máy chủ chỉ đọc doc của skill được gán cho máy đang hỏi, và chỉ tải lại khi doc có bản sửa mới.
    - Lần đầu dùng: khai quyền hẹp trong `appsscript.json` theo mục "Cập nhật lên máy chủ 0.9.8" bên dưới. Máy chủ
      dùng Drive API, gọi bằng chính tài khoản của cậu, để xuất doc ra Markdown.
    - **Ai sửa được doc là đẩy được chỉ dẫn cho Claude.** Khác ô dán thẳng, doc được sửa là tự tới mọi máy được gán
      (trong khoảng 6 giờ), không cần đụng vào Sheet. Vì vậy:
      - Chỉ dùng doc do **chính tài khoản của cậu tạo và sở hữu**. Không dùng doc người khác tạo hay chia sẻ cho cậu,
        vì chủ doc đó sửa được, kể cả về sau.
      - Chia sẻ doc để ở chế độ **Hạn chế**, không có người chỉnh sửa nào khác. Tắt "Bất kỳ ai có đường liên kết đều
        có thể chỉnh sửa".
      - Muốn xem ai đã sửa doc: **Tệp → Nhật ký phiên bản**.
      - Chưa chắc bản xuất có kèm các **đề xuất** (chế độ Đề xuất) chưa được chấp nhận hay không. Trong lúc chưa thử,
        đừng cấp quyền Người nhận xét / Đề xuất cho ai.
    - Doc vừa sửa: máy chủ chỉ giữ bản tải về 5 phút (Google có thể còn xuất bản cũ ngay sau khi sửa). Giờ sửa của doc
      được hỏi lại tối đa 2 phút/lần, bất kể bao nhiêu máy hỏi.
- **Gán skill**: Mã máy · Tên skill · Hành động · Ghi chú. Mỗi dòng là một skill cho một máy; một máy có thể có
  nhiều dòng.

| Hành động | Trên máy khách (ở lần kiểm tra kế tiếp: mở AutoCAD, mỗi giờ — plugin cũ ~6 giờ/lần —, hoặc bấm **Kiểm tra lại**) |
| --- | --- |
| **Thêm** | Skill vào **Thư viện** với nhãn **Admin**, kèm toast báo. Skill **không tự bật**: người dùng bấm **+** để dùng. Đổi nội dung + Phiên bản thì máy nhận bản mới. |
| **Ẩn** | File giữ trên máy nhưng skill biến khỏi Thư viện, và Claude không nạp nữa, kể cả với đoạn chat đang dùng. Chọn lại **Thêm** là hiện lại ngay, không phải tải lại. |
| **Xóa** | Xóa skill khỏi máy. |

- **Dòng gán cứ để nguyên trên Sheet.** Nếu thiếu dòng (xóa dòng), máy giữ nguyên skill như lần nhận cuối, không
  xóa gì.
- Hai dòng cùng máy, cùng skill: **dòng dưới thắng**.
- Chỉ máy **Active** nhận skill. Mỗi máy tối đa **20 skill**, tổng tối đa 400 KB.
- Dòng có lỗi (skill không có trong trang Skill, quá dài, thiếu description, name sai, hành động lạ…) **không được
  gửi** và có lý do ở cột **Ghi chú**. Trang Skill cũng ghi lỗi của từng skill ở Ghi chú.
- **Nhãn trong danh sách Skill của khách:** **Admin** (cậu gửi) · **Default** (3 skill mẫu đi kèm) · **You**
  (khách tự thêm).
  - Khách **sửa** một skill Admin thì skill đó thành của khách (nhãn You). Từ đó nó không nhận cập nhật, Ẩn hay Xóa
    từ Sheet nữa.
  - Lần sau cậu gửi bản mới của skill đó, bản Admin được lưu thêm cạnh bản của khách.
- **Trùng tên** với skill You hoặc Default đã có: **lưu cả hai**. Bản Admin nằm ở thư mục `<tên>-admin`; trong danh
  sách vẫn hiện tên gốc kèm nhãn Admin. Skill của khách không bị đụng tới.
- Plugin 0.9.5 trở về trước không nhận skill. Máy đó vẫn chạy bình thường.
- **Vừa sửa Sheet mà máy chưa thấy:** máy chủ nhớ một máy đã có bản mới nhất trong 10 phút, và chỉ tính lại gói của
  mỗi máy tối đa 1 lần/phút để chống bị gọi dồn. Vì vậy sửa xong có thể phải chờ tới 10 phút rồi bấm
  **Kiểm tra lại**.
- **Ai đọc được skill:** người biết mã máy của một máy Active tải được toàn bộ skill gán cho máy đó. Mã máy không
  phải bí mật: nó nằm trong email, trong Sheet, và khách tự gửi qua Zalo. **Không đưa mật khẩu, API key hay dữ liệu
  riêng của khách khác vào skill.** Coi như khách và bất kỳ ai họ đưa mã máy đều đọc được skill đó.
- **Ai sửa được bảng tính là đẩy được chỉ dẫn cho Claude trên máy mọi khách**, và xem được bí mật trong Apps Script.
  Người khác chỉ nên có quyền **Người xem**.

## Cài máy chủ kích hoạt + bảng thiết bị (chủ plugin làm một lần, khoảng 10 phút)

Dự án Apps Script gồm **2 file**:

- **`BiMat.gs`** — 3 dòng bí mật (`EMAIL`, `SECRET`, `PRIVATE_KEY`), người phát triển tạo bằng lệnh kín từ `activation/apps-script/BiMat.gs.template` và gửi riêng. **Không chia sẻ, không đưa lên GitHub**: ai có file này thì tự tạo được key. Tạo một lần, nâng cấp không đụng tới.
- **`Code.gs`** — phần xử lý, **không chứa bí mật**: dán nguyên văn file `activation/apps-script/Code.gs.template` của repo. Nâng cấp máy chủ chỉ thay file này.

1. Mở <https://sheets.new> bằng Gmail nhận thông báo → đặt tên bảng tính, ví dụ `ClaudeCAD – Thiết bị`.
2. Trong bảng tính: **Tiện ích mở rộng** (Extensions) → **Apps Script**. Đặt tên dự án, ví dụ `ClaudeCAD kích hoạt`.
3. Xóa hết nội dung trong `Code.gs`, dán **toàn bộ** file `Code.gs.template` (phần xử lý), rồi bấm 💾 **Lưu**.
   Bấm dấu **+** cạnh chữ **Tệp** (Files) → **Tập lệnh** (Script) → đặt tên `BiMat` → dán **toàn bộ** file `BiMat.gs` → 💾 **Lưu**.
4. Trên thanh công cụ, chọn hàm **`kiemTra`** rồi bấm ▶ **Chạy** (Run). Google sẽ hỏi quyền:
   **Xem lại quyền** → chọn tài khoản → màn hình "Google chưa xác minh ứng dụng này" → **Nâng cao** (Advanced) → **Đi tới … (không an toàn)** → **Cho phép** (Allow).
   Màn hình này hiện vì script do chính cậu tạo, chưa qua kiểm duyệt của Google. Script chỉ xin quyền **gửi email** và **sửa bảng tính này** bằng tài khoản của cậu.
   Xong thì: bảng tính có thêm trang **"Thiết bị"** (kẻ sẵn tiêu đề + danh sách thả xuống cho cột Trạng thái, kèm một dòng máy thử `CC-1234-5678-9ABC` có thể xóa), và hộp thư có email **"[ClaudeCAD] Máy chủ kích hoạt hoạt động"**.
5. **Triển khai** (Deploy) → **Tùy chọn triển khai mới** (New deployment) → bấm ⚙ cạnh "Chọn loại" → **Ứng dụng web** (Web app):
   - Thực thi với tư cách (Execute as): **Tôi** (Me)
   - Người có quyền truy cập (Who has access): **Bất kỳ ai** (Anyone)
   → **Triển khai** → sao chép **URL ứng dụng web**, dạng `https://script.google.com/macros/s/AKfy…/exec`.
6. Thử: mở URL đó trên trình duyệt, thêm `?action=ping` vào cuối. Thấy `{"ok":true,"service":"ClaudeCAD activation"}` là xong.
7. Gửi URL này cho người phát triển. URL được ghi vào `activation/activation.json`, và các bản phát hành sau sẽ dùng nó.

**Cập nhật lên máy chủ 0.9.8** (skill từ Google Docs, làm một lần, thêm khoảng 3 phút):

1. Dán đè `Code.gs` bằng `activation/apps-script/Code.gs.template` mới. Không đụng `BiMat.gs`.
2. **Khai quyền hẹp:**
   - Vào **Cài đặt dự án** (bánh răng) → tích **Hiển thị tệp kê khai "appsscript.json"** → mở `appsscript.json`.
   - **Chỉ thêm khóa `"oauthScopes"`**, chép từ [`apps-script/appsscript.json`](apps-script/appsscript.json). Giữ
     nguyên `timeZone`, `runtimeVersion`, `exceptionLogging`, `webapp` đang có; không dán đè cả file. Bốn quyền là:
     - đọc / ghi đúng bảng tính này;
     - gửi email;
     - **chỉ xem** file Drive;
     - gọi dịch vụ bên ngoài.

   Không khai thì Google sẽ tự xin quyền Drive đầy đủ (xem, sửa, xóa mọi file) vì code có dùng DriveApp.
3. Lưu → chạy `kiemTra`. Google hỏi quyền lại; màn hình phải liệt kê đúng các quyền hẹp ở trên. `kiemTra` phải chạy
   xong, email kiểm tra phải về.
   - **Đã khai `oauthScopes` thì Google không tự dò quyền nữa.** Thiếu một quyền là máy chủ hỏng, nên phải chạy
     `kiemTra` **trước** khi tạo phiên bản mới. Nếu có hỏng, plugin trên máy khách vẫn chạy tối đa 7 ngày.
4. Quản lý triển khai → ✏️ → **Phiên bản mới** → mở `URL?action=ping`, phải thấy `"ready":true`.

**Cập nhật lên máy chủ 0.9.9** (quản lý thiết bị bản 2, làm một lần, khoảng 5 phút):

1. Mở dự án: <https://script.google.com/home> → **Dự án của tôi** → **ClaudeCAD kích hoạt** (hoặc mở bảng tính qua
   <https://drive.google.com/drive/search?q=ClaudeCAD> → **Tiện ích mở rộng** → **Apps Script**).
2. Mở <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/main/activation/apps-script/Code.gs.template> →
   `Ctrl+A` → `Ctrl+C` → sang Apps Script, file `Code.gs` → `Ctrl+A` → `Ctrl+V` → 💾 Lưu. Không đụng `BiMat.gs`.
3. `appsscript.json` (⚙ Cài đặt dự án → tích Hiển thị tệp kê khai): trong `"oauthScopes"` **thêm một dòng**
   `"https://www.googleapis.com/auth/script.scriptapp"` (quyền tạo lịch gửi email thứ Hai), so với mẫu
   <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/main/activation/apps-script/appsscript.json>.
   Giữ nguyên các dòng khác.
4. Chạy **`kiemTra`**. Google hỏi quyền lại một lần (thêm "chạy khi bạn vắng mặt"). Xong thì trang Thiết bị có 5 cột
   mới và tô màu, có thêm trang Phiên bản / Tổng quan / Nhật ký, email kiểm tra về hộp thư
   (<https://mail.google.com/mail/u/0/#search/ClaudeCAD>).
5. Chạy **`batEmailHangTuan`** một lần (bật email thứ Hai).
6. Quản lý triển khai → ✏️ → **Phiên bản mới** → mở `URL?action=ping` (URL trong `activation/activation.json`), phải
   thấy `"ready":true`.

**Sửa ô `#ERROR!` trên trang Tổng quan (04/12/2026, khoảng 3 phút, không cần quyền mới).** Bảng tính đặt ngôn ngữ
Việt Nam (Tệp → Cài đặt → Ngôn ngữ) đọc công thức với dấu `;` giữa các đối số và `\` giữa các cột của `{…}`, còn máy chủ cũ
luôn ghi dấu `,` kiểu Hoa Kỳ. Vì vậy các ô B7–B9, A13, D7, H7, L7 trang Tổng quan báo `#ERROR!`; cột **Còn lại (ngày)** và
tô màu vàng / đỏ / cam có thể cũng hỏng. B10 (`=COUNTA(…)`, không có dấu phẩy) vẫn đúng. Máy chủ mới tự thử một công thức
ở ô Z1 trang Tổng quan (xóa ngay sau đó) để chọn đúng dấu, ghi lại mọi công thức khi chạy `caiDat` / `kiemTra`, và viết lại
ô Còn lại đang lỗi. Chỉ ảnh hưởng phần hiển thị: khóa máy, thời hạn, thông báo và email tuần không dùng các công thức này.

1. Mở <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/claude/device-management/activation/apps-script/Code.gs.template>
   → `Ctrl+A` → `Ctrl+C`.
2. Mở <https://script.google.com/home> → **ClaudeCAD kích hoạt** → file **`Mã.gs`** → bấm vào vùng code → `Ctrl+A` →
   `Ctrl+V` → 💾 **Lưu**. Không đụng `BiMat.gs`.
3. Ô chọn hàm cạnh ▶ **Chạy** → **`kiemTra`** → ▶ **Chạy**. Đúng khi: **"Đã hoàn tất thực thi"** và nhật ký thực thi có dòng
   `Bản mới nhất (Tổng quan B4): 0.9.13 — lần đọc GitHub gần nhất: …: đọc được 0.9.13 — dấu ngăn công thức: ";"`.
   Nếu báo *"ô … trang Tổng quan báo #ERROR!"* thì gửi ảnh ô đó + ảnh Tệp → Cài đặt.
4. **Triển khai ▾** → **Quản lý triển khai** → ✏️ → **Phiên bản mới** → **Triển khai**.
5. Tự kiểm: <https://drive.google.com/drive/search?q=ClaudeCAD> → **ClaudeCAD – Thiết bị** → trang **Tổng quan**: B7–B9 là
   số, A13 là bảng theo phiên bản, B4 = bản mới nhất; trang **Thiết bị**: cột Còn lại (ngày) là số hoặc "Hết hạn".

**Cập nhật lên máy chủ 0.9.12** (thời hạn sử dụng, làm một lần, khoảng 3 phút, không cần quyền mới):

1. Mở <https://raw.githubusercontent.com/Tieudao-dot/Agent-to-Autocad/main/activation/apps-script/Code.gs.template> → `Ctrl+A` → `Ctrl+C`.
2. Mở <https://script.google.com/home> → **ClaudeCAD kích hoạt** → file **`Mã.gs`** (tức `Code.gs`) → bấm vào vùng code →
   `Ctrl+A` → `Ctrl+V` → 💾 **Lưu**. Không đụng `BiMat.gs`.
3. Ô chọn hàm cạnh ▶ **Chạy** → **`kiemTra`** → ▶ **Chạy** → chờ **"Đã hoàn tất thực thi"**. Trang Thiết bị có thêm 4 cột
   Thời hạn / Ngày bắt đầu / Hết hạn / Còn lại (ngày) (<https://drive.google.com/drive/search?q=ClaudeCAD>).
4. **Triển khai ▾** → **Quản lý triển khai** → ✏️ → **Phiên bản mới** → **Triển khai**. Kiểm `URL?action=ping` thấy
   `"ready":true` (URL trong `activation/activation.json`).

Nâng cấp máy chủ về sau: **chỉ thay file `Code.gs`** (không đụng `BiMat.gs`) → 💾 Lưu → chạy **`kiemTra`** một lần (để Google hỏi thêm quyền nếu bản mới cần) → **Triển khai → Quản lý triển khai** (Manage deployments) → ✏️ → Phiên bản: **Phiên bản mới** (New version) → Triển khai. Làm như vậy thì URL giữ nguyên. Nếu bấm "Tùy chọn triển khai mới", URL sẽ đổi và bộ cài đã phát hành sẽ không gọi được máy chủ mới.

**Cập nhật lên bản có đẩy skill (0.9.6), đồng thời chuyển từ 1 file sang 2 file** (máy chủ đang chạy `Code.gs` còn chứa 3 dòng bí mật, làm một lần):
1. Trong Apps Script, bấm **+** cạnh **Tệp** → **Tập lệnh** → đặt tên `BiMat`. Xóa hết nội dung mẫu trong file mới.
2. Mở `Code.gs`. Gần đầu file có 3 dòng liền nhau `var EMAIL = …`, `var SECRET = …`, `var PRIVATE_KEY = …` (dòng PRIVATE_KEY rất dài, chạy ra ngoài màn hình là bình thường). Bấm vào **số thứ tự dòng** ở đầu dòng `var EMAIL`, giữ **Shift** rồi bấm vào số thứ tự dòng của `var PRIVATE_KEY` (cả 3 dòng được bôi màu) → `Ctrl+C` → sang file `BiMat` → `Ctrl+V` → 💾 Lưu. File `BiMat` phải có đúng 3 dòng bắt đầu bằng `var`.
3. Quay lại `Code.gs` → `Ctrl+A` → dán đè file `Code.gs.template` mới → 💾 Lưu → chạy `kiemTra` (email "Máy chủ kích hoạt hoạt động" phải về, key thử giống lần trước; báo thiếu `BiMat.gs` nghĩa là bước 2 chưa đúng) → Quản lý triển khai → **Phiên bản mới**.
4. Thử `URL?action=ping`: phải thấy `"ready":true`.

`kiemTra` cũng tạo sẵn trang **Skill** và **Gán skill** (đẩy skill theo máy), không cần quyền mới. Làm phần máy chủ
**trước** khi phát hành plugin 0.9.6; plugin cũ không bị ảnh hưởng.

## Cấp key bằng tay (máy không có mạng)

Mở dự án Apps Script (từ bảng tính: Tiện ích mở rộng → Apps Script), sửa dòng `var MAY_THU_CONG = 'CC-…';` thành mã máy người đó gửi, chọn hàm **`taoKeyThuCong`**, bấm ▶ **Chạy**. Máy đó được ghi vào Sheet là `Active`, và email gửi về có:

- **KEY**: dùng cho máy có mạng.
- **Mã cho máy không có mạng**: **hai dòng** — dòng `CCL1|…` (giấy phép) và dòng `CCS1|…|offline|…` (mã miễn kiểm tra trạng thái). Dán **cả hai dòng** vào ô key của khung chat trong AutoCAD. Máy có mã miễn kiểm tra sẽ **không bị khóa từ xa và không bị giới hạn 7 ngày** — chỉ cấp cho máy thật sự không có mạng.

## Cài ngầm cho nhiều máy

```bash
ClaudeCAD-Setup.exe /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX
```

Key vẫn riêng cho từng máy. Cài ngầm mà không có `/KEY=` thì plugin vẫn được cài, nhưng khung chat sẽ hiện thẻ 🔒 (duyệt qua Sheet rồi bấm **Kiểm tra lại**, hoặc dán key).

## Kỹ thuật (cho người phát triển)

- **Mã máy:** 48 bit đầu của SHA-256(`"ClaudeCAD|"` + MachineGuid chữ thường), lấy từ `HKLM\SOFTWARE\Microsoft\Cryptography`. Bộ cài (`installer/ClaudeCAD.iss`) và plugin (`LicenseLogic.MachineCode`) tính theo cùng một công thức.
- **Key:** 80 bit đầu của HMAC-SHA256(SECRET, `"CCK1|"` + mã máy), viết bằng base32 Crockford dạng `XXXX-XXXX-XXXX-XXXX`. Chỉ máy chủ biết SECRET, và chỉ máy chủ kiểm tra key.
- **Giấy phép:** `CCL1|<mã máy>|<ngày>|<chữ ký RSA-2048 SHA-256 PKCS#1 v1.5, base64url>`. Khóa riêng nằm trong Apps Script; khóa công khai nằm trong `plugin/ClaudeCAD.Plugin/Core/License.cs`. Lưu ở `%LocalAppData%\ClaudeCAD\license.txt`.
- **Trạng thái thiết bị:** `?action=status` trả `CCS1|<mã máy>|<active|disabled|pending|offline>|<ngày UTC>|<chữ ký>` (cùng khóa và cùng kiểu chữ ký với giấy phép), lưu ở `status.txt`. Plugin (`LicenseLogic.VerifyStatus`) chỉ mở khóa khi: giấy phép hợp lệ **và** trạng thái `active` ký trong vòng **7 ngày** (`StatusMaxAgeDays`) — hoặc `offline` (không bao giờ hết hạn). Trạng thái `pending`/`disabled`, quá hạn, hay ngày nằm ở tương lai (vặn lùi đồng hồ) đều khóa. Máy `Active` gọi `status` được trả kèm giấy phép, nên duyệt qua Sheet không cần key; `activate` bằng key cũng trả kèm trạng thái đã ký.
- **Gói skill theo máy (0.9.6):**
  - **Máy gửi gì:** plugin gửi `?action=status&…&sk=<mã băm gói đã nhận>` (`-` = chưa nhận gói nào). Plugin 0.9.5
    không gửi `sk`.
  - **Máy chủ trả gì:** chỉ trả khi máy `Active` và gói khác mã băm đó. Khi đó JSON có thêm `"skills"` (đặt sau
    `"status"`):

    ```
    CCP1|<mã máy>|<yyyyMMddHHmmss UTC>|<base64url JSON>|<chữ ký>
    ```

    JSON có dạng `{"v":1,"skills":[{"name","act":"add|hide|delete","rev","sha256","md"}]}`. Cùng khóa, cùng kiểu
    chữ ký với CCL1 / CCS1. Tiền tố khác nhau nên không dòng nào dùng thay được dòng kia. `CCS1` / `CCL1` không đổi.
  - **Plugin kiểm gì** (`Core/SkillPack.cs`, `SkillPackLogic.Verify`):
    - chữ ký;
    - mã máy;
    - thời điểm mới hơn gói đã nhận (chống gửi lại gói cũ), lưu ở `%LocalAppData%\ClaudeCAD\skill-pack.txt`;
    - giới hạn 20 skill / 45.000 ký tự / 400 KB;
    - tên (kể cả tên Windows cấm đặt cho thư mục), frontmatter, `sha256` của từng skill.

    Gói sai bị bỏ **cả gói**, chỉ ghi log, và không ảnh hưởng việc máy có được dùng hay không.
  - **Ghi vào thư viện:** `SkillStore.ApplyPack` chỉ đụng skill có `origin: admin` trong `skills.json`. Skill bị
    Ẩn có `hidden: true`; trợ lý (`agent/src/agent/skills.ts`) không nạp skill đó.
  - **Chống bị gọi dồn:** CacheService giữ hai khóa cho mỗi máy. `skd:<máy>` nhớ mã băm đã khớp trong 10 phút.
    `skt:<máy>` bảo đảm gói của một máy chỉ được tính lại tối đa 1 lần mỗi phút; gọi với `sk` bịa cũng không làm
    đọc lại trang Skill.
  - **Mã băm** = SHA-256 base64url của `name:act:rev:sha256\n` (sắp theo tên). Vector cố định nằm trong
    `SkillPackTests` và `agent/test/activation.test.ts`.
- **Thông báo theo máy (0.9.9):**
  - Plugin gửi `?action=status&…&nt=1`. Máy `Active` được trả thêm `"notice"`:

    ```
    CCN1|<mã máy>|<yyyyMMddHHmmss UTC>|<base64url JSON>|<chữ ký>
    JSON: {"v":1, "mode":""|"none"|"notify"|"download", "pin":"0.9.9"|null,
           "update":{"version":"0.9.9","min":"0.9.8"}|null, "message":{"id":"<sha256>","text":"…"}|null}
    ```

    Cùng khóa, cùng kiểu chữ ký với CCL1 / CCS1 / CCP1. `mode` = cột Kiểu thông báo; `pin` = cột Cập nhật lên bản
    (cả khi máy đã chạy đúng bản đó); `update` chỉ có khi bản máy đang chạy khác bản chọn, hoặc dưới phiên bản tối
    thiểu (khi đó `version` = bản chọn nếu đủ cao, không thì bản mới nhất, kèm `min`).
  - Plugin (`Core/Notice.cs`, `NoticeLogic.Verify`) kiểm chữ ký, mã máy, thời điểm không cũ hơn dòng đã lưu
    (`%LocalAppData%\ClaudeCAD\notice.txt`, kèm mã các tin đã hiện), số phiên bản `^\d+\.\d+\.\d+$`, tin ≤ 500 ký tự
    không ký tự điều khiển. **Máy chủ không gửi link**: plugin tự ghép
    `https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v<X>/ClaudeCAD-Setup.exe`.
  - `NoticeLogic.Decide` chọn đúng **một** thẻ (bản chủ plugin chọn / dưới tối thiểu trước, rồi mới tới latest.json)
    theo bảng Kiểu thông báo ở trên. Bản mới nhất từ latest.json được nhớ ở `updates\latest-version.txt` để thẻ hiện
    lại mỗi lần mở AutoCAD.
  - `?action=uninstall&machine=…&ver=…` (bộ cài, `CurUninstallStepChanged`, chờ tối đa ~8 giây): chỉ ghi "Đã gỡ lúc"
    cho máy đã có dòng, tối đa 1 lần / 30 phút / máy, không đổi Trạng thái (ai cũng gửi được tin này).
  - Trang Phiên bản đọc `https://github.com/Tieudao-dot/Agent-to-Autocad/releases.atom` (CacheService 6 giờ). `onEdit`
    (trình kích hoạt đơn giản) ghi Nhật ký. Email tuần dùng trình kích hoạt theo giờ (`ScriptApp`, quyền
    `script.scriptapp`).
- **Thư mục làm việc (0.9.16):**
  - Plugin gửi `?action=status&…&fd=1` và nhận thêm `"folder"`:
    `CCF1|<mã máy>|<yyyyMMddHHmmss UTC>|<1 bật hoặc 0 tắt>|<chữ ký>` (cùng khóa RSA-SHA256 với CCL1 / CCS1 / CCP1 / CCN1 / CCT1,
    tiền tố nằm trong phần được ký). Không gửi `fd` thì không có dòng. Máy không phải Active luôn nhận `0`.
  - Máy chủ: `caiDatFolder` / `addFolderRow` (trang **Thư mục làm việc**, cột Thiết bị / Phiên bản là công thức `INDEX/MATCH`
    ghi qua `fx` nên đúng cả bảng tính Việt Nam), `folderOn` (mọi dòng của máy phải đúng `Bật`), `signedFolder`, `folderEdited`
    (onEdit → Nhật ký); `upsertDevice` thêm dòng cho máy mới; `kiemTra` thử mặc định tắt, `Bật` → `1`, rồi trả ô về như cũ.
  - Plugin (`Core/FolderSwitch.cs`, `FolderSwitchLogic`; `Activation.ApplyFolder` / `FolderEnabled`; `Core/FolderGate.cs` do
    thread Thư mục làm việc giữ trạng thái): kiểm chữ ký, mã máy, dòng không cũ hơn dòng đã lưu, giá trị `0` / `1`; lưu
    `folder.txt` (kiểm lại chữ ký ở mỗi lần khởi động). Bật khi và chỉ khi: có dòng hợp lệ `1`, dòng đó tối đa 7 ngày tuổi và
    không đề ngày tương lai, máy đang được phép dùng (`IsAllowed`). Thiếu dòng / dòng hỏng / sai máy trong câu trả lời
    thành công → tắt và xóa dòng đã lưu; dòng cũ hơn dòng đã lưu (gửi lại) → giữ nguyên. Một bộ đếm 1 phút gọi lại
    `FolderGate.Set` để máy bị khóa / dòng quá 7 ngày tắt tính năng ngay cả khi khách đang chat.
- **Thời hạn theo máy (0.9.12):**
  - Plugin gửi `?action=status&…&tm=1` và nhận thêm `"term"`:
    `CCT1|<mã máy>|<số ngày, 0 = không giới hạn>|<hết hạn yyyy-MM-ddTHH:mmZ hoặc ->|<yyyyMMddHHmmss UTC>|<chữ ký>`.
    Máy quá hạn nhận `CCS1|…|expired|…` (plugin cũ hiểu là "không được dùng"); `activate` bằng key cũng trả `expired`.
  - Máy chủ: cột tìm theo tiêu đề; `onEdit` (`termEdited`) ghi Ngày bắt đầu khi đổi Thời hạn, tính lại Hết hạn khi sửa
    Ngày bắt đầu; `syncTerm` ở mỗi lần `status` / `kiemTra` điền chỗ còn thiếu. Ngày ghi dạng chữ (định dạng `@`),
    Còn lại là công thức tách chữ `dd/MM/yyyy HH:mm` bằng `MID` (không phụ thuộc kiểu ngày vùng miền).
  - Plugin (`Core/Term.cs`, `TermLogic`): kiểm chữ ký, mã máy, thời điểm không cũ hơn dòng đã lưu
    (`%LocalAppData%\ClaudeCAD\term.txt`, kèm các mốc đã báo). `Activation.DeviceAllowed` = trạng thái hợp lệ **và**
    chưa quá hạn theo dòng đã lưu; `ChatController` hẹn giờ khóa đúng lúc hết hạn và nhớ trạng thái đang hiện để khóa
    cả khi không hỏi được máy chủ. Đồng hồ chỉnh lùi quá 1 ngày bị phát hiện như trạng thái.
  - **Giới hạn:** xóa `term.txt` trên máy chỉ được thêm tối đa 7 ngày khi mất mạng (như Disabled): lần kiểm tra trực
    tuyến kế tiếp trả `expired`.
- **Google Sheet:** script phải **gắn với bảng tính** (tạo từ Tiện ích mở rộng → Apps Script) vì dùng `SpreadsheetApp.getActive()`. `request` thêm dòng Chờ duyệt; `activate`/`taoKeyThuCong` đặt Active; `status` cập nhật Lần cuối dùng + Phiên bản (tối đa 30 phút/lần/máy, có LockService); `Disabled` chặn cả `request` (không email) lẫn `activate` (key đúng cũng từ chối). Máy lạ gọi `status` không được thêm dòng.
- **Hai file Apps Script:** `Code.gs.template` (xử lý, không bí mật, dán nguyên văn làm `Code.gs`) + `BiMat.gs` (sinh từ `BiMat.gs.template`, bí mật, **không bao giờ commit**). Apps Script dùng chung biến toàn cục giữa các file của một dự án. Thiếu `BiMat.gs` thì mọi yêu cầu trả lỗi rõ ràng, `?action=ping` trả `"ready":false`.
- **Tạo lại `BiMat.gs`** (đổi email, hoặc mất file) — chạy trong lệnh kín, không mở / in file kết quả:
  ```bash
  node activation/make-apps-script.mjs --private-key license-private.pem --email <gmail> --secret <secret cũ> --out BiMat.gs
  ```
  Bỏ `--secret` thì script tạo SECRET mới, và mọi key đã gửi trước đó đều không còn dùng được để kích hoạt máy mới. Giấy phép đã kích hoạt vẫn dùng được.
- **Đổi cặp khóa** (lộ khóa riêng): tạo khóa mới bằng `openssl genrsa -out license-private.pem 2048`, chạy `--print-public` để lấy khóa công khai, cập nhật `LicenseLogic.PublicModulus`, rồi phát hành bản mới. Lưu ý: giấy phép cũ sẽ hết hiệu lực trên bản mới, nên mọi máy phải kích hoạt lại.
- **Giới hạn:** mã nguồn đang công khai. Người biết lập trình có thể sửa mã để bỏ bước kiểm tra rồi tự build lại. Key + trạng thái chặn được người dùng thông thường; muốn chặn cả trường hợp này thì phải để repo ở chế độ riêng tư.
- **Chống spam:** tối đa **30 máy mới mỗi giờ** được thêm vào Sheet (mã máy bịa không làm đầy bảng được) và 10 email xin key mỗi giờ; chừa lại 5 lượt trong hạn mức email ngày (~100 với Gmail thường) cho `taoKeyThuCong` / `kiemTra`. Một máy hỏi lại trong vòng 30 phút không tạo email mới (nhưng vẫn được ghi vào Sheet); máy đã `Active` xin lại (mất giấy phép, cài lại) không tạo email — `status` trả lại giấy phép.
- **Máy chờ duyệt** cũng hỏi `status` khi mở AutoCAD và mỗi giờ (plugin cũ ~6 giờ/lần), nên đổi `Active` là máy tự mở khóa ở lần mở AutoCAD kế tiếp.
- **Trần email theo ngày:** tối đa **40 email xin key mỗi ngày** (đếm trong PropertiesService, vì bộ nhớ đệm CacheService chỉ giữ tối đa 6 giờ), cộng với giới hạn 10/giờ và phần chừa lại trong hạn mức Gmail. Hết lượt thì máy vẫn được ghi vào Sheet, chỉ không có email. Một máy gửi 2 yêu cầu cùng lúc chỉ tạo 1 email (kiểm tra trùng lần nữa khi đã giữ khóa LockService).
- **Chống công thức độc trong Sheet:** tên máy, user Windows, phiên bản do máy kia gửi lên; giá trị bắt đầu bằng `=` `+` `-` `@` được thêm dấu `'` phía trước để Google Sheets coi là chữ, không chạy như công thức (chặn `=IMAGE(...)` / `=HYPERLINK(...)` lấy dữ liệu bảng gửi ra ngoài).
- **Link máy chủ nằm trong DLL của plugin** (nhúng từ `activation/activation.json` lúc build). Xóa hay sửa file `Contents\activation.json` trên máy người dùng không tắt được việc kiểm tra trạng thái. Biến môi trường `CLAUDECAD_ACTIVATION_URL` chỉ đổi được link, không xóa được (link lạ không có chữ ký của chủ plugin, nên sau 7 ngày máy vẫn khóa).
- **Chống vặn lùi đồng hồ:** plugin nhớ thời điểm muộn nhất từng thấy (`%LocalAppData%\ClaudeCAD\clock.txt` và `HKCU\Software\ClaudeCAD\Activation`). Đồng hồ lùi quá 1 ngày so với mốc đó thì trạng thái đã lưu không còn được tin, máy bị tạm khóa tới khi kiểm tra trực tuyến được. Kiểm tra trực tuyến thành công thì mốc được đặt lại, nên người lỡ chỉnh sai giờ chỉ cần có mạng là hết. Mã miễn kiểm tra (`offline`) không bị ảnh hưởng.
- **Giới hạn của chống vặn đồng hồ:** người rành kỹ thuật vẫn xóa được cả hai mốc. Cách này chặn được người dùng thông thường, giống mọi phần khóa khác khi mã nguồn công khai. Xem các lượt xin / kích hoạt / kiểm tra ở **Thực thi** (Executions) trong trình soạn Apps Script.
- **Tên thiết bị và người dùng trong email / Sheet do máy kia tự khai** — xác nhận người xin qua Zalo trước khi duyệt.
