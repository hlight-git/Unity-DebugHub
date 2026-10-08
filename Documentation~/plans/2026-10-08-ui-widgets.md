# Widget (spec ⑥) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Project mở rộng UI của debug hub theo bậc 0→3 (mặc định / widget dựng sẵn / đăng ký theo kiểu / tự dựng) mà không sửa package.

**Architecture:** Lớp public `DebugWidget` (Create một lần, Update mỗi nhịp, Release khi rời trang) nằm trong một row do hub vẽ nhãn. `WidgetNode` mang factory; `NodeRenderer` đưa nó vào `DebugHubPanel.AddWidget`, nơi giữ instance widget theo khoá qua các lần dựng lại của trang Live (row thường vẫn dựng mới). Widget dựng sẵn (Status, Progress, Bars, Slider) là lớp con của chính `DebugWidget`; `Color` có ô màu gắn vào row mặc định.

**Tech Stack:** Unity 6000.3, UI Toolkit runtime (UIDocument, USS), NUnit EditMode qua `unity cmd`.

**Spec:** `Packages/com.hlight.debug-hub/Documentation~/specs/2026-10-08-ui-widgets-design.md` — đọc cùng plan này.

## Global Constraints

- Chỉ sửa trong `Packages/com.hlight.debug-hub` (repo git riêng, nhánh `uitk`). Không sửa file của project (`Assets/`, scene, ProjectSettings). File tạm để ở `Temp/debughub/` của project.
- Commit trên nhánh `uitk` (user đã đồng ý). Không push, không đụng `main`. Message tiếng Việt kiểu `feat(debug-hub/uitk): …`, dòng cuối `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Trước mỗi task: `git -C Packages/com.hlight.debug-hub status -sb` — đúng `uitk`, cây sạch. Lệch thì dừng hỏi.
- **Trước `recompile` và trước `run_tests`**: `unity cmd --project-path . editor_status` phải có `"playMode":"stopped"`. User hay tự vào Play: biên dịch lúc đó là reload code giữa phiên của user, chạy test lúc đó là kẹt cả hàng đợi lệnh. Không stopped thì dừng hỏi user.
- File `.cs` mới: Unity sinh `.meta` khi biên dịch — commit `.meta` cùng file.
- Trong `namespace Hlight.Debug.Hub` chữ `Debug` là namespace: viết `UnityEngine.Debug.Log…`; `Object` → `using Object = UnityEngine.Object;`.
- Comment theo giọng code hiện có: tiếng Việt, `///` nói *vì sao*. Đơn giản hoá có chủ đích ghi `ponytail:`.
- USS: kích thước theo canvas tham chiếu 1080; màu qua biến `--hub-*`; `var()` chỉ cho giá trị đơn, không trong shorthand (`border-color`, `margin`…); selector đè style của control Unity bắt đầu bằng `.hub `.
- Chữ là dữ liệu của game (nhãn, trạng thái) đi qua `LogText.Escape` trước khi gán vào `Label` (rich text bật sẵn).
- Không đụng Input System của Editor; không bơm input thật.
- Baseline: 469 test EditMode xanh ở `733b198`.

## Lệnh dùng chung

Chạy từ root project `C:\Assets\UnityProjects\ig-harvest-jam`, Editor đang mở project.

```bash
unity cmd --project-path . editor_status
unity cmd --project-path . recompile
unity cmd --project-path . recompile_status
```

Lặp `recompile_status` tới `completed` (lỗi biên dịch hiện ngay trong dòng này).

Test (cả assembly; `--filter_type` chỉ nhận assembly):

```bash
unity cmd --project-path . --timeout 400 run_tests --mode EditMode --filter_type assembly --filter Hlight.Debug.Hub.Tests --json > Temp/debughub/tests.json
python -c "import json;d=json.load(open('Temp/debughub/tests.json',encoding='utf-8'))['data']['result'];print(d['Summary']);[print(r['FullName'],'\n ',r['Message']) for r in d['Results'] if r['Status']!='Passed']"
```

## File

| File | Trách nhiệm |
|---|---|
| `Scripts/Widgets/DebugWidget.cs` (mới) | `WidgetLayout`, `DebugWidget`, `CustomWidget` (lambda của `Node.Custom`) |
| `Scripts/Widgets/WidgetRegistry.cs` (mới) | bảng kiểu → widget của `DebugHub.Register<T>` |
| `Scripts/Widgets/Status.cs` (mới) | `StatusLevel`, `Status` |
| `Scripts/Widgets/StatusWidget.cs`, `ProgressWidget.cs`, `BarsWidget.cs`, `SliderWidget.cs` (mới) | widget dựng sẵn |
| `Scripts/Model/DebugNode.cs` | thêm `WidgetNode` |
| `Scripts/Model/Node.cs` | `Node` thành `partial` |
| `Scripts/Model/Node.Widgets.cs` (mới) | `Node.Widget/Custom/Status/Progress/Bars/Slider` |
| `Scripts/Panel/DebugHubPanel.Widgets.cs` (mới) | giữ widget theo khoá qua các lần dựng, vòng đời, luật lỗi |
| `Scripts/Panel/DebugHubPanel.cs` | `Rebuild` gọi `BeginWidgets`/`EndWidgets`; `Close`, `Pop` rỗng gọi `ReleaseWidgets` |
| `Scripts/Panel/DebugHubPanel.Rows.cs` | `AttachSwatch` |
| `Scripts/Panel/NodeRenderer.cs` | `case WidgetNode`; tra `WidgetRegistry`; ô màu cho `Color` |
| `Scripts/Panel/MouseDragScroll.cs` | bỏ qua cú bấm trong `hub-drag` |
| `Scripts/DebugHub.cs` | `AddWidget`, `Register<T>` |
| `Scripts/Model/DebugRegistry.cs` | `WidgetNode` chiếm riêng path; `Run` báo "chỉ để xem" |
| `Scripts/Pages/HelpPage.cs` | dòng `(hiển thị)` cho widget trong trang Tất cả lệnh |
| `UI/DebugHub.uss` | style row widget, ô màu, widget dựng sẵn |
| `Tests/Editor/WidgetTests.cs`, `WidgetRegistryTests.cs`, `WidgetCatalogTests.cs` (mới) | test |
| `Tests/Editor/Fixtures/ThemeProbe.uss` | thêm `--hub-warn` |
| `README.md`, `CHANGELOG.md` | mục "Mở rộng UI" |

---

### Task 1: Lõi widget — kiểu, row, vòng đời, luật lỗi

**Files:**
- Create: `Scripts/Widgets/DebugWidget.cs`, `Scripts/Model/Node.Widgets.cs`, `Scripts/Panel/DebugHubPanel.Widgets.cs`, `Tests/Editor/WidgetTests.cs`
- Modify: `Scripts/Model/DebugNode.cs` (sau `TextNode`), `Scripts/Model/Node.cs:8`, `Scripts/Panel/DebugHubPanel.cs` (`Close`, `Pop`, `Rebuild`), `Scripts/Panel/NodeRenderer.cs:23-29`, `UI/DebugHub.uss` (sau khối `/* Row */`)

**Interfaces:**
- Produces: `public enum WidgetLayout { Inline, Block }`; `public abstract class DebugWidget { virtual WidgetLayout Layout; abstract VisualElement Create(); virtual void Update(); virtual void Release(); }`; `public sealed class WidgetNode : DebugNode { public Func<DebugWidget> Widget; }`; `public static partial class Node { WidgetNode Widget(string label, Func<DebugWidget> widget, string description = null); WidgetNode Custom(string label, Func<VisualElement> create, Action<VisualElement> update = null, bool block = false, string description = null); }`; `internal void DebugHubPanel.AddWidget(string label, string description, string key, Func<DebugWidget> create)`; `internal int DebugHubPanel.WidgetCount`; `internal bool DebugHubPanel.LiveRefreshPaused` (đang gõ hoặc đang giữ pointer trong nội dung); row class `row--widget` / `row--widget-block`, phần nội dung class `row__widget`.

- [ ] **Step 1: Viết test (đỏ)**

`Tests/Editor/WidgetTests.cs`:

```csharp
using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Hợp đồng DebugWidget (spec ⑥ §5, §6): vòng đời qua các lần dựng lại, luật lỗi, chỗ trong row.
    public class WidgetTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private sealed class Counts
        {
            public int Created, Updated, Released;
        }

        private sealed class Probe : DebugWidget
        {
            private readonly Counts counts;
            public VisualElement Element;

            public Probe(Counts counts) => this.counts = counts;

            public override VisualElement Create()
            {
                counts.Created++;
                return Element = new Label("probe");
            }

            public override void Update() => counts.Updated++;

            public override void Release() => counts.Released++;
        }

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        private static DebugPage Live(params DebugNode[] nodes) =>
            new("live", page => { foreach (var node in nodes) Render(page, node); }, live: true);

        [Test]
        public void LivePage_KeepsTheSameWidget_AndUpdatesEachRebuild()
        {
            var counts = new Counts();
            Probe probe = null;
            panel.Show(Live(Node.Widget("A", () => probe = new Probe(counts))));
            var element = probe.Element;

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, counts.Created);
            Assert.AreEqual(4, counts.Updated, "1 lần ngay sau Create + 3 lần dựng lại");
            Assert.AreSame(TestPanel.Rows(panel)[0], element.parent.parent, "đúng element cũ, gắn vào row mới");
        }

        [Test]
        public void LeavingThePage_ReleasesOnce_AndComingBackCreatesAgain()
        {
            var counts = new Counts();
            panel.Show(Live(Node.Widget("A", () => new Probe(counts))));

            panel.Push(new DebugPage("other", page => page.AddText("x")));
            Assert.AreEqual(1, counts.Released);
            Assert.AreEqual(0, panel.WidgetCount);

            panel.Pop();
            Assert.AreEqual(2, counts.Created, "quay lại là Create lại");

            panel.Close();
            Assert.AreEqual(2, counts.Released, "đóng hub cũng Release");
        }

        [Test]
        public void RowGone_ReleasesItsWidget_AndDuplicateLabelsAreTwoWidgets()
        {
            var counts = new Counts();
            var both = true;
            panel.Show(new DebugPage("p", page =>
            {
                Render(page, Node.Widget("A", () => new Probe(counts)));
                if (both) Render(page, Node.Widget("A", () => new Probe(counts)));
            }, live: true));
            Assert.AreEqual(2, counts.Created, "hai row trùng nhãn là hai widget");

            both = false;
            panel.Refresh();

            Assert.AreEqual(1, counts.Released);
            Assert.AreEqual(1, panel.WidgetCount);
        }

        [Test]
        public void CreateThrows_OnlyThatRowIsAnError_LoggedOnce()
        {
            LogAssert.Expect(LogType.Exception, new Regex("create boom"));
            panel.Show(Live(
                Node.Custom("Hỏng", () => throw new InvalidOperationException("create boom")),
                Node.Value("Số", () => 1)));

            for (var i = 0; i < 3; i++) panel.Refresh();

            var labels = TestPanel.LabelsOf(panel);
            Assert.AreEqual(2, labels.Count, "row khác vẫn dựng");
            StringAssert.Contains("Hỏng", labels[0]);
            StringAssert.Contains("create boom", labels[0]);
        }

        [Test]
        public void UpdateThrows_RowBecomesAnError_UpdateNotCalledAgain()
        {
            var calls = 0;
            LogAssert.Expect(LogType.Exception, new Regex("update boom"));
            panel.Show(Live(Node.Custom("Hỏng", () => new Label(), _ =>
            {
                calls++;
                throw new InvalidOperationException("update boom");
            })));

            for (var i = 0; i < 3; i++) panel.Refresh();

            Assert.AreEqual(1, calls);
            StringAssert.Contains("update boom", TestPanel.LabelsOf(panel)[0]);
        }

        /// Nhịp Live dựng lại row: element đang giữ pointer (nút đang nhấn, slider đang kéo) bị tháo khỏi panel là mất
        /// pointer — cú bấm / cú kéo đứt. Như luật đang gõ: bỏ nhịp tới khi nhả.
        [Test]
        public void LiveRefresh_PausesWhileAPointerIsHeldInTheContent()
        {
            panel.Show(new DebugPage("p", page => page.AddButton("Nút", () => { }), live: true));
            TestPanel.Layout(panel);
            var button = TestPanel.Rows(panel)[0].button;
            Assert.IsFalse(panel.LiveRefreshPaused);

            TestPanel.Mouse(button, EventType.MouseDown, button.worldBound.center);
            Assert.IsTrue(panel.LiveRefreshPaused, "đang nhấn nút trong nội dung");

            TestPanel.Mouse(button, EventType.MouseUp, button.worldBound.center);
            Assert.IsFalse(panel.LiveRefreshPaused);
        }

        [Test]
        public void Custom_InlineSitsBesideTheLabel_BlockSitsBelow()
        {
            panel.Show(Live(
                Node.Custom("Trong", () => new Label("i")),
                Node.Custom("Dưới", () => new Label("b"), block: true)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);

            Assert.IsTrue(rows[0].ClassListContains("row--widget"));
            var inline = rows[0].Q(className: "row__widget");
            Assert.GreaterOrEqual(inline.worldBound.xMin, rows[0].label.worldBound.xMax - 0.5f, "Inline: bên phải nhãn");

            Assert.IsTrue(rows[1].ClassListContains("row--widget-block"));
            var block = rows[1].Q(className: "row__widget");
            Assert.GreaterOrEqual(block.worldBound.yMin, rows[1].label.worldBound.yMax - 0.5f, "Block: dưới nhãn");
        }
    }
}
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Kiểm `editor_status` stopped → `recompile` → `recompile_status`. Expected: lỗi biên dịch `Node.Widget`/`Node.Custom`/`DebugWidget`/`WidgetCount` không tồn tại (test assembly lỗi = package không nạp code mới; sửa tiếp ở Step 3).

- [ ] **Step 3: `DebugWidget`, `CustomWidget`**

`Scripts/Widgets/DebugWidget.cs`:

```csharp
using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Inline: ô bên phải nhãn (rộng tối đa ~45% row, không cao quá row). Block: dải rộng hết row, dưới nhãn.
    public enum WidgetLayout { Inline, Block }

    /// Một mẩu UI có sẵn cách hiện và cách cập nhật một loại dữ liệu, nằm trong một row của hub. Hub vẽ nhãn và mô tả;
    /// widget chỉ lấp phần nội dung và không tự đặt `absolute` ra ngoài phần đó (spec ⑥ §5).
    ///
    /// Vòng đời: Create một lần khi row xuất hiện lần đầu lúc mở trang, ngay sau đó một lần Update; Update mỗi nhịp Live
    /// (0.25 s) và mỗi lần trang làm mới; Release khi rời trang, đóng hub hay row biến mất (quay lại là Create lại). Qua
    /// các nhịp, hub gắn lại đúng element cũ vào row mới — đừng dọn dẹp trong DetachFromPanelEvent: nó bắn mỗi nhịp.
    /// Cần nhanh hơn 4 lần/giây thì tự hẹn trong Create bằng `element.schedule.Execute(…).Every(ms)`.
    public abstract class DebugWidget
    {
        public virtual WidgetLayout Layout => WidgetLayout.Inline;

        /// Dựng khung. Dữ liệu để Update lo: hub gọi Update ngay sau Create.
        public abstract VisualElement Create();

        /// Đọc dữ liệu mới, sửa phần đã dựng. Ném exception thì row thành dòng lỗi, log một lần, hub thôi gọi tới lần
        /// mở trang sau.
        public virtual void Update() { }

        /// Hub bỏ widget: gỡ đăng ký sự kiện, giải phóng texture…
        public virtual void Release() { }
    }

    /// Node.Custom: widget từ hai lambda, cho UI dùng một chỗ.
    internal sealed class CustomWidget : DebugWidget
    {
        private readonly Func<VisualElement> create;
        private readonly Action<VisualElement> update;
        private readonly bool block;
        private VisualElement element;

        internal CustomWidget(Func<VisualElement> create, Action<VisualElement> update, bool block)
        {
            this.create = create;
            this.update = update;
            this.block = block;
        }

        public override WidgetLayout Layout => block ? WidgetLayout.Block : WidgetLayout.Inline;

        public override VisualElement Create() => element = create();

        public override void Update() => update?.Invoke(element);
    }
}
```

- [ ] **Step 4: `WidgetNode`, `Node` partial, `Node.Widget/Custom`**

`Scripts/Model/DebugNode.cs`: sửa comment đầu lớp `DebugNode` từ "Bốn loại con" thành "Năm loại con", và thêm sau `TextNode`:

```csharp
    /// Row mà phần nội dung là widget (Node.Status, Node.Custom…). Label/Description do hub vẽ. Không chạy được.
    public sealed class WidgetNode : DebugNode
    {
        public Func<DebugWidget> Widget;
    }
