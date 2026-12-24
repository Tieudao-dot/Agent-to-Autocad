# Hướng dẫn sử dụng ClaudeCAD

Tài liệu dành cho người dùng AutoCAD: cài đặt, kích hoạt, cách ra yêu cầu, các tính năng chính và cách xử lý sự cố.
Áp dụng cho bản mới của plugin. Chữ trên một vài nút có thể khác chút ít giữa các bản.

## 1. ClaudeCAD là gì

ClaudeCAD thêm một khung chat vào AutoCAD. Bạn gõ yêu cầu bằng tiếng Việt, ví dụ *"vẽ mặt bằng phòng 4×6 m, tường 220,
cửa đi 900"*. CAD đọc bản vẽ đang mở rồi vẽ, sửa, đo hoặc trả lời ngay trên bản vẽ đó. Mọi thay đổi của một lượt chat
gộp thành một bước hoàn tác: gõ `U` một lần là bản vẽ quay lại như trước lượt đó.

Trong khung chat, trợ lý AI được gọi là **CAD**. Bên dưới, CAD chạy trên Claude của Anthropic, nên cần tài khoản Claude
hoặc API key Anthropic (mục 2.3, mục 7).

**Cần có:**

| | |
| --- | --- |
| Máy tính | Windows |
| AutoCAD | 2022, 2023, 2024, 2025, 2026 và 2027 (thử nghiệm). Phải là **bản đầy đủ**: plugin **không chạy trên AutoCAD LT** |
| Mạng | Cần kết nối Internet khi dùng |
| Tài khoản AI | Tài khoản Claude Pro / Max (hoặc Team), hoặc API key Anthropic |
| Giấy phép | Máy phải được chủ plugin cho phép dùng (mục 2.2) |

Bộ cài khoảng 140 MB và đã kèm mọi thứ cần thiết. Không cần quyền quản trị (admin), không cần cài thêm phần mềm khác.

## 2. Cài đặt và kích hoạt

### 2.1 Cài đặt

1. Tải file `ClaudeCAD-Setup.exe` theo link chủ plugin gửi. Link này không đổi và luôn trỏ tới bản mới nhất.
2. Đóng AutoCAD.
3. Chạy file. Nếu Windows hiện *"Windows protected your PC"*: bấm **More info → Run anyway** (bộ cài chưa ký số).
4. Đi qua các trang của bộ cài. Hai trang cần chú ý là **Kích hoạt** và **Đăng nhập Claude** (bên dưới).

### 2.2 Kích hoạt máy

Mỗi máy có một **mã máy** dạng `CC-XXXX-XXXX-XXXX`. Plugin chỉ chạy khi chủ plugin đã cho phép máy đó. Ở trang
**Kích hoạt**, bộ cài hiện mã máy và tự gửi yêu cầu kích hoạt cho chủ plugin. Bạn chọn một trong hai cách:

- **Cách A — chờ duyệt (không cần key):** để trống ô key, bấm **Next** để cài tiếp, rồi báo mã máy cho chủ plugin. Khi đã
  được duyệt, lần mở AutoCAD tiếp theo là dùng được. Muốn dùng ngay thì bấm **Kiểm tra lại** trong khung chat.
- **Cách B — nhập key:** nhận key từ chủ plugin / người cấp key, dán vào ô **Key kích hoạt**, bấm **Next**.

Lưu ý:

- Key chỉ dùng được trên đúng máy có mã máy đó. Máy đã kích hoạt thì cài đè hoặc cập nhật không hỏi lại.
- Cài lại Windows hoặc thay mainboard thì mã máy đổi; máy phải xin duyệt lại như máy mới.
- Khi cần hỗ trợ, chỉ gửi **mã máy**. Đừng gửi key qua ảnh chụp hay tin nhắn.

**Thẻ 🔒 trong khung chat.** Máy chưa được kích hoạt thì khung chat hiện thẻ **🔒 Kích hoạt ClaudeCAD** và chưa cho gửi
tin. Trên thẻ có:

- **Mã máy** và nút **Sao chép** (chép mã để gửi cho chủ plugin);
- ô dán key và nút **Kích hoạt**;
- **Gửi yêu cầu kích hoạt**: gửi mã máy và tên thiết bị cho chủ plugin;
- **Kiểm tra lại**: hỏi lại xem chủ plugin đã duyệt chưa. Đã duyệt thì dùng được ngay, không cần key.

Plugin kiểm tra giấy phép mỗi lần mở AutoCAD và mỗi giờ một lần (bản trước 0.9.9: khoảng 6 giờ).

**Thời hạn sử dụng** (từ 0.9.12): chủ plugin có thể cho máy dùng trong 3 / 7 / 15 / 30 ngày. Khi sắp hết, khung chat hiện
thẻ ⏳ *"Còn N ngày sử dụng ClaudeCAD trên máy này…"* (còn 15, 7, 3, 1 ngày tùy thời hạn). Hết hạn thì khung chat khóa:
*"Hết thời hạn sử dụng… liên hệ chủ plugin để gia hạn"*. Được gia hạn thì bấm **Kiểm tra lại** trên thẻ 🔒 là dùng tiếp.
Số ngày còn lại xem ở ⚙ (dòng Kích hoạt). Nếu chủ plugin tạm khóa máy, hoặc máy quá 7 ngày
không kiểm tra được (ví dụ mất mạng lâu), khung chat hiện thẻ **🔒 ClaudeCAD tạm khóa**. Cách xử lý: xem mục 9.

### 2.3 Đăng nhập Claude

Trang cuối bộ cài có ô **Đăng nhập Claude ngay**. Giữ ô này rồi bấm **Finish** → trình duyệt mở trang cấp quyền → bấm
đồng ý bằng tài khoản Claude của bạn. Một cửa sổ đen hiện lên rồi tự đóng khi xong. Không cần mở AutoCAD.

Máy đã đăng nhập sẵn thì ô này không hiện. Bỏ qua bước này cũng được: lần đầu mở AutoCAD, plugin tự mở trang đăng nhập.
Có thể đăng nhập sau ở thẻ **Bắt đầu** hoặc ⚙ ▸ **Tài khoản AI** ▸ **Đăng nhập Claude**. Dùng API key: xem mục 7.

### 2.4 Thẻ "Bắt đầu" và tự kiểm tra

Lần đầu mở AutoCAD, khung chat hiện thẻ **Bắt đầu với ClaudeCAD — 3 bước**: ① Kích hoạt máy này → ② Đăng nhập Claude →
③ Thử một yêu cầu mẫu. Bước đã xong có dấu ✓, bước cần làm có sẵn nút. Ở bước 3, nút **Điền vào ô nhập** đưa một câu mẫu
vào ô nhập; bạn xem rồi nhấn Enter. Xem lại thẻ này: ⚙ ▸ **Hướng dẫn bắt đầu**.

Sau khi cài, nên gõ lệnh `CLAUDECHATSELFTEST`. Plugin tự kiểm tra trên một bản vẽ tạm (bản vẽ của bạn không bị đụng tới)
rồi mở báo cáo ✓ / ✗ trong Notepad. Dòng cuối *"Tất cả đều đạt."* là ổn.

### 2.5 Cài cho nhiều máy (dành cho IT)

Cài ngầm, không hỏi gì (key phải đúng của máy đó); mỗi máy vẫn cần đăng nhập Claude một lần:

```
ClaudeCAD-Setup.exe /VERYSILENT /KEY=XXXX-XXXX-XXXX-XXXX
```

## 3. Mở khung chat

Có ba cách:

- gõ lệnh `CC` hoặc `CLAUDECHAT`;
- nhấn **Ctrl+Shift+Space** khi đang ở bản vẽ;
- bấm icon ClaudeCAD trên thanh trạng thái (góc dưới bên phải cửa sổ AutoCAD).

Con trỏ được đặt sẵn ở ô nhập. Khung chat là một palette giống Properties: neo trái / phải, tự ẩn (auto-hide), đổi cỡ như
palette thường. Màu và font lấy theo theme của AutoCAD; đổi theme là khung chat đổi theo ngay.

### Các vùng của khung chat

