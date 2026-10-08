# Spec ⑥ — Widget: project mở rộng UI của hub

Ngày: 2026-10-08. User đã duyệt trong chat theo bốn phần (bậc thang, widget dựng sẵn, hợp đồng, Live + test). Nền:
bản UI Toolkit (nhánh `uitk`, 683f515). Chỉ thêm API, không phá API cũ.

## 1. Mục tiêu

Project bỏ ít công nhất mà vẫn dùng được thứ có sẵn, và khi cần thì tự dựng UI theo ý — không sửa package.

Hiện nay project chỉ khai báo dữ liệu (`Add`, `AddValue`, `AddFolder`, `Node.*`); hub tự chọn row, chỉ vài kiểu cố định.
Không có chỗ cắm UI riêng: hàm dựng row và `DebugPage` đều `internal`, không đăng ký được cách hiện một kiểu dữ liệu,
`Color`/`Vector3` là ô chữ. Game đang lách: biểu đồ bằng chuỗi `█` (`GameplayCheats.cs`:151, :423), cả trang
`level.info` / `segment.info` là một khối chữ, trạng thái là chuỗi "yes/no", "(chưa có)", ✓✗⚠
(`PrepareCheats.cs`:179-194, `GameplayCheats.cs`:370-383).

Tiêu chí:

1. Trường hợp phổ biến: project chỉ khai báo dữ liệu, không cần biết UI Toolkit.
2. Có đường thoát dựng UI tuỳ ý mà không sửa package.
3. UI thêm vào tự theo theme hub, không làm lệch row khác.
4. Trang Live cập nhật dữ liệu, không phá-dựng-lại UI của project.
5. Gỡ theo chủ sở hữu như hiện nay.

## 2. Bậc thang công sức

Project chọn bậc thấp nhất đủ dùng. Bậc nào cũng ra một row cùng khung, cùng theme.

- **Bậc 0 — không viết thêm gì.** API cũ giữ nguyên. Hub hiện theo kiểu: `bool` → công tắc, `enum` → trang chọn (đã có),
  thêm `Color` → ô màu.
- **Bậc 1 — một dòng, widget dựng sẵn:**
  ```csharp
  Node.Progress("Khay", () => (used, capacity))
  Node.Status("Remote", () => ready ? Status.Good("đã nhận") : Status.Warn("chưa có"))
  Node.Bars("Cỡ quả", () => sizeCounts)
  Node.Slider("Tốc độ", () => speed, v => speed = v, 0f, 3f)
  ```
- **Bậc 2 — đăng ký một lần theo kiểu**, mọi `AddValue` của kiểu đó tự dùng:
  ```csharp
  DebugHub.Register<LevelPreset>(node => new LevelPresetWidget(node));
  ```
- **Bậc 3 — tự dựng UI**, lambda dùng một chỗ hoặc lớp con dùng lại:
  ```csharp
  Node.Custom("Preview", create: () => new Image(), update: e => ((Image)e).image = tex, block: true)

  public sealed class HeatmapWidget : DebugWidget
  {
      public override WidgetLayout Layout => WidgetLayout.Block;
      public override VisualElement Create() { … }
      public override void Update() { … }
  }
  ```

Chọn widget cho một node, theo thứ tự: widget khai báo trên node > widget đăng ký theo kiểu (`Register<T>`) > mặc định
của hub (công tắc, trang chọn, ô màu, ô chữ…). Project `Register<Color>` thì thay ô màu mặc định.

## 3. API public

```csharp
public enum WidgetLayout { Inline, Block }

public abstract class DebugWidget
{
    public virtual WidgetLayout Layout => WidgetLayout.Inline;
    public abstract VisualElement Create();   // dựng một lần
    public virtual void Update() { }          // đọc dữ liệu mới, sửa phần đã dựng
    public virtual void Release() { }         // hub bỏ widget: gỡ đăng ký sự kiện, giải phóng texture…
}

/// Một row mà phần nội dung là widget. Label/Description do hub vẽ.
public sealed class WidgetNode : DebugNode
{
    public Func<DebugWidget> Widget;
}

public enum StatusLevel { Off, Good, Warn, Bad }   // Off đứng đầu: default(Status) là Off

public readonly struct Status
{
    public StatusLevel Level { get; }
    public string Text { get; }
    public static Status Good(string text);
    public static Status Warn(string text);
    public static Status Bad(string text);
    public static Status Off(string text);
}

public static partial class Node
{
    public static WidgetNode Status(string label, Func<Status> get, string description = null);
    public static WidgetNode Progress(string label, Func<(float value, float max)> get, string description = null);
    public static WidgetNode Bars(string label, Func<IReadOnlyList<(string label, float value)>> get,
        string description = null);
    public static WidgetNode Slider(string label, Func<float> get, Action<float> set, float min, float max,
        string description = null);
    public static WidgetNode Custom(string label, Func<VisualElement> create, Action<VisualElement> update = null,
        bool block = false, string description = null);
    public static WidgetNode Widget(string label, Func<DebugWidget> widget, string description = null);
}

public partial class DebugHub
{
    public static WidgetNode AddWidget(Object owner, string path, string description, Func<DebugWidget> widget);
    public static void Register<T>(Func<ValueNode, DebugWidget> widget);   // toàn cục, lần sau đè lần trước
}
```

