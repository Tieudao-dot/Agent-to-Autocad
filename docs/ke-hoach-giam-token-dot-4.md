# Kế hoạch giảm token đợt 4: phần thay đổi theo lượt

*Soạn 07/12/2026, thread "Tự kiểm trước khi báo xong", nhánh `claude/tu-kiem-tra`. Nhánh đã gộp
`claude/deploy-product` @ `e1e76dc` (gồm P1 + P3), tức đúng bản sắp phát hành. Đây là bước đo và lập kế hoạch,
**chưa sửa code tính năng**. Đợt 1–3: [`ke-hoach-giam-token-tool.md`](ke-hoach-giam-token-tool.md).*

## 1. Cách đo

- **Script `agent/src/dev/measureTurns.ts`** (mới): chạy trợ lý thật (CLI thật, tool thật, hook Stop thật) với một API
  giả đặt trên máy.
  - API giả trả lời theo kịch bản: lần lượt gọi những lệnh mà Claude thường gọi.
  - Plugin giả trả kết quả có cỡ thật, theo đúng định dạng của plugin C#. Ví dụ: `list_layers` của bản vẽ 150 layer,
    `list_entities` 200 đối tượng, ảnh 1024×640.
  - Script ghi lại mọi request, kể cả request phụ mà SDK tự gửi.
  - Không cần khóa API, không tốn tiền.
- **Đơn vị so sánh: "token quy đổi"** = số token input không cache có cùng giá. Bảng giá Opus 5.5:

  | Loại token | Quy đổi |
  | --- | --- |
  | Đọc từ cache | 0,05 |
  | Ghi cache (CLI dùng TTL 1 giờ) | 2 |
  | Output | 5 |

  Cách tính: phần nào request trước đã gửi thì tính là đọc cache, phần mới thì tính là ghi cache.
- **Token đếm bằng bộ đếm công khai của Anthropic.**
  - Đây là bộ đếm cũ; model hiện nay đếm nhiều hơn khoảng 1–1,35×. Tiếng Việt có dấu tốn token: khoảng 2 ký tự mỗi
    token.
  - Ảnh tính bằng rộng × cao / 750.
  - **Chưa đo token suy nghĩ của Claude** (effort `medium`), vì phần này chỉ có trên máy thật. Xem mục 5.
- **Chạy lại:**

  ```text
  cd agent && npm run build && npm i --no-save @anthropic-ai/tokenizer
  npm run measure-turns
  ```

  Thêm `MEASURE_ONLY=3` để chỉ chạy một kịch bản.

**4 kịch bản**, đều có Ghi chú dự án khoảng 400 ký tự và tỷ lệ 1:100:

| | Kịch bản | Lượt | Request chính |
| --- | --- | ---: | ---: |
| A | Vẽ mặt bằng với skill `ve-kien-truc`. Lượt 1 hỏi thông số; lượt 2 vẽ (tường đôi, cửa, chữ, dim), tự kiểm, chụp ảnh, gợi ý | 2 | 11 |
| B | Rà soát file lớn (150 layer, 12.000 đối tượng, 80 block) với skill `kiem-tra-cau-truc-ban-ve` | 1 | 7 |
| C | Sửa hàng loạt 180 chữ. Lượt 1: thẻ xác nhận; lượt 2: sửa, tự kiểm | 2 | 8 |
| D | Chat dài: 12 lượt nhỏ, mỗi lượt vẽ thêm một hình và ghi kích thước | 12 | 48 |

## 2. Số đo

### 2.1 Chi phí theo phần (token quy đổi, có cache)

| Phần | A | B | C | D (12 lượt) |
| --- | ---: | ---: | ---: | ---: |
| Cố định: tool + system prompt | 33,4k | 30,7k | 31,4k | 58,0k |
| Nhắc của SDK (môi trường, tên tool hoãn nạp) | 4,0k | 3,6k | 5,9k | 10,9k |
| Tin người dùng + preamble (Ghi chú dự án…) | 1,3k | 0,6k | 1,3k | 11,0k |
| Skill nạp vào | **22,0k** | 5,0k | – | – |
| Schema tool nạp thêm (P3) | 2,5k | 1,8k | 0,6k | – |
| Kết quả lệnh (chữ) | 3,1k | **47,7k** | **26,7k** | 2,9k |
| Ảnh | 1,8k | – | – | – |
| Lệnh Claude viết, nằm lại trong lịch sử | 3,1k | 0,2k | 9,5k | 5,2k |
| Output của Claude (chưa gồm suy nghĩ) | 5,3k | 0,9k | **22,7k** | 9,8k |
| **Request phụ của SDK:** đặt tên phiên | 2,2k | 1,1k | 2,2k | **13,5k** |
| **Request phụ của SDK:** gợi ý câu tiếp theo | 5,4k | 5,2k | 4,6k | **21,7k** |
| **Tổng** | **84k** | **97k** | **105k** | **133k** |
| *So sánh: không có cache* | *292k* | *187k* | *236k* | *922k* |

### 2.2 Những điều số đo cho thấy

1. **Request phụ của SDK chiếm khoảng 1/3 chi phí mỗi lượt nhỏ** (kịch bản D: 2,9k trên 8,5k token quy đổi mỗi lượt).
   - **Đặt tên phiên:** SDK gửi một request đặt tên cho mọi tin nhắn, khoảng 1,1k token và không có cache. Plugin
     không dùng tên này, vì đoạn chat đã đặt theo bản vẽ.
   - **Gợi ý câu tiếp theo** (`promptSuggestions`): sau mỗi lượt, SDK gửi lại cả đoạn chat (đọc từ cache) kèm một
     hướng dẫn. Nó trùng việc với lệnh `suggest_next_steps` mà Claude đã gọi.
