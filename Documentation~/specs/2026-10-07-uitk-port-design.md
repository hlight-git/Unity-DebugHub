# Spec ⑤ — Port lớp UI sang UI Toolkit để so với bản uGUI

Ngày: 2026-10-07. User đã duyệt trong chat (3 mảng: cách dựng bản thử, tiêu chí đo, thiết kế). Unity 6000.3.21, URP,
project chỉ bật Input System.

## 1. Mục tiêu

Dựng một bản hub chạy UI Toolkit đủ ngang bản uGUI 3.1.0, rồi **đo** hai bản bằng cùng một bộ đo để chọn một. Lý do
xét đổi: thêm một kiểu row hiện phải sửa prefab 480 KB + template + toán RectTransform (đường kẻ ngăn nhóm cho
`.Priority` đã hoãn vì vậy), và đợt 2 (ảnh/video + progress) sẽ cần thêm widget.

- Thắng → merge nhánh `uitk`, xoá bản uGUI. Thua → xoá nhánh. Không giữ hai backend song song.
- Chỉ đụng repo package. Không sửa file project, không commit con trỏ submodule của project, không push.

## 2. Nhánh

```
main (dc1be1d) ── bench ── uitk
```

- `bench`: bản uGUI hiện tại + bộ đo (§3) + mở rộng bộ chụp (§3.3). Đây là "bản uGUI" khi so.
- `uitk`: tách từ `bench`, thay lớp UI (§4). Bộ đo giống hệt vì đi qua API panel.
- Tiêu chí 4 làm trên hai nhánh vứt đi `bench-divider` (từ `bench`) và `uitk-divider` (từ `uitk`), đo bằng diff so với cha.

## 3. Bộ đo (nhánh `bench`, dùng lại nguyên trên `uitk`)

Chỉ gọi qua API của `DebugHubPanel` để hai bản chạy cùng một code đo. Thêm đúng **một** hàm internal vào API:
`panel.BenchScroll(float t)` — cuộn vùng nội dung tới vị trí chuẩn hoá `t` (0 = đầu, 1 = cuối); hai bản tự cài.

Mỗi lệnh in một dòng `Debug.Log` có tiền tố `[hub.bench]` và hiện cùng dòng đó ở dòng kết quả. Dòng có `ui=uGUI` hoặc
`ui=UITK` (hằng số theo nhánh) để đọc log không lẫn. Số đo lấy từ `ProfilerRecorder`: `Main Thread` (thời gian frame
main thread) và `GC Allocated In Frame`. Hai counter này chỉ có ở Editor và **Development Build**.

| Lệnh | Làm gì | In ra |
|---|---|---|
| `hub.bench.rows <n>` | Đóng panel, đo 60 frame nền. Mở một trang `n` row trộn đều 5 loại (button, nav, toggle, ô nhập số, text có description wrap), `Refresh()` mỗi frame: bỏ 10 frame đầu, đo 120 frame. | nền, trung vị, p95 (ms), GC KB/frame |
| `hub.bench.log` | Bơm log giả tới khi ring đầy 4 MB, mở trang Log, `BenchScroll` từ 0 tới 1 trong 240 frame. | trung vị, p95, GC KB/frame |
| `hub.bench.memory` | `GC.Collect` rồi đọc `Total Used Memory` + `Texture Memory` lúc hub đóng, lúc mở trang gốc, lúc mở trang Log. | 3 cặp MB |

Lệnh chạy theo coroutine trên `DebugHub` (cần nhiều frame). Đang đo mà panel bị đóng tay thì in `huỷ` và dừng.

### 3.1 Ai chạy

- Editor: tôi chạy trong Play mode qua `unity cmd` (`DebugHub.Execute("hub.bench.rows 55", out _)`), đọc Console.
- Máy thật: user build Development cho từng nhánh, mở hub bấm lệnh; tôi đọc `adb logcat` lọc `[hub.bench]`.

