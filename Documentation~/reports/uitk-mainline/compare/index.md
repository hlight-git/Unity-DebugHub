# So ảnh uGUI (before) với UITK (after) - mục 7.3 của plan uitk-mainline

Mỗi ảnh `X.jpg` là hai cột: trái uGUI (`../before/X.jpg`), phải UITK (`../after/X.jpg`). Không đòi khớp pixel; đòi đúng bố cục, chữ, trạng thái, màu nghĩa. Cột cuối do P3 điền: `đạt` hoặc `lệch: ...`. Cột vùng ghi rõ trạng thái còn là stub ở thời điểm chụp ban đầu (P2).

| file | vùng P3 | đạt / lệch |
|---|---|---|
| 01a-root-nhom-thu-gon-ngang.jpg | P3c, P3d (stub một phần: tiêu đề mục / nhóm thật xong (P3c); còn: header 2 tab + ô tìm, ngăn kéo, cỡ Gọn 0,6 (P3d)) | đạt (P3c): Đã ghim mờ không nền + số + chevron, dòng nhóm có nền (tên đậm, số, chevron `›` vẽ bằng icon, sao rỗng mờ), Hệ thống cuối. Lệch ngoài vùng: header cũ (không 2 tab / ô tìm), cửa sổ giữa màn thay ngăn kéo cạnh phải, Gọn chưa thu 0,6 (P3d); nhóm `demo` chỉ có ở bản UITK (dữ liệu, không phải UI) |
| 01a-root-nhom-thu-gon.jpg | P3c, P3d (stub một phần: tiêu đề mục / nhóm thật xong (P3c); còn: header 2 tab + ô tìm, ngăn kéo, cỡ Gọn 0,6 (P3d)) | đạt (P3c): như 01a ngang: tiêu đề mục / nhóm, số cùng dòng, chevron, sao. Lệch ngoài vùng: header / cỡ Gọn / ngăn kéo (P3d); Hệ thống nằm dưới mép do cửa sổ thấp hơn |
| 01a-root-nhom-thu-thoang-ngang.jpg | P3c, P3d (stub một phần: tiêu đề mục / nhóm thật xong (P3c); còn: header 2 tab + ô tìm, ngăn kéo, cỡ Gọn 0,6 (P3d)) | đạt (P3c): tiêu đề mục / nhóm như uGUI. Lệch ngoài vùng: header, ngăn kéo cạnh phải (P3d) |
| 01a-root-nhom-thu-thoang.jpg | P3c, P3d (stub một phần: tiêu đề mục / nhóm thật xong (P3c); còn: header 2 tab + ô tìm, ngăn kéo, cỡ Gọn 0,6 (P3d)) | đạt (P3c): Đã ghim mờ không nền, dòng nhóm có nền, `6 ›` + sao, tóm tắt nhóm Shots mờ sau tên. Lệch ngoài vùng: header / ngăn kéo (P3d) |
| 01b-root-mot-nhom-mo-gon.jpg | P3c (stub một phần: nhóm mở + thụt bậc + lưới 2 cột (P3c); lưới chỉ bật khi window ≥ 1400 đơn vị panel — Gọn chưa thu 0,6 (P3d) nên ảnh dọc một cột; ghim (P3e)) | đạt (P3c) phần tiêu đề: Shots mở có chevron `⌄`, tóm tắt, sao. Lệch: lưới 2 cột không bật vì window 1016 < 1400 đơn vị panel — Gọn chưa thu 0,6 (P3d; khi thu, panel 1800 đơn vị → 2 cột như uGUI). Đã chụp thêm `after/p3c-luoi-2-cot-gon-nguong600.jpg` (ngưỡng hạ tạm 600): Switch + SwitchB, Run + RunB chung hàng, hai cột bằng nhau, row phải không thụt; ghim (P3e) |
| 01b-root-mot-nhom-mo-thoang.jpg | P3c (stub một phần: nhóm mở + thụt bậc + lưới 2 cột (P3c); lưới chỉ bật khi window ≥ 1400 đơn vị panel — Gọn chưa thu 0,6 (P3d) nên ảnh dọc một cột; ghim (P3e)) | đạt (P3c): nhóm mở tại chỗ, `⌄`, row thụt một bậc + vạch. Lệch ngoài vùng: header / ngăn kéo (P3d), ghim (P3e) |
| 01c-root-nhom-game-mo-gon.jpg | P3c (stub một phần: như 01b, nhóm game thật) | đạt (P3c): nhóm game Level (id Cheat/Level) mở, dòng phụ "Level 4 (Home)". Lệch ngoài vùng: cỡ Gọn / header (P3d) nên lưới chưa bật; ghim (P3e) |
| 01c-root-nhom-game-mo-thoang.jpg | P3c (stub một phần: như 01b, nhóm game thật) | đạt (P3c): như 01c Gọn. Lệch ngoài vùng: header / ngăn kéo (P3d), ghim (P3e) |
| 01d-root-he-thong-nang-cao-gon.jpg | P3c (stub một phần: Hệ thống + Nâng cao thật (P3c), hàng chọn tham số cuối (P3b); còn: cỡ Gọn / header (P3d)) | đạt (P3c): Hệ thống mở, khối "Nâng cao (5)" chữ mờ không nền + `⌄`, row Nâng cao thụt hai bậc, Ghi PlayerPrefs có hàng String/Int/Float. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 01d-root-he-thong-nang-cao-thoang.jpg | P3c (stub một phần: Hệ thống + Nâng cao thật (P3c), hàng chọn tham số cuối (P3b); còn: cỡ Gọn / header (P3d)) | đạt (P3c): như 01d Gọn. Lệch ngoài vùng: header / ngăn kéo (P3d), ghim (P3e) |
| 01e-root-nhom-nang-cao-gon.jpg | P3c (stub một phần: khối Nâng cao của nhóm thật (P3c); còn: cỡ Gọn / header (P3d)) | đạt (P3c): "Nâng cao (2)" cuối nhóm Shots, 2 lệnh `.Advanced()` thụt hai bậc. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 01e-root-nhom-nang-cao-thoang.jpg | P3c (stub một phần: khối Nâng cao của nhóm thật (P3c); còn: cỡ Gọn / header (P3d)) | đạt (P3c): như 01e Gọn. Lệch ngoài vùng: header / ngăn kéo (P3d), ghim (P3e) |
| 02a-row-inline-hep-gon.jpg | P3b, P3a (stub một phần: row inline + khung row xong (P3a/P3b, 2026-12-02); còn: ghim cuối row (P3e), lưới 2 cột Gọn + tiêu đề nhóm (P3c), cỡ Gọn / header / ngăn kéo (P3d)) | đạt (P3a/P3b): thụt bậc + vạch, mô tả cắt `…` (Gọn 1 dòng / Thoáng 2), công tắc, lệnh chạy ngay. Lệch ngoài vùng: Gọn chưa thu 0,6 + header cũ + cửa sổ giữa màn (P3d), chưa biểu tượng ghim (P3e), tiêu đề nhóm row tạm, `⌄` thiếu glyph thành ô vuông, Gọn chưa ghép 2 cột (P3c) |
| 02a-row-inline-hep-thoang.jpg | P3b, P3a (stub một phần: row inline + khung row xong (P3a/P3b, 2026-12-02); còn: ghim cuối row (P3e), lưới 2 cột Gọn + tiêu đề nhóm (P3c), cỡ Gọn / header / ngăn kéo (P3d)) | đạt (P3a/P3b): thụt bậc + vạch, mô tả cắt `…` (Gọn 1 dòng / Thoáng 2), công tắc, lệnh chạy ngay. Lệch ngoài vùng: Gọn chưa thu 0,6 + header cũ + cửa sổ giữa màn (P3d), chưa biểu tượng ghim (P3e), tiêu đề nhóm row tạm, `⌄` thiếu glyph thành ô vuông, Gọn chưa ghép 2 cột (P3c) |
| 02a-row-inline-rong-gon-ngang.jpg | P3b, P3a (stub một phần: row inline + khung row xong (P3a/P3b, 2026-12-02); còn: ghim cuối row (P3e), lưới 2 cột Gọn + tiêu đề nhóm (P3c), cỡ Gọn / header / ngăn kéo (P3d)) | đạt (P3a/P3b): thụt bậc + vạch, mô tả cắt `…` (Gọn 1 dòng / Thoáng 2), công tắc, lệnh chạy ngay. Lệch ngoài vùng: Gọn chưa thu 0,6 + header cũ + cửa sổ giữa màn (P3d), chưa biểu tượng ghim (P3e), tiêu đề nhóm row tạm, `⌄` thiếu glyph thành ô vuông, Gọn chưa ghép 2 cột (P3c) |
| 02a-row-inline-rong-thoang-ngang.jpg | P3b, P3a (stub một phần: row inline + khung row xong (P3a/P3b, 2026-12-02); còn: ghim cuối row (P3e), lưới 2 cột Gọn + tiêu đề nhóm (P3c), cỡ Gọn / header / ngăn kéo (P3d)) | đạt (P3a/P3b): thụt bậc + vạch, mô tả cắt `…` (Gọn 1 dòng / Thoáng 2), công tắc, lệnh chạy ngay. Lệch ngoài vùng: Gọn chưa thu 0,6 + header cũ + cửa sổ giữa màn (P3d), chưa biểu tượng ghim (P3e), tiêu đề nhóm row tạm, `⌄` thiếu glyph thành ô vuông, Gọn chưa ghép 2 cột (P3c) |
| 02b-row-inline-hep-gon.jpg | P3b (stub một phần: nút chọn + enum + stepper xong (P3b); còn: ghim cuối row (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): nút chọn sáng đúng lựa chọn (Channel/Mode), enum 7 giá trị là row chọn, stepper −/+ có ô số; khối điều khiển xuống dòng khi nhãn không đủ chỗ như uGUI. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 02b-row-inline-hep-thoang.jpg | P3b (stub một phần: nút chọn + enum + stepper xong (P3b); còn: ghim cuối row (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): nút chọn sáng đúng lựa chọn (Channel/Mode), enum 7 giá trị là row chọn, stepper −/+ có ô số; khối điều khiển xuống dòng khi nhãn không đủ chỗ như uGUI. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 02b-row-inline-rong-gon-ngang.jpg | P3b (stub một phần: nút chọn + enum + stepper xong (P3b); còn: ghim cuối row (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): nút chọn sáng đúng lựa chọn (Channel/Mode), enum 7 giá trị là row chọn, stepper −/+ có ô số; khối điều khiển xuống dòng khi nhãn không đủ chỗ như uGUI. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 02b-row-inline-rong-thoang-ngang.jpg | P3b (stub một phần: nút chọn + enum + stepper xong (P3b); còn: ghim cuối row (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): nút chọn sáng đúng lựa chọn (Channel/Mode), enum 7 giá trị là row chọn, stepper −/+ có ô số; khối điều khiển xuống dòng khi nhãn không đủ chỗ như uGUI. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e) |
| 02c-row-inline-hep-gon.jpg | P3b (stub một phần: ô nhập, nav, ô đối số + ▶ (icon), hàng chọn tham số cuối xong (P3b); còn: ghim (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): ô chuỗi, row chỉ đọc + giá trị, nav object, ô đối số + ▶ (icon vẽ), hai ô + ▶, hàng chọn tham số cuối (Easy sáng) dưới nhãn. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e); Gọn chưa thu nhỏ nên ô đối số Warp/Spawn xuống dòng sớm hơn uGUI |
| 02c-row-inline-hep-thoang.jpg | P3b (stub một phần: ô nhập, nav, ô đối số + ▶ (icon), hàng chọn tham số cuối xong (P3b); còn: ghim (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): ô chuỗi, row chỉ đọc + giá trị, nav object, ô đối số + ▶ (icon vẽ), hai ô + ▶, hàng chọn tham số cuối (Easy sáng) dưới nhãn. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e); Gọn chưa thu nhỏ nên ô đối số Warp/Spawn xuống dòng sớm hơn uGUI |
| 02c-row-inline-rong-gon-ngang.jpg | P3b (stub một phần: ô nhập, nav, ô đối số + ▶ (icon), hàng chọn tham số cuối xong (P3b); còn: ghim (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): ô chuỗi, row chỉ đọc + giá trị, nav object, ô đối số + ▶ (icon vẽ), hai ô + ▶, hàng chọn tham số cuối (Easy sáng) dưới nhãn. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e); Gọn chưa thu nhỏ nên ô đối số Warp/Spawn xuống dòng sớm hơn uGUI |
| 02c-row-inline-rong-thoang-ngang.jpg | P3b (stub một phần: ô nhập, nav, ô đối số + ▶ (icon), hàng chọn tham số cuối xong (P3b); còn: ghim (P3e), cỡ Gọn / header (P3d)) | đạt (P3b): ô chuỗi, row chỉ đọc + giá trị, nav object, ô đối số + ▶ (icon vẽ), hai ô + ▶, hàng chọn tham số cuối (Easy sáng) dưới nhãn. Lệch ngoài vùng: cỡ Gọn / header (P3d), ghim (P3e); Gọn chưa thu nhỏ nên ô đối số Warp/Spawn xuống dòng sớm hơn uGUI |
| 02d-row-inline-hep-gon.jpg | P3b, P3a (stub một phần: preset, nhãn dài cắt …, tooltip, thư mục inline xong (P3a/P3b); còn: nhãn hẹp một dòng ở lưới Gọn (P3c), ghim (P3e), cỡ Gọn (P3d)) | đạt (P3a/P3b): chip preset `+100 +1k +10k` / `= 0 = 5k` dưới nhãn, 3 tham số là nav, mô tả dài cắt `…`, thư mục inline + Nâng cao. Lệch: nhãn hẹp ở Gọn chưa thành một dòng cắt `…` (lưới 2 cột, P3c); cỡ Gọn / header (P3d); ghim (P3e) |
| 02d-row-inline-hep-thoang.jpg | P3b, P3a (stub một phần: preset, nhãn dài cắt …, tooltip, thư mục inline xong (P3a/P3b); còn: nhãn hẹp một dòng ở lưới Gọn (P3c), ghim (P3e), cỡ Gọn (P3d)) | đạt (P3a/P3b): chip preset `+100 +1k +10k` / `= 0 = 5k` dưới nhãn, 3 tham số là nav, mô tả dài cắt `…`, thư mục inline + Nâng cao. Lệch: nhãn hẹp ở Gọn chưa thành một dòng cắt `…` (lưới 2 cột, P3c); cỡ Gọn / header (P3d); ghim (P3e) |
| 02d-row-inline-rong-gon-ngang.jpg | P3b, P3a (stub một phần: preset, nhãn dài cắt …, tooltip, thư mục inline xong (P3a/P3b); còn: nhãn hẹp một dòng ở lưới Gọn (P3c), ghim (P3e), cỡ Gọn (P3d)) | đạt (P3a/P3b): chip preset `+100 +1k +10k` / `= 0 = 5k` dưới nhãn, 3 tham số là nav, mô tả dài cắt `…`, thư mục inline + Nâng cao. Lệch: nhãn hẹp ở Gọn chưa thành một dòng cắt `…` (lưới 2 cột, P3c); cỡ Gọn / header (P3d); ghim (P3e) |
| 02d-row-inline-rong-thoang-ngang.jpg | P3b, P3a (stub một phần: preset, nhãn dài cắt …, tooltip, thư mục inline xong (P3a/P3b); còn: nhãn hẹp một dòng ở lưới Gọn (P3c), ghim (P3e), cỡ Gọn (P3d)) | đạt (P3a/P3b): chip preset `+100 +1k +10k` / `= 0 = 5k` dưới nhãn, 3 tham số là nav, mô tả dài cắt `…`, thư mục inline + Nâng cao. Lệch: nhãn hẹp ở Gọn chưa thành một dòng cắt `…` (lưới 2 cột, P3c); cỡ Gọn / header (P3d); ghim (P3e) |
| 03a-da-ghim-cua-toi-gon.jpg | P3e (stub: Đã ghim: AttachPin / AddChipRow no-op, ghim chết tạm là row thường) | chưa xét - P3e |
| 03a-da-ghim-cua-toi-thoang.jpg | P3e (stub: Đã ghim: AttachPin / AddChipRow no-op, ghim chết tạm là row thường) | chưa xét - P3e |
| 03b-da-ghim-bo-dat-san-gon.jpg | P3e (stub: bộ ghim đặt sẵn: hàng chip chưa có) | chưa xét - P3e |
| 03b-da-ghim-bo-dat-san-thoang.jpg | P3e (stub: bộ ghim đặt sẵn: hàng chip chưa có) | chưa xét - P3e |
| 04-gan-day-gon.jpg | P3c (stub một phần: Gần đây có icon chạy lại (P3c); còn: ghim cuối row (P3e), header (P3d)) | đạt (P3c): Gần đây mở, 3 dòng, icon chạy lại đầu dòng, tên accent, dòng phụ là nhóm. Lệch: Đã ghim đếm 7 (uGUI 5) — dữ liệu ghim seed của lượt chụp (P3e kiểm); "Wipe Save" uGUI tách chữ (mục 8 P3a); header / cỡ Gọn (P3d); ghim (P3e) |
| 04-gan-day-thoang.jpg | P3c (stub một phần: Gần đây có icon chạy lại (P3c); còn: ghim cuối row (P3e), header (P3d)) | đạt (P3c): như 04 Gọn. Lệch: số Đã ghim (dữ liệu, P3e), header (P3d), ghim (P3e) |
| 05a-trang-thu-muc-more-tools-gon.jpg | P3c, P3a (stub một phần: row của trang thư mục xong (P3a/P3b); còn: header / cỡ Gọn (P3d)) | đạt (P3a/P3b/P3c): trang FolderNode là trang lưới (một cột vì window hẹp hơn ngưỡng, P3d). Lệch ngoài vùng: header ‹ + tiêu đề + nút tìm của bản UITK, cỡ Gọn chưa thu (P3d) |
| 05a-trang-thu-muc-more-tools-thoang.jpg | P3c, P3a (stub một phần: row của trang thư mục xong (P3a/P3b); còn: header / cỡ Gọn (P3d)) | đạt (P3a/P3b): ghi chú, công tắc, lệnh, stepper trong trang thư mục. Lệch ngoài vùng: header ‹ + tiêu đề + nút tìm của bản UITK, cỡ Gọn chưa thu (P3d) |
| 05b-trang-thu-muc-game-coin-gon.jpg | P3c (stub một phần: trang thư mục game (lưới khi đủ rộng, P3c); còn: header / cỡ Gọn (P3d)) | đạt (P3c) phần nội dung: dòng địa chỉ "Lệnh › Cheat › Coin", giá trị + 4 lệnh. Lệch: uGUI ghép 4 lệnh thành 2 hàng 2 cột — UITK một cột vì window 1016 < 1400 (Gọn chưa thu 0,6, P3d); header / ghim (P3d, P3e) |
| 05b-trang-thu-muc-game-coin-thoang.jpg | P3c (stub một phần: trang thư mục game (lưới khi đủ rộng, P3c); còn: header / cỡ Gọn (P3d)) | đạt (P3c): trang thư mục game, một cột như uGUI Thoáng. Lệch ngoài vùng: header (P3d), ghim (P3e) |
| 06-ket-qua-tim-gon.jpg | P3c (stub một phần: kết quả tìm: nhãn full path, một cột; ô tìm vẫn là ô tìm của header (bảng lệnh P3f)) | đạt (P3c): kết quả tìm "level": nhãn full path, một cột (không ghép), đúng thứ tự. Lệch ngoài vùng: ô tìm của header thay bảng lệnh / tab (P3d, P3f), cỡ Gọn (P3d), ghim (P3e) |
| 06-ket-qua-tim-thoang.jpg | P3c (stub một phần: kết quả tìm: nhãn full path, một cột; ô tìm vẫn là ô tìm của header (bảng lệnh P3f)) | đạt (P3c): như 06 Gọn. Lệch ngoài vùng: header / ô tìm (P3d, P3f), ghim (P3e) |
| 07a-bang-lenh-trong-gon.jpg | P3f (stub: chưa có bảng lệnh: OpenPalette chỉ mở ô tìm của trang) | chưa xét - P3f |
| 07a-bang-lenh-trong-thoang.jpg | P3f (stub: chưa có bảng lệnh: OpenPalette chỉ mở ô tìm của trang) | chưa xét - P3f |
| 07b-bang-lenh-co-chu-gon.jpg | P3f (stub: gõ vào ô tìm của header thay bảng lệnh) | chưa xét - P3f |
| 07b-bang-lenh-co-chu-thoang.jpg | P3f (stub: gõ vào ô tìm của header thay bảng lệnh) | chưa xét - P3f |
| 07c-bang-lenh-co-tham-so-gon.jpg | P3f (stub: nt) | chưa xét - P3f |
| 07c-bang-lenh-co-tham-so-thoang.jpg | P3f (stub: nt) | chưa xét - P3f |
| 07d-bang-lenh-len-co-gon.jpg | P3f (stub: chưa lên cò: không có Submit) | chưa xét - P3f |
| 07d-bang-lenh-len-co-thoang.jpg | P3f (stub: chưa lên cò: không có Submit) | chưa xét - P3f |
| 07e-bang-lenh-panel-dong-gon.jpg | P3f (stub: panel đóng: OpenPalette mở lại panel + ô tìm) | chưa xét - P3f |
| 07e-bang-lenh-panel-dong-thoang.jpg | P3f (stub: panel đóng: OpenPalette mở lại panel + ô tìm) | chưa xét - P3f |
| 08a-menu-3-cham-gon.jpg | P3d (stub một phần: HubMenu thật (logic bản bus-go), vỏ header chưa 2 tab) | chưa xét - P3d |
| 08a-menu-3-cham-thoang.jpg | P3d (stub một phần: HubMenu thật (logic bản bus-go), vỏ header chưa 2 tab) | chưa xét - P3d |
| 08b-menu-3-cham-cuoi-gon.jpg | P3d (stub một phần: nt) | chưa xét - P3d |
| 08b-menu-3-cham-cuoi-thoang.jpg | P3d (stub một phần: nt) | chưa xét - P3d |
| 09-cong-cu-dev-gon.jpg | P3d | chưa xét - P3d |
| 09-cong-cu-dev-thoang.jpg | P3d | chưa xét - P3d |
| 10a-thong-tin-may-gon.jpg | P3h | chưa xét - P3h |
| 10a-thong-tin-may-thoang.jpg | P3h | chưa xét - P3h |
| 10b-thong-tin-may-cuoi-gon.jpg | P3h | chưa xét - P3h |
| 10b-thong-tin-may-cuoi-thoang.jpg | P3h | chưa xét - P3h |
| 11a-tro-giup-gon.jpg | P3d | chưa xét - P3d |
| 11a-tro-giup-thoang.jpg | P3d | chưa xét - P3d |
| 11b-tro-giup-giua-gon.jpg | P3d | chưa xét - P3d |
| 11b-tro-giup-giua-thoang.jpg | P3d | chưa xét - P3d |
| 11c-tro-giup-cuoi-gon.jpg | P3d | chưa xét - P3d |
| 11c-tro-giup-cuoi-thoang.jpg | P3d | chưa xét - P3d |
| 12-ngan-keo-nua-doi-phia-gon-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-doi-phia-gon.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-doi-phia-thoang-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-doi-phia-thoang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-gon-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-gon.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-thoang-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-nua-thoang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-doi-phia-gon-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-doi-phia-gon.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-doi-phia-thoang-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-doi-phia-thoang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-gon-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-gon.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-thoang-ngang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 12-ngan-keo-toan-thoang.jpg | P3d (stub: SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn) | chưa xét - P3d |
| 13a-log-day-du-gon.jpg | P3h (stub một phần: LogView UITK cũ; chưa chip Báo lỗi / Unity / Gộp của bus-go) | chưa xét - P3h |
| 13a-log-day-du-thoang.jpg | P3h (stub một phần: LogView UITK cũ; chưa chip Báo lỗi / Unity / Gộp của bus-go) | chưa xét - P3h |
| 13a2-log-dau-danh-sach-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13a2-log-dau-danh-sach-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13b-log-co-loc-canh-bao-loi-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13b-log-co-loc-canh-bao-loi-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13c-log-co-loc-tim-ads-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13c-log-co-loc-tim-ads-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13d-log-loc-an-het-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13d-log-loc-an-het-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13e-log-n-log-moi-gop-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13e-log-n-log-moi-gop-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13f-log-rong-sau-xoa-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 13f-log-rong-sau-xoa-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 14a-chi-tiet-log-loi-gon.jpg | P3h (stub một phần: LogDetailPage) | chưa xét - P3h |
| 14a-chi-tiet-log-loi-thoang.jpg | P3h (stub một phần: LogDetailPage) | chưa xét - P3h |
| 14b-chi-tiet-log-cuoi-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 14b-chi-tiet-log-cuoi-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 14c-chi-tiet-log-stack-dai-x123-gon.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 14c-chi-tiet-log-stack-dai-x123-thoang.jpg | P3h (stub một phần: nt) | chưa xét - P3h |
| 15a-dock-mo-bong-bong-nua-duoi-gon.jpg | P3e (stub: PinDock.Create trả null: không có dock) | chưa xét - P3e |
| 15a-dock-mo-bong-bong-nua-duoi-thoang.jpg | P3e (stub: PinDock.Create trả null: không có dock) | chưa xét - P3e |
| 15b-dock-mo-bong-bong-nua-tren-gon.jpg | P3e (stub: nt) | chưa xét - P3e |
| 15b-dock-mo-bong-bong-nua-tren-thoang.jpg | P3e (stub: nt) | chưa xét - P3e |
| 15c-dock-thu-gon-gon.jpg | P3e (stub: nt) | chưa xét - P3e |
| 15c-dock-thu-gon-thoang.jpg | P3e (stub: nt) | chưa xét - P3e |
| 15d-dock-mo-khi-ranh-gon.jpg | P3e (stub: nt) | chưa xét - P3e |
| 15d-dock-mo-khi-ranh-thoang.jpg | P3e (stub: nt) | chưa xét - P3e |
| 16a-dong-ket-qua-bong-bong-nua-duoi-gon.jpg | P3f (stub một phần: dòng kết quả ở giữa đáy (toast cũ), chưa neo cạnh bong bóng, chưa lọc Lỗi/Tất cả) | chưa xét - P3f |
| 16a-dong-ket-qua-bong-bong-nua-duoi-thoang.jpg | P3f (stub một phần: dòng kết quả ở giữa đáy (toast cũ), chưa neo cạnh bong bóng, chưa lọc Lỗi/Tất cả) | chưa xét - P3f |
| 16b-dong-ket-qua-loi-bong-bong-nua-tren-gon.jpg | P3f (stub một phần: nt) | chưa xét - P3f |
| 16b-dong-ket-qua-loi-bong-bong-nua-tren-thoang.jpg | P3f (stub một phần: nt) | chưa xét - P3f |
| 16c-dong-ket-qua-an-gon.jpg | P3f (stub một phần: nt) | chưa xét - P3f |
| 16c-dong-ket-qua-an-thoang.jpg | P3f (stub một phần: nt) | chưa xét - P3f |
| 17-o-fps-gon.jpg | P3f (stub: FpsOverlay.Refresh no-op: không có ô FPS) | chưa xét - P3f |
| 17-o-fps-thoang.jpg | P3f (stub: FpsOverlay.Refresh no-op: không có ô FPS) | chưa xét - P3f |
| 18a-o-log-noi-gon.jpg | P3f (stub: LogOverlay.Refresh no-op: không có ô log nổi) | chưa xét - P3f |
| 18a-o-log-noi-thoang.jpg | P3f (stub: LogOverlay.Refresh no-op: không có ô log nổi) | chưa xét - P3f |
| 18b-o-fps-va-o-log-noi-gon.jpg | P3f (stub: nt) | chưa xét - P3f |
| 18b-o-fps-va-o-log-noi-thoang.jpg | P3f (stub: nt) | chưa xét - P3f |
| 19-o-password-gon.jpg | P3f | chưa xét - P3f |
| 19-o-password-thoang.jpg | P3f | chưa xét - P3f |
| 20a-bong-bong-99-cong-gon.jpg | P3i (stub một phần: bong bóng UITK; chưa kiểm luật bus-go) | chưa xét - P3i |
| 20a-bong-bong-99-cong-thoang.jpg | P3i (stub một phần: bong bóng UITK; chưa kiểm luật bus-go) | chưa xét - P3i |
| 20b-bong-bong-0-gon.jpg | P3i (stub một phần: nt) | chưa xét - P3i |
| 20b-bong-bong-0-thoang.jpg | P3i (stub một phần: nt) | chưa xét - P3i |