```

`Scripts/Model/Node.cs:8`: `public static class Node` → `public static partial class Node`.

`Scripts/Model/Node.Widgets.cs`:

```csharp
using System;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Lối tắt cho widget (spec ⑥ §2): bậc 1 là widget dựng sẵn, bậc 3 là Custom / Widget.
    public static partial class Node
    {
        /// Widget tự viết (lớp con DebugWidget), dùng lại nhiều chỗ.
        public static WidgetNode Widget(string label, Func<DebugWidget> widget, string description = null) =>
            new WidgetNode { Label = label, Description = description, Widget = widget };

        /// UI dùng một chỗ: create dựng một lần, update chạy mỗi nhịp. block = dải rộng dưới nhãn thay vì ô bên phải.
        public static WidgetNode Custom(string label, Func<VisualElement> create, Action<VisualElement> update = null,
            bool block = false, string description = null) =>
            Widget(label, () => new CustomWidget(create, update, block), description);
    }
}
```

- [ ] **Step 5: Panel giữ widget qua các lần dựng**

`Scripts/Panel/DebugHubPanel.Widgets.cs`:

```csharp
using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Widget của trang đang mở, giữ qua các lần dựng lại (spec ⑥ §6, giai đoạn 1): row thường dựng mới mỗi lần, widget
    /// thì gắn lại đúng element cũ rồi Update. Đổi trang, đóng hub là Release hết.
    /// ponytail: row thường chưa cập nhật tại chỗ (giai đoạn 2) — làm khi đo thấy trang Live thật khựng mỗi 0.25 s.
    public partial class DebugHubPanel
    {
        private sealed class WidgetSlot
        {
            public DebugWidget Widget;
            public VisualElement Element;

            /// Lượt dựng gần nhất có row này. Cuối lượt mà khác lượt hiện tại = row đã biến mất.
            public int Pass;

            /// Vừa Create (đã Update đầu) trong lượt này: cuối lượt khỏi Update lần nữa.
            public bool Fresh;

            /// Create/Update đã ném: row là dòng lỗi này tới lần mở trang sau, không gọi lại.
            public string Error;
        }

        private readonly Dictionary<string, WidgetSlot> widgets = new();
        private readonly Dictionary<string, int> widgetSeen = new();
        private readonly List<string> widgetGone = new();
        private object widgetsPage;
        private int widgetPass;

        /// Số widget đang giữ. Test đọc để biết đã Release hết chưa.
        internal int WidgetCount => widgets.Count;

        internal void AddWidget(string label, string description, string key, Func<DebugWidget> create)
        {
            key = WidgetKey(key ?? label ?? string.Empty);
            if (!widgets.TryGetValue(key, out var slot))
            {
                slot = widgets[key] = new WidgetSlot { Fresh = true };
                try
                {
                    slot.Widget = create();
                    slot.Element = slot.Widget.Create();
                    slot.Widget.Update();
                }
                catch (Exception exception)
                {
                    Fail(slot, exception);
                }
            }
            slot.Pass = widgetPass;
            if (slot.Error != null)
            {
                AddError(label, slot.Error);
                return;
            }

            var row = Spawn(slot.Widget.Layout == WidgetLayout.Block ? "widget-block" : "widget");
            Column(row, row, label, description);
            var content = new VisualElement();
            content.AddToClassList("row__widget");
            content.Add(slot.Element);
            row.Add(content);
        }

        /// node.Key (node đăng ký) hoặc nhãn, cộng thứ tự xuất hiện trong lượt: hai row trùng nhãn vẫn là hai widget. Con
        /// của folder là node mới mỗi lần gọi nên không so theo instance.
        private string WidgetKey(string name)
        {
            widgetSeen.TryGetValue(name, out var count);
            widgetSeen[name] = count + 1;
            return count == 0 ? name : $"{name}#{count}";
        }

        /// Một lỗi = một dòng log cho cả lần mở trang: trang Live dựng 4 lần/giây.
        private static void Fail(WidgetSlot slot, Exception exception)
        {
            exception = exception.Unwrap();
            slot.Error = exception.Message;
            UnityEngine.Debug.LogException(exception);
        }

        /// Đầu mỗi lần dựng. Trang trên cùng khác trang đang giữ (Push, Pop, Replace, ShowFromRoot) thì Release hết trước.
        private void BeginWidgets()
        {
            var top = stack.Count > 0 ? stack.Peek() : null;
            if (top != widgetsPage) ReleaseWidgets();
            widgetsPage = top;
            widgetPass++;
            widgetSeen.Clear();
        }

        /// Cuối mỗi lần dựng: row không còn thì Release, còn thì Update (trừ cái vừa Create).
        private void EndWidgets()
        {
            widgetGone.Clear();
            foreach (var pair in widgets)
            {
                var slot = pair.Value;
                if (slot.Pass != widgetPass)
                {
                    widgetGone.Add(pair.Key);
                    continue;
                }
                if (slot.Fresh)
                {
                    slot.Fresh = false;
                    continue;
                }
                if (slot.Error != null) continue;
                try
                {
                    slot.Widget.Update();
                }
                catch (Exception exception)
                {
                    Fail(slot, exception);
                    // Row của lượt này vẫn là widget: xin một nhịp để nó thành dòng lỗi (trang không Live cũng vậy).
                    refreshLater = true;
                }
            }
            foreach (var key in widgetGone) ReleaseWidget(key);
        }

        private void ReleaseWidgets()
        {
            widgetGone.Clear();
            widgetGone.AddRange(widgets.Keys);
            foreach (var key in widgetGone) ReleaseWidget(key);
            widgetsPage = null;
        }

        private void ReleaseWidget(string key)
        {
            var slot = widgets[key];
            widgets.Remove(key);
            try
            {
                slot.Widget?.Release();
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception.Unwrap());
            }
        }
    }
}
```

`Scripts/Panel/DebugHubPanel.cs`:

- `Update()`: thay `if (TypingInContent()) return;` bằng `if (LiveRefreshPaused) return;`. Comment phía trên đổi câu đầu thành: "Bỏ nhịp khi người dùng đang **gõ** trong nội dung, hoặc đang giữ pointer trên element của nội dung (nút đang nhấn, slider đang kéo): dựng lại là tháo element đó khỏi panel — mất pointer, cú bấm/kéo đứt." (giữ phần về ô tìm). Thêm sau `TypingInContent()`:

```csharp
        /// Nhịp Live bỏ qua lượt này: đang gõ, hoặc đang giữ pointer trên element của nội dung.
        internal bool LiveRefreshPaused => TypingInContent() || HoldingPointerInContent();

        private bool HoldingPointerInContent()
        {
            var panel = scroll.panel;
            if (panel == null) return false;
            for (var id = 0; id < PointerId.maxPointers; id++)
                if (panel.GetCapturingElement(id) is VisualElement held && scroll.contentContainer.Contains(held)) return true;
            return false;
        }
```

- `Rebuild()`: ngay trước dòng `Clear();` (sau `logView.Close();`) thêm `BeginWidgets();`. Sau khối `try { … } catch (Exception exception) { … }` cuối hàm (trước dấu `}` đóng `Rebuild`) thêm:

```csharp
            // Sau cả lỗi trang: widget của row đã dựng vẫn cần Update, row đã mất vẫn cần Release.
            EndWidgets();
```

- `Pop()`: trong nhánh `if (stack.Count == 0)` thêm `ReleaseWidgets();` sau `Clear();`.
- `Close()`: thêm `ReleaseWidgets();` sau `Clear();`.

- [ ] **Step 6: `NodeRenderer` nhận `WidgetNode`**

`Scripts/Panel/NodeRenderer.cs`, trong `switch (node)` của `Render` thêm (cạnh các case khác):

```csharp
                case WidgetNode widget: panel.AddWidget(label, widget.Description, widget.Key, widget.Widget); return;
