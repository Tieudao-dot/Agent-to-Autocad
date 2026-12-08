# Kế hoạch giảm token mỗi lượt chat và mở chỗ cho lệnh mới

*Soạn 02/12/2026, thread "Tự kiểm trước khi báo xong", nhánh `claude/tu-kiem-tra` (cập nhật từ `main` @ `1c0a93b`, bản
0.9.12). Chủ dự án yêu cầu qua luồng chính. **Bước 1: đo + kế hoạch, chưa sửa code.***

## 1. Đo hiện trạng

**Cách đo.**

- Chạy trợ lý thật (`agent/dist/dev/dryRun.js`) và trỏ địa chỉ API về một máy chủ giả trên máy. Máy chủ giả chỉ ghi lại
  gói request rồi trả lỗi.
- Cách này đo **đúng thứ được gửi lên API mỗi lần gọi**: danh sách tool, system prompt, cờ cache.
- Token ước bằng bộ đếm token công khai của Anthropic (`@anthropic-ai/tokenizer`, bản cũ). Sai số chừng ±15%. Không có
  số token chính xác của model hiện tại vì container không có khóa API.
- Số ký tự là số thật.

**Mỗi request (mỗi lần Claude gọi tool là một request) gửi kèm:**

| Phần | Ký tự | Token (ước) |
| --- | ---: | ---: |
| 108 tool ClaudeCAD (103 tool vẽ / đọc + 5 tool thẻ: kế hoạch, gợi ý, tiến độ, xác nhận, đề xuất skill) | 143.287 | ~39.200 |
| 2 tool có sẵn của SDK (Read, Skill) | 3.722 | ~900 |
| System prompt | 12.933 | ~3.400 |
| **Cộng** | **~159.800** | **~43.500** |

- Cả phần này nằm trong cache (TTL 1 giờ), nên mỗi request chỉ tính khoảng 10% giá cho phần đó.
- Danh sách tool không đổi giữa các lượt, nên cache không bị vỡ.
- Một lượt vẽ thường có 3–10 request, nhân lên thì vẫn là phần tốn nhất.
- Test `tools2d.test.ts` đo theo cách khác (bỏ tiền tố tên, `$schema` và 5 tool thẻ): 134.468 / 135.000 ký tự, nên
  không thêm được tool nào.

**Phần nặng nhất là schema, không phải mô tả:** schema chiếm 109k ký tự (75%), mô tả tool chỉ 29k.

| Nhóm | Số tool | Ký tự | Token (ước) |
| --- | ---: | ---: | ---: |
| `draw` (line, polyline, hatch…) | 14 | 30.452 | 8.283 |
| `annotation` (chữ, dim, bảng…) | 12 | 27.328 | 7.546 |
| `modify` | 16 | 16.985 | 4.636 |
| `query` | 8 | 8.915 | 2.456 |
| `blocks` | 6 | 7.518 | 2.036 |
| `layouts` | 8 | 7.358 | 2.076 |
| `advanced` (xref, purge…) | 9 | 7.372 | 1.992 |
| `edit` | 4 | 6.248 | 1.738 |
| `extras` | 4 | 5.490 | 1.490 |
| 5 tool thẻ | 5 | 4.674 | 1.328 |
| `verify` | 2 | 3.994 | 1.035 |
| 8 nhóm còn lại | 20 | 16.844 | 4.650 |

**Lặp lại nhiều nhất (trong 143k của tool ClaudeCAD):**

| Phần lặp | Lặp | Ký tự | Ghi chú |
| --- | ---: | ---: | --- |
| Bộ thuộc tính chung `layer` / `color` / `linetype` / `lineweight` / `layout` kèm mô tả dài | 35 tool | 30.615 | định nghĩa một chỗ: `entityProps` trong `agent/src/tools/common.ts` |
| Kiểu "điểm" (`[x, y]` hoặc bắt điểm) kèm mô tả | 102 tham số | 27.286 | `point` / `points` trong `common.ts` |
| Mô tả `handle` / `handles` / `color` | ~60 chỗ | ~8.000 | `common.ts` |
| `"$schema": "…draft-07…"` do SDK tự thêm | 108 | 5.724 | không bỏ được nếu không vá SDK |

