# Làm việc song song trong một file và giữa nhiều file dự án (FB-23)

Trạng thái: bản kế hoạch chốt 24/12/2026. Nhánh `claude/lam-viec-song-song`, tách từ `claude/thu-muc-lam-viec`
(commit `49288bc`). **Cả 7 đợt đã code 24/12/2026, chưa thử trên
AutoCAD thật** (chủ dự án cho làm tiếp đợt 2 trở đi, tạm gác bộ cài thử).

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
- Trợ lý nhớ đoạn chat nào đang hỏi dở: luồng khác chạy xen vào rồi cậu *gõ* "đồng ý" ở luồng cũ vẫn được tính là trả lời câu đó (sửa ở lần rà 24/12).

### Đợt 6, phần trong file
- `Core/TabMention.cs` đọc tin cậu gõ: chỉ tính khi có chữ "luồng" / "tab" / "đoạn chat" rồi tới số hoặc tên việc. "số lượng 2", "ghi kích thước cột
  móng" không tính. Nêu file khác thì chưa nhận (làm sau đợt 2–3).
- Tool `send_to_tab` chỉ có khi cậu đã gọi tên một luồng; plugin kiểm lại lần nữa và mỗi lần nhờ chỉ chuyển một tin cho mỗi luồng. Bấm "Đồng ý" /
  "Làm" hoặc trả lời popup vẫn tính là việc đã nhờ ở tin trước.
- Tin chuyển không gọi được luồng khác, không cho phép in / lưu / chọn layer, không tính là "đồng ý". Luồng nhận đang chờ cậu trả lời thì tin
  chuyển đợi cậu trả lời xong.
- Nút **"Gửi ngay"** chỉ có ý nghĩa khi tin tới từ file khác (trong một file, luồng nhận không bao giờ đang chạy). Xem phần sang file khác.

### Đợt 7
- `Core/SharedNotes.cs`: file `Quy tắc ClaudeCAD\Ghi chú chung.ghichu.json` ở thư mục đầu tiên của dự án (chưa có thư mục thì nằm trên máy này). Mỗi lần ghi
  khóa file, đọc lại, chỉ đổi đúng dòng, nên hai file cùng ghi không mất dòng. Dòng đã bị nơi khác sửa thì không đè. File hỏng thì không ghi đè.
- Máy nhớ dòng nào đã xem (`ghi-chu-da-xem.json` trong `%AppData%`): dòng máy khác thêm / sửa chưa gửi cho CAD tới khi cậu bấm đã xem lại.
- CAD đề xuất bằng `propose_project_note` (chỉ có khi đoạn chat gắn dự án); hết lượt mới hỏi, câu không bắt buộc. Dòng dò thấy trái bộ quy tắc thì
  không tích sẵn.
- Cậu tự sửa ở 📁 ▸ *Bảng ghi chú chung…*. Tối đa 100 dòng, mỗi dòng 300 ký tự; mỗi tin gửi kèm tối đa khoảng 6.000 ký tự, ưu tiên dòng mới.
- Mỗi tin đọc lại bảng nên file khác dùng ngay từ lượt sau. Thứ tự ưu tiên ở mục 6 ghi trong tin gửi trợ lý (`content.ts`).

### Đợt 2–3: mỗi bản vẽ một bộ điều khiển
- **Chỉ bật ở bộ cài thử** (`FolderGate.ForcedOn`, dựng với `-p:FolderTrialOn=true`). Bật cổng bằng Sheet hay bản chính thì vẫn một bộ điều khiển đi theo
  bản vẽ đứng trước, đổi bản vẽ giữa lượt thì dừng như cũ.
- `ChatHub.cs` giữ mỗi bản vẽ một `ChatController`: khung chat, trợ lý (tiến trình, pipe, bản sao skill riêng `--slot`), lượt, nhóm hoàn tác, hàng chờ riêng.
  Bộ điều khiển gắn chặt với `Home`, mọi lệnh lấy bản vẽ từ đó chứ không từ bản vẽ đứng trước. Đây là chốt chính chống vẽ nhầm file.
