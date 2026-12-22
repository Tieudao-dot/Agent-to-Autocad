# Các đuôi file dùng trong xây dựng và khả năng đọc của CAD (22/12/2026)

Chủ dự án yêu cầu liệt kê đuôi file phần mềm thiết kế và tài liệu trong ngành để chọn phần mở rộng.
**Đợt 1 đã làm 22/12 (FB-7)**; các bảng dưới ghi tình trạng trước khi làm.

Cột **Đọc được không**: ✅ đang đọc được · 🟢 làm được, dễ · 🟡 làm được, tốn công hoặc chỉ lấy được một phần · 🔴 không nên tự làm
(định dạng kín, không công khai cấu trúc) → cột cuối ghi cách xuất sang loại đọc được. (n) = nguồn ở cuối; dòng không có (n) là hiểu biết
chung, chưa tra nguồn.

## 1. Bản vẽ CAD

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.dwg` `.dxf` | AutoCAD | ✅ chỉ đọc, ≤ 100 MB | |
| `.dwt` | Bản vẽ mẫu AutoCAD | 🟢 | Cùng cấu trúc `.dwg` |
| `.dws` | File chuẩn layer / style AutoCAD | 🟢 | Như trên; hợp làm nguồn chuẩn layer |
| `.ctb` `.stb` | Bảng nét in | 🟡 | Dữ liệu nén; ít giá trị với việc vẽ |
| `.dwf` `.dwfx` | Bản xuất để xem | 🟡 | Xuất PDF hoặc lấy `.dwg` gốc |
| `.dgn` | MicroStation (Bentley) (1) | 🔴 | AutoCAD mở bằng lệnh DGNIMPORT rồi lưu `.dwg` |
| `.skp` | SketchUp | 🔴 | Xuất `.dwg` từ SketchUp |
| `.3dm` | Rhino | 🔴 | Xuất `.dwg` |
| `.lsp` `.scr` | Lệnh AutoLISP / script | 🟢 đọc như chữ | CAD chỉ đọc, không chạy |
| `.shx` `.pat` `.lin` | Font, mẫu hatch, kiểu đường | 🟢 `.pat` `.lin` (chữ) · 🔴 `.shx` | |

## 2. BIM

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.ifc` | Chuẩn mở trao đổi BIM; file chữ (2) | 🟡 | Lấy được cấu kiện, tầng, thuộc tính, khối lượng; hình học thì không. File thường rất nặng |
| `.rvt` `.rfa` `.rte` | Dự án / family / mẫu Revit (3) | 🔴 định dạng nhị phân không công bố (1) | Xuất `.ifc`, `.dwg`, bảng thống kê `.csv` / `.xlsx` |
| `.nwd` `.nwf` `.nwc` | Navisworks (3) | 🔴 | Xuất báo cáo va chạm `.html` / `.xml` |
| `.pln` `.pla` | ArchiCAD | 🔴 | Xuất `.ifc` / `.dwg` |
| `.db1` | Tekla Structures (3) | 🔴 | Xuất `.ifc` / `.dwg`, báo cáo `.xls` / `.csv` |
| `.bcf` `.bcfzip` | Ghi chú phối hợp BIM | 🟢 | Zip chứa XML |

## 3. Kết cấu

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.e2k` | Mô hình ETABS dạng chữ (4) | 🟢 | Lưới trục, tầng, tiết diện, tải |
| `.edb` | Mô hình ETABS (4) | 🔴 | ETABS: File ▸ Export ▸ `.e2k` |
| `.s2k` `.$2k` | Mô hình SAP2000 dạng chữ (4) | 🟢 | `.$2k` tự sinh cùng lúc lưu `.sdb` (4) |
| `.sdb` | Mô hình SAP2000 (4) | 🔴 | Dùng `.$2k` nằm cạnh |
| `.f2k` | SAFE dạng chữ, ETABS xuất được (4) | 🟢 | |
| `.fdb` | Mô hình SAFE | 🔴 | Xuất `.f2k` |
| `.std` | STAAD.Pro | 🟢 | File chữ |
| `.mgt` / `.mgb` | MIDAS dạng chữ / dạng gốc | 🟢 / 🔴 | Xuất `.mgt` |
| `.rtd` | Robot Structural | 🔴 | Xuất bảng `.xlsx` / `.csv` |

## 4. Hạ tầng, khảo sát, địa hình

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.xml` (LandXML) | Tuyến, mặt địa hình, điểm; dữ liệu mở dạng XML (5) | 🟢 đọc chữ · 🟡 hiểu tuyến / mặt | |
| `.csv` `.txt` | Điểm khảo sát | ✅ | |
| `.pnt` `.nez` `.pts` `.xyz` | Điểm tọa độ / đám mây điểm dạng chữ | 🟢 (file nhỏ) | |
| `.kml` / `.kmz` | Google Earth | 🟢 | XML / XML nén |
| `.geojson` | Bản đồ | 🟢 | |
| `.shp` + `.dbf` | GIS | 🟡 | `.dbf` (bảng) dễ, `.shp` (hình) phải viết bộ đọc |
| `.las` `.laz` `.rcp` `.rcs` | Đám mây điểm | 🔴 | Quá nặng cho khung chat |
| `.tif` `.tfw` | Ảnh / địa hình có tọa độ | ✅ ảnh · 🟢 `.tfw` | |
| Nova-TDN, ADS Civil, TOPO | Số liệu tuyến phần mềm Việt Nam | ❓ chưa xác định | Tra mạng không ra đuôi file; cần file mẫu |