## 2. Phương án

### P1. Rút gọn phần dùng chung (nhẹ, chắc)

- Trong `common.ts`, bỏ mô tả lặp của `entityProps`, `color`, `handle(s)`, `points`. Kiểu "điểm" chỉ còn
  `{"description": "[x,y] or snap"}`.
  - Plugin và SDK vẫn kiểm định dạng điểm như cũ (zod `refine`).
  - Gõ sai (ví dụ `"100,200"`) vẫn bị từ chối với thông báo rõ.
- Đưa phần giải thích vào system prompt **một lần**: mục mới "Parameter conventions", khoảng 600 ký tự, gồm `layer`,
  `color` ACI, `linetype`, `lineweight`, `layout`, điểm, handle.
- Không đổi tên tool, tên tham số hay cách plugin nhận lệnh, nên macro đã lưu, `batch_execute` và tên tool trong skill
  (`skills.test.ts`) vẫn chạy.
- **Đã dựng thử ở thư mục nháp và đo qua SDK thật:**
  - danh sách tool gửi đi 146.900 → **91.904** ký tự, ~40,1k → **~25,2k token**;
  - cả request ~43,5k → **~28,7k token (−34%)**;
  - số theo test: 134.468 → **79.638**.

### P2. Thêm: rút mô tả từng tool

- Bỏ câu lặp "Returns {"handles": […]}…". Gộp phần giống nhau của 9 lệnh dim và 14 lệnh vẽ vào system prompt.
- Rút gọn mô tả dài: `verify_drawing` 1.559 ký tự, `draw_hatch` 600.
- Ước thêm −8 đến −10k ký tự: cả request còn **~26k token (−40%)**.
- Phải đọc và sửa khoảng 18 file tool. Rủi ro thấp nhưng tốn công rà nhất.

### P3. Thêm: hoãn nạp tool ít dùng (tool search có sẵn trong SDK)

- SDK đang dùng (`@anthropic-ai/claude-agent-sdk` 0.3.318) có sẵn cơ chế **tool search**:
  - bật `ENABLE_TOOL_SEARCH=true` và thêm tool `ToolSearch`;
  - tool đánh dấu `alwaysLoad` luôn được gửi;
  - các tool còn lại chỉ gửi **tên** (khoảng 2.600 ký tự cho 77 tool);
  - Claude cần tool nào thì gọi `ToolSearch` để nạp schema tool đó vào đoạn chat.
- Tớ đã thử bằng máy chủ giả:
  - Danh sách tool gửi đi không đổi giữa các lượt, nên **cache không vỡ**.
  - Khi API từ chối cơ chế này, CLI tự gửi lại với đủ tool như hiện nay, nên lỗi không làm hỏng lượt chat.
- **Bộ lõi luôn nạp (31 tool):**
  - đọc: `get_drawing_info`, `list_layers`, `list_entities`, `get_entity`, `get_bounding_box`, `measure_distance`;
  - tự kiểm: `verify_drawing`, `set_chat_standard`, `get_snap_points`, `batch_execute`;
  - vẽ: `draw_line`, `draw_polyline`, `draw_rectangle`, `draw_circle`, `draw_arc`, `add_text`, `add_dim_linear`,
    `create_layer`;
  - sửa: `move_entities`, `copy_entities`, `erase_entities`, `offset_entity`, `trim_entities`, `set_entity_props`;
  - xem: `capture_view`, `undo_last_turn`;
  - 5 tool thẻ.
- **Số đo:**

  | | Mỗi request | Thay đổi |
  | --- | ---: | ---: |
  | P3 riêng | ~17,9k token | −59% |
  | P1 + P3 | ~14,2k token | −67% |

  Mỗi tool hoãn nạp, lần đầu dùng trong đoạn chat, tốn thêm một lần nạp khoảng 200–350 token. Phần này nằm lại trong
  lịch sử chat và được cache.
