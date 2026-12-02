# Changelog

## Chưa phát hành

### Đổi (breaking)
- **Mọi trạng thái của hub trong một key PlayerPrefs** `DebugHub.State` (JSON, `HubStore`) thay cho ~20 key `DebugHub.*` riêng. Lần đọc đầu chuyển các key cũ vào rồi xoá chúng. Code ngoài package đọc thẳng key `DebugHub.*` bằng PlayerPrefs sẽ không còn thấy gì.
- **Cờ mở khoá ký theo máy và theo version** (`HubAccess`, PlayerPrefs `DebugHub.Unlock`): HMAC-SHA256 của `SystemInfo.deviceUniqueIdentifier` + `Application.version`. Sửa PlayerPrefs thành giá trị đoán được hay chép sang máy khác không mở được hub; **lên version mới là phải mở khoá lại** (Android / PC ở công ty tự mở ngầm như cũ). Cờ cũ `DebugHub.AuthenticationState = 2` không còn được tin và bị xoá khi đọc: mọi máy mở khoá lại một lần.
- **Password lưu dạng hash** (`HubPassword`: PBKDF2-HMAC-SHA256, salt ngẫu nhiên, 20 000 vòng; field `passwordHash`). Inspector của DebugHub có ô **Password mới** + **Đặt**, không hiện lại password. Ô `password` chữ của bản cũ: mở component là đổi sang hash (lưu scene / prefab để giữ); build đổi trong bản copy của scene nên chữ không vào build; lúc chạy vẫn so được.

### Thêm
- **Ô log nổi** (`view.logs`, nhóm Hệ thống, `LogOverlay`): 5 log Unity mới nhất ở mép trên màn game, một dòng mỗi log, màu theo loại; không chặn chạm, hiện cả khi panel đóng, nhớ qua phiên. Tóm tắt nhóm Hệ thống thêm `Log`.
- **Bộ nhớ** (`MemoryInfo`): `mem.used` chỉ đọc (`812 MB · GC 140 MB`, ghim ra dock là số sống), Nâng cao có **Dọn rác (GC)** (`mem.gc`) và **Giải phóng asset** (`mem.unload`); Thông tin máy có nhóm Bộ nhớ.
- **Thông tin máy** (`…` › Công cụ dev, `DeviceInfo`): app, máy, đồ hoạ, màn hình; bấm dòng là copy, **Copy tất cả** cho cả trang.
- **Báo lỗi kèm thông tin máy và ảnh chụp**: `BugReport.DeviceInfo` (chữ như trang Thông tin máy) và `BugReport.Screenshot` (`Task<byte[]>`, PNG màn game: mọi canvas của hub tắt đúng một frame lúc bấm Gửi — `HubCanvases`, `HubScreenshot`). `Send` vẫn gọi ngay; `new BugReport(logs)` cũ vẫn còn.
- Scripting Define **`DEBUG_HUB_DISABLE`** (`HubBuild.Disabled`, tuỳ chọn): build có define thì không có hub — `HubBuildProcessor` gỡ object DebugHub khỏi scene lúc build (password hash, trang tự mở khoá không vào build), không ghi log, không hỏi nguồn cài, không gửi request mạng, không đổi handler os_log của iOS, không thêm `NSLocalNetworkUsageDescription`. API (`DebugHub.Add`, `AddValue`, `GroupSummary`, `PinSet`…) vẫn compile, trả node nhưng không đăng ký; `DebugHub.Execute` trả false.

### Sửa
- Dòng kết quả không còn đọc tag TMP trong chữ của game: log cheat in ra, exception, giá trị đọc, chữ `Send` trả về, đối số gõ sai. `<size=0>`, `<color>`… hiện nguyên chữ thay vì giấu / đổi màu dòng (`LogText.Inert`: zero-width space sau mỗi `<`). Cheat cố ý in rich text để tô kết quả thì giờ thấy tag dạng chữ. Chữ không có `<` không đổi, kể cả chuỗi `DebugHub.Execute` trả về.

## 4.0.0

Ghim ra màn hình (mục Đã ghim, dock ghim), bảng lệnh (`Ctrl/Cmd+K`, `/`), bàn phím, row nhập ngay trên dòng, trang Lệnh phẳng có Gần đây, Giữ mở khi chơi, mật độ Gọn / Thoáng. **Breaking**: bỏ `hub.repeat` (thay bằng Gần đây); nút ở header thành ba tab Lệnh / Log / Công cụ; `.Stays()` không còn tự hiện kết quả (thêm `.Reports()`); "Ghim" của Objects đổi thành "Theo dõi"; dòng kết quả không còn mở log.

