# Redesign UI/UX (spec ⑧) — Plan refactor

**Goal:** đưa hub về thiết kế trong spec ⑧ (`Documentation~/specs/2026-10-20-ui-redesign-design.md`, mockup canvas
**Debug Hub Redesign**) mà không đổi model, `NodeRenderer`, API public hay hành vi bubble.

**Cách đi:** token trước, nhìn sau, điều hướng sau cùng. Mỗi phase để lại hub chạy được, test xanh, chụp `HubShots` so được
với phase trước — dừng ở phase nào cũng không dở dang.

**Tech:** Unity 6000.3, UI Toolkit runtime, NUnit EditMode qua `unity cmd`. Baseline: test xanh ở 28eaa51 (chạy lại ở P0
để có số đúng; batchmode `-runTests` có 4 đỏ môi trường — chạy trong Editor).

## Ràng buộc chung

- Chỉ sửa trong `Packages/com.hlight.debug-hub`. Nhánh mới `redesign` trong repo package, cắt từ `main` 28eaa51.
  **Commit chỉ khi user bảo**; không push.
- Trước mỗi phase: `git -C Packages/com.hlight.debug-hub status -sb` đúng nhánh, cây sạch (user hay đổi nhánh giữa phiên).
- Trước `recompile`/`run_tests`: `unity cmd --project-path . editor_status` phải `"playMode":"stopped"`.
- USS: px theo canvas 1080; màu chỉ qua `--hub-*`; `var()` chỉ cho giá trị đơn; selector đè control Unity bắt đầu `.hub `;
  không `:hover`. C#: style qua class, `style.*` inline chỉ cho giá trị tính lúc chạy (vị trí, % fill) như hiện nay.
- Test đổi theo **chủ đích** của phase, không nới cho qua: test ghim giá trị cũ thì sửa sang giá trị mới kèm lý do trong
  commit; test ghim hành vi thì phải giữ xanh không sửa.
- Chụp trước/sau mỗi phase bằng `Tests/Editor/HubShots.cs` (Play mode, `Application.runInBackground = true` qua eval,
  trả lại sau).

## Tiến độ

- **P0 xong** 2026-10-20: nhánh `redesign` từ 28eaa51, 526/526 xanh, ảnh `reports/redesign/before/`.
- **P1 xong** 2026-10-20 (chưa commit): `DebugHub.uss` thành chỉ mục `@import` 7 file — prefab và `HubDocument` không phải
  sửa; mọi màu literal về `Tokens.uss`; `Palette` thành property đọc `--hub-*` qua `CustomStyleResolvedEvent` + sự kiện
  `Changed` (panel đang mở xin một nhịp dựng lại); bảng màu mới. 527/527 xanh (thêm `ThemeOverride_AlsoRecolorsRichText`;
  sửa màu ghim ở `LogViewTests`, `WidgetTests`). Ảnh `reports/redesign/p1/`. Học được: Linear color space làm nền alpha
  mỏng đậm lên — nền soft là màu đặc trộn sẵn.
- **P2 xong** 2026-10-20: mô tả là `row.desc` riêng; ô đầu (`AttachLead` ▶/thùng rác + `row--danger`/thư mục,
  `AttachLeadingToggle` cho sao gốc — thay `AttachTrailingAction`); `AddSection` thay row chữ `<b>…</b>` ở Commands,
  Objects, Help, LogDetail, folder inline; `Regroup()` gán `row--grouped/-start/-end` sau mỗi lần dựng (cây phẳng); giá
  trị chỉ đọc / enum ≤ 16 ký tự cùng dòng (`Fits`), ô số chạy tại chỗ cùng dòng (`row--inline`, chỉ khi có `onSubmit` —
  trang tác vụ giữ xếp dọc tới P4). Icon mới Play/Trash/Folder. `TestPanel.LabelsOf` đọc nhãn + mô tả + chữ phụ; 3 test
  mới. 530/530. Camera: 12 member thấy đủ (trước 8) — hụt mốc ≥ 13 một dòng. Ảnh `reports/redesign/p2/` (+ cảnh `folder`).