- **Rủi ro (trung bình):**
  - Lần đầu dùng tool hiếm (dim góc, xref, layout…), Claude mất thêm một lần gọi, chừng 2–4 giây.
  - Claude có thể gọi thẳng tool chưa nạp. Khi đó SDK báo lỗi và Claude tự nạp rồi gọi lại.
  - Lệnh nằm trong `batch_execute` cũng cần schema; system prompt sẽ dặn nạp trước.
  - Đây là tính năng mới của SDK, chưa chạy trên máy khách lần nào.
- **Chỗ cho lệnh mới:** tool mới để ở dạng hoãn nạp thì mỗi request chỉ tốn thêm tên tool, khoảng 30 ký tự.

## 3. Mục tiêu số và ngưỡng test

| Phương án | Token mỗi request (ước) | Ngưỡng test mới | Dư chỗ cho tool mới |
| --- | ---: | --- | --- |
| Hiện nay | ~43,5k | 135.000 ký tự (đang 134.468) | gần 0 |
| P1 | ~28,7k (−34%) | **100.000** (đang ~79,6k) | ~20k ký tự ≈ 20 tool cỡ trung bình |
| P1 + P2 | ~26k (−40%) | 100.000 (đang ~71k) | ~29k ký tự |
| P1 + P3 | ~14,2k (−67%) | bộ lõi ≤ 40.000 ký tự; tổng (khi nạp đủ) ≤ 100.000 | gần như không giới hạn (tool mới để hoãn nạp) |

Phương án nào cũng thêm vào repo script đo `agent/src/dev/measurePrompt.ts` (cách đo ở mục 1), để số trước / sau lặp
lại được.

## 4. Giữ chất lượng không giảm

- **Không đổi giao tiếp với plugin.** Tên tool, tên tham số và kiểm tra phía plugin giữ nguyên. Toàn bộ test hiện có
  của trợ lý (228) và lõi (339) phải đạt như cũ.
- **Test mới:**
  - mọi tool vẽ vẫn nhận `layer` / `color` / `linetype` / `lineweight` / `layout`;
  - điểm sai định dạng vẫn bị từ chối;
  - system prompt có mục "Parameter conventions";
  - skill mẫu chỉ nhắc tool có thật;
  - (P3) bộ lõi đúng danh sách, tool thẻ và `verify_drawing` luôn nạp.
- **Không chạy được model thật trên cloud** (không có khóa API). Phần hành vi của Claude phải thử trên máy thật:
  - chạy lại các bước ★ của checklist C, I1, I10, J1, J6, K1–K2 trên bộ cài thử;
  - so số lỗi `INVALID_PARAMS` trong file ⚙ ▸ Gửi báo cáo lỗi trước và sau;
  - (P3) ghi thêm thời gian mỗi lượt.
  - Tớ sẽ thêm phần **L** vào `docs/checklist-thu-that.md` cho việc này.

## 5. Chi phí của chính việc này

| Phương án | Thời gian (ước) | Số lượt CI | Token của tớ | Phần tốn nhất |
| --- | --- | --- | --- | --- |
| P1 | ~1–1,5 giờ | 1 | thấp: sửa `common.ts`, system prompt, test | chạy test trợ lý (2 phút / lần) + build 3 target + CI ~10 phút |
| P1 + P2 | ~2,5 giờ | 1 | trung bình: đọc / sửa ~18 file tool | rà từng mô tả tool |
| P1 + P3 | ~2,5–3 giờ | 1–2 | trung bình | đổi cấu hình phiên SDK, test bộ lõi, đo lại; thử thật lâu hơn |

**Đề xuất:** làm **P1** trước vì rẻ, chắc và đủ mở chỗ khoảng 20 tool. P3 làm sau thành một đợt riêng, sau khi P1 thử
thật ổn. P3 giảm mạnh nhất nhưng đổi cách Claude thấy tool, nên nên thử trên máy thật trước khi phát hành.

## 6. Đã làm P1 (02/12/2026)

Chủ dự án duyệt "P1 trước, P3 sau" (AskUserQuestion, 02/12).

