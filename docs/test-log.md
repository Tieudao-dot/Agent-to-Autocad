# Nhật ký smoke test thủ công

Môi trường cần: Windows 10/11 x64, AutoCAD 2022 bản full, bản vẽ trắng (acadiso.dwt) trừ khi ghi khác, Node.js >= 18, đã `claude login` hoặc có `ANTHROPIC_API_KEY`.

Trạng thái: ⬜ chưa chạy · ✅ đạt · ❌ không đạt · ⚠️ đạt một phần. Ghi ngày, phiên bản commit và ghi chú ở cột cuối.

Bộ cài thử chính thức: bản build ngày 11/11 (lượt CI 43000757496). Bản ngày 15/11 (lượt CI 43665981360) là bản thử có báo gỡ cài đặt + BiMat, **đã tạm hoãn** (gỡ khỏi `claude/release-0.9.5`, giữ trên `claude/device-management`); không dùng.

17/11: chủ dự án thử bộ cài run 43000757496: làm việc ổn; giao cho client.

04/12: chủ dự án chạy bài thử bảo mật trên máy thật ([`chay-thu-bao-mat-0.9.12.md`](chay-thu-bao-mat-0.9.12.md)), báo
chung "không vấn đề gì": **phần A–F đạt**, phần G (máy thứ hai: K-5, K-6) chưa làm. Lỗi cũ "đổi Disabled vẫn dùng được"
(mở từ 18/11) không tái hiện. Không kèm ảnh / log / mã máy, không rõ chạy 0.9.12 hay bản thử 0.9.13 (phần F theo runbook
là 0.9.11); K-13 không báo riêng.

Thử nhanh trên AutoCAD thật (một lượt ~20 phút, xếp theo rủi ro, có ô Đạt / Lỗi và mã mục của file này): [`checklist-thu-that.md`](checklist-thu-that.md).

> **Ngoài các mục K đánh ✅ (chủ dự án chạy 04/12), chưa có kịch bản nào được chạy trên AutoCAD thật.** Phiên phát triển chạy trên cloud Linux, không có Windows/AutoCAD. Những gì đã kiểm chứng tự động trên cloud được liệt kê ở cuối file.

## Tiêu chí nghiệm thu (spec §12)

| # | Kịch bản | Kỳ vọng | Trạng thái | Ghi chú |
| --- | --- | --- | --- | --- |
| 1 | "Vẽ lưới trục 5 trục đứng bước 4000, 4 trục ngang bước 3600, kèm ký hiệu trục" | xline/line đúng layer trục, vòng tròn + chữ ký hiệu đầu trục | ⬜ chưa chạy | |
| 2 | "Vẽ mặt bằng phòng 4x6m, tường 220, cửa đi 900 ở cạnh dài, ghi kích thước" | tường hai nét, cửa có cánh + cung mở, dim đủ bốn phía | ⬜ chưa chạy | |
| 3 | (bản vẽ có sẵn text) "Tìm tất cả text chứa 'WC' và đổi thành 'VỆ SINH'" | đúng và đủ các text | ⬜ chưa chạy | |
| 4 | "Xóa toàn bộ đối tượng trên layer A-TEMP" | Claude báo số lượng, hỏi xác nhận; trả lời "đồng ý" mới xóa | ⬜ chưa chạy | |
| 5 | "Đo diện tích polyline tô màu đỏ lớn nhất" | trả đúng diện tích m² | ⬜ chưa chạy | |
| 6 | "Chèn block GHE vừa định nghĩa thành dãy 3 hàng 8 cột giãn cách 600x900" | array đúng | ⬜ chưa chạy | |
| 7 | Một lượt vẽ 200 đoạn thẳng qua `batch_execute` | phần thực thi < 2 s (xem log `tool batch_execute ok in N ms`) | ⬜ chưa chạy | |
| 8 | Gõ U một lần sau bất kỳ kịch bản nào | hoàn tác toàn bộ lượt đó | ⬜ chưa chạy | |
| 9 | Tắt sidecar (`node.exe`) bằng Task Manager giữa phiên | palette báo mất kết nối, tự khôi phục, chat tiếp được | ⬜ chưa chạy | |
| 10 | Bật skill `ve-kien-truc`, chạy lại kịch bản 2 | tự dùng đúng tên layer và chiều cao chữ trong skill, không cần nhắc | ⬜ chưa chạy | |

## Kiểm tra theo phase

