using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Thông tin máy / app / đồ hoạ / màn hình cho trang "Thông tin máy" (Công cụ dev) và <see cref="BugReport.DeviceInfo"/>.
    /// Đọc lúc gọi: pin, mạng, màn hình là giá trị của lúc đó. Không đọc `SystemInfo.deviceName` (thường mang tên chủ máy).
    internal static class DeviceInfo
    {
        internal readonly struct Item
        {
            public readonly string Label;
            public readonly string Value;

            public Item(string label, string value)
            {
                Label = label;
                Value = value;
            }
        }

        internal readonly struct Group
        {
            public readonly string Title;
            public readonly IReadOnlyList<Item> Items;

            public Group(string title, IReadOnlyList<Item> items)
            {
                Title = title;
                Items = items;
            }
        }

        /// Nhóm thêm từ ngoài (bộ nhớ — <see cref="MemoryInfo"/>) vào cuối, theo thứ tự đăng ký.
        private static readonly List<Func<Group>> extras = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => extras.Clear();

        internal static void AddGroup(Func<Group> group)
        {
            if (group != null && !extras.Contains(group)) extras.Add(group);
        }

        internal static List<Group> Read()
        {
            var groups = new List<Group>
            {
                new("App", Items(
                    ("Tên", Application.productName),
                    ("Bundle id", Application.identifier),
                    ("Version", Application.version),
                    ("Unity", Application.unityVersion),
                    ("Build GUID", Application.buildGUID),
                    ("Nền tảng", Application.platform.ToString()),
                    ("Kiểu cài", Application.installMode.ToString()),
                    ("Scripting", Scripting),
                    ("Development build", Yes(UnityEngine.Debug.isDebugBuild)),
                    ("Ngôn ngữ máy", Application.systemLanguage.ToString()),
                    ("Target FPS", Application.targetFrameRate <= 0 ? "mặc định" : Number(Application.targetFrameRate)))),
                new("Máy", Items(
                    ("Model", SystemInfo.deviceModel),
                    ("Loại", SystemInfo.deviceType.ToString()),
                    ("Hệ điều hành", SystemInfo.operatingSystem),
                    ("CPU", $"{SystemInfo.processorType} – {Number(SystemInfo.processorCount)} nhân, {Number(SystemInfo.processorFrequency)} MHz"),
                    ("RAM", Megabytes(SystemInfo.systemMemorySize)),
                    ("Pin", Battery),
                    ("Mạng", Network))),
                new("Đồ hoạ", Items(
                    ("GPU", SystemInfo.graphicsDeviceName),
                    ("API", $"{SystemInfo.graphicsDeviceType} ({SystemInfo.graphicsDeviceVersion})"),
                    ("VRAM", Megabytes(SystemInfo.graphicsMemorySize)),
                    ("Shader level", Number(SystemInfo.graphicsShaderLevel)),
                    ("Texture tối đa", Number(SystemInfo.maxTextureSize)),
                    ("Chất lượng", QualityName))),
                new("Màn hình", Items(
                    ("Độ phân giải", $"{Number(Screen.width)} × {Number(Screen.height)}"),
                    ("Tần số quét", RefreshRate),
                    ("DPI", Screen.dpi > 0 ? Number(Mathf.RoundToInt(Screen.dpi)) : "không rõ"),
                    ("Hướng", Screen.orientation.ToString()),
                    ("Vùng an toàn", SafeArea),
                    ("vSync", Number(QualitySettings.vSyncCount)))),
            };
            foreach (var extra in extras)
            {
                try { groups.Add(extra()); }
                catch (Exception exception) { groups.Add(new Group("Lỗi", Items(("Đọc nhóm thêm", exception.Message)))); }
            }
            return groups;
        }

        /// Mọi nhóm thành chữ (Copy tất cả, BugReport): `Nhóm` rồi `  Nhãn: giá trị` từng dòng.
        internal static string Text() => Text(Read());

        internal static string Text(IEnumerable<Group> groups)
        {
            var text = new StringBuilder();
            foreach (var group in groups)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(group.Title).Append('\n');
                foreach (var item in group.Items) text.Append("  ").Append(item.Label).Append(": ").Append(item.Value).Append('\n');
            }
            return text.ToString().TrimEnd('\n');
        }

        /// Trang "Thông tin máy": nút Copy tất cả rồi từng nhóm; mỗi dòng là giá trị chỉ đọc (bấm = copy).
        internal static DebugPage Page()
        {
            return new DebugPage("Thông tin máy", panel =>
            {
                var groups = Read();
                var all = Text(groups);
                var copy = Node.Action("Copy tất cả", () =>
                {
                    HubClipboard.Text = all;
                    UnityEngine.Debug.Log("Đã copy thông tin máy.");
                }, "Mọi dòng bên dưới, để dán vào báo lỗi.").Stays();
                NodeRenderer.Render(panel, copy, (node, values) => NodeRenderer.RunInspect(panel, node, values));
                foreach (var group in groups)
                {
                    var rows = new List<DebugNode>();
                    foreach (var item in group.Items)
                    {
                        var value = item.Value;
                        rows.Add(Node.Value(item.Label, () => value));
                    }
                    NodeRenderer.Render(panel, Node.Section(group.Title, rows),
                        (node, values) => NodeRenderer.RunInspect(panel, node, values));
                }
            });
        }

        private static IReadOnlyList<Item> Items(params (string Label, string Value)[] items)
        {
            var list = new Item[items.Length];
            for (var i = 0; i < items.Length; i++) list[i] = new Item(items[i].Label, string.IsNullOrEmpty(items[i].Value) ? "–" : items[i].Value);
            return list;
        }

        private static string Scripting =>
#if ENABLE_IL2CPP
            "IL2CPP";
#else
            "Mono";
#endif

        private static string Yes(bool value) => value ? "có" : "không";
        private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
        private static string Megabytes(int megabytes) => megabytes > 0 ? $"{Number(megabytes)} MB" : "không rõ";

        private static string Battery
        {
            get
            {
                var level = SystemInfo.batteryLevel;
                var status = SystemInfo.batteryStatus;
                return level < 0 ? status.ToString() : $"{Mathf.RoundToInt(level * 100)}% ({status})";
            }
        }

        private static string Network => Application.internetReachability switch
        {
            NetworkReachability.ReachableViaLocalAreaNetwork => "Wi-Fi / LAN",
            NetworkReachability.ReachableViaCarrierDataNetwork => "Dữ liệu di động",
            _ => "Không có mạng",
        };

        private static string QualityName
        {
            get
            {
                var names = QualitySettings.names;
                var level = QualitySettings.GetQualityLevel();
                return level >= 0 && level < names.Length ? names[level] : Number(level);
            }
        }

        private static string RefreshRate
        {
            get
            {
                var hz = Screen.currentResolution.refreshRateRatio.value;
                return hz > 0 ? $"{hz.ToString("0.##", CultureInfo.InvariantCulture)} Hz" : "không rõ";
            }
        }

        private static string SafeArea
        {
            get
            {
                var area = Screen.safeArea;
                return $"x {Number((int)area.x)}, y {Number((int)area.y)}, {Number((int)area.width)} × {Number((int)area.height)}";
            }
        }
    }
}