- **Lệnh chạy nền** (`Core/FrontTools.cs`): danh sách cho phép. Lệnh không có tên trong danh sách thì chờ bản vẽ ra trước, nên quên khai báo chỉ làm chậm.
  Phải đứng trước: chụp, zoom, regen, lưu, hoàn tác, in, trang in, khung nhìn, xref, nhập file, tạo kiểu kích thước (đổi biến DIMBLK), hatch dò điểm trong.
  Test trợ lý kiểm mọi lệnh đăng ký đều được xếp loại.
- Lúc chạy nền, `WorkingDatabase` đổi sang bản vẽ của lệnh rồi trả lại ngay; không vẽ lại màn hình, khi mở ra mới regen một lần.
- **Bước không cần màn hình làm trước:** trợ lý được báo khi bản vẽ nằm sau (`drawing_behind`), để dồn chụp hình, in, lưu… về cuối thay vì kẹt ở đó sớm.
- Chờ bản vẽ ra trước: tiếng + dải 🔔 ở đầu khung chat + icon thanh trạng thái; tin `tool_wait` tạm ngừng đồng hồ hết giờ của lệnh.
- **"Icon trên file đó"**: dải trong khung chat luôn có. Thẻ file của AutoCAD thì thử thêm dấu ⏳ / 🔔 trước tên file (xem phần nghiên cứu ở cuối).
- Tối đa 3 file (`FileSlots`): file thứ tư xếp hàng theo lúc gửi. File đang chờ cậu mở ra vẫn giữ chỗ.
- Tỉ lệ in chung mọi file: lượt đang chạy giữ tỉ lệ lúc bắt đầu.
- Trợ lý của file nằm sau, không việc gì trong 10 phút thì tắt cho nhẹ máy, mở lại tự chạy và vẫn nhớ hội thoại.
- Đóng file đang chạy / còn tin chờ: hỏi trước, chọn Không thì file không đóng.

### Đợt 4
- Bộ quy tắc và lựa chọn "theo bộ nào" chốt lúc bắt đầu lượt (`FreezeRules`), giữ tới khi kiểm xong bản vẽ. File khác cùng dự án sửa thì có dòng báo.
- "Theo bộ nào" nhớ theo dự án trên máy này (`Core/ProjectChoices.cs`), không còn theo đoạn chat.
- Bảng khớp đối tượng: lần khớp sau cộng thêm vào bảng đang có nên không ghi đè; vì vậy không cần hỏi khi khác nhau. Sửa hẳn thì vào menu 📏.
- Cách nói cùng nghĩa: đọc lại rồi mới ghi. Từ điển viết tắt là file chữ do cậu sửa, đọc lại mỗi lần dùng.
- Đọc bản vẽ khác (`folder_cad_*`): đang mở cùng cửa sổ thì đọc bản đang sửa; không thì trả kèm "bản lưu lúc …" và nói rõ khi file đang mở ở nơi khác.
- File nền vừa lưu mà bản vẽ khác đang mở có dùng làm xref: nhắc nạp lại.

### Đợt 5
- Dải các file khác đang có việc (đang chạy luồng mấy, chờ trả lời, cần mở ra, có tin chờ); bấm để mở file.
- **Bảng các file / luồng đang chạy** (nút ☰ đầu dải, `Core/TabWork.cs`): mỗi file một nhóm, mỗi luồng có việc một dòng (chạy bao lâu, chờ trả lời, mấy tin chờ và chờ
  sau luồng nào, đứng thứ mấy khi đủ 3 file), kèm số token lượt vừa rồi của file. Bấm dòng nào mở đúng file và luồng đó. Lập lúc bấm nên luôn mới.
