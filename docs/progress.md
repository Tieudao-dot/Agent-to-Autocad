# Tiến độ triển khai ClaudeCAD

Nhánh làm việc: `claude/wizardly-heisenberg-ugup5c` (nhánh được cấp cho phiên cloud này; không merge vào `main` khi chưa được đồng ý).

Chú thích: "Cloud" = đã kiểm chứng tự động trên Linux (build + test). "Cần test" = phải chạy trên Windows + AutoCAD 2022 thật (ghi vào `docs/test-log.md`).

## Phase 1a — khung xương ✅ code xong

Đã làm:
- Plugin C# (`plugin/ClaudeCAD.Plugin`): `IExtensionApplication`, lệnh `CLAUDECHAT` / `CLAUDECHATRESTART` / `CLAUDECHATLOG`; palette WPF (lịch sử chat, ô nhập Enter/Shift+Enter, text stream, dòng trạng thái tool, Stop, New); `IpcServer` named pipe `claudecad-{pid}` JSON Lines; `SidecarManager` spawn `node agent/dist/index.js`, tự restart tối đa 3 lần, job object để kill node khi AutoCAD đóng; `ToolDispatcher` (map tool → handler, validate, transaction, error envelope); `UndoScope`; `Logger`; tool `ping` (echo hai chiều).
- Sidecar (`agent/`): Agent SDK `query()` streaming input, in-process MCP server `claudecad`, quyền chỉ bộ tool ClaudeCAD + Read/Skill, stream text/tool_status/turn_end, cancel bằng `interrupt()`, new session, timeout 30 s mỗi request, log file.

Cloud: sidecar build ✅, 32/32 test IPC + session ✅; plugin build net48 ✅; 16/16 unit test lõi C# ✅.

Cần test trên AutoCAD: mục "Phase 1a" trong `docs/test-log.md` (NETLOAD, palette, chat stream, `ping`, Stop, New, kill node.exe).

## Phase 1b — vẽ hình học, layer, batch, undo group ✅ code xong

Đã làm:
- Plugin: handler 7.1 (14 tool vẽ), layer 7.4 (`create_layer` idempotent + tự load linetype, `list_layers`, `set_current_layer`, `set_layer_props`), `batch_execute` (một top transaction, nested transaction cho từng call, tối đa 500 call, lỗi từng call không rollback cả batch), `get_drawing_info` (cần cho quy tắc "luôn gọi trước"). Thuộc tính chung `layer`/`color`/`linetype`/`lineweight` cho mọi tool vẽ; layer thiếu → `LAYER_NOT_FOUND`, layer khóa → `LOCKED`.
- Undo theo lượt: `UndoScope` mở group lười trước tool ghi đầu tiên (COM `StartUndoMark`), đóng ở `turn_end`.
- Hình học thuần (`Core/Geometry.cs`): hình chữ nhật, đa giác đều, cung 3 điểm, revcloud bằng bulge, lineweight — có unit test.
- Sidecar: schema zod + mô tả tiếng Anh cho toàn bộ tool trên.