```

- [ ] **Step 7: USS row widget**

`UI/DebugHub.uss`, ngay sau dòng `.hub .row__input .unity-base-text-field__input--placeholder { … }`:

```css
/* Widget (spec ⑥): hub vẽ nhãn, widget lấp phần nội dung. Inline: ô bên phải nhãn. Block: dải rộng dưới nhãn. */
.row--widget { padding: 8px 28px 8px 28px; }
.row__widget { flex-shrink: 0; max-width: 45%; margin-left: 24px; }
.row--widget-block { flex-direction: column; align-items: stretch; padding: 16px 28px 20px 28px; }
.row--widget-block .row__widget { max-width: none; margin: 12px 0 0 0; }
```

- [ ] **Step 8: Chạy test, xác nhận xanh**

`editor_status` stopped → `recompile` → `run_tests`. Expected: 476/476 (469 + 7).

- [ ] **Step 9: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Widgets Scripts/Widgets.meta Scripts/Model/DebugNode.cs Scripts/Model/Node.cs Scripts/Model/Node.Widgets.cs Scripts/Model/Node.Widgets.cs.meta Scripts/Panel/DebugHubPanel.Widgets.cs Scripts/Panel/DebugHubPanel.Widgets.cs.meta Scripts/Panel/DebugHubPanel.cs Scripts/Panel/NodeRenderer.cs UI/DebugHub.uss Tests/Editor/WidgetTests.cs Tests/Editor/WidgetTests.cs.meta
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): DebugWidget — row widget giữ qua các nhịp Live, lỗi cô lập" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 2: Đăng ký — `AddWidget`, `Register<T>`, ô màu cho `Color`

**Files:**
- Create: `Scripts/Widgets/WidgetRegistry.cs`, `Tests/Editor/WidgetRegistryTests.cs`
- Modify: `Scripts/DebugHub.cs` (sau `AddFolder`, ~:450), `Scripts/Model/DebugRegistry.cs:86-87` và `:210-214`, `Scripts/Pages/HelpPage.cs:120-134`, `Scripts/Panel/NodeRenderer.cs` (`RenderValue`), `Scripts/Panel/DebugHubPanel.Rows.cs` (sau `AddCopyRow`), `UI/DebugHub.uss`

**Interfaces:**
- Consumes: `WidgetNode`, `DebugWidget`, `DebugHubPanel.AddWidget` (Task 1).
- Produces: `public static WidgetNode DebugHub.AddWidget(Object owner, string path, string description, Func<DebugWidget> widget)`; `public static void DebugHub.Register<T>(Func<ValueNode, DebugWidget> widget)`; `internal static class WidgetRegistry { Set(Type, Func<ValueNode, DebugWidget>) /* null = gỡ */; TryGet(Type, out …) }`; `internal void DebugHubPanel.AttachSwatch(Color color)`; element ô màu `name = "Swatch"`, class `row__swatch`.

- [ ] **Step 1: Viết test (đỏ)**

`Tests/Editor/WidgetRegistryTests.cs`:

```csharp
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub.Tests
{
    /// Thứ tự chọn widget (spec ⑥ §2): khai báo trên node > Register<T> > mặc định của hub.
    public class WidgetRegistryTests
    {
        private DebugHubPanel panel;
        private GameObject owner;

        private sealed class Marker { }

        private sealed class MarkerWidget : DebugWidget
        {
            public override VisualElement Create() => new Label("marker") { name = "Marker" };
        }

        [SetUp]
        public void SetUp()
        {
            panel = TestPanel.Build();
            owner = new GameObject("widget-owner");
        }

        [TearDown]
        public void TearDown()
        {
            TestPanel.Destroy(panel);
            Object.DestroyImmediate(owner);
            WidgetRegistry.Set(typeof(Marker), null);
            WidgetRegistry.Set(typeof(Color), null);
            WidgetRegistry.Set(typeof(string), null);
        }

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        [Test]
        public void RegisteredType_UsesTheWidget_InsteadOfTheDefaultRow()
        {
            DebugHub.Register<Marker>(_ => new MarkerWidget());
            panel.Show(new DebugPage("p", page => Render(page, Node.Value("m", () => new Marker()))));

            var row = TestPanel.Rows(panel)[0];
            Assert.IsTrue(row.ClassListContains("row--widget"));
            Assert.IsNotNull(row.Q<Label>("Marker"));
            Assert.IsNotNull(row.more, "vẫn có … (copy, ghim)");
        }

        [Test]
        public void Choice_StaysAChoice_EvenWhenItsTypeIsRegistered()
        {
            DebugHub.Register<string>(_ => new MarkerWidget());
            panel.Show(new DebugPage("p", page =>
                Render(page, Node.Choice("c", () => "a", _ => { }, () => new[] { "a", "b" }))));

            Assert.IsTrue(TestPanel.Rows(panel)[0].ClassListContains("row--nav"), "Node.Choice khai báo rõ: thắng Register");
        }

        [Test]
        public void Color_DefaultRowHasASwatch_RegisterColorReplacesIt()
        {
            var red = new Color(1f, 0f, 0f, 1f);
            panel.Show(new DebugPage("p", page =>
            {
                Render(page, Node.Value("đọc", () => red));
                Render(page, Node.Value("sửa", () => red, _ => { }));
            }));
            TestPanel.Layout(panel);

            foreach (var row in TestPanel.Rows(panel))
            {
                var swatch = row.Q("Swatch");
                Assert.IsNotNull(swatch, row.label.text);
                var color = swatch.resolvedStyle.backgroundColor;
                Assert.AreEqual(1f, color.r, 0.01f);
                Assert.AreEqual(0f, color.g, 0.01f);
            }
            Assert.IsNotNull(TestPanel.Rows(panel)[1].input, "sửa được: vẫn là ô nhập");

            DebugHub.Register<Color>(_ => new MarkerWidget());
            panel.Refresh();
            Assert.IsNull(TestPanel.Rows(panel)[0].Q("Swatch"));
            Assert.IsTrue(TestPanel.Rows(panel)[0].ClassListContains("row--widget"));
        }

        [Test]
        public void AddWidget_RendersFromTheRegistry_OwnsItsPath_AndCannotRun()
        {
            var node = DebugHub.AddWidget(owner, "zz.widget.probe", "mô tả", () => new MarkerWidget());
            Assert.AreEqual("probe", node.Label);

            panel.Show(new DebugPage("p", page => Render(page, node)));
            Assert.IsTrue(TestPanel.Rows(panel)[0].ClassListContains("row--widget"));

            Assert.IsFalse(DebugHub.Execute("zz.widget.probe", out var message));
            StringAssert.Contains("chỉ để xem", message);

            LogAssert.Expect(LogType.Error, new Regex("zz.widget.probe"));
            DebugHub.Add(owner, "zz.widget.probe", "trùng path", () => { });
        }
    }
}
```

- [ ] **Step 2: Chạy test, xác nhận đỏ**

Expected: lỗi biên dịch `WidgetRegistry`, `DebugHub.Register`, `DebugHub.AddWidget`.

- [ ] **Step 3: `WidgetRegistry` + API của `DebugHub`**

`Scripts/Widgets/WidgetRegistry.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Bảng kiểu → widget của DebugHub.Register. Không gắn owner: đăng ký một lần lúc khởi động, sống cả đời app; vào Play
    /// không reload domain thì đăng ký lại chỉ là đè. Khớp đúng kiểu khai báo (ValueNode.Declared), không tính lớp con.
    internal static class WidgetRegistry
    {
        private static readonly Dictionary<Type, Func<ValueNode, DebugWidget>> widgets = new();

        /// null = gỡ (test trả bảng về như cũ).
        internal static void Set(Type type, Func<ValueNode, DebugWidget> widget)
        {
            if (widget == null) widgets.Remove(type);
            else widgets[type] = widget;
        }

        internal static bool TryGet(Type type, out Func<ValueNode, DebugWidget> widget) =>
            widgets.TryGetValue(type, out widget);
    }
}
```

`Scripts/DebugHub.cs`, ngay sau `AddFolder`:

```csharp
        /// Widget đặt thẳng trong cây Commands. Trong folder thì dùng Node.Status/Progress/… (spec ⑥ §2).
        public static WidgetNode AddWidget(Object owner, string path, string description, Func<DebugWidget> widget)
        {
            return DebugRegistry.Register(owner, path, new WidgetNode { Description = description, Widget = widget });
        }

        /// Mọi ValueNode khai đúng kiểu <typeparamref name="T"/> hiện bằng widget này thay row mặc định (bậc 2). Toàn cục,
        /// đăng ký lúc khởi động; đăng ký lại cùng kiểu thì đè. Node.Choice vẫn là trang chọn.
        public static void Register<T>(Func<ValueNode, DebugWidget> widget) => WidgetRegistry.Set(typeof(T), widget);
```

- [ ] **Step 4: Registry và trang Trợ giúp biết `WidgetNode`**

`Scripts/Model/DebugRegistry.cs:86-87` — widget chiếm riêng path như ValueNode/FolderNode:

```csharp
                var exclusive = entry.Node is ValueNode || entry.Node is FolderNode || entry.Node is WidgetNode ||
                                node is ValueNode || node is FolderNode || node is WidgetNode;
```

`Scripts/Model/DebugRegistry.cs`, trong `Run`, thêm trước `default:`:

```csharp
                case WidgetNode:
                    message = $"{node.Label} chỉ để xem, không chạy được.";
                    return false;
```

`Scripts/Pages/HelpPage.cs`, trong `switch (entry.Node)` của `Describe`, thêm sau `case FolderNode:`:

```csharp
                case WidgetNode:
                    line.Append(" (hiển thị)");
                    break;
```

- [ ] **Step 5: `NodeRenderer` tra bảng kiểu; ô màu cho `Color`**

`Scripts/Panel/NodeRenderer.cs`, trong `RenderValue`, ngay sau khối `if (node.Options != null && node.Set != null) { … return; }`:

```csharp
            // Bậc 2: project đăng ký widget cho đúng kiểu này. Sau Node.Choice (khai báo rõ thắng), trước mọi row mặc định.
            if (node.Declared != null && WidgetRegistry.TryGet(node.Declared, out var widget))
            {
                panel.AddWidget(label, node.Description, node.Key, () => widget(node));
                panel.AttachActions(node, current, run);
                return;
            }
```

Cùng hàm, trong khối `if (DebugValues.IsInlineValue(node.Declared))`, ngay trước `panel.AttachActions(node, current, run);`:

```csharp
                if (current is Color color) panel.AttachSwatch(color);
```

`Scripts/Panel/DebugHubPanel.Rows.cs`, sau `AddCopyRow`:

```csharp
        /// Ô màu cho row Color vừa dựng (bậc 0): cạnh ô nhập nếu sửa được, trước cột chữ nếu chỉ đọc. Không phải widget:
        /// sửa màu vẫn đi đúng luồng chạy của node (Confirm, dòng kết quả) qua ô nhập. Project Register<Color> thì không
        /// tới đây.
        internal void AttachSwatch(Color color)
        {
            if (spawnedRows.Count == 0) return;
            var row = spawnedRows[spawnedRows.Count - 1];
            var swatch = new VisualElement { name = "Swatch" };
            swatch.AddToClassList("row__swatch");
            swatch.style.backgroundColor = color;
            if (row.input != null) row.input.parent.Insert(0, swatch);
            else row.column.parent.Insert(row.column.parent.IndexOf(row.column), swatch);
        }
