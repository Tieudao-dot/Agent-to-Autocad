# Làm việc song song trong một file và giữa nhiều file dự án (FB-23)

Trạng thái: bản kế hoạch chốt 24/12/2026. Nhánh `claude/lam-viec-song-song`, tách từ `claude/thu-muc-lam-viec`
(commit `49288bc`). **Đợt 1, đợt 6 (phần trong file), đợt 7 đã code 24/12/2026**
(chưa thử trên AutoCAD thật); đợt khác chưa làm.

## 0. Ràng buộc
- Không sửa gì vào `main` (chỉ đọc / chép). Không push vào `claude/thu-muc-lam-viec`; muốn lấy thay đổi mới thì merge
  nhánh đó **vào** nhánh này. Gộp ngược về nhánh thử chỉ khi chủ dự án đồng ý.
- Không nâng phiên bản, không phát hành. Bộ cài thử chỉ khi chủ dự án yêu cầu. Không bỏ / tắt test.
- Tính năng nằm sau cờ thử như Thư mục làm việc (`FolderGate` / `-p:FolderTrialOn=true`).
- Thứ tự: đợt 1 → đợt 6 (trong file) → đợt 7 → **dừng báo chủ dự án** → đợt 2 → 3 → 4 → 5 → 6 (sang file khác).

## 1. Đã chốt
1. Mỗi file chỉ chạy **một tác vụ mỗi lúc**.
2. Mỗi file có nhiều tab khung chat. **Các tab không tự tương tác.**
3. Tab đang chờ trả lời popup **không chặn tab khác**. Trả lời A khi B còn chạy thì A chờ B xong lượt rồi làm tiếp.
4. **Chuyển tin** chỉ khi người dùng đang ở tab A và **gọi tên tab B** (trong file, hoặc sang file khác đang mở).
5. Các file chạy **song song**, tối đa **3 file** trong một cửa sổ AutoCAD. File thứ 4 xếp hàng.
6. Dùng chung dự án: file A sửa bộ quy tắc / bảng khớp / từ điển khi B đang chạy thì B **áp từ lượt sau**, có một dòng báo.
7. File chạy nền cần việc ở file đứng trước: **chờ người dùng quay lại**, kèm **tiếng thông báo + icon trên file đó**.
8. **Bảng ghi chú chung của dự án:** CAD đề xuất, **người dùng duyệt mới ghi**; mọi file và tab cùng dự án đọc được.
9. Câu hỏi của CAD theo bảng 4 mức độ và ô "Tự động làm" (thread Thư mục làm việc đang làm).

Không làm: nhiều luồng chạy đồng thời trong cùng một bản vẽ, khóa đối tượng, hoàn tác theo luồng, CAD tự nhắn / tự
giao việc, CAD tự mở luồng phụ.

## 2. Trong một file (đợt 1)
- Tab A đang chạy, gửi tin ở tab B: tin của B **xếp hàng**, tự chạy khi A xong lượt. Tab B hiện "đang chờ · sau luồng 1".
- Nhiều tab cùng chờ: chạy theo thứ tự gửi. Tin đang chờ có nút "Bỏ khỏi hàng chờ".
- Tab A dừng để hỏi: lượt của A coi như tạm xong, tab B chạy luôn; popup của A vẫn mở. Tab khác vừa sửa bản vẽ trong lúc
  A chờ thì popup của A có một dòng nhắc.
- Trả lời A khi B đang chạy: phần làm tiếp của A xếp hàng sau lượt đang chạy của B.
- Hoàn tác: "Hoàn tác lượt này" chỉ cho lượt gần nhất của file; lượt cũ hơn (đã có tab khác vẽ sau) thì nút tắt, kèm lý do.
- Đóng tab đang chạy / đang chờ: hỏi dừng lượt hoặc bỏ tin chờ trước, rồi mới nén và chuyển.