### Đổi (breaking)
- **Dòng kết quả chỉ hiện khi có thêm thông tin**: lỗi luôn hiện; chạy được thì im (row / chip loé là đủ) trừ `.Reports()` hoặc cài đặt **Tất cả** (`hub.results`, `⋯` › Hiện mọi kết quả, PlayerPrefs `DebugHub.ResultLine`, mặc định `Lỗi`). `.Silent()` vẫn là không bao giờ (trừ lỗi); giá trị gán từ row / −/+ / chip không in. `.Stays()` không còn tự hiện kết quả (`DebugNode.ShowsResult` theo luật mới): lệnh tra dữ liệu thêm `.Reports()` (`prefs.*` đã thêm).
- Dòng kết quả **nhỏ, cạnh bong bóng** (kẹp trong vùng an toàn, phía ngược với dock; bong bóng ẩn thì giữa đáy), **không chặn chạm, không bấm được**, tự ẩn sau 1,5 s (lỗi 3 s). Bỏ "bấm để mở log tại lần chạy": `DebugHubPanel.ResultClicked`, `LastResultSeq`, `WireToast`, `ShowResult(…, logSeq)`, `DebugRegistry.RunEntry(…, out mark)`, tham số `focusSeq` của `LogPage.Build` / `LogView.Open`, `DebugHub.OpenLog`; field `duration` của `DebugHubToast` không còn (prefab cập nhật). Vạch `› lệnh` trong log giữ nguyên. `DebugHubPanel.ShowResult` của lời báo giao diện (copy, ghim…) theo cài đặt; kết quả xin đọc đi qua `ShowReport`.
- "Ghim" giờ là **ghim ra màn hình**. Đưa address vào Objects đổi tên thành **Theo dõi / Bỏ theo dõi** (nút `…` của row giá trị; cuối trang member: **+ Theo dõi ở Objects**). `NodeRenderer.AddPinToggle` → `AddWatchToggle`. Dữ liệu `DebugHub.Watches` giữ nguyên.
- Trang Lệnh: mục **Đã ghim** đứng đầu, trước Gần đây (`CommandsPage.Sections()` luôn có hai mục cố định).
- `.Confirms()` chạy từ một row (kể cả dòng Gần đây) là **bấm hai lần** ngay trên row (lần đầu lên cò 2,5 s: nền đỏ, nhãn `Bấm lần nữa: …`), không còn trang xác nhận. Trang xác nhận còn cho nút **Chạy** của trang nhập tham số, ô giá trị / `…` › Gán và node reflection. `ValueNode` số có `.Confirms()` không có −/+.
- Lệnh 1–2 tham số đơn giản không còn mở trang nhập khi bấm row: nhập ngay trong row. Giá trị `Node.Choice` / enum ≤ 4 lựa chọn không còn mở trang chọn.
- **Bỏ nút repeat** (`hub.repeat`, `RepeatButton`, PlayerPrefs `DebugHub.RepeatButton`) — thay bằng mục **Gần đây** của trang Lệnh. `DebugRegistry.LastCommand` / `ClearLastCommand` / `LastCommandChanged` bỏ theo. Lệnh cuối đã lưu (`DebugHub.LastCommand`) thành mục đầu của Gần đây ở lần đọc đầu rồi bị xoá. Prefab: bỏ object `RepeatButton`.
- Header ở gốc thành ba tab **Lệnh / Log / Công cụ** + `…` + `×`; bỏ nút công cụ, `?` và Log (prefab: ba nút đó tắt sẵn). `DebugPage`: `showTools` / `More` thay bằng `tab` / `Menu`.
- Ô tìm của trang Lệnh mở **bảng lệnh** thay cho ô tìm trong header (ô đó vẫn là kính lúp của trang sâu hơn, `DebugHubPanel.OpenSearch`).
- `IHubKeyReader` có thêm `PointerPressed` / `PointerPosition` (nguồn phím tự viết phải thêm hai thành viên này).

