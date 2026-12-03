# Trạng thái nhánh claude/ux-autocad

Đợt 12/2026: tách `plugin/ClaudeCAD.Plugin/UI/ChatControl.cs` thành 12 file `partial class` (xem `docs/ux-autocad.md` mục 13).
Nhánh tạo lại từ `main` @56de15a (0.9.13); đợt trước (san-sang-gop 32858bf) đã gộp hết.

- Chỉ di chuyển code: không đổi tên thành viên, logic hay thứ tự field (293 thành viên trước / sau; so từng dòng không mất dòng nào).
- Dễ xung đột: mọi nhánh còn sửa `UI/ChatControl.cs` phải đặt thay đổi vào đúng file mới. `ChatController.cs` không đụng.
- Test: không thêm, không bỏ; UI test WPF chạy trên CI Windows.

Đợt 03/12: tách `plugin/ClaudeCAD.Plugin/ChatController.cs` thành 9 file `partial class` (xem `docs/ux-autocad.md` mục 14). Chỉ di chuyển code (263 thành viên trước / sau); constructor, timer, đăng ký sự kiện và `Dispose` giữ nguyên ở file chính.
