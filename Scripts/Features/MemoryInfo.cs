using System;
using System.Collections;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hlight.Debug.Hub
{
    /// Bộ nhớ của tiến trình cho `mem.used` (đọc được, ghim ra dock là số sống), nhóm "Bộ nhớ" của Thông tin máy, và hai lệnh dọn:
    /// `mem.gc`, `mem.unload`.
    ///
    /// "Hệ thống" = bộ nhớ hệ điều hành tính cho app (ProfilerRecorder `System Used Memory`, có cả ở bản release) — con số mà máy
    /// dựa vào để giết app khi thiếu RAM. "Unity" = bộ nhớ Unity cấp phát, "GC" = heap managed đang dùng / đã giữ.
    internal static class MemoryInfo
    {
        private const long MB = 1024 * 1024;

        private static ProfilerRecorder system;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Stop();

        /// Recorder chạy từ lần đọc đầu (máy chưa mở hub không có). Dừng khi thoát app / reload domain (recorder là native).
        private static void EnsureRecorder()
        {
            if (system.Valid) return;
            system = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            Application.quitting -= Stop;
            Application.quitting += Stop;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Stop;
#endif
        }

        private static void Stop()
        {
            if (system.Valid) system.Dispose();
            system = default;
        }

        /// Bộ nhớ hệ thống tính cho app (byte); 0 khi nền tảng không báo (recorder chưa có số ở frame đầu, vài nền tảng).
        internal static long SystemUsed
        {
            get
            {
                EnsureRecorder();
                return system.Valid ? system.CurrentValue : 0;
            }
        }

        internal static long UnityAllocated => Profiler.GetTotalAllocatedMemoryLong();
        internal static long UnityReserved => Profiler.GetTotalReservedMemoryLong();
        internal static long GcUsed => Profiler.GetMonoUsedSizeLong();
        internal static long GcHeap => Profiler.GetMonoHeapSizeLong();

        /// Dòng ngắn cho `mem.used` / chip dock: `812 MB · GC 140 MB` (thiếu số hệ thống thì lấy số Unity cấp phát).
        internal static string Summary()
        {
            var used = SystemUsed;
            var head = used > 0 ? Megabytes(used) : $"Unity {Megabytes(UnityAllocated)}";
            return $"{head} · GC {Megabytes(GcUsed)}";
        }

        /// Nhóm "Bộ nhớ" của Thông tin máy.
        internal static DeviceInfo.Group Group() => new("Bộ nhớ", new[]
        {
            new DeviceInfo.Item("Hệ thống (app)", SystemUsed > 0 ? Megabytes(SystemUsed) : "không rõ"),
            new DeviceInfo.Item("Unity cấp phát / giữ", $"{Megabytes(UnityAllocated)} / {Megabytes(UnityReserved)}"),
            new DeviceInfo.Item("GC dùng / heap", $"{Megabytes(GcUsed)} / {Megabytes(GcHeap)}"),
            new DeviceInfo.Item("Số lần GC", GC.CollectionCount(0).ToString(CultureInfo.InvariantCulture)),
        });

        /// GC.Collect đầy đủ, báo GC dùng trước → sau. Đồng bộ: khựng một chút là đúng việc của lệnh.
        internal static string Collect()
        {
            var before = GcUsed;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var after = GcUsed;
            return $"GC: {Megabytes(before)} → {Megabytes(after)} ({Delta(after - before)})";
        }

        /// Resources.UnloadUnusedAssets rồi báo Unity cấp phát trước → sau khi xong (lệnh trả ngay, kết quả vào log).
        internal static IEnumerator Unload(Action<string> done)
        {
            var before = UnityAllocated;
            yield return Resources.UnloadUnusedAssets();
            var after = UnityAllocated;
            done($"Giải phóng asset: Unity {Megabytes(before)} → {Megabytes(after)} ({Delta(after - before)})");
        }

        internal static string Megabytes(long bytes) =>
            (bytes / (double)MB).ToString(bytes >= 100 * MB ? "0" : "0.#", CultureInfo.InvariantCulture) + " MB";

        private static string Delta(long bytes) => (bytes <= 0 ? "−" : "+") + Megabytes(Math.Abs(bytes));
    }
}
