# Giao diện theo phong cách AutoCAD

Quyết định thiết kế cho khung chat ClaudeCAD: trông và cư xử như một palette gốc của AutoCAD
(Properties, Layer Properties), thay vì một ứng dụng chat kiểu web đặt trong AutoCAD.

Màn mẫu: artifact "ClaudeCAD — giao diện mẫu UX" (A1 khung chat, A2 cài đặt, B xác nhận,
C bắt đầu + lỗi, D trong lúc làm, E icon thanh trạng thái, F thu gọn).

## 1. Màu và font lấy từ AutoCAD

AutoCAD 2022 (24.1) và 2025 (25.0) đều có `Autodesk.Windows.Palettes.PaletteTheme`
(AdUiPalettes.dll), đọc qua `Autodesk.Windows.Themes.ThemeManager.Instance.CurrentPaletteTheme`.

`UI/AcadTheme.cs` đọc bằng **reflection** — cố ý, vì plugin phải build và nạp được khi không có
assembly đó (csproj chỉ tham chiếu acmgd/acdbmgd/accoremgd/AdWindows ở chế độ Install, và UI test
chạy không có AutoCAD). Thuộc tính nào thiếu thì khóa màu đó giữ giá trị dựng sẵn trong `UI/Theme.cs`.

| Khóa trong `Theme.cs` | Thuộc tính PaletteTheme (thử theo thứ tự) |
| --- | --- |
| `PanelBg`, `AssistantBg` | `PaletteContainerBackgroundColor`, `PaletteBackgroundColor` |
| `HeaderBg`, `CardBg` | `CategoryBackgroundColor`, `PropertyInspectorCategoryBackgroundColor` |
| `InputBg`, `CodeBg` | `TextInputBackgroundColor`, `TextInputBackgroundBrush` |
| `Fg` | `ControlTextColor`, `PaletteTextActiveColor` |
| `MutedFg` | `TextInputInactiveTextColor`, `ListBoxInactiveTextColor` |
| `Border` | `CategoryBorderColor`, `TextInputBorderColor` |
| `UserBg`, `ChipBg` | `SquareButtonBackgroundColor`, `CategoryBackgroundColor` |
| `HoverBg` | `SquareButtonHoverBackgroundBrush`, `ListBoxHoverBackgroundBrush` |
| `PressBg` | `SquareButtonClickBackgroundBrush`, `ListBoxSelectBackgroundBrush` |
| `Accent` | `TextInputActiveBorderColor`, `ListBoxSelectBorderColor` |
| `LinkFg` | `PaletteHyperlinkTextColor` |
| Font | `NormalFont` → `FontFamily`, `FontSize`, `FontWeight`, `FontStyle` |

Quy tắc:

- Màu trong suốt (`A == 0`) coi như "không đặt" → giữ màu dựng sẵn, tránh chữ vô hình.
- Cỡ chữ ngoài khoảng 8–24 bị bỏ qua (đề phòng point vs pixel).
- Cỡ chữ theo AutoCAD khi `PaletteSettings.FontAuto` còn bật; người dùng tự chọn cỡ → tắt hẳn.
- Người dùng ép tối/sáng trái với AutoCAD → chỉ lấy **font**, không lấy màu (`Info.FontOnly()`).
- Đổi theme: sự kiện `ThemeManager.PropertyChanged`; dự phòng là biến hệ thống `COLORTHEME`
  (0 = tối, 1 = sáng) đã dùng từ trước.

## 2. Lớp vỏ palette

- Góc vuông (0–2 px) thay vì bo 4/6/10 px; không bong bóng chat — tin nhắn là khối phẳng toàn
  chiều rộng, có nhãn nhỏ "CẬU" / "CLAUDE" và vạch mảnh phân cách.
- Thanh công cụ là hàng icon 16 px đơn sắc, mỗi nút có tooltip giải thích ngắn gọn.
- Các mục dài (Cài đặt, Skill, bước đang làm) là tiêu đề nhóm thu gọn được, như nhóm
  General / Geometry trong Properties.
- Màu nhấn chỉ ở nút chính của mỗi thẻ và ô đang nhập, không rải khắp palette.
- Shadow mảnh ở thanh công cụ, thanh nhập và các thẻ để tách khỏi nền model space.
- Cài đặt dựng theo lưới 2 cột (tên bên trái, giá trị bên phải) như palette Properties.
- Lỗi và cảnh báo dùng icon ⊗ / ⚠ + chữ thường + nút xử lý, không tô nền đỏ cả thẻ.

## 3. Điểm vào trong AutoCAD