- Mỗi lúc một popup câu hỏi cho mọi file, ghi tên file và luồng; trả lời xong mới tới câu của file kế. Bấm "Xem trên bản vẽ" / "Hoàn tác" ở popup của file
  nằm sau thì plugin mở file đó trước.
- Thông báo Windows ghi tên file. Số token của lượt hiện riêng ở khung chat từng file; nhắc khi file thứ hai, thứ ba bắt đầu chạy. Thanh % hạn mức là của cả
  tài khoản nên giống nhau ở mọi file.

### Đợt 6, phần sang file khác
- Phải nêu cả luồng và tên file đang mở. Hai file trùng tên đang mở thì không chuyển.
- "Gửi ngay": tin được kèm vào kết quả của lệnh kế tiếp trong lượt đang chạy, ghi rõ là thông tin chứ không phải lời đồng ý. Lượt xong trước thì tin chạy
  thành lượt riêng.

### Cần thử kỹ trên AutoCAD thật (không kiểm được bằng test)
1. Nhóm hoàn tác (`StartUndoMark`) trên bản vẽ nằm sau: một lần U có hoàn tác cả lượt không.
2. Chữ, kích thước, hatch vẽ ở nền có đúng như khi vẽ ở bản vẽ đứng trước không.
3. Đang gõ dở một lệnh AutoCAD ở file B trong lúc CAD vẽ ở file A.
4. Đổi khung chat trong palette khi chuyển file (neo, nổi, thu gọn).
5. Đóng file / thoát AutoCAD lúc nhiều file đang chạy.

### Lần rà toàn luồng 24/12 (đọc lại code theo 12 tiêu chí), đã sửa
1. Tin xếp hàng kèm "đối tượng đang chọn" lấy vùng chọn lúc *chạy* chứ không phải lúc *gửi*: có thể sửa nhầm đối tượng. Nay tin mang theo vùng chọn.
2. Đủ 3 file và nhiều file cùng chờ: file tới lượt có thể tự xếp lại xuống cuối, chờ mãi. Nay giữ chỗ tới khi lượt mở.
3. Tin chờ vì đủ 3 file mà bấm "Bỏ" thì mất file đính kèm. Nay xếp hàng nguyên cả tin.
4. Hàng chờ có thể chen vào giữa lúc bấm "Đồng ý" và lúc gửi. Nay chờ việc vừa bấm.
5. Đổi giao diện sáng / tối của AutoCAD chỉ áp cho một khung chat. Nay áp cho mọi file.
6. Đang xem phiên bản cũ thì tin chờ bị đẩy về ô nhập. Nay vẫn giữ trong hàng.
7. Đóng bản vẽ làm mất tin gõ thêm ở luồng đang chạy. Nay ghi lại vào đoạn chat.
8. File khác bắt đầu lượt có thể giành popup câu hỏi đang mở. Nay chỉ khi cậu bấm.
9. Chuyển tin sang file đang mở nhưng chưa bật khung chat lần nào thì bị từ chối. Nay tự nạp đoạn chat của file đó.
10. Khung chat đang đóng mà mở thêm bản vẽ thì vẫn chạy trợ lý cho từng bản vẽ. Nay chỉ chạy khi khung chat mở.
11. Đổi chuẩn bản vẽ gốc của dự án chưa báo file khác. Nay có báo.

### Nghiên cứu 24/12: các điểm rủi ro trên AutoCAD thật
Nguồn: tài liệu XML và chữ ký hàm trong gói `AutoCAD.NET` 24.1 / 25.0 / 26.0, trang trợ giúp Autodesk, đoạn trích diễn đàn từ công cụ tìm kiếm (không mở được
trang diễn đàn từ máy này). Chưa có gì được chạy thử trên AutoCAD thật.

