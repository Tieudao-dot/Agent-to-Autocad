# Yêu cầu FB-14 (popup 2 phần) và FB-15 (kiểm tra bản vẽ theo bộ quy tắc)

Nguồn: thread QnA soạn, chuyển 22/12/2026. Nguyên văn; số FB bên dưới là số của QnA (QnA FB-7…FB-12 = FB-9…FB-14 ở sổ việc của thread này).

## FB-14: popup chia 2 phần

Mở rộng FB-8 (QnA; bên thread là FB-10).

YÊU CẦU
1. Mọi chỗ cần chủ dự án xác nhận hoặc trả lời đều hiện popup (như FB-8: hỏi từng câu, rõ ràng, dễ thấy).
2. Thông báo LÀM XONG (lượt vẽ xong, kiểm tra bản vẽ xong, lưu bộ quy tắc xong, xuất file xong, Tự kiểm xong…) CŨNG hiện bằng popup.
3. Bố cục popup chia 2 phần:
   - TRÊN: nội dung giải thích / bối cảnh (bảng, kế hoạch, lý do dừng, danh sách đối tượng, kết quả); cuộn được, có ⤢ (FB-7 QnA).
   - DƯỚI: câu hỏi + nút trả lời + ô "Khác…". Với thông báo xong: tóm tắt + Đóng (và Xem trên bản vẽ / Hoàn tác nếu có).
   - Phần dưới luôn hiện, không bị phần trên đẩy khuất.
4. Khung chat vẫn ghi lại toàn bộ nội dung, câu hỏi, câu trả lời.
5. Popup làm xong KHÔNG tự đóng: chờ bấm Đóng hoặc Esc (chủ dự án chọn).
6. Kế thừa FB-8: không chặn bản vẽ; nổi bật (màu nhấn, icon); trạng thái "⏸ Đang chờ cậu trả lời"; nháy taskbar / thông báo Windows khi AutoCAD ở nền; lỡ đóng popup câu hỏi thì còn thẻ "Có 1 câu hỏi đang chờ".
Đề xuất thêm của QnA (chưa hỏi chủ dự án):
- gộp nhiều popup làm xong liên tiếp vào một popup có danh sách;
- popup câu hỏi luôn trên popup làm xong;
- tùy chọn trong ⚙ để tắt popup làm xong (mặc định bật).
TỰ KIỂM
1) Xóa > 20 đối tượng: popup trên là danh sách / lý do, dưới là Đồng ý / Hủy; chat ghi lại.
2) Vẽ hành lang (không cần hỏi): popup "Đã xong", trên tóm tắt + Tự kiểm, dưới Đóng / Xem trên bản vẽ / Hoàn tác; đứng yên tới khi Đóng.
3) Kế hoạch bảng dài: trên cuộn được, có ⤢; nút dưới luôn thấy.
4) Kiểm tra bản vẽ: kết quả ra popup (trên vi phạm bấm để zoom, dưới Đóng / sửa).
5) Đóng popup, kéo chat lên: đủ nội dung, hỏi, trả lời.
Ghi chú: một kiểu cửa sổ chung với FB-6, FB-7, FB-8 (QnA).

## FB-15: kiểm tra bản vẽ theo bộ quy tắc

Hiện trạng đọc từ code nhánh `claude/thu-muc-lam-viec`, chưa thử trên AutoCAD thật. Mọi ước lượng là thô.

1. MỤC TIÊU
Trước khi báo XONG VIỆC, plugin rà bản vẽ theo TOÀN BỘ quy tắc của bộ đang dùng (cả quy tắc đo trên cả bản vẽ, không chỉ phần vừa vẽ). Còn vi phạm thì CHƯA báo xong: hỏi chủ dự án, chỉ sửa khi được đồng ý, sửa xong kiểm lại.

