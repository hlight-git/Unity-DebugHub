using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Nhắc người viết cheat, **chỉ trong Editor**: trang Lệnh dựng thì soát registry một lần mỗi phiên bản (DebugRegistry.Version),
    /// cảnh báo (LogWarning, không LogError — test không đỏ) một lần cho mỗi chỗ:
    /// - nhóm có quá <see cref="MAX_GROUP_ROWS"/> dòng không Nâng cao → `.Advanced()` hoặc thư mục con;
    /// - nhãn dài quá <see cref="MAX_LABEL"/> ký tự → nhãn ngắn, chi tiết để ở mô tả;
    /// - từ <see cref="MIN_NUMBERED"/> lệnh cùng thư mục mà nhãn chỉ khác số ("+100 Coin", "+1000 Coin") → một lệnh có tham số + `.Presets()`.
    /// Build thật không chạy gì ở đây.
    internal static class RegistryLint
    {
        internal const int MAX_GROUP_ROWS = 12;
        internal const int MAX_LABEL = 28;
        internal const int MIN_NUMBERED = 3;

        /// Số trong nhãn, kể cả dấu và phân cách nghìn / thập phân: `+1.000`, `-5`, `10_000`, `2,5`.
        private static readonly Regex Number = new(@"[+\-]?\d[\d.,_]*", RegexOptions.CultureInvariant);

        private static int checkedVersion = -1;
        private static readonly HashSet<string> warned = new(StringComparer.OrdinalIgnoreCase);

        /// Cho test: soát cả khi không phải Editor (luôn là Editor trong test) và quên những gì đã nhắc.
        internal static void Reset()
        {
            checkedVersion = -1;
            warned.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();

        /// Trang Lệnh gọi mỗi lần dựng: rẻ khi registry không đổi (so một số nguyên).
        internal static void Check()
        {
            if (!Application.isEditor || checkedVersion == DebugRegistry.Version) return;
            checkedVersion = DebugRegistry.Version;
            try { Lint(); }
            catch (Exception exception) { Log($"[DebugHub] Soát lệnh lỗi: {exception.Unwrap().Message}"); }
        }

        private static void Lint()
        {
            foreach (var group in CommandsPage.Groups())
            {
                var rows = CommandsPage.VisibleRows(group);
                if (rows <= MAX_GROUP_ROWS) continue;
                var name = group.Path ?? group.Title;
                Warn("group:" + name, $"[DebugHub] Nhóm '{name}' có {rows} dòng (> {MAX_GROUP_ROWS}): dồn cheat hiếm dùng vào .Advanced() " +
                                       "hoặc chia thư mục con.");
            }

            var siblings = new Dictionary<string, List<DebugRegistry.Entry>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in DebugRegistry.All)
            {
                if (entry.Node.offPage || !Pins.CanPin(entry.Node)) continue;
                var label = CommandsPage.DisplayName(entry);
                if (label.Length > MAX_LABEL)
                    Warn("label:" + entry.Path, $"[DebugHub] Nhãn '{label}' ({entry.Path}) dài {label.Length} ký tự (> {MAX_LABEL}): " +
                                                "đặt nhãn ngắn hơn, chi tiết để ở mô tả.");

                if (!Number.IsMatch(label)) continue;
                var key = ParentOf(entry.Path) + "|" + Number.Replace(label, "#").Trim();
                if (!siblings.TryGetValue(key, out var list)) siblings[key] = list = new List<DebugRegistry.Entry>();
                list.Add(entry);
            }

            foreach (var pair in siblings)
            {
                var list = pair.Value;
                if (list.Count < MIN_NUMBERED) continue;
                var parent = ParentOf(list[0].Path);
                var examples = $"\"{CommandsPage.DisplayName(list[0])}\", \"{CommandsPage.DisplayName(list[1])}\", …";
                Warn("numbered:" + pair.Key, $"[DebugHub] {list.Count} lệnh trong '{parent}' chỉ khác số ({examples}): gộp thành một lệnh " +
                                             "có tham số với .Presets().");
            }
        }

        private static string ParentOf(string path)
        {
            var dot = path.LastIndexOf('.');
            return dot > 0 ? path.Substring(0, dot) : string.Empty;
        }

        private static void Warn(string key, string message)
        {
            if (warned.Add(key)) Log(message);
        }

        /// Lời nhắc cho người viết cheat: chỉ ở Console của Unity, không vào log của hub (không đếm vào ô cảnh báo của bong bóng / tab Log).
        private static void Log(string message) => LogRecorder.Unrecorded(() => UnityEngine.Debug.LogWarning(message));
    }
}
