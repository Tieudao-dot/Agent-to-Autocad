# Trạng thái nhánh `claude/device-management` (bảo mật, khóa key & quản lý thiết bị)

san-sang-gop: a50617e


## Mới nhất: quản lý thiết bị bản 2 (commit `400b484`, `80ca06d`, `a50617e`, dựa trên `main` @77713d4)

- Kế hoạch đã duyệt 29/11 (nguyên 9 đề xuất): [`docs/ke-hoach-quan-ly-thiet-bi-v2.md`](../ke-hoach-quan-ly-thiet-bi-v2.md); cách dùng: `activation/README.md` mục *Quản lý thiết bị bản 2*.
- **Máy chủ** (`activation/apps-script/Code.gs.template`, `appsscript.json` thêm `script.scriptapp`): cột theo tiêu đề, 5 cột mới, trang Phiên bản / Tổng quan / Nhật ký, tô màu, email thứ Hai, `?action=uninstall`, dòng CCN1 (`nt=1`).
- **Plugin:** `Core/Notice.cs` (mới, có trong `ClaudeCAD.Core.Tests.csproj`), `Sidecar/Activation.cs` (`nt=1`, `notice.txt`, sự kiện `NoticeReceived`), `Sidecar/UpdateService.cs` (`CheckInBackground(Action<UpdateManifest>)`, `KnownLatest`), `ChatController.cs` (chu kỳ 1 giờ, `RefreshNotices`), `UI/ChatControl.cs` (`AddUpdateCard`, `RemoveUpdateCard`, `AddOwnerMessageCard`).
- **Bộ cài:** `installer/ClaudeCAD.iss` (`HttpGetT` + `CurUninstallStepChanged`).
- Tương thích ngược hai chiều: plugin cũ + máy chủ mới chạy như cũ; plugin mới + máy chủ cũ không có thẻ, báo bản mới như cũ.

## Đã kiểm

- `npm test` 208/208, `dotnet test` lõi 287/287, build net48 + net8 trên Linux.
- **CI Windows** (`release: false`) xanh ở `a50617e` (run 46285667392): build net48 / net8 / net10, bộ cài Inno, UI test.
- Máy chủ Google thật: `ping` → `"ready":true` (đã tách `BiMat.gs`); **chưa** dán `Code.gs` bản 2 (chờ chủ plugin).

## Lưu ý khi gộp

- `Code.gs.template` cũng được thread đẩy skill sửa: nhánh này đã gồm mọi thay đổi của `main` @77713d4; xung đột (nếu có) chỉ ở phần `handleStatus` (khối `p.nt` đặt trước khối `p.sk`).
- `bo-cai/README.md` có dòng **0.9.9 (chưa phát hành)** trong Lịch sử phiên bản: gộp cùng dòng 0.9.9 của thread khác nếu có.
- Phiên bản plugin vẫn là 0.9.8: thread phát hành nâng lên 0.9.9.
- Thẻ cập nhật / tin nhắn dùng kiểu thẻ có sẵn (`NoticeCard`); thread Giao diện & UX chỉnh lại nếu cần.
