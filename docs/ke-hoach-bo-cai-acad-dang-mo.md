# Kế hoạch: bộ cài không chặn nhầm khi AutoCAD vừa đóng

*Soạn 04/12/2026, thread Gộp nhánh & phát hành, theo yêu cầu của chủ dự án (qua thread QnA). **Chủ dự án duyệt bản
đầy đủ 04/12; đã code** trên `claude/release`: `installer/ClaudeCAD.iss` (`ProbeAcad`, `WaitForAcad`,
`CloseAcadForUser`, `PrepareToInstall`), `installer/acad-check.ps1`, test tĩnh `agent/test/installer-acad.test.ts`.
Mục thử ở `docs/test-log.md` đánh số AC-1 … AC-5 (số I-7 … đã có người dùng).*

## 1. Lỗi

Đang mở AutoCAD thì chạy bộ cài, rồi đóng AutoCAD và bấm **Retry**: bộ cài vẫn báo "AutoCAD đang mở" và không cài được.

Nguyên nhân, đọc trong `installer/ClaudeCAD.iss` (`AcadRunning`, `PrepareToInstall`, có từ 0.9.7):

- Bộ cài dò bằng `tasklist /FI "IMAGENAME eq acad.exe"`. Lệnh này thấy **mọi** `acad.exe` trên máy: của tài khoản
  Windows khác, của Civil 3D, và cả AutoCAD đã đóng cửa sổ nhưng tiến trình còn chạy thêm 10–30 giây (hoặc bị treo).
- Bấm Retry là dò lại ngay, không chờ.

ClaudeCAD cài vào thư mục riêng của tài khoản đang đăng nhập
(`%APPDATA%\Autodesk\ApplicationPlugins\ClaudeCAD.bundle`). AutoCAD của tài khoản khác không bao giờ nạp thư mục này,
nên không cần chặn vì nó.

## 2. Sửa (bản đầy đủ)

1. **Chỉ chặn AutoCAD của tài khoản đang cài.** Dò `acad.exe` bằng PowerShell, lấy PID, tài khoản chạy, phiên và đường
   dẫn nếu đọc được. AutoCAD của tài khoản khác chỉ được ghi vào log, không chặn.
2. **Thêm kiểm tra file bị giữ.** Thử mở các file `ClaudeCAD.Plugin.dll` trong thư mục cài ở chế độ ghi độc quyền. Nếu
   file vẫn đang bị giữ mà không thấy AutoCAD của tài khoản này, hộp thông báo ghi rõ đang có AutoCAD ở tài khoản nào.
   Tớ chưa thấy trường hợp này xảy ra được; thêm vào để chắc chắn.
3. **Tự chờ AutoCAD tắt hẳn.** Thấy AutoCAD thì bộ cài hiện dòng **"Đang chờ AutoCAD đóng…"** và dò lại mỗi giây, tối đa
   30 giây, rồi mới hỏi. Bấm **Thử lại** cũng chờ như vậy.
4. **Hộp thông báo mới** (vẫn tiếng Việt), có ba nút **Đóng AutoCAD giúp tôi** / **Thử lại** / **Hủy**. Hộp ghi rõ đang
   thấy AutoCAD nào: `acad.exe`, PID, tài khoản Windows, đường dẫn (ví dụ `…\AutoCAD 2025\acad.exe`).
5. **"Đóng AutoCAD giúp tôi"**:
   - Hỏi trước: "Hãy lưu bản vẽ. Bộ cài sẽ yêu cầu AutoCAD đóng; AutoCAD sẽ hỏi lưu bản vẽ chưa lưu."
   - Đóng nhẹ trước: gửi lệnh đóng cửa sổ, nên AutoCAD tự hỏi lưu như khi bấm ✕. Chờ tối đa 60 giây.
   - Còn chạy thì hỏi lần hai: "AutoCAD chưa đóng (có thể đang chờ cậu trả lời hộp lưu bản vẽ, hoặc bị treo). Buộc dừng?
     Phần chưa lưu sẽ mất." Chỉ khi cậu chọn **Buộc dừng** mới dừng hẳn tiến trình.
   - Chỉ đụng tới `acad.exe` của tài khoản đang cài. Với tài khoản khác bộ cài không có quyền (cài không cần quyền
     admin), hộp ghi: "AutoCAD đang chạy ở tài khoản X, đăng nhập tài khoản đó để đóng."