```

`UI/DebugHub.uss`, sau khối widget của Task 1:

```css
.row__swatch {
    width: 72px; height: 72px; margin-right: 20px; flex-shrink: 0; border-radius: 16px;
    border-width: 2px; border-color: rgba(255, 255, 255, 0.25);
}
/* Nút … của row Block: góc trên phải, ngang nhãn — không rơi xuống dưới widget. */
.row--widget-block .row__more { position: absolute; top: 0; right: 0; height: 132px; }
```

- [ ] **Step 6: Chạy test, xác nhận xanh**

Expected: 480/480. `AddWidget_…` dùng `LogAssert.Expect(LogType.Error, …)` cho dòng "đụng một node đã đăng ký" — `Execute(line, out message)` không log.

- [ ] **Step 7: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Widgets/WidgetRegistry.cs Scripts/Widgets/WidgetRegistry.cs.meta Scripts/DebugHub.cs Scripts/Model/DebugRegistry.cs Scripts/Pages/HelpPage.cs Scripts/Panel/NodeRenderer.cs Scripts/Panel/DebugHubPanel.Rows.cs UI/DebugHub.uss Tests/Editor/WidgetRegistryTests.cs Tests/Editor/WidgetRegistryTests.cs.meta
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): AddWidget, Register<T> theo kiểu, ô màu cho Color" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: `Status` và `Progress`

**Files:**
- Create: `Scripts/Widgets/Status.cs`, `Scripts/Widgets/StatusWidget.cs`, `Scripts/Widgets/ProgressWidget.cs`, `Tests/Editor/WidgetCatalogTests.cs`
- Modify: `Scripts/Model/Node.Widgets.cs`, `UI/DebugHub.uss`, `Tests/Editor/Fixtures/ThemeProbe.uss`

**Interfaces:**
- Consumes: `DebugWidget`, `Node.Widget` (Task 1).
- Produces: `public enum StatusLevel { Good, Warn, Bad, Off }`; `public readonly struct Status { Level; Text; Status(StatusLevel, string); static Good/Warn/Bad/Off(string) }`; `public sealed class StatusWidget : DebugWidget` (ctor `Func<Status>`); `public sealed class ProgressWidget : DebugWidget` (ctor `Func<(float value, float max)>`, `internal static string Number(float)`); `Node.Status(string label, Func<Status> get, string description = null)`, `Node.Progress(string label, Func<(float value, float max)> get, string description = null)`; class `widget-status`, `widget-status__dot`, `widget-status__text`, `widget-status--good|warn|bad|off`, `widget-progress`, `widget-progress__track`, `widget-progress__fill`, `widget-progress__text`.

- [ ] **Step 1: Viết test (đỏ)**

`Tests/Editor/Fixtures/ThemeProbe.uss` thành:

```css
.hub { --hub-accent: #FFB86B; --hub-row-height: 160px; --hub-warn: #00FF00; }
```

`Tests/Editor/WidgetCatalogTests.cs`:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Widget dựng sẵn (spec ⑥ §4).
    public class WidgetCatalogTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private static void Render(DebugHubPanel page, DebugNode node) => NodeRenderer.Render(page, node, (_, _) => { });

        private static DebugPage Live(params DebugNode[] nodes) =>
            new("live", page => { foreach (var node in nodes) Render(page, node); }, live: true);

        [Test]
        public void Status_ShowsEscapedTextAndLevelClass_AndFollowsTheData()
        {
            var status = Status.Good("đã nhận");
            panel.Show(Live(Node.Status("Remote", () => status)));
            var root = TestPanel.Rows(panel)[0].Q(className: "widget-status");
            var text = root.Q<Label>(className: "widget-status__text");
            Assert.AreEqual("đã nhận", text.text);
            Assert.IsTrue(root.ClassListContains("widget-status--good"));

            status = Status.Warn("<chưa có>");
            panel.Refresh();

            Assert.IsTrue(root.ClassListContains("widget-status--warn"));
            Assert.IsFalse(root.ClassListContains("widget-status--good"));
            Assert.AreEqual(LogText.Escape("<chưa có>"), text.text, "chữ là dữ liệu: qua Escape");
        }

        [Test]
        public void Status_WarnColor_ComesFromTheTheme()
        {
            var probe = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.hlight.debug-hub/Tests/Editor/Fixtures/ThemeProbe.uss");
            typeof(HubDocument).GetField("themeOverride", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(panel.GetComponentInParent<HubDocument>(true), probe);
            panel.Show(Live(Node.Status("s", () => Status.Warn("w"))));
            TestPanel.Layout(panel);

            var dot = TestPanel.Rows(panel)[0].Q(className: "widget-status__dot");
            var color = dot.resolvedStyle.backgroundColor;
            Assert.AreEqual(0f, color.r, 0.01f, "--hub-warn #00FF00 (r)");
            Assert.AreEqual(1f, color.g, 0.01f, "--hub-warn #00FF00 (g)");
            Assert.AreEqual(0f, color.b, 0.01f, "--hub-warn #00FF00 (b)");
        }

        [Test]
        public void Progress_FillsByRatio_EmptyWhenMaxIsZero()
        {
            var value = (3f, 5f);
            panel.Show(Live(Node.Progress("Khay", () => value)));
            var fill = TestPanel.Rows(panel)[0].Q(className: "widget-progress__fill");
            var text = TestPanel.Rows(panel)[0].Q<Label>(className: "widget-progress__text");
            Assert.AreEqual(LengthUnit.Percent, fill.style.width.value.unit);
            Assert.AreEqual(60f, fill.style.width.value.value, 0.01f);
            Assert.AreEqual("3 / 5", text.text);

            value = (2f, 0f);
            panel.Refresh();

            Assert.AreEqual(Length.Percent(0f), fill.style.width.value);
            Assert.AreEqual("2 / 0", text.text);
        }
    }
}
```

(Các `using` `System.Collections.Generic` / `System.Linq` dùng ở Task 4–5; để sẵn.)

- [ ] **Step 2: Chạy test, xác nhận đỏ** — lỗi biên dịch `Status`, `Node.Status`, `Node.Progress`.

- [ ] **Step 3: `Status`**

`Scripts/Widgets/Status.cs`:

```csharp
namespace Hlight.Debug.Hub
{
    public enum StatusLevel { Good, Warn, Bad, Off }

    /// Trạng thái ngắn có mức cho Node.Status: chấm màu + chữ. Màu theo mức nằm ở USS (--hub-accent/warn/bad/dim), project
    /// ghi đè được — không lấy từ Palette.
    public readonly struct Status
    {
        public StatusLevel Level { get; }
        public string Text { get; }

        public Status(StatusLevel level, string text)
        {
            Level = level;
            Text = text ?? string.Empty;
        }

        public static Status Good(string text) => new(StatusLevel.Good, text);
        public static Status Warn(string text) => new(StatusLevel.Warn, text);
        public static Status Bad(string text) => new(StatusLevel.Bad, text);
        public static Status Off(string text) => new(StatusLevel.Off, text);
    }
}
```

- [ ] **Step 4: `StatusWidget`, `ProgressWidget`, lối tắt `Node`**

`Scripts/Widgets/StatusWidget.cs`:

```csharp
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Chấm màu + chữ ngắn, Inline. Chạm để copy chữ như row giá trị. Thay chuỗi "yes/no", "(chưa có)", ✓✗⚠ của game.
    public sealed class StatusWidget : DebugWidget
    {
        private static readonly string[] Levels =
            { "widget-status--good", "widget-status--warn", "widget-status--bad", "widget-status--off" };

        private readonly Func<Status> get;
        private VisualElement root;
        private Label text;
        private string current = string.Empty;

        public StatusWidget(Func<Status> get) => this.get = get;

        public override VisualElement Create()
        {
            root = new VisualElement();
            root.AddToClassList("widget-status");
            var dot = new VisualElement();
            dot.AddToClassList("widget-status__dot");
            root.Add(dot);
            root.Add(text = Ui.NewLabel("widget-status__text"));
            root.RegisterCallback<ClickEvent>(_ =>
            {
                GUIUtility.systemCopyBuffer = current;
                DebugHub.Panel?.ShowResult($"đã copy {current}", false);
            });
            return root;
        }

        public override void Update()
        {
            var status = get();
            current = status.Text ?? string.Empty;
            text.text = LogText.Escape(current);
            for (var i = 0; i < Levels.Length; i++) root.EnableInClassList(Levels[i], (int)status.Level == i);
        }
    }
}
```

`Scripts/Widgets/ProgressWidget.cs`:

```csharp
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thanh + "3 / 5", Block. max <= 0: thanh rỗng, chữ vẫn hiện. Đợt 2 (gửi ảnh/video) dùng cho tiến độ upload.
    public sealed class ProgressWidget : DebugWidget
    {
        private readonly Func<(float value, float max)> get;
        private VisualElement fill;
        private Label text;

        public ProgressWidget(Func<(float value, float max)> get) => this.get = get;

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-progress");
            var track = new VisualElement();
            track.AddToClassList("widget-progress__track");
            fill = new VisualElement();
            fill.AddToClassList("widget-progress__fill");
            track.Add(fill);
            root.Add(track);
            root.Add(text = Ui.NewLabel("widget-progress__text"));
            return root;
        }

        public override void Update()
        {
            var (value, max) = get();
            var ratio = max > 0f ? Mathf.Clamp01(value / max) : 0f;
            fill.style.width = Length.Percent(ratio * 100f);
            text.text = $"{Number(value)} / {Number(max)}";
        }

        /// Số gọn cho chữ của widget: tối đa hai chữ số lẻ, dấu chấm bất kể locale máy.
        internal static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
```

`Scripts/Model/Node.Widgets.cs`, thêm vào lớp `Node`:

```csharp
        /// Bậc 1: chấm màu + chữ ngắn. `get` trả Status.Good/Warn/Bad/Off("…").
        public static WidgetNode Status(string label, Func<Status> get, string description = null) =>
            Widget(label, () => new StatusWidget(get), description);

        /// Bậc 1: thanh tiến độ + "value / max".
        public static WidgetNode Progress(string label, Func<(float value, float max)> get, string description = null) =>
            Widget(label, () => new ProgressWidget(get), description);
```

(Trong lớp `Node`, tên `Status` ở chỗ cần kiểu là kiểu `Hlight.Debug.Hub.Status`; đừng viết `Status.Good(…)` trong thân lớp `Node` — ở đó `Status` là hàm.)

- [ ] **Step 5: USS**

`UI/DebugHub.uss`, sau khối của Task 2:

```css
/* Widget dựng sẵn. Màu theo mức từ biến --hub-*: Theme Override của project đổi được. */
.widget-status { flex-direction: row; align-items: center; }
.widget-status__dot {
    width: 28px; height: 28px; margin-right: 16px; flex-shrink: 0; border-radius: 14px;
    background-color: var(--hub-dim);
}
.widget-status--good .widget-status__dot { background-color: var(--hub-accent); }
.widget-status--warn .widget-status__dot { background-color: var(--hub-warn); }
.widget-status--bad .widget-status__dot { background-color: var(--hub-bad); }
.hub .widget-status__text {
    font-size: var(--hub-font-detail); color: var(--hub-text-label);
    white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
}

.widget-progress { flex-direction: row; align-items: center; }
.widget-progress__track { flex-grow: 1; height: 36px; border-radius: 18px; overflow: hidden; background-color: var(--hub-input); }
.widget-progress__fill { height: 100%; width: 0; border-radius: 18px; background-color: var(--hub-accent); }
.hub .widget-progress__text { margin-left: 24px; font-size: var(--hub-font-detail); color: var(--hub-muted); }
```

- [ ] **Step 6: Chạy test, xác nhận xanh** — 483/483; `HubDocumentTests.ThemeOverride_…` vẫn xanh (chỉ thêm một biến vào fixture).

- [ ] **Step 7: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Widgets/Status.cs Scripts/Widgets/Status.cs.meta Scripts/Widgets/StatusWidget.cs Scripts/Widgets/StatusWidget.cs.meta Scripts/Widgets/ProgressWidget.cs Scripts/Widgets/ProgressWidget.cs.meta Scripts/Model/Node.Widgets.cs UI/DebugHub.uss Tests/Editor/Fixtures/ThemeProbe.uss Tests/Editor/WidgetCatalogTests.cs Tests/Editor/WidgetCatalogTests.cs.meta
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): Node.Status và Node.Progress" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: `Bars`

