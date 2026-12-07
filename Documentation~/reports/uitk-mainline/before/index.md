# Ảnh mốc uGUI (before) - P0.2 của plan uitk-mainline

Chụp 2026-12-02 trong Play mode bằng driver `../tools/UguiShots/` (MCP `script-execute`). Đây là "đáp án" để so với bản UI Toolkit.

## Môi trường

- Commit package: `e6c750b90f0d7c7efff404ff339dc0159c9ae90a` (nhánh `feat/hub-ux-4`; code uGUI = `26730a2` + commit plan `e6c750b`), `package.json` 4.0.0.
- Unity `6000.3.21f1`. Project bus-go, scene `Assets/GameFlow/Scenes/Boostrap.unity` -> vào MainMenu (màn Home, Level 4). Game chạy thật phía sau hub, nên nền ảnh là màn Home của game.
- Play mode, `Application.runInBackground = true` (project đã bật sẵn); tab Game view phải đang hiện (tab bị ẩn sau Simulator thì Screen không đổi cỡ).
- Chụp: `ScreenCapture.CaptureScreenshotAsTexture()` sau `Awaitable.EndOfFrameAsync()` (có cả Canvas Overlay của game lẫn hub), JPG q85. Trước mỗi ảnh đợi thời gian thật (0,5-1 s; dock mờ 4,5 s) cho animation xong.
- **Dọc: Game view cố định 1080x2160** (custom size, đặt bằng reflection `GameViewSizes`).
- **Ngang: KHÔNG phải 2160x1080.** Game view trong Editor trả `Screen.safeArea` cũ của máy ảo (1080x2204, dọc) nên hub tưởng là màn dọc và vẫn neo Dưới/Trên. Ngang chụp bằng Device Simulator xoay `LandscapeLeft`: **2658x960**, safeArea `(92, 0, 2566, 960)` (lệch 92 px bên trái do notch giả lập).
- Cỡ chữ: `HubScale` người dùng = 1 (100%). Hệ số hiệu dụng: Thoáng 1,0; Gọn 0,6 (`HubDensity.COMPACT_SCALE`).
- **Chụp lại 2026-12-07 (9 ảnh Thoáng ngang: 01a, 02a-d, 12 nửa / toàn × đổi phía)**, từ tag `ugui-final`, Simulator LandscapeLeft 2658x960. Hệ số thật đo trước khi chụp: `HubScale.User` = 1, `Effective(Thoáng)` = 1,0, CanvasScaler ref 864x1536 -> 1080x1920, **`scaleFactor` = 0,5** (canvas 5316x1920). Chụp với `HubScale.EditorViewPixels` tắt (như driver UITK, `Shot.IgnoreEditorView`) để hệ số không phụ thuộc cỡ cửa sổ editor.
- Phát hiện: lượt P0 cũ KHÔNG áp nhầm hệ số Gọn. Cửa sổ Simulator trong editor nhỏ (đo ~396x797 px) nên sàn chữ `HubScale.Compute` (`Scripts/Panel/HubScale.cs:87-92`, `MIN_LABEL_PIXELS` 15, `MAX_FLOOR` 1,25) đẩy cả Thoáng lẫn Gọn lên 1,25 (đo lại khi chưa tắt: `Effective` Thoáng = Gọn = 1,25, `scaleFactor` 0,625) — vì vậy mốc Thoáng-ngang và Gọn-ngang cùng cỡ. Ảnh mới ở 1,0 nhỏ hơn ảnh cũ 20%.
- Vì sao uGUI ngang nhỏ hơn công thức căn(W·H/1080·1920): prefab `Prefabs/DebugHub.prefab:11983` đặt `m_ScreenMatchMode: 1` (Expand), nên `scaleFactor` = min(W/ref.x, H/ref.y); màn ngang chỉ theo chiều cao (960/1920 = 0,5 px/đơn vị ở hệ số 1) chứ không phải 1,109 như match 0,5 mà chú thích `HubScale.cs:89` giả định. UITK dùng 1,109 → to hơn mốc ~2,2× (so mốc 1,0).
- Mật độ: mỗi trạng thái chụp cả Thoáng (`-thoang`) và Gọn (`-gon`). Ngăn kéo mặc định Toàn, dọc, không đổi phía, trừ nhóm 12 và 15-20 (xem cột cách tới; 15-20 dùng Nửa màn, panel đóng).
- Hub mở khoá bằng chữ ký thật (`HubAccess.SaveUnlocked()` qua reflection), không đổi password trong prefab. PlayerPrefs của hub sao lưu trước và trả lại sau (xem "Khôi phục").

## Dữ liệu cố định