- `agent/src/tools/common.ts`:
  - `entityProps` (`layer` / `color` / `linetype` / `lineweight` / `layout`), `color`, `handle(s)`, `points` không còn
    mô tả. `angle` chỉ còn tên góc.
  - `point` thành `{"description": "[x,y] or snap"}`. Định dạng vẫn được kiểm bằng zod `refine`: sai dạng thì bị từ
    chối kèm câu hướng dẫn.
- `agent/src/agent/systemPrompt.ts`: mục mới "# Parameter conventions (every tool)" giải thích các tham số này một lần,
  khoảng 760 ký tự.
- `agent/src/tools/index.ts`: thêm `toolGroups()` (danh sách tool theo nhóm, `buildTools` dùng lại).
- `agent/src/dev/measurePrompt.ts` + `npm run measure-prompt`: đo đúng gói gửi lên API như mục 1, không cần khóa API,
  không tốn token.
- Test:
  - `agent/test/promptSize.test.ts` (4): số tool nhận tham số chung không giảm; điểm / màu / lineweight / handle sai vẫn
    bị từ chối; JSON schema của phần lặp thật sự gọn; system prompt có đủ quy ước.
  - Ngưỡng trong `tools2d.test.ts`: 135.000 → **100.000**.
- Không đổi tên tool, tên tham số hay plugin, nên macro, `batch_execute` và skill vẫn như cũ. Plugin C# không sửa.
- Kiểm chứng: trợ lý 238/238, lõi 345/345, build net48 / net8 / net10 trên Linux. CI Windows run 46845303672
  (`release: false`, commit `7cdba95`) xanh: build 3 target, UI test, bộ cài thử.

**Số trước / sau** (đo bằng `npm run measure-prompt`; token ước = ký tự / 3,66):

| | Trước (0.9.12) | Sau P1 | Thay đổi |
| --- | ---: | ---: | ---: |
| Danh sách tool gửi mỗi request | 147.216 ký tự (~40,2k token) | 93.902 ký tự (~25,7k token) | −36% |
| System prompt | 12.933 ký tự (~3,5k token) | 13.694 ký tự (~3,7k token) | +761 ký tự |
| **Cả phần cố định mỗi request** | **160.149 ký tự (~43,8k token)** | **107.596 ký tự (~29,4k token)** | **−33%** |
| Số đo của test (`toolListChars`) | 134.468 | 81.432 | dư ~18,5k dưới ngưỡng 100.000 |

**Còn lại:**

- **P3** (hoãn nạp tool ít dùng): đợt riêng, làm sau khi phần L của checklist thử thật đạt.
- Hành vi của Claude chưa thử trên máy thật: phần **L** (L1–L5) của `docs/checklist-thu-that.md`, mã gốc `GT-1` …
  `GT-5` trong `test-log.md`.

## 7. Đã làm P3 (02/12/2026)

Chủ dự án yêu cầu làm luôn P3, không chờ phần L (qua luồng chính, 02/12). Chủ dự án chọn không thêm nút tắt trong ⚙
(AskUserQuestion, 02/12): P3 luôn bật và đi qua kênh thử (dự kiến bản thử 0.9.14).

**Kiểm trước khi code** (API giả trả lời theo kịch bản: Claude gọi `ToolSearch`, rồi gọi lệnh vừa nạp):

- Claude gọi `ToolSearch` với `select:` để nạp nhiều lệnh một lần. API trả `tool_reference`, và CLI gắn lệnh vừa nạp vào
  cuối danh sách tool với cờ `defer_loading`.
- Phần tool luôn gửi (5.166 ký tự trong lần thử) và system prompt giữ nguyên từng ký tự qua các request. Lệnh nạp thêm
  mang `defer_loading`, nên theo thiết kế của API chúng nằm ngoài tiền tố cache và **cache không vỡ**.
- Trên máy thật, kiểm bằng dòng log mới (bên dưới).

