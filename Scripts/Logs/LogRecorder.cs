using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Bộ ghi log (spec ① §4): chạy ngầm từ lúc khởi động, không UI. Ring nằm ở đây chứ không ở UI, nên
    /// trang log mở muộn vẫn đọc được cả phiên — đúng chỗ IngameDebugConsole hỏng.
    ///
    /// Máy không được ghi thì không đăng ký callback: Unity không marshal chuỗi log sang C#, chi phí 0.
    internal static class LogRecorder
    {
        /// ponytail: 4 MB chuỗi, chỉnh khi đo trên máy thật. Thiếu chỗ thì dùng chung instance cho stack giống hệt.
        internal const int DEFAULT_BUDGET = 4 * 1024 * 1024;

        private static readonly object Gate = new();
        private static LogEntry[] ring = new LogEntry[256];
        private static int head;
        private static int count;
        private static long bytes;
        private static long nextSeq = 1;
        private static long dropped;
        /// Log Unity theo loại (chỉ số LogGroup): log native (MIUI, SDK…) phiên nào cũng nhiều, đếm vào thì ô đếm trên entry và
        /// chấm đỏ lúc nào cũng to, hết tác dụng báo.
        private static readonly long[] unityCounts = new long[3];

        /// Log Unity của callback tới trong lúc phần log native cũ (logcat dump) còn đang đọc trên thread nền: giữ lại, xả sau
        /// phần cũ để thứ tự vẫn đúng. null = không giữ.
        private static List<(DateTime Time, LogType Type, string Message, string Stack)> held;

        internal static int Budget { get; set; } = DEFAULT_BUDGET;
        internal static bool Recording { get; private set; }
        internal static DateTime StartedAt { get; private set; }

        internal static long Dropped { get { lock (Gate) return dropped; } }
        internal static long ErrorCount => CountOf(LogGroup.Error);

        internal static long CountOf(LogGroup group) { lock (Gate) return unityCounts[(int)group]; }
        internal static long LastSeq { get { lock (Gate) return nextSeq - 1; } }

        /// Seq của vạch mới nhất do **người dùng** chạy trong hub (<see cref="Mark"/> với user); 0 = chưa có. Nút Log ở header trang sâu
        /// nhảy tới đây: log của lần chạy vừa rồi nằm ngay dưới vạch. Vạch của `DebugHub.Execute` từ code game (automation, vòng lặp)
        /// vẫn vào dòng thời gian nhưng không giành chỗ này — không thì nút Log nhảy tới lệnh người dùng chưa từng bấm.
        internal static long LastMark { get { lock (Gate) return lastMark; } }

        private static long lastMark;

        /// Seq của entry cũ nhất còn giữ; ring rỗng thì là seq kế tiếp.
        internal static long OldestSeq { get { lock (Gate) return count > 0 ? ring[head].Seq : nextSeq; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Boot()
        {
            Reset();
            // DEBUG_HUB_DISABLE: không ghi, không hỏi nguồn cài (JNI / receipt).
            if (HubBuild.Disabled) return;
            // Được ghi log = đã mở khoá hoặc bản nội bộ. Cờ mở khoá là PlayerPrefs của chính app, đọc ngay. Nguồn cài phải hỏi
            // hệ thống nên hỏi sau khung đầu (InstallSource.IsInternalAsync); log trước đó không mất vì lượt đọc logcat / OSLog
            // lấy lại từ lúc tiến trình khởi động.
            // ponytail: PlayerPrefs ở SubsystemRegistration chưa kiểm trên máy thật (spec §11.1);
            // hỏng thì lùi sang AfterAssembliesLoaded.
            if (HubAccess.ReadUnlocked()) Start();
            else StartIfInternal();
        }

        private static async void StartIfInternal()
        {
            try
            {
                if (await InstallSource.IsInternalAsync()) Start();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }

        /// Gọi lại được: mở khoá giữa phiên (DebugHub.Remember) cũng đi qua đây.
        internal static void Start()
        {
            if (HubBuild.Disabled) return;
            lock (Gate)
            {
                if (Recording) return;
                Recording = true;
                StartedAt = DateTime.Now;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            // Phần buffer logcat còn giữ (kể cả log Unity từ trước lúc gắn callback) đọc trên thread nền, không chặn main
            // thread; log Unity của callback giữ lại tới khi phần đó vào ring xong.
            BeginBacklog();
            Logcat.Start(DateTime.Now, EndBacklog);
#elif UNITY_IOS && !UNITY_EDITOR
            OsLog.Start();
#endif
            Application.logMessageReceivedThreaded += Receive;
        }

        /// Test và "Enter Play Mode without domain reload": static sống qua các lần Play.
        internal static void Reset()
        {
            Application.logMessageReceivedThreaded -= Receive;
            lock (Gate)
            {
                Recording = false;
                StartedAt = default;
                ring = new LogEntry[256];
                head = count = 0;
                bytes = 0;
                nextSeq = 1;
                lastMark = 0;
                dropped = 0;
                held = null;
                offsetUntil = 0;
                Array.Clear(unityCounts, 0, unityCounts.Length);
                Budget = DEFAULT_BUDGET;
            }
        }

        /// Đang trong <see cref="Unrecorded"/> trên thread này. Unity gọi logMessageReceivedThreaded ngay trên thread vừa log, trong
        /// chính lời gọi Debug.Log, nên cờ theo thread là đủ.
        [ThreadStatic] private static int unrecorded;

        /// Log ra Console của Unity mà không vào log của hub. Cho lời nhắc dành cho người viết code (RegistryLint, chỉ trong Editor):
        /// ghi vào đây thì ô đếm trên bong bóng và tab Log phiên nào cũng sáng vì chính hub, mất tác dụng báo log mới của game.
        internal static void Unrecorded(Action log)
        {
            unrecorded++;
            try { log(); }
            finally { unrecorded--; }
        }

        /// Callback của Unity, chạy trên thread đã log. Không gọi Unity API ở đây.
        internal static void Receive(string message, string stack, LogType type)
        {
            if (unrecorded > 0) return;
            lock (Gate)
            {
                unityCounts[(int)LogModel.GroupOf(type)]++;
                if (held != null)
                {
                    held.Add((Now(), type, message, stack));
                    return;
                }
                Append(new LogEntry(nextSeq++, Now(), type, message, stack, LogKind.Log, LogSource.Unity));
            }
        }

        /// Bắt đầu giữ log Unity của callback (xem held). Gọi trước khi gắn callback.
        internal static void BeginBacklog()
        {
            lock (Gate) held ??= new List<(DateTime, LogType, string, string)>();
        }

        /// Phần log cũ đã vào ring (hoặc hết giờ chờ): xả log Unity đang giữ theo thứ tự đã nhận, rồi thôi giữ. Gọi lại được.
        internal static void EndBacklog()
        {
            lock (Gate)
            {
                if (held == null) return;
                var pending = held;
                held = null;
                foreach (var (time, type, message, stack) in pending)
                    Append(new LogEntry(nextSeq++, time, type, message, stack, LogKind.Log, LogSource.Unity));
            }
        }

        /// Một log đọc từ logcat (spec ② §2), giữ giờ của logcat. tag null = log Unity lấy lại từ buffer trước khi
        /// callback gắn vào. Chấm đỏ chỉ đếm lỗi Unity: E của OS/SDK có ở mọi phiên, đếm vào thì chấm luôn sáng.
        internal static void ReceiveNative(DateTime time, LogType type, string tag, string message, string stack)
        {
            lock (Gate)
            {
                var source = tag == null ? LogSource.Unity : LogSource.Native;
                var entry = new LogEntry(nextSeq++, time, type, message, stack, LogKind.Log, source, tag);
                if (source == LogSource.Unity) unityCounts[(int)LogModel.GroupOf(type)]++;
                // "Ghi từ …" tính cả phần lấy lại từ buffer.
                if (Recording && time < StartedAt) StartedAt = time;
                Append(entry);
            }
        }

        /// Vạch command trong dòng thời gian. Không ghi thì không đánh dấu: không ai đọc. <paramref name="user"/>: lần chạy do người
        /// dùng bấm trong hub (row, chip ghim, phím, bảng lệnh) — chỉ vạch đó là đích của nút Log (<see cref="LastMark"/>).
        internal static long Mark(string line, bool user = false)
        {
            lock (Gate)
            {
                if (!Recording) return 0;
                var entry = new LogEntry(nextSeq++, Now(), LogType.Log, line, null, LogKind.Command, LogSource.Unity);
                Append(entry);
                if (user) lastMark = entry.Seq;
                return entry.Seq;
            }
        }

        /// Thêm vào into mọi entry có Seq > seq, theo thứ tự. Không có gì mới thì không cấp phát.
        internal static int CopySince(long seq, List<LogEntry> into)
        {
            lock (Gate)
            {
                if (count == 0 || seq >= nextSeq - 1) return 0;
                // Seq liên tục trong ring nên vị trí của seq + 1 tính thẳng, không quét.
                var skip = (int)Math.Max(0, seq + 1 - ring[head].Seq);
                for (var i = skip; i < count; i++) into.Add(ring[(head + i) % ring.Length]);
                return count - skip;
            }
        }

        private static long offsetTicks;
        private static long offsetUntil;

        /// Giờ địa phương cho một log, gọi trong lock Gate (mọi thread ghi log đi qua). DateTime.Now tra múi giờ mỗi lần gọi; ở đây là
        /// UTC cộng độ lệch múi giờ đọc lại mỗi phút — cùng kết quả, trừ đúng phút đổi giờ mùa hè.
        private static DateTime Now()
        {
            var utc = DateTime.UtcNow;
            if (utc.Ticks >= offsetUntil)
            {
                offsetTicks = TimeZoneInfo.Local.GetUtcOffset(utc).Ticks;
                offsetUntil = utc.Ticks + TimeSpan.TicksPerMinute;
            }
            return new DateTime(utc.Ticks + offsetTicks, DateTimeKind.Local);
        }

        private static void Append(LogEntry entry)
        {
            if (count == ring.Length) Grow();
            ring[(head + count) % ring.Length] = entry;
            count++;
            bytes += entry.Cost;
            // Luôn giữ entry mới nhất, kể cả khi một mình nó vượt ngân sách.
            while (bytes > Budget && count > 1)
            {
                bytes -= ring[head].Cost;
                ring[head] = default;
                head = (head + 1) % ring.Length;
                count--;
                dropped++;
            }
        }

        private static void Grow()
        {
            var bigger = new LogEntry[ring.Length * 2];
            for (var i = 0; i < count; i++) bigger[i] = ring[(head + i) % ring.Length];
            ring = bigger;
            head = 0;
        }
    }
}