2. **Phần cố định vẫn lớn nhất ở lượt nhỏ.**
   - Mỗi request gửi kèm khoảng 15,8k token: tool lõi 9,6k, system prompt 3,8k, nhắc của SDK khoảng 2,5k.
   - Đọc từ cache thì mỗi request tốn khoảng 0,8k. Một lượt nhỏ có 4 request, tức khoảng 3,2k.
   - Lượt đầu của mỗi đoạn chat phải ghi cache phần này với giá 2×, tức khoảng 32k (A, B, C, và lượt 1 của D).
3. **Kết quả lệnh đọc bản vẽ lớn là phần nặng nhất ở việc rà soát.**
   - Kịch bản B: `list_entities` 10,2k token (200 đối tượng), `list_layers` 7,6k (150 layer), `count_entities` 2,0k,
     `list_block_defs` 2,0k.
   - Kết quả nằm lại trong lịch sử, nên mọi request sau đều đọc lại.
4. **Sửa hàng loạt tốn nhiều ở phía Claude viết ra.** Để sửa 180 chữ, Claude phải viết một `batch_execute` 180 dòng:
   khoảng 4,4k token output (giá 5×, tức 22k), rồi nằm lại trong lịch sử.
5. **Skill nạp một lần nhưng to.**
   - `ve-kien-truc` (18,8k ký tự tiếng Việt) bằng khoảng 9k token. Ghi cache lần đầu tốn khoảng 18k, sau đó mỗi
     request đọc lại khoảng 0,45k.
   - `kiem-tra-cau-truc-ban-ve` khoảng 2,2k token.
6. **Ảnh không đáng lo.** Ảnh 1024×640 bằng khoảng 870 token; ghi một lần khoảng 1,8k, sau đó mỗi request đọc lại 44.
7. **Chat dài: lịch sử không bao giờ tự nén, và là nguy cơ lớn nhất về lâu dài.**
   - Model có cửa sổ 1M token, CLI chỉ tự nén ở **967.000 token** (đọc bằng `getContextUsage`).
   - Đặt `CLAUDE_AUTOCOMPACT_PCT_OVERRIDE=10` **không** hạ được ngưỡng: đã thử tới 163k token mà không nén.
   - Gửi lệnh `/compact` như một tin nhắn thì **nén được**: đã thử, 158k token còn 0,35k.
   - Mỗi bản vẽ giữ một đoạn chat qua nhiều ngày, nên lịch sử cứ lớn dần:

     | Lịch sử | Mỗi request | Mỗi lượt nhỏ | Lần đầu mở lại sau hơn 1 giờ (cache đã hết) |
     | ---: | ---: | ---: | ---: |
     | 20k | +1k | +4k | +40k |
     | 50k | +2,5k | +10k | +100k |
     | 100k | +5k | +20k | +200k |
     | 200k | +10k | +40k | +400k |

     *Số tính bằng công thức từ giá cache: đọc lịch sử 0,05× mỗi request; khi cache đã hết, ghi lại cả lịch sử 2×.*
     Một ngày làm việc có vài lượt vẽ hay rà soát là đủ đẩy lịch sử lên 50–100k. Khi đó mỗi lượt nhỏ đắt gấp 2–3 lần
     một lượt trong đoạn chat mới, và **mỗi sáng mở lại tốn 100–200k**, ngang 12–24 lượt nhỏ.
8. **Cache vẫn rất quan trọng.** Không có cache thì kịch bản D tốn 922k thay vì 133k.

## 3. Các phương án

Xếp theo tiết kiệm. Ước tiết kiệm dựa trên số đo ở mục 2.