Cloud: `npm test` 38/38 (có test đối chiếu tên tool sidecar ↔ handler C#), `dotnet test` 29/29, build plugin ✅.

Cần test trên AutoCAD: mục "Phase 1b" trong `docs/test-log.md`, quan trọng nhất là **một lệnh U hoàn tác cả lượt** và **batch 200 line < 2 s**.

## Phase 1c — đọc/truy vấn 7.6, sửa 7.5, chốt xác nhận ✅ code xong

Đã làm:
- Plugin: `list_entities` (lọc types + layers wildcard + màu hiệu dụng + cửa sổ inside/crossing, limit mặc định 200, offset, tóm tắt gọn), `count_entities`, `get_entity` (đầy đủ hình học, attribute, dim), `find_text` (TEXT/MTEXT/attribute/dim override/mleader/ô bảng), `measure_distance`, `measure_area` (m²), `get_bounding_box`.
- Sửa: move/copy (nhiều vị trí, deep clone giữ attribute)/rotate/scale/mirror (giữ text đọc xuôi theo MIRRTEXT)/offset (chọn phía theo side_point)/array_rect/array_polar/fillet & chamfer hai LINE/explode/join (line, arc, polyline)/erase (chốt cứng 1000)/set_entity_props/edit_text (thay toàn bộ hoặc find→replace, đổi chiều cao)/edit_polyline.
- Chốt xác nhận hai tầng: (1) system prompt quy tắc 6; (2) sidecar chặn cứng mọi call xóa/sửa > 20 đối tượng có sẵn (kể cả cộng dồn trong `batch_execute`) nếu tin nhắn hiện tại của người dùng không phải câu xác nhận.

Cloud: `npm test` 42/42, `dotnet test` 34/34, build plugin ✅.

Cần test trên AutoCAD: mục "Phase 1c" trong `docs/test-log.md` và kịch bản nghiệm thu 3, 4, 5.

## Phase 1d — ghi chú 7.2, block 7.3, style, view 7.7 ✅ code xong

Đã làm:
- Ghi chú: TEXT (justify, style, width factor), MTEXT (xuống dòng, wrap), 8 loại dim (linear tự chọn ngang/dọc như DIMLINEAR, aligned, angular 3 điểm / 2 line, radial, diameter, ordinate, continue, baseline theo DIMDLI), multileader, bảng (title tùy chọn, bỏ merge dòng đầu).
- Block: define_block (deep clone vào block, base point = gốc, attribute definition, mặc định thay bằng block reference), insert_block (scale, rotation, attribute, nhiều vị trí), list_block_defs, get/set attributes, set_dynamic_props (đổi đơn vị góc sang độ, liệt kê allowed values).
- Style: create_text_style (TrueType cho tiếng Việt hoặc SHX), create_dim_style (từ biến dim hiện hành + mặc định hệ mét, mũi tên archtick/oblique..., DIMSCALE), set_current_styles, list_styles (thêm).
- View: zoom_extents / zoom_window (đặt view qua ViewTableRecord), regen, save_drawing (QSAVE/SaveAs khi có path), purge_unused (lặp tới khi hết), undo_last_turn (gửi một U, chỉ khi lượt hiện tại chưa sửa gì).

Cloud: 72 tool, `npm test` 42/42 (khớp 1-1 với handler C#), build plugin ✅. Các API AutoCAD dùng ở phase này (dim, mleader, table, dynamic block) chỉ kiểm chứng được ở mức biên dịch.

Cần test trên AutoCAD: mục "Phase 1d" trong `docs/test-log.md`, kịch bản nghiệm thu 2 và 6.

## Phase 1e — hệ thống skill, 3 skill mẫu, system prompt hoàn chỉnh ✅ code xong

Đã làm:
- 3 skill mẫu (`skills/ve-kien-truc`, `ve-mep`, `ve-ha-tang`): frontmatter `name` + `description` viết kỹ để Claude tự nạp đúng lúc, mục "Quy trình chuẩn bị", bảng layer chuẩn, quy cách (tường 220/110, cửa, chữ/dim theo tỷ lệ in, tuyến MEP, block ký hiệu, lý trình, cao độ, đổi trục VN-2000, bảng tọa độ), ví dụ `batch_execute` hoàn chỉnh (kịch bản 2).
- Sidecar nạp skill qua plugin cục bộ được dựng lại mỗi phiên (`skills` chỉ gồm skill ClaudeCAD). Thêm skill = tạo thư mục + bấm New.
- System prompt đủ 10 quy tắc §9 + phần chuẩn vẽ/skill + gợi ý hình học.
- Bundle autoloader: `bundle/PackageContents.xml` (R24.1, Win64) + `bundle/make-bundle.mjs` (chạy được trên Linux, tải node_modules cho win32-x64).
- Công cụ `npm run dry-run`: Claude thật + bản vẽ giả lập để kiểm tra hành vi agent không cần AutoCAD.

Cloud: `npm test` 56/56; Agent SDK thật khởi tạo đúng cấu hình (chỉ Read/Skill + 72 tool, 3 skill); dry run kịch bản 2 và 4 đúng hành vi; bundle tạo được.

Cần test trên AutoCAD: mục "Phase 1e" trong `docs/test-log.md`, kịch bản nghiệm thu 10, và toàn bộ 10 kịch bản §12 trên AutoCAD 2022 thật.

## Phase 2 — layout/paper space, viewport, in PDF, xref, dynamic block nâng cao, trim/extend ✅ code xong

(Ngoài spec v1, làm theo yêu cầu bổ sung; thiết kế ở `docs/phase2-design.md`.)

Đã làm: 17 tool mới (layout ×4, viewport ×2, in PDF ×2, xref ×5, trim/extend ×2, dynamic block ×2), tham số `layout` cho mọi tool tạo đối tượng và bộ lọc, `dynamic_props` khi chèn block.

Cloud: 89 tool; `npm test` 56/56; `dotnet test` 35/35; build plugin ✅. API AutoCAD của phase này mới kiểm chứng ở mức biên dịch.

Cần test trên AutoCAD: mục "Phase 2" trong `docs/test-log.md`.

## Phase 3 — installer kèm kiểm tra Node, cập nhật tự động, AutoCAD 2023–2025 ✅ code xong

(Ngoài spec v1, làm theo yêu cầu bổ sung; thiết kế ở `docs/phase3-design.md`.)

Đã làm:
- Multi-target `net48` (AutoCAD 2022–2024, R24.1–R24.3) + `net8.0-windows` (AutoCAD 2025, R25.0); `PackageContents.xml` hai component chọn dll theo series.
- `installer/install.ps1` (kiểm tra Node >= 18, winget, copy giữ skill người dùng, kiểm tra đăng nhập Claude, gỡ) và `installer/ClaudeCAD.iss` (Setup.exe).
- Cập nhật tự động: manifest `latest.json` (version/url/sha256), kiểm tra mỗi ngày, `CLAUDECHATUPDATE` tải + kiểm SHA-256 + áp dụng sau khi AutoCAD đóng.
- CI GitHub Actions trên Windows: test sidecar với named pipe thật, test lõi C#, build cả hai target, bundle + zip + Setup.exe + latest.json; tag `v*` → GitHub Release.
- Phiên bản 0.3.0 thống nhất (có test).

Cloud: `npm test` 58/58, `dotnet test` 43/43, build hai target ✅, bundle + zip ✅. **CI Windows xanh**: test IPC với named pipe Windows thật, build hai target, Setup.exe; artifact `ClaudeCAD-0.3.0` trên tab Actions của PR.

Cần test: mục "Phase 3" trong `docs/test-log.md` (installer, AutoCAD 2023/2024/2025, luồng cập nhật).

## Khung chat v0.4.0 — 20 tính năng ✅ code xong

Theo đề xuất đã duyệt: chọn đối tượng / lấy điểm, handle bấm được, Xem kết quả, Hoàn tác lượt này, ảnh, bảng Excel, mẫu lệnh `/`, chuẩn + tỷ lệ, ↑↓, thẻ xác nhận, nhật ký thao tác, Thử lại, usage + model/effort, thông báo Windows, Markdown, lịch sử theo bản vẽ (resume phiên), Copy/Xuất, sáng/tối + cỡ chữ, Sửa và gửi lại. Chi tiết và cách dùng: `docs/palette-features.md`.

Cloud: `npm test` 70/70, `dotnet test` 56/56, build ✅; CI Windows chạy thêm test giao diện WPF thật và chụp ảnh palette (artifact `palette-screenshots`).

Cần test trên AutoCAD: mục UI-1 … UI-20 trong `docs/test-log.md`.

## v0.5.0 — thêm và quản lý skill trên khung chat ✅ code xong

- Nút **+ Add skill**: chọn file `.md` (mặc định mở thư mục skill của plugin), kiểm tra phần đầu `name`/`description`, chép vào `Contents\skills\<tên>\SKILL.md`, ghi `Contents\skills\skills.json`, báo trạng thái trên khung chat.
- Nút **Skill (N)**: danh sách với trạng thái, bật/tắt, Sửa (tự nạp lại khi lưu), Xóa, Mở thư mục; ô **Chuẩn** tự liệt kê skill đang bật.
- Trợ lý chỉ nạp skill đang bật; khi skill thay đổi, tin nhắn tiếp theo dùng bộ skill mới mà vẫn tiếp tục cùng cuộc chat.

Cloud: `dotnet test` 68/68, `npm test` 75/75, build ✅. Cần test trên AutoCAD: SK-1 … SK-6 trong `docs/test-log.md`.

## v0.6.0 — 10 tiện ích khung chat ✅ code xong

Theo đề xuất đã duyệt (gói 1, 5, 10, 11, 13, 4 rồi 6, 7, 2, 14):

- **Claude tự nhìn bản vẽ**: tool `capture_view` (ảnh model space vẽ ẩn, không đổi khung nhìn) + nút **Chụp** gửi vùng đang xem.
- **Gợi ý bước tiếp theo**: 1–3 nút dưới câu trả lời (`suggest_next_steps` + `promptSuggestions` của SDK).
- **Macro**: **💾 Lưu macro** sau lượt vẽ; **Macro (N)** chạy lại không cần Claude, tại chỗ cũ hoặc tại điểm chọn; ánh xạ handle giữa các bước.
- **Mẫu lệnh / skill từ cuộc chat**: **☆ Mẫu** trên tin nhắn; **✨ Tạo skill từ cuộc chat này** → thẻ bản nháp → Thêm vào plugin.
- **Chỉ xem** theo bản vẽ: plugin chặn mọi lệnh ghi (`READ_ONLY`).
- **Ghi chú dự án** (file cạnh DWG, dùng chung thư mục) + ghi chú riêng bản vẽ, gửi kèm mọi tin nhắn.
- **`@`** chọn layer / block / style / layout của bản vẽ.
- **Ctrl+Shift+Space** và lệnh **CC** mở khung chat.
- **Thẻ kế hoạch** Làm / Sửa kế hoạch / Bỏ trước việc lớn.
- **Bảng thay đổi** của lượt: Thêm · Sửa · Xóa theo layer, bấm để xem.

Chi tiết: `docs/palette-features.md` mục E. Cloud: `dotnet test` 88/88, `npm test` 89/89, build plugin net48 + net8 ✅. Cần test trên AutoCAD: V6-1 … V6-10 trong `docs/test-log.md`.

## v0.7.0 — Claude biết cậu sửa tay + lịch sử phiên bản ✅ code xong

- **Ghi nhận sửa tay** từ lúc AutoCAD nạp plugin (không cần mở khung chat); tin nhắn tiếp theo gửi kèm `manual_changes` (tóm tắt theo layer + mã đối tượng) để Claude đọc lại trước khi làm; khung chat hiện dòng "✎ Bản vẽ đã được sửa ngoài khung chat…".
- **Biên bản** sau mỗi lượt chat (local, tùy chọn cạnh DWG) → so khi mở lại ở phiên AutoCAD sau / máy khác.
- **Lịch sử phiên bản**: bản sao DWG trước khi chat sửa, tối đa 30 phút một lần, giữ 10 bản; **Phiên bản (N) ▸ Xem** mở tab chỉ xem, **Đóng — về bản hiện tại**.

Cloud: `dotnet test` 96/96, `npm test` 91/91, build plugin net48 + net8 ✅. Cần test trên AutoCAD: V7-1 … V7-6 trong `docs/test-log.md`.

## v0.8.0 — chọn layer rồi chat chỉnh sửa ✅ code xong

Theo lựa chọn của người dùng (cả hai cách chọn; Claude tự hiểu theo câu; giữ xác nhận trừ khi chỉ đổi thuộc tính):

- Chip vùng chọn hiện các layer của phần đã chọn kèm số đối tượng, bỏ tick để loại layer, **→ Cả layer** để dùng toàn bộ layer.
- Nút **Layer**: danh sách layer có lọc, màu, số đối tượng, trạng thái → tick → chip "Layer: …".
- Claude phân biệt sửa thuộc tính layer (làm luôn) với sửa đối tượng trên layer (quá 20 thì thẻ Đồng ý / Hủy).

Cloud: `dotnet test` 98/98, `npm test` 93/93, build plugin net48 + net8 ✅. Cần test trên AutoCAD: L-1 … L-4 trong `docs/test-log.md`.

## v0.9.0 — tối ưu + soát lỗi ✅ code xong

- **`CLAUDECHATSELFTEST`**: tự kiểm tra trong AutoCAD thật trên một bản vẽ tạm (vẽ bằng API, nhóm hoàn tác, sự kiện sửa tay, biên bản, chụp ảnh ẩn, danh sách layer, bản sao + mở tab chỉ xem, kết nối trợ lý, đường dẫn) → báo cáo ✓/✗ trong thư mục log.
- So biên bản lúc AutoCAD rảnh ngay sau khi mở bản vẽ; phiên bản chép thẳng file khi không có thay đổi chưa lưu, chép database trước khi bắt đầu lượt khi có; bản vẽ lớn chỉ cập nhật phần thay đổi; macro chạy theo lô; một chỗ duy nhất nghe sự kiện bản vẽ.
- Lượt review độc lập thứ ba: 14 lỗi (4 lớn, 10 nhỏ) đã sửa — xem `docs/development.md`.

Cloud: `dotnet test` 102/102, `npm test` 95/95, build plugin net48 + net8 ✅.

## v0.9.1 — cài đặt 3 bước ✅ code xong

- **A** Bộ cài kèm sẵn Node.js (`Contents\node\node.exe`, CI tải Node 22 LTS cho Windows) — không cần cài Node.
- **B** Nút **Đăng nhập Claude** (thẻ lỗi khi chưa đăng nhập, thẻ Bắt đầu, ⚙): chạy `claude auth login` bằng Claude Code có sẵn trong Agent SDK, xong thì khởi động lại trợ lý — không cần cài Claude Code hay mở terminal. Sidecar gửi `code` trong `agent_error`.
- **C** Bộ cài (và plugin khi nạp) thêm `…\ClaudeCAD.bundle\Contents\...` vào `TRUSTEDPATHS` của AutoCAD 2022–2025 — hết cảnh báo SECURELOAD.
- **D** Lần đầu mở AutoCAD sau khi cài: khung chat tự mở với thẻ **Bắt đầu** (Node, trợ lý, tài khoản, skill; nút Đăng nhập / Chạy tự kiểm tra).
- **E** Tên bộ cài cố định `ClaudeCAD-Setup.exe` → link `releases/latest/download/ClaudeCAD-Setup.exe`; tag `v*` tạo GitHub Release (repo công khai: tải và tự cập nhật không cần đăng nhập GitHub).

Cần test trên máy thật: I-1 … I-5 trong `docs/test-log.md`.

## v0.9.2 — báo cáo lỗi + tài khoản AI ✅ code xong

- **Gửi báo cáo lỗi** (⚙ và thẻ lỗi): zip trên Desktop với thông tin máy, trạng thái, log 3 ngày, tự kiểm tra, log cài đặt; API key / token được che; không có chat hay bản vẽ.
- Bộ cài luôn ghi log (`SetupLogging=yes`).
- **Tài khoản AI** trong ⚙: trạng thái, Đăng nhập, Đổi tài khoản, Đăng xuất, Dùng API key (DPAPI).
- **Toast** trong khung chat; **giới hạn sử dụng AI**: cảnh báo khi sắp hết, thẻ trong chat khi hết (giờ làm mới, đếm ngược, tự gửi lại, dùng API key).

Cloud: `dotnet test` 106/106, `npm test` 95/95, build ✅. Cần test: T-1, T-2, R-1, A-1, A-2.

## v0.9.3 — đăng nhập ngay trong bộ cài ✅ code xong

- Trang cuối bộ cài: ô **Đăng nhập Claude ngay** (`claude.exe auth login` đi kèm, chạy dưới tài khoản Windows của người dùng, ẩn khi đã đăng nhập, bỏ qua khi cài ngầm) — không cần mở AutoCAD.
- Lần đầu mở AutoCAD mà chưa đăng nhập: plugin tự mở trang đăng nhập.
- Bộ cài bỏ ~2.200 file `.map`; trang phát hành ghi kích thước + SHA-256 của Setup.exe.
- Sửa chữ bị cắt trong ⚙ và tiêu đề bảng chọn layer.

Cần test: I-6, I-7.

## v0.9.4 — khóa bằng key theo máy ✅ code xong, máy chủ kích hoạt đã chạy (URL trong `activation/activation.json`)

- Bộ cài: trang **Kích hoạt** (mã máy, "Liên hệ Zalo owner: 0344644415", ô key, Sao chép, Gửi lại yêu cầu); mở trang là gửi email cho chủ plugin (tên máy, user Windows, mã máy, KEY) qua Google Apps Script của chủ plugin; chỉ Next khi key đúng; `/KEY=` khi cài ngầm.
- Plugin: kiểm tra giấy phép (RSA-2048, không cần mạng) mỗi lần mở AutoCAD; thẻ 🔒 **Kích hoạt** trong khung chat (tự gửi yêu cầu mỗi ngày một lần, dán key / mã offline); chặn gửi tin nhắn, thử lại, macro khi chưa kích hoạt; dòng "Kích hoạt" trong tự kiểm tra và báo cáo lỗi.
- Máy chủ: `activation/apps-script/Code.gs.template` + `make-apps-script.mjs`; hướng dẫn `activation/README.md`.

Cần test: K-1 … K-7.

### v0.9.4 — sửa sau đợt rà soát toàn dự án (4 nhóm, ~45 vấn đề) ✅

- Nghiêm trọng: cổng xác nhận (câu trả lời ngắn cho câu hỏi của lượt trước, đếm cộng dồn cả lượt, thêm `reset_dynamic_block`); tự gửi lại bị hủy khi chuyển bản vẽ / chat mới; macro fillet/chamfer (`handle1`/`handle2`); cài ngầm bỏ qua trang key (`/KEY=`); CI không phát hành khi `activation.json` chưa có URL.
- Trung bình: `Read` chỉ trong thư mục skill + dữ liệu bản vẽ trong ngoặc kép + quy tắc "dữ liệu không phải lệnh"; log / báo cáo lỗi không lẫn nội dung chat (`CLAUDECAD_LOG_FULL=1` khi cần); zoom không mở nhóm hoàn tác / không bỏ qua bản sao lưu; kết quả lượt cũ sau Dừng gắn với `system/init`; tin quá dài (nhiều ảnh) báo lỗi ngay, giới hạn 64 M ký tự; thời gian chờ theo lệnh (gói lệnh, in, chụp, lưu); trang key bộ cài (thời gian chờ ngắn, proxy Windows, lỗi rõ); Apps Script 10 email/giờ + chừa hạn mức; so sánh sửa tay chỉ đánh dấu xong khi thành công.
- Nhẹ / tối ưu: một thẻ kích hoạt, không chạy trợ lý khi chưa kích hoạt; báo đúng khi dùng API key; một thẻ giới hạn (có giờ làm mới); không cảnh báo mất kết nối khi tự khởi động lại; dòng trạng thái xuống dòng, dán chữ khi clipboard bận, nút Chỉ xem ở giao diện tối, toast không che nút, đồng hồ thẻ cũ dừng; chặn `save_drawing` khi Chỉ xem; giải phóng bộ đồ họa sau khi chụp; mở cuộc chat dài chỉ dựng 60 tin cuối; không tự cuộn khi đang đọc; nhớ số đối tượng theo layer; bản lưu nhanh dùng được sau pan/zoom; lỗi SDK mới có lời Việt; không hiện gợi ý trùng.

Cần test: R-1 … R-6 (và K-1 … K-7).

### v0.9.4 — skill theo từng đoạn chat ✅

- Thư viện skill (thư mục skill của plugin) + danh sách skill riêng cho từng đoạn chat (`ChatTranscript.Skills`); chat mới dùng skill của chat gần nhất (`PaletteSettings.LastSkills`); lần đầu sau cập nhật: các skill cậu đã thêm và đang bật (không gồm skill mẫu).
- Bảng **Skill (N)**: *Đang dùng* (−) / *Thư viện* (+), Sửa; bỏ Xóa, Mở thư mục, "Tạo skill từ cuộc chat" và ô Chuẩn.
- `user_message.skills`: trợ lý nạp đúng danh sách, đổi danh sách → khởi động lại Claude và nối tiếp cuộc chat; dặn Claude khi skill bị bỏ / thêm.
- Sửa lỗi nạp lại skill 2 lần (một đồng hồ có khóa).

Cần test: S-1 … S-5.

### v0.9.4 — đợt 3 (dọn dẹp, chạy bền hơn) ✅

- Sự kiện AutoCAD (chuyển / đóng / tạo bản vẽ, kết thúc lệnh, đối tượng đổi, biến hệ thống, chọn đối tượng / điểm) có lớp bắt lỗi: lỗi của plugin không làm AutoCAD "Fatal error"; đóng khung chat gỡ đủ các sự kiện.
- Khởi động lại trợ lý: tắt cả cây tiến trình (taskkill /T trên 2022–2024, Kill(true) trên 2025), chạy nền.
- ⚙ nhớ trạng thái tài khoản 30 giây; bộ cài kiểm tra đăng nhập tối đa ~15 giây.
- Tự kiểm tra xóa thư mục thử khi đạt (giữ ảnh), dọn thư mục cũ hơn 7 ngày; mẫu lệnh ghi file tạm rồi thay; lưu lịch sử chat cắt + ghi trong một khóa; tự gửi lại bật lại khi lại hết giới hạn; chỉ dùng claude.exe; dọn code thừa phía trợ lý.

Cần test: D-1 … D-3.

### v0.9.4 — sửa sau đợt rà lại độc lập ✅

- Cổng xác nhận: đếm đối tượng **riêng biệt** đã có trước lượt (cùng 12 cửa dời rồi đổi layer = 12; đối tượng vừa tạo trong lượt không tính); câu đồng ý tự nhiên ("Vâng, tớ đồng ý", "Thôi được, xóa đi", "Không sao, xóa đi") được nhận, câu từ chối / câu hỏi lại ("Đừng tiếp tục", "Chưa đồng ý", "…thì ok không?") và từ ghép ("xóa điểm…") không bị coi là đồng ý; thẻ xác nhận / kế hoạch tính là đã hỏi, nút "Làm" tính là đã đồng ý; "đồng ý" gửi lại sau lượt hết giới hạn vẫn được nhận.
- Trợ lý: lỗi API chỉ một thẻ (tiếng Việt); ghi chú "đã bỏ / thêm skill" giữ đúng khi chuyển bản vẽ qua lại; tin nhắn lớn đọc trong thời gian tuyến tính; thời gian chờ > 5 phút do người dùng đặt được giữ; tin không đọc được luôn kết thúc lượt.
- Plugin: báo cáo lỗi không tóm tắt hai lần; "Xem thêm" chèn tin cũ lên trên (thẻ đang mở, Hoàn tác, Lưu macro giữ nguyên); zoom của Claude không ghi bước hoàn tác; tự gửi lại chỉ bật lại khi có giờ làm mới thật, lượt chưa làm gì, tối đa 3 lần; bản vẽ chưa có chat theo skill của chat gần nhất, skill đang sửa lỗi không bị loại khỏi chat; đếm layer làm mới sau U / REDO; lượt hết giới hạn không báo "xong"; không gửi tin trong lúc trợ lý đang khởi động lại; trạng thái tài khoản không ghi đè bằng kết quả cũ; lời nhắn riêng cho biến môi trường ANTHROPIC_API_KEY; không khởi động trợ lý khi chưa kích hoạt; hẹn giờ nạp skill an toàn khi đóng AutoCAD; thẻ giới hạn trễ không rơi vào chat khác.
- 4 mục của trang key trong bộ cài và script Google: chuyển thread bảo mật.

### v0.9.4 — quản lý thiết bị qua Google Sheet ✅ code xong (nhánh `claude/device-management`)

- **Máy chủ** (`Code.gs.template`, giờ gắn với Google Sheet "ClaudeCAD – Thiết bị", tạo từ Tiện ích mở rộng → Apps Script): `request` thêm dòng **Chờ duyệt** (+ email như cũ, nay hướng dẫn cả 2 cách duyệt); `activate` từ chối máy `Disabled` (kể cả key đúng) và đặt dòng thành `Active`; **mới** `?action=status` trả trạng thái có chữ ký `CCS1|máy|trạng thái|ngày|chữ ký` (máy `Active` nhận kèm giấy phép → duyệt qua Sheet không cần key), cập nhật **Lần cuối dùng** + **Phiên bản** (≤ 30 phút/lần); `caiDat` tự kẻ bảng + dropdown; `kiemTra` tự kiểm tra cả vòng status; `taoKeyThuCong` thêm mã miễn kiểm tra (`CCS1|…|offline|`) cho máy không có mạng + ghi vào Sheet.
- **Plugin**: `LicenseLogic.VerifyStatus` (chữ ký, đúng máy, hạn **7 ngày** `StatusMaxAgeDays`, chặn ngày tương lai); `Activation` lưu `status.txt`, `CheckStatusAsync`, luật mở khóa `IsAllowed` = giấy phép + trạng thái active/offline còn hạn (build không có URL giữ nguyên như cũ); kiểm tra khi mở AutoCAD + mỗi 6 giờ; `Disabled` → thẻ 🔒 "Máy này đã bị chủ plugin tạm khóa…", trợ lý dừng, giấy phép **không** bị xóa (mở lại `Active` là chạy tiếp); thẻ kích hoạt thêm nút **Kiểm tra lại**; dán được 2 dòng CCL1+CCS1.
- **Bộ cài**: trang key cho **Next không cần key** (hộp thoại xác nhận, chờ duyệt qua Sheet); lưu `status.txt` khi kích hoạt bằng key; nhận 2 dòng offline.
- Test: agent 119 (5 bài mới có giả lập SpreadsheetApp), core 118 (3 bài VerifyStatus với cặp khóa vứt-đi).
- Đổi cặp khóa (chưa phát hành nên không ảnh hưởng máy nào); chủ plugin đã triển khai Apps Script gắn Google Sheet. Thử từ cloud ngày 10/11/2026: `ping` OK; `request` mã máy thử `CC-7E57-0000-0001` → email + dòng Chờ duyệt; key bịa bị từ chối; `status` trả `pending` có chữ ký khớp `LicenseLogic.PublicModulus`.

- Bổ sung sau khi chủ plugin duyệt thử: **tối đa 30 máy mới/giờ** vào Sheet (chống mã máy bịa làm đầy bảng); máy đã `Active` xin lại không gửi email; **máy chờ duyệt tự hỏi trạng thái khi mở AutoCAD** (và ~6 giờ/lần) → đổi `Active` là lần mở sau tự dùng được, không cần bấm "Kiểm tra lại".

- **Đợt rà soát bảo mật (sau khi gộp skill theo đoạn chat + đợt 3):** link máy chủ nhúng vào DLL (xóa `Contents\activation.json` không tắt được kiểm tra trạng thái); chống vặn lùi đồng hồ (`clock.txt` + `HKCU\Software\ClaudeCAD\Activation`, đặt lại khi kiểm tra trực tuyến thành công); Thử lại / Chat mới / khởi động lại sau đăng nhập không chạy trợ lý trên máy chưa được phép; máy chủ: chặn công thức (`'` trước `= + - @`), kiểm tra trùng trong khóa, trần 40 email/ngày (PropertiesService); bộ cài: vẽ lại dòng trạng thái trước khi gửi, không gửi email khi có `/KEY=`, chờ trả lời 25 giây.
- Test: agent 127, core 120; build net48 + net8.

Cần test trên AutoCAD thật: K-8 … K-16 (cùng K-1 … K-7, R-1 … R-6).

**Đã đổi cặp khóa kích hoạt (11/11/2026, chủ plugin chọn đổi trước khi thử bộ cài):** cặp mới tạo bằng lệnh kín, không lọt vào nhật ký phiên; `LicenseLogic.PublicModulus` + fixture test đã cập nhật; máy chủ Google đã chạy khóa mới (thử thật OK). Bộ cài thử cuối phải build từ commit có khóa mới.

### Sau v0.9.5 — skill mẫu viết lại + tự cập nhật skill mẫu ✅ code xong (nhánh `claude/release-0.9.5`, chưa phát hành)

- Gộp `claude/nghien-cuu-skill` @ `6313359`: 3 skill mẫu có danh sách chuẩn bị, dựng hình bằng offset / trim, tự kiểm bắt buộc.
- **Vấn đề:** Setup.exe, `install.ps1` và bộ tự cập nhật đều chỉ chép `Contents\skills` khi file chưa có, nên máy đã cài không nhận skill mẫu mới.
- **Cách làm (chủ dự án chọn "đè nếu chưa sửa"):** bundle kèm bản mẫu gốc ở `Contents\skills-mau` (file chương trình, luôn được thay). Khi khởi động, `SampleSkills.Refresh` so từng file mẫu trong `Contents\skills`: nội dung trùng một bản mẫu đã phát hành tới 0.9.5 (danh sách hash trong code) hoặc trùng bản đã ghi ở `.claudecad-mau.txt` thì thay bằng bản mới; khác thì coi là người dùng đã sửa và giữ nguyên. Hash bỏ BOM và CR nên không lệch giữa LF / CRLF. Skill người dùng đã xóa không được thêm lại ở bước này.
- Một chỗ dùng chung cho cả ba đường cập nhật; không đổi logic bộ cài.
- Test: core 173 (9 bài `SampleSkillsTests`), agent 136; build net48 + net8 + net10.

Cần test trên AutoCAD thật: S-6, S-7.

### v0.9.7 — bộ cài: cài đè khi AutoCAD đang mở ✅ code xong (chưa thử trên Windows)

- **Lỗi được báo (22/11):** chạy `ClaudeCAD-Setup.exe` 0.9.5 đè lên bản đang cài → "Closing applications…" → hộp "Setup was unable to automatically close all applications". AutoCAD giữ file dll của plugin, Restart Manager không đóng được AutoCAD.
- **Sửa (`installer/ClaudeCAD.iss`, `PrepareToInstall`):** khi đã có bản cài, bộ cài kiểm `acad.exe` đang chạy → hộp tiếng Việt Retry / Cancel cho tới khi AutoCAD đóng; sau đó dừng các tiến trình có file chạy nằm trong thư mục plugin (node.exe kèm plugin, Claude Code). Cài lần đầu không kiểm.
- Trợ lý vốn tự thoát khi AutoCAD đóng (kiểm `--parent-pid` + JobObject), nên không đổi code plugin. Đường tự cập nhật (`CLAUDECHATUPDATE`) chờ AutoCAD thoát rồi mới chép, có thử lại 5 lần, không đổi.
- Chỉ CI biên dịch được script Inno; hành vi thật cần thử trên Windows (`test-log.md` I-6).

### Sau v0.9.8 — CI tự đưa "Điểm mới" lên mô tả Release ✅ code xong (nhánh `claude/release`, chưa gộp `main`)

- **Vì sao:** phiên cloud không sửa được Release nên phần "Điểm mới" trước giờ phải dán tay.
- **Cách làm:** bước "Release notes" của `.github/workflows/build.yml` gọi `bundle/release-highlights.mjs`: lấy khối markdown đầu tiên của mục C trong `docs/ghi-chu-phat-hanh-nhap.md` nối vào cuối `release-notes.md`. Chỉ lấy khi tiêu đề file ghi đúng phiên bản đang phát hành (ghi chú cũ không lọt vào bản mới). Thiếu file / mục C / khối rỗng thì giữ mô tả như cũ; script luôn thoát 0 nên không làm hỏng phát hành. Mô tả sinh ra được in trong log CI.
- Test: `agent/test/release-highlights.test.ts` (6 bài), agent 198.
- **Nhánh phát hành đổi tên (25/11):** từ `claude/release-0.9.5` sang `claude/release`, tách từ `main` @ `0f728f9`. Nhánh cũ giữ nguyên. Tên cũ trong các mục lịch sử (sổ bộ cài, nhật ký) để nguyên vì đúng với thời điểm đó.

### Quản lý thiết bị bản 2 ✅ code xong (đã gộp vào `claude/release` 30/11 cho bản 0.9.9 phát hành lại)

- **Yêu cầu (29/11, chuyển từ thread QnA, chủ dự án duyệt nguyên 9 đề xuất):** kế hoạch [`ke-hoach-quan-ly-thiet-bi-v2.md`](ke-hoach-quan-ly-thiet-bi-v2.md).
- **Máy chủ (`Code.gs.template`):** tìm cột theo tiêu đề (mất cột / trang → dừng + email, không tạo trang trống); 5 cột mới; trang Phiên bản (tự đọc trang phát hành GitHub), Tổng quan (phiên bản tối thiểu B3, công thức đếm), Nhật ký (`onEdit` + sự kiện máy chủ, 5.000 dòng); tô vàng / đỏ máy ≥ 7 / ≥ 30 ngày không dùng; email thứ Hai 8:00 (`batEmailHangTuan`); `?action=uninstall`; dòng **CCN1** có chữ ký cho máy Active gửi `nt=1` (`mode`, `pin`, `update`, `message`). Thêm quyền `script.scriptapp`.
- **Plugin:** `Core/Notice.cs` (kiểm CCN1, link tải tự ghép từ số phiên bản, `Decide` chọn một thẻ theo Kiểu thông báo cho cả bản chọn lẫn latest.json), `notice.txt`, thẻ cập nhật (Tải về / Để sau, cam khi dưới bản tối thiểu) + thẻ tin nhắn ✉ một lần; kiểm tra trạng thái **mỗi giờ**.
- **Bộ cài:** gỡ cài đặt báo `?action=uninstall` (chờ tối đa ~8 giây, lỗi mạng bỏ qua).
- Test: agent 208, core 287; build net48 + net8 (net10 chờ CI).

Cần làm trên Google (chủ plugin, một lần): dán `Code.gs`, thêm quyền `script.scriptapp`, chạy `kiemTra` + `batEmailHangTuan`, Phiên bản mới. Cần test trên AutoCAD thật: K-17 … K-23.

### 0.9.10 — số mới thay cho 0.9.9 đăng hai lần (30/11/2026)

- **Lỗi khách báo:** có thông báo bản mới nhưng không có nút Tải về / không tải được. Nguyên nhân: 0.9.9 đăng hai lần cùng số (29/11 không có quản lý thiết bị bản 2, 30/11 có); máy cài bản đầu tự báo 0.9.9 nên không bao giờ được cập nhật. Máy 0.9.8 mở AutoCAD từ trước lúc ghi đè có thể báo sai checksum khi `CLAUDECHATUPDATE`.
- **Sửa:** phát hành số mới 0.9.10, kèm `10e8cd6` của thread bảo mật (nút Tải về chỉ hiện khi bộ cài có thật; `CLAUDECHATUPDATE` đọc `latest.json` mới lúc tải). Plugin (`UpdateLogic.IsNewer`) và máy chủ (`cmpVersion`) đều so số theo từng phần nên 0.9.10 > 0.9.9.
- **Quy ước từ nay:** không đăng lại bộ cài dưới số phiên bản đã phát hành; thay đổi nào vào bộ cài cũng nâng số.

### Thời hạn sử dụng cho từng máy ✅ code xong (nhánh `claude/device-management`, chưa gộp `main`, dự kiến 0.9.12)

- **Yêu cầu (01/12, chuyển từ thread QnA, chủ dự án duyệt bản đầy đủ):** kế hoạch [`ke-hoach-thoi-han-thiet-bi.md`](ke-hoach-thoi-han-thiet-bi.md).
- **Máy chủ:** cột Thời hạn (3 / 7 / 15 / 30 ngày / Vĩnh viễn), Ngày bắt đầu (chữ, sửa tay được), Hết hạn, Còn lại (công thức, tô cam / đỏ); `onEdit` tính ngày, chọn lại = gia hạn; quá hạn → `expired` (Trạng thái giữ nguyên); `tm=1` → dòng **CCT1** có chữ ký; Tổng quan, Nhật ký, email tuần.
- **Plugin:** `Core/Term.cs`, `term.txt`; khóa đúng giờ kể cả mất mạng / đang mở AutoCAD; thẻ ⏳ khi còn 15 / 7 / 3 / 1 ngày, mỗi mốc một lần; ⚙ còn N ngày.
- Test: agent 234, core 345; build net48 + net8.

Cần: chủ plugin dán `Code.gs` + `kiemTra` + Phiên bản mới; phát hành 0.9.12 khi đồng ý. Thử thật: K-25 … K-29.

### Rà dứt lỗi "đổi Disabled vẫn dùng được" ✅ code xong (nhánh `claude/device-management`, dự kiến 0.9.13)

- **Yêu cầu (02/12, luồng chính):** xử lý dứt lỗi mở từ 18/11, không chờ chạy thử.
- **Đã loại trừ:** mọi đường gửi tin / macro / gửi lại / khởi động trợ lý đều chặn đúng khi không được phép; mọi bản phát hành ≥ 0.9.5 có link máy chủ nhúng trong DLL.
- **Thiết kế (ghi `activation/README.md`):** chưa tới lần kiểm tra (≤ 0.9.8: ~6 giờ, 0.9.9–0.9.12: 1 giờ); không hỏi được máy chủ ≤ 7 ngày (gồm bộ cài thử build trước lần đổi khóa 11/11); mã miễn kiểm tra khi mất mạng.
- **Sửa:** máy chủ — dòng trùng mã máy: Disabled ở dòng nào cũng khóa; plugin — hỏi lại khi đang dùng (quá 15 phút), từ chối mã miễn kiểm tra cũ, ⚙ ghi lần kiểm tra gần nhất + lý do (`status-check.txt`, log).
- Test: lõi 347, agent 235 (thêm test dòng trùng); build net48 + net8. Thử thật: Phần B runbook + K-30, K-31.
- **Thử thật 04/12 (chủ dự án, báo chung):** runbook phần A–F đạt, lỗi cũ không tái hiện; phần G (K-5, K-6) chưa làm.
  Chưa thử thật: K-13 (không báo riêng), K-30, K-31, K-32 sau bản thử. Không kèm ảnh, không rõ 0.9.12 hay 0.9.13.

### Công thức Tổng quan theo ngôn ngữ bảng tính ✅ code xong (nhánh `claude/device-management`, chỉ máy chủ)

- **Báo (04/12, luồng chính, ảnh của chủ dự án):** Tổng quan B7–B9, A13, D7, H7, L7 hiện `#ERROR!`, B10 đúng; B4 còn 0.9.12
  sau khi mở 0.9.13 (B4 làm mới tối đa 6 giờ / lần, `kiemTra` / `caiDat` làm mới ngay).
- **Nguyên nhân:** bảng tính ngôn ngữ Việt Nam đọc công thức script ghi như công thức gõ tay (`;` giữa đối số, `\` giữa cột
  mảng); máy chủ luôn ghi `,`. Ô không có dấu phẩy (B10) thì đúng.
- **Sửa:** `formulaSep` dò dấu bằng công thức thử ở Tổng quan Z1, `fx` đổi dấu cho mọi công thức (Tổng quan, Còn lại, tô
  màu), ô Còn lại đang lỗi được viết lại; `kiemTra` dừng khi ô Tổng quan lỗi, ghi B4 + lần đọc `latest.json` gần nhất.
- Test: agent 260 (+5 VM). **Máy chủ thật đã chạy bản này (04/12):** chủ dự án dán `Code.gs` + `kiemTra` + Phiên bản mới, báo chung K-33 đạt (B4 = 0.9.13, hết `#ERROR!`).
- **Kênh thử (02/12, thread phát hành, mục 3.2 của `docs/ke-hoach-kenh-thu.md`):** máy chủ lấy "Bản mới nhất" từ `latest.json` của bản phát hành chính thức (feed GitHub có cả Pre-release); trang Phiên bản ghi "bản thử"; dưới bản tối thiểu không tự nhắc lên bản thử. Cần dán `Code.gs` (gộp chung lần dán với bản sửa dòng trùng) **trước** bản thử đầu tiên.

### Bộ cài: không chặn nhầm khi AutoCAD vừa đóng ✅ code xong (04/12/2026, nhánh `claude/release`, chưa phát hành)

- **Lỗi chủ dự án gặp:** đóng AutoCAD rồi bấm Retry vẫn báo "AutoCAD đang mở". `tasklist` thấy mọi `acad.exe` (tài khoản khác, AutoCAD còn chạy 10–30 giây sau khi đóng cửa sổ) và Retry không chờ.
- **Sửa** (kế hoạch `docs/ke-hoach-bo-cai-acad-dang-mo.md`): `installer/acad-check.ps1` (giải nén tạm, không cài) liệt kê `acad.exe` kèm PID / chủ / phiên / đường dẫn và dll của plugin bị giữ. Chỉ chặn AutoCAD của tài khoản đang cài hoặc dll bị giữ; chờ tối đa 30 giây có trang "Đang chờ AutoCAD đóng…"; hộp 3 nút (Đóng AutoCAD giúp tôi / Thử lại / Hủy); đóng nhẹ (CloseMainWindow) rồi chờ 60 giây, buộc dừng chỉ khi người dùng đồng ý lần hai; cài ngầm không hỏi, không tắt AutoCAD; log chẩn đoán.
- Test tĩnh `agent/test/installer-acad.test.ts` (9 bài). Hành vi thật chỉ thử được trên Windows: `test-log.md` AC-1 … AC-5.

### Kiểm tra cập nhật ngay ✅ code xong (nhánh `claude/device-management`, bản kế tiếp)

- **Yêu cầu (07/12, thread QnA, chủ dự án chọn Cách B, duyệt kế hoạch đủ):** khách hỏi Claude "có bản cập nhật mới không"
  thì Claude trả lời "không tra được". Kế hoạch: `docs/ke-hoach-kiem-tra-cap-nhat.md`.
- **Làm:** công cụ `check_updates` (agent `tools/query.ts`; plugin chạy trong `ChatController.HandleToolCall`, ngoài luồng
  chính AutoCAD), `CheckUpdatesNowAsync` (máy chủ + `UpdateService.CheckNowAsync` đọc `latest.json` ngay, hiện lại thẻ),
  ⚙ ▸ Trợ giúp ▸ ⟳ Kiểm tra cập nhật, tối đa 1 lần / phút (`NoticeLogic.CheckNowWait`), câu trả lời `NoticeLogic.Describe`.
- Test lõi 351 (+4), agent (+1). Thử thật: K-34 sau khi có bản mới (số phiên bản do thread phát hành quyết).

### Sửa lỗi "Fallback model cannot be the same as the main model" ✅ code xong (08/12/2026, nhánh `claude/release`, chưa phát hành)

- **Lỗi khách gặp trên 0.9.14 (có từ 0.9.9):** ⚙ ▸ Model chọn đúng model dự phòng mặc định của trợ lý → SDK từ chối mở phiên, mọi tin nhắn báo thẻ đỏ.
- **Sửa (`agent/src/agent/session.ts`):** `pickFallbackModel` không bao giờ đưa cặp model trùng: trùng thì dự phòng thành model chính đã cấu hình, vẫn trùng (hai biến môi trường giống nhau) thì bỏ dự phòng. Đổi model giữa phiên sang đúng model dự phòng: đóng tiến trình hiện tại (khi không có lượt đang chạy) để tin kế tiếp mở lại (tiếp tục đoạn chat) với cặp mới.
- Test `agent/test/fallbackModel.test.ts` (đọc danh sách model của ⚙ và mặc định của trợ lý, không ghi cứng). Thử thật: `test-log.md` D-4.

### Công tắc "Thư mục làm việc" (hạng mục E + F) ✅ code xong (13/12/2026, nhánh `claude/device-management`)

- **Yêu cầu (13/12, luồng chính, plan `docs/ke-hoach-thu-muc-lam-viec.md` đã duyệt):** máy chủ / Sheet + cổng trong plugin
  cho tính năng "Thư mục làm việc" (thread `claude/thu-muc-lam-viec` làm phần đọc file + giao diện).
- **Máy chủ:** trang **Thư mục làm việc** (mỗi máy một dòng, Thiết bị / Phiên bản bằng công thức, ô Bật / Tắt mặc định `Tắt`),
  `status&fd=1` → `CCF1|máy|yyyyMMddHHmmss|1/0|chữ ký`, máy không Active luôn `0`, Nhật ký khi đổi, `kiemTra` thử.
- **Plugin:** `Core/FolderSwitch.cs` (kiểm chữ ký, tối đa 7 ngày), `Activation` (`fd=1`, `folder.txt`, `FolderEnabled`,
  kiểm lại mỗi phút) → `FolderGate.Set` (file `FolderGate.cs` gộp từ nhánh thư mục @cf695f7).
- Chờ: chủ dự án dán `Code.gs` sau khi có bản thử (K-35), thử trên máy (K-36).