6. **Cài ngầm** (`/VERYSILENT`, cài cho nhiều máy): không hiện hộp nào. Bộ cài chờ 30 giây rồi dừng với lý do rõ ràng,
   không tự tắt AutoCAD.
7. **Log chẩn đoán** (file log của bộ cài): từng `acad.exe` thấy được kèm PID, tài khoản, phiên, đường dẫn; thời gian
   chờ; file nào bị giữ; nút cậu đã bấm.

Plugin và máy chủ không đổi.

## 3. Thử (chỉ thử được trên Windows thật; CI chỉ biên dịch được script bộ cài)

Thêm vào `docs/test-log.md`:

- **I-7** Cài đè ngay sau khi đóng AutoCAD: có dòng "Đang chờ AutoCAD đóng…", rồi cài được, không hiện hộp lỗi.
- **I-8** AutoCAD mở có bản vẽ chưa lưu, bấm **Đóng AutoCAD giúp tôi**: AutoCAD hỏi lưu bản vẽ, lưu xong thì đóng và
  cài tiếp.
- **I-9** AutoCAD treo (giả lập bằng cách mở hộp thoại rồi không trả lời): sau 60 giây có hỏi **Buộc dừng**.
- **I-10** Tài khoản Windows khác đang mở AutoCAD: bộ cài không chặn, log có ghi tài khoản đó.
- **I-11** Cài ngầm `/VERYSILENT` khi AutoCAD đang mở: không có hộp nào; dừng sau khoảng 30 giây, log ghi lý do.

## 4. Phát hành

Bộ cài thay đổi thì phải dùng số mới.

**Cập nhật 04/12/2026:** 0.9.13 đã là bản chính thức, mở cho mọi máy (CI `promote` run 47277619480), nên
phần sửa bộ cài này đi vào bản kế tiếp (0.9.14). Code đang nằm ở kho `claude/deploy-product`
([`deploy-product.md`](deploy-product.md)), chờ chủ dự án quyết xuất bản.

## 5. Ước tính

| | Bản đầy đủ (mục 2) | Bản nhẹ (mục 6) |
| --- | --- | --- |
| Thời gian | khoảng 1,5–2 giờ | khoảng 40 phút |
| Lượt CI (`release: "false"`) | 1–2 | 1 |
| Chi phí token | ngang một đợt phát hành thường; tốn nhất là viết Pascal + PowerShell trong `.iss` và chờ CI | khoảng một nửa |

Tớ không thấy số token chính xác.

Rủi ro: CI chỉ biên dịch được script, không chạy được trên Windows thật. Hộp thoại 3 nút dùng `TaskDialogMsgBox` của
Inno Setup 6, CI vẫn đang cài bản 6. Tớ sẽ thêm test tĩnh (đọc file `.iss`) để giữ các điểm chính: chỉ dừng tiến trình
của tài khoản hiện tại, buộc dừng phải hỏi lại, cài ngầm không tự tắt AutoCAD.

## 6. Phương án nhẹ hơn

Chỉ làm mục 1, 3, 6, 7: chỉ chặn AutoCAD của tài khoản đang cài, tự chờ 30 giây, có log chẩn đoán. Giữ hộp Retry / Hủy
như cũ. Không có nút "Đóng AutoCAD giúp tôi", không có kiểm tra file bị giữ.

Phần này đã sửa đúng lỗi cậu gặp. Mất đi là: AutoCAD bị treo thì cậu vẫn phải tự tắt bằng Task Manager.
