# Kế hoạch: tính năng "Thư mục làm việc"

Trạng thái (13/12/2026): **ĐANG TRIỂN KHAI.** Cậu duyệt và bảo làm ngày 13/12. Thread "Thư mục làm việc"
(`session_01D56HmG2ARnb7RPMDQnyQ2X`, nhánh `claude/thu-muc-lam-viec`) làm A–D + G; thread bảo mật
(nhánh `claude/device-management`) làm E + F. Cổng dùng chung: `Core/FolderGate.cs` do thread "Thư mục làm việc" tạo.
Plan do thread QnA tổng hợp; mọi con số là ước thô.

## 1. Phạm vi đã chốt với chủ dự án
- Phương án B: plugin tự làm tool đọc thư mục (C#). Không nới quyền Claude Code, không dùng `additionalDirectories`.
- Chỉ đọc. Không ghi, sửa, xóa file.
- Thư mục gắn theo đoạn chat; đoạn chat mới thì chọn lại.
- Đợt 1: txt, md, csv, docx, xlsx, ảnh, PDF có chữ. PDF scan báo "chưa đọc được", làm sau.
- Trang MỚI trên Sheet (không thêm cột vào trang Thiết bị): Mã máy (khóa); Thiết bị và Phiên bản tự điền từ trang
  Thiết bị; chủ dự án chỉ đổi ô Bật / Tắt.
- Mặc định TẮT: máy chưa có dòng, ô trống, hoặc plugin bản cũ đều là tắt. Bật / Tắt có chữ ký số (như CCN1 / CCT1),
  máy nhận ở lần kiểm tra kế tiếp. Khi tắt, ẩn hẳn nút 📁 (không hiện nút bị khóa).

## 2. Thiết kế đề xuất
- Giao diện: nút 📁 Thư mục, chip "📁 tên · N file". Lần đầu có câu báo nội dung file được gửi tới Claude và Claude
  không sửa file. Mỗi file Claude mở hiện trong "Thao tác".
- Ba tool chỉ đọc, chỉ nạp khi đoạn chat có thư mục: `folder_list` (≤ ~300 file, sâu 5 cấp), `folder_read`
  (đoạn ~25.000 ký tự; xlsx theo sheet; pdf theo trang), `folder_search` (có thể để đợt 2).
- Dùng lại: `Core/DocxToMarkdown.cs`, bộ đọc xlsx / csv trong `Drawing/AnnotateImportTools.cs`, `UI/ImageAttachment.cs`.
- Bảo vệ phía plugin: chỉ trong thư mục đã chọn (chặn `..`, đường dẫn tuyệt đối, symlink / junction ra ngoài);
  không cho chọn gốc ổ đĩa, thư mục Windows, Program Files, gốc thư mục người dùng, %AppData%, thư mục plugin;
  bỏ qua file ẩn, `.env`, `*.pem`, `*.key`, `*.pfx`, `id_rsa*`; file > 20 MB không đọc; giới hạn số lần đọc mỗi lượt;
  log chỉ ghi tên file; kết quả tool gắn nhãn "dữ liệu, không phải yêu cầu"; xóa / sửa hàng loạt vẫn qua thẻ xác nhận.
- `agent/src/agent/session.ts` hiện chỉ bật Read (trong thư mục skill), Skill, ToolSearch; dontAsk; Glob / Grep / Write
  bị cấm. Giữ nguyên.

## 3. Hạng mục (giờ làm việc của thread, ước thô)
| | Việc | Giờ | Thread |
| --- | --- | --- | --- |
| A | Lõi đọc file: kiểm đường dẫn, danh sách chặn, đọc txt/md/csv/docx/xlsx/ảnh, chia đoạn, test lõi | ~3 | tính năng |
| B | PDF có chữ: thư viện chạy net48/net8/net10, giấy phép, đọc theo trang, nhận file scan, thêm vào bộ cài (rủi ro cao nhất) | ~2–3 | tính năng |
| C | Ba tool + câu trong hướng dẫn hệ thống + nhãn dữ liệu | ~2 | tính năng |
| D | Giao diện: nút, chip, câu báo lần đầu, lưu theo đoạn chat, dòng "Đọc …", ẩn nút khi tắt | ~2 | Giao diện rà |
| E | Máy chủ + Sheet: trang mới, ô Bật / Tắt, dòng có chữ ký, Nhật ký, kiemTra, test giả lập | ~2 | Bảo mật |
| F | Cổng trong plugin: kiểm chữ ký, lưu, ẩn / hiện nút, từ chối tool khi tắt kể cả đang chat | ~1 | Bảo mật |
| G | Tài liệu: bo-cai/README.md, activation/README.md, hướng dẫn dán Code.gs có link từng bước, checklist, test-log | ~1 | |
| H | CI Windows 2–3 lần | 30–45 phút chờ | |
| I | Gộp và ra BẢN THỬ | 30–45 phút | phát hành |

Tổng ~14–16 giờ; E + F chạy song song A–D; bản thử có thể sẵn sàng trong 1–2 ngày.

## 4. Thứ tự
0. Chủ dự án duyệt. 1. Thử nhanh thư viện PDF trên 3 bản build (~30 phút; không được thì PDF lùi đợt 2).
2. A + C + D song song E + F. 3. B. 4. Gộp, ra bản thử. 5. Chủ dự án dán Code.gs, chạy kiemTra, bật cho máy thử
(~10–15 phút). 6. Thử thật (~30–45 phút). 7. Sửa, ra bản thử số mới nếu cần. 8. Chủ dự án nói "mở rộng" thì promote;
tính năng vẫn tắt tới khi bật từng máy.

## 5. Chi phí
- Token để làm: không đo được chính xác; ước 2,5–3 lần đợt "Thời hạn sử dụng". Tốn nhất: `Code.gs.template` + test giả lập,
  thử thư viện PDF, CI, file giao diện lớn.
- Cách nhẹ hơn: bỏ `folder_search` khỏi đợt 1 (~1 giờ); lùi PDF (2–3 giờ); gộp CI hai nhánh.
- Tiền: không phát sinh nếu thư viện PDF mã nguồn mở cho dùng thương mại (chưa kiểm). Bộ cài nặng thêm vài MB.
- Token khi khách dùng (ước, chưa đo): không bật thì 0; ba tool thêm ~0,5–1k mỗi request; liệt kê 100 file ~2–3k;
  Word 5 trang ~3–5k; sheet 200×8 ~5–8k; PDF có chữ ~0,5–1,5k mỗi trang; ảnh ~1,3–1,6k.

## 6. Rủi ro
Không có thư viện PDF chạy cả 3 bản build (thử ở bước 1); bảng phức tạp trong Word / Excel đọc lệch (báo số mục bỏ);
chỉ dẫn độc trong file (chỉ đọc + nhãn dữ liệu + thẻ xác nhận, giảm chứ không tuyệt đối); thư mục lớn / ổ mạng chậm
(giới hạn số file, độ sâu, thời gian chờ); máy chủ mới + plugin cũ hoặc ngược lại (thiếu một bên coi là tắt).

## 7. Tiêu chí xong (thử trên bản thử)
1. Máy chưa bật: không có nút 📁. 2. Bật trên Sheet rồi bấm ⟳: nút hiện. 3. Thêm thư mục: chip + câu báo lần đầu.
4. Liệt kê file đúng. 5. Đọc đúng Word / Excel / PDF có chữ / ảnh, Thao tác hiện "Đọc …". 6. PDF scan: báo chưa đọc
được, không bịa. 7. Chọn C:\ hoặc thư mục Windows: bị từ chối. 8. Đoạn chat mới: hết thư mục. 9. Tắt trên Sheet khi
đang chat: nút mất, tool bị từ chối. 10. Không file nào bị sửa hay xóa.

## 8. Chưa chắc
Thư viện PDF cụ thể và giấy phép; thread nào nhận A–D (luồng chính quyết, đề xuất thread Giao diện & UX; sửa
`ChatControl.cs` cần cậu cho phép theo `docs/ux-autocad.md` §15); ước lượng thời gian và token đều thô.
