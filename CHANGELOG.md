# Changelog

## 5.0.0

Redesign UI/UX (spec ⑧ `Documentation~/specs/2026-10-20-ui-redesign-design.md`, ảnh trước/sau
`Documentation~/reports/redesign.md`). API C# của game không đổi.

### Phá vỡ tương thích
- Bỏ trang Advanced (`AdvancedPage`) và nút Log / công cụ ở header: Log, Objects, Duyệt là tab ở đáy panel.
- `DebugHubPanel.AttachTrailingAction` → `AttachLeadingToggle` (nút sao ở đầu row).
- USS tách thành `UI/Tokens.uss`, `Base`, `Overlay`, `Panel`, `Rows`, `Log`, `Widgets` (`DebugHub.uss` là chỉ mục `@import`).
  Biến theme mới; màu `--hub-*` đổi giá trị (bảng màu mới). Theme Override cũ vẫn nạp, nhưng màu đã ghi đè có thể cần chỉnh.
- `Palette.GOOD/WARN/BAD/DIM` là property (đọc từ theme), không còn `const`: không dùng được trong `const`/`case`.
- Mô tả của row là `DebugHubRow.desc` (Label riêng), không còn nối vào `label.text`.
- Cỡ chữ nội dung 48/40 khi dùng font hệ điều hành (xem Thêm).

### Thêm
- Tab bar 4 khu (Lệnh · Log · Objects · Duyệt), mỗi tab một stack; bấm tab đang mở về gốc; chấm đỏ lỗi chưa xem trên tab Log.
- Mục **Vừa chạy** ở gốc Lệnh (3 lệnh gần nhất, chạy lại qua đúng cửa).
- Ô đầu row: ▶ cho lệnh, thùng rác đỏ cho lệnh `.Confirms()`, thư mục cho nhóm con. Icon `Play`, `Trash`, `Folder`,
  `Prompt`, `Cube`, `Compass`, `Help`.
- `AddSection` (tiêu đề mục); khối row liền nhau (`Regroup`).
- Trang tham số: lỗi ngay dưới ô, `Chạy` mờ khi còn ô sai, dòng **Lệnh sẽ chạy**.
- Footer: biến thể danger, ẩn nút phụ không có chữ.
- Toast: icon ✓/✕ và chữ **Log ›**.
- Chi tiết log: frame engine liền nhau gộp một dòng, bấm để mở.
- `HubDocument › System Font` (mặc định bật): chữ nội dung dùng font hệ điều hành (Roboto / SF / Helvetica Neue /
  Segoe UI / Noto Sans), font game làm fallback và cho tiêu đề. **Chưa kiểm trên máy thật** — trượt thì tắt ô này.

### Thay đổi
- Header một hàng: đường dẫn / address nằm trên tiêu đề (bấm cột tiêu đề là copy); gốc Lệnh có ô tìm luôn mở; `?` là icon.
- Giá trị chỉ đọc / enum ngắn và ô số chạy tại chỗ nằm cùng dòng với nhãn (row 132 thay 172 / 216).
- Nút chính của trang tác vụ (tham số, xác nhận, Gán, Lưu biến, Nhập address) ghim ở footer; trang có footer ẩn tab bar
  và cao theo nội dung, trang khác cao cố định.
- Bảng màu mới đạt tương phản: chữ lỗi 6.1:1 (cũ 3.3), rãnh switch tắt 3.1:1 (cũ 2.2); nền nhạt theo mức là màu đặc
  (Linear color space làm nền alpha mỏng đậm lên).
- Chip lọc log: bật = nền / viền accent, tắt = viền xám (bỏ opacity). Row cảnh báo / lỗi có vạch màu mức. Viên "N log mới"
  nằm trên tab bar.
- Bubble và repeat: viền mảnh; vị trí, kích thước, cách bám mép giữ nguyên.
- Lệnh `.Confirms()` từ nút repeat mở trang xác nhận ở tab Lệnh.

## 4.0.0

### Phá vỡ tương thích
- Lớp UI chạy UI Toolkit: prefab không còn Canvas / EventSystem nhúng; `HubDocument` (UIDocument) trên object gốc. Mọi thứ về nhìn ở `UI/DebugHub.uss`, đổi từ project qua ô **Theme Override**.
- `DebugHubPanel.AddText` trả `Label` (UI Toolkit) thay `TMP_Text`.
- `DebugHubIcon` là `VisualElement` (trước là `MaskableGraphic` của uGUI): prefab/scene nào gắn nó như component thì mất component đó. `DebugHubIcon.Symbol` giữ nguyên.
- Bỏ `EmbeddedEventSystem` (và EventSystem tắt sẵn trong prefab): UI Toolkit tự đọc input khi scene không có EventSystem.

### Thêm
- `DebugHubIcon.Symbol.Check`.
- Mở rộng UI bằng widget (spec ⑥): `DebugWidget` (Create / Update / Release, `Inline` / `Block`), giữ nguyên instance qua các nhịp trang Live. Dựng sẵn `Node.Status`, `Node.Progress`, `Node.Bars`, `Node.Slider`; tự dựng `Node.Custom`, `Node.Widget`; `DebugHub.AddWidget`; `DebugHub.Register<T>` thay row mặc định theo kiểu. Row `Color` có ô màu. Class `hub-drag` cho phần tử tự kéo.

### Thay đổi
- Giao diện: nút mờ đi khi đang nhấn (row và nút `…` sáng nền); window neo phía trên, không còn nhảy chỗ khi đổi trang hay gõ tìm; ô tìm thẳng lề với row, có nút × xoá từ khoá, màu bôi chọn chữ theo theme; lựa chọn đang chọn có dấu ✓; nút `…` là icon, thẳng cột ở mọi loại row (cả row widget Block); thanh cuộn nổi, row trang dài rộng bằng trang ngắn (vùng chạm vẫn 40, chỉ con trượt nhận chạm); log một dòng không còn khoảng trống giữa nội dung và dòng giờ; nút back không nền như các nút công cụ; chữ nút Chạy căn giữa; dòng dưới tiêu đề là thư mục cha (trang nhập tham số cũng có). Bỏ biến theme `--hub-surface-raised`, `--hub-scroller` (không còn dùng).
- Trang Live (và Refresh) vá row tại chỗ khi cấu trúc trang không đổi: không tạo / gỡ element mỗi nhịp, ô đang gõ không mất focus, callback theo node mới nhất; cấu trúc đổi thì dựng lại toàn bộ như cũ (spec ⑦).
- Thứ tự vẽ của hub: bubble → ô password → panel → toast. Toast trên cùng như Canvas bản uGUI: hiện lúc panel mở (copy, lỗi nhập, kết quả `Stay`) không bị nền tối che, bấm vào là mở log chứ không đóng panel.
- Trang Log: tìm từ khoá mới khi đang không bám đáy thì danh sách nhảy về đầu (bản uGUI giữ chỗ đang đọc).
- Máy chưa mở khoá không dựng UI nào (không element, không font); tắt rồi bật UIDocument / object của hub không làm mất hub.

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