## 5. MEP

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.inp` | EPANET / SWMM (cấp, thoát nước) | 🟢 | File chữ |
| `.dlx` `.dl` / `.ies` `.ldt` | Dự án DIALux / đường cong đèn | 🔴 / 🟢 | DIALux: xuất báo cáo PDF |
| `.e3a` và tương tự | Carrier HAP (tải lạnh) | 🔴 | Xuất báo cáo PDF / Word |

## 6. Dự toán, tiến độ

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.xlsm` | Excel có macro. Hướng dẫn Dự thầu GXD khuyên lưu bằng loại này (6) | 🟢 **nên làm trước** | Cùng cấu trúc `.xlsx`; bỏ qua macro, không chạy |
| `.xls` `.xlsb` | Excel cũ / Excel nhị phân | 🟡 | Hoặc lưu lại `.xlsx` |
| G8, F1, Eta, Bắc Nam | Dự toán | ❓ chưa xác định | G8 xuất được Excel (7); cần file mẫu |
| `.mpp` | Microsoft Project | 🔴 | Lưu dạng XML hoặc Excel |
| `.xer` / Primavera `.xml` | Primavera P6 | 🟢 | File chữ |

## 7. Tài liệu

| Đuôi | Là gì | Đọc được không | Cách làm |
| --- | --- | --- | --- |
| `.docx` `.xlsx` `.pdf` (có chữ) `.txt` `.md` `.csv` `.tsv` `.json` `.log` | | ✅ | |
| `.docm` `.dotx` `.xltx` | Word / Excel có macro, file mẫu | 🟢 | |
| `.pptx` `.ppsx` | PowerPoint | 🟢 chữ và bảng | |
| `.rtf` `.html` `.xml` | | 🟢 | |
| `.doc` | Word cũ. Văn bản pháp quy đăng trên vbpl.vn có file loại này (8) | 🟡 lấy chữ, bảng có thể mất khung | |
| `.pdf` scan | Hồ sơ ký đóng dấu | 🟡 CAD nhìn ảnh từng trang, ~1.500 token/trang (ước) | Không tìm chữ được |
| `.odt` `.ods` | LibreOffice | 🟢 | |
| `.msg` `.eml` | Email | 🟡 / 🟢 | |
| `.zip` `.rar` `.7z` | File nén | Không làm | Giải nén vào thư mục dự án là đọc được |

## 8. Ảnh

`.png` `.jpg` `.bmp` `.gif` `.tif` ✅ · `.heic` (iPhone) `.webp` 🟡 tùy máy có bộ giải mã · `.psd` `.ai` 🔴 xuất PNG / PDF.

## Đề xuất thứ tự làm

1. **Đợt 1, dễ và hay gặp:** `.xlsm` `.docm` `.dotx` `.xltx` `.pptx` `.rtf` `.html` `.xml` `.dwt` `.dws`; file chữ `.e2k` `.s2k` `.$2k` `.f2k` `.std` `.mgt` `.inp`
   `.xer` `.geojson` `.kml` `.pnt` `.nez` `.lin` `.pat` `.lsp`.
2. **Đợt 2, tốn công hơn, hay gặp ở Việt Nam:** `.doc` `.xls`, PDF scan.
3. **Đợt 3, khi có file thật:** `.ifc` (tóm tắt tầng, cấu kiện, khối lượng), LandXML (tuyến, mặt), `.odt` `.ods` `.kmz` `.bcf`.
4. **Loại 🔴:** không tự đọc; khi gặp thì CAD báo đúng cách xuất ở cột cuối thay vì chỉ "chưa đọc được".

File chữ của ETABS / SAP… ở đợt 1 là đọc nguyên văn: CAD hiểu được nội dung nhưng file lớn tốn nhiều token. Bộ tóm tắt riêng để sau.

## Nguồn

1. Revit nhị phân không công bố, DGN của Bentley: https://architosh.com/2017/01/oda-works-around-autodesk-reverse-engineered-skd-for-revit-released-to-developers/ ,
   https://opendesign.com/files/2024-10/Drawings%20Datasheet.pdf (đọc qua tóm tắt kết quả tìm kiếm, chưa mở từng trang; áp dụng cho mọi nguồn dưới đây)
2. IFC: https://steptools.com/stds/ifc
3. Revit, Navisworks, Tekla: https://vibim-scan-to-bim.github.io/vibim-syndicate/what-is-a-bim-file/ , https://fileinfo.com/filetypes/cad
4. CSI: https://docs.csiamerica.com/help-files/etabs/Menus/File/Export/Export.htm ,
   https://docs.csiamerica.com/help-files/sap/Menus/File/Export/Export_SAP2000_s2k_Text_File.htm
5. LandXML: https://link.springer.com/doi/10.1186/s40965-019-0065-z
6. GXD: https://dauthau.gxd.vn/huong-dan/su-dung-du-thau-gxd.html
7. G8: https://fptshop.com.vn/tin-tuc/danh-gia/phan-mem-du-toan-cong-trinh-185626
8. Ví dụ `.doc` trên vbpl.vn: https://vbpl.vn/TW/Lists/vbpq/Attachments/184137/59-2025-tt-btnmt_QCVN.doc