**Code** (chỉ phần trợ lý, plugin C# không sửa):

- `agent/src/tools/core.ts`: danh sách 31 tool luôn nạp (`ALWAYS_LOADED`), đúng như mục 2.
  - `cadTool`, `capture_view` và 5 tool thẻ đặt `alwaysLoad` theo danh sách này.
  - Các tool khác được SDK hoãn nạp.
- `agent/src/agent/session.ts`:
  - thêm `ToolSearch` vào `tools` và `allowedTools`;
  - `ENABLE_TOOL_SEARCH=true` (đặt `CLAUDECAD_TOOL_SEARCH=0` thì gửi đủ như 0.9.13, chỉ dùng khi chẩn đoán, không có nút
    trên giao diện);
  - mỗi lượt ghi log `usage: input …, cache read …, cache write …, output …, tool searches …`.
- `agent/src/agent/systemPrompt.ts`: mục "# Loading more tools (ToolSearch)".
  - Lệnh nào chưa có schema thì nạp bằng `select:` trước khi dùng, gộp mọi lệnh cần vào một lần gọi.
  - Nạp cả lệnh định đặt trong `batch_execute`.
  - Không đoán tham số của lệnh chưa nạp.
- `agent/src/dev/measurePrompt.ts`:
  - đo thêm danh sách tên lệnh hoãn nạp (nằm trong tin nhắn);
  - lấy request đầu tiên làm số chuẩn;
  - báo riêng request dự phòng (khi API từ chối tool search thì CLI gửi lại đủ lệnh).
- Test:
  - `agent/test/toolSearch.test.ts` (6): tên trong bộ lõi đều có thật và đúng các tool đó luôn nạp; hook / thẻ / batch /
    đọc bản vẽ nằm trong lõi; lõi dưới 40.000 ký tự và ít nhất 70 tool hoãn nạp; biến môi trường; system prompt;
    tool mà skill mẫu nhắc đều có thật.
  - `session.test.ts`: tool search bật trong cấu hình phiên; dòng log `usage` có đếm số lần `ToolSearch`.

**Số trước / sau** (`npm run measure-prompt`; token ước = ký tự / 3,66):

| | 0.9.12 | P1 (0.9.13) | P1 + P3 |
| --- | ---: | ---: | ---: |
| Tool gửi đủ schema mỗi request | 147.216 ký tự / 110 tool | 93.902 / 110 tool | **35.685 / 35 tool** (31 lõi + Read, Skill, ToolSearch, 1 mục giữ chỗ) |
| Tên tool hoãn nạp | – | – | 2.563 ký tự / 77 tên |
| System prompt | 12.933 | 13.694 | 14.280 |
| **Cả phần cố định mỗi request** | **160.149 (~43,8k token)** | **107.596 (~29,4k)** | **52.528 (~14,4k), −51% so với P1, −67% so với 0.9.12** |

- Mỗi lệnh hoãn nạp, lần đầu dùng trong đoạn chat, tốn một lần gọi `ToolSearch` và khoảng 200–350 token schema. Phần
  này nằm lại trong lịch sử chat và được cache.
- Nếu API từ chối tool search, request dự phòng gửi đủ 110 tool (~108k ký tự, ~29,5k token), tức bằng P1: không tệ
  hơn 0.9.13.
- **Chỗ cho lệnh mới:** lệnh mới để ở dạng hoãn nạp thì mỗi request chỉ thêm tên lệnh, khoảng 33 ký tự. Ngưỡng test
  giữ nguyên: tổng mọi tool ≤ 100.000 ký tự (cho request dự phòng), lõi < 40.000.

**Kiểm chứng:** trợ lý 262/262, lõi 347/347, build net48 / net8 / net10 trên Linux. CI Windows run 46927393655
(`release: false`, commit `201ee43`) xanh: build 3 target, UI test, bộ cài thử.

**Thử thật:** phần **M** (M1–M5) của `docs/checklist-thu-that.md`, mã gốc `GT-6` … `GT-10` trong `test-log.md`. Kèm file
báo cáo lỗi để đọc các dòng `usage` (cache read / tool searches).

## 8. Đợt 4 (07/12/2026)

Phần thay đổi theo lượt (kết quả lệnh, request phụ của SDK, chat dài, skill, ảnh): đo và kế hoạch ở
[`ke-hoach-giam-token-dot-4.md`](ke-hoach-giam-token-dot-4.md).
