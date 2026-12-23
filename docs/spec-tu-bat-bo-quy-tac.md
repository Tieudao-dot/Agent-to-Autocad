# FB-19: tự bật mọi bộ quy tắc của dự án, nhãn .doc / .dwg

Nguồn: thread QnA chuyển 23/12/2026. Nguyên văn.

**Chủ dự án yêu cầu** (thay cho ý ban đầu "cho chọn nhiều bộ thay vì một"):
- Các file thêm vào thư mục hoặc thêm vào dự án đều **tự động bật mọi bộ quy tắc làm việc đã tạo trước đó**.
- Bộ tạo từ tài liệu mang nhãn **".doc"**; bộ tạo từ bản vẽ mang nhãn **".dwg"**.

## Hiện trạng (QnA đọc @d999b1c)
- Mỗi đoạn chat chỉ giữ một bộ: `ChatStore.RuleSetId` (+ `RulesOn`); menu `ShowRuleSetMenu` chọn một bộ.
- `ChatController.Folder.cs` dòng 236, 252, 326, 358 đặt `RuleSetId = null`, `RulesOn = false` theo **FB-4 R5 "không tự áp dụng bộ quy tắc nào"**. FB này **đảo quy ước đó**.
- `RuleSet` chưa có trường loại nguồn. Từng `Rule` có `SourcePath`, suy được từ đuôi file.
- Bộ có `ReviewReason` (nhận từ máy khác) hiện không dùng tới khi duyệt.

## Yêu cầu
1. **Nhiều bộ cùng bật:** thay `RuleSetId` bằng danh sách `rule_set_ids`; file chat cũ thì `rule_set_id` cũ thành phần tử đầu.
2. **Tự bật:**
   - gắn dự án / thêm thư mục vào dự án / thêm file vào thư mục / bản vẽ mới / chat mới trong dự án: mọi bộ của dự án bật sẵn;
   - bộ tạo sau đó tự bật cho các đoạn chat đang gắn dự án.
3. **Ngoại lệ, không tự bật:**
   - bộ "⚠ cần xem lại" (chưa duyệt), vì an toàn;
   - quy tắc lẻ `Enabled = false` vẫn tắt.
4. **Nhãn nguồn:**
   - thêm trường loại nguồn cho bộ, đặt lúc tạo: từ tài liệu (pdf / docx / xlsx / txt…, nhập file quy tắc) là `.doc`; từ bản vẽ (dwg / dxf, `folder_cad_standard`) là `.dwg`;
   - bộ cũ suy theo đuôi `SourcePath`; lẫn cả hai thì mang cả hai nhãn;
   - nhãn hiện ở chip, menu, bảng duyệt quy tắc, popup trái quy tắc, báo cáo kiểm bản vẽ.
5. **Tắt bớt:** menu 📏 thành danh sách tick, mặc định tick hết, khách bỏ tick bộ không dùng cho đoạn chat đó. Chip hiện "📏 3 bộ" kèm nhãn.
6. **Hai bộ trái nhau cho cùng một thứ** (chủ dự án chưa chốt; QnA đặt theo kiểu FB-6):
   - chưa vẽ, mở popup hiện hai quy tắc kèm tên bộ và nhãn, khách chọn theo bộ nào;
   - nhớ lựa chọn trong đoạn chat.
7. **Cập nhật theo:**
   - thứ tự ưu tiên FB-6 áp cho cả nhóm bộ đang bật;
   - `AddRulesToContext` lấy quy tắc liên quan từ mọi bộ đang bật;
   - kiểm bản vẽ theo bộ quy tắc (spec kiểm tra bản vẽ) chạy trên tất cả bộ đang bật, báo cáo ghi rõ bộ nào.
8. **Test và tài liệu:**
   - test lõi: danh sách bộ, chuyển dữ liệu cũ, suy nhãn, ngoại lệ "xem lại";
   - UI test menu tick;
   - checklist thử thật, `bo-cai/README.md`, sửa ghi chú FB-4 R5 trong spec.

## Tự kiểm
1. Dự án có 2 bộ: một từ QCVN.pdf, một từ bản vẽ mẫu .dwg. Mở bản vẽ mới, gắn dự án.
   - Đúng: cả 2 bộ bật sẵn; chip "📏 2 bộ" có nhãn .doc và .dwg.
2. Thêm thư mục vào dự án, hoặc chép thêm file vào thư mục.
   - Đúng: các bộ vẫn bật.
3. Tạo bộ thứ 3 từ một docx.
   - Đúng: bộ đó tự bật ở các đoạn chat đang gắn dự án, có nhãn .doc.
4. Nhận bộ từ máy khác.
   - Đúng: không tự bật cho tới khi duyệt.
5. Hai bộ trái nhau (tường 200 và 220), nhờ vẽ tường.
   - Đúng: popup hỏi theo bộ nào, chưa vẽ trước khi chọn.
6. Bỏ tick một bộ.
   - Đúng: Claude không dùng bộ đó, kiểm bản vẽ cũng bỏ qua.