Widget dựng sẵn là lớp public của package: `StatusWidget`, `ProgressWidget`, `BarsWidget`, `SliderWidget`. `Node.*` chỉ
là lối tắt tạo `WidgetNode` bọc chúng. Widget dựng sẵn dùng helper nội bộ của package nên không chép ra sửa được:
project muốn biến thể thì viết widget riêng (xem §11). Ô màu của `Color` không phải widget (xem §4, §11).

`Register<T>` không gắn owner: bảng kiểu sống cả đời app, đăng ký lúc khởi động. Đăng ký lại cùng kiểu thì đè (không lỗi
khi Enter Play Mode không reload domain).

## 4. Widget dựng sẵn (bản đầu)

Mỗi widget phải thay một chỗ game đang lách hoặc đóng một lỗ hổng đã biết.

| Widget | Thay cho | Dạng | Tương tác |
|---|---|---|---|
| `Status` (Good / Warn / Bad / Off) | chuỗi trạng thái và ✓✗⚠ | Inline: chấm màu + chữ ngắn | chạm để copy chữ, như row giá trị hiện nay |
| `Progress` (value, max) | "3/5" bằng chữ; đợt 2 cần cho tiến độ upload | Block: thanh + "3 / 5" | không |
| `Bars` (nhãn, số) | biểu đồ bằng `'█'` | Block: mỗi mục một hàng nhãn / thanh ngang / số, tỉ lệ theo số lớn nhất | không |
| Ô màu (mặc định cho `Color`) | `Color` là ô chữ "r g b a" | gắn vào row mặc định: trước giá trị nếu chỉ đọc, cạnh ô nhập nếu sửa được | chữ vẫn "r g b a", ô nhập giữ cách parse cũ |
| `Slider` (get, set, min, max) | gõ số cho giá trị chỉnh tay (`cursor.scale`…) | Block: thanh kéo + số hiện tại | kéo để đổi, `set` chỉ khi thả tay; chạm vào số để gõ |

Giới hạn và trường hợp biên:

- `Bars` tối đa 12 dòng; còn dư thì một dòng "… còn N". Số âm coi như 0.
- `Progress` với `max <= 0`: thanh rỗng, chữ vẫn hiện.
- `Slider` chỉ float. Giá trị nguyên: project làm tròn trong `set`.
- Trang `level.info` không cần widget mới: `Node.Section` + vài `Status` + `Bars` thay khối chữ.

## 5. Hợp đồng `DebugWidget`

**Vòng đời.**

- `Create` khi row xuất hiện lần đầu lúc mở trang; hub gọi ngay một lần `Update` sau đó — `Create` chỉ dựng khung.
- `Update` mỗi nhịp Live (0.25 s) và sau mỗi lần trang làm mới (ví dụ vừa chạy lệnh trên trang).
- Rời trang (vào trang khác, lùi, thay trang, đóng hub) → `Release`. Quay lại → `Create` lại từ đầu.
- Không dựa vào `DetachFromPanelEvent` để dọn: widget được gắn lại mỗi nhịp nên Detach bắn liên tục. (Từ spec ⑦: chỉ bắn
  khi trang dựng lại.)
- Cần nhịp nhanh hơn 4 lần/giây thì widget tự hẹn trong `Create` (`element.schedule.Execute(…).Every(ms)`).

**Chỗ trong row.** Hub vẽ nhãn và mô tả; widget chỉ lấp phần nội dung:

- `Inline`: ô bên phải nhãn, rộng tối đa khoảng 45% row, không cao quá row.
- `Block`: dải rộng hết row dưới nhãn, cao tuỳ widget.
- Widget không tự đặt `absolute` ra ngoài phần của nó (quy ước trong tài liệu, không chặn bằng code).

**Theme.**