- Cây cheat thật của game (`Cheat.*` của iKit: Creative, Level, Coin, Booster, Time, Ads, Adjust, Offer Promo, Perf) + lệnh có sẵn của hub (`time.*`, `view.*`, `mem.*`, `prefs.*`, `sdk.max`, `hub.*`) = 61 node, cộng thư mục demo **Shots** (24 node, đăng ký bằng `DebugHub.AddValue/Add/AddFolder`, đã gỡ sau khi chụp; nguồn `tools/UguiShots/Demo.cs.txt`):
  - `Shots.Switch`, `SwitchB` (switch); `Run`, `RunB` (lệnh chạy ngay); `WipeSave` (`.Confirms()`); `Channel` (Node.Choice 3 lựa chọn); `Mode` (enum 3 giá trị, nút chọn); `Quality` (enum 7 giá trị, row chọn trang); `Level` (int, Range 1-60); `Speed` (float, Step 0,25); `Title` (chuỗi); `ReadOnly` (chỉ đọc); `CameraTransform` (object, nav); `Goto` (1 tham số, Defaults 25); `Warp` (2 tham số, Defaults 3 4); `Spawn` (int + enum cuối = hàng nút chọn); `AddCoin` (Presets 100/1000/10000 + Shows); `Gold` (số có preset); `ThreeArgs` (3 tham số, nav); một lệnh nhãn dài; `MoreTools` (thư mục nav); `InlineSection` (thư mục Inline: Text Normal/Note/Warn + Value + Action); `RareCheat`, `RareReset` (`.Advanced()`, cái sau thêm `.Confirms()`).
  - `GroupSummary("Shots")` = "2,450 coin - lv 12"; `PinSet("Demo set", Run, Switch, Level, "Goto 25")`.
  - Giá trị khởi đầu: sw=true, choice=Beta, mode=Normal, quality=High, level=12, speed=1,5, title=Hello, coins=2450.
- Ghim "Của tôi" (khi seed): `Shots.Run`, `Shots.Switch`, `Shots.Level`, `Shots.Goto 25`, `Shots.WipeSave`, `Shots.ReadOnly`, `Shots.Gone` (ghim chết). Gần đây (cũ -> mới): `Shots.Level 20` (value), `Shots.Run`, `Shots.Goto 25`, `Shots.WipeSave`.
- Log gieo cố định (`Data.SeedLogs()`, như `LogShots.Seed()`): 7 Log, 6 Cảnh báo, 2 Lỗi (gồm 2 log native), 1 vạch lệnh `level.goto 5`. **Gieo lại ngay trước mỗi ảnh** (reset LogRecorder + LogModel) vì hub tự sinh log (cảnh báo glyph, lint) mỗi lần dựng trang làm số đếm trôi. Giờ trong log là giờ thật nên khác nhau giữa các lần chụp.
- Cờ nền mỗi lần: `Data.Clean()` = xoá ghim / Gần đây / LastArgs / sao nhóm, dock bật & mở, FPS và ô log tắt, ResultLine = Lỗi, Scale = 1.
- Bong bóng: dính mép phải, `along` 0,65 mặc định; nhóm 15-16 đặt tay y = +500 (nửa trên) / -500 (nửa dưới) đơn vị canvas.

## Bảng ảnh

Số NN theo danh sách mục 7.3 của plan; chữ cái a/b/... là các ảnh cùng một trạng thái (đoạn cuộn / biến thể). `Ctl.*`, `Data.*`, `StatesX` là hàm trong `../tools/UguiShots/*.cs.txt`.