- **P3 xong** 2026-10-20: `DebugHubPanel.Tabs.cs` — `HubTab` (Commands/Log/Objects/Browse), 4 stack, `stack` thành
  property của tab đang mở (mọi Push/Pop/Replace giữ nguyên); `SelectTab` (tab khác = đỉnh stack của nó, tab đang mở = về
  gốc), `OpenTab` (bấm dòng kết quả → gốc tab Log, không chồng lên Lệnh). Bỏ `AdvancedPage`, nút Log/Advanced ở header;
  `?` thành icon; dòng đường dẫn/address dời lên trên tiêu đề (cả cột bấm-copy); ô tìm luôn mở ở gốc Lệnh. Tab bar ẩn khi
  trang có footer; trang không footer cao cố định 85% (`ApplyChrome` sau dựng/vá). Chấm đỏ lỗi trên tab Log (ẩn khi đang
  ở tab Log). Repeat lệnh `.Confirms()` chuyển về tab Lệnh trước. Test: `TabsTests` (7) thay `AdvancedPageTests`; test
  chiều cao window dùng trang có footer. 534/534. Ảnh `reports/redesign/p3/` (ảnh log chụp trước khi ẩn chấm đỏ ở tab Log).
- **P4 xong** 2026-10-20: nút chính của Params / Xác nhận (Commands + Inspect) / Gán / Lưu biến / Nhập address xuống footer
  (`ShowBar`); `DebugHubBar` ẩn nút phụ không có chữ, biến thể `danger`, `SetPrimaryEnabled`. Trang tham số: nút Chạy mờ khi
  còn ô sai (kiểu kiểm được ngay), dòng "Lệnh sẽ chạy" mã hoá như nút repeat ghi. Ô rộng có `row.error` dưới ô. Chưa làm:
  chip kiểu cạnh nhãn (placeholder đã ghi kiểu), copy dòng "Lệnh sẽ chạy". `TestPanel.ClickRowContaining` bấm cả nút footer.
  535/535. Ảnh `reports/redesign/p4/` (+ cảnh `confirm`).
- **P5 xong** 2026-10-20: chip bật = nền theo mức / viền accent (Unity, Gộp — class `chip--toggle`), tắt = viền xám chữ mờ
  (bỏ opacity 0.45); row log có vạch màu mức `log-row__level` + nền nhạt cho cảnh báo; đang chọn = nền accent nhạt + vạch
  accent; viên "N log mới" dời lên trên tab bar. Chi tiết log: frame engine liền nhau gộp một dòng "N frame engine – …",
  bấm là mở (`LogDetailPage.ShowEngineFrames`, nhớ trong phiên), có dòng "Gộp frame engine". Chưa làm: tag native thành
  chip, font mono cho giờ (chờ P7), đo lại `ROW_HEIGHT` (giữ 176 tới P7). +1 test. 536/536. Ảnh `reports/redesign/p5/`
  (chụp trước khi dời viên "log mới").
- **P6 xong** 2026-10-20: toast = icon ✓/✕ trong ô tròn · chữ kết quả (`DebugHubToast.Text`) · "Log ›"; entry viền 2 px
  trong cỡ cũ 158; repeat viền accent 2 px (bỏ viền tối 3 px của uGUI). Vị trí/kích thước bubble và repeat không đổi.
  HubShots thêm cảnh `toast`. 536/536. Ảnh `reports/redesign/p6/` (bộ đủ nhất hiện tại).
- **P7 code xong 2026-10-20 — CHƯA qua cổng máy thật.** `HubDocument.systemFont` (mặc định bật): thử Roboto → SF Pro Text →
  Helvetica Neue → Segoe UI → Noto Sans (lọc trước bằng `Font.GetOSInstalledFontNames`, khỏi warning), font game làm
  `fallbackFontAssetTable` và vẫn dùng cho tiêu đề; gốc có class `hub--system-font` thì `--hub-font` 48 / `--hub-font-detail`
  40, không thì giữ 54/46. `HasGlyph` tra font đang vẽ kèm fallback. Editor (Windows) ra Segoe UI. 537/537. Ảnh
  `reports/redesign/p7/`. **Còn phải làm:** chạy bước 4 của P7 trên Redmi K70 Pro + một iPhone; trượt thì tắt `systemFont`
  trên component (không cần revert code). `ROW_HEIGHT` log giữ 176 — đo lại sau cổng.
