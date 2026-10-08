# Vá row tại chỗ (spec ⑦) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Refresh()` (nhịp Live 4 lần/giây và vài chỗ khác) vá row hiện có tại chỗ thay vì xoá sạch rồi dựng lại; cấu trúc đổi thì quay về dựng lại toàn bộ như cũ.

**Architecture:** Mọi `Add*` của `DebugHubPanel` đi qua `Acquire(kind, cssKind, key, out fresh)`: đang vá thì trả row cũ ở con trỏ nếu cùng `kind` + `key`, không thì đánh dấu lệch; row chỉ tạo element và đăng ký sự kiện một lần, sự kiện gọi qua field của row (`onClick`, `onToggle`, `onMore`, trạng thái ô nhập) nên lượt vá chỉ gán lại. `Refresh` thử `TryPatch()` trước, lệch / ném / trang Log → `Rebuild()`.

**Tech Stack:** Unity 6000.3, UI Toolkit runtime, NUnit EditMode qua `unity cmd`.

**Spec:** `Packages/com.hlight.debug-hub/Documentation~/specs/2026-10-08-live-patch-design.md` — đọc cùng plan này.

## Global Constraints

- Chỉ sửa trong `Packages/com.hlight.debug-hub` (repo git riêng, nhánh `uitk`). Không sửa file của project. File tạm ở `Temp/debughub/` của project.
- Commit trên `uitk` (user đã đồng ý). Không push, không đụng `main`. Message tiếng Việt kiểu `feat(debug-hub/uitk): …`; trailer `Co-Authored-By:` ghi model đã viết commit.
- Trước mỗi task: `git -C Packages/com.hlight.debug-hub status -sb` — đúng `uitk`, cây sạch.
- **Trước `recompile` và trước `run_tests`**: `unity cmd --project-path . editor_status` phải có `"playMode":"stopped"`; không thì dừng hỏi user.
- File `.cs` mới: commit `.meta` Unity sinh.
- Trong `namespace Hlight.Debug.Hub` viết `UnityEngine.Debug.Log…`. Comment tiếng Việt `///` nói *vì sao*; đơn giản hoá có chủ đích ghi `ponytail:`.
- Không đổi API public (`Add*` giữ chữ ký, `NodeRenderer` không đổi). `DebugHubRow` chỉ thêm field `internal`.
- Chữ là dữ liệu của game qua `LogText.Escape` như hiện nay.
- Baseline: 510 test EditMode xanh ở `ca94369`. Game view của Editor phải là 1080×2280 khi chạy test (ở 2048×2732 có 3 test layout cũ đỏ vì làm tròn — không phải lỗi của task).

## Lệnh dùng chung

Chạy từ root project `C:\Assets\UnityProjects\ig-harvest-jam`.

```bash
unity cmd --project-path . editor_status
unity cmd --project-path . recompile
unity cmd --project-path . recompile_status
unity cmd --project-path . --timeout 400 run_tests --mode EditMode --filter_type assembly --filter Hlight.Debug.Hub.Tests --json > Temp/debughub/tests.json
python -c "import json;d=json.load(open('Temp/debughub/tests.json',encoding='utf-8'))['data']['result'];print(d['Summary']);[print(r['FullName'],'\n ',r['Message']) for r in d['Results'] if r['Status']!='Passed']"
```

## File

| File | Trách nhiệm |
|---|---|
| `Scripts/Panel/DebugHubPanel.Patch.cs` (mới) | trạng thái lượt vá, `Acquire`, `Settle`, `TryPatch`, `PatchCount` |
| `Scripts/Panel/DebugHubPanel.cs` | `Refresh` thử vá trước; `Rebuild` tách `ApplyHeader` + `BuildContent` |
| `Scripts/Panel/DebugHubPanel.Rows.cs` | mọi `Add*` / `Attach*` theo khuôn `Acquire` + "điền" |
| `Scripts/Panel/DebugHubPanel.Widgets.cs` | row widget theo khuôn `Acquire`, không tháo element ra gắn lại |
| `Scripts/Panel/DebugHubRow.cs` | field `internal` cho khoá + hành động hiện tại |
| `Tests/Editor/LivePatchTests.cs` (mới) | test của spec ⑦ §5 |

---

### Task 0 (controller): đo baseline

Trước Task 1, ở `ca94369`: Play mode, trang `hub.demo.widgets` mở bằng đường chạy thật (folder + `NodeRenderer.RunInspect`), driver từng frame 120 frame đứng yên: trung vị ms frame có nhịp dựng lại / frame thường, GC KB mỗi nhịp (số 2026-10-08: 12.0 / 9.3 ms, 30.6 KB). Chạy `hub.bench.rows 55` và `hub.bench.rows 170` từ hub (Commands › hub › bench) trong Editor, ghi dòng `[hub.bench]`. Ghi vào ledger.

### Task 1: Lõi vá + row bấm được và row chữ

**Files:**
- Create: `Scripts/Panel/DebugHubPanel.Patch.cs`, `Tests/Editor/LivePatchTests.cs`
- Modify: `Scripts/Panel/DebugHubRow.cs`, `Scripts/Panel/DebugHubPanel.cs` (`Refresh`, `Rebuild`), `Scripts/Panel/DebugHubPanel.Rows.cs` (`Clear`, `ShowBar`, `Spawn`, `Clickable`, `Column`, `Detail`, `AddButton`, `AddAction`, `AddPrimary`, `AddError`, `AddNavigation`, `AddChoice`, `AddCopyRow`, `AddText`, `AttachTrailingAction`, `AttachActions`, `AttachSwatch`)

