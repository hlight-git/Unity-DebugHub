# Plan — UI Toolkit thành bản chính, gộp hai nhánh lệch của debug-hub

Ngày: 2026-12-02. Trạng thái: **đã duyệt hướng** (2026-12-02) — nền là bản UI Toolkit đã dựng xong (`main` 28eaa51),
refactor / tối ưu theo các thay đổi của bus-go; nhánh lưu trữ đã đẩy (D5); chạy trong một phiên riêng, dừng ở cổng mỗi
phase (mục 9). D2–D4, D6–D8 theo đề xuất trừ khi user đổi ở cổng P1.

## 1. Hiện trạng (đo từ git, không đoán)

Hai nhánh tách nhau từ `dc1be1d` (3.1.0, 2026-10-05) và cùng tự gọi mình là "4.0.0":

| Nhánh | Ở đâu | Từ `dc1be1d` | Test | Lớp UI |
|---|---|---|---|---|
| **UITK** `main` 28eaa51 | chỉ ở `ig-harvest-jam/Packages/com.hlight.debug-hub`, **chưa push** | +49 commit | ~527 | UI Toolkit: `HubDocument` (1 UIDocument, 4 lớp), USS + Theme Override, widget (`Node.Status/Progress/Bars/Slider/Custom/Widget`, `Register<T>`), vá row tại chỗ ở trang Live, `MouseDragScroll` |
| **UITK** `redesign` eafe709 | như trên, chưa push / merge | +13 trên `main` | ~544 | tab bar 4 khu, token USS tách theo vùng (`Tokens/Base/Panel/Rows/Log/Overlay/Widgets.uss`), font hệ điều hành (P7, chờ máy thật), "Vừa chạy" |
| **uGUI** `origin/main` c8f6836 | repo chung | +5 commit (font hệ thống, ô FPS, logcat/nguồn cài trên thread nền, 3.1.1) | — | uGUI + TMP |
| **uGUI** `feat/hub-ux-4` 26730a2 | `bus-go` worktree-1, chưa push | +30 trên `origin/main` | ~767 | uGUI: ghim + dock, bảng lệnh, bàn phím, ngăn kéo Nửa/Toàn, mật độ Gọn/Thoáng, cỡ chữ, row nhập tại chỗ, Gần đây, nhóm/Nâng cao/Hệ thống, `…` menu, tooltip, ô log nổi, ảnh chụp báo lỗi, `HubStore`, cờ mở khoá ký, `DEBUG_HUB_DISABLE`… |

Hai nhánh đã được kéo vào repo package ở bus-go dưới dạng remote chỉ đọc `harvest/main`, `harvest/redesign`.

### 1.1 Phân lớp phần việc của nhánh bus-go (từ `git diff dc1be1d..feat/hub-ux-4`)

- **Logic, không dính uGUI — mang sang gần nguyên (~60 file, ~6k dòng):** `Access/*` (HubAccess, HubPassword, HubBuild,
  InstallSource, AutoUnlock), `Model/*` (DebugRegistry, DebugNode(+Extensions), NodeExtras, HubStore, HubPrefs, LastArgs,
  LegacyArguments, NumberStep, PaletteSearch, Pins, PinTarget, Recents), `Logs/*` trừ LogView/LogRowView (LogRecorder,
  Logcat, OsLog, LogText), `Features/` (BuiltinCommands, PrefsWriter, DeviceInfo, MemoryInfo), `Report/*` trừ `Sending`,
  `Inspect/*`, `Pages/*` (CommandsPage, HubMenu, PinMenu, RegistryLint, HelpPage, AdvancedPage…), một phần `Panel/`
  không vẽ gì (Arming, CollapsedSections, HubClipboard, HubDensity, HubScale, HubSheet, HubTabs, OpenGroup, ResultLine),
  `Editor/*` (DebugHubEditor, HubBuildProcessor, GameViewDisplay, LocalNetworkUsage).
- **UI phải viết lại trên UI Toolkit (~40 file, ~7.8k dòng):** `PinDock`, `DockWake`, `FpsOverlay`, `LogOverlay`,
  `CommandPalette`, `HubKeyboard`, `ChipStrip`, `ChipSwitch`, `InlineControls`, `StepButton`, `StepperGestures`,
  `RowHover`, `RowIndent`, `RowPin`, `PinGrip`, `SheetHandle`, `FlashOverlay`, `HubFont`, `HubScreen`, `HubCanvases`,
  `DebugHubPanel.{Chips,Chrome,Inline,Keys,Palette,Pins,Sheet,Tooltip}`, và phần sửa trong `DebugHubPanel{,.Layout,.Rows}`,
  `DebugHubRow`, `DebugHubToast`, `DebugHubIcon`, `FloatingBubble`, `LogView`, `DebugHub`, `Sending`.
- **API của panel:** trang (logic) gọi ~114 thành viên của `DebugHubPanel` ở bus-go; bản UITK có 34, **thiếu ~80**
  (`AddSection`, `AddStepper`, `AddArgsAction`, `AddChipRow`, `AddSegments`, `AttachPin*`, `ArmOrRun`, `OpenPalette`,
  `ApplySheet`, `SetDetent`, `Engage`, `FocusRow`, `MoveFocus`, `TickLive`, `ShowReport`, `SetResultAnchor`…). Đây là
  hợp đồng chính giữa phần mang sang và phần viết lại.
- **Chỗ hai bên cùng sửa** (merge tay): `DebugHub.cs` (UITK +71 / bus-go +265), `DebugRegistry` (+15 / +199),
  `DebugNode` (+13 / +46), `NodeRenderer` (+11 / +86), `CommandsPage` (+2 / +441), `LogView`, `FloatingBubble`,
  `DebugHubToast`, `DebugHubIcon`, `DebugHubPanel*`, `TestPanel`, README, CHANGELOG. Lớp model gần như UITK không đụng.

### 1.2 Người dùng API bên ngoài package (hợp đồng phải giữ)

- bus-go: `com.ikit.cheat` (`DebugHubCheatBackend`), `CreativeCapture`, `RemoteLevelPack` — `Add`, `AddValue`, `Execute`,
  `Visible`, `Remove`.
- ig-harvest-jam: `GameplayCheats`, `PrepareCheats`, `GameCanvases`, `HomeUiRouter`, `MouseCursor`, `PlayTestHarness` —
  `Add`, `AddValue`, `AddFolder`, `Execute`, `Node.Value/Text/Section/Table`, `.HidesHub()`, `.Confirms()`.
- Cả hai: prefab `DebugHub.prefab` trong scene đầu (GUID, tên field serialize của `DebugHub` phải giữ: `password` →
  `passwordHash`, `autoUnlock`, `reporter`, `messenger`, `triggers`, `entry`, `panel`, `commands`).

## 2. Mục tiêu và định nghĩa xong

Một nhánh `main` duy nhất trên origin, lớp UI là UI Toolkit, **có đủ hành vi của `feat/hub-ux-4`** (UX của bus-go là
đích) **và giữ được những gì chỉ UITK có** (widget, vá row, Theme Override). Xong khi:

1. Mọi mục ở **bảng tương đương tính năng** (mục 6) có dấu "đạt" kèm bằng chứng (test / ảnh / ghi chú máy thật).
2. Bộ test là **hợp của hai bộ** (~767 + ~527, trừ trùng): mỗi test của hai nhánh nằm trong bảng ánh xạ (mục 7.2) với
   một trong: giữ nguyên / sửa helper / viết lại / bỏ kèm lý do. Không test nào biến mất không ghi.
3. Cả bus-go và ig-harvest-jam mở lên không lỗi, scene không mất reference, cheat của game chạy, build Android có và
   không có `DEBUG_HUB_DISABLE` đều đúng.
4. Checklist máy thật (mục 7.7) đạt trên ít nhất 1 Android + 1 iOS.

**Không** nằm trong đợt này: thiết kế lại UX (tab bar 4 khu của `redesign`, đổi luật row…). Đổi lớp vẽ và đổi UX cùng
lúc thì không biết lỗi do đâu; UX mới làm thành spec riêng sau khi gộp xong.

## 3. Quyết định cần chốt trước khi làm

| # | Câu hỏi | Đề xuất |
|---|---|---|
| D1 | Nền của nhánh mới | **Chốt (user): UITK `main` 28eaa51** — bản đã dựng xong; refactor / tối ưu theo thay đổi của bus-go. Lấy gì từ `redesign` là bước **đánh giá ở cổng P1**: ứng viên P1 (token USS tách theo vùng, `Palette` đọc theme) và P7 (font hệ điều hành); mặc định **không** lấy P3 tab bar 4 khu, P8 "Vừa chạy", toast "Log ›", P4 footer — trùng / ngược UX bus-go (2 tab Lệnh/Log, Gần đây, dòng kết quả không bấm được). |
| D2 | UX đích | UX hiện tại của `feat/hub-ux-4` (README bus-go là spec hành vi). Chỉ đổi lớp vẽ. |
| D3 | Giữ widget + vá row của UITK | Giữ. Row kiểu mới của bus-go (stepper, ô đối số + ▶, nút chọn, preset, ghim) phải vá được hoặc khai rõ là "dựng lại". |
| D4 | Version | **5.0.0** (cả hai bên đã dùng "4.0.0"). |
| D5 | Sao lưu trước khi làm | **Đã làm (user đồng ý 2026-12-02):** origin có `archive/uitk-main` = 28eaa51, `archive/uitk-redesign` = eafe709, `archive/ugui-hub-ux-4` = đầu `feat/hub-ux-4` (26730a2 + commit plan này). Không đụng `origin/main` tới cuối. |
| D6 | Đóng băng nhánh uGUI | Từ giờ `feat/hub-ux-4` chỉ nhận hotfix; hotfix nào cũng ghi vào mục 8 để port sang. |
| D7 | Nơi làm | Nhánh `uitk-mainline` trong submodule ở bus-go worktree-1, kiểm bằng editor bus-go (MCP / CLI); cuối đợt kiểm thêm ig-harvest-jam. |
| D8 | Phần dở ở ig-harvest-jam | Working tree `redesign` ở đó có sửa chưa commit (plan/report P*, xoá ảnh). Không đụng; nhờ user commit hoặc bỏ trước bước D5. |

## 4. Nguyên tắc làm

- **Một biến mỗi lần:** mỗi phase đổi một vùng; cuối phase compile sạch, cả bộ test xanh (trừ danh sách "chờ phase N"
  ghi trong mục 7.2), một commit (hoặc vài commit nhỏ) có thông điệp nói phase.
- **Hợp đồng trước, vẽ sau:** phase 3 thêm đủ chữ ký API của panel trên UITK trước (dù có cái tạm `throw
  NotImplementedException` / no-op ghi rõ), để phần logic mang sang compile được; rồi lấp từng nhóm.
- **Không tự chế UX:** chỗ nào UITK không làm được y hệt uGUI (vd. hover trên cảm ứng, chuột phải) thì ghi vào mục 8 và
  hỏi, không tự đổi hành vi.
- **Test là spec:** test của bus-go mô tả hành vi; port test trước hoặc cùng lúc với code của nó. Test chỉ đọc UI
  (tìm row, nhãn, bấm) đi qua `TestPanel` — đổi helper một chỗ thay vì sửa trăm test.
- **Bẫy UITK đã biết** (từ đợt port 10/2026, ghi trong memory ig-harvest-jam): EditMode có panel thật nhưng chữ không vẽ
  ra RenderTexture → chụp ở Play mode; Play mode không chạy frame khi Editor mất focus (`runInBackground` tạm bật);
  pointer capture chỉ element giữ nhận sự kiện (móc qua `PointerCaptureEvent`); PointerMove-đã-bấm tới trước
  PointerDown với InputSystemUIInputModule → xoá trạng thái "đang bấm" ở mọi cú nhả; `UIDocument.OnDisable` vứt
  `rootVisualElement`; không tạo VisualElement trong constructor / field initializer của MonoBehaviour; Linear color space
  trộn alpha tuyến tính → nền mờ dùng màu đặc trộn sẵn; không `:hover` cho cảm ứng.

## 5. Các phase

Kích thước: S ≈ một phiên ngắn, M ≈ một phiên, L ≈ 2–3 phiên.

### P0 — An toàn và mốc so sánh (S, trước mọi sửa code)

1. ~~D5 (push nhánh lưu trữ)~~ đã làm 2026-12-02 (xem mục 3). Tag local `ugui-final` = 26730a2.
2. **Ảnh mốc uGUI**: viết driver chụp trong Play mode ở bus-go (uGUI, `feat/hub-ux-4`) cho mọi trạng thái ở mục 7.3, lưu
   `Documentation~/reports/uitk-mainline/before/`. Đây là "đáp án" để so sau khi port.
3. **Danh sách test hai bên**: xuất tên mọi test của `feat/hub-ux-4` và `harvest/main` (theo lớp, theo tên) vào
   `Documentation~/reports/uitk-mainline/tests.csv` — cột: tên, nhánh gốc, trạng thái ánh xạ (mục 7.2).
4. **Danh sách API công khai** của hai bên (reflection: public type/member của assembly `Hlight.Debug.Hub`) → `api.txt`;
   phần hợp là hợp đồng của 5.0.0.

### P1 — Dựng nhánh nền (S)

1. `git switch -c uitk-mainline harvest/main`.
2. Đánh giá P1 của `redesign` (8ef8e4a: token USS, `Palette` đọc theme) và P7 (ffd1de7: font hệ điều hành): diff, ước
   xung đột, đề xuất lấy / không cho user ở cổng P1. Lấy thì cherry-pick, giải xung đột tại chỗ; **không** lấy P2–P6, P8.
3. Gộp 5 commit của `origin/main` (`dc1be1d..c8f6836`): `3.1.1` (rung khi sai password), logcat / nguồn cài trên thread
   nền (logic, lấy nguyên); font hệ thống cho TMP (`cc22490`, uGUI — so với P7, giữ một cách cho UITK); ô FPS (`ddca12b`,
   uGUI — để P3f viết lại).
4. Cổng: compile, bộ test UITK xanh, Play mode mở được hub ở bus-go (scene `Boostrap`) — prefab, password, bubble.

### P2 — Mang lớp logic sang (M)

1. Lấy nguyên từ `feat/hub-ux-4` các file logic mà UITK không sửa (danh sách 1.1) — `git checkout ugui-final -- <file>`.
2. Merge 3 bên (base `dc1be1d`) các file logic cả hai cùng sửa: `DebugRegistry`, `DebugNode`, `DebugNodeExtensions`,
   `NodeRenderer` (phần chọn loại row — giữ cả loại widget của UITK lẫn loại inline của bus-go), `CommandsPage`,
   `BuiltinCommands`, `HelpPage`, `ParamsPage`, `DebugHub.cs` (phần không vẽ: mở khoá, password hash, `DEBUG_HUB_DISABLE`,
   `HubStore`, ghim, bàn phím wiring — phần UI để P3).
3. Thêm vào `DebugHubPanel` (UITK) **toàn bộ chữ ký** ~80 thành viên còn thiếu; cái chưa làm thì no-op /
   `NotImplementedException` có ghi `// P3x`. Mục tiêu: cả package compile.
4. Port test logic (Model / Access / Logs / Pins / Recents / PaletteSearch / HubStore / Registry / LastArgs / NumberStep…)
   — chạy được không cần UI.
5. `HubStore`: thêm vào danh sách chuyển key cũ những key **chỉ UITK có** (đọc từ code UITK), để máy đang chạy bản UITK
   lên 5.0.0 không mất cài đặt.
6. Cổng: compile; test logic xanh; test UI bus-go được đánh dấu "chờ P3x" trong `tests.csv`, không xoá.

### P3 — Viết lại lớp UI trên UI Toolkit (L, chia nhỏ; mỗi mục một cổng riêng)

Thứ tự theo phụ thuộc. Mỗi mục: port test của nó → làm → test xanh → ảnh so với mốc → commit.