### Thêm
- **Giữ mở khi chơi**: nút ở header cạnh `…` (gốc tab), `…` › **Giữ mở khi chơi**, lệnh `hub.keep`, lệnh bảng lệnh, `DebugHub.KeepOpen` (PlayerPrefs `DebugHub.KeepOpen`, mặc định tắt). Bật: window hạ xuống đáy vùng an toàn cao 52% (Thoáng và Gọn), không nền tối, chạm ra ngoài xuyên xuống game và không đóng panel; `×` / `` ` `` vẫn đóng, `Esc` lùi trang / đóng ô tìm trước rồi mới đóng. Lệnh đóng panel (`DismissMode.ClosePanel`, mặc định của `Add`) coi như `.Stays()`. Phím dòng (`↑/↓`, `Enter/Space`, `←/→`, `P`, `Alt+↑/↓`) chỉ ăn khi bàn phím thuộc panel (`DebugHubPanel.Engaged`: mở bằng phím, bấm trong window, `↑/↓` lúc con trỏ trên window); bấm vào game là trả phím cho game. Dòng kết quả đứng trên đỉnh window. `DebugHubIcon.Symbol.Keep`, `DebugHubToast.SetFloor`.
- `…` có **Copy bộ ghim (N)** và **Dán bộ ghim** (clipboard qua `HubClipboard`, test thay được); bảng lệnh có **Dán bộ ghim**. Dán thêm vào cuối bộ hiện có, báo "Đã thêm N ghim, bỏ M dòng" hoặc lỗi khi clipboard trống / không có dòng hợp lệ.
- Bảng lệnh xếp hạng lại: tên lá **đúng** chữ gõ lên đầu, tên lá **bắt đầu** bằng chữ gõ trên khớp giữa từ (`coin` → `Coin` trước `+100 Coin`); bỏ khớp lỏng (`coin` không còn ra "Đưa mọi công tắc về mặc định"): mỗi chữ khớp phải ở đầu từ, liền chữ trước hoặc cùng từ với chữ trước. `gtl` → `Go To Level`, `sel 30` → `Select Level = 30` vẫn chạy.
- **Bảng lệnh** (`CommandPalette`, `PaletteSearch`): hộp gần đỉnh màn hình trên canvas của hub, mở được cả khi panel đóng (ô tìm trang Lệnh, `Ctrl/Cmd+K`, `/`). Ô trống: Gần đây rồi Đã ghim. Tìm mờ bỏ dấu tiếng Việt (đầu từ, camelCase, liền chữ; khớp qua `nhóm tên`; lệnh vừa chạy cộng điểm), tô chữ khớp. Gõ tham số sau tên (`goto 30`, `coin 50000`, `fps off`, `quality lo`): thử mọi cách tách, đúng số tham số, bool `on/off/bật/tắt`, enum / `Node.Choice` theo chữ đầu. `Enter` chạy (thiếu tham số: điền tên; bool: bật/tắt; số: điền tên; chỉ đọc: copy; `.Confirms()`: hai lần), `Shift+Enter` ghim / bỏ ghim, `Tab` điền tên, `↑/↓`, `Esc`. Đi đúng luồng của row (Gần đây, dòng kết quả, `Dismiss` / `HidesHub`; đối số vào `LastArgs`). Kèm lệnh của hub: Mở Log, Mở Công cụ, mật độ Gọn / Thoáng, dòng kết quả chỉ lỗi / tất cả, Copy bộ ghim, Trợ giúp.
- **Bàn phím** (`HubKeyboard`, chỉ sau khi mở khoá; Input System và Input cũ; nguồn phím thay được qua `IHubKeyReader`): `` ` `` / `F1` mở / đóng panel (hub ẩn thì hiện lại), `Ctrl/Cmd+K` / `/` bảng lệnh, `Alt+1–9` chạy ghim N, `Esc` đóng bảng lệnh → lùi trang → đóng panel. Trong panel: `↑/↓` chọn dòng (viền xanh ngọc, cả hai mật độ), `Enter/Space` dùng dòng, `←/→` bước số (Shift ×10) / đổi lựa chọn / tắt bật, `P` ghim, `Alt+↑/↓` đổi chỗ ghim. Ô số / ô tham số của hub: `↑/↓` tăng giảm, `Enter` chốt / chạy, `Esc` huỷ chữ đang gõ và rời ô (không gán). Đang gõ ở ô của game (uGUI, TMP, ô chữ UI Toolkit — define `DEBUG_HUB_UITK` qua `versionDefines`) thì không nghe phím nào.
- Gọn: gợi ý `Ctrl K` (`Cmd K` trên máy Apple) trên ô tìm của trang Lệnh. Trợ giúp có mục Bảng lệnh và Bàn phím.
- **Ghim**: biểu tượng ghim cuối row (Gọn: hiện khi rê chuột; Thoáng: chỉ row đã ghim), giữ row 0,45 s (Thoáng) / chuột phải (Gọn) mở menu Ghim / Bỏ ghim, Ghim preset "tên = giá trị", Copy dòng lệnh, Copy giá trị. Ghim được lệnh (preset kèm đối số đang gõ), giá trị (điều khiển sống hoặc preset gán), dòng Gần đây. Row có ô đối số: biểu tượng đặc khi **đúng** bộ đối số đang gõ đã ghim (bấm = bỏ đúng bộ đó), bộ khác đã ghim thì rỗng màu ngọc; đổi theo lúc gõ. Lưu PlayerPrefs `DebugHub.Pins`, mỗi ghim một dòng lệnh như `Execute`; `Pins.Export()` / `Import()` cho copy / dán bộ ghim.
- Mục **Đã ghim** đầu trang Lệnh: row như thường, preset là row chạy, tay nắm kéo để xếp, số 1–9 ở Gọn, ghim của cảnh khác mờ + gạch ngang ("chưa có trong cảnh này") và tự sáng lại.
- **Dock ghim** trên màn game: cột chip cạnh bong bóng (cùng mép, mọc lên / xuống theo nửa màn hình, cuộn khi dài), nút đầu dock thu gọn còn "N ghim" (nhớ qua phiên), không chặn chạm giữa các chip. Chip: nút chạy / preset, công tắc, `− giá trị +` (giữ để lặp, Shift ×10), bấm đổi lựa chọn, ô đọc (bấm là copy); giá trị đọc lại 4 lần/giây chỉ khi đang hiện. Ẩn khi panel mở, kéo bong bóng, hub ẩn; `hub.pins` bật / tắt (lưu `DebugHub.PinDock`). Chạy qua đúng luồng của panel; `.Confirms()` bấm hai lần ngay trên chip (chip lên cò dài ra thì cột rộng theo). `Alt+N` lúc dock thu gọn / ẩn (panel mở, hub ẩn) báo `Bấm lần nữa: …` ở dòng kết quả; cò hết hạn sau 2,5 s cả khi dock ẩn. Dock dựng trước khi hub hiện lần nào (`Alt+N`) vẫn đúng font và thước (chuẩn bị UI trước, tự tìm CanvasScaler của hub).
- `DebugRegistry.Added` / `Removed` / `Version`: ghim chết / sống theo registry, không quét mỗi frame.
- Row và chip loé lên khi chạy.
- **Row nhập ngay trên dòng** (trang Lệnh, Gần đây, kết quả tìm, trang member): số ghi được có `[−] giá trị [+]` (bấm một bước, giữ thì lặp rồi ×10, Shift ×10; Gọn: cuộn chuột và kéo ngang trên nhãn; gõ tay vẫn được; Gần đây ghi một lần sau khi dừng); enum không `[Flags]` và `Node.Choice` ≤ 4 lựa chọn thành nút chọn trong row; lệnh 1–2 tham số đơn giản (số, string, bool, enum) thành ô nhập + ▶ (Enter cũng chạy), nhớ đối số lần trước qua phiên (`DebugHub.LastArgs`, theo path + số tham số; chưa dùng thì `.Defaults()`). Lệnh nhiều tham số hơn, object Unity, awaitable vẫn mở trang nhập. Trang `live: true` không dựng lại trong lúc một row đang lên cò hay đang giữ −/+ (`DebugHubPanel.TickLive`).
- `.Range(min, max)` và `.Step(x)` cho `ValueNode` số (`RangeMin` / `RangeMax` / `StepBy`): kẹp và bước của −/+, cuộn, kéo.
- Chip trên dải của **tiêu đề phụ** (thư mục tầng hai) sau chip của mục cha, sáng theo vị trí cuộn — gốc như `Cheat` chứa mọi lệnh của game không còn chỉ có một chip.
- Trang **Lệnh** phẳng: ô tìm và dải chip (nhảy tới mục, sáng theo mục đang đọc) ngoài vùng cuộn; mục Gần đây; mỗi nhóm gốc một mục mở sẵn (nhóm có sao lên đầu, node không có nhóm vào mục Khác), thu gọn được, nhớ theo máy (`DebugHub.CollapsedSections`); thư mục tầng hai là tiêu đề phụ dựng tại chỗ, sâu hơn vẫn là trang riêng. Lưới 2 cột của Gọn ghép trong từng mục.
- **Gần đây**: 6 dòng lệnh khác nhau vừa chạy (kèm đối số), bấm là chạy lại qua đúng luồng của panel. Luật ghi như nút repeat cũ, thêm: công tắc `bool` không ghi, value chỉ một mục mỗi path, đối số reference không ghi (không còn xoá mục cũ). Lệnh chưa đăng ký thì mục ẩn, không xoá. Lưu `DebugHub.Recents`.
- Tab **Công cụ**: Objects, Duyệt, Báo lỗi / Gửi message (khi có kênh), Trợ giúp. Tab **Log** mang số lỗi + cảnh báo chưa xem (trước chỉ đếm lỗi).
- `…` ở gốc tab: thao tác của trang (Log: Copy tất cả, Gửi qua message, Xoá), công tắc Mật độ Gọn, Trợ giúp.
- Mật độ **Compact** (chuột) / **Comfy** (ngón tay). Compact: cả hub nhỏ lại còn 0,6 (một chỗ: canvas tham chiếu của CanvasScaler, ô FPS theo cùng), trang lệnh xếp lệnh chạy ngay và switch thành 2 cột, row sáng lên khi rê chuột, thanh cuộn bắt ≥ 24 px. Comfy giữ nguyên hình cũ. Tự chọn lần đầu: Editor/PC → Compact; Android/iOS → Compact khi có chuột hoặc là máy ảo (tên máy / GPU), còn lại Comfy. Đổi bằng `hub.density` hoặc `DebugHub.Density` (+ `DebugHub.DensityChanged`), lưu PlayerPrefs `DebugHub.Density`; đổi lúc panel mở thì dựng lại trang đang xem, giữ stack.
- **Dock ghim bớt vướng**: mờ còn 35% sau 3 s không chạm (rê chuột / bấm lại là rõ ngay, chip vẫn ăn lần bấm đầu); đầu dock là nút bật/tắt có icon ghim + mũi tên (thu gọn: thêm "N ghim"), nhớ qua phiên; chip nhạt hơn, Gọn thu chip nhỏ 10% (Thoáng giữ cỡ ngón tay). `DebugHubIcon.Symbol.ChevronUp` / `ChevronDown`.
- `hub.results` và `⋯` › **Hiện mọi kết quả**: chọn `Lỗi` / `Tất cả` cho dòng kết quả.
- **Sàn cỡ chữ** (`HubScale`): nhãn row lệnh ≥ 15 px thật trên màn người xem, cả khi khung game bị thu nhỏ (Game view, Device Simulator — đo qua `GameViewDisplay` của assembly Editor; giả lập Android — đoán cửa sổ 900 px). Gọn trên khung điện thoại ~400 px của Game view không còn chữ 13 px / chip 9 px. Áp lại khi đổi cỡ màn / cửa sổ. **Cỡ chữ** A−/A+: `hub.scale` (70–160 %), `…` › Cỡ chữ (%), bảng lệnh Chữ to hơn / nhỏ hơn; lưu `DebugHub.Scale`. `DebugHubPanel.UiScale` thay `HubDensity.ScaleOf` cho các trần tính theo pixel thật.
- Chữ phụ to lên, gần 0,8 lần nhãn row: tab 46, chip / nút chọn trong row / chip dock 44, đầu dock 38, gợi ý `Ctrl K` 0,9 chip, bảng lệnh 46 / 40 / 38; prefab: meta dòng log 38, nhãn vạch lệnh 40, chip thanh log 42, dòng kết quả 44, số đếm trên tab Log 30.
- Lưới hai cột của Gọn chỉ khi window đủ rộng (`DebugHubPanel.GRID_MIN_WINDOW_WIDTH` = 1400 đơn vị canvas, ~18 ký tự mỗi cột): khung điện thoại của Game view / giả lập về một cột, không còn nhãn cắt `Hiện/ẩ…`. Qua ngưỡng lúc panel mở (xoay máy, A−/A+, đổi cỡ Game view) thì dựng lại trang đang xem.
- `.OffPage()` (`DebugNode`): lệnh không hiện ở trang Lệnh, vẫn tìm / ghim / `Execute` được. Mọi lệnh `hub.*` dùng cờ này: trang Lệnh không còn mở đầu bằng nhóm `hub` với mô tả ba dòng. `…` thêm **Cỡ chữ (%)**, **Dock ghim**, **Bong bóng**, **Ẩn hub** (row của chính lệnh dựng sẵn, ghim được); mô tả của các cài đặt rút còn một dòng. `hub.report` / `hub.message` chỉ ở `…` › Công cụ dev.
- **Ngăn kéo** thay popup giữa màn hình và "Giữ mở khi chơi": window neo cạnh vùng an toàn, rộng hết cạnh, nấc **Nửa màn** (mặc định; luật của giữ mở cũ: lệnh không đóng panel, phím dòng chờ người dùng) hoặc **Toàn màn**; nấc thấp nhất là panel đóng (bong bóng + dock ghim). Dọc neo Dưới, ngang neo Phải; **Đổi phía** (dọc → Trên, ngang → Trái) nhớ riêng cho từng hướng. Tay nắm ở phía game: kéo đổi nấc / đóng, bấm đổi Nửa ↔ Toàn; `Esc` ở gốc tab hạ một nấc. **Breaking**: bỏ `DebugHub.KeepOpen`, `hub.keep`, PlayerPrefs `DebugHub.KeepOpen`, `HubKeepOpen` → `DebugHub.Sheet` (`DebugHubSheet.Half` / `Full`), `DebugHub.SheetFlipped`, `hub.half`, `hub.flip`, PlayerPrefs `DebugHub.Sheet`, `DebugHub.SheetFlipPortrait`, `DebugHub.SheetFlipLandscape`; bỏ nền tối (bấm nền không còn đóng), `maxScreenHeight` / `maxWindowWidth` của panel; window không còn cao theo nội dung.
- Header hai tab **Lệnh / Log**. **Breaking**: bỏ tab Công cụ (`HubTab.Tools`): trang đó thành **Công cụ dev**, mở từ `…` hoặc bảng lệnh **Mở Công cụ dev** (thay "Mở Công cụ"). Tab Log có chip **Báo lỗi** cuối thanh lọc khi project có kênh báo lỗi (`hub.report`), mở form chồng lên trang log.
- **Trang chủ ngắn**: nhóm lệnh thu gọn sẵn, **mỗi lúc một nhóm mở** (PlayerPrefs `DebugHub.OpenGroup`); gốc có thư mục con (vd. `Cheat`) thì mỗi thư mục con là một nhóm. Gần đây chỉ hiện khi đã chạy gì, tối đa 3 dòng. Sao chỉ khi có từ 3 nhóm. **Breaking**: bỏ dải chip dưới ô tìm (`ChipLabels`, `ActiveSection`, `ScrollToSection`) và tiêu đề phụ dựng tại chỗ (`AddSubheader`); nhóm gốc không còn mở sẵn; `CollapsedSections` chỉ còn cho Đã ghim / Gần đây.
- **API cho nhiều cheat mà không rối**: `.Presets(…)` / `.Preset(x, "nhãn")` — nút đặt sẵn dưới nhãn row (`+100 +1k +10k`, giá trị `= 100`), xuống dòng khi hẹp, chạy đúng đường của nút ▶ / ô giá trị (Gần đây, `LastArgs`, `.Confirms()` hai lần trên đúng nút); `.Shows(() => …)` — trạng thái ở dòng phụ thay mô tả; `.Advanced()` — khối **Nâng cao (n)** thu gọn cuối nhóm (nhớ ở `DebugHub.CollapsedSections`, id `<nhóm>#advanced`); `DebugHub.GroupSummary(path, …)` — tóm tắt sau tên nhóm ở trang chủ; `DebugHub.PinSet(name, lines…)` — bộ ghim đặt sẵn, hàng chip **Của tôi** + các bộ ở đầu Đã ghim, dock theo bộ đang chọn (PlayerPrefs `DebugHub.PinSet`), bộ đặt sẵn chỉ đọc (ghim / bỏ ghim sửa Của tôi và chuyển sang nó). Getter của `Shows` / `GroupSummary` ném: không hiện, cảnh báo một lần. `CollapsedSections`: id có trong danh sách = mục khác trạng thái mặc định của nó (mục cũ mặc định mở nên không đổi gì).
- **Nhóm Hệ thống** cuối trang chủ (tên mờ, không sao) gom mọi lệnh có sẵn không phải `hub.*`, thay cho các nhóm `time`, `view`, `prefs`, `set`, `sdk`, `console`. Tên tiếng Việt qua `Label`, path giữ nguyên: **Tốc độ game**, **Tua nhanh**, **Ô FPS**; Nâng cao: **Đọc PlayerPrefs**, **Ghi PlayerPrefs (chuỗi / số nguyên / số thực)**, **MAX debugger**, **AdMob inspector**, **Proxima**. Tên hiện của mọi lệnh (row, ghim, dock, bảng lệnh) là `Label` của node (mặc định vẫn là segment cuối); bảng lệnh khớp cả `Label` lẫn segment cuối. **Breaking**: `time.scale` thành `Node.Choice` (`×0.5 ×1 ×2 ×5`, giá trị là chuỗi `×2`; dòng lệnh vẫn nhận số bất kỳ); `time.skip` mặc định `60 10` (trước `1 100`), có nút **+1 phút** / **+10 phút**; tham số của `time.skip` tên `giây`, `tốc độ`.
- **Mô tả và phần phụ của row**: dòng phụ (mô tả / trạng thái) chỉ **một** dòng ở Gọn, tối đa **hai** ở Thoáng, cắt `…` (trước: wrap 2–3 dòng). Mô tả đầy đủ ở **tooltip** (Gọn, rê chuột 0,45 s, thẻ tối cạnh row trong window; ẩn khi rời row / cuộn / bấm) và **dòng đầu menu giữ dòng / chuột phải**. Gọn: nút `…` của row giá trị chỉ hiện khi rê chuột hoặc row được chọn bằng phím (cột vẫn chừa chỗ). Dock ghim mờ khi rảnh chỉ làm nhạt **nền** (còn 35%); chữ giữ ≥ 85% (`PinDock.IDLE_TEXT_ALPHA`, `PinDock.TextAlpha`); `PinDock.Alpha` là độ rõ của nền.
- **Nhắc trong Editor** (`RegistryLint`): lúc trang Lệnh dựng, một lần mỗi phiên bản registry, `LogWarning` một lần mỗi chỗ khi nhóm quá 12 dòng không Nâng cao, nhãn dài quá 28 ký tự, hoặc từ 3 lệnh cùng thư mục chỉ khác số (gợi ý `.Advanced()` / thư mục con / nhãn ngắn / `.Presets()`). Build thật không chạy.
- `view.fps`: ô FPS ở góc trên trái (trong safe area) — FPS trung bình và khung chậm nhất (ms) mỗi 0,5 s, tô xanh/vàng/đỏ theo FPS game nhắm tới. Vẫn hiện khi panel đóng hay bong bóng ẩn, không chặn chạm, nhớ qua phiên.