2. ĐÃ CHỐT (AskUserQuestion 22/12)
1) Loại phép đo: TẤT CẢ. Kích thước, chữ, đếm, khoảng thông thủy (đã có) + khoảng cách giữa đối tượng, mật độ theo diện tích, đường đi thực / thoát nạn (mới). Rà theo mọi quy tắc trong tài liệu, làm bước cuối trước khi báo hoàn thành.
2) Nhận đối tượng: layer + block. Lần đầu Claude đoán theo tên layer / block / hình dạng; POPUP cho chủ dự án xác nhận; lưu kèm bộ quy tắc cho cả dự án.
3) Khi nào chạy: cả ba: (a) tự động trước khi báo xong mọi lượt có vẽ; (b) nút Kiểm tra bản vẽ; (c) trước khi in PDF / lưu bản vẽ.
4) Khi vi phạm: hỏi, sửa khi đồng ý. Popup Sửa tất cả / Chọn từng cái / Giữ nguyên; sửa xong tự kiểm lại.
5) Phạm vi: Model space, block lồng nhau, xref / nền bản vẽ gốc, các layout.
6) Báo cáo: popup 2 phần (FB-12) + đánh dấu trên bản vẽ (layer riêng, xóa bằng một nút).
7) Dung sai: KHÔNG dung sai, so chặt. Chỉ làm tròn 1 mm (1 mm² với diện tích). 1 399 mm với ≥ 1 400 mm là vi phạm.

3. HIỆN TRẠNG CODE (khác spec)
- Phép đo (`Core/RuleCheck.cs`): 4 loại (kích thước một đối tượng; chiều cao chữ; đếm trên layer; khoảng giữa hai đường song song). Thiếu 3 loại mới.
- Dung sai `Tolerance = 0.005` (0,5 %): phải bỏ.
- Nhận đối tượng: chỉ `Rule.Layers` + `SuggestLayers`. Chưa có block, chưa có Claude đoán + popup xác nhận, chưa lưu bảng khớp cho dự án.
- Khi chạy: sau lượt chỉ `perObjectOnly` trên phần vừa vẽ, không chặn báo xong; nút Kiểm tra: vùng chọn hoặc cả Model, tối đa 60 000. Chưa chặn báo xong, chưa chạy khi in / lưu.
- Vi phạm: thẻ kết quả bấm zoom; "Nhờ Claude sửa" chỉ điền câu. Chưa có Sửa tất cả / Chọn từng cái / Giữ nguyên, chưa kiểm lại sau sửa.
- Phạm vi: chỉ Model.
- Chưa đánh dấu trên bản vẽ.
- Hook Tự kiểm (`selfCheck.ts`) đã có: gắn kiểm quy tắc vào cùng hook này.