### 3.2 Số chạy

`rows 55` và `rows 170` (khớp số đã đo trước: 48 ms / 155 ms một lần dựng), `log`, `memory`. Mỗi lệnh 3 lần, lấy trung vị.

### 3.3 Bộ chụp

`Tests/Editor/HubShots` (thay `LogShots`) chạy trong **Play mode** với hub thật — UI Toolkit không dựng chữ ở EditMode
(đã thử 2026-10-07). Kịch bản: trang gốc Commands, trang nhập tham số, trang member (inspect một object), Trợ giúp, cạnh
các kịch bản log/chi tiết/bubble sẵn có; chỉ dùng API panel. Phần "chụp" (PNG 1080×2400) mỗi nhánh tự cài: uGUI qua
Canvas → camera + RenderTexture, UITK qua `PanelSettings.targetTexture`.

## 4. Thiết kế bản UITK (nhánh `uitk`)

**Ranh giới cố định**: từ `DebugHubPanel` trở lên không đổi — mọi member của panel mà code ngoài lớp UI đang gọi
(21 hàm Pages/Report/Features dùng; `Show`, `ShowFromRoot`, `IsOpen`, `Close`, `WireToast`, `ResultClicked`,
`LastResult*`, `TopIsLog`… mà `DebugHub.cs` dùng) + `BenchScroll`, `DebugPage`, Pages, Model, Inspect, Report,
Features, API `DebugHub.*` cho game. Thay: `Panel/*`, `Logs/LogView`, `Logs/LogRowView`,
`FloatingBubble`, `DebugHubEntry`, `RepeatButton`, phần UI trong `DebugHub.cs`, prefab, `TestPanel` + test chạm UI.

### 4.1 Cây element và asset

- `DebugHub.prefab` giữ object gốc với `DebugHub` + trigger (scene `Root.unity` đang ghi đè `password`, `autoUnlock`,
  `triggerArea` trên nó). Bỏ Canvas, ~370 object con, `EmbeddedEventSystem`. Thêm `UIDocument`.
- Một panel, một cây; thứ tự trong cây = thứ tự vẽ: lớp bubble (entry, repeat, vùng X) → ô password → lớp panel (nền
  tối + window) → toast (trên cùng như Canvas uGUI: toast hiện cả lúc panel mở). Gốc `pickingMode = Ignore`: chỗ trống
  không nuốt chạm của game.
- `PanelSettings` của package: Scale With Screen Size, 1080×1920, Expand — y CanvasScaler hiện tại; theme `.tss` của
  package import theme mặc định runtime. Component `HubDocument` (cùng object gốc với `DebugHub`) giữ field
  `sortingOrder` (mặc định 30000 = giá trị scene đang ghi đè lên Canvas); khác asset thì **clone** PanelSettings rồi gán,
  không ghi vào asset của package.
- Dựng toàn bộ bằng C#, không UXML. Mọi thứ về nhìn nằm ở `DebugHub.uss`.

### 4.2 Row và layout

- Mỗi `Add*` = vài element + class: `row` và một trong `row--nav`, `row--action`, `row--primary`, `row--toggle`,
  `row--input`, `row--text`. Nhãn + description + detail + cột `…` là element con, xếp bằng flex.
- Bỏ template, pool row, `FitWindowToContent`, `GrowRowsToLabel`, `FitRowColumns`, `SyncScrollbar`, mọi hằng kích
  thước trong C# (chuyển thành biến USS).
- Window co theo nội dung: `max-height: 85%` + `ScrollView` được co. Trang `FixedHeight` gán `height` = 85% (inline,
  vì tỉ lệ là field serialize). Bề rộng `max-width` = `maxWindowWidth`.
- **Không pool** ở bản đầu (`ponytail:` ghi trần). Bench `rows` quyết định có cần không.
- Lưu/khôi phục cuộn bằng px (`PageState.Scroll` = `scrollOffset.y`, 0 = đầu); đặt ngay và đặt lại ở lần layout kế.
- Footer (`ShowBar`) là element ghim đáy window, ngoài `ScrollView`.