### Đổi
- Biểu tượng ghim cuối row luôn hiện ở cả Gọn và Thoáng (rỗng, mờ khi chưa ghim; rõ khi rê chuột; đặc khi đã ghim) — trước chỉ hiện khi rê chuột (Gọn) hoặc khi đã ghim (Thoáng).
- Row trong nhóm đang mở thụt một bậc dưới dòng nhóm, row Nâng cao thêm một bậc (vạch dọc mờ ở lề).
- Ba lệnh Ghi PlayerPrefs gộp thành **Ghi PlayerPrefs** (`prefs.set key value String|Int|Float`): kiểu chọn bằng hàng nút dưới nhãn; đổi kiểu của key đang có thì báo kiểu cũ. `prefs.set.str/int/float` thành `OffPage` (bảng lệnh, `Execute`, ghim cũ vẫn chạy). Đọc PlayerPrefs in cả kiểu đang lưu.
- Lệnh có **tham số cuối là enum ≤ 4 giá trị** (sau 1–2 ô nhập) vẫn nhập ngay trên row: tham số đó thành hàng nút chọn dưới nhãn thay vì ô gõ (trước: 3 tham số là mở trang nhập).
- Row nhập ngay trên dòng ở cửa sổ hẹp: tên không vừa cạnh khối điều khiển (−/+, ô nhập + ▶, nút chọn) thì khối xuống dòng dưới nhãn — trước nhãn bị bẻ từng vài chữ (`Sele / ct / Leve / l`).
- `…` chia nhóm bằng tiêu đề mờ (Hiển thị / Vị trí panel / Trên màn game / Bộ ghim / Khác). Ba cài đặt hai lựa chọn thành **hai nút chọn** thay cho công tắc phải kèm "Tắt: …": **Mật độ** `[Gọn][Thoáng]`, **Dòng kết quả** `[Lỗi][Tất cả]`, **Cỡ panel** `[Nửa màn][Toàn màn]` (`HubMenu.COMPACT` / `COMFY` / `HALF` / `FULL`). Row cài đặt không còn nút `…` (`DebugHubPanel.WithoutRowActions`), vẫn ghim được; mô tả rút ngắn cho khỏi bị cắt.
- Màu dùng chung gom vào `Palette` (`Accent`, `AccentWash`, `Raised`, `Sunken`, `Surface`, `Deep`, `Text`, `TextSoft`, `Invalid`, `MutedColor`…, `WithAlpha`) thay cho bản khai lại ở từng file; chip lọc của tab Log dùng đúng màu `Raised` như tab (trước lệch chút).
- Nút chọn / chip đang chọn có nền ngả ngọc (trước: nền gần trùng nền row, nút **không** chọn lại nổi hơn). Sao rỗng của nhóm và nút Nửa / Toàn ở header (khi Toàn màn) mờ như chữ phụ; nhóm Hệ thống chừa cột sao để số lệnh và chevron thẳng cột.