4. YÊU CẦU CHI TIẾT
4.1 Bảng khớp đối tượng:
- Mỗi đối tượng của quy tắc ánh xạ sang layer và / hoặc tên block (cho phép `CUA-*`) + dạng hình học (polyline kín, hai đường song song, block, chữ, hatch).
- Lần đầu: plugin gửi Claude danh sách layer / block / số đối tượng (không gửi cả bản vẽ); Claude đề xuất; popup xác nhận từng đối tượng (trên: đề xuất + ví dụ bấm zoom; dưới: Đúng / Chọn lại / Không có trong bản vẽ).
- Lưu kèm bộ quy tắc trong `Quy tắc ClaudeCAD`; bản vẽ khác cùng dự án dùng lại; layer mới thì hỏi thêm.
- Không khớp được thì quy tắc vào "Không kiểm được — chưa xác định đối tượng", không đoán bừa.
4.2 Phạm vi đọc:
- Model: toàn bộ, hoặc vùng / đối tượng đang chọn.
- Block lồng nhau: nhiều cấp, đổi tọa độ theo phép biến đổi; ghi "trong block X".
- Xref / nền: đổi đơn vị, tọa độ; vi phạm trong xref CHỈ BÁO, KHÔNG SỬA; ghi "trong nền <file>".
- Layout: chữ, kích thước, khung tên (chủ yếu quy tắc chữ / đếm); ghi tên layout; không kiểm lại Model qua viewport.
- Giữ / tăng giới hạn 60 000; quá thì báo "chỉ kiểm được N / M" và phần chưa kiểm.
4.3 So sánh: đổi ra mm / mm² / cái theo INSUNITS; chữ theo tỷ lệ in. Không dung sai, làm tròn 1 mm. Mỗi dòng: số đo, yêu cầu, chênh lệch.
4.4 Bốn phép đo đã có: giữ, bỏ dung sai, mở rộng phạm vi.
- Kích thước: polyline / đường / cung / tròn / block (khung bao hoặc thuộc tính, tham số động); ví dụ cửa ≥ 900.
- Chữ: Text, MText, chữ dim.
- Đếm: block trên layer.
- Khoảng thông thủy: hai đường song song; ví dụ hành lang ≥ 1 400.
4.5 MỚI, khoảng cách giữa đối tượng: khoảng cách thẳng trong nhóm (đầu báo ≤ 9 m, tới đối tượng gần nhất) hoặc giữa hai nhóm (bình ≤ 20 m tới cửa thoát). Điểm chèn (block) / tâm. Báo cặp vi phạm, zoom tới cả hai.
4.6 MỚI, mật độ theo diện tích: ví dụ ≥ 1 bình / 50 m², ≤ 1 đầu phun / 12 m². Cần ranh giới vùng là polyline kín trên layer đã khớp; không có thì "không kiểm được — thiếu ranh giới phòng". Đếm điểm trong từng vùng, mỗi vùng một dòng; có thể lấy tên phòng từ chữ trong vùng.
4.7 MỚI, đường đi thực (thoát nạn): ví dụ ≤ 25 m tới cửa thoát gần nhất.
- Dựng lưới đi được (vùng trống giữa tường đã khớp; cửa đã khớp là chỗ qua); đường ngắn nhất (bước 100–200 mm) từ điểm mẫu trong phòng tới cửa thoát; báo điểm xa nhất + chiều dài; bấm thì vẽ tạm đường đi trên layer đánh dấu.
- Điều kiện: tường / cửa khớp được; tường khép kín tương đối (khe nhỏ hơn cửa nhỏ nhất). Không thì "không kiểm được" + lý do cụ thể ("tường hở 3 chỗ, bấm để xem").
- Rủi ro cao, làm đợt cuối, cần bản vẽ mẫu. Luôn ghi "Máy ước tính, cần cậu kiểm lại".
4.8 Khi chạy:
- TRƯỚC KHI BÁO XONG (mọi lượt có vẽ / sửa): gắn hook Tự kiểm; chạy đủ quy tắc đo được trên phạm vi 4.2; còn vi phạm thì chưa được báo xong, mở popup 4.9. Vi phạm có từ trước lượt tách nhóm "đã có từ trước", không bắt sửa nếu chọn Giữ nguyên.
- Nút Kiểm tra bản vẽ: vùng chọn, hoặc cả bản vẽ.
- Trước in PDF (`plot_pdf`) và khi lưu: có vi phạm thì popup "Còn N vi phạm. Vẫn in / lưu?" với Vẫn tiếp tục / Xem vi phạm / Hủy; không chặn hẳn việc lưu.
- Bộ tắt hoặc chưa chọn bộ: không chạy, ghi một dòng nhỏ.
4.9 Khi vi phạm:
- Popup 2 phần: trên là bảng nhóm theo quy tắc (đối tượng, nơi Model / block / nền / layout, số đo, yêu cầu, chênh lệch, nguồn; bấm zoom + tô sáng); dưới là Sửa tất cả / Chọn từng cái để sửa (ô tích + "Sửa các mục đã chọn") / Giữ nguyên.
- Trước khi sửa, Claude nêu cách sửa từng mục trong popup và chờ đồng ý.
- Không sửa vi phạm trong xref.
- Sửa xong tự kiểm lại, tối đa 2 vòng; hết vòng thì báo phần chưa sửa được và lý do.
- Giữ nguyên: ghi "chủ dự án chọn giữ nguyên", báo xong kèm vi phạm còn lại.
- Toàn bộ sửa trong một nhóm hoàn tác (U một lần).
4.10 Báo cáo và đánh dấu:
- Popup thêm tóm tắt: số quy tắc kiểm được / đạt / vi phạm / không kiểm được, số đối tượng đã đọc. Nhóm "Không kiểm được" có lý do cụ thể từng quy tắc.
- Đánh dấu: mây đỏ (revcloud) + nhãn ngắn ("Hành lang 1 200 < 1 400 mm · QCVN06 Đ3.2.1") trên layer `CLAUDECAD-KIEMTRA`, đỏ, KHÔNG IN. Chỉ khoanh vi phạm của bản vẽ đang mở, vi phạm trong nền chỉ liệt kê (FB-34, 25/12/2026).
- Nút Xóa đánh dấu (popup + menu 📏); lần kiểm mới thay đánh dấu cũ; đánh dấu ngoài nhóm hoàn tác của lượt vẽ.
- Chat ghi lại tóm tắt + bảng.
4.11 Hiệu năng: chạy nền tới mức có thể; phần phải chạy luồng chính AutoCAD thì chia nhỏ, có tiến độ + nút Dừng; đường đi thực có giới hạn thời gian, quá thì báo "chưa kiểm xong", không treo AutoCAD.