| Vùng | Có gì |
| --- | --- |
| Hàng trên cùng | Bên trái: trạng thái kết nối, một dòng (rê chuột xem đủ, kèm số token của lượt vừa rồi). Bên phải: ■ Dừng, ⤓ Xuất, ⊞ Chat mới, ⌄ Thu gọn, ⚙ Cài đặt |
| Thanh hạn mức | Tự hiện khi đã dùng từ 50% hạn mức, ví dụ "Hạn mức 5 giờ · đã dùng 41%", kèm giờ làm mới |
| Hàng thứ hai | **Tỷ lệ** (1:20 … 1:1000), ＋ Add skill, ✦ Skill, ≡ Layer, ▷ Macro, ✎ Ghi chú, ⟲ Phiên bản, nút **🔓** (sửa được) / **🔒 Chỉ xem**. Một hàng, không xuống dòng: palette hẹp thì hiện mũi tên ‹ › ở hai đầu để cuộn (hoặc lăn chuột trên hàng) |
| Dòng "Đang dùng" | Dòng chữ mờ ở đầu vùng chat, ví dụ *"Đang dùng: ✦ chuan-nha-pho · 📏 PCCC (7)"*: skill và bộ quy tắc của đoạn chat. Rê chuột thì hiện rõ đủ danh sách, bấm thì mở bảng skill. Không dùng gì thì không có dòng này |
| Vùng chat | Tin của bạn, câu trả lời của CAD, các thẻ xác nhận, kế hoạch, lỗi |
| Trên ô nhập | Tối đa 2 hàng ngang: hàng gợi ý bước tiếp (→ …) và hàng chip (đối tượng chọn, layer, 📁 dự án, 🔍 Tìm, 📏 bộ quy tắc, ảnh, file). Thiếu chỗ thì cuộn ngang bằng ‹ › hoặc lăn chuột; chữ dài cắt "…", rê chuột xem đủ |
| Ô nhập | Gõ yêu cầu. Bên dưới có các icon: ⬚ Chọn đối tượng, ✛ Lấy điểm, ▨ Ảnh, 📎 File, ⛶ Chụp, 📁 Dự án, và nút **Gửi** |

Rê chuột lên một icon để xem tooltip *"Tên — giải thích ngắn"*. Icon Macro, Phiên bản, Ghi chú đổi sang màu nhấn khi đã có
nội dung; số lượng nằm trong tooltip.

### Icon trên thanh trạng thái

| Icon | Nghĩa |
| --- | --- |
| Xám mờ | Chưa kết nối |
| Bình thường | Sẵn sàng |
| Có chấm xanh | CAD đang làm |
| Có chấm vàng | Cần bạn xem: chờ xác nhận, kế hoạch chờ duyệt, chưa đăng nhập, lượt bị lỗi, hết hạn mức |

Khung chat đang đóng hoặc tự ẩn mà CAD làm xong thì icon hiện bong bóng *"CAD đã xong: …"* có link **Mở khung chat**.
Tắt bong bóng: ⚙ ▸ **Báo khi lượt xong**.

### Mỗi bản vẽ một cuộc chat

Chuyển bản vẽ là chuyển cuộc chat. Mở lại AutoCAD, cuộc chat vẫn còn và CAD nhớ ngữ cảnh. Bản vẽ chưa lưu (Drawing1…)
không giữ lịch sử chat cho lần mở sau, nên lưu file DWG trước khi chat. Mỗi bản vẽ
mở được nhiều đoạn chat, xem mục dưới.

### Nhiều đoạn chat trên một bản vẽ (tab)

Thanh tab nằm dưới hàng công cụ, tối đa 10 đoạn chat mỗi bản vẽ.

- **＋** (hoặc ⊞ **Chat mới**): mở thêm một đoạn trống, đoạn cũ giữ nguyên. Đoạn mới dùng sẵn skill, dự án và các bộ quy tắc đang
  bật của đoạn đang mở; các thông số đã chốt thì CAD hỏi lại.
- Bấm tab để chuyển. Mỗi đoạn có lịch sử riêng và CAD nhớ đúng ngữ cảnh của đoạn đó. ⏳ là đang chạy, ⏸ là đang chờ cậu trả lời.
- Tên tab gồm số và việc, ví dụ *1 · Lưới trục*. Số không đổi khi đóng tab khác. Phần việc do CAD tóm tắt từ câu đầu tiên (vài giây sau khi gửi; mất mạng
  thì dùng tên tạm). Bấm đúp để tự đặt tên (Enter lưu, Esc bỏ, để trống thì về tên tự động). Rê chuột để xem đủ câu đầu.
- **✕** xóa hẳn đoạn chat, có hỏi lại. Những gì đã vẽ vẫn giữ nguyên.
- Ghi chú, 🔒 Chỉ xem, phiên bản và hoàn tác dùng chung cho cả bản vẽ. Sửa bản vẽ ở đoạn này thì đoạn kia sẽ tự đọc lại trước khi làm.
- CAD đang làm ở một luồng vẫn xem, mở và nhắn ở luồng khác được (bản có Thư mục làm việc). Mỗi bản vẽ chỉ chạy một lượt mỗi lúc: tin ở luồng khác
  xếp hàng (*"⏳ Đang chờ · sau luồng 1"*, dấu ◷ trên tab), tự chạy theo thứ tự gửi. Bấm **Bỏ** để rút tin về ô nhập.
- Luồng dừng để hỏi không chặn luồng khác: popup ghi tên luồng và vẫn mở. Trả lời lúc luồng khác đang chạy thì phần làm tiếp chờ lượt đó xong. Bản vẽ
  đã bị luồng khác sửa thì popup có dòng nhắc.
- Lúc đang xem luồng khác, skill, dự án, bộ quy tắc tạm khóa tới khi lượt đang chạy xong.
- Nhờ CAD chuyển tin sang luồng khác: gọi đúng luồng, ví dụ *"báo luồng 2: lưới trục đã đổi thành 6×4"* hoặc *"gửi cho luồng Cột móng kích thước cột"*.
  Tin hiện ở luồng đó với nhãn *✉ TỪ LUỒNG 1* và chạy thành một lượt. Không gọi tên luồng thì CAD không tự nhắn được.
- **Bảng ghi chú chung của dự án** (📁 ▸ *Bảng ghi chú chung…*): số liệu đã chốt như lưới trục, cao độ, quy ước layer; mọi file và luồng cùng dự án đọc
  khi bắt đầu lượt. CAD có thể đề xuất dòng mới ở cuối lượt, cậu bấm ghi thì mới lưu. Dòng máy khác ghi phải xem lại rồi CAD mới dùng.
- **Nhiều bản vẽ cùng lúc** (bản thử): giao việc ở file A rồi sang file B, A vẫn chạy tiếp. Tối đa 3 file chạy cùng lúc, file thứ tư xếp hàng. Mỗi file có
  khung chat riêng, đổi file thì khung chat đổi theo.
- Dải ở đầu khung chat cho biết file khác đang làm gì: ⏳ đang chạy, ⏸ chờ cậu trả lời, 🔔 cần cậu mở ra (chụp màn hình, in, lưu… chỉ làm được ở file đứng
  trước; có tiếng báo). Bấm tên file để mở.
- Chuyển tin sang file khác: *"gửi cho luồng 1 của file KetCau.dwg kích thước cột"*. Luồng đó đang chạy thì bấm **Gửi ngay** để CAD nhận ở bước kế tiếp.
- Bấm **☰** ở đầu dải để xem mọi file và luồng đang có việc: chạy bao lâu, chờ gì, đứng thứ mấy. Bấm một dòng để mở đúng luồng đó.
- Thẻ file của AutoCAD có thể hiện cùng dấu đó trước tên file (tùy đời AutoCAD). Thoát AutoCAD lúc còn file đang làm thì plugin hỏi một lần cho mọi file.
- Các file cùng dự án: sửa bộ quy tắc ở một file thì file đang chạy giữ bản cũ tới hết lượt, lượt sau dùng bản mới.
- *Hoàn tác lượt này* chỉ dùng cho lượt vẽ gần nhất của bản vẽ; luồng khác đã vẽ sau thì nút tắt kèm lý do.
- Đóng AutoCAD mở lại, hoặc Save As sang tên khác, cả bộ tab vẫn còn.

**Nén hội thoại.** Cuộc chat càng dài thì mỗi tin càng tốn token, vì CAD đọc lại cả cuộc chat. Khi cuộc chat vượt
khoảng 600k token, CAD **tự nén** ngay sau lượt đó, không hỏi. Mở lại một đoạn chat cũ đã quá dài, hoặc lần nén bị lỗi, thì có nút
**Nén ngay** để bấm tay.

- Khi nén, CAD tóm tắt phần cũ, thường dưới một phút. Bạn vẫn gõ được; tin gửi lúc đó sẽ chờ và tự gửi khi nén xong.
- Xong, khung chat báo *"Đã nén: …k → …k token"*.
- Khung chat vẫn hiện đủ lịch sử. CAD chỉ còn nhớ bản tóm tắt: việc đang làm, thông số đã chọn, layer / style đã tạo.
- Không muốn nén thì bỏ qua; thông báo không lặp lại ở mỗi lượt.

## 4. Cách ra yêu cầu hiệu quả

CAD làm tốt nhất khi yêu cầu nói rõ: **vẽ gì, kích thước bao nhiêu, ở đâu, layer nào**.