**Files:**
- Create: `Scripts/Widgets/BarsWidget.cs`
- Modify: `Scripts/Model/Node.Widgets.cs`, `UI/DebugHub.uss`, `Tests/Editor/WidgetCatalogTests.cs`

**Interfaces:**
- Consumes: `DebugWidget`, `Node.Widget` (Task 1), `ProgressWidget.Number` (Task 3).
- Produces: `public sealed class BarsWidget : DebugWidget` (ctor `Func<IReadOnlyList<(string label, float value)>>`, `internal const int MaxLines = 12`); `Node.Bars(string label, Func<IReadOnlyList<(string label, float value)>> get, string description = null)`; class `widget-bars`, `widget-bars__line`, `widget-bars__name`, `widget-bars__track`, `widget-bars__bar`, `widget-bars__value`, `widget-bars__more`.

- [ ] **Step 1: Viết test (đỏ)** — thêm vào `WidgetCatalogTests`:

```csharp
        [Test]
        public void Bars_ScaleToTheLargest_CapAt12_WithARemainderLine()
        {
            var items = new List<(string label, float value)>();
            for (var i = 0; i < 15; i++) items.Add(($"Cỡ {i}", i == 2 ? 10f : 5f));
            items[3] = ("âm", -4f);
            panel.Show(Live(Node.Bars("Cỡ quả", () => items)));

            List<VisualElement> Visible() => TestPanel.Rows(panel)[0].Query(className: "widget-bars__line")
                .Where(line => line.Shown()).ToList();
            Length Width(VisualElement line) => line.Q(className: "widget-bars__bar").style.width.value;
            var more = TestPanel.Rows(panel)[0].Q<Label>(className: "widget-bars__more");

            var lines = Visible();
            Assert.AreEqual(BarsWidget.MaxLines, lines.Count);
            Assert.AreEqual(Length.Percent(100f), Width(lines[2]), "số lớn nhất là thanh đầy");
            Assert.AreEqual(Length.Percent(50f), Width(lines[0]));
            Assert.AreEqual(Length.Percent(0f), Width(lines[3]), "số âm coi như 0");
            Assert.IsTrue(more.Shown());
            Assert.AreEqual("… còn 3", more.text);

            items.RemoveRange(4, 11);
            panel.Refresh();

            Assert.AreEqual(4, Visible().Count, "ít mục hơn: ẩn bớt hàng, không dựng lại");
            Assert.IsFalse(more.Shown());
        }
```

- [ ] **Step 2: Chạy test, xác nhận đỏ** — lỗi biên dịch `Node.Bars`, `BarsWidget`.

- [ ] **Step 3: `BarsWidget` + lối tắt**

`Scripts/Widgets/BarsWidget.cs`:

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Mỗi mục một hàng: nhãn / thanh ngang / số, tỉ lệ theo số lớn nhất (thanh ngang đọc dễ hơn cột đứng trên màn dọc).
    /// Block. Tối đa 12 hàng, dư thì "… còn N". Số âm coi như 0. Hàng giữ lại qua các nhịp (ít mục thì ẩn bớt): trang Live
    /// không tạo element mỗi 0.25 s. Thay biểu đồ bằng chuỗi '█' của game.
    public sealed class BarsWidget : DebugWidget
    {
        internal const int MaxLines = 12;

        private readonly Func<IReadOnlyList<(string label, float value)>> get;
        private readonly List<(VisualElement line, Label name, VisualElement bar, Label value)> lines = new();
        private VisualElement root;
        private Label more;

        public BarsWidget(Func<IReadOnlyList<(string label, float value)>> get) => this.get = get;

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            root = new VisualElement();
            root.AddToClassList("widget-bars");
            root.Add(more = Ui.NewLabel("widget-bars__more"));
            return root;
        }

        public override void Update()
        {
            var items = get() ?? Array.Empty<(string, float)>();
            var shown = Mathf.Min(items.Count, MaxLines);
            var top = 0f;
            for (var i = 0; i < shown; i++) top = Mathf.Max(top, items[i].value);
            while (lines.Count < shown) lines.Add(NewLine());

            for (var i = 0; i < lines.Count; i++)
            {
                var (line, name, bar, value) = lines[i];
                line.Show(i < shown);
                if (i >= shown) continue;
                var amount = Mathf.Max(0f, items[i].value);
                name.text = LogText.Escape(items[i].label ?? string.Empty);
                bar.style.width = Length.Percent(top > 0f ? amount / top * 100f : 0f);
                value.text = ProgressWidget.Number(amount);
            }

            more.Show(items.Count > MaxLines);
            more.text = $"… còn {items.Count - MaxLines}";
        }

        private (VisualElement, Label, VisualElement, Label) NewLine()
        {
            var line = new VisualElement();
            line.AddToClassList("widget-bars__line");
            var name = Ui.NewLabel("widget-bars__name");
            var track = new VisualElement();
            track.AddToClassList("widget-bars__track");
            var bar = new VisualElement();
            bar.AddToClassList("widget-bars__bar");
            track.Add(bar);
            var value = Ui.NewLabel("widget-bars__value");
            line.Add(name);
            line.Add(track);
            line.Add(value);
            root.Insert(root.IndexOf(more), line);
            return (line, name, bar, value);
        }
    }
}
```

`Scripts/Model/Node.Widgets.cs`, thêm:

```csharp
        /// Bậc 1: biểu đồ thanh ngang, mỗi mục (nhãn, số) một hàng; tối đa 12 hàng.
        public static WidgetNode Bars(string label, Func<IReadOnlyList<(string label, float value)>> get,
            string description = null) =>
            Widget(label, () => new BarsWidget(get), description);