| Điểm vào | Trạng thái | Ghi chú |
| --- | --- | --- |
| Icon thanh trạng thái + bong bóng | Đã làm (`UI/StatusTray.cs`) | `Application.StatusBar.TrayItems`, `TrayItem.ShowBubbleWindow`: xám = chưa kết nối, thường = sẵn sàng, chấm xanh = đang làm, chấm vàng = cần xác nhận. Bong bóng chỉ hiện khi palette thu gọn / đóng; tắt được trong Cài đặt. |
| Menu chuột phải "Hỏi Claude về đối tượng đã chọn" | Không làm đợt này | `Application.AddObjectContextMenuExtension` có sẵn nếu sau này cần. |
| `CC <yêu cầu>` + in kết quả ở command line | Không làm đợt này | `Editor.WriteMessage` / `GetString`. |
| Tab ribbon | Bỏ | `ComponentManager.Ribbon` có sẵn nhưng chiếm chỗ ribbon, không làm. |

## 4. Quy ước thao tác

- Esc trong ô nhập = Dừng lượt; Esc trong bản vẽ vẫn là của AutoCAD.
- Enter gửi, Shift+Enter xuống dòng.
- "Xem trên bản vẽ" dùng đúng cơ chế chọn đối tượng (grip) của AutoCAD; Esc bỏ chọn.
- Nút hoàn tác ghi rõ "tương đương 1 lần U".
- Thuật ngữ giữ tiếng Anh của AutoCAD (Layer, Block, Hatch, Dim, Polyline, Xref) trong câu tiếng Việt.
- Số đo theo đơn vị bản vẽ ("tường 220"), tọa độ kiểu `(12000, 8500)`.
- Giữ nguyên neo trái/phải, auto-hide, đổi cỡ của palette; icon palette đổi theo theme
  (`PaletteSet.SetThemedIcon`).

## 5. Nguồn