**Interfaces:**
- Produces: `private DebugHubRow Acquire(string kind, string cssKind, string key, out bool fresh)`; `private void Settle(DebugHubRow row)`; `private bool TryPatch()`; field `patching`, `patchFailed`, `patchCursor`, `footerSet`, `lastRow`; `internal int PatchCount`; `private void ApplyHeader(DebugPage page)`, `private void BuildContent(DebugPage page)`; `private static void Column(VisualElement parent, DebugHubRow row)` (2 tham số, nhãn gán sau); `DebugHubRow` field `internal`: `kind`, `key`, `fresh`, `onClick`, `onToggle`, `onMore`, `field` (`DebugHubRow.FieldState`), `swatch`, `widgetContent`, `detailCompact`, `moreSeen`, `swatchSeen`.

- [ ] **Step 1: Test (đỏ)**

`Tests/Editor/LivePatchTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Spec ⑦: Refresh vá row tại chỗ khi cấu trúc trang không đổi, dựng lại toàn bộ khi đổi.
    public class LivePatchTests
    {
        private DebugHubPanel panel;

        [SetUp]
        public void SetUp() => panel = TestPanel.Build();

        [TearDown]
        public void TearDown() => TestPanel.Destroy(panel);

        private static DebugPage Page(Action<DebugHubPanel> build) => new("p", build, live: true);

        [Test]
        public void SameStructure_KeepsEveryRow_AndUpdatesTheirText()
        {
            var n = 1;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddText($"đếm {n}");
                p.AddButton("Nút", () => { }, $"mô tả {n}");
                p.AddNavigation("Thư mục", new DebugPage("x", _ => { }), null, n.ToString());
                p.AddCopyRow("Giá trị", $"v{n}");
            }));
            var before = TestPanel.Rows(panel).ToArray();

            n = 2;
            panel.Refresh();

            var after = TestPanel.Rows(panel);
            Assert.AreEqual(before.Length, after.Count);
            for (var i = 0; i < before.Length; i++) Assert.AreSame(before[i], after[i], $"row {i} phải là row cũ");
            StringAssert.Contains("đếm 2", after[0].label.text);
            StringAssert.Contains("mô tả 2", after[1].label.text);
            Assert.AreEqual("2", after[2].detail.text);
            StringAssert.Contains("v2", after[3].detail.text);
            Assert.AreEqual(1, panel.PatchCount);
        }

        [Test]
        public void PatchedRows_RunTheNewestCallbacks()
        {
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddButton("Nút", () => log.Add("nút " + mine));
                p.AddAction("Chạy", () => log.Add("chạy " + mine));
                p.AddCopyRow("Copy", "giá trị " + mine);
                p.AddChoice("Chọn", new[] { "a", "b" }, mine == 1 ? "a" : "b", value => log.Add($"chọn {value} {mine}"));
            }));

            pass = 2;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount, "nhãn gốc không đổi: vá được dù giá trị trong nhãn của row chọn đổi");

            var rows = TestPanel.Rows(panel);
            TestPanel.Click(rows[0].button);
            TestPanel.Click(rows[1].button);
            CollectionAssert.AreEqual(new[] { "nút 2", "chạy 2" }, log);

            var saved = GUIUtility.systemCopyBuffer;
            try
            {
                TestPanel.Click(rows[2].button);
                Assert.AreEqual("giá trị 2", GUIUtility.systemCopyBuffer);
            }
            finally { GUIUtility.systemCopyBuffer = saved; }

            StringAssert.Contains("b", rows[3].label.text);
            TestPanel.Click(rows[3].button);
            Assert.AreEqual(2, panel.StackDepth, "mở trang chọn của lượt mới");
            TestPanel.ClickRowContaining(panel, "a");
            CollectionAssert.Contains(log, "chọn a 2");
        }

        [Test]
        public void StructureChange_FallsBackToAFullRebuild()
        {
            var count = 2;
            var tail = true;
            var copy = false;
            panel.ShowFromRoot(Page(p =>
            {
                for (var i = 0; i < count; i++) p.AddButton($"Nút {i}", () => { });
                if (!tail) return;
                if (copy) p.AddCopyRow("X", "1");
                else p.AddButton("X", () => { });
            }));

            count = 3;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2", "X" }, TestPanel.LabelsOf(panel));

            tail = false;
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "Nút 0", "Nút 1", "Nút 2" }, TestPanel.LabelsOf(panel), "trang ngắn lại");

            tail = true;
            copy = true;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.Rows(panel)[3].detail, "đổi loại row cùng nhãn: dựng lại ra row copy");
            Assert.AreEqual(0, panel.PatchCount);
        }

        [Test]
        public void PageStopsShowingTheBar_FooterHides()
        {
            var bar = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (bar) p.ShowBar("‹", null, "Chạy", () => { }, "›", null);
            }));
            var footer = (DebugHubBar)TestPanel.Field(panel, "footer");
            Assert.IsTrue(footer.Root.Shown());

            bar = false;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.IsFalse(footer.Root.Shown());
        }

        [Test]
        public void PageThrowsWhilePatching_ShowsTheErrorRow_LoggedOnce()
        {
            var boom = false;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (boom) throw new InvalidOperationException("patch boom");
            }));

            boom = true;
            LogAssert.Expect(LogType.Exception, new Regex("patch boom"));
            for (var i = 0; i < 3; i++) panel.Refresh();

            StringAssert.Contains("patch boom", TestPanel.LabelsOf(panel).Last());
        }
    }
}
```

- [ ] **Step 2: Chạy, xác nhận đỏ** — lỗi biên dịch `PatchCount` (chưa có).

- [ ] **Step 3: `DebugHubRow` thêm field**

`Scripts/Panel/DebugHubRow.cs`: thêm `using System;` và, sau field `column`:

```csharp
        // Vá tại chỗ (spec ⑦): khoá để lượt vá nhận ra row cũ, và hành động hiện tại — element gọi qua các field này nên
        // lượt vá chỉ gán lại, không đăng ký lại sự kiện.
        internal string kind;
        internal string key;

        /// Vừa tạo trong lượt này (dựng mới, hoặc row tạm của lượt vá đã lệch): chưa có phần gắn thêm nào để so.
        internal bool fresh;

        internal Action onClick;
        internal Action<bool> onToggle;
        internal Action onMore;
        internal FieldState field;

        /// Ô màu (AttachSwatch) và ô chứa widget (AddWidget) — chỉ có ở row tương ứng.
        internal VisualElement swatch;
        internal VisualElement widgetContent;

        /// Chữ phụ ngắn cùng dòng (true) hay dài dưới nhãn: đổi kiểu là cấu trúc đổi.
        internal bool detailCompact;

        /// Lượt vá có gắn lại `…` / ô màu cho row này không — có ở lượt trước mà lượt này không gắn là cấu trúc đổi.
        internal bool moreSeen;
        internal bool swatchSeen;

        /// Trạng thái ô nhập: giá trị đang chốt (khỏi chốt trùng), kiểu, callback mới nhất.
        internal sealed class FieldState
        {
            public string label;
            public Type type;
            public string current;
            public bool allowVars;
            public bool liveCheck;
            public Action<string> onChanged;
            public Action<string> onSubmit;
        }
```

- [ ] **Step 4: `DebugHubPanel.Patch.cs`**

```csharp
using System;

namespace Hlight.Debug.Hub
{
    /// Vá trang đang hiện tại chỗ (spec ⑦): Refresh chạy lại hàm dựng, mỗi Add* lấy lại row ở con trỏ nếu cùng kind + key
    /// thay vì dựng mới — nhịp Live không tạo, không gỡ element nào. Lệch ở đâu là quay về dựng lại toàn bộ như cũ.
    public partial class DebugHubPanel
    {
        private bool patching;
        private bool patchFailed;
        private int patchCursor;
        private bool footerSet;

        /// Row Add* vừa lấy (dựng mới hoặc vá): Attach* gắn vào nó. Khi vá thì không phải row cuối của danh sách.
        private DebugHubRow lastRow;

        /// Số lượt vá được của panel này. Test và bộ đo đọc.
        internal int PatchCount { get; private set; }

        /// Một chỗ cho cả dựng mới lẫn vá: dựng → Spawn row mới; vá → row ở con trỏ nếu cùng kind + key. Lệch thì đánh dấu
        /// hỏng và trả row tạm (không gắn vào cây) để code của trang chạy tiếp mà không lỗi; Refresh sẽ dựng lại toàn bộ.
        private DebugHubRow Acquire(string kind, string cssKind, string key, out bool fresh)
        {
            Settle(lastRow);
            if (patching && !patchFailed && patchCursor < spawnedRows.Count)
            {
                var existing = spawnedRows[patchCursor];
                if (existing.kind == kind && existing.key == key)
                {
                    patchCursor++;
                    existing.fresh = false;
                    existing.moreSeen = false;
                    existing.swatchSeen = false;
                    fresh = false;
                    return lastRow = existing;
                }
            }
            if (patching) patchFailed = true;
            var row = patching ? new DebugHubRow(cssKind) : Spawn(cssKind);
            row.kind = kind;
            row.key = key;
            row.fresh = true;
            fresh = true;
            return lastRow = row;
        }

        /// Row vừa đi qua còn phần gắn thêm (`…`, ô màu) mà lượt này không gắn nữa: cấu trúc đã đổi.
        private void Settle(DebugHubRow row)
        {
            if (!patching || row == null || row.fresh) return;
            if ((row.more != null && !row.moreSeen) || (row.swatch != null && !row.swatchSeen)) patchFailed = true;
        }

        /// Vá được thì không row nào bị gỡ — khỏi khôi phục vị trí cuộn. Trang Log, lệch, hay trang ném → false: Refresh dựng
        /// lại toàn bộ (lo cả dòng lỗi và log một lần). Không cần biết row đang hiện là của trang nào: lượt vá chạy lại hàm
        /// dựng của trang trên cùng và gán lại mọi chữ, mọi callback — cùng cấu trúc thì kết quả như dựng lại.
        private bool TryPatch()
        {
            var page = stack.Peek().Page;
            if (page.IsLog || logView.IsOpen) return false;
            refreshLater = false;
            BeginWidgets();
            ApplyHeader(page);
            patching = true;
            patchFailed = false;
            patchCursor = 0;
            footerSet = false;
            lastRow = null;
            try
            {
                BuildContent(page);
                Settle(lastRow);
                if (patchCursor != spawnedRows.Count) patchFailed = true;
            }
            catch (Exception)
            {
                patchFailed = true;
            }
            finally
            {
                patching = false;
                lastRow = null;
            }
            if (patchFailed) return false;
            if (!footerSet) FooterShown = false;
            lastBuildError = null;
            EndWidgets();
            PatchCount++;
            return true;
        }
    }
}
```

- [ ] **Step 5: `DebugHubPanel.cs` — `Refresh`, `Rebuild`, `ApplyHeader`, `BuildContent`**

`Refresh`: ngay sau `if (stack.Count == 0 || !IsOpen) return;` thêm:

```csharp
            if (TryPatch()) return;
```

`Rebuild`: thay phần từ `var page = stack.Peek().Page;` tới hết hàm bằng:

```csharp
            var page = stack.Peek().Page;
            ApplyHeader(page);

            // Chỗ duy nhất mọi trang đi qua, nên cũng là chỗ duy nhất bắt lỗi: folder của game ném (chưa load
            // level, service chưa có) thì trang hiện một dòng lỗi, không dừng giữa chừng.
            try
            {
                BuildContent(page);
                lastBuildError = null;
            }
            catch (Exception exception)
            {
                var message = exception.Unwrap().Message;
                // Trang Live dựng lại 4 lần/giây: cùng một lỗi chỉ log một lần.
                if (message != lastBuildError) UnityEngine.Debug.LogException(exception);
                lastBuildError = message;
                AddError("Trang này bị lỗi", message);
            }

            // Sau cả lỗi trang: widget của row đã dựng vẫn cần Update, row đã mất vẫn cần Release.
            EndWidgets();
        }

        /// Tiêu đề, nút công cụ, badge, subtitle, chiều cao window — chỉ gán giá trị, dùng chung cho dựng lại và vá.
        private void ApplyHeader(DebugPage page)
        {
            var searching = page.Searchable && stack.Peek().SearchOpen;
            searchRow.Show(searching);
            searchInput.SetValueWithoutNotify(query);
            searchInput.textEdition.placeholder = page.ShowTools ? "Tìm tất cả lệnh…" : $"Tìm trong {page.Title}…";
            searchButton.EnableInClassList("hub-tool--on", searching);
            title.text = page.Title;
            backButton.Show(stack.Count > 1);
            searchButton.Show(page.Searchable);
            advancedButton.Show(page.ShowTools);
            helpButton.Show(page.ShowTools);
            logButton.Show(page.ShowTools);
            moreButton.Show(page.More != null);
            var unseen = LogRecorder.ErrorCount - LogModel.Shared.Seen[(int)LogGroup.Error];
            logBadge.Show(unseen > 0);
            if (unseen > 0) logBadge.text = LogText.Badge(unseen);
            ShowSubtitle(page.Subtitle);
            // Trang log và trang có footer ghim đáy cao tối đa cố định: co theo nội dung thì nhảy mỗi lần có log mới /
            // mỗi lần Trước-Sau. Còn lại window cao theo nội dung, chặn bởi max-height.
            window.style.height = page.FixedHeight
                ? new StyleLength(Length.Percent(maxScreenHeight * 100f))
                : new StyleLength(StyleKeyword.Auto);
        }

        private void BuildContent(DebugPage page)
        {
            // Trang nhập liệu/xác nhận không bị thay bằng kết quả command search.
            if (string.IsNullOrEmpty(query) || !page.Searchable) page.Build?.Invoke(this);
            else if (page.Search != null) page.Search(this, query);
        }
```

- [ ] **Step 6: `DebugHubPanel.Rows.cs` — row bấm được, row chữ, và rào cho phần chưa theo khuôn**

- `Clear()`: thêm `lastRow = null;` sau `spawnedRows.Clear();`. Sửa comment `ponytail:` của `Clear` thành: "ponytail: không pool — dựng lại toàn bộ tạo element mới; nhịp Live thì vá tại chỗ (spec ⑦), dựng lại chỉ khi cấu trúc đổi."
- `ShowBar`: thêm `footerSet = true;` đầu hàm.
- `Spawn`: builder chưa theo khuôn mà gọi giữa lượt vá thì đánh dấu lệch, không chen row vào cây:

```csharp
        private DebugHubRow Spawn(string kind)
        {
            var row = new DebugHubRow(kind);
            // ponytail: rào tạm tới Task 2 — builder chưa theo khuôn Acquire mà chạy giữa lượt vá thì dựng mới là chen row
            // vào cây: đánh dấu lệch, trả row tạm.
            if (patching)
            {
                patchFailed = true;
                return row;
            }
            scroll.Add(row);
            spawnedRows.Add(row);
            return row;
        }
```

- Thay `AddButton`, `AddNavigation`, `AddAction`, `AddPrimary`, `AddError`, `AddText`, `AddCopyRow`, `AddChoice` (giữ nguyên comment `///` của từng hàm), `Clickable`, `Column` (thêm bản 2 tham số, giữ bản 4 tham số cho `AddToggle`/`AddWidget` tới Task 2), `Detail`:

```csharp
        internal void AddButton(string label, Action onClick, string description = null) =>
            Clickable("button", null, label, label, description, onClick, out _);

        internal void AddNavigation(string label, DebugPage page, string description = null, string detail = null) =>
            Navigation("nav", label, label, page, description, detail);

        /// Khoá là nhãn gốc, chữ hiện có thể chứa giá trị (row chọn): giá trị đổi mà vẫn vá được.
        private void Navigation(string kind, string key, string text, DebugPage page, string description, string detail)
        {
            var row = Clickable(kind, "nav", key, text, description, () => Push(page), out var fresh);
            // Không có mô tả thì nhãn vốn là một dòng: để nó wrap là tên dài vỡ giữa từ (`AllIn1SpriteShaderAss` /
            // `embly`) và row cao gấp ba. Cắt bằng `…` đọc được hơn hẳn.
            row.label.EnableInClassList("row__label--single", string.IsNullOrEmpty(description));
            var hasDetail = !string.IsNullOrEmpty(detail);
            if (fresh)
            {
                if (hasDetail) Detail(row, detail, detail.Length <= 4);
                row.button.Add(Ui.NewLabel("row__chevron", "›"));
                return;
            }
            // Có/không chữ phụ, hay chữ phụ đổi chỗ (ngắn cùng dòng ↔ dài dưới nhãn): cấu trúc đổi, dựng lại.
            if ((row.detail != null) != hasDetail || (hasDetail && row.detailCompact != detail.Length <= 4)) patchFailed = true;
            else if (hasDetail) row.detail.text = detail;
        }

        internal void AddAction(string label, Action onClick, string description = null) =>
            Clickable("action", null, label, label, description, onClick, out _).label.AddToClassList("row__label--accent");

        internal void AddPrimary(string label, Action onClick) =>
            Clickable("primary", "primary", label, label, null, onClick, out _);

        internal void AddError(string label, string message) =>
            Clickable("error", null, label, $"<color={Palette.BAD}>{LogText.Escape(label)}</color>", LogText.Escape(message),
                null, out _);

        internal Label AddText(string content)
        {
            // Khoá theo vị trí: nội dung của dòng chữ thường chính là dữ liệu (bảng, trạng thái), cho vào khoá là nhịp nào
            // cũng lệch.
            var row = Acquire("text", "text", null, out var fresh);
            if (fresh)
            {
                row.label = Ui.NewLabel("row__label");
                row.Add(row.label);
            }
            row.label.text = content;
            // Bảng (NodeRenderer.RenderText) đặt NoWrap sau khi lấy Label: trả về mặc định trước, row vá lại không giữ kiểu cũ.
            row.label.style.whiteSpace = StyleKeyword.Null;
            row.Show(!string.IsNullOrEmpty(content));
            return row.label;
        }

        internal void AddCopyRow(string label, string value, string description = null)
        {
            var row = Clickable("copy", null, label, label, description, () =>
            {
                GUIUtility.systemCopyBuffer = value;
                ShowResult($"đã copy {label}", false);
            }, out var fresh);
            if (fresh) Detail(row, LogText.Escape(value), false);
            else row.detail.text = LogText.Escape(value);
        }

        internal void AddChoice(string label, IReadOnlyList<string> options, string current, Action<string> onChanged,
            string description = null)
        {
            Navigation("choice", label, $"{label}:  <b>{LogText.Escape(current)}</b>", new DebugPage(label, page =>
            {
                var any = false;
                foreach (var option in options)
                {
                    // Phần tử null trong danh sách lấy từ API: không có gì để hiện, cũng không có gì để chọn.
                    if (option == null) continue;
                    any = true;
                    var picked = option;
                    if (picked == current)
                    {
                        page.AddAction(LogText.Escape(picked), page.Pop);
                        continue;
                    }
                    page.AddButton(LogText.Escape(picked), () =>
                    {
                        // Pop sau onChanged (ParamsPage phải StoreArgs trước khi dựng lại), nhưng chỉ khi onChanged không
                        // mở trang mới: node có Confirms() push trang xác nhận, Pop mù là gỡ luôn trang đó.
                        var depth = stack.Count;
                        onChanged?.Invoke(picked);
                        if (stack.Count == depth) page.Pop();
                    });
                }
                if (!any) page.AddText("Chưa có lựa chọn nào.");
            }), description, null);
        }

        /// Row bấm được: nút chính chiếm hết bề ngang (cột chữ, chữ phụ ngắn, chevron); cột `…` gắn sau nếu cần. Nút gọi
        /// qua row.onClick để lượt vá chỉ cần gán hành động mới.
        private DebugHubRow Clickable(string kind, string cssKind, string key, string text, string description, Action onClick,
            out bool fresh)
        {
            var row = Acquire(kind, cssKind, key, out fresh);
            if (fresh)
            {
                row.button = Ui.NewButton("Main", "row__main", () => row.onClick?.Invoke());
                Column(row.button, row);
                row.Add(row.button);
            }
            row.label.text = Describe(text, description);
            row.onClick = onClick;
            return row;
        }

        /// Cột chữ: nhãn (chữ gán sau, ở phần "điền"), chữ phụ dài nằm dưới.
        private static void Column(VisualElement parent, DebugHubRow row)
        {
            row.column = new VisualElement();
            row.column.AddToClassList("row__text");
            row.label = Ui.NewLabel("row__label");
            row.column.Add(row.label);
            parent.Add(row.column);
        }

        /// ponytail: bản cũ cho AddToggle / AddWidget tới khi chúng theo khuôn Acquire (Task 2 gỡ).
        private static void Column(VisualElement parent, DebugHubRow row, string label, string description)
        {
            Column(parent, row);
            row.label.text = Describe(label, description);
        }
```

Thân trang chọn trong `AddChoice` là nguyên văn đoạn hiện có — chỉ lời gọi bọc ngoài đổi từ `AddNavigation(...)` sang `Navigation("choice", label, …)`.

`Detail`: thêm `row.detailCompact = compact;` ở đầu hàm.

- `AttachTrailingAction`, `AttachActions`, `AttachSwatch`: thêm ngay sau dòng `if (spawnedRows.Count == 0) return;` của mỗi hàm (Task 2 thay bằng bản vá tại chỗ):

```csharp
            // ponytail: chưa vá tại chỗ (Task 2) — gặp giữa lượt vá thì dựng lại.
            if (patching)
            {
                patchFailed = true;
                return;
            }
```

- [ ] **Step 7: Chạy test, xác nhận xanh** — 515/515 (510 + 5).

