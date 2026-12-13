# Trạng thái nhánh `claude/device-management` (bảo mật, khóa key & quản lý thiết bị)

san-sang-gop: 1254a51



## Mới nhất (13/12): công tắc "Thư mục làm việc" (máy chủ + cổng plugin; dựa trên `main` @d611963 + `claude/thu-muc-lam-viec` @cf695f7)

- Máy chủ `Code.gs.template`: `caiDatFolder`, `addFolderRow`, `ensureFolderRow`, `folderOn`, `signedFolder` (CCF1),
  `folderEdited`; `handleStatus` thêm `folder` khi `fd=1`; `kiemTra` thử. Không thêm cột vào trang Thiết bị.
- Plugin: `Core/FolderSwitch.cs` (+ `FolderSwitchTests` 4), `Sidecar/Activation.cs` (`fd=1`, `ApplyFolder`, `FolderEnabled`,
  bộ đếm 1 phút → `FolderGate.Set`). Không sửa file khung chat.
- Test lõi 370/370, trợ lý 311 đạt / 0 lỗi; CI Windows `release: false` xanh ở `1254a51` (run 49083760458).
- Lưu ý khi gộp: `Core/FolderGate.cs` đến từ nhánh thư mục (commit cf695f7, đã gộp vào nhánh này).
## Mới nhất (07/12): gộp `claude/deploy-product` @1fda92f (khung chat đã tách file)

- Áp lại phần "Kiểm tra cập nhật ngay" (b097379) vào file đã tách, không đổi hành vi: `ChatController.Access.cs`
  (`CheckDeviceStatusAsync`, `CheckUpdatesNowAsync`, `CheckUpdatesFromMenu`), `ChatController.Ipc.cs` (nhánh
  `check_updates`), `ChatController.cs` (đăng ký sự kiện), `UI/ChatControl.cs` (sự kiện), `UI/ChatControl.Parts.cs` (nút ⟳).
  Chủ dự án đồng ý mở 3 file chưa mở sẵn. Test lõi 353/353, trợ lý 278/278; build net48 + net8.

## Mới nhất (07/12): kiểm tra cập nhật ngay (plugin + trợ lý, dự kiến 0.9.14)

- `check_updates` (`agent/src/tools/query.ts`, plugin `ChatController.CheckUpdatesNowAsync` chạy ngoài luồng chính),
  ⚙ ▸ ⟳ Kiểm tra cập nhật, 1 lần / phút; `NoticeLogic.Describe` / `CheckNowWait` (+4 test lõi), `UpdatePrompt.NoInstaller`,
  `UpdateService.CheckNowAsync`. Máy chủ không đổi. Kế hoạch: `docs/ke-hoach-kiem-tra-cap-nhat.md`.
- Test lõi 351/351, trợ lý 261/261; CI Windows `release: false` xanh ở `b097379` (run 47738831830).
- Lưu ý khi gộp: `agent/src/tools/query.ts` thêm 1 công cụ sau `get_drawing_info`; `UI/ToolLabels.cs` thêm nhãn.

## Mới nhất (04/12): công thức Tổng quan theo ngôn ngữ bảng tính (chỉ máy chủ `Code.gs.template`)

- Bảng tính ngôn ngữ Việt Nam báo `#ERROR!` cho công thức máy chủ ghi kiểu `,`. `formulaSep` (dò bằng công thức thử ở
  Tổng quan Z1) + `fx` cho mọi `setFormula` / `whenFormulaSatisfied`; ô Còn lại lỗi được viết lại; `kiemTra` kiểm ô
  Tổng quan + ghi B4 / lần đọc `latest.json`. `npm test` 260/260 (+5).
- **Máy chủ thật đang chạy bản 04/12 (@7a4bae4):** chủ dự án đã dán + `kiemTra` + Phiên bản mới, báo chung đạt (K-33); ping và chữ ký kiểm từ cloud đúng.

## Mới nhất (04/12): kết quả thử thật bảo mật (chỉ tài liệu, dựa trên `main` @56de15a)

- Chủ dự án chạy `docs/chay-thu-bao-mat-0.9.12.md`, báo chung **phần A–F đạt**, phần G chưa làm. `docs/test-log.md`:
  ✅ K-1, K-2, K-3, K-4, K-7, K-9, K-10, K-12, K-14, K-17…K-22, K-25…K-29; K-5, K-6 chưa chạy; K-13 không báo riêng.
- Lỗi "đổi Disabled vẫn dùng được" (mở từ 18/11) không tái hiện; ghi ở `activation/README.md`, `docs/progress.md`,
  `docs/ban-0.9.6.md`. Không kèm ảnh / log, không rõ 0.9.12 hay bản thử 0.9.13.

## Mới nhất (02/12): rà dứt lỗi "đổi Disabled vẫn dùng được" + kênh thử phía máy chủ (commit `c1468f4`, `4052261`; dựa trên `main` @1c0a93b)

- **Lỗi Disabled** (`c1468f4`): máy chủ `machineStatus` (mã máy nhiều dòng: Disabled ở dòng nào cũng khóa, Nhật ký ghi một lần); plugin `ChatController.MaybeRecheckDevice` (đang dùng mà lần kiểm tra trước quá 15 phút thì hỏi lại), `Activation` (`status-high.txt` + registry `StatusHigh`: từ chối mã miễn kiểm tra cũ hơn trạng thái mới nhất; `status-check.txt`: lần kiểm tra gần nhất + lý do, hiện ở ⚙ dòng Kích hoạt và log), `LicenseLogic.IsStaleOffline` / `FormatCheckRecord` / `ParseCheckRecord` / `DescribeChecks` (+ 2 test lõi). Tài liệu: bảng thiết kế vs lỗi trong `activation/README.md`, runbook Phần B thu bằng chứng, test-log K-30 / K-31. Dự kiến plugin **0.9.13**.
- **Kênh thử** (`4052261`, `docs/ke-hoach-kenh-thu.md` mục 3.2): `refreshVersions` lấy "Bản mới nhất" (Tổng quan B4) từ `releases/latest/download/latest.json`, giữ B4 cũ khi không đọc được; trang Phiên bản ghi "bản thử (chưa phát hành rộng)" cho bản cao hơn, giữ ghi chú của chủ plugin; dưới bản tối thiểu không tự nhắc lên bản thử (+3 test VM, test-log K-32). Chủ plugin phải dán `Code.gs` **trước** bản thử đầu tiên.
- Test lõi 347/347, trợ lý 238/238; CI Windows `release: false` xanh ở `c1468f4` (run 46844808704) và `4052261` (run 46846089342).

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