- **P8 xong** 2026-10-20: `RecentCommands` (RAM, 5 lệnh, hiện 3; cùng dòng lệnh thì dời lên đầu; lệnh đã rụng tự bỏ) ghi
  ở `CommandsPage.RunNow`; gốc Commands có mục "Vừa chạy" (▶ chạy lại / thùng rác đỏ nếu `.Confirms()`, mô tả "vừa xong ·
  lỗi…") rồi "Tất cả". Bấm = `CommandsPage.Run` (vẫn qua xác nhận). `TestPanel.Build` xoá danh sách (static). +6 test.
  543/543. HubShots thêm cảnh `root-recent`.
- **P9 (phần không cần máy) xong** 2026-10-20: ảnh `reports/redesign/after/` + 6 ảnh ghép `compare-*.jpg`, báo cáo
  `reports/redesign.md` (đo theo T1–T6); README (bảng row, Panel/tab, theme, font, log, "Objects và Duyệt"), CHANGELOG
  5.0.0, `package.json` 5.0.0 (2026-10-23 user bảo hạ: `package.json` 3.0.0, xoá hẳn CHANGELOG.md). 543/543. **Còn:** cổng máy thật của P7 + checklist máy thật của P9 (xem cuối báo cáo).

## P0 — Mốc (0.25 ngày)

1. Tạo nhánh `redesign`; chạy toàn bộ test, ghi số pass.
2. `HubShots` chụp bộ "before" vào `Documentation~/reports/redesign/before/`.

**Xong khi:** có số test và 10+ ảnh mốc.

## P1 — Token hoá + tách USS (0.75 ngày) — *chặn mọi phase sau*

Không đổi nhìn ở bước 1–3; bước 4 mới đổi màu.

1. **Tách `UI/DebugHub.uss`** (373 dòng) theo vùng: `Tokens.uss` (biến), `Base.uss` (reset control, icon, `.hub-layer`),
   `Panel.uss` (overlay, window, header, footer, scroll), `Rows.uss`, `Log.uss`, `Overlay.uss` (toast, entry, dismiss,
   repeat, password), `Widgets.uss`. `HubDocument` nạp danh sách theo thứ tự, `themeOverride` vẫn nạp **sau cùng**.
   Mục đích: P5/P6 làm song song không đụng cùng file.
2. **Mọi literal màu thành biến** (~25 chỗ: toast, entry, dismiss, repeat, back/close, `row__more`, badge, log bar, chip
   warn/error, `log-row--error`, divider log, message, repeat chip, marker rule, pill, cursor/selection, swatch border,
   nền `:active`). Giá trị giữ y cũ.
3. **`Palette` đọc theme:** `HubDocument` nghe `CustomStyleResolvedEvent` trên root, đọc `--hub-good/warn/bad/dim/muted/
   favorite` + `--hub-engine-frame`, `--hub-mark` (thay `LogDetailPage.ENGINE_FRAME`, `LogText.MARK`) vào `Palette`;
   hằng hiện tại là mặc định trước khi style resolve. Sửa chỗ dùng hằng `const` (`Palette.BAD`…) sang property.
4. **Đổi giá trị sang bảng spec §3.8** (bad, switch-off, divider, text-2/3, primary, danger mới…).

**Test sửa:** màu ghim ở `LogViewTests:198-200,217` (icon + marker), `LogDetailPageTests:211` (`<color=#E8B04B>`) — sang
màu mới. `HubDocumentTests` (thứ tự sheet, ThemeProbe thắng) phải xanh **không sửa**. Thêm test: ThemeProbe đổi `--hub-bad`
→ chuỗi `<color>` của Palette đổi theo.
**Xong khi:** `rg "#[0-9A-Fa-f]{6}|rgba\(" UI/*.uss` chỉ còn trong `Tokens.uss`; `rg '"#[0-9A-F]{6}' Scripts` chỉ còn giá
trị mặc định trong `Palette`.

## P2 — Row: giải phẫu, nhóm, giá trị cùng dòng (1.5 ngày)

Files: `Panel/DebugHubRow.cs`, `Panel/DebugHubPanel.Rows.cs`, `Panel/NodeRenderer.cs`, `Panel/DebugHubPanel.cs`
(lượt sau dựng), `Panel/DebugHubPanel.Patch.cs`, `Rows.uss`, các `Pages/*` đang dùng row chữ `<b>…</b>` làm tiêu đề mục.

1. **Mô tả tách Label:** `.row__desc` (1 dòng, `text-overflow: ellipsis`) thay `label + "\n<size=90%>…"`
   (`Rows.cs:416-418`). Trang Params vẫn hiện mô tả đủ.
2. **Leading slot** `.row__lead` + `DebugHubIcon` mới `Play`, `Trash`, `Folder` (thêm vào `DebugHubIcon.Symbol`, có test
   điểm trong ±0.5 như các icon khác). Action → Play; `.Confirms()` → Trash + class `row--danger`; thư mục (không ở gốc)
   → Folder. Row giá trị không leading.
3. **Kind `section`** (`AddSection(title, count?)`) thay các row chữ `<color=…><b>Yêu thích</b>` / `<b>Giá trị</b>` /
   `<b>Object</b>`, nhóm của Help.
4. **Nhóm = class, cây phẳng:** sau `BuildContent` và sau mỗi lượt vá, một hàm `Regroup()` đi qua con của content:
   chuỗi row liền nhau không phải `section`/`text` → `row--grouped`, đầu chuỗi `row--group-start`, cuối `row--group-end`.
   USS: row trong nhóm `margin-bottom: 0`, `border-radius: 0`, divider dưới; start/end lấy lại bo góc.
5. **Giá trị cùng dòng:** `AddCopyRow` (giá trị đơn chỉ đọc) và `AddField` cho số/char → nhãn trái, giá trị/ô nhập phải,
   row 132; `string` và kiểu còn lại giữ xếp dọc. Enum: `difficulty   Normal ›` (giá trị là trailing, bỏ `label:  <b>…</b>`).
6. Gốc Commands: sao sang leading (`AttachTrailingAction` → `AttachLeadingToggle`).

**Test sửa:** `CommandsFlowTests:95` (`"takeint\n"` → nhãn `takeint` + `desc`), `:107-113,127` (detail compact/sao),
`DebugHubPanelTests:124,148,252,467-468,484-492,820-824` (row giá trị 172, ô nhập ≤240, nhãn trên/ô trái của `⋯`),
`NodeRendererTests:89-91`, `WidgetTests:366-406` (widget inline vẫn phải bên phải nhãn và ≤46% — giữ ý, sửa số nếu
padding đổi), `ObjectsPageTests:128`, `AdvancedPageTests:38`, `HelpPageTests`. Giữ **không sửa**: `LivePatchTests`
(vá theo kind + nhãn), `RowCount = childCount`.
**Xong khi:** trang Camera thấy ≥ 13 member (đang ~9) trên 1080×2400; ảnh so trước/sau.

## P3 — Header một dòng + tab bar + stack theo tab (1.5 ngày) — *sau P2*

Files: `Panel/DebugHubPanel.Layout.cs`, `Panel/DebugHubPanel.cs`, `Panel/DebugPage.cs`, `Pages/AdvancedPage.cs` (xoá),
`Pages/CommandsPage.cs`, `Pages/ObjectsPage.cs`, `Pages/BrowsePage.cs`, `Pages/HelpPage.cs`, `DebugHub.cs`
(`OpenLog`, `Show`), `Panel.uss`.

1. **Header:** cột chữ = `Button#Subtitle` (dời lên trên tiêu đề, cỡ caption, vẫn bấm-copy) + `#Title`; công cụ: Search,
   `More` (trang có), `Help` (chỉ gốc Lệnh), Close. Bỏ `Log`/`Advanced` khỏi header. Gốc Lệnh: hàng tìm luôn mở.
2. **`DebugPage`:** bỏ `ShowTools`; thêm `Tab` (Commands/Log/Objects/Browse) và `Task` (có footer → ẩn tab bar, cao theo
   nội dung). `FixedHeight` = không phải `Task`.
3. **`#Tabs`** (4 `Button#Tab{Name}` + icon + nhãn; `Log` có `#Badge` dời từ header) giữa scroll và footer. Bấm tab khác =
   hiện đỉnh stack tab đó; bấm tab đang mở = về gốc tab.
4. **Stack theo tab:** `Stack<PageState>` → `Dictionary<HubTab, Stack<PageState>>` + `current`. `Push` vào tab của trang
   hiện tại; `Pop` rỗng ở gốc tab = đóng panel (như hiện); `Close` giữ tất cả; `OpenLog` = chọn tab Log rồi push/replace
   như `DebugHub.cs:358-360`; `ShowFromRoot` = gốc tab Lệnh.
5. Xoá `AdvancedPage`; Objects và Duyệt (Assemblies) thành gốc tab.

**Test sửa:** field phản chiếu `advancedButton`, `logButton`, `logBadge`, `searchRow`, `subtitle` (`TestPanel.Field`) —
đổi tên theo field mới; `DebugHubPanelTests:92,309,513-522,806` (header cùng dòng, hàng tìm dưới tiêu đề, 85%),
`LogViewTests:92`, `LogDetailPageTests:151-157` (footer đáy window − 18), `AdvancedPageTests` (xoá/chuyển sang test tab),
`CommandsFlowTests:373,408` (`BG`, `Back`). Thêm test: đổi tab giữ vị trí; bấm tab đang mở về gốc; `OpenLog` từ trang sâu
của Lệnh rồi bấm tab Lệnh quay đúng trang cũ; đóng/mở giữ tab đang chọn.
**Xong khi:** từ `prefs › set` xem log rồi quay lại `prefs › set` = 2 chạm (đang 4+).

## P4 — Trang tác vụ (1 ngày) — *sau P3, song song được với P5/P6*

Files: `Pages/ParamsPage.cs`, `CommandsPage.cs:175-185` + `NodeRenderer.cs:275-280` (Xác nhận), `Pages/ActionsPage.cs`
(Gán, Lưu biến), `Pages/ObjectsPage.cs:65-82` (Nhập address), `Panel/DebugHubBar.cs`, `Rows.cs AddField`.

1. Nút chính rời khỏi danh sách xuống footer (`ShowBar`); `DebugHubBar` thêm biến thể `danger` và `disabled` khi còn ô lỗi.
2. Ô nhập trang tác vụ: nhãn + chip kiểu trên ô; lỗi parse thành `Label.row__error` dưới ô (thay chỉ đổi màu chữ).
3. "Lệnh sẽ chạy": Label mono ghép từ path + đối số đã quote đúng `DebugValues.SplitArguments`; bấm copy.
4. Xác nhận: tiêu đề "Xác nhận", icon theo `row--danger`, footer `Huỷ` | `Chạy` (danger).

**Test sửa:** chuỗi "Chạy"/"Huỷ"/"Gán"/"Lưu"/"Mở" giờ nằm ở `Footer` chứ không phải row; `row__input--invalid` giữ.
Thêm test: chuỗi preview chạy lại qua `DebugHub.Execute` ra cùng kết quả.

## P5 — Log (1 ngày) — *sau P1, song song với P2–P4 nếu tách file*

Files: `Logs/LogView.cs`, `Logs/LogRowView.cs`, `Pages/LogDetailPage.cs`, `Log.uss`.

1. Chip: bật = nền màu mức (`chip--on`), tắt = viền (`chip--off` giữ tên, đổi nhìn).
2. Row: `.log-row__bar` 3 px màu mức (thay `__selected` 8 px; chọn = nền accent nhạt), message ≤ 2 dòng, meta mono, `×N`
   sang phải; tag native → `Label.log-row__tag`.
3. `ROW_HEIGHT` đo lại sau P7 (font) — tạm giữ 176 nếu P7 chưa làm.
4. Chi tiết: frame engine liền nhau gộp một row "N frame engine" + công tắc hiện (nhớ trong phiên); frame game: tên + vị
   trí accent.

**Test sửa:** `LogViewTests:81-159,357-429` dùng `LogView.ROW_HEIGHT` (tự theo hằng), `:184-245` (class message/meta/
marker giữ tên), `LogDetailPageTests` ("… còn 40 frame" — đếm frame sau gộp).

## P6 — Ngoài panel (0.5 ngày) — *sau P1, song song*

Files: `Panel/DebugHubToast.cs`, `DebugHubEntry.cs`, `RepeatButton.cs`, `Overlay.uss`. **Không** đổi vị trí/kích thước
bubble và cách repeat bám entry (T6) — chỉ màu, viền, cỡ chữ.

1. Toast: `#ToastIcon` (Check/Close theo ok/lỗi) + `Label.hub-toast__command` mono + kết quả + `Label.hub-toast__open`
   "Log ›".
2. Entry/repeat: viền mảnh theo token, bỏ viền tối 3 px của repeat (di sản uGUI).

**Test sửa:** `ToastTests` (font ≥ 48, cao ≤ 288 — giữ ý), `RepeatTests:98,128-138` giữ xanh không sửa.

## P7 — Font nội dung từ OS (1 ngày + máy thật) — *có cổng, làm sau cùng phần nhìn*

Files: `Panel/HubDocument.cs`, `Tokens.uss`.

1. `HubDocument.Font()` → `ContentFont()`: thử lần lượt họ font theo nền tảng bằng
   `FontAsset.CreateFontAsset(familyName, styleName)`; được thì gắn font game vào `fallbackFontAssetTable`; không được thì
   dùng font game như hiện nay (log cảnh báo một lần). Tiêu đề `.hub-header__title`, tab đang chọn dùng font game qua
   `-unity-font-definition`.
2. Cỡ chữ theo spec §3.8 (`--hub-font` 48, `--hub-font-detail` 40, thêm `--hub-font-caption` 34, `--hub-font-mono` 36).
3. Đo lại `LogView.ROW_HEIGHT`.
4. **Cổng máy thật** (Redmi K70 Pro, một iPhone): đủ dấu tiếng Việt ở log + nhãn; thời gian tạo font lần đầu; bộ nhớ atlas
   sau 5 phút cuộn log; chữ không nhoè ở cỡ caption. Trượt → revert phase này, cỡ chữ về 54/46.

**Test sửa:** `DebugHubPanelTests:484-492` (font row/ô ≥ 54 → ≥ 48 kèm lý do: font OS x-height lớn hơn display font).

## P8 — Gốc Lệnh: "Vừa chạy" (0.5 ngày) — *tuỳ chọn*

`RepeatButton` hiện nhớ 1 lệnh. Thêm ring 5 lệnh (lệnh + kết quả + giờ) trong RAM, mục "Vừa chạy" 3 dòng ở gốc Lệnh,
nút chạy lại đi cùng đường với repeat (`.Confirms()` vẫn qua trang xác nhận). Không lưu PlayerPrefs (lệnh có tham số có
thể không hợp lệ ở phiên sau).

## P9 — Nghiệm thu (0.5 ngày)

1. `HubShots` bộ "after", ghép trước/sau vào `Documentation~/reports/redesign.md`.
2. Checklist máy thật: bàn phím ảo che ô đang gõ?, cảm giác kéo/cuộn, tab bar trong vùng ngón cái, tương phản ngoài
   nắng, chạm ≥ 48 pt.
3. Cập nhật README (bảng row, Theme Override + danh sách biến), Help (bỏ mục "Đọc một dòng" phần màu chữ), CHANGELOG.
   ~~Bump 5.0.0, CHANGELOG~~ — user không muốn nhảy version cao và không dùng changelog: `package.json` 3.0.0, đã xoá CHANGELOG.md.

## Thứ tự & song song

```
P0 → P1 ─┬─ P2 → P3 → P4 ─┬─ P7 (cổng máy) → P9
         ├─ P5 ────────────┤
         └─ P6 ────────────┘        P8 bất kỳ lúc nào sau P3
```

P5 và P6 đụng file riêng (`Logs/*`, `Log.uss` / `Toast`, `Entry`, `Repeat`, `Overlay.uss`) nhờ bước tách USS ở P1 — chạy
được ở phiên riêng song song với P2–P4. P2/P3/P4 cùng đụng `DebugHubPanel*` và `Rows.uss` → tuần tự.

Tổng ~8 ngày công + một vòng thử máy thật.