| # | Vùng | Gồm | Ghi chú rủi ro |
|---|---|---|---|
| P3a | Khung row | mô tả một dòng + tooltip (Gọn), hover chỉ ở Gọn, thụt bậc (`RowIndent`), loé khi chạy (`FlashOverlay`), lên cò `.Confirms()` (`Arming`), dòng ghim chết, `WithoutRowActions` | row phải vá được (D3); hover UITK bằng `PointerEnter/Leave` có điều kiện mật độ |
| P3b | Row nhập tại chỗ | stepper −/+ (giữ lặp, Shift ×10, cuộn chuột, kéo ngang), ô đối số + ▶, nút chọn (`Segments`), hàng preset (`ChipStrip`), xuống dòng khi hẹp | gesture kéo ngang vs `MouseDragScroll` (class `hub-drag`); `TextField` + bàn phím ảo |
| P3c | Trang Lệnh | nhóm thu gọn một-nhóm-mở, Hệ thống, khối Nâng cao, Gần đây, Đã ghim, sao, tóm tắt nhóm, lưới 2 cột ở Gọn, giữ chỗ cuộn khi mở/thu | phần logic đã sang ở P2; ở đây là `AddSection`, `OpenSection`… |
| P3d | Khung panel | ngăn kéo Nửa/Toàn, 4 cạnh, Đổi phía, tay nắm kéo/bấm, header 2 tab Lệnh/Log, `…` (HubMenu), Công cụ dev, mật độ Gọn/Thoáng, cỡ chữ + sàn chữ (`HubScale` → `PanelSettings.scale`/ref resolution), safe area | thay `CanvasScaler` bằng `PanelSettings`; thứ tự vẽ so với Canvas của game (`sortingOrder`) |
| P3e | Ghim | biểu tượng ghim cuối row, giữ row / chuột phải → `PinMenu`, kéo tay nắm xếp lại, bộ ghim (chip), **dock** trên màn game (cột chip, thu gọn, mờ khi rảnh, chip sống 4 Hz) | dock là lớp riêng trong `HubDocument` (không UIDocument thứ hai); chuột phải trên UITK; GC của chip sống |
| P3f | Lớp phủ | bảng lệnh (overlay, tìm mờ, Enter/Shift+Enter/Tab), dòng kết quả cạnh bong bóng (`SetResultAnchor`), ô FPS, ô log nổi, ảnh chụp báo lỗi (ẩn lớp của hub một frame thay `HubCanvases`), ô password | toast/bảng lệnh trên cùng; ảnh chụp: ẩn `rootVisualElement` của hub một frame |
| P3g | Bàn phím | `HubKeyboard` (`` ` ``/F1, Ctrl/Cmd+K, `/`, Alt+1–9, Esc theo tầng, ↑↓ dòng chọn + viền, Enter/Space, ←→, P, Alt+↑↓), Engage/Disengage ở Nửa màn, bỏ qua khi đang gõ ô của game | focus của UITK khác EventSystem selection; ô của game uGUI lẫn UITK |
| P3h | Trang Log + trang mới | chip Báo lỗi, chip Unity, Gộp, Thông tin máy (`DeviceInfo.Page`), trang menu ghim | |
| P3i | Bong bóng | ô đếm 3 loại, `momentum`, dính mép, kéo vào X, ẩn/hiện nhớ qua phiên | UITK đã có bubble; ghép luật bus-go |

Cổng chung của P3: test của vùng xanh; ảnh của vùng khớp mốc theo checklist so ảnh (mục 7.3); không có `NotImplemented`
nào của vùng còn lại. **Đạt 2026-12-03** (xem mục 10 "Cổng chung P3").

### P4 — Hoà giải tính năng chỉ UITK có (M)

1. Widget trong cây Lệnh mới (nhóm, Nâng cao, ghim): `AddWidget` ghim được không? (đề xuất: ghim được như ô đọc; quyết
   ở bước này, ghi mục 8).
2. Vá row cho các loại row mới (P3a–b); trang Live bỏ nhịp khi lên cò / giữ −/+ (luật bus-go) **và** khi đang gõ / giữ
   pointer (luật UITK) — hợp hai luật.
3. Theme Override: mọi màu mới của bus-go (dock, chip, ghim, viền chọn, lên cò đỏ…) thành biến `--hub-*`.

### P5 — Tài liệu và version (S)

README: lấy README bus-go làm khung (spec hành vi), thêm "Mở rộng UI" và "Đổi style từ project" của UITK, sửa mọi chỗ
nói uGUI (prefab, CanvasScaler, TMP). CHANGELOG **5.0.0** gộp: breaking của cả hai nhánh + mục "chuyển từ 4.0.0 uGUI" và
"chuyển từ 4.0.0 UITK". `package.json` 5.0.0, mô tả "(UI Toolkit)", dependency `com.unity.modules.uielements`.

### P6 — Đưa vào project (M)

1. bus-go: cập nhật submodule, mở scene đầu (không missing script, password đã hash), `com.ikit.cheat` +
   `DebugHubCheatBackendTests` xanh, cheat của game chạy, `Theme Override` nếu cần.
2. ig-harvest-jam: như trên; cheat dùng `Node.Section/Table`, widget.
3. Build Android (Development) mỗi project: một bản thường, một bản `DEBUG_HUB_DISABLE`.
4. Sau khi user duyệt: push `uitk-mainline` → PR / fast-forward `origin/main`; cập nhật con trỏ submodule ở hai project.

Trạng thái 2026-12-07 (mục 10 "P6"): (1) bus-go đạt trong editor (scene, test cheat, cheat thật qua hub ở Play mode; còn `CreativeCapture` — mục 8);
(2) ig-harvest-jam mới đọc code + test consumer compile, chưa mở editor; (3) thay bằng `CompilePlayerScripts` (user quyết): Android thường / `DEBUG_HUB_DISABLE`
0 lỗi, iOS đỏ do code game; build thật chờ; (4) chờ user.

## 6. Bảng tương đương tính năng (spec hành vi = README bus-go)

Mỗi dòng cần bằng chứng: **T** test, **Ả** ảnh so mốc, **M** máy thật. Điền cột "Đạt" khi làm.

| # | Tính năng | Nguồn | Bằng chứng | Đạt |
|---|---|---|---|---|
| F1 | Mở khoá password (hash), cờ ký theo máy + version, tự mở khoá mạng công ty, nguồn cài nội bộ | bus-go | T, M | đạt T (P6): T `HubAccessTests` (13: cờ ký theo máy + version, lên version khoá lại, cờ chép / cờ cũ / đoán không mở, nguồn cài nội bộ `AppTester` / Editor, hash PBKDF2 có salt + vector RFC), `AutoUnlockTests` (3), `NetworkUnlockTests` (4, gồm password chữ cũ vẫn khớp rồi đổi sang hash), `BuildProcessorTests.Enabled_TurnsTheLegacyPasswordIntoAHash` (build đổi chữ → hash trên bản copy scene); Boostrap (P6): override `password` chữ của bản cũ còn trong scene (chưa có hash) — build tự đổi, P6 không lưu scene; Play mode Boostrap máy dev tự mở khoá qua mạng công ty. Ô password + bàn phím ảo (vá sau P6): Xong thử mở khoá, mỗi lần hiện ô trống, chữ không nền chọn — T `SoftKeyboardTests.Password*`, Ả 19 chụp lại. **Chưa:** M (7.7: mở khoá lại khi lên version trên máy thật, ô password + bàn phím ảo) |
| F2 | `DEBUG_HUB_DISABLE` gỡ hub khỏi build | bus-go | T, build | đạt T + compile player (P6, thay build thật theo quyết định của user): T `BuildProcessorTests` (4 + 1 chỉ chạy khi nền tảng là iOS: `Process(scene, disabled: true)` gỡ mọi DebugHub — cả hub lồng / tắt — giữ object game; Play trong Editor (report null) không đụng scene; `NSLocalNetworkUsageDescription` chỉ cho iOS có hub). `PlayerBuildInterface.CompilePlayerScripts` Android Development: thường 183 assembly 0 lỗi (686 s), `extraScriptingDefines = DEBUG_HUB_DISABLE` 183 assembly 0 lỗi (324 s) — `HubBuild.get_Disabled` trong `Hlight.Debug.Hub.dll` của bản này là `ldc.i4.1; ret` (define tới được package). iOS (a): **đỏ vì code game** `Assets/GameFlow/RateUs/Scripts/InAppReviewHelper.cs(39,36)` `UnityEngine.iOS.Device.RequestReview` không còn trong Unity 6 — không phải package; package soát bằng Roslyn với define iOS (thường + `DEBUG_HUB_DISABLE`, cả assembly Editor với `UNITY_IOS` + `UnityEditor.iOS.Extensions.Xcode`): 0 lỗi; `LocalNetworkUsage.AddKey` biên dịch với `UNITY_IOS` chạy trên Info.plist tạm: thêm khoá, giữ lời game đã khai. **Chưa:** build thật (APK / Xcode) và kiểm scene trong bản build, không request mạng trên máy (7.7) |
| F3 | `HubStore` một key JSON, chuyển key cũ (cả key của bản UITK) | bus-go | T | đạt T (P6): T `HubStoreTests` (5: kiểu như PlayerPrefs, mọi thứ dưới một key `DebugHub.State`, key cũ bus-go chuyển + xoá, **key của UITK 4.0.0** `EntryVisible` / `BubbleEdge` / `RepeatButton` / `Watches` / `CommandCategoryFavorites` / `LastCommand` chuyển + xoá, state hỏng thì bắt đầu rỗng), `RecentsTests.LegacyLastCommand_SeedsTheFirstEntry_ThenIsDeleted`, `LockedDeviceTests` (máy khoá chỉ đọc `DebugHub.Unlock`) |
| F4 | Node API + hàm nối (`Stays`, `HidesHub`, `Confirms`, `Reports/Silent`, `Defaults`, `Range/Step`, `Priority`, `Presets/Preset`, `Shows`, `Advanced`, `OffPage`), `GroupSummary`, `PinSet` | bus-go | T || đạt T (P6): T `DebugNodeTests`, `DebugRegistryTests` (22), `CheatApiTests` (19: `.Presets()` / `.Shows()` / `GroupSummary` / `.Advanced()` / `PinSet`), `RecentsTests`, `InlineRowsTests` (`Range/Step`, `Defaults`), `ConsumerApiTests` (7, P6: đúng lời gọi của code game bus-go + ig-harvest-jam — `Stays`, `HidesHub`, `Confirms`, `Priority`, `Label`, `Declared`, `Options`, tham số `live:` / `name`, owner bị huỷ thì lệnh rụng) |
| F5 | Widget bậc 0–3, `Register<T>`, `AddWidget`, vá row tại chỗ | UITK | T | đạt T (P4): T `WidgetTests`, `WidgetCatalogTests`, `WidgetRegistryTests`, `LivePatchTests` (UITK, giữ), `WidgetCommandsTests` (5: nhóm thu gọn / Nâng cao, ghim + Đã ghim, chip dock, bảng lệnh, lưới 2 cột), `LiveRowsTests` (5: trang Live 23 row đủ loại vá tại chỗ không tạo / gỡ element; bỏ nhịp theo từng điều kiện của hai luật). GC nhịp Live: trang Live 23 row: 18,1 → 2,6 (P4) → **1,45 KB/nhịp** (vá sau P6, đạt ≤ 2 KB; phần code hub 1,79 KB, còn lại là sửa bộ đo dựng lười chữ demo) khi mọi row đổi dữ liệu mỗi nhịp, **0,73 KB/nhịp** khi dữ liệu đứng yên; 400/400 nhịp là lượt vá (mục 8 P4) |
| F6 | `NodeRenderer`: mọi loại row ở bảng README (switch, nút chọn ≤4, stepper, ô đối số + ▶, hàng chọn tham số cuối, nav, Inline folder, Text) | cả hai | T, Ả | đạt (P3b): T `InlineRowsTests`, `NodeRendererTests`, `CheatApiTests`; Ả 02a–02d |
| F7 | Trang Lệnh: ô tìm → bảng lệnh, Đã ghim, Gần đây (3), nhóm thu gọn một-mở, Hệ thống cuối, Nâng cao, sao, priority, lưới 2 cột Gọn | bus-go | T, Ả | đạt phần P3c: T `CommandSectionsTests`, `CommandsFlowTests`, `BuiltinGroupTests`, `CheatApiTests` (GroupSummary / Advanced), `DensityTests` (lưới), `RegistryLintTests`; Ả 01a–01e, 04, 05b, 06. Ô tìm → bảng lệnh: xong ở P3f (T `DebugHubPanelTests.CommandPage_SearchBarOpensPalette_UnderTheTabs`); chip / ghim của Đã ghim (P3e). Lưới 2 cột hiện trên ảnh dọc Gọn: xong ở P3d (Ả 01b) |
| F8 | Gần đây: luật ghi, ẩn lệnh chưa đăng ký, chuyển `LastCommand` cũ | bus-go | T | đạt (P3c): T `RecentsTests` (12), Ả 04, kịch bản 7.4 chạy lại từ Gần đây |
| F9 | Ghim: biểu tượng, menu giữ/chuột phải, xếp lại, bộ ghim, copy/dán, ghim chết | bus-go | T, Ả, M | đạt T + Ả (P3e): T `PinRowsTests` (18, gồm giữ row / chuột phải / kéo tay nắm bằng sự kiện pointer), `CheatApiTests.PinSets_*`, `SheetTests.CopyPins_*` / `PastePins_*`, `RowChromeTests.DeadPin_*`; Ả 01b, 02b, 03a, 03b; kịch bản 7.4 Play mode (giữ row 0,45 s, chuột phải ở Gọn, kéo tay nắm). Shift+Enter ở bảng lệnh là P3f, `P` / Alt+↑↓ xong ở P3g (T `HubKeyboardTests.P_*` / `AltArrows_*`, 7.4); M chờ 7.7 (chuột phải thật, giữ bằng ngón) |
| F10 | Dock ghim: cột chip cạnh bong bóng, thu gọn, mờ khi rảnh 90%, chip sống, `.Confirms()` hai lần, Alt+N | bus-go | T, Ả, M | đạt T + Ả (P3e): T `PinDockTests` (23); Ả 15a–15d; kịch bản 7.4 Play mode (thu / mở bằng chạm header, lên cò hai lần trên chip, tự gỡ sau 2,5 s, mờ 0,9 sau 3 s, chạm lúc mờ ăn ngay), GC nhịp 4 Hz ~110 B / 7 chip. Alt+N xong ở P3g (T `HubKeyboardTests.AltDigit_RunsPinN`, 7.4: Alt+1 lúc panel đóng chạy ghim 1); M chờ 7.7 |
| F11 | Bảng lệnh: tìm mờ bỏ dấu, tham số sau tên, phím Enter/Shift+Enter/Tab/↑↓/Esc, chạm = Enter | bus-go | T, Ả | đạt T + Ả (P3f): T `CommandPaletteTests` (14: Enter mọi loại dòng, lên cò, Shift+Enter ghim, Tab, ↑↓, lệnh hub, phím trong ô gõ, chạm dòng / nền, pool), `PaletteSearchTests`, `SheetTests.Palette*`; Ả 07a–07e; kịch bản 7.4 Play mode (gõ + Enter chạy, Shift+Enter ghim / bỏ ghim, lên cò hai lần, hết hạn 2,5 s, Esc). Ctrl/Cmd+K, `/` (phím toàn cục) xong ở P3g (T `HubKeyboardTests.CtrlKAndSlash_*`, 7.4); bàn phím ảo: nút Xong = Enter (vá sau P6, T `SoftKeyboardTests.PaletteInput_*` + kịch bản Play mode giả trạng thái bàn phím); M chờ 7.7 |
| F12 | Bàn phím toàn cục + trong panel, Engage/Disengage, bỏ qua ô của game (uGUI, TMP, UITK) | bus-go | T | đạt T (P3g): T `HubKeyboardTests` (23: 17 port + 6 mới — phím toàn cục, Esc theo tầng, ↑↓ / Enter / Space / ←→ / P / Alt+↑↓, lặp khi giữ, ô hub Esc / ↑↓ / Enter, Engage / Disengage, dò ô UITK của game, chặn đọc phím hai lần), `RowChromeTests.MoreButton_*` (dòng chọn hiện `…`); kịch bản 7.4 Play mode Boostrap (HubKeyboard thật, nguồn phím giả); ảnh `after/p3g-vien-dong-chon-{gon,thoang}.jpg`. Phím thật qua Input System / bàn phím cứng: user kiểm tay (mục 8) |
| F13 | Ngăn kéo Nửa/Toàn, cạnh theo hướng, Đổi phía nhớ theo hướng, tay nắm, Esc hạ nấc | bus-go | T, Ả, M | đạt T + Ả (P3d): T `SheetTests` (27, gồm kéo / bấm tay nắm bằng pointer thật, `Back` hạ nấc), Ả 12 (16 ảnh dọc / ngang × Gọn / Thoáng × Đổi phía), kịch bản 7.4 Play mode; phím Esc xong ở P3g (T `HubKeyboardTests.Escape_*`, 7.4); M chờ 7.7 |
| F14 | Mật độ Gọn/Thoáng (tự đoán, máy ảo), cỡ chữ A−/A+, sàn 15 px theo Game view / Simulator | bus-go | T, Ả | đạt (P3d): T `DensityTests`, `HubScaleTests`, `HubDocumentTests.UiScale_*`, `HubTabsTests.Menu_DensityChoice_*`; Ả 01a / 01b / 08 Gọn (lưới 2 cột ở dọc 1080), kịch bản 7.4 (Gọn ↔ Thoáng, A+ / A−: scale PanelSettings và cỡ chữ trên màn đổi đúng công thức). Ảnh ngang to hơn mốc do sàn chữ đo cửa sổ Simulator (mục 8) |
| F15 | Header 2 tab Lệnh/Log + badge, `…` theo nhóm, Công cụ dev, Trợ giúp (gợi ý trigger) | bus-go | T, Ả | đạt (P3d): T `HubTabsTests` (8), `LogBadgeTests.LogTabBadge_*`, `DebugHubPanelTests.TabRoot_*` / `CommandPage_SearchBarSitsUnderTheTabs`, `SheetTests.Menu_*`, `BrowsePageTests.Tabs_*`, `HelpPageTests`; Ả 01a, 08a–08b, 09, 11a–11c. Ô tìm → bảng lệnh là P3f |
| F16 | Dòng kết quả: luật hiện (Lỗi/Tất cả), cạnh bong bóng phía ngược dock, không chặn chạm, `LogText.Inert` | bus-go | T, Ả | đạt (P3f): T `ResultLineTests` (17), `CommandsFlowTests.Result_*`, `SheetTests.ResultLine_*`, `HubDocumentTests.Toast_*`; Ả 16a–16c; kịch bản 7.4 (bong bóng nửa dưới / trên: dòng ở phía ngược dock, không đè dock / bong bóng; trên mép ngăn Nửa neo Dưới). Không bấm được (quyết định sau P2) |
| F17 | Trang Log: ảo hoá, chip Log/Cảnh báo/Lỗi/Gộp/Unity/Báo lỗi, tìm, chi tiết + Trước/Sau/Copy, Xoá, logcat, os_log | cả hai | T, Ả, M | đạt T + Ả (P3h): T `LogViewTests` (23, gồm chip Báo lỗi, Bỏ lọc khi còn vạch lệnh), `LogDetailPageTests`, `LogModelTests`, `LogBadgeTests`, `SendingTests.MessageFromLogPage_*`; Ả 13a–13f, 14a–14c (+ `after/p3h-chip-bao-loi-{thoang,gon}.jpg`); kịch bản 7.4 Play mode (chạm chip Lỗi tắt / bật, tìm, Bỏ lọc, chi tiết Trước / Sau / Copy, Báo lỗi tới form, Xoá + chạm dòng đầu hiện lại). logcat / os_log: logic P2 (T `LogcatTests`, `OsLogTests`), M chờ 7.7 |
| F18 | Bong bóng: ô đếm 3 loại, momentum, dính mép, kéo vào X, nhớ ẩn/hiện | cả hai | T, Ả, M | đạt T + Ả (P3i): T `FloatingBubbleTests` (9: chiếu đà, vận tốc 0 khi dừng tay, kéo vào X — cả bằng sự kiện pointer + nhớ `EntryVisible` = 0, mất / huỷ pointer, tắt giữa lúc bấm / kéo), `LogBadgeTests.Entry_*` / `HubUpdate_*`, `NetworkUnlockTests` (nhớ hiện); Ả 20a–20b, 15a–16c (chỗ bong bóng khớp mốc); kịch bản 7.4 Play mode (kéo chậm ở lại mép, hất sang mép kia, hất lên kẹp đỉnh; kéo vào X ẩn → `` ` `` hiện + mở → vào lại Play vẫn ẩn / vẫn hiện). M chờ 7.7 (cảm giác kéo bằng ngón) |
| F19 | Ô FPS, ô log nổi | bus-go | T, Ả | đạt (P3f): T `FpsOverlayTests` (18 case), `BuiltinGroupTests.LogOverlay_*`; Ả 17, 18a, 18b; GC ô FPS 0 B / 100 nhịp (Play mode) |
| F20 | Báo lỗi / message: form `Fields()`, `SendFlow`, `DeviceInfo`, ảnh chụp không có hub | bus-go | T, Ả (ảnh chụp) | phần ảnh chụp đạt (P3f): T `SendingTests.HubCanvases_*`; Ả `after/p3f-anh-chup-bao-loi.jpg` (panel + dòng kết quả + dock + ô FPS / log đang hiện lúc chụp: ảnh chỉ có màn game). Form / SendFlow: T `SendFlowTests`, `SendingTests` (P2); chip Báo lỗi ở trang Log xong ở P3h (T `LogViewTests.ReportChip_*`, 7.4: chạm chip → form `hub.report`, ‹ về log, không gửi thật) |
| F21 | Thông tin máy, bộ nhớ, `mem.gc`, `mem.unload` | bus-go | T | đạt T (P3h): T `AdvancedPageTests.DeviceInfo_ShowsGroups_AndCopiesAll`, `BuiltinGroupTests.Memory_ReadsASummary_AndGcReports`, `SendingTests.Report_CarriesDeviceInfo_*`; Ả 10a–10b (trang dựng bằng `AddCopyRow`: nhóm App / Máy / Đồ hoạ / Màn hình / Bộ nhớ, Copy tất cả) |
| F22 | Advanced: Objects, Duyệt, address, member, theo dõi | cả hai | T | đạt T (P6, test có từ P2–P3): T `ObjectsPageTests` (13), `BrowsePageTests` (16), `AddressTests` (34), `ReflectTests` (29), `WatchesTests` (7), `AdvancedPageTests`; Ả 09 (trang Nâng cao). Đổi tên Ghim → Theo dõi ở đây: CHANGELOG 5.0.0 |
| F23 | SDK rows (MAX, AdMob, Proxima), `time.*`, `prefs.*`, `view.*` | bus-go | T | |
| F24 | Font: chữ tiếng Việt đủ dấu, không sinh glyph vào asset game | cả hai | T, M | |
| F25 | Theme Override đổi được mọi màu | UITK (+P1 redesign) | T | đạt T (P4): T `HubDocumentTests.ThemeOverride_*` (accent / cỡ row, rich text), `WidgetCatalogTests.Status_WarnColor_*`, `ThemeTokensTests` (2: `--hub-armed`, `--hub-focus`, `--hub-pin-idle`, `--hub-result`, `--hub-dock-chip`, `--hub-raised`); quét USS + C# không còn màu literal ngoài Tokens.uss (mục 8 P4) |
| F26 | `RegistryLint` (Editor) | bus-go | T | đạt T (P6): T `RegistryLintTests` (5: nhóm > 12 row cảnh báo một lần, row Nâng cao không tính, nhãn dài, anh em chỉ khác số → gợi ý `.Presets()`, hai anh em đánh số thì thôi), chạy trong bộ 903 + P6 |
| F27 | Chưa mở khoá: không dựng UI, không đọc gì của ngăn kéo / ghim / bàn phím | cả hai | T, profiler | đạt T (P4): T `LockedDeviceTests.Locked_*` (Awake thật + Update + `Visible` / `RunPin` / ô FPS / ô log khi state còn mồi của phiên cũ: gốc UIDocument rỗng, không bàn phím / dock / mật độ / ghim / ghi log, HubStore chỉ đọc `DebugHub.Unlock`), `HubDocumentTests.LockedHiddenHub_*`, `HubKeyboardTests.Locked_IgnoresEveryKey`; Play mode Boostrap chưa mở khoá: đạt (2026-12-07): xoá cờ mở khoá, dựng `DebugHub` mới từ prefab với tự mở khoá tắt (máy dev nằm trong mạng công ty nên hub gốc tự mở khoá) — sau ~6000 frame: gốc UIDocument 0 con, không bàn phím / dock / mật độ / ghim, HubStore chỉ đọc `DebugHub.Unlock` (1 lần), không exception của hub (chỉ có lỗi "chưa điền password" — prefab trần không có password, hub thật được game điền). Profiler máy thật: chờ 7.7 |

