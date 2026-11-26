using System;
using System.Collections.Generic;

namespace Hlight.Debug.Hub
{
    /// Trang Lệnh (gốc tab Lệnh): mọi lệnh trên một trang phẳng, không đi sâu từng tầng. Từ trên xuống: Đã ghim, Gần đây, rồi
    /// mỗi nhóm gốc là một mục mở sẵn (nhóm có sao lên đầu). Path tách theo '.' thành cây (prefs.set.int ->
    /// prefs › set › int): nhóm gốc là mục, thư mục tầng hai là tiêu đề phụ dựng tại chỗ, sâu hơn nữa vẫn là row mở trang
    /// (<see cref="Folder"/>) như trước. Node không có dấu '.' gom vào mục Khác.
    ///
    /// Page dựng từ **prefix**, không giữ sẵn danh sách: panel giữ stack khi đóng nên page sống rất
    /// lâu, giữ danh sách thì mở lại có thể dựng row cho node đã rụng (owner bị Destroy).
    ///
    /// Không chia trang 40 mục ở đây: mục thu gọn được và chip nhảy tới mục, mà chia trang thì chip không tới được mục
    /// nằm ở trang sau. Trang dựng một lần mỗi lần mở / làm mới (không Live). Kết quả tìm vẫn chia trang 40.
    internal static class CommandsPage
    {
        /// Id của mục Đã ghim, Gần đây và mục gom node không có nhóm. Bắt đầu bằng `#` để không trùng tên một nhóm lệnh.
        internal const string PINS_SECTION = "#pins";
        internal const string RECENT_SECTION = "#recent";
        internal const string LOOSE_SECTION = "#loose";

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
            /// Khoá nhớ trạng thái thu gọn và chip trên dải nhảy. Nhóm lệnh: tên nhóm.
            public readonly string Id;
            public readonly string Title;
            public readonly int Count;

            /// null = không có sao (Gần đây, Khác); true/false = nhóm lệnh đang/không yêu thích.
            public readonly bool? Favorite;

            public readonly Action<DebugHubPanel> Build;

            public Section(string id, string title, int count, bool? favorite, Action<DebugHubPanel> build)
            {
                Id = id;
                Title = title;
                Count = count;
                Favorite = favorite;
                Build = build;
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

            public Row(string folder, int count, DebugRegistry.Entry entry, int priority, int index)
            {
                Folder = folder;
                Count = count;
                Entry = entry;
                Priority = priority;
                Index = index;
            }
        }

        /// Thứ tự một tầng, như MenuItem của Unity: priority nhỏ lên trước; thư mục lấy priority nhỏ nhất bên trong nó
        /// (submenu theo item đầu). Trùng priority thì giữ đúng thứ tự cũ — không ai gắn priority là cây y như trước.
        internal static List<Row> Rows(IReadOnlyList<DebugRegistry.Entry> entries, string[] prefix)
        {
            var folders = new SortedDictionary<string, (int Count, int Priority)>(StringComparer.OrdinalIgnoreCase);
            var leaves = new List<DebugRegistry.Entry>();

            foreach (var entry in entries)
            {
                if (entry.Node.offPage) continue;
                var segments = Segments(entry);
                if (!Contains(segments, prefix)) continue;
                if (segments.Length == prefix.Length + 1) { leaves.Add(entry); continue; }

                var folder = segments[prefix.Length];
                folders[folder] = folders.TryGetValue(folder, out var seen)
                    ? (seen.Count + 1, Math.Min(seen.Priority, entry.Node.priority))
                    : (1, entry.Node.priority);
            }

            var rows = new List<Row>(folders.Count + leaves.Count);
            foreach (var folder in folders) rows.Add(new Row(folder.Key, folder.Value.Count, null, folder.Value.Priority, rows.Count));
            foreach (var leaf in leaves) rows.Add(new Row(null, 0, leaf, leaf.Node.priority, rows.Count));
            rows.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Index.CompareTo(b.Index));
            return rows;
        }

        /// Các mục luôn có ở đầu trang (Đã ghim, Gần đây), trước các nhóm lệnh.
        private const int FIXED_SECTIONS = 2;