- [Biến COLORTHEME — Autodesk Help 2022](https://help.autodesk.com/cloudhelp/2022/ENU/AutoCAD-LT/files/GUID-64D9B2CD-E6C6-423B-8AA9-A876CF9502C0.htm)
- [Lớp PaletteSet — AutoCAD .NET Reference](https://help.autodesk.com/cloudhelp/2022/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_Windows_PaletteSet.html)
- Thư viện tham chiếu NuGet `AutoCAD.NET` 24.1.51000 và 25.0.1 (AdUiPalettes, AcMgd, AdWindows):
  các thuộc tính và API trong bảng trên đều có ở cả hai bản.
- Nền model space tối mặc định RGB 33, 40, 48 (tài liệu Autodesk).

## 6. Tooltip

Mỗi nút icon và mỗi nút hành động đều có tooltip dạng **"Tên — giải thích ngắn"**, ví dụ
"Chat mới — mở đoạn chat mới cho bản vẽ này, đoạn cũ vẫn xem lại được". Nút icon không đủ chỗ ghi
số lượng, nên khi có nội dung (Macro đã lưu, Phiên bản, Ghi chú) icon chuyển sang màu nhấn và số
lượng nằm trong tooltip — giống nút đang bật trong AutoCAD.

## 7. Thu gọn (màn F)

Nút ⌄ trên thanh công cụ co palette lại tại chỗ: chỉ còn hàng công cụ, một dòng trạng thái và ô nhập.

- **Không tải lại gì**: phần chat chỉ ẩn (`Visibility`), mở rộng là thấy nguyên đoạn chat của phiên.
- **Enter gửi ngay**, Shift+Enter xuống dòng — như khi mở rộng.
- **Dòng trạng thái** khi đang thu gọn: "● Đang làm · … · N thao tác" lúc chạy; "✓ Đã xong: <dòng đầu câu trả lời>
  · bấm để xem" khi xong; "⊗ …" khi lỗi / hết hạn mức. Bấm dòng đó hoặc ⌃ để mở rộng.
- **Tự mở rộng chỉ khi cần cậu quyết**: thẻ xác nhận, thẻ kế hoạch, đăng nhập, kích hoạt. Lỗi thường chỉ báo trên dòng.
- **Kích thước**: palette nổi co chiều cao còn ~170 px và nhớ chiều cao cũ để trả lại; palette neo giữ cột của
  AutoCAD (AutoCAD quản kích thước cột neo), ô nhập chuyển lên sát thanh công cụ.
- Trạng thái thu gọn không lưu qua lần mở AutoCAD sau (theo lựa chọn của chủ plugin).

## 8. Gửi thêm ý khi CAD đang làm

Tin gõ lúc Claude bận được **xếp hàng** ở plugin và gửi khi lượt kết thúc sạch; nó không chen vào giữa lượt.
Lý do: sidecar và cổng xác nhận tính "một tin = một lượt" (đếm đối tượng bị ảnh hưởng, câu đồng ý/từ chối,
ghép kết quả với lượt). Chèn tin giữa lượt sẽ làm lệch các phép tính an toàn đó. Sau lỗi, hết hạn mức, Dừng,
hoặc khi lượt vừa hỏi "đồng ý?", chữ được trả về ô nhập để người dùng tự quyết — một tin chờ không bao giờ
tự trả lời hộ một câu hỏi xác nhận.

## 9. Hàng icon dưới ô nhập (màn A1)
Bốn nút đính kèm dưới ô nhập dùng cùng `IconButton` với thanh công cụ: ⬚ Chọn đối tượng, ✛ Lấy điểm,
▨ Ảnh, ⛶ Chụp. Tooltip theo mẫu "Tên — giải thích ngắn". Nút **Gửi** vẫn là nút chữ, vì đó là hành động chính
và nhãn của nó đổi thành "Gửi thêm" khi CAD đang làm. Các glyph có trong font Segoe UI Symbol của Windows;
nếu máy nào hiện ô vuông trống thì ghi vào test-log UX-18.

## 10. Thẻ "Bắt đầu" (màn C)
`AddWelcomeCard` giữ nguyên chữ ký (danh sách kiểm tra + cần đăng nhập không) nên `ChatController.ShowWelcome`
không đổi. Thẻ có thanh tiêu đề như nhóm Properties và ba hàng `WelcomeStep`: *done* (✓ màu `Theme.OkFg`),
*now* (số màu nhấn, có nút), *later* (mờ). Kích hoạt lấy từ dòng "Kích hoạt", đăng nhập từ dòng "Tài khoản Claude";
các dòng còn lại (Node.js, trợ lý, skill) chỉ hiện ⊗ khi thiếu, đủ thì gộp thành một dòng chữ nhỏ cuối thẻ.
Bước 3 không tự gửi: *Điền vào ô nhập* chỉ đưa câu mẫu vào ô để người dùng xem rồi Enter.

## 11. Danh sách bước (màn D, bản nhẹ)
Chỉ sửa phía plugin, không đổi sidecar: nhóm "Thao tác" của mỗi câu trả lời là danh sách bước. Lúc lượt chạy
nhóm mở và tiêu đề là "Đang làm · bước N: <lệnh cuối>"; khi `Finish` hoặc `EndAssistantCore` (Dừng, lỗi) gọi
`Settle()` thì nhóm gập lại về "Thao tác (N) · x s". Lệnh giống nhau gọi liên tiếp gộp một dòng "×N".
So với màn D còn thiếu: tên bước theo ý Claude ("Vẽ tường 220/110"), các bước chưa làm (○) và thanh %. Các phần
đó cần sidecar gửi kế hoạch của Claude; chưa làm, để không bịa tiến độ.

## 12. Tiến độ từng bước thật (màn D, bản đầy đủ)
Nguồn bước là dữ liệu thật, theo thứ tự ưu tiên: các bước của thẻ kế hoạch người dùng đã bấm **Làm**
(`plan_request` → `ChatController._planSteps[id]`, chọn khi "go"), hoặc danh sách Claude khai trong lần gọi
`report_progress` đầu tiên khi không có thẻ kế hoạch (thẻ kế hoạch bị tắt). Claude gọi `report_progress(step)`
ngay trước khi bắt đầu mỗi bước; sidecar gửi tin `progress` cho palette.

Vì sao là tool riêng chứ không suy ra từ lệnh: plugin không biết lệnh nào thuộc bước nào, đoán sẽ là bịa.
`report_progress` là tool cục bộ của sidecar (như `propose_plan`): không đi qua cổng xác nhận (`affectedCount` = 0),
không gửi `tool_status` nên không đếm vào "N thao tác", không đặt cờ "lượt này đã hỏi", và vẫn chạy ở Chỉ xem.
Phép tính "một tin = một lượt" không đổi vì tool này không tạo tin nhắn nào.

Hiển thị: nhóm "Bước N/M: <tên>" trên câu trả lời, vạch mảnh = số bước xong / tổng; danh sách lệnh gập dưới.
Dòng "đang làm" (vẫn hiện khi thu gọn) đổi thành "● Bước N/M: <tên> · thời gian · N thao tác". Hết lượt:
sạch thì bước đang làm thành ✓ ("Đã làm N/M bước"); Dừng / lỗi thì bước đó "dừng giữa chừng". Không lưu vào lịch
sử chat: mở lại đoạn chat cũ chỉ còn danh sách lệnh như trước.

## 13. Cấu trúc file khung chat (tách 12/2026)
`UI/ChatControl.cs` (trước 3.635 dòng) được tách bằng `partial class`, chỉ di chuyển code, không đổi tên hay logic
(293 thành viên trước và sau). Field có giá trị khởi tạo vẫn nằm ở file chính, trừ `_insertAt = -1` và hai hằng
số, vốn không phụ thuộc thứ tự.

| File | Dòng | Chứa gì |
| --- | ---: | --- |
| `ChatControl.cs` | 556 | `ComposedMessage`, sự kiện gửi cho controller, field, constructor dựng toàn bộ giao diện |
| `ChatControl.Parts.cs` | 347 | Viên gạch dùng chung: nút, nút icon, nhóm thu gọn `Category`, chữ mờ, khung ⚙, `Ui` / `Enqueue`, thêm tin và cuộn |
| `ChatControl.Settings.cs` | 108 | Áp cài đặt và theme: `ApplySettings`, sáng / tối, font AutoCAD, Ctrl+lăn chuột, danh sách mẫu lệnh |
| `ChatControl.Input.cs` | 234 | Ô nhập: phím (Enter / Esc / lịch sử), dán, gửi, popup mẫu lệnh `/` và tên `@` |
| `ChatControl.Attachments.cs` | 317 | Đính kèm: chip đối tượng chọn, ảnh (chọn, kéo thả, dán, chụp vùng đang xem), chọn layer |
| `ChatControl.Skills.cs` | 294 | Popup Skill, thẻ chung `Card` / `PlaceCard`, thẻ nháp skill, thẻ kế hoạch |
| `ChatControl.History.cs` | 395 | Đoạn chat: nạp lịch sử, tin của cậu / Claude, tiến độ từng bước, dòng lệnh, ghi chú, thẻ lỗi và xác nhận |
| `ChatControl.Compact.cs` | 190 | Trạng thái: kết nối, dòng "đang làm", tin chờ gửi, thanh hạn mức, `SetBusy`, chế độ thu gọn |
| `ChatControl.Tools.cs` | 352 | Gợi ý bước tiếp, Chỉ xem, ghi chú dự án, macro, phiên bản bản vẽ |
| `ChatControl.Cards.cs` | 350 | Toast, thẻ hạn mức, tài khoản và ô API key, thẻ đăng nhập, thẻ Bắt đầu |
| `ChatControl.Access.cs` | 307 | Thẻ kích hoạt, khóa máy, cập nhật, tin chủ plugin, thời hạn ⏳ (chỉ hiển thị; logic ở controller) |
| `ChatControl.AssistantView.cs` | 404 | `AssistantView`: một lượt trả lời (chữ, bước lệnh, tiến độ kế hoạch, thẻ, nút) |
| `ChatControl.SelfTest.cs` | 34 | Có từ trước: số liệu cho `CLAUDECHATSELFTEST` |

Thêm tính năng mới: đặt vào file đúng nhóm; file nào vượt ~600 dòng thì tách tiếp theo cùng cách.

## 14. Cấu trúc file controller (tách 12/2026)
`ChatController.cs` (trước 3.158 dòng) tách cùng cách với mục 13: `partial class`, chỉ di chuyển code (263 thành
viên trước và sau, không mất dòng nào). File chính giữ toàn bộ field đầu file, constructor (đăng ký sự kiện,
timer), vòng đời palette, các hàm phụ và `Dispose`, nên thứ tự khởi tạo / gỡ không đổi. Field có giá trị khởi
tạo nằm rải rác ở các mục khác (khóa, danh sách, mốc thời gian, hằng `TimeSpan`) đi theo mục của nó; không cái nào
phụ thuộc thứ tự.

| File | Dòng | Chứa gì |
| --- | ---: | --- |
| `ChatController.cs` | 399 | Field, constructor, vòng đời palette, hàm phụ (bắt lỗi sự kiện AutoCAD…), `Dispose` |
| `ChatController.Skills.cs` | 508 | Cài đặt / theme, skill (+ Add skill), "Sửa" skill (ứng dụng / Mở bằng / Word) |
| `ChatController.Sending.cs` | 578 | Lịch sử theo bản vẽ, gửi tin (payload, ngữ cảnh), bắt đầu và kết thúc lượt |
| `ChatController.Drawing.cs` | 298 | Tương tác bản vẽ (zoom, chọn, lấy điểm), nhìn bản vẽ / Chỉ xem / ghi chú, tóm tắt thay đổi, phiên bản bản vẽ, xuất chat |
| `ChatController.Macros.cs` | 402 | Macro, mẫu lệnh, nháp skill, thẻ kế hoạch |
| `ChatController.Account.cs` | 282 | Đăng nhập và lần mở đầu, hạn mức, tài khoản, báo cáo lỗi |
| `ChatController.Access.cs` | 331 | Kích hoạt, danh sách máy, tin chủ plugin, kiểm lại khi đang dùng, thời hạn theo máy |
| `ChatController.TurnHost.cs` | 198 | `ITurnHost` (phần lượt chat mà bộ điều phối lệnh dùng) và sự kiện tài liệu AutoCAD |
| `ChatController.Ipc.cs` | 338 | Xử lý tin nhắn từ sidecar (IPC) |
| `ChatController.SelfTest.cs` | 111 | Có từ trước: phần cho `CLAUDECHATSELFTEST` |
| `ChatController.Compact.cs` | 120 | Thêm 07/12: thẻ "Nén ngay" khi hội thoại dài, gửi lệnh nén, báo kết quả |

## 15. Quy tắc làm việc với các file khung chat (ChatControl / ChatController)
Áp dụng cho mọi việc đụng `plugin/ClaudeCAD.Plugin/UI/ChatControl*.cs` và `plugin/ClaudeCAD.Plugin/ChatController*.cs`.

1. **Chỉ mở sẵn 3 file hay dùng:** Khung chat – phần chính, Khung chat – đoạn chat, Bộ điều khiển – phần chính
   (cột "Mở sẵn" dưới đây). Các file khác chưa mở.
2. **Có yêu cầu mới:** tra bảng dưới để xác định việc nằm ở file nào. File đó chưa mở thì **hỏi chủ dự án xác nhận
   trước khi mở** (AskUserQuestion, nêu tên tiếng Việt + tên file + vì sao cần mở). Chỉ mở khi được đồng ý.
3. **Khi mở:** tìm bằng grep trước, chỉ đọc đoạn cần sửa, không đọc cả file.
4. **Việc đụng nhiều file:** liệt kê đủ các file cần mở trong một câu hỏi, hỏi một lần.
5. **Thêm code mới:** đặt vào file đúng nhóm; file vượt ~600 dòng thì tách tiếp theo cách ở mục 13–14 và thêm dòng
   vào bảng này. Tên file code giữ tiếng Anh (không đổi); tên tiếng Việt chỉ dùng để gọi và tra cứu.

### Khung chat (`UI/ChatControl*.cs`)
| Tên tiếng Việt | File | Mở sẵn | Chứa gì |
| --- | --- | :---: | --- |
| Khung chat – phần chính | `ChatControl.cs` | ✓ | Sự kiện gửi cho bộ điều khiển, field, constructor dựng toàn bộ giao diện |
| Khung chat – viên gạch giao diện dùng chung | `ChatControl.Parts.cs` | | Nút, nút icon, nhóm thu gọn, chữ mờ, khung ⚙, chạy trên luồng giao diện, thêm tin và cuộn |
| Khung chat – áp cài đặt và giao diện sáng / tối | `ChatControl.Settings.cs` | | Áp cài đặt, sáng / tối, font AutoCAD, phóng chữ, danh sách mẫu lệnh |
| Khung chat – ô nhập tin | `ChatControl.Input.cs` | | Phím Enter / Esc / lịch sử, dán, gửi, popup mẫu lệnh `/` và tên `@` |
| Khung chat – đính kèm và chọn layer | `ChatControl.Attachments.cs` | | Chip đối tượng chọn, ảnh (chọn, kéo thả, dán, chụp vùng đang xem), file Word / Excel / PDF / chữ (nút 📎, kéo thả, dán, chip), chọn layer |
| Khung chat – skill và thẻ kế hoạch | `ChatControl.Skills.cs` | | Popup Skill, thẻ chung, thẻ nháp skill, thẻ kế hoạch |
| Khung chat – đoạn chat | `ChatControl.History.cs` | ✓ | Nạp lịch sử, tin của cậu / Claude, tiến độ từng bước, dòng lệnh, ghi chú, thẻ lỗi và xác nhận |
| Khung chat – dòng trạng thái và chế độ thu gọn | `ChatControl.Compact.cs` | | Kết nối, dòng "đang làm", tin chờ gửi, thanh hạn mức, trạng thái bận, thu gọn |
| Khung chat – gợi ý, chỉ xem, ghi chú, macro, phiên bản | `ChatControl.Tools.cs` | | Gợi ý bước tiếp, Chỉ xem, ghi chú dự án, macro, phiên bản bản vẽ |
| Khung chat – thông báo nhanh, tài khoản, thẻ Bắt đầu | `ChatControl.Cards.cs` | | Toast, thẻ hạn mức, tài khoản và ô API key, thẻ đăng nhập, thẻ Bắt đầu |
| Khung chat – thẻ kích hoạt, khóa máy, cập nhật, thời hạn | `ChatControl.Access.cs` | | Thẻ kích hoạt, khóa máy, cập nhật, tin chủ plugin, thời hạn ⏳ (chỉ hiển thị) |
| Khung chat – một lượt trả lời của Claude | `ChatControl.AssistantView.cs` | | Chữ trả lời, các bước lệnh, tiến độ kế hoạch, thẻ, nút của một lượt |
| Khung chat – số liệu cho lệnh tự kiểm tra | `ChatControl.SelfTest.cs` | | Số liệu cho `CLAUDECHATSELFTEST` |
| Khung chat – thư mục làm việc | `ChatControl.Folder.cs` | | Nút 📁 (ẩn khi tính năng tắt), menu dự án (dự án mới, thêm / bỏ thư mục, đổi tên, viết tắt), chip "📁 dự án · N thư mục · N file" + chip "🔍 Tìm trong dự án", bảng tick thư mục con / file (phạm vi đọc), chip 📏 bộ quy tắc (menu bật / sửa / đổi / kiểm tra; thay thanh riêng từ 21/12), thẻ kết quả kiểm theo quy tắc |
| Khung chat – bản vẽ gốc | `ChatControl.BaseDrawing.cs` | | Thẻ "Chuẩn từ bản vẽ gốc" (duyệt chuẩn dự án, đưa cỡ chữ vào bộ quy tắc) |
| Khung chat – bố cục gọn | `ChatControl.Layout.cs` | | Thêm 21/12 (FB-2): dòng trạng thái một dòng (tooltip kèm "Lượt vừa rồi"), dòng mờ "Đang dùng: skill · quy tắc" ở đầu vùng chat, chỗ đặt các hàng cuộn ngang |
| Khung chat – thẻ hỏi khi trái quy tắc | `ChatControl.Deviation.cs` | | Thêm 22/12 (FB-6): thẻ yêu cầu / quy tắc / nguồn với 2 nút *Vẽ theo quy tắc*, *Vẽ theo yêu cầu* |
| Khung chat – mở cửa sổ lớn | `ChatControl.Expand.cs` | | Thêm 22/12 (FB-9): nút ⤢ của thẻ / câu trả lời, thông báo dài |
| Khung chat – ô Tự động làm | `ChatControl.AutoDecide.cs` | | Thêm 23/12 (FB-24): ô tick cạnh Gửi, dòng báo đang bật |
| Khung chat – thanh tab | `ChatControl.Tabs.cs` | | Thêm 23/12 (FB-17): thanh tab đoạn chat, đổi tên, popup hỏi khi đóng |
| Khung chat – xem luồng khác, câu hỏi theo luồng | `ChatControl.Parallel.cs` | | Thêm 24/12 (FB-23 song song, đợt 1): khung xem tab khác khi đang chạy, câu hỏi nhớ tab, trả lời xếp hàng |
| Bộ điều khiển – hàng chờ giữa các luồng | `ChatController.Parallel.cs` | | Thêm 24/12 (FB-23 song song, đợt 1): xếp hàng tin và câu trả lời, chạy việc kế, việc dở của từng tab |
| Bộ điều khiển – chuyển tin giữa các luồng | `ChatController.TabMessages.cs` | | Thêm 24/12 (song song đợt 6): `send_to_tab`, luồng được gọi tên |
| Bộ điều khiển – bảng ghi chú chung của dự án | `ChatController.SharedNotes.cs` | | Thêm 24/12 (song song đợt 7): gửi kèm tin, nhận đề xuất của CAD, lưu |
| Khung chat – đề xuất ghi chú chung | `ChatControl.SharedNotes.cs` | | Thêm 24/12 (song song đợt 7): thẻ + popup chọn dòng để ghi |
| Cửa sổ ghi chú chung | `SharedNotesWindow.cs` | | Thêm 24/12 (song song đợt 7): thêm, sửa, xóa, xem lại dòng máy khác ghi |
| Trung tâm các khung chat (mỗi bản vẽ một bộ) | `ChatHub.cs` | | Thêm 24/12 (song song đợt 2–3): file nào đứng trước, chỗ chạy, dải các file, đóng file |
| Bộ điều khiển – gắn với một bản vẽ | `ChatController.PerFile.cs` | | Thêm 24/12 (song song đợt 2–3): chờ bản vẽ ra trước, xếp hàng khi đủ 3 file, ngủ khi rảnh |
| Dấu trên thẻ file của AutoCAD | `Drawing/FileTabMark.cs`, `Core/TabTitle.cs` | | Thêm 24/12: ⏳ / 🔔 trước tên file, tự tắt nếu AutoCAD không cho |
| Bộ điều khiển – nhiều file cùng dự án | `ChatController.SharedProject.cs` | | Thêm 24/12 (song song đợt 4): chốt bộ quy tắc trong lượt, báo file khác, nhắc xref |
| Khung chat – dải các file khác | `ChatControl.Files.cs` | | Thêm 24/12 (song song đợt 2, 5): tên file, trạng thái, bấm để mở |
| Khung chat – dùng lại đoạn chat cũ | `ChatControl.OldChats.cs` | | Thêm 22/12 (FB-12): thẻ chọn đoạn chat cũ |
| Khung chat – thẻ chọn bộ quy tắc | `ChatControl.RuleSets.cs` | | Thêm 22/12 (FB-13): mục thêm bộ quy tắc trong menu 📏, thẻ "Dự án có n bộ quy tắc" |
| Bộ điều khiển – thêm quy tắc từ file | `ChatController.RuleImport.cs` | | Thêm 22/12 (FB-13): đọc file, quét lại, file mẫu |
| Khung chat – popup làm xong | `ChatControl.Done.cs` | | Thêm 22/12 (FB-14): gộp các việc xong, nút Hoàn tác |
| Bộ điều khiển – nội dung popup làm xong | `ChatController.Done.cs` | | Thêm 22/12 (FB-14): lượt xong, danh sách đối tượng của câu xác nhận |
| Khung chat – popup vi phạm quy tắc | `ChatControl.Violations.cs` | | Thêm 22/12 (FB-15): Sửa tất cả / Chọn từng cái / Giữ nguyên |
| Bộ điều khiển – kiểm quy tắc trước khi báo xong | `ChatController.RuleGate.cs` | | Thêm 22/12 (FB-15): đọc + đo bản vẽ, hỏi, nhờ sửa, đánh dấu |
| Khung chat – popup đối tượng của quy tắc | `ChatControl.ObjectMatch.cs` | | Thêm 23/12 (FB-15 đợt 2): Đúng / Chọn lại / Không có trong bản vẽ |
| Bộ điều khiển – khớp đối tượng với layer / block | `ChatController.ObjectMatch.cs` | | Thêm 23/12 (FB-15 đợt 2): nhờ AI đoán, hỏi, lưu theo dự án |
| Khung chat – thẻ tiến độ rà soát | `ChatControl.Review.cs` | | Thêm 23/12 (FB-18): số file, lượt, ước tính, nút Dừng |
| Bộ điều khiển – rà soát tự đọc tiếp | `ChatController.Review.cs` | | Thêm 23/12 (FB-18): tự gửi lượt kế, nén khi dài |
| Khung chat – popup hỏi | `ChatControl.Ask.cs` | | Thêm 22/12 (FB-10): câu đang chờ, thanh mở lại popup, thẻ câu hỏi của CAD |
| Popup hỏi | `AskWindow.cs` | | Thêm 22/12 (FB-10): nội dung một câu |
| Cửa sổ lớn | `CardWindow.cs` | | Thêm 22/12 (FB-9): cửa sổ dùng chung, đổi cỡ chữ, nhớ vị trí |
| Hàng cuộn ngang | `HScrollRow.cs` | | Thêm 21/12 (FB-1 / FB-2): `RowPanel` + `HScrollRow` (một hàng không xuống dòng, mũi tên ‹ › chỉ hiện khi còn bị che, lăn chuột / cảm ứng cuộn, tự ẩn khi trống); dùng cho thanh công cụ, gợi ý bước tiếp, hàng chip |
| Cửa sổ tìm trong dự án | `FolderSearchWindow.cs` | | Ô tìm (lớp 1–2 khi ngừng gõ, lớp 3 khi Enter), kết quả theo điều / khoản nhóm theo thư mục, tích để gửi Claude / tạo quy tắc; hộp nhập một dòng `TextPrompt` |
| Bảng duyệt quy tắc | `RuleReviewWindow.cs` | | Bảng sửa quy tắc (đối tượng, thông số, điều kiện, giá trị, đơn vị, layer, phạm vi, loại, nguồn, ⚠ khác số), gợi ý layer, lưu |

### Bộ điều khiển (`ChatController*.cs`)
| Tên tiếng Việt | File | Mở sẵn | Chứa gì |
| --- | --- | :---: | --- |
| Bộ điều khiển – phần chính | `ChatController.cs` | ✓ | Field, constructor (đăng ký sự kiện, timer), vòng đời palette, hàm phụ, giải phóng (`Dispose`) |
| Bộ điều khiển – cài đặt và skill | `ChatController.Skills.cs` | | Cài đặt / giao diện, skill, thêm skill, sửa skill |
| Bộ điều khiển – gửi tin và lượt chat | `ChatController.Sending.cs` | | Lịch sử theo bản vẽ, gửi tin, bắt đầu và kết thúc lượt |
| Bộ điều khiển – thao tác với bản vẽ | `ChatController.Drawing.cs` | | Zoom, chọn, lấy điểm, Chỉ xem, ghi chú, tóm tắt thay đổi, phiên bản bản vẽ, xuất chat |
| Bộ điều khiển – macro, mẫu lệnh, kế hoạch | `ChatController.Macros.cs` | | Macro, mẫu lệnh, nháp skill, thẻ kế hoạch |
| Bộ điều khiển – đăng nhập, hạn mức, tài khoản | `ChatController.Account.cs` | | Đăng nhập, lần mở đầu, hạn mức, tài khoản, báo cáo lỗi |
| Bộ điều khiển – kích hoạt và quản lý máy | `ChatController.Access.cs` | | Kích hoạt, danh sách máy, tin chủ plugin, kiểm lại khi đang dùng, thời hạn |
| Bộ điều khiển – phục vụ lượt lệnh và sự kiện bản vẽ | `ChatController.TurnHost.cs` | | Phần lượt chat mà bộ điều phối lệnh dùng (`ITurnHost`), sự kiện tài liệu AutoCAD |
| Bộ điều khiển – nhận tin từ trợ lý | `ChatController.Ipc.cs` | | Xử lý tin nhắn từ sidecar |
| Bộ điều khiển – lệnh tự kiểm tra | `ChatController.SelfTest.cs` | | Phần cho `CLAUDECHATSELFTEST` |
| Bộ điều khiển – thư mục làm việc | `ChatController.Folder.cs` | | Dự án (nhiều thư mục) theo đoạn chat, chuyển đoạn chat cũ một thư mục thành dự án, cổng `FolderGate` (+ cờ build bản thử), ba tool chỉ đọc `folder_*` chạy ngoài luồng chính, chỉ mục nền, mở cửa sổ tìm, mở file đúng chỗ |
| Bộ điều khiển – bản vẽ gốc | `ChatController.BaseDrawing.cs` | | Đề xuất chuẩn từ bản vẽ gốc → thẻ → `standard.md` của dự án, nạp vào lượt sau skill |
| Bộ điều khiển – hỏi khi trái quy tắc | `ChatController.Deviation.cs` | | Thêm 22/12 (FB-6): giữ tin trái quy tắc, nhận lựa chọn, khóa lệnh vẽ khi AI hỏi, gộp chuẩn của lượt theo thứ tự ưu tiên |
| Bộ điều khiển – kiểm khi in / lưu | `ChatController.RuleOutput.cs` | | Thêm 23/12 (FB-15 đợt 3): hỏi trước khi CAD in / lưu hộ, báo sau khi tự lưu |
| Bộ điều khiển – Tự động làm | `ChatController.AutoDecide.cs` | | Thêm 23/12 (FB-24): tự quyết thay các chốt hỏi, mục "CAD đã tự quyết" |
| Bộ điều khiển – tab đoạn chat | `ChatController.Tabs.cs` | | Thêm 23/12 (FB-17): mở, chuyển, đổi tên, đóng đoạn chat |
| Bộ điều khiển – lịch sử theo bản vẽ | `ChatController.DrawingKey.cs` | | Thêm 22/12 (FB-12): theo dõi Save / Save As, tìm lại đoạn chat |
| Bộ điều khiển – bộ quy tắc | `ChatController.Rules.cs` | | Hỏi Claude một lần (`ask`: cách nói cùng nghĩa, đề xuất quy tắc), bảng duyệt, thanh bộ quy tắc, quy tắc gửi kèm tin, kiểm bản vẽ theo quy tắc (nút + sau lượt vẽ) |
| Bộ điều khiển – nén hội thoại | `ChatController.Compact.cs` | | Thẻ "Nén ngay" khi hội thoại vượt 600k token (một lần mỗi lần vượt), gửi lệnh nén, khóa ô nhập, báo "Đã nén" |