## 3. Chuyển tin theo tên tab (đợt 6)
- Gõ ở tab A, vd. "báo luồng 2: lưới trục đã đổi thành 6×4" hoặc "gửi cho luồng 1 của file KetCau.dwg kích thước cột".
- Plugin **chỉ cho chuyển khi tin vừa gõ có nêu đúng tab nhận** (số hoặc tên tab; file khác thì kèm tên file). Không nêu
  thì lệnh chuyển bị từ chối: CAD không tự nhắn được.
- Tin hiện ở tab nhận "✉ từ luồng 1 (file …)", bản sao ở tab gửi.
- Tab nhận rảnh: tin chạy thành một lượt. Đang chạy: tin chờ hết lượt, có nút **"Gửi ngay"** để đẩy vào lượt đang chạy.
- Tin chuyển sang là dữ liệu, không vượt quyền. Tab nhận không tự nhắn ngược lại.

## 4. Giữa nhiều file (đợt 2–3)
- Giao việc ở file A rồi chuyển sang B: A chạy tiếp ở nền (hiện `OnDocumentActivated` gửi `cancel`, `ResolveDocument` đòi
  bản vẽ đứng trước).
- Mỗi file đang chạy có phiên Claude riêng; lệnh sửa của các file xen kẽ từng lệnh; tối đa 3 file.
- Việc chỉ làm được ở file đứng trước (capture_view, zoom, nhờ chọn đối tượng, in PDF, xem đánh dấu): file chờ, phát
  tiếng, hiện icon + dòng báo; chuyển sang thì làm tiếp. Bước không cần file đứng trước thì vẫn làm trước.
- Hoàn tác vốn riêng theo file.
- Cần rà từng chỗ: 48 chỗ dùng `MdiActiveDocument`, 22 chỗ `Editor`, 21 chỗ `LockDocument` (số do thread QnA đếm).

## 5. Nhiều file cùng thư mục dự án (đợt 4)
Nguyên tắc: tài liệu đọc chung; mỗi file chỉ ghi vào chính nó; thứ ghi chung ghi lần lượt và áp từ lượt sau.
- Bộ quy tắc: lượt đang chạy dùng bản lúc bắt đầu lượt; bản mới áp từ lượt sau; có dòng báo. Hai file cùng sửa một bộ:
  giữ bước hỏi trước khi ghi đè sẵn có.
- Bảng khớp đối tượng với layer / block: ghi lần lượt, bản sau thắng; khớp khác nhau thì hỏi.
- Từ điển viết tắt, cách nói cùng nghĩa: gộp, không ghi đè.
- Lựa chọn "theo bộ nào" khi hai bộ trái nhau: nhớ theo dự án.
- File A đọc bản vẽ B đang được sửa: cùng cửa sổ thì đọc thẳng bản đang mở; khác cửa sổ thì đọc bản trên đĩa và báo rõ
  "bản lưu lúc …".
- Xref: theo AutoCAD; CAD nhắc khi phát hiện.
- Câu hỏi: một popup, hỏi lần lượt, ghi tên file và tab.
- Hạn mức: đồng hồ theo file; nhắc khi file thứ 2, thứ 3 bắt đầu chạy.

## 6. Bảng ghi chú chung của dự án (đợt 7)
- Một bảng cho mỗi dự án: số liệu đã chốt (lưới trục, cao độ, quy ước layer, tỉ lệ…), mỗi dòng có nội dung, nguồn
  (file / tab, ngày).
- CAD đề xuất (trong báo cáo cuối hoặc popup mức thấp), người dùng duyệt mới ghi; tự thêm / sửa / xóa được.
- Mọi file và tab cùng dự án đọc khi bắt đầu lượt. Không file nào tự ghi đè.
- Ưu tiên khi quyết: bộ quy tắc > chuẩn bản vẽ nền > bảng ghi chú chung > chat / plan của tab > skill. Trái bộ quy tắc
  thì báo.
- Lưu trong thư mục `Quy tắc ClaudeCAD` của dự án; máy khác phải "xem lại" như bộ quy tắc.