        /// Các mục của trang Lệnh, đúng thứ tự hiện: Đã ghim, Gần đây, nhóm có sao, rồi phần còn lại theo luật của
        /// <see cref="Rows"/>; node không có nhóm gom một mục Khác, đứng ở chỗ của node đầu tiên trong số đó.
        internal static List<Section> Sections()
        {
            var rows = Rows(DebugRegistry.All, Array.Empty<string>());
            var sections = new List<Section> { PinsSection(), RecentSection() };

            var favorites = new HashSet<string>(CommandCategoryFavorites.All, StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
                if (row.Folder != null && favorites.Contains(row.Folder)) sections.Add(CategorySection(row, true));

            var loose = LeavesOf(rows);
            var looseAdded = false;
            foreach (var row in rows)
            {
                if (row.Folder != null)
                {
                    if (!favorites.Contains(row.Folder)) sections.Add(CategorySection(row, false));
                    continue;
                }
                if (looseAdded) continue;
                looseAdded = true;
                sections.Add(new Section(LOOSE_SECTION, "Khác", loose.Count, null, panel =>
                {
                    foreach (var entry in loose) Render(panel, entry, LabelOf(entry, loose));
                }));
            }
            return sections;
        }

        private static void BuildRoot(DebugHubPanel panel)
        {
            var sections = Sections();
            foreach (var section in sections) AddSection(panel, section);
            if (sections.Count == FIXED_SECTIONS) panel.AddText("Chưa có command nào.");
        }

        /// Tiêu đề của mục rồi, nếu mục đang mở, các row của nó. Sao đổi nhóm yêu thích rồi dựng lại trang.
        internal static void AddSection(DebugHubPanel panel, Section section)
        {
            Action toggleFavorite = null;
            if (section.Favorite != null)
            {
                toggleFavorite = () =>
                {
                    CommandCategoryFavorites.Toggle(section.Title);
                    panel.Refresh();
                };
            }
            if (panel.AddSection(section.Id, section.Title, section.Count, section.Favorite, toggleFavorite))
                section.Build(panel);
        }

        /// Đã ghim: mọi ghim theo thứ tự (số 1–9 ở Gọn), tay nắm để kéo xếp. Ghim sống dựng qua NodeRenderer như row thường; ghim
        /// có đối số là row chạy preset; ghim mà lệnh chưa đăng ký mờ, gạch ngang, vẫn giữ chỗ. Một cột cả ở Gọn.
        private static Section PinsSection()
        {
            var pins = new List<Pins.Pin>(Pins.All);
            return new Section(PINS_SECTION, "Đã ghim", pins.Count, null, panel =>
            {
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

        /// Gợi ý khi chưa ghim gì, theo cách ghim của mật độ.
        internal static string EmptyPinsHint(DebugHubDensity density) => density == DebugHubDensity.Compact
            ? "Chưa ghim gì. Rê chuột vào một dòng rồi bấm biểu tượng ghim ở cuối dòng, hoặc chuột phải vào dòng."
            : "Chưa ghim gì. Giữ một dòng rồi chọn \"Ghim ra màn hình\".";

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

            var name = LastSegment(entry);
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

        /// Gần đây: chỉ mục mà lệnh đang đăng ký (mục còn lại ẩn, không xoá — vào lại scene là có lại).
        private static Section RecentSection()
        {
            var recents = Recents.Available();
            return new Section(RECENT_SECTION, "Gần đây", recents.Count, null, panel =>
            {
                if (recents.Count == 0)
                {
                    panel.AddText(Palette.Wrap("Lệnh đã chạy sẽ hiện ở đây.", TextStyle.Note));
                    return;
                }
                foreach (var (item, entry) in recents) AddRecent(panel, item, entry);
            });
        }

        /// Icon chạy lại + `tên đối số` (value: `tên = giá trị`), dòng phụ là nhóm của lệnh. Chạy lại qua đúng luồng của
        /// trang Lệnh: trang xác nhận, dòng kết quả, Dismiss — và lại lên đầu Gần đây.
        private static void AddRecent(DebugHubPanel panel, Recents.Item item, DebugRegistry.Entry entry)
        {
            var name = LastSegment(entry);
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

        private static Section CategorySection(Row row, bool favorite)
        {
            var category = row.Folder;
            return new Section(category, category, row.Count, favorite, panel => BuildCategory(panel, category));
        }

        /// Một nhóm gốc dựng tại chỗ: lá là row của nó, thư mục con là tiêu đề phụ + con của nó. Một tầng thôi: thư mục
        /// sâu hơn là row mở trang như cây cũ.
        private static void BuildCategory(DebugHubPanel panel, string category)
        {
            var all = DebugRegistry.All;
            var prefix = new[] { category };
            var rows = Rows(all, prefix);
            var leaves = LeavesOf(rows);
            foreach (var row in rows)
            {
                if (row.Entry != null)
                {
                    Render(panel, row.Entry, LabelOf(row.Entry, leaves));
                    continue;
                }
                var inner = Concat(prefix, row.Folder);
                panel.AddSubheader(row.Folder, row.Count, SubSectionId(category, row.Folder));
                AddRows(panel, Rows(all, inner), inner);
            }
        }

        /// Id chip của tiêu đề phụ: `nhóm/thư mục`. Không trùng id của mục (tên nhóm gốc không chứa '.', còn path tách theo
        /// '.' thì segment không chứa '/' trừ khi game tự đặt — khi đó chỉ thành hai chip cùng id, bấm vẫn tới tiêu đề đầu).
        internal static string SubSectionId(string category, string folder) => category + "/" + folder;

        private static void BuildFolder(DebugHubPanel panel, string[] prefix)
        {
            var rows = Rows(DebugRegistry.All, prefix);
            if (rows.Count == 0)
            {
                panel.AddText("Chưa có command nào.");
                return;
            }
            AddRows(panel, rows, prefix);
        }

        /// Một tầng của cây kiểu trang thư mục: lá là row của nó, thư mục là row mở trang.
        private static void AddRows(DebugHubPanel panel, List<Row> rows, string[] prefix)
        {
            var leaves = LeavesOf(rows);
            foreach (var row in rows)
            {
                if (row.Entry != null) Render(panel, row.Entry, LabelOf(row.Entry, leaves));
                else panel.AddNavigation(row.Folder, Folder(Concat(prefix, row.Folder), row.Folder), null, row.Count.ToString());
            }
        }

        private static List<DebugRegistry.Entry> LeavesOf(List<Row> rows) =>
            rows.FindAll(row => row.Entry != null).ConvertAll(row => row.Entry);

        /// Row của một lệnh đã đăng ký, qua NodeRenderer như mọi row. Tab Công cụ dùng lại cho hub.report / hub.message.
        internal static void Render(DebugHubPanel panel, DebugRegistry.Entry entry, string label)
        {
            NodeRenderer.Render(panel, entry.Node, (node, values) => Dispatch(panel, entry, node, values), label);
            // Lệnh và giá trị (một row mỗi node) ghim được; thư mục, chữ thì không.
            if (Pins.CanPin(entry.Node)) panel.AttachPin(PinTarget.Live(entry, LastSegment(entry)));
        }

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
            var ok = DebugRegistry.RunEntry(entry, values, out var message);

            // Lỗi thì luôn hiện. Chạy được thì im (row / chip đã loé), trừ khi `.Reports()` hoặc người dùng bật "Tất cả" — và phải có
            // in gì: "> view.fps true" hay log của luồng load level nổi lên màn hình chỉ là rác. Xem ResultLine.
            if (!ok) panel.ShowReport($"{entry.Path}: {message}", true);
            else if (entry.Node.ShowsResult && !string.IsNullOrEmpty(message))
                panel.ShowReport($"> {entry.Path} {string.Join(" ", values)}\n{message}", false);
            else panel.HideResult();

            if (!ok) return;

            switch (entry.Node.Dismiss)
            {
                // Giữ mở: người dùng muốn panel nằm đó trong lúc chơi — lệnh đóng panel coi như `.Stays()` (HidesHub thì vẫn ẩn).
                case DismissMode.ClosePanel:
                    if (!panel.KeepActive) panel.Close();
                    break;

                case DismissMode.HideHub:
                    // Close() cả ở đây: không có DebugHub trong scene (panel dùng riêng, test) thì
                    // Visible không làm gì và panel sẽ nằm nguyên đó.
                    DebugHub.Visible = false;
                    panel.Close();
                    break;
            }
        }

        #region Label

        /// Tên hiện trên row: segment cuối (full path ở kết quả tìm đi qua tham số label của
        /// NodeRenderer.Render trực tiếp bằng entry.Path — xem SearchFolder, không qua đây). Overload
        /// trùng path trong cùng một thư mục thì thêm số tham số, không thì hai row giống nhau y hệt.
        /// Description do panel format, không cắt: ParamsPage/ActionsPage đọc lại nguyên văn node.Description,
        /// row dài thì tự wrap (GrowRowsToLabel lo phần cao).
        internal static string LabelOf(DebugRegistry.Entry entry, IReadOnlyList<DebugRegistry.Entry> siblings)
        {
            var name = LastSegment(entry);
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

        internal static string LastSegment(DebugRegistry.Entry entry)
        {
            var segments = Segments(entry);
            return segments.Length > 0 ? segments[segments.Length - 1] : entry.Path;
        }

        #endregion

        #region Search

        internal static bool Matches(DebugRegistry.Entry entry, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            if (entry.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            var description = entry.Node.Description;
            return !string.IsNullOrEmpty(description) &&
                   description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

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
