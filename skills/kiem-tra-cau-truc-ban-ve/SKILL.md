---
name: kiem-tra-cau-truc-ban-ve
description: "Quy trình rà soát / audit cấu trúc file DWG-DXF rồi báo cáo: tổng quan, layout và bộ tờ, xref, layer (quét đủ cả file vài trăm layer mà không tràn dữ liệu), block, style và font, đối tượng lạc, layer 0, lỗi chính tả tên bản vẽ. Dùng khi người dùng nói 'check cấu trúc file', 'kiểm tra bản vẽ', 'rà soát file', 'audit', 'báo cáo layer', 'file nặng / lộn xộn', 'dọn file', 'đọc hết layer'."
---

# Kiểm tra cấu trúc bản vẽ

Chỉ đọc, không sửa. Không purge, không lưu file. Cuối báo cáo phải nói rõ đã đọc được bao nhiêu phần trăm nội dung.

## Bước 1: Tổng quan (gọi song song)
- `get_drawing_info`: units, insunits/measurement (Imperial thì ghi lỗi), số đối tượng theo loại và theo layer, extents, style hiện hành, số layer, số block.
- `list_layouts`: tên tab, khổ giấy, máy in, số viewport.
- `list_xrefs`: trạng thái. FileNotFound hoặc Unresolved là lỗi ưu tiên 1.
- `list_styles`: số text style và dim style, font .Vn (TCVN3) hoặc SHX lạ, DIMSCALE.

## Bước 2: Extents và đối tượng lạc
- `capture_view` với extents=true. Nếu hình chỉ là một cụm nhỏ ở góc thì đang có đối tượng lạc.
- Dùng `list_entities` với window crossing ở vùng ngoài cụm chính để tìm (thường là INSERT lạc rất xa).
- `list_entities` loại XLINE / RAY để tìm đường dựng hình còn sót. Ghi thêm các LINE có length = 0.
- Chụp lại vùng chính để nhận diện các cụm: mặt bằng, sơ đồ, danh mục, khung.

## Bước 3: Layout và bộ tờ
- Gom vào một `batch_execute`: mỗi layout gọi `list_entities` (layout = tên, limit 10, hoặc types ANYTEXT) để lấy tên tờ, số hiệu, khung tên, viewport.
- `find_text` tìm "DANH MỤC", rồi `list_entities` theo window quanh bảng danh mục để đối chiếu từng dòng với các tờ.
- Soát chính tả tên tờ (vd "BẶT BẰNG" → MẶT BẰNG, "TÂNG" → TẦNG), số hiệu nhảy cóc, tên tab không thống nhất.

## Bước 4: Quét layer không bị tràn dữ liệu
- Không gọi `list_layers` không filter khi file có trên khoảng 250 layer (kết quả sẽ vượt giới hạn).
- Filter chỉ hỗ trợ `*`: không có `[..]`, `#`, `~`. Filter không phân biệt hoa thường.
- Quét theo ký tự đầu bằng `batch_execute`, mỗi batch nên dưới khoảng 150 layer:
  1. `$*`, `0*`…`9*`, `!*`, `.*`, `_*`, `@*`, `Đ*`, `Ố*`
  2. `A*`…`G*`
  3. `H*`…`O*`
  4. `P*`…`Z*`
- Cộng `count` của từng nhóm, so với layer_count. Nếu còn thiếu, thử thêm ký tự đầu khác: `-*`, `#*`, `Â*`, `Ô*`, `Ư*`, `Ê*`, `Ơ*`, `Á*`…
- Ghi nhận:
  - Layer tắt, đóng băng, khóa, không in. Chú ý `Defpoints-1…n` (không in).
  - `$AUDIT-BAD-LAYER`: file từng lỗi và đã chạy AUDIT.
  - Layer bind xref (`…$0$…`), layer trùng tên đuôi `-1, -2`, layer Revit/BIM `DSC_*`, layer màu RGB.
  - Linetype lỗi: `CONTINOUS`, `IMPORT-*`, `xxx$0$…`, linetype riêng cần file .lin.
  - Nhiều bộ chuẩn layer chồng nhau cho cùng một hạng mục; tên vô nghĩa (`1111…`, tên người, `Layer2`).
- So với số đối tượng theo layer: layer nào có đối tượng, layer nào trống trong Model. `by_layer` của get_drawing_info / count_entities chỉ có 30 layer nhiều đối tượng nhất (`by_layer_more` ghi phần còn lại); muốn đủ mọi layer thì gọi `count_entities` với `all_layers: true`.

## Bước 5: Layer 0 và chất lượng đối tượng
- `count_entities` layers ["0"], kèm window theo từng cụm. Layer 0 chiếm nhiều thường do ký hiệu hoặc nền đã bị explode.
- Kiểm tra cùng một hạng mục có bị rải trên nhiều layer trùng nghĩa không (vd 3 layer dây báo cháy).

## Bước 6: Block
- Chỉ dùng `list_block_defs` có filter khi file có trên 300 block. Tra theo tên đã gặp ở INSERT (`list_entities` loại INSERT, limit nhỏ) và theo các mẫu `*$0$*`, `A$C*`.
- Ghi nhận: block rất nặng (trên 10.000 đối tượng), block trùng nội dung khác tên (vd `qqq` / `ZDFDSFqqq`), block có references = 0.

## Bước 7: Báo cáo (tiếng Việt, ngắn)
1. **Tổng quan**: file, đơn vị, số đối tượng, layer, block, style, bảng các tờ.
2. **Vấn đề cần xử lý**, theo thứ tự ưu tiên:
   1. Xref mất.
   2. Sai chính tả, lệch danh mục.
   3. Đối tượng lạc, XLINE.
   4. Layer 0 quá tải.
   5. Layer và block rác.
   6. Style và font.
   7. Vặt (MEASUREMENT, tên tab).
3. **Phạm vi đã đọc**: nêu rõ phần nào chưa đọc và lý do.
4. **Đề xuất** các bước tiếp theo. Mọi thao tác xóa, sửa hàng loạt hoặc purge đều phải hỏi người dùng trước.

Mẹo tiết kiệm: luôn dùng count_entities trước list_entities, đặt limit nhỏ, gom lệnh đọc vào batch_execute, và không đọc lại dữ liệu đã có.