| Chưa tốt | Tốt hơn |
| --- | --- |
| "Vẽ cái phòng" | "Vẽ mặt bằng phòng 4000×6000, tường 220, cửa đi 900 ở cạnh dài, ghi kích thước" |
| "Sửa mấy cái tường" | (chọn 2 tường bằng ⬚) "Chuyển mấy đối tượng này sang layer A-WALL" |
| "Thêm chữ vào" | "Ghi chữ PHÒNG KHÁCH cao 250 ở giữa phòng, layer A-TEXT" |
| "Xóa rác đi" | "Xóa toàn bộ đối tượng trên layer A-TEMP" |
| "Vẽ ống" | (bật skill `ve-mep`) "Vẽ đoạn ống nước lạnh dài 3000 bắt đầu từ điểm [12400, 5600]" |

Mẹo:

- **Đơn vị:** ghi số theo mm ("tường 220", "dài 3000"). CAD đọc được đơn vị của bản vẽ, nhưng nói rõ vẫn chắc hơn.
- **Layer:** nói rõ tên layer, hoặc dùng skill của công ty để CAD tự chọn layer đúng chuẩn (mục 5.6).
- **Tỷ lệ:** chọn **Tỷ lệ** in ở hàng thứ hai. CAD chỉnh chiều cao chữ và kích thước (Dim) theo tỷ lệ đó.
- **Chỉ đúng chỗ:** chọn đối tượng, lấy điểm hoặc chụp vùng đang xem, thay vì tả vị trí bằng lời.
- **Việc lớn:** CAD trình kế hoạch trước. Đọc kỹ các bước và kích thước, sửa nếu cần rồi mới bấm **Làm**.
- **Hỏi trước khi làm:** "bản vẽ có bao nhiêu đối tượng?", "đo diện tích phòng này". Câu hỏi chỉ đọc không sửa bản vẽ.
- Thuật ngữ AutoCAD giữ tiếng Anh vẫn được: Layer, Block, Hatch, Dim, Polyline, Xref.
- Câu mơ hồ thì CAD hỏi lại một câu; bạn trả lời ngắn để CAD làm tiếp.
- **Enter** để gửi, **Shift+Enter** để xuống dòng, **↑ / ↓** trong ô nhập để gọi lại tin đã gửi.

## 5. Tính năng chính

### 5.1 Vẽ, sửa, đo

CAD vẽ đường, polyline, cung; ghi chữ, kích thước, hatch; tạo block, layer, style; fillet / chamfer, di chuyển, xoay,
sao chép, xóa; zoom. CAD cũng đọc layer, đối tượng, đơn vị, rồi đo và đếm.
Ví dụ: *"Vẽ lưới trục 5x4 bước 4000"*, *"Đếm số block cửa đi trên layer A-DOOR"*.

Dưới mỗi câu trả lời có:

- **Xem kết quả (N)**: zoom tới và tô sáng phần vừa vẽ / sửa. Link tên đối tượng trong câu trả lời cũng bấm được.
- **Thay đổi: Thêm · Sửa · Xóa**: tách theo layer; bấm một dòng để zoom và tô sáng.
- **Tự kiểm ✓ / ✗**: kết quả CAD đo lại bản vẽ trước khi báo xong (khe hở ở đầu nét, polyline chưa đóng, đối tượng
  trùng, cung cửa không chạm, sai layer / thuộc tính / chiều cao chữ theo skill, chữ đè, thiếu / thừa…). Lỗi an toàn đã
  tự sửa; còn lỗi thì thẻ ghi ✗, bấm **Chọn đối tượng lỗi** để xem trong bản vẽ. Một lần U vẫn hoàn tác cả lượt.
- **Thao tác (N)**: từng thao tác CAD đã làm, thời gian, lỗi nếu có.
- Nút gợi ý bước tiếp theo (ví dụ "Ghi kích thước các phòng"): bấm là gửi; chuột phải để sửa trước khi gửi.

CAD biết phần bạn sửa tay giữa các lượt: khung chat hiện dòng *"✎ Bản vẽ đã được sửa ngoài khung chat…"* và CAD đọc
lại các đối tượng đó trước khi làm tiếp. Sau việc vẽ lớn, CAD có thể tự chụp vùng vừa vẽ để soát lỗi (chữ đè, ký hiệu
lệch) rồi sửa. Tắt: ⚙ ▸ **Tự kiểm tra bằng ảnh**.

Khi đoạn chat dùng skill có **bảng layer chuẩn**, công cụ vẽ chỉ cho vẽ trên các layer của bảng. Layer `0` và layer
ngoài bảng bị từ chối, trừ khi bạn tự nêu tên layer đó trong tin nhắn hoặc chọn nó bằng nút **Layer**. Layer chuẩn chưa
có thì plugin tự tạo đúng màu / nét / lineweight. Chữ không ghi chiều cao lấy theo bảng chữ của skill × tỷ lệ in trên
thanh ngữ cảnh.

Ngoài vẽ / sửa cơ bản, có thể nhờ CAD:

- kéo giãn, cắt đứt, nối dài, căn chỉnh, chép thuộc tính, đưa hatch ra sau chữ, dọn nét trùng;
- hatch một vùng kín chỉ bằng một điểm bên trong;
- vẽ tường đôi nét theo đường tim (góc, giao chữ T tự sạch) và lưới trục có bong bóng;
- ghi dim độ dài cung, dấu tâm, dung sai, chữ diện tích tự cập nhật, đánh số phòng / cột tự động;
- chia đều / theo bước dọc một đường, tạo group / region (cộng trừ diện tích);
- nhập bảng tọa độ `.csv` / `.xlsx`, chèn ảnh, ghép bản vẽ `.dwg` / `.dxf` khác (đưa đường dẫn đầy đủ của file);
- hoàn tác nhiều lượt chat gần nhất ("hoàn tác 3 lượt vừa rồi"), khi bạn chưa sửa tay xen giữa.

### 5.2 Chọn đối tượng và lấy điểm

- ⬚ **Chọn đối tượng**: quét chọn trên bản vẽ → chip *"Kèm N đối tượng"* được gửi kèm tin nhắn. Đã chọn sẵn trên bản vẽ
  thì chip tự hiện. Bấm ✕ trên chip để không gửi kèm.
- Dưới chip là danh sách layer của vùng chọn, ví dụ ☑ A-WALL 120 · ☑ A-DOOR 8. Bỏ tick layer nào thì đối tượng trên layer
  đó không được gửi. **→ Cả layer**: dùng mọi đối tượng trên các layer đã tick.
- ✛ **Lấy điểm**: bấm một hoặc nhiều điểm trên bản vẽ, Enter để xong. Tọa độ như `[12400, 5600]` được chèn vào ô nhập.

Ví dụ: chọn 2 tường → *"đổi mấy cái này sang màu đỏ"*. Lấy 1 điểm → *"vẽ cột 400×400 tại [12400, 5600]"*.

### 5.3 Mẫu lệnh `/` và gọi tên `@`

- Gõ `/` → danh sách mẫu lệnh, ví dụ `/luoi-truc` (lưới trục), `/mat-bang` (mặt bằng phòng), `/dien-tich` (đo diện tích),
  `/bang-toa-do` (bảng tọa độ mốc), `/kiem-tra` (kiểm tra bản vẽ). Chọn bằng ↑↓, Enter để chèn. Giá trị đầu tiên được bôi
  đen để bạn sửa ngay.
- Lưu câu hay dùng thành mẫu: bấm **☆ Mẫu** trên tin nhắn của bạn.
- Gõ `@` → danh sách layer, block, kiểu chữ, kiểu kích thước, layout của bản vẽ. Enter để chèn đúng tên, không lo gõ sai.

Ví dụ: *"Chuyển các đối tượng đang chọn sang layer @A-DOOR"*.

### 5.4 Ảnh phác thảo, chụp vùng, bảng Excel

- ▨ **Ảnh**: đính kèm ảnh phác thảo, ảnh scan. Cũng dán được bằng **Ctrl+V** hoặc kéo thả file ảnh vào khung chat. Tối đa
  10 ảnh mỗi tin (tổng dữ liệu ảnh ≤ 45 MB); ảnh lớn bao nhiêu cũng nhận, plugin tự thu nhỏ và nén. Một đoạn chat
  tối đa 90 ảnh (từ 60 ảnh có nhắc, bấm **Nén ngay** để dọn ảnh cũ).
- ⛶ **Chụp**: gửi kèm vùng bản vẽ đang xem, để chỉ cho CAD "chỗ này sai".
- **Bảng Excel**: copy vùng ô trong Excel → Ctrl+V vào ô nhập → thành bảng gửi cho CAD.

Ví dụ: đính ảnh phác tay → *"Vẽ lại mặt bằng theo ảnh này, tường 220, cửa đi 900"*.

### 5.5 Chọn layer được sửa

≡ **Layer** mở danh sách mọi layer của bản vẽ: lọc theo tên, màu, số đối tượng, trạng thái (tắt / đóng băng / khóa). Tick
layer cần sửa → **Dùng layer đã chọn** → chip *"Layer: …"* được gửi kèm tin nhắn tiếp theo. CAD hiểu theo câu:

- "đổi màu sang đỏ", "khóa lại", "tắt đi", "đổi tên thành…" → sửa **thuộc tính của layer**;
- "tăng chiều cao chữ lên 300", "dời sang phải 500", "xóa hết" → sửa **các đối tượng trên layer** (quá 20 đối tượng thì
  vẫn hỏi xác nhận).

### 5.6 Skill — chuẩn vẽ của công ty

Skill là file `.md` mô tả chuẩn vẽ: bảng layer, chiều cao chữ, quy cách, quy trình. CAD vẽ theo skill đang dùng.

- Có sẵn 7 skill mẫu: `ve-kien-truc` (mặt bằng kiến trúc), `ve-mep` (điện, cấp thoát nước), `ve-ha-tang` (đường, lý trình,
  cao độ, cống, bảng tọa độ), và `kiem-tra-cau-truc-ban-ve` (rà soát / audit cấu trúc file rồi báo cáo: layout, xref,
  layer, block, style, đối tượng lạc, layer 0, chính tả tên tờ; chỉ đọc, không sửa), cùng 3 skill **test lại**
  `test-ve-kien-truc`, `test-ve-mep`, `test-ve-ha-tang`: vẽ xong, bật skill test cùng skill vẽ tương ứng rồi gõ "test lại
  bản vẽ" — CAD đo lại theo chuẩn, chỉ báo không tự sửa, và gửi báo cáo các phần đã test về khung chat. Skill mẫu nằm
  trong thư viện nhưng
  **không tự dùng**: bấm + khi cần.
  Số liệu trong skill mẫu là số mẫu: trước lần vẽ đầu tiên trong đoạn chat, CAD hỏi lại các thông số chính (tỷ lệ in,
  tường, layer, chữ, dim…) kèm giá trị mẫu. Trả lời "ok" để dùng hết giá trị mẫu, hoặc chỉ ghi dòng cần đổi (vd. "2: 200/100").
  Đã trả lời rồi thì CAD dùng tiếp cho cả đoạn chat, không hỏi lại. Giá trị cậu đổi so với bảng của skill (cỡ chữ,
  chữ kích thước, layer…) được ghi lại cho đoạn chat (bước *Lưu thông số đã xác nhận*): công cụ vẽ và Tự kiểm dùng số
  đó thay cho bảng mẫu, nên không báo lệch. Mở lại đoạn chat vẫn còn; bấm **Đoạn chat mới** thì CAD hỏi lại. Layer mới
  ngoài bảng chỉ được nhận khi cậu gõ đúng tên layer đó. Muốn CAD vẽ luôn không hỏi: bấm **Sửa** skill,
  ghi đúng chuẩn của cậu vào các bảng rồi xóa bước 2 ở mục "Quy trình chuẩn bị".
- ✦ **Skill (N)**: phần *Đang dùng* (nút **−** để bỏ) và *Thư viện* (nút **+** để dùng). Cạnh tên mỗi skill có nhãn
  **Admin** (chủ plugin gửi) / **Default** (mẫu kèm plugin) / **You** (của cậu). **⌄** mở khung xem nội dung skill ngay trong danh sách: chỉ xem, có
  thanh cuộn, định dạng như câu trả lời của CAD. **Sửa** mở skill theo cách đã chọn. Bấm **▾** để chọn cách mở:
  ứng dụng mặc định, **Chọn ứng dụng khác…** hoặc **Word**.
  - Skill You: lưu là ghi vào skill đó.
  - Skill Default / Admin: plugin mở bản sao, bản gốc giữ nguyên. Lưu xong, plugin hỏi **Tên + Mô tả** để tạo skill
    mới (nhãn You), rồi đoạn chat này chuyển sang skill mới.
  - Mở bằng Word: plugin tự chuyển qua lại và kiểm lại bảng layer.
- Mỗi đoạn chat có bộ skill riêng. Đoạn chat mới dùng skill của đoạn đang mở; bản vẽ mới dùng skill của đoạn chat gần nhất.
- ＋ **Add skill**: chọn một hoặc nhiều file `.md` (giữ Ctrl / Shift). Skill vào thư viện và được dùng luôn ở đoạn chat này.

Ví dụ: bật `ve-mep`, bỏ `ve-kien-truc` → *"vẽ 1 đoạn ống nước lạnh dài 3000"*.

**Viết skill cho công ty.** Soạn file `.md` bằng Notepad, lưu dạng **UTF-8**, mở đầu như sau:

```markdown
---
name: ve-ket-cau
description: Chuẩn vẽ kết cấu của công ty - layer S-*, dầm, cột, móng. Dùng khi được yêu cầu vẽ kết cấu, dầm, cột, móng, sàn, thép.
---

# Vẽ kết cấu theo chuẩn
...
```

- `name`: chữ thường không dấu, số, gạch nối. Bỏ trống thì plugin lấy theo tên file.
- `description` (bắt buộc, 20–1024 ký tự): ghi rõ **khi nào dùng** skill và các từ khóa. CAD dựa vào dòng này để chọn.
- Phần thân: bảng layer, chiều cao chữ, quy cách. Nên có mục *"Quy trình chuẩn bị"*: xem thông tin bản vẽ và danh sách
  layer trước, tạo layer / style còn thiếu theo chuẩn, rồi mới vẽ. Để CAD ít lỗi vặt, thêm các mục *"Danh mục trước
  khi vẽ"*, *"Kiểm tra trước khi báo xong"* (lệnh đo cụ thể cho layer, điểm khớp, chữ, thiếu / thừa) và *"Lỗi hay gặp"*.
  Danh sách mục đầy đủ ở `skills/README.md`; mở skill mẫu `ve-kien-truc` để tham khảo.