| file | trạng thái | mật độ | hướng | cách tới | ghi chú |
|---|---|---|---|---|---|
| 01a-root-nhom-thu-gon-ngang.jpg | Gốc Lệnh, mọi nhóm thu | Gọn | ngang | Ctl.Root() (OpenGroup rỗng; Đã ghim và Gần đây thu qua CollapsedSections `#pins`, `#recent`) | Đã ghim = 0 vì chưa seed ghim; danh sách nhóm thu |
| 01a-root-nhom-thu-gon.jpg | Gốc Lệnh, mọi nhóm thu | Gọn | dọc | Ctl.Root() (OpenGroup rỗng; Đã ghim và Gần đây thu qua CollapsedSections `#pins`, `#recent`) | Đã ghim = 0 vì chưa seed ghim; danh sách nhóm thu |
| 01a-root-nhom-thu-thoang-ngang.jpg | Gốc Lệnh, mọi nhóm thu | Thoáng | ngang | Ctl.Root() (OpenGroup rỗng; Đã ghim và Gần đây thu qua CollapsedSections `#pins`, `#recent`) | Đã ghim = 0 vì chưa seed ghim; danh sách nhóm thu |
| 01a-root-nhom-thu-thoang.jpg | Gốc Lệnh, mọi nhóm thu | Thoáng | dọc | Ctl.Root() (OpenGroup rỗng; Đã ghim và Gần đây thu qua CollapsedSections `#pins`, `#recent`) | Đã ghim = 0 vì chưa seed ghim; danh sách nhóm thu |
| 01b-root-mot-nhom-mo-gon.jpg | Gốc Lệnh, một nhóm mở (Shots) | Gọn | dọc | Ctl.Root("Shots") | Nhóm Shots là thư mục demo; Gọn ghép 2 cột row hẹp (switch, lệnh chạy ngay) |
| 01b-root-mot-nhom-mo-thoang.jpg | Gốc Lệnh, một nhóm mở (Shots) | Thoáng | dọc | Ctl.Root("Shots") | Nhóm Shots là thư mục demo; Gọn ghép 2 cột row hẹp (switch, lệnh chạy ngay) |
| 01c-root-nhom-game-mo-gon.jpg | Gốc Lệnh, nhóm game mở (Cheat/Level) | Gọn | dọc | Ctl.Root("Cheat/Level") | Dòng "Level" có dòng phụ "Level 4 (Home)" lấy từ game thật |
| 01c-root-nhom-game-mo-thoang.jpg | Gốc Lệnh, nhóm game mở (Cheat/Level) | Thoáng | dọc | Ctl.Root("Cheat/Level") | Dòng "Level" có dòng phụ "Level 4 (Home)" lấy từ game thật |
| 01d-root-he-thong-nang-cao-gon.jpg | Gốc Lệnh, Hệ thống + Nâng cao mở | Gọn | dọc | Ctl.Root(openGroup:"#system", systemAdvanced:true); cuộn tới cuối | Tên "Hệ thống" mờ; Ghi PlayerPrefs có hàng nút chọn String/Int/Float |
| 01d-root-he-thong-nang-cao-thoang.jpg | Gốc Lệnh, Hệ thống + Nâng cao mở | Thoáng | dọc | Ctl.Root(openGroup:"#system", systemAdvanced:true); cuộn tới cuối | Tên "Hệ thống" mờ; Ghi PlayerPrefs có hàng nút chọn String/Int/Float |
| 01e-root-nhom-nang-cao-gon.jpg | Gốc Lệnh, nhóm Shots mở + khối Nâng cao của nhóm | Gọn | dọc | Ctl.Root("Shots", shotsAdvanced:true); cuộn tới cuối | Hàng "Nâng cao (2)" và 2 lệnh `.Advanced()` |
| 01e-root-nhom-nang-cao-thoang.jpg | Gốc Lệnh, nhóm Shots mở + khối Nâng cao của nhóm | Thoáng | dọc | Ctl.Root("Shots", shotsAdvanced:true); cuộn tới cuối | Hàng "Nâng cao (2)" và 2 lệnh `.Advanced()` |
| 02a-row-inline-hep-gon.jpg | Row inline, đoạn 1 (switch, lệnh chạy ngay, nút chọn) - hẹp (dọc) | Gọn | dọc | Ctl.Root("Shots"); ScrollTo(0.95) | hẹp = dọc 1080 px; rộng = ngang Simulator 2658 px |
| 02a-row-inline-hep-thoang.jpg | Row inline, đoạn 1 (switch, lệnh chạy ngay, nút chọn) - hẹp (dọc) | Thoáng | dọc | Ctl.Root("Shots"); ScrollTo(0.95) | hẹp = dọc 1080 px; rộng = ngang Simulator 2658 px |
| 02a-row-inline-rong-gon-ngang.jpg | Row inline, đoạn 1 (switch, lệnh chạy ngay, nút chọn) - rộng (ngang) | Gọn | ngang | Ctl.Root("Shots"); ScrollTo(0.95) | hẹp = dọc 1080 px; rộng = ngang Simulator 2658 px |
| 02a-row-inline-rong-thoang-ngang.jpg | Row inline, đoạn 1 (switch, lệnh chạy ngay, nút chọn) - rộng (ngang) | Thoáng | ngang | Ctl.Root("Shots"); ScrollTo(0.95) | hẹp = dọc 1080 px; rộng = ngang Simulator 2658 px |
| 02b-row-inline-hep-gon.jpg | Row inline, đoạn 2 (nút chọn, enum, stepper) - hẹp (dọc) | Gọn | dọc | ScrollTo(0.68) |  |
| 02b-row-inline-hep-thoang.jpg | Row inline, đoạn 2 (nút chọn, enum, stepper) - hẹp (dọc) | Thoáng | dọc | ScrollTo(0.68) |  |
| 02b-row-inline-rong-gon-ngang.jpg | Row inline, đoạn 2 (nút chọn, enum, stepper) - rộng (ngang) | Gọn | ngang | ScrollTo(0.68) |  |
| 02b-row-inline-rong-thoang-ngang.jpg | Row inline, đoạn 2 (nút chọn, enum, stepper) - rộng (ngang) | Thoáng | ngang | ScrollTo(0.68) |  |
| 02c-row-inline-hep-gon.jpg | Row inline, đoạn 3 (ô nhập, nav, ô đối số + chạy, hàng chọn tham số cuối) - hẹp (dọc) | Gọn | dọc | ScrollTo(0.38) | Ô đối số: tên tham số ở dòng phụ |
| 02c-row-inline-hep-thoang.jpg | Row inline, đoạn 3 (ô nhập, nav, ô đối số + chạy, hàng chọn tham số cuối) - hẹp (dọc) | Thoáng | dọc | ScrollTo(0.38) | Ô đối số: tên tham số ở dòng phụ |
| 02c-row-inline-rong-gon-ngang.jpg | Row inline, đoạn 3 (ô nhập, nav, ô đối số + chạy, hàng chọn tham số cuối) - rộng (ngang) | Gọn | ngang | ScrollTo(0.38) | Ô đối số: tên tham số ở dòng phụ |
| 02c-row-inline-rong-thoang-ngang.jpg | Row inline, đoạn 3 (ô nhập, nav, ô đối số + chạy, hàng chọn tham số cuối) - rộng (ngang) | Thoáng | ngang | ScrollTo(0.38) | Ô đối số: tên tham số ở dòng phụ |
| 02d-row-inline-hep-gon.jpg | Row inline, đoạn 4 (preset, 3 tham số, nhãn dài, thư mục, inline, Nâng cao) - hẹp (dọc) | Gọn | dọc | ScrollTo(0) | Nhãn dài bị cắt; thư mục Inline hiện tiêu đề + con tại chỗ |
| 02d-row-inline-hep-thoang.jpg | Row inline, đoạn 4 (preset, 3 tham số, nhãn dài, thư mục, inline, Nâng cao) - hẹp (dọc) | Thoáng | dọc | ScrollTo(0) | Nhãn dài bị cắt; thư mục Inline hiện tiêu đề + con tại chỗ |
| 02d-row-inline-rong-gon-ngang.jpg | Row inline, đoạn 4 (preset, 3 tham số, nhãn dài, thư mục, inline, Nâng cao) - rộng (ngang) | Gọn | ngang | ScrollTo(0) | Nhãn dài bị cắt; thư mục Inline hiện tiêu đề + con tại chỗ |
| 02d-row-inline-rong-thoang-ngang.jpg | Row inline, đoạn 4 (preset, 3 tham số, nhãn dài, thư mục, inline, Nâng cao) - rộng (ngang) | Thoáng | ngang | ScrollTo(0) | Nhãn dài bị cắt; thư mục Inline hiện tiêu đề + con tại chỗ |
| 03a-da-ghim-cua-toi-gon.jpg | Đã ghim (Của tôi, 7 ghim, 1 ghim chết) + Gần đây mở | Gọn | dọc | Data.SeedPinsRecents(); Ctl.Root(pinsOpen:true, recentsOpen:true) | Hàng chip Của tôi / Demo set; ghim chết "Gone" mờ, gạch ngang |
| 03a-da-ghim-cua-toi-thoang.jpg | Đã ghim (Của tôi, 7 ghim, 1 ghim chết) + Gần đây mở | Thoáng | dọc | Data.SeedPinsRecents(); Ctl.Root(pinsOpen:true, recentsOpen:true) | Hàng chip Của tôi / Demo set; ghim chết "Gone" mờ, gạch ngang |
| 03b-da-ghim-bo-dat-san-gon.jpg | Đã ghim, bộ đặt sẵn "Demo set" | Gọn | dọc | Pins.SelectSet("Demo set") | Bộ chỉ đọc, không có tay nắm xếp |
| 03b-da-ghim-bo-dat-san-thoang.jpg | Đã ghim, bộ đặt sẵn "Demo set" | Thoáng | dọc | Pins.SelectSet("Demo set") | Bộ chỉ đọc, không có tay nắm xếp |
| 04-gan-day-gon.jpg | Gần đây | Gọn | dọc | Ctl.Root(recentsOpen:true) | Chỉ 3 dòng dù đã ghi 4 mục (Level = 20 bị cắt) |
| 04-gan-day-thoang.jpg | Gần đây | Thoáng | dọc | Ctl.Root(recentsOpen:true) | Chỉ 3 dòng dù đã ghi 4 mục (Level = 20 bị cắt) |
| 05a-trang-thu-muc-more-tools-gon.jpg | Trang thư mục: FolderNode Shots.MoreTools | Gọn | dọc | NodeRenderer.FolderPage(node) | Header ‹ + tiêu đề, không có tab |
| 05a-trang-thu-muc-more-tools-thoang.jpg | Trang thư mục: FolderNode Shots.MoreTools | Thoáng | dọc | NodeRenderer.FolderPage(node) | Header ‹ + tiêu đề, không có tab |
| 05b-trang-thu-muc-game-coin-gon.jpg | Trang thư mục của game: Cheat › Coin | Gọn | dọc | CommandsPage.Folder(["Cheat","Coin"]) |  |
| 05b-trang-thu-muc-game-coin-thoang.jpg | Trang thư mục của game: Cheat › Coin | Thoáng | dọc | CommandsPage.Folder(["Cheat","Coin"]) |  |
| 06-ket-qua-tim-gon.jpg | Kết quả tìm "level" | Gọn | dọc | panel.Query = "level" | Nhãn là full path |
| 06-ket-qua-tim-thoang.jpg | Kết quả tìm "level" | Thoáng | dọc | panel.Query = "level" | Nhãn là full path |
| 07a-bang-lenh-trong-gon.jpg | Bảng lệnh trống (Gần đây + Đã ghim) | Gọn | dọc | Ctl.OpenPalette() | Panel Toàn mở phía sau |
| 07a-bang-lenh-trong-thoang.jpg | Bảng lệnh trống (Gần đây + Đã ghim) | Thoáng | dọc | Ctl.OpenPalette() | Panel Toàn mở phía sau |
| 07b-bang-lenh-co-chu-gon.jpg | Bảng lệnh có chữ "lev" | Gọn | dọc | palette input.text = "lev" |  |
| 07b-bang-lenh-co-chu-thoang.jpg | Bảng lệnh có chữ "lev" | Thoáng | dọc | palette input.text = "lev" |  |
| 07c-bang-lenh-co-tham-so-gon.jpg | Bảng lệnh có tham số "goto 30" | Gọn | dọc | input.text = "goto 30" |  |
| 07c-bang-lenh-co-tham-so-thoang.jpg | Bảng lệnh có tham số "goto 30" | Thoáng | dọc | input.text = "goto 30" |  |
| 07d-bang-lenh-len-co-gon.jpg | Bảng lệnh lên cò "wipesave" (Confirms) | Gọn | dọc | input.text = "wipesave"; palette.Submit(false) | Dòng đỏ "Enter lần nữa: ..."; chân bảng chỉ ở Gọn |
| 07d-bang-lenh-len-co-thoang.jpg | Bảng lệnh lên cò "wipesave" (Confirms) | Thoáng | dọc | input.text = "wipesave"; palette.Submit(false) | Dòng đỏ "Enter lần nữa: ..."; chân bảng chỉ ở Gọn |
| 07e-bang-lenh-panel-dong-gon.jpg | Bảng lệnh khi panel đóng | Gọn | dọc | panel.Close(); OpenPalette() | Dock ghim hiện phía sau bảng |
| 07e-bang-lenh-panel-dong-thoang.jpg | Bảng lệnh khi panel đóng | Thoáng | dọc | panel.Close(); OpenPalette() | Dock ghim hiện phía sau bảng |
| 08a-menu-3-cham-gon.jpg | Menu 3 chấm (đoạn đầu) | Gọn | dọc | panel.OpenMenu() | Tiêu đề "Thêm"; row cài đặt không có nút 3 chấm |
| 08a-menu-3-cham-thoang.jpg | Menu 3 chấm (đoạn đầu) | Thoáng | dọc | panel.OpenMenu() | Tiêu đề "Thêm"; row cài đặt không có nút 3 chấm |
| 08b-menu-3-cham-cuoi-gon.jpg | Menu 3 chấm (đoạn cuối) | Gọn | dọc | ScrollTo(0) |  |
| 08b-menu-3-cham-cuoi-thoang.jpg | Menu 3 chấm (đoạn cuối) | Thoáng | dọc | ScrollTo(0) |  |
| 09-cong-cu-dev-gon.jpg | Công cụ dev | Gọn | dọc | AdvancedPage.Root() |  |
| 09-cong-cu-dev-thoang.jpg | Công cụ dev | Thoáng | dọc | AdvancedPage.Root() |  |
| 10a-thong-tin-may-gon.jpg | Thông tin máy (đầu) | Gọn | dọc | DeviceInfo.Page() | Dữ liệu của máy dev (tên, GUID, GPU...): không cố định giữa các máy |
| 10a-thong-tin-may-thoang.jpg | Thông tin máy (đầu) | Thoáng | dọc | DeviceInfo.Page() | Dữ liệu của máy dev (tên, GUID, GPU...): không cố định giữa các máy |
| 10b-thong-tin-may-cuoi-gon.jpg | Thông tin máy (cuối) | Gọn | dọc | ScrollTo(0) |  |
| 10b-thong-tin-may-cuoi-thoang.jpg | Thông tin máy (cuối) | Thoáng | dọc | ScrollTo(0) |  |
| 11a-tro-giup-gon.jpg | Trợ giúp (đầu) | Gọn | dọc | HelpPage.Build() |  |
| 11a-tro-giup-thoang.jpg | Trợ giúp (đầu) | Thoáng | dọc | HelpPage.Build() |  |
| 11b-tro-giup-giua-gon.jpg | Trợ giúp (giữa) | Gọn | dọc | ScrollTo(0.5) |  |
| 11b-tro-giup-giua-thoang.jpg | Trợ giúp (giữa) | Thoáng | dọc | ScrollTo(0.5) |  |
| 11c-tro-giup-cuoi-gon.jpg | Trợ giúp (cuối) | Gọn | dọc | ScrollTo(0) |  |
| 11c-tro-giup-cuoi-thoang.jpg | Trợ giúp (cuối) | Thoáng | dọc | ScrollTo(0) |  |
| 12-ngan-keo-nua-doi-phia-gon-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa, Đổi phía | Gọn | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-doi-phia-gon.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa, Đổi phía | Gọn | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-doi-phia-thoang-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa, Đổi phía | Thoáng | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-doi-phia-thoang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa, Đổi phía | Thoáng | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-gon-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa | Gọn | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-gon.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa | Gọn | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-thoang-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa | Thoáng | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-nua-thoang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Nửa | Thoáng | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-doi-phia-gon-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn, Đổi phía | Gọn | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-doi-phia-gon.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn, Đổi phía | Gọn | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-doi-phia-thoang-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn, Đổi phía | Thoáng | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-doi-phia-thoang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn, Đổi phía | Thoáng | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-gon-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn | Gọn | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-gon.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn | Gọn | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-thoang-ngang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn | Thoáng | ngang | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 12-ngan-keo-toan-thoang.jpg | Ngăn kéo (gốc Lệnh, nhóm Shots mở): Toàn | Thoáng | dọc | Ctl.Base(d, Half|Full, flip); Root("Shots") | Cạnh đo được: dọc Bottom/Top, ngang Right/Left |
| 13a-log-day-du-gon.jpg | Tab Log, đủ log, cuối danh sách | Gọn | dọc | ShowTab(Log) |  |
| 13a-log-day-du-thoang.jpg | Tab Log, đủ log, cuối danh sách | Thoáng | dọc | ShowTab(Log) |  |
| 13a2-log-dau-danh-sach-gon.jpg | Tab Log, đầu danh sách | Gọn | dọc | Follow=false; ScrollTop | Dòng ghi chú "Ghi từ ..." và vạch lệnh hiện thành khoảng trống: TMP có chữ nhưng không vẽ glyph (xem mục Bất thường) |
| 13a2-log-dau-danh-sach-thoang.jpg | Tab Log, đầu danh sách | Thoáng | dọc | Follow=false; ScrollTop | Dòng ghi chú "Ghi từ ..." và vạch lệnh hiện thành khoảng trống: TMP có chữ nhưng không vẽ glyph (xem mục Bất thường) |
| 13b-log-co-loc-canh-bao-loi-gon.jpg | Tab Log có lọc: tắt loại Log | Gọn | dọc | LogModel.Toggle(Log) |  |
| 13b-log-co-loc-canh-bao-loi-thoang.jpg | Tab Log có lọc: tắt loại Log | Thoáng | dọc | LogModel.Toggle(Log) |  |
| 13c-log-co-loc-tim-ads-gon.jpg | Tab Log có lọc + tìm "ads" | Gọn | dọc | panel.Query="ads" | Từ khoá tô nền |
| 13c-log-co-loc-tim-ads-thoang.jpg | Tab Log có lọc + tìm "ads" | Thoáng | dọc | panel.Query="ads" | Từ khoá tô nền |
| 13d-log-loc-an-het-gon.jpg | Tab Log: bộ lọc ẩn hết (tìm chuỗi không có) | Gọn | dọc | Query="zzzz-khong-co" | Không thấy nút "Bỏ lọc" như README mô tả (xem mục Bất thường) |
| 13d-log-loc-an-het-thoang.jpg | Tab Log: bộ lọc ẩn hết (tìm chuỗi không có) | Thoáng | dọc | Query="zzzz-khong-co" | Không thấy nút "Bỏ lọc" như README mô tả (xem mục Bất thường) |
| 13e-log-n-log-moi-gop-gon.jpg | Tab Log: "N log mới" (Gộp bật, cuộn đầu, 3 log mới) | Gọn | dọc | Follow=false; Collapse=true; ScrollTop; Data.NewLogs(3) | Viên "3 log mới" và badge x4 |
| 13e-log-n-log-moi-gop-thoang.jpg | Tab Log: "N log mới" (Gộp bật, cuộn đầu, 3 log mới) | Thoáng | dọc | Follow=false; Collapse=true; ScrollTop; Data.NewLogs(3) | Viên "3 log mới" và badge x4 |
| 13f-log-rong-sau-xoa-gon.jpg | Tab Log rỗng sau Xoá | Gọn | dọc | LogModel.Clear() | "Đã xoá - chưa có log mới", số đếm 0 |
| 13f-log-rong-sau-xoa-thoang.jpg | Tab Log rỗng sau Xoá | Thoáng | dọc | LogModel.Clear() | "Đã xoá - chưa có log mới", số đếm 0 |
| 14a-chi-tiet-log-loi-gon.jpg | Chi tiết log: lỗi giữa danh sách | Gọn | dọc | LogDetailPage.For(model, item) | Trước/Sau đều sáng |
| 14a-chi-tiet-log-loi-thoang.jpg | Chi tiết log: lỗi giữa danh sách | Thoáng | dọc | LogDetailPage.For(model, item) | Trước/Sau đều sáng |
| 14b-chi-tiet-log-cuoi-gon.jpg | Chi tiết log: log cuối (không stack) | Gọn | dọc |  | Nút Sau mờ |
| 14b-chi-tiet-log-cuoi-thoang.jpg | Chi tiết log: log cuối (không stack) | Thoáng | dọc |  | Nút Sau mờ |
| 14c-chi-tiet-log-stack-dai-x123-gon.jpg | Chi tiết log: stack dài, x123 (Gộp) | Gọn | dọc | Data.LongStackError(123) | Footer ghim đáy; dòng phụ "x123, cuối ..." |
| 14c-chi-tiet-log-stack-dai-x123-thoang.jpg | Chi tiết log: stack dài, x123 (Gộp) | Thoáng | dọc | Data.LongStackError(123) | Footer ghim đáy; dòng phụ "x123, cuối ..." |
| 15a-dock-mo-bong-bong-nua-duoi-gon.jpg | Dock ghim mở, bong bóng nửa dưới | Gọn | dọc | StatesE.BubbleAt(-500) | Dock mọc lên |
| 15a-dock-mo-bong-bong-nua-duoi-thoang.jpg | Dock ghim mở, bong bóng nửa dưới | Thoáng | dọc | StatesE.BubbleAt(-500) | Dock mọc lên |
| 15b-dock-mo-bong-bong-nua-tren-gon.jpg | Dock ghim mở, bong bóng nửa trên | Gọn | dọc | BubbleAt(500) | Dock mọc xuống |
| 15b-dock-mo-bong-bong-nua-tren-thoang.jpg | Dock ghim mở, bong bóng nửa trên | Thoáng | dọc | BubbleAt(500) | Dock mọc xuống |
| 15c-dock-thu-gon-gon.jpg | Dock ghim thu gọn | Gọn | dọc | dock.Header.onClick.Invoke() | Chip "7 ghim" + mũi tên |
| 15c-dock-thu-gon-thoang.jpg | Dock ghim thu gọn | Thoáng | dọc | dock.Header.onClick.Invoke() | Chip "7 ghim" + mũi tên |
| 15d-dock-mo-khi-ranh-gon.jpg | Dock mờ khi rảnh | Gọn | dọc | Đợi 4,5 s thật, không chạm | AppliedAlpha đo được 0,9 |
| 15d-dock-mo-khi-ranh-thoang.jpg | Dock mờ khi rảnh | Thoáng | dọc | Đợi 4,5 s thật, không chạm | AppliedAlpha đo được 0,9 |
| 16a-dong-ket-qua-bong-bong-nua-duoi-gon.jpg | Dòng kết quả (thành công), bong bóng nửa dưới | Gọn | dọc | ResultLine.All=true; panel.ShowResult(..., false) | Phải bật "Tất cả" mới hiện; chụp trong ~0,4 s vì tự ẩn sau 1,5 s |
| 16a-dong-ket-qua-bong-bong-nua-duoi-thoang.jpg | Dòng kết quả (thành công), bong bóng nửa dưới | Thoáng | dọc | ResultLine.All=true; panel.ShowResult(..., false) | Phải bật "Tất cả" mới hiện; chụp trong ~0,4 s vì tự ẩn sau 1,5 s |
| 16b-dong-ket-qua-loi-bong-bong-nua-tren-gon.jpg | Dòng kết quả (lỗi), bong bóng nửa trên | Gọn | dọc | panel.ShowResult(..., true) | Chữ đỏ nền nhạt, chìm trên nền trời |
| 16b-dong-ket-qua-loi-bong-bong-nua-tren-thoang.jpg | Dòng kết quả (lỗi), bong bóng nửa trên | Thoáng | dọc | panel.ShowResult(..., true) | Chữ đỏ nền nhạt, chìm trên nền trời |
| 16c-dong-ket-qua-an-gon.jpg | Dòng kết quả ẩn | Gọn | dọc | panel.HideResult() |  |
| 16c-dong-ket-qua-an-thoang.jpg | Dòng kết quả ẩn | Thoáng | dọc | panel.HideResult() |  |
| 17-o-fps-gon.jpg | Ô FPS | Gọn | dọc | FpsOverlay.Enabled=true | Số FPS/ms đổi theo máy và frame |
| 17-o-fps-thoang.jpg | Ô FPS | Thoáng | dọc | FpsOverlay.Enabled=true | Số FPS/ms đổi theo máy và frame |
| 18a-o-log-noi-gon.jpg | Ô log nổi | Gọn | dọc | LogOverlay.Enabled=true | Giờ và nội dung log đổi mỗi lần chụp (giờ thật) |
| 18a-o-log-noi-thoang.jpg | Ô log nổi | Thoáng | dọc | LogOverlay.Enabled=true | Giờ và nội dung log đổi mỗi lần chụp (giờ thật) |
| 18b-o-fps-va-o-log-noi-gon.jpg | Ô FPS + ô log nổi | Gọn | dọc |  | Ô log nổi đè lên avatar / nút cài đặt của game |
| 18b-o-fps-va-o-log-noi-thoang.jpg | Ô FPS + ô log nổi | Thoáng | dọc |  | Ô log nổi đè lên avatar / nút cài đặt của game |
| 19-o-password-gon.jpg | Ô password | Gọn | dọc | askingPassword=true; authenticationInputField.SetActive(true) | KHÔNG hiện gì: InputField trong prefab có localScale 0 (vô hình). Ảnh = bong bóng ẩn, màn game trơn |
| 19-o-password-thoang.jpg | Ô password | Thoáng | dọc | askingPassword=true; authenticationInputField.SetActive(true) | KHÔNG hiện gì: InputField trong prefab có localScale 0 (vô hình). Ảnh = bong bóng ẩn, màn game trơn |
| 20a-bong-bong-99-cong-gon.jpg | Bong bóng 99+ (120 lỗi mới) | Gọn | dọc | Data.ManyErrors(120) | Ô lỗi "99+" |
| 20a-bong-bong-99-cong-thoang.jpg | Bong bóng 99+ (120 lỗi mới) | Thoáng | dọc | Data.ManyErrors(120) | Ô lỗi "99+" |
| 20b-bong-bong-0-gon.jpg | Bong bóng 0 / 0 / 0 | Gọn | dọc | Mở tab Log rồi đóng | Số 0 mờ |
| 20b-bong-bong-0-thoang.jpg | Bong bóng 0 / 0 / 0 | Thoáng | dọc | Mở tab Log rồi đóng | Số 0 mờ |

