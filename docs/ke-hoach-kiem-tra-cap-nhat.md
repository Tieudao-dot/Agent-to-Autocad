# Kế hoạch: Claude biết bản cập nhật + "Kiểm tra ngay" (đã duyệt 07/12, đã code — dự kiến 0.9.14)

Yêu cầu 07/12/2026 (chủ dự án chọn "Cách B", thread QnA chuyển sang): khách hỏi Claude "có bản cập nhật mới không" thì
Claude trả lời "không tra được" (máy 0.9.10, AutoCAD 2026). Áp dụng từ bản phát hành kế tiếp (0.9.14).

## 1. Hiện trạng (đã đọc code)

| Chỗ | Đang làm gì |
| --- | --- |
| `NoticeLogic.Decide` (`Core/Notice.cs`) | Quyết định thẻ cập nhật: bản chủ plugin chọn / bản tối thiểu / bản mới nhất, theo Kiểu thông báo |
| `UpdateService.CheckInBackground` | Đọc `latest.json` **mỗi ngày một lần** (không có cách đọc ngay) |
| `ChatController.CheckDeviceStatus` | Hỏi máy chủ mỗi giờ; từ 0.9.13 thêm: đang dùng mà lần trước quá 15 phút thì hỏi lại |
| Công cụ của Claude | Không có gì về cập nhật. `plugin_version` chỉ có ở `ping` (không phải `get_drawing_info`) |
| Mọi công cụ | Chạy trên luồng chính AutoCAD: gọi mạng ở đó sẽ làm AutoCAD đơ tới 15–20 giây |

Ghi chú: "sửa Sheet xong chờ tới 1 giờ" đúng với máy ≤ 0.9.12. Máy 0.9.13 đang dùng thì tối đa 15 phút.

## 2. Đề xuất: một công cụ `check_updates` + nút ⟳ trong ⚙

Gộp mục 1 và 2 của yêu cầu thành **một** công cụ (rẻ hơn thêm chữ vào `get_drawing_info`, vốn được gọi ở đầu mọi việc).

1. **Công cụ `check_updates`** (không tham số, chỉ đọc). Mô tả ngắn, khoảng 45 token:
   *"Check now for a ClaudeCAD update for this machine (owner's server + newest release) and show the update card.
   Use when the user asks about updates or the plugin version. Reply with `say`."*
   - Hỏi máy chủ (`CheckDeviceStatus`) **và** đọc `latest.json` ngay, cả hai chạy nền (không đơ AutoCAD), chờ tối đa
     ~20 giây; xong thì hiện lại thẻ cập nhật (kể cả thẻ đã bấm "Để sau").
   - Trả cho Claude đúng kết quả `Decide` lúc đó, kèm câu `say` tiếng Việt để Claude nói lại khớp thẻ:

     | Kết quả | `say` (ví dụ) | Lộ số bản? | Link? |
     | --- | --- | --- | --- |
     | Thẻ có **Tải về** | "Có bản 0.9.14 cho máy này. Bấm **Tải về** ở thẻ phía trên." | có | không (nút ở thẻ) |
     | `Chỉ báo` | "Có bản 0.9.14. Liên hệ chủ plugin để được cập nhật." | có | không |
     | `Không báo` | "Máy này chưa có thông báo cập nhật." | **không** | không |
     | Ô trống, chỉ có bản mới nhất | "Có bản 0.9.14. Gõ lệnh CLAUDECHATUPDATE để tải." (như ghi chú cũ) | có | không |
     | Dưới bản tối thiểu | "Máy này cần cập nhật lên bản 0.9.14 (chủ plugin yêu cầu)…" | có | theo kiểu |
     | Đã mới nhất | "Máy đang dùng bản mới nhất (0.9.14)." | — | — |
     | Không kết nối được | "Chưa kiểm tra được (không có mạng…). Thông tin theo lần kiểm tra lúc HH:mm: …" | theo kiểu | — |

     Không bao giờ đưa link cho Claude: nút ở thẻ là đường tải duy nhất (Claude không tự chế link).
2. **Nút ⟳ "Kiểm tra cập nhật"** trong menu ⚙ của khung chat: làm đúng việc trên, kết quả hiện ở dòng thông báo trong
   khung chat (và thẻ, nếu có). Cũng là cách để máy nhận ngay thay đổi trên Sheet (Disabled, thời hạn, tin nhắn).
3. **Giới hạn 1 lần / phút / máy** (tính trong phiên AutoCAD, cho cả công cụ lẫn nút): bấm nhanh hơn thì trả
   "Vừa kiểm tra lúc HH:mm:ss, thử lại sau N giây" cùng kết quả lần trước, không gọi máy chủ.
4. Máy chủ Google **không đổi**. Máy ≤ 0.9.13 vẫn như cũ (cần cập nhật lên 0.9.14 mới có).

## 3. Phần sửa

| File | Việc |
| --- | --- |
| `Core/Notice.cs` | `NoticeLogic.Describe(prompt, current, checkedAt, error)` → `say` + các trường; `CheckLimiter` (1 lần / phút). Thuần logic, có test lõi |
| `Sidecar/UpdateService.cs` | `CheckNowAsync()`: đọc `latest.json` ngay (bỏ qua mốc mỗi ngày), cập nhật `KnownLatest` |
| `Sidecar/Activation.cs` / `ChatController.cs` | `CheckDeviceStatus` có bản chờ được (Task); `CheckUpdatesNowAsync()` dùng chung cho công cụ + nút; hiện lại thẻ |
| `ChatController.cs` `HandleToolCall` | `check_updates` chạy nền, không qua luồng chính AutoCAD |
| `UI/ChatControl.cs` | Mục ⚙ ⟳ "Kiểm tra cập nhật" (sự kiện `CheckUpdatesRequested`) |
| `agent/src/tools/*.ts` | Khai báo `check_updates` (+ chạy thử khô `dryRun.ts`) |
| Test | Lõi: `NoticeTests` (+~6: mỗi kiểu thông báo, không lộ số bản khi `Không báo`, giới hạn 1 phút, mất mạng); trợ lý: công cụ có mặt, mô tả ≤ 300 ký tự, danh sách công cụ vẫn dưới ngưỡng |
| Tài liệu | `docs/huong-dan-su-dung.md`, `activation/README.md` (mục Kiểu thông báo), `docs/test-log.md` (mục K mới), `bo-cai/README.md` (dòng 0.9.14 chưa phát hành), `docs/progress.md` |

## 4. Chi phí

- **Token khi khách dùng:** thêm ~45 token vào phần cố định mỗi lượt (~29 400 token, tức +0,15 %, được cache); mỗi lần
  Claude gọi công cụ thêm ~60–100 token. `get_drawing_info` không đổi.
- **Token để làm** (ước lượng, tớ không thấy số chính xác): mức vừa, tương đương đợt "thời hạn sử dụng" phần plugin:
  sửa ~7 file, 2 lần build (net48, net8) + test lõi + test trợ lý, **1 lượt CI Windows** (~25 phút chờ, chạy nền).
  Cách nhẹ hơn: bỏ nút ⚙ (chỉ công cụ) tiết kiệm khoảng 1/5.
- **Thời gian:** khoảng 1–1,5 giờ.

## 5. Ngoài phạm vi / chưa làm

- Không đổi máy chủ, không đổi thẻ hiện có, không tự tải / tự cài.
- Phát hành 0.9.14: thread Gộp nhánh & phát hành, khi cậu đồng ý.
