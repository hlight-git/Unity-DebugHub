# Driver chụp UITK + công cụ ghép (P0.2 bản "after", mục 7.3 plan uitk-mainline)

Làm theo khuôn `../UguiShots/` (cùng dữ liệu demo "Shots", cùng tên trạng thái / file). Ra `../../after/<tên giống before>.jpg` (JPG q85), ghép ra `../../compare/`.

## Chạy một nhóm
1. Chép `*.cs.txt` thành `.cs` (bỏ đuôi `.txt`) vào `<project>/.ai-game-dev/snippets/debughub-shots-uitk/`.
2. Edit mode, một lần: `Session.Begin()` (sao lưu PlayerPrefs hub + cỡ Game view vào `.ai-game-dev/`, dọn state, mở khoá). Vào Play (scene Boostrap, tab Game view hiện).
3. Mỗi nhóm một lệnh MCP `script-execute` (include `debughub-shots-uitk`, using `System.Threading.Tasks`, timeout 290):
   `return await Shots.Run("P3c", "both", "portrait");`
   - `groups`: `all` | vùng `P3a..P3i` | tiền tố ảnh (StartsWith: `01`, `07a`; `13a` gồm cả `13a2`), cách nhau dấu phẩy.
   - `density`: `both` | `thoang` | `gon`. `orient`: `both` | `portrait` | `landscape` (ngang chỉ có 01a, 02, 12; qua Device Simulator 2658x960).
   - Kết quả: danh sách ảnh + mọi sự cố (exception / error của hub qua `logMessageReceived`, lỗi bước của driver). Cũng ghi `.ai-game-dev/debughub-shots-uitk-issues.log`.
   - Ước lượng: nhóm 01-06 cả hai mật độ ~3 phút; 13-14 ~2 phút; 15-20 ~3,5 phút; 07-11 ~2,5 phút; ngang ~3 phút. Nhóm lớn thì tách lệnh.
4. Xong: thoát Play, rồi `Session.End()` (trả PlayerPrefs, kiểm KHỚP, trả Game view, xoá file sao lưu). Thư mục demo Shots tự gỡ cuối mỗi lệnh `Shots.Run`.
5. Cỡ ổn định (từ P3e): `Shots.Run` tắt phần đo khung Game view / Device Simulator của sàn chữ trong suốt lượt chụp (`Shot.IgnoreEditorView`: gán tạm `HubScale.EditorViewPixels = () => Vector2.zero`, trả hàm cũ ở `finally`). Hệ số cỡ chỉ còn mật độ × A−/A+ như máy thật, không theo cỡ cửa sổ editor lúc chụp — ảnh ngang (Simulator) so được với mốc. Ảnh chụp trước P3e (ngang) còn theo cửa sổ.
6. Chỗ nối khi P3 thay stub: `Ctl.cs` (bảng lệnh `PaletteOrNull/SetPaletteText/PaletteSubmit`, `Dock()` (PinDock thật từ P3e), `BubbleAt`, `ShowPassword`) và `Areas.cs` (cột stub / ghi chú). Đổi một chỗ, mọi trạng thái theo. `BubbleAt(y)` nhận đơn vị panel tính từ giữa màn (±500 như `BubbleAt` của bản uGUI; từ P3i — trước đó là phần chiều cao màn, lệch mốc ở Gọn).

## Ghép ảnh
`python -I compare.py [--group 01,P3c,07a]` (cần Pillow; cạnh nó là `areas.tsv`, sinh từ `Areas.Tsv()` — chạy lại `Shots.WriteAreas(path)` nếu sửa `Areas.cs`).
Hai cột "uGUI" / "UITK" cùng chiều cao, ảnh rộng thu về <= 2600 px. Cập nhật `compare/index.md`, giữ nguyên cột "đạt / lệch" đã điền.

## Bảng trạng thái -> vùng P3
P3g (bàn phím) không có ảnh nào trong 7.3; kiểm bằng test / kịch bản 7.4.