5. CHIA ĐỢT (ước thô, giờ làm của thread)
1) Bỏ dung sai + chạy đủ quy tắc trước khi báo xong (hook) + popup vi phạm Sửa tất cả / Chọn từng cái / Giữ nguyên + kiểm lại + đánh dấu trên bản vẽ: 6–9.
2) Bảng khớp layer + block, Claude đoán, popup xác nhận, lưu theo dự án: 4–6.
3) Block lồng nhau, xref, layout; kiểm khi in / lưu: 5–8.
4) Khoảng cách giữa đối tượng; mật độ theo diện tích: 5–7.
5) Đường đi thực / thoát nạn (rủi ro cao, cần bản vẽ mẫu thật): 10–16.
Tổng ~30–46 giờ + CI. Mỗi đợt kết thúc bằng CI xanh + bộ cài thử nếu chủ dự án yêu cầu.

6. BỘ BẢN VẼ MẪU (bắt buộc)
DWG mẫu (sinh trong `CLAUDECHATSELFTEST` hoặc repo test). Mỗi loại phép đo có chỗ đạt và vi phạm sát ngưỡng (1 399 / 1 400 / 1 401) + kết quả mong đợi so tự động:
- cửa là block và là polyline;
- hành lang hai nét;
- phòng polyline kín (có / không);
- thiết bị trong block lồng nhau;
- tường trong xref;
- chữ trên layout;
- mặt bằng thoát nạn đơn giản (2 phòng, 1 hành lang, 2 cửa thoát).
Thêm 2–3 bản vẽ thật của chủ dự án để thử cuối.

7. TIÊU CHÍ XONG (AutoCAD thật)
1) Vẽ hành lang 1 200 khi quy tắc ≥ 1 400, chọn "Vẽ theo yêu cầu": trước khi báo xong có popup vi phạm; Giữ nguyên thì báo xong kèm vi phạm.
2) Bản vẽ có 1 399 mm: là vi phạm.
3) Layer lạ lần đầu: popup xác nhận khớp; bản vẽ khác cùng dự án không hỏi lại.
4) Sửa tất cả: Claude nêu cách sửa, chờ đồng ý, sửa, kiểm lại, đạt thì báo xong; U một lần quay về trước.
5) Thiết bị trong block lồng nhau và trong xref: được đếm / đo; vi phạm trong xref chỉ báo, không có nút sửa.
6) In PDF khi còn vi phạm: popup Vẫn tiếp tục / Xem vi phạm / Hủy.
7) Mây đỏ + nhãn trên `CLAUDECAD-KIEMTRA`, không in ra; Xóa đánh dấu thì sạch.
8) Đầu báo cách 10 m, quy tắc ≤ 9 m: báo cặp, zoom cả hai.
9) Phòng 120 m², 2 bình, quy tắc ≥ 1 / 50 m²: vi phạm (cần 3).
10) Mặt bằng thoát nạn mẫu: điểm xa nhất, đường đi tạm, chiều dài đúng trong sai số lưới, có câu "Máy ước tính…".

8. RỦI RO
- Đường đi thực phụ thuộc chất lượng bản vẽ (tường hở, cửa nét rời), chỉ là ước tính.
- Không dung sai: bản vẽ có sai số nhỏ sẽ báo nhiều vi phạm sát ngưỡng; cân nhắc ô dung sai theo quy tắc sau nếu phiền.
- Kiểm cả bản vẽ trước mỗi lần báo xong có thể chậm với bản vẽ lớn: đo thực tế; có thể chỉ kiểm đủ khi lượt có sửa.
- Xref / block lồng nhau / layout tăng số đối tượng, dễ chạm giới hạn.
- Token: khớp đối tượng và đề xuất cách sửa tốn token của khách; phần đo chạy trên máy, không tốn.
- Liên quan FB-6, FB-7 / FB-8 / FB-12, FB-11 (số QnA).
