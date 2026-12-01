# Kế hoạch: thời hạn sử dụng cho từng thiết bị

Yêu cầu của chủ dự án, chuyển từ thread QnA ngày 01/12/2026. Thread làm: **Bảo mật, khóa key & quản lý thiết bị**
(nhánh `claude/device-management`, dựa trên `main` @220e1bc = bản 0.9.10). **Đã duyệt** bản đầy đủ (01/12) và **đã code**;
cách dùng chính thức ở [`activation/README.md`](../activation/README.md#thời-hạn-sử-dụng-cho-từng-máy-máy-chủ--plugin-0912).
Bản 0.9.11 đã phát hành trước (tính năng khác), nên phần này đi vào **0.9.12**.

## 1. Tóm tắt cho chủ dự án

| Cậu làm trên Sheet | Máy khách thấy gì |
| --- | --- |
| Cột **Thời hạn** ▾ chọn `3 ngày` / `7 ngày` / `15 ngày` / `30 ngày` / `Vĩnh viễn` | Bắt đầu đếm ngày từ lúc cậu chọn |
| Không chọn gì (ô trống) | Như hiện nay: dùng vĩnh viễn |
| Đổi mốc (vd. 7 → 30), hoặc **chọn lại đúng mốc cũ** | Tính lại từ hôm đổi, tức là **gia hạn** |
| Sửa tay ô **Ngày bắt đầu** | Hết hạn tính lại theo ngày cậu sửa |
| — | Thẻ ⏳ báo trong khung chat, mỗi mốc **một lần**: máy 30 ngày báo khi còn 15, 7, 3, 1 ngày; 15 ngày: còn 7, 3, 1; 7 ngày: còn 3, 1; 3 ngày: còn 1 |
| — | **Hết hạn → khóa chat**: thẻ 🔒 "Hết thời hạn sử dụng, liên hệ chủ plugin", không gửi tin được. Cậu gia hạn trên Sheet thì máy mở lại ở lần kiểm tra kế tiếp (mỗi giờ, hoặc người dùng bấm **Kiểm tra lại**) |

Máy chủ tự ghi 3 cột chỉ để xem: **Ngày bắt đầu** (dạng chữ `dd/MM/yyyy HH:mm`, cậu sửa tay được), **Hết hạn** (dạng chữ),
**Còn lại (ngày)** (tự đếm lùi mỗi ngày; tô **cam** khi còn ≤ 3 ngày, **đỏ** khi hết hạn).

## 2. Mặc định tớ đề xuất (cậu duyệt cùng kế hoạch)

| # | Điểm | Đề xuất |
| --- | --- | --- |
| D1 | Hết hạn có đổi ô Trạng thái không? | **Không**: ô Trạng thái giữ `Active`, máy chủ tự biết là hết hạn. Cột Còn lại hiện chữ "Hết hạn" màu đỏ. Gia hạn chỉ cần đổi cột Thời hạn |
| D2 | Máy hết hạn mà vẫn đang mở AutoCAD | Khóa đúng giờ hết hạn (plugin hẹn giờ sẵn), không đợi lần kiểm tra kế tiếp |
| D3 | Máy mất mạng | Vẫn khóa đúng hạn (ngày hết hạn có chữ ký số, plugin lưu lại); chỉnh lùi đồng hồ quá 1 ngày bị phát hiện như hiện nay |
| D4 | Máy cài bản cũ (≤ 0.9.11) | Hết hạn vẫn bị khóa ở lần kiểm tra trực tuyến kế tiếp, nhưng thẻ ghi chung chung "chưa xác nhận được máy", **không** có thẻ đếm ngày. Muốn đủ tính năng phải cài bản mới (dự kiến **0.9.12**) |
| D5 | Chọn `Vĩnh viễn` | Xóa trống Ngày bắt đầu / Hết hạn / Còn lại; máy dùng tiếp không giới hạn |
| D6 | Nhật ký | Ghi mỗi lần đổi Thời hạn / Ngày bắt đầu, và lúc máy hết hạn bị khóa |
| D7 | Email thứ Hai | Thêm mục "Sắp hết hạn (≤ 7 ngày)" và "Đã hết hạn" |

## 3. Thiết kế (cho người phát triển)

- **Sheet:** 4 cột mới thêm vào cuối (tìm theo tiêu đề như bản 2): `Thời hạn` (danh sách chọn), `Ngày bắt đầu`, `Hết hạn`
  (định dạng chữ `@`, tránh lỗi Sheet tự đổi kiểu như vụ 2000.9.8), `Còn lại (ngày)` (công thức tính từ ô Hết hạn,
  không phụ thuộc kiểu ngày của vùng miền). `onEdit` (đã có, đang ghi Nhật ký) thêm: đổi Thời hạn → ghi Ngày bắt đầu
  = bây giờ, tính Hết hạn; sửa Ngày bắt đầu → tính lại Hết hạn. Phòng khi `onEdit` không chạy (dán nhiều ô): lần máy
  hỏi trạng thái, máy chủ tự điền chỗ còn thiếu.
- **Trạng thái có chữ ký:** máy hết hạn nhận `CCS1|…|expired|…` (dòng cũ, plugin cũ hiểu là "không được dùng").
  Plugin mới gửi thêm `tm=1` và nhận dòng mới có chữ ký `CCT1|<mã máy>|<số ngày|0>|<hết hạn UTC|->|<thời điểm ký>|<chữ ký>`,
  lưu chung `status.txt`. Plugin coi trạng thái là hợp lệ tới **sớm hơn** trong hai mốc: 7 ngày kể từ lần kiểm tra
  (như hiện nay) và giờ hết hạn. Dòng CCT1 chống phát lại theo thời điểm ký như CCN1.
- **Plugin:** `Core/Term.cs` (kiểm CCT1, tính số ngày còn, mốc báo `[15, 7, 3, 1]` nhỏ hơn số ngày của thời hạn, báo
  mốc gấp nhất một lần khi máy tắt lâu rồi mở lại), `Activation` (lưu / đọc, `DeviceAllowed` xét cả hết hạn,
  `BlockedMessage` "Hết thời hạn sử dụng…"), `ChatController` (hẹn giờ khóa đúng lúc hết hạn; khóa khi đang mở mà
  không đợi kiểm tra), thẻ ⏳ trong `ChatControl` (kiểu thẻ có sẵn), ⚙ hiện "còn N ngày".
- **Giới hạn trung thực:** người rành kỹ thuật xóa file `status.txt` / dòng CCT1 thì chỉ được thêm tối đa 7 ngày
  (như lệnh Disabled hiện nay); mã nguồn công khai nên người biết lập trình vẫn bỏ được kiểm tra.

## 4. Việc phải làm và ước tính

| Phần | Nội dung | Ước tính |
| --- | --- | --- |
| Máy chủ | 4 cột, onEdit tính ngày, `expired`, CCT1, công thức Còn lại + tô màu, Nhật ký, email tuần, kiemTra, test VM | ~2 giờ |
| Plugin | Term.cs, lưu / kiểm, khóa đúng giờ, thẻ ⏳, thông báo một lần mỗi mốc, test lõi | ~2,5 giờ |
| Tài liệu | `activation/README.md`, `bo-cai/README.md`, hướng dẫn sử dụng, test-log, hướng dẫn Google có link từng bước | ~40 phút |
| CI | 1–2 lần chờ CI Windows | ~10–20 phút chờ |

**Chi phí token:** tớ không đo được số chính xác; ước khoảng **ngang 2/3 đợt "Quản lý thiết bị bản 2"**. Tốn nhất: sửa
`Code.gs.template` (file lớn) + test VM, phần khóa theo giờ trong plugin + test, chờ CI.

**Cách nhẹ hơn (khoảng 40% công):** chỉ làm phía máy chủ (cột Thời hạn, tự trả `expired` khi hết hạn) + plugin đổi
câu thẻ khóa thành "Hết thời hạn sử dụng…". Bỏ thẻ đếm ngày bậc thang, bỏ khóa đúng giờ khi mất mạng (máy mất mạng
được dùng thêm tối đa 7 ngày).

## 5. Sau khi code xong

1. Cậu dán `Code.gs` mới + chạy `kiemTra` + Phiên bản mới (hướng dẫn có link mở thẳng từng bước).
2. Thread **Gộp nhánh & phát hành** ra bản **0.9.12** khi cậu đồng ý (phần plugin chỉ có tác dụng từ bản này).
3. Thử thật: các bước K-25 … trong `docs/test-log.md` (dùng mốc `3 ngày` và sửa tay Ngày bắt đầu lùi để thử nhanh).