| Phase | Kiểm tra | Trạng thái | Ghi chú |
| --- | --- | --- | --- |
| 1a | NETLOAD dll không lỗi, `CLAUDECHAT` mở palette | ⬜ chưa chạy | |
| 1a | Chat "chào Claude" → text stream dần trong palette | ⬜ chưa chạy | |
| 1a | "kiểm tra kết nối với plugin" → tool `ping` trả phiên bản AutoCAD + tên bản vẽ | ⬜ chưa chạy | |
| 1a | Stop giữa lượt → lượt dừng, nút Gửi bật lại | ⬜ chưa chạy | |
| 1a | New → lịch sử xóa, Claude không nhớ ngữ cảnh cũ | ⬜ chưa chạy | |
| 1a | Đóng AutoCAD → không còn `node.exe` của ClaudeCAD | ⬜ chưa chạy | |
| 1b | "Vẽ lưới trục 5x4 bước 4000" → 5 trục đứng + 4 trục ngang đúng bước, layer trục linetype CENTER, một `batch_execute` | ⬜ chưa chạy | |
| 1b | U một lần sau lượt trên → mất toàn bộ lưới trục | ⬜ chưa chạy | |
| 1b | Lượt chỉ đọc ("bản vẽ có bao nhiêu đối tượng?") rồi U → hoàn tác lượt vẽ trước đó, không "hụt" | ⬜ chưa chạy | |
| 1b | Mỗi tool vẽ 7.1 tạo đúng loại đối tượng (line, LWPOLYLINE có bulge, circle, arc 2 cách, ellipse, spline, rectangle, polygon nội/ngoại tiếp, point, xline, ray, hatch SOLID/ANSI31 theo handle và theo điểm, wipeout, revcloud) | ⬜ chưa chạy | |
| 1b | Layer: create (tự load linetype CENTER/DASHED), list, set current, set props (khóa, tắt, đóng băng; không cho đóng băng layer hiện hành) | ⬜ chưa chạy | |
| 1b | Batch có 1 call lỗi ở giữa → các call khác vẫn vẽ, kết quả báo lỗi đúng index | ⬜ chưa chạy | |
| 1b | Vẽ lên layer bị khóa → lỗi `LOCKED`, không crash | ⬜ chưa chạy | |
| 1c | "Đổi hết text cao 250 thành 300" → đúng các text cao 250 (TEXT + MTEXT), text khác giữ nguyên | ⬜ chưa chạy | |
| 1c | list_entities lọc theo type/layer/màu/cửa sổ (inside và crossing), limit/offset | ⬜ chưa chạy | |
| 1c | find_text tìm trong TEXT, MTEXT, attribute, dim override, mleader, ô bảng | ⬜ chưa chạy | |
| 1c | measure_area polyline kín / circle / hatch → m² đúng | ⬜ chưa chạy | |
| 1c | move/copy (nhiều vị trí)/rotate/scale/mirror (text đọc xuôi) / offset về phía side_point / array_rect / array_polar | ⬜ chưa chạy | |
| 1c | fillet (r>0 và r=0) và chamfer hai line; join line+arc thành polyline; explode block/polyline | ⬜ chưa chạy | |
| 1c | Chốt xác nhận: xóa theo layer → Claude hỏi trước; trả lời "không" → không xóa; "đồng ý" → xóa | ⬜ chưa chạy | |
| 1c | Sửa > 20 đối tượng khi chưa xác nhận → sidecar chặn (log `confirmation gate blocked`), Claude hỏi lại | ⬜ chưa chạy | |
| 1c | erase_entities > 1000 handle → `TOO_MANY_ENTITIES` | ⬜ chưa chạy | |
| 1d | Mặt bằng có dim + text + block cửa (kịch bản 2) | ⬜ chưa chạy | |
| 1d | add_text các kiểu justify; add_mtext xuống dòng; tiếng Việt có dấu hiển thị đúng với style Arial | ⬜ chưa chạy | |
| 1d | Dim: linear (auto ngang/dọc), aligned, angular (3 điểm và 2 line), radial, diameter, ordinate, continue, baseline | ⬜ chưa chạy | |
| 1d | create_dim_style 1:100 (chữ 2.5, archtick) → dim hiển thị đúng kích thước in | ⬜ chưa chạy | |
| 1d | add_mleader, add_table (có/không title; dòng đầu không bị merge khi không có title) | ⬜ chưa chạy | |
| 1d | define_block (thay bằng insert, có attribute), insert_block (attribute, nhiều vị trí), list_block_defs, get/set attributes, set_dynamic_props trên một dynamic block có sẵn | ⬜ chưa chạy | |
| 1d | zoom_extents, zoom_window; save_drawing chỉ khi yêu cầu; purge_unused; undo_last_turn | ⬜ chưa chạy | |
| 1e | Palette tạo phiên → log sidecar có `skills loaded: ve-ha-tang, ve-kien-truc, ve-mep` | ⬜ chưa chạy | |
| 1e | Kịch bản 10 (skill tự áp dụng) | ⬜ chưa chạy | |
| 1e | Sửa SKILL.md + New → chuẩn mới được áp dụng | ⬜ chưa chạy | |
| 1e | Bundle: copy `ClaudeCAD.bundle` vào ApplicationPlugins → AutoCAD tự nạp, `CLAUDECHAT` chạy không cần NETLOAD | ⬜ chưa chạy | |
| 2 | create_layout (A3, copy_from), set_current_layout, list_layouts, delete_layout | ⬜ chưa chạy | |
| 2 | add_viewport 1:100 đúng tâm view, khóa; set_viewport đổi tỷ lệ; VP freeze layer | ⬜ chưa chạy | |
| 2 | Vẽ khung tên trên layout bằng tham số `layout` (sheet mm) | ⬜ chưa chạy | |
| 2 | plot_pdf layout và Model (extents / window), scale fit và 1:100 → file PDF đúng khổ, nét monochrome | ⬜ chưa chạy | |
| 2 | attach_xref (overlay/attach), list_xrefs trạng thái, reload, detach, bind | ⬜ chưa chạy | |
| 2 | trim_entities: line/arc/polyline/circle với 1 và nhiều cạnh cắt, đúng mảnh bị bỏ | ⬜ chưa chạy | |
| 2 | extend_entities: line/arc/polyline tới biên, auto/start/end/both | ⬜ chưa chạy | |
| 2 | insert_block với dynamic_props, get_dynamic_props (allowed values), reset_dynamic_block | ⬜ chưa chạy | |
| 3 | `install.ps1`: máy chưa có Node → báo + đề nghị winget; có Node → cài bundle; chạy lại sau khi sửa skill → skill giữ nguyên; `-Uninstall` | ⬜ chưa chạy | |
| 3 | `ClaudeCAD-Setup-<v>.exe` cài/gỡ, cảnh báo thiếu Node / chưa đăng nhập | ⬜ chưa chạy | |
| 3 | AutoCAD 2023 và 2024 nạp bản net48; AutoCAD 2025 nạp `Contents\2025` (net8); smoke 1a trên mỗi bản | ⬜ chưa chạy | |
| 2026 | Bộ cài nhận AutoCAD 2026 (R25.1): thư mục plugin có trong TRUSTEDPATHS của R25.1; mở AutoCAD không hỏi "load this plugin?" | ⬜ chưa chạy | |
| 2026 | Plugin nạp `Contents\2025` (net8) không cảnh báo, cả trước và sau bản cập nhật 2026.1.2 (.NET 10) nếu có | ⬜ chưa chạy | |
| 2026 | Khung chat tự mở, theme sáng/tối theo AutoCAD, icon thanh trạng thái hiện + đổi chấm màu; vẽ thử 1 hình chữ nhật + chữ; "Hoàn tác lượt này" | ⬜ chưa chạy | |
| 2027 | Bộ cài nhận AutoCAD 2027 (R26.0): TRUSTEDPATHS của R26.0 có thư mục plugin; mở AutoCAD không hỏi "load this plugin?" | ⬜ chưa chạy | |
| 2027 | Plugin nạp `Contents\2027` (net10) không cảnh báo; `CLAUDECHATLOG` không có lỗi nạp | ⬜ chưa chạy | |
| 2027 | Khung chat mở (`CLAUDECHAT`), đổi Color theme sáng/tối → khung chat đổi theo; icon thanh trạng thái + bong bóng | ⬜ chưa chạy | |
| 2026/2027 | Máy không có AutoCAD (hoặc chỉ có LT): Setup.exe hiện cảnh báo, bấm Yes vẫn cài được; `install.ps1` in cảnh báo vàng. ⚙ ▸ *Gửi báo cáo lỗi* ghi đúng bản build + runtime | ⬜ chưa chạy | |
| 2027 | Vẽ thử (hình chữ nhật, chữ, layer mới), xem ảnh chụp bản vẽ (capture_view), "Hoàn tác lượt này" = một U; kéo ảnh vào ô chat không lỗi | ⬜ chưa chạy | |
| 3 | Cập nhật: đặt `CLAUDECAD_UPDATE_URL` tới latest.json có version cao hơn → palette báo; `CLAUDECHATUPDATE` tải, kiểm SHA-256; đóng AutoCAD → bundle được thay, skill đã sửa còn nguyên | ⬜ chưa chạy | |
| 3 | latest.json sai SHA-256 → hủy, không đụng bundle | ⬜ chưa chạy | |
| UI-1 | Nút **Chọn đối tượng**: quét chọn → chip "Kèm N"; chọn sẵn (pickfirst) → chip tự hiện; ✕ bỏ kèm; "đổi mấy cái này sang layer X" đúng đối tượng | ⬜ chưa chạy | |
| UI-2 | Nút **Lấy điểm**: 1 và nhiều điểm, tọa độ WCS đúng khi UCS xoay | ⬜ chưa chạy | |
| UI-3 | Bấm link handle trong câu trả lời → zoom + tô sáng 4 s | ⬜ chưa chạy | |
| UI-4 | **Xem kết quả (N)** sau lượt vẽ | ⬜ chưa chạy | |
| UI-5 | **Hoàn tác lượt này** = một U; chạy lệnh khác sau lượt → nút ẩn | ⬜ chưa chạy | |
| UI-6 | Ảnh: nút Ảnh, Ctrl+V ảnh chụp màn hình, kéo thả file; "vẽ theo phác thảo này" | ⬜ chưa chạy | |
| UI-7 | Dán vùng ô Excel → bảng Markdown; `/bang-toa-do` + dán bảng → bảng tọa độ | ⬜ chưa chạy | |
| UI-8 | Gõ `/` → popup mẫu, chọn bằng phím/chuột; thêm mẫu riêng ở `%AppData%\ClaudeCAD\templates.json` | ⬜ chưa chạy | |
| UI-9 | Chuẩn = Điện nước, Tỷ lệ = 1:50 → Claude dùng skill ve-mep và chữ 1:50 không cần nhắc | ⬜ chưa chạy | |
| UI-10 | ↑↓ gọi lại tin đã gửi, giữ bản nháp | ⬜ chưa chạy | |
| UI-11 | Thẻ xác nhận: Xem trước tô sáng; Đồng ý → xóa; Hủy → không xóa | ⬜ chưa chạy | |
| UI-12 | Nhật ký thao tác đúng số tool, thời gian, lỗi | ⬜ chưa chạy | |
| UI-13 | Kill node.exe giữa lượt → thẻ lỗi → **Thử lại** chạy lại đúng yêu cầu | ⬜ chưa chạy | |
| UI-14 | Đổi model / effort trong ⚙ giữa phiên; dòng usage và % hạn mức hiển thị | ⬜ chưa chạy | |
| UI-15 | Lượt dài khi đang ở cửa sổ khác → thông báo Windows; tắt được | ⬜ chưa chạy | |
| UI-16 | Markdown: đậm, danh sách, bảng, code hiển thị đúng | ⬜ chưa chạy | |
| UI-17 | Hai bản vẽ đã lưu: chuyển qua lại → lịch sử riêng; đóng/mở AutoCAD → lịch sử còn, Claude nhớ ngữ cảnh | ⬜ chưa chạy | |
| UI-18 | Copy tin nhắn; **Xuất** ra .md | ⬜ chưa chạy | |
| UI-19 | Đổi COLORTHEME của AutoCAD → palette đổi theo; A−/A+, Ctrl+lăn chuột | ⬜ chưa chạy | |
| UI-20 | **Sửa** tin cuối sau một lượt vẽ → lượt cũ được U rồi vẽ lại theo yêu cầu mới | ⬜ chưa chạy | |
| SK-1 | **+ Add skill** → hộp chọn mở đúng thư mục skill của plugin; chọn file .md hợp lệ → "✓ Đã thêm skill …", có thư mục + `skills.json` | ⬜ chưa chạy | |
| SK-2 | File thiếu description / không có phần đầu → thẻ lỗi nêu lý do, không thêm | ⬜ chưa chạy | |
| SK-3 | Thêm trùng tên → hỏi thay; chọn lại file trong thư mục plugin → chỉ bật lại | ⬜ chưa chạy | |
| SK-4 | Tin nhắn sau khi thêm dùng đúng skill mới, Claude vẫn nhớ cuộc chat trước | ⬜ chưa chạy | |
| SK-5 | **Skill (N)**: bật/tắt (skill tắt không được dùng), Sửa → lưu file → tự nạp lại, Xóa, Mở thư mục | ⬜ chưa chạy | |
| SK-6 | Ô **Chuẩn** liệt kê skill đang bật kể cả skill mới thêm | ⬜ chưa chạy | |
| V6-1 | Vẽ mặt bằng lớn → nhật ký có "Nhìn bản vẽ", khung nhìn của cậu không đổi, không thêm bước U; nút **Chụp** đính kèm đúng vùng đang xem (màu, nét rõ) | ⬜ chưa chạy | |
| V6-2 | Sau lượt vẽ có 1–3 nút gợi ý; bấm là gửi, chuột phải đưa vào ô nhập; tắt trong ⚙ thì không hiện | ⬜ chưa chạy | |
| V6-3 | **💾 Lưu macro** → **Macro ▸ ▶ Chạy** vẽ lại giống hệt (lệnh offset/move dùng đúng đối tượng mới); **📍 Tại điểm** dời đúng điểm chọn; một U hoàn tác cả macro; Stop dừng giữa chừng | ⬜ chưa chạy | |
| V6-4 | **☆ Mẫu** → gõ / thấy mẫu mới; **✨ Tạo skill từ cuộc chat** → thẻ bản nháp → Xem/sửa mở file → Thêm vào plugin → "✓ Đã thêm skill" | ⬜ chưa chạy | |
| V6-5 | Bật **🔒 Chỉ xem** → yêu cầu vẽ/xóa bị từ chối (Claude giải thích), hỏi đáp/đo vẫn được; đóng mở lại bản vẽ vẫn giữ trạng thái; macro không chạy | ⬜ chưa chạy | |
| V6-6 | **Ghi chú**: lưu ghi chú dự án → có `ClaudeCAD-ghichu.md` cạnh DWG; bản vẽ khác cùng thư mục cũng thấy; Claude áp dụng (vd. tường 220) không cần nhắc | ⬜ chưa chạy | |
| V6-7 | Gõ `@A-` → danh sách layer/block của bản vẽ; Enter chèn tên; `a@b.com` không bật | ⬜ chưa chạy | |
| V6-8 | **Ctrl+Shift+Space** khi đang vẽ → palette mở, con trỏ ở ô nhập; lệnh **CC** tương tự; tắt trong ⚙ | ⬜ chưa chạy | |
| V6-9 | "Vẽ cả mặt bằng tầng 1" → thẻ kế hoạch, chưa vẽ gì; **Làm** → vẽ đúng kế hoạch; **Sửa kế hoạch** đưa chữ vào ô nhập | ⬜ chưa chạy | |
| V7-1 | Sau một lượt chat, sửa tay (dời 2 tường, xóa 1 cửa, thêm chữ) → chat "ghi lại kích thước" → dòng ✎ đúng số liệu; Claude đọc lại đúng các đối tượng đó, không vẽ lại cửa đã xóa | ⬜ chưa chạy | |
| V7-2 | Đóng khung chat, sửa tay, mở lại khung chat → vẫn được báo; sửa trước khi mở khung chat lần đầu trong phiên cũng được báo | ⬜ chưa chạy | |
| V7-3 | Chat, lưu, đóng AutoCAD; mở lại hôm sau sửa tay rồi chat → báo "từ lần chat trước"; bản vẽ > 20.000 đối tượng không làm AutoCAD khựng quá 2–3 s | ⬜ chưa chạy | |
| V7-4 | Bật ⚙ **Lưu biên bản cạnh bản vẽ** → có thư mục ẩn `.claudecad`; máy khác có cài plugin mở cùng thư mục, sửa, chat → được báo | ⬜ chưa chạy | |
| V7-5 | Chat sửa bản vẽ → **Phiên bản (1)**; trong 30 phút chat tiếp không tạo bản mới; sau 30 phút có bản mới; quá 10 bản thì bản cũ nhất bị xóa | ⬜ chưa chạy | |
| V7-6 | **Phiên bản ▸ Xem** → tab chỉ xem đúng trạng thái trước lượt đó, thanh "Đang xem phiên bản…", ô chat khóa; **Đóng — về bản hiện tại** đóng tab, về đúng bản vẽ, lịch sử chat không đổi | ⬜ chưa chạy | |
| I-6 | Trang cuối bộ cài có ô **Đăng nhập Claude ngay** (máy chưa đăng nhập) → Finish → trình duyệt mở, đồng ý → mở AutoCAD dùng được ngay; máy đã đăng nhập: ô không hiện; `/VERYSILENT`: không mở trình duyệt | ⬜ chưa chạy | |
| I-7 | Bỏ qua đăng nhập lúc cài → lần đầu mở AutoCAD, trình duyệt tự mở trang đăng nhập (không cần bấm nút) | ⬜ chưa chạy | |
| K-1 | Máy chưa kích hoạt chạy `ClaudeCAD-Setup.exe` → trang **Kích hoạt** hiện mã máy `CC-…` + "Liên hệ Zalo owner: 0344644415"; Gmail chủ plugin nhận email có tên máy, user Windows, mã máy, KEY | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A1) |
| K-2 | Nhập key sai / key của máy khác → báo lỗi, không cho Next; nhập đúng key → cài tiếp, có `%LocalAppData%\ClaudeCAD\license.txt` | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A2) |
| K-3 | Chạy lại Setup.exe (cài đè) trên máy đã kích hoạt → không hỏi key | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A3) |
| K-4 | Xóa `license.txt` rồi mở AutoCAD → khung chat hiện thẻ 🔒 Kích hoạt, gửi tin nhắn bị chặn; dán key → "Đã kích hoạt", hiện thẻ Bắt đầu | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A4) |
| K-5 | Sao chép `license.txt` sang máy khác → plugin báo "giấy phép của máy khác" | ⬜ chưa chạy | 04/12/2026: phần G (máy thứ hai) chưa làm |
| K-6 | Máy không có mạng: bộ cài báo không gửi được; mã offline (`taoKeyThuCong`, 2 dòng `CCL1|` + `CCS1|…|offline|`) dán vào ô key của khung chat → dùng được, không bị khóa sau 7 ngày | ⬜ chưa chạy | 04/12/2026: phần G (máy thứ hai) chưa làm |
| K-7 | `ClaudeCAD-Setup.exe /VERYSILENT /KEY=<key>` → cài ngầm và kích hoạt | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A5) |
| UX-1 | Mở khung chat trên AutoCAD theme **tối**: nền, chữ, ô nhập, viền palette khớp palette Properties đặt cạnh (chụp 2 palette cạnh nhau để so) | ⬜ chưa chạy | |
| UX-2 | `COLORTHEME` = 1 (Options ▸ Display ▸ Color theme = Light) → khung chat đổi sang sáng **ngay**, không cần đóng mở lại; đổi về tối cũng vậy | ⬜ chưa chạy | |
| UX-3 | Chữ trong khung chat cùng font và cỡ với palette Properties (⚙ ▸ Cỡ chữ để *Theo AutoCAD*) | ⬜ chưa chạy | |
| UX-4 | Ctrl+lăn chuột đổi cỡ chữ → giữ cỡ của mình, đổi theme AutoCAD không kéo cỡ chữ về theo AutoCAD nữa | ⬜ chưa chạy | |
| UX-5 | ⚙ ▸ Giao diện ép **Tối** khi AutoCAD đang sáng → khung chat tối, chữ vẫn đọc được (lấy font của AutoCAD, không lấy màu) | ⬜ chưa chạy | |
| UX-6 | Thanh công cụ: rê chuột từng icon (⊞ ■ ⤓ ⚙ ≡ ＋ ✦ ▷ ✎ ⟲) → tooltip "Tên — giải thích ngắn"; lưu 1 macro → icon ▷ đổi màu nhấn, tooltip có "đã lưu 1" | ⬜ chưa chạy | |
| UX-7 | Đang chạy lượt dài: gõ thêm ý + Enter → hàng "⏳ Chờ gửi…" hiện; lượt xong → tin tự gửi. Lặp lại rồi bấm **Bỏ** / **■** → chữ về lại ô nhập, không tự gửi | ⬜ chưa chạy | |
| UX-8 | Đang chạy lượt: dòng "● Đang làm · … giây · N thao tác" đếm đúng; con trỏ ở ô nhập nhấn **Esc** → lượt dừng; con trỏ ở bản vẽ nhấn Esc → không dừng lượt | ⬜ chưa chạy | |
| UX-9 | Yêu cầu xóa > 20 đối tượng → thẻ xác nhận có số to, **⌖ Xem trên bản vẽ** chọn đúng các đối tượng (Esc bỏ chọn), **Đồng ý** → xóa; U một lần → về như cũ | ⬜ chưa chạy | |
| UX-10 | ⚙: 5 nhóm thu gọn, bấm tiêu đề mở/đóng; chưa đăng nhập thì nhóm *Tài khoản AI* tự mở; đổi Giao diện / Model vẫn có tác dụng như trước | ⬜ chưa chạy | |
| UX-11 | Palette **nổi**: bấm ⌄ → palette co còn hàng công cụ + ô nhập (cao ~170 px); gõ yêu cầu + Enter → Claude chạy, dòng "● Đang làm…" rồi "✓ Đã xong: … · bấm để xem"; bấm dòng đó hoặc ⌃ → palette về chiều cao cũ, đoạn chat còn nguyên | ⬜ chưa chạy | |
| UX-12 | Palette **neo** trái/phải: bấm ⌄ → nội dung co lại, ô nhập nằm sát thanh công cụ, cột neo giữ nguyên; ⌃ mở lại bình thường | ⬜ chưa chạy | |
| UX-13 | Đang thu gọn, yêu cầu xóa nhiều đối tượng → palette **tự mở** và hiện thẻ xác nhận; yêu cầu thường (vẽ thêm 1 đường) → palette vẫn thu gọn | ⬜ chưa chạy | |
| UX-14 | Mở AutoCAD (chưa mở khung chat): thanh trạng thái có icon **C** xám mờ, rê chuột thấy "ClaudeCAD — chưa kết nối… Bấm để mở khung chat"; bấm → khung chat mở, icon hết mờ | ⬜ chưa chạy | |
| UX-15 | Gửi một yêu cầu: icon có **chấm xanh** suốt lúc Claude làm, xong thì mất chấm; yêu cầu xóa nhiều đối tượng → **chấm vàng** tới khi cậu trả lời | ⬜ chưa chạy | |
| UX-16 | Bật auto-hide (hoặc đóng khung chat) rồi gửi yêu cầu qua lệnh `CC` → lượt xong có **bong bóng** "Claude đã xong: …" ở icon; bấm *Mở khung chat* → khung chat mở. Tắt ⚙ ▸ *Báo khi lượt xong* → không còn bong bóng | ⬜ chưa chạy | |
| UX-17 | Đổi Color theme AutoCAD tối ↔ sáng: nét icon trên thanh trạng thái vẫn rõ; thanh tiêu đề palette khi tự ẩn có icon C | ⬜ chưa chạy | |
| UX-18 | Hàng dưới ô nhập là 4 icon ⬚ ✛ ▨ ⛶, glyph hiện rõ (không ra ô vuông trống) ở theme tối và sáng; tooltip đúng tên; bấm từng icon chạy đúng Chọn đối tượng / Lấy điểm / Ảnh / Chụp | ⬜ chưa chạy | |
| UX-19 | Máy mới cài, chưa đăng nhập: thẻ **Bắt đầu** hiện ✓ bước 1, bước 2 có nút Đăng nhập Claude / Dùng API key, bước 3 mờ. Đăng nhập xong, ⚙ ▸ Hướng dẫn bắt đầu: bước 1–2 ✓, bước 3 có *Điền vào ô nhập* → câu mẫu vào ô nhập, Enter vẽ đúng | ⬜ chưa chạy | |
| UX-20 | Gửi yêu cầu nhiều bước (vd. mặt bằng căn hộ): nhóm **Đang làm · bước N: …** mở sẵn, dòng ✓ / ● cập nhật theo thời gian thực, lệnh lặp gộp "×N"; lượt xong nhóm tự thu gọn thành "Thao tác (N)". Bấm ■ giữa chừng → bước dở thành "○ … — chưa xong" | ⬜ chưa chạy | |
| UX-21 | Yêu cầu lớn (vd. "vẽ mặt bằng căn hộ 2 phòng ngủ 8x12m") → thẻ kế hoạch → **Làm**: nhóm "Bước N/M: …" đi đúng thứ tự kế hoạch, ✓ / ● / ○ khớp việc Claude đang vẽ; thu gọn palette: dòng trạng thái "● Bước N/M: …". Bấm ■ giữa chừng → bước dở "dừng giữa chừng". Bật 🔒 Chỉ xem rồi hỏi phân tích nhiều bước: tiến độ vẫn hiện, không có thao tác ghi. Lượt nhỏ không có kế hoạch: vẫn dòng "● Đang làm · thời gian · N thao tác" | ⬜ chưa chạy | |
| K-8 | Cài **không nhập key**: bấm Next → hộp thoại "Chưa nhập key… chờ chủ plugin duyệt?" → Yes → cài xong; Google Sheet "Thiết bị" có dòng **Chờ duyệt** (tên máy, user, ngày xin); mở AutoCAD → thẻ 🔒 có nút **Kiểm tra lại**; đổi ô Trạng thái thành `Active` → bấm **Kiểm tra lại** → "Chủ plugin đã duyệt máy này", dùng được không cần key; Sheet có Ngày kích hoạt. Lần 2 (máy khác): đổi `Active` khi AutoCAD đang đóng → mở AutoCAD → **tự mở khóa** sau vài giây, không cần bấm gì | ⬜ chưa chạy | |
| K-9 | Máy đang dùng bị đổi thành `Disabled` → mở lại AutoCAD (hoặc đợi chu kỳ 1 giờ; plugin trước 0.9.9: ~6 giờ): khung chat khóa, thẻ 🔒 "Máy này đã bị chủ plugin tạm khóa…", trợ lý dừng, gửi tin/macro bị chặn; đổi lại `Active` + **Kiểm tra lại** → dùng tiếp ngay, không cần key mới | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` B1); lỗi cũ "đổi Disabled vẫn dùng được" (mở từ 18/11) không tái hiện |
| K-10 | Máy `Disabled` nhập đúng key cũ → bị từ chối ("tạm khóa"); bấm **Gửi yêu cầu kích hoạt** → cũng báo tạm khóa, chủ plugin **không** nhận thêm email | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` B2) |
| K-11 | Máy đã kích hoạt, ngắt mạng → vẫn dùng bình thường; chỉnh ngày hệ thống +8 ngày (giả lập quá 7 ngày không kiểm tra được) → mở AutoCAD: thẻ 🔒 "quá 7 ngày…"; nối mạng + **Kiểm tra lại** → mở khóa | ⬜ chưa chạy | |
| K-13 | Máy đã `Active` xóa `license.txt` rồi mở AutoCAD → tự lấy lại giấy phép sau vài giây, chủ plugin **không** nhận thêm email xin kích hoạt | ⬜ chưa chạy | 04/12/2026: runbook A4 đạt chung, chủ dự án không báo riêng plugin tự lấy lại giấy phép hay phải dán key |
| K-12 | Sau khi mở AutoCAD, cột **Lần cuối dùng** + **Phiên bản** của máy đó trong Sheet được cập nhật (tối đa 30 phút/lần); sửa tay `status.txt` (đổi `disabled` thành `active`) → plugin coi là không hợp lệ và khóa tới khi kiểm tra lại | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` A4 + E2 (cả 2 phần)) |
| K-14 | Máy bị `Disabled`, xóa file `Contents\activation.json` trong thư mục plugin rồi mở AutoCAD → vẫn bị khóa (link máy chủ nằm trong DLL) | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` B3) |
| K-15 | Máy đã kích hoạt, ngắt mạng, chỉnh ngày Windows **lùi** 3 ngày → mở AutoCAD: thẻ 🔒 "Đồng hồ máy đang chậm hơn lần dùng trước…"; chỉnh lại giờ đúng + nối mạng + **Kiểm tra lại** → mở khóa | ⬜ chưa chạy | |
| K-16 | Trang kích hoạt của bộ cài: lúc đang gửi yêu cầu thấy chữ "Đang gửi yêu cầu… (có thể mất tới 20 giây…)" (không đứng trắng); `ClaudeCAD-Setup.exe /KEY=<key>` (không /VERYSILENT) → ô key điền sẵn, chủ plugin **không** nhận email xin key | ⬜ chưa chạy | |
| K-17 | **Bản 2 (máy chủ + plugin 0.9.9)** — sau khi dán `Code.gs` mới + chạy `kiemTra`: trang Thiết bị có thêm 5 cột (Cập nhật lên bản, Kiểu thông báo, Thông báo, Thông báo đã gửi lúc, Đã gỡ lúc), dữ liệu cũ giữ nguyên; có trang **Phiên bản** (các bản trên GitHub), **Tổng quan** (đếm máy, B4 = bản mới nhất), **Nhật ký**; kéo cột Trạng thái sang chỗ khác → máy vẫn kiểm tra đúng | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` C1) |
| K-18 | Máy chạy 0.9.9: chọn **Cập nhật lên bản** = một bản khác bản máy đang chạy, Kiểu thông báo trống → **Kiểm tra lại** / mở lại AutoCAD: thẻ "Có phiên bản X cho máy này" có **Tải về** + **Để sau**; Tải về mở đúng `…/releases/download/vX/ClaudeCAD-Setup.exe`; Để sau ẩn thẻ, mở lại AutoCAD thẻ hiện lại | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` C2) |
| K-19 | Cùng máy, đổi **Kiểu thông báo**: `Chỉ báo` → thẻ không nút, không có chữ CLAUDECHATUPDATE; `Không báo` → không thẻ (gõ `CLAUDECHATUPDATE` vẫn chạy); `Báo + nút Tải về` + xóa "Cập nhật lên bản" (máy đang ở bản cũ hơn bản mới nhất) → thẻ bản mới nhất có Tải về | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` C3 + F (cả 3 ý)); ý 3 (phần F) theo runbook là máy cài 0.9.11 |
| K-20 | Tổng quan **B3** (phiên bản tối thiểu) = bản cao hơn bản máy đang chạy, Kiểu thông báo `Không báo` → vẫn có thẻ cam "Máy này cần cập nhật lên bản X" (không nút); xóa B3 → hết thẻ ở lần mở AutoCAD sau | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh (runbook `chay-thu-bao-mat-0.9.12.md` F: máy cài 0.9.11 theo runbook) |
| K-21 | Gõ tin vào cột **Thông báo** → **Kiểm tra lại**: thẻ ✉ "Tin nhắn từ chủ plugin" hiện đúng chữ (xuống dòng giữ nguyên), cột "Thông báo đã gửi lúc" có giờ, Nhật ký có "Đã gửi thông báo"; mở lại AutoCAD → không hiện lại; sửa nội dung → hiện tin mới | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` C4) |
| K-22 | Sửa tay Trạng thái / Kiểu thông báo trên Sheet → Nhật ký có dòng "Sửa …" (cũ → mới). Đặt "Lần cuối dùng" của một dòng thử lùi 10 ngày → dòng tô vàng; lùi 40 ngày → đỏ. Chạy `batEmailHangTuan` rồi `guiEmailHangTuan` → email "Tóm tắt thiết bị tuần" về hộp thư | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` C5) |
| K-23 | Gỡ ClaudeCAD (Settings → Apps) trên máy có mạng → cột **Đã gỡ lúc** có giờ + phiên bản, Trạng thái không đổi; cài lại + mở AutoCAD → ô tự xóa trống. Gỡ khi rút mạng → gỡ xong trong vài giây, không treo | ⬜ chưa chạy | |
| K-24 | Gõ tay bản chưa phát hành (vd. `0.9.4`) vào trang **Phiên bản**, chọn nó ở **Cập nhật lên bản** của máy 0.9.9+ → thẻ "Có phiên bản 0.9.4…" **không có nút**, ghi "Bộ cài bản 0.9.4 chưa có trên trang phát hành… Liên hệ chủ plugin"; chọn bản có thật → có **Tải về**, bấm tải đúng Setup.exe. Rút mạng rồi mở AutoCAD → vẫn có nút | ⬜ chưa chạy | |
| K-25 | **Thời hạn (máy chủ + plugin 0.9.12)** — sau khi dán `Code.gs` mới + `kiemTra`: trang Thiết bị có 4 cột Thời hạn / Ngày bắt đầu / Hết hạn / Còn lại (ngày); chọn `7 ngày` cho một máy → Ngày bắt đầu = giờ hiện tại (chữ), Hết hạn = +7 ngày, Còn lại = 7; Nhật ký có "Sửa Thời hạn" | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` D1) |
| K-26 | Máy 0.9.12, thời hạn `30 ngày`, sửa tay Ngày bắt đầu lùi 16 ngày → **Kiểm tra lại**: thẻ ⏳ "Còn 14 ngày…"; mở lại AutoCAD không hiện lại; lùi thêm tới còn 2 ngày → một thẻ "Còn 2 ngày" (cam); ⚙ dòng Kích hoạt có "còn N ngày" | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` D2) |
| K-27 | Sửa Ngày bắt đầu để Hết hạn là 3 phút nữa, để AutoCAD mở: đúng giờ khung chat khóa, thẻ 🔒 "Hết thời hạn sử dụng…", toast "ClaudeCAD đã hết thời hạn sử dụng", gửi tin bị chặn; Còn lại trên Sheet hiện "Hết hạn" đỏ, ô Trạng thái vẫn Active | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` D3) |
| K-28 | Máy đã hết hạn: rút mạng, mở lại AutoCAD → vẫn khóa; chỉnh lùi ngày Windows 3 ngày → vẫn khóa ("Đồng hồ máy…"); nhập lại key đúng → vẫn khóa. Cắm mạng, chọn lại `7 ngày` trên Sheet → **Kiểm tra lại** → mở khóa | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh; không rõ 0.9.12 hay 0.9.13 (runbook `chay-thu-bao-mat-0.9.12.md` E1) |
| K-29 | Máy cài 0.9.11 (bản cũ) hết hạn → lần kiểm tra kế tiếp bị khóa (thẻ 🔒 chung); chọn `Vĩnh viễn` → Kiểm tra lại → mở; email thứ Hai có mục "Sắp hết thời hạn" / "Đã hết thời hạn" | ✅ đạt | 04/12/2026, chủ dự án: báo chung đạt, không kèm ảnh (runbook `chay-thu-bao-mat-0.9.12.md` F: máy cài 0.9.11 theo runbook) |
| K-30 | **Máy chủ 0.9.13** — chép dòng của một máy thành 2 dòng trên trang Thiết bị, đổi **dòng dưới** thành `Disabled` → máy đó mở lại AutoCAD bị khóa; Nhật ký có "Mã máy có nhiều dòng" một lần; xóa dòng thừa | ⬜ chưa chạy | |
| K-31 | **Plugin 0.9.13** — đang dùng khung chat (đã quá 15 phút từ lần kiểm tra trước), đổi `Disabled` rồi gửi một tin: trong vài giây khung chat khóa, lượt đang chạy dừng; ⚙ ▸ Hướng dẫn bắt đầu dòng Kích hoạt có "kiểm tra gần nhất …: thành công (disabled)". Rút mạng → mở lại AutoCAD → dòng đó ghi "thất bại (không kết nối được…); thành công gần nhất …". Dán lại mã miễn kiểm tra cũ (K-6) sau khi máy đã nhận trạng thái mới hơn → bị từ chối "cũ hơn trạng thái chủ plugin đã gửi" | ⬜ chưa chạy | |
| K-32 | **Kênh thử (máy chủ 0.9.13)** — sau khi có bản Pre-release đầu tiên: trang **Phiên bản** có bản đó, cột B "bản thử (chưa phát hành rộng)"; **Tổng quan** B4 vẫn là bản chính thức; máy dưới phiên bản tối thiểu được nhắc lên bản chính thức, không phải bản thử; chọn bản thử ở **Cập nhật lên bản** cho một máy → máy đó thấy thẻ có **Tải về** đúng bộ cài bản thử. Sau khi "mở rộng": chữ "bản thử" mất, B4 = bản đó | ⚠️ đạt một phần | 04/12/2026, sau bản thử 0.9.13 (main @56de15a): ảnh của chủ dự án, trang **Phiên bản** có `0.9.13` dòng đầu, cột B "bản thử (chưa phát hành rộng)" (feed GitHub có liệt kê Pre-release); chủ dự án xác nhận **Tổng quan B4 vẫn `0.9.12`** (sau khi mở rộng 04/12 thì B4 = `0.9.13`, chủ dự án báo; chữ "bản thử" mất chưa được nêu riêng); chọn `0.9.13` ở "Cập nhật lên bản" cho máy của cậu ấy → khung chat có thẻ "Có phiên bản 0.9.13…" có **Tải về**, cài 0.9.13 xong dùng ổn (chủ dự án báo, không kèm ảnh). Chưa xác nhận: nhắc máy dưới bản tối thiểu lên bản chính thức, bước mở rộng |
| K-33 | **Máy chủ 04/12 (công thức theo ngôn ngữ bảng tính)** — bảng tính ngôn ngữ Việt Nam, dán `Code.gs` mới + `kiemTra`: nhật ký thực thi có "dấu ngăn công thức: \";\"" và B4 = bản mới nhất; trang **Tổng quan** B7–B9 là số, A13 bảng theo phiên bản, D7 / H7 / L7 danh sách hoặc "(không có)", không ô nào `#ERROR!`; cột **Còn lại (ngày)** là số / "Hết hạn"; dòng lâu không dùng vẫn tô vàng / đỏ | ✅ đạt | 04/12/2026: trước bản sửa, ảnh Tổng quan có `#ERROR!` ở B7–B9, A13, D7, H7, L7 (B10 đúng), B4 còn 0.9.12 sau khi mở 0.9.13. Sau khi dán `Code.gs` @7a4bae4 + `kiemTra` + Phiên bản mới: chủ dự án báo chung đạt, không kèm ảnh (B4 = 0.9.13, B7–B9 là số, danh sách hết `#ERROR!`, cột Còn lại đúng, ping); tô vàng / đỏ không được nêu riêng. Từ cloud: `ping` `ready: true`, `status` CCS1 / CCN1 / CCT1 chữ ký khớp |
| K-35 | **Máy chủ "Thư mục làm việc" (dự kiến 0.9.16)** — dán `Code.gs` mới + `kiemTra` ("Đã hoàn tất thực thi", email về): có tab **Thư mục làm việc** (Mã máy / Thiết bị / Phiên bản / Bật / Tắt), mỗi máy một dòng, Thiết bị + Phiên bản tự điền, cột Bật / Tắt toàn `Tắt`, trang Thiết bị **không** thêm cột; đổi ô máy thử sang `Bật` → **Nhật ký** có "Sửa Thư mục làm việc: Tắt → Bật"; từ cloud `status&fd=1` máy thử → `CCF1|…|1|…` chữ ký khớp, đổi lại `Tắt` → `0`; không gửi `fd` thì không có dòng | ⬜ chưa chạy | |
| K-36 | **Plugin nhận công tắc** (cần bản có `FolderSwitch.cs` + tính năng thư mục): máy thử `Tắt` → không nút 📁; đổi `Bật` rồi mở lại AutoCAD hoặc bấm ⟳ → nút 📁 hiện; đổi `Tắt` khi đang chat + ⟳ → nút mất, công cụ đọc thư mục bị từ chối; sửa `%LocalAppData%\ClaudeCAD\folder.txt` (đổi `|0|` thành `|1|`) rồi mở lại AutoCAD → vẫn tắt; rút mạng sau khi `Bật` → mở lại AutoCAD vẫn bật, sau 7 ngày không kiểm tra được thì tắt; đổi máy `Disabled` → tắt | ⬜ chưa chạy | |
| K-34 | **Plugin 0.9.14 (kiểm tra cập nhật ngay)** — máy 0.9.14, trên Sheet chọn bản khác ở **Cập nhật lên bản**: hỏi Claude *"có bản cập nhật mới không?"* → trong ~20 giây Claude trả lời đúng như thẻ (`Báo + nút Tải về`: số bản + "bấm Tải về ở thẻ"; `Chỉ báo`: số bản, không link; `Không báo`: "Máy này chưa có thông báo cập nhật", không có số bản), thẻ hiện lại kể cả đã bấm *Để sau*; ⚙ ▸ Trợ giúp ▸ **⟳ Kiểm tra cập nhật** ra dòng ⟳ cùng nội dung; bấm lại trong 1 phút → "Vừa kiểm tra lúc …, thử lại sau N giây"; đổi `Disabled` rồi bấm ⟳ → khóa ngay; AutoCAD không đơ trong lúc kiểm tra | ⬜ chưa chạy | |
| R-1 | Macro có bo góc (fillet) giữa 2 đường vừa vẽ → chạy lại macro ở chỗ khác: bo góc 2 đường mới, 2 đường cũ giữ nguyên | ⬜ chưa chạy | |
| R-2 | Bật Phiên bản, yêu cầu Claude "zoom vào khung tên rồi đổi chữ" → có phiên bản mới trước khi sửa; lượt chỉ zoom không có nút Hoàn tác | ⬜ chưa chạy | |
| R-3 | "Vẽ lại rồi xóa đi các đường cũ" trên layer có > 20 đối tượng → Claude hỏi xác nhận trước khi xóa | ⬜ chưa chạy | |
| R-4 | Hết giới hạn, bật "Tự gửi lại", chuyển sang bản vẽ khác → toast "Đã hủy tự gửi lại", không gửi gì vào bản vẽ mới | ⬜ chưa chạy | |
| R-5 | Nút Chụp / Claude tự kiểm tra bằng ảnh 20 lần liên tiếp → AutoCAD không chậm dần | ⬜ chưa chạy | |
| R-6 | Gửi báo cáo lỗi → mở các file log trong .zip: không có nội dung tin nhắn / chữ trong bản vẽ | ⬜ chưa chạy | |
| S-1 | + Add skill → chọn 3 file .md cùng lúc → cả 3 vào thư viện và có dấu ✓ trong đoạn chat hiện tại | ⬜ chưa chạy | |
| S-2 | Bấm − một skill → Skill (N) giảm, skill nằm ở phần Thư viện; yêu cầu tiếp theo Claude không theo chuẩn của skill đó | ⬜ chưa chạy | |
| S-3 | Chat mới / mở bản vẽ khác chưa có chat → dùng đúng các skill của đoạn chat gần nhất | ⬜ chưa chạy | |
| S-4 | Hai bản vẽ, mỗi bản một bộ skill khác nhau → chuyển qua lại, danh sách đúng của từng bản vẽ | ⬜ chưa chạy | |
| S-5 | Sửa SKILL.md rồi lưu → chỉ 1 toast "Skill đã thay đổi" | ⬜ chưa chạy | |
| S-6 | Máy đang cài 0.9.5, **chưa sửa** skill mẫu: cài đè bản kế tiếp → mở AutoCAD → `Contents\skills\ve-kien-truc\SKILL.md` là bản mới (có mục chuẩn bị + tự kiểm); file `Contents\skills\.claudecad-mau.txt` xuất hiện | ⬜ chưa chạy | |
| S-7 | Như S-6 nhưng trước khi cập nhật **đã sửa thẳng** `ve-mep\SKILL.md` (thêm 1 dòng) → sau cập nhật: thư viện có thêm `ve-mep-sua` (nhãn You) chứa đúng dòng của mình, `ve-mep` (Default) là bản mẫu mới; đoạn chat đang dùng `ve-mep` chuyển sang `ve-mep-sua` và có ghi chú; skill tự thêm không đổi | ⬜ chưa chạy | |
| S-8 | (0.9.8) Nút **Sửa** có menu ▾: *ứng dụng mặc định* / *Chọn ứng dụng khác…* / *Word*. Sửa một skill **Default** rồi lưu → hộp **"Tạo skill mới từ skill gốc"** (Tên gợi ý `<tên>-sua`, Mô tả lấy từ bản gốc) → OK: thư viện có skill mới nhãn You, bản gốc còn nguyên; Hủy: không có gì đổi | ⬜ chưa chạy | |
| S-9 | (0.9.8) Sửa một skill **You** rồi lưu → ghi đè đúng skill đó, không hỏi gì, chỉ 1 toast "Skill đã thay đổi" | ⬜ chưa chạy | |
| S-10 | (0.9.8) Sửa bằng **Word** một skill có *Bảng layer chuẩn*: Word mở bản `.docx`, sửa 1 dòng trong bảng, lưu và đóng → skill cập nhật, bảng layer vẫn đọc được (không có cảnh báo "bảng chuẩn chưa đọc được"), phần tên / mô tả ở đầu không bị mất | ⬜ chưa chạy | |
| S-11 | (0.9.8) Danh sách Skill: bấm **⌄** ở một skill → khung xem nội dung mở ngay tại chỗ (tiêu đề, danh sách, bảng layer đã định dạng), có thanh cuộn khi dài, chỉ xem (không sửa được); bấm **⌃** → thu gọn; mở khung xem không làm đổi skill đang dùng | ⬜ chưa thử trên máy thật | Gộp ở bước phát hành, không có trong bộ cài thử 0.9.8; UI test trên CI có chạy |
| D-1 | Đổi tài khoản / lưu API key → trợ lý khởi động lại; Task Manager không còn sót tiến trình claude.exe cũ; khung chat không đứng, không hiện "Mất kết nối" | ⬜ chưa chạy | |
| D-2 | `CLAUDECHATSELFTEST` đạt hết → thư mục `%TEMP%\ClaudeCAD-selftest-*` bị xóa, ảnh `selftest-*.png` nằm cạnh báo cáo; có mục ✗ → thư mục được giữ | ⬜ chưa chạy | |
| D-3 | Mở ⚙ hai lần trong 30 giây → lần hai hiện tài khoản ngay | ⬜ chưa chạy | |
| D-4 | (bản sau 0.9.14) ⚙ ▸ Model lần lượt chọn **Mặc định**, **Opus**, **Sonnet**, **Haiku**; mỗi lần gửi "vẽ một đường thẳng" → Claude trả lời, không có thẻ đỏ "Fallback model cannot be the same as the main model". Đổi sang Sonnet giữa một đoạn chat đang mở rồi gửi tiếp → không lỗi | ⬜ chưa chạy | Lỗi khách báo trên 0.9.14 (có từ 0.9.9) |
| D-5 | (bản sau 0.9.16) Chạy `ClaudeCAD-Setup.exe` từ đầu tới cuối: mọi trang (kích hoạt, sẵn sàng, đang cài, hoàn tất), nút, hộp báo đều tiếng Việt. Thử: hủy giữa chừng (hộp "Thoát cài đặt"), cài khi AutoCAD đang mở (hộp Thử lại / Hủy), không nhập key (hộp Cài tiếp / Quay lại nhập key), rồi gỡ cài đặt (Settings ▸ Apps: tên "ClaudeCAD cho AutoCAD"; hộp xác nhận, tiến trình, kết quả). Không còn câu tiếng Anh nào (SmartScreen của Windows nằm ngoài tầm) | ⬜ chưa chạy | FB-11; chỉ có test tĩnh `installer-vi.test.ts` |
| D-6 | (bản sau 0.9.18) Không treo khi dừng trợ lý. (1) Mở AutoCAD, đợi khung chat nối được trợ lý, gửi một tin rồi thoát AutoCAD: cửa sổ đóng hẳn, trong Task Manager không còn `acad.exe` sau khoảng 10 giây. Lặp 10 lần, vài lần thoát khi Claude đang trả lời. (2) Gõ `CLAUDECHATRESTART` 10 lần: lần nào trợ lý cũng nối lại, AutoCAD không đứng. (3) Tắt `node.exe` của ClaudeCAD trong Task Manager: khung chat báo đang tự khôi phục rồi nối lại. Làm trên một bản 2022–2024 và một bản 2025 trở lên | ⬜ chưa chạy | Lỗi có từ 0.9.1, do thread Làm việc song song phát hiện; test tự động `SidecarManagerTests` |
| I-1 | Tải `ClaudeCAD-Setup.exe` từ link releases/latest, chạy trên máy **chưa có Node.js và Claude Code** → cài xong không hỏi gì thêm (ngoài SmartScreen) | ⬜ chưa chạy | |
| I-2 | Mở AutoCAD lần đầu sau khi cài → không có cảnh báo SECURELOAD; khung chat tự mở với thẻ **Bắt đầu** (Node đi kèm ✓, trợ lý ✓, tài khoản ✗) | ⬜ chưa chạy | |
| I-3 | Bấm **Đăng nhập Claude** → cửa sổ đen + trình duyệt đăng nhập Pro/Max → "✓ Đã đăng nhập Claude", gửi tin nhắn được ngay | ⬜ chưa chạy | |
| I-4 | Chưa đăng nhập mà gửi tin → thẻ lỗi có nút **Đăng nhập Claude** (không còn hướng dẫn terminal) | ⬜ chưa chạy | |
| I-5 | Mở AutoCAD lần sau → thẻ Bắt đầu không tự hiện lại; ⚙ ▸ Hướng dẫn bắt đầu mở lại được | ⬜ chưa chạy | |
| I-6 | Máy đã cài ClaudeCAD, **AutoCAD đang mở**: chạy `ClaudeCAD-Setup.exe` bản mới → hộp tiếng Việt "AutoCAD đang mở… bấm Retry"; chưa đóng mà bấm Retry → hộp hiện lại; đóng AutoCAD rồi Retry → cài xong, không có hộp tiếng Anh "unable to automatically close all applications". Bấm Cancel → bộ cài dừng với dòng "Hãy đóng AutoCAD rồi chạy lại". Node.js khác đang chạy trên máy không bị tắt | ⬜ chưa chạy | |
| AC-1 | (bộ cài sau 0.9.13) Đóng AutoCAD rồi chạy bộ cài **ngay** → trang "Đang chờ AutoCAD đóng… (x / 30 giây)" hiện vài giây rồi tự cài tiếp, không có hộp lỗi | ⬜ chưa chạy | |
| AC-2 | AutoCAD mở, có bản vẽ chưa lưu → chạy bộ cài → chờ 30 giây → hộp có 3 nút, ghi `acad.exe (PID …, tài khoản …): …\acad.exe` → **Đóng AutoCAD giúp tôi** → OK → AutoCAD hỏi lưu bản vẽ, lưu xong AutoCAD đóng, bộ cài cài tiếp | ⬜ chưa chạy | |
| AC-3 | AutoCAD "treo": mở một hộp thoại trong AutoCAD (vd. `OPTIONS`) rồi **Đóng AutoCAD giúp tôi**, không trả lời hộp → sau 60 giây hỏi **Buộc dừng AutoCAD** → chọn Không: quay lại hộp 3 nút; chọn Buộc dừng: AutoCAD tắt, cài tiếp | ⬜ chưa chạy | |
| AC-4 | Tài khoản Windows khác (chuyển người dùng nhanh) đang mở AutoCAD, tài khoản này không mở → bộ cài **không** chặn; log (`%TEMP%\Setup Log *.txt`) có dòng `other user (does not block)` | ⬜ chưa chạy | |
| AC-5 | Cài ngầm `ClaudeCAD-Setup.exe /VERYSILENT` khi AutoCAD đang mở → không hiện hộp nào, khoảng 30 giây sau bộ cài dừng, AutoCAD vẫn mở; log có `silent install stopped` | ⬜ chưa chạy | |
| T-1 | Lưu macro / ghi chú / mẫu lệnh, đăng nhập, mất kết nối (kill node.exe) → toast hiện trên vùng chat rồi tự ẩn | ⬜ chưa chạy | |
| T-2 | Dùng gần hết hạn mức → toast "Sắp hết hạn mức"; hết hạn mức → thẻ trong chat có giờ làm mới, **Tự gửi lại** gửi lại đúng yêu cầu sau khi làm mới | ⬜ chưa chạy | |
| R-1 | ⚙ ▸ **Gửi báo cáo lỗi** → zip trên Desktop, Explorer mở; trong zip có thong-tin.txt, log, tự kiểm tra, log cài đặt; không có API key / chat | ⬜ chưa chạy | |
| A-1 | ⚙ ▸ Tài khoản AI hiện đúng tài khoản; **Đổi tài khoản** → đăng nhập tài khoản khác → chat chạy bằng tài khoản mới | ⬜ chưa chạy | |
| A-2 | **Dùng API key** → dán key → dòng trạng thái "API key"; **Xóa key đã lưu** → quay lại tài khoản Claude; **Đăng xuất** → gửi tin hiện thẻ Đăng nhập | ⬜ chưa chạy | |
| ST-1 | Gõ **CLAUDECHATSELFTEST** → mở bản vẽ tạm, chạy các bước, đóng lại, về bản vẽ của cậu; Notepad mở báo cáo — gửi file này cho người phát triển | ⬜ chưa chạy | |
| L-1 | **Chọn đối tượng** quét qua tường, cửa, chữ → chip hiện đúng các layer và số lượng; bỏ tick A-TEXT → "Kèm x/y đối tượng"; Claude chỉ sửa phần còn tick | ⬜ chưa chạy | |
| L-2 | Nút **Layer** → danh sách đúng (màu, số đối tượng, khóa/tắt), lọc theo tên, tick 2 layer → **Dùng layer đã chọn** → chip "Layer: …" | ⬜ chưa chạy | |
| L-3 | Chọn layer + "đổi màu sang đỏ" / "khóa lại" → đổi thuộc tính layer, không hỏi xác nhận; "tăng chiều cao chữ lên 300" trên layer có > 20 chữ → thẻ Đồng ý / Hủy, Đồng ý thì sửa đúng | ⬜ chưa chạy | |
| L-4 | Chọn một đối tượng → **→ Cả layer** → chip chuyển thành layer của nó; gửi xong chip tự bỏ | ⬜ chưa chạy | |
| V6-10 | Bảng **Thay đổi** đúng số thêm/sửa/xóa theo layer, bấm dòng zoom tới; còn khi mở lại lịch sử và trong file Xuất | ⬜ chưa chạy | |
| ST-2 | `CLAUDECHATSELFTEST` trên từng đời AutoCAD đang có: dòng **Bản plugin đúng với đời AutoCAD** ✓ và ghi đúng bản (2022–2024 net48 · 2025–2026 net8 · 2027 net10) + thư mục DLL trong gói cài | ⬜ chưa chạy | |
| ST-3 | Báo cáo tự kiểm tra: **Theme palette của AutoCAD** ✓ (có số màu, font, tương phản chữ); đổi `COLORTHEME` rồi chạy lại → dòng này đổi "theme tối / sáng" theo; **Style giao diện** ✓; **Icon ClaudeCAD trên thanh trạng thái** ✓ | ⬜ chưa chạy | |
| ST-4 | Đang có đoạn chat dài, palette **nổi**: chạy tự kiểm tra → dòng **Thu gọn rồi mở lại khung chat** ✓; sau khi xong palette đúng kích thước cũ, đoạn chat còn nguyên, không có tin "tự kiểm tra" nào lọt vào chat. Lặp lại khi palette đang **thu gọn** (⌄) → xong vẫn thu gọn | ⬜ chưa chạy | |
| ST-5 | Chạy tự kiểm tra trên bản vẽ **đã lưu, chưa sửa gì**: dòng cuối **Bản vẽ của cậu không bị đụng tới** ✓; đóng bản vẽ → AutoCAD **không** hỏi lưu. Dòng **Hàng chờ gửi** và **Skill theo đoạn chat** ✓ | ⬜ chưa chạy | |
| TK-1 | Vẽ một phòng → bước **Tự kiểm bản vẽ** chạy trước khi lượt xong, thẻ **Tự kiểm … ✓** dưới câu trả lời (checklist I1) | ⬜ chưa chạy | |
| TK-2 | Hai line hở góc vài mm của lượt → tự nối (auto_fix), thẻ ghi "đã tự sửa", `DIST` = 0 (I2) | ⬜ chưa chạy | |
| TK-3 | Đối tượng trên layer 0 → Claude sửa hoặc thẻ ✗ "sai layer"; **Chọn đối tượng lỗi** chọn đúng đối tượng (I3) | ⬜ chưa chạy | |
| TK-4 | Lượt chỉ đọc → không thẻ, không kiểm (I4) | ⬜ chưa chạy | |
| TK-5 | Chỉ xem → không vòng kiểm, không thẻ (I5) | ⬜ chưa chạy | |
| TK-6 | Bấm Dừng giữa lượt vẽ → dừng ngay, hook không kéo lại (I6) | ⬜ chưa chạy | |
| TK-7 | Phòng có cửa 900 → không báo khe hở ở lỗ cửa; cung cửa chạm (I7) | ⬜ chưa chạy | |
| TK-8 | Một lần U hoàn tác cả phần vẽ lẫn phần tự sửa (I8) | ⬜ chưa chạy | |
| TK-9 | Mở lại đoạn chat → thẻ Tự kiểm vẫn còn (I9) | ⬜ chưa chạy | |
| TK-10 | Phòng có cửa theo skill kiến trúc: cánh / cung cửa bắt điểm chạm đúng mép lỗ, layer chuẩn tự tạo đúng màu, chữ 350 / 250 (I10) | ⬜ chưa chạy | |
| TK-11 | Layer ngoài bảng chuẩn chỉ được dùng khi người dùng nêu tên (I11) | ⬜ chưa chạy | |
| TK-12 | Chữ không ghi chiều cao lấy theo bảng chữ × tỷ lệ 1:50 (I12) | ⬜ chưa chạy | |
| TK-13 | Thêm skill có bảng chuẩn sai định dạng → báo ngay, danh sách Skill có ⚠ (I13) | ⬜ chưa chạy | |
| TK-14 | Skill MEP: chữ không ghi chiều cao = 2.5 mm × tỷ lệ (250 ở 1:100, 125 ở 1:50), đo bằng `LIST` (I14) | ⬜ chưa chạy | |
| TK-15 | Skill hạ tầng: chữ không ghi chiều cao = 2.5 mm × tỷ lệ (1250 ở 1:500, 2500 ở 1:1000), đo bằng `LIST` (I15) | ⬜ chưa chạy | |
| 2D-1 | edit_geometry stretch: cạnh phòng dời, nét nối theo (J1) | ⬜ chưa chạy | |
| 2D-2 | edit_geometry break giữa hai điểm (J2) | ⬜ chưa chạy | |
| 2D-3 | edit_geometry lengthen delta / total (J3) | ⬜ chưa chạy | |
| 2D-4 | edit_geometry align hai cặp điểm (J4) | ⬜ chưa chạy | |
| 2D-5 | match_properties chữ (J5) | ⬜ chưa chạy | |
| 2D-6 | set_draw_order hatch ra sau chữ (J6) | ⬜ chưa chạy | |
| 2D-7 | overkill_entities trùng + chồng một phần (J7) | ⬜ chưa chạy | |
| 2D-8 | draw_hatch inside_points có đảo (J8) | ⬜ chưa chạy | |
| 2D-9 | lọc theo block / chữ (J9) | ⬜ chưa chạy | |
| 2D-10 | undo_last_turn turns = 2 (J10) | ⬜ chưa chạy | |
| 2D-11 | undo nhiều lượt bị từ chối khi có sửa tay xen giữa (J11) | ⬜ chưa chạy | |
| 2D-12 | draw_wall 2 phòng, giao T sạch (J12) | ⬜ chưa chạy | |
| 2D-13 | draw_grid có bong bóng theo tỷ lệ (J13) | ⬜ chưa chạy | |
| 2D-14 | cắt lỗ cửa trên tường của draw_wall (J14) | ⬜ chưa chạy | |
| 2D-15 | field diện tích tự cập nhật sau STRETCH + REGEN (J15) | ⬜ chưa chạy | |
| 2D-16 | đánh số phòng từ trái sang (J16) | ⬜ chưa chạy | |
| 2D-17 | dim độ dài cung, dấu tâm (J17) | ⬜ chưa chạy | |
| 2D-18 | divide bằng block xoay theo đường (J18) | ⬜ chưa chạy | |
| 2D-19 | region trừ lỗ, diện tích (J19) | ⬜ chưa chạy | |
| 2D-20 | nhập .xlsx tọa độ VN-2000, đổi trục, trừ gốc, ghi tên (J20) | ⬜ chưa chạy | |
| 2D-21 | chèn ảnh, ghép DWG (J21) | ⬜ chưa chạy | |
| 2D-22 | verify_drawing OVERLAP → overkill (J22) | ⬜ chưa chạy | |
| 2D-23 | verify_drawing NONZERO_Z (J23) | ⬜ chưa chạy | |
| TS-1 | Skill kiến trúc hỏi danh sách thông số đánh số rồi dừng, chưa vẽ; không hỏi tỷ lệ khi ô Tỷ lệ đã chọn (K1) | ⬜ chưa chạy | |
| TS-2 | Trả lời đổi cỡ chữ tên phòng 5 mm, chữ dim 3 mm → có bước **Lưu thông số đã xác nhận** trước khi vẽ; chữ 500, dim chữ 3; Tự kiểm ✓, không báo TEXT_HEIGHT / DIM_STYLE (K2) | ⬜ chưa chạy | |
| TS-3 | Lượt sau không hỏi lại, vẫn dùng chữ 500, Tự kiểm ✓ (K3) | ⬜ chưa chạy | |
| TS-4 | Mở lại AutoCAD, đoạn chat cũ vẫn dùng thông số đã chọn (K4) | ⬜ chưa chạy | |
| TS-5 | Layer mới TUONG màu 1 người dùng nêu tên → được tạo đúng màu, không báo layer ngoài chuẩn, lượt sau không bị từ chối (K5) | ⬜ chưa chạy | |
| TS-6 | "Vẽ theo mẫu" → không hỏi, dùng số mẫu; đoạn chat mới không mang thông số cũ (K6) | ⬜ chưa chạy | |
| GT-1 | Sau rút gọn P1: phòng có cửa, chữ, dim vẽ đúng, Tự kiểm ✓, không lỗi tham số (L1) | ⬜ chưa chạy | |
| GT-2 | Hình tròn đúng tâm, bán kính, màu, nét, lineweight, layer (L2) | ⬜ chưa chạy | |
| GT-3 | Đường thẳng bắt điểm góc phòng và tâm tròn, DIST = 0 (L3) | ⬜ chưa chạy | |
| GT-4 | Chép + xoay đúng tâm (L4) | ⬜ chưa chạy | |
| GT-5 | Dim góc đúng (L5) | ⬜ chưa chạy | |
| GT-6 | P3: hatch (lệnh hoãn nạp) dùng được ngay lần đầu trong đoạn chat, Tự kiểm ✓, không chậm quá ~10 s (M1) | ⬜ chưa chạy | |
| GT-7 | P3: dim góc 45° (M2) | ⬜ chưa chạy | |
| GT-8 | P3: tường đôi + lưới trục (M3) | ⬜ chưa chạy | |
| GT-9 | P3: batch có lệnh hoãn nạp (hatch) không lỗi tham số (M4) | ⬜ chưa chạy | |
| GT-10 | P3: layout + khung nhìn (M5) | ⬜ chưa chạy | |
| T4A-1 | Đợt 4a: không còn gợi ý của SDK, nút gợi ý của Claude vẫn có (N1) | ⬜ chưa chạy | |
| T4A-2 | `edit_text` nhiều handle: 30 chữ một lệnh, có thẻ xác nhận (N2) | ⬜ chưa chạy | |
| T4A-3 | Một lần U hoàn tác cả lệnh sửa nhiều chữ (N3) | ⬜ chưa chạy | |
| T4A-4 | Log `usage` sau đợt 4a để so token mỗi lượt (N4) | ⬜ chưa chạy | |
| NEN-1 | Hội thoại > 600k: một dòng đề nghị + nút Nén ngay (O1) | ⬜ chưa chạy | |
| NEN-2 | Không lặp đề nghị ở lượt sau (O2) | ⬜ chưa chạy | |
| NEN-3 | Nén: khóa ô nhập, báo "Đã nén", không hiện "/compact" như tin người dùng (O3) | ⬜ chưa chạy | |
| NEN-4 | Sau nén Claude vẫn nhớ thông số đã chọn (O4) | ⬜ chưa chạy | |
| NEN-5 | Mở lại đoạn chat chưa nén: đề nghị hiện lại một lần (O5) | ⬜ chưa chạy | |
| NEN-6 | Chat mới trong lúc nén: không treo (O6) | ⬜ chưa chạy | |
| T4-1 | Rà soát cấu trúc: trạng thái layer bất thường vẫn được báo đúng khi bỏ trường mặc định (P1) | ⬜ chưa chạy | |
| T4-2 | Layer trống: Claude lấy đủ mọi layer (`all_layers`), không dựa vào 30 layer lớn nhất (P2) | ⬜ chưa chạy | |
| T4-3 | Danh sách bị cắt ở 50: Claude nói còn nữa (P3) | ⬜ chưa chạy | |
| T4-4 | Số làm tròn trong danh sách không làm lệch bắt điểm (P4) | ⬜ chưa chạy | |
| T4-5 | Block không dùng vẫn được nêu đúng (P5) | ⬜ chưa chạy | |
| TOK-1 | Sửa hàng loạt 30+ chữ: Claude báo đúng số, khung chat vẫn link tới đối tượng (Q1) | ⬜ chưa chạy | |
| TOK-2 | Log có dòng `turn:` cho đoạn chat mới, bản vẽ nhỏ (Q2) | ⬜ chưa chạy | |
| TOK-3 | Đoạn chat mới của bản vẽ thứ hai trong 5 phút: cache read của request đầu (Q3, việc C) | ⬜ chưa chạy | |
| TOK-4 | Đoạn chat mới sau 10–50 phút: cache còn hay hết (Q4) | ⬜ chưa chạy | |
| TOK-5 | Resume sau hơn 1 giờ: Claude nhớ lượt cũ, log ghi `start resume` (Q5) | ⬜ chưa chạy | |
| TOK-6 | Đọc log bằng `npm run read-usage`: phần suy nghĩ, tỷ lệ cache (Q6) | ⬜ chưa chạy | |
| IMG-1 | Giới hạn ảnh: 10 ảnh mỗi tin (ảnh 11 bị từ chối), 10 chip gọn, gửi tin 10 ảnh lớn không lỗi (S1–S4) | ⬜ chưa chạy | nhánh `claude/gioi-han-anh` |
| IMG-2 | Giới hạn ảnh cả đoạn chat: cảnh báo 60, chặn 90, Nén ngay mở lại, nhớ sau khi mở lại AutoCAD (S5–S7) | ⬜ chưa chạy | nhánh `claude/gioi-han-anh` |

