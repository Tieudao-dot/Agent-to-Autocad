# Chạy thử bảo mật + quản lý thiết bị trên máy thật (ClaudeCAD 0.9.12)

Dành cho chủ dự án, chạy trên **máy Windows có AutoCAD** của cậu. Gồm các mục K trong
[`docs/test-log.md`](test-log.md): K-1…K-7, K-9, K-10, K-12, K-14, K-17…K-22, K-25…K-29, kèm việc xác nhận lỗi cũ
"đổi Disabled mà máy vẫn dùng được" (mở từ 18/11).

> **Kết quả 04/12/2026:** chủ dự án báo chung phần A–F đạt, lỗi cũ không tái hiện; phần G (K-5, K-6) chưa làm. Chi tiết
> từng mục: [`docs/test-log.md`](test-log.md).

**Tổng thời gian khoảng 1 giờ 45 phút**, chia 7 phần, làm phần nào xong báo phần đó cũng được. Các phần **E, F, G** có thao
tác rủi ro hơn (rút mạng, chỉnh đồng hồ, cài bản cũ, máy thứ hai) nên để cuối, mỗi bước đều có cách khôi phục.

## Chuẩn bị (5 phút)

Mở sẵn các tab sau:

| Tab | Link |
| --- | --- |
| Bộ cài 0.9.12 | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.12/ClaudeCAD-Setup.exe |
| Bộ cài 0.9.11 (chỉ dùng ở phần F) | https://github.com/Tieudao-dot/Agent-to-Autocad/releases/download/v0.9.11/ClaudeCAD-Setup.exe |
| Bảng tính ClaudeCAD – Thiết bị | https://drive.google.com/drive/search?q=ClaudeCAD → bấm **ClaudeCAD – Thiết bị** |
| Apps Script | https://script.google.com/home → **ClaudeCAD kích hoạt** → file **`Mã.gs`** |
| Gmail (email của máy chủ) | https://mail.google.com/mail/u/0/#search/ClaudeCAD |
| Máy chủ còn sống không | https://script.google.com/macros/s/AKfycbw3yQ2GA7pyH6yxTWzo6qdPD749Tm9ViIc3O-37MIdpEYb3-M9VDFZUwmvJm59HLvHU5g/exec?action=ping → thấy `"ready":true` |

Một số việc lặp lại nhiều lần trong runbook:

- **Mở lại AutoCAD** = đóng hết cửa sổ AutoCAD → mở lại → gõ lệnh `CLAUDECHAT` (hoặc bấm icon **C** ở thanh trạng thái) →
  chờ khoảng 5 giây. Plugin chỉ hỏi máy chủ lúc mở khung chat và mỗi giờ một lần. Khi khung chat **đang dùng được** thì
  không có nút hỏi lại, nên muốn thấy ngay thay đổi trên Sheet phải mở lại AutoCAD.
- **Kiểm tra lại** = nút trên thẻ 🔒 khi khung chat đang bị khóa (hỏi máy chủ ngay, không cần mở lại AutoCAD).
- **Thư mục dữ liệu**: bấm `Win + R` → dán `%LocalAppData%\ClaudeCAD` → Enter. Trong đó có `license.txt` (giấy phép),
  `status.txt` (trạng thái có chữ ký), `term.txt` (thời hạn), `notice.txt` (thông báo).
- **Mã máy**: trên trang Kích hoạt của bộ cài, hoặc khung chat ⚙ ▸ **Hướng dẫn bắt đầu** → dòng **Kích hoạt** (`CC-XXXX-XXXX-XXXX`).
  Ghi mã máy vào đây: `CC-____-____-____`. Dòng của máy này trên Sheet gọi tắt là **dòng của cậu**.
- **Không gửi key cho tớ** khi báo kết quả. Key chỉ dán vào bộ cài / khung chat.

---

## Phần A. Cài và kích hoạt (20 phút): K-1, K-2, K-3, K-4, K-7, K-12