## 7. Kiểm chứng (validate / verify)

### 7.1 Hợp đồng API (tự động)

- `api.txt` của 5.0.0 ⊇ hợp của hai bản 4.0.0 (trừ cái bỏ có chủ đích, ghi CHANGELOG). Kiểm bằng script reflection so
  danh sách.
- Test "consumer compile": một file test gọi mọi API công khai mà code game ở mục 1.2 dùng — vỡ là biết ngay.

### 7.2 Bảng ánh xạ test

`tests.csv`: mọi test của hai nhánh → `giữ` / `helper` (chỉ đổi `TestPanel`) / `viết lại` (assert hành vi giữ nguyên,
cách đọc UI đổi) / `bỏ` (kèm lý do: vd. kiểm `RectTransform` của uGUI) / `chờ P3x`. Cuối P6 không còn `chờ`. Số test sau
gộp ≥ số test bus-go.

### 7.3 So ảnh với mốc uGUI

Chụp cùng một bộ trạng thái ở P0 (uGUI) và sau từng vùng P3 (UITK), ghép hai cột trong
`reports/uitk-mainline/compare/`. Trạng thái (cả Gọn và Thoáng nếu khác nhau): gốc Lệnh (nhóm thu / một nhóm mở / Hệ thống
+ Nâng cao mở), row inline hẹp và rộng, Đã ghim + bộ ghim, Gần đây, trang thư mục, kết quả tìm, bảng lệnh (trống / có chữ /
có tham số / lên cò), `…`, Công cụ dev, Thông tin máy, Trợ giúp, ngăn kéo Nửa/Toàn × dọc/ngang × Đổi phía, tab Log
(có lọc / rỗng / "N log mới"), chi tiết log, dock (mở / thu / mờ), dòng kết quả (bong bóng nửa trên / dưới / ẩn), ô FPS,
ô log nổi, ô password, bong bóng (0 / 99+). Không đòi khớp pixel; đòi đúng **bố cục, chữ, trạng thái, màu nghĩa** — mỗi
cặp ảnh có một dòng "đạt / lệch: …".

### 7.4 Kịch bản tương tác (Play mode)

Driver chạy trong Play mode (MCP `script-execute` / CLI eval), gửi sự kiện UITK đúng element đang giữ capture: giữ −/+
lặp; kéo ngang stepper; giữ row mở menu ghim; kéo tay nắm ghim; kéo tay nắm ngăn kéo; lên cò hai lần (row, chip dock,
bảng lệnh); gõ trong bảng lệnh + Enter; bàn phím ↑↓ Enter Esc; kéo bong bóng vào X. Mỗi kịch bản kiểm trạng thái sau
(model + element), không chỉ "không ném".

### 7.5 Hiệu năng

Bật lại bộ đo `hub.bench.*` (chỉ `isDebugBuild`) trong lúc làm, gỡ trước P5. Ngân sách so với uGUI ở cùng máy:
dựng trang Lệnh có một nhóm 12 row, trang member 55 row, cuộn log 5000 dòng, chip dock sống 4 Hz, trang Live 20 row. Mục
tiêu: thời gian không tệ hơn 20%, GC mỗi nhịp Live / chip ≤ 2 KB. Đo trên Development Build Android.

### 7.6 Máy chưa mở khoá và bản store

- Test: chưa mở khoá thì không có `VisualElement` nào của hub ngoài gốc rỗng, không `PanelSettings` thứ hai, không đọc
  `HubStore` ngoài cờ mở khoá.
- Build có `DEBUG_HUB_DISABLE`: không object DebugHub trong scene build, không request mạng, iOS không có
  `NSLocalNetworkUsageDescription`.

### 7.7 Máy thật (user / QA, cổng trước khi lên `origin/main`)

Android + iOS: bàn phím ảo với ô nhập (ô số, ô đối số, bảng lệnh, password — nút Xong chốt / Huỷ và chạm ra ngoài không chạy, chữ gõ không nền chọn:
kịch bản ở mục 8 "Ghi chú vá bàn phím ảo"), cuộn / kéo bằng tay, vùng chạm ≥ 44 pt,
chữ tiếng Việt (font hệ điều hành), notch / safe area, xoay máy, ngăn kéo kéo tay, dock mờ khi rảnh, ảnh báo lỗi đúng
màn game, mở khoá lại khi lên version, logcat / os_log, số bench.

## 8. Rủi ro và ghi chú

| Rủi ro | Giảm thiểu |
|---|---|
| Focus / bàn phím của UITK khác EventSystem (P3g) | làm sau P3a–f; test `IHubKeyReader` giữ nguyên, chỉ đổi phần "dòng chọn" |
| Chuột phải, hover, long-press trên UITK + Input System | kịch bản 7.4 trong Editor, kiểm lại máy thật |
| GC: UITK dựng row tốn rác hơn ~7× khi không vá | mọi row mới phải vá được (P4.2); ngân sách 7.5 |
| Thứ tự vẽ so với Canvas Overlay của game (dock, ô FPS, ô log) | `sortingOrder` của PanelSettings; kiểm cả hai project |
| Font hệ điều hành chưa qua máy thật (P7 redesign, cc22490 bus-go) | cổng 7.7; dự phòng font TMP mặc định của game |
| Hai project đang dùng hai bản khác nhau | chỉ đổi con trỏ submodule ở P6, sau cổng 7.7 |
| Hotfix trên nhánh uGUI trong lúc port | D6: ghi ở đây, port trước P6 |

Hotfix uGUI chờ port: _(chưa có)_.

Lỗi thấy trên bản uGUI khi chụp mốc P0 (không sửa trên `feat/hub-ux-4`; bản UITK phải **không** mắc lại, kiểm ở P3h / P3b):
- Trang Log: dòng ghi chú đầu trang ("Ghi từ…") và vạch lệnh (`level.goto 5`) vẽ thành khoảng trống (TMP
  `characterCount = 0` dù chuỗi đúng) — ảnh `before/13a2`. Vì vậy ảnh 13d thiếu "đã bỏ N log cũ" / "Bỏ lọc".
- Font hệ thống "DebugHub Segoe UI" thiếu glyph ▶ (U+25B6): mỗi lần dựng row ô đối số TMP ghi warning, làm số đếm
  log trên bong bóng / tab Log tăng. Bản UITK: nút ▶ dùng `DebugHubIcon`, không dùng ký tự.
- Gọn trên màn dọc 1080 px bật lưới 2 cột (canvas tham chiếu rộng 1800) — đối chiếu README mục Mật độ ở P3c.
  **Kết luận P3c: không phải lỗi, đúng README.** Ngưỡng là "window ≥ 1400 đơn vị canvas" (≈ 2 × 18 ký tự + công tắc), đo theo
  đơn vị chứ không theo pixel: Gọn thu cả hub 0,6 nên màn 1080 px rộng 1800 đơn vị → hai cột là đúng luật. Câu "khung điện thoại
  của Game view / giả lập là một cột" đúng nhờ **sàn chữ** (`HubScale`): khung bị thu nhỏ trên PC thì sàn 15 px đẩy hệ số lên,
  bề ngang tính theo đơn vị co lại dưới 1400. Bản UITK giữ cùng luật trên bề ngang thật của window (đơn vị panel,
  `DebugHubPanel.GRID_MIN_WINDOW_WIDTH`); hiện chưa có P3d nên window ≤ 1080 đơn vị → ảnh dọc Gọn một cột, sẽ khớp uGUI khi P3d áp 0,6
  lên PanelSettings (và chia trần bề ngang window theo cùng hệ số).
- Ô password uGUI là `InputField` scale 0 (gõ mù, chỉ gọi bàn phím ảo); bản UITK có ô hiện ra. Giữ ô hiện của UITK.

Tạm của P2 (hành vi UI Toolkit cũ giữ lại tới vùng P3 tương ứng; vùng đó phải gỡ / thay — đối chiếu `DebugHubPanel.Contract.cs`):
- ~~P3f: dòng kết quả vẫn **bấm được** (mở log tại vạch của lần chạy: `ResultClicked` → `DebugHub.OpenLog`, `LogPage.Build(focusSeq)`,
  `RunEntry(…, out mark)`) và vẫn hiện **mọi** kết quả (`ShowResult` chưa lọc theo `hub.results`); bus-go: không bấm được, chỉ lỗi
  trừ khi "Tất cả". Ảnh chụp báo lỗi còn dính hub (`HubCanvases` rỗng).~~ — xong ở P3f (gỡ `ResultClicked` / `WireToast` / `LastResultSeq` /
  `OpenLog` / `RunEntry(…, out mark)`; `LogPage.Build(focusSeq)` + `LogView.Open(…, focusSeq)` còn — không đường nào của hub truyền vạch, để
  P3h quyết giữ / bỏ). → P3h **bỏ** (như `ugui-final`: `LogPage.Build()` không tham số), cùng 2 test `LogViewTests.FocusSeq_*` / `MissingFocusMarker_*`.
- ~~P3d: `SheetHalf` luôn false; header giữ nút Log / Công cụ / `?` của bản UI Toolkit; cỡ / mật độ chỉ lưu~~ — xong ở P3d (ngăn kéo,
  header hai tab, `PanelSettings.scale`). Ô tìm của trang Lệnh vẫn mở ô tìm của header (`OpenPalette` tạm) tới P3f.
- ~~P3c: mục / nhóm của trang Lệnh, Nâng cao, Gần đây dựng tạm bằng row bấm được~~ — xong ở P3c (tiêu đề thật, chevron vẽ bằng
  `DebugHubIcon.ChevronDown`, không còn ô vuông).
- Nút repeat (`RepeatButton`, `hub.repeat`) đã bỏ ở P2 theo bus-go (thay bằng Gần đây): gỡ cả object trong prefab.

Ghi chú P3a (khung row, 2026-12-02):
- **Nhãn tách chữ trên ảnh P0** ("ReadOnly" → "Read Only", "ALabelThatIs…" → "A label that is…"): chỉ có ở ảnh **Thoáng** của uGUI;
  ảnh **Gọn** cùng bản, cùng dữ liệu demo giữ nguyên "ReadOnly", "CameraTransform", "ALabelThatIs…". `ugui-final` không có code
  tách chữ (`NodeRenderer`, `DebugHubRow`, `CommandsPage.DisplayName` = `Label`; `char.IsUpper` chỉ ở `PaletteSearch.WordStart`).
  Không phải hành vi của row → **không port**; nhiều khả năng lượt chụp Thoáng dùng nhãn demo khác. Cần user xác nhận.
- Hover: UI Toolkit không dùng `:hover`; row nghe `PointerEnter/Leave` (bỏ qua pointer chạm) và chỉ sáng khi panel ở Gọn. `…` ẩn-khi-
  không-rê dùng `visibility` (cột vẫn chừa chỗ). Phần "row chọn bằng phím cũng hiện `…`" chờ P3g (`FocusRow`).
- Dòng phụ cắt `…`: nhãn vẫn là một Label (tên + mô tả rich text); panel đo `MeasureTextSize` ở GeometryChanged rồi đặt
  `max-height` + `text-overflow: ellipsis` (UI Toolkit cắt `…` được nhiều dòng — đã thấy trên ảnh 02d).
- Lớp lên cò / loé / vạch thụt là màu đặc trộn sẵn trên `--hub-row` (`--hub-armed`, `--hub-flash`, `--hub-indent-guide`); loé mờ
  bằng opacity.

Ghi chú P3b (row nhập tại chỗ, 2026-12-02):
- Xuống dòng khi hẹp: không đo tay như `StackInlineRows`; hàng flex-wrap, cột tên có `flex-basis` = max(320, bề ngang tên) đo ở
  GeometryChanged — không đủ chỗ thì khối điều khiển (và dải chip) xuống dòng, sát phải.
- Kéo ngang stepper (Gọn) vs `MouseDragScroll`: row quyết định sau 12 px (ngưỡng kéo-cuộn 20 px), kéo ngang thì giành pointer và gắn
  `hub-drag`; `MouseDragScroll` thấy phần tử đang giữ pointer có `hub-drag` thì nhường. Kéo dọc: row nhường, trang cuộn. Chỉ chuột
  (bản uGUI nhận mọi pointer kéo của EventSystem): Gọn là mật độ của chuột; giả lập đổi chuột thành chạm thì không tua.
- Ô đối số + bàn phím ảo: Enter (phím cứng) chạy như ▶; nút "Xong" của bàn phím ảo trên UI Toolkit chỉ rời ô (chữ đã lưu vào
  `ArgsFor`), không chạy như `onSubmit` của TMP — kiểm ở 7.7, nếu cần thì bắt "Xong" (TouchScreenKeyboard.status) ở P4.
  → **Vá sau P6 (2026-12-07):** Xong = ▶ qua `SoftKeyboard` (xem "Ghi chú vá bàn phím ảo" cuối mục này).
- `AddChipRow` (hàng chip bộ ghim, P3e) làm luôn cùng `ChipStrip`; P3e chỉ còn ghim / dock.
- Ảnh Gọn của UITK chưa thu 0,6 (P3d) nên row inline ở Gọn xuống dòng sớm hơn bản uGUI.

Ghi chú P3c (trang Lệnh, 2026-12-02):
- Tiêu đề mục là một row (kind `section` / `advanced`, khoá = id) nên vá được như mọi row: `row--group` (nhóm, nền như row) /
  `row--heading` (Đã ghim, Gần đây, Nâng cao: chữ mờ không nền). Chevron là icon vẽ, thu = xoay −90° (`rotate` của USS) thành `›`.
  Sao là nút `…` của row (vùng bấm riêng); Hệ thống chừa cột sao bằng nút rỗng không nhận chạm.
