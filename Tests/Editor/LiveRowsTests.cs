using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// P4 (uitk-mainline): trang Live gồm **mọi loại row** của bản bus-go (tiêu đề mục / nhóm / Nâng cao, Gần đây, ghim + tay nắm, ghim
    /// chết, hàng chip bộ ghim, công tắc, stepper −/+ có chip đặt sẵn, ô nhập + ô màu, nút chọn, ô đối số + ▶, ô đọc, widget Inline /
    /// Block, lên cò…) vá tại chỗ ở mỗi nhịp: không row, không element nào được tạo hay gỡ (D3, plan mục 7.5). Và luật bỏ nhịp của trang
    /// Live là hợp hai luật: bus-go (row lên cò, đang giữ −/+) với UI Toolkit (đang gõ ô, đang giữ pointer trong nội dung) — mỗi điều kiện
    /// một test.
    ///
    /// <see cref="Bench"/> cũng là bộ đo GC trong Play mode (plan 7.5: ≤ 2 KB mỗi nhịp): kịch bản 7.4 gọi <see cref="Bench.Measure"/> qua
    /// reflection trên panel thật của hub.
    public class LiveRowsTests
    {
        public enum Mood { Calm, Happy, Angry }

        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private Bench bench;
        private float now;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            now = 100f;
            DebugHubPanel.Clock = () => now;
            panel = TestPanel.Build();
            bench = new Bench();
        }

        [TearDown]
        public void TearDown()
        {
            bench.Dispose();
            DebugHubPanel.Clock = () => Time.unscaledTime;
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        /// Trang Live 20+ row đủ loại, đổi dữ liệu của mọi row giữa các nhịp: mỗi nhịp là một lượt vá (PatchCount, Builds tăng một),
        /// cùng row, cùng cây element (không tạo / gỡ gì), chữ theo dữ liệu mới.
        [Test]
        public void LivePage_EveryRowKind_PatchesInPlace_WithoutCreatingOrRemovingElements()
        {
            panel.ShowFromRoot(bench.Page());
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel).ToArray();
            Assert.GreaterOrEqual(rows.Length, 20, "trang Live 20 row");
            var kinds = new HashSet<string>(rows.Select(row => row.kind));
            CollectionAssert.IsSubsetOf(Bench.Kinds, kinds, "đủ loại row: " + string.Join(", ", kinds));
            Assert.IsTrue(rows.Any(row => row.Pin != null), "có ghim");
            Assert.IsTrue(rows.Any(row => row.grip != null), "có tay nắm");
            Assert.IsTrue(rows.Any(row => row.swatch != null), "có ô màu");
            Assert.IsTrue(rows.Any(row => row.Chips != null && row.kind != "chiprow"), "có chip đặt sẵn dưới nhãn");
            Assert.IsTrue(rows.Any(row => row.Indent == 2), "có row trong khối Nâng cao của nhóm");

            var content = TestPanel.ScrollOf(panel).contentContainer;
            var before = new HashSet<VisualElement>(content.Query<VisualElement>().ToList());
            var patches = panel.PatchCount;
            var builds = panel.Builds;
            for (var i = 0; i < 3; i++)
            {
                bench.Advance();
                now += 1f;
                Assert.IsTrue(panel.TickLive(now), $"nhịp {i} làm mới");
            }

            Assert.AreEqual(patches + 3, panel.PatchCount, "mọi nhịp là lượt vá");
            Assert.AreEqual(builds + 3, panel.Builds, "Builds đếm cả lượt vá");
            CollectionAssert.AreEqual(rows, TestPanel.Rows(panel), "cùng row");
            var after = new HashSet<VisualElement>(content.Query<VisualElement>().ToList());
            Assert.IsTrue(before.SetEquals(after),
                $"không tạo / gỡ element: +{after.Except(before).Count()} −{before.Except(after).Count()}");

            StringAssert.Contains("t3", rows.First(row => row.kind == "value").detail.text, "ô đọc theo dữ liệu mới");
            Assert.AreEqual("13", rows.First(row => row.kind == "stepper").Inline.Shown, "stepper theo dữ liệu mới");
            Assert.AreEqual("v3", rows.First(row => row.kind == "input").input.value, "ô nhập không focus theo dữ liệu mới");
            Assert.AreEqual("đếm 3", TestPanel.Plain(
                rows.First(row => row.kind == "widget").Q<Label>(className: "widget-status__text").text), "widget Inline");
            Assert.AreEqual("3 / 10",
                rows.First(row => row.kind == "widget-block").Q<Label>(className: "widget-progress__text").text, "widget Block");
        }

        /// Luật bus-go: một row đang lên cò (`.Confirms()` bấm lần đầu) thì nhịp Live bỏ qua — dựng lại là mất cò.
        [Test]
        public void LiveTick_Skips_WhileARowIsArmed()
        {
            panel.ShowFromRoot(bench.Page());
            var wipe = TestPanel.Rows(panel).First(row => row.kind == "action" && row.label.text.StartsWith("Wipe"));
            TestPanel.Click(wipe.button);
            Assert.AreSame(wipe, panel.ArmedRow);

            now += 1f;
            Assert.IsTrue(panel.LiveRefreshPaused);
            Assert.IsFalse(panel.TickLive(now), "đang lên cò");
            Assert.AreSame(wipe, panel.ArmedRow, "cò còn nguyên");

            now += Arming.SECONDS + 1f;
            panel.TickTimers();
            Assert.IsNull(panel.ArmedRow);
            Assert.IsTrue(panel.TickLive(now), "hết cò: nhịp chạy lại");
        }

        /// Luật bus-go: đang giữ −/+ (lặp bước) thì nhịp Live bỏ qua — dựng lại nhả nút.
        [Test]
        public void LiveTick_Skips_WhileAStepperIsHeld()
        {
            panel.ShowFromRoot(bench.Page());
            var inline = TestPanel.Rows(panel).First(row => row.kind == "stepper").Inline;
            inline.BeginHold(1, false, now);

            now += 1f;
            Assert.IsFalse(panel.TickLive(now), "đang giữ +");
            Assert.IsTrue(inline.Holding);

            inline.EndHold();
            now += 1f;
            Assert.IsTrue(panel.TickLive(now));
        }

        /// Luật UI Toolkit: đang gõ trong một ô của nội dung thì nhịp Live bỏ qua; nút có focus (sau khi bấm) thì không.
        [Test]
        public void LiveTick_Skips_WhileTypingInAField()
        {
            panel.ShowFromRoot(bench.Page());
            TestPanel.Layout(panel);
            var rows = TestPanel.Rows(panel);
            rows.First(row => row.kind == "button").button.Focus();
            now += 1f;
            Assert.IsTrue(panel.TickLive(now), "nút có focus không phải đang gõ");

            TestPanel.Rows(panel).First(row => row.kind == "input").input.Focus();
            now += 1f;
            Assert.IsFalse(panel.TickLive(now), "đang gõ");

            TestPanel.Rows(panel).First(row => row.kind == "input").input.Blur();
            now += 1f;
            Assert.IsTrue(panel.TickLive(now));
        }

        /// Luật UI Toolkit: đang giữ pointer trên một element của nội dung (nút đang nhấn, slider đang kéo) thì nhịp Live bỏ qua.
        [Test]
        public void LiveTick_Skips_WhileAPointerIsHeldInTheContent()
        {
            panel.ShowFromRoot(bench.Page());
            TestPanel.Layout(panel);
            var button = TestPanel.Rows(panel).First(row => row.kind == "button").button;

            TestPanel.Mouse(button, EventType.MouseDown, button.worldBound.center);
            now += 1f;
            Assert.IsFalse(panel.TickLive(now), "đang nhấn");

            TestPanel.Mouse(button, EventType.MouseUp, button.worldBound.center);
            now += 1f;
            Assert.IsTrue(panel.TickLive(now));
        }

        /// Trang Live đủ loại row, dữ liệu đổi mỗi nhịp. Dùng cho test ở trên và cho bộ đo GC trong Play mode (Measure).
        internal sealed class Bench : IDisposable
        {
            internal const string ADVANCED = "lrow#advanced";
            internal const string GROUP = "lrow.group";

            /// Loại row (DebugHubRow.kind) trang phải có.
            internal static readonly string[] Kinds =
            {
                "section", "advanced", "recent", "deadpin", "chiprow", "text", "button", "action", "nav", "choice", "value", "toggle",
                "input", "stepper", "segments", "args", "widget", "widget-block",
            };

            private static readonly string[] ManyOptions = { "a", "b", "c", "d", "e", "f" };
            private static readonly string[] PinSets = { "Của tôi", "Bộ 1" };

            private readonly List<DebugNode> nodes = new();
            private readonly Dictionary<string, DebugRegistry.Entry> entries = new();
            private readonly DebugPage target = new("Đích", _ => { });
            private readonly Dictionary<string, string[]> tickTexts = new();
            private PinTarget deadTarget;

            private int tick;
            private bool on;
            private int level = 10;
            private string name = "v0";
            private Mood mood;
            private Color color = Color.red;

            internal Bench()
            {
                Track(DebugHub.Add(null, "lrow.Run", "chạy", () => { }));
                Track(DebugHub.Add(null, "lrow.Wipe", "xoá", () => { }).Confirms().Stays());
                Track(DebugHub.AddValue(null, "lrow.On", "công tắc", () => on, v => on = v));
                Track(DebugHub.AddValue(null, "lrow.Level", "số", () => level, v => level = v).Range(0, 100).Step(1)
                    .Preset(5, "5").Preset(50, "50"));
                Track(DebugHub.AddValue(null, "lrow.Name", "chữ", () => name, v => name = v));
                Track(DebugHub.AddValue(null, "lrow.Mood", "enum", () => mood, v => mood = v));
                Track(DebugHub.AddValue(null, "lrow.Color", "màu", () => color, v => color = v));
                Track(DebugHub.Add<int>(null, "lrow.Goto", "đối số", _ => { }, "level"));
                Track(DebugHub.AddValue<string>(null, "lrow.Read", "chỉ đọc", () => TickText("t"), null));
                Track(DebugHub.AddWidget(null, "lrow.Status", "widget Inline", () => new StatusWidget(() => Status.Good(TickText("đếm ")))));
                Track(DebugHub.AddWidget(null, "lrow.Progress", "widget Block", () => new ProgressWidget(() => (tick, 10f))));
                foreach (var entry in DebugRegistry.All)
                    if (entry.Path.StartsWith("lrow.", StringComparison.Ordinal)) entries[entry.Path.Substring(5)] = entry;
                deadTarget = PinTarget.Dead(new Pins.Pin("lrow.Gone", string.Empty));
                OpenGroup.Open(GROUP);
                CollapsedSections.Set(ADVANCED, true);
            }

            private void Track(DebugNode node) => nodes.Add(node);

            /// Chữ theo nhịp, mỗi giá trị dựng một lần. Bộ đo gọi <see cref="Prewarm"/> trước khi đếm: nhịp đo GC không tính chuỗi của
            /// chính dữ liệu demo (dựng lười ở đây thì mỗi nhịp mới là một chuỗi mới cho mỗi tiền tố — dữ liệu của game, không phải hub).
            private string TickText(string prefix)
            {
                if (!tickTexts.TryGetValue(prefix, out var texts)) tickTexts[prefix] = texts = new string[4096];
                var index = tick % texts.Length;
                return texts[index] ??= prefix + tick;
            }

            /// Dựng sẵn chữ của <paramref name="ticks"/> nhịp tới cho mọi tiền tố trang đã dùng (gọi sau vài nhịp khởi động).
            internal void Prewarm(int ticks)
            {
                foreach (var pair in tickTexts)
                {
                    var texts = pair.Value;
                    for (var t = tick; t <= tick + ticks; t++) texts[t % texts.Length] ??= pair.Key + t;
                }
            }

            internal DebugPage Page() => new("Live", Build, live: true);

            /// Một nhịp dữ liệu: mọi row đổi chữ / trạng thái.
            internal void Advance()
            {
                tick++;
                on = !on;
                level++;
                name = TickText("v");
                mood = (Mood)(tick % 3);
                color = tick % 2 == 0 ? Color.red : Color.blue;
            }

            private void Render(DebugHubPanel page, string path) => CommandsPage.Render(page, entries[path], entries[path].Node.Label);

            /// Từng loại row (tên, hàm dựng một row): trang Live gồm hết, bộ đo Profile dựng riêng từng loại để tìm chỗ cấp phát.
            private List<(string Name, Action<DebugHubPanel> Build)> parts;

            private List<(string Name, Action<DebugHubPanel> Build)> Parts() => parts ??= new()
            {
                ("text", page => page.AddText(TickText("đếm "))),
                ("button", page => page.AddButton("Nút", () => { }, TickText("mô tả "))),
                ("action", page => Render(page, "Run")),
                ("action.confirm", page => Render(page, "Wipe")),
                ("nav", page => page.AddNavigation("Thư mục", target, null, TickText(""))),
                ("choice", page => page.AddChoice("Chọn", ManyOptions, ManyOptions[tick % ManyOptions.Length], _ => { })),
                ("value", page => Render(page, "Read")),
                ("toggle", page => Render(page, "On")),
                ("stepper+presets", page => Render(page, "Level")),
                ("input", page => Render(page, "Name")),
                ("segments", page => Render(page, "Mood")),
                ("input+swatch", page => Render(page, "Color")),
                ("args", page => Render(page, "Goto")),
                ("widget", page => Render(page, "Status")),
                ("widget-block", page => Render(page, "Progress")),
                ("recent", page => page.AddRecent("Goto 7", () => { }, "lrow")),
                ("chiprow", page => page.AddChipRow(PinSets, 0, _ => { })),
                ("pinned+grip", page =>
                {
                    Render(page, "Run");
                    page.AttachPinOrder(0);
                }),
                ("deadpin", page =>
                {
                    page.AddDeadPin("Gone", () => { });
                    page.AttachPin(deadTarget);
                    page.AttachPinOrder(1);
                }),
                ("section", page => page.AddSection(GROUP, "Nhóm", 12, group: true, summary: TickText("Lv "))),
                ("advanced", page => page.AddAdvanced(ADVANCED, 1)),
            };

            private void Build(DebugHubPanel page)
            {
                if (page.AddSection(CommandsPage.PINS_SECTION, "Đã ghim", 2))
                {
                    page.AddChipRow(PinSets, 0, _ => { });
                    page.WithoutGrid(() =>
                    {
                        Render(page, "Run");
                        page.AttachPinOrder(0);
                        page.AddDeadPin("Gone", () => { });
                        page.AttachPin(deadTarget);
                        page.AttachPinOrder(1);
                    });
                }
                if (page.AddSection(CommandsPage.RECENT_SECTION, "Gần đây", 1))
                    page.AddRecent("Goto 7", () => { }, "lrow");
                if (page.AddSection(GROUP, "Nhóm", 12, group: true, summary: TickText("Lv ")))
                {
                    page.Indented(() =>
                    {
                        foreach (var (name, build) in Parts())
                            if (name != "recent" && name != "chiprow" && name != "pinned+grip" && name != "deadpin" &&
                                name != "section" && name != "advanced" && name != "action") build(page);
                        if (page.AddAdvanced(ADVANCED, 1)) page.Indented(() => page.AddButton("Sâu", () => { }));
                    });
                }
            }

            /// Giờ giả của bộ đo, tăng mãi qua các lần đo (nhịp Live so với giờ của lượt trước).
            private float clock = 1000f;

            /// Byte GC trung bình mỗi nhịp Live trên <paramref name="panel"/> (trang của bench đã hiện): <paramref name="ticks"/> nhịp,
            /// mỗi nhịp đổi dữ liệu rồi TickLive. Chạy trong Play mode (plan 7.5); trả kèm số lượt vá để chắc là đường vá. Đếm bằng bộ đếm
            /// "GC Allocated In Frame" của Unity (byte cấp phát trên main thread, đọc sống giữa frame) — Mono của Unity không có
            /// GetAllocatedBytesForCurrentThread (luôn 0), GC.GetTotalMemory lẫn rác của thread khác.
            internal (long bytesPerTick, int patches) Measure(DebugHubPanel panel, int ticks)
            {
                var saved = DebugHubPanel.Clock;
                DebugHubPanel.Clock = () => clock;
                using var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                try
                {
                    // Khởi động: chuỗi dựng sẵn, cache của panel.
                    Tick(panel, 8);
                    Prewarm(ticks);
                    var patches = panel.PatchCount;
                    var start = recorder.CurrentValue;
                    Tick(panel, ticks);
                    var bytes = recorder.CurrentValue - start;
                    return (bytes / Math.Max(1, ticks), panel.PatchCount - patches);
                }
                finally { DebugHubPanel.Clock = saved; }
            }

            /// Byte mỗi nhịp của từng loại row (trang Live chỉ có <paramref name="copies"/> row loại đó) và của trang rỗng. Một dòng mỗi
            /// loại: `tên: byte/nhịp/row (lượt vá)`.
            internal string Profile(DebugHubPanel panel, int ticks, int copies = 5)
            {
                var lines = new List<string>();
                var (empty, _) = Show(panel, new DebugPage("Rỗng", _ => { }, live: true), ticks);
                lines.Add($"rỗng: {empty} B/nhịp");
                foreach (var (name, build) in Parts())
                {
                    var page = new DebugPage(name, p =>
                    {
                        for (var i = 0; i < copies; i++) build(p);
                    }, live: true);
                    var (bytes, patches) = Show(panel, page, ticks);
                    lines.Add($"{name}: {(bytes - empty) / copies} B/row ({patches}/{ticks} vá)");
                }
                return string.Join(" | ", lines);
            }

            private (long, int) Show(DebugHubPanel panel, DebugPage page, int ticks)
            {
                panel.ShowFromRoot(page);
                return Measure(panel, ticks);
            }

            private void Tick(DebugHubPanel panel, int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    Advance();
                    clock += 1f;
                    panel.TickLive(clock);
                }
            }

            public void Dispose()
            {
                foreach (var node in nodes) DebugHub.Remove(node);
                nodes.Clear();
            }
        }
    }
}