## Trạng thái thiếu / chưa chụp

- Menu giữ row / chuột phải (PinMenu), tooltip Gọn, viền dòng chọn bằng phím: không có trong danh sách 7.3 nên không chụp.
- Dock mờ khi rảnh, dòng kết quả, ô FPS, ô log nổi, bong bóng chỉ chụp dọc. Ngăn kéo ngang chụp ở Simulator 2658x960, không có bản 2160x1080 (xem Môi trường).
- Ô password: không có gì để chụp (field vô hình), xem Bất thường.
- Trang member (Objects/Duyệt) không chụp (không trong danh sách).

## Bất thường nên biết khi so ảnh

1. **Ô password không hiện UI.** `InputField` trong `DebugHub.prefab` có `m_LocalScale 0`, `sizeDelta 0`: người dùng gõ mù vào field vô hình (chỉ để bật bàn phím ảo). Ảnh 19 chỉ là màn game.
2. **Cảnh báo glyph U+25B6**: mỗi lần dựng row có ô đối số, TMP báo "character U+25B6 not found in [DebugHub Segoe UI]" -> thành log cảnh báo của hub, làm số đếm trên bong bóng / tab Log tăng. Nút chạy trong ảnh vẫn thấy hình tam giác. Đây là lý do phải gieo lại log trước mỗi ảnh.
3. **Trang Log: dòng ghi chú đầu danh sách ("Ghi từ HH:mm:ss") và vạch lệnh `level.goto 5` không thấy chữ** (ảnh 13a, 13a2, 13b, 13c...): TMP giữ chuỗi đúng, alpha 1, nhưng `textInfo.characterCount = 0` (không sinh mesh) dù đã `ForceMeshUpdate`. Ngờ do ký tự `›` hoặc `<noparse>` với font động Segoe UI trên máy này; chưa xác nhận. Vì vậy cũng không thấy dòng "đã bỏ N log cũ" và nút "Bỏ lọc" ở 13d.
4. ~~Không ghim được lệnh có dấu cách trong path~~ — **kết luận sai, đã kiểm lại:** `Pins.Valid` chỉ chặn dấu cách thường, còn `DebugHubCheatBackend.PathOf` (com.ikit.cheat) đã đổi khoảng trắng thành no-break space (test `Path_KeepsCategoryAndNameAsTwoSegmentsOfOneToken`), nên cheat thật ghim được. Driver đã đưa path gõ tay có dấu cách thường. Demo vẫn dùng path viết liền.
5. Game view trong Editor: `Screen.safeArea` giữ giá trị máy ảo cũ nên hub không bao giờ vào bố cục ngang ở Game view (xem Môi trường).
6. Gọn ở dọc 1080: canvas tham chiếu rộng 1800 đơn vị, vượt ngưỡng 1400 nên lưới 2 cột bật cả ở màn dọc (README nói khung điện thoại là một cột).
7. Dòng kết quả thành công chỉ hiện khi bật "Tất cả"; chữ lỗi đỏ khó đọc trên nền trời của game.
8. Trang Lệnh chỉ hiện 3 dòng Gần đây dù có 4 mục (đúng `RECENT_ON_PAGE` = 3; bảng lệnh hiện đủ).
9. Dữ liệu phụ thuộc máy: Thông tin máy (10), FPS (17), giờ log (13, 14, 18).