## 7. Các đợt và ước giờ
| Đợt | Nội dung | Ước giờ |
|---|---|---|
| 1 | Hàng chờ giữa các tab trong một file | ~4–5 |
| 2 | Lượt không dừng khi đổi bản vẽ, tiếng + icon báo, dải "file A đang chạy" (mỗi lúc vẫn một lượt cho cả AutoCAD) | ~9–13 |
| 3 | Song song giữa các file, tối đa 3; chốt an toàn, Tự kiểm, kiểm quy tắc, tự nén, tự đọc tiếp tính riêng từng file | ~10–15 |
| 4 | Dùng chung dự án | ~5–8 |
| 5 | Bảng các file / tab đang chạy, popup xếp hàng ghi tên file + tab, thông báo Windows, đồng hồ hạn mức | ~4–6 |
| 6 | Chuyển tin theo tên tab | ~3–5 |
| 7 | Bảng ghi chú chung của dự án | ~3–5 |

## 8. Tiêu chí xong
1. (Đ1) Tab 1 đang vẽ, gửi tin ở tab 2: tin chờ, tự chạy khi tab 1 xong lượt.
2. (Đ1) Tab 1 dừng hỏi, tab 2 có tin chờ: tab 2 chạy luôn; trả lời tab 1 thì tab 1 làm tiếp sau lượt của tab 2.
3. (Đ6) Ở tab 1 gõ "báo luồng 2: …": tab 2 nhận "✉ từ luồng 1", tab 1 có bản sao.
4. (Đ6) Ở tab 1 nhờ việc bình thường: không có tin nào sang tab khác.
5. (Đ2) Giao việc dài ở file A, chuyển sang file B: A không bị dừng.
6. (Đ2) File A chạy nền cần chụp màn hình: có tiếng và icon; chuyển sang A thì làm tiếp; không làm sai trên B.
7. (Đ3) Giao việc ở A và B gần cùng lúc: cả hai cùng tiến; đối tượng của A không xuất hiện ở B.
8. (Đ3) Giao việc ở file thứ 4 khi 3 file đang chạy: xếp hàng, có báo.
9. (Đ4) A sửa bộ quy tắc khi B đang vẽ: lượt B không đổi giữa chừng; có dòng báo; lượt sau dùng bản mới.
10. (Đ6) Ở file A gõ "gửi cho luồng 1 của file B …": tab đó nhận tin.
11. (Đ7) CAD đề xuất ghi "lưới trục 6×4"; duyệt: file khác cùng dự án dùng ở lượt sau; không duyệt thì không ghi.
12. Đóng file đang chạy nền: hỏi dừng lượt trước; AutoCAD không treo.

## 9. Rủi ro
- Đợt 2–3 đụng lõi; lỗi có thể vẽ nhầm file. Cần test riêng "lệnh của file A không bao giờ rơi vào file B".
- Tab B chạy khi việc của tab A còn dở: giảm bằng dòng nhắc trong popup của A.
- Hạn mức Claude tốn gần gấp số file đang chạy.

## 10. Ghi chú kỹ thuật
### Đợt 1
- Bật cùng cổng `FolderGate`; cổng tắt thì mọi thứ chạy như trước (đang làm thì không chuyển tab được).
- **Tab đang làm** (`_transcript`, gắn với lượt và phiên AI) tách khỏi **tab đang xem** (`_peek`). Lúc rảnh hai tab là một.
- `Core/TabQueue.cs`: hàng chờ theo thứ tự gửi, có test lõi. Mỗi việc là một tin hoặc một câu trả lời popup.
- `ChatController.Parallel.cs`: xếp hàng (`RouteToTab`), chạy việc kế (`Drain`), việc dở của từng tab (kế hoạch sửa vi phạm, danh
  sách tự quyết). `Drain` được gọi khi hết lượt, nén xong, kết nối lại, kiểm quy tắc xong.