```

(thêm `using System.Collections.Generic;` ở đầu file).

- [ ] **Step 4: USS** — sau khối `widget-progress`:

```css
.widget-bars__line { flex-direction: row; align-items: center; height: 64px; }
.hub .widget-bars__name {
    width: 30%; font-size: var(--hub-font-detail); color: var(--hub-text-label);
    white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
}
.widget-bars__track { flex-grow: 1; height: 28px; margin: 0 20px; }
.widget-bars__bar { height: 100%; border-radius: 8px; background-color: var(--hub-accent); }
.hub .widget-bars__value { width: 120px; font-size: var(--hub-font-detail); color: var(--hub-muted); -unity-text-align: middle-right; }
.hub .widget-bars__more { margin-top: 8px; font-size: var(--hub-font-detail); color: var(--hub-muted); }
```

- [ ] **Step 5: Chạy test, xác nhận xanh** — 484/484.

- [ ] **Step 6: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Widgets/BarsWidget.cs Scripts/Widgets/BarsWidget.cs.meta Scripts/Model/Node.Widgets.cs UI/DebugHub.uss Tests/Editor/WidgetCatalogTests.cs
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): Node.Bars — biểu đồ thanh ngang thay chuỗi █" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: `Slider` và `hub-drag`

**Files:**
- Create: `Scripts/Widgets/SliderWidget.cs`
- Modify: `Scripts/Model/Node.Widgets.cs`, `Scripts/Panel/MouseDragScroll.cs` (`OnDown`, comment lớp), `UI/DebugHub.uss`, `Tests/Editor/WidgetCatalogTests.cs`

**Interfaces:**
- Consumes: `DebugWidget`, `Node.Widget` (Task 1), `ProgressWidget.Number` (Task 3), `TestPanel.Mouse/Click/Submit/ScrollOf` (có sẵn).
- Produces: `public sealed class SliderWidget : DebugWidget` (ctor `Func<float> get, Action<float> set, float min, float max`); `Node.Slider(string label, Func<float> get, Action<float> set, float min, float max, string description = null)`; class `hub-drag` (quy ước: phần tử tự kéo); element `Slider`, `Button` tên `Number`, `TextField` tên `Edit`.

- [ ] **Step 1: Viết test (đỏ)** — thêm vào `WidgetCatalogTests`:

```csharp
        [Test]
        public void Slider_SetsOnlyOnRelease_TypingSetsClamped()
        {
            var value = 1f;
            var sets = new List<float>();
            panel.Show(Live(Node.Slider("Tốc độ", () => value, v => { sets.Add(v); value = v; }, 0f, 3f)));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var slider = TestPanel.Rows(panel)[0].Q<Slider>();
            Assert.AreEqual(1f, slider.value);

            var dragger = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            TestPanel.Mouse(dragger, EventType.MouseDown, dragger.worldBound.center);
            slider.value = 2f;   // đang kéo
            Assert.IsTrue(panel.LiveRefreshPaused, "đang kéo: nhịp Live bỏ qua (Task 1)");
            Assert.IsEmpty(sets, "chưa thả thì chưa set");
            TestPanel.Mouse(dragger, EventType.MouseUp, dragger.worldBound.center);
            CollectionAssert.AreEqual(new[] { 2f }, sets, "thả tay: set đúng một lần");

            var row = TestPanel.Rows(panel)[0];
            TestPanel.Click(row.Q<Button>("Number"));
            var field = row.Q<TextField>("Edit");
            Assert.IsTrue(field.Shown());
            TestPanel.Submit(field, "9");
            CollectionAssert.AreEqual(new[] { 2f, 3f }, sets, "gõ số: kẹp vào [min, max]");
        }

        [Test]
        public void DraggingTheSlider_DoesNotScrollThePage()
        {
            panel.ShowFromRoot(new DebugPage("dài", page =>
            {
                Render(page, Node.Slider("Tốc độ", () => 1f, _ => { }, 0f, 3f));
                for (var i = 0; i < 40; i++) page.AddButton($"Lệnh {i}", () => { });
            }));
            TestPanel.Layout(panel);
            TestPanel.Layout(panel);
            var dragger = TestPanel.Rows(panel)[0].Q<Slider>().Q(className: BaseSlider<float>.draggerUssClassName);
            var start = dragger.worldBound.center;

            TestPanel.Mouse(dragger, EventType.MouseDown, start);
            TestPanel.Mouse(dragger, EventType.MouseDrag, start + new Vector2(0f, -30f));
            TestPanel.Mouse(dragger, EventType.MouseDrag, start + new Vector2(0f, -330f));
            TestPanel.Mouse(dragger, EventType.MouseUp, start + new Vector2(0f, -330f));

            Assert.AreEqual(0f, TestPanel.ScrollOf(panel).scrollOffset.y, 0.5f, "hub-drag: vùng cuộn không giành cú kéo");
        }
```

- [ ] **Step 2: Chạy test, xác nhận đỏ** — lỗi biên dịch `Node.Slider`.

- [ ] **Step 3: `SliderWidget` + lối tắt**

`Scripts/Widgets/SliderWidget.cs`:

```csharp
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thanh kéo + số, Block. Kéo chỉ xem trước; `set` khi thả tay — một lần cho cả cú kéo, không mỗi frame. Chạm vào số
    /// để gõ (kéo trên điện thoại khó chính xác). Nhịp Live không đè giá trị lúc đang kéo / đang gõ. Gắn class hub-drag:
    /// kéo-cuộn bằng chuột không giành cú kéo của nó. Chỉ float; giá trị nguyên thì làm tròn trong `set`.
    public sealed class SliderWidget : DebugWidget
    {
        private readonly Func<float> get;
        private readonly Action<float> set;
        private readonly float min;
        private readonly float max;
        private Slider slider;
        private Button number;
        private TextField field;
        private bool dragging;
        private float committed;

        public SliderWidget(Func<float> get, Action<float> set, float min, float max)
        {
            this.get = get;
            this.set = set;
            this.min = min;
            this.max = max;
        }

        public override WidgetLayout Layout => WidgetLayout.Block;

        public override VisualElement Create()
        {
            var root = new VisualElement();
            root.AddToClassList("widget-slider");

            slider = new Slider(min, max);
            slider.AddToClassList("widget-slider__slider");
            slider.AddToClassList("hub-drag");
            slider.RegisterValueChangedCallback(e => number.text = ProgressWidget.Number(e.newValue));
            slider.RegisterCallback<PointerDownEvent>(_ => dragging = true, TrickleDown.TrickleDown);
            // Dragger của Slider giữ pointer: PointerUp chỉ tới đúng drag container, tổ tiên không thấy. Capture-out thì
            // nổi lên — đủ cho lúc mất pointer giữa chừng (vuốt back của Android).
            slider.Q(className: BaseSlider<float>.dragContainerUssClassName).RegisterCallback<PointerUpEvent>(_ => Commit());
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => Commit());
            root.Add(slider);

            number = Ui.NewButton("Number", "widget-slider__number", Edit);
            root.Add(number);

            field = new TextField { name = "Edit" };
            field.AddToClassList("widget-slider__field");
            field.keyboardType = TouchScreenKeyboardType.DecimalPad;
            field.Show(false);
            Ui.OnSubmit(field, Submit);
            root.Add(field);
            return root;
        }

        public override void Update()
        {
            if (dragging || field.Shown()) return;
            committed = get();
            slider.SetValueWithoutNotify(committed);
            number.text = ProgressWidget.Number(committed);
        }

        private void Commit()
        {
            if (!dragging) return;
            dragging = false;
            if (Mathf.Approximately(slider.value, committed)) return;
            committed = slider.value;
            set(committed);
        }

        private void Edit()
        {
            number.Show(false);
            field.Show(true);
            field.SetValueWithoutNotify(ProgressWidget.Number(committed));
            field.Focus();
        }

        /// Ui.OnSubmit chốt cả Enter lẫn rời ô: lần sau thấy ô đã ẩn thì bỏ.
        private void Submit(string text)
        {
            if (!field.Shown()) return;
            field.Show(false);
            number.Show(true);
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return;
            value = Mathf.Clamp(value, min, max);
            slider.SetValueWithoutNotify(value);
            number.text = ProgressWidget.Number(value);
            if (Mathf.Approximately(value, committed)) return;
            committed = value;
            set(value);
        }
    }
}
```

`Scripts/Model/Node.Widgets.cs`, thêm:

```csharp
        /// Bậc 1: thanh kéo trong [min, max]; `set` khi thả tay, chạm số để gõ.
        public static WidgetNode Slider(string label, Func<float> get, Action<float> set, float min, float max,
            string description = null) =>
            Widget(label, () => new SliderWidget(get, set, min, max), description);
```

- [ ] **Step 4: `MouseDragScroll` bỏ qua `hub-drag`**

`Scripts/Panel/MouseDragScroll.cs`, trong `OnDown` thay dòng kiểm `TextField`:

```csharp
            if (e.target is VisualElement hit && (hit.GetFirstOfType<TextField>() != null || OwnsDrag(hit))) return;