### 4.3 Trang Log

- `ListView`, `fixedItemHeight` 176, `virtualizationMethod = FixedHeight`. `itemsSource` là `List<object>` chỉ giữ số
  phần tử (= `RowCount`); dữ liệu đọc theo chỉ số từ `RowAt`; đổi dữ liệu thì `RefreshItems()`.
- Bám đáy / nhảy tới vạch: đặt `scrollOffset` và giữ làm đích tới lần layout kế (danh sách dài ra chỉ có chiều cao sau
  layout). `Follow` tính từ `verticalScroller.value` so với `highValue`.
- `LogRowView` thành class C# thường (make/bind), giữ nguyên logic `BindEntry` / `BindMarker`. Hàng chip, viên "N log
  mới", trạng thái trống là element trên/đè danh sách như bản cũ.

### 4.4 Chữ và font

- `Label` bật rich text; chuỗi giữ nguyên (`LogText.Escape` dùng `<noparse>` + zero-width — TextCore hỗ trợ).
- Font: lúc dựng lấy `TMP_Settings.defaultFontAsset.sourceFontFile` (font game Dynamic, còn TTF), tạo
  `FontAsset.CreateFontAsset(font)`, gán `unityFontDefinition` lên gốc. Không mang font. Không lấy được TTF → cảnh báo
  một lần, dùng font của theme.

### 4.5 Input và thứ tự với game

- Ô tìm, ô tham số, ô password = `TextField` (`isPasswordField` cho password). Gom gõ 120 ms của ô tìm giữ nguyên.
- Bỏ EventSystem nhúng: scene có EventSystem thì UITK đi qua nó (`PanelRaycaster` so `sortingOrder` với Canvas
  Overlay); không có thì UITK tự đọc input (bước 0a kiểm với Input System).
- Live bỏ nhịp khi một `TextField` trong nội dung đang focus — thay cho `row.input.isFocused`.

### 4.6 Bubble, repeat, toast, footer, icon

- `FloatingBubble` giữ nguyên toán (lò xo, đà, hút/thả vào X, nhớ mép) trong hệ gốc giữa, y hướng lên. Đổi ống:
  callback pointer (down/move/up, bắt pointer) thay `IBeginDrag/IDrag/IEndDragHandler`, ngưỡng kéo phân biệt bấm với
  kéo (bỏ `SuppressClick`); `style.translate` thay `anchoredPosition`; safe area quy theo tỉ lệ panel/màn hình như cũ.
- `DebugHubIcon` = `VisualElement` vẽ bằng `generateVisualContent` + `Painter2D`, port đúng hình học từng `Symbol`.
- Toast, entry (3 ô đếm), repeat, footer: element thường (bản cũ không có hiệu ứng, bản mới cũng không).

### 4.7 Style từ project

- Field `themeOverride` (`StyleSheet`) trên `HubDocument`: thêm sau `DebugHub.uss`, ghi đè biến (`--hub-accent`,
  `--hub-row-height`, …) mà không sửa package. Đây cũng là cách đo tiêu chí 5.
- Màu chia theo vai trò, mỗi màu một chỗ: màu element ở USS; màu nằm trong chuỗi rich text (`Palette` GOOD / WARN /
  BAD / DIM / FAVORITE / MUTED) ở C#. Giới hạn: project không ghi đè được màu chữ trong chuỗi.

### 4.8 Test

`TestPanel` giữ chữ ký (`Build`, `Destroy`, `Rows`, `LabelsOf`, `ClickRowContaining`, `Field`), ruột đổi sang query
element. Test không chạm UI giữ nguyên. Cách gắn panel thật cho EditMode chốt ở bước 0c.

## 5. Bước 0 — kiểm trước khi port