### Sửa
- **Tốc độ game** (`time.scale`) là ô số như mọi giá trị số: −/+ bước 0,25, bấm vào số để gõ tốc độ bất kỳ (0–100), nút **×0.5 ×1 ×2 ×5** dưới nhãn (`.Preset`). Trước: bốn nút chọn, mô tả dài bị cắt `…` ("Số khác: gõ ti…") và số khác phải biết gõ lệnh ở bảng lệnh. Ghim / Gần đây / bộ ghim lưu theo cú pháp cũ `time.scale ×2` đọc lên thành `time.scale 2` (`LegacyArguments`). Số âm / quá 100 báo lỗi, không đổi.
- Mở / thu một nhóm (hay khối Nâng cao, Đã ghim, Gần đây): tiêu đề vừa bấm đứng yên dưới ngón tay, vừa mở thì cuộn vừa đủ cho các row mới hiện. Trước: trang chưa cuộn được mà mở một nhóm là nhảy xuống đáy, tiêu đề vừa bấm mất khỏi màn hình.
- Chữ một dòng bị cắt không còn biến mất khi đổi sang font hệ thống: số đếm trên bong bóng (trước: chỉ còn ba icon) và dòng giờ – nơi gọi dưới mỗi log (trước: hàng log còn nửa trên có chữ). Rect trong prefab thấp hơn một dòng của font mới, TMP Ellipsis bỏ cả dòng. `HubFont.Apply` nới lúc đổi font (`HubFont.FitLine`: rect, hoặc `LayoutElement.minHeight` khi layout của cha đặt chiều cao).
- Dock ghim đọc được trên nền game sáng: mờ khi rảnh còn 90% cả dock (trước: nền 35%, chữ ngọc chỉ 1,2:1 trên nền trắng). Bỏ cơ chế mờ hai tầng (`PinDock.IDLE_TEXT_ALPHA`, `TextAlpha`, `ChipBackgroundAlpha`); `PinDock.AppliedAlpha` là alpha đang áp.
- Lời nhắc của `RegistryLint` (Editor) không còn vào log của hub, không đếm vào ô cảnh báo trên bong bóng / tab Log (`LogRecorder.Unrecorded`); vẫn ở Console của Unity.
- `Alt+1–9` trên ghim `.Confirms()` chạy được ở lần bấm thứ hai (trước: mỗi lần bấm dựng lại dock, mất cò, lệnh không bao giờ chạy); Alt+N không còn dựng lại mọi chip.
- Sao trên nhóm con (`Cheat › Coin`…) và nhóm Khác đưa nhóm lên đầu (trước: lưu theo tên mà đọc theo id, bấm không ăn).
- Gần đây / ghim chạy lại đúng chữ đã gõ khi chữ mở đầu bằng `[ ( { '` hoặc tận cùng bằng `,` (lưu có nháy); chuỗi null không còn lưu thành chữ `"null"`.
- Kính lúp ở trang thư mục khớp cả tên hiện (`Label`) và bỏ dấu tiếng Việt như bảng lệnh.
- Lệnh không owner đã `DebugHub.Remove` không còn chạy được từ trang nhập / xác nhận còn trong stack.
- Gỡ rồi đăng ký lại cùng path trong một phiên: ô đối số lấy lại đối số lần chạy trước thay vì `.Defaults()`.
- Hub bị ẩn giữa lúc kéo bong bóng: hiện lại vẫn bấm được bong bóng.
- Ô trống trong danh sách trigger không còn NullReference mỗi frame.
- Android: bản cài qua App Tester được nhận là bản nội bộ (trước: đọc `Application.identifier` trên thread nền, lỗi bị nuốt).
- Duyệt › Mọi assembly (`TypeFinder.SearchAll`, cả `Search`) giữ N kết quả đầu theo tên trong lúc quét thay vì gom hết rồi sắp: chuỗi ngắn ("e") không còn mất hàng chục giây.
- Test không còn sinh glyph vào asset font của game: một font test từ font hệ thống cho mọi chữ của panel (`HubFont.Use`); PlayerPrefs không ép ghi đĩa trong lúc test (`HubPrefs.Deferred`).
- Chữ của hub vẽ bằng font hệ thống (Roboto, Noto Sans, Segoe UI, Helvetica Neue hoặc Arial — font đầu tiên máy có và đủ dấu tiếng Việt), không bằng font mặc định của TMP Settings (font game, thường thiếu ơ ư ự…). Tạo lúc hub hiện lần đầu; máy không có font nào hợp thì giữ font mặc định.