```

và thêm hàm (sau `OnDown`):

```csharp
        /// Phần tử tự kéo (slider, biểu đồ kéo ngang) gắn class hub-drag: cú bấm trong đó không thành kéo-cuộn (spec ⑥ §5).
        private static bool OwnsDrag(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.ClassListContains("hub-drag")) return true;
            return false;
        }
```

Comment `/// Chạm/bút để ScrollView tự lo. …` của `OnDown` thêm: "Phần tử hub-drag cũng vậy: kéo là việc của nó."

- [ ] **Step 5: USS** — sau khối `widget-bars`:

```css
.widget-slider { flex-direction: row; align-items: center; min-height: 96px; }
.hub .widget-slider__slider { flex-grow: 1; margin: 0; }
.hub .widget-slider__slider .unity-base-slider__tracker {
    height: 12px; margin-top: -6px; border-width: 0; border-radius: 6px; background-color: var(--hub-input);
}
.hub .widget-slider__slider .unity-base-slider__dragger {
    width: 56px; height: 56px; margin-top: -28px; border-width: 0; border-radius: 28px; background-color: var(--hub-accent);
}
.hub .widget-slider__number {
    width: 160px; margin: 0 0 0 20px; border-width: 0; border-radius: 16px;
    font-size: var(--hub-font-detail); color: var(--hub-text-label); background-color: var(--hub-input);
}
.hub .widget-slider__field { width: 160px; height: 96px; margin: 0 0 0 20px; }
```

- [ ] **Step 6: Chạy test, xác nhận xanh** — 486/486. Nếu `DraggingTheSlider_…` xanh ngay ở Step 2 sau khi chỉ thêm `SliderWidget` (chưa sửa `MouseDragScroll`) thì test không chứng minh gì: thử tạm bỏ dòng `slider.AddToClassList("hub-drag")`, test phải đỏ; trả lại.

- [ ] **Step 7: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Widgets/SliderWidget.cs Scripts/Widgets/SliderWidget.cs.meta Scripts/Model/Node.Widgets.cs Scripts/Panel/MouseDragScroll.cs UI/DebugHub.uss Tests/Editor/WidgetCatalogTests.cs
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): Node.Slider; hub-drag cho phần tử tự kéo" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: Tài liệu và kiểm trong Play mode

**Files:**
- Modify: `README.md` (bảng "Row suy từ node" ~:88-102; mục mới `## Mở rộng UI` ngay trước `## Panel`), `CHANGELOG.md` (mục "Chưa phát hành", `### Thêm`)

**Interfaces:**
- Consumes: mọi API của Task 1–5.

- [ ] **Step 1: README — bảng row**

Trong bảng "Row suy từ node", thêm ngay sau dòng `ValueNode | có Options (Node.Choice) …`:

```markdown
| `ValueNode` | kiểu khai báo đã `DebugHub.Register<T>` | widget đã đăng ký (vẫn có `…`) |
```

thêm cuối bảng (trước dòng `TextNode`):

```markdown
| `WidgetNode` | | row widget (`Node.Status/Progress/Bars/Slider/Custom/Widget`, `DebugHub.AddWidget`) |
```

và sau đoạn dưới bảng thêm câu: "Row `Color` (bậc 0) có ô màu cạnh giá trị / ô nhập."

- [ ] **Step 2: README — mục "Mở rộng UI"**

Chèn trước `## Panel`:

````markdown
## Mở rộng UI

Chọn bậc thấp nhất đủ dùng. Bậc nào cũng ra một row cùng khung, cùng theme: hub vẽ nhãn và mô tả, widget lấp phần nội dung (`Inline` bên phải nhãn, `Block` dải rộng dưới nhãn).

**Bậc 0 — không viết gì.** `bool` → công tắc, `enum` → trang chọn, `Color` → ô màu.

**Bậc 1 — widget dựng sẵn**, trong `AddFolder` / `Node.Section` như node khác:

```csharp
Node.Status("Remote", () => ready ? Status.Good("đã nhận") : Status.Warn("chưa có"))
Node.Progress("Khay", () => (used, capacity))
Node.Bars("Cỡ quả", () => sizeCounts)            // IReadOnlyList<(string label, float value)>, tối đa 12 hàng
Node.Slider("Tốc độ", () => speed, v => speed = v, 0f, 3f)   // set khi thả tay; chạm số để gõ
```

Đặt thẳng trong cây Commands: `DebugHub.AddWidget(this, "remote.status", "…", () => new StatusWidget(() => …))`.

**Bậc 2 — đăng ký theo kiểu** (lúc khởi động, toàn cục, đè được): mọi `AddValue` / `Node.Value` khai đúng kiểu đó hiện bằng widget này.

```csharp
DebugHub.Register<LevelPreset>(node => new LevelPresetWidget(node));
```

**Bậc 3 — tự dựng.** Một chỗ: `Node.Custom("Preview", create: () => new Image(), update: e => ((Image)e).image = tex, block: true)`. Dùng lại: lớp con `DebugWidget`:

```csharp
public sealed class HeatmapWidget : DebugWidget
{
    public override WidgetLayout Layout => WidgetLayout.Block;
    public override VisualElement Create() { … }   // dựng khung một lần
    public override void Update() { … }            // đọc dữ liệu, sửa phần đã dựng — mỗi nhịp Live và lúc mở trang
    public override void Release() { … }           // rời trang: gỡ sự kiện, giải phóng texture
}
```

Luật:
- Qua các nhịp Live (0.25 s) hub giữ nguyên instance và element, chỉ gọi `Update`; rời trang / đóng hub là `Release`, quay lại là `Create` lại. Đừng dọn dẹp trong `DetachFromPanelEvent` (bắn mỗi nhịp). Cần nhanh hơn 4 lần/giây thì tự `element.schedule.Execute(…).Every(ms)`.
- `Create` hay `Update` ném exception: row đó thành dòng lỗi, log một lần, các row khác không sao.
- Phần tử tự kéo (slider, biểu đồ kéo ngang) gắn class `hub-drag` để kéo-cuộn bằng chuột không giành nó.
- Style: widget nằm trong `.hub` nên dùng thẳng biến `--hub-*`; class của widget dựng sẵn (`.widget-status--warn .widget-status__dot`, `.widget-progress__fill`, `.widget-bars__bar`…) ghi đè được qua **Theme Override**. Widget của project để class trong USS Theme Override của project. Không đặt `absolute` ra ngoài phần của mình.
- Gỡ theo owner như mọi node: owner huỷ → node mất → row mất → `Release`.
````

- [ ] **Step 3: CHANGELOG**

Trong `## Chưa phát hành …` → `### Thêm`, thêm:

```markdown
- Mở rộng UI bằng widget (spec ⑥): `DebugWidget` (Create / Update / Release, `Inline` / `Block`), giữ nguyên instance qua các nhịp trang Live. Dựng sẵn `Node.Status`, `Node.Progress`, `Node.Bars`, `Node.Slider`; tự dựng `Node.Custom`, `Node.Widget`; `DebugHub.AddWidget`; `DebugHub.Register<T>` thay row mặc định theo kiểu. Row `Color` có ô màu. Class `hub-drag` cho phần tử tự kéo.
```

- [ ] **Step 4: Kiểm trong Play mode (controller làm)**

Điều kiện: `editor_status` stopped, `list_open_scenes` có `Root.unity` không dirty. `editor_play`; chờ `Hlight.Debug.Hub.DebugHub.Panel` khác null và scene `Home` (eval: `UnityEngine.SceneManagement.SceneManager.GetActiveScene().name`); đặt `UnityEngine.Application.runInBackground = true` (trả lại `false` khi xong).

Script `Temp/debughub/widgets-play.cs` (eval không nhận `using`, viết tên đầy đủ; truy cập `internal` qua reflection như các script kiểm cuộn 2026-10-08): mở trang Live gồm `Node.Status` (đổi mức mỗi lần gọi), `Node.Progress`, `Node.Bars` (15 mục), `Node.Slider`, `Node.Custom` block, 30 row nút; gửi sự kiện **không gán target** vào `rootVisualElement` (đường dispatcher thật: hit test + capture):
1. bấm–kéo dọc trên dragger của slider 300 px → `scrollOffset.y` không đổi, `set` gọi một lần khi thả;
2. kéo dọc trên row `Bars` 300 px → trang cuộn 300 (Bars không có `hub-drag`);
3. chờ 2 s (Live chạy thật) → `Status` đổi class theo dữ liệu, cùng element (không Create lại);
4. `capture_game_view` một ảnh trang widget, xem bằng mắt: chấm màu, thanh, cột, slider nằm gọn trong row, nhãn không bị đè.
Console không lỗi. Xong: trả hub về Commands + `Close`, `editor_stop`, xoá `Temp/debughub/*`.

- [ ] **Step 5: Commit**

```bash
git -C Packages/com.hlight.debug-hub add README.md CHANGELOG.md
git -C Packages/com.hlight.debug-hub commit -m "docs(debug-hub/uitk): README mục Mở rộng UI, CHANGELOG widget" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