| | Kiểm | Hỏng thì |
|---|---|---|
| a | Bấm/gõ vào panel UITK được, cả khi scene có EventSystem của game và khi không có (project chỉ Input System) | dừng, báo user |
| b | FontAsset tạo từ TTF game hiện đủ dấu tiếng Việt + `› ‹ … – — ×`, rich text `color/b/i/indent/noparse` đúng | dừng, báo user |
| c | EditMode test có panel thật (layout tính được, click bắn được) | chọn PlayMode test, ghi vào plan |

Lúc lập plan (2026-10-07) đã thử bằng eval: **c qua** (panel có thật, sự kiện đồng bộ, ép layout bằng reflection
`ValidateLayout`, `ListView` ảo hoá); **b qua phần glyph** (đủ ký tự). Còn lại: a, và b phần rich text vẽ ra đúng (cần
Play mode) — plan Task 3.

## 6. Điều kiện ngang bằng trước khi đo

- Toàn bộ test xanh trên cả hai nhánh (436 + test của bộ đo).
- Bộ chụp §3.3 trên `uitk` không thiếu phần tử nào so với `bench` (cùng nội dung, cùng trạng thái); khác pixel do
  engine chữ/vẽ thì ghi lại, không bắt giống từng pixel.
- Đủ hành vi ngoài trang: entry đếm 3 loại, kéo bubble + thả vào X, nút repeat, toast bấm mở log, ô password, footer
  Trước/Sau, ô tìm, nút `…` của trang, trang Live.

## 7. So sánh và báo cáo

| # | Tiêu chí | Cách đo | Ai |
|---|---|---|---|
| 1 | Dựng trang | `hub.bench.rows 55/170` | tôi (Editor) + máy |
| 2 | Trang Log | `hub.bench.log` | tôi + máy |
| 3 | Bộ nhớ | `hub.bench.memory` | tôi + máy |
| 4 | Dễ mở rộng | đường kẻ ngăn nhóm `.Priority` trên hai nhánh `-divider`: `git diff --stat`, có sửa prefab không | tôi |
| 5 | Style từ project | đổi accent + chiều cao row không sửa package: được không, mấy chỗ | tôi |
| 6 | Nhìn | bộ chụp §3.3, ghép cạnh nhau | tôi |
| 7 | Đúng | test xanh | tôi |
| 8 | Trên máy | checklist: dấu tiếng Việt, bàn phím ảo ở password/tìm/tham số (Telex, xoá, dán, submit), cuộn quán tính, kéo bubble, nằm trên popup game, tai thỏ | user cầm máy, tôi đọc log |

Kết quả ghi vào `Documentation~/reports/uitk-vs-ugui.md` trên nhánh `uitk` (bảng số + ảnh ghép + khuyến
nghị). Số Editor chỉ so tương đối; số tuyệt đối lấy từ máy.

## 8. Không làm

- UXML / UI Builder; pool row (trừ khi bench đòi); `Node.Custom` cho game (quyết định riêng sau khi chọn); keyframe
  animation; ghi đè màu chữ trong chuỗi từ project.
- Sửa Pages / Model / Report / API game; sửa file project; commit con trỏ submodule; push; tự build APK.
- `hub.bench` sống ở hai nhánh thử; chọn xong mặc định bỏ.

## 9. Rủi ro đã biết

- `TextField` runtime trên Android có lịch sử bug bàn phím ảo; chỉ kiểm được ở tiêu chí 8.
- Không pool → trang Live có thể sinh nhiều rác; bench trả lời.
- Bubble cùng toán nhưng nhịp sự kiện pointer khác uGUI → cảm giác kéo có thể khác; chỉ kiểm trên máy.
- Thêm một atlas font cho UITK (RAM lúc hub mở); tiêu chí 3 đo.
- Scene còn override `m_SortingOrder` trên Canvas cũ: trên `uitk` nó thành override mồ côi, vô hại; field mới mặc
  định đúng 30000 nên không cần sửa scene.
