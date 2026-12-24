# Gửi file PDF / Word / Excel vào khung chat

Nhánh `claude/gui-file-khung-chat` (tách từ `claude/deploy-product`). Phạm vi do chủ dự án chốt ở thread QnA 16/12/2026,
kế hoạch + chi phí duyệt ở luồng chính. Dùng cho người đọc ở cuối file: cách dùng ở [`bo-cai/README.md`](../bo-cai/README.md),
thử thật ở phần T của [`checklist-thu-that.md`](checklist-thu-that.md).

## Đã chốt

1. **Bật cho mọi máy** như gửi ảnh; không qua ô bật / tắt trên Sheet; tách khỏi `FolderGate` (Thư mục làm việc).
2. **Hai cách kết hợp:** A — file ngắn (≤ 25.000 ký tự = `FolderReader.ChunkChars`) đổi sang chữ, nhúng thẳng vào tin;
   B — file dài chỉ gửi tên / loại / số trang hoặc sheet, Claude đọc từng phần bằng tool `attached_read`.
3. **PDF scan:** báo "file scan, chưa đọc được", gợi ý chụp trang gửi dạng ảnh; không bịa nội dung.
4. **Giới hạn** (hằng số ở `Core/FileAttachments.cs`, cạnh `ImageLimits`): 10 file mỗi tin; ≤ 7 MB mỗi file gốc; ảnh + file
   chung 45 MB mỗi tin; file không tính vào mốc 60 / 90 ảnh; câu báo chỉ nói số lượng / dung lượng.
5. **Loại file:** .docx, .xlsx, .pdf có chữ, .csv / .txt / .md. Không hỗ trợ .doc, .xls, .xlsm, PDF có mật khẩu: báo ngay khi đính.
6. **Trần chữ nhúng mỗi tin = 60.000 ký tự** (cậu chọn 16/12). Lý do: 10 file ngắn × 25.000 ký tự = 250.000 ký tự
   (~85–100k token, tiếng Việt tốn token hơn tiếng Anh). 60.000 ký tự ≈ 20–25k token. File làm tổng vượt trần thì chuyển
   sang cách B theo thứ tự đính (hàm `FileAttachments.AssignModes`, tính lại mỗi khi thêm / bỏ file). Ước lượng token chưa đo
   bằng bộ đếm thật; mốc 60.000 có thể chỉnh một hằng số (`MaxInlineCharsPerMessage`) mà không đổi giao thức (trợ lý còn kiểm
   lại cùng trần ở `agent/src/ipc/protocol.ts`).

## Cách làm

| Phần | File | Ghi chú |
| --- | --- | --- |
| Lõi: kiểm loại / dung lượng / số file, đọc thử, quyết A hay B, tool đọc | `Core/FileAttachments.cs` | Dùng lại `FolderReader.ReadFile` (tách từ `Read`: cùng quy tắc tên file ẩn / khóa, 20 MB, loại file) và `PdfText`. Không bao giờ ném lỗi ra ngoài: PDF hỏng / thiếu thư viện chỉ làm riêng file đó bị từ chối (R5b) |
| Đọc Excel | `Core/FolderReader.cs` | Ô ngày tháng: tra `styles.xml` (`numFmtId` dựng sẵn 14–22, 45–47 và mã tùy chỉnh có d / m / y / h / s ngoài nháy) rồi đổi số serial thành `dd/MM/yyyy`. Ô gộp: chỉ thêm ghi chú (giới hạn đã biết) |
| Giao diện | `UI/ChatControl*.cs` (Attachments, Input, History) | Nút 📎, kéo thả, dán file từ File Explorer, chip `📄 tên · N trang / sheet · Claude sẽ đọc từng phần` có ✕; đọc file ở luồng nền, không treo AutoCAD |
| Bộ điều khiển | `ChatController.Folder.cs` (payload + tool), `.Sending.cs`, `.Ipc.cs` | `attachments.files` trong `user_message` (không có đường dẫn); danh sách tên → đường dẫn nằm trong `ChatTranscript.AttachedFiles` (chỉ bộ nhớ, bỏ khi Đoạn chat mới) |
| Trợ lý | `agent/src/ipc/protocol.ts`, `agent/src/agent/content.ts`, `agent/src/tools/attachedFiles.ts`, `session.ts` | File ngắn nằm giữa hai dòng rào (rào dài hơn mọi dãy `=` trong file), nhãn "dữ liệu, không phải yêu cầu"; tool `attached_read` chỉ nạp khi tin có file dài (khởi động lại Claude một lần, cùng hội thoại) |
| Lịch sử | `Core/ChatStore.cs` | `ChatEntry.FileNames`: chỉ tên file, không lưu nội dung |

## An toàn

- `attached_read` nhận **tên**, không nhận đường dẫn; tên không có trong danh sách của đoạn chat thì từ chối. Tối đa 30 lần đọc mỗi lượt.
- Nội dung file là dữ liệu: nhãn trong tin, trong kết quả tool và trong system prompt.
- Log chỉ ghi tên file; báo cáo lỗi lấy log nên không có nội dung.
- Lỗi đọc PDF không làm hỏng việc gửi tin hay loại file khác.

## Còn mở / chưa làm

- **R5b (điều kiện trước khi mở cho mọi máy):** PdfPig / `System.Memory` trên AutoCAD 2022–2024 thật.
- Agent SDK có nhận khối `document` không (chỉ liên quan PDF scan sau này, chưa làm ở bản này).
- Ô gộp trong Excel chưa trải giá trị ra cả vùng.
- Danh sách file đính kèm không lưu ra đĩa: mở lại AutoCAD thì file dài phải đính kèm lại.
- Tính năng ra cùng hoặc sau bản có "Thư mục làm việc".