## 3.1.1

### Sửa
- Gõ sai password không còn hiện "Sai mật khẩu.": ô đóng im lặng, chỉ rung (Android/iOS). Chưa mở khoá thì hub không hiện chữ nào.

## 3.1.0

### Thêm
- Báo lỗi và message qua API của project: class con của `BugReporter` / `MessageSender` đặt trên object DebugHub, kéo vào ô **Reporter** / **Messenger**. Form là `Fields()` của class con; hub đưa log (`BugReport.Logs`, `DebugMessage.Logs`). Row `hub.report`, `hub.message`, và Log › … › **Gửi qua message**.
- `Node.Choice`: chọn một chuỗi trong danh sách lấy lúc dựng trang (`ValueNode.Options`).
- Trang Trợ giúp làm lại, theo thứ tự: ghi chú của game (chỉ khi có); hai trang tra **Tất cả lệnh** (theo thứ tự cây, không còn gọi getter để in giá trị hiện tại) và **Cú pháp address** (bấm là copy ví dụ); cách mở / ẩn hub đọc từ chính các trigger đang gắn (`DebuggerAuthenticationTrigger.Hint`, trigger tự viết override để có dòng của mình); cách đọc một dòng; header. Ghi chú về Objects/Duyệt của hub chuyển vào trang này, không còn nằm trong `DebugHub.Notes`.
- `.Priority(n)`: thứ tự trong cây Commands như `MenuItem` của Unity (số nhỏ lên trước; thư mục theo priority nhỏ nhất bên trong). Không gắn thì cây y như trước. Nhóm **Yêu thích** giờ theo luật này thay vì thứ tự bấm sao.