## Chạy lại

1. Mở project bus-go, scene Boostrap, vào Play (tab Game view hiện).
2. Chép `../tools/UguiShots/*.cs.txt` thành `.cs` trong `<project>/.ai-game-dev/snippets/debughub-shots/` (bỏ đuôi `.txt`).
3. Trước Play: `ShotPrefs.Save()`; xoá `DebugHub.State`, rồi `HubAccess.SaveUnlocked()` và `HubStore.SetInt("DebugHub.EntryVisible", 1)` qua `Rx.Call` (xem đầu phiên chụp).
4. Trong Play: `Demo.Register()`, rồi mỗi lệnh `script-execute` (include `debughub-shots`, timeout 250): `await StatesA.Run(DebugHubDensity.Comfy)`, `StatesA.Run(Compact)`, `StatesA.Run(x, true)` (ngang), `StatesB`, `StatesC`, `StatesD`, `StatesE` (mỗi cái Comfy và Compact).
5. Cuối: `Demo.Remove()`, thoát Play, `ShotPrefs.Restore()`, đặt lại Game view.

## Khôi phục

PlayerPrefs hub (`DebugHub.State` và `DebugHub.AuthenticationState` cũ) đã trả về như trước khi chụp; Game view trả về 1080x2340 (size `t1080x2340`); thư mục Shots đã gỡ khỏi registry; Play mode đã thoát. Lưu ý: bản sao lưu bằng JsonUtility lúc đầu ghi ra `{}` (lỗi của driver, đã sửa trong `Prefs.cs.txt`), nên `DebugHub.State` được dựng lại từ bản đã in trong log đầu phiên (so khớp từng ký tự), còn `DebugHub.AuthenticationState` là cờ cũ chỉ biết là số nguyên: đặt lại = 2 (giá trị của bản <= 4.0; HubAccess xoá nó ở lần đọc đầu nên không ảnh hưởng).
