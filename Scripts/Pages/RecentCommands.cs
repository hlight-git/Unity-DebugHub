using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Vài lệnh vừa chạy (spec ⑧ §3.4) cho mục "Vừa chạy" ở gốc Commands — nút repeat chỉ nhớ một lệnh. Chỉ trong RAM:
    /// đối số của lần trước có thể không còn hợp lệ ở phiên sau (level, object), lưu lại là mời chạy nhầm.
    internal static class RecentCommands
    {
        internal const int CAPACITY = 5;

        /// Số dòng hiện ở gốc Commands: đủ thấy lệnh đang lặp đi lặp lại mà không đẩy cây lệnh xuống dưới màn hình.
        internal const int SHOWN = 3;

        internal readonly struct Run
        {
            public readonly DebugRegistry.Entry Entry;
            public readonly string[] Values;
            public readonly bool Ok;
            public readonly string Message;
            public readonly float At;

            public Run(DebugRegistry.Entry entry, string[] values, bool ok, string message, float at)
            {
                Entry = entry;
                Values = values;
                Ok = ok;
                Message = message;
                At = at;
            }

            public string Line => Values.Length == 0 ? Entry.Path : $"{Entry.Path} {string.Join(" ", Values)}";
        }

        /// Mới nhất ở đầu. Cùng dòng lệnh chạy lại thì dời lên đầu, không thành hai dòng.
        private static readonly List<Run> runs = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear() => runs.Clear();

        internal static void Add(DebugRegistry.Entry entry, string[] values, bool ok, string message)
        {
            var run = new Run(entry, (string[])values.Clone(), ok, message, Time.realtimeSinceStartup);
            runs.RemoveAll(existing => existing.Entry == entry && existing.Line == run.Line);
            runs.Insert(0, run);
            if (runs.Count > CAPACITY) runs.RemoveRange(CAPACITY, runs.Count - CAPACITY);
        }

        /// Lệnh còn đăng ký (owner chưa bị Destroy): node đã rụng thì không mời chạy lại.
        internal static List<Run> Live()
        {
            var live = new List<Run>(SHOWN);
            foreach (var run in runs)
            {
                if (live.Count == SHOWN) break;
                if (run.Entry.Alive && Registered(run.Entry)) live.Add(run);
            }
            return live;
        }

        private static bool Registered(DebugRegistry.Entry entry)
        {
            foreach (var each in DebugRegistry.All)
                if (each == entry) return true;
            return false;
        }

        /// "vừa xong" / "3 phút trước" — đồng hồ thật, không theo Time.timeScale (cheat hay đặt 0).
        internal static string Ago(float at)
        {
            var seconds = Mathf.Max(0f, Time.realtimeSinceStartup - at);
            if (seconds < 60f) return "vừa xong";
            if (seconds < 3600f) return $"{(int)(seconds / 60f)} phút trước";
            return $"{(int)(seconds / 3600f)} giờ trước";
        }

        internal static string Describe(Run run) => run.Ok
            ? Ago(run.At)
            : $"{Ago(run.At)} · <color={Palette.BAD}>{LogText.Escape(First(run.Message))}</color>";

        private static string First(string message)
        {
            if (string.IsNullOrEmpty(message)) return "lỗi";
            var end = message.IndexOf('\n');
            return end < 0 ? message : message.Substring(0, end);
        }
    }
}