| ảnh (tiền tố) | vùng chính | mọi vùng | stub | ghi chú |
|---|---|---|---|---|
| 01a | P3c | P3c,P3d | part | AddSection là row tạm (chưa tiêu đề đứng yên, chưa lưới 2 cột); header còn nút Log/Công cụ/? của bản UITK cũ |
| 01b | P3c | P3c | part | nhóm mở bằng row tạm; chưa lưới 2 cột Gọn, chưa thụt bậc (Indented), switch/lệnh chưa gồm ghim |
| 01c | P3c | P3c | part | như 01b, nhóm game thật |
| 01d | P3c | P3c | part | Hệ thống + Nâng cao là row tạm; hàng chọn tham số cuối (Ghi PlayerPrefs) chưa là nút chọn |
| 01e | P3c | P3c | part | khối Nâng cao của nhóm là row tạm |
| 02a | P3b | P3b,P3a | part | stepper/nút chọn/ô đối số/preset chưa có: AddStepper, AddSegments, AddArgsAction, AttachValuePresets là tạm hoặc no-op |
| 02b | P3b | P3b | yes | nút chọn + enum + stepper: tạm bằng row chọn / ô nhập |
| 02c | P3b | P3b | yes | ô nhập, nav, ô đối số + chạy, hàng chọn tham số cuối: tạm bằng row mở trang tham số |
| 02d | P3b | P3b,P3a | yes | preset, 3 tham số, nhãn dài (chưa tooltip DescribeLastRow), thư mục inline |
| 03a | P3e | P3e | yes | Đã ghim: AttachPin / AddChipRow no-op, ghim chết tạm là row thường |
| 03b | P3e | P3e | yes | bộ ghim đặt sẵn: hàng chip chưa có |
| 04 | P3c | P3c | part | Gần đây: AddRecent tạm là row chạy ngay (chưa icon chạy lại) |
| 05a | P3c | P3c,P3a | part | trang thư mục: row tạm |
| 05b | P3c | P3c | part | trang thư mục game: row tạm |
| 06 | P3c | P3c | part | kết quả tìm: nhãn full path; ô tìm vẫn là ô tìm của header (chưa bảng lệnh) |
| 07a | P3f | P3f | yes | chưa có bảng lệnh: OpenPalette chỉ mở ô tìm của trang |
| 07b | P3f | P3f | yes | gõ vào ô tìm của header thay bảng lệnh |
| 07c | P3f | P3f | yes | nt |
| 07d | P3f | P3f | yes | chưa lên cò: không có Submit |
| 07e | P3f | P3f | yes | panel đóng: OpenPalette mở lại panel + ô tìm |
| 08a | P3d | P3d | part | HubMenu thật (logic bản bus-go), vỏ header chưa 2 tab |
| 08b | P3d | P3d | part | nt |
| 09 | P3d | P3d | no | AdvancedPage; vỏ chưa ngăn kéo |
| 10a | P3h | P3h | no | DeviceInfo.Page |
| 10b | P3h | P3h | no | nt |
| 11a | P3d | P3d | no | HelpPage chữ bus-go |
| 11b | P3d | P3d | no | nt |
| 11c | P3d | P3d | no | nt |
| 12 | P3d | P3d | yes | SheetHalf luôn false, ApplySheet no-op: Nửa/Toàn/Đổi phía đều là cửa sổ giữa màn |
| 13a | P3h | P3h | part | LogView UITK cũ; chưa chip Báo lỗi / Unity / Gộp của bus-go |
| 13a2 | P3h | P3h | part | nt |
| 13b | P3h | P3h | part | nt |
| 13c | P3h | P3h | part | nt |
| 13d | P3h | P3h | part | nt |
| 13e | P3h | P3h | part | nt |
| 13f | P3h | P3h | part | nt |
| 14a | P3h | P3h | part | LogDetailPage |
| 14b | P3h | P3h | part | nt |
| 14c | P3h | P3h | part | nt |
| 15a | P3e | P3e | yes | PinDock.Create trả null: không có dock |
| 15b | P3e | P3e | yes | nt |
| 15c | P3e | P3e | yes | nt |
| 15d | P3e | P3e | yes | nt |
| 16a | P3f | P3f | part | dòng kết quả ở giữa đáy (toast cũ), chưa neo cạnh bong bóng, chưa lọc Lỗi/Tất cả |
| 16b | P3f | P3f | part | nt |
| 16c | P3f | P3f | part | nt |
| 17 | P3f | P3f | yes | FpsOverlay.Refresh no-op: không có ô FPS |
| 18a | P3f | P3f | yes | LogOverlay.Refresh no-op: không có ô log nổi |
| 18b | P3f | P3f | yes | nt |
| 19 | P3f | P3f | no | ô password UITK hiện ra (bản uGUI vô hình) |
| 20a | P3i | P3i | part | bong bóng UITK; chưa kiểm luật bus-go |
| 20b | P3i | P3i | part | nt |