- Giữ chỗ cuộn khi mở / thu (`ToggleKeeping`): nhớ khoảng từ đỉnh khung tới tiêu đề lúc bấm, sau lượt layout kế (GeometryChanged
  của nội dung — `RestoreScroll` hẹn `OnContentSized`) cuộn để giữ khoảng đó; phần vừa mở tràn đáy thì cuộn thêm, tối đa tới khi
  tiêu đề chạm đỉnh khung — như bản uGUI. Trang ngắn lại quá chỗ cuộn (thu nhóm cuối trang) thì vẫn bị kẹp về cuối, như uGUI.
- Lưới 2 cột: ghép lúc dựng lại (element `Pair`, mỗi row `flex-basis: 50%`), cờ hẹp là một phần của khoá vá → trang lưới vẫn vá
  tại chỗ; lưới bật / tắt (mật độ, ngưỡng, tìm) thì TryPatch trả false. Ngưỡng đo bề ngang thật của window; chưa đo được (panel chưa
  layout lần nào) thì một cột, GeometryChanged của window qua ngưỡng thì hẹn một lượt dựng lại. Row phải của cặp không thụt.
  Lỗi bắt được ở kịch bản 7.4: `flex-basis: 0` + grow làm row trái (thụt, lề trong lớn hơn) rộng hơn row phải 48 → đổi `basis 50%`.
- Row hẹp ở Gọn (trong lưới): nhãn + mô tả một dòng cách `"  "`, `row__label--single` (nowrap + `…`); tooltip khi bị cắt.
  Ở cỡ chưa thu (P3d) nửa row 477 đơn vị nên công tắc chỉ còn chỗ cho vài chữ ("S…" trên ảnh ngưỡng 600) — đúng sau P3d.
- `BrowsePageTests.Tabs_*` đọc dải tab của header: dời sang P3d.

Ghi chú P3d (khung panel, 2026-12-02):
- **Ngăn kéo**: lớp phủ "Panel" (không nhận chạm, không còn nền tối / `BG`) › "Safe" (lề = phần màn ngoài `Screen.safeArea`, tính bằng
  phần trăm màn — không phụ thuộc hệ số cỡ, đúng cả khi vẽ vào RenderTexture) › "Sheet" (neo cạnh, nền + bo góc phía game) › tay nắm 64
  + Window (flex). Độ sâu theo nấc đặt bằng phần trăm (Nửa dọc 52%; Nửa ngang 46% với `min-width` 1000 / `max-width` 100%; Toàn 100%), lúc
  kéo đặt số đơn vị panel; Yoga lo phần còn lại — không đo màn trong code. `maxScreenHeight` / `maxWindowWidth` bỏ (bản uGUI dạng ngăn
  kéo cũng không có trần: window rộng hết cạnh), gỡ khỏi prefab. Toạ độ panel gốc trên-trái, y xuống: `DragSheet(delta)` theo hệ này.
- **Tay nắm** (`SheetGrip`, PointerManipulator): giữ pointer từ lúc nhấn; dọc trục của cạnh quá 12 đơn vị mới là kéo (ngưỡng kéo của
  EventSystem), không thì nhả = bấm (Nửa ↔ Toàn). Mất pointer giữa chừng thì thả như nhấc tay; `Close` quên cú kéo dở và nhả pointer.
- **Đổi nấc** = làm mới trang (vá được thì vá — `Builds` đếm cả lượt vá) rồi xếp lại ngăn; chỉ đổi phía = xếp lại. `Back()` (lùi trang /
  đóng tìm / Toàn → Nửa tạm / đóng) là API cho Esc của P3g. `DockedTop()` (mép trên ngăn Nửa neo Dưới, toạ độ thế giới) để sẵn cho
  dòng kết quả của P3f.
- **Cỡ (`HubScale` → PanelSettings)**: "Scale With Screen Size" của UI Toolkit lấy **trung bình cộng** của tỉ lệ ngang / dọc (CanvasScaler
  lấy trung bình nhân): màn ngang 2658×960 ra 1,48 thay 1,11 — hub to hơn uGUI ~1,3 lần, và sàn chữ của `HubScale` (tính theo công thức
  CanvasScaler) sai. Nên asset đổi sang **Constant Pixel Size**, `HubDocument.SetScale` đặt `scale = HubScale.ScreenUnit(màn) × hệ số`
  (`ScreenUnit` = căn(W·H / 1080·1920), sau P6 thêm trần H / 1440 — xem nhật ký mục 10, cùng công thức với sàn chữ). Bản riêng của asset tạo một lần lúc hệ số khác asset (lần đầu hub
  hiện) — đổi `UIDocument.panelSettings` là chuyển cây sang panel mới; EditMode không tự áp PanelSettings (test gọi
  `TestPanel.ApplyPanelSettings`), Play mode áp mỗi frame. Xoay máy: `HubScale.Signature` (có Screen.width/height) → áp lại.
- Gọn ở dọc 1080: hệ số ~0,66 (sàn chữ theo Game view của editor), window ~1580 đơn vị ≥ 1400 → lưới hai cột như ảnh mốc. Cỡ điều khiển Gọn
  (96 / 190, class `hub-window--compact`) giữ như P3c.
- **Ảnh ngang to hơn mốc ~2 lần**: không phải lỗi — sàn chữ đo khung Device Simulator của editor lúc chụp (cửa sổ nhỏ, hệ số hiển thị 0,15
  → hệ số chạm trần 1,25); lượt chụp P0 có Simulator to hơn. Tắt đo Game view cho một lượt chụp thì khớp mốc
  (`after/p3d-12-ngan-keo-nua-*-ngang-khong-san.jpg`). Muốn ảnh so được ổn định thì driver nên cố định cửa sổ Simulator (để user quyết).
- **Thứ tự vẽ**: PanelSettings `sortingOrder` 30000; Canvas Overlay của bus-go cao nhất 5000 (ToastCanvas) — hub nằm trên (Play mode
  Boostrap, ảnh 12). ig-harvest-jam kiểm ở P6.
