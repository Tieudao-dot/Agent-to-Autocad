# Thử bộ tính năng vẽ shop trên AutoCAD thật (bộ cài thử 0.9.18.3)

Khoảng 60–90 phút. **Chỉ thử trên bản sao** của một dự án cũ, không thử trên bộ đang làm.

## Cài

1. Đăng nhập tài khoản GitHub có quyền xem kho riêng: https://github.com/login . Đúng khi góc phải hiện ảnh đại diện.
2. Mở https://github.com/deptraibietdesign-coder/claudecad-ci/releases/tag/trial-0.9.18.3 , mục **Assets**, bấm **ClaudeCAD-Setup.exe**. File 144.030.990 byte.
   Trang báo 404 nghĩa là chưa đăng nhập đúng tài khoản.
3. Đóng AutoCAD, chạy file. Windows cảnh báo thì bấm **More info → Run anyway**.
4. Mở AutoCAD, gõ `CLAUDECHATSELFTEST`. Báo cáo phải ghi phiên bản 0.9.18.3 và các dòng ✓.

Muốn về bản chính thức: tải lại từ https://github.com/Tieudao-dot/Agent-to-Autocad/releases/latest , gỡ bản thử trong Settings → Apps rồi cài lại.

## Chuẩn bị

- Chép một bộ shop cũ (nhiều file DWG, có khung tên) sang thư mục mới, thêm PDF có góp ý, PDF scan, tài liệu quy định của dự án nếu có.
- Mở một bản vẽ trong đó, bấm 📁 chọn thư mục, bật skill `quy-trinh-shop`.

## Thử (việc rủi ro nhất đứng trước)

| # | Gõ | Đúng khi |
| --- | --- | --- |
| 1 | lập danh sách tờ của dự án | Số tờ, tên tờ, tỷ lệ khớp; nêu tên file không đọc được |
| 2 | đổi ngày trong khung tên cả bộ thành 24/12/2026 (bấm giờ) | Hỏi trước, thẻ ghi đủ file; mở vài file thấy ngày mới, nét và chữ không hỏng; bản cũ nằm trong `Shop ClaudeCAD\Bản sao` |
| 3 | lấy lại bản cũ | File về như trước |
| 4 | in cả bộ, gộp một PDF | Đủ tờ, đúng thứ tự, khổ giấy, nét in; bản vẽ đang mở không bị chuyển |
| 5 | in lại lần nữa | Hỏi trước khi ghi đè |
| 6 | ghi kích thước theo trục phía dưới mặt bằng; rồi: dời trục 2 sang phải 200 | Kích thước đổi theo |
| 7 | đặt ký hiệu chi tiết 1 trỏ tới tờ KT-05; rồi đổi số tờ đó | Ký hiệu đổi theo |
| 8 | tính số cửa cả bộ, xuất Excel | Khớp đếm tay; nền dùng chung không cộng hai lần |
| 9 | liệt kê chỗ ống gió cắt ống nước | Khớp người soát (chỉ xét mặt bằng) |
| 10 | kiểm cả bộ trước khi trình | Chưa có quy tắc về tờ thì phải ghi "KHÔNG kết luận đạt" |
| 11 | tờ KT-02 sửa ngày 24/12/2026: đổi vị trí cửa; rồi: đặt bảng lần sửa | Chỉ KT-02 tăng lần sửa |
| 12 | đọc góp ý trong file PDF … | Đúng nội dung, đúng tờ; PDF scan thì xem được trang |
| 13 | đổi chữ TCVN3 trong bản vẽ sang Unicode | Xem trước rồi mới đổi; bấm U một lần là về như cũ |

Đổi số tờ, tên file trong câu cho khớp bộ của cậu.

## Gửi lại

- Số thứ tự việc bị sai và ảnh chụp.
- **Việc 2: thời gian CAD làm và thời gian làm tay.** Số này quyết định giữ hay bỏ phần sửa nhiều file.
