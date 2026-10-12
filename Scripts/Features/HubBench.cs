using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Bộ đo so bản uGUI với bản UI Toolkit (spec ⑤ §3). Chỉ đi qua API của DebugHubPanel nên chạy y nguyên trên cả hai
    /// nhánh; chỉ hằng UI khác. "Main Thread" và "GC Allocated In Frame" chỉ có ở Editor và Development Build.
    /// ponytail: chỉ sống ở nhánh thử — chọn xong bản nào thì gỡ cả file.
    internal static class HubBench
    {
        internal const string UI = "UITK";

        private const int BASE_FRAMES = 60;
        private const int WARMUP_FRAMES = 10;
        private const int MEASURE_FRAMES = 120;
        private const int LOG_FRAMES = 240;
        private const double MB = 1024d * 1024d;

        internal readonly struct Stats
        {
            public readonly double Median;
            public readonly double P95;
            public readonly int Count;

            public Stats(double median, double p95, int count)
            {
                Median = median;
                P95 = p95;
                Count = count;
            }
        }

        internal static void Register(MonoBehaviour owner)
        {
            // Số "Main Thread"/GC chỉ có ở Editor và Development Build; bản store không có gì để đo, cũng không được lộ lệnh.
            if (!UnityEngine.Debug.isDebugBuild) return;
            DebugHub.Add<int>(owner, "hub.bench.rows", "Đo: làm mới một trang n row mỗi frame.",
                n => owner.StartCoroutine(Rows(n)), "n");
            DebugHub.Add(owner, "hub.bench.log", "Đo: cuộn trang Log đầy 4 MB từ đầu tới cuối.",
                () => owner.StartCoroutine(Log()));
            DebugHub.Add(owner, "hub.bench.memory", "Đo: RAM và texture lúc hub đóng / trang gốc / trang Log.",
                () => owner.StartCoroutine(Memory()));
        }

        /// Trang n row trộn đều năm loại hay gặp nhất. Hàng text dài để có wrap — chỗ uGUI phải đo hai lượt.
        internal static void MixedRows(DebugHubPanel panel, int n)
        {
            for (var i = 0; i < n; i++)
            {
                switch (i % 5)
                {
                    case 0: panel.AddButton($"Lệnh {i}", () => { }, "Mô tả một dòng."); break;
                    case 1: panel.AddNavigation($"Thư mục {i}", new DebugPage("Trống", _ => { }), detail: "12"); break;
                    case 2: panel.AddToggle($"Công tắc {i}", i % 2 == 0, _ => { }); break;
                    case 3: panel.AddField($"Số {i}", typeof(int), i.ToString(CultureInfo.InvariantCulture), _ => { }); break;
                    default:
                        panel.AddText($"Đoạn {i}: chữ đủ dài để xuống dòng trên màn hình điện thoại, như một mục của trang Trợ giúp.");
                        break;
                }
            }
        }

        internal static Stats Summarize(List<double> samples)
        {
            if (samples.Count == 0) return new Stats(double.NaN, double.NaN, 0);
            var sorted = new List<double>(samples);
            sorted.Sort();
            return new Stats(NearestRank(sorted, 0.5), NearestRank(sorted, 0.95), sorted.Count);
        }

        /// Nearest-rank: luôn là một mẫu có thật, không nội suy — 120 mẫu thì p95 là mẫu thứ 114.
        private static double NearestRank(List<double> sorted, double p) =>
            sorted[Mathf.Clamp((int)Math.Ceiling(p * sorted.Count) - 1, 0, sorted.Count - 1)];

        private static IEnumerator Rows(int n)
        {
            var panel = DebugHub.Panel;
            panel.Close();
            using var sampler = new Sampler();
            for (var i = 0; i < BASE_FRAMES; i++)
            {
                yield return null;
                sampler.Sample();
            }
            var baseline = sampler.Take();

            panel.ShowFromRoot(new DebugPage($"Bench {n}", page => MixedRows(page, n), searchable: false));
            for (var i = 0; i < WARMUP_FRAMES + MEASURE_FRAMES; i++)
            {
                if (!panel.IsOpen)
                {
                    Cancel(panel, $"rows={n}");
                    yield break;
                }
                panel.Refresh();
                yield return null;
                // Recorder trả frame vừa xong — chính frame có Refresh ở trên.
                if (i >= WARMUP_FRAMES) sampler.Sample();
            }
            var measured = sampler.Take();
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Close();
            Report(panel, $"rows={n} {Format("base", baseline)} {Format("refresh", measured)}");
        }

        private static IEnumerator Log()
        {
            var panel = DebugHub.Panel;
            // Lệnh bấm từ panel mặc định đóng panel ngay sau khi chạy xong: mở trang log trước nhịp đó là bị đóng theo
            // (rows/memory cũng nhường một frame như vậy).
            panel.Close();
            yield return null;
            LogRecorder.Start();
            // Ring đầy = bắt đầu bỏ log cũ. Chặn số vòng: Budget bị chỉnh bất thường thì vẫn dừng.
            for (var i = 0; LogRecorder.Dropped == 0 && i < 200_000; i++)
            {
                var type = (i % 10) switch { 0 => LogType.Error, 1 or 2 => LogType.Warning, _ => LogType.Log };
                LogRecorder.Receive($"[Bench] log {i}: spawn ItemPiece #{i} vào khay, combo {i % 7}",
                    "Harvest.Bench:Fill () (at Assets/Bench.cs:1)", type);
            }

            using var sampler = new Sampler();
            panel.ShowFromRoot(LogPage.Build());
            for (var i = 0; i < WARMUP_FRAMES; i++)
            {
                panel.BenchScroll(0f);
                yield return null;
            }
            sampler.Take();
            for (var i = 0; i < LOG_FRAMES; i++)
            {
                if (!panel.IsOpen)
                {
                    Cancel(panel, "log");
                    yield break;
                }
                panel.BenchScroll(i / (LOG_FRAMES - 1f));
                yield return null;
                sampler.Sample();
            }
            var measured = sampler.Take();
            var rows = LogModel.Shared.RowCount;
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Close();
            Report(panel, $"{Format("log", measured)} rows={rows}");
        }

        private static IEnumerator Memory()
        {
            var panel = DebugHub.Panel;
            using var used = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            using var texture = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            panel.Close();
            yield return Settle();
            var closed = Snapshot(used, texture);
            panel.ShowFromRoot(CommandsPage.Root());
            yield return Settle();
            if (!panel.IsOpen)
            {
                Cancel(panel, "memory");
                yield break;
            }
            var root = Snapshot(used, texture);
            panel.Push(LogPage.Build());
            yield return Settle();
            if (!panel.IsOpen)
            {
                Cancel(panel, "memory");
                yield break;
            }
            var log = Snapshot(used, texture);
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Close();
            Report(panel, $"memory closed={closed} root={root} log={log}");
        }

        /// Bị đóng giữa chừng: trả stack về gốc Commands rồi mới báo. Để trang của bộ đo nằm lại làm gốc thì lần mở hub
        /// sau kẹt ở đó — trang gốc không có nút lùi.
        internal static void Cancel(DebugHubPanel panel, string what)
        {
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Close();
            Report(panel, $"{what} huỷ");
        }

        private static IEnumerator Settle()
        {
            GC.Collect();
            for (var i = 0; i < 3; i++) yield return null;
        }

        private static string Snapshot(ProfilerRecorder used, ProfilerRecorder texture) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.0}/{1:0.0}MB", used.CurrentValue / MB, texture.CurrentValue / MB);

        private static string Format(string name, (Stats ms, Stats kb) result) => result.ms.Count == 0
            ? $"{name}=không có counter (cần Development Build)"
            : string.Format(CultureInfo.InvariantCulture, "{0}={1:0.00}/{2:0.00}ms gc={3:0.0}/{4:0.0}KB n={5}",
                name, result.ms.Median, result.ms.P95, result.kb.Median, result.kb.P95, result.ms.Count);

        private static void Report(DebugHubPanel panel, string line)
        {
            var text = $"[hub.bench] ui={UI} {line}";
            UnityEngine.Debug.Log(text);
            panel.ShowResult(text, false);
        }

        private sealed class Sampler : IDisposable
        {
            private ProfilerRecorder main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            private ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15);
            private readonly List<double> ms = new();
            private readonly List<double> kb = new();

            internal void Sample()
            {
                if (main.Valid) ms.Add(main.LastValue / 1e6);
                if (gc.Valid) kb.Add(gc.LastValue / 1024d);
            }

            internal (Stats ms, Stats kb) Take()
            {
                var result = (Summarize(ms), Summarize(kb));
                ms.Clear();
                kb.Clear();
                return result;
            }

            public void Dispose()
            {
                main.Dispose();
                gc.Dispose();
            }
        }
    }
}