- Chia sẻ file cho đồng nghiệp; mỗi người thêm bằng ＋ Add skill. Trùng tên skill đã có thì plugin hỏi có thay không.
- Gõ *"tạo skill từ cuộc chat này"*: CAD soạn bản nháp, có nút **Xem / sửa** và **Thêm vào plugin**.
- Bỏ hẳn một skill khỏi thư viện: xóa thư mục mang tên skill đó trong
  `%AppData%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle\Contents\skills\`.

### 5.7 Ghi chú dự án

✎ **Ghi chú** mở hai ô: **Dự án** (dùng chung cho mọi bản vẽ trong cùng thư mục, lưu thành file `ClaudeCAD-ghichu.md`
cạnh file DWG; cần lưu bản vẽ trước) và **Riêng bản vẽ này**. Ghi chú được gửi kèm mọi tin nhắn, tối đa 4000 ký tự mỗi ô.
Khi ghi chú và skill mâu thuẫn, CAD theo ghi chú.

Ví dụ: *"Tường ngoài 220, tường trong 110. Cao độ sàn tầng 1 là ±0.000. Chữ tên phòng cao 300."*

### 5.7b Dự án, tìm trong tài liệu, bộ quy tắc (bản thử)

Chỉ có ở bộ cài thử của nhánh `claude/tim-kiem-bo-quy-tac` (khi Thư mục làm việc được bật).

- **Dự án**: bấm 📁 ▸ *Dự án mới…* đặt tên rồi chọn thư mục tài liệu; *Thêm thư mục…* để thêm (tối đa 10). Đoạn chat chọn
  một dự án; nhiều bản vẽ dùng chung được một dự án. CAD chỉ đọc, không sửa file. Ngoại lệ duy nhất: thư mục
  *Quy tắc ClaudeCAD* chứa bộ quy tắc của dự án (xem dưới).
- **Xóa dự án**: 📁 ▸ *Xóa dự án "…"…* (dự án đang gắn) hoặc *Xóa dự án khác*. Có hỏi lại. File tài liệu, thư mục trên máy và thư mục
  `Quy tắc ClaudeCAD` giữ nguyên; các đoạn chat đang gắn dự án trở về chưa gắn, lịch sử chat còn. Popup có dòng ⚠ nếu có bộ quy tắc chỉ nằm trên
  máy này (chưa ghi được sang thư mục dự án): xóa là mất bộ đó.
- **🔍 Tìm trong dự án**: gõ từ khóa, kết quả hiện ngay khi ngừng gõ — không phân biệt dấu / hoa thường (`phong chay` ra
  "phòng cháy"), hiểu viết tắt (PCCC, TCVN, QCVN…; thêm bằng nút *Viết tắt…*). Bấm Enter thì CAD gợi ý thêm cách nói
  cùng nghĩa (một lần cho mỗi từ khóa, lưu lại). Kết quả theo **điều / khoản / mục**, nhóm theo thư mục. Bấm vào kết quả để
  mở file (cụm từ đã chép sẵn: Ctrl+F rồi Ctrl+V); 📂 mở thư mục chứa file. Tích các đoạn rồi *Gửi cho CAD*: chỉ các đoạn
  đó được chèn vào ô nhập. Việc tìm chạy trên máy, không tốn lượt CAD. PDF scan chưa tìm được (liệt kê riêng).
- **Tab "Theo từ khóa"** (cạnh "Theo file" trong cửa sổ Tìm): gom đoạn từ nhiều từ khóa để tạo quy tắc. Chỉ tính tài liệu, không tính bản vẽ.
  - Trên: từ cậu gõ cùng các cách nói khác, và các cụm từ liên quan plugin tự tìm trong tài liệu (gõ "lối thoát nạn" ra "chiều rộng lối thoát
    nạn", "cửa thoát nạn"), kèm số chỗ và số file. Không tốn lượt CAD.
  - Tích một hay nhiều từ khóa: phần dưới liệt kê các đoạn chứa từ đó, tích sẵn hết, từ khóa tô đậm. Bỏ tích đoạn không liên quan rồi bấm
    **Tạo quy tắc** hoặc **Gửi cho CAD**.
  - Mỗi lần tạo quy tắc tối đa 20 đoạn, gửi CAD tối đa 12 đoạn. Tích quá thì plugin báo cần bỏ bớt bao nhiêu, không tự cắt.
- **🗂 Mục lục:** trong ô Tìm, bấm 🗂 cạnh một kết quả (hoặc để trống ô tìm rồi bấm tên file) để xem mục lục của file: Chương /
  Mục / Điều / mục đánh số 3.2.1 / tiêu đề Word, thụt lề theo cấp, kèm trang PDF. Bấm dòng để mở file, rê chuột xem nội dung,
  tích dòng để *Gửi cho CAD* hoặc *Tạo quy tắc*. File không có tiêu đề kiểu này thì báo không có mục lục.
- **Nhờ CAD lập quy tắc trong chat:** gõ ví dụ *"check các file tài liệu, liệt kê các quy tắc cần lưu ý"*. CAD xem mục lục, đọc
  đúng điều khoản, liệt kê quy tắc kèm nguồn (file · điều · trang), rồi mở **bảng duyệt** bộ quy tắc. Plugin dò lại câu gốc
  trong file: dòng nào không thấy (hoặc có số không có trong file) hiện ⚠ để bạn kiểm kỹ. Sửa / xóa / chọn layer rồi *Lưu* mới
  lưu vào thư mục dự án; chưa Lưu thì không áp dụng.
- **Bộ quy tắc**: tích các điều khoản có số, bấm *Tạo quy tắc*; CAD đề xuất bảng, cậu duyệt (sửa số, chọn layer, xóa
  dòng) rồi *Lưu*. Chip *"📏 <tên bộ> · n"* trong hàng chip trên ô nhập: bấm để bật / tắt, sửa, đổi bộ, kiểm tra bản vẽ. Khi bật: CAD nhận các quy tắc liên
  quan tới yêu cầu, báo trước sẽ áp quy tắc nào, cuối tin ghi đạt / chưa đạt; trước khi báo xong, plugin kiểm
  cả bản vẽ theo mọi quy tắc đo được (rộng, dài, bán kính, diện tích, chiều cao chữ, số lượng, khoảng thông thủy).
  - **Thứ tự ưu tiên:** bộ quy tắc dự án > chuẩn từ bản vẽ gốc > câu chat của bạn > skill. Bạn không nói số thì CAD tự theo
    thứ tự này, không hỏi; có thông báo khi bộ quy tắc khác skill / bản vẽ gốc.
  - **Yêu cầu trái quy tắc:** gõ *"vẽ hành lang rộng 1,2 m"* khi quy tắc là ≥ 1,4 m thì CAD chưa vẽ mà hiện thẻ ghi yêu cầu, quy tắc
    và nguồn. Bấm *Vẽ theo quy tắc*, hoặc *Vẽ theo yêu cầu (trái quy tắc)*: khi đó CAD vẽ 1,2 m, ghi rõ chỗ trái, và Kiểm tra bản
    vẽ vẫn báo vi phạm. Không bấm thì không gửi gì. Mỗi lần trái là một lần hỏi. Cỡ chữ / layer trái bản vẽ gốc cũng hỏi như vậy.
  - **Tên bộ quy tắc** sửa ở ô *Tên bộ quy tắc* trong bảng duyệt. Trùng tên bộ khác của dự án (không phân biệt hoa / dấu)
    thì hiện dòng đỏ ngay dưới ô tên, tên được chọn sẵn để gõ lại; chưa lưu.
  - **Bộ quy tắc lưu trong thư mục dự án:** mỗi lần *Lưu*, bộ quy tắc được ghi vào thư mục *Quy tắc ClaudeCAD* trong thư
    mục đầu tiên của dự án: `<tên bộ>.quytac.json` (dữ liệu plugin đọc) và `.docx`, `.pdf`, `.md` (bảng quy tắc + nguồn, để
    xem, in, gửi người khác; sửa tay các file này không đổi quy tắc, sửa trong bảng duyệt rồi Lưu). Đổi tên bộ thì file tên cũ
    được thay. Plugin chỉ ghi / xóa đúng các file này; thư mục không vào kết quả tìm. Máy cũng giữ một bản dự phòng: thư mục
    không ghi được (ổ mạng mất) thì vẫn lưu, lần mở dự án sau ghi lại.
  - **Mở bản vẽ mới / máy khác:** gắn thư mục dự án có sẵn *Quy tắc ClaudeCAD* thì mọi bộ quy tắc đã duyệt **tự bật**; khung chat
    hiện thẻ *"📏 Dự án "…" có n bộ quy tắc, đã bật n bộ"*. Không muốn dùng bộ nào thì bỏ tích ở chip 📏. Bộ mang nhãn `.doc` (từ tài liệu) hoặc `.dwg` (từ bản vẽ). Hai
    bộ quy định trái nhau thì plugin hỏi theo bộ nào trước khi vẽ. Hai người cùng sửa một bộ trong thư mục dùng chung: lưu đè bản người kia vừa sửa thì plugin hỏi trước.
  - **Gắn bộ quy tắc cho bản vẽ, từng bước:**
    1. Bấm 📁, chọn thư mục dự án. Đúng thì chip 📁 hiện tên dự án.
    2. Dự án đã có bộ quy tắc: các bộ tự bật. Đúng thì chip ghi *📏 <tên bộ>* hoặc *📏 3 bộ .doc .dwg*; bỏ tích bộ không cần.
    3. Chưa có bộ nào: bấm chip 📏, chọn một cách:
       *Thêm bộ quy tắc từ file…*, *Tìm điều khoản để tạo quy tắc (🔍)…* hoặc *Nhờ CAD lập từ tài liệu dự án*.
    4. Xem bảng duyệt, sửa chỗ sai, bấm *Lưu*.
  - **Thêm từ file:** Excel / Word / csv có bảng với cột *Đối tượng, Thông số, Điều kiện, Giá trị, Đơn vị* (thêm được *Đến, Layer, Phạm vi, Nguồn,
    Chữ nguồn*) thì vào thẳng bảng duyệt, không tốn token; lấy file đúng cột ở *Tải file Excel mẫu…*. Dòng thiếu đơn vị hoặc số khó hiểu
    (vd. "1.200") thành ghi chú để bạn sửa. File tiêu chuẩn dạng văn bản: plugin soạn sẵn câu nhờ CAD đọc, bạn bấm *Gửi* (có tốn token).
  - **File bạn tự đặt vào thư mục *Quy tắc ClaudeCAD*** không tự thành bộ quy tắc. Bấm *Quét lại thư mục quy tắc* để thấy file nào chưa dùng được;
    bản xem `.md` / `.docx` cũ của plugin thì có nút *Khôi phục*.
  - **Bộ do máy khác sửa / chưa duyệt trên máy này:** chip ghi *"📏 … · ⚠ xem lại"* và có thông báo tên máy + giờ sửa. Bộ đó
    **chưa được dùng** khi vẽ hay kiểm cho tới khi bạn bấm chip 📏 ▸ *Xem lại và dùng…* (hoặc nút cùng tên trên thẻ), xem bảng rồi *Lưu* (không sửa gì thì chỉ
    ghi nhận đã duyệt, không ghi lại thư mục chung). Plugin ghi vào thư mục quy tắc mà không hỏi trước; nếu trong đó đã có file
    cùng tên không phải của bộ (bạn tự đặt) thì file đó được giữ nguyên, bộ quy tắc ghi thành *"<tên> (2)"*.
    Bấm chip 📏 ▸ *Mở file quy tắc* (Word / PDF / Markdown), *Mở thư mục quy tắc*, *Xuất file quy tắc vào thư mục dự án*
    (ghi lại).
  - *Gợi ý layer* trong bảng duyệt dùng cả bảng layer chuẩn của skill và của bản vẽ gốc (gợi ý được layer chuẩn mà bản vẽ
    chưa có); thẻ bản vẽ gốc báo thêm chỗ cỡ chữ của bản vẽ cũ trái bộ quy tắc.
- **Kiểm tra bản vẽ**: kiểm các đối tượng đang chọn (hoặc cả bản vẽ nếu không chọn gì) theo các quy tắc "đo được" đã gán
  layer: kích thước một đối tượng (rộng / dài / bán kính / diện tích), chiều cao chữ, số lượng trên layer, khoảng thông thủy
  giữa hai đường song song (hành lang, vế thang). Bấm dòng vi phạm để phóng tới; còn vi phạm thì popup cho chọn *Sửa tất cả* / *Chọn từng cái* / *Giữ nguyên*.
  Lượt nào có vẽ cũng được kiểm cả bản vẽ như vậy trước khi báo xong. CAD nêu cách sửa trước, bạn bấm *Làm* mới sửa. Chỗ vi phạm được khoanh mây đỏ trên
  layer `CLAUDECAD-KIEMTRA` (không in), xóa bằng 📏 ▸ *Xóa đánh dấu kiểm tra*. So chặt: 1399 mm với yêu cầu 1400 mm là vi phạm.
  Lần đầu, plugin hỏi mỗi đối tượng ("cửa", "hành lang"…) nằm ở layer / block nào: CAD đoán, bạn bấm *Đúng* hoặc *Chọn lại*; lưu cho cả dự án. Sửa lại ở
  📏 ▸ *Khớp đối tượng với layer / block…*.
  Kết quả do máy đo, vẫn cần cậu kiểm lại.
- **Kiểm ở những đâu:** phần vẽ trong Model, trong block lồng nhau (ghi "trong block X"), trong bản vẽ nền đã nạp (ghi "trong nền KT.dwg") và chữ trên các
  trang in. Vi phạm trong bản vẽ nền chỉ được báo, không có nút sửa: mở đúng file nền để sửa. Bản vẽ quá lớn thì CAD ghi rõ đã kiểm bao nhiêu đối tượng.
- **Khoảng cách giữa đối tượng:** ghi thông số *khoảng cách* (tới cái cùng loại gần nhất, vd. đầu báo ≤ 9 m) hoặc *khoảng cách tới cửa thoát* (tới loại khác).
  Đo theo đường thẳng, chưa tính tường chắn và đường đi thực.
- **Mật độ:** ghi thành diện tích cho mỗi cái. "Ít nhất 1 bình cho 50 m²" là *diện tích mỗi cái trong phòng* ≤ 50 m2; "không quá 1 cái / 12 m²" là ≥ 12 m2. Phòng phải
  là polyline kín; không có thì quy tắc nằm ở nhóm "Không kiểm được".
- **Khi in PDF / lưu:** nhờ CAD in hoặc lưu mà bản vẽ còn vi phạm thì CAD dừng lại hỏi *Vẫn in* / *Xem vi phạm* / *Hủy*. Tự lưu (Ctrl+S) hoặc tự in thì AutoCAD làm ngay như
  thường, xong mới có popup "Đã lưu, còn N vi phạm"; chỉ báo lại khi danh sách vi phạm thay đổi.

### 5.8 Macro — chạy lại không cần CAD

Sau một lượt vẽ ưng ý, bấm **💾 Lưu macro** dưới câu trả lời và đặt tên. Mở ▷ **Macro**: **▶ Chạy** (vẽ lại đúng tọa độ
cũ), **📍 Tại điểm** (chọn điểm chèn, macro được dời tới đó), **Xóa**, **Mở thư mục**. Macro chạy không cần CAD nên
không tốn hạn mức. Một lần `U` hoàn tác cả macro. Macro không chạy khi bật Chỉ xem.

Ví dụ: lưu macro "ký hiệu trục" một lần, sau đó chèn ở nhiều vị trí bằng **📍 Tại điểm**.

### 5.9 Thu gọn khung chat

Bấm **⌄** để palette co lại, chỉ còn hàng công cụ và ô nhập một dòng; Enter là gửi.

- Lượt xong hiện dòng *"✓ Đã xong: … · bấm để xem"* (lỗi thì *"⊗ …"*). Bấm dòng đó hoặc **⌃** để mở rộng; đoạn chat còn nguyên.
- Khi CAD cần bạn quyết (xác nhận, kế hoạch, đăng nhập, kích hoạt), palette tự mở rộng.
- Trạng thái thu gọn không được nhớ cho lần mở AutoCAD sau.

### 5.10 Theo dõi tiến độ, gửi thêm ý, dừng

- **Tiến độ:** khi CAD đang làm, khung chat hiện dòng *"● Đang làm · 1 phút 12 giây · 5 thao tác — Esc để dừng"* và
  danh sách bước: ✓ xong, ● đang chạy, ⚠ lỗi. Đã bấm **Làm** trên thẻ kế hoạch thì thấy *"Bước 3/7: …"*, kèm ○ cho bước
  chưa làm.
- **Gửi thêm ý:** cứ gõ rồi Enter (nút Gửi đổi thành **Gửi thêm**). Tin chờ ở hàng *"⏳ Chờ gửi khi CAD xong lượt
  này…"* (có nút **Bỏ**) và tự gửi khi lượt xong. CAD không đọc tin này giữa chừng. Nếu lượt bị lỗi, bị dừng, hết hạn
  mức hoặc CAD đang hỏi "đồng ý?", chữ được trả về ô nhập để bạn tự quyết.
- **Dừng:** nhấn **Esc** khi con trỏ đang ở ô nhập, hoặc bấm **■**. Esc trong bản vẽ vẫn là Esc của AutoCAD. Phần đã vẽ
  xong vẫn giữ; gõ `U` một lần nếu muốn bỏ.

Ví dụ: trong lúc CAD vẽ mặt bằng, gõ *"thêm cửa sổ 1200 ở tường phía nam"* rồi Enter.

### 5.10b Tự động làm (bản thử)

Tick **Tự động** cạnh nút Gửi thì sau khi bạn duyệt kế hoạch, CAD làm một mạch, không hỏi giữa chừng.

- CAD tự quyết theo thứ tự: bộ quy tắc, bản vẽ gốc, nội dung chat và kế hoạch, skill, rồi cách làm thông dụng. Yêu cầu trái quy tắc thì vẽ theo quy tắc.
- **Kể cả xóa hoặc sửa nhiều đối tượng cũng không hỏi.** Xem lại ở mục **CAD đã tự quyết** trong báo cáo cuối; dòng *⚠ Giả định* là chỗ không tài liệu nào nói tới, nên xem trước. Sai thì bấm
  **Hoàn tác lượt này**.
- Thẻ kế hoạch vẫn hiện và chờ bạn duyệt. CAD không tự in, không tự lưu file nếu bạn chưa yêu cầu.
- Chỉ áp dụng cho đoạn chat đang mở, tới khi bỏ tick; đoạn chat mới luôn tắt. Lượt đang chạy thì chưa đổi được: muốn ngừng, bấm **■**.

### 5.10c CAD hỏi khi nào (bản thử)

- Việc nhỏ (layer, màu, kiểu chữ…): CAD tự chọn.
- Việc vừa, có căn cứ (kích thước phụ, tỉ lệ…): CAD tự chọn và ghi ở mục **CAD đã tự quyết** trong báo cáo cuối.
- Việc lớn (nhịp, chiều cao tầng, yêu cầu hiểu hai nghĩa…): hỏi, gom các câu vào một popup.
- Việc khó hoàn tác (xóa / sửa trên 20 đối tượng, trái bộ quy tắc, in): luôn hỏi, trừ khi bạn tick **Tự động**.

Muốn được hỏi cả việc vừa: ⚙ ▸ **Cách CAD làm việc** ▸ **Hỏi kỹ**.

### 5.11 Tiện ích khác

- **Sửa** trên tin nhắn cuối: sửa câu rồi gửi lại. Nếu lượt trước đã sửa bản vẽ, plugin tự hoàn tác lượt đó trước.
- **Copy** từng tin; ⤓ **Xuất** cuộc chat ra file `.md`. Thẻ lỗi có nút **Thử lại** gửi lại đúng yêu cầu vừa rồi.
- Cỡ chữ: **A− / A+** trong ⚙, hoặc Ctrl + lăn chuột.

## 6. An toàn bản vẽ

| Cơ chế | Cách hoạt động |
| --- | --- |
| Thẻ xác nhận | Trước khi xóa theo điều kiện hoặc sửa hơn 20 đối tượng, CAD dừng lại hỏi. Thẻ ghi to số đối tượng bị ảnh hưởng. **⌖ Xem trên bản vẽ** chọn sẵn các đối tượng đó để bạn nhìn. Bấm **Đồng ý** hoặc **Hủy**. Đang tick **Tự động** (mục 5.10b) thì không hỏi, chỉ ghi vào báo cáo |
| Kế hoạch nhiều bước | Việc lớn (cả mặt bằng, cả hệ MEP, khoảng trên 50 đối tượng): CAD trình thẻ **Kế hoạch** với các bước, kích thước, giả định. Chọn **Làm**, **Sửa kế hoạch** hoặc **Bỏ** |
| Lưu và in | CAD chỉ lưu bản vẽ hoặc xuất PDF khi bạn yêu cầu trong tin nhắn, trong kế hoạch đã duyệt hoặc trên thẻ vừa đồng ý; không thì hỏi trước. Ghi đè một file khác đã có cũng hỏi trước. Bạn tự lưu bằng Ctrl+S thì như thường |
| Hoàn tác cả lượt | Mọi thay đổi của một lượt là một bước hoàn tác. Gõ `U` một lần, hoặc bấm **Hoàn tác lượt này** dưới câu trả lời mới nhất. Lượt chỉ hỏi / đo không chiếm bước U |
| Phiên bản DWG | Ngay trước khi chat sửa bản vẽ, nếu bản sao gần nhất đã cũ hơn 30 phút, plugin lưu một bản sao DWG. Giữ 10 bản gần nhất. Bản vẽ đang mở không bị đụng tới |
| Chỉ xem | Bấm **🔓** (đang sửa được) để chuyển thành **🔒 Chỉ xem**. CAD chỉ đọc, đo, trả lời; không sửa bản vẽ. Lưu riêng cho từng bản vẽ |
| Chữ trong bản vẽ không phải lệnh | Nội dung có sẵn trong bản vẽ (chữ, thuộc tính…) không bao giờ được coi là lệnh cho CAD |

- Nút **Hoàn tác lượt này** tự ẩn khi bạn chạy lệnh AutoCAD khác, vì lúc đó `U` không còn đúng lượt chat.
- Thẻ kế hoạch tắt được ở ⚙ ▸ **Cách CAD làm việc** ▸ **Kế hoạch trước việc lớn**. Nên để bật.

**Xem phiên bản cũ.** ⟲ **Phiên bản** → **Xem**: bản sao mở trong một tab chỉ xem, ô chat bị khóa trong lúc xem. Bấm
**Đóng — về bản hiện tại** để quay lại. Phiên bản chỉ được lưu khi **chat** sửa bản vẽ (sửa tay không tạo phiên bản) và
không có cho bản vẽ chưa lưu (Drawing1…). Bật / tắt: ⚙ ▸ **An toàn bản vẽ** ▸ **Lưu phiên bản trước khi sửa**.

**Lời khuyên trước khi lưu bản vẽ:**

1. Lưu file DWG trước khi giao việc lớn, để có phiên bản dự phòng và giữ lịch sử chat.
2. Sau mỗi lượt, xem dòng **Thay đổi** và bấm **Xem kết quả** để kiểm tra đúng chỗ, đúng layer.
3. Đọc kỹ thẻ xác nhận: số đối tượng có hợp lý không. Chưa chắc thì bấm **⌖ Xem trên bản vẽ**.
4. Kiểm tra lại các kích thước quan trọng bằng lệnh đo của AutoCAD, hoặc nhờ CAD đo lại.
5. Thấy sai thì `U` ngay, trước khi chạy lệnh khác.
6. Chỉ cần hỏi đáp trên bản vẽ quan trọng thì bật **Chỉ xem**.
7. CAD có thể nhầm. Bạn vẫn là người kiểm tra và chịu trách nhiệm cuối cùng với bản vẽ.

## 7. Tài khoản và hạn mức

**Xem hạn mức**

- Dòng nhỏ ở hàng trên cùng: mức dùng của lượt vừa rồi, chi phí ước tính của phiên, % hạn mức của gói.
- Thanh hạn mức tự hiện khi đã dùng từ 50%: *"Hạn mức 5 giờ · đã dùng 41%"* và giờ làm mới.
- Từ khoảng 80%: có thông báo nhỏ cảnh báo sắp hết.

**Khi hết hạn mức**, cuộc chat hiện một thẻ ghi loại hạn mức (5 giờ hoặc tuần), giờ làm mới và đếm ngược. Bạn có thể:

- bấm **Tự gửi lại lúc HH:mm**: plugin tự gửi lại yêu cầu vừa rồi khoảng 1 phút sau khi hạn mức làm mới (cứ để AutoCAD
  mở). Gửi tin mới hoặc bấm Chat mới thì việc tự gửi lại bị hủy;
- bấm **Dùng API key**: dùng API key trả theo lượng dùng, không phụ thuộc hạn mức gói;
- trong lúc chờ, vẫn chạy được macro đã lưu (không tốn hạn mức).

**Tiết kiệm hạn mức:** dùng macro cho việc lặp lại; chọn **Mức suy nghĩ** thấp cho việc đơn giản; tắt **Tự kiểm tra bằng
ảnh** nếu không cần (mỗi ảnh tốn thêm một ít).

**⚙ ▸ Tài khoản AI**

- *"Đang dùng: …"*: tài khoản đang dùng.
- **Đăng nhập Claude**: đăng nhập tài khoản Claude trên trình duyệt.
- **Đổi tài khoản**: đăng xuất rồi đăng nhập tài khoản Claude khác.
- **Đăng xuất**: đăng xuất tài khoản Claude trên máy này.
- **Dùng API key**: dán API key Anthropic (tạo ở console.anthropic.com, trả theo lượng dùng). Key được lưu mã hóa cho riêng
  tài khoản Windows của bạn và được ưu tiên hơn tài khoản Claude. **Xóa key đã lưu** để quay về tài khoản Claude.

Plugin chỉ dùng được tài khoản Claude hoặc API key Anthropic. Chọn model và **Mức suy nghĩ** ở ⚙ ▸ **Cách CAD làm
việc**: mức càng cao thì CAD cân nhắc càng kỹ, nhưng chậm hơn và tốn hạn mức hơn.

## 8. Cập nhật và gỡ cài đặt

**Cập nhật**

- Khung chat tự kiểm tra bản mới mỗi ngày và báo trong chat.
- Từ bản 0.9.9, chủ plugin có thể chọn bản riêng cho máy bạn và cách báo. Khi đó khung chat hiện thẻ **"Có phiên bản X"**
  (hoặc thẻ cam **"Máy này cần cập nhật lên bản X"** khi máy đang chạy bản quá cũ):
  - **Tải về**: mở trình duyệt tải `ClaudeCAD-Setup.exe` của đúng bản đó từ trang phát hành chính thức trên GitHub. Chạy
    file vừa tải; bộ cài sẽ nhắc đóng AutoCAD.
  - **Để sau**: ẩn thẻ tới lần mở AutoCAD sau. Thẻ hiện lại mỗi lần mở AutoCAD tới khi máy chạy đúng bản.
  - Có máy chỉ thấy thẻ không có nút, hoặc không thấy gì: đó là lựa chọn của chủ plugin.
- **Hỏi ngay** (từ bản kế tiếp): hỏi CAD *"có bản cập nhật mới không?"*, hoặc bấm ⚙ ▸ **Trợ giúp** ▸ **⟳ Kiểm tra cập
  nhật**. Plugin hỏi chủ plugin và trang phát hành ngay lúc đó, hiện lại thẻ cập nhật (kể cả thẻ đã bấm *Để sau*) và trả lời
  đúng như thẻ. Máy cũng nhận ngay thay đổi chủ plugin vừa làm (khóa, thời hạn, tin nhắn). Tối đa 1 lần mỗi phút.
- **Tin nhắn từ chủ plugin** (thẻ ✉): chủ plugin gửi riêng cho máy bạn, hiện một lần. Bấm **Đã đọc** để ẩn.
- Gõ `CLAUDECHATUPDATE` để tải. Bản mới được cài khi bạn đóng AutoCAD. Hoặc tải lại `ClaudeCAD-Setup.exe` và chạy đè.
- Skill bạn đã thêm / sửa, macro, mẫu lệnh, lịch sử chat đều được giữ nguyên. Không phải nhập lại key.
- Các skill mẫu đi kèm plugin: nếu bạn chưa sửa thì được thay bằng bản mẫu mới ở lần mở AutoCAD đầu tiên sau khi cập nhật; nếu bạn đã sửa thẳng skill mẫu thì phần sửa được giữ lại thành skill riêng `<tên>-sua` (nhãn You), còn skill mẫu trở về bản mới.

**Gỡ cài đặt:** đóng AutoCAD, vào Windows **Settings → Apps → ClaudeCAD for AutoCAD → Uninstall**.

- Gỡ không cần mạng. Từ bộ cài 0.9.9, có mạng thì bộ cài báo giờ gỡ về bảng thiết bị của chủ plugin (chỉ để ghi chú,
  chờ tối đa vài giây). Cài lại thì máy dùng tiếp như trước, không phải kích hoạt lại.
- Dữ liệu của bạn (lịch sử chat, macro, mẫu lệnh) vẫn nằm trong `%LocalAppData%\ClaudeCAD` và `%AppData%\ClaudeCAD`. Xóa
  tay nếu không cần nữa.

## 9. Xử lý sự cố

| Hiện tượng | Cách làm |
| --- | --- |
| Không thấy khung chat | Gõ `CC`. Khung chat đang tự ẩn hoặc đã đóng: bấm icon ClaudeCAD ở thanh trạng thái. Ctrl+Shift+Space không chạy: bật lại ở ⚙ ▸ **Phím tắt Ctrl+Shift+Space** |
| AutoCAD báo không có lệnh `CC` / `CLAUDECHAT` | Plugin chưa được nạp. Kiểm tra AutoCAD là bản đầy đủ 2022–2027 (không phải LT). Đóng AutoCAD, chạy lại bộ cài, mở lại AutoCAD |
| Windows chặn bộ cài ("Windows protected your PC") | Bấm **More info → Run anyway** |
| Bộ cài báo "The source file is corrupted" | File tải về bị hỏng. Tải lại vào ổ của máy (không chạy từ ổ mạng / USB), hoặc tạm tắt phần mềm diệt virus khi cài |
| Thẻ **🔒 Kích hoạt ClaudeCAD**, không gửi được tin | Máy chưa được duyệt. Bấm **Sao chép** mã máy, gửi cho chủ plugin. Được duyệt thì bấm **Kiểm tra lại**; hoặc dán key rồi bấm **Kích hoạt** |
| Thẻ **🔒 ClaudeCAD tạm khóa**: máy bị chủ plugin tạm khóa | Liên hệ chủ plugin / người cấp key. Khi được mở lại, bấm **Kiểm tra lại** là dùng tiếp ngay, không cần key mới |
| Thẻ 🔒 *"Hết thời hạn sử dụng…"* | Liên hệ chủ plugin để gia hạn. Gia hạn xong bấm **Kiểm tra lại** (cần mạng). Đừng chỉnh lùi ngày giờ Windows: plugin phát hiện và khóa luôn |
| Thẻ 🔒: quá 7 ngày không kiểm tra được với chủ plugin | Kết nối mạng rồi bấm **Kiểm tra lại** |
| Thẻ 🔒: đồng hồ máy chậm hơn lần dùng trước | Chỉnh lại ngày giờ Windows cho đúng, kết nối mạng, bấm **Kiểm tra lại** |
| Key báo sai | Key chỉ dùng trên máy có đúng mã máy đó. Cài lại Windows / thay mainboard thì mã máy đổi: xin duyệt lại |
| Chưa đăng nhập / lỗi đăng nhập | ⚙ ▸ **Tài khoản AI** ▸ **Đăng nhập Claude**, đồng ý trên trình duyệt |
| Trợ lý không phản hồi, icon xám, đứng mãi ở "Đang khởi động..." | Kiểm tra mạng. Gõ `CLAUDECHATRESTART` để khởi động lại trợ lý, rồi gửi lại yêu cầu (hoặc bấm **Thử lại** trên thẻ lỗi) |
| Hết hạn mức | Chờ giờ làm mới (**Tự gửi lại lúc …**) hoặc **Dùng API key**. Xem mục 7 |
| Kết quả sai | Gõ `U` một lần hoặc bấm **Hoàn tác lượt này**, rồi nói lại rõ hơn (kích thước, layer, vị trí). Hoặc bấm **Sửa** trên tin nhắn cuối: plugin tự hoàn tác lượt trước rồi gửi lại. Đã lỡ chạy nhiều lệnh khác: xem bản cũ ở ⟲ **Phiên bản** |
| CAD không theo đúng chuẩn công ty | Mở ✦ **Skill**, kiểm tra skill đúng đang ở phần *Đang dùng*, bỏ skill không liên quan. Vẫn lẫn chuẩn cũ thì bấm ⊞ **Chat mới** |
| ⟲ Phiên bản trống | Bản vẽ chưa lưu (Drawing1), mới chỉ sửa tay, hoặc tính năng đang tắt ở ⚙ ▸ **An toàn bản vẽ** |
| Mở lại AutoCAD thì mất lịch sử chat | Bản vẽ chưa lưu không giữ lịch sử. Lưu bản vẽ thành file DWG trước khi chat |
| Icon trên khung chat hiện ô vuông trống | Rê chuột để xem tooltip tên nút. Báo người hỗ trợ kèm ảnh chụp |

### Gửi báo cáo lỗi

1. Gõ `CLAUDECHATSELFTEST` trước, để báo cáo có kết quả tự kiểm tra mới nhất. Có dòng ✗ thì chép lại nguyên dòng.
2. Bấm ⚙ ▸ **Trợ giúp** ▸ **Gửi báo cáo lỗi** (hoặc nút cùng tên trên thẻ lỗi). File
   `ClaudeCAD-baocao-<tên máy>-<ngày giờ>.zip` hiện trên Desktop, Explorer mở sẵn.
3. Gửi file đó cho người hỗ trợ, kèm một dòng mô tả (đã làm gì, thấy gì) và ảnh chụp cả cửa sổ AutoCAD (Win+Shift+S),
   thấy được khung chat và thanh trạng thái.
4. Khung chat không mở được: gõ `CLAUDECHATLOG`, nén cả thư mục log vừa mở rồi gửi.
5. Lỗi khi cài / kích hoạt: chụp trang bộ cài đang đứng và chữ báo lỗi. Chỉ gửi mã máy `CC-…`, không gửi key.

File báo cáo gồm: thông tin máy / AutoCAD / plugin, trạng thái trợ lý và tài khoản, log 3 ngày gần đây, kết quả tự kiểm
tra, log cài đặt. File **không** có lịch sử chat, bản vẽ hay ghi chú dự án; API key và mã đăng nhập trong log được che.

## 10. Dữ liệu và quyền riêng tư

**Lưu trên máy của bạn**

| Dữ liệu | Nơi lưu |
| --- | --- |
| Lịch sử chat, bản sao phiên bản DWG, biên bản theo dõi sửa tay | `%LocalAppData%\ClaudeCAD` |
| Cài đặt, macro, mẫu lệnh riêng | `%AppData%\ClaudeCAD` |
| Skill | `%AppData%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle\Contents\skills\` |
| Ghi chú dự án (ô Dự án) | File `ClaudeCAD-ghichu.md` cạnh file DWG |
| API key (nếu dùng) | Lưu mã hóa, chỉ tài khoản Windows của bạn đọc được |

Biên bản theo dõi sửa tay không ghi gì vào file DWG và tự xóa sau 90 ngày không dùng. Nếu bật ⚙ ▸ **Biên bản cạnh bản
vẽ** (mặc định tắt), plugin lưu thêm thư mục ẩn `.claudecad` cạnh file DWG, để máy khác có cài plugin cũng biết bản vẽ đã
được sửa tay.

**Gửi cho CAD qua mạng.** Chỉ nội dung yêu cầu và dữ liệu bản vẽ cần cho lượt đó được gửi tới Claude:

- câu bạn gõ, cùng ảnh bạn đính kèm hoặc vùng bạn chụp;
- dữ liệu bản vẽ CAD cần đọc cho lượt đó: thông tin bản vẽ, layer, đối tượng đang chọn, tóm tắt phần bạn sửa tay;
- ghi chú dự án, skill đang dùng, tỷ lệ đang chọn;
- ảnh vùng vừa vẽ mà CAD tự chụp để soát lỗi (khi bật **Tự kiểm tra bằng ảnh**).

Chế độ Chỉ xem chỉ ngăn sửa bản vẽ; CAD vẫn đọc dữ liệu bản vẽ để trả lời.

**Chủ plugin thấy gì.** Để quản lý giấy phép, chủ plugin thấy: tên máy, tên người dùng Windows, mã máy, lần cuối dùng,
phiên bản plugin.

## 11. Bảng lệnh tóm tắt

| Lệnh / phím | Việc |
| --- | --- |
| `CC` hoặc `CLAUDECHAT` | Mở khung chat |
| **Ctrl+Shift+Space** | Mở khung chat, con trỏ ở ô nhập |
| `CLAUDECHATRESTART` | Khởi động lại trợ lý khi không phản hồi |
| `CLAUDECHATUPDATE` | Tải bản mới (cài khi đóng AutoCAD) |
| `CLAUDECHATSELFTEST` | Tự kiểm tra; báo cáo ✓ / ✗ mở trong Notepad |
| `CLAUDECHATHISTORY` | Tìm lại đoạn chat cũ: của bản vẽ chưa lưu, của file đã dời chỗ hoặc bị lưu đè |
| `CLAUDECHATLOG` | Mở thư mục log |
| `U` | Hoàn tác cả lượt chat gần nhất (hoặc cả một lần chạy macro) |
| Enter / Shift+Enter | Gửi (khi CAD đang làm: Gửi thêm) / xuống dòng |
| Esc (con trỏ ở ô nhập) | Dừng lượt đang chạy |
| ↑ / ↓ trong ô nhập | Gọi lại tin đã gửi |
| `/` · `@` | Chọn mẫu lệnh · chèn tên layer, block, kiểu chữ, kiểu kích thước, layout |
| Ctrl+V | Dán ảnh hoặc bảng Excel |
| Ctrl + lăn chuột | Đổi cỡ chữ |