**A0. Đưa máy về "chưa kích hoạt"** (khôi phục được: đổi tên ngược lại)
1. Đóng AutoCAD. Mở thư mục dữ liệu (`Win + R` → `%LocalAppData%\ClaudeCAD`) → đổi tên `license.txt` thành `license.bak`.
2. Trên Sheet, **dòng của cậu**: ô **Trạng thái** ▾ chọn `Chờ duyệt`. Nếu máy chưa có dòng nào thì bỏ qua.

**A1. K-1: bộ cài xin kích hoạt**
1. Chạy bộ cài 0.9.12 (link ở trên) → tới trang **Kích hoạt ClaudeCAD**.
2. Đúng khi: trang hiện **mã máy** `CC-…` và dòng "Liên hệ Zalo owner: 0344644415". Trong vòng 1 phút Gmail
   (https://mail.google.com/mail/u/0/#search/ClaudeCAD) có thư **"[ClaudeCAD] Yêu cầu kích hoạt: <tên máy> (<user>)"**,
   trong thư có tên máy, user Windows, mã máy, **KEY**.

**A2. K-2: key sai rồi key đúng**
1. Gõ key sai `AAAA-AAAA-AAAA-AAAA` → bấm **Next**. Đúng khi: báo lỗi và không cho đi tiếp.
2. Dán **KEY trong email** → **Next** → cài hết. Đúng khi: thư mục dữ liệu có lại `license.txt`; **dòng của cậu** chuyển
   `Active`, có **Ngày kích hoạt**.

**A3. K-3: cài đè không hỏi key**
1. Chạy lại bộ cài 0.9.12. Đúng khi: **không** có trang Kích hoạt, cài thẳng.

**A4. K-12 (phần 1) + K-4: khung chat khi mất giấy phép**
1. Mở AutoCAD → `CLAUDECHAT`. Đúng khi: dùng được bình thường; trên Sheet **dòng của cậu** cột **Lần cuối dùng** = giờ vừa
   rồi, cột **Phiên bản** = `0.9.12` (chữ, không phải `2000.…`).
2. Đóng AutoCAD → đổi tên `license.txt` thành `license.bak` → mở lại AutoCAD. Đúng khi: khung chat hiện thẻ **🔒 Kích hoạt**,
   gõ tin nhắn bị chặn. Máy đang `Active` nên vài giây sau plugin **tự lấy lại giấy phép** và mở khóa (đó là K-13, đạt
   cũng ghi lại). Nếu không tự mở thì dán KEY vào ô của thẻ → đúng khi báo "Đã kích hoạt" và hiện thẻ Bắt đầu.

**A5. K-7: cài ngầm có key**
1. Đóng AutoCAD → đổi tên `license.txt` thành `license.bak` (xóa `license.bak` cũ nếu trùng tên).
2. `Win + R` → dán (sửa đường dẫn tới file vừa tải, có thể tên là `ClaudeCAD-Setup (1).exe`, và thay KEY):
   `"%UserProfile%\Downloads\ClaudeCAD-Setup.exe" /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX` → Enter.
3. Đúng khi: không hiện cửa sổ nào, khoảng 1 phút sau thư mục dữ liệu có lại `license.txt`; mở AutoCAD dùng được ngay.

---

## Phần B. Khóa từ xa (10 phút): K-9, K-10, K-14 + lỗi "Disabled vẫn dùng được"

**B1. K-9: đổi Disabled**
1. AutoCAD đang mở, khung chat dùng được. Trên Sheet, **dòng của cậu**: **Trạng thái** → `Disabled`. Ghi lại giờ đổi: `__:__`.
2. **Mở lại AutoCAD.** Đúng khi: trong khoảng 5 giây khung chat hiện thẻ **🔒 "Máy này đã bị chủ plugin tạm khóa…"**, gửi tin
   và chạy macro đều bị chặn. Trang **Nhật ký** của Sheet có dòng **"Sửa Trạng thái" Active → Disabled**.
3. **Xác nhận lỗi cũ "Disabled vẫn dùng được":** nếu sau bước 2 khung chat **vẫn dùng được**, đừng làm tiếp. Thu bằng chứng:
   - Ảnh ⚙ ▸ **Hướng dẫn bắt đầu** → dòng **Kích hoạt** (từ bản 0.9.13 dòng này ghi thêm "kiểm tra gần nhất …: thành công /
     thất bại (lý do)").
   - File log: gõ lệnh `CLAUDECHATLOG` → mở file log mới nhất bằng Notepad → `Ctrl + F` tìm `device status` và
     `status check` → chụp các dòng đó (không có key trong log).
   - Ảnh dòng của cậu trên Sheet (https://drive.google.com/drive/search?q=ClaudeCAD) và dòng "Sửa Trạng thái" trong trang
     **Nhật ký**. Kiểm luôn: mã máy này có **2 dòng** trên trang Thiết bị không (`Ctrl + F` tìm mã máy). Có 2 dòng thì đó là
     nguyên nhân (máy chủ cũ chỉ đọc dòng đầu; đã sửa ở máy chủ 0.9.13).
   - Gửi tớ kèm mã máy và giờ đổi. Nếu khóa đúng thì ghi "lỗi cũ không tái hiện".
   Các nguyên nhân đã biết (thiết kế, xem [`activation/README.md`](../activation/README.md#khi-nào-máy-đã-đổi-disabled-vẫn-dùng-được-rà-ngày-02122026)):
   chưa tới lần kiểm tra (bản ≤ 0.9.8 cách ~6 giờ), máy không hỏi được máy chủ (tối đa 7 ngày), bộ cài thử build trước 11/11.

**B2. K-10: máy Disabled không xin lại được**
1. Đóng AutoCAD → đổi tên `license.txt` thành `license.bak` → mở lại AutoCAD → thẻ **🔒 Kích hoạt** hiện ra.
2. Dán KEY đúng → bấm kích hoạt. Đúng khi: báo **"…tạm khóa…"**, không kích hoạt.
3. Bấm **Gửi yêu cầu kích hoạt** (nếu thẻ có nút này). Đúng khi: cũng báo tạm khóa; Gmail **không** có thư mới.
4. Khôi phục: đóng AutoCAD → đổi `license.bak` về `license.txt`.

**B3. K-14: xóa file cấu hình không né được khóa**
1. `Win + R` → dán `%AppData%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle\Contents` → Enter → đổi tên `activation.json`
   thành `activation.bak`.
2. Mở lại AutoCAD. Đúng khi: **vẫn** thẻ 🔒 "tạm khóa" (link máy chủ nằm sẵn trong plugin).
3. Khôi phục: đổi `activation.bak` về `activation.json`.

**B4. Mở lại**: Sheet **Trạng thái** → `Active` → bấm **Kiểm tra lại** trên thẻ 🔒. Đúng khi: mở khóa ngay, không cần key.

---

## Phần C. Thông báo phiên bản và tin nhắn (20 phút): K-17, K-18, K-19, K-21, K-22

**C1. K-17: bảng tính bản 2**
1. Trang **Thiết bị** có các cột *Cập nhật lên bản ▾, Kiểu thông báo ▾, Thông báo, Thông báo đã gửi lúc, Đã gỡ lúc* và
   *Thời hạn ▾, Ngày bắt đầu, Hết hạn, Còn lại (ngày)*. Có trang **Phiên bản** (0.9.12 ở đầu), **Tổng quan** (ô B4 =
   `0.9.12`), **Nhật ký**.
2. Kéo cột **Trạng thái** sang chỗ khác (giữ nguyên chữ tiêu đề) → mở lại AutoCAD. Đúng khi: vẫn dùng được bình thường.
   Kéo về chỗ cũ cũng được.

**C2. K-18: chọn bản cho máy**
1. **Dòng của cậu**: **Cập nhật lên bản** ▾ `0.9.11`, **Kiểu thông báo** để trống → mở lại AutoCAD.
2. Đúng khi: thẻ **"Có phiên bản 0.9.11 cho máy này"** có nút **Tải về** và **Để sau**. Bấm **Tải về** → trình duyệt tải
   `ClaudeCAD-Setup.exe` từ `…/releases/download/v0.9.11/…` (**không chạy** file này ở bước này). Bấm **Để sau** → thẻ biến
   mất; mở lại AutoCAD → thẻ hiện lại.

**C3. K-19 (2 ý đầu): kiểu thông báo**
1. **Kiểu thông báo** → `Chỉ báo` → mở lại AutoCAD. Đúng khi: thẻ "Có phiên bản 0.9.11…" **không có nút**, không có chữ
   CLAUDECHATUPDATE.
2. **Kiểu thông báo** → `Không báo` → mở lại AutoCAD. Đúng khi: không có thẻ nào. Gõ lệnh `CLAUDECHATUPDATE` → lệnh vẫn chạy
   (báo "0.9.12 là bản mới nhất").
3. Xóa trống **Cập nhật lên bản** và **Kiểu thông báo**. (Ý thứ 3 của K-19 cần máy chạy bản cũ: làm ở phần F.)

**C4. K-21: tin nhắn tới máy**
1. Ô **Thông báo** của dòng của cậu gõ 2 dòng (xuống dòng trong ô: `Alt + Enter`), ví dụ `Chiều nay bảo trì.` / `Lưu bản vẽ trước nhé.`
   → mở lại AutoCAD.
2. Đúng khi: thẻ **✉ "Tin nhắn từ chủ plugin"** đúng chữ, giữ xuống dòng; cột **Thông báo đã gửi lúc** có giờ; **Nhật ký** có
   "Đã gửi thông báo". Mở lại AutoCAD → **không** hiện lại. Sửa nội dung ô → mở lại AutoCAD → hiện tin mới.
3. Xóa trống ô **Thông báo**.

**C5. K-22: nhật ký, tô màu, email tuần**
1. Trang **Nhật ký** có các dòng "Sửa Trạng thái", "Sửa Kiểu thông báo", "Sửa Cập nhật lên bản" của các bước trên (cũ → mới).
2. Dòng máy thử `CC-1234-5678-9ABC`: ô **Lần cuối dùng** gõ ngày cách đây 10 ngày (vd. hôm nay 02/12/2026 thì gõ
   `22/11/2026 09:00`). Ô phải **căn phải** (Sheet hiểu là ngày); căn trái là Sheet hiểu thành chữ, gõ lại đúng dạng ngày
   của bảng tính. Đúng khi: cả dòng tô **vàng**. Gõ ngày cách đây 40 ngày → **đỏ**.
3. Apps Script (https://script.google.com/home → ClaudeCAD kích hoạt → `Mã.gs`) → ô chọn hàm → `guiEmailHangTuan` → ▶ **Chạy**.
   Đúng khi: Gmail có thư **"[ClaudeCAD] Tóm tắt thiết bị tuần …"**, mục "Lâu không dùng" có máy thử.

---

## Phần D. Thời hạn sử dụng (15 phút): K-25, K-26, K-27

**D1. K-25: chọn thời hạn**
1. **Dòng của cậu**: **Thời hạn** ▾ `7 ngày`. Đúng khi: ngay lúc đó **Ngày bắt đầu** = giờ hiện tại (dạng `dd/MM/yyyy HH:mm`),
   **Hết hạn** = 7 ngày sau, **Còn lại (ngày)** = `7`; **Nhật ký** có "Sửa Thời hạn (trống) → 7 ngày".

**D2. K-26: thẻ báo trước**
1. **Thời hạn** → `30 ngày`. Sửa ô **Ngày bắt đầu** lùi 16 ngày (vd. hôm nay 02/12/2026 thì gõ `16/11/2026 08:00`) → mở lại
   AutoCAD. Đúng khi: thẻ **⏳ "Còn 14 ngày sử dụng ClaudeCAD trên máy này…"**. Mở lại AutoCAD → **không** hiện lại.
2. Sửa **Ngày bắt đầu** lùi 28 ngày (vd. `04/11/2026 08:00`) → mở lại AutoCAD. Đúng khi: **một** thẻ ⏳ màu cam "Còn 2 ngày…"
   (chỉ một thẻ, không hiện thêm thẻ "7 ngày"). ⚙ ▸ Hướng dẫn bắt đầu → dòng Kích hoạt có "còn 2 ngày". Ô **Còn lại** trên
   Sheet tô cam.

**D3. K-27: khóa đúng giờ khi đang mở AutoCAD**
1. **Thời hạn** vẫn là `30 ngày` từ D2. Xem giờ hiện tại, ví dụ `02/12/2026 15:10`. Sửa **Ngày bắt đầu** = lùi 30 ngày
   + 4 phút, ví dụ `02/11/2026 15:14` (Hết hạn sẽ là 15:14 hôm nay).
2. Mở lại AutoCAD (lúc này hiện thẻ ⏳ "Còn chưa tới 1 ngày…" là đúng), dùng bình thường, **để nguyên** tới quá giờ hết
   hạn khoảng 1 phút.
3. Đúng khi: đúng giờ khung chat tự khóa, thẻ 🔒 **"Hết thời hạn sử dụng ClaudeCAD trên máy này… để gia hạn"**, toast "ClaudeCAD
   đã hết thời hạn sử dụng", gửi tin bị chặn. Trên Sheet (tải lại trang) ô **Còn lại** = "Hết hạn" nền đỏ, ô **Trạng thái**
   vẫn `Active`; **Nhật ký** có "Hết thời hạn sử dụng".
4. **Giữ nguyên trạng thái hết hạn** để làm phần E.

---

## Phần E. Mất mạng, đồng hồ, sửa file (15 phút, khôi phục được): K-28, K-12 (phần 2)

**E1. K-28: hết hạn khi mất mạng / chỉnh lùi đồng hồ**
1. Ngắt mạng: `Win + R` → `ms-settings:network-airplanemode` → bật **Chế độ máy bay** (hoặc rút dây mạng).
2. Mở lại AutoCAD. Đúng khi: **vẫn khóa** "Hết thời hạn sử dụng…".
3. Chỉnh lùi đồng hồ: `Win + R` → `ms-settings:dateandtime` → tắt **Đặt giờ tự động** → **Thay đổi** → lùi 3 ngày → mở lại
   AutoCAD. Đúng khi: **vẫn khóa** (câu báo "Hết thời hạn…" hoặc "Đồng hồ máy đang chậm hơn…").
4. **Khôi phục đồng hồ**: `ms-settings:dateandtime` → bật lại **Đặt giờ tự động**. Tắt Chế độ máy bay.
5. Nhập lại key: đóng AutoCAD → đổi `license.txt` thành `license.bak` → mở lại AutoCAD → dán KEY. Đúng khi: báo đã kích hoạt
   nhưng vẫn thẻ 🔒 "Hết thời hạn…" (key không mở được thời hạn).
6. Gia hạn: Sheet **Thời hạn** chọn lại `7 ngày` → bấm **Kiểm tra lại**. Đúng khi: mở khóa ngay; Ngày bắt đầu = giờ vừa chọn.

**E2. K-12 (phần 2): sửa tay file trạng thái**
1. Bật Chế độ máy bay. Đóng AutoCAD. Mở `%LocalAppData%\ClaudeCAD\status.txt` bằng Notepad → đổi **một ký tự bất kỳ ở cuối
   dòng** (phần chữ ký) → Lưu.
2. Mở lại AutoCAD. Đúng khi: thẻ 🔒 "Chưa xác nhận được máy này với chủ plugin…" (file bị sửa không còn hợp lệ).
3. Khôi phục: tắt Chế độ máy bay → **Kiểm tra lại**. Đúng khi: mở khóa (plugin ghi lại `status.txt` từ máy chủ).

---

## Phần F. Máy chạy bản cũ 0.9.11 (15 phút): K-19 (ý 3), K-20, K-29

1. Đóng AutoCAD → chạy bộ cài **0.9.11** (link ở phần Chuẩn bị). Xóa file `%LocalAppData%\ClaudeCAD\updates\last-check.txt`
   (để plugin kiểm tra bản mới ngay, không đợi tới mai) → mở AutoCAD. Đúng khi: Sheet cột Phiên bản = `0.9.11`.
2. **K-19 (ý 3):** **Kiểu thông báo** → `Báo + nút Tải về`, **Cập nhật lên bản** để trống → mở lại AutoCAD. Đúng khi: thẻ
   **"Có phiên bản 0.9.12"** có nút **Tải về**. Xóa trống **Kiểu thông báo**.
3. **K-20:** trang **Tổng quan** ô **B3** gõ `0.9.12`; dòng của cậu **Kiểu thông báo** → `Không báo` → **đợi 5 phút** (máy chủ
   nhớ ô B3 trong 5 phút) → mở lại AutoCAD. Đúng khi: vẫn có thẻ **cam** "Máy này cần cập nhật lên bản 0.9.12" (không nút).
   Xóa trống **B3** và **Kiểu thông báo** → đợi 5 phút → mở lại AutoCAD → hết thẻ.
4. **K-29:** **Thời hạn** `3 ngày`, **Ngày bắt đầu** lùi 4 ngày (vd. `28/11/2026 08:00`) → mở lại AutoCAD. Đúng khi: khung chat
   khóa với thẻ 🔒 câu chung (bản cũ không có câu "Hết thời hạn" và không có thẻ ⏳). Chạy `guiEmailHangTuan` (như C5) → thư
   có mục **"Đã hết thời hạn"** liệt kê máy này. Sau đó **Thời hạn** → `Vĩnh viễn` → **Kiểm tra lại** → mở khóa.
5. **Trả máy về 0.9.12:** đóng AutoCAD → chạy bộ cài **0.9.12**.

---

## Phần G. Cần máy thứ hai (10 phút, tùy chọn): K-5, K-6

**G1. K-5: chép giấy phép sang máy khác**
1. Chép `%LocalAppData%\ClaudeCAD\license.txt` của máy này sang cùng thư mục trên **máy thứ hai** đã cài ClaudeCAD.
2. Mở AutoCAD trên máy thứ hai. Đúng khi: khung chat báo giấy phép **của máy khác**, không dùng được.
3. Khôi phục: xóa `license.txt` vừa chép trên máy thứ hai.

**G2. K-6: máy không có mạng (mã offline)**
1. Apps Script → `Mã.gs` → gần đầu file sửa dòng `var MAY_THU_CONG = 'CC-0000-0000-0000';` thành mã máy của máy thứ hai → 💾
   Lưu → chọn hàm `taoKeyThuCong` → ▶ **Chạy**. Gmail có thư **"[ClaudeCAD] Key thủ công cho CC-…"**, trong đó có 2 dòng
   `CCL1|…` và `CCS1|…|offline|…`.
2. Máy thứ hai: bật Chế độ máy bay → mở AutoCAD → dán **cả hai dòng** vào ô key của thẻ 🔒 Kích hoạt. Đúng khi: dùng được dù
   không có mạng.
3. Khôi phục: sửa `MAY_THU_CONG` về `'CC-0000-0000-0000'` → 💾 Lưu (không cần triển khai lại). Tắt Chế độ máy bay.

---

## Dọn dẹp cuối buổi

- **Dòng của cậu:** Trạng thái `Active`; xóa trống Cập nhật lên bản, Kiểu thông báo, Thông báo, Thời hạn (hoặc `Vĩnh viễn`).
- Trang **Tổng quan**: ô B3 trống.
- Máy: bản 0.9.12, đồng hồ tự động, không ở Chế độ máy bay; `activation.json` đúng tên; không còn file `license.bak` thừa.

## Báo kết quả cho tớ

Gửi theo mẫu (mục nào chưa làm thì bỏ qua). Mục không đạt gửi kèm ảnh màn hình; **không** gửi key:

```
K-1 đạt / không đạt: …
K-2 …
…
Lỗi cũ Disabled: không tái hiện / vẫn dùng được (kèm mã máy, giờ, ảnh)
```

Tớ ghi kết quả vào `docs/test-log.md`. Mục nào lỗi thì tớ sửa trong phần của tớ, rồi báo cậu trước khi gộp / phát hành.