| # | Phương án | Tiết kiệm (ước) | Rủi ro chất lượng | Công |
| --- | --- | --- | --- | --- |
| **T1** | Đặt `title` cố định cho phiên SDK (tên bản vẽ), nên SDK thôi gửi request đặt tên ở mỗi tin nhắn. Đã thử: 3 tin nhắn, 3 → 0 request | ~1,1k mỗi lượt; D −10% | Không có: plugin không dùng tên phiên của SDK | 15 phút, 1 file |
| **T2** | Tắt `promptSuggestions` của SDK; giữ nút gợi ý do Claude tạo bằng `suggest_next_steps` | ~1,8k mỗi lượt; D −16% | Thấp: mất gợi ý dự phòng ở lượt Claude quên gọi `suggest_next_steps` | 15 phút |
| **T3** | Tự thu gọn chat dài: khi lịch sử vượt ~60k token, cuối lượt (lúc cache còn nóng) trợ lý tự gửi `/compact` kèm hướng dẫn giữ thông số đã xác nhận, việc đang dở và handle chính. Khung chat vẫn hiện đủ lịch sử | Chat 100k: ~−20k mỗi lượt; −200k mỗi lần mở lại hôm sau. Mỗi lần nén tốn ~20k | Trung bình: Claude quên chi tiết cũ. Đỡ được nhờ thông số lưu riêng (`set_chat_standard`), Claude luôn đọc lại bản vẽ, và hướng dẫn tóm tắt | 2–3 giờ, cần thử thật |
| **T4** | Kết quả lệnh đọc gọn hơn: `list_layers` bỏ trường đang ở giá trị mặc định; `list_entities` mặc định 50 thay vì 200 và làm tròn số; `count_entities` / `get_drawing_info` theo layer chỉ lấy 30 dòng lớn nhất; `list_block_defs` gọn | B: kết quả lệnh −60%, tức −29k (B −30%); C −6k | Thấp–trung bình: Claude phải lấy thêm trang khi cần đủ danh sách | 2–3 giờ (plugin C# + test) |
| **T5** | Một lệnh sửa nhiều đối tượng: `edit_text` nhận `handles[]` + giá trị chung, như `set_entity_props` đã làm được | C: −4,4k token output, tức ~−30k (C −28%) | Thấp | 1–2 giờ |
| **T6** | P2 cũ: rút mô tả 31 tool lõi và system prompt (phần cố định 15,8k → ~12k token) | ~0,8k mỗi lượt nhỏ; −8k ở lượt đầu mỗi đoạn chat | Thấp–trung bình: chọn tool kém đi nếu cắt quá tay | 2–3 giờ |
| **T7** | Skill gọn hơn: tách phần chính và phụ lục (Claude chỉ đọc phụ lục khi cần). `ve-kien-truc` 9k → ~5k token | ~−8k mỗi đoạn chat dùng skill | Trung bình | Thuộc thread **Nghiên cứu Skill**; đề xuất chuyển việc |
| **T8** | Ghi chú dự án chỉ gửi ở tin đầu của phiên, khi ghi chú đổi, và sau mỗi lần nén (hiện gửi lại ở mọi tin) | Ghi chú 200 token: −0,4k mỗi lượt; ghi chú 2k token: −4k mỗi lượt | Thấp–trung bình | 1 giờ |
| **T9** | Ảnh tự soát 768 px thay vì 1024 | ~−0,8k mỗi ảnh | Thấp–trung bình: chữ nhỏ khó đọc hơn | 30 phút |

**Đã cân nhắc, không đề xuất:**

- **Cache 5 phút thay vì 1 giờ:** ghi rẻ hơn (1,25× so với 2×), nhưng mất cache mỗi lần cậu nghỉ hơn 5 phút giữa hai
  lượt, mà khi vẽ thì việc này thường xảy ra.
- **Biến `CLAUDE_AUTOCOMPACT_PCT_OVERRIDE`:** đã thử, không có tác dụng ở SDK 0.3.318.
- **Hạ mức suy nghĩ (effort):** ảnh hưởng chất lượng, không thuộc phạm vi giảm token "không mất gì".

## 4. Đề xuất làm gì trước

| Đợt | Gồm | Vì sao | Sau đợt (ước) |
| --- | --- | --- | --- |
| **4a** | T1 + T2 + T5 | Gần như không rủi ro, công ít (khoảng 2,5 giờ, 1 lần CI) | Lượt nhỏ D: 8,5k → **5,6k** (−34%); C −35%; A −9%; B −7% |
| **4b** | T4 (+ T8) | Đánh vào việc rà soát file lớn, loại việc tốn nhất hiện nay | B: 97k → **~62k** (−36% tính cả 4a) |
| **4c** | T3 | Tiết kiệm lớn nhất về lâu dài, nhưng cần thử thật kỹ | Chat dài: mỗi lượt không đắt dần nữa; mở lại hôm sau không còn mất 100–200k |
| Sau | T6, T9; T7 chuyển thread Nghiên cứu Skill | Tiết kiệm nhỏ hơn hoặc thuộc thread khác | |

## 5. Giữ chất lượng và thử thật

- **Test tự động** (mỗi đợt):
  - Cấu hình phiên có `title`; `promptSuggestions` tắt.
  - System prompt vẫn yêu cầu `suggest_next_steps`.
  - Định dạng kết quả gọn của plugin (test lõi C#) vẫn đủ trường để tự kiểm và skill dùng.
  - `edit_text` nhiều handle cho ra cùng kết quả như batch.
  - T3: chỉ nén khi vượt ngưỡng và chỉ ở cuối lượt.
  - Chạy lại `npm run measure-turns` và `npm run measure-prompt` để ghi số trước / sau.
- **Thử thật trên máy cậu** (thêm phần mới vào `docs/checklist-thu-that.md` khi làm):
  - Làm lại các kịch bản như trên, rồi bấm ⚙ ▸ **Gửi báo cáo lỗi**.
  - Tớ đọc các dòng `usage: input …, cache read …, cache write …, output …, tool searches …` trong log để so trước /
    sau, gồm cả token suy nghĩ thật mà API giả không đo được.
  - Tỷ lệ `cache read` / tổng phải cao (≥ 80% ở lượt thứ 2 trở đi).
  - Riêng T3: hỏi lại thông số đã chọn sau khi nén, Claude phải trả lời đúng.
- **Lưu ý:** dòng `usage` hiện chỉ ghi request chính. Nếu cần, ở đợt 4a tớ thêm số request phụ vào log.

## 6. Chi phí của việc đo này

- Khoảng 2,5 giờ. Không chạy CI, vì chỉ thêm script trong `agent/src/dev/` và tài liệu.
- Tốn nhất: dựng API giả chạy theo kịch bản, chạy 4 kịch bản (mỗi lần 8–10 phút), và dò ra hai loại request phụ của
  SDK cùng ngưỡng nén.
- Không xem được số token chính xác của việc này.

## 7. Đã làm đợt 4a (07/12/2026)

Chủ dự án duyệt **chỉ đợt 4a = T1 + T2 + T5** (qua luồng chính, 07/12). Các phương án T3, T4, T6–T9 chưa làm.

- **T1** (`agent/src/agent/session.ts`): đặt `title` cho phiên SDK, là `ClaudeCAD · <tên bản vẽ>` (khi chưa biết bản
  vẽ thì `ClaudeCAD`). SDK thôi gửi request đặt tên ở mỗi tin nhắn. Khung chat không dùng tên này.
- **T2**: `promptSuggestions: false`. Nút gợi ý vẫn do Claude tạo bằng `suggest_next_steps`, vì system prompt vẫn yêu
  cầu. Gợi ý của SDK nếu còn tới (phiên cũ) vẫn hiện như trước.
- **T5**:
  - `edit_text` nhận `handles[]` cùng một thay đổi chung (`EditText` trong `plugin/…/Drawing/ModifyTools.cs`), giống
    `set_entity_props`.
  - Mô tả tool dặn Claude dùng một lệnh thay cho một batch nhiều `edit_text`.
  - Thẻ xác nhận đếm số đối tượng y như batch: `confirmation.ts`.
- **Log `usage`:** không thêm số request phụ, vì sau T1 + T2 không còn request phụ nào. Trợ lý cũng không thấy
  request phụ của CLI.
- **Test:**
  - mới: `agent/test/tokenRound4.test.ts` (5): `title`; `promptSuggestions` tắt và system prompt vẫn yêu cầu
    `suggest_next_steps`; schema `handles`; đếm xác nhận bằng batch; ngắn hơn batch ít nhất 4 lần;
  - sửa: `v06.test.ts` chuyển sang khẳng định gợi ý của SDK đã tắt.
- `measureTurns.ts`: kịch bản C sửa 180 chữ bằng một `edit_text`.

**Số trước / sau** (`npm run measure-turns`, token quy đổi có cache):

| | Trước 4a | Sau 4a | Thay đổi |
| --- | ---: | ---: | ---: |
| A. Vẽ mặt bằng | 84,2k | 76,6k | −9% |
| B. Rà soát file lớn | 96,9k | 90,5k | −7% |
| C. Sửa hàng loạt 180 chữ | 104,9k | 72,6k | −31% |
| D. Chat 12 lượt | 133,2k | 98,0k | −26% |
| Một lượt nhỏ (D, từ lượt 2) | ~8,6k | ~5,7k | −34% |
| Request phụ của SDK (cả 4 kịch bản) | 38 | 0 | |
| Phần cố định mỗi request (`npm run measure-prompt`) | 52.528 ký tự | 52.558 ký tự | +30 (mô tả `edit_text`) |

**CI Windows** run 47819532614 (`release: false`, commit `3873e3a`) xanh.

**Thử thật:** phần **N** (N1–N4) của `docs/checklist-thu-that.md`, mã gốc `T4A-1` … `T4A-4` trong `test-log.md`.

## 8. Nút "Nén ngay" khi hội thoại vượt 600k token (07/12/2026)

Chủ dự án yêu cầu đích danh (qua luồng chính, 07/12). Đây là bản **bấm tay**; nén tự động (T3, đợt 4c) vẫn chưa duyệt.

**Cập nhật 23/12/2026 (FB-20): nén tự động.** Vượt ngưỡng (vẫn 600k) thì plugin tự nén ngay sau lượt, không hỏi, không khóa ô nhập: tin gửi lúc đang nén được xếp hàng,
nén xong tự gửi. Lỗi thì báo và để nút *Nén ngay*; chỉ tự thử lại sau lượt kế. Mở lại đoạn chat dài thì chưa nén, chỉ hiện nút. Các dòng dưới về "hiện thẻ một lần" và "khóa
ô nhập" là của bản cũ.

- **Trợ lý** (`agent/src/agent/session.ts`, `ipc/protocol.ts`):
  - **Kích thước hội thoại thật:** `turn_end` mang thêm `context_tokens`, tức kích thước hội thoại sau lượt: input của
    request cuối (gồm cả cache) cộng output của nó. Số `usage` cũ là tổng mọi request của lượt, nên không dùng được.
  - **Lệnh `compact` từ plugin:** gửi `/compact` kèm hướng dẫn giữ thông số, việc đang dở, layer / style / handle chính
    (`COMPACT_INSTRUCTIONS`) như một tin ẩn. Bản tóm tắt không bị stream ra như câu trả lời, và việc nén không tính là
    một lượt.
  - **Kết quả:** trả `compact_end` kèm `pre_tokens` / `post_tokens`, lấy từ `compact_boundary` của SDK.
  - **Từ chối:** khi đang có lượt chạy hoặc chưa có hội thoại.
  - **Hủy:** khi chuyển hội thoại, mở chat mới, hoặc tiến trình Claude kết thúc. Lúc đó plugin luôn được mở khóa.
- **Lõi** (`Core/CompactAdvice.cs`):
  - `Threshold = 600_000`, có tên riêng nên dễ chỉnh; không thêm mục cài đặt.
  - `OnSize`: hiện thẻ một lần mỗi lần vượt ngưỡng; không hiện khi đang chạy lượt; hiện lại sau khi đã nén rồi lại
    vượt ngưỡng, hoặc khi mở lại đoạn chat (thẻ cũ đã mất).
  - Kích thước hội thoại được lưu trong file chat (`context_tokens`).
- **Plugin:**
  - `ChatController.Compact.cs` (file mới, đã thêm vào bảng của `docs/ux-autocad.md` mục 15), thẻ `AddCompactCard` /
    `RemoveCompactCard` trong `UI/ChatControl.History.cs`, `SetCompacting` trong `UI/ChatControl.Compact.cs`.
  - Trong lúc nén: khóa ô nhập, nút Gửi và nút của thẻ; dòng trạng thái ghi "● Đang nén hội thoại…".
  - Xong: báo "✓ Đã nén: …k → …k token" (lưu vào lịch sử chat). Lỗi: báo lỗi, lịch sử giữ nguyên.
  - Quá 5 phút không có trả lời thì tự mở khóa.
- **Test:**
  - lõi `CompactAdviceTests` (5);
  - trợ lý `compact.test.ts` (4): kích thước là request cuối, `/compact` ẩn và không stream tóm tắt, từ chối và báo
    lỗi, giao thức;
  - UI `CompactCardOffersOnceAndLocksInputWhileCompacting`, chạy trên CI Windows.
- **CI Windows:** run 47821185065 đỏ, vì UI test mới kiểm nhầm mọi ô chữ thay vì đúng ô nhập; đã sửa test (`fad39f2`).
  Run 47821984369 (`release: false`) xanh, gồm cả UI test của thẻ.
- **Thử thật:** phần **O** (O1–O6) của `docs/checklist-thu-that.md`, mã gốc `NEN-1` … `NEN-6`.

## 9. Đã làm T4: kết quả lệnh đọc bản vẽ gọn hơn (07/12/2026)

Chủ dự án duyệt T4 (qua luồng chính, 07/12). T3, T6–T9 vẫn chưa làm.

**Quy tắc** (`plugin/…/Core/ResultCompaction.cs`, dùng ở `QueryTools`, `LayerTools`, `BatchAndInfoTools`, `BlockTools`):

| Lệnh | Trước | Sau |
| --- | --- | --- |
| `list_layers` | Mọi trường của mọi layer | Bỏ các trường đang ở mặc định: bật, không đóng băng, không khóa, có in, không hiện hành, linetype Continuous, lineweight default. Kết quả có dòng `defaults` nói rõ điều này. Trạng thái bất thường vẫn hiện đủ |
| `list_entities` | Mặc định 200; số tới 1e-6 | Mặc định **50**, tối đa vẫn 2000, có `offset`. Số làm tròn 0,1 (diện tích tới mm², hướng / tỷ lệ 0,0001). Danh sách bị cắt luôn có `note`: "Only 50 of 340 returned (290 more). Use offset=50…" |
| `get_drawing_info` | `by_layer` 50 layer lớn nhất, không nói phần còn lại | `by_layer` **30** layer lớn nhất, cộng `by_layer_more` (số layer, số đối tượng còn lại, cách lấy đủ) |
| `count_entities` | `by_layer` đủ mọi layer | 30 layer lớn nhất + `by_layer_more`; tham số mới `all_layers: true` để lấy đủ |
| `list_block_defs` | Mọi tag thuộc tính, mô tả đầy đủ | Giữ `name`, `entities` (tìm block nặng), `references` (0 = không dùng), cờ dynamic / xref. Tag thuộc tính tối đa 8 (có `attribute_count` khi bị cắt), mô tả tối đa 80 ký tự |

- **Số đầy đủ vẫn còn:** `get_entity` giữ số đủ (chỉ bảng tóm tắt của `list_entities` mới làm tròn). Bắt điểm tính từ chính
  đối tượng, không từ số trong danh sách. `verify_drawing` đọc đối tượng trực tiếp, không qua các lệnh này.
- **Mô tả tool** đã sửa: `list_entities` mặc định 50, số làm tròn, cách lấy tiếp; `count_entities` / `get_drawing_info` 30
  layer; `list_layers` bỏ trường mặc định; `list_block_defs`.
- **Skill `kiem-tra-cau-truc-ban-ve`** bước 4: câu "so với by_layer" nay dặn gọi `count_entities` với `all_layers: true` khi
  cần đủ mọi layer.
- **Test:**
  - lõi `ResultCompactionTests` (6): làm tròn giữ trường; ghi chú "còn nữa"; layer bất thường vẫn hiện; top 30 và dòng
    gộp; block giữ `entities` / `references`; skill có `all_layers`;
  - trợ lý `readResults.test.ts` (4): mô tả, `all_layers`, không còn chỗ nào hứa "limit 200", skill.

**Số trước / sau** (`npm run measure-turns`; `MEASURE_FORMAT=old` cho định dạng cũ):

| Kịch bản | Trước T4 | Sau T4 | Thay đổi |
| --- | ---: | ---: | ---: |
| B. Rà soát file 150 layer | 97,1k | 63,9k | **−34%** |
| B: kết quả lệnh đọc trong request cuối | 25,9k token | 9,8k token | −62% (`list_entities` 12,4k → 2,7k; `list_layers` 7,6k → 3,3k; `count_entities` 2,0k → 0,4k) |
| C. Sửa hàng loạt 180 chữ | 74,8k | 73,2k | −2% (vẫn cần đủ 180 handle; chỉ được phần làm tròn) |

**Thử thật:** phần **P** (P1–P5) của `docs/checklist-thu-that.md`, mã gốc `T4-1` … `T4-5`.

## 10. Việc A: kết quả lệnh sửa không lặp lại handle Claude vừa gửi (08/12/2026)

Chủ dự án yêu cầu qua luồng chính (08/12), ngoài T1–T9. T3, T6–T9 vẫn chưa làm.

- **Quy tắc** (`agent/src/tools/common.ts`, `resultForClaude`): lệnh nhận `handles[]` mà kết quả trả lại **đúng tập handle
  đó** (không phân biệt hoa thường, thứ tự) thì bản gửi Claude bỏ `handles`, giữ mọi trường khác. Kết quả chưa có số đếm thì
  thêm `count`. Áp cho mọi lệnh cùng kiểu, gồm `move` / `rotate` / `scale` / `mirror` (giữ chỗ) / `erase` /
  `set_entity_props` / `edit_text` / `reset_dynamic_block` / `edit_geometry` (align…) / `match_properties` /
  `set_draw_order` / `trim` / `extend` (khi không sinh đối tượng mới).
- **Giữ nguyên:**
  - handle của đối tượng **mới** (copy, mảng, explode, break, trim tách đoạn…);
  - tập con **khác** đầu vào (join → polyline, union → vùng gốc, stretch chỉ một phần);
  - lệnh chỉ nhận một `handle`.
- **`batch_execute`:** rút gọn từng lệnh con theo tham số của chính nó. Danh sách `handles` chung dựng lại từ phần còn lại
  (chỉ còn handle mới); không còn gì thì bỏ.
- **Handle lỗi:** handle không tồn tại làm cả lệnh báo lỗi `ERROR …` (nêu handle), như trước. Lệnh lỗi trong batch giữ
  nguyên thông báo lỗi.
- **Phần dùng nội bộ không đổi:** plugin vẫn trả đủ `handles`. Cắt bớt chỉ xảy ra trong trợ lý, ngay trước khi gửi Claude.
  - Dòng hoạt động trong khung chat (link bấm tới đối tượng, `summarizeResult`) dùng kết quả gốc.
  - Đếm số lần ghi của bước tự kiểm (`selfCheck`), đối tượng của lượt (`createdHandles` / `affectedHandles`) và macro
    (gọi thẳng plugin) cũng dùng kết quả gốc.
- **Mô tả tool:** `batch_execute` nay nói "handles (created / changed; the handles a call was given are not repeated)".
- **Test:** `agent/test/resultForClaude.test.ts` (4):
  - sửa nhiều đối tượng → chỉ còn số đếm;
  - handle mới / tập con khác / một handle → giữ nguyên;
  - batch;
  - khung chat vẫn nhận đủ handle, lỗi không đổi.

**Số trước / sau** (`MEASURE_ONLY=2 npm run measure-turns`, kịch bản C, 180 chữ):

| | Trước | Sau | Thay đổi |
| --- | ---: | ---: | ---: |
| Cả kịch bản (token quy đổi) | 73 238 | 70 961 | **−3,1%** |
| Kết quả `edit_text` + `set_entity_props` trong request cuối | 553 + 553 | 5 + 5 | −99% |
| Kết quả tool (chữ) trong request cuối | 9 106 | 8 010 | −12% |

Phần còn lớn ở kịch bản C:
- `list_entities` 180 chữ: ~8,0k, cần để Claude biết chữ nào cần sửa.
- Claude gửi 180 handle 3 lần (`request_confirmation`, `edit_text`, `set_entity_props`): ~1,7k.

Hai phần này không cắt được mà không đổi cách làm, ví dụ sửa theo bộ lọc thay vì theo danh sách handle. Việc đó chưa đề
xuất.

## 11. Việc B: log để đo token suy nghĩ trên máy thật (08/12/2026)

Dòng `usage: input …, cache read …, cache write …, output …, tool searches …` có từ P3 (chưa có trong 0.9.13 đã phát hành).
`output` gộp cả phần suy nghĩ lẫn chữ Claude viết và input của tool call.

- **Dòng mới `turn: …`** ngay sau dòng `usage` của cùng lượt (`agent/src/agent/turnStats.ts`), chỉ có số và tên:
  `turn: start new chat|resume|same process, gap <giây từ lượt trước> s, model <model khởi động> (served <model trả lời>),
  effort <mức|default>, requests <số request> (sdk turns N), first request: input …, cache read …, cache write …,
  written: text <ký tự> chars, tool input <ký tự> chars, thinking <số khối> blocks <ký tự> chars`.
  - `start`:
    - `new chat`: lượt đầu của đoạn chat;
    - `resume`: đoạn chat cũ được tiến trình Claude mới mở lại (đổi bản vẽ, khởi động lại);
    - `same process`: lượt tiếp trong cùng tiến trình.
  - `first request`: cache của request đầu lượt. Đây là chỗ thấy phần đầu có dùng chung giữa các đoạn chat hay không
    (việc C).
  - `written`: số ký tự Claude viết ra (chữ trả lời + JSON input của tool call). Không ghi nội dung chat, input hay kết quả
    tool; test kiểm điều này.
  - `thinking … chars`: chữ suy nghĩ API trả về (tóm tắt hoặc rỗng), **không phải** số token tính tiền.
- **Đọc log:** `cd agent && npm run build && npm run read-usage -- <thư mục log hoặc file sidecar-*.log>` (`src/dev/readUsage.ts`).
  - In một bảng mỗi lượt: start, gap, model, effort, số request, input / cache read / cache write / output.
  - Thêm 3 cột ước: phần nhìn thấy, suy nghĩ = output − nhìn thấy, tỷ lệ cache read.
  - Thêm cache read / write của request đầu ở mỗi lượt `new chat` / `resume`, kèm cảnh báo khi resume không đọc được gì
    từ cache.
  - Log cũ không có dòng `turn:` vẫn đọc được, chỉ thiếu cột ước.
- **Cách ước phần nhìn thấy:** chữ tiếng Việt ~1,5 ký tự / token, JSON ~2,6 ký tự / token, đo bằng
  `@anthropic-ai/tokenizer` (tokenizer cũ).
  - Model hiện tại có thể tốn tới ~1,35× token cho cùng đoạn chữ, nên dòng tổng in thêm mức suy nghĩ tối thiểu.
  - Sai số chủ yếu ở lượt ngắn; số tổng nhiều lượt đáng tin hơn.
- **Test:**
  - `session.test.ts`: dòng `turn:` đúng cho đoạn chat mới / cùng tiến trình / resume, có effort, không có chữ chat.
  - `turnStats.test.ts` (2): đọc log, log cũ, bảng và cảnh báo.
- **Thử thật:** phần **Q** của `docs/checklist-thu-that.md` (Q2–Q6, mã `TOK-2` … `TOK-6`). Sau khi chủ dự án gửi file báo
  cáo lỗi, tớ chạy `read-usage` rồi ghi số vào mục này.

## 12. Việc C: cache dùng chung giữa các bản vẽ (08/12/2026, mới kiểm, chưa sửa)

**Cách kiểm:** `agent/src/dev/compareCachePrefix.ts`, chạy `node dist/dev/compareCachePrefix.js [thư mục]` sau khi build.
- Script chạy **một** `AgentSession` như plugin: một tiến trình trợ lý, một thư mục làm việc, đổi đoạn chat theo bản vẽ.
- API giả chỉ trả "ok". Thứ tự lượt:
  1. A1: bản vẽ A, đoạn chat mới.
  2. A2: lượt 2 của A.
  3. B1: bản vẽ B, đoạn chat mới.
  4. C1: bản vẽ C, đoạn chat mới, bộ skill khác.
  5. A3: quay lại A (resume).
- Script so từng byte theo thứ tự API dùng để cache (tools → system → messages) và in:
  - vị trí khác nhau đầu tiên;
  - các điểm `cache_control` nằm trước vị trí đó;
  - các phần khác nhau giữa các lượt.

**Kết quả** (SDK đang dùng, khóa API giả):

| Phần đầu request | Kích thước | A1 vs B1 / C1 (2 bản vẽ) | Cùng tiến trình / resume |
| --- | ---: | --- | --- |
| Tool lõi (schema) | ~9,8k | giống hệt | giống hệt |
| `system[0]`: dòng `x-anthropic-billing-header: cc_version=2.1.318.<3 ký tự>; cc_entrypoint=sdk-ts;` | ~25 | **khác**: 3 ký tự cuối đổi theo đoạn chat (`524` / `e5a` / `63d`), giữ nguyên trong cùng đoạn chat kể cả resume | giống |
| `system[1]` (câu giới thiệu SDK) + `system[2]` (system prompt ClaudeCAD), 2 điểm cache ở ~9,9k và ~13,8k | ~4,0k | giống hệt | giống hệt |
| Tin đầu của người dùng (tên bản vẽ, tỷ lệ, ghi chú, lời nhắn) | 0,1–0,3k | khác (đúng là riêng từng bản vẽ) | giống |
| Khối nhắc của SDK sau tin đầu: thư mục làm việc, hệ điều hành, model, tên tool hoãn nạp, danh sách skill; điểm cache thứ 3 | ~1,2k | giống khi cùng bộ skill; **khác** khi bộ skill khác (C1). Nằm sau tin đầu nên đằng nào cũng không dùng chung | giống |

Không thấy ngày giờ, tên bản vẽ hay thứ tự tool khác nhau ở phần đầu. Thư mục làm việc là một cho mọi bản vẽ.

**Kết luận:**
- **Cùng đoạn chat** (lượt sau, resume khi đổi bản vẽ rồi quay lại): phần đầu giống hệt tới hết request trước, nên đọc được
  toàn bộ từ cache nếu còn hạn.
- **Hai bản vẽ khác nhau:** ~13,8k (tool + system prompt) giống từng byte, **trừ** dòng ghi nhận nguồn gọi ở `system[0]`.
  Dòng này nằm trước cả hai điểm cache.
  - Nếu API tính dòng này vào khóa cache thì đoạn chat mới của bản vẽ khác **không** dùng lại được 13,8k: mỗi đoạn chat
    mới ghi cache lại.
  - Dòng này do chính Claude Code thêm và API đọc riêng để ghi nhận nguồn gọi. Nhiều khả năng API bỏ nó ra khi tính cache
    (nếu không, mọi phiên Claude Code mới đều mất cache phần đầu), nhưng không xác nhận được bằng API giả.
- **Thời hạn cache:** request gửi `cache_control: {"type": "ephemeral"}` không kèm `ttl`, tức **5 phút** khi dùng API key
  (khóa giả). Với đăng nhập claude.ai, CLI có thể dùng thời hạn khác; log thật (cột gap và cache read của request đầu) sẽ
  cho biết.

**Xác nhận bằng số thật** (log của việc B, các bước Q3–Q5 của checklist):
- Đoạn chat mới của bản vẽ thứ hai mở trong thời hạn cache: `first request: cache read` ≈ 13,8k nghĩa là đã dùng chung,
  không cần sửa. Nếu ≈ 0 và `cache write` ≈ 15k thì không dùng chung.

**Phương án nếu log cho thấy không dùng chung** (chờ chủ dự án duyệt, chưa làm):

| | Phương án | Tiết kiệm (ước) | Rủi ro |
| --- | --- | --- | --- |
| C-1 | Đặt biến `CLAUDE_CODE_ATTRIBUTION_HEADER=0` cho tiến trình Claude của trợ lý: CLI thôi thêm dòng `system[0]`, phần đầu giống hệt giữa các bản vẽ | Mỗi đoạn chat mới trong thời hạn cache: ~13,8k ghi cache thành đọc cache, ≈ 13,8k × (1,25 − 0,1) ≈ 16k token quy đổi với cache 5 phút, ≈ 13,8k × (2 − 0,1) ≈ 26k với cache 1 giờ. Ví dụ 10 đoạn chat mới / ngày ≈ 160k–260k | Dòng này dùng để ghi nhận nguồn gọi (phiên bản, `sdk-ts`, Project). Tắt đi có thể ảnh hưởng thống kê / báo cáo sử dụng theo Project của tổ chức. Chưa biết có ảnh hưởng hạn mức hay không. Cần một bộ cài thử và so log trước / sau |
| C-2 | Không làm gì | 0 | Không |

Khối nhắc ~1,2k sau tin đầu khác nhau theo bộ skill. Khối này nằm sau tin đầu của người dùng, nên không có cách dùng
chung giữa các đoạn chat; không đề xuất sửa.

## 13. Việc D: đo bằng API thật trên đám mây (08/12/2026, đã hủy)

**Đã hủy (08/12/2026) theo quyết định của chủ dự án:** không nhập key, không đo bằng API thật. Script `measureReal.ts`
để lại, chưa từng chạy với key thật. Phương án C-1 (mục 12) chỉ ghi nhận, không làm. Phần dưới giữ để tham khảo.

Chủ dự án chọn đo số thật trên đám mây bằng API thật, với bản vẽ giả lập; không phát hành bản thử.

**Script:** `agent/src/dev/measureReal.ts`, chạy bằng `cd agent && npm run build && npm run measure-real -- [thư mục]`.
- Dùng plugin giả của `measure-turns` (kết quả bản vẽ cỡ thật) và lời nhắn của các kịch bản A–D. Claude tự quyết lệnh
  gọi, không có kịch bản sẵn.
- Model và effort mặc định của plugin: `claude-opus-5-5`, effort mặc định của model. Đổi bằng `CLAUDECAD_MODEL` /
  `CLAUDECAD_EFFORT`.
- **Một** `AgentSession` cho mọi đoạn chat, như plugin:
  - mỗi kịch bản là đoạn chat mới của một bản vẽ khác, chạy ngay sau kịch bản trước;
  - cuối cùng quay lại đoạn chat đầu (resume).
  - Request đầu của mỗi đoạn chat cho biết phần cố định có được đọc từ cache hay không (mục 12).
- **Bộ nhỏ `MEASURE_SET=cache`** (3 lượt ngắn): đoạn chat X, ngay sau đó đoạn chat Y của bản vẽ khác, rồi resume X. Chạy
  bộ này trước để ước chi phí.
- **Tùy chọn:**
  - `MEASURE_ONLY=0,2`: chọn kịch bản;
  - `MEASURE_TURNS=4`: tối đa số lượt mỗi kịch bản (mặc định 4, nên D 12 lượt chỉ chạy 4);
  - `MEASURE_BUDGET_USD=5`: trần chi phí, mặc định 5.
- **Trần chi phí:** cộng `total_cost_usd` của CLI theo từng lượt (tính riêng từng đoạn chat, kể cả khi resume). Script
  dừng trước lượt có thể làm vượt trần (đã tiêu + 1,5 × lượt đắt nhất). CLI không báo chi phí thì dừng ngay sau lượt đầu.
- **Ghi theo lượt** (`real.md`, `real.json`, `usage.log` trong thư mục kết quả):
  - input, cache read, cache write, output, số request;
  - cache read / write của request đầu;
  - ước phần nhìn thấy và phần suy nghĩ (cách ước như mục 11);
  - chi phí USD.
- **Bí mật:**
  - key đọc từ `CLAUDECAD_MEASURE_API_KEY`, chỉ gán sang `ANTHROPIC_API_KEY` cho tiến trình Claude của trợ lý;
  - mọi biến `CLAUDE*` / `ANTHROPIC_*` khác bị xóa khỏi môi trường của lần chạy, `HOME` là thư mục tạm;
  - script không in key, không ghi request / response;
  - chỉ giữ các dòng log `usage:` / `turn:` (chỉ có số), vẫn lọc key thêm một lần.
- **Chạy thử khô** (`MEASURE_BASE_URL=http://127.0.0.1:<cổng>` với API giả cục bộ, key giả): đủ 3 lượt.
  - Chi phí cộng đúng, kể cả lượt resume.
  - Kiểm lại: không file kết quả nào chứa key.

**Kết quả:** không có (đã hủy). Kế hoạch cũ, không làm nữa:
1. chạy `MEASURE_SET=cache` để ước chi phí;
2. chạy A–D (mỗi kịch bản tối đa 4 lượt) trong trần 5 USD;
3. ghi bảng số thật vào đây, kèm so với số API giả, tỷ trọng suy nghĩ, kết luận cache giữa các bản vẽ và tổng chi phí.