## Đã kiểm chứng tự động trên cloud (Linux)

| Ngày | Hạng mục | Kết quả |
| --- | --- | --- |
| 2026-12-19 | **Bộ cài thử 0.9.16.2** (chủ dự án yêu cầu; chỉ artifact CI, không lên Releases, không báo máy khách): nhánh `trial/0.9.16.2` @f4dcf86 = `claude/thu-muc-lam-viec` @2504ddc + số phiên bản 0.9.16.2 + `-p:FolderTrialOn=true` (tự bật Thư mục làm việc, công tắc Sheet không tắt được), chỉ trên repo CI `truongbk/agent-to-autocad-ci`. CI run 50475408969 xanh: trợ lý 361, lõi 575/575, UI 51/51, build 3 bản, PDF net48, Setup.exe. Artifact `ClaudeCAD-0.9.16.2` (~348 MB, hết hạn 19/03/2027), bundle zip sha256 d3a76fbd79edfeff0b64f79c34631d3bc9f116b85d3847301fc9413dbfc08ae2. | Đạt (CI Windows) |
| 2026-12-19 | Test tổng thể Thư mục làm việc (chủ dự án yêu cầu): (1) kịch bản đầu-cuối mới `FolderScenarioTests` theo checklist R / T / U / V không cần AutoCAD: dự án hai thư mục với Word, Excel có ngày, PDF có chữ / scan, ảnh, bản vẽ, file bí mật; cổng tắt, phạm vi, tìm không dấu, bản vẽ gốc, quy tắc cỡ chữ, giới hạn lượt, không file nào bị ghi, chuyển đoạn chat cũ. Bắt được lỗi: `folder_search` lúc chỉ mục chưa lập xong phân biệt dấu ("phong chay" không ra "phòng cháy") → sửa tìm dự phòng không phân biệt dấu (kể cả đ) + ghi chú cho Claude. (2) Rà code độc lập (agent riêng), 11 phát hiện, đã kiểm trong code và sửa: thư mục ẩn / chấm đọc được khi gõ đường dẫn (cao); thư mục chứa thư mục hệ thống / người dùng chọn được (vd. C:\Users); phạm vi tick của đoạn chat khác trỏ nhầm khi dự án đổi thư mục (lưu dấu danh sách thư mục, lệch thì không đọc gì); đoạn chat mới làm mất thư mục cũ khi tính năng tắt; bộ cài thử bị công tắc Sheet tắt lại + một người nghe lỗi làm tắt cổng; gắn nền nhận .dxf; xref lồng / không trực tiếp trong model space bị coi là nền; đổi cổng từ luồng nền chạm `_transcript` + tạo trùng dự án; "Thử lại" không đặt lại bộ đếm lượt; tin chờ gửi làm rơi file đính kèm; đọc nền khi cổng tắt. Linux: lõi 575/575, `npm test` 361, build net48 + net8.0-windows + UI tests 0 lỗi. CI Windows run 50473259843 @afffb68 (`truongbk/agent-to-autocad-ci`, nhánh `ci/review`) **xanh toàn bộ**: trợ lý 361, lõi 575/575, UI 51/51, build 3 bản, đọc PDF net48 PASS, Setup.exe. | Đạt (Linux + CI Windows) |
| 2026-12-19 | G3 Bản vẽ gốc làm nền: `Core/BaseRef.cs` (tham chiếu "TÊN-NỀN\|handle", đổi đơn vị mét → mm, tên xref sạch / không trùng, hộp ngoài phạm vi nền), bắt điểm `{"snap", "of": "NEN\|handle"}` và `get_snap_points` nhận đối tượng trong nền, mã Tự kiểm mới `OUT_OF_BASE` (17 mã), `Drawing/BaseDrawingTools.cs`: `attach_base_drawing` (overlay tại 0,0, tỷ lệ theo đơn vị, khóa + xám layer nền, không gắn trùng, qua `FolderTools.ResolveCadPath`: cổng / phạm vi / đường dẫn / loại / 100 MB / số lần đọc), `list_base_entities` (tọa độ đã đổi về bản vẽ đang mở), Tự kiểm bỏ qua khối tham chiếu nền; mục `CLAUDECHATSELFTEST` gắn nền mét vào bản vẽ mm và bắt điểm. Không làm mã `ON_BASE_LAYER` trong kế hoạch: AutoCAD không cho đặt đối tượng lên layer của xref nên không cần. Linux: lõi 557/557, `npm test` 361, build net48 + net8.0-windows 0 lỗi. CI Windows run 50467833870 @e5d94bf (`truongbk/agent-to-autocad-ci`, nhánh `ci/g3`) **xanh toàn bộ**: trợ lý 361, lõi 557/557, UI 51/51, build 3 bản, đọc PDF net48 PASS, Setup.exe. Phần xref thật chỉ kiểm được trên AutoCAD (V13). | Đạt (Linux + CI Windows) |
| 2026-12-19 | G2 Bản vẽ gốc → chuẩn dự án: `Core/ProjectStandard.cs` (đề xuất kiểm với file thật: layer phải có trong file, màu / nét lấy từ file, cỡ chữ phải là chiều cao có trong file ±1 % và cần tỷ lệ in + đơn vị; Markdown đọc lại bằng `DrawingStandard.Parse` không lỗi; so lệch với skill; gộp vào lượt: skill thắng, chuẩn dự án bổ sung; cỡ chữ → quy tắc đo được `text_height`), tool `folder_cad_standard` (chỉ hiện thẻ, chưa áp dụng), thẻ duyệt + lưu `standard.md` trong thư mục dự án, nút đưa cỡ chữ vào bảng duyệt quy tắc. Linux: lõi 542/542, `npm test` 359, build net48 + net8.0-windows + UI tests 0 lỗi. CI Windows run 50465842642 @24bbf5e (`truongbk/agent-to-autocad-ci`, nhánh `ci/g2`) **xanh toàn bộ**: trợ lý 359, lõi 542/542, UI 51/51 (có thẻ chuẩn bản vẽ gốc), build 3 bản, đọc PDF net48 PASS, Setup.exe. | Đạt (Linux + CI Windows) |
| 2026-12-19 | G1 Bản vẽ gốc: `Core/CadProfile.cs` (mô hình bản vẽ trung tính, hồ sơ: đơn vị, phạm vi bỏ điểm chèn xref, layer, chiều cao chữ, chữ tiêu biểu, block, đường dài nhất, ghi chú proxy / thiếu đơn vị / đọc chưa hết; truy vấn theo layer / loại / vùng / giới hạn), `Drawing/FolderCadTools.cs` (database phụ chỉ đọc, `CloseInput`, giới hạn 150.000 đối tượng / 20 giây, luồng chính), hai tool `folder_cad_profile` / `folder_cad_entities` qua cổng + phạm vi + kiểm đường dẫn + 100 MB + 30 lần / lượt, nhớ bản vẽ đọc gần nhất theo (đường dẫn, cỡ, ngày sửa); mục tự kiểm tra mới đọc lại DWG thử. Linux: lõi 534/534, `npm test` 359, build net48 + net8.0-windows 0 lỗi. CI Windows run 50464139872 @b0f42a0 (repo `truongbk/agent-to-autocad-ci`, nhánh `ci/g1`) **xanh toàn bộ**: trợ lý 359, lõi 534/534, UI 50/50, build 3 bản, đọc PDF net48 PASS, Setup.exe. Phần đọc DWG thật chỉ kiểm được trên AutoCAD (V1). | Đạt (Linux + CI Windows) |
| 2026-12-19 | G0 kế hoạch tổng (`docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md`): gộp kho `claude/deploy-product` @7eb5a4c và nhánh thử `claude/tim-kiem-bo-quy-tac` @968b9c2 vào `claude/thu-muc-lam-viec`. 7 xung đột giải theo `docs/nghien-cuu-gop-tim-kiem-bo-quy-tac.md`: `SheetRows` của nhánh thử nhận xử lý ô ngày / ô gộp của kho (đọc, gửi file, chỉ mục đều ra ngày thật; test mới `Xlsx_SearchIndexRowsShowDates_NotSerialNumbers`); `_attachedTools?.NewTurn()` trước lệnh thoát theo cổng (thử thật T9b); `FolderTrialOn` mặc định tắt; số phiên bản về 0.9.16; `installer/ClaudeCAD.iss` giữ đúng bản của kho. Linux: lõi 521/521, `npm test` 358 đạt, build net48 + net8.0-windows + UI tests + Net48Probe 0 lỗi. CI Windows (repo chạy CI riêng `truongbk/agent-to-autocad-ci`, vì CI repo chính bị GitHub chặn do thanh toán): run 50462155377 @edd4ca3 (= @48c821e + 1 dòng trống trong `build.yml` để GitHub nhận workflow) **xanh toàn bộ**: trợ lý 358, lõi 521/521, UI 50/50, build 3 bản, dll khớp bản AutoCAD, đọc PDF net48 PASS, Setup.exe. | Đạt (Linux + CI Windows) |
| 2026-12-16 | **Bộ cài thử 0.9.16.1** từ `claude/tim-kiem-bo-quy-tac` @bec8224 (chỉ artifact, không phát hành): CI Windows run 49802237394 xanh — trợ lý 341 = 329 đạt / 0 fail / 12 bỏ qua, lõi 475/475, UI 44/44, đọc PDF net48 PASS. Artifact `ClaudeCAD-0.9.16.1` (347 661 702 byte); `ClaudeCAD-Setup.exe` 143 062 487 byte, SHA-256 `08dd893b84721dd94ca93a8f19fad1377a1d836b9e02678794a26753e9a2e6de`. Chưa cài thử trên máy thật. | Đạt (CI Windows) |
| 2026-12-16 | Nhánh thử `claude/tim-kiem-bo-quy-tac`, sửa theo rà code của luồng chính (A1–A8, B9–B14, `docs/ke-hoach-tim-kiem-bo-quy-tac.md` mục 7): Linux lõi 474/474, `npm test` 341 = 329 đạt / 0 fail / 12 bỏ qua, build 3 bản. CI Windows run 49799250124 @9b7f672 xanh: trợ lý 329 / 0 fail / 12 bỏ qua, lõi 474/474, UI 44/44, đọc PDF net48 PASS. B14 (cửa sổ không chặn trong AutoCAD) chỉ thử được trên máy thật. | Đạt (Linux + CI Windows) |
| 2026-12-16 | Nhánh thử `claude/tim-kiem-bo-quy-tac`, đợt 1–4 (dự án nhiều thư mục, chỉ mục + tìm không dấu / viết tắt / cách nói cùng nghĩa, bộ quy tắc, kiểm bản vẽ theo quy tắc): Linux (.NET SDK qua apt) build net48 / net8 / net10, lõi 464/464, `npm test` 340 = 328 đạt / 0 fail / 12 bỏ qua. CI Windows run 49793262040 @69d52e8 xanh: trợ lý 328 / 0 fail / 12 bỏ qua, lõi 464/464, UI 43/43 (6 test mới), đọc PDF net48 PASS, artifact `ClaudeCAD-0.9.16`. Run 49792316859 trước đó đỏ 1 UI test (gợi ý layer hòa điểm A-WALL / TUONG, test chờ đúng một tên), đã sửa test. Chưa thử trên AutoCAD thật, chưa có file / bản vẽ thật. | Đạt (Linux + CI Windows) |
| 2026-12-16 | Nhánh thử `claude/tim-kiem-bo-quy-tac`, đợt 0: gộp `main` 0.9.16 (@bcad2ce) vào Thư mục làm việc (@02ccccf), giải 2 xung đột; cờ build `FolderTrialOn` bật cổng Thư mục cho bộ cài thử. Linux: `npm test` 334 = 322 đạt / 0 fail / 12 bỏ qua. CI Windows run 49785672674 @10c60ba xanh: trợ lý 322 đạt / 0 fail / 12 bỏ qua, lõi 442/442, UI 37/37, đọc PDF net48 PASS, build net48 / net8 / net10, artifact bộ cài `ClaudeCAD-0.9.16`. Chưa thử trên AutoCAD thật. | Đạt (Linux + CI Windows) |
| 2026-12-16 | Sửa CI che lỗi test trợ lý: trong `build.yml`, bước Sidecar (`npm ci` / `npm test` / `npm run build` trong một khối pwsh) chỉ trả mã lỗi của lệnh CUỐI nên `npm test` fail vẫn ra xanh; nay kiểm `$LASTEXITCODE` sau từng lệnh. **Cách đọc kết quả CI:** đừng chỉ nhìn dấu xanh của bước, mở log tìm `# fail` (phải là 0). Bước đã đỏ đúng vì 3 test skill (`ve-kien-truc`, `ve-mep`, `ve-ha-tang`, "the layer table keeps the machine-readable format") do file SKILL.md checkout CRLF trên Windows; test nay đổi CRLF thành LF khi đọc skill (không nới kiểm tra, không skip; bộ đọc lúc chạy đã tự đổi, không phải lỗi sản phẩm). Run đỏ 49695224772 @da5b625 (348 đạt / 3 fail / 12 bỏ qua), run xanh: xem dòng nhật ký 16/12 của `tong-quan-du-an.md`. | Đạt (CI Windows) |
| 2026-12-15 | Giới hạn ảnh khung chat (nhánh `claude/gioi-han-anh`, từ `claude/deploy-product` @b081f57): `Core/ImageLimits.cs` (10 ảnh / tin, ≤ 7 MB / ảnh, ≤ 45 MB = 60 000 000 ký tự base64 / tin, cảnh báo 60 / chặn 90 ảnh cả đoạn chat, JPEG giảm chất lượng dần 85 → 10), bộ đếm `ImageTotal` lưu theo đoạn chat (ảnh gửi + `capture_view` + `folder_read`, về 0 sau Nén ngay / Đoạn chat mới). Test lõi `ImageLimitsTests` (14 test), test trợ lý `protocol.test.ts` thêm tin 10 ảnh / 45 MB qua `LineDecoder` theo khúc 64 KiB (`npm test` 328 đạt + 3 bỏ qua trên Linux), UI test `ImageLimitUiTests` (chỉ Windows CI). Đo thật bộ Claude Code của SDK 0.3.318 với máy chủ giả: ảnh PNG nhiễu 7,4 / 3,6 / 2,4 / 0,75 MB được CLI tự nén thành JPEG ~0,3–0,65 MB trước khi gửi, PNG 0,27 MB giữ nguyên. Linux không có .NET SDK: phần C# kiểm trên CI Windows: run 49446802042 @7c8644a xanh (lõi 437/437, UI 36/36, build cả 3 bản, bộ cài); run 49446146296 trước đó hỏng 1 UI test (ảnh nhiễu bị thu nhỏ nên PNG dưới 7 MB), đã sửa test. | Đạt (Linux + CI Windows) |
| 2026-12-15 | Thư mục làm việc, chọn phạm vi (chủ dự án yêu cầu 15/12): `FolderScope` (thư mục con / file, "/", bỏ mục tuyệt đối / ".." / trùng / lồng; gộp file đã tick thành thư mục khi đủ cả nhánh, tick hết = cả thư mục), `FolderTools` áp phạm vi cho `folder_list` (kèm `scope_note`), `folder_read` (ngoài phạm vi → `OUT_OF_SCOPE`), `folder_search`; phạm vi lưu theo đoạn chat (`work_scope`), đổi thư mục / đoạn chat mới thì bỏ. `dotnet test plugin/ClaudeCAD.Core.Tests` 425/425; build net48 + net8.0-windows đạt; test UI bảng tick (tick sẵn theo phạm vi, Áp dụng gửi đúng file) đạt. CI Windows run 49450134670 @ddddac9 xanh (lõi 425, UI 33, build 3 bản, đọc PDF net48 PASS, bộ cài). | Đạt (Linux + CI Windows) |
| 2026-12-15 | Giới hạn ảnh khung chat (nhánh `claude/gioi-han-anh`, từ `claude/deploy-product` @b081f57): `Core/ImageLimits.cs` (10 ảnh / tin, ≤ 7 MB / ảnh, ≤ 45 MB = 60 000 000 ký tự base64 / tin, cảnh báo 60 / chặn 90 ảnh cả đoạn chat, JPEG giảm chất lượng dần 85 → 10), bộ đếm `ImageTotal` lưu theo đoạn chat (ảnh gửi + `capture_view` + `folder_read`, về 0 sau Nén ngay / Đoạn chat mới). Test lõi `ImageLimitsTests` (14 test), test trợ lý `protocol.test.ts` thêm tin 10 ảnh / 45 MB qua `LineDecoder` theo khúc 64 KiB (`npm test` 328 đạt + 3 bỏ qua trên Linux), UI test `ImageLimitUiTests` (chỉ Windows CI). Đo thật bộ Claude Code của SDK 0.3.318 với máy chủ giả: ảnh PNG nhiễu 7,4 / 3,6 / 2,4 / 0,75 MB được CLI tự nén thành JPEG ~0,3–0,65 MB trước khi gửi, PNG 0,27 MB giữ nguyên. Linux không có .NET SDK: phần C# kiểm trên CI Windows: run 49446802042 @7c8644a xanh (lõi 437/437, UI 36/36, build cả 3 bản, bộ cài); run 49446146296 trước đó hỏng 1 UI test (ảnh nhiễu bị thu nhỏ nên PNG dưới 7 MB), đã sửa test. | Đạt (Linux + CI Windows) |
| 2026-12-13 | Thư mục làm việc, đọc PDF trên .NET Framework 4.8 (AutoCAD 2022–2024): bước CI mới chạy `plugin/ClaudeCAD.Net48Probe` (net48, không binding redirect, không tham chiếu plugin lúc build) nạp `Contents\ClaudeCAD.Plugin.dll` của bundle bằng `Assembly.LoadFrom` (như AutoCAD nạp plugin), gọi `PdfText.Read` và `FolderReader.Read` (đường `folder_read`): PDF có chữ ra đúng trang 1 / trang 2, `page=2` chỉ trang 2, PDF scan báo chưa đọc được. CI run 49092578787 @42a76ad: **PASS**; mọi DLL PdfPig dùng nạp từ `Contents\` (không từ GAC). DLL net48 đi kèm (assembly / file): `UglyToad.PdfPig`, `.Core`, `.DocumentLayoutAnalysis`, `.Fonts`, `.Package`, `.Tokenization`, `.Tokens` 0.1.16.0; `System.Memory` 4.0.2.0 / 4.600.24.56208; `System.Buffers` 4.0.4.0 / 4.600.24.56208; `System.Numerics.Vectors` 4.1.5.0 / 4.600.24.56208; `System.Runtime.CompilerServices.Unsafe` 6.0.1.0 / 6.100.24.56208; `Microsoft.Bcl.HashCode` 6.0.0.0 / 6.0.24.56208. Tham chiếu giữa các DLL khớp đúng phiên bản, không cần binding redirect. **Chưa chứng minh được** (phải thử trên AutoCAD 2022 thật): AutoCAD có nạp sẵn `System.Memory` / `System.Buffers` / `Unsafe` / `Vectors` phiên bản khác vào tiến trình trước plugin không, và `acad.exe.config` có binding redirect nào cho chúng không. Trường hợp đó .NET Framework có thể dùng bản AutoCAD đã nạp; lệch phiên bản thì đọc PDF báo lỗi (phần khác của plugin không ảnh hưởng vì PdfPig chỉ nạp khi đọc PDF). | Đạt (CI Windows net48) |
| 2026-12-13 | Thư mục làm việc, bổ sung đọc ảnh: `folder_read` trả ảnh (png / jpg / bmp / gif / tif) thu nhỏ / nén bằng `ImageAttachment` (cạnh dài ≤ 1568 px) qua đường ảnh có sẵn của `capture_view` (base64 trong kết quả JSON → khối ảnh cho Claude, không vào chữ); tối đa 5 ảnh mỗi lượt (vẫn trong 30 lần đọc), ảnh cũng giới hạn 20 MB, bị từ chối thì không mở ảnh, ảnh hỏng báo lỗi. `dotnet test plugin/ClaudeCAD.Core.Tests` 419/419, `npm test` 307 đạt, build net48 + net8.0-windows đạt; CI Windows run 49086313555 @6e21b33 xanh (lõi, UI, build cả 3 bản, bộ cài). | Đạt (Linux + CI Windows) |
| 2026-12-13 | Thư mục làm việc (nhánh `claude/thu-muc-lam-viec`): lõi đọc file `FolderReader` (chặn `..`, đường dẫn tuyệt đối / UNC, symlink ra ngoài; danh sách chặn thư mục hệ thống / người dùng / plugin; bỏ file ẩn, `.env`, khóa; > 20 MB; tối đa 300 file / 5 cấp; txt UTF-8 / BOM / UTF-16 / 1258; docx dài hơn giới hạn skill; xlsx nhiều sheet theo tên / số; PDF có chữ theo trang, PDF scan báo chưa đọc được; tìm chữ; đọc không đổi file nào), cổng `FolderGate` (mặc định tắt), `FolderTools` (từ chối khi cổng tắt kể cả giữa chừng / chưa có thư mục, nhãn dữ liệu, 30 lần mỗi lượt), lưu thư mục theo đoạn chat: `dotnet test plugin/ClaudeCAD.Core.Tests` 415/415. Trợ lý: tool thư mục chỉ có khi đoạn chat có thư mục, chỉ đọc, nạp qua ToolSearch, đổi thư mục thì khởi động lại cùng hội thoại: `npm test` đạt. Build plugin net48 + net8.0-windows trên Linux đạt. CI Windows (run 49084870791, @b61e2ed): lõi 416/416, test UI 32/32 (có nút 📁 ẩn khi tắt / chip), build cả net48 / net8 / net10, bộ cài có `UglyToad.PdfPig*.dll` trong `Contents`, `Contents\2025`, `Contents\2027`. CI trên Windows bắt thêm lỗi chọn được cả ổ đĩa (`D:\` bị cắt thành `D:`), đã sửa. Chưa thử trên AutoCAD thật (phần R của checklist). | Đạt (Linux + CI Windows) |
| 2026-12-13 | Công tắc "Thư mục làm việc" (nhánh `claude/device-management`, hạng mục E + F của `docs/ke-hoach-thu-muc-lam-viec.md`): máy chủ — trang riêng, mặc định tắt, dòng `CCF1` có chữ ký chỉ khi `fd=1`, máy không Active luôn `0`, ghi Nhật ký, `kiemTra` thử; plugin — `FolderSwitchLogic` (chữ ký, mã máy, dòng cũ bị từ chối, `0`/`1`, tối đa 7 ngày, ngày tương lai) + `Activation.ApplyFolder` → `FolderGate.Set`, kiểm lại mỗi phút. `dotnet test` lõi 370/370 (trong đó `FolderSwitchTests` 4 test mới), `npm test` 311 đạt / 0 lỗi / 3 bỏ qua có sẵn (+9 test VM); build net48 + net8; **CI Windows** `release: false` xanh ở `1254a51` (run 49083760458) | ✅ |
| 2026-12-07 | Kiểm tra cập nhật ngay (nhánh `claude/device-management`, `docs/ke-hoach-kiem-tra-cap-nhat.md`): công cụ `check_updates` (chạy ngoài luồng chính AutoCAD, chờ tối đa ~26 giây < 30 giây của công cụ), ⚙ ▸ ⟳ Kiểm tra cập nhật, tối đa 1 lần / phút; câu trả lời từ `NoticeLogic.Describe` đúng như thẻ (`Không báo` không lộ số bản, không bao giờ có link). `dotnet test` lõi 351/351 (+4), `npm test` 261/261 (+1: công cụ chỉ đọc, không tham số, mô tả ≤ 300 ký tự); build net48 + net8; **CI Windows** `release: false` xanh ở `b097379` (run 47738831830) | ✅ |
| 2026-12-04 | Máy chủ kích hoạt **thật** sau khi chủ plugin dán `Code.gs` @7a4bae4 (công thức theo ngôn ngữ bảng tính) + `kiemTra` + Phiên bản mới (gọi từ cloud): `ping` → `ready: true`; `status` máy thử `CC-1234-5678-9ABC` với `nt=1&tm=1` → CCS1 `active`, CCN1, CCT1 đều có chữ ký khớp; `latest.json` trên GitHub = 0.9.13 | ✅ |
| 2026-12-04 | Công thức theo ngôn ngữ bảng tính (nhánh `claude/device-management`): bảng tính ngôn ngữ Việt Nam đọc công thức với `;` / `\` nên các ô Tổng quan máy chủ ghi kiểu `,` báo `#ERROR!`. Máy chủ dò dấu bằng một công thức thử ở Tổng quan Z1 (`formulaSep`, `caiDat` dò lại), đổi mọi công thức Tổng quan / Còn lại / tô màu qua `fx` (giữ nguyên chữ trong `"…"` và tên trang `'…'`), viết lại ô Còn lại đang lỗi; `kiemTra` dừng nếu ô Tổng quan lỗi và ghi B4 + lần đọc `latest.json` gần nhất. `npm test` 260/260 (thêm 5 test VM: vi_VN không ô nào lỗi, en_US giữ nguyên, `fx`, sửa ô cũ + đổi ngôn ngữ, `kiemTra` báo lỗi / ghi B4) | ✅ |
| 2026-12-02 | Máy chủ kích hoạt **thật** sau khi chủ plugin dán `Code.gs` bản kênh thử + sửa Disabled (main @528f356) và tạo Phiên bản mới (gọi từ cloud): `ping` → `ready: true`; `status` máy thử `CC-1234-5678-9ABC` với `nt=1&tm=1` → CCS1 `active`, CCN1, CCT1 (`0` ngày) đều có chữ ký khớp; `latest.json` trên GitHub = 0.9.12. Chủ plugin gửi ảnh ô B1 trang Phiên bản đúng câu của bản mới (kiemTra đã chạy code mới) và xác nhận ô Tổng quan B4 = 0.9.12. Xử lý dòng trùng chưa thử (không có dòng trùng thật) | ✅ |
| 2026-12-02 | Kênh thử phía máy chủ (nhánh `claude/device-management`): "Bản mới nhất" (Tổng quan B4) lấy từ `releases/latest/download/latest.json`, không lấy bản cao nhất của feed; không đọc được thì giữ B4 cũ; trang Phiên bản ghi "bản thử" cho bản cao hơn bản mới nhất, giữ ghi chú của chủ plugin theo bản; dưới bản tối thiểu không bao giờ tự nhắc lên bản thử. `npm test` 238/238 (thêm 3 test) | ✅ |
| 2026-12-02 | Rà lỗi "đổi Disabled vẫn dùng được" (nhánh `claude/device-management`): mọi đường gửi tin / macro / gửi lại / khởi động trợ lý đều qua `RequireActivation`; mọi bản phát hành ≥ 0.9.5 có link máy chủ. Sửa: máy chủ — mã máy nhiều dòng thì dòng Disabled thắng (`machineStatus`); plugin — đang dùng thì hỏi lại khi lần trước quá 15 phút, từ chối mã miễn kiểm tra cũ hơn trạng thái mới nhất, ghi lần kiểm tra gần nhất (⚙ + `status-check.txt` + log). `npm test` 235/235 (thêm test dòng trùng), `dotnet test` lõi 347/347 (+2); build net48 + net8; **CI Windows** `release: false` xanh ở `c1468f4` | ✅ |
| 2026-12-02 | Máy chủ kích hoạt **thật** sau khi chủ plugin dán `Code.gs` bản có thời hạn + `kiemTra` + Phiên bản mới (gọi từ cloud): `ping` → `ready: true`; `status` máy thử `CC-1234-5678-9ABC` với `nt=1&tm=1` → CCS1 `active`, CCN1 và **CCT1** (`0` ngày, `-` = vĩnh viễn) đều có chữ ký khớp khóa công khai của plugin; không gửi `nt` / `tm` (plugin cũ) → chỉ trạng thái + giấy phép; `uninstall` máy lạ → `noted: false` | ✅ |
| 2026-12-01 | Thời hạn sử dụng (nhánh `claude/device-management`): `npm test` 234/234 (thêm 6 test Apps Script: chọn mốc → Ngày bắt đầu / Hết hạn dạng chữ + công thức Còn lại, CCT1 có chữ ký chỉ khi `tm=1`, quá hạn → `expired` không giấy phép / thông báo, ghi Nhật ký một lần, key đúng không mở, chọn lại = gia hạn, ngày gõ tay / kiểu ngày được viết lại dạng chữ, Vĩnh viễn / trống xóa sạch, dán nhiều dòng, Disabled giữ Disabled, tô màu / Tổng quan / email tuần); `dotnet test` lõi 345/345 (thêm `TermTests` 6: chữ ký, máy khác, phát lại, CCS1 / CCN1 không thay được, số ngày / ngày hỏng, hết hạn đúng phút, đếm ngày làm tròn lên, mốc 15/7/3/1 theo độ dài, mỗi mốc một lần + máy tắt lâu chỉ một thẻ, gia hạn tính lại mốc); build plugin net48 + net8.0-windows; **CI Windows** `release: false` xanh ở `3cf4e31` (net48 / net8 / net10, bộ cài, UI test) | ✅ |
| 2026-12-07 | Nút "Nén ngay" khi hội thoại > 600k token (nhánh `claude/tu-kiem-tra`): `npm test` 292/295, 3 bỏ qua có sẵn (thêm `compact.test.ts` 4: kích thước hội thoại lấy từ request cuối, `/compact` gửi ẩn và không stream bản tóm tắt, từ chối khi đang chạy lượt / chưa có hội thoại, báo lỗi khi nén hỏng, lệnh `compact` trong giao thức); `dotnet test` lõi 360/360 (thêm `CompactAdviceTests` 5: ngưỡng 600k, một lần mỗi lần vượt, không hiện khi đang chạy lượt, hiện lại sau khi nén / mở lại đoạn chat, lưu `context_tokens` trong file chat); UI test `CompactCardOffersOnceAndLocksInputWhileCompacting`; build net48 + net8 + net10 ✅; CI Windows run 47821984369 xanh | ✅ |
| 2026-12-07 | Giảm token đợt 4a (nhánh `claude/tu-kiem-tra`): `npm test` 288/291, 3 bỏ qua có sẵn của skill chỉ đọc (thêm `tokenRound4.test.ts` 5: `title` cố định, `promptSuggestions` tắt mà vẫn yêu cầu `suggest_next_steps`, `edit_text` nhận `handles`, đếm xác nhận bằng batch, ngắn hơn batch ≥ 4 lần; `v06.test.ts` khẳng định gợi ý SDK đã tắt); `dotnet test` lõi 355/355; build net48 + net8 + net10 ✅; `npm run measure-turns`: request phụ SDK 38 → 0, chat 12 lượt −26%, sửa 180 chữ −31%; CI Windows run 47819532614 xanh | ✅ |
| 2026-12-02 | Giảm token P3, hoãn nạp tool ít dùng (nhánh `claude/tu-kiem-tra`, từ `main` @56de15a): `npm test` 262/262 (thêm `toolSearch.test.ts` 6: bộ lõi 31 tool có thật và đúng các tool luôn nạp, hook / thẻ / batch / đọc bản vẽ nằm trong lõi, lõi < 40 000 ký tự và ≥ 70 tool hoãn nạp, biến môi trường, system prompt, tool skill mẫu nhắc đều có; `session.test.ts` +1: dòng log `usage` có cache và số lần ToolSearch, cấu hình phiên có ToolSearch); `dotnet test` lõi 347/347; build net48 + net8 + net10 ✅; API giả theo kịch bản: nạp bằng `ToolSearch` → `tool_reference`, phần tool luôn gửi và system prompt không đổi qua các request; `npm run measure-prompt`: phần cố định mỗi request 107 596 → 52 528 ký tự (~29,4k → ~14,4k token; −67% so với 0.9.12); CI Windows run 46927393655 (`release: false`) xanh | ✅ |
| 2026-12-02 | Giảm token P1 (nhánh `claude/tu-kiem-tra`, từ `main` @1c0a93b): `npm test` 238/238 (thêm `promptSize.test.ts` 4: tham số chung vẫn nhận đủ, điểm / màu / lineweight / handle sai vẫn bị từ chối, schema phần lặp gọn, system prompt có mục quy ước; ngưỡng danh sách tool 135 000 → 100 000, đang 81 432); `dotnet test` lõi 345/345; build net48 + net8 + net10 ✅; `npm run measure-prompt`: phần cố định mỗi request 160 149 → 107 596 ký tự (~43,8k → ~29,4k token, −33%); CI Windows run 46845303672 (`release: false`) xanh | ✅ |
| 2026-12-01 | Thông số người dùng xác nhận thắng bảng skill (nhánh `claude/tu-kiem-tra`, gộp `claude/nghien-cuu-skill` @358bc07): `dotnet test` lõi 339/339 (thêm `StandardOverridesTests` 16: cỡ chữ tên phòng 5 mm hết báo `TEXT_HEIGHT` mà các dòng khác vẫn giữ, nhãn "ghi chú" đổi chiều cao mặc định, chữ dim 3 mm hết báo `DIM_STYLE`, layer người dùng nêu tên vào bảng + đổi màu giữ nét / lineweight, skill không có bảng thì không thêm luật, giá trị sau thay giá trị trước + lưu / đọc lại file chat, 10 giá trị sai bị từ chối); `npm test` 228/228 (thêm `chatStandard.test.ts` 6: schema, ví dụ trong 3 skill mẫu gọi được, không tính là sửa bản vẽ cho hook tự kiểm, dòng thao tác, system prompt mục 10 có ngoại lệ); danh sách tool 103 tool, 134 468 ký tự; build net48 + net8 + net10 ✅; CI Windows run 46603119540 (`release: false`) xanh | ✅ |
| 2026-11-30 | Sửa thẻ Tải về (nhánh `claude/device-management` @`cc05160`, đã gộp `main`): `dotnet test` lõi 323/323 (thêm bản chưa phát hành → bỏ nút, mất mạng → giữ nút); `npm test` 222/222; **CI Windows** `release: false` xanh (build net48 / net8 / net10, bộ cài, UI test) | ✅ |
| 2026-11-30 | Máy chủ kích hoạt **thật**, sau khi chủ plugin dán `Code.gs` bản 2 + thêm quyền `script.scriptapp` + chạy `kiemTra` / `batEmailHangTuan` + Phiên bản mới (gọi từ cloud): `ping` → `ready: true`; `status` máy thử `CC-1234-5678-9ABC` có `nt=1` → dòng CCS1 `active` chữ ký khớp khóa công khai của plugin, kèm dòng **CCN1** chữ ký khớp, nội dung `{"v":1,"mode":"","pin":null,"update":null,"message":null}`; `uninstall` mã máy không có trong bảng → `noted: false` (không ghi gì) | ✅ |
| 2026-11-29 | Quản lý thiết bị bản 2 (nhánh `claude/device-management`): `npm test` 208/208 (thêm 10 test Apps Script giả lập: bảng 9 cột cũ được thêm cột mới + đổi chữ ngày thành ngày thật + tô màu không trùng, tìm cột theo tiêu đề / mất cột → lỗi + 1 email, mất trang → lỗi không tạo trang trống, CCN1 có chữ ký: kiểu thông báo, bản chọn, `pin`, tin nhắn 1 lần + Nhật ký, dưới bản tối thiểu, gộp danh sách phiên bản từ GitHub, gỡ cài đặt, onEdit, giữ 5.000 dòng nhật ký, email tuần + trình kích hoạt không trùng); `dotnet test` lõi 287/287 (thêm `NoticeTests` 9: chữ ký, máy khác, phát lại, dòng CCS1/CCP1 không thay được, link tải chỉ ghép từ số phiên bản, ký tự điều khiển / đảo chiều bị bỏ, bảng Kiểu thông báo × bản chọn / bản mới nhất, dưới bản tối thiểu với Không báo); build plugin net48 + net8.0-windows; **CI Windows** `release: false` xanh ở `a50617e` (build net48 / net8 / net10, bộ cài, UI test) | ✅ |
| 2026-11-29 | Tool 2D đợt 4: `verify_drawing` 16 mã (`OVERLAP`, `NONZERO_Z`); `dotnet test` lõi 313/313 (3 test mới); `npm test` 211/211 (`skills.test.ts` kiểm cả tên tool mới trong skill); build net48 + net8 + net10 ✅; CI Windows run 46292458914 xanh; phát hành trong v0.9.9 | ✅ |
| 2026-11-29 | Tool 2D đợt 3: `dotnet test` lõi 310/310 (thêm `ImportRulesTests` 9: CSV có tiêu đề và dấu phẩy thập phân, đổi trục VN-2000 + ×1000 + trừ gốc, không tiêu đề + tên trong ngoặc kép, số có dấu phẩy hàng nghìn, .xlsx sheet đầu + shared strings + ô trống, từ chối .xls, divide / measure, thứ tự đánh số, tâm phòng); `npm test` 211/211; danh sách tool 102 tool, 133 166 ký tự; build net48 + net8 + net10 ✅. Đợt 1: CI Windows run 46290158181 xanh | ✅ |
| 2026-11-29 | Tool 2D đợt 2: `dotnet test` lõi 301/301 (thêm `WallGridRulesTests` 10: tường thẳng / góc L vát / phòng kín 2 vòng / căn trái phải / nối tuyến đầu-đầu / 4 tuyến thành phòng kín / chữ T không nối / ghép đoạn thành vòng / nhãn trục bỏ I, O / vị trí bong bóng); `npm test` 207/207; build net48 + net8 + net10 ✅ | ✅ |
| 2026-11-29 | Tool 2D đợt 1 (nhánh `claude/tu-kiem-tra`): `dotnet test` lõi 291/291 (thêm `EditRulesTests`: align 1 / 2 cặp điểm, lengthen 3 chế độ, stretch trong cửa sổ, overkill trùng / dài 0 / gộp trùng phương / để nguyên nối đầu và khác layer); `npm test` 205/205 (thêm `tools2d.test.ts`: schema từng kind, bộ lọc block / chữ, undo turns, cổng xác nhận, ngưỡng kích thước danh sách tool 135 000 ký tự); build net48 + net8 + net10 ✅ | ✅ |
| 2026-11-22 | Tự kiểm đợt 2 (nhánh `claude/tu-kiem-tra`): `dotnet test` lõi 236/236 (thêm `SnapRulesTests` 15: 7 kiểu bắt điểm, near / offset / from, điểm mơ hồ, không có giao điểm, ghi lại `[x, y]` cho macro; `DrawingStandardTests` 23: đọc bảng của 3 skill mẫu, bảng sai định dạng báo theo dòng, 4 mã mới, từ chối layer, "layer 0" khi người dùng nêu tên, cảnh báo skill; bỏ 1 test của `ignore` đã gỡ); `npm test` 172/172 (thêm `snap.test.ts`; `skills.test.ts` kiểm bắt điểm, mục kiểm tra, định dạng bảng layer); build net48 + net8 + net10 ✅; CI Windows run 45009114005 (`release: false`) xanh cả UI test và bộ cài thử | ✅ |
| 2026-11-22 | Tự kiểm trước khi báo xong (nhánh `claude/tu-kiem-tra`): `dotnet test` lõi 199/199 (thêm `VerifyRulesTests` 35 test: khe hở góc / thân nét và tự nối, ngưỡng 10 mm, dung sai 0,01 mm, nét thừa, polyline chưa đóng và tự đóng, dài 0, trùng (đảo chiều, dời điểm đầu), cung cửa chạm / không chạm, layer 0, chữ đè (cả chữ xoay), đối tượng lạc, `expect`, bỏ qua mã, giới hạn 30 lỗi, sửa không chồng nhau, lưu thẻ vào lịch sử chat); `npm test` 156/156 (thêm `selfCheck.test.ts`: hook Stop chặn / cho qua, 2 vòng sửa, 2 lần nhắc, Dừng, schema tool, mã lỗi khớp C#); build net48 + net8 + net10 ✅; UI test `SelfCheckCardShowsCleanAndOpenIssues` đạt trên CI Windows (run 45002618380, `release: false`, bộ cài thử build được) | ✅ |
| 2026-11-11 | Tự kiểm tra mở rộng (nhánh `claude/test-checklist`): luật ✓ / ✗ tách ra `Core/SelfTestRules.cs` — `dotnet test` lõi 160/160 (thêm nhóm `SelfTestRulesTests`: bản build theo đời AutoCAD R24.1–R26.0, DLL sai bản / sai thư mục, tương phản chữ, theme không đọc được, thu gọn mất tin, hàng chờ kẹt, skill hỏng, bản vẽ bị đổi handle / số đối tượng / DBMOD); build `-f net48` và `-f net8.0-windows` riêng, 0 warning; UI test mới `SelfTestProbeTests` (3 test) chỉ chạy trên Windows CI | ✅ |
| 2026-11-05 | `npm run build` sidecar | ✅ |
| 2026-11-05 | `npm test` — 32 test: protocol (encode/decode, UTF-8 cắt giữa chunk, CRLF, BOM, dòng quá dài), ToolRpc (tương quan id, timeout, response muộn, mất kết nối, failAll), tích hợp qua socket thật (echo tool, lỗi plugin, timeout, đứt pipe, dòng hỏng, tiến trình sidecar thật nối pipe rồi tự thoát), AgentSession với query giả (stream text, nhiều lượt, cancel, new session, process chết, lỗi đăng nhập, skill plugin) | ✅ 32/32 |
| 2026-11-05 | `dotnet build` plugin net48 với reference AutoCAD.NET 24.1.51000 | ✅ 0 warning |
| 2026-11-05 | `dotnet test plugin/ClaudeCAD.Core.Tests` — JsonCodec, Params | ✅ 16/16 |
| 2026-11-05 | Phase 1b: `npm test` 38/38 (thêm: danh mục tool TS khớp handler C#, mọi schema chuyển được sang JSON Schema, schema nhận ví dụ spec, giới hạn 500 call/batch) | ✅ |
| 2026-11-06 | v0.9.0 tối ưu + review: `dotnet test` 102/102 (gom macro theo lô, chỉ ánh xạ tham số handle, bỏ bước dùng đối tượng chưa tạo lại, mẫu lệnh không che mẫu có sẵn, file mẫu hỏng); `npm test` 95/95 (`turn_id`, mô tả skill trong ngoặc kép); build net48 + net8 ✅ | ✅ |
| 2026-11-06 | v0.8.0 chọn layer: `dotnet test` 98/98 (đếm theo layer, lọc theo layer bỏ tick, tìm layer, lịch sử giữ layer đã chọn); `npm test` 93/93 (`attachments.layers`, `selection.layers`, câu dặn Claude phân biệt thuộc tính layer / đối tượng); build net48 + net8 ✅ | ✅ |
| 2026-11-10 | v0.9.4 sửa sau rà soát (30 mục): `dotnet test` lõi 115/115 (macro handle1/handle2, log không lẫn chat, che thêm token); `npm test` 114/114 (cổng xác nhận câu ngắn + cộng dồn cả lượt, kết quả lượt cũ sau Dừng, `success`+`is_error`, gợi ý trùng, chuyển bản vẽ giữa lượt, Read chỉ trong thư mục skill, dữ liệu bản vẽ trong ngoặc kép, tin quá dài bỏ qua tới dòng sau, thời gian chờ theo lệnh, Apps Script giới hạn 10 email/giờ); build net48 + net8 ✅ | ✅ |
| 2026-11-10 | v0.9.4 quản lý thiết bị: `dotnet test` lõi 118/118 (VerifyStatus: chữ ký, máy khác, quá 7 ngày, ngày tương lai, mã offline; khóa thật ký được trạng thái); `npm test` 119/119 (Apps Script với giả lập Google Sheet: dòng Chờ duyệt, Active cấp giấy phép không cần key, Disabled chặn key + email, Lần cuối dùng / Phiên bản, `kiemTra`); build net48 + net8 ✅; CI Windows ✅ | ✅ |
| 2026-11-10 | Máy chủ kích hoạt **thật** của chủ plugin (gọi từ cloud): `ping` ✅; `request` mã máy thử `CC-7E57-0000-0001` → `sent: true`; key bịa → từ chối; `status` → `pending`, chữ ký khớp khóa công khai trong plugin ✅; chủ plugin nhận email + thấy dòng Chờ duyệt ✅; đổi ô thành `Active` → `status` trả `active` **kèm giấy phép** (không cần key), cả hai chữ ký hợp lệ ✅ | ✅ |
| 2026-11-10 | Máy chủ thật, **bản 3** (chặn công thức, trần 40 email/ngày, kiểm trùng trong khóa): `ping` ✅; máy thử `CC-7E57-0000-0002` tên `=THU-CONG-THUC` → `sent: true` (bộ đếm ngày PropertiesService chạy, không lỗi quyền), chủ plugin thấy ô Thiết bị hiện đúng chữ `=THU-CONG-THUC` (không chạy như công thức) ✅; `status` → `pending`, chữ ký hợp lệ ✅; máy thử cũ vẫn `active` + giấy phép ✅. Đã xóa 3 dòng máy thử | ✅ |
| 2026-11-11 | **Đổi cặp khóa kích hoạt** (trước khi phát hành, chủ plugin chọn): cặp RSA + SECRET mới tạo bằng lệnh kín, không có trong nhật ký phiên (đã kiểm: 0 lần), bản sao trên cloud đã xóa an toàn. Máy chủ thật sau khi dán Code.gs mới + Phiên bản mới: `ping` ✅; `request` máy thử `CC-7E57-0000-0004` → email ✅; key bịa bị từ chối ✅; `status` → chữ ký khớp `LicenseLogic.PublicModulus` mới ✅ (khóa cũ không còn khớp); key thử của `kiemTra` kích hoạt được máy thử, giấy phép ký bằng khóa mới ✅. CI Windows ✅ | ✅ |
| 2026-11-09 | v0.9.4 khóa key: `dotnet test` lõi 112/112 (mã máy khớp công thức bộ cài, chuẩn hóa key, chữ ký giấy phép: đúng máy / máy khác / sửa ngày / sửa chữ ký, khóa công khai nhúng khớp khóa của máy chủ); `npm test` 100/100 (Apps Script chạy trong VM: email cho chủ plugin có tên máy + key, chống gửi trùng 30 phút, key đúng → giấy phép ký đúng, key sai / máy khác bị từ chối, mã offline); build plugin net48 + net8 ✅ | ✅ |
| 2026-11-06 | v0.7.0 sửa tay + phiên bản: `dotnet test` 96/96 (biên bản nén/đọc lại, mã kiểm tra bỏ nhiễu số thực và "-0", so đầy đủ / bản vẽ lớn theo layer, báo cáo sửa tay giới hạn 300 mã, phiên bản 30 phút + giữ 10 bản); `npm test` 91/91 (`manual_changes` lọc mã sai, câu dặn Claude đọc lại); build net48 + net8 (Wblock/SaveAs, mở DWG chỉ xem, CloseAndDiscard) ✅ | ✅ |
| 2026-11-06 | v0.6.0 tiện ích khung chat: `dotnet test` lõi 88/88 (macro ghi/ánh xạ handle/lưu, bảng thay đổi, `@`, ghi chú dự án, mẫu lệnh, cài đặt mới, lịch sử giữ Chỉ xem + ghi chú + thay đổi); `npm test` 89/89 (ảnh `capture_view` thành khối image MCP, thẻ kế hoạch, gợi ý, bản nháp skill, ngữ cảnh mới, `promptSuggestions`); build plugin net48 + net8 (API GraphicsSystem off-screen, PreTranslateMessage) ✅ | ✅ |
| 2026-11-06 | v0.5.0 skill trên khung chat: `dotnet test` lõi 68/68 (SkillStore: nhập .md, tên từ file, file thiếu description, trùng tên, chọn lại file đã có, thư mục SKILL.md kèm file tham khảo, bật/tắt, xóa, `skills.json`); `npm test` 75/75 (chỉ nạp skill đang bật, reload_skills giữ ngữ cảnh) | ✅ |
| 2026-11-05 | v0.4.0 khung chat 20 tính năng: `npm test` 70/70 (nội dung tin nhắn, giao thức mới, model/effort, chuyển phiên + khôi phục lỗi, usage, rate limit, thẻ xác nhận); `dotnet test` lõi 56/56 (markdown, lịch sử, cài đặt, mẫu lệnh, bảng Excel); build plugin net48 + net8 0 warning | ✅ |
| 2026-11-05 | **CI GitHub Actions `windows-latest`** (run 3–5, commit 3b87661): `npm ci` + `npm test` 58/58 với **named pipe Windows thật** (gồm tiến trình sidecar nối pipe), `dotnet test` lõi, build plugin net48 + net8.0-windows, make-bundle (node_modules win32-x64) + zip + latest.json, Inno Setup → `ClaudeCAD-Setup-0.3.0.exe`, upload artifact | ✅ |
| 2026-11-05 | Phase 3: `npm test` 58/58 (thêm: phiên bản thống nhất 4 nơi, manifest đúng dll theo series); `dotnet test` 43/43 (thêm UpdateLogic); build **net48 + net8.0-windows** (AutoCAD.NET 24.1.51000 và 25.0.1) 0 warning; `make-bundle --zip` tạo bundle 2 dll + zip + latest.json | ✅ |
| 2026-11-05 | Phase 2: 89 tool; `npm test` 56/56 (danh mục khớp handler C#); `dotnet test` 35/35 (thêm ExtensionTarget); build plugin 0 warning | ✅ |
| 2026-11-05 | Phase 1e: `npm test` 56/56 (thêm: 3 skill đúng chuẩn Agent Skills, có "Quy trình chuẩn bị", chỉ nhắc tool có thật, JSON ví dụ hợp lệ; system prompt đủ 10 quy tắc) | ✅ |
| 2026-11-05 | Phase 1e: **Agent SDK thật** trên Linux với plugin giả: init chỉ có `Read`, `Skill` + 72 tool `mcp__claudecad__*`, MCP server `claudecad` connected, `permissionMode: dontAsk`, 3 skill nạp qua plugin `claudecad-skills`; Claude gọi `ping` và stream tiếng Việt, `turn_end` đúng | ✅ |
| 2026-11-05 | Dry run kịch bản 2 (bản vẽ giả lập): Claude gọi get_drawing_info → list_layers → list_styles → **một** batch 30 call (tạo layer/style theo skill, tường, cửa, dim 4 phía, text) → zoom_extents; layer A-WALL/A-DOOR/A-DIM/A-TEXT; chữ 350/250 đúng skill | ✅ (mô phỏng) |
| 2026-11-05 | Dry run kịch bản 4: "Xóa toàn bộ đối tượng trên layer A-TEMP" → count_entities, báo 30 đối tượng, hỏi xác nhận, dừng lượt; "đồng ý" → list_entities + erase_entities | ✅ (mô phỏng) |
| 2026-11-05 | `node bundle/make-bundle.mjs` trên Linux → bundle có dll, agent + node_modules win32-x64 (gồm `claude-agent-sdk-win32-x64`), skills, PackageContents.xml hợp lệ | ✅ |
| 2026-11-05 | Phase 1d: 72 tool; `npm test` 42/42 (danh mục 72 tool khớp handler C#, schema hợp lệ); `dotnet build` plugin 0 warning | ✅ |
| 2026-11-05 | Phase 1c: `npm test` 42/42 (thêm chốt xác nhận: đếm đối tượng bị ảnh hưởng kể cả trong batch, nhận diện câu xác nhận/từ chối tiếng Việt); `dotnet test` 34/34 (thêm giao điểm, fillet, chamfer); build plugin | ✅ |
| 2026-11-05 | Phase 1b: `dotnet test` 29/29 (thêm Geometry: hình chữ nhật, đa giác, cung 3 điểm, revcloud, lineweight, hướng) ; `dotnet build` plugin | ✅ |

## 21/12/2026: đổi cách gọi phía AI trong khung chat thành "CAD" (nhánh `claude/thu-muc-lam-viec`)

Chủ dự án yêu cầu (qua luồng chính): chữ hiển thị gọi AI là "CAD" thay cho "Claude".
- Đổi 93 chỗ trong chuỗi hiển thị (plugin 89, trợ lý 4 + câu dặn AI). Câu dặn AI: tự gọi mình là "CAD", khi được hỏi thẳng
  chạy trên nền gì thì trả lời thật là Claude của Anthropic.
- Cố ý giữ 60 chỗ: tài khoản / đăng nhập / đăng xuất Claude, gói Claude Pro / Max, hạn mức và giới hạn sử dụng Claude, máy
  chủ / phiên / tiến trình Claude, lỗi từ dịch vụ, "Claude login", câu báo dữ liệu thư mục "được gửi tới Claude" (đúng sự
  thật về nơi dữ liệu đi). Giữ tên sản phẩm ClaudeCAD, Claude Code, claude.ai, tên lệnh, namespace, log. Không đổi chữ
  trong lịch sử chat đã lưu.
- Test chặn lùi `agent/test/aiName.test.ts`: dò mọi chuỗi trong `plugin/ClaudeCAD.Plugin` và `agent/src` (trừ `dev/`).
- Sửa test theo chữ mới: FileAttachmentsTests, CompactAdviceTests, FileAttachUiTests, PaletteUiTests (chữ mẫu).
- Tài liệu: hướng dẫn sử dụng (thêm câu giải thích "CAD chạy trên Claude"), checklist, bo-cai/README, ux-autocad.
- Linux: lõi 575/575; trợ lý 377 test, 365 pass, 0 fail, 12 skipped; build net48 + net8.0-windows 0 lỗi. CI chạy chung
  với FB-2 (một lần).

## 21/12/2026: FB-1 / FB-2 khung chat gọn (nhánh `claude/thu-muc-lam-viec`)

- Dưới: gợi ý bước tiếp một hàng ngang, chip (đối tượng chọn, layer, 📁, 🔍, 📏, ảnh, file) một hàng ngang, cuộn ngang
  bằng ‹ › (chỉ hiện khi còn bị che), lăn chuột, cảm ứng; chữ gợi ý cắt "…" ở 220 px, tooltip đủ câu.
- Thanh 📏 quy tắc ở đầu khung chat thành chip 📏 có menu (bật / sửa / đổi / kiểm tra).
- Trên: trạng thái một dòng (tooltip kèm "Lượt vừa rồi"), thanh công cụ một hàng cuộn được, nút Chỉ xem còn 🔓.
- Dòng mờ "Đang dùng: skill · quy tắc" ở đầu vùng chat, rê chuột hiện rõ đủ danh sách.
- Linux: build net48 + net8.0-windows + UI test 0 lỗi (UI test chỉ chạy trên Windows CI). Thử thật: checklist W.
- CI (repo truongbk/agent-to-autocad-ci, run 50800155300, commit 7fe6868, gồm cả đổi "CAD"): xanh. Lõi 575/575; UI 57/57
  (thêm 6 `LayoutUiTests`); trợ lý 377 test, 365 pass, 0 fail, 12 skipped; build net48 / net8.0-windows / net10.0-windows 0 lỗi.

## 21/12/2026: FB-3 bộ quy tắc (nhánh `claude/thu-muc-lam-viec`)

- Thư mục `Quy tắc ClaudeCAD` (hỏi trước, chỗ duy nhất plugin ghi vào thư mục dự án): bản xem .docx / .pdf / .md mỗi bộ,
  ghi lại khi Lưu, đổi tên thì thay file cũ; báo trùng tên dưới ô tên; menu chip 📏 mở file / thư mục / xuất lại.
- Quy tắc thắng skill (chiều cao chữ, chữ kích thước): chuẩn của lượt và Tự kiểm dùng số quy tắc, có thông báo lệch.
- Gợi ý layer theo bảng chuẩn (skill + bản vẽ gốc); sửa lỗi "cửa"/"của". Thẻ bản vẽ gốc báo lệch bộ quy tắc.
- `CLAUDECHATSELFTEST`: mục bộ quy tắc (lưu, kiểm hành lang mẫu, xuất + đọc lại .docx / .pdf tiếng Việt).
- `docs/spec.md` mục 8b; checklist mục X.
- CI (repo truongbk, run 50805829945, commit 30c4f34): xanh. Lõi 597/597 (PDF tiếng Việt với Arial của Windows qua); UI 59/59;
  trợ lý 378 test, 366 pass, 0 fail, 12 skipped; build 3 target 0 lỗi. Chưa thử trên AutoCAD thật (checklist X).

## 21/12/2026: FB-4 bộ quy tắc lưu trong thư mục dự án

- `<thư mục đầu tiên>\Quy tắc ClaudeCAD\<tên bộ>.quytac.json` + bản xem; dự phòng `%AppData%`; đọc từ mọi thư mục dự án, trùng
  mã lấy bản mới; bộ cũ tự chép sang; lưu đè bản người khác vừa sửa thì hỏi; gắn dự án vào bản vẽ mới không tự áp dụng, chỉ
  ghi chú các bộ đang có.
- Linux: lõi 604/604; build net48 + net8.0-windows 0 lỗi.
- CI (repo truongbk, run 50836505976, commit 90cd305): xanh. Lõi 604/604; UI 59/59; trợ lý 378 test, 366 pass, 0 fail,
  12 skipped; build 3 target 0 lỗi. Chưa thử trên AutoCAD thật (checklist X).

## 21/12/2026: FB-5 mục lục tài liệu + bộ quy tắc từ chat

- Mục lục từ chỉ mục (Chương / Mục / Điều / 3.2.1 / Heading, trang PDF); `folder_outline` cho CAD; khung 🗂 Mục lục trong ô Tìm.
- `propose_rule_set`: CAD đề xuất bộ quy tắc từ chat → plugin kiểm dòng, dò câu gốc + mọi con số trong file (⚠ nếu không thấy)
  → bảng duyệt; chỉ áp dụng khi Lưu.
- Linux: lõi 610/610; trợ lý 378 test, 366 pass, 0 fail, 12 skipped; build net48 + net8.0-windows + UI test 0 lỗi.
- CI (repo truongbk, run 50842630837, commit 5dec6af): xanh. Lõi 610/610; UI 60/60; trợ lý 378 test, 366 pass, 0 fail,
  12 skipped; build 3 target 0 lỗi. Chưa thử trên AutoCAD thật (checklist Y).

## 21/12/2026: bộ cài thử 0.9.16.3 (chỉ artifact CI)

- Nhánh `trial/0.9.16.3` @924f07a (chỉ trên repo CI truongbk): `claude/thu-muc-lam-viec` @f8b4c44 + số 0.9.16.3 + `FolderTrialOn=true`.
- Run 50846225606 xanh: lõi 610/610, UI 60/60, trợ lý 366 pass / 0 fail, PDF net48 PASS, Setup.exe. Artifact `ClaudeCAD-0.9.16.3`
  (~348 MB, hết hạn 21/03/2027), sha256 bundle zip 7188c3caf0d0327aaf37831690d8184090f51de3297dd64aace4d0fdb8742b95.

## 22/12/2026: sửa rủi ro file quy tắc dùng chung (rà code luồng chính)

- Bộ trong thư mục khác bản máy này đã duyệt (băm nội dung) → cần xem lại: không gửi kèm, không kiểm; duyệt qua bảng duyệt.
- Không ghi đè file không phải của bộ (tên trùng → "(2)"). Tài liệu: FB-4 ghi thư mục không hỏi lần đầu.
- Linux: lõi 613/613; build net48 + net8.0-windows + UI test 0 lỗi.
- CI (repo truongbk, run 50972311888, commit 5aa682e): ĐỎ. Lõi 613 pass / 0 fail / 0 skipped; trợ lý 366 pass / 0 fail / 12
  skipped; UI 60 pass / **1 fail** (`RuleChipShowsWhenTheSharedSetNeedsReview`): dòng mờ "Đang dùng" vẫn hiện bộ đang chờ xem
  lại. Các bước sau UI test (dựng plugin 3 target, bộ cài) không chạy. Đã sửa code (`RefreshContextStrip`), build UI test trên
  Linux 0 lỗi; CHƯA chạy lại CI (việc này được giới hạn một lần CI).
- Chạy lại CI (cậu cho phép), run 50973122179 @390baf7: XANH. Lõi 613/613, UI 61/61, trợ lý 366 pass / 0 fail / 12 skipped, PDF net48
  PASS, dựng được bộ cài (không đánh số thử, không phát).

## 22/12/2026: FB-6 thứ tự ưu tiên mới + hỏi trước khi trái quy tắc

- Bộ quy tắc > bản vẽ gốc > câu chat > skill; thẻ hỏi trước khi gửi; `confirm_rule_deviation` khóa lệnh vẽ; câu chung vẫn kèm quy tắc.
- Test đổi kỳ vọng theo yêu cầu mới: `WithProject_…` (skill thắng → bản vẽ gốc thắng), câu ưu tiên trong `ask.test.ts`.
- Linux: lõi 647/647; trợ lý 379 test, 367 pass, 0 fail, 12 skipped; build net48 + net8.0-windows + UI test 0 lỗi.
- CI (repo truongbk, run 50975306703, commit 7596f01): XANH. Lõi 647/647; UI 62/62; trợ lý 379 test, 367 pass, 0 fail, 12 skipped; PDF
  net48 PASS; dựng được bộ cài (không đánh số thử, không phát). Chưa thử trên AutoCAD thật (checklist Z).

## 22/12/2026: bộ cài thử 0.9.16.4 (chỉ artifact CI)

- Nhánh `trial/0.9.16.4` @e3f7414 (chỉ trên repo CI truongbk): `claude/thu-muc-lam-viec` @0571a97 + số 0.9.16.4 + `FolderTrialOn=true`.
- Run 50977002152 xanh: lõi 647/647, UI 62/62, trợ lý 367 pass / 0 fail / 12 skipped, PDF net48 PASS. Artifact `ClaudeCAD-0.9.16.4`
  (~348 MB, hết hạn 22/03/2027). Setup.exe 143169668 byte, SHA-256
  5621CA74BBED9F4D19FE1098D50CAD1D52989E94CA3D87F4C90C6FBEDDE9444D.

## 22/12/2026: FB-7 đợt 1, thêm loại file đọc được

- `DocFormats`, `PptxText`, `RtfText`, `HtmlText`; `DocFormatsTests` mới. Đổi kỳ vọng: `.xlsm` trước bị từ chối, nay đọc được (test cũ chuyển sang `.xlsb`).
- Linux: lõi 686/686; trợ lý 379 test, 367 pass, 0 fail, 12 skipped; build net48 + net8.0-windows + UI test 0 lỗi.
- Mẫu thử là file tự dựng trong test, chưa thử file thật của phần mềm nào, chưa thử trên AutoCAD (checklist AA).
- CI FB-7 (run 51002778382, commit 954ebe5): XANH. Lõi 686/686, UI 62/62, trợ lý 367 pass / 0 fail / 12 skipped.

## 22/12/2026: FB-8 rà soát mọi file

- `FolderReview` (sổ + phát nội dung), `folderReview.ts` (chặn kết thúc lượt), báo cáo do plugin lập. Test mới: `FolderReviewTests`, `folderReview.test.ts`.
- Test đổi: `List_DepthLimit` theo mức mới (12 cấp).
- Linux: lõi 694/694; trợ lý 0 fail / 12 skipped; build net48 + net8.0-windows + UI test 0 lỗi. Chưa thử với AI thật và AutoCAD (checklist AB).

## 22/12/2026: FB-9 cửa sổ lớn, FB-10 popup hỏi

- Test mới: `WindowPlacementTests`, `UserQuestionsTests`, `CardWindowUiTests`, `AskUiTests`, `askUser.test.ts`. `DeviationCardShowsBothSides…` đổi cách lấy nội dung thẻ
  (thẻ có thêm lớp chứa nút ⤢), giữ nguyên các điều kiện kiểm.
- Chưa thử trên AutoCAD thật (checklist AC, AD).
- CI FB-9 + FB-10 (run 51010323798, commit bf153e7): XANH. Lõi 698/698, UI 70/70, trợ lý 393 pass / 0 fail / 12 skipped.

## 22/12/2026: FB-11 mọi chữ là tiếng Việt

- Test mới `ErrorTextTests`, `vietnamese.test.ts`. Đổi kỳ vọng vì câu lỗi đổi ngôn ngữ: `SnapRulesTests` (3 câu), `ask.test.ts`, `session.test.ts` (lỗi API giờ hiện
  tiếng Việt, câu gốc vào log); `aiName.test.ts` cho phép "máy chủ Claude" viết thường.
- CI FB-11 (run 51013306670, commit a49f17d): XANH. Lõi 707/707, UI 70/70, trợ lý 396 pass / 0 fail / 12 skipped.

## 22/12/2026: bộ cài thử 0.9.16.5 (chỉ artifact CI)

- Nhánh `trial/0.9.16.5` @c3f7bcb (chỉ trên repo CI truongbk): `claude/thu-muc-lam-viec` @a49f17d + số 0.9.16.5 + `FolderTrialOn=true`.
- Run 51013524934 xanh: lõi 707/707, UI 70/70, trợ lý 396 pass / 0 fail / 12 skipped, PDF net48 PASS. Artifact `ClaudeCAD-0.9.16.5` (~348 MB, hết hạn
  22/03/2027). Setup.exe 143211619 byte, SHA-256 1CA2764861D1396B2920A9736A956006C26B8D5C0D28C0709AE6D366E8E0DA7D.

## 22/12/2026: FB-12 (lịch sử đi theo bản vẽ), FB-13 (thêm bộ quy tắc từ file)

- CI FB-12 (run 51054760174, commit 35e6c31): XANH. Lõi 714/714, UI 71/71, trợ lý 397 pass / 0 fail / 12 skipped.
- CI FB-13 (run 51056238853, commit 69d628f, gồm cả FB-12): XANH. Lõi 727/727, UI 72/72, trợ lý 397 pass / 0 fail / 12 skipped.
- Test mới `RuleImportTests`, `RuleSetsCard_UseReviewRestore_AndExplainsWhenEmpty`. Đổi kỳ vọng `ProjectRulesTests` theo tên menu mới.
- Chưa thử trên AutoCAD thật: checklist AF, AG.

## 22/12/2026: FB-14 (popup 2 phần), FB-15 đợt 1 (kiểm quy tắc trước khi báo xong), FB-16 (trang không gán máy in)

- CI FB-14 (run 51061059667, commit a129245): XANH. Lõi 727/727, UI 76/76, trợ lý 398 pass / 0 fail / 12 skipped.
- CI FB-15 đợt 1 (run 51063445919, commit 611e512): XANH. Lõi 737/737, UI 77/77, trợ lý 400 pass / 0 fail / 12 skipped.
- CI FB-16 (run 51064714586, commit 08f2a5b, gồm cả hai phần trên): XANH. Lõi 764/764, UI 77/77, trợ lý 401 pass / 0 fail / 12 skipped.
- Đổi kỳ vọng trong `RuleTests` vì yêu cầu mới: bỏ dung sai 0,5 %, bỏ chế độ kiểm nhanh phần vừa vẽ.
- Chưa thử trên AutoCAD thật: checklist AH, AI, AK (cùng AF, AG).

## 22/12/2026: bộ cài thử 0.9.16.6 (chỉ artifact CI)

- Nhánh `trial/0.9.16.6` @c6e1a84 (chỉ trên repo CI truongbk): `claude/thu-muc-lam-viec` @77fa8e2 + số 0.9.16.6 + `FolderTrialOn=true`.
- Run 51067398106 xanh: lõi 764/764, UI 77/77, trợ lý 401 pass / 0 fail / 12 skipped, PDF net48 PASS. Artifact `ClaudeCAD-0.9.16.6` (id 17550109054,
  ~348 MB, hết hạn 22/03/2027). Setup.exe 143288286 byte, SHA-256 A550F5F9776FB892E6CC9D94C386FDB8F19555C28BF53D6B757820489458F50F.

## 23/12/2026: FB-15 đợt 2 (khớp đối tượng với layer / block)

- CI (run 51233613235, commit bf6f27e): XANH. Lõi 769/769, UI 78/78, trợ lý 402 pass / 0 fail / 12 skipped. Chưa thử trên AutoCAD thật: checklist AL.

## 23/12/2026: FB-18 (rà soát tự đọc tiếp), FB-19 (mọi bộ quy tắc tự bật)

- CI FB-18 (run 51235559765, commit 0305dfc): XANH. Lõi 773/773, UI 79/79, trợ lý 402 pass / 0 fail / 12 skipped.
- CI FB-19 (run 51236765426, commit 833f8d4): ĐỎ 1 test UI, `AnswerWithAWideTable_ScrollsSideways_ZoomsAndFollowsTheTheme` (cỡ chữ đọc lại 1 thay vì 1,5). Nguyên
  nhân: `AskUiTests` và `CardWindowUiTests` chạy song song cùng đổi `WindowPlacement.StoreFile` (static). Sửa: cho hai lớp vào cùng một collection. Còn lại: lõi 778/778, trợ
  lý 402 pass.

## 23/12/2026: FB-20 (tự nén) và bộ cài thử 0.9.16.7 (chỉ artifact CI)

- CI FB-20 (run 51237799112, commit b147e47, gồm FB-19 và bản sửa test): XANH. Lõi 776/776, UI 81/81, trợ lý 402 pass / 0 fail / 12 skipped.
- Nhánh `trial/0.9.16.7` @6860ca3 (chỉ trên repo CI truongbk): `claude/thu-muc-lam-viec` @b147e47 + số 0.9.16.7 + `FolderTrialOn=true`. Run 51239809320 xanh, cùng
  số test, PDF net48 PASS. Artifact `ClaudeCAD-0.9.16.7` (id 17624187544, ~349 MB, hết hạn 23/03/2027). Setup.exe 143288016 byte, SHA-256
  8D6B2173980AD3D5526E40ED6BA3D7E3B52297C0C0612BEB9D82639097A530D6.

## 23/12/2026: FB-17 đợt 1 (tab chat) và FB-21 (tab "Theo từ khóa")

- CI FB-17 (run 51254645846, commit 38a5b0b): ĐỎ 1 test UI, `ManyTabs_OneRowThatScrolls_PlusStaysInView`: khung chat vừa dựng thì tab đang mở chưa được cuộn vào tầm nhìn.
  Sửa trong plugin (cuộn lại khi thanh tab có bề rộng). Lõi 783/783, trợ lý 403 pass / 0 fail / 12 skipped, UI 86/87.
- CI FB-21 (run 51255728511, commit fc010dd): bản sửa cuộn thanh tab chat ĐẠT; ĐỎ 1 test UI của tab "Theo từ khóa": "cửa thoát nạn số 1, số 2…" ra cụm thừa chữ "số" ở cuối.
  Sửa trong bộ rút cụm từ, thêm test lõi. Lõi 791/791, trợ lý 403 pass, UI 87/88.
- CI FB-17 đợt 1 + FB-21 (run 51256635152, commit f077e08): XANH. Lõi 792/792, UI 88/88, trợ lý 403 pass / 0 fail / 12 skipped.
- CI FB-22 xóa dự án (run 51258534106, commit 0dab475, gồm cả FB-17 đợt 1 và FB-21): XANH. Lõi 795/795, UI 90/90, trợ lý 403 pass / 0 fail / 12 skipped.
  Cả ba phần chưa thử trên AutoCAD thật.

## 23/12/2026: FB-15 đợt 3 và 4 (kiểm trong block / nền / trang in, in / lưu, khoảng cách, mật độ)

- CI run 51279697826, commit c91d380: test XANH (lõi 837/837, UI 93/93, trợ lý 403 pass / 0 fail / 12 skipped), nhưng run ĐỎ ở bước tải ảnh chụp lên: tài khoản CI hết dung lượng
  lưu artifact (74 file, khoảng 11 GB). Các bước sau **chưa chạy**: dựng 3 bản plugin, bundle, đọc PDF net48, bộ cài. Bản net48 và net8 dựng được trên máy Linux; bản net10 chưa dựng.
- Gộp `claude/release` @7c38378 (bộ cài tiếng Việt, file .exe riêng kèm SHA-256) vào nhánh. Giữ cả bản sửa "vừa đóng AutoCAD không bị chặn nhầm"; hai hộp hỏi của phần đó đổi sang nút tiếng
  Việt cố định. Trên Linux: lõi 837/837, trợ lý 409 pass / 0 fail / 12 skipped, dựng được cả net48, net8, net10. Bộ cài (Inno Setup) và UI test phải chờ CI Windows.
- CI `trial/0.9.16.8` @64d8d5f (run 51282193828): test XANH sau khi gộp bộ cài tiếng Việt (lõi 837/837, UI 93/93, trợ lý 409 pass / 0 fail / 12 skipped); run ĐỎ ở bước tải ảnh chụp vì hết
  dung lượng artifact, chưa dựng bộ cài. Đã xóa 72 artifact cũ (chủ dự án đồng ý), chỉ còn 0.9.16.7; chờ GitHub tính lại (6–12 giờ) rồi chạy lại một lần. Link tải 0.9.16.2 đến 0.9.16.6 không còn dùng được.
- **Bộ cài thử 0.9.16.8:** CI `trial/0.9.16.8` @54dbd05 (run 51283925414) XANH: lõi 837/837, UI 93/93, trợ lý 409 pass / 0 fail / 12 skipped; dựng đủ 3 bản plugin, đọc PDF net48 PASS, Setup.exe dựng
  được. Mã nguồn = `claude/thu-muc-lam-viec` @171fc0e + số bản thử + `FolderTrialOn=true` + bước đặt file vào Releases (chỉ trên nhánh trial). Vì hết dung lượng artifact, file nằm ở pre-release
  `trial-0.9.16.8` của repo CI riêng tư: https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.16.8 . ClaudeCAD-Setup.exe 143378105 byte, SHA-256
  68AF4A7FB0CED680EFCD0301587CD9612B47B4799A7FBA81E5DF02254D7555BA. Chưa thử trên AutoCAD thật.

## 23/12/2026: FB-23 (popup cân đối với nội dung)

- CI run 51291617598, commit d6ed026: ĐỎ 1 test UI: popup đủ chỗ mà thanh kéo vẫn còn cao 7 px. Sửa: ẩn hẳn thanh kéo khi đủ chỗ. Lõi 845/845, trợ lý 409 pass / 0 fail / 12 skipped, UI 97/98.
  Dung lượng artifact của repo CI vẫn báo hết.
- CI chạy lại (run 51292891770, commit ab6b37c): test XANH hết (lõi 845/845, UI 98/98, trợ lý 409 pass / 0 fail / 12 skipped); run vẫn ĐỎ ở bước tải ảnh chụp vì hết dung lượng artifact, nên
  chưa dựng bộ cài. Trên Linux dựng được cả net48, net8, net10. Chưa thử trên AutoCAD thật.

## 23/12/2026: FB-24 (Tự động làm) và FB-25 (tên tab)

- CI FB-24 (run 51297658868, commit 4de0080): lõi 851/851, trợ lý 417 pass / 0 fail / 12 skipped, UI 99/100. Test đỏ là của FB-23 (popup ngắn mở rộng 860 thay vì 560): popup tự nới cỡ bị
  hiểu nhầm là người dùng kéo, nên nhớ cỡ to cho popup ngắn; test chạy song song làm lộ ra. Đã sửa và thêm test. Dung lượng artifact của repo CI vẫn hết.
- CI FB-24 + FB-25 + sửa popup (run 51298458674, commit dbb9e53): test XANH hết: lõi 864/864, UI 101/101, trợ lý 418 pass / 0 fail / 12 skipped. Run vẫn ĐỎ ở bước tải ảnh chụp vì hết dung
  lượng artifact, nên chưa dựng bộ cài. Trên Linux dựng được cả net48, net8, net10. Chưa thử trên AutoCAD thật.
- CI FB-26 (run 51299671583, commit 9aa4092): test XANH hết: lõi 865/865, UI 103/103, trợ lý 423 pass / 0 fail / 12 skipped; ĐỎ ở bước tải ảnh chụp vì hết dung lượng artifact. Phần sửa skill
  mẫu (23c5cc3) làm sau lượt này.
- CI chốt in / lưu của Tự động làm (run 51300587301, commit b601f29, gồm cả skill mẫu mới): test XANH hết: lõi 885/885, UI 103/103, trợ lý 424 pass / 0 fail / 12 skipped; ĐỎ ở bước tải
  ảnh chụp vì hết dung lượng artifact. Trên Linux dựng được net48, net8, net10. Chưa thử trên AutoCAD thật.
- CI chốt lưu ở mọi chế độ (run 51302916552, commit 9ef0f34): test XANH hết: lõi 887/887, UI 103/103, trợ lý 424 pass / 0 fail / 12 skipped; ĐỎ ở bước tải ảnh chụp vì hết dung lượng
  artifact. Trên Linux dựng được net48, net8, net10. Chưa thử trên AutoCAD thật.
- CI chốt ghi đè PDF ở mọi chế độ (run 51304985858, commit f129abc): test XANH hết: lõi 887/887, UI 103/103, trợ lý 424 pass / 0 fail / 12 skipped; ĐỎ ở bước tải ảnh chụp vì hết dung lượng
  artifact. Trên Linux dựng được net48, net8, net10. Chưa thử trên AutoCAD thật.
- **Bộ cài thử 0.9.16.9:** CI `trial/0.9.16.9` @9bd3e7a (run 51310850198) XANH: lõi 887/887, UI 103/103, trợ lý 424 pass / 0 fail / 12 skipped; dựng đủ 3 bản plugin, đọc PDF net48 PASS.
  Mã nguồn = `claude/thu-muc-lam-viec` @08204ca (FB-23 đến FB-26, chốt in / lưu) + số bản thử + `FolderTrialOn=true` + bước đặt file vào Releases (chỉ trên nhánh trial). Tải:
  https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.16.9 . ClaudeCAD-Setup.exe 143377863 byte, SHA-256
  2AF26A1EBBB044C2597826ABC3760AE87DEBCDB1F56B7CAE5D5BC00CF40D747E. Chưa thử trên AutoCAD thật.

## 24/12/2026: tìm lại đoạn chat khi file đổi tên (FB-3 của sổ 0.9.18)

- CI run 51575308006 (b99f9ec): ĐỎ 1 test trợ lý có sẵn trên `main` (`release-channel`, so chữ theo xuống dòng LF, Windows lấy file về là CRLF); lõi và UI chưa chạy. Đã sửa cách đọc file.
- CI run 51575719697 (d2d43cf): test XANH hết: lõi 890/890, UI 103/103, trợ lý 431 pass / 0 fail / 12 skipped; ĐỎ ở bước tải ảnh chụp vì hết dung lượng artifact. Trên Linux dựng được net48,
  net8, net10. Chưa thử trên AutoCAD thật.

- CI FB-7, 8, 11, 12 của sổ 0.9.18 (run 51594546074, commit 0960e12): test XANH hết: lõi 899/899, UI 103/103, trợ lý 431 pass / 0 fail / 12 skipped; ĐỎ ở bước tải ảnh chụp vì hết dung lượng
  artifact. Trên Linux dựng được net48, net8, net10. Chưa thử trên AutoCAD thật.

## 24/12/2026: bài tự kiểm Thư mục làm việc (nhánh `claude/feedback-0.9.18`)

- `FolderSelfTest` (59 mục, 12 nhóm) chạy trong `CLAUDECHATSELFTEST` và trong test lõi `FolderSelfTestTests` (3 test: mọi mục đạt; máy tắt tính năng thì
  ghi "không chạy" chứ không ghi lỗi; có mục lỗi thì giữ thư mục mẫu).
- Linux, .NET SDK 8: `dotnet test plugin/ClaudeCAD.Core.Tests` 890/890. Bài tự kiểm: 58 đạt, 1 không chạy (thuộc tính ẩn của Windows).
- Dựng `ClaudeCAD.Plugin` bản net48 và net8.0-windows: được. Bản net10.0-windows: chưa dựng (không có SDK 10). UI test, CI Windows: chưa chạy.
- File `FolderSelfTest.cs` biên dịch được ở mức C# 5 (để chạy trên máy khách bằng trình biên dịch có sẵn của Windows, không cần SDK).
- Chưa chạy trong AutoCAD thật.


## 24/12/2026: gộp các bản sửa feedback 0.9.18 và sửa thêm FB-1, 6, 9, 10 (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 926/926; trợ lý 431 đạt / 12 bỏ qua / 0 lỗi; dựng được plugin net48, net8, net10. CI kho chính (run 51596207460) không khởi động vì lỗi thanh toán.
- CI Windows ở kho `truongbk/agent-to-autocad-ci` (theo luồng chính): run 51597211049 @849172e XANH, lõi 926/926, UI 105/105, trợ lý 431 / 0 lỗi / 12 bỏ qua;
  run 51597214421 @849172e + `claude/fix-sidecar-deadlock` @0589984 XANH, lõi 929/929, UI 105/105.
- Chưa thử trên AutoCAD thật (checklist AF, AR, AW, AX, AY, BA, BB).

## 24/12/2026: FB-13 đến FB-29 (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 950/950; trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được plugin net48, net8, net10; UI test chỉ biên dịch được.
- CI Windows ở kho `truongbk/agent-to-autocad-ci` (theo luồng chính, thread này không tự xem được): run 51602866666 @8e649cd XANH, lõi 950/950, UI 105/105,
  trợ lý 433 / 0 lỗi / 12 bỏ qua, kèm test trợ lý trên checkout CRLF cũng xanh; run 51602867036 @8e649cd + `claude/fix-sidecar-deadlock` @0589984 XANH,
  lõi 953/953, UI 105/105, trợ lý 433 / 0 / 12. Test lõi và UI chưa chạy với checkout CRLF.
- Skill có sẵn của Claude Code: chạy thử một phiên SDK thật (không gọi mô hình), 18 skill khi không tắt, 3 khi tắt.
- Chưa thử trên AutoCAD thật (checklist BC).

## 25/12/2026: hoàn thiện FB-1, 9, 10, 13, 15, 16, 25, 26 (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 954/954 (gồm bài tự kiểm Thư mục làm việc: mọi mục đạt, trừ thuộc tính ẩn của Windows không chạy trên Linux); trợ lý 433 đạt / 12 bỏ qua / 0 lỗi,
  gồm một phiên SDK thật chỉ nạp skill của plugin; dựng được net48, net8, net10; UI test chỉ biên dịch được.
- CI Windows ở kho `truongbk/agent-to-autocad-ci` (theo luồng chính): run 51697837167 @f332ffc XANH, lõi 954/954, UI 105/105, trợ lý 433 / 0 lỗi / 12 bỏ qua,
  test trợ lý trên checkout CRLF cũng xanh; run 51697837113 @f332ffc + `claude/fix-sidecar-deadlock` @0589984 XANH, lõi 957/957, UI 105/105, trợ lý 433 / 0 / 12.
- Chỉ mục 500 file: 2.256 KB → 632 KB. Chưa thử trên AutoCAD thật (checklist BD).

## 25/12/2026: FB-1, 9, 10 theo nguyên nhân thật (nhánh `claude/fix-bug-0.9.18`)

- Nguyên nhân do thread Feedback tìm ra trên AutoCAD 2024 của chủ dự án với plugin 0.9.18; bản sửa thì **chưa chạy trên AutoCAD** (checklist BE).
- Linux: lõi 955/955, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được net48, net8, net10; UI test chỉ biên dịch được.
- CI Windows ở kho `truongbk/agent-to-autocad-ci` (theo luồng chính): run 51703611611 @408b135 XANH, lõi 955/955, UI 105/105, trợ lý 433 / 0 lỗi / 12 bỏ qua,
  test trợ lý trên checkout CRLF cũng xanh; run 51703611699 @408b135 + `claude/fix-sidecar-deadlock` @0589984 XANH, lõi 958/958, UI 105/105, trợ lý 433 / 0 / 12.

## 25/12/2026: FB-30 đến FB-34 (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 979/979, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được net48, net8, net10; UI test chỉ biên dịch được.
- CI Windows ở kho `truongbk/agent-to-autocad-ci` (theo luồng chính): run 51712034975 @71eb410 XANH, lõi 979/979, UI 105/105, trợ lý 433 / 0 lỗi / 12 bỏ qua,
  test trợ lý trên checkout CRLF cũng xanh; run 51712034966 @71eb410 + `claude/fix-sidecar-deadlock` @0589984 XANH, lõi 982/982, UI 105/105, trợ lý 433 / 0 / 12.
  Trước đó @323db97 (chưa có FB-34): run 51711836845 và 51711836828 đều xanh.
- Chưa thử trên AutoCAD thật (checklist BF). FB-34 làm theo lựa chọn "Tách hẳn phần nền" của chủ dự án.

## 25/12/2026: FB-35 đến FB-39 và phần còn hở của FB-33 (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 1029/1029, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được net48, net8, net10; UI test chỉ biên dịch được.
- FB-36 xem tay thêm trên hai PDF tiếng Việt in từ Chromium và LibreOffice: đủ Chương / Điều / khoản / mục, hết chữ dính.
- CI Windows @4ebd73f (theo thread Gộp nhánh & phát hành): run 51715620373 và 51715620482 đỏ 1 test lõi vì thư mục test nằm trong vùng plugin cấm đọc trên Windows; phần còn lại xanh.
  Đã sửa test và `XrefName` trên .NET 4.8.
- CI Windows @5bab44a XANH: run 51716780694 (lõi 1029/1029, UI 105/105, trợ lý 433 / 0 lỗi / 12 bỏ qua), run 51716780577 (gộp bản vá treo: lõi 1032/1032),
  run 51716793497 (lõi trên .NET Framework 4.8: 1029/1029).
- Chưa thử trên AutoCAD thật (checklist BG).

## 25/12/2026: nút "⤢ Mở rộng" (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 1029/1029, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được net48, net8, net10. Ba UI test mới chỉ biên dịch được trên Linux.
- CI Windows @7671876 XANH (theo thread Gộp nhánh & phát hành): run 51766881182 (lõi 1029/1029, UI 108/108, trợ lý 433 / 0 lỗi / 12 bỏ qua), run 51766880943 (gộp bản vá treo: lõi 1032/1032).
- Chưa thử trên AutoCAD thật (checklist BH).

## 25/12/2026: bỏ thẻ tự hỏi đoạn chat của bản vẽ chưa lưu (nhánh `claude/fix-bug-0.9.18`)

- Linux: lõi 1030/1030, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng được net48, net8, net10; UI test chỉ biên dịch được.
- CI Windows @cf69a9f XANH (theo thread Gộp nhánh & phát hành): run 51767455879 (lõi 1030/1030, UI 108/108, trợ lý 433 / 0 lỗi / 12 bỏ qua), run 51767456346 (gộp bản vá treo: lõi 1033/1033).
- Chưa thử trên AutoCAD thật (checklist BI).

## 25/12/2026: bộ cài thử 0.9.18.1 (nhánh `claude/ban-thu-0.9.18.1`)

- Chủ dự án yêu cầu ở luồng chính. Mã nguồn = `claude/deploy-product` @d1d983c + số phiên bản (@ab30160); dựng ở kho CI, nhánh `trial/0.9.18.1` @98a6cdc (thêm bước cài đè thử và bước đặt file
  vào Releases, chỉ ở kho CI). `FolderTrialOn` giữ mặc định false. Không đụng `main`, không tag / Release ở kho chính.
- Run 51726577870 XANH: lõi 1032/1032, UI 105/105, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng đủ 3 bản plugin, đọc PDF net48 PASS. Ba bước tải artifact báo hết dung lượng (không chặn).
- **Cài đè trên Windows của CI:** cài ngầm 0.9.18 rồi 0.9.18.1 lên trên: cả 3 DLL là 0.9.18.1, Windows Settings còn đúng 1 mục "ClaudeCAD cho AutoCAD 0.9.18.1", 5863 file trùng hết với bộ cài
  (không tính thư mục skill, cố ý không ghi đè).
- Số thứ tư: plugin so phiên bản theo 3 số đầu nên 0.9.18.1 không bị báo "có bản mới" 0.9.18; cột **Phiên bản** trong Sheet ghi `0.9.18` cho máy cài bản này (`Activation.cs` gửi 3 số đầu).
- Tải: https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.1 , 143933353 byte, SHA-256 0053E0D1166A314BEF3DAC2CBCDF8B551B63EFC3221D78BC113D4F0ABEBA654E (đã tải về đối chiếu).
  Chưa thử trên AutoCAD thật: checklist AW, AX, AY, BA đến BG.

## 25/12/2026: bộ cài thử 0.9.18.4 thay 0.9.18.1 (nhánh `claude/ban-thu-0.9.18.4`)

- Số 0.9.18.1 ở mục trên trùng với bộ cài thử vẽ shop ngày 24/12 (kho CI khác, đã dùng 0.9.18.1 đến 0.9.18.3); lúc chọn số chưa kiểm kho đó. Chủ dự án chọn dựng lại dưới số 0.9.18.4.
  Cùng mã nguồn, chỉ đổi số phiên bản. Trước khi lấy số bản thử: kiểm sổ `bo-cai/luu-tru-bo-cai.md` (nhánh `claude/luu-tru-bo-cai`) và mọi kho CI.
- Run 51739583550 XANH (kho CI, `trial/0.9.18.4` @a000017): lõi 1032/1032, UI 105/105, trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng đủ 3 bản plugin, đọc PDF net48 PASS.
  Cài đè 0.9.18.4 lên 0.9.18 trên Windows của CI: 3 DLL đều 0.9.18.4, Windows Settings còn 1 mục, 5863 file trùng hết.
- Tải: https://github.com/truongbk/agent-to-autocad-ci/releases/tag/trial-0.9.18.4 , 143939184 byte, SHA-256 BAFBC5AD42DAAFCAC4538E733E16579DA0CCABDC18A752E6BE59DB9E33009B52 (đã tải về đối chiếu).
  Release `trial-0.9.18.1` giữ nguyên file, đã đổi tên thành "đã thay bằng 0.9.18.4, không dùng". Chưa thử trên AutoCAD thật: checklist AW, AX, AY, BA đến BG.

## 25/12/2026: bản ứng viên 0.9.19 (nhánh `claude/ung-vien-0.9.19`)

- Mã nguồn = `claude/deploy-product` @5671fbf + số phiên bản (@6d3eb47); dựng ở kho CI, nhánh `rc/0.9.19` @cd7e1c3, run 51769118730 XANH: lõi 1033/1033, UI 108/108,
  trợ lý 433 đạt / 12 bỏ qua / 0 lỗi; dựng đủ 3 bản plugin, đọc PDF net48 PASS. Ba bước tải artifact báo hết dung lượng (không chặn). `FolderTrialOn` mặc định tắt.
- **Cài đè nối tiếp trên Windows của CI:** 0.9.18 → 0.9.18.4 → 0.9.19: cả 3 DLL là 0.9.19, Windows Settings còn đúng 1 mục, 5863 file trùng hết với bộ cài.
- Bộ file phát hành: https://github.com/truongbk/agent-to-autocad-ci/releases/tag/rc-0.9.19 (kho riêng tư), đã tải về đối chiếu đủ SHA-256; địa chỉ trong `latest.json` và
  `update-config.json` trỏ về kho chính.
  - `ClaudeCAD-Setup.exe` 143936493 byte, SHA-256 7229624746B2B65B1C7EF15D8A27CD9C227BA45667E497561B8A9BD72CE22794
  - `ClaudeCAD-0.9.19.zip` 208144380 byte, SHA-256 EB802FF79C88BF0FAF816172C1B0708E6A263A56033770C967A374B8D113CE79
  - `latest.json` 227 byte, SHA-256 CF14B49222F4188F71F78A158243219B850F18C9DB25FA4AD94E8A188C8BE396
  - `install.ps1` 8571 byte, SHA-256 00D4DE92CD6E72BD16B0B07D3A39C12D797395469886928D449E804B9B8F5787
- Chưa thử trên AutoCAD thật. Chưa đẩy `main`, chưa phát hành.

## 28/12/2026: thử 0.9.19 trên máy chủ dự án (thread Test & Feedback 0.9.19)

- Kiểm bản cài (chỉ đọc): ClaudeCAD **0.9.19** (PackageContents và 3 DLL đều 0.9.19), cài 25/12, máy có AutoCAD 2024 nên nạp bản net48.
- Chưa đọc log: máy chặn phiên cloud đọc `%LocalAppData%\ClaudeCAD`. Chờ chủ dự án xuất báo cáo lỗi (⚙ ▸ Gửi báo cáo lỗi) vào thư mục làm việc.
- Chưa chạy mục checklist nào.

`CLAUDECHATSELFTEST` 09:39 ngày 28/12 (0.9.19.0, AutoCAD 2024): 3 mục ✗, 2 mục không chạy (tắt tính năng, phiên Claude).

| Mục | Kết quả | Ghi chú |
| --- | --- | --- |
| BA1 | ✅ | 59 dòng "Thư mục làm việc": 58 ✓, 1 dòng – (tắt tính năng, vì máy đang bật) |
| BA2 | ⚠️ | Báo cáo ghi đã xóa thư mục mẫu; chưa mở thư mục người dùng để kiểm |
| BA3, BA5 | ⬜ | Chưa chạy |
| AW (bước kiểm trước) | ✅ | "Tờ mới…" A3 ngang 420×297, khung tên trong giấy. Các bước AW chưa làm |
| BB3 | ❌ | Theme ✗ (FB-3); biên bản, gắn nền, icon đều ✓ |
| BD1 | ❌ | Hatch 0/32 (FB-1), "Lưu, mở lại" báo sửa tay 1 (FB-2); "Tờ mới", "Bản vẽ của cậu" ✓ |
| BE (bước kiểm trước) | ✅ | Ba dòng yêu cầu đều ✓. BE1–BE3 chưa làm |

### Luồng L1 (28/12, 0.9.19, AutoCAD 2024): tự chạy qua điều khiển từ xa

Gửi lệnh vào khung chat thật bằng UI Automation, chấm bằng cách đọc đối tượng qua COM. Bản vẽ mới mm, chưa lưu.

| Mã | Kết quả | Đo được | Giây |
| --- | --- | --- | --- |
| L1.1 | ✅ | 5 + 4 trục, 16000 × 10800, bong bóng 1–5 và A–D hai đầu | 36 |
| L1.2 | ✅ | Tim tường 4000 × 6000, tường 220, lỗ cửa 900 ở cạnh dài, cánh + cung 90°; CAD tự chọn vị trí phòng, ghi giả định | 31 |
| L1.3 | ✅ | Dim 4000, 6000, 2550–900–2550; chữ 2,5 ở tỷ lệ 100. Chữ đè: chỉ theo tự kiểm, chưa nhìn bằng mắt | 26 |
| L1.4 | ✅ | 24 block GHE 400 × 400, bước 600 × 900 | 32 |
| L1.5 | ✅ | ANSI31 tỷ lệ 20, phủ đúng chữ nhật (nói "hình vừa vẽ", không quét chọn) | 17 |
| L1.6 | ✅ | SOLID phủ đúng đường tròn; chưa biết CAD tô theo biên hay theo điểm | 17 |
| L1.7 | ✅ | Bảng 3 × 2, đúng dấu; nội dung do CAD giả định, có ghi | 33 |
| L1.8 | ❌ | Có *Tự kiểm* và *Xem kết quả*; thẻ *Thay đổi* không hiện (FB-4) | – |

### Luồng L2 đến L4 (28/12, tự chạy như L1, cùng bản vẽ)

| Mã | Kết quả | Đo được |
| --- | --- | --- |
| L2.1 | ✅ | Lệnh đếm trả 24 (đọc ở dòng thao tác, chưa đọc câu trả lời) |
| L2.2 | ✅ | 21,85 m² (3,78 × 5,78) |
| L2.3 | ✅ | 16000 mm |
| L2.4 | ✅ | Gõ không dấu tìm ra "Phòng khách"; có link bấm để zoom, không tự zoom |
| L2.5 | ✅ | Bốn câu chỉ đọc: 0 thêm / sửa / xóa |
| L3.1 | ✅ | 9 đối tượng, cách đúng 8000 |
| L3.2 | ✅ | Một `U` về đúng 83 đối tượng |
| L3.3 | ✅ | Hỏi, nêu 24 INSERT; Không → còn 24; Đồng ý → 0 |
| L3.4 | ✅ | 24 ghế trở lại |
| L3.5 | ✅ | Trả lời "Phòng ngủ", nhận ra chữ bị sửa ngoài khung chat |
| L3.6 | ✅ | Chỉ xem: 0 đối tượng mới, nói rõ cách tắt |
| L4.1 | ⚠️ | Đúng 2 ghế đổi đỏ, nhưng CAD định nghĩa lại block GHE (màu ByBlock) mới đổi được; định nghĩa dùng chung cho cả 24 ghế |
| L4.2 | ✅ | ✛ chèn `[42000, 5000]`; cột 400 × 400 đúng tâm |
| L4.3 | ✅ | Chữ và bảng trên A-TEXT gấp đôi, 18 chữ trục giữ nguyên |
| L4.4 | ✅ | `@` ra 12 layer + block GHE; `/` ra mẫu lệnh |

Lỗi thấy khi chạy: FB-4 (báo sửa tay sai gần như mọi lượt vẽ), FB-1 (tô theo điểm hỏng cả khi dùng thật). Đính chính L1.6: lần
tô đầu theo điểm bị từ chối, CAD tự đổi sang tô theo biên rồi mới được.

### Luồng L5 đến L9 (28/12, tự chạy)

| Mã | Kết quả | Đo được |
| --- | --- | --- |
| L5.1 | ✅ | Đúng 2 phòng 4000 + 3000 × 5000, 2 cửa 900 đúng vị trí; CAD tự dời bảng cũ bị đè, có ghi giả định |
| L5.2 | ✅ | Mô tả đúng vùng đang xem |
| L5.3 | ⬜ | Chưa chạy: clipboard của chủ dự án đang giữ dữ liệu không phải chữ |
| L5.4 | ✅ | 37 l/s, trang 2 |
| L6.1 | ✅ | A3 ngang 420 × 297, khung tên 400 × 277, khung nhìn 1:50 bật, vẫn ở Model |
| L6.2 | ✅ | PDF ngang, đủ bốn cạnh; `plot_pdf` 28,9 giây (FB-7), lời hỏi ghi sai lý do (FB-6) |
| L6.3 | ✅ | T2 không trắng |
| L6.4 | ✅ | Chỉ đổi kiểu chữ, không in |
| L7.1 | ✅ | Lưu đúng chỗ, đoạn chat đi theo |
| L7.2 | ❌ | Khung chat tự mở, đoạn chat cũ còn; nhưng khởi động nguội bằng file thì file không mở (FB-8), 2/2 lần |
| L7.3 | ✅ | Không báo sửa tay dù bản vẽ có bảng (FB-2 không hiện khi dùng thật) |
| L7.4, L7.5 | ✅ | Tab mới trống, tab cũ còn; lịch sử có Drawing4 và ghi "tự xóa sau 14 ngày" |
| L8.1 | ✅ | Esc dừng sau 0,2 giây |
| L8.2 | ✅ | Tin gửi thêm vào hàng chờ, tự chạy |
| L8.3 | ✅ | Macro tại điểm đúng hình (điểm chọn = góc dưới trái), một `U` xóa hết |
| L8.4, L8.5 | ✅ | Thu gọn không mất tin; cửa sổ lớn mở được |
| L8.6 | ⬜ | Chưa chạy: cần biết bảng layer của skill đang bật |
| L9.1 | ⚠️ | Lệnh đọc 0,4 giây, không treo; chưa đọc câu trả lời để đối chiếu 110 layer / 5184 đối tượng |
| L9.2 | ⚠️ | Đúng chỗ, không treo; cả lượt 23 giây (ngưỡng tự đặt 10), riêng chụp ảnh 1,1 giây |
| L9.3 | ✅ | Mã băm file gốc và bản sao không đổi |

AutoCAD thoát sau 1–2 giây ở cả hai lần, không treo, không sót tiến trình trợ lý.

### Chặng 2: folder dự án, D1 đến D9 (28/12, tự chạy)

| Mã | Kết quả | Đo được |
| --- | --- | --- |
| D1.1 | ✅ | Chip "4 file", `.env` không tính |
| D1.2 | ⬜ | Chưa thử qua giao diện; bài tự kiểm có ✓ |
| D2.1–D2.4 | ✅ | Đủ 4 file; 3 ngày đúng; bản scan không bịa số 4827; file không có thì nói không có |
| D3.1, D3.2 | ✅ | Gõ không dấu và "1400 mm" đều ra Điều 4 (chưa thử "1,4m") |
| D3.3 | ⬜ | Chưa bấm 🗂; bài tự kiểm có ✓ |
| D4.1–D4.4 | ✅ | 2 quy tắc đúng số, nguồn; lưu ra 4 file; cửa 700 bị hỏi trước khi vẽ; trả lời 1,4 m kèm nguồn. Layer nêu trong tin không vào cột Layer (FB-12) |
| D5.1–D5.3 | ✅ | Gắn (0,0) tỷ lệ 1, gắn lại không trùng, đường vẽ (0,0)–(0,1200) lệch 0, `KT.dwg` không đổi |
| D6.1 | ✅ | 1200 vi phạm thiếu 0,2 m, có mây trên layer không in; 1500 đạt. Kiểm qua chat và lúc in, chưa bấm được nút 📏 |
| D6.2 | ✅ | Lỗi trong nền tách nhóm riêng, 0 mây |
| D6.3 | ✅ | Nới lên 1500: 2 chỗ đạt, 0 vi phạm, mây tự xóa |
| D7.1 | ✅ | Hỏi Vẫn in / Xem vi phạm / Hủy; Hủy thì không có file. Trước đó còn một lần hỏi nữa (FB-11) |
| D8.1 | ⚠️ | 64 file, không treo; liệt kê không cảnh báo 3 PDF trên 20 MB (FB-9) |
| D8.2 | ✅ | 70 chỗ, có số trang, nêu đủ 3 PDF trên 20 MB và bản scan |
| D8.3 | ✅ | Mã băm 18 file gốc không đổi, không thêm thư mục nào vào folder gốc |
| D9.1 | ✅ | Mở lại còn dự án, bộ quy tắc, 4 tin |
| D9.2 | ✅ | Xóa dự án: tài liệu, `Quy tắc ClaudeCAD`, đoạn chat còn nguyên |

**Kết luận theo plan mục 4: KHÔNG ĐẠT**, vì L1.8 (FB-4) và L7.2 (FB-8) hỏng và `CLAUDECHATSELFTEST` còn 3 ✗. Không có lần nào AutoCAD treo.
