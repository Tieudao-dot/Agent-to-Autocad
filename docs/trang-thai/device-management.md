# Trạng thái nhánh `claude/device-management` (bảo mật, khóa key & quản lý thiết bị)

san-sang-gop: 3cf4e31


## Mới nhất (01/12): thời hạn sử dụng cho từng máy (commit `3ff773b` máy chủ, `cccdc25` plugin, `3cf4e31` tài liệu; dựa trên `main` @220e1bc + gộp `main` mới nhất)

- Kế hoạch đã duyệt (bản đầy đủ): [`docs/ke-hoach-thoi-han-thiet-bi.md`](../ke-hoach-thoi-han-thiet-bi.md). Dự kiến **0.9.12** (0.9.11 đã phát hành trước).
- **Máy chủ** `Code.gs.template`: cột Thời hạn / Ngày bắt đầu / Hết hạn / Còn lại (ngày), `termEdited` trong `onEdit`, `syncTerm`, `termOf`, trạng thái `expired`, `tm=1` → `signedTerm` (CCT1), Tổng quan L6, email tuần, `kiemTra`. Không cần quyền Google mới.
- **Plugin:** `Core/Term.cs` (mới, có trong `ClaudeCAD.Core.Tests.csproj`), `Activation.cs` (`tm=1`, `term.txt`, `Term`, `TermExpired`, `DeviceAllowed`, `BlockedMessage`, `StatusText`, sự kiện `TermReceived`), `ChatController.cs` (`_uiAllowed`, `ScheduleTermLock`, `RefreshTermWarning`, `RequireActivation` khóa ngay), `UI/ChatControl.cs` (`AddTermCard`).
- Test lõi 345/345, trợ lý 234/234; CI Windows `release: false` xanh ở `3cf4e31` (run 46673991032).
- Tương thích ngược: plugin cũ + máy chủ mới → bị khóa khi hết hạn ở lần kiểm tra trực tuyến (trạng thái `expired`); plugin mới + máy chủ cũ → không có thời hạn, như trước.

## Mới nhất (30/11): sửa lỗi khách báo "không có nút Tải về / bấm không tải được" (commit `10e8cd6`, gộp `main` @9c087c0 = `cc05160`)

- `Core/Notice.cs` `ApplyInstallerCheck` + `UpdateService.InstallerExistsAsync` (HEAD link GitHub, không theo chuyển hướng): 404 → thẻ không nút, ghi rõ chưa có bộ cài; mạng lỗi → giữ nút. `ChatController.RefreshNotices` / `ShowUpdateCard`.
- `UpdateService.DownloadAndStageAsync` luôn tải lại `latest.json` (tệp phát hành bị thay giữa chừng làm sai checksum).
- Gốc rễ là phát hành: v0.9.9 đăng lại cùng số (tag 3ffb990 không có Notice). Đã đề xuất thread phát hành ra số mới.
- Test lõi 323/323, trợ lý 222/222 (sau khi gộp `main`); CI Windows `release: false` xanh ở `cc05160` (run 46356452584).
- Bản sửa máy chủ `46e9a94` (phiên bản thành ngày 2000.9.8) đã vào `main` qua PR #14.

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