- `UI/ChatControl.Parallel.cs`: xem tab khác bằng một khung riêng, chữ và thẻ của lượt đang chạy vẫn vào khung cũ. Mỗi câu hỏi
  nhớ tab của nó; bấm trả lời lúc tab đó chưa rảnh thì `AnswerLater` xếp hàng cú bấm.
- Lượt vừa vẽ chờ kiểm quy tắc xong (tối đa 60 giây) rồi tab khác mới chạy, để không mất kết quả kiểm.
- Hết hạn mức hoặc mất kết nối: hàng chờ tạm dừng, tin vẫn giữ. Đổi / đóng bản vẽ: tin chưa gửi ghi lại thành ghi chú trong đoạn chat.
- Trợ lý không đổi. **Giới hạn đã biết:** luồng 1 hỏi xác nhận, luồng 2 chạy xen vào, rồi cậu *gõ* "đồng ý" ở luồng 1 (không bấm nút):
  trợ lý đã quên câu hỏi khi đổi phiên nên có thể hỏi lại một lần nếu sửa trên 20 đối tượng. Bấm nút thì không bị. Sửa ở đợt 3
  (trợ lý nhiều phiên).

### Đợt 6, phần trong file
- `Core/TabMention.cs` đọc tin cậu gõ: chỉ tính khi có chữ "luồng" / "tab" / "đoạn chat" rồi tới số hoặc tên việc. "số lượng 2", "ghi kích thước cột
  móng" không tính. Nêu file khác thì chưa nhận (làm sau đợt 2–3).
- Tool `send_to_tab` chỉ có khi cậu đã gọi tên một luồng; plugin kiểm lại lần nữa và mỗi lần nhờ chỉ chuyển một tin cho mỗi luồng. Bấm "Đồng ý" /
  "Làm" hoặc trả lời popup vẫn tính là việc đã nhờ ở tin trước.
- Tin chuyển không gọi được luồng khác, không cho phép in / lưu / chọn layer, không tính là "đồng ý". Luồng nhận đang chờ cậu trả lời thì tin
  chuyển đợi cậu trả lời xong.
- Nút **"Gửi ngay"** chưa có: trong một file mỗi lúc chỉ một lượt, nên lúc tin tới thì luồng nhận không bao giờ đang chạy. Làm cùng phần sang file khác.

### Đợt 7
- `Core/SharedNotes.cs`: file `Quy tắc ClaudeCAD\Ghi chú chung.ghichu.json` ở thư mục đầu tiên của dự án (chưa có thư mục thì nằm trên máy này). Mỗi lần ghi
  khóa file, đọc lại, chỉ đổi đúng dòng, nên hai file cùng ghi không mất dòng. Dòng đã bị nơi khác sửa thì không đè. File hỏng thì không ghi đè.
- Máy nhớ dòng nào đã xem (`ghi-chu-da-xem.json` trong `%AppData%`): dòng máy khác thêm / sửa chưa gửi cho CAD tới khi cậu bấm đã xem lại.
- CAD đề xuất bằng `propose_project_note` (chỉ có khi đoạn chat gắn dự án); hết lượt mới hỏi, câu không bắt buộc. Dòng dò thấy trái bộ quy tắc thì
  không tích sẵn.
- Cậu tự sửa ở 📁 ▸ *Bảng ghi chú chung…*. Tối đa 100 dòng, mỗi dòng 300 ký tự; mỗi tin gửi kèm tối đa khoảng 6.000 ký tự, ưu tiên dòng mới.
- Mỗi tin đọc lại bảng nên file khác dùng ngay từ lượt sau. Thứ tự ưu tiên ở mục 6 ghi trong tin gửi trợ lý (`content.ts`).

### Chưa rà (đợt 2 trở đi)
`ChatController.TurnHost.cs` (`ResolveDocument`, `OnDocumentActivated`), `agent/src/index.ts`, `agent/src/agent/session.ts`,
`Core/ProjectRules.cs`.
