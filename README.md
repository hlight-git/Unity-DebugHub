# Hlight Debug Hub

In-game debug hub: cheat command theo cây path, hệ inspect bằng reflection, trang log — tất cả sau một password. Giao diện chạy trên **UI Toolkit** (một `UIDocument`, dựng bằng C#, style bằng USS) với ghim + dock trên màn game, bảng lệnh, bàn phím, ngăn kéo Nửa / Toàn màn, mật độ Gọn / Thoáng, và widget để project tự mở rộng. Hub nằm được cả trong bản store: chưa mở khoá thì gần như không tốn gì.

## Cài đặt

Thêm package vào `Packages/` (embedded) hoặc qua git URL. Không cần clone kèm gì khác. Cần Unity 6 (`6000.0`) trở lên; UI Toolkit là module có sẵn (`com.unity.modules.uielements`). TextMeshPro chỉ còn dùng để lấy **font mặc định của game** (xem **Font**), không vẽ chữ nào của hub.

5.0.0 là bản UI Toolkit duy nhất. Đang chạy một bản 4.0.0 (nhánh uGUI hoặc nhánh UI Toolkit) thì xem **CHANGELOG › Chuyển từ 4.0.0 uGUI / Chuyển từ 4.0.0 UITK**.

## Thiết lập

1. Kéo `Prefabs/DebugHub.prefab` vào scene đầu tiên. Prefab không có Canvas, CanvasScaler hay EventSystem: toàn bộ UI nằm trong một `UIDocument` do component `HubDocument` (object gốc) điều khiển, dựng bằng code lúc hub hiện lần đầu. Scene có hay không có EventSystem đều được — UI Toolkit tự đọc input khi không có.
2. Chọn object `DebugHub` trong scene → component **DebugHub** → gõ vào ô **Password mới** → **Đặt** → lưu scene. Chỉ hash của password được lưu (PBKDF2-SHA256 có salt, `HubPassword`); hash nằm trong build nên password ngắn vẫn dò offline được — Inspector không cho đặt password dưới 10 ký tự (`HubPassword.MIN_LENGTH`) hoặc lặp quá ít ký tự khác nhau. Password từng nằm dạng chữ trong scene / build cũ thì coi như đã lộ: đặt password mới. Chưa đặt thì hub không mở được (có log lỗi lúc chạy). Scene của bản cũ còn password dạng chữ: mở component là đổi sang hash (lưu scene để giữ); build luôn đổi trong bản copy nên chữ không vào build.

Người dùng mở hub bằng trigger (vẽ 4 góc, phím tắt…) → gõ password vào **ô password** (ô thật hiện giữa màn: viền ngọc, chữ che bằng `•`, không chữ gợi ý; gõ sai thì máy rung, viền ô đỏ ~0,4 s rồi ô đóng, không hiện chữ nào) → máy nhớ trạng thái đã mở khoá (PlayerPrefs `DebugHub.Unlock`): chữ ký HMAC theo **máy** (`SystemInfo.deviceUniqueIdentifier`) và **version** (`Application.version`). Chép sang máy khác hay sửa tay không mở được; **cài version mới là phải mở khoá lại**, để bản sau đã vá lỗ hổng không bị mở bằng trạng thái của bản trước. Khoá ký nằm trong build: chịu dịch ngược vẫn tính ra được, đây là nâng rào chứ không phải bí mật thật.

### Hub lưu gì ở đâu

Mọi trạng thái của hub (cờ mở khoá, ghim, Gần đây, đối số lần trước, cài đặt, mục theo dõi…) nằm trong **một** key PlayerPrefs, `DebugHub.State`, dạng JSON (`HubStore`). Chỗ nào trong README ghi "PlayerPrefs `DebugHub.X`" là mục `DebugHub.X` trong JSON đó, không phải key riêng. Máy chạy bản ≤ 4.0 có các key riêng thì lần đọc đầu chuyển hết vào `DebugHub.State` rồi xoá chúng.

- `PlayerPrefs.DeleteAll()` của game (nút "xoá save") xoá cả key `DebugHub.State` trên đĩa, nhưng hub giữ bản trong RAM và ghi lại cả bản đó ở lần ghi kế tiếp (chạy một lệnh, đổi cài đặt): trong cùng phiên, máy **vẫn mở khoá**, ghim và cài đặt còn nguyên — kể cả khi chính lệnh "xoá save" chạy từ hub. Chỉ khi app tắt trước lần ghi kế tiếp thì lần mở sau mới mất hết (máy khoá lại). Muốn chắc chắn giữ thì xoá theo key của game thay vì `DeleteAll`.
- JSON hỏng (sửa tay) thì hub bắt đầu lại từ trống, có cảnh báo, không làm sập game.
- `prefs.get` / `prefs.set` vẫn đọc / ghi PlayerPrefs **của game**, không đụng `DebugHub.State`.

### Tắt hub cho một build: `DEBUG_HUB_DISABLE`

Thêm Scripting Define `DEBUG_HUB_DISABLE` vào Player Settings / Build Profile của build không muốn có hub (thường là bản store). Không thêm thì hub như bình thường.

- Lúc build, object DebugHub bị gỡ khỏi **scene trong Build Settings / Build Profile** (`HubBuildProcessor`): password hash và trang tự mở khoá không nằm trong build. Prefab DebugHub nằm trong scene Addressables / AssetBundle, hoặc được `Instantiate` lúc chạy, **không** được gỡ: hash và url vẫn vào bundle (hub vẫn tự huỷ lúc `Awake`, nên không mở được — chỉ là dữ liệu còn nằm đó). Đặt hub trong scene đầu tiên của build.
- Không ghi log, không hỏi nguồn cài, không gửi request mạng, không đổi handler os_log (iOS), không thêm `NSLocalNetworkUsageDescription`.
- Code cheat của game không cần `#if`: `DebugHub.Add`, `AddValue`, `AddFolder`, `GroupSummary`, `PinSet`… vẫn compile và trả node nhưng không đăng ký; `DebugHub.Execute` trả false.
- Define theo nền tảng / Build Profile đang chọn nên Play trong Editor ở profile đó cũng không có hub (object tự huỷ).
- Mất theo: tự mở khoá ở công ty và đọc log trên chính bản đã phát hành.

### Mở khoá

| Quyền | Điều kiện |
|---|---|
| Được ghi log (vô hình, chỉ RAM) | đã mở khoá **hoặc** bản nội bộ: iOS không cài từ App Store (TestFlight, ad-hoc, Xcode), Android cài qua app **App Tester** của Firebase App Distribution, Editor. APK cài tay / exe **không** tính. |
| Được mở hub | chỉ khi đã mở khoá trên đúng máy và đúng version này (PlayerPrefs `DebugHub.Unlock`) |

Mở khoá bằng password, hoặc tự động khi máy tới được một **trang nội bộ** của công ty (`Auto Unlock › Pages` trên component DebugHub, kiểm song song, khớp một trang là đủ — UI không chờ):

- **Android, Windows, Linux, Editor**: kiểm ngầm lúc mở app và mỗi lần app quay lại màn hình, tới khi mở khoá. Khớp là mở khoá **ngầm** (bắt đầu ghi log, không hiện gì) như bản 2.x: lắc hoặc vẽ 4 góc là bong bóng hiện, dùng được ngay từ lần mở app đầu tiên. Ô password đang mở lúc khớp thì ô tự đóng và bong bóng hiện.
- **iOS, tvOS, visionOS, app macOS**: chỉ kiểm khi ô password mở (sau cử chỉ). Lần đầu chạm mạng cục bộ các nền tảng này hiện hộp xin quyền (macOS từ 15); kiểm lúc mở app thì mọi người chơi và reviewer Apple đều thấy hộp đó.

Mỗi trang:

- **Url**: trang chỉ mở được trong mạng công ty, ví dụ `http://10.10.0.204/`. Không theo redirect, chờ tối đa 2 s. **Host phải ở mạng riêng**: IP gõ thẳng, hoặc mọi IP mà tên miền phân giải ra, thuộc 10.x, 172.16–31.x, 192.168.x hoặc IPv6 fc00::/7. Trang ở IP công khai bị **bỏ qua, không gửi request**: trang đó mở được từ Internet thì mọi máy người chơi có mạng đều tự mở khoá (ngoại lệ: **Ip Allowlisted** bên dưới). Loopback, link-local và 100.64/10 (CGNAT của nhà mạng) cũng không tính. Inspector báo đỏ và log build cảnh báo trang không đạt; Editor / Development build log cảnh báo lúc bỏ qua.
- **Must Contain**: chuỗi bắt buộc có trong trang, ví dụ `<title>Zego Dashboard</title>` (dùng tiêu đề, không dùng ETag/hash — đổi mỗi lần deploy).
- **Ip Allowlisted** (tắt sẵn): server có IP công khai nhưng **tự chặn mọi IP ngoài công ty** — ví dụ GitLab công ty chỉ mở cho mạng công ty. Tick thì trang được kiểm dù host ở IP công khai. Chỉ có tác dụng với `https://`: chứng chỉ của tên miền là thứ xác nhận đúng server (trang `http://` thì Wi-Fi nào cũng giả được bằng DNS riêng). Package không kiểm được server có chặn thật hay không — **thử trước mỗi lần phát hành**: điện thoại tắt Wi-Fi, dùng 4G, không VPN, mở url; mở được là mọi máy người chơi đều tự mở khoá hub. Inspector luôn hiện cảnh báo này cho trang được tick, log build nhắc lại.

Thêm trang của server khác để dự phòng: một server đổi IP hay sập thì bản đã phát hành vẫn tự mở khoá.

Ngoài công ty request hỏng trong ≤ 2 s, người chơi không thấy gì. `http://` cần "Allow downloads over HTTP" = Always. iOS: package tự thêm `NSLocalNetworkUsageDescription` khi build; lần đầu tester được hỏi quyền mạng cục bộ và lần kiểm đó hết 2 s trước khi kịp bấm — cho phép xong thì đóng rồi mở lại ô password. Bấm "Không cho phép" thì phải bật lại trong Cài đặt › Quyền riêng tư › Mạng cục bộ.

Bong bóng mặc định ẩn, nhớ trạng thái qua phiên (PlayerPrefs `DebugHub.EntryVisible`) — chỉ nhớ thao tác cố ý: gõ đúng password / cử chỉ gọi lại thì hiện (mở khoá ngầm qua mạng công ty thì không), kéo vào nút X thì ẩn, `hub.entry`. Ẩn tạm (`DebugHub.Visible = false`, `hub.hide`, `.HidesHub()`) không nhớ, phiên sau bong bóng vẫn hiện. Lắc chỉ có tác dụng khi đã mở khoá — reviewer Apple (cài sandbox như TestFlight) không thấy gì.

## Node

Mọi thứ hiện lên panel là một trong năm loại `DebugNode`, đăng ký qua `DebugHub`:

| Loại | Là gì | Field chính |
|---|---|---|
| `ActionNode` | một việc chạy được | `Parameters[]`, `Invoke` |
| `ValueNode` | một giá trị đọc được, ghi được nếu `Set != null` | `Declared`, `Get`, `Set`, `Address`, `Options` |
| `FolderNode` | có con, liệt kê lúc mở (không giữ sẵn) | `Children`, `Inline`, `Live` |
| `TextNode` | chữ: mô tả, ghi chú, bảng đã format | `Text`, `Style` |
| `WidgetNode` | một widget (`DebugWidget`) do hub hoặc project dựng, xem **Mở rộng UI** | `Widget` (factory) |

```csharp
DebugHub.Add(this, "level.next", "Sang level kế tiếp.", NextLevel);                 // ActionNode
DebugHub.Add<int>(this, "level.goto", "Nhảy tới level bất kỳ.", GoToLevel);          // ActionNode
DebugHub.AddValue(this, "view.ui", "Ẩn/hiện toàn bộ UI game.", () => UiVisible, SetUi);   // bool → switch
DebugHub.AddValue(this, "time.scale", "Time scale hiện tại.", () => Time.timeScale, SetTimeScale); // float → field
DebugHub.AddFolder(this, "info.app", "Bấm một dòng để copy.", AppInfoNodes);         // FolderNode
DebugHub.Remove(node);
DebugHub.Execute("level.goto 5", out var message);
```

- Tham số đầu là **owner**: owner bị `Destroy` thì node tự rụng. `null` = sống suốt phiên. Owner đã bị huỷ ngay lúc đăng ký thì node cũng rụng (không sống mãi).
- Tên tham số của `Add<T...>` lấy từ chính delegate, truyền thêm string chỉ khi muốn tên khác.
- Path phải để tên lá tự nói được nó làm gì: row chỉ hiện segment cuối.
- `Path` không phải key: hai `ActionNode` trùng path khi khác số tham số là hợp lệ (row kèm `(N args)`). `ValueNode`/`FolderNode` chiếm riêng path của mình. Trùng thật thì `Debug.LogError` (không throw) và node trả về không đăng ký.

### Hàm nối

```csharp
DebugHub.Add(this, "save.wipe", "Xoá toàn bộ save.", Wipe).Confirms();
DebugHub.AddValue(this, "view.ui", "...", get, set).HidesHub();
DebugHub.Add<float, float>(this, "time.skip", "...", FastForward).Defaults("60", "10");
DebugHub.AddValue(this, "player.level", "...", get, set).Range(1, 60).Step(1);

// Một dòng thay bốn: ô số + nút đặt sẵn + trạng thái tại dòng
DebugHub.Add<int>(this, "coin.add", "Thêm coin vào ví", AddCoins)
    .Presets(100, 1_000, 10_000)
    .Shows(() => $"đang có {Wallet.Coins:N0}");
// Cheat hiếm hoặc phá dữ liệu: vào "Nâng cao" của nhóm, bấm 2 lần
DebugHub.Add(this, "coin.reset", "Đặt coin về 0", ResetCoins).Advanced().Confirms();
// Trạng thái sau tên nhóm ở trang chủ; bộ ghim theo việc test
DebugHub.GroupSummary("coin", () => $"{Wallet.Coins:N0} coin");
DebugHub.PinSet("Test IAP", "iap.result", "iap.restore", "coin.add 1000");
```

| Hàm | Làm gì |
|---|---|
| `.Stays()` | giữ nguyên panel sau khi chạy (không còn tự hiện kết quả: muốn đọc thì thêm `.Reports()`) |
| `.HidesHub()` | ẩn cả entry, cho ảnh chụp sạch |
| `.Confirms()` | phải xác nhận mới chạy. Bấm một row (kể cả dòng Gần đây): bấm lần đầu **lên cò** row 2,5 s (nền đỏ, nhãn `Bấm lần nữa: …`), lần hai chạy. Trang xác nhận chỉ còn cho đường không phải bấm một row lệnh: nút **Chạy** của trang nhập tham số, ô giá trị / `…` › Gán của `ValueNode`, node reflection ở trang member. `ValueNode` số có `.Confirms()` không có −/+ (mỗi bước một xác nhận thì vô nghĩa) |
| `.Reports()` / `.Silent()` | luôn / không bao giờ hiện dòng kết quả khi chạy **thành công** (lỗi luôn hiện) — xem [Dòng kết quả](#dòng-kết-quả) |
| `.Defaults(params string[])` | seed tham số ban đầu, chỉ khi người dùng chưa nhập gì |
| `.Range(min, max)` | `ValueNode` số: nút −/+, cuộn chuột và kéo ngang kẹp vào `[min, max]`. Không chặn ô gõ tay, không thay setter của game |
| `.Step(x)` | bước một lần bấm −/+ (mặc định 1 cho số nguyên — làm tròn, tối thiểu 1 — và 0,1 cho số thực) |
| `.Priority(int)` | thứ tự trên trang Lệnh như `MenuItem`: số nhỏ lên trước (mặc định 0, âm để lên đầu) |
| `.Presets(params double[])` / `.Preset(x, "nhãn")` | nút đặt sẵn dưới nhãn row, xuống dòng khi hẹp. `ActionNode` nhập ngay trên row (1–2 tham số) có **tham số đầu là số**: nút chạy lệnh với tham số đầu = giá trị đó, tham số sau giữ chữ đang có trên row; nhãn `+100`, `+1k`, `+2M`, `-5` (số âm giữ dấu). `ValueNode` số ghi được: nút gán, nhãn `= 100`. Bấm nút đi **đúng đường của nút ▶ / ô giá trị**: Gần đây, dòng kết quả, `LastArgs`, `.Confirms()` bấm hai lần trên đúng nút đó (bấm nút khác là lên cò lại cho nút đó). Ghim sống của row cũng có nút. Node khác: báo lỗi, bỏ qua |
| `.Shows(Func<string>)` | trạng thái ngắn ("đang ở 12") ở dòng phụ của row, **thay** mô tả (mô tả vẫn đọc ở tooltip / menu giữ dòng). Đọc lúc dựng row (trang Live: mỗi lần làm mới). Getter ném: không hiện gì thêm, log cảnh báo một lần |
| `.Advanced()` | vào khối **Nâng cao (n)** thu gọn ở cuối nhóm (trang chủ và trang thư mục; thư mục mà mọi lệnh đều `.Advanced()` cũng vào đó). Mở thì nhớ theo máy (`DebugHub.CollapsedSections`, id `<id nhóm>#advanced`). Ô tìm, bảng lệnh, ghim, Gần đây, `Execute` vẫn thấy |
| `.OffPage()` | không hiện ở trang Lệnh (nhóm chỉ có lệnh `OffPage` thì không có mục); ô tìm, bảng lệnh, ghim, Gần đây, `Execute` vẫn thấy. Cài đặt của hub (`hub.*`) dùng cờ này: chỗ của chúng là `…` (Cỡ chữ, Mật độ, Dòng kết quả, Cỡ panel, Đổi phía, Dock ghim, Bong bóng, Ẩn hub); `hub.report` / `hub.message` ở `…` › Công cụ dev (Báo lỗi còn là chip ở tab Log) |

Mặc định: `ActionNode` → đóng panel; `ValueNode` → ở lại; node do reflection sinh → ở lại.

Ngoài node:

| Hàm | Làm gì |
|---|---|
| `DebugHub.GroupSummary(path, Func<string>)` (+ overload có `owner`) | chữ ngắn sau tên nhóm ở trang chủ ("Lv 12", "2.450 coin"): đọc tên nhóm là đủ, khỏi mở. `path` là path của nhóm (`Cheat.Level`, hoặc `Coin` cho nhóm gốc). Đọc mỗi lần trang chủ dựng; ném thì không hiện (cảnh báo một lần). Gọi lại cùng path là thay, `null` là gỡ; có owner thì owner huỷ là rụng như lệnh |
| `DebugHub.PinSet(name, params string[] lines)` | bộ ghim đặt sẵn theo việc test, mỗi dòng như `Execute` (xem **Ghim › Bộ ghim**). Gọi lại cùng tên là thay, không dòng nào là gỡ |

### Nhắc trong Editor

Chỉ trong Editor (`Application.isEditor`), lúc trang Lệnh dựng, hub soát registry **một lần mỗi phiên bản** (`DebugRegistry.Version`, không gì mỗi frame) và `LogWarning` `[DebugHub] …` **một lần cho mỗi chỗ** (không `LogError`: test không đỏ). Lời nhắc chỉ ra Console của Unity, **không** vào log của hub (`LogRecorder.Unrecorded`): không đếm vào ô cảnh báo của bong bóng / tab Log, vốn để báo log mới của game:

- nhóm có hơn **12** dòng không Nâng cao → dồn cheat hiếm dùng vào `.Advanced()` hoặc chia thư mục con;
- nhãn (`Label` / segment cuối) dài hơn **28** ký tự → nhãn ngắn, chi tiết để ở mô tả;
- từ **3** lệnh cùng thư mục mà nhãn chỉ khác số (`+100 Coin`, `+1000 Coin`, `+10000 Coin`) → một lệnh có tham số + `.Presets()`.

Ngưỡng: `RegistryLint.MAX_GROUP_ROWS`, `MAX_LABEL`, `MIN_NUMBERED`. Build thật không chạy gì.

### Row suy từ node — `NodeRenderer`

`NodeRenderer.Render` là nơi duy nhất biết node nào ra row nào. Xét từ trên xuống:

| Node | Điều kiện | Row |
|---|---|---|
| `ValueNode` | `Get()` ném exception | dòng lỗi |
| `ValueNode` | có `Options` (`Node.Choice`) và setter, ≤ 4 lựa chọn (tổng ≤ 32 ký tự) | **nút chọn** trong row, lựa chọn hiện tại sáng |
| `ValueNode` | có `Options` (`Node.Choice`) và setter, nhiều hơn | row chọn trong danh sách lấy lúc dựng trang |
| `ValueNode` | `Get()` ra null (kể cả fake-null), trừ `string`/`int?`… có setter | row `null`, có nút `…` |
| `ValueNode` | giá trị đơn (số, bool, enum, vector, `int?`…), `Set == null` | giá trị căn phải, **bấm = copy** |
| `ValueNode` | `bool` có setter | switch |
| `ValueNode` | enum không `[Flags]` có setter, ≤ 4 giá trị (tổng ≤ 32 ký tự) | **nút chọn** trong row |
| `ValueNode` | enum không `[Flags]` có setter, nhiều hơn | row chọn giá trị (page chọn) |
| `ValueNode` | số (nguyên, `float`, `double`, `decimal`; không nullable) có setter, không `.Confirms()` | **`tên [−] giá trị [+]`**: bấm = một bước, giữ = lặp, Shift = ×10; bấm vào số để gõ tay (chốt khi Enter hoặc rời ô) |
| `ValueNode` | giá trị đơn khác có setter | field tại chỗ, chốt khi Enter hoặc rời ô |
| `ValueNode` | còn lại (object, collection, `GameObject`…) | row nav → member/phần tử |
| `ActionNode` | không tham số | row chạy ngay |
| `ActionNode` | 1–2 tham số đơn giản (số, `string`, `bool`, enum không `[Flags]`), không awaitable | **ô nhập + ▶** trong row; Enter trong ô (hoặc nút Xong của bàn phím ảo) cũng chạy |
| `ActionNode` | như trên, cộng **một tham số cuối** là enum không `[Flags]` ≤ 4 giá trị tên ngắn | ô nhập + ▶, tham số cuối là **hàng nút chọn** dưới nhãn (bấm chỉ đổi lựa chọn, ▶ mới chạy; nhớ như ô nhập). Không kèm `.Presets()` |
| `ActionNode` | còn lại (≥ 3 tham số, object Unity / vector / list, awaitable) | row nav → page nhập liệu + nút **Chạy** |
| `FolderNode` | `Inline == false` | row nav, không gọi `Children` |
| `FolderNode` | `Inline == true` | tiêu đề + con dựng tại chỗ |
| `TextNode` | | chữ theo `Style` |
| `WidgetNode` | | widget: `Inline` bên phải nhãn hoặc `Block` dải rộng dưới nhãn (xem **Mở rộng UI**) |

**Row inline** (số có −/+, nút chọn, ô đối số + ▶) là element dựng bằng code (`InlineControls`), không có template trong prefab, và vẫn chỉ sinh từ `NodeRenderer.Render`. Chúng **rộng cả hàng**: lưới 2 cột của Compact không ghép chúng; widget (`WidgetNode`) cũng không ghép.

- **Số**: bước = `.Step` (mặc định 1 / 0,1), kẹp theo `.Range` và theo kiểu (`byte` không xuống dưới 0). Bấm = một bước ngay; giữ quá 380 ms lặp mỗi 65 ms, sau 12 lần lặp mỗi lần ×10. Shift giữ = ×10 (Input cũ hoặc `Keyboard.current` khi chỉ bật Input System). **Compact**: cuộn chuột trên row = một bước (Shift ×10), kéo ngang trên nhãn = tua (6 đơn vị một bước; quá 12 đơn vị ngang thì row giành pointer, kéo dọc thì row nhường cho trang cuộn). Comfy không có hai cử chỉ này (ngón tay cuộn trang), và kéo ngang chỉ nhận chuột. Bước ghi qua `DebugRegistry.Run` (không vạch log, không toast) rồi đọc lại giá trị setter thật sự giữ. **Gần đây** ghi **một lần** ~0,6 s sau bước cuối (hoặc ngay khi đổi trang / đóng panel), không ghi từng bước; gõ tay vào ô số ghi ngay như trước.
- **Nút chọn**: chọn là áp ngay qua luồng của node (`Confirms()` → trang xác nhận như trước). enum có nút `…` như trước, `Node.Choice` không.
- **Ô đối số**: đối số lần chạy trước điền sẵn, nhớ theo **path + số tham số** qua phiên (PlayerPrefs `DebugHub.LastArgs`, chỉ ghi khi chạy từ panel: ▶ / Enter / trang nhập); chưa dùng thì lấy `.Defaults()`. Tên tham số ở dòng phụ. Giá trị sai thì ô đỏ và ▶ báo lỗi, không chạy.
- **Cửa sổ hẹp**: tên không vừa một dòng cạnh khối điều khiển (cột tên có `flex-basis` tối thiểu 320 đơn vị) thì khối (và dải chip) xuống một dòng riêng ở đáy row, sát phải, nhãn lấy lại cả bề ngang; rộng lại (xoay máy, đổi nấc) thì về một dòng.
- **Kích thước**: Comfy giữ điều khiển cao 132 đơn vị panel (= 44 px ở viewport 360), nút −/+/▶ vuông; Compact nhỏ hơn (96).
- **Lên cò** (`.Confirms()` trên `ActionNode`, ▶ của ô đối số, dòng Gần đây): một row lên cò tại một thời điểm, bấm row khác thì row trước tự gỡ. Trang `live: true` (nhịp 0,25 s, xem **Mở rộng UI**) **bỏ nhịp** trong lúc một row đang lên cò hoặc đang giữ −/+, **và** trong lúc đang gõ trong một ô nhập hoặc đang giữ pointer trên nội dung trang (nút đang nhấn, slider đang kéo): cò còn nguyên cho lần bấm hai, nút đang giữ không bị nhả, ô đang gõ không mất focus.

Row chạy ngay (`ActionNode` không tham số) và switch là **row hẹp**: ở mật độ Compact, trang lệnh xếp chúng 2 cột (xem **Panel › Mật độ**). `Render` chỉ báo cờ hẹp, panel ghép cặp.

`FolderNode` chỉ gọi `Children` khi trang của nó đang mở. `Children` (hay bất kỳ trang nào) ném exception thì trang hiện một dòng lỗi thay vì vỡ panel; trang Live ném liên tục thì chỉ log một lần.

### `Execute`

| Node | 0 đối số | 1 đối số | khác |
|---|---|---|---|
| `ActionNode` | chạy nếu không tham số | chạy nếu arity khớp | theo arity |
| `ValueNode` | trả giá trị hiện tại | parse theo `Declared` rồi `Set` | lỗi |
| `FolderNode` | lỗi | lỗi | lỗi |

Tách tham số bằng `DebugValues.SplitArguments`: quote và ngoặc (lồng được) là một đối số.

`$ten` trong đối số là biến (xem Advanced); chuỗi thật bắt đầu bằng `$` viết `$$`.

### Ẩn nhanh cả hub

```csharp
DebugHub.Visible = false;   // đóng panel + ẩn entry (chỉ phiên này, không nhớ qua phiên)
DebugHub.Visible = true;    // hiện entry lại (chỉ ăn khi đã mở khoá)

// Chụp màn hình sạch: ẩn mọi thứ hub vẽ (panel, bong bóng, dock, ô FPS, ô log, dòng kết quả) tới khi Dispose,
// không đóng panel hay đổi trạng thái nào — khác Visible = false.
using (DebugHub.HideForCapture())
{
    yield return new WaitForEndOfFrame();
    var shot = ScreenCapture.CaptureScreenshotAsTexture();
}
```

## Mở rộng UI

Chọn bậc thấp nhất đủ dùng. Bậc nào cũng ra một row cùng khung, cùng theme: hub vẽ nhãn và mô tả, widget lấp phần nội dung (`Inline` bên phải nhãn, `Block` dải rộng dưới nhãn).

**Bậc 0 — không viết gì.** `bool` → công tắc, số → `−/+`, `enum` → nút chọn (≤ 4 giá trị) hoặc trang chọn, `Color` → ô màu. Bảng đầy đủ ở **Row suy từ node**.

**Bậc 1 — widget dựng sẵn**, trong `AddFolder` / `Node.Section` như node khác:

```csharp
Node.Status("Remote", () => ready ? Status.Good("đã nhận") : Status.Warn("chưa có"))
Node.Progress("Khay", () => (used, capacity))
Node.Bars("Cỡ quả", () => sizeCounts)            // IReadOnlyList<(string label, float value)>, tối đa 12 hàng
Node.Slider("Tốc độ", () => speed, v => speed = v, 0f, 3f)   // set khi thả tay; chạm số để gõ
Node.Slider("Sáng", () => light, v => light = v, 0f, 1f, live: true)   // set liên tục lúc kéo
```

`Slider` mặc định chỉ `set` khi thả tay (một lần cho cả cú kéo) — hợp với setter tốn kém. Setter rẻ (gán một biến) mà cần thấy kết quả ngay khi kéo thì `live: true`.

Đặt thẳng trong cây Lệnh: `DebugHub.AddWidget(this, "remote.status", "…", () => new StatusWidget(() => …))`.

**Bậc 2 — đăng ký theo kiểu** (lúc khởi động, toàn cục, đè được): mọi `AddValue` / `Node.Value` khai đúng kiểu đó hiện bằng widget này.

```csharp
DebugHub.Register<LevelPreset>(node => new LevelPresetWidget(node));
```

**Bậc 3 — tự dựng.** Một chỗ: `Node.Custom("Preview", create: () => new Image(), update: e => ((Image)e).image = tex, block: true)`. Dùng lại: lớp con `DebugWidget`, đặt vào trang bằng `Node.Widget("Heatmap", () => new HeatmapWidget(…))` (trong folder) hoặc `DebugHub.AddWidget(this, "stats.heatmap", "…", () => new HeatmapWidget(…))` (cây Lệnh):

```csharp
public sealed class HeatmapWidget : DebugWidget
{
    public override WidgetLayout Layout => WidgetLayout.Block;
    public override VisualElement Create() { … }   // dựng khung một lần
    public override void Update() { … }            // đọc dữ liệu, sửa phần đã dựng — mỗi nhịp Live và lúc mở trang
    public override void Release() { … }           // rời trang: gỡ sự kiện, giải phóng texture
}
```

Xem cả bốn bậc chạy thật ở **Hệ thống › Nâng cao › Demo widget** (`hub.demo.widgets`; chỉ Editor / Development build). Trang đó là code viết như code của project, đọc làm mẫu.

Luật:
- Qua các nhịp Live (0,25 s) hub giữ nguyên instance và element, chỉ gọi `Update`; rời trang / đóng hub là `Release`, quay lại là `Create` lại. Hub vá row tại chỗ mỗi nhịp, **mọi loại row** (công tắc, −/+, nút chọn, ô đối số, ô màu, tiêu đề nhóm, Gần đây, ghim, widget…); chỉ dựng lại khi cấu trúc trang đổi: thêm / bớt / đổi thứ tự / đổi loại row, ô nhập đổi kiểu hay chuyển giữa rỗng ↔ có chữ, nút `…` / ô màu xuất hiện hay biến mất. **Nhãn là khoá**: nhãn đổi mỗi nhịp (`$"Gold {n}"`) là nhịp nào cũng dựng lại — chạy hàm dựng hai lần mỗi nhịp, tệ hơn cả trước khi có vá; để số ở mô tả / chữ phụ. Vẫn đừng dọn dẹp trong `DetachFromPanelEvent`: nó bắn khi trang dựng lại. Cần nhanh hơn 4 lần/giây thì tự `element.schedule.Execute(…).Every(ms)`.
- Nhịp chỉ có ở trang **Live**: folder `live: true` (`AddFolder(…, live: true)`, `Node.Folder(…, live: true)`). Cây Lệnh không Live: `AddWidget` ở đó chỉ cập nhật lúc trang dựng lại (mở trang, quay lại, tìm) — chạy lệnh xong không tự làm mới; cần số sống thì đặt widget trong folder Live. (Widget đã ghim ra dock thì chip đọc lại 4 lần/giây, xem dưới.)
- Dữ liệu: widget dựng sẵn theo getter của node mới nhất mỗi nhịp. Widget của project giữ trạng thái factory đã bắt ở lần dựng đầu — đọc trạng thái sống bên trong lambda / `Update`, đừng bắt giá trị vào factory. Nhãn là khoá giữ widget qua các nhịp: giữ nó ổn định (nhãn `$"FPS {x}"` là dựng lại widget mỗi nhịp). Đổi loại widget dưới cùng nhãn thì widget dựng lại.
- `Layout` hub đọc một lần, lúc `Create`.
- Chữ của game trong element tự dựng: đặt `label.enableRichText = false`. Widget dựng sẵn dùng helper nội bộ của package (escape rich text…) mà project không với tới — project viết widget thì tự dựng element, không "chép một widget dựng sẵn ra sửa".
- `Create` hay `Update` ném exception: row đó thành dòng lỗi, log một lần, các row khác không sao.
- Phần tử tự kéo (slider, biểu đồ kéo ngang) gắn class `hub-drag` để kéo-cuộn bằng chuột không giành nó.
- Style: widget nằm trong `.hub` nên dùng thẳng biến `--hub-*`; class của widget dựng sẵn (`.widget-status--warn .widget-status__dot`, `.widget-progress__fill`, `.widget-bars__bar`…) ghi đè được qua **Theme Override** (xem **Đổi style từ project**). Widget của project để class trong USS Theme Override của project. Không đặt `absolute` ra ngoài phần của mình.
- Gỡ theo owner như mọi node: owner huỷ → node mất → row mất → `Release`.
- Trang Live bỏ nhịp khi đang gõ trong một ô nhập (`TextField`, `IntegerField`, `FloatField`…) của nội dung hoặc đang giữ pointer trên element của nội dung (nút đang nhấn, slider đang kéo) — dựng lại lúc đó là mất cú bấm/kéo. Cộng với luật của row lên cò / giữ −/+ (xem **Row suy từ node**).
- `Register<T>` áp cho mọi `ValueNode` hub dựng (`AddValue`, `Node.Value`, và node hub tự dựng cho inspector). Khớp đúng kiểu khai báo (`Color` không ăn cho `Color?` hay `Color32`, lớp con không tính); đăng ký lại cùng kiểu thì đè; `Register<T>(null)` gỡ đăng ký. Widget có thể nhận node có giá trị null.

**Widget trong cây Lệnh.** `AddWidget` đi qua `NodeRenderer` như mọi node nên có mặt ở mọi chỗ của trang Lệnh: nhóm thu gọn (thu thì không dựng widget nào), khối Nâng cao (`.Advanced()`), Đã ghim, kết quả tìm, trang thư mục. Lưới 2 cột của Gọn không ghép widget (Inline lẫn Block) và widget cắt mạch ghép của hai lệnh hẹp hai bên nó.

**Ghim widget.** Widget đăng ký bằng `AddWidget` (có path) ghim được như ô đọc (xem **Ghim**): ở **Đã ghim** là cả widget (tay nắm, số 1–9 như mọi ghim); chip trên dock là **bản đọc gọn** của widget — `Status` = chữ, `Progress` = `3 / 10` — đọc 4 lần/giây như ô đọc, bấm là copy. Riêng `Slider`: chip vẫn là ô đọc (tên + số), nhưng **chạm chip mở khay slider** của dock — một thanh kéo dùng chung cho mọi chip slider, nằm cùng hàng với chip, phía trong màn (dock bám trái thì khay bên phải chip), cao bằng chip, dài tối đa 640 đơn vị theo chỗ còn tới mép; chip dài quá thì khay sang hàng kế bên, về phía cột mọc ra. Khay chỉ có thanh kéo: số là của chip, chạy theo tay; `set` theo `live` của slider. Chip đang mở khay có nền ngọc. Đóng khi chạm lại chip, chạm chip khác, dock rảnh 3 s (như lúc dock mờ; đang giữ thanh thì không tính), dock ẩn / thu gọn. Không bắt chạm ra ngoài: chạm vào game vẫn tới game. Widget **không có bản gọn** (`Bars`, `Node.Custom`, lớp con của project) vẫn ghim được nhưng chip chỉ có tên; bấm chip mở panel ở tab Lệnh với Đã ghim mở, widget hiện đủ ở đó. Bản đọc gọn hiện chỉ có ở các widget dựng sẵn (hook `DebugWidget.Readout()` là `internal`; chưa mở cho project tự thêm chữ cho chip). Widget dựng bằng `Node.Section` / `AddFolder` không có path nên không ghim.

## Panel

Một panel duy nhất điều hướng theo stack, dạng ngăn kéo neo cạnh (xem **Ngăn kéo**). `×` = đóng (giữ stack, mở lại về đúng trang và đúng nấc); `‹` = lùi một tầng.

- **Cả hub là một `UIDocument`** (component `HubDocument` trên object gốc, một `PanelSettings`, không UIDocument thứ hai) chia thành bảy lớp, dưới lên trên: `Overlay` (ô FPS, ô log nổi), `Dock` (dock ghim), `Bubble` (bong bóng), `Password` (ô password), `Panel` (ngăn kéo), `Palette` (bảng lệnh), `Toast` (dòng kết quả). Mọi lớp dùng chung thước (mật độ, cỡ chữ, sàn chữ). Máy chưa mở khoá: gốc `UIDocument` rỗng, không element nào.
- **Thứ tự vẽ so với game**: `PanelSettings.sortingOrder` = `HubDocument.sortingOrder` (mặc định 30000). Lớn hơn `sortingOrder` của Canvas Overlay của game thì hub nằm trên và nhận chạm trước; hạ xuống dưới một Canvas nào đó nếu muốn Canvas ấy che hub.

- Entry bubble (như chat head Messenger): thả tay là bubble trôi theo đà rồi dính mép trái/phải gần điểm dừng — điểm dừng = chỗ nhấc tay + vận tốc × `momentum` (mặc định 0.18s, chỉnh ở Inspector). Thả nhẹ về mép gần, hất mạnh sang mép kia; dừng tay rồi mới nhấc thì không trôi. Kéo vào nút X ở đáy là bị hút vào, thả ra để ẩn hub. Bấm bubble mở panel (tab Lệnh, hoặc trang đang xem lúc đóng).
- Header ở gốc: hai tab **Lệnh / Log**, rồi nút nấc, `…` và `×`. Mỗi tab giữ chồng trang riêng: đang ở sâu trong Lệnh (Công cụ dev › Duyệt › một type), sang Log rồi bấm **Lệnh** là về đúng trang đó, đúng chỗ cuộn. Mở sâu hơn gốc (trang thư mục, nhập tham số, member…) thì header là `‹` + tiêu đề như cũ, kính lúp khi trang tìm được; ở chồng của tab Lệnh có thêm nút **Log** (icon log + chấm đếm như tab) để sang Log một chạm. Vừa chạy lệnh / method thì nút này mở gốc Log ở đúng vạch `› lệnh` của lần chạy đó (viền ngọc, chừa một hàng phía trên): log nó in ra nằm ngay dưới. Chỉ tính lần chạy do người dùng bấm trong hub (row, chip ghim, phím, bảng lệnh, method của bộ Duyệt); `DebugHub.Execute` từ code game vẫn để vạch trong log nhưng không thành đích của nút này. Tiêu đề tự co tới 80% cỡ chữ khi hẹp chỗ.
- Tab **Log**: trang log (xem **Trang Log**), trên tab là số lỗi + cảnh báo Unity chưa xem.
- **Công cụ dev** (`…` › Công cụ dev, bảng lệnh **Mở Công cụ dev**; không còn là tab): Objects, Duyệt (xem **Advanced**), **Thông tin máy** (xem dưới), Báo lỗi / Gửi message (khi có kênh, xem **Báo lỗi và message**), Trợ giúp.
- Tab **Log** có chip **Báo lỗi** cuối thanh lọc khi project có kênh báo lỗi: mở form `hub.report` chồng lên trang log.
- `…` ở gốc tab: thao tác của trang đang xem (Log: Copy tất cả, Gửi qua message, Xoá), rồi mục của hub, chia nhóm bằng tiêu đề mờ: *Hiển thị* (**Cỡ chữ (%)**, **Mật độ** `[Gọn][Thoáng]`, **Dòng kết quả** `[Lỗi][Tất cả]`), *Vị trí panel* (**Cỡ panel** `[Nửa màn][Toàn màn]`, **Đổi phía**), *Trên màn game* (**Dock ghim**, **Bong bóng**, **Ẩn hub**), *Bộ ghim* (**Copy bộ ghim (N)**, **Dán bộ ghim**), *Khác* (**Công cụ dev**, Trợ giúp). Cài đặt hai lựa chọn là hai nút chọn, không phải công tắc (công tắc phải kèm dòng "Tắt: …" mới hiểu). Row cài đặt không có nút `…` (copy / gán giá trị một cài đặt chẳng để làm gì), vẫn ghim được. Trang sâu hơn chỉ có `…` khi trang có thao tác riêng. Thêm mục: thêm một hàm vào `HubMenu.Items`.
- Trợ giúp: ghi chú của game (`DebugHub.Notes.Add(...)`, chỉ hiện khi có), hai trang tra **Tất cả lệnh** (cùng thứ tự cây lệnh, kèm kiểu tham số và mô tả; không gọi getter) và **Cú pháp address** (bấm một dòng là copy ví dụ), rồi cách mở / ẩn hub, cách đọc một dòng, tab và header, bảng lệnh, bàn phím. Cách mở hub đọc từ chính các trigger đang gắn: trigger tự viết override `Hint` để có dòng của mình (null = không nhắc).
- Giá trị hiển thị là dữ liệu của game nên được bọc `<noparse>`; description do code viết thì vẫn dùng rich text của UI Toolkit (`<size=80%>`, `<b>`, `<color>`…). Dòng kết quả ghép chữ game với markup của hub (tô lỗi) nên chữ game ở đó đi qua `LogText.Inert` (zero-width space sau mỗi `<`): log cheat in ra hiện nguyên chữ, kể cả khi có tag.

### Ngăn kéo

Panel là một **ngăn kéo neo vào một cạnh** của vùng an toàn, rộng hết cạnh đó, sâu theo nấc. Không còn popup giữa màn hình và nền tối.

| Nấc | Khi nào | Luật |
|---|---|---|
| **Dock** | panel đóng: bong bóng + dock ghim cạnh nó (xem **Ghim**) | chạm game bình thường |
| **Nửa màn** (mặc định) | vừa chỉnh vừa chơi | độ sâu kéo tới lần gần nhất (25–94% vùng an toàn, nhớ theo máy, riêng dọc / ngang); chưa kéo lần nào thì dọc 52% chiều cao, ngang 46% bề ngang (không hẹp hơn 1000 đơn vị panel). Chạm ra ngoài xuyên xuống game, **lệnh chạy xong không đóng panel**, phím dòng chờ người dùng (dưới đây) |
| **Toàn màn** | duyệt nhiều lệnh, đọc log | hết vùng an toàn; lệnh `DismissMode.ClosePanel` đóng panel như mặc định; phím dòng ăn ngay |

- **Cạnh**: màn dọc neo **Dưới** (ngón cái với tới, HUD của game ở trên vẫn thấy), màn ngang neo **Phải**. **Đổi phía** (`…` › Đổi phía, lệnh `hub.flip`, bảng lệnh **Đổi phía ngăn kéo**, code `DebugHub.SheetFlipped`): dọc lên **Trên** (khi cần thấy UI ở đáy game), ngang sang **Trái**. Nhớ **riêng cho từng hướng** (PlayerPrefs `DebugHub.SheetFlipPortrait` / `DebugHub.SheetFlipLandscape`): xoay máy là về đúng cạnh đã chọn cho hướng đó. Không có cạnh bên ở màn dọc (nửa bề ngang điện thoại không đủ một row) và không có Trên / Dưới ở màn ngang (nửa chiều cao chỉ vài row).
- **Tay nắm**: dải ở phía game của ngăn (cùng nền, có viên ở giữa). **Kéo** (quá touch slop 8 dp — tối thiểu 12 đơn vị — dọc trục của cạnh mới tính là kéo, không thì là bấm) để đổi độ sâu: ngăn **đứng ở điểm chiếu** `độ sâu lúc thả + vận tốc × 0,2 s` — thả chậm là đứng đúng chỗ tay, hất thì đi thêm theo đà. Điểm chiếu nông hơn 25% vùng là đóng, sâu hơn 94% là Toàn màn (khỏi kéo chính xác tới mép), ở giữa là Nửa màn ở đúng độ sâu đó và nhớ cho các lần mở sau (`DebugHub.SheetHeight` / `DebugHub.SheetWidth` trong HubStore). Mở / đóng / đổi nấc có chuyển động (~0,2 s): trượt vào từ mép, trượt ra rồi mới đóng (×, Esc, thả về mép), độ sâu chạy lò xo tới nấc mới. **Bấm** để đổi Nửa ↔ Toàn. Nút cửa sổ-nửa-dưới ở header cạnh `…` (gốc tab, sáng ngọc khi Nửa màn) cũng đổi Nửa ↔ Toàn.
- **Kéo ngoài tay nắm** (`SheetPull`), cùng ngưỡng và cách thả như tay nắm:
  - **Header** (tiêu đề, tab, nút, dòng address — kể cả bắt đầu trên một nút; trừ ô nhập): kéo dọc trục của cạnh là kéo ngăn, mọi cạnh, chuột lẫn chạm. Chạm / bấm vẫn là bấm; kéo ngang trên dải tab không kéo ngăn.
  - **Danh sách** (ngăn neo Dưới): đang ở đầu mà kéo xuống thì ngăn đi xuống (Toàn → Nửa, Nửa → đóng) thay vì giãn lố đầu danh sách. Kéo lên luôn là cuộn, cả ở Nửa màn — Nửa màn là để vừa chơi vừa cuộn; muốn lên Toàn màn thì kéo header. Phần tự kéo (slider, row số đang tua — class `hub-drag`) không bị giành.
- Nấc khác: `…` › **Nửa màn** (công tắc), lệnh `hub.half` (bool), bảng lệnh **Nửa màn** / **Toàn màn** (mở panel ở tab Lệnh nếu đang đóng), code `DebugHub.Sheet = DebugHubSheet.Full`. Lưu PlayerPrefs `DebugHub.Sheet` (`Half` / `Full`); đổi nấc lúc panel mở thì dựng lại trang đang xem (giữ stack, vị trí cuộn), chỉ đổi phía thì xếp lại chỗ.
- `Esc` ở gốc tab (không tìm): Toàn → Nửa → đóng. Hạ Toàn → Nửa bằng `Esc` chỉ cho lần mở này (không ghi `DebugHub.Sheet`). `×`, `` ` `` / `F1` đóng ngay.
- Cỡ ngăn không co theo nội dung: đổi trang không làm panel nhảy. Ngăn không có trần bề ngang / chiều cao riêng: window rộng hết cạnh.
- **Phím dòng ở Nửa màn chờ người dùng**: panel nằm đó trong lúc chơi, game có thể dùng chính `↑` `↓` `←` `→` `Enter` `Space` `P`. Nên phím dòng (xem **Bàn phím**: `↑/↓`, `Enter/Space`, `←/→`, `P`, `Alt+↑/↓`) chỉ ăn khi bàn phím **thuộc panel** (`DebugHubPanel.Engaged`): mở panel bằng phím (`` ` `` / `F1`, `Enter` ở bảng lệnh), mở bảng lệnh bằng phím lúc panel mở, bấm / chạm **trong window**, hoặc `↑/↓` lúc con trỏ nằm trên window. Bấm / chạm **ra ngoài window** (vào game) hoặc đóng panel là trả bàn phím cho game. Phím toàn cục (`` ` ``, `F1`, `Ctrl/Cmd+K`, `/`, `Alt+1–9`, `Esc`) và phím trong ô nhập của hub không đổi.
- Dock ghim ẩn khi panel mở. Dòng kết quả đứng **trên mép** ngăn Nửa màn neo Dưới; bảng lệnh vẫn là lớp phủ ở đỉnh màn hình.
- Chưa mở khoá: không đọc gì của ngăn kéo.

### Trang Lệnh

Trang chủ ngắn: nhiều lệnh mấy cũng chỉ là một danh sách tên nhóm. Path tách theo `.` thành cây (`prefs.set.int` → `prefs › set › int`). Từ trên xuống:

1. **Ô tìm** (dưới tab, ngoài vùng cuộn): bấm là mở **bảng lệnh** (xem dưới). Gọn có gợi ý `Ctrl K` (`Cmd K` trên máy Apple) ở mép phải. Ô tìm trong header (`OpenSearch`: khớp path và mô tả, nhãn là full path, chia trang 40, không quét `FolderNode` động) vẫn là kính lúp của trang sâu hơn.
2. **Đã ghim** (xem **Ghim**).
3. **Gần đây** (xem dưới): chỉ khi đã chạy gì, tối đa 3 dòng (`CommandsPage.RECENT_ON_PAGE`).
4. **Nhóm**, thu gọn sẵn, **mỗi lúc một nhóm mở** (mở nhóm này là thu nhóm kia). Nhóm = thư mục gốc; gốc có thư mục con (vd. `Cheat` chứa mọi cheat của game) thì **mỗi thư mục con là một nhóm** (`Level`, `Coin`…, id `Cheat/Level`) và lá trực tiếp của gốc là nhóm mang tên gốc. Hai nhóm trùng tên thì ghi kèm gốc (`Cheat › Time`). Node không có dấu `.` gom vào nhóm **Khác**. Nhóm có sao lên đầu.
5. **Hệ thống**, luôn cuối trang, tên mờ (của hub, không phải của game), không sao: mọi lệnh có sẵn không phải `hub.*` — **Tốc độ game** (`time.scale`: ô số `[−] 1 [+]` bước 0,25 — bấm vào số để gõ tốc độ bất kỳ từ 0 tới 100 — cùng nút **×0.5 ×1 ×2 ×5** dưới nhãn; ghim / Gần đây lưu từ bản bốn nút chọn (`time.scale ×2`) tự đọc thành `time.scale 2`, xem `LegacyArguments`), **Tua nhanh** (`time.skip`, nút **+1 phút** / **+10 phút**, tốc độ mặc định 10), **Ô FPS** (`view.fps`), **Ô log nổi** (`view.logs`), **Bộ nhớ** (`mem.used`, chỉ đọc); trong **Nâng cao**: **Dọn rác (GC)** (`mem.gc`), **Giải phóng asset** (`mem.unload`), **Đọc PlayerPrefs** (`prefs.get`, in cả kiểu đang lưu), **Ghi PlayerPrefs** (`prefs.set key value String|Int|Float`: ô key, ô value, kiểu chọn bằng hàng nút dưới nhãn; số thực nhận cả `1,5`; đổi kiểu của key đang có thì vẫn ghi nhưng dòng kết quả báo kiểu cũ. `prefs.set.str` / `.int` / `.float` cũ không ở trang Lệnh, vẫn có ở bảng lệnh, `Execute`, ghim), MAX debugger, AdMob inspector (`sdk.*`), Proxima (`console.proxima`), **Demo widget** (`hub.demo.widgets`: xem widget từng bậc, chỉ Editor / Development build — xem **Mở rộng UI**). Tên hiện là `Label` tiếng Việt, path giữ nguyên (dòng lệnh, ghim, Gần đây cũ vẫn chạy). Tóm tắt sau tên nhóm: tốc độ khác ×1, `FPS` khi ô FPS bật, `Log` khi ô log nổi bật.

- Dòng nhóm: nền như một row, tên đậm, tóm tắt của game nếu có (`DebugHub.GroupSummary`, chữ mờ sau tên), số lệnh, chevron (`›` thu / `⌄` mở), sao khi có từ 3 nhóm (`CommandsPage.STAR_MIN_GROUPS`). Nhóm đang mở nhớ theo máy (PlayerPrefs `DebugHub.OpenGroup`). Sao đặc = yêu thích, lưu `DebugHub.CommandCategoryFavorites` (id nhóm).
- Đã ghim / Gần đây là tiêu đề mờ, thu gọn được, nhớ riêng (PlayerPrefs `DebugHub.CollapsedSections`).
- Row của nhóm đang mở **thụt một bậc** dưới dòng nhóm (vạch dọc mờ ở lề), row trong khối Nâng cao thêm một bậc (`DebugHubPanel.Indented`). Row phải của một cặp hai cột không thụt.
- Trong một nhóm: lá là row của nó (qua `NodeRenderer.Render`); thư mục sâu hơn và `FolderNode` động là row mở trang; trang thư mục có kính lúp, tìm trong nhánh đó. Lệnh `.Advanced()` dồn vào khối **Nâng cao (n)** thu gọn ở cuối nhóm / trang thư mục.
- Thứ tự mỗi tầng, như `MenuItem` của Unity: `.Priority(n)` nhỏ lên trước; thư mục đứng ở priority nhỏ nhất trong nó; thư mục và lệnh xen nhau theo priority. Trùng priority thì thư mục trước, thư mục theo tên, lệnh theo thứ tự đăng ký. Kết quả tìm không theo priority.
- Mật độ Gọn ghép row hẹp hai cột **trong từng nhóm** (khi window đủ rộng).
- Trang dựng một lần mỗi lần mở / làm mới (không Live), không chia trang: chỉ một nhóm mở một lúc. Danh sách khác (kết quả tìm, phần tử, method, instance) vẫn chia trang 40.
- Trang có list riêng (member, type, instance, Objects) tự lọc list của nó.

### Gần đây

6 dòng lệnh khác nhau chạy gần nhất (path + đối số), mới nhất trên cùng. Mỗi dòng: icon chạy lại + `tên đối số` (value: `tên = giá trị`), dòng phụ là nhóm của lệnh. Bấm là chạy lại qua đúng luồng của panel: xác nhận (`Confirms()` → bấm hai lần ngay trên dòng), dòng kết quả, `HidesHub`; chạy xong lại lên đầu.

- Luật ghi một bản cho panel, Gần đây và `Execute`: `ActionNode` chạy xong là ghi (kể cả không tham số), `ValueNode` chỉ ghi khi gán. **Không** ghi: công tắc `bool` (bật/tắt ngay trên dòng của nó), đối số là reference Unity (chạy lại ra object khác), node do reflection / `FolderNode` sinh (không có path), gửi báo lỗi / message.
- Dòng y hệt đã có thì dời lên đầu; value chỉ một mục mỗi path (gán lần sau thay giá trị cũ).
- Lưu PlayerPrefs `DebugHub.Recents` (path và đối số tách riêng, ghi ngay). Lệnh đang không đăng ký (owner đã huỷ, scene khác) thì mục **ẩn**, không xoá: vào lại là có lại. Số trên tiêu đề chỉ đếm mục đang hiện.
- Chuyển từ bản cũ: lần đầu đọc, `DebugHub.LastCommand` (nút repeat) thành mục đầu rồi bị xoá, cùng cờ `DebugHub.RepeatButton`.
- Chạy lệnh lúc panel đang mở: trang Lệnh vá lại giá trị đang hiện ở nhịp kế tiếp, nhưng **số dòng và thứ tự Gần đây đứng yên** (row dưới ngón tay không đổi lệnh, mục mới không chèn lên đẩy cả trang xuống); Gần đây xếp lại ở lần mở panel / đổi trang / đổi tab kế tiếp. Mục mà lệnh vừa thôi đăng ký (đổi scene) thì vẫn bị bỏ ngay.

### Ghim

Biến bất kỳ dòng lệnh nào thành nút trên màn game (dock cạnh bong bóng) và trong mục **Đã ghim** đầu trang Lệnh.

| Dòng | Ghim thành | Ví dụ |
|---|---|---|
| `ActionNode` không tham số | nút chạy | `+1000 Coin` |
| `ActionNode` có tham số | nút preset, đối số cố định lúc ghim (đang gõ trên row / lần trước / `.Defaults()`) | `goto 25` |
| `ValueNode` bool / số / enum, `Node.Choice` | điều khiển sống: công tắc, `− giá trị +`, bấm là lựa chọn kế tiếp | `scale − 1 +` |
| `ValueNode` chỉ đọc (hoặc kiểu không sửa được trên chip) | ô đọc, bấm là copy | `level 12` |
| `ValueNode` + giá trị cố định (Ghim preset, dòng Gần đây) | nút gán | `coin = 50000` |
| `WidgetNode` (`DebugHub.AddWidget`, có path) | ô đọc: chip là **bản đọc gọn** của widget (Status = chữ, Progress = `3 / 10`), đọc 4 Hz, bấm là copy; Slider thì chạm mở khay slider cạnh chip. Widget không có bản gọn (Bars, `Node.Custom`, lớp con của project) vẫn ghim được nhưng chip chỉ có tên và bấm là mở panel ở tab Lệnh với Đã ghim mở | `Remote: đã nhận` |

**Ghim ở đâu**

- Biểu tượng ghim cuối row, **luôn hiện** ở cả hai mật độ: chưa ghim thì rỗng và mờ (rê chuột vào row thì rõ), đã ghim thì đặc màu ngọc. Bấm là ghim / bỏ ghim.
- **Giữ row 0,45 s** (Thoáng; trượt quá 8 đơn vị panel là đang cuộn, thôi) hoặc **chuột phải** (Gọn, Thoáng cũng ăn): menu **Ghim ra màn hình** / **Bỏ ghim**, **Ghim preset "tên = giá trị"** (giá trị ghi được), **Copy dòng lệnh**, **Copy giá trị** (widget: không có Copy dòng lệnh vì không chạy được; có Copy giá trị khi có bản đọc gọn). Menu là một trang như `…`, chọn xong tự lùi.
- Row lệnh có tham số ghim đúng đối số đang gõ (`Ghim "goto 25"`). Biểu tượng **đặc** khi **đúng** bộ đối số đang gõ đã ghim (bấm = bỏ ghim đúng bộ đó); lệnh đã ghim với bộ khác thì biểu tượng **rỗng màu ngọc** (bấm = ghim thêm bộ đang gõ). Biểu tượng đổi theo lúc gõ.
- Dòng **Gần đây** ghim được: ghim đúng dòng lệnh đó.
- **Bảng lệnh**: Shift+Enter ghim / bỏ ghim đúng dòng đang chọn. **Bàn phím**: `P` trên dòng chọn, `Alt+↑/↓` trên một dòng của Đã ghim đổi chỗ, `Alt+1–9` chạy ghim N.
- Code: `Pins.Toggle(path, args)`, `Pins.Move(from, to)`, `DebugHub.RunPin(i)`, `Pins.Export()` / `Pins.Import(text, replace, out skipped)`.

**Mục Đã ghim** (đầu trang Lệnh, trước Gần đây): ghim theo thứ tự; ghim sống dựng như row thường (qua `NodeRenderer`), ghim có đối số là row chạy preset, ghim widget là cả widget. Tay nắm bên trái: kéo lên / xuống để xếp (thứ tự này là số 1–9). Gọn có số 1–9 trước nhãn. Một cột cả ở Gọn. Thu gọn như mọi mục (id `#pins`). Chưa ghim gì: lời nhắc theo cách ghim của mật độ — chỉ ở Toàn màn; Nửa màn bỏ hẳn mục rỗng (trừ khi game đặt bộ ghim) để không phí một dòng.

**Bộ ghim**: game đặt sẵn vài bộ theo việc test bằng `DebugHub.PinSet("Test IAP", "iap.result", "coin.add 1000")`. Có bộ nào thì đầu mục Đã ghim là hàng chip **Của tôi** + từng bộ (xuống dòng khi hẹp); chọn một bộ là mục Đã ghim, dock và `Alt+1–9` đổi theo, nhớ qua phiên (PlayerPrefs `DebugHub.PinSet`; bộ đã chọn mà cảnh này chưa đặt thì tạm về Của tôi). Bộ đặt sẵn **chỉ đọc**: ghim / bỏ ghim / dán lúc đang xem nó là sửa **Của tôi** và chuyển sang Của tôi; không có tay nắm để xếp. Copy bộ ghim copy bộ đang xem. Game không đặt bộ nào thì không có hàng chip.

**Dock** (màn game):

- Cột chip cạnh bong bóng, cùng mép với bong bóng; bong bóng ở nửa dưới thì mọc lên, nửa trên thì mọc xuống; ghim 1 luôn sát bong bóng. Cao tối đa tới mép vùng an toàn, quá thì cuộn.
- Đầu dock là **nút bật/tắt**: icon ghim + mũi tên (màu ngọc, nền ngả ngọc để thấy ngay là bấm được). Đang mở: chỉ icon + mũi tên, gọn; bấm thì thu gọn còn **icon + N ghim + mũi tên** (nhớ qua phiên, `DebugHub.PinDockCollapsed`; chưa chọn bao giờ thì mở). Mũi tên chỉ về phía danh sách mở ra khi đang thu gọn, ngược lại (về phía bong bóng) khi đang mở. Ghim thêm một lệnh thì dock mở ra.
- **Mờ khi rảnh**: 3 s không ai chạm (rê chuột / bấm xuống header hay chip, bấm chip, chạy ghim bằng phím `DebugHub.RunPin`, chip đang lên cò `.Confirms()`) thì cả dock (nền, chữ, icon — `opacity` của gốc dock) mờ còn 90% (`PinDock.IDLE_ALPHA`) trong 0,25 s. Mức này chọn theo độ tương phản chứ không theo cảm giác: chữ chip là màu sáng trên nền chip tối nằm thẳng trên game, nền nhạt hơn nữa thì nền game sáng lộ ra và chữ chìm (mức cũ 35% chỉ còn 1,2:1 trên nền trắng). Ở 90% chữ ngọc giữ ≥ 4,5:1 trên nền trời, ≥ 3:1 trên nền trắng — test `IdleFade_KeepsTextContrast_OnBrightGame` tính lại từ đúng các hằng; rê chuột vào hay bấm xuống là rõ ngay và đếm lại 3 s. Mờ **không chặn chạm**: chip ăn ngay ở lần bấm đầu, không cần bấm "đánh thức" trước. Dùng giờ thật (`time.scale = 0` vẫn mờ); dock ẩn thì không tính giờ, hiện lại là rõ.
- Chip nhẹ hơn: nền nhạt (alpha 0,80). **Gọn** thu chiều cao chip, đệm hai bên, nút −/+ và header 10%; **Thoáng** giữ cỡ cho ngón tay (chip 112 đơn vị panel, tham chiếu 1080, ≈ 112 px thật ≥ 44).
- Là lớp `Dock` của chính `UIDocument` hub (nằm dưới bong bóng và panel), dùng thước của hub (cả mật độ). Cột chip không nhận chạm ngoài chip, không có nền chặn: chạm vào khe giữa các chip đi xuống game. Chip rộng theo chữ, cả cột rộng theo chip dài nhất (kể cả lúc lên cò).
- Ẩn khi panel mở, khi đang kéo bong bóng, khi hub ẩn (`DebugHub.Visible = false`, `hub.hide`, lệnh `.HidesHub()` vừa chạy), khi tắt `hub.pins` (nhớ qua phiên).
- Giá trị trên chip đọc lại 4 lần/giây, **chỉ** khi dock đang hiện và không thu gọn.
- Gọn: số 1–9 trước nhãn chip.

**Luật**

- Chạy từ chip đi đúng luồng của trang Lệnh (`CommandsPage.RunNow`): dòng kết quả, luật Gần đây (công tắc bool không ghi; −/+ ghi một lần sau khi dừng), `Dismiss` / `HidesHub`. Chip và row loé lên khi chạy.
- `.Confirms()`: bấm hai lần trong 2,5 s ngay tại chip (nền đỏ, `Bấm lần nữa: …`) — cùng lớp `Arming` với row. Không thấy chip để tô đỏ — dock thu gọn, hoặc dock đang ẩn (`Alt+N` lúc panel mở / hub ẩn) — thì báo `Bấm lần nữa: …` ở dòng kết quả; cò vẫn hết hạn sau 2,5 s dù dock ẩn, `Alt+N` lần hai trong hạn mới chạy.
- **Ghim chết**: lệnh chưa đăng ký ở cảnh hiện tại (owner đã huỷ, iKit gỡ cheat) → chip mờ, gạch ngang, vẫn giữ chỗ; bấm báo "chưa có trong cảnh này"; lệnh đăng ký lại là tự sáng. Theo `DebugRegistry.Added` / `Removed` (+ `Version`), không quét registry mỗi frame; owner chết thì dock hỏi chính entry đang giữ (`Alive`) mỗi nhịp đọc.
- Không trùng: cùng path (không phân biệt hoa thường) và cùng đối số là một ghim.
- **Lưu** PlayerPrefs `DebugHub.Pins`: mỗi ghim một dòng lệnh `path đối số`, đúng cú pháp `DebugHub.Execute` — copy cả bộ sang máy khác được. Dán (`…` › **Dán bộ ghim**, bảng lệnh **Dán bộ ghim**): thêm vào cuối bộ hiện có, dòng đã có không thêm lần nữa; báo "Đã thêm N ghim, bỏ M dòng" (clipboard trống hoặc không có dòng hợp lệ thì báo lỗi, không đổi gì). Copy (`…` › **Copy bộ ghim (N)**, bảng lệnh **Copy bộ ghim**): cả bộ vào clipboard, báo "Đã copy N ghim". Cả hai hiện dòng kết quả bất kể cài đặt `hub.results`. Dán: bỏ dòng không đọc được (rỗng, path trong nháy / ngoặc) và dòng đã có, **giữ** dòng mà lệnh chưa đăng ký. Cờ dock: `DebugHub.PinDock` (`hub.pins`), `DebugHub.PinDockCollapsed`.
- Chưa mở khoá: không dựng dock, không đọc `DebugHub.Pins`, không nghe sự kiện nào. Dock dựng lúc hub hiện mà đã có ghim, hoặc lúc ghim cái đầu tiên.
- "Ghim" chỉ còn nghĩa **ghim ra màn hình**. Đưa address vào Objects là **Theo dõi** (nút `…`).

### Bảng lệnh

Gõ tên, gõ luôn tham số, Enter. Hộp nổi gần đỉnh màn hình, ở lớp `Palette` của hub (trên panel, không nằm trong panel) nên **mở được khi panel đóng** — chạy lệnh ngay trên màn game. Mở bằng ô tìm của trang Lệnh, `Ctrl+K` / `Cmd+K`, `/` (xem **Bàn phím**). Bấm ra ngoài hộp (nền tối 25%) hoặc `Esc` là đóng.

- **Ô trống**: nhóm **Gần đây** (đúng dòng đã chạy, kèm đối số) rồi **Đã ghim**; lệnh chưa đăng ký bỏ qua.
- **Tìm mờ** trên tên lá (`PaletteSearch.Fuzzy`): mọi chữ gõ (bỏ khoảng trắng) có mặt theo thứ tự, không phân biệt hoa thường, **bỏ dấu tiếng Việt** (tách dấu, `đ` → `d`): `gtl` ra `GoToLevel`, `bat` ra `Bật`. **Luật loại khớp lỏng** (không có ngưỡng điểm): mỗi chữ khớp phải ở đầu từ, **hoặc** liền ngay chữ khớp trước, **hoặc** cùng từ với chữ khớp trước (viết tắt trong một từ: `gt` → `goto`, `cfg` → `config`); chữ khớp đầu tiên phải ở đầu từ hoặc mở một đoạn liền ≥ 2 chữ (`oin` → `coin`). Vì vậy không nhảy từ một từ sang giữa từ khác: `coin` không còn ra "Đưa mọi **co**ng tắc về mặc định". Điểm: chữ ở đầu từ (sau dấu cách / `.` / `_` / `-`…, chữ hoa giữa camelCase, số đầu tiên) 8, chữ thường 1, liền chữ trước +4, trừ 0,05 mỗi ký tự trải; **tên lá đúng bằng chữ gõ** (bỏ dấu, hoa thường, khoảng trắng) +30 — lên đầu (`coin` → `Coin` trước `+100 Coin`); **tên lá bắt đầu bằng chữ gõ** +10 — trên khớp giữa từ. Không khớp tên thì thử `nhóm tên` (`coin add`), trừ 3. Lệnh vừa chạy cộng tới 3 (giảm 0,3 theo vị trí trong Gần đây). Chữ khớp tô xanh ngọc; tên, nhóm, đối số là dữ liệu nên qua `LogText.Escape`.
- **Tham số sau tên**: thử tách dòng ở mọi chỗ giữa hai từ (tách bằng `DebugValues.SplitArguments` như ô nhập: nháy, ngoặc giữ một đối số), phần sau phải hợp với node (`PaletteSearch.ParseArgs`), hợp thì +6:
  - lệnh: đúng số tham số, mỗi cái parse được theo kiểu (`goto 30`, `warp 3 4`; thiếu / thừa thì cách tách đó không khớp);
  - giá trị ghi được: một đối số — số (`coin 50000`, `1,5` = `1.5`), bool `on/off/bật/tắt/1/0/true/false/yes/no` (`fps off`), enum / `Node.Choice` theo chữ đầu, khớp đủ được ưu tiên (`quality lo` → `Low`), chuỗi;
  - không nhận: object Unity, list (tìm theo tên trong scene ở mỗi phím gõ thì đắt), giá trị chỉ đọc.
- Tối đa 30 dòng, thấy 9, còn lại cuộn. Dòng: tên (+ đối số đậm, giá trị là `= v`), nhóm mờ, `– đã ghim`; bên phải: tham số còn thiếu `‹level›`, giá trị hiện tại, hoặc `đang dùng` của lệnh hub.
- **Lệnh của hub** (điểm −1): Mở Log, Mở Công cụ dev, Mật độ Gọn (chuột) / Thoáng (chạm), Chữ to hơn / nhỏ hơn, Dòng kết quả: chỉ lỗi / tất cả, Nửa màn / Toàn màn (mở panel nếu đang đóng), Đổi phía ngăn kéo, Copy bộ ghim (`Pins.Export()` vào clipboard), Dán bộ ghim (`Pins.Import`, thêm vào cuối), Trợ giúp. Mở Log / Công cụ dev / Trợ giúp mở panel nếu đang đóng.

| Phím | Dòng đang chọn | Làm gì |
|---|---|---|
| `Enter` | lệnh không tham số / có đối số đã gõ | chạy, đóng bảng. Đối số đã gõ nhớ cho row (`LastArgs`, `ArgsFor`) |
| | lệnh có tham số, chưa gõ | điền `tên ` rồi chờ đối số (tên lá trùng lệnh khác thì điền cả nhóm `cheat coin add `) |
| | giá trị + đối số | gán |
| | bool không đối số | bật / tắt |
| | số, enum, chuỗi không đối số | điền `tên ` |
| | chỉ đọc (hoặc kiểu không gõ được) | copy giá trị |
| | lệnh hub | chạy |
| `Enter` (`.Confirms()`) | | lần đầu lên cò dòng (đỏ, `Enter lần nữa: …`, 2,5 s, cùng `Arming` với row), lần hai chạy; gõ tiếp là gỡ |
| `Shift+Enter` | | ghim / bỏ ghim đúng dòng: có đối số → preset; lệnh có tham số chưa gõ → đối số lần trước / `.Defaults()`; giá trị → ghim sống. Bảng vẫn mở |
| `Tab` | | điền `tên ` |
| `↑` `↓` | | chọn dòng (giữ để lặp) |
| `Esc` | | đóng |

- Chạy đi đúng luồng của row (`CommandsPage.RunNow`): dòng kết quả theo `ResultLine`, Gần đây, `Dismiss` (mặc định đóng panel nếu đang mở) / `HidesHub`. Panel còn mở sau khi chạy thì dựng lại (giá trị, Gần đây).
- Chạm vào một dòng = `Enter` trên dòng đó. Chân bảng `Enter chạy – Shift+Enter ghim – Tab điền tên – Esc đóng` chỉ ở Gọn.
- Bàn phím ảo (Thoáng): nút **Xong** của bàn phím = `Enter` trên dòng đang chọn; Huỷ / chạm ra ngoài chỉ rời ô (chữ đã gõ vẫn giữ). Gọn luôn giữ con trỏ trong ô; Thoáng chỉ lấy lại sau khi bảng tự điền chữ.
- Dựng bằng code lần đầu mở (`CommandPalette`), máy chưa mở khoá không có element nào. Widget có trong kết quả tìm: chữ phụ là bản đọc gọn, `Enter` copy; widget không có bản gọn thì báo "widget, xem trong panel" (bảng vẫn mở).

### Bàn phím

Chỉ khi máy **đã mở khoá**: `HubKeyboard` tạo lúc mở khoá, `DebugHub.Update` gọi nó mỗi frame (thứ tự −100, trước EventSystem / `PanelEventHandler`); trước đó không đọc phím nào. Đọc phím như `KeyPressDebuggerAuthenticationTrigger` (chỉ Input System → `Keyboard.current`, còn lại `Input`); test thay nguồn phím qua `IHubKeyReader`.

| Phím | Ở đâu | Làm gì |
|---|---|---|
| `` ` `` / `F1` | mọi lúc | mở / đóng panel; hub đang ẩn (`hub.hide`, kéo vào X) thì hiện lại (nhớ qua phiên) |
| `Ctrl+K` / `Cmd+K`, `/` | mọi lúc | bảng lệnh (Ctrl/Cmd+K lần nữa: đóng) |
| `Alt+1–9` | panel mở hay đóng | chạy ghim N (`DebugHub.RunPin`) như bấm chip của dock |
| `Esc` | | đóng bảng lệnh → lùi trang (menu `⋯`, menu ghim, trang sâu hơn) / đóng ô tìm → hạ nấc: Toàn → Nửa (chỉ lần mở này, không đổi nấc đã lưu) → đóng panel |
| `↑` `↓` | panel mở | chọn dòng kế / trước trong các dòng bấm được (cả tiêu đề mục), cuộn cho dòng vào khung; giữ để lặp |
| `Enter` / `Space` | dòng chọn | chạy (`.Confirms()`: hai lần), bật/tắt công tắc, vào ô số, chạy ô tham số (▶), lựa chọn kế của nút chọn, mở trang / thu gọn mục |
| `←` `→` | dòng chọn | số: bước (Shift ×10); nút chọn: sang trái / phải (kẹp hai đầu); công tắc: tắt / bật |
| `P` | dòng chọn | ghim / bỏ ghim (như biểu tượng ghim) |
| `Alt+↑` / `Alt+↓` | dòng của Đã ghim | đổi chỗ với ghim kề bên (`panel.MovePin`); dòng chọn đi theo |
| `↑` `↓` | ô số / ô tham số của hub | tăng / giảm (Shift ×10; ô tham số chỉ khi tham số là số) |
| `Enter` | ô số / ô tham số của hub | chốt (ô tham số: chạy), về dòng |
| `Esc` | ô nhập của hub | **huỷ** chữ đang gõ, rời ô, **không gán** (ô số / ô giá trị về giá trị đã chốt; ô tham số / ô của trang nhập về chữ lúc vào ô; ô tìm giữ từ khoá); dòng chứa ô thành dòng chọn |

- Dòng chọn có **viền xanh ngọc** (cả hai mật độ), cùng tồn tại với hover của Gọn. Chưa bấm phím thì không có viền; đóng panel là quên. Trang dựng lại (bật/tắt, ghim, Live) vẫn giữ đúng dòng (theo path + đối số, không theo element).
- Đang gõ ở **ô nhập của game** (uGUI `InputField`, `TMP_InputField` đang được chọn trong EventSystem, hoặc ô chữ sửa được của UI Toolkit đang giữ focus trong một `UIDocument` **khác** của hub): hub bỏ qua mọi phím (kể cả `Esc`). Ô nhập của hub là `TextField` tự đọc phím của nó (`Esc`, `Enter`, mũi tên như bảng trên); `HubKeyboard` thấy một ô của hub đang giữ focus thì bỏ qua, và frame nào ô đã xử lý một phím thì nó bỏ cả frame đó (không đọc phím hai lần).
- **Nửa màn**: phím dòng (`↑/↓`, `Enter/Space`, `←/→`, `P`, `Alt+↑/↓`) chỉ ăn khi bàn phím thuộc panel — xem **Panel › Ngăn kéo**. `Esc` ở gốc tab hạ một nấc (Toàn → Nửa → đóng).
- Nút của hub đang giữ focus (vừa bấm chuột; kể cả selection của EventSystem nếu có) thì được nhả khi bấm `Enter` / `Space` / mũi tên: phím không bấm hộ nút đó. Dòng chọn bằng phím chỉ là viền và cờ của hub, không phải focus của UI Toolkit.
- Gợi ý phím chỉ ở Gọn: `Ctrl K` trên ô tìm, chân bảng lệnh; số 1–9 trên ghim (Đã ghim, dock).

### Mật độ

Hai mật độ, chọn theo cách trỏ chứ không theo kích thước màn (giả lập Android trên PC có màn như điện thoại mà tester dùng chuột):

| | **Compact** (Gọn — chuột) | **Comfy** (Thoáng — ngón tay) |
|---|---|---|
| Cỡ | cả hub nhỏ lại còn 0,6 (panel, header, row, chữ, bong bóng, dòng kết quả, ô password, ô FPS) | như trước khi có mật độ |
| Trang lệnh | row hẹp liền nhau xếp 2 cột khi window rộng ≥ 1400 đơn vị panel (mỗi cột ~18 ký tự + công tắc; khung điện thoại của Game view / giả lập là một cột) | một cột |
| Rê chuột | row sáng lên; nút `…` của row giá trị chỉ hiện lúc rê (hoặc khi row được chọn bằng phím), cột của nó vẫn chừa chỗ; **tooltip** mô tả đầy đủ sau 0,45 s | không (màn chạm sẽ sáng kẹt); `…` luôn hiện |
| Dòng phụ (mô tả / trạng thái) | **một** dòng dưới nhãn, dài thì cắt `…` | tối đa **hai** dòng, cắt `…` |
| Ghim | biểu tượng ghim luôn hiện (rõ hơn khi rê chuột); chuột phải mở menu ghim; số 1–9 ở Đã ghim và dock | biểu tượng ghim luôn hiện; giữ row 0,45 s mở menu ghim |
| Gợi ý phím | `Ctrl K` trên ô tìm, chân bảng lệnh | không |
| Vùng bắt thanh cuộn | rộng 40 đơn vị panel (nhỏ theo hệ số cỡ của mật độ), chỉ con trượt nhận chạm | như Gọn, hệ số 1 |

- Một chỗ đổi cỡ: `PanelSettings.scale` của hub. Asset là **Constant Pixel Size** (không phải Scale With Screen Size — UI Toolkit tính tỉ lệ đó bằng trung bình cộng nên màn ngang ra to hơn bản uGUI cũ). `HubDocument.SetScale` đặt `scale = HubScale.ScreenUnit(màn) × hệ số cỡ`, `ScreenUnit` = √(W·H / (1080·1920)), hệ số cỡ = `HubScale.Effective` (xem **Cỡ chữ**; mật độ góp `HubDensity.COMPACT_SCALE`). Hằng layout trong USS là đơn vị panel (tham chiếu 1080×1920) nên nhỏ theo. Xoay máy thì áp lại. Lần đầu hệ số khác asset, hub lấy một bản riêng của `UI/DebugHubPanelSettings.asset` (asset của package không bị sửa).
- **Row hẹp** (`NodeRenderer.IsNarrow`): `ActionNode` chạy ngay (không tham số, không awaitable) và switch `bool` ghi được. Chỉ trang lệnh (trang Lệnh — trong từng mục, trang thư mục, trang của `FolderNode`) ghép, và không ghép kết quả tìm (nhãn là full path). Hai row hẹp **liền nhau** chung một hàng, chia đôi chiều ngang; row hẹp lẻ giữ cả hàng. Row hẹp ở Gọn là một dòng: description đi sau tên, dài thì cắt `…`, row không cao thêm.
- **Mô tả**: dòng phụ của row không bao giờ thành cả đoạn (Gọn một dòng, Thoáng hai). Mô tả đầy đủ: **tooltip** (Gọn — thẻ tối cạnh row, trong window, hiện sau 0,45 s rê chuột, ẩn khi chuột rời row / cuộn / bấm / dựng lại trang; chỉ row bị cắt hoặc có trạng thái `.Shows()` thay mô tả; lúc không rê gì không tốn gì mỗi frame) và **dòng đầu của menu giữ dòng / chuột phải** (chữ, không bấm được).
- Tự chọn lần đầu: Editor, PC, Mac → Compact. Android/iOS → Compact khi có chuột (`Mouse.current` khi chỉ bật Input System, không thì `Input.mousePresent`) hoặc mang dấu hiệu máy ảo: `SystemInfo.deviceModel` chứa `sdk_gphone`, `Android SDK built for`, `google_sdk`, `Emulator`, `Genymotion`, `vbox86`, `BlueStacks`, `LDPlayer`, `MuMu`, hoặc `SystemInfo.graphicsDeviceName` chứa `GeForce`, `Radeon`, `Intel`, `SwiftShader`, `llvmpipe`, `Emulator`, `Translator` (GPU của PC / vẽ bằng phần mềm). Còn lại Comfy. Chỉ là mặc định: giả lập thường đổi chuột thành chạm, đoán sai thì đổi tay.
- Đổi tay: `…` › **Mật độ** (`[Gọn][Thoáng]`), `hub.density` (trang chọn), hoặc code `DebugHub.Density = DebugHubDensity.Comfy;`. Lưu PlayerPrefs `DebugHub.Density` (tên giá trị); chưa chọn tay thì không lưu gì, mỗi lần mở app đoán lại. Đổi lúc panel mở: dựng lại trang đang xem, giữ stack.
- `DebugHub.DensityChanged` bắn sau khi đổi (không bắn khi gán lại giá trị đang dùng).
- Chưa mở hub thì không đọc gì: mật độ được hỏi lần đầu lúc bong bóng / ô password hiện (hoặc ô FPS dựng).

### Cỡ chữ

Hệ số cỡ = max(mật độ, sàn) × hệ số người dùng (`HubScale`):

- **Sàn**: nhãn row lệnh (54 đơn vị panel, tính ở Thoáng) không nhỏ hơn 15 px **thật trên màn người xem**; sàn không đẩy hệ số quá 1,25. Khung game trên PC thường bị thu nhỏ cho vừa cửa sổ: Editor đo vùng vẽ của Game view / Device Simulator (`GameViewDisplay`, assembly Editor; Simulator tính 90% vùng vẽ cho viền máy); giả lập Android (dấu hiệu như mục Mật độ) coi cửa sổ dài 900 px; máy thật và bản PC là 1. Đổi cỡ màn / cửa sổ (Editor hỏi lại mỗi 0,5 s) thì áp lại.
- **Hệ số người dùng** cho phần không đo được (cửa sổ giả lập, Game view phóng to): `hub.scale` (70–160 %, bước 10), `…` › **Cỡ chữ (%)**, bảng lệnh **Chữ to hơn (A+)** / **Chữ nhỏ hơn (A−)**. Lưu PlayerPrefs `DebugHub.Scale` (hệ số, mặc định 1).
- Ô FPS và dock ghim theo cùng hệ số.

### `…` — thao tác trên một `ValueNode`

| Mục | Hiện khi |
|---|---|
| Copy giá trị | giá trị hiển thị được thành text |
| Gán giá trị | có setter **và** không có editor tại chỗ (reference, `null`) |
| Theo dõi / Bỏ theo dõi (Objects) | có `Address`, không bắt đầu bằng `$` |
| Bỏ biến | chính biến `$ten` (trang Objects) |
| Lưu vào `$…` | giá trị khác null; tên biến chỉ gồm chữ, số, `_` |

### Ô FPS

`view.fps` bật một ô nhỏ ở góc trên trái (trong safe area): `60 fps  18 ms` = FPS trung bình và khung chậm nhất trong 0,5 s vừa qua (tính bằng giờ thật, không theo `time.scale`). Con số FPS tô màu theo FPS game nhắm tới: xanh ≥ 90%, vàng ≥ 60%, đỏ dưới nữa. FPS nhắm tới: `targetFrameRate`; không đặt thì 30 trên mobile, tần số màn hình trên máy khác; desktop có `vSyncCount` thì theo vSync.

- Lớp `Overlay` của hub (dưới dock, bong bóng, panel), không nhận chạm (`pickingMode = Ignore`): không chặn chạm, panel mở thì che ô.
- Vẫn hiện khi panel đóng, bong bóng ẩn hay `hub.hide`; chụp ảnh sạch thì tắt `view.fps`, hoặc code game chụp trong `using (DebugHub.HideForCapture())`.
- Lưu PlayerPrefs `DebugHub.FpsOverlay`, mở app lại tự hiện (chỉ máy đã mở khoá). Dựng lúc bật lần đầu: máy chưa bật không có object nào.

### Ô log nổi

`view.logs` bật một ô ở mép trên màn game (dưới ô FPS nếu ô FPS bật): 5 log **Unity** mới nhất, mỗi log một dòng `HH:mm:ss nội dung` (dòng đầu, dài thì cắt `…`), màu theo loại, vạch lệnh `› lệnh` mờ. Log native (logcat, os_log) không hiện ở đây: quá nhiều, che hết màn; xem ở tab Log.

- Như ô FPS: lớp `Overlay`, không nhận chạm, vẫn hiện khi panel đóng / bong bóng ẩn / `hub.hide`, nhớ qua phiên (`DebugHub.LogOverlay`), dựng lúc bật lần đầu. Chỉ có log khi máy được ghi log (xem **Mở khoá**).
- Chữ log là dữ liệu: qua `LogText.Escape`. Mỗi frame chỉ so số thứ tự log cuối; có log mới mới dựng lại chữ.

### Bộ nhớ

- **Bộ nhớ** (`mem.used`, chỉ đọc): `812 MB · GC 140 MB` = bộ nhớ hệ điều hành tính cho app (ProfilerRecorder `System Used Memory`, có ở bản release; con số máy dựa vào để giết app khi thiếu RAM) · heap managed đang dùng. Ghim ra dock là số sống 4 lần/giây. Nền tảng không báo số hệ thống thì hiện số Unity cấp phát. Trong Editor là bộ nhớ của cả Editor.
- **Dọn rác (GC)** (`mem.gc`): `GC.Collect` đầy đủ, in GC trước → sau.
- **Giải phóng asset** (`mem.unload`): `Resources.UnloadUnusedAssets`, kết quả (Unity cấp phát trước → sau) vào log khi xong.
- Thông tin máy có nhóm **Bộ nhớ**: hệ thống, Unity cấp phát / giữ, GC dùng / heap, số lần GC.

### Dòng kết quả

Phản hồi chính khi chạy lệnh là row / chip **loé lên**; dòng kết quả chỉ để thêm thông tin, nên mặc định **thành công thì im**.

| Trường hợp | Hiện dòng kết quả? |
|---|---|
| Lỗi (lệnh ném, tham số sai, ghim chết, lỗi gán) | luôn |
| Chạy được, node không gọi `.Reports()` / `.Silent()` | không — trừ khi người dùng bật **Tất cả** (và lệnh có in gì) |
| Chạy được, `.Reports()` | có, nếu lệnh in gì ra |
| Chạy được, `.Silent()` | không bao giờ (kể cả "Tất cả") |
| Gán giá trị từ row / −/+ / chip (`ValueNode`) | không bao giờ in khi thành công (trừ `.Reports()` tường minh) |
| Lời báo của giao diện (copy, ghim, theo dõi…) | như "chạy được": chỉ khi "Tất cả" |
| "Đang gửi…" và kết quả báo lỗi / message | luôn (node gửi dùng `.Reports()`; kết quả về sau panel đóng đi qua `ShowReport`) |

- **Cài đặt**: lệnh `hub.results` (`Lỗi` / `Tất cả`, mặc định `Lỗi`) và **Dòng kết quả** `[Lỗi][Tất cả]` trong `…`. Lưu PlayerPrefs `DebugHub.ResultLine` (`Lỗi` | `Tất cả`). `prefs.get` / `prefs.set` (và `prefs.set.*`) dùng `.Reports()` nên luôn hiện.
- **Chỗ đứng**: dòng nhỏ cạnh bong bóng như bóng thoại — phía trong màn hình, kẹp trong vùng an toàn, ở phía **ngược** với dock ghim (bong bóng nửa dưới: dock mọc lên, dòng nằm từ đỉnh bong bóng xuống; nửa trên thì ngược lại) nên không đè dock. Bong bóng ẩn thì về giữa đáy vùng an toàn như trước. Chữ tối đa 560 đơn vị rộng, dài quá thì cắt 120 ký tự (không cắt giữa một tag). Nằm ở lớp `Toast`, trên cùng.
- **Không chặn chạm** (element `pickingMode = Ignore` — chạm xuyên xuống game) và **không bấm được**: toàn văn kèm stack xem ở tab Log (vạch `› lệnh` đánh dấu lúc chạy; số trên bong bóng và tab Log đếm lỗi).
- **Tự ẩn**: 1,5 s với thành công, 3 s với lỗi, cộng 0,04 s mỗi ký tự quá 24 ký tự (trần 4 s / 6 s), giờ thật; hiện / ẩn mờ dần 0,12 s. Hub ẩn (`hub.hide`) thì dòng ẩn theo.

### Đổi style từ project

Kéo một USS của project vào ô **Theme Override** của component `HubDocument` (object gốc DebugHub). Nó nạp sau cùng nên chỉ cần ghi đè biến — thắng cả `.hub--system-font` (font OS) lẫn `Tokens.uss`:

```css
.hub { --hub-accent: #FFB86B; --hub-row-height: 160px; }
```

`UI/Tokens.uss` là nơi **duy nhất** có màu literal của package, và liệt kê mọi biến `--hub-*` (kèm chú thích tương phản). Quy ước: nền nhạt theo mức (`*-soft`, `--hub-armed`, `--hub-flash`, `--hub-indent-guide`, `--hub-pin-idle`, `--hub-log-bad-row`, `--hub-accent-wash`) là màu **đặc đã trộn sẵn** trên `--hub-surface` / `--hub-row`, không phải màu có alpha — project chạy Linear color space, UI Toolkit trộn alpha tuyến tính nên lớp mờ vài % hiện đậm hơn hẳn. Đổi `--hub-surface` / `--hub-row` hay màu mức thì trộn lại các biến đó. Chỉ những thứ nằm thẳng trên màn game (dock, dòng kết quả, ô FPS, ô log nổi, nền bảng lệnh) giữ alpha.

| Vùng | Biến |
|---|---|
| Nền | `--hub-surface` `--hub-row` `--hub-row-primary` `--hub-input` `--hub-search` `--hub-divider` `--hub-thumb` `--hub-pill` (viên tay nắm ngăn kéo) `--hub-pressed` |
| Chữ, icon | `--hub-text` `--hub-text-strong` `--hub-text-label` `--hub-text-dim` `--hub-muted` `--hub-dim` `--hub-icon` `--hub-nav-icon` `--hub-more` `--hub-on-color` `--hub-on-accent` |
| Mức | `--hub-accent` `--hub-good` `--hub-warn` `--hub-bad` `--hub-danger` `--hub-invalid` `--hub-favorite` `--hub-warn-soft` `--hub-bad-soft` |
| Điều khiển | `--hub-switch-off` `--hub-switch-on` `--hub-knob` `--hub-swatch-border` |
| Row | `--hub-row-hover` (rê chuột, Gọn) `--hub-armed` (lên cò `.Confirms()`) `--hub-flash` (loé khi chạy) `--hub-indent-guide` (vạch thụt) `--hub-sunken` `--hub-raised` `--hub-accent-wash` (điều khiển trong row: −/+, nút chọn, chip; đang chọn dùng `--hub-accent-wash` / `--hub-raised`) `--hub-pin-idle` `--hub-tooltip` `--hub-tooltip-text` `--hub-focus` (viền dòng chọn bằng phím; mặc định bằng `--hub-accent`, tách ra để đổi viền mà không đổi màu nhấn) |
| Log | `--hub-log-text` `--hub-log-bad-text` `--hub-log-bad-row` `--hub-log-bar-line` `--hub-log-divider` `--hub-log-count` `--hub-marker-rule` `--hub-engine-frame` `--hub-mark` |
| Ngoài panel | `--hub-entry` (bong bóng) `--hub-dismiss` (vùng X) `--hub-toast-text` `--hub-result` (nền dòng kết quả) `--hub-overlay-fps` `--hub-overlay-log` `--hub-backdrop` (nền tối sau bảng lệnh) `--hub-password-border` |
| Dock ghim | `--hub-dock-chip` `--hub-dock-header` `--hub-dock-armed` `--hub-dock-armed-text` `--hub-dock-text` |
| Kích thước | `--hub-radius` `--hub-radius-window` `--hub-row-height` `--hub-font` `--hub-font-detail` (đơn vị panel, tham chiếu 1080; nhỏ theo mật độ và cỡ chữ) |

Màu nằm **trong chuỗi** rich text (xanh/vàng/đỏ của dòng log, description, sao yêu thích, vạch frame engine, tô khớp tìm) vẫn ghi đè được bằng USS: `Palette` đọc lại `--hub-good`, `--hub-warn`, `--hub-bad`, `--hub-dim`, `--hub-muted`, `--hub-favorite`, `--hub-engine-frame`, `--hub-mark` mỗi lần style của gốc resolve (trước lần resolve đầu dùng giá trị mặc định trong `Palette`).

Ngoài biến, class của widget dựng sẵn (`.widget-status--warn .widget-status__dot`, `.widget-progress__fill`, `.widget-bars__bar`…) ghi đè được ở cùng USS. Chiều rộng ngăn kéo, nấc, cỡ chữ, mật độ thì không phải style: đó là cài đặt của người dùng (xem **Panel**).

### Font

Package **không mang font**. Chữ của hub vẽ bằng font tạo lúc chạy (`HubDocument`), hai tầng:

- **Font hệ điều hành** (`HubDocument.systemFont`, mặc định bật): font đầu tiên máy thật sự có trong Roboto, SF Pro Text, Helvetica Neue, Segoe UI, Noto Sans (tạo một lần mỗi phiên). Font OS cao chữ thường hơn font game nên chữ nội dung nhỏ lại một nấc (`--hub-font` 48 thay 54, `--hub-font-detail` 40 thay 46; class `hub--system-font` ở gốc).
- **Font game làm fallback**: hub lấy TTF nguồn của `TMP_Settings.defaultFontAsset` và tạo một `FontAsset` của TextCore cho UI Toolkit (UI Toolkit không đọc `TMP_FontAsset`); glyph mà font hệ điều hành thiếu thì font này vẽ. Tắt `systemFont`, hoặc máy không có họ nào ở trên, thì chữ vẽ thẳng bằng font game. Atlas là atlas động riêng của hub: không sinh glyph vào asset font của game.

Điều kiện để hiện đúng:

- Font mặc định của TMP phải là **Dynamic** (giữ TTF); không thì hub cảnh báo một lần và dùng font của theme (có thể thiếu dấu tiếng Việt).
- Font đó có tiếng Việt và `› ‹ … – — ×` (hub chỉ dùng đúng các ký tự này ngoài chữ cái; icon, kể cả nút ▶, là hình vẽ vector, không phải glyph). Ô password che bằng `•`, font không có thì `*`. Kiểm bằng `FontEngine.TryGetGlyphIndex` trên TTF nguồn.

## Trang Log

Tab Log ở header (số đỏ = lỗi + cảnh báo Unity chưa xem; đang ở tab Log thì ẩn). Nút nổi (entry) là ô đếm log mới chưa xem theo loại — Log / Cảnh báo / Lỗi, như IngameDebugConsole: luôn hiện ba số (số 0 mờ đi), cỡ cố định đủ cho `99+` để không lệch khỏi mép đang dính; bấm vẫn mở panel; mở trang log là về 0. Bộ ghi (`LogRecorder`) chạy từ lúc khởi động trên máy được ghi (xem **Mở khoá**), giữ tối đa 4 MB chuỗi trong RAM, không ghi file (4 MB là ngân sách **chuỗi**: mảng ring + một `LogItem` mỗi log nằm ngoài con số đó, nên với log rất ngắn bộ nhớ thật trên máy tester có thể lên ~15–20 MB); máy không được ghi thì không đăng ký callback nào, chi phí 0. Đầu danh sách luôn nói ghi từ lúc nào và đã bỏ bao nhiêu log cũ.

- Panel giữ chiều cao tối đa cố định ở trang log và trang chi tiết, khỏi nhảy mỗi lần có log mới.
- Chip Log / Cảnh báo / Lỗi bật tắt từng loại; số đếm là tổng, không đổi theo ô tìm. Chip Gộp (mặc định tắt) gộp log trùng (cùng loại, nội dung, stack) tại vị trí lần đầu, hàng ghi `×N`.
- Tìm bằng ô tìm của header: khớp nội dung và nơi gọi, phần khớp được tô. Bộ lọc ẩn hết log thì có nút **Bỏ lọc** (bật lại cả ba loại, xoá từ khoá và đóng ô tìm).
- Mỗi hàng: icon theo loại (khác hình, không chỉ khác màu), 2 dòng nội dung, `HH:mm:ss.fff – nơi gọi`; hàng lỗi nền đỏ nhạt. Nơi gọi = frame đầu tiên thuộc code game (không phải engine, `Debug`, `com.hlight.logging`); stack không có frame game nào thì lấy frame đầu tiên không thuộc lớp log. Vạch `› lệnh` đánh dấu lúc chạy command (log nào in ra sau thao tác nào).
- Đang ở đáy thì bám theo log mới; cuộn lên thì hiện "N log mới".
- Bấm hàng → trang chi tiết: nội dung đầy đủ (quá 4000 ký tự thì cắt khi hiện, Copy vẫn lấy đủ), stack từng frame (game sáng, engine mờ; kiểu đối số rút gọn, bỏ namespace), dòng phụ `HH:mm:ss.fff` (log gộp: `HH:mm:ss.fff – ×N, cuối HH:mm:ss`). Thanh **‹ Trước / Copy / Sau ›** ghim ở đáy window, ngoài vùng cuộn: Copy lấy nội dung kèm stack gốc, Trước/Sau đi qua các log của bộ lọc hiện tại.
- `…` ở header: Copy tất cả (theo bộ lọc, quá 500k ký tự giữ phần mới nhất), Gửi qua message (khi có Messenger, xem **Báo lỗi và message**), Xoá (ẩn mọi log tới lúc này; dòng đầu danh sách thành "đã ẩn N log, bấm để hiện lại", danh sách trống thì ghi "Đã xoá – chưa có log mới").
- Nội dung log là dữ liệu game: vào `Label` qua `<noparse>` (`LogText.Escape`), và mọi `</` trong dữ liệu bị chèn ký tự zero-width để không tag đóng nào thoát ra được. Ký tự font của hub (kể cả font game làm fallback) không có (`→`, emoji…) hiện thành `?`; Copy và tìm vẫn trên chuỗi gốc. Dòng ghi chú đầu trang và vạch `› lệnh` là hàng có chữ như mọi hàng; bộ lọc ẩn hết log mà còn vạch lệnh thì vẫn hiện "Không có log khớp bộ lọc" + **Bỏ lọc**.

### Logcat (Android)

Trên Android trang log có cả **logcat của chính tiến trình game**: log Java/native của SDK (AppLovin, Firebase, UnityAds…), lỗi Java. Từ Android 4.1 app chỉ đọc được log của nó — log của tiến trình khác (như Android Logcat trong Editor hiện) thì không app nào đọc được.

- Bắt đầu ghi (khởi động hoặc mở khoá giữa phiên): lấy lại phần buffer logcat còn giữ từ lúc tiến trình khởi động, kể cả log Unity từ trước lúc bắt đầu ghi — phiên đầu không hụt đầu, miễn buffer chưa trôi (vài phút trên máy bận). Dump này chạy đồng bộ (~50–150 ms, chỉ trên máy được ghi), rồi stream phần mới trên thread nền.
- V/D/I là Log, W là Cảnh báo, E/F/A là Lỗi. Dòng phụ hiện tag thay nơi gọi; tìm khớp cả tag; Copy ghi `Tag: nội dung`. Các dòng liên tiếp cùng header (stack Java) gộp một log.
- Log tag `Unity` trong logcat bỏ qua sau khi callback Unity gắn: callback có mọi log C# và log engine đi qua log handler, kèm stack chuẩn hơn. Vài dòng engine chỉ in ra logcat (`UnloadTime`, `Unloading N unused Assets`…) không qua callback nên hub không có — logcat không phân biệt được chúng với log đã có, nên không đoán.
- Chấm đỏ và ô đếm trên entry chỉ đếm log Unity: E của OS/SDK có ở mọi phiên. Dùng chung ngân sách 4 MB với log Unity.
- Chip **Unity** trên thanh lọc (hiện khi đã có log native, hoặc khi đang bật): bật thì chỉ còn log Unity, kể cả log native tới sau; **Bỏ lọc** tắt nó.

### Log hệ thống (iOS)

Trên iOS (15+) trang log có log hệ thống của chính tiến trình qua `OSLogStore`: NSLog / os_log của SDK (AppLovin, Firebase…), lỗi mạng của CFNetwork. Plugin `Plugins/iOS/DebugHubOsLog.mm` (link `OSLog.framework`).

- Tag là thư viện ghi log (`AppLovinSDK`, `CFNetwork`…). Debug/info/notice là Log, error/fault là Lỗi (os_log không có mức cảnh báo).
- Không stream được như logcat: đọc theo lượt mỗi 2 s trên thread nền. Lượt đầu (đồng bộ, trước khi gắn callback) lấy từ lúc tiến trình khởi động.
- Log Unity được nhận ra chính xác: từ SubsystemRegistration (mọi máy) hub thay handler os_log của Trampoline bằng bản y hệt ghi vào subsystem riêng `com.hlight.debughub.unity`, rồi bỏ các entry đó sau khi callback gắn. Log SDK link tĩnh (cũng ra từ `UnityFramework`) vẫn giữ, tag `UnityFramework`; vài dòng khởi tạo engine trước SubsystemRegistration cũng mang tag đó. Có debugger gắn thì Unity ghi ra stdout như Trampoline, không vào os_log.
- SDK log bằng os_log kiểu riêng tư thì giá trị hiện `<private>`; log mức debug thường không được hệ thống giữ.
- Chip **Unity** và luật đếm (chấm đỏ, ô đếm) giống Android.

## Báo lỗi và message

Chỗ cho project gửi lên API riêng: **báo lỗi** (tạo issue) và **message** (chữ, đẩy log, không file). Hub lo form và log; endpoint, payload, token, đăng nhập, thông tin game/máy là việc của class con.

1. Viết class con của `BugReporter` và/hoặc `MessageSender`.
2. Thêm component đó vào **chính object DebugHub** (object này `DontDestroyOnLoad`; đặt trên GameObject khác trong scene đầu thì nó bị unload sau boot và row `hub.report` / `hub.message` biến mất theo).
3. Kéo vào ô **Reporter** / **Messenger** của component DebugHub. Ô trống = không có row. Row có ở `…` › Công cụ dev (**Báo lỗi**, **Gửi message**; lệnh `OffPage`, không ở trang Lệnh); **Báo lỗi** còn là chip ở thanh lọc của tab Log.

```csharp
public class ApiBugReporter : BugReporter
{
    private string title = "";
    private Priority priority = Priority.Normal;

    public override IEnumerable<DebugNode> Fields()
    {
        yield return Node.Value("title", () => title, v => title = v);
        yield return Node.Value("priority", () => priority, v => priority = v);
    }

    public override async Task<string> Send(BugReport report)
    {
        if (title.Length == 0) throw new Exception("Chưa có title");   // form còn mở, sửa rồi gửi lại
        var sent = title;
        var payload = new IssuePayload { title = sent, priority = priority.ToString(), logs = report.Logs,
            version = Application.version };
        // await POST payload…
        if (title == sent) title = "";   // trong lúc chờ QA đã gõ cho lỗi kế tiếp thì giữ nguyên
        return "BUG-123";
    }
}
```

| | `hub.report` | `hub.message` | Log › `…` › **Gửi qua message** |
|---|---|---|---|
| Form | `Fields()` + Gửi | `Fields()` + Gửi | "Kèm N log (theo bộ lọc)." + `Fields()` + Gửi |
| Hub đưa | `BugReport.Logs`: mọi log sau mốc Xoá, bỏ qua lọc / tìm / Gộp, chụp lúc bấm Gửi; `BugReport.DeviceInfo`: chữ của trang Thông tin máy lúc bấm Gửi; `BugReport.Screenshot`: ảnh màn game (PNG) | `DebugMessage.Logs = null` | `DebugMessage.Logs`: theo bộ lọc như Copy tất cả, chụp lúc mở form |

- `Fields()`: mọi ô của form — `Node.Value`, `Node.Choice` (danh sách lấy lúc dựng trang: người nhận, assignee), `Node.Text`. Gọi lại mỗi lần trang dựng lại: rẻ, không side effect. `Node.Choice` đọc danh sách ngay lúc dựng trang nên danh sách từ API phải được class con tải/cache sẵn (ví dụ trong `Start`/`OnEnable`) — `Fields()` tự nó không có side effect. Giá trị do class con giữ, tự quyết giữ hay xoá sau khi gửi.
- `Send`: đọc field trước `await` đầu tiên; xoá field sau `await` thì chỉ xoá khi nó vẫn là giá trị vừa gửi (QA mở lại form gõ tiếp được trong lúc chờ). Trả chữ cho dòng kết quả (null = "Đã gửi báo lỗi." / "Đã gửi."). Ném = lỗi: hỏng ngay (validate) thì form còn mở; hỏng sau thì dòng kết quả đỏ, mở lại form vẫn còn giá trị. Phải tự có timeout.
- Log › `…` › **Gửi qua message** chỉ hiện khi đã gán Messenger **và** bộ lọc hiện tại còn ít nhất 1 log.
- Bấm Gửi: panel đóng, dòng kết quả "Đang gửi…" rồi kết quả. Mỗi kênh một lần gửi một lúc. Không vào Gần đây. Hub đang ẩn thì kết quả chỉ vào log.
- **Ảnh chụp** (`BugReport.Screenshot`, `Task<byte[]>`): bấm Gửi là gốc `UIDocument` của hub (mọi lớp: panel, bong bóng, dock ghim, ô FPS, ô log nổi, dòng kết quả) ẩn đúng một frame, ảnh chụp ở cuối frame đó nên chỉ có màn game. `Send` vẫn được gọi ngay (lỗi validate giữ form mở như trước); ảnh có ở frame sau: `var png = await report.Screenshot;` — null khi không chụp được (EditMode, lỗi chụp). PNG cỡ màn hình thật (vài trăm KB tới vài MB): thu nhỏ trước khi gửi nếu API giới hạn. Không cần ảnh thì bỏ qua, không phải chờ.
- API thêm trường: sửa payload / `Fields()` / `Send` của class con. Package chỉ đổi khi API cần thứ chỉ hub có (video…) — lúc đó thêm field vào `BugReport`, class con cũ không vỡ (`new BugReport(logs)` vẫn còn).

## Advanced

Ở `…` › Công cụ dev: **Objects** (address đang theo dõi + biến `$`), **Duyệt** (Assembly → Type → Instance → member) và **Thông tin máy**.

### Thông tin máy

Đọc lúc mở trang (`DeviceInfo`): **App** (tên, bundle id, version, Unity, build GUID, nền tảng, kiểu cài, IL2CPP / Mono, development build, ngôn ngữ máy, target FPS), **Máy** (model, loại, hệ điều hành, CPU, RAM, pin, mạng), **Đồ hoạ** (GPU, API, VRAM, shader level, texture tối đa, mức chất lượng), **Màn hình** (độ phân giải, tần số quét, DPI, hướng, vùng an toàn, vSync). Mỗi dòng bấm là copy; **Copy tất cả** đưa cả trang vào clipboard. Cùng chữ đó đi vào `BugReport.DeviceInfo`. Không đọc `SystemInfo.deviceName` (thường là tên chủ máy).

### Address

```
address = root ( "." member | "[" args "]" | "." Method(args) )*

root = TypeName        full name tra thẳng từng assembly; tên ngắn phải quét và mơ hồ thì trả null
     | $var            giá trị hoặc type đã lưu trong Vars
     | #TypeName[i]    instance thứ i đang sống (kể cả inactive), đánh số theo InstanceID
     | @command.path   một ValueNode đã đăng ký
```

Ví dụ: `@economy.coin`, `#UnityEngine.Camera[0].fieldOfView`, `Namespace.Type.Items[2].Value`, `$player.Find<UnityEngine.Transform>("Arm")`, `Pick{1}(5)` (chọn overload thứ 1).

- Indexer: `List`, `Dictionary`, indexer tự viết, **và mảng** (kể cả mảng nhiều chiều `[1 2]`). Ghi qua struct lồng nhau được ghi ngược về chỗ cũ.
- Tách bước bỏ qua dấu `.` nằm trong ngoặc và trong nháy kép: `Map["a.b"]`, `Echo<System.Int32>(5)`.
- Lỗi (sai overload, sai số type argument, member không có…) luôn trả về dạng lỗi đọc được, không ném exception.
- `#Type[i]` ổn định trong phiên cho tới khi có object cùng type sinh ra/bị huỷ; không ổn định qua các phiên.

### Trang member

Mọi field + property, public lẫn private, instance lẫn static, đi hết chuỗi kế thừa, nhóm theo lớp khai báo (`lớp cha MonoBehaviour`…). Ghi được thì là ô sửa.

- Lọc vì không dùng được: `[Obsolete]`, backing field của auto-property, field `m_*` của **UnityEngine/.NET** (con trỏ C++, `Int32.m_value`). Field `m_*` của game vẫn hiện.
- **Không đọc** các getter chỉ cần đọc là tạo bản sao asset: `Renderer.material(s)`, `MeshFilter.mesh`, `Collider.material`, `TMP_Text.fontMaterial(s)` — row hiện lỗi, dùng bản `shared`.
- Collection thuần (mảng, `List`, `Dictionary`, `HashSet`…) mở ra là danh sách phần tử (100 phần tử đầu). Thứ chỉ implement `IEnumerable` (`Transform`, `Animation`, class tự viết) mở ra trang member, phần tử nằm ở row **Phần tử** riêng.
- Có cả giá trị lẫn method thì đầu trang là hàng chip **Giá trị N · Method N**; chỉ có một loại thì hiện thẳng loại đó. Chip nhớ theo trang (lùi về vẫn đúng chip), trang member mới mở theo lần chọn gần nhất trong phiên. Method: đủ overload, nhãn kèm kiểu tham số. Method trả `Task`/`ValueTask`/`UniTask` có switch **Chờ kết quả** (log kết quả khi xong, bỏ cuộc sau 60 s).
- Gọi method luôn hiện dòng kết quả (giá trị trả về + log nó in; void không in gì thì "Đã chạy …"), không cần cài đặt **Tất cả**; xong thì trang vá lại giá trị ở nhịp kế tiếp.
- Ô tìm của trang tìm cả giá trị lẫn method (không theo chip), hai nhóm, khớp rõ nhất trước (xem **Duyệt**).
- Dựng trang resolve address **một lần**, không phải một lần cho mỗi row. Trang member vẫn không Live (~1 ms mỗi row UI): mở lại, hoặc theo dõi rồi bấm **Làm mới giá trị** ở Objects.
- Cuối trang có nút hai chiều (**+ Theo dõi ở Objects** / **Bỏ theo dõi**) khi address theo dõi được.

### Objects

| | Address theo dõi (`Watches`) | Biến `$` (`Vars`) |
|---|---|---|
| Là gì | address sống, resolve lại mỗi lần | ảnh chụp giá trị/type lúc lưu |
| Đọc lại | khi mở trang hoặc bấm **Làm mới giá trị** | không tự đổi |
| Lưu ở đâu | PlayerPrefs (`DebugHub.Watches`) | RAM, mất khi domain reload |

- Không theo dõi được address gốc `$` (biến chết theo domain reload) và address có gọi method (Objects đọc lại mọi mục mỗi lần làm mới). Bản lưu cũ vi phạm hai luật này bị bỏ qua khi đọc.
- **Nhập address…** chỉ **mở** address — kể cả gốc `$` và có gọi method, chính là hai loại bộ chọn không tới được. Theo dõi bằng nút ở cuối trang mở ra.
- "Theo dõi" khác "ghim": ghim là đưa một lệnh ra màn hình (xem **Ghim**).

### Duyệt

- **Assembly**: `Mọi assembly` ở đầu (tìm type không cần biết assembly), `Assembly-CSharp` đứng trước, assembly của Unity/.NET ẩn (gõ là thấy).
- **Type**: chưa gõ gì thì liệt kê mọi type theo tên, chia trang. Tìm ở thread nền, bỏ type do compiler sinh, giữ 200 kết quả tốt nhất (100 với Mọi assembly) — bị cắt thì có dòng báo.
- **Xếp hạng tìm** (`SearchRank`, chung cho assembly, type, member): mọi từ gõ phải khớp, không phân biệt hoa thường; trùng cả tên › đầu tên › đầu một từ trong tên (`coin` trong `AddCoin`, `max_coin`) › chữ đầu các từ (`ws` → `WalletService`) › có trong tên › chỉ có trong namespace. Cùng điểm thì tên ngắn trước. Chữ có dấu `.` so với full name (`UnityEngine.App`).
- **Instance**: type là `UnityEngine.Object` thì có `Member static` và các instance đang sống, chia trang; type khác vào thẳng trang member static. Trang member static (không có instance) chỉ liệt kê field / property / method static của chính type, không có method của `object`.

## SDK và plugin

Package không tham chiếu SDK nào; tất cả tìm bằng reflection lúc khởi động (tra thẳng tên assembly-qualified, không quét domain). Project không cài thì không có row.

| Row | Tìm | Gọi |
|---|---|---|
| `sdk.max` | `MaxSdk, MaxSdk.Scripts` | `ShowMediationDebugger()` (khai ở lớp cha theo platform) |
| `sdk.admob` | `GoogleMobileAds.Api.MobileAds, GoogleMobileAds` | `OpenAdInspector(Action<AdInspectorError>)` |
| `console.proxima` | `Proxima.ProximaInspector, Proxima` | bật = tạo inspector + `Run()`, tắt = huỷ hẳn; password kết nối là PIN mới mỗi phiên, hiện trong mô tả của row |

Debugger của SDK khác (vd `sdk.zego`) do game tự đăng ký.

## Trần đã biết

- **IL2CPP managed code stripping**: Advanced và SDK row chạy bằng reflection. Mức stripping mặc định (Minimal) không strip code của assembly game/SDK; ở Medium/High, member không ai gọi tĩnh có thể bị strip — Advanced báo "không tìm thấy", SDK row biến mất. Package cố ý không mang `link.xml` (giữ code = build nặng thêm); cần thì thêm qua `IUnityLinkerProcessor`.
- **Log trước khi mở khoá**: phiên mở khoá lần đầu trên máy không phải bản nội bộ chỉ có log từ lúc mở khoá.
- **Project tắt log Unity** (ví dụ `PRODUCTION` của com.hlight.logging) thì hub không có log để hiện, kể cả dòng kết quả của command — hub không còn bật tạm logger. Báo lỗi / message: `Logs` rỗng; "Đang gửi…", "Đang gửi lần trước…" và kết quả về ngay không hiện (đi qua log của lệnh) — bấm Gửi lúc kênh đang bận thì panel chỉ đóng. Kết quả về sau và lỗi ngay vẫn hiện.
- **Dấu hiệu mạng công ty** phụ thuộc trang/IP của văn phòng: đổi thì sửa Inspector, theo build kế tiếp.
- **Màn ngang, mật độ Thoáng: dòng thấp hơn mức chạm khuyến nghị.** Cỡ hub có trần H / 1440 để điện thoại ngang thấy ~7–8 dòng; với màn 2400×1080 mỗi dòng cao ~33–36 dp (khuyến nghị 44 pt / 48 dp). Game chơi màn dọc không bị; game ngang / tablet thấy khó bấm thì tăng cỡ chữ (A+, `HubScale`) — chưa có sàn theo dp.
- **Nơi gọi** ở build IL2CPP release chỉ có tên method (không số dòng) trừ khi bật IL2CPP Stacktrace Information có số dòng.
- **Gọi method tuỳ ý qua trang Method có thể làm hỏng state game** — bản chất công cụ.
- **Ngưỡng trigger chưa đo trên máy thật**: vẽ nguệch ngoạc và 4 góc tính theo tỉ lệ màn hình, lắc theo g (`shakeThreshold` là bình phương độ lớn: prefab đặt 20 ≈ 4,5 g, mặc định trong code 50 ≈ 7 g). Chỉnh trong Inspector sau khi thử trên điện thoại.
- **Không parse ngoặc cùng loại lồng nhau** trong address — bắc cầu qua `$var`.
- **Bảng monospace là xấp xỉ** — font khác nhau thì số ký tự vừa một dòng khác nhau.
- **`KeyPressDebuggerAuthenticationTrigger` serialize field khác nhau theo input backend** (`Key` vs `KeyCode`): đổi backend là mất phím đã chọn.
- **URL/token của class con gửi nằm trong bản store** khi bản store còn hub: decompile là thấy. Không muốn thì bật `DEBUG_HUB_DISABLE` (gỡ cả object DebugHub cùng Reporter / Messenger trên nó).
- **`Send` không có timeout** thì kênh đó kẹt "Đang gửi…" tới khi tắt app. Hub cố ý không cắt: hết giờ mà request vẫn thành công thì QA gửi lại thành issue trùng.
- **Form báo lỗi / message chỉ có ô một dòng.**
- **Chưa qua máy thật** (checklist QA ở `Documentation~/plans/2026-12-02-uitk-mainline.md` mục 7.7): bàn phím ảo (nút Xong / Huỷ thật, chữ gõ không nền chọn), chuột phải thật trong Editor, phím thật qua Input System, font hệ điều hành trên Android / iOS, kéo ngăn kéo / bong bóng bằng ngón, ảnh báo lỗi trên máy, logcat / os_log, số đo hiệu năng trên Development build.
- **GC của trang Live**: 23 row cùng đổi dữ liệu mỗi nhịp tốn ~1,45 KB/nhịp (phần còn lại là chuỗi của giá trị mới), ~0,73 KB khi dữ liệu đứng yên; đo trong Editor, chưa đo trên máy thật.

## Test

```bash
unity cmd --project-path . run_tests --mode EditMode --filter "Hlight.Debug.Hub.Tests" --filter_type assembly
```

Cả assembly test chạy trong `RegistryIsolation` (`[SetUpFixture]`): cất node game khỏi registry, cất / trả trạng thái trang Lệnh của máy dev (Gần đây, ghim, nhóm mở…) và bật `HubPrefs.Deferred` (PlayerPrefs không ép ghi đĩa sau từng thao tác). Chữ của hub dùng font của `HubDocument` nên test không phải cài font. EditMode có panel thật nhưng chữ không vẽ ra RenderTexture: ảnh chụp chạy ở Play mode (driver và ảnh so sánh ở `Documentation~/reports/uitk-mainline/`). Panel EditMode không tự áp `PanelSettings` — test gọi `TestPanel.ApplyPanelSettings`; test mới vẽ chữ phải chạy sau `HubDocumentTests.Font_DestroyedByUnity_IsMadeAgain` theo tên (xem ghi chú P3d trong plan).

`AgentTestRunner` (chạy test đồng bộ cho agent) chỉ hỗ trợ `[SetUp]` / `[Test]` / `[TearDown]`, và không có log scope: test dùng `LogAssert.Expect` luôn đỏ ở đó dù đúng. Lệnh `run_tests` ở trên là chuẩn; runner này chỉ để dùng khi Test Runner treo.

## Ghi công

Bộ tách đối số và bảng parse theo kiểu trong `Scripts/Model/DebugValues.Parse.cs` mang từ [IngameDebugConsole](https://github.com/yasirkula/UnityIngameDebugConsole) của Süleyman Yasir KULA, giấy phép MIT; header bản quyền giữ nguyên trong file.
