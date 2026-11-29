# Bộ cài ClaudeCAD

## Tải bộ cài (luôn là bản mới nhất)

**[⬇ ClaudeCAD-Setup.exe](https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest/download/ClaudeCAD-Setup.exe)**

- Link này không đổi: mỗi khi plugin có bản mới, link tự trỏ sang bộ cài mới. Không cần đăng nhập GitHub.
- Các bản trước và file khác (`ClaudeCAD-<version>.zip`, `install.ps1`, `latest.json`): [trang phát hành](https://github.com/Tieudao-dot/Agent-to-Autocad/releases).
- File bộ cài không nằm trực tiếp trong thư mục này vì GitHub không nhận file lớn hơn 100 MB trong repo (bộ cài khoảng 140 MB vì kèm sẵn Node.js và Claude Code). CI tự build và đăng bộ cài mỗi khi có phiên bản mới trên `main`.

## Kiểm tra file tải về

Trang [phát hành](https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest) ghi kích thước và mã SHA-256 của `ClaudeCAD-Setup.exe`. Nếu bộ cài báo "The source file is corrupted", mở PowerShell trong thư mục chứa file và chạy `Get-FileHash .\ClaudeCAD-Setup.exe` — mã khác với trang phát hành nghĩa là file tải về bị hỏng: tải lại vào ổ máy (không chạy từ ổ mạng / USB), hoặc tạm tắt phần mềm diệt virus khi cài.

## Cài đặt (4 bước)

1. Tải `ClaudeCAD-Setup.exe` ở link trên.
2. Chạy file. Nếu Windows hiện "Windows protected your PC" → **More info → Run anyway** (bộ cài chưa ký số). Không cần quyền admin, không cần cài Node.js hay Claude Code. Nên đóng AutoCAD trước khi cài.
3. **Kích hoạt:** bộ cài hiện **mã máy** và dòng *"Liên hệ Zalo owner: 0344644415"*; yêu cầu được gửi tự động cho chủ plugin (email + một dòng **Chờ duyệt** trong bảng thiết bị của chủ plugin). Hai cách: **(a)** chờ chủ plugin duyệt — bấm **Next** cài tiếp không cần key, sau khi được duyệt mở AutoCAD là tự dùng được (hoặc bấm **Kiểm tra lại** trong khung chat để dùng ngay); **(b)** nhận **key** qua Zalo, dán vào ô **Key kích hoạt** rồi bấm **Next**. Máy đã kích hoạt rồi (cài đè, cập nhật) thì không hỏi lại.
4. Trang cuối bộ cài: giữ ô **Đăng nhập Claude ngay** rồi bấm **Finish** → trình duyệt mở trang cấp quyền, bấm **đồng ý** bằng tài khoản Claude Pro/Max (một cửa sổ đen hiện lên và tự đóng khi xong). Không cần mở AutoCAD. Máy đã đăng nhập sẵn thì ô này không hiện. Sau đó mở AutoCAD 2022–2027 là dùng được (nếu bỏ qua bước này, lần đầu mở AutoCAD plugin tự mở trang đăng nhập).

Sau khi cài: gõ `CLAUDECHATSELFTEST` để tự kiểm tra (báo cáo ✓/✗ mở trong Notepad). Mở khung chat: `CLAUDECHAT`, `CC` hoặc **Ctrl+Shift+Space**.

## Cập nhật

- Khung chat tự kiểm tra bản mới mỗi ngày và báo trong chat. Gõ `CLAUDECHATUPDATE` để tải; bản mới được cài khi đóng AutoCAD.
- Hoặc tải lại `ClaudeCAD-Setup.exe` ở link trên và chạy đè. Skill cậu đã thêm/sửa, macro, mẫu lệnh, lịch sử chat đều được giữ nguyên.
- **Đóng AutoCAD trước khi chạy đè.** Bộ cài tới 0.9.6 nếu gặp AutoCAD đang mở sẽ hiện hộp tiếng Anh *"Setup was unable to automatically close all applications"*: đóng hết cửa sổ AutoCAD (nếu vẫn báo, mở Task Manager và End task `acad.exe`, `node.exe` của ClaudeCAD) rồi bấm **Try again**; đừng bấm *Ignore*. Từ 0.9.7, bộ cài tự nhắc bằng tiếng Việt ("đóng AutoCAD rồi bấm Retry") và tự dừng tiến trình trợ lý còn sót.

## Cài cho nhiều máy

- Cài ngầm, không hỏi gì: `ClaudeCAD-Setup.exe /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX` (key của đúng máy đó; mỗi máy vẫn cần bấm **Đăng nhập Claude** một lần).
- Hoặc bằng PowerShell: giải nén `ClaudeCAD-<version>.zip`, đặt `install.ps1` cạnh thư mục `ClaudeCAD.bundle`, chạy `powershell -ExecutionPolicy Bypass -File install.ps1`.

## Duyệt và quản lý thiết bị (chủ plugin)

- Mỗi máy chạy bộ cài (hoặc mở khung chat khi chưa kích hoạt) tự hiện thành một dòng **Chờ duyệt** trong Google Sheet **"ClaudeCAD – Thiết bị"** của chủ plugin, kèm email **"[ClaudeCAD] Yêu cầu kích hoạt: <tên máy> (<user>)"** có mã máy và **KEY** dự phòng.
- **Cho dùng:** đổi ô **Trạng thái** của dòng đó thành `Active` → lần mở AutoCAD kế tiếp máy đó tự dùng được (hoặc bấm **Kiểm tra lại** để dùng ngay), **không cần key**. Hoặc gửi KEY trong email qua Zalo.
- **Chống spam:** tối đa 30 máy mới mỗi giờ được thêm vào bảng, 10 email mỗi giờ và 40 email mỗi ngày; máy đã `Active` xin lại không gửi email thừa; tên máy gửi lên không chạy được như công thức trong bảng.
- **Không né được lệnh khóa:** link máy chủ nằm sẵn trong plugin (xóa file cấu hình không tắt được kiểm tra); chỉnh lùi đồng hồ máy để kéo dài 7 ngày cũng bị phát hiện.
- ⚠️ **Đừng đổi tên trang "Thiết bị", đừng chèn / đổi thứ tự cột** trước cột "Ghi chú" (máy chủ đọc cột theo vị trí). Chia sẻ bảng tính thì chỉ cho quyền **Người xem**: người có quyền sửa xem được khóa bí mật trong Apps Script.
- **Ngưng cho dùng:** đổi thành `Disabled` → máy bị khóa ở lần kiểm tra kế tiếp (plugin kiểm tra mỗi lần mở AutoCAD và ~6 giờ/lần; máy cố tình ngắt mạng cũng chỉ dùng thêm tối đa 7 ngày). Đổi lại `Active` là máy dùng tiếp ngay, không cần key mới.
- Cột **Lần cuối dùng** và **Phiên bản** cho biết máy nào còn đang dùng plugin.
- Key chỉ dùng được trên đúng máy có mã đó. Cài lại Windows / thay mainboard thì mã máy đổi, máy xin duyệt lại như máy mới.
- Máy không có mạng, cài máy chủ kích hoạt + bảng thiết bị, tạo key bằng tay: [`activation/README.md`](../activation/README.md).

## Khi có lỗi trên máy khác

Người dùng máy đó bấm **⚙ ▸ Gửi báo cáo lỗi** (hoặc nút cùng tên trên thẻ lỗi) → file `ClaudeCAD-baocao-<tên máy>-<ngày giờ>.zip` hiện trên Desktop → gửi file đó cho người hỗ trợ. Nên gõ `CLAUDECHATSELFTEST` trước để báo cáo có kết quả tự kiểm tra mới nhất.

File gồm: thông tin máy / AutoCAD / plugin, trạng thái trợ lý và tài khoản, log 3 ngày gần đây, kết quả tự kiểm tra, log cài đặt. **Không** có lịch sử chat, bản vẽ, ghi chú dự án; API key và token trong log được che.

## Đổi tài khoản AI

**⚙ ▸ Tài khoản AI**: dòng "Đang dùng: …" cho biết tài khoản hiện tại.

- **Đổi tài khoản**: đăng xuất rồi đăng nhập tài khoản Claude khác trên trình duyệt.
- **Đăng xuất**: đăng xuất trên máy này (cả Claude Code nếu máy có dùng).
- **Dùng API key**: dán API key Anthropic (console.anthropic.com, trả theo lượng dùng). Key được lưu mã hóa cho riêng tài khoản Windows đó và được ưu tiên hơn tài khoản Claude; **Xóa key đã lưu** để quay lại tài khoản Claude.

Chỉ dùng được Claude (tài khoản Pro/Max/Team hoặc API key Anthropic); plugin không chạy với ChatGPT hay Gemini.

## Gỡ cài đặt

Windows **Settings → Apps → ClaudeCAD for AutoCAD → Uninstall** (hoặc `install.ps1 -Uninstall`). Dữ liệu của cậu (lịch sử chat, macro, mẫu lệnh) nằm trong `%LocalAppData%\ClaudeCAD` và `%AppData%\ClaudeCAD`, xóa tay nếu không cần nữa.

## Lịch sử phiên bản

| Phiên bản | Nội dung chính |
| --- | --- |
| *Bản kế tiếp (chưa phát hành, nhánh `claude/tu-kiem-tra`)* | **Thêm lệnh sửa 2D cho Claude:** kéo giãn (STRETCH), cắt đứt (BREAK), nối dài / rút ngắn (LENGTHEN), căn chỉnh theo 1–2 cặp điểm (ALIGN), chép thuộc tính (MATCHPROP), đổi thứ tự hiển thị (DRAWORDER: hatch / wipeout ra sau chữ), dọn nét trùng (OVERKILL). **Hatch bằng điểm bên trong** vùng kín (tự tìm biên như HATCH pick point). **Chọn theo tên block và theo chữ** trong bản vẽ. **Hoàn tác nhiều lượt** ("hoàn tác 3 lượt vừa rồi"), mỗi lượt vẫn là một lần U; không làm khi giữa các lượt cậu đã sửa tay. **Tường đôi nét** theo đường tim, nhiều đoạn một lần, góc và giao chữ T / L / chữ thập tự sạch. **Lưới trục có bong bóng** 1, 2, 3… / A, B, C… theo tỷ lệ in. **Ghi chú thêm:** dim độ dài cung, dấu tâm, dung sai ± cho dim, chữ diện tích tự cập nhật khi sửa hình, đánh số tự động (phòng, cột). **Chia đều / chia theo bước** (DIVIDE / MEASURE) bằng điểm hoặc block. **Group và region** (cộng / trừ / giao vùng, có diện tích). **Nhập file:** bảng tọa độ .csv / .xlsx (đổi trục VN-2000, trừ gốc), ảnh raster, ghép bản vẽ .dwg / .dxf khác. **Tự kiểm thêm 2 lỗi:** nét thẳng chồng lên nhau một phần, đối tượng có cao độ Z khác 0. Thử theo phần J của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). |
| **0.9.8** | **Skill từ file Word:** **+ Add skill** nhận `.docx`, tự chuyển sang `SKILL.md` (tiêu đề, danh sách, bảng, đậm / nghiêng; bảng có cột Layer tự thành **Bảng layer chuẩn**), hỏi Tên + Mô tả khi file chưa có phần đầu, báo phần bị bỏ (ảnh, hộp chữ, ô gộp, chú thích). **Xem skill ngay trong danh sách:** nút **⌄** ở mỗi skill mở khung xem nội dung đã định dạng (tiêu đề, danh sách, bảng layer), có thanh cuộn, chỉ xem. **Sửa skill chọn cách mở:** nút **Sửa** có menu **▾** (ứng dụng mặc định / Chọn ứng dụng khác… / Word, nhớ lựa chọn); skill You lưu là ghi đè; skill Default / Admin mở bản sao, lưu xong hỏi Tên + Mô tả để **tạo skill mới** (thay cho việc tự chép sang `<tên>-sua`), bản gốc giữ nguyên; mở bằng Word thì plugin tự chuyển qua lại và kiểm lại bảng layer. **Skill soạn trên Google Docs:** chủ plugin dán link doc vào trang **Skill** của Google Sheet; máy chủ đọc doc bằng tài khoản chủ plugin (doc không cần chia sẻ), phiên bản tự theo giờ sửa doc, ký số rồi đẩy tới máy được gán. Máy khách không tự tải link. Máy chủ phải cập nhật `Code.gs` và cấp thêm quyền xem Drive (xem `activation/README.md`). |
| **0.9.7** | **Cài đè khi AutoCAD đang mở:** bộ cài nhắc bằng tiếng Việt "đóng AutoCAD rồi bấm Retry" thay cho hộp lỗi tiếng Anh của Windows, và tự dừng tiến trình trợ lý của ClaudeCAD còn chạy (không đụng Node.js khác trên máy). |
| **0.9.6** | **Chủ plugin đẩy skill tới từng máy theo mã máy:** hai trang mới trong Google Sheet là **Skill** (nội dung) và **Gán skill** (Mã máy · Tên skill · Thêm / Ẩn / Xóa). Máy được chọn tự nhận skill ở lần kiểm tra trạng thái kế tiếp, không cần gửi file hay cài lại. Gói skill có chữ ký số và chống gửi lại gói cũ. Danh sách Skill có nhãn **Admin** / **Default** / **You**; skill Admin không tự bật; khách bấm **Sửa** trên skill Default / Admin thì plugin chép thành bản riêng `<tên>-sua` (nhãn You), bản gốc giữ nguyên và vẫn nhận cập nhật, đoạn chat đang dùng tự chuyển sang bản sửa (sửa thẳng file gốc ngoài plugin cũng được tách như vậy); trùng tên thì lưu cả hai (`<tên>-admin`). Máy chủ phải cập nhật Apps Script trước khi phát hành (xem `activation/README.md`). **Tự kiểm trước khi báo xong:** vẽ / sửa xong, Claude phải đo lại bản vẽ thật bằng lệnh *Tự kiểm bản vẽ* trước khi báo xong: khe hở ≤ 10 mm ở đầu nét (skill đổi được ngưỡng), nét thừa qua giao điểm, polyline khép mà chưa đóng, đối tượng dài 0 hoặc trùng nhau, cung cửa không chạm, đối tượng trên layer 0, chữ / dim đè nhau, đối tượng lạc xa, thiếu / thừa so với dự kiến; theo bảng của skill: layer ngoài chuẩn, màu / nét gán riêng, chiều cao chữ, dim style. Lỗi an toàn (nối khe hở, đóng polyline, xóa bản trùng) tự sửa ngay, chỉ trên đối tượng của lượt đó, vẫn hoàn tác bằng một lần U. Mọi lỗi khác Claude phải sửa (tối đa 2 vòng); còn lỗi thì liệt kê trong câu trả lời. **Bắt điểm:** Claude vẽ điểm bằng tham chiếu tới đối tượng có sẵn (đầu, giữa, tâm, giao, vuông góc, gần nhất, điểm chèn) thay vì tự tính tọa độ, nên cánh cửa, cung cửa, đầu tuyến khớp đúng. **Áp chuẩn lúc vẽ:** với skill có bảng layer chuẩn, plugin không cho vẽ lên layer 0 / layer ngoài bảng (trừ khi cậu tự nêu tên layer đó), tự tạo layer chuẩn còn thiếu đúng màu / nét / lineweight, chữ không ghi chiều cao lấy theo bảng chữ × tỷ lệ in; thêm skill có bảng sai định dạng thì báo ngay. 3 skill mẫu viết lại theo cách dựng hình bằng offset / trim và bắt điểm. Dưới câu trả lời có thẻ **Tự kiểm ✓ / ✗**, nút **Chọn đối tượng lỗi**. Thử theo phần I của [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). **3 skill mẫu viết lại** (`ve-kien-truc`, `ve-mep`, `ve-ha-tang`): danh sách chuẩn bị trước khi vẽ, dựng hình bằng offset / trim, bắt buộc tự kiểm sau khi vẽ. **Skill mẫu tự cập nhật:** máy đã cài nhận bản mẫu mới ở lần mở AutoCAD đầu tiên sau khi cập nhật, nếu cậu chưa sửa skill đó; skill cậu đã sửa hoặc tự thêm được giữ nguyên. Mô tả bản phát hành trên GitHub mở đầu bằng link tải trực tiếp. |
| **0.9.5** *(gồm cả phần từng ghi là 0.9.4, chưa từng phát hành riêng; **nâng cấp từ 0.9.3 phải kích hoạt máy**)* | **Khóa bằng key theo máy + quản lý thiết bị:** bộ cài hiện mã máy + "Liên hệ Zalo owner: 0344644415", tự gửi email cho chủ plugin (tên máy, user Windows, mã máy, key) và thêm máy vào Google Sheet **"ClaudeCAD – Thiết bị"** (Chờ duyệt / Active / Disabled, lần cuối dùng, phiên bản). Chủ plugin đổi ô Trạng thái thành `Active` là máy tự kích hoạt (nút **Kiểm tra lại**, không cần key); đổi `Disabled` là máy bị khóa từ xa ở lần kiểm tra kế tiếp (mỗi lần mở AutoCAD và ~6 giờ/lần, câu trả lời có chữ ký số; mất mạng dùng tối đa 7 ngày). Key qua Zalo vẫn dùng được làm dự phòng, vĩnh viễn cho máy đó; cập nhật không hỏi lại; plugin kiểm tra giấy phép mỗi lần mở AutoCAD (chép thư mục / cài bằng .zip cũng bị hỏi key), thẻ **🔒 Kích hoạt** trong khung chat. Kèm 30 bản sửa sau đợt rà soát toàn dự án: xóa/sửa hàng loạt luôn hỏi xác nhận, tự gửi lại không nhầm bản vẽ, macro bo góc đúng đường, Claude chỉ đọc thư mục skill, báo cáo lỗi không lẫn nội dung chat, không vẽ trùng khi lệnh nặng, cuộc chat dài mở nhanh, cài ngầm `/VERYSILENT /KEY=` chạy được. **Skill theo từng đoạn chat:** + Add skill chọn nhiều file cùng lúc (vào thư viện và dùng luôn), danh sách Skill có phần *Đang dùng* (nút −) và *Thư viện* (nút +), chat mới dùng skill của chat gần nhất, bỏ ô Chuẩn. Chạy bền hơn: lỗi plugin không làm AutoCAD đóng đột ngột, khởi động lại trợ lý không sót tiến trình, ⚙ mở nhanh hơn, bộ cài không treo ở trang cuối. **Hỗ trợ AutoCAD 2026 và 2027** (vẫn một bộ cài chung 2022–2027): 2026 dùng chung bản .NET 8 với 2025, 2027 có bản .NET 10 riêng (2027 chưa thử trên AutoCAD thật). **Giao diện theo phong cách AutoCAD:** khung chat lấy màu và font từ chính theme palette của AutoCAD (giống Properties, Layer) thay vì màu tự đặt; đổi Color theme trong AutoCAD thì khung chat đổi ngay. Cỡ chữ theo AutoCAD đến khi cậu tự chọn cỡ. **Lớp vỏ kiểu palette AutoCAD:** góc vuông, tin nhắn dạng khối phẳng, thanh công cụ là hàng icon, mọi nút có tooltip giải thích ngắn; ⚙ thành lưới 2 cột với nhóm thu gọn; thanh **hạn mức** dưới thanh công cụ; thẻ xác nhận in to số đối tượng + nút *Xem trên bản vẽ*; thẻ lỗi gọn. **Gửi thêm ý khi Claude đang làm:** gõ rồi Enter, tin tự gửi khi lượt xong (có nút Bỏ). Dòng "đang làm" có thời gian + số thao tác, **Esc** trong ô nhập để dừng. **Thu gọn khung chat (nút ⌄):** palette co lại chỉ còn ô nhập, Enter gửi nhanh; lượt xong hiện một dòng báo, bấm để mở rộng và xem lại nguyên đoạn chat; khi Claude cần cậu đồng ý thì palette tự mở. **Icon ClaudeCAD trên thanh trạng thái AutoCAD** (góc dưới bên phải): chấm xanh khi Claude đang làm, chấm vàng khi cần cậu xem, bấm để mở khung chat; lượt xong lúc khung chat đóng / tự ẩn thì có bong bóng báo. Hàng nút dưới ô nhập (Chọn đối tượng, Lấy điểm, Ảnh, Chụp) cũng thành icon có tooltip. **Thẻ "Bắt đầu" mới:** 3 bước đánh số (Kích hoạt → Đăng nhập Claude → Thử một yêu cầu mẫu), bước nào xong có ✓, bước cần làm có sẵn nút. **Xem Claude đang làm bước nào:** trong lúc chạy, danh sách bước (✓ xong · ● đang chạy · ⚠ lỗi) mở sẵn ngay trên câu trả lời, xong lượt tự thu gọn. **Tiến độ theo kế hoạch:** bấm *Làm* trên thẻ kế hoạch thì thấy "Bước 3/7: Vẽ tường" với ✓ bước đã xong / ● đang làm / ○ chưa làm, cả khi thu gọn khung chat. **Tự kiểm tra mở rộng:** `CLAUDECHATSELFTEST` kiểm thêm bản plugin có đúng với đời AutoCAD không, đọc theme palette của AutoCAD, style giao diện, icon thanh trạng thái, thu gọn / mở lại không mất tin nhắn, hàng chờ gửi, skill của đoạn chat, và xác nhận bản vẽ đang mở không bị đụng tới. **Checklist thử thật** một lượt ~20 phút: [`docs/checklist-thu-that.md`](../docs/checklist-thu-that.md). |
| 0.9.3 | **Đăng nhập Claude ngay trong bộ cài** (ô "Đăng nhập Claude ngay" ở trang cuối — trình duyệt mở, bấm đồng ý, không cần mở AutoCAD); lần đầu mở AutoCAD mà chưa đăng nhập thì plugin **tự mở** trang đăng nhập; bộ cài bỏ ~2.200 file `.map` không cần thiết (nhẹ hơn, ít bị diệt virus quét chặn); chữ trong ⚙ và bảng chọn layer không còn bị cắt; trang phát hành ghi kích thước + SHA-256 của bộ cài. |
| 0.9.2 | **Toast** thông báo ngay trong khung chat; **giới hạn sử dụng AI** báo thẳng trong cuộc chat (cảnh báo khi sắp hết, thẻ khi hết với giờ làm mới và nút tự gửi lại); **Gửi báo cáo lỗi** (một file .zip trên Desktop: thông tin máy, log, tự kiểm tra, log cài đặt — không có chat, bản vẽ, API key); bộ cài luôn ghi log cài đặt; mục **Tài khoản AI** trong ⚙: xem đang dùng tài khoản nào, **Đổi tài khoản**, **Đăng xuất**, **Dùng API key** (lưu mã hóa). |
| 0.9.1 | Cài 3 bước: kèm Node.js, nút **Đăng nhập Claude** ngay trong khung chat (không cần cài Claude Code / mở terminal), tự thêm thư mục plugin vào danh sách tin cậy của AutoCAD (hết cảnh báo SECURELOAD), thẻ **Bắt đầu** lần đầu mở AutoCAD, link tải cố định. |
| 0.9.0 | Lệnh `CLAUDECHATSELFTEST`; so biên bản lúc AutoCAD rảnh, lưu phiên bản nhanh, bản vẽ lớn cập nhật dần, macro chạy theo lô; sửa 14 lỗi từ lượt soát code thứ ba. |
| 0.8.0 | Chọn layer rồi chat chỉnh sửa: layer của vùng chọn (bỏ tick, → Cả layer), nút **Layer**. |
| 0.7.0 | Claude biết phần cậu sửa tay (kể cả lần mở sau / máy khác); lịch sử phiên bản 30 phút một lần, giữ 10 bản, mở tab chỉ xem. |
| 0.6.0 | Claude tự nhìn bản vẽ, nút Chụp, gợi ý bước tiếp theo, macro, lưu mẫu lệnh, tạo skill từ cuộc chat, Chỉ xem, ghi chú dự án, gõ `@`, phím tắt, thẻ kế hoạch, bảng Thay đổi. |
| 0.5.0 | **+ Add skill** và quản lý skill trên khung chat. |
| 0.4.0 | Khung chat 20 tính năng (chọn đối tượng/điểm, ảnh, Excel, mẫu `/`, lịch sử theo bản vẽ, hoàn tác lượt, …). |
| 0.3.0 | AutoCAD 2022–2025, bộ cài, cập nhật tự động. |

Chi tiết từng tính năng: [`docs/palette-features.md`](../docs/palette-features.md). Danh sách cần thử trên AutoCAD thật: [`docs/test-log.md`](../docs/test-log.md).

Sổ lưu trữ các bộ cài đã build (nguồn, link, hạn tải, trạng thái, cách cài từng bản): [`bo-cai/luu-tru-bo-cai.md`](luu-tru-bo-cai.md).