- [ ] **Step 8: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Panel/DebugHubPanel.Patch.cs Scripts/Panel/DebugHubPanel.Patch.cs.meta Scripts/Panel/DebugHubPanel.cs Scripts/Panel/DebugHubPanel.Rows.cs Scripts/Panel/DebugHubRow.cs Tests/Editor/LivePatchTests.cs Tests/Editor/LivePatchTests.cs.meta
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): Refresh vá row tại chỗ — nút, nav, chọn, copy, chữ" -m "Co-Authored-By: <model của bạn> <noreply@anthropic.com>"
```

---

### Task 2: Công tắc, ô nhập, phần gắn thêm, row widget

**Files:**
- Modify: `Scripts/Panel/DebugHubPanel.Rows.cs` (`AddToggle`, `AddField`, `More`, `AttachTrailingAction`, `AttachActions`, `AttachSwatch`, gỡ `Column` 4 tham số và rào `patching` trong `Spawn`), `Scripts/Panel/DebugHubPanel.Widgets.cs` (`AddWidget`, comment `ponytail:` đầu lớp)
- Test: `Tests/Editor/LivePatchTests.cs`

**Interfaces:**
- Consumes (Task 1): `Acquire`, `Settle`, `lastRow`, `patching`, `patchFailed`, `PatchCount`, `Column(VisualElement, DebugHubRow)`, field `DebugHubRow.onToggle/onMore/field/swatch/widgetContent/moreSeen/swatchSeen/fresh`.
- Produces: `private static bool Focused(VisualElement element)`.

- [ ] **Step 1: Test (đỏ)** — thêm vào `LivePatchTests`:

```csharp
        [Test]
        public void Toggle_PatchesTheValueWithoutFiring_AndRunsTheNewCallback()
        {
            var value = false;
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddToggle("Bật", value, on => log.Add($"{on} {mine}"));
            }));
            var row = TestPanel.Rows(panel)[0];

            value = true;
            pass = 2;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(row, TestPanel.Rows(panel)[0]);
            Assert.IsTrue(row.toggle.value);
            Assert.IsEmpty(log, "vá giá trị không bắn onChanged");
            row.toggle.value = false;
            CollectionAssert.AreEqual(new[] { "False 2" }, log);
        }

        [Test]
        public void Field_UnfocusedTakesTheNewValue_FocusedKeepsWhatIsTyped_SubmitRunsTheNewCallback()
        {
            var current = "1";
            var pass = 1;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddField("Số", typeof(int), current, null, value => log.Add($"{value} {mine}"));
            }));
            var input = TestPanel.Rows(panel)[0].input;

            current = "2";
            pass = 2;
            panel.Refresh();
            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(input, TestPanel.Rows(panel)[0].input);
            Assert.AreEqual("2", input.value);

            input.Focus();
            input.SetValueWithoutNotify("77");
            current = "3";
            panel.Refresh();
            Assert.AreEqual("77", input.value, "ô đang gõ không bị đè");

            TestPanel.Submit(input, "9");
            CollectionAssert.AreEqual(new[] { "9 2" }, log);
            input.Blur();
        }

        [Test]
        public void TrailingIcon_FollowsTheNewAction_AndItsSymbolChanges()
        {
            var pass = 1;
            var starred = false;
            var log = new List<string>();
            panel.ShowFromRoot(Page(p =>
            {
                var mine = pass;
                p.AddNavigation("Mục", new DebugPage("x", _ => { }));
                p.AttachTrailingAction(starred ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star, Color.white,
                    () => log.Add("sao " + mine));
            }));
            var row = TestPanel.Rows(panel)[0];
            var icon = row.more.Q<DebugHubIcon>();

            pass = 2;
            starred = true;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(icon, row.more.Q<DebugHubIcon>());
            Assert.AreEqual(DebugHubIcon.Symbol.StarFilled, icon.symbol);
            TestPanel.Click(row.more);
            CollectionAssert.AreEqual(new[] { "sao 2" }, log);
        }

        [Test]
        public void AttachmentAppearsOrDisappears_FallsBackToARebuild()
        {
            var attached = true;
            panel.ShowFromRoot(Page(p =>
            {
                p.AddButton("Nút", () => { });
                if (attached) p.AttachTrailingAction(DebugHubIcon.Symbol.Star, Color.white, () => { });
            }));

            attached = false;
            panel.Refresh();
            Assert.IsNull(TestPanel.Rows(panel)[0].more);

            attached = true;
            panel.Refresh();
            Assert.IsNotNull(TestPanel.Rows(panel)[0].more);
            Assert.AreEqual(0, panel.PatchCount);
        }

        [Test]
        public void ColorRow_AndWidgetRow_StayInPlace()
        {
            var color = Color.red;
            panel.ShowFromRoot(Page(p =>
            {
                NodeRenderer.Render(p, Node.Value("Màu", () => color), (_, _) => { });
                NodeRenderer.Render(p, Node.Status("Máy chủ", () => Status.Good("ok")), (_, _) => { });
            }));
            var rows = TestPanel.Rows(panel).ToArray();
            var swatch = rows[0].Q("Swatch");
            var status = rows[1].Q(className: "widget-status");
            var statusParent = status.parent;

            color = Color.blue;
            panel.Refresh();

            Assert.AreEqual(1, panel.PatchCount);
            Assert.AreSame(rows[0], TestPanel.Rows(panel)[0]);
            Assert.AreSame(rows[1], TestPanel.Rows(panel)[1]);
            Assert.AreSame(swatch, TestPanel.Rows(panel)[0].Q("Swatch"));
            Assert.AreEqual(Color.blue, swatch.style.backgroundColor.value);
            Assert.AreSame(statusParent, status.parent, "element widget không bị tháo ra gắn lại");
        }
```

- [ ] **Step 2: Chạy, xác nhận đỏ** — các test trên: `PatchCount` là 0 (công tắc / ô nhập / `Attach*` / widget còn rào "lệch" của Task 1).

- [ ] **Step 3: `AddToggle`, `AddField` theo khuôn**

`AddToggle` (giữ comment `///` và comment về Clickable hiện có):