- Header: tab Log mang chấm đếm lỗi + cảnh báo chưa xem (luật bus-go; bản UITK cũ chỉ đếm lỗi), ẩn ở tab Log, Update so mỗi frame khi ở gốc
  tab. Nút `?` / Công cụ / Log của header UITK cũ bỏ (Trợ giúp, Công cụ dev ở `⋯`). Ô tìm của trang Lệnh là nút dưới tab (kính lúp, "Tìm
  lệnh…", `Ctrl K` / `Cmd K` chỉ ở Gọn); kính lúp chỉ hiện lúc đang tìm. `tabScroll` nhớ px từ đầu của tab Lệnh.
- Lệch nhỏ còn lại ở ảnh: nút `‹` không có nền vuông, tiêu đề trang dùng font game đậm — kiểu header UI Toolkit có từ trước (không thuộc
  ngăn kéo), để user quyết có theo uGUI không. → **Xong ở P3h** (quyết định điều phối, D2): `‹` nền `--hub-row` bo góc, tiêu đề dùng font của
  cả hub (font OS khi có) như bản uGUI.
- Bẫy test: `HubDocumentTests.Font_DestroyedByUnity_IsMadeAgain` huỷ font của hub lúc còn glyph chờ trong hàng cập nhật atlas của TextCore
  thì mọi lần sinh chữ sau đó ném `MissingReferenceException` (Texture2D) tới khi reload domain — test mới vẽ chữ trong lớp đó phải chạy
  sau nó theo tên (`UiScale_*`). Đây cũng là nguồn "3 test gõ chữ đỏ ở batchmode" trong memory đợt port 10/2026.
- Panel EditMode có thể có hệ số khác 1: so cỡ cố định trong test cho sai số 1 đơn vị (Yoga làm tròn theo pixel thật).
- Công cụ: `tests-run` của MCP có lúc treo yêu cầu (sau `RequestScriptReload` / chạy theo `query`): lượt chạy xong nhưng tool không trả, và
  khoá "đang chạy" giữ tới hết lease 10 phút. Đọc kết quả bằng `rql-query testResults`.

Ghi chú P3e (ghim + dock, 2026-12-02):
- **Biểu tượng ghim** là một cột riêng (`RowPin`, nút 104 đơn vị) cuối row, sau `…` / cột sao; row ô nhập (nhãn trên, ô dưới) đặt nó cạnh ô như `…`. Vá
  được tại chỗ: tạo một lần mỗi row, lượt vá gán lại đích (`pinSeen` như `moreSeen`). Màu theo class: rỗng mờ = màu đặc trộn sẵn
  `--hub-pin-idle` (muted 45% trên `--hub-row`, không alpha — Linear), `row--lit` thì muted, đã ghim / ghim đối số khác thì ngọc.
- **Giữ row** (Thoáng): PointerDown (trickle) ở row hẹn 0,45 s; nút chính giữ pointer nên move / up chỉ tới nó — móc vào element giữ qua
  `PointerCaptureEvent` (như ScrollView); trượt > 8 đơn vị panel (bản uGUI 8 px màn), nhả, mất pointer, trang cuộn là thôi. Đủ giờ thì nhả
  pointer của nút đang giữ (Clickable huỷ cú bấm) rồi mở PinMenu — cú nhấc tay không chạy row.
- **Chuột phải**: PointerUp nút 1 nổi lên row (Button / Clickable chỉ nhận chuột trái nên không chạy row), cả hai mật độ. Kiểm trong Play mode
  bằng sự kiện pointer UI Toolkit gửi qua `panel.visualTree` (dispatcher tự pick theo toạ độ, như PanelEventHandler của Input System làm): giữ
  row mở menu, chuột phải mở menu, bấm nhanh vẫn chạy row. **Không** bơm input OS / Input System (quy tắc memory) — PanelEventHandler có
  chuyển nút phải thành PointerDown/Up `button = 1` hay không chưa kiểm bằng chuột thật: để 7.7 (user bấm chuột phải trong Editor).
- **Tay nắm** (`PinGrip`, PointerManipulator): absolute ở dải trái row (row lùi lề 104), class `hub-drag` (MouseDragScroll nhường); giữ pointer
  từ lúc nhấn, `StopImmediatePropagation` ở move (gắn trước callback ScrollView móc vào phần tử đang giữ). Row đích tô `--hub-accent-wash`.
  Mất pointer giữa chừng (trang dựng lại) = huỷ, không dời.
- **Dock**: lớp `HubLayer.Dock` của HubDocument (đầu danh sách: dưới bong bóng, như canvas 32766 dưới hub), không UIDocument / PanelSettings
  thứ hai — thước (mật độ, A−/A+, sàn chữ) đến từ PanelSettings của hub; Gọn thu thêm 10% bằng class `hub-dock--compact`. Chỗ đứng: `Place`
  giữ toán y-lên của bản uGUI, đổi từ worldBound của bong bóng (toạ độ panel, y xuống) và vùng an toàn theo phần trăm màn; đặt
  left/right + top/bottom của gốc dock, Yoga lo bề ngang (chip rộng theo chữ, cột rộng theo chip dài nhất — kể cả lúc lên cò). Mọc lên =
  `column-reverse` (header sát bong bóng, ghim 1 ngay trên). Cột chip là ScrollView không nhận chạm (gốc, viewport, content `Ignore`),
  scroller ẩn. Mờ khi rảnh = `opacity` của gốc dock (thay CanvasGroup; Linear trộn alpha khác sRGB một chút — test tương phản tính theo
  sRGB như bản uGUI). Chip số: `InlineControls.BuildReadout` (−/+ giữ lặp, giá trị chỉ đọc), nhịp lặp do dock đưa vào (`Held`) vì panel
  đóng. Nhịp 4 Hz chỉ gán chữ khi giá trị đổi; đo trong Play: ~110 B / nhịp với 7 chip (boxing + ToText của getter).
- Hàng chip bộ ghim: chip chưa chọn mờ (`row__chips--choice`) như mốc 03a/03b (P3b để màu ngọc).
- Driver ảnh: `Shots.Run` tắt đo cửa sổ Game view / Simulator của sàn chữ (`Shot.IgnoreEditorView`). Ảnh ngang Gọn nay khớp mốc; ảnh ngang
  **Thoáng** vẫn to hơn mốc ~1,8×: mốc uGUI Thoáng-ngang cùng cỡ với mốc Gọn-ngang (chỉ khác `Ctrl K`) — nghi lượt chụp P0 áp hệ số Gọn
  cho ảnh Thoáng ngang; UITK theo đúng công thức. Cần user xác nhận (hoặc chụp lại mốc uGUI).
- Dock ẩn khi panel mở, hub ẩn, đang kéo bong bóng, tắt `hub.pins`; ẩn cả trong frame chụp ảnh báo lỗi (P3f: `HubCanvases` ẩn gốc của
  HubDocument, gồm lớp Dock).

Ghi chú P3f (lớp phủ, 2026-12-02):
- **Lớp**: HubDocument nay 7 lớp — `Overlay` (ô FPS, ô log nổi; dưới cùng như canvas 32766), `Dock`, `Bubble`, `Password`, `Panel`, `Palette`
  (bảng lệnh: trên panel), `Toast` (dòng kết quả: trên cùng). Một UIDocument / một PanelSettings: mọi lớp phủ cùng thước (mật độ, sàn chữ,
  A−/A+); ô FPS bật lúc bong bóng chưa hiện lần nào thì `DebugHub.OverlayLayer()` áp mật độ trước. Nhịp của bảng lệnh / ô FPS / ô log nổi
  chạy từ `DebugHub.Update` (sống cả khi panel đóng, hub ẩn).
- **Bảng lệnh** (`CommandPalette`, lớp thường không MonoBehaviour): nền tối 25% nhận chạm (chạm = đóng), hộp gần đỉnh vùng an toàn (lề %), rộng
  như window (`max-width` = 1000 / hệ số cỡ như bản uGUI). Dòng là pool (closure tạo một lần theo chỉ số), `focusable = false` để chạm dòng không kéo
  focus khỏi ô gõ; chạm dòng giữ Shift = ghim (đọc shiftKey của sự kiện pointer). Phím trong ô gõ đọc ở `KeyDownEvent` (trickle) rồi
  `StopImmediatePropagation` + `focusController.IgnoreEvent` (Tab không chèn / không dời focus, ↑↓ không dời con trỏ); `NavigationMove/Cancel/Submit`
  của ô bị nuốt. Danh sách về đầu mỗi lần dựng lại (lỗi bắt được ở ảnh 07: ScrollView giữ chỗ cuộn của chữ gõ trước), dòng chọn khác dòng đầu
  (điền tên) cuộn tới ở lượt cập nhật sau của panel. Bàn phím ảo: nút Xong chỉ rời ô (như P3b) — cần 7.7. → Vá sau P6: Xong = Enter (`SoftKeyboard`). `MarkKeySubmit` của bản uGUI (chặn Enter
  hai lần giữa HubKeyboard và onSubmit của TMP) chưa cần: P3g quyết khi phím toàn cục đọc Enter.
- **Dòng kết quả**: Label `pickingMode = Ignore` (không Clickable). Toán chỗ đứng giữ hệ y-lên của bản uGUI (`Place`, `AvailableWidth`,
  `PlaceAtBottom` — test port nguyên); luật hướng giống `PinDock.Place` (bong bóng nửa dưới ⇒ dock mọc lên, dòng từ đỉnh bong bóng xuống) nên
  không đọc `PinDock.LastPlacement` — dock có thể chưa dựng (không ghim) mà dòng vẫn phải đúng phía. Cỡ: trần bề ngang theo chỗ trống, Yoga đo chữ;
  lượt đầu ước bằng `MeasureTextSize`, `GeometryChanged` đặt lại theo cỡ thật (lỗi bắt được ở ảnh 16a: lần hiện đầu chưa có style, đo ra 0).
  `PlacedRect` theo toạ độ panel (y xuống). Prefab: `characterLimit` 240 → 120, bỏ `duration` (1,5 s / 3 s theo `DurationOf`).
- **Ảnh chụp báo lỗi**: `HubCanvases` đăng ký HubDocument lúc dựng lớp đầu; chụp = `display: none` trên gốc UIDocument đúng một frame (UI Toolkit
  vẽ frame đó không có hub, `WaitForEndOfFrame` chụp), rồi trả `StyleKeyword.Null`. Gốc đã ẩn từ trước giữ nguyên.
- **Ô password**: viền ngọc 4 px, chữ 64, `maskChar` `•` (font không có thì `*`, chỉ tra khi Play), con trỏ ngọc (token sẵn có). Không chữ gợi ý
  (người lạ không biết ô gì). Sai: ô đóng, chỉ rung, không chữ (kịch bản 7.4: LastResult rỗng).
- **Lệch ảnh còn lại**: chữ bảng lệnh ở Thoáng to hơn mốc ~10% (font hệ điều hành, cùng cỡ số); 19 khác mốc có chủ đích (ô hiện).

Ghi chú P3g (bàn phím, 2026-12-02):
- **Hai đường phím.** Phím toàn cục và phím dòng đọc ở `HubKeyboard.Tick` (DebugHub.Update, thứ tự −100) qua `IHubKeyReader` như bản uGUI (Input
  System → `Keyboard.current`, còn lại `Input` cũ — cùng define với `KeyPressDebuggerAuthenticationTrigger`). Ô nhập của hub là TextField: lúc giữ focus
  UI Toolkit gửi KeyDownEvent cho nó, nên **ô tự đọc phím của nó** — ô gõ của bảng lệnh (P3f, `CommandPalette.OnKeyDown`), ô số / ô đối số / ô giá trị
  / ô tìm của panel (`DebugHubPanel.OnFieldKey`, một callback trickle ở window, không theo từng row: vá / dựng lại không phải đăng ký lại). HubKeyboard
  thấy một ô chữ của hub đang giữ focus thì bỏ qua (`Typing`), bảng lệnh có ô giữ focus thì chỉ còn Ctrl/Cmd+K (`PaletteTyping`).
- **Chặn đọc hai lần** (thay `MarkKeySubmit`): ô nào xử lý phím thì đánh dấu frame (`DebugHubPanel.TookKey`), HubKeyboard bỏ cả frame đó
  (`KeyTakenThisFrame`). Cần vì thứ tự trong frame không cố định: có EventSystem thì PanelEventHandler.Update (thứ tự 0) gửi KeyDown **sau** HubKeyboard
  (ô còn focus → `Typing` chặn); không có EventSystem thì DefaultEventSystem của UI Toolkit có thể chạy trước, và ô đã rời focus (Esc, Enter đóng bảng lệnh)
  → không có dấu thì Esc lùi panel / Enter bấm dòng chọn thêm lần nữa. Kịch bản 7.4 gửi KeyDownEvent rồi gọi HubKeyboard cùng frame: một lần.
- **Dòng chọn không phải focus của UI Toolkit**: chỉ là viền (`DebugHubRow.SetKeyFocus`, element `Focus` absolute phủ cả row — cả cột ghim và tay nắm, con
  cuối, `pickingMode` Ignore, `.row__focus` viền 5 đơn vị `--hub-accent`) + cờ `KeyFocused` (hiện `…` ở Gọn như rê chuột). Nhớ theo khoá (ghim: path +
  đối số; còn lại kind + khoá vá — không theo chữ đang hiện vì lên cò / số 1–9 đổi chữ); lượt vá giữ element nên giữ viền, dựng lại thì `ReapplyFocus`
  (chỉ khi đã dùng phím: không cấp phát ở nhịp Live). Cuộn cho dòng vào khung tính bằng worldBound (chưa layout thì thôi).
- **Nút của hub giữ focus** (UI Toolkit cho Button focus khi bấm): `ReleaseButtonSelection` Blur element đó và bỏ chọn PanelEventHandler của panel hub
  trong EventSystem khi HubKeyboard dùng Enter / Space / mũi tên — không thì NavigationSubmit / Move của UI Toolkit bấm hộ nút / dời focus. Ô chữ thì giữ.
- **Engage / Disengage**: lớp phủ panel không nhận chạm (P3d) nên không nghe được cú bấm ngoài ngăn bằng sự kiện UI Toolkit → giữ cách bản uGUI: cú bấm của
  `IHubKeyReader.PointerPressed` + `OverWindow` (màn → panel bằng `RuntimePanelUtils.ScreenToPanel`, đổi gốc dưới-trái → trên-trái, so `worldBound` của
  **Sheet** = window + tay nắm). 7.4 (1080×2340, Nửa Dưới): điểm 25% chiều cao từ đáy → trong, 85% → ngoài, tâm tay nắm → trong.
- **Ô của game**: uGUI `InputField` / `TMP_InputField` qua EventSystem (như bản uGUI); UI Toolkit: UIDocument khác panel hub có ô chữ sửa được giữ focus.
  Focus có thể nằm ở **chính TextField** (không phải phần chữ bên trong như bản uGUI giả định) — dò theo class `unity-base-text-field` rồi đọc cờ chỉ đọc của
  TextElement bên trong (lỗi bắt được ở test mới). Define `DEBUG_HUB_UITK` của bản uGUI không cần (package luôn có UI Toolkit).
- **Kiểm tay (user, Editor / máy có bàn phím)**: kịch bản 7.4 lái HubKeyboard thật bằng nguồn phím giả (`FakeKeys` của assembly test) và KeyDownEvent gửi
  tới ô có focus — **không** bơm Input System / IMGUI (quy tắc memory). Cần user bấm phím thật một lượt: `` ` `` / F1, Ctrl+K rồi gõ + Enter (chữ `k` / `/`
  không lọt vào ô), `/`, ↑↓ Enter Space ←→ P Alt+↑↓ trong panel, Alt+1, Esc theo tầng, Esc / ↑↓ / Enter trong ô số, Nửa màn bấm ra game rồi WASD / mũi tên
  của game vẫn chạy (hub chỉ đọc trạng thái phím, không nuốt sự kiện), và Tab / mũi tên sau khi bấm chuột vào nút của hub không dời focus lung tung.
- Esc trong ô của trang tham số (ParamsPage) / ô đối số về chữ lúc vào ô (`typingText`, nhớ ở FocusIn) — có code, chưa có test riêng (EditMode không có
  focus thật cho FocusIn).

Ghi chú P3h (trang Log + trang mới, 2026-12-02):
- **Hai lỗi của mốc uGUI không mắc lại**: dòng ghi chú ("Ghi từ…", "đã bỏ N log cũ nhất", "đã ẩn N log, bấm để hiện lại") và vạch lệnh có chữ
  (ảnh 13a2 / 13d / 13f). Ảnh 13d thiếu "Bỏ lọc" **không** do TMP như ghi ở P0 mà do luật trạng thái rỗng: vạch lệnh không bị lọc, uGUI
  coi `RowCount > 1` (ghi chú + vạch) là "có hàng". Bản UITK đếm hàng log (`LogModel.EntryRowCount`, đếm lúc nạp hàng — không quét mỗi frame):
  bộ lọc ẩn hết log mà còn vạch thì vẫn "Không có log khớp bộ lọc" + Bỏ lọc như README (test mới). Khác mốc có chủ đích.
- **Chip Báo lỗi**: nút cuối thanh lọc (sau Gộp), nền ngọc đặc `--hub-row-primary` + chữ trắng — nút hành động, không có trạng thái tắt; chỉ hiện
  khi registry có `hub.report` (tra lại khi `DebugRegistry.Version` đổi). Bấm = đẩy `FolderPage` của form lên trên trang log (‹ về log).
- **focusSeq bỏ** (xem "Tạm của P2"). **Header trang**: `‹` nền vuông, tiêu đề font của hub; `HubDocument.TitleFont` → `GameFont` (chỉ còn là
  font fallback / khi tắt font OS).
- Item của ListView (danh sách log): theme mặc định tô xám sáng khi rê / chạm (thấy ở ảnh thử sau cú chạm dòng đầu) — USS trang log ép item
  trong suốt; hàng log tự vẽ nền.
- Trang Thông tin máy (`DeviceInfo.Page`, `AddCopyRow`) và menu ghim (`PinMenu`, 7.4: chuột phải lên "Run" → trang "Run": mô tả, Ghim ra màn hình,
  Copy dòng lệnh; `after/p3h-menu-ghim-thoang.jpg`) không phải sửa. Hàng log: nội dung tối đa 2 dòng như README (uGUI cắt 1 dòng) — giữ.

Ghi chú P3i (bong bóng, 2026-12-02):
- Bản UITK đã có mô hình bong bóng (chiếu đà `momentum`, dính mép, hút vào X, lưu mép / độ cao qua HubStore từ P2); ghép phần bus-go còn thiếu:
  vùng an toàn kẹp vào màn (`HubScreen.SafeArea` thay `Screen.safeArea` — Game view có lúc trả safe area khác cỡ màn), và tắt bong bóng giữa lúc kéo
  (`hub.hide`, ghim `.HidesHub()` qua Alt+N) báo `DragStateChanged(false)` — dock ghim ẩn khi bong bóng đang kéo không kẹt. Ô đếm: số canh trái sát icon
  như mốc (trước canh giữa).
- Ẩn / hiện nhớ qua phiên giữ đúng đường của bus-go: kéo vào X → `DebugHub.Visible = false` + `RememberEntry(false)`; `` ` `` / F1 / Ctrl+K khi hub ẩn →
  `panel.Revealing` → `DebugHub.Reveal` (hiện + `RememberEntry(true)`); `hub.hide` / `Visible = false` từ code game không nhớ. Ở Nửa màn chạm bong bóng là
  cú bấm ngoài Sheet (Disengage, P3g) rồi `Show` trang đang xem — như bản uGUI.
- Driver ảnh: `Ctl.BubbleAt` nhận đơn vị panel (±500, = đơn vị canvas uGUI từ P3d) thay phần chiều cao màn — trước đó ảnh Gọn 15/16/20 đặt bong bóng
  cao hơn mốc ~180 px (ghi chú "chỗ đứng bong bóng hơi khác mốc" của P3e). Chụp lại 15a–16c: khớp mốc, dock / dòng kết quả vẫn đúng phía.

Ghi chú P4 (hoà giải tính năng chỉ UITK có, 2026-12-03):
- **Widget trong cây Lệnh mới.** `DebugHub.AddWidget` / `WidgetNode` đi qua `NodeRenderer` như mọi row nên có mặt ở mọi chỗ của trang Lệnh: nhóm thu gọn (thu thì không dựng
  widget nào; mở thì thụt một bậc), khối Nâng cao (`.Advanced()`, hai bậc), Đã ghim, kết quả tìm, trang thư mục. Lưới 2 cột Gọn: widget (Inline lẫn Block) không phải
  row hẹp (`NodeRenderer.IsNarrow`) nên không ghép cặp, và cắt mạch ghép của hai lệnh hẹp hai bên nó (test `WidgetCommandsTests.CompactGrid_NeverPairsAWidget`).
- **Quyết định: widget đăng ký ghim được như ô đọc** (đề xuất của plan). `Pins.CanPin` gồm `WidgetNode`, `PinKind.Readout`. Ở Đã ghim là **cả widget** (tay nắm, số
  1–9 như mọi ghim). Chip trên dock là **bản đọc gọn** `DebugWidget.Readout()` (mới, `internal virtual`, mặc định null): Status = chữ, Progress = `3 / 10`, Slider = số;
  chip giữ một instance (factory gọi một lần mỗi lần dựng chip, không Create, Release khi dựng lại / gỡ dock), đọc 4 Hz như ô đọc, chạm = copy. **Widget không có bản
  gọn** (Bars, `Node.Custom`, lớp con của project): vẫn cho ghim — ghim là đưa widget lên đầu trang Lệnh — chip chỉ có tên, chạm mở panel ở tab Lệnh với Đã ghim mở
  (widget hiện đủ ở đó). Lý do không chặn: biểu đồ / UI tự dựng không có dạng chữ một dòng nhưng vẫn đáng ghim; chặn thì phải gọi factory của project để biết (sai
  hợp đồng "factory chạy một lần"). Bảng lệnh: widget có trong kết quả tìm, chữ phụ = bản gọn, Enter copy; không bản gọn thì báo "widget, xem trong panel" (bảng vẫn
  mở). Menu ghim: không "Copy dòng lệnh" (widget không chạy được), có "Copy giá trị" khi có bản gọn. **Đã quyết (điều phối, 2026-12-07)**: `Readout` giữ
  `internal` ở 5.0.0; mở thành API public (project tự cho widget của mình chữ trên chip) là thay đổi không phá vỡ, để làm sau nếu cần.
- **Vá row mọi loại row mới** (D3): `LiveRowsTests` dựng trang Live 23 row gồm 18 loại (`section`, `advanced`, `recent`, `deadpin`, `chiprow`, `text`, `button`, `action`
  thường / lên cò, `nav`, `choice`, `copy`, `toggle`, `input` (+ ô màu), `stepper` (+ chip đặt sẵn), `segments`, `args`, `widget`, `widget-block`, ghim + tay nắm), đổi dữ
  liệu mọi row mỗi nhịp: 3 nhịp = 3 lượt vá, cùng row, cùng tập VisualElement (không tạo / gỡ). Không loại nào phải "dựng lại".
- **Luật bỏ nhịp trang Live** = hợp hai luật: `LiveRefreshPaused = TypingInContent || HoldingPointerInContent || InlineBusy` (bus-go: row lên cò / giữ −/+; UITK: đang gõ
  ô / đang giữ pointer trong nội dung) — có từ P3a/b, P4 thêm một test cho từng điều kiện (`LiveRowsTests.LiveTick_Skips_*`).
- **GC nhịp Live** (plan 7.5, Play mode Boostrap, bộ đếm `GC Allocated In Frame` của Unity — `GC.GetAllocatedBytesForCurrentThread` luôn 0 trên Mono của Unity):
  - Đo bằng snippet gọi `LiveRowsTests.Bench` qua reflection (`Measure`: 3 × 400 nhịp; từng loại row: 5 row × 100 nhịp, trừ trang rỗng). Trang 23 row
    (Thoáng / Gọn như nhau): **trước 18,1 KB/nhịp → sau 2,6 KB/nhịp** khi mọi row đổi chữ / giá trị mỗi nhịp (kịch bản xấu nhất của bench),
    **0,73 KB/nhịp** khi dữ liệu đứng yên. 400/400 nhịp là lượt vá, không lượt nào dựng lại.
  - Byte mỗi row mỗi nhịp, dữ liệu **đổi** mỗi nhịp (trước → sau): text 12 → 13, button 246 → 142, action 807 → 0, action lên cò 810 → 0, nav 246 → 6,
    choice 569 → 152, copy 969 → 104, toggle 1222 → 41, stepper + chip 1689 → 71, input 1047 → 25, segments 1426 → 49, input + ô màu 1752 → 530,
    args 1762 → 49, widget 809 → 163, widget Block 815 → 172, Gần đây 405 → 1, hàng chip bộ ghim 488 → 1, ghim + tay nắm 809 → 1, ghim chết 484 → 1,
    tiêu đề nhóm 769 → 268, Nâng cao 306 → 1; trang rỗng 136 → 80 (phần lớn là đóng hộp trong `Bench.Advance`).
  - Dữ liệu **đứng yên**: mọi row ≤ 75 B (copy 24, toggle 41, stepper 44, input 24, segments 44, ô màu 56, args 48, widget 72–75, còn lại 0); trang
    rỗng 26 B. Phần còn lại là đóng hộp của API `object` (`ValueNode.Get()`: int / bool / Color / enum mỗi nhịp) — không bỏ được mà không đổi API.
  - (Số P4.) Phần còn lại khi dữ liệu đổi là **chuỗi của chính giá trị mới** (một chuỗi ghép mỗi row đổi): dòng phụ / nhãn chọn / trạng thái nhóm / chữ
    widget / `ToText(Color)` + kiểm lại chữ màu. Ở P4 chưa đạt 2 KB ở kịch bản "23 row cùng đổi mỗi nhịp" — **đạt ở lượt vá sau P6** (mục dưới).
  - Cách làm (không đổi hành vi): hàm bấm / hàm của ô / trang chọn tạo **một lần mỗi row** và đọc dữ liệu của lượt mới nhất từ field của row
    (`navClick`, `copyClick`, `headerToggle`, `choicePage`, `ArgsNode/ArgsValues`, `OnArg/OnRun`, `ArgPresetPress`, `ArgChoicePress`); chữ ghép giữ ở row
    và chỉ ghép lại khi đầu vào đổi (`Described`, `HeaderText` có phần mở ghép sẵn, chữ chọn, ghim chết, số ghim Gọn, dòng phụ của row đối số,
    placeholder ô tìm); `TryParse` để tô đỏ chỉ chạy khi chữ đổi (ô nhập, stepper, ô đối số — chữ là biến `$` thì vẫn kiểm mỗi lượt);
    `NodeRunners.Text` nhớ chữ của giá trị lượt trước; `PinTarget.Live` nhớ đối số đã mã hoá; `NodeRenderer` nhớ tên enum theo kiểu; widget dựng
    sẵn không `Adopt` lại khi factory là cùng delegate (node đăng ký), Status / Progress không định dạng lại chữ khi giá trị không đổi; `IconOf` thay
    `Q<DebugHubIcon>()`.
  - **Vá sau P6 (2026-12-07): đạt ≤ 2 KB.** Trang 23 row, 3 × 400 nhịp, mọi row đổi mỗi nhịp: **2561 / 2578 / 2590 → 1440 / 1448 / 1450 B/nhịp**
    (Thoáng 1441–1449, Gọn 1443–1450; 400/400 lượt vá). Trong đó phần do code hub: **→ 1774 / 1786 / 1800 B** đo đúng cách cũ; phần còn lại (~330 B) là
    lỗi của bộ đo: `Bench.TickText` dựng chữ demo **lười**, mỗi nhịp mới là một chuỗi mới cho mỗi tiền tố (6 tiền tố × ~55 B) — chuỗi của dữ liệu game, bị
    tính vào hub. Sửa: `Bench.Prewarm(ticks)` dựng sẵn chữ của các nhịp sắp đo, `Measure` gọi nó sau khởi động (đúng ý comment cũ "nhịp đo GC không tính
    chuỗi của chính dữ liệu demo"). Dữ liệu đứng yên: 731 B (không đổi).
    - Đo từng row trong lượt vá (snippet chép trang: mỗi loại row một bản trong một trang, bộ đếm đọc trước / sau từng Add*; trước = số P4 trừ chuỗi
      demo): **ô nhập + ô màu 724 → 124** (số P4 530 là 5 row cùng một node — 4 row ăn cache chữ của `NodeRunners.Text`), **tiêu đề nhóm (trạng thái
      "Lv n") ~246 → 177**, **choice 152 → 90**, widget Block (chữ "n / max") 3 chuỗi → 1 (~−50 B). Không đổi: button 127 (một chuỗi dòng phụ mới),
      copy 91 (Escape giá trị), stepper + chip 91 (đóng hộp int + chuỗi số), segments 64, args 48, toggle 41, input 24, widget Status ~78 (Escape chữ),
      TryPatch + EndWidgets ~30. Trang Build của bench còn ~250–400 B là closure của **hàm dựng trang** (`WithoutGrid(() => …)`, `Indented(() => …)`
      bắt `page` — code của trang như game viết; bản chép đo ~128 B mỗi closure), có cả khi dữ liệu đứng yên.
    - Cách làm (chữ hiển thị y nguyên): `DebugValues.ToText` của Color / Vector / Rect / Bounds… ghi thành phần vào bộ đệm (`PartsWriter`) và định dạng
      bằng `float.TryFormat("R")` vào bộ đệm char — chỉ cấp phát chuỗi kết quả (trước: `float[]`, `string[]`, 4–6 chuỗi số, `Join`; 244 → 37 B);
      `ParseVector` tách và parse thẳng trên span (`float.TryParse(ReadOnlySpan<char>)`) vào bộ đệm, chỉ còn đóng hộp kết quả (trước: `Replace`, `Trim`,
      `Split`, `List`, `Trim` từng mảnh, `float[]`, đóng hộp từng số; ~400 B → chỉ còn đóng hộp kết quả, Color 32 B); tiêu đề nhóm và nhãn chọn ghép vỏ `<noparse>` vào phần chữ cố định
      (`LogText.EscapeInner` + `NOPARSE` / `NOPARSE_END`) — một chuỗi thay vì chuỗi Escape + chuỗi ghép; `ProgressWidget.Pair` định dạng "n / max" vào bộ
      đệm (Update và Readout); `DescriptionSample` thành hằng (đường đo nhãn khi có layout — bench không chạm vì không có layout giữa các nhịp). Kiểm
      tương đương bằng snippet: 240.000 giá trị ToText / Pair (số đặc biệt: NaN, ±∞, −0, denormal, max/min) và 260.000 chuỗi ParseVector (13 kiểu, mảnh
      ngẫu nhiên: phẩy, tab, NBSP, hậu tố f, số hỏng) so với đường cũ chép lại — lệch 0.
    - Không bỏ được mà không đổi API / hành vi: đóng hộp của `ValueNode.Get()` (API `object`: int / bool 24 B, Color 32 B mỗi row mỗi nhịp, cả khi đứng
      yên); một chuỗi mới cho mỗi chữ hiển thị đổi (dòng phụ, giá trị copy, Escape chữ widget, chữ số) — trừ khi tách phần đổi ra Label riêng (đổi cây
      element / cách cắt `…`, không làm). Còn có thể làm nếu cần: cache chữ theo vài giá trị gần nhất (`NodeRunners.Text`, nhãn chọn theo lựa chọn) — giá
      trị luân phiên vài trạng thái sẽ về 0 B, giá trị tăng dần thì không đỡ.
- **Theme Override.** Mọi màu của P3 đã là biến `--hub-*` trong `UI/Tokens.uss`; bảng: dock `--hub-dock-chip/-header/-armed/-armed-text/-text`; chip trong row
  `--hub-sunken`, đang bật `--hub-accent-wash` / `--hub-raised`; ghim `--hub-pin-idle` + `--hub-accent`; viền dòng chọn **`--hub-focus` (mới ở P4**, trước dùng
  `--hub-accent` — tách để project đổi viền mà không đổi màu nhấn); lên cò `--hub-armed`; loé `--hub-flash`; tooltip `--hub-tooltip/-text`; bảng lệnh `--hub-surface`,
  `--hub-raised`, `--hub-backdrop`; dòng kết quả `--hub-result` + `--hub-toast-text`; ô FPS / log nổi `--hub-overlay-fps/-log`; ô password `--hub-password-border`. Quét
  `UI/*.uss`: ngoài Tokens.uss chỉ còn `rgba(0,0,0,0)` (trong suốt, không phải màu). Quét C#: `Arming.Tint` (màu nền lên cò của uGUI, không ai dùng) **gỡ**; còn
  `PinDock.ChipColor/TextColor` (chỉ test tương phản đọc, ghi khớp token), màu của `WidgetDemo` (code demo viết như project), ô màu (dữ liệu của game). Màu vẽ bằng code
  đều qua `Palette` (sao: `FAVORITE`/`MUTED`; rich text). **Gỡ `--hub-toast`** (không USS nào dùng từ P3f — dòng kết quả là `--hub-result`). `--hub-toast` và
  `--hub-repeat*` (gỡ ở P3) chỉ có ở `redesign` P1, **không** có ở UITK 4.0.0 `main` → không breaking với project dùng 4.0.0 UITK; CHANGELOG P5 ghi "token đổi tên / gỡ
  so với nhánh redesign".
- **Quyết định: demo widget (`WidgetDemo`) vào Hệ thống › Nâng cao.** Đó là trang xem widget từng bậc cho người viết cheat (bản UITK ghi "ponytail: bản để xem"), không
  phải lệnh của game; path `hub.demo.widgets` trước hiện thành nhóm `demo` ở gốc trang Lệnh, chen giữa nhóm của game — trái UX bus-go (lệnh của hub nằm trong Hệ thống).
  Nay `system = true` + `.Advanced()`, tên "Demo widget", vẫn chỉ Editor / Development build; path giữ nguyên (bảng lệnh, Execute). Ảnh 01* không còn nhóm `demo`; 01d
  khối Nâng cao của Hệ thống 6 dòng (mốc 5) — lệch có chủ đích. **Đã quyết (điều phối, 2026-12-07)**: giữ demo trong 5.0.0 ở Hệ thống › Nâng cao, chỉ
  Editor / Development build.
- **F27 (máy chưa mở khoá).** Rà các đường mới của P3: dock chỉ dựng ở `WirePins` (sau `Visible = true`, chặn khi chưa mở khoá) / `RunPin` (chặn), `FpsOverlay` /
  `LogOverlay.Refresh` chỉ gọi khi `unlocked` (Awake) hoặc từ lệnh (chỉ chạy được từ hub), `Tick` của chúng là phép so null, `HubKeyboard` chỉ tạo lúc mở khoá,
  `HubScale` / mật độ chỉ nghe ở `ApplyDensity` (lúc hub hiện / ô password). Không đường nào lọt. `HubStore.Reading` (móc test, null ngoài test) để test chứng minh
  "chỉ đọc cờ mở khoá"; `DebugHub.Awake` gọi `DontDestroyOnLoad` chỉ khi Play (test gọi Awake thật ở EditMode).
- Bộ đo `LiveRowsTests.Bench` (`Measure`, `Profile`) nằm trong assembly test, gọi qua reflection từ `script-execute` trong Play mode — thay cho `hub.bench.*` của plan 7.5
  (không thêm lệnh vào package, khỏi gỡ trước P5). Số máy thật (Development build Android) chờ 7.7.

Ghi chú P6 (đưa vào project, 2026-12-07):
- **Game bus-go dựa vào Canvas của hub (không vỡ compile, vỡ hành vi): `Assets/Game/DevTools/Creative/CreativeCapture.cs`.**
  `CaptureScreenshot` tắt mọi Canvas gốc nằm dưới `DebugHub` một frame để ảnh creative không dính hub; bản UI Toolkit không có Canvas nào → ảnh creative
  **sẽ dính hub** (bong bóng / panel / dock nếu đang hiện). `KeepVisible` (giữ Canvas của hub khi ẩn UI game) vô hại — `UIDocument` không bị `CaptureUiHider` đụng.
  Package không có API công khai "ẩn hub để chụp" (`HubCanvases` internal; `BugReport.Screenshot` chỉ cho luồng báo lỗi). Cần user chọn: (a) game sửa — ẩn
  `UIDocument.rootVisualElement` (`style.display = None`) của mọi `UIDocument` dưới `DebugHub` trong frame chụp rồi trả lại; hoặc (b) package thêm API công khai
  (vd. `DebugHub.HideForCapture()` trả `IDisposable`) — API mới, ghi CHANGELOG. CHANGELOG "Chuyển từ 4.0.0 uGUI" bước 2 đã nói chuyện này nhưng gợi ý
  `BugReport.Screenshot` không hợp với `ScreenCapture` super-size của CreativeCapture. ig-harvest-jam `GameCanvases.BelongsToHub` dò Canvas có component của
  assembly hub: không còn Canvas nào của hub → không ẩn nhầm hub, đúng ý code.
- Plan 1.2 ghi `RemoteLevelPack` dùng hub: thực tế không (rg 2026-12-07) — cheat level đi qua iKit.Cheat → `DebugHubCheatBackend`.
- Scene `Boostrap` còn override `autoUnlock.pages.Array.data[1].*` (2 dòng) trong khi `Array.size = 1`: phần tử thừa của override cũ, Unity bỏ qua; vô hại, để
  lần sửa prefab sau dọn (P6 không lưu scene).
- `HubBuildProcessor` / `LocalNetworkUsage` tách phần việc ra hàm tĩnh (`Process(scene, disabled)`, `Needed(platform, disabled)`, `AddKey(plist)` trong `#if UNITY_IOS`)
  để test chạy cả hai nhánh của `DEBUG_HUB_DISABLE` mà không đổi define; hành vi build giữ nguyên. `LocalNetworkUsage` nay compile ở mọi nền tảng (thân sửa plist vẫn
  chỉ iOS); assembly Editor có `InternalsVisibleTo("Hlight.Debug.Hub.Tests")`.

Ghi chú vá bàn phím ảo (sau P6, 2026-12-07) — `Scripts/Panel/SoftKeyboard.cs`, một chỗ chung cho mọi ô nhập của hub:
- **Nút Xong = Enter như bản uGUI.** `ugui-final`: ô đối số (`onSubmit` → RunNow), ô gõ bảng lệnh (`onSubmit` → Submit), ô password (`onEndEdit`), ô nhập row và
  ô số (`onEndEdit`); TMP gọi `onSubmit` khi `TouchScreenKeyboard.Status.Done`. UI Toolkit 6000.3 (đọc IL của `TouchScreenTextEditorEventHandler.DoPollTouchScreenKeyboard`,
  hỏi bàn phím mỗi 100 ms ở lượt cập nhật panel, PreLateUpdate): trạng thái khác Visible → Huỷ thì `RestoreValueAndText`, còn lại lấy chữ của bàn phím; rồi
  `CloseTouchScreenKeyboard` (`active = false`, **bỏ tham chiếu** `touchScreenKeyboard = null`) rồi `Blur`. Xong / Huỷ / chạm ra ngoài thành cùng một FocusOut, và lúc
  FocusOut không còn đọc được trạng thái từ ô. Cách làm: `SoftKeyboard.Tick()` từ `DebugHub.Update` (ScriptRunBehaviourUpdate, trước PreLateUpdate) ghi trạng thái
  của ô đang gõ và giữ tham chiếu bàn phím; FocusOut quyết định bằng hàm thuần `Submits(seen, atFocusOut)`: đã thấy Done → chốt; đã thấy Huỷ / LostFocus → không;
  chưa thấy gì khác Visible → tin trạng thái bàn phím đã giữ đọc lúc FocusOut. Ô chỉ có hành động chốt mới nghe Xong: ô đối số (▶) và ô bảng lệnh (Enter trên dòng
  chọn, bảng phải còn mở); ô chốt-khi-rời-ô (`Ui.OnSubmit`: password, ô nhập row, ô số, ô số của slider widget) vốn đã chốt khi Xong (Xong là rời ô — như `onEndEdit`;
  Huỷ thì chốt chữ lúc vào ô, chỗ gọi bỏ vì không đổi). Ô tìm của trang chỉ nhận phần chữ không bôi. Không có bàn phím ảo (Editor, desktop): `Status` null, không
  đổi gì.
- **Ô password như bị bôi chọn hết — nguyên nhân thật.** `TextSelectingUtilities.SelectAll` đặt `cursorIndex = 0`, `selectIndex = int.MaxValue` (đọc ra kẹp theo số ký
  tự). Ô vào bằng `selectAllOnFocus` (focus bằng code: `FocusNextFrame`) / `selectAllOnMouseUp` (chạm) khi đang trống mang sẵn "chọn hết" đó; gõ phím thật dời con
  trỏ nên không thấy (Editor), nhưng chữ của bàn phím ảo tới bằng `ITextEdition.UpdateText` (không dời con trỏ / vùng chọn khi `hideMobileInput` tắt) → mọi chữ mới nằm
  trong vùng chọn, cả ô nền `--unity-selection-color` (ngọc 35%). Tái hiện trong Play mode Boostrap bằng cách gọi `UpdateText` như bàn phím ảo: `cursor 0, select 3`
  với "123", ảnh thấy `•••` nền ngọc (đúng mô tả lỗi). Không phải màu token: token selection vẫn giữ. Sửa: (1) chữ đổi lúc ô có bàn phím ảo → con trỏ về cuối, không
  vùng chọn (mọi ô gắn `SoftKeyboard`; bàn phím ảo tự giữ chữ và con trỏ của nó, ô của hub chỉ là bản soi); (2) ô password tắt `selectAllOnFocus` / `selectAllOnMouseUp` (ô luôn hiện
  trống, chọn hết vô nghĩa) và `DebugHub.ShowPassword()` mỗi lần hiện: chữ rỗng + `SelectRange(0, 0)` (xoá cả "chọn hết" lần trước để lại, vd. Ctrl+A). Ô nhập row /
  ô số / ô đối số / ô tìm **giữ** chọn hết khi vào ô (TMP mặc định `onFocusSelectAll = true` ở `ugui-final`; bảng lệnh vốn tắt như `ugui-final`
  `onFocusSelectAll = false`) — chỉ bỏ phần vùng chọn ôm chữ mới của bàn phím ảo. Ô password cùng gốc với các ô khác (cùng cơ chế SelectAll), sửa chung ở (1).
- **Chỉ kiểm được trên máy thật (thêm vào 7.7):** (a) Android / iOS báo `Done` cho nút Xong và `Canceled` cho nút Back / Huỷ, `LostFocus` khi chạm ra ngoài — kịch
  bản: ô đối số gõ số + Xong → chạy như ▶; Back / chạm ra ngoài → không chạy, chữ còn; bảng lệnh gõ tên + Xong → chạy dòng đầu; ô password gõ + Xong → mở khoá
  (đúng) / ô đóng + rung (sai). (b) Trường hợp bàn phím đổi trạng thái giữa Update và lượt của UI Toolkit trong cùng frame (Android báo từ UI thread): dựa vào
  `status` của bàn phím đã giữ sau `active = false` còn là `Done` — chưa chứng minh được trên Editor (Editor không có `TouchScreenKeyboard`); hỏng thì Xong thỉnh
  thoảng chỉ rời ô (như trước vá), không chạy nhầm. (c) Ô password / ô số / ô đối số gõ bằng bàn phím ảo: chữ (hoặc `•`) không nền ngọc, con trỏ cuối chữ; hiện lại
  lần sau ô trống. (d) iOS với `hideMobileInput` (mặc định tắt ở hub): không đổi. Test EditMode giả trạng thái bàn phím qua `SoftKeyboard.Status`
  (`SoftKeyboardTests`, 15 ca).

Quyết định sau P2 (theo D2 — UX đích là bus-go; 2026-12-02): bỏ `RepeatButton` / `hub.repeat` / `DebugRegistry.LastCommand`
ngay từ P2 (Gần đây thay thế); P3f làm dòng kết quả **không bấm được** như bus-go; `HelpPage` dùng chữ bus-go — phải
đúng với UI thật khi xong P3.

## 10. Nhật ký thực hiện

- **P0 (2026-12-02):** ảnh mốc uGUI 128 ảnh (`reports/uitk-mainline/before/`, driver `tools/UguiShots/`), `tests.csv`
  (uGUI 738 method / 766 case, UITK 524 / 526), `api.txt` + `panel-api.txt` (Roslyn, `tools/ApiDump.cs.txt`).
  Ảnh ngang chụp 2658×960 qua Device Simulator (Game view báo safe area dọc).
- **P1 (2026-12-02):** `uitk-mainline` từ `harvest/main`; lấy redesign P1 (8ef8e4a, token USS + `Palette` đọc theme) và
  P7 (ffd1de7, font hệ điều hành; bỏ ảnh/plan của redesign); merge `origin/main` (3.1.1 rung khi sai password,
  logcat / nguồn cài trên thread nền) bỏ `HubFont` (TMP) và `FpsOverlay` uGUI (P3f). Cổng: compile sạch cả bus-go,
  531/531 test, Play mode Boostrap mở ô password → mở khoá → bong bóng → panel.
- **P2 (2026-12-02):** lớp logic của `ugui-final` sang `uitk-mainline`: 52 file lấy nguyên (Access, Model, Logs, Features
  logic, Report, Inspect, Pages, Panel không vẽ, Editor; `LogPage` giữ thêm `focusSeq` cho P3f), 9 file merge 3 bên (base thật
  là `c8f6836` = merge-base, tương đương `dc1be1d` cho phần UITK sửa); `DebugHubPanel.Contract.cs` đủ chữ ký panel mà logic gọi
  (tạm / no-op ghi `P3x`, xem mục 8), vỏ `PinDock`, `FpsOverlay`, `LogOverlay`, `HubKeyboard`, `HubCanvases`, phần logic của
  `HubScreen`; bỏ `RepeatButton`. Test: 93 test logic mang sang (+ `PrefsSnapshot`, `RegistryIsolation` không phần font), 1 test
  mới chuyển key 4.0.0 UITK (mọi key UITK đã có trong `HubStore.Legacy`); `tests.csv` chốt status + cột `p2_note`. Cổng: compile
  sạch (package + bus-go), 628 test: 622 xanh, 6 `[Ignore("P3c/P3d/P3f…")]`, Play mode Boostrap mở khoá → bong bóng → trang
  Lệnh (nhóm, `⋯`, tab Log) không exception.
- **P3a (2026-12-02):** khung row trên UI Toolkit: dòng phụ cắt `…` (Gọn 1 dòng / Thoáng 2) + tooltip mô tả đầy đủ (Gọn,
  0,45 s), hover chỉ Gọn (`PointerEnter/Leave`), `…` chỉ hiện khi rê ở Gọn, thụt bậc + vạch (`Indented`), loé khi chạy
  (`FlashOverlay`), lên cò `.Confirms()` thật (`ArmOrRun` + `Arming`, nền đỏ "Bấm lần nữa:", hết hạn 2,5 s, giữ qua lượt vá),
  `DescribeLastRow`, `WithoutRowActions`, dòng ghim chết. Row mới vá được tại chỗ (D3). Test: `RowChromeTests` (11 test),
  phần lên cò của `InlineRowsTests`, `CheatApiTests.Shows_*`, `CommandsFlowTests` theo mục (helper `SectionRows` trong `TestPanel`).
  Nhãn tách chữ của ảnh P0: không port (mục 8). Cổng: compile sạch (package + bus-go); 646 test: 640 xanh, 6 `[Ignore]`
  (P3c ×4, P3d ×1, P3f ×1); Play mode Boostrap: nhóm Shots ở Gọn / Thoáng thụt bậc, WipeSave lên cò rồi tự hạ sau 2,5 s, không
  exception. Ảnh 02a / 02d / 05a của vùng chụp ở cổng P3b (cùng ảnh với row inline).

- **P3b (2026-12-02):** row nhập tại chỗ: stepper −/+ (giữ lặp, Shift ×10, Gọn: cuộn chuột + kéo ngang), ô đối số + ▶
  (`DebugHubIcon.Play`), nút chọn ≤ 4, hàng chọn tham số cuối, chip đặt sẵn (`ChipStrip`, `AttachValuePresets`), hàng chip bộ ghim,
  xuống dòng khi hẹp (flex-wrap); gỡ row tạm của P2 (`AddStepper`/`AddSegments`/`AddArgsAction`). Cổng: compile sạch (package +
  bus-go); 682 test: 676 xanh, 6 `[Ignore]` (P3c ×4, P3d ×1, P3f ×1); ảnh 02a–02d (dọc + ngang) và 05a đã ghép, điền đạt / lệch
  (lệch còn lại thuộc P3c/P3d/P3e); kịch bản 7.4 trong Play mode Boostrap: giữ + 1,2 s (12 → 45, nhả thì dừng, Live tạm dừng lúc
  giữ), kéo ngang 60 px (45 → 35, trang không cuộn; kéo dọc thì cuộn, giá trị đứng), ô đối số Enter / ▶ (Gần đây "Shots.Goto 7" /
  "Shots.Goto 9"), lên cò tự hạ sau 2,5 s; không exception của hub.
- **P3c (2026-12-02):** trang Lệnh: tiêu đề mục / nhóm thật (`AddSection`, `AddAdvanced`, `SectionIds`, `SectionHeaderRow`,
  `IsSectionHeader`, `OpenSection` theo id hoặc tên), chevron `DebugHubIcon.ChevronDown/Up`, sao + chừa cột sao, tóm tắt nhóm, Hệ
  thống mờ cuối trang, khối Nâng cao, Gần đây có icon chạy lại (`AddRecent`), giữ chỗ cuộn khi mở / thu (`ToggleKeeping`), lưới 2
  cột ở Gọn (`WithoutGrid`, `narrow`, `GridMinWindowWidth`, nhãn hẹp một dòng) — vá được tại chỗ. Test: port 43 test bus-go
  (CommandSections, Density lưới, Recents, BuiltinGroup, CheatApi, AdvancedPage, Help, Search, InlineRows, RegistryLint, CommandsFlow
  bản bus-go), 4 test mới, bỏ 3 test UITK cũ (thay bằng bản bus-go), 2 test Tabs dời P3d. Cổng: compile sạch (package + bus-go); 726
  test: 724 xanh, 2 `[Ignore]` (P3d ×1, P3f ×1); ảnh 01a–01e (+ 01a ngang), 04, 05a, 05b, 06 ghép, điền đạt / lệch (lệch còn lại: P3d
  header / cỡ Gọn — lưới chưa hiện trên ảnh dọc, P3e ghim); thêm ảnh `after/p3c-luoi-2-cot-gon-nguong600.jpg` (ngưỡng hạ tạm). Kịch
  bản 7.4 Play mode Boostrap: mở Shots khi Cheat/Booster (phía trên) đang mở → Booster thu, Shots mở, tiêu đề đi từ đáy khung lên
  đỉnh khung (phần mở tràn đáy); chạy lại "Goto 7" từ Gần đây → lên đầu Recents; sao Shots → lên ngay sau Đã ghim / Gần đây, nhóm
  không mở / thu, bỏ sao trả lại; không exception của hub. Kết luận lệch P0 "Gọn 1080 px bật 2 cột": đúng README (mục 8).

- **P3d (2026-12-02):** khung panel: ngăn kéo neo cạnh (Nửa / Toàn, 4 cạnh theo hướng, Đổi phía nhớ theo hướng, vùng an toàn), tay
  nắm kéo / bấm (`SheetGrip`), `SheetHalf` / `SetDetent` / `ApplySheet` / `LowerForNow` / `Back` thật, không còn nền tối; header hai tab
  Lệnh / Log + chấm đếm lỗi + cảnh báo, nút nấc (icon `Keep`), `⋯`, ×, ô tìm của trang Lệnh dưới tab (+ `Ctrl K` ở Gọn), `tabScroll`;
  cỡ cả hub qua `PanelSettings` (Constant Pixel Size, `scale = min(căn(W·H/1080·1920), H/1440) × HubScale`, thay CanvasScaler; `UiScale` / `Density`
  áp thật); bỏ `maxScreenHeight` / `maxWindowWidth`. Test: port `SheetTests` (+ Copy / Dán bộ ghim làm sớm), `HubTabsTests`,
  `DensityTests.SwitchingDensity`, `LogBadgeTests.LogTabBadge_*`, `BrowsePageTests.Tabs_*`, header của `DebugHubPanelTests` /
  `LogViewTests` (gỡ `[Ignore]`), 7 dòng mới (6 test mới + 1 đổi tên); bỏ 15 (pool / prefab / TMP của uGUI, `HubFontTests`, window co theo nội dung, nút Công
  cụ); `chờ P3f` 3 (cần bảng lệnh). Cổng: compile sạch (package + bus-go); 769 test: 768 xanh, 1 `[Ignore]` (P3f); ảnh 01a (dọc + ngang),
  01b Gọn, 08a–08b, 09, 11a–11c, 12 ×16 ghép, điền đạt / lệch (lệch: ảnh ngang to hơn do sàn chữ đo Simulator; nền nút ‹; ghim P3e);
  kịch bản 7.4 Play mode Boostrap: kéo tay nắm lên 40% → Toàn khi thả, bấm → Nửa, kéo về cạnh → đóng (nấc đã lưu vẫn Nửa), Đổi phía
  Dưới ↔ Trên, Gọn ↔ Thoáng + A+ / A− đổi `PanelSettings.scale` và cỡ chữ trên màn đúng công thức; hub vẽ trên Canvas của game
  (30000 > 5000); không exception của hub.

- **P3e (2026-12-02):** ghim + dock: biểu tượng ghim cuối row (`RowPin`, cột riêng, vá tại chỗ), giữ row 0,45 s (Thoáng) / chuột phải → PinMenu,
  tay nắm kéo xếp trong Đã ghim (`PinGrip`, `AttachPinOrder`, số 1–9 ở Gọn, bộ đặt sẵn không tay nắm), icon `Pin` / `PinFilled` / `Grip`; dock
  ghim là lớp `Dock` của HubDocument (`PinDock` không còn vỏ: cột chip cạnh bong bóng, mọc lên / xuống, thu gọn, mờ 0,9 khi rảnh, chip sống
  4 Hz, `.Confirms()` hai lần, ghim chết, `Activate(i)` cho Alt+N); driver ảnh tắt đo cửa sổ editor. Test: port 36 test bus-go (PinDock,
  PinRows, CheatApi bộ ghim), 7 test mới, bỏ 3 (DockWake, CanvasScaler của dock, pool row); sửa `RowChromeTests.Hover_*` (chuột của test
  trước trên panel dùng chung). Cổng: compile sạch (package + bus-go); 812 test: 811 xanh, 1 `[Ignore]` (P3f); ảnh 01b, 02b (dọc), 03a–03b,
  15a–15d, 12 ngang ×8 ghép, điền đạt / lệch; kịch bản 7.4 Play mode Boostrap (giữ row, chuột phải, kéo tay nắm, lên cò hai lần trên chip,
  dock thu / mở / mờ khi rảnh) bằng sự kiện pointer UI Toolkit qua panel; không exception của hub.

- **P3f (2026-12-02):** lớp phủ: bảng lệnh thật (`CommandPalette` ở lớp `Palette` của HubDocument: tìm mờ, tham số sau tên, lên cò, Enter / Shift+Enter
  / Tab / ↑↓ / Esc trong ô gõ, chạm dòng = Enter, chạm nền = đóng, lệnh hub, `ClosePalette` thật); dòng kết quả cạnh bong bóng phía ngược dock, trên
  mép ngăn Nửa neo Dưới, luật Lỗi / Tất cả (`ShowResult` lọc, `ShowReport` không), không chặn chạm, không bấm được (gỡ `ResultClicked`, vạch log);
  ô FPS (FPS + khung chậm nhất mỗi 0,5 s, màu theo mức, chuỗi số dựng sẵn) và ô log nổi ở lớp `Overlay`; ảnh chụp báo lỗi ẩn gốc HubDocument một
  frame (`HubCanvases`); ô password có viền + `•`. Test: port 40 test bus-go (CommandPalette, ResultLine, FpsOverlay, Toast, Sheet, Sending, BuiltinGroup,
  CommandsFlow, DebugHubPanel), 7 test mới, bỏ 6 (toast bấm được / vạch log, SafeBottomInset, KeyHint trùng, bản Result UITK cũ, đổi tên 1); gỡ
  `[Ignore]` cuối cùng. Cổng: compile sạch (package + bus-go); 865 test: 865 xanh, 0 `[Ignore]`; ảnh 07a–07e, 16a–16c, 17, 18a–18b, 19 (dọc × 2 mật
  độ) ghép, điền đạt / lệch; kịch bản 7.4 Play mode Boostrap (gõ trong bảng lệnh + Enter → chạy `goto 30`, Gần đây; Shift+Enter ghim / bỏ ghim;
  lên cò hai lần + hết hạn 2,5 s; Esc; dòng kết quả bong bóng nửa dưới / trên / ngăn Nửa; ảnh chụp báo lỗi mở ra chỉ có màn game; password sai
  không chữ); GC ô FPS 0 B / 100 nhịp; không exception của hub.

- **P3g (2026-12-02):** bàn phím: `HubKeyboard` thật (`IHubKeyReader` / `HubKeyReader` / `HubKey` như bản uGUI; `` ` `` / F1, Ctrl/Cmd+K, `/`, Alt+1–9, Esc
  theo tầng — bảng lệnh → trang → ô tìm → Toàn hạ Nửa → đóng, ↑↓ lặp khi giữ, Enter / Space, ←→, P, Alt+↑↓), `DebugHubPanel.Keys` (dòng chọn theo khoá +
  viền `row__focus`, `FocusRow` / `MoveFocus` / `ActivateFocused` / `StepFocused` / `PinFocused` / `MoveFocusedPin`, Engage / Disengage + `OverWindow` theo
  Sheet, phím trong ô số / ô đối số / ô giá trị / ô tìm ở KeyDownEvent, `ReleaseButtonSelection`), dấu "ô đã dùng phím" thay `MarkKeySubmit`, Enter của bảng
  lệnh Engage, `…` hiện trên dòng chọn ở Gọn. Test: port 17 `HubKeyboardTests` (11 giữ, 6 viết lại: ô hub qua KeyDownEvent, "đang gõ" đưa vào), 6 test mới,
  thêm lại phần FocusRow của `RowChromeTests.MoreButton_*`. Cổng: compile sạch (package + bus-go); 888 test: 888 xanh, 0 `[Ignore]`; ảnh
  `after/p3g-vien-dong-chon-{thoang,gon}.jpg` (dọc 1080×1920, viền ngọc trên Level, Gọn có `…`); kịch bản 7.4 Play mode Boostrap (HubKeyboard thật, nguồn
  phím giả): `` ` `` / F1 mở đóng + Engage; Ctrl+K lúc panel đóng → gõ `goto 7` + Enter (KeyDownEvent tới ô) chạy `Shots.Goto 7`, Enter đọc lại cùng frame
  không làm gì; `/`, ↓ khi ô giữ focus để cho ô, Esc của ô + Esc toàn cục cùng frame chỉ đóng bảng; Ctrl+K hai lần; ↓ tới Run + Enter chạy (loé), Space / → / ←
  trên công tắc, → / Shift+→ trên Level 12 → 23, → / Enter trên nút chọn; Esc: menu → gốc → Nửa → đóng; Alt+1 lúc panel đóng chạy ghim 1, số trơn không; Alt+↓ /
  Alt+↑ xếp ghim (dòng chọn theo), P bỏ ghim; Nửa: mở bằng code chưa Engage (↓ Enter bỏ qua), bấm trong ngăn / tay nắm Engage, bấm ra game Disengage (↓ Space
  Enter P bỏ qua); ô UITK của game và `TMP_InputField` đang gõ → bỏ qua `` ` `` / Ctrl+K / Alt+2 / Esc; Enter trên Level vào ô số (focus thật), `` ` `` bỏ qua,
  ↑ bước, gõ 50 + Esc trả 24 về dòng (Esc toàn cục cùng frame không hạ nấc); nút có focus + ↓ → nhả focus và selection của EventSystem; không exception của hub.
  Phím thật (Input System) chờ user kiểm tay (mục 8).

- **P3h (2026-12-02):** trang Log + trang mới: chip Báo lỗi cuối thanh lọc (`LogView.ReportButton`, mở form `hub.report` chồng lên log), trạng thái rỗng
  đếm hàng log (`LogModel.EntryRowCount`) nên bộ lọc ẩn hết mà còn vạch lệnh vẫn có Bỏ lọc, bỏ `focusSeq` (`LogPage.Build()` như bus-go), item ListView
  trong suốt; header trang như uGUI (`‹` nền vuông, tiêu đề font của hub, `TitleFont` → `GameFont`). Test: port `LogViewTests.ReportChip_*`, 1 test mới
  (Bỏ lọc còn vạch), gỡ chờ `LogDetailPageTests.Footer_*`, bỏ 2 (`FocusSeq_*`, `MissingFocusMarker_*`). Cổng: compile sạch (package + bus-go); 890 test
  (gồm 2 test P3i cùng lượt): 890 xanh, 0 `[Ignore]`; ảnh 05a–05b, 10a–10b, 13a–13f (+ 13a2), 14a–14c ghép, điền đạt / lệch (dòng ghi chú / vạch có
  chữ, 13d có Bỏ lọc — hơn mốc); kịch bản 7.4 Play mode Boostrap: chạm chip Lỗi tắt / bật (17 → 15 → 17 hàng, số vẫn 2), tìm "ads" (5 log), tìm hết →
  "Không có log khớp bộ lọc" + Bỏ lọc → chạm: bỏ lọc + đóng ô tìm, chạm hàng lỗi → chi tiết, Sau / Trước (seq 9 → 10 → 9), Copy (nội dung + stack),
  chip Báo lỗi ẩn khi chưa có kênh → đăng ký `hub.report` giả → chạm: form (title, Gửi; không gửi) → ‹ về log, `⋯` › Xoá → "Đã xoá – chưa có log
  mới", chạm dòng đầu hiện lại 21 log; chuột phải "Run" mở menu ghim; không exception của hub.

- **P3i (2026-12-02):** bong bóng: `HubScreen.SafeArea` cho vùng đứng / vùng X, tắt giữa lúc kéo báo kết thúc kéo (luật bus-go), số trong ô đếm canh trái sát
  icon; driver `BubbleAt` theo đơn vị panel. Test: 2 test mới (`DisabledMidDrag_*`, `DraggingIntoTheTarget_Remembers*` bằng sự kiện pointer). Cổng: compile
  sạch (package + bus-go); 890 test: 890 xanh, 0 `[Ignore]`; ảnh 20a–20b, chụp lại 15a–15d, 16a–16c (cả hai mật độ) ghép, điền đạt / lệch (chỗ bong bóng
  nay khớp mốc); kịch bản 7.4 Play mode Boostrap (sự kiện pointer UI Toolkit, thời gian thật): kéo chậm 300 sang trái → về mép phải, hất nhanh 300 → mép trái
  (lưu Edge 0, along 0,74), hất lên-phải → mép phải kẹp đỉnh (along 1); kéo vào X (X phóng 1,12, captured) → thả: hub ẩn, `EntryVisible` 0; `` ` `` → hiện +
  mở panel, lưu 1; ẩn lại bằng X → thoát / vào lại Play: vẫn ẩn; `` ` `` → hiện → thoát / vào lại Play: hiện; không exception của hub.

- **Cổng chung P3 (2026-12-03):** `rg "// P3" Scripts` rỗng; comment ghi vùng lịch sử (`(P3e)`…) ở Scripts / UI bỏ nhãn vùng, đầu
  `DebugHubPanel.Contract.cs` viết lại (không còn member tạm); gỡ USS + token chết của nút repeat (`.hub-repeat*`, `--hub-repeat*`, bỏ từ P2).
  `tests.csv`: 908 dòng, không còn `chờ P3x` (status: giữ 681, viết lại 173, bỏ 46, helper 8; ghi chú lịch sử "chờ P3x" đổi thành "để P3x (đã xong)").
  Test: 890 case xanh / 0 `[Ignore]` (~855 method) ≥ bus-go 766 case / 738 method; 14 test bus-go `bỏ`, đều có lý do (pool row / RectTransform /
  CanvasScaler / TMP `HubFont` / DockWake của uGUI, 2 trùng thân). Ảnh: chụp lại **cả 128** (6 lượt `Shots.Run`: 01–03, 04–07, 08–11, 12–14,
  15–20 dọc; ngang) + chụp lại 07e / 12 sau khi driver `Data.Clean` trả bong bóng về chỗ mặc định (kịch bản 7.4 của P3i đã lưu mép / độ cao), ghép,
  điền lại cột "đạt / lệch" mọi dòng: 117 đạt, 9 đạt bố cục (Thoáng-ngang to hơn mốc ~1,8× — nghi mốc, chờ user), 2 lệch có chủ đích (ô password).
  Play mode Boostrap không exception của hub.

- **P4 (2026-12-03):** hoà giải tính năng chỉ UITK có: widget trong cây Lệnh (nhóm, Nâng cao, Đã ghim, dock, bảng lệnh, lưới 2 cột), widget đăng ký ghim được như ô đọc
  (`DebugWidget.Readout`, `WidgetReadout`, chip dock / bảng lệnh / menu ghim), vá row mọi loại row mới + luật bỏ nhịp hợp hai luật (test từng điều kiện), GC nhịp Live
  18,1 → 2,6 KB/nhịp (23 row cùng đổi mỗi nhịp; 0,73 KB khi dữ liệu đứng yên), `--hub-focus` mới, gỡ `--hub-toast` / `Arming.Tint`, demo widget vào Hệ thống › Nâng cao, F27 có test Awake thật (`HubStore.Reading`). Test: 13 test mới
  (`LiveRowsTests` 5, `WidgetCommandsTests` 5, `ThemeTokensTests` 2, `LockedDeviceTests` 1), `tests.csv` 921 dòng. Cổng: bus-go biên dịch sạch; 903/903 test xanh (`Hlight.Debug.Hub.Tests`, sau mỗi lượt tối ưu GC); chụp lại 01a–01e, 02a–02d (28 ảnh, dọc + ngang, hai mật độ) và 15a–15d (8 ảnh), ghép, `compare/index.md` cập nhật — row không đổi (02: dồn lên một row vì không còn nhóm `demo`; 15: dock y hệt, chỉ nền game khác); Play mode Boostrap không exception của hub; F27 trong Play mode đạt.

- **P5 (2026-12-07):** tài liệu và version. `package.json` 5.0.0 (mô tả đã có "(UI Toolkit)"; dependency `com.unity.modules.uielements` đã có, `com.unity.ugui` giữ vì `HubDocument` đọc `TMP_Settings` cho font game và `HubKeyboard` nhận ra `InputField` / `TMP_InputField` của game). README: khung của `ugui-final`, sửa mọi chỗ nói uGUI (prefab một `UIDocument` bảy lớp, `PanelSettings` Constant Pixel Size, `sortingOrder`, font hệ điều hành + font game fallback, ô password hiện ra, dòng kết quả không bấm được, không nút repeat, nút Xong của bàn phím ảo), thêm **Mở rộng UI** (bậc 0–3, `Register<T>`, `AddWidget`, ghim widget, demo ở Hệ thống › Nâng cao) và **Đổi style từ project** (bảng token theo vùng từ `UI/Tokens.uss`, có `--hub-focus`). CHANGELOG **5.0.0** gộp (phá vỡ tương thích của cả hai nhánh, Thêm, Thay đổi, Sửa) + "Chuyển từ 4.0.0 uGUI" / "Chuyển từ 4.0.0 UITK"; hai mục 4.0.0 cũ giữ nguyên lịch sử. Không có hằng version trong code. Không chạy Unity / test (chỉ tài liệu).

- **P6 (2026-12-07, phần làm được trong editor bus-go; build thật thay bằng compile script player + test theo quyết định của user):**
  **P6.1 bus-go** — scene `Boostrap`: 0 missing script (8 object + prefab `DebugHub`), 0 `missingReferences`; prefab `DebugHub` chỉ override `password` (chữ của bản cũ,
  chưa có hash — build tự đổi qua `HubBuildProcessor`, không lưu scene) và `autoUnlock.pages` (field hợp lệ; còn 2 dòng thừa `data[1]` khi `size = 1`, mục 8);
  `reporter` / `messenger` để trống (game chưa gắn kênh). `iKit.Cheat.DebugHub.Tests` (`DebugHubCheatBackendTests`) 9/9 xanh. Play mode Boostrap → MainMenu: hub tự mở
  khoá (mạng công ty), mở trang Lệnh, chạm row thật của game qua panel (NavigationSubmit như test): Cheat › Coin "+100 Coin" 560 → 660, Level "Next Level" Level 4 → 5,
  "Prev Level" → 4 (đọc lại bằng `DebugHub.Execute` các ô đọc của game); trả coin 560 bằng `IWallet.Set`; không exception / lỗi của hub trong console (chỉ lỗi sẵn có
  của game: `LoadingPanel TweenAnimation`, `OfferServiceInstaller`); PlayerPrefs của hub sao lưu / trả KHỚP.
  **7.1 consumer compile** — `Tests/Editor/ConsumerApiTests.cs` (7 test): gọi đúng chữ ký đang dùng ở `DebugHubCheatBackend`, `CreativeCapture` (bus-go) và
  `GameplayCheats`, `PrepareCheats`, `HomeUiRouter`, `MouseCursor`, `GameCanvases`, `PlayTestHarness` (ig-harvest-jam, chỉ đọc repo) + API widget 4.0.0 UITK; không
  API nào code game dùng bị gỡ. **API 5.0.0** — `ApiDump` cho HEAD (`api-5.0.0.txt`, 246 dòng, kiểm chéo reflection khớp) so với hợp 4.0.0 (`api.txt`, 268 dòng):
  `api-5.0.0-diff.txt` — bỏ 35 dòng (9 là đổi số enum `DebugHubIcon.Symbol`), **mọi dòng bỏ đã có trong CHANGELOG**, thêm 13 (số enum mới + `Palette` thành thuộc
  tính); CHANGELOG bỏ ý "`DebugHubPanel.AddText` trả `Label`" (internal ở cả hai bản 4.0.0). **P6.3 compile script player** (`CompilePlayerScripts`, Development, ra
  `Temp/DebugHubP6`): Android 183 assembly 0 lỗi; Android + `DEBUG_HUB_DISABLE` 183 assembly 0 lỗi (`HubBuild.Disabled` = `ldc.i4.1`); iOS đỏ do code game
  `InAppReviewHelper.cs` (`Device.RequestReview`) — package soát bằng Roslyn với define iOS (thường / disable, cả Editor + Xcode): 0 lỗi. Lượt iOS lỗi bật
  `EditorUtility.scriptCompilationFailed` làm Play bị chặn: phải `RequestScriptCompilation` (clean, ~25 phút trên máy đang tải) mới vào Play được. **7.6** —
  `HubBuildProcessor.Process` / `LocalNetworkUsage.Needed` / `AddKey` tách ra cho test, `BuildProcessorTests` (4 + 1 chỉ iOS) trên preview scene; `AddKey` chạy thật
  (biên dịch `UNITY_IOS`) trên Info.plist tạm. Test: `Hlight.Debug.Hub.Tests` **914/914** xanh (903 + 11 mới), `tests.csv` 933 dòng. Mục 6: điền F1, F2, F3, F4, F22,
  F26. **Chưa kiểm** (phiên sau / user): build APK / Xcode thật và chạy trên máy (7.7, cả bản `DEBUG_HUB_DISABLE`: scene build không có hub, không request mạng);
  ig-harvest-jam mở trong editor (compile, scene, cheat `Node.Section/Table`, Play mode) — mới đọc code; F23 (SDK rows) và F24 (font tiếng Việt, máy thật) chưa có
  bằng chứng; `CreativeCapture` của bus-go sẽ chụp dính hub UITK — chờ user chọn cách sửa (mục 8 ghi chú P6); con trỏ submodule ở hai project chưa đổi (P6.4).

- **Vá sau P6 (2026-12-07):** GC nhịp Live và test đo thời gian. **GC**: trang Live 23 row (mọi row đổi mỗi nhịp, 3 × 400 nhịp, Play mode Boostrap)
  2,58 → **1,45 KB/nhịp** — đạt ≤ 2 KB (7.5); code hub 2,58 → 1,79 KB đo cùng cách cũ, phần còn lại là sửa bộ đo (`Bench.Prewarm`: chữ demo dựng
  sẵn, trước đây dựng lười trong nhịp đo); đứng yên 0,73 KB không đổi. Thay đổi: `DebugValues.ToText` (vector / màu) và `ParseVector` không cấp
  phát trung gian (bộ đệm + `TryFormat` / parse trên span), tiêu đề nhóm và nhãn chọn ghép vỏ `<noparse>` một lần (`LogText.EscapeInner`),
  `ProgressWidget.Pair`, `DescriptionSample` hằng; chữ hiển thị y nguyên (kiểm tương đương 500.000 mẫu, lệch 0). Chi tiết theo row ở mục 8 "GC nhịp
  Live". **Test**: `ReflectTests.MethodCount_DoesNotBuildNodes` và `TypeFinderTests.Find_ResolvesAFullNameFast` bỏ đo ms, kiểm theo bộ đếm nội bộ
  (`Reflect.MethodCountScans` / `MethodNodesBuilt`, `TypeFinder.ShortNameScans`); quét `Tests/Editor` không còn test nào so thời gian thực (còn chờ có
  hạn 3 s: `TestPanel.PumpUntil`, `SuggesterTests.WaitFor` — chỉ đỏ khi máy treo > 3 s; `SuggesterTests.ANewRequest_SupersedesTheOneStillRunning` ngủ
  50 ms rồi kiểm — máy chậm thì có thể xanh giả, không đỏ giả). Cổng: bus-go biên dịch sạch; `Hlight.Debug.Hub.Tests` **914/914** xanh (hai lượt);
  `tests.csv` 2 dòng → `viết lại`; Play mode Boostrap không exception của hub; PlayerPrefs hub trả KHỚP.
- **Sau P6 — `DebugHub.HideForCapture()` (2026-12-07):** API công khai mới (`IDisposable`) cho code game chụp màn sạch: ẩn gốc
  `HubDocument` qua `HubCanvases.HideAll` tới khi Dispose, không đổi trạng thái panel / bảng lệnh (khác `Visible = false`); lồng nhau được,
  không có hub thì không làm gì. Lý do: `CreativeCapture` của bus-go tắt Canvas dưới `DebugHub`, bản UI Toolkit không còn Canvas nên ảnh dính hub —
  sửa `CreativeCapture` (repo bus-go, chưa commit) sang `using (DebugHub.HideForCapture())`. Thêm 3 test (`SendingTests.HideForCapture_*` 2,
  `ConsumerApiTests.CreativeCapture_HidesTheHubForAShot`); CHANGELOG 5.0.0 > Thêm, README, `api-5.0.0.txt` / `-diff.txt` (C3). Cổng: bus-go biên
  dịch sạch; `Hlight.Debug.Hub.Tests` **917/917** xanh.
- **Sau P6 — bàn phím ảo (2026-12-07):** hai lỗi trên ô nhập, sửa chung ở `SoftKeyboard` (mục 8 "Ghi chú vá bàn phím ảo"). (1) Nút Xong chỉ rời ô → Xong = Enter
  ở ô đối số (▶) và bảng lệnh (dòng chọn); Huỷ / chạm ra ngoài / không bàn phím ảo không chạy; ô chốt-khi-rời-ô (password, ô nhập row, ô số) vốn đã chốt.
  (2) Ô password như bị bôi: `SelectAll` của UI Toolkit (`selectIndex = int.MaxValue`) ôm chữ của bàn phím ảo (`UpdateText`) → chữ đổi khi có bàn phím ảo thì
  con trỏ về cuối; ô password tắt chọn hết, `ShowPassword()` xoá chữ + vùng chọn mỗi lần hiện. Test: `SoftKeyboardTests` (15 ca) + `TestPanel.FocusIn`;
  `Hlight.Debug.Hub.Tests` 917 → **932/932** xanh; `tests.csv` +6 dòng. Play mode Boostrap (giả trạng thái bàn phím qua `SoftKeyboard.Status`, chữ qua `UpdateText`
  như bàn phím ảo): trước vá `•••` nền ngọc, sau vá `••••` + con trỏ không nền; password Xong (sai) → ô đóng, hiện lại trống; Huỷ → đóng không rung; bảng lệnh Huỷ →
  còn mở, Xong → chạy, đóng. Ảnh 19 (Gọn / Thoáng) chụp lại, `compare/index.md` ghi chú. Không exception của hub; PlayerPrefs hub trả KHỚP; scene không dirty.
  Chờ máy thật (7.7): bàn phím thật báo Done / Canceled / LostFocus đúng, trạng thái giữ sau `active = false`.
- **Chụp lại 9 ảnh mốc uGUI Thoáng-ngang (2026-12-07):** `ugui-final`, Simulator 2658x960, hệ số thật 1,0 (`scaleFactor` 0,5). Không phải chụp nhầm Gọn: mốc cũ bị sàn chữ `HubScale` (cửa sổ editor nhỏ) đẩy lên 1,25 cho cả hai mật độ. uGUI ngang nhỏ vì prefab dùng CanvasScaler Expand (theo chiều cao), UITK dùng căn(W·H/…) = 1,109 → to hơn ~2,2×. Chi tiết `before/index.md`; `compare/index.md` 9 dòng cập nhật. Không sửa code UITK; PlayerPrefs hub trả KHỚP.
- **Sau P6 — cỡ màn ngang (2026-12-07, user: "hài hoà, không over-engineer, không phải bám uGUI"):** `HubScale.ScreenUnit` =
  min(căn(W·H/1080·1920), H / `MIN_CANVAS_HEIGHT` 1440). Trung bình nhân giữ chữ cùng cỡ khi xoay máy và đẹp ở màn dọc (giữ; dọc 1080×2160 1,06,
  uGUI Expand 1,0), nhưng màn ngang chỉ còn ~3 dòng (2658×960: 1,11); uGUI Expand thì ngang 0,5 — chữ bằng nửa chữ dọc. Trần cho ngang 0,67 (2400×1080:
  0,75): chữ ~2/3 chữ dọc, ~7–8 dòng Thoáng; màn dọc không đổi, iPad ngang 1,07 thay 1,23. Comment "match 0,5 như uGUI" sai (prefab uGUI là Expand) đã sửa.
  Test `HubDocumentTests.ScreenUnit_GeometricMean_CappedByMinCanvasHeight` (7 case). Ảnh ngang của `after/` chụp lại sau.
- **Sau P6 — chụp lại ảnh ngang (2026-12-07):** 18 ảnh `after/*-ngang.jpg` (01a, 02a–d, 12 × Thoáng/Gọn) chụp lại với công thức cỡ mới (Simulator 2658×960, 0,67). Thoáng: ~7 dòng thấy được (02b: 7 + 1 dòng cắt đáy; 01a: Đã ghim + 6 nhóm + Adjust), to hơn mốc uGUI ~1,33× (trước ~2,2×); Gọn nhỏ hơn mốc ~0,6×. Không chữ cắt / chồng / tràn ở ngăn Nửa / Toàn / Đổi phía; 0 sự cố hub. Dòng ngang trong `compare/index.md` cập nhật. Ảnh dọc không chụp lại (không đổi). Hai ảnh `p3d-12-…-khong-san` driver không còn tạo, giữ nguyên.
- **Sau P6 — kiểm máy và UX Duyệt (2026-12-08):** Dev build 29cc83b trên Xiaomi: treo đóng app đã hết (3/3), ngăn kéo trượt / kéo / hất / lò xo đạt, SurfaceFlinger không khung > 20 ms. Sửa "Coin" không cập nhật (`RefreshLater` sau lệnh hành động); Duyệt: `SearchRank`, trang assembly liệt kê type, chip Giá trị / Method, tìm cả method, trang static chỉ member static; mỗi tab giữ chồng trang riêng + nút Log ở header nhảy tới vạch `› lệnh`; kéo ngăn từ header / đầu danh sách (`SheetPull`). Kiểm máy chiều 08/12 đạt. 989/989.
- **Review trước release (2026-12-09):** ba góc nhìn (dev, QA, người dùng không làm kỹ thuật) + vòng phản biện chéo. Sửa trong package: (1) **bảo mật** — tự mở khoá chỉ nhận trang ở mạng riêng (10/8, 172.16/12, 192.168/16, fc00::/7; tên miền phân giải rồi kiểm mọi IP), trang IP công khai bị bỏ không gửi request, Inspector báo đỏ, build cảnh báo (cấu hình bus-go trỏ trang đăng nhập GitLab công khai từ 1.0.4); password tối thiểu 12 ký tự ở Inspector; (2) `RefreshLater` sau lệnh làm Gần đây chèn / đảo dưới ngón tay → Gần đây chốt theo lần dựng do điều hướng (`DebugHubPanel.Refreshing` / `RecentShown`); (3) bảng lệnh Mở Log / Công cụ dev về gốc tab; vạch `› …` chỉ cho method của bộ Duyệt; nút Log bỏ qua vạch của `DebugHub.Execute` từ code; trang static rỗng / field null có dòng giải thích (`Cursor.Static`); `SheetPull` nghe `PointerCancelEvent`; os_log cùng mốc giờ không mất; gõ sai password viền đỏ 0,4 s; chip lọc log tắt có viền; chip Giá trị / Method nhớ ở `HubState`. README: `DeleteAll` không khoá máy trong phiên, giới hạn `HubBuildProcessor` (prefab trong bundle), trần màn ngang Thoáng (user chọn giữ). Phía project (chưa làm): đổi trang tự mở khoá sang LAN, đổi password (chữ cũ nằm trong APK ≤ 1.2.7), `.Confirms()` cho cheat phá huỷ (`[Cheat]` của com.ikit.cheat chưa hỗ trợ), `CreativeCapture` dừng giữa chừng để hub ẩn. 1017/1017, `tests.csv` thêm 63 dòng.
- **Ngoại lệ Ip Allowlisted (2026-12-09):** GitLab công ty có IP công khai nhưng chỉ mở cho máy trong công ty, nên luật "chỉ mạng riêng" làm máy công ty hết tự mở khoá. Thêm `AutoUnlock.Page.ipAllowlisted` (tắt sẵn): tick + url `https://` thì không xét IP của host (chứng chỉ xác nhận server; `http://` vẫn bị luật mạng riêng). Inspector luôn cảnh báo vàng nhắc thử từ 4G, build log nhắc. 1020 test.
- **Sàn password 12 → 10 ký tự (2026-12-09):** user thấy 12 là quá tay cho menu cheat. 10 ký tự chữ thường + số ≈ 3,7·10^15 khả năng, cỡ vài trăm năm một GPU với 20 000 vòng PBKDF2; vẫn chặn kiểu `busgo123`.

## 9. Cách chạy (đề xuất)

Việc dài, cần user duyệt giữa chừng (ảnh, máy thật) → **một phiên riêng** chạy tuần tự P0 → P6, mỗi phase dừng ở cổng
để user xem. Trong phiên đó:

- P0.2–P0.3, chụp ảnh 7.3 và ghép ảnh, điền `tests.csv`: subagent Sonnet, effort medium (việc làm theo khuôn).
- Đọc / liệt kê (API, test, key UITK): subagent Haiku hoặc Sonnet, effort low.
- P1–P4 (merge, viết lại UI UITK, vá row, bàn phím): Opus, effort high — nhiều bẫy UITK và quyết định thiết kế.
- P5 tài liệu: Sonnet, effort medium.

Ước lượng: P0 S, P1 S, P2 M, P3 L×(a–i: ~6–8 phiên), P4 M, P5 S, P6 M + thời gian máy thật của QA.