| Điểm | Biết được gì | Đã làm |
| --- | --- | --- |
| Vẽ vào bản vẽ nằm sau | Khóa bản vẽ trước khi sửa là cách [Autodesk hướng dẫn](https://help.autodesk.com/cloudhelp/2015/ENU/AutoCAD-NET/files/GUID-A2CD7540-69C5-4085-BCE8-2A8ACE16BFDD.htm); đã làm từ trước. [Có người báo](https://forums.autodesk.com/t5/net-forum/entities-added-to-document-db-but-not-immediately-displayed/td-p/3792527) đối tượng có trong file nhưng không hiện khi mở ra | Mở bản vẽ ra thì đợi AutoCAD rảnh rồi mới vẽ lại, mọi khung nhìn (trước: vẽ lại ngay trong lúc đang chuyển, một khung nhìn) |
| Nhóm hoàn tác ở nền | Hoàn tác tính [riêng từng bản vẽ](https://help.autodesk.com/cloudhelp/2021/ENU/OARX-DevGuide/files/GUID-FEA5A128-DE9D-4AFF-BAC7-BD0D2A313BF5.htm). Không có tài liệu nào nói `StartUndoMark` dùng được khi bản vẽ nằm sau. Nhóm mở mà không đóng làm [lần U sau lùi quá xa](https://forums.autodesk.com/t5/net/undo-marks/td-p/3000678) | Không mở được nhóm: không mời "Hoàn tác lượt này", báo phải gõ U nhiều lần (trước: có thể mời hoàn tác nhầm phần). Không đóng được nhóm: thử lại lúc AutoCAD rảnh |
| Đóng một file | `BeginDocumentClose` + `Veto()` là [cách Autodesk hướng dẫn](https://help.autodesk.com/cloudhelp/2016/ENU/AutoCAD-NET/files/GUID-F432E285-8B94-4ACD-A186-89E1218DEC07.htm). Có người báo câu hỏi lưu file hiện trước | Giữ nguyên; thứ tự nào cũng đúng |
| Thoát AutoCAD, `CLOSEALL` | `BeginQuit` và `BeginCloseAll` có `IsVetoed` ghi được ở cả ba đời | Hỏi một lần cho mọi file đang làm; chọn Không thì không thoát (trước: hỏi từng file) |
| Dấu trên thẻ file | Không có API đổi icon. `DocumentWindow.Title` ghi được ở cả ba đời, tài liệu không nói thẻ của bản vẽ có đổi theo không | `Drawing/FileTabMark.cs`: thêm dấu trước tên, đọc lại; không ăn thì tắt cho phiên đó |

`CLAUDECHATSELFTEST` ở bản thử có thêm ba dòng "Song song": vẽ chữ / kích thước / hatch vào bản vẽ tạm nằm sau, một lệnh U bỏ hết, dấu trên thẻ file. Ba dòng này trả lời
điểm 1, 2 trong mục "Cần thử kỹ" chỉ bằng một lệnh. Dòng lệnh U có thể báo "CHƯA KIỂM ĐƯỢC" nếu AutoCAD không cho chạy U giữa một lệnh khác; khi đó thử tay.

### Chạy thử trọn luồng 24/12 (AutoCAD giả), đã sửa
1. **Treo khi tắt trợ lý** (`SidecarManager`): `Stop()` giữ `_gate` rồi `Process.Dispose()` chờ khóa của `Process`, trong khi sự kiện `Exited` giữ khóa đó và chờ `_gate`. Có thể treo AutoCAD
   lúc thoát, hoặc lúc mở lại file có trợ lý vừa ngủ. Lỗi có sẵn từ trước nhánh này (cả ở `main`); mỗi file một trợ lý làm nó dễ gặp hơn. Thử giả lập: trước khi sửa treo 2/2 lần.
2. Bấm **Dừng** lúc CAD đang 🔔 chờ mở bản vẽ: lệnh đang chờ nay nhả ngay.
3. Popup đang hỏi mà mở thêm luồng: popup nay ghi thêm tên luồng.
4. Câu không bắt buộc của file này chặn popup câu bắt buộc của file khác: nay câu bắt buộc hiện trước, xong thì câu kia hiện lại.