### Sửa
- Ô nhập tại chỗ kiểu chuỗi nhận `$…` nguyên văn (`$5 pack`), không còn đọc thành biến rồi báo "chưa được gán". Gán biến vẫn đi qua trang nhập tham số và `…` › Gán giá trị.
- Gỡ một scene không còn để hub mất EventSystem: EventSystem nhúng hỏi lại sau mỗi lần gỡ, như sau mỗi lần load.
- Dữ liệu game và chữ gõ tay vào TMP qua `LogText.Escape`: trang chọn (enum, `Node.Choice`), dòng giá trị (copy), tên object ở cột phụ và ở trang Duyệt, khoá dictionary, dòng lỗi (`AddError`, lỗi resolve address, getter ném), đối số ở trang xác nhận. Tag rich text trong dữ liệu không còn đổi định dạng; dòng giá trị không còn bị chuỗi chứa `</noparse>` phá.
- "đã copy N log" đếm đúng số log nằm trong chuỗi copy (bị cắt ở 500k ký tự thì N nhỏ hơn số hàng đang hiện).
- Ẩn bong bóng, ghim, lệnh cuối và bật nút repeat lưu PlayerPrefs ngay: vuốt tắt app trên Android không còn mất. Lệnh cuối chỉ ghi khi đổi.

## 3.0.0

### Phá vỡ tương thích
- Bỏ IngameDebugConsole (submodule, prefab console, `[ConsoleMethod]`, lệnh cầu `hub "..."`, `console.show`, `console.auto`). Log xem ở trang **Log** của hub; chạy một dòng lệnh bằng code vẫn có `DebugHub.Execute(line)`.
- Bỏ symbol `DISABLE_DEBUG_HUB`, `ALWAYS_ENABLE_INGAME_DEBUGGER` và `RenameFolderOnBuild`.
- Hub không còn xử lý `PRODUCTION`: project tắt log Unity thì hub không có log để hiện (kể cả dòng kết quả của command).
- `networkReachabilityAuthenticationBypass` → `autoUnlock` (danh sách trang nội bộ + chuỗi bắt buộc, khớp một trang là đủ). Mọi build. Android, PC kiểm lúc mở / quay lại app (mở khoá ngầm, lắc là bong bóng hiện); iOS, macOS chỉ kiểm khi ô password mở.
- Trigger vẽ nguệch ngoạc: `minDragDistance`/`maxStartEndDistance` (pixel) → `minDragScreens`/`maxStartEndGap` (theo cạnh ngắn màn hình). Giá trị đã chỉnh trong scene không mang sang.
- `ConsoleController` đổi tên `BuiltinCommands` (cùng GUID); field `DebugHub.console` thành `commands` (`FormerlySerializedAs`, scene/prefab cũ không mất reference).
- Bỏ event public `DebugHubToast.Clicked`: bấm dòng kết quả đi qua `DebugHubPanel.ResultClicked`.