```csharp
        internal void AddToggle(string label, bool value, Action<bool> onChanged, string description = null)
        {
            var row = Acquire("toggle", "toggle", label, out var fresh);
            if (fresh)
            {
                Column(row, row);
                row.toggle = new Toggle { name = "Switch" };
                row.toggle.AddToClassList("hub-switch");
                row.knob = new VisualElement { name = "Knob" };
                row.knob.AddToClassList("hub-switch__knob");
                row.toggle.Q(className: Toggle.checkmarkUssClassName).Add(row.knob);
                row.toggle.RegisterValueChangedCallback(e => row.onToggle?.Invoke(e.newValue));
                row.Add(row.toggle);
                // Chạm vào tên cũng gạt, như bản cũ; switch và nút `…` nằm ngoài cột chữ nên tự lo phần của chúng. Clickable
                // chứ không ClickEvent: nó giữ pointer lúc nhấn nên trang Live bỏ nhịp dựng lại tới khi nhả — ClickEvent trần
                // thì nhịp dựng lại giữa nhấn và nhả gỡ row, mất cú gạt.
                row.column.AddManipulator(new Clickable(() => row.toggle.value = !row.toggle.value));
            }
            row.label.text = Describe(label, description);
            row.onToggle = onChanged;
            // Không bắn sự kiện: giá trị đến từ game, không phải người dùng gạt.
            if (row.toggle.value != value) row.toggle.SetValueWithoutNotify(value);
        }
```

`AddField`: giữ nguyên hai nhánh `bool` / `enum` ở đầu; thay phần từ `var row = Spawn("input");` tới hết hàm bằng:

```csharp
            // Cùng nhãn mà đổi kiểu là ô khác (bàn phím, placeholder, cách parse): kiểu nằm trong khoá.
            var row = Acquire("input", "input", label + "\n" + type.AssemblyQualifiedName, out var fresh);
            var field = row.field ??= new DebugHubRow.FieldState();
            if (fresh)
            {
                row.label = Ui.NewLabel("row__label");
                row.Add(row.label);
                var line = new VisualElement();
                line.AddToClassList("row__line");
                row.Add(line);
                var input = row.input = new TextField { name = "Input" };
                input.AddToClassList("row__input");
                line.Add(input);

                var shape = Nullable.GetUnderlyingType(type) ?? type;
                // ponytail: chỉ đổi bàn phím ảo, không lọc ký tự như contentType của TMP — gõ sai thì chữ đỏ và không chốt.
                input.keyboardType = KeyboardFor(shape);
                input.maxLength = shape == typeof(char) ? 1 : -1;
                // Giá trị trước placeholder: class --placeholder (chữ mờ, nhỏ) chỉ được tính lúc gán placeholder, gán giá
                // trị bằng code sau đó không gỡ nó.
                input.SetValueWithoutNotify(current ?? string.Empty);
                input.textEdition.placeholder = DebugValues.ReadableName(shape);

                input.RegisterValueChangedCallback(e =>
                {
                    var state = row.field;
                    // GameObject/Component parse bằng GameObject.Find: tô màu theo từng phím là quét scene theo từng phím.
                    // Kiểu đó chỉ kiểm lúc chốt hoặc lúc bấm Run.
                    if (state.liveCheck)
                        input.EnableInClassList("row__input--invalid",
                            !DebugValues.TryParse(e.newValue, state.type, out _, out _, state.allowVars));
                    state.onChanged?.Invoke(e.newValue);
                });
                // ponytail: không có Esc-huỷ như wasCanceled của TMP — máy không có phím Esc; PC gõ lại là được.
                Ui.OnSubmit(input, value =>
                {
                    var state = row.field;
                    if (state.onSubmit == null || clearing || input.panel == null || value == state.current) return;
                    if (!DebugValues.TryParse(value, state.type, out _, out var error, state.allowVars))
                    {
                        ShowResult($"{state.label}: {error}", true);
                        return;
                    }
                    state.current = value;
                    state.onSubmit(value);
                });
            }

            row.label.text = Describe(label, description);
            field.label = label;
            field.type = type;
            field.allowVars = allowVars;
            field.liveCheck = DebugValues.IsInlineValue(type);
            field.onChanged = onChanged;
            field.onSubmit = onSubmit;
            // Ô đang gõ: không đè chữ, không đổi giá trị đang chốt — lượt vá chỉ đổi callback.
            if (!fresh && (Focused(row.input) || field.current == current)) return;
            field.current = current;
            if (!fresh) row.input.SetValueWithoutNotify(current ?? string.Empty);
            row.input.EnableInClassList("row__input--invalid",
                field.liveCheck && !DebugValues.TryParse(current, type, out _, out _, allowVars));
        }

        private static bool Focused(VisualElement element) =>
            element.focusController?.focusedElement is VisualElement focused &&
            (focused == element || element.Contains(focused));
```

- [ ] **Step 4: `More` và `Attach*` vá tại chỗ** — thay `AttachTrailingAction`, `AttachActions`, `AttachSwatch` (bỏ rào "lệch" của Task 1, giữ comment `///`), `More`:

```csharp
        internal void AttachTrailingAction(DebugHubIcon.Symbol symbol, Color color, Action action)
        {
            var row = lastRow;
            if (row == null) return;
            var more = More(row, action, string.Empty);
            var icon = more.Q<DebugHubIcon>();
            if (icon == null)
            {
                more.Add(new DebugHubIcon(symbol) { color = color });
                return;
            }
            icon.symbol = symbol;
            icon.color = color;
        }

        internal void AttachSwatch(Color color)
        {
            var row = lastRow;
            if (row == null) return;
            row.swatchSeen = true;
            if (row.swatch == null)
            {
                // Row cũ chưa có ô màu mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                row.swatch = new VisualElement { name = "Swatch" };
                row.swatch.AddToClassList("row__swatch");
                if (row.input != null) row.input.parent.Insert(0, row.swatch);
                else row.column.parent.Insert(row.column.parent.IndexOf(row.column), row.swatch);
            }
            row.swatch.style.backgroundColor = color;
        }

        internal void AttachActions(ValueNode node, object current, Action<DebugNode, string[]> run)
        {
            if (lastRow == null) return;
            More(lastRow, () => Push(ActionsPage.For(node, current, run)), "…");
        }

        /// Cột `…` / nút icon ở mép phải: vùng bấm riêng. Row nhập liệu đặt nó cạnh ô nhập. Nút gọi qua row.onMore để lượt
        /// vá chỉ cần gán hành động mới.
        private Button More(DebugHubRow row, Action action, string text)
        {
            row.moreSeen = true;
            if (row.more == null)
            {
                // Row cũ chưa có `…` mà lượt này gắn: cấu trúc đổi.
                if (!row.fresh) patchFailed = true;
                row.more = Ui.NewButton("More", "row__more", () => row.onMore?.Invoke());
                (row.input != null ? row.input.parent : row).Add(row.more);
            }
            row.onMore = action;
            row.more.text = text;
            return row.more;
        }
```

Khi `AddWidget` đã đổi ở Step 5, gỡ hai rào tạm của Task 1: `Column` 4 tham số, và nhánh `if (patching)` trong `Spawn` — giờ chỉ `Acquire` gọi `Spawn`, và chỉ khi không vá.

- [ ] **Step 5: `AddWidget` theo khuôn** — `Scripts/Panel/DebugHubPanel.Widgets.cs`, thay đoạn cuối `AddWidget` (từ `var row = Spawn(...)` tới hết hàm):

```csharp
            var css = slot.Layout == WidgetLayout.Block ? "widget-block" : "widget";
            var row = Acquire(css, css, key, out var fresh);
            if (fresh)
            {
                Column(row, row);
                row.widgetContent = new VisualElement();
                row.widgetContent.AddToClassList("row__widget");
                row.Add(row.widgetContent);
            }
            row.label.text = Describe(label, description);
            // Khe vừa dựng lại (factory đổi) thì element mới: thay vào. Cùng element thì để yên — không tháo ra gắn lại.
            if (slot.Element.parent != row.widgetContent)
            {
                row.widgetContent.Clear();
                row.widgetContent.Add(slot.Element);
            }
```

Comment đầu lớp: thay câu `ponytail: row thường chưa cập nhật tại chỗ (giai đoạn 2) — …` bằng "Nhịp Live vá row tại chỗ (spec ⑦): element widget nằm yên trong row cũ; chỉ khi dựng lại toàn bộ nó mới được gắn vào row mới."

- [ ] **Step 6: Chạy test, xác nhận xanh** — 520/520 (515 + 5). Test cũ của widget (`WidgetTests`) vẫn xanh.

- [ ] **Step 7: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Scripts/Panel/DebugHubPanel.Rows.cs Scripts/Panel/DebugHubPanel.Widgets.cs Tests/Editor/LivePatchTests.cs
git -C Packages/com.hlight.debug-hub commit -m "feat(debug-hub/uitk): vá tại chỗ cả công tắc, ô nhập, nút …, ô màu, row widget" -m "Co-Authored-By: <model của bạn> <noreply@anthropic.com>"
```

---

### Task 3: Đo sau, tài liệu

**Files:**
- Modify: `Documentation~/specs/2026-10-08-live-patch-design.md` (thêm §8 Kết quả đo), `CHANGELOG.md`, `Scripts/Widgets/DebugWidget.cs` (doc vòng đời), `README.md` (mục "Mở rộng UI", luật về nhịp Live)

- [ ] **Step 1 (controller): đo sau** — như Task 0, cùng driver, cùng trang demo, cùng `hub.bench.rows 55/170`. Đạt: frame có nhịp ngang frame thường (chênh ≤ 1 ms), GC mỗi nhịp < ~2 KB. Không đạt thì quay lại Phase 1 của systematic-debugging, không vá mò.

- [ ] **Step 2: Tài liệu**

- Spec ⑦: thêm `## 8. Kết quả đo (2026-10-08)` — bảng trước / sau (ms frame có nhịp, ms frame thường, GC KB mỗi nhịp, `hub.bench.rows 55/170` median/p95/GC).
- `CHANGELOG.md`, mục "Chưa phát hành" › "Thay đổi": `- Trang Live (và Refresh) vá row tại chỗ khi cấu trúc trang không đổi: không tạo / gỡ element mỗi nhịp, ô đang gõ không mất focus, callback theo node mới nhất; cấu trúc đổi thì dựng lại toàn bộ như cũ (spec ⑦).`
- `DebugWidget.cs`, đoạn vòng đời: thay "Qua các nhịp, hub gắn lại đúng element cũ vào row mới — đừng dọn dẹp trong DetachFromPanelEvent: nó bắn mỗi nhịp." bằng "Qua các nhịp, element nằm yên trong row (hub vá row tại chỗ); khi cấu trúc trang đổi, hub dựng lại và gắn element vào row mới — vẫn đừng dọn dẹp trong DetachFromPanelEvent."
- `README.md` "Mở rộng UI" › Luật, bullet về nhịp Live: thêm "Hub vá row tại chỗ mỗi nhịp; chỉ dựng lại khi cấu trúc trang đổi (thêm / bớt / đổi loại row)."

- [ ] **Step 3: Commit**

```bash
git -C Packages/com.hlight.debug-hub add Documentation~/specs/2026-10-08-live-patch-design.md CHANGELOG.md Scripts/Widgets/DebugWidget.cs README.md
git -C Packages/com.hlight.debug-hub commit -m "docs(debug-hub/uitk): spec ⑦ kết quả đo, CHANGELOG, doc vòng đời widget" -m "Co-Authored-By: <model của bạn> <noreply@anthropic.com>"
```