- Widget nằm trong gốc `.hub`: dùng thẳng biến `--hub-*` và class có sẵn.
- Widget dựng sẵn có class riêng (`.widget-status`, `.widget-status--warn`, `.widget-progress__fill`, `.widget-bars__bar`,
  `.widget-slider`, `.widget-swatch`…) để `Theme Override` ghi đè.
- Màu theo mức lấy từ `--hub-accent/warn/bad/dim` (USS), không từ `Palette` (C#).
- Widget của project để class trong file USS `Theme Override` của project.

**Lỗi trong code widget.**

- `Create` ném lỗi (cả lambda `create` của `Node.Custom`): row đó thành dòng lỗi (như khi `Get()` ném lỗi), phần còn lại
  của trang dựng bình thường.
- `Update` ném lỗi: row chuyển trạng thái lỗi, log **một lần**, ngừng gọi `Update` tới lần mở trang sau.

**Kéo trong widget.** Phần tử tự kéo (slider, biểu đồ kéo ngang) gắn class `hub-drag`: kéo-cuộn bằng chuột
(`MouseDragScroll`) không bắt đầu từ cú bấm trong phần tử đó, như đang loại trừ ô nhập. `SliderWidget` gắn sẵn. Chạm thì
UI Toolkit đã tự xử lý (dragger của Slider báo cho ScrollView).

**Gỡ theo chủ sở hữu.** Không có gì mới: widget theo node, node theo `owner`. Owner huỷ → node mất → trang dựng lại
không còn row → `Release`. Widget giữ tham chiếu object đã chết thì `Update` ném lỗi và rơi vào luật lỗi.

## 6. Trang Live

**Giai đoạn 1 (spec này).**

- Panel giữ bảng `khoá → (widget, element)` cho trang đang mở. Khoá = `node.Key`, không có thì `Label` + thứ tự xuất hiện
  trên trang (con của folder là node mới mỗi lần gọi, không so theo instance).
- Mỗi lần dựng lại (nhịp Live hoặc làm mới):
  - Row thường dựng lại như hiện nay.
  - Gặp node có widget: khoá có rồi → gắn lại element cũ vào row mới; chưa có → `Create` + `Update` đầu.
  - Dựng xong: widget nào không còn xuất hiện → `Release` và bỏ khỏi bảng; widget giữ lại → `Update`.
- Đổi trang → `Release` toàn bộ, xoá bảng.
- Vị trí cuộn giữ như hiện nay. Nhịp Live bỏ qua khi đang gõ (như hiện nay) **và khi đang giữ pointer trên element của
  nội dung** (nút đang nhấn, slider đang kéo): dựng lại là tháo element khỏi panel, mất pointer, cú bấm/kéo đứt.
- Kết quả: widget không tạo rác mỗi nhịp; row thường vẫn tốn như hiện nay.

**Giai đoạn 2 (chỉ ghi điều kiện, không làm).** Cập nhật tại chỗ cả row thường theo khoá, bỏ rác GC của trang Live. Làm
khi đo trên máy thấy trang Live thật (`economy.booster`, `view.ui`) khựng mỗi 0.25 s. Hợp đồng ở §5 không đổi.

## 7. Test

EditMode, dùng `TestPanel`:

1. Thứ tự ưu tiên: node > `Register<T>` > mặc định; `Register<Color>` thay ô màu.
2. Vòng đời: trang Live dựng lại N lần → `Create` 1 lần, `Update` N+1 lần; lùi / đóng → `Release` 1 lần; quay lại →
   `Create` lại.
3. Lỗi cô lập: `Create` ném → một dòng lỗi, các row khác đủ; `Update` ném → 1 dòng log qua nhiều nhịp, không gọi tiếp.
4. Từng widget: `Status` chữ + class theo mức; `Progress` tỉ lệ thanh; `Bars` tối đa 12 + "… còn N"; `Swatch` hex;
   `Slider` `set` chỉ khi thả, chạm số gõ được.
5. Kéo: bấm trong `hub-drag` rồi kéo → không cuộn. Nhịp Live bỏ qua khi đang giữ pointer trong nội dung.
6. Theme: ghi đè `--hub-warn` trong fixture `ThemeProbe` → màu `Status.Warn` đổi theo.

Play mode: bộ kịch bản gửi sự kiện đúng đường dispatcher (như lần kiểm cuộn 2026-10-08) cho slider và kéo-cuộn. Máy thật:
slider kéo bằng tay trong vùng cuộn.

## 8. Tài liệu

README thêm mục "Mở rộng UI" theo bậc 0 → 3, mỗi bậc một ví dụ; CHANGELOG thêm dòng.

## 9. Không làm / để sau

- Chuyển các chỗ game đang lách sang widget: sửa code project, cần user đồng ý riêng.
- Xem trước ảnh / texture: làm cùng đợt 2 (ảnh/video). Tới đó `Node.Custom` đủ.
- Sparkline (fps, bộ nhớ theo thời gian): khi có người cần dữ liệu theo thời gian.
- Bảng dạng lưới thật: `Node.Table` dạng chữ còn đủ.
- Giữ trạng thái widget khi rời trang rồi quay lại: thêm sau được mà không đổi hợp đồng.
- Owner cho `Register<T>`; UXML; giai đoạn 2 của §6.

## 10. Rủi ro đã biết

- Gắn lại element mỗi nhịp làm style tính lại mỗi lần attach. Ít widget thì không đáng kể; trang nhiều widget đo lại.
- Hai con cùng folder trùng nhãn, không có `Key`, đổi thứ tự giữa hai nhịp → widget bị tạo lại (tốn một `Create`, không sai
  dữ liệu).
- Tên `Status` vừa là kiểu vừa là hàm `Node.Status`: trong lớp `Node` phải gọi kiểu bằng tên đầy đủ.
- Slider trong ScrollView trên máy thật (chạm) mới kiểm được ở máy.
- API public lớn thêm: bản phát hành sau 4.0.0 (UI Toolkit) là bản minor.

## 11. Sửa khi lập plan (2026-10-08)

- Ô màu của `Color` là phần gắn vào row mặc định, không phải `SwatchWidget`: widget sửa màu sẽ phải gọi thẳng `Set`, bỏ
  qua luồng chạy của node (Confirm, dòng kết quả). Bỏ mã hex: hub không parse hex, copy ra hex là không dán lại được vào
  `Execute`.
- Nhịp Live bỏ qua khi đang giữ pointer trong nội dung (§6). Thiếu luật này thì slider trên trang Live đứt mỗi 0.25 s; nó
  cũng sửa luôn lỗi có sẵn: nhấn row trên trang Live đúng lúc dựng lại là mất cú bấm.

Sau review cuối cùng ngày, bổ sung:

- Widget chỉ có nhịp (Update mỗi 0.25 s) ở trang Live: folder `live: true` (`AddFolder(…, live: true)` / `Node.Folder(…,
  live: true)`). Cây Commands không Live: `AddWidget` ở đó cập nhật lúc mở trang và sau mỗi lệnh chạy.
- Đặt lớp con `DebugWidget` vào trang: `Node.Widget("Heatmap", () => new HeatmapWidget(…))` (trong folder) hoặc
  `DebugHub.AddWidget(owner, path, mô tả, () => new HeatmapWidget(…))`.
- Widget dựng sẵn theo getter của node mới nhất mỗi nhịp (hook nội bộ `Adopt`: node con của folder Live là node mới mỗi
  nhịp). Widget của project giữ trạng thái factory đã bắt ở lần dựng đầu — đọc trạng thái sống trong lambda; hub không gọi
  lại factory của project. Nhãn là khoá giữ widget: giữ nó ổn định (`$"FPS {x}"` làm nhãn là dựng lại mỗi nhịp). Đổi loại
  widget dưới cùng nhãn (factory khác) thì widget cũ Release, dựng cái mới.
- `Register<T>`: áp cho mọi `ValueNode` hub dựng (`AddValue`, `Node.Value`, node hub tự dựng cho inspector); khớp đúng kiểu
  khai báo (`Color` ≠ `Color?` / `Color32`); đăng ký lại thì đè; `Register<T>(null)` gỡ; widget có thể nhận node có giá trị
  null. Bảng xoá ở `SubsystemRegistration` như `DebugRegistry`.
- `Layout` đọc một lần, lúc Create.
- Sửa §3: widget dựng sẵn không chép ra sửa được (helper nội bộ). Project tự viết widget và đặt
  `label.enableRichText = false` cho chữ của game thay vì hàm escape nội bộ.
- Nhận diện ô đang gõ cho mọi kiểu ô nhập (class `unity-base-text-field`: TextField, IntegerField, FloatField…), không chỉ
  TextField — cả nhịp Live lẫn `MouseDragScroll`.
- `Status` chạm qua `Clickable` (giữ pointer, nhịp Live không cắt cú chạm); chữ rỗng không copy; toast qua Escape.
  `StatusLevel` đứng `Off` đầu để `default(Status)` là Off.
- Ô widget Inline co và cắt trong row; ô widget truyền chữ + cỡ chữ của hub xuống, nên `Label` trần trong `Node.Custom` đọc
  được.
