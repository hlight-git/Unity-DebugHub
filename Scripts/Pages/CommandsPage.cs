using System;
using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Trang Lệnh (gốc tab Lệnh) — trang chủ ngắn: Đã ghim, Gần đây (khi có, ≤ 3 dòng), rồi **danh sách nhóm thu gọn**, mỗi lúc một
    /// nhóm mở (<see cref="Groups"/>; nhóm có sao lên đầu). Path tách theo '.' thành cây (prefs.set.int -> prefs › set › int);
    /// thư mục sâu hơn nhóm là row mở trang (<see cref="Folder"/>). Node không có dấu '.' gom vào nhóm Khác.
    ///
    /// Page dựng từ **prefix**, không giữ sẵn danh sách: panel giữ stack khi đóng nên page sống rất
    /// lâu, giữ danh sách thì mở lại có thể dựng row cho node đã rụng (owner bị Destroy).
    ///
    /// Không chia trang ở đây: chỉ một nhóm mở một lúc. Trang dựng một lần mỗi lần mở / làm mới (không Live). Kết quả tìm vẫn
    /// chia trang 40.
    internal static class CommandsPage
    {
        /// Id của mục Đã ghim, Gần đây và mục gom node không có nhóm. Bắt đầu bằng `#` để không trùng tên một nhóm lệnh.
        internal const string PINS_SECTION = "#pins";
        internal const string RECENT_SECTION = "#recent";
        internal const string LOOSE_SECTION = "#loose";

        /// Id và tên của nhóm Hệ thống: lệnh có sẵn của hub (BuiltinCommands, trừ `hub.*`), luôn cuối trang, tên mờ.
        internal const string SYSTEM_SECTION = "#system";
        internal const string SYSTEM_TITLE = "Hệ thống";

        public static DebugPage Root()
        {
            return new DebugPage("Lệnh", BuildRoot, (panel, query) => SearchFolder(panel, query, Array.Empty<string>()),
                tab: HubTab.Commands, grid: true, commandBar: true);
        }

        /// Trang của một thư mục sâu hơn tầng dựng tại chỗ (từ tầng ba), hoặc mở thẳng từ code.
        internal static DebugPage Folder(string[] prefix, string title)
        {
            return new DebugPage(title, panel => BuildFolder(panel, prefix),
                (panel, query) => SearchFolder(panel, query, prefix),
                subtitle: "Lệnh › " + string.Join(" › ", prefix), grid: true);
        }

        /// Một mục của trang Lệnh: tiêu đề thu gọn được (DebugHubPanel.AddSection) + các row bên trong. Trang Lệnh là
        /// danh sách các mục này (<see cref="Sections"/>): thêm một loại mục (vd. Đã ghim) = chèn một Section vào đó.
        internal sealed class Section
        {
            /// Khoá nhớ trạng thái thu gọn / nhóm đang mở. Nhóm lệnh: id của nhóm.
            public readonly string Id;
            public readonly string Title;
            public readonly int Count;

            /// null = không có sao (Gần đây, Khác); true/false = nhóm lệnh đang/không yêu thích.
            public readonly bool? Favorite;

            public readonly Action<DebugHubPanel> Build;

            /// Nhóm lệnh (mỗi lúc một nhóm mở, OpenGroup); false = mục cố định (Đã ghim, Gần đây; thu gọn nhớ riêng).
            public readonly bool Group;

            /// Trạng thái ngắn sau tên nhóm (`DebugHub.GroupSummary`); null = không có.
            public readonly string Summary;

            /// Tên nhóm mờ (nhóm Hệ thống: của hub, không phải của game).
            public readonly bool Muted;

            /// Không sao nhưng chừa cột sao (nhóm Hệ thống khi các nhóm khác có sao): số lệnh và chevron thẳng cột.
            public readonly bool ReserveStar;

            public Section(string id, string title, int count, bool? favorite, Action<DebugHubPanel> build, bool group = false,
                string summary = null, bool muted = false, bool reserveStar = false)
            {
                Muted = muted;
                ReserveStar = reserveStar;
                Id = id;
                Title = title;
                Count = count;
                Favorite = favorite;
                Build = build;
                Group = group;
                Summary = summary;
            }
        }

        /// Một dòng ở một tầng của cây: thư mục (Folder, Count) hoặc lá (Entry).
        internal readonly struct Row
        {
            public readonly string Folder;
            public readonly int Count;
            public readonly DebugRegistry.Entry Entry;
            public readonly int Priority;

            /// Thứ tự lúc chưa xét priority: thư mục theo tên rồi tới lá theo thứ tự đăng ký.
            public readonly int Index;

            /// Vào khối Nâng cao: lá `.Advanced()`, thư mục mà mọi lệnh bên trong đều `.Advanced()`.
            public readonly bool Advanced;

            public Row(string folder, int count, DebugRegistry.Entry entry, int priority, int index, bool advanced = false)
            {
                Folder = folder;
                Count = count;
                Entry = entry;
                Priority = priority;
                Index = index;
                Advanced = advanced;
            }
        }

        /// Thứ tự một tầng, như MenuItem của Unity: priority nhỏ lên trước; thư mục lấy priority nhỏ nhất bên trong nó
        /// (submenu theo item đầu). Trùng priority thì giữ đúng thứ tự cũ — không ai gắn priority là cây y như trước.
        ///
        /// <paramref name="game"/>: bỏ lệnh của nhóm Hệ thống (trang chủ và trang thư mục dựng chúng riêng); trang Trợ giúp thì không.
        internal static List<Row> Rows(IReadOnlyList<DebugRegistry.Entry> entries, string[] prefix, bool game = false)
        {
            var folders = new SortedDictionary<string, (int Count, int Priority, bool Advanced)>(StringComparer.OrdinalIgnoreCase);
            var leaves = new List<DebugRegistry.Entry>();

            foreach (var entry in entries)
            {
                if (entry.Node.offPage || (game && entry.Node.system)) continue;
                var segments = Segments(entry);
                if (!Contains(segments, prefix)) continue;
                if (segments.Length == prefix.Length + 1) { leaves.Add(entry); continue; }

                var folder = segments[prefix.Length];
                folders[folder] = folders.TryGetValue(folder, out var seen)
                    ? (seen.Count + 1, Math.Min(seen.Priority, entry.Node.priority), seen.Advanced && entry.Node.advanced)
                    : (1, entry.Node.priority, entry.Node.advanced);
            }

            var rows = new List<Row>(folders.Count + leaves.Count);
            foreach (var folder in folders)
                rows.Add(new Row(folder.Key, folder.Value.Count, null, folder.Value.Priority, rows.Count, folder.Value.Advanced));
            foreach (var leaf in leaves) rows.Add(new Row(null, 0, leaf, leaf.Node.priority, rows.Count, leaf.Node.advanced));
            rows.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Index.CompareTo(b.Index));
            return rows;
        }

        /// Gần đây trên trang chủ: chừng này dòng (Recents giữ 6; bảng lệnh có đủ).
        internal const int RECENT_ON_PAGE = 3;

        /// Sao (nhóm yêu thích lên đầu) chỉ hiện khi có từ chừng này nhóm: ít hơn thì thứ tự chẳng cần đổi.
        internal const int STAR_MIN_GROUPS = 3;

        /// Một nhóm lệnh của trang chủ: mục thu gọn, mỗi lúc một nhóm mở. Nhóm = thư mục gốc; thư mục gốc có thư mục con (vd.
        /// mọi cheat của game nằm trong `Cheat`) thì **mỗi thư mục con là một nhóm** (`Level`, `Coin`…), lá trực tiếp của gốc là
        /// nhóm mang tên gốc. Node không có nhóm gom vào nhóm Khác.
        internal sealed class Group
        {
            public readonly string Id;
            public readonly string Folder;
            public string Title;
            public readonly int Count;
            public readonly Action<DebugHubPanel> Build;

            /// Path của nhóm như `DebugHub.GroupSummary` nhận (`Cheat.Level`, `Coin`); null với nhóm Khác.
            public readonly string Path;

            public Group(string id, string folder, string title, int count, Action<DebugHubPanel> build, string path)
            {
                Id = id;
                Folder = folder;
                Title = title;
                Count = count;
                Build = build;
                Path = path;
            }
        }

        /// Các nhóm theo thứ tự của cây (<see cref="Rows"/>). Tên trùng nhau (hai gốc cùng có thư mục `Coin`) thì ghi kèm gốc.
        internal static List<Group> Groups()
        {
            var all = DebugRegistry.All;
            var rootRows = Rows(all, Array.Empty<string>(), true);
            var groups = new List<Group>();
            var loose = LeavesOf(rootRows);
            var looseAdded = false;
            foreach (var row in rootRows)
            {
                if (row.Folder == null)
                {
                    if (looseAdded) continue;
                    looseAdded = true;
                    groups.Add(new Group(LOOSE_SECTION, null, "Khác", loose.Count,
                        panel => AddLeaves(panel, loose, LOOSE_SECTION), null));
                    continue;
                }

                var category = row.Folder;
                var prefix = new[] { category };
                var inner = Rows(all, prefix, true);
                var leaves = LeavesOf(inner);
                if (!inner.Exists(r => r.Folder != null))
                {
                    groups.Add(new Group(category, category, category, row.Count, panel => AddRows(panel, inner, prefix, category),
                        category));
                    continue;
                }
                if (leaves.Count > 0)
                    groups.Add(new Group(category, category, category, leaves.Count, panel => AddLeaves(panel, leaves, category), category));
                foreach (var sub in inner)
                {
                    if (sub.Folder == null) continue;
                    var path = Concat(prefix, sub.Folder);
                    var id = SubSectionId(category, sub.Folder);
                    groups.Add(new Group(id, category, sub.Folder, sub.Count,
                        panel => AddRows(panel, Rows(DebugRegistry.All, path, true), path, id), category + "." + sub.Folder));
                }
            }

            var titles = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups) titles[group.Title] = titles.TryGetValue(group.Title, out var n) ? n + 1 : 1;
            foreach (var group in groups)
            {
                if (titles[group.Title] > 1 && group.Folder != null && group.Id != group.Folder)
                    group.Title = group.Folder + " › " + group.Title;
            }
            return groups;
        }

        /// Số dòng một nhóm hiện khi mở, không tính khối Nâng cao (RegistryLint soát nhóm quá dài).
        internal static int VisibleRows(Group group)
        {
            var all = DebugRegistry.All;
            if (group.Path == null)
                return LeavesOf(Rows(all, Array.Empty<string>(), true)).FindAll(entry => !entry.Node.advanced).Count;
            var prefix = group.Path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            var rows = Rows(all, prefix, true);
            // Gốc có thư mục con: nhóm mang tên gốc chỉ gồm lá trực tiếp (mỗi thư mục con là nhóm riêng).
            var leavesOnly = prefix.Length == 1 && rows.Exists(row => row.Folder != null);
            return rows.FindAll(row => !row.Advanced && (!leavesOnly || row.Entry != null)).Count;
        }

        /// Các mục của trang Lệnh, đúng thứ tự hiện: Đã ghim, Gần đây (khi có), rồi các nhóm — nhóm có sao lên đầu.
        /// <paramref name="half"/>: ngăn Nửa màn — Đã ghim rỗng (chưa ghim, game không đặt bộ ghim) bị bỏ: ở đó nó chỉ là một dòng
        /// "0" trong khoảng bốn dòng nhìn thấy; Toàn màn vẫn có, mở ra là lời chỉ cách ghim.
        internal static List<Section> Sections(bool half = false, List<(Recents.Item Item, DebugRegistry.Entry Entry)> recents = null)
        {
            var sections = new List<Section>();
            if (!half || Pins.Count > 0 || Pins.SetNames.Count > 0) sections.Add(PinsSection());
            var recent = RecentSection(recents ?? RecentRows(null));
            if (recent != null) sections.Add(recent);

            var groups = Groups();
            var stars = groups.Count >= STAR_MIN_GROUPS;
            var favorites = new HashSet<string>(CommandCategoryFavorites.All, StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
                if (favorites.Contains(group.Id)) sections.Add(GroupSection(group, stars ? true : null));
            foreach (var group in groups)
                if (!favorites.Contains(group.Id)) sections.Add(GroupSection(group, stars ? false : null));
            var system = SystemSection(stars);
            if (system != null) sections.Add(system);
            return sections;
        }

        /// Nhóm Hệ thống: mọi lệnh có sẵn của hub không phải `hub.*` (tốc độ game, tua nhanh, ô FPS; PlayerPrefs, SDK ở Nâng cao),
        /// phẳng theo tên tiếng Việt (Label), luôn cuối trang, tên mờ, không sao. null khi hub chưa đăng ký gì (panel dựng riêng, test).
        private static Section SystemSection(bool stars)
        {
            var entries = new List<DebugRegistry.Entry>();
            foreach (var entry in DebugRegistry.All)
                if (entry.Node.system && !entry.Node.offPage) entries.Add(entry);
            if (entries.Count == 0) return null;
            var order = new Dictionary<DebugRegistry.Entry, int>();
            for (var i = 0; i < entries.Count; i++) order[entries[i]] = i;
            entries.Sort((a, b) => a.Node.priority != b.Node.priority
                ? a.Node.priority.CompareTo(b.Node.priority)
                : order[a].CompareTo(order[b]));
            return new Section(SYSTEM_SECTION, SYSTEM_TITLE, entries.Count, null, panel => AddLeaves(panel, entries, SYSTEM_SECTION),
                true, SystemSummary(), true, stars);
        }

        /// Tóm tắt của nhóm Hệ thống: tốc độ game khác 1, ô FPS / ô log nổi đang bật ("×2 · FPS · Log").
        private static string SystemSummary()
        {
            var parts = new List<string>(3);
            if (!UnityEngine.Mathf.Approximately(UnityEngine.Time.timeScale, 1f)) parts.Add(BuiltinCommands.ScaleText());
            if (FpsOverlay.Enabled) parts.Add("FPS");
            if (LogOverlay.Enabled) parts.Add("Log");
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        private static Section GroupSection(Group group, bool? favorite) =>
            new(group.Id, group.Title, group.Count, favorite, group.Build, true, DebugRegistry.SummaryOf(group.Path));

        private static void BuildRoot(DebugHubPanel panel)
        {
            // Editor: nhắc người viết cheat (nhóm quá dài, nhãn dài, lệnh chỉ khác số), một lần mỗi phiên bản registry.
            RegistryLint.Check();
            var sections = Sections(panel.SheetHalf, RecentRows(panel));
            foreach (var section in sections) AddSection(panel, section);
            if (!sections.Exists(section => section.Group)) panel.AddText("Chưa có command nào.");
        }

        /// Tiêu đề của mục rồi, nếu mục đang mở, các row của nó. Sao đổi nhóm yêu thích rồi dựng lại trang.
        internal static void AddSection(DebugHubPanel panel, Section section)
        {
            Action toggleFavorite = null;
            if (section.Favorite != null)
            {
                toggleFavorite = () =>
                {
                    // Theo Id như Sections() đọc lại: nhóm con có Id `Cheat/Coin` mà tên chỉ là `Coin` (hoặc `Cheat › Coin`),
                    // lưu theo tên là bấm sao không ăn. Nhóm gốc Id = tên nên sao cũ vẫn còn.
                    CommandCategoryFavorites.Toggle(section.Id);
                    panel.Refresh();
                };
            }
            if (!panel.AddSection(section.Id, section.Title, section.Count, section.Favorite, toggleFavorite, section.Group,
                    section.Summary, section.Muted, section.ReserveStar)) return;
            // Nhóm lệnh: row bên trong thụt một bậc dưới dòng nhóm (nền như row, nên không thụt thì không biết row thuộc nhóm nào).
            // Đã ghim / Gần đây có tiêu đề chữ mờ không nền — đọc như đầu mục, giữ sát lề.
            if (section.Group) panel.Indented(() => section.Build(panel));
            else section.Build(panel);
        }

        /// Đã ghim: mọi ghim theo thứ tự (số 1–9 ở Gọn), tay nắm để kéo xếp. Ghim sống dựng qua NodeRenderer như row thường; ghim
        /// có đối số là row chạy preset; ghim mà lệnh chưa đăng ký mờ, gạch ngang, vẫn giữ chỗ. Một cột cả ở Gọn.
        private static Section PinsSection()
        {
            var pins = new List<Pins.Pin>(Pins.All);
            return new Section(PINS_SECTION, "Đã ghim", pins.Count, null, panel =>
            {
                AddPinSets(panel);
                if (pins.Count == 0)
                {
                    panel.AddText(Palette.Wrap(EmptyPinsHint(panel.Density), TextStyle.Note));
                    return;
                }
                panel.WithoutGrid(() =>
                {
                    for (var i = 0; i < pins.Count; i++) AddPinRow(panel, pins[i], i);
                });
            });
        }

        /// Hàng chip chọn bộ ghim: "Của tôi" + mỗi bộ game đặt sẵn (`DebugHub.PinSet`). Game không đặt bộ nào thì không có hàng.
        private static void AddPinSets(DebugHubPanel panel)
        {
            var names = Pins.SetNames;
            if (names.Count == 0) return;
            var active = Pins.ActiveSet;
            var labels = new List<string>(names.Count + 1) { Pins.MINE };
            labels.AddRange(names);
            var selected = active == null ? 0 : names.FindIndex(name => string.Equals(name, active, StringComparison.OrdinalIgnoreCase)) + 1;
            panel.AddChipRow(labels, selected, index =>
            {
                Pins.SelectSet(index == 0 ? null : labels[index]);
                panel.Refresh();
            });
        }

        /// Gợi ý khi chưa ghim gì, theo cách ghim của mật độ.
        internal static string EmptyPinsHint(DebugHubDensity density) => density == DebugHubDensity.Compact
            ? "Chưa ghim gì. Bấm biểu tượng ghim ở cuối một dòng (hoặc chuột phải vào dòng) để lệnh có nút ngay trên màn game."
            : "Chưa ghim gì. Bấm biểu tượng ghim ở cuối một dòng (hoặc giữ dòng) để lệnh có nút ngay trên màn game.";

        private static void AddPinRow(DebugHubPanel panel, Pins.Pin pin, int index)
        {
            if (!Pins.TryResolve(pin, out var entry) || !Pins.CanPin(entry.Node))
            {
                var label = Pins.LabelOf(pin.Name, pin.Arguments, false);
                panel.AddDeadPin(label, () => panel.ShowResult($"\"{label}\" chưa có trong cảnh này", true));
                panel.AttachPin(PinTarget.Dead(pin));
                panel.AttachPinOrder(index);
                return;
            }

            var name = DisplayName(entry);
            if (pin.HasArguments)
            {
                var values = pin.Values();
                panel.AddAction(Pins.LabelOf(name, pin.Arguments, entry.Node is ValueNode), () => Run(panel, entry, values),
                    GroupOf(entry), entry.Node.Confirm);
                panel.AttachPin(PinTarget.WithArguments(entry, name, pin.Arguments));
            }
            else Render(panel, entry, name);
            panel.AttachPinOrder(index);
        }

        /// Gần đây: chỉ mục mà lệnh đang đăng ký (mục còn lại ẩn, không xoá — vào lại scene là có lại), tối đa
        /// <see cref="RECENT_ON_PAGE"/> dòng. Chưa chạy gì thì không có mục (null): trang chủ không tốn một tiêu đề cho chỗ trống.
        private static Section RecentSection(List<(Recents.Item Item, DebugRegistry.Entry Entry)> recents)
        {
            if (recents.Count == 0) return null;
            return new Section(RECENT_SECTION, "Gần đây", recents.Count, null, panel =>
            {
                foreach (var (item, entry) in recents) AddRecent(panel, item, entry);
            });
        }

        /// Dòng Gần đây sẽ hiện. Dựng do điều hướng (mở panel, đổi trang / tab, tìm): đọc Recents rồi nhớ vào panel. Làm mới tại
        /// chỗ (<see cref="DebugHubPanel.Refreshing"/>: RefreshLater sau một lệnh, sao, bộ ghim): giữ đúng các mục và thứ tự đã
        /// nhớ — lệnh vừa chạy lên đầu Gần đây thì dòng dưới ngón tay đổi lệnh, hoặc mục mới chèn vào đẩy mọi row bên dưới xuống.
        /// Mục mà lệnh vừa thôi đăng ký (đổi scene) vẫn bị bỏ: dòng đó không còn chạy được.
        private static List<(Recents.Item Item, DebugRegistry.Entry Entry)> RecentRows(DebugHubPanel panel)
        {
            if (panel != null && panel.Refreshing && panel.RecentShown != null)
            {
                var kept = new List<(Recents.Item, DebugRegistry.Entry)>(panel.RecentShown.Count);
                foreach (var item in panel.RecentShown)
                {
                    if (DebugRegistry.Find(item.Path, item.Values().Length, out var entry)) kept.Add((item, entry));
                }
                return kept;
            }

            var recents = Recents.Available();
            if (recents.Count > RECENT_ON_PAGE) recents = recents.GetRange(0, RECENT_ON_PAGE);
            if (panel != null) panel.RecentShown = recents.ConvertAll(row => row.Item);
            return recents;
        }

        /// Icon chạy lại + `tên đối số` (value: `tên = giá trị`), dòng phụ là nhóm của lệnh. Chạy lại qua đúng luồng của
        /// trang Lệnh: trang xác nhận, dòng kết quả, Dismiss — và lại lên đầu Gần đây.
        private static void AddRecent(DebugHubPanel panel, Recents.Item item, DebugRegistry.Entry entry)
        {
            var name = DisplayName(entry);
            var label = Pins.LabelOf(name, item.Arguments, entry.Node is ValueNode);
            // `.Confirms()`: bấm lần đầu lên cò dòng này, lần hai chạy (không qua trang xác nhận).
            panel.AddRecent(label, () => Run(panel, entry, item.Values()), GroupOf(entry), entry.Node.Confirm);
            // Ghim một dòng Gần đây = ghim đúng dòng lệnh đó (value: preset gán).
            panel.AttachPin(PinTarget.WithArguments(entry, name, item.Arguments));
        }

        /// Dòng phụ: nhóm của lệnh (`Cheat › Coin`); null khi lệnh không có nhóm.
        private static string GroupOf(DebugRegistry.Entry entry)
        {
            var segments = Segments(entry);
            return segments.Length > 1 ? string.Join(" › ", segments, 0, segments.Length - 1) : null;
        }

        /// Id của nhóm là thư mục con: `gốc/thư mục`. Không trùng id của nhóm gốc (tên thư mục không chứa '.', còn path tách theo
        /// '.' thì segment không chứa '/' trừ khi game tự đặt).
        internal static string SubSectionId(string category, string folder) => category + "/" + folder;

        private static void BuildFolder(DebugHubPanel panel, string[] prefix)
        {
            var rows = Rows(DebugRegistry.All, prefix, true);
            if (rows.Count == 0)
            {
                panel.AddText("Chưa có command nào.");
                return;
            }
            AddRows(panel, rows, prefix, FolderId(prefix));
        }

        /// Một tầng của cây kiểu trang thư mục: lá là row của nó, thư mục là row mở trang. Row Nâng cao (`.Advanced()`) dồn vào khối
        /// **Nâng cao (n)** thu gọn ở cuối (id `<paramref name="id"/>#advanced`).
        private static void AddRows(DebugHubPanel panel, List<Row> rows, string[] prefix, string id)
        {
            var leaves = LeavesOf(rows);
            void Add(Row row)
            {
                if (row.Entry != null) Render(panel, row.Entry, LabelOf(row.Entry, leaves));
                else panel.AddNavigation(row.Folder, Folder(Concat(prefix, row.Folder), row.Folder), null, row.Count.ToString());
            }
            var advanced = 0;
            foreach (var row in rows)
            {
                if (row.Advanced) advanced++;
                else Add(row);
            }
            if (advanced == 0 || !panel.AddAdvanced(AdvancedId(id), advanced)) return;
            panel.Indented(() =>
            {
                foreach (var row in rows)
                    if (row.Advanced) Add(row);
            });
        }

        /// Lá của một nhóm (nhóm Khác, lá trực tiếp của một gốc có thư mục con), lá `.Advanced()` vào khối Nâng cao cuối nhóm.
        private static void AddLeaves(DebugHubPanel panel, List<DebugRegistry.Entry> leaves, string id)
        {
            var advanced = 0;
            foreach (var entry in leaves)
            {
                if (entry.Node.advanced) advanced++;
                else Render(panel, entry, LabelOf(entry, leaves));
            }
            if (advanced == 0 || !panel.AddAdvanced(AdvancedId(id), advanced)) return;
            panel.Indented(() =>
            {
                foreach (var entry in leaves)
                    if (entry.Node.advanced) Render(panel, entry, LabelOf(entry, leaves));
            });
        }

        /// Id nhớ khối Nâng cao của một nhóm / trang thư mục (CollapsedSections, mặc định thu gọn).
        internal static string AdvancedId(string groupId) => groupId + "#advanced";

        /// Id của trang thư mục <paramref name="prefix"/> (cùng dạng id nhóm: `gốc/thư mục/…`).
        internal static string FolderId(string[] prefix) => string.Join("/", prefix);

        private static List<DebugRegistry.Entry> LeavesOf(List<Row> rows) =>
            rows.FindAll(row => row.Entry != null).ConvertAll(row => row.Entry);

        /// Row của một lệnh đã đăng ký, qua NodeRenderer như mọi row. Tab Công cụ dùng lại cho hub.report / hub.message.
        internal static void Render(DebugHubPanel panel, DebugRegistry.Entry entry, string label)
        {
            // Hàm chạy và đích ghim giữ trên entry qua các nhịp (cùng panel, cùng tên): row vá tại chỗ không cấp phát chúng lại.
            if (entry.Dispatch == null || !ReferenceEquals(entry.DispatchOwner, panel))
            {
                entry.DispatchOwner = panel;
                entry.Dispatch = DispatcherOf(panel, entry);
            }
            NodeRenderer.Render(panel, entry.Node, entry.Dispatch, label);
            // Lệnh, giá trị và widget (một row mỗi node) ghim được; thư mục, chữ thì không.
            if (!Pins.CanPin(entry.Node)) return;
            var name = DisplayName(entry);
            if (entry.LivePin == null || entry.LivePin.Name != name) entry.LivePin = PinTarget.Live(entry, name);
            panel.AttachPin(entry.LivePin);
        }

        /// Tách khỏi Render: lambda bắt tham số làm C# cấp phát vùng bắt ngay đầu hàm, kể cả lượt không tạo lambda.
        private static Action<DebugNode, string[]> DispatcherOf(DebugHubPanel panel, DebugRegistry.Entry entry) =>
            (node, values) => Dispatch(panel, entry, node, values);

        /// Chỉ tìm trong nhánh đang mở (ở trang Lệnh là cả registry). Không gọi Children của folder động khi tìm.
        private static void SearchFolder(DebugHubPanel panel, string query, string[] prefix)
        {
            var matches = new List<DebugRegistry.Entry>();
            foreach (var entry in DebugRegistry.All)
            {
                if (Contains(Segments(entry), prefix) && Matches(entry, query)) matches.Add(entry);
            }
            if (matches.Count == 0) { panel.AddText("Không có command nào khớp."); return; }

            // Full path qua tham số label của Render, KHÔNG ghi vào entry.Node.Label: node đó còn sống ở
            // ParamsPage/confirm-page kế tiếp (title = node.Label) — ghi đè ở đây sẽ rò rỉ full path vào tiêu đề
            // trang sau, mất luôn tên lá.
            panel.AddPaged(matches, match => Render(panel, match, match.Path));
        }

        /// Callback của một leaf đi xuống **cả cây con** của nó: mở một FolderNode do game đăng ký rồi
        /// bấm một row bên trong sẽ bắn về đúng callback này, với node là **con**, không phải leaf.
        /// Chạy `entry` một cách vô điều kiện = bấm gì trong `info.app` cũng chạy `info.app`.
        private static void Dispatch(DebugHubPanel panel, DebugRegistry.Entry entry, DebugNode node, string[] values)
        {
            if (ReferenceEquals(node, entry.Node))
            {
                Run(panel, entry, values);
                return;
            }

            // Node con do game dựng trong AddFolder: không có path nên không vào Gần đây và không
            // có gì để echo ngoài log của chính nó.
            NodeRenderer.RunInspect(panel, node, values);
        }

        /// Cửa vào: node có Confirm thì hỏi trước bằng trang xác nhận — trừ khi đã xác nhận ngay trên row (hai lần bấm, xem
        /// DebugHubPanel.ArmOrRun). Trang xác nhận còn cho mọi đường không phải bấm một row lệnh: nút Chạy của trang nhập tham
        /// số, ô giá trị và `…` › Gán của một ValueNode.
        internal static void Run(DebugHubPanel panel, DebugRegistry.Entry entry, string[] values)
        {
            if (!entry.Node.Confirm || panel.IsConfirmed)
            {
                RunNow(panel, entry, values);
                return;
            }

            panel.Push(new DebugPage(entry.Node.Label, page =>
            {
                // Đối số là chữ người dùng gõ: qua Escape.
                page.AddText($"Xác nhận: <b>{LogText.Escape($"{entry.Path} {string.Join(" ", values)}")}</b>");
                page.AddPrimary("Chạy", () =>
                {
                    page.Pop();
                    RunNow(page, entry, values);
                });
                page.AddButton("Huỷ", page.Pop);
            }, searchable: false));
        }

        internal static void RunNow(DebugHubPanel panel, DebugRegistry.Entry entry, string[] values)
        {
            var ok = DebugRegistry.RunEntry(entry, values, out var message, user: true);

            // Lỗi thì luôn hiện. Chạy được thì im (row / chip đã loé), trừ khi `.Reports()` hoặc người dùng bật "Tất cả" — và phải có
            // in gì: "> view.fps true" hay log của luồng load level nổi lên màn hình chỉ là rác. Xem ResultLine.
            if (!ok) panel.ShowReport($"{entry.Path}: {message}", true);
            else if (entry.Node.ShowsResult && !string.IsNullOrEmpty(message))
                panel.ShowReport($"> {entry.Path} {string.Join(" ", values)}\n{message}", false);
            else panel.HideResult();

            if (!ok) return;

            switch (entry.Node.Dismiss)
            {
                // Nửa màn: người dùng muốn panel nằm đó trong lúc chơi — lệnh đóng panel coi như `.Stays()` (HidesHub thì vẫn ẩn).
                case DismissMode.ClosePanel:
                    if (!panel.SheetHalf) panel.Close();
                    break;

                case DismissMode.HideHub:
                    // Close() cả ở đây: không có DebugHub trong scene (panel dùng riêng, test) thì
                    // Visible không làm gì và panel sẽ nằm nguyên đó.
                    DebugHub.Visible = false;
                    panel.Close();
                    break;
            }

            // Lệnh vừa chạy có thể đổi giá trị đang hiện ("+100 Coin" đổi dòng "Coin") trên trang không Live: xin một nhịp vá lại. Nhịp
            // sau, không ngay: đang ở giữa handler của row (ô đối số, Enter), dựng lại lúc này là tháo row đang xử lý; nhịp Live cũng
            // tự bỏ khi người dùng đang gõ / đang giữ tay. Chỉ lệnh hành động: gán giá trị thì row tự cập nhật rồi.
            if (entry.Node is ActionNode) panel.RefreshLater();
        }

        #region Label

        /// Tên hiện trên row: segment cuối (full path ở kết quả tìm đi qua tham số label của
        /// NodeRenderer.Render trực tiếp bằng entry.Path — xem SearchFolder, không qua đây). Overload
        /// trùng path trong cùng một thư mục thì thêm số tham số, không thì hai row giống nhau y hệt.
        /// Description do panel format, không cắt: ParamsPage/ActionsPage đọc lại nguyên văn node.Description,
        /// row dài thì tự wrap (GrowRowsToLabel lo phần cao).
        internal static string LabelOf(DebugRegistry.Entry entry, IReadOnlyList<DebugRegistry.Entry> siblings)
        {
            var name = DisplayName(entry);
            return Duplicated(entry, siblings) ? $"{name}  ({ArgCount(entry)} args)" : name;
        }

        private static int ArgCount(DebugRegistry.Entry entry) =>
            entry.Node is ActionNode action ? action.Parameters.Length : 0;

        private static bool Duplicated(DebugRegistry.Entry entry, IReadOnlyList<DebugRegistry.Entry> siblings)
        {
            if (siblings == null) return false;
            foreach (var sibling in siblings)
            {
                if (sibling != entry && string.Equals(sibling.Path, entry.Path, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// Tên hiện của một lệnh: Label của node (Register đặt mặc định là segment cuối; game / hub đặt tên riêng như "Tốc độ game"
        /// cho `time.scale`), không có thì segment cuối.
        internal static string DisplayName(DebugRegistry.Entry entry) =>
            string.IsNullOrEmpty(entry.Node.Label) ? LastSegment(entry) : entry.Node.Label;

        internal static string LastSegment(DebugRegistry.Entry entry)
        {
            var segments = Segments(entry);
            return segments.Length > 0 ? segments[segments.Length - 1] : entry.Path;
        }

        #endregion

        #region Search

        /// Khớp path, tên hiện (`Label`: "Tốc độ game", tên cheat của iKit) và mô tả; không phân biệt hoa thường, bỏ dấu tiếng Việt
        /// như bảng lệnh (`toc do` ra "Tốc độ game"), dấu cách không ngắt (path của iKit) coi như dấu cách.
        internal static bool Matches(DebugRegistry.Entry entry, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            if (entry.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var folded = Folded(query);
            if (folded.Length == 0) return false;
            return Folded(entry.Path).Contains(folded) || Folded(entry.Node.Label).Contains(folded) ||
                   Folded(entry.Node.Description).Contains(folded);
        }

        private static string Folded(string text) =>
            PaletteSearch.Fold(text).Replace("\0", string.Empty).Replace(NO_BREAK_SPACE, ' ');

        /// Path của iKit thay dấu cách bằng dấu cách không ngắt (giữ path một token): so như dấu cách thường.
        private const char NO_BREAK_SPACE = (char)0xA0;

        #endregion

        #region Path

        /// Node nằm dưới prefix này (và còn ít nhất một segment nữa để hiện).
        internal static bool Contains(string[] segments, string[] prefix)
        {
            if (segments.Length <= prefix.Length) return false;
            for (var i = 0; i < prefix.Length; i++)
            {
                if (!string.Equals(segments[i], prefix[i], StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        private static string[] Segments(DebugRegistry.Entry entry) =>
            entry.Path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);

        private static string[] Concat(string[] prefix, string segment)
        {
            var next = new string[prefix.Length + 1];
            Array.Copy(prefix, next, prefix.Length);
            next[prefix.Length] = segment;
            return next;
        }

        #endregion
    }
}