### Thêm
- Bộ ghi log chạy từ lúc khởi động trên máy được ghi (đã mở khoá hoặc bản nội bộ: TestFlight/ad-hoc/Xcode, Firebase App Tester, Editor): mở trang log muộn vẫn đủ log của phiên.
- Trang Log: danh sách ảo hoá, lọc Log/Cảnh báo/Lỗi kèm bộ đếm, tìm có tô sáng, gộp log trùng, vạch command trong dòng thời gian, bám đáy + "N log mới", trang chi tiết (stack từng frame với kiểu đối số rút gọn, thanh Trước/Copy/Sau ghim ở đáy window), Copy tất cả, Xoá có hiện lại.
- Logcat Android của chính tiến trình trong trang log (log Java/native của SDK), lấy lại cả phần buffer từ lúc tiến trình khởi động. Chip **Unity** lọc riêng log Unity.
- Log hệ thống iOS (OSLogStore, iOS 15+) của chính tiến trình trong trang log: NSLog / os_log của SDK.
- Auto Unlock kiểm ngầm lúc mở app và khi quay lại app (trừ iOS): vào Wi-Fi công ty là mở khoá ngầm như bản 2.x, lắc là bong bóng hiện — không cần password.
- Ký tự font không có trong log hiện thành `?`, hết vòng warning TMP tự sinh log.
- Rich text trong log hiện như Unity console: `<b>`, `<i>`, `<color>` vẽ ra (tên màu Unity đổi ra mã); `<size>`, `<material>`, `<quad>` bỏ vì hàng log cao cố định; tag khác là chữ. Tìm và Copy đi trên chữ nhìn thấy.
- Entry thành ô đếm log mới chưa xem (Log / Cảnh báo / Lỗi, như IngameDebugConsole), bỏ icon; chấm đỏ số lỗi trên nút Log. Bấm dòng kết quả mở trang log tại command vừa chạy.
- Bong bóng nhớ trạng thái hiện/ẩn qua phiên.

### Sửa
- Hết ~66 ms quét mọi assembly lúc khởi động (của IngameDebugConsole) trên máy mọi người chơi.
- Vẽ nguệch ngoạc làm được trên điện thoại: điểm thả cũ phải trúng trong 10 px (≈ 0,6 mm trên máy 1080p), giờ là 8% cạnh ngắn.
- Parser đối số thuộc hub (mang từ IngameDebugConsole, MIT): hết bảng chép tay.

## 2.0.0

### Phá vỡ tương thích
- Prefab không còn mang password: điền ở Inspector của `DebugHub` trong scene.
- Symbol của hub là `DISABLE_DEBUG_HUB`, không còn dùng `PRODUCTION`.
- Chỉ còn public API đăng ký: `DebugHub`, các kiểu node, `Node`, `DebugNodeExtensions`, `TextStyle`, `DismissMode`, `Palette` và các MonoBehaviour. `Address`, `Reflect`, `DebugRegistry`, các page… là `internal`.
- Bỏ `DebugHub.NeedsConfirm`, `DebugHub.OpenConfirm`, `DebugHub.Report`.
- MAX/AdMob/Proxima tìm bằng reflection: bỏ symbol `MAX_SDK`/`USE_ADMOB`/`PROXIMA` và reference asmdef. Proxima bỏ lệnh `exec`.
- Package không mang font; TMP dùng font mặc định của game.

### Thêm
- Nút repeat hiện tên lệnh.
- Address: indexer mảng, type argument có namespace, `$$` cho chuỗi bắt đầu bằng `$`.
- `int?`/`bool?`… sửa được tại chỗ.

### Sửa
- Transform/`IEnumerable` mở ra trang member (trước đây chỉ thấy danh sách con).
- "Nhập address…" mở được address gốc `$` và có gọi method (trước đây bắt ghim nên bị từ chối).
- Trang nào ném exception cũng chỉ hiện dòng lỗi, không vỡ panel.
- `Address` không bao giờ ném (sai số type argument, `.Item` trên type nhiều indexer).
- Trang member không còn đọc getter clone asset (`Renderer.material`…) và không lọc field `m_*` của game.
- Lệnh cuối: một luật ghi cho panel, `Execute` và nút repeat; nút repeat hiện kết quả và áp `HidesHub`.
- Lỗi báo đúng exception được ném (chỉ bóc `TargetInvocationException`).
- Log của command vẫn bắt được khi `com.hlight.logging` tắt log Unity.
- Owner đã huỷ lúc đăng ký không làm node sống mãi; `.Defaults()` trên node bị từ chối không ghi đè node cũ.
- `time.skip` trả time scale về giá trị trước đó và không kẹt khi game pause.
- Bỏ qua password theo mạng chỉ chạy ở build development.
- Entry bubble theo mô hình chat head của Messenger: vận tốc thả đo trên 0.1s cuối (tay dừng trước khi nhấc thì vận tốc 0), điểm dừng = chỗ nhấc tay + vận tốc × `momentum` quyết mép trái/phải và độ cao. Chỉ dính mép trái/phải (bỏ trên/dưới). Nút X hút hẳn bubble vào; thoát ra thì bubble theo tay ngay. `flingSpeed` thay bằng `momentum`.
- Nút repeat bật lần đầu lúc chưa có lệnh nào thì không bao giờ hiện (subscribe trong Awake của object lưu inactive).
- Chạy lệnh từ trang Params/Xác nhận mở lại sau khi owner đã bị huỷ: bị từ chối thay vì gọi delegate của object chết.
- Giá trị enum có `Confirms()`: chọn xong không còn tự gỡ luôn trang xác nhận.
- Address: `<`, `>`, `{n}` trong tham số chuỗi không bị hiểu là type argument / chọn overload; `<…>` trên method không generic báo lỗi thay vì ném; `#Type` generic mở báo lỗi thay vì ném.
- Mảng nhiều chiều mở ra danh sách phần tử thay vì lỗi; member explicit interface (`System.IAsyncResult.…`) không còn hiện thành row không mở được; `TMP_SubMesh(UI).material` không bị đọc.
- Trang Thao tác chỉ hiện "Ghim" khi ghim được (cùng luật nút ghim trên row).
- Proxima: thiết lập qua reflection lỗi giữa chừng thì gỡ container, không để row báo "bật" mà không có server.

### Hiệu năng
- Không cấp phát mỗi frame ở `DebugHub.Update`, kể cả lúc người chơi đang giữ tay (trigger 4 góc bỏ `Enum.GetValues`); bubble/nút repeat không đụng RectTransform khi đứng yên.
- Gợi ý type ra ngay sau debounce của ô tìm, không chờ thêm một nhịp làm mới.
- Trang member resolve address một lần mỗi lần dựng, không phải một lần mỗi row.
- Danh sách instance chia trang; TypeFinder sắp trước khi cắt và bỏ type do compiler sinh.
- Giao diện bake vào prefab thay vì sửa style lúc chạy.
