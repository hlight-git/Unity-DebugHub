using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Trang Lệnh: tiêu đề mục thu gọn được (Đã ghim, Gần đây — chữ mờ không nền; nhóm lệnh — dòng có nền như một row, mỗi lúc
    /// một nhóm mở), khối **Nâng cao (n)**, dòng Gần đây có icon chạy lại. Bấm một tiêu đề thì nó đứng yên dưới ngón tay
    /// (<see cref="ToggleKeeping"/>).
    ///
    /// Tiêu đề là một row (kind "section" / "advanced", khoá = id) nên vá được như mọi row; chevron là icon vẽ (DebugHubIcon) — font
    /// hệ thống có thể thiếu glyph `⌄`.
    public partial class DebugHubPanel
    {
        private readonly struct SectionMark
        {
            public readonly string Id;
            public readonly string Title;
            public readonly DebugHubRow Row;
            public readonly bool Group;

            public SectionMark(string id, string title, DebugHubRow row, bool group)
            {
                Id = id;
                Title = title;
                Row = row;
                Group = group;
            }
        }

        /// Tiêu đề các mục của trang đang dựng, theo thứ tự.
        private readonly List<SectionMark> sectionMarks = new();

        /// Tiêu đề thu gọn được (mục, nhóm, Nâng cao) của trang đang dựng, theo id: bấm một cái thì nó đứng yên.
        private readonly Dictionary<string, DebugHubRow> anchors = new();

        /// Tiêu đề vừa bấm (id) và khoảng từ đỉnh khung cuộn tới nó lúc bấm: lần layout kế cuộn sao cho khoảng đó giữ nguyên.
        private string keepAnchor;
        private float keepOffset;

        private void ClearSectionMarks()
        {
            sectionMarks.Clear();
            anchors.Clear();
        }

        /// Id các mục của trang vừa dựng, theo thứ tự.
        internal List<string> SectionIds => sectionMarks.ConvertAll(mark => mark.Id);

        /// Row tiêu đề của mục có id hoặc tên này; null khi trang không có mục đó.
        internal DebugHubRow SectionHeaderRow(string key)
        {
            foreach (var mark in sectionMarks)
                if (Matches(mark, key)) return mark.Row;
            return null;
        }

        /// Row này là tiêu đề một mục của trang vừa dựng.
        internal bool IsSectionHeader(DebugHubRow row) => row != null && sectionMarks.Exists(mark => mark.Row == row);

        private static bool Matches(SectionMark mark, string key) =>
            string.Equals(mark.Id, key, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mark.Title, key, StringComparison.OrdinalIgnoreCase);

        /// Mở nhóm có id hoặc tên này nếu nó đang thu gọn (mỗi lúc một nhóm). false khi không phải nhóm hoặc không có.
        internal bool OpenSection(string key)
        {
            foreach (var mark in sectionMarks)
            {
                if (!Matches(mark, key)) continue;
                if (!mark.Group) return false;
                if (OpenGroup.Is(mark.Id)) return true;
                OpenGroup.Open(mark.Id);
                Refresh();
                return true;
            }
            return false;
        }

        /// Tiêu đề một mục của trang lệnh: tên, số mục, chevron (xuống = đang mở), sao nếu có. Trả true khi mục đang mở — người gọi
        /// dựng row bên trong ngay sau đó. Tiêu đề là row rộng nên cắt mạch ghép hai cột: row hẹp của hai mục không chung một hàng.
        ///
        /// Hai kiểu: mục cố định (Đã ghim, Gần đây) — tiêu đề mờ không nền, thu gọn nhớ theo máy (CollapsedSections); **nhóm lệnh**
        /// (<paramref name="group"/>) — dòng có nền như một row, mỗi lúc một nhóm mở (OpenGroup), <paramref name="summary"/> là trạng
        /// thái ngắn sau tên (vd. "Lv 12"). <paramref name="muted"/>: tên nhóm mờ, không đậm (Hệ thống — của hub, không phải của game).
        /// <paramref name="reserveStar"/>: không sao nhưng chừa cột sao, để số lệnh và chevron thẳng cột với các nhóm có sao.
        internal bool AddSection(string id, string title, int count, bool? favorite = null, Action toggleFavorite = null,
            bool group = false, string summary = null, bool muted = false, bool reserveStar = false)
        {
            var collapsed = group ? !OpenGroup.Is(id) : CollapsedSections.Contains(id);
            var style = !group ? HeaderStyle.Heading : muted ? HeaderStyle.MutedGroup : HeaderStyle.Group;
            var row = Header("section", id, style, title, summary, count, !collapsed, group);

            if (favorite != null)
            {
                // Đặc / rỗng chứ không chỉ khác màu: phân biệt được cả khi không nhìn ra màu. Sao rỗng mờ: cả cột sao rỗng sáng là chói
                // mà chẳng nói gì.
                var starColor = Palette.ToColor(favorite.Value ? Palette.FAVORITE : Palette.MUTED);
                AttachTrailingAction(favorite.Value ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star, starColor,
                    toggleFavorite);
                row.more.pickingMode = PickingMode.Position;
            }
            else if (group && reserveStar)
            {
                // Cột sao chừa trống: không icon, không nhận chạm (chạm rơi xuống row, không làm gì).
                var blank = More(row, null, string.Empty);
                IconOf(blank)?.RemoveFromHierarchy();
                blank.pickingMode = PickingMode.Ignore;
            }
            sectionMarks.Add(new SectionMark(id, title, row, group));
            return !collapsed;
        }

        /// Tiêu đề khối **Nâng cao (n)** cuối một nhóm / trang thư mục (lệnh `.Advanced()`): chữ mờ, không nền, chevron. Mặc định thu
        /// gọn; mở thì nhớ theo máy (CollapsedSections, id <paramref name="id"/> = `&lt;id nhóm&gt;#advanced`). Không phải tiêu đề mục
        /// (không vào SectionIds): row Nâng cao vẫn thuộc nhóm chứa nó. Trả true khi đang mở — người gọi dựng row bên trong.
        internal bool AddAdvanced(string id, int count)
        {
            var open = !CollapsedSections.Collapsed(id, true);
            Header("advanced", id, HeaderStyle.Advanced, null, null, count, open, false);
            return open;
        }

        /// Kiểu chữ của tiêu đề: mục cố định (mờ, đậm), nhóm lệnh (đậm, hay mờ không đậm — Hệ thống), khối Nâng cao (mờ, số trong ngoặc).
        private enum HeaderStyle
        {
            Heading,
            Group,
            MutedGroup,
            Advanced,
        }

        /// Chữ ghép của tiêu đề, không kể trạng thái: tên (khối Nâng cao: cả số). Tên là chữ của code (không escape).
        private static string HeaderName(HeaderStyle style, string title, int count) => style switch
        {
            HeaderStyle.Advanced => $"<color={Palette.MUTED}>Nâng cao ({count})</color>",
            HeaderStyle.Heading => $"<color={Palette.MUTED}><b>{title}</b></color>",
            HeaderStyle.MutedGroup => $"<color={Palette.MUTED}>{title}</color>",
            _ => $"<b>{title}</b>",
        };

        /// Đuôi của trạng thái: đóng vỏ Escape (LogText.NOPARSE_END) + cỡ chữ / màu.
        private const string SUMMARY_CLOSE = LogText.NOPARSE_END + "</color></size>";

        /// Tên + trạng thái ngắn của nhóm (dữ liệu của game, qua Escape). <paramref name="open"/> = tên + phần mở của trạng thái + mở vỏ
        /// Escape, ghép sẵn: trạng thái đổi mỗi nhịp thì mỗi lần chỉ dựng một chuỗi (không dựng chuỗi Escape riêng rồi ghép).
        private static string WithSummary(string name, string open, string summary) =>
            string.IsNullOrEmpty(summary) ? name : string.Concat(open, LogText.EscapeInner(summary), SUMMARY_CLOSE);

        /// Row tiêu đề: nhãn một dòng (cắt `…`), số ngắn cùng dòng (nếu có), chevron. <paramref name="filled"/>: nền như một row (nhóm
        /// lệnh); không thì trong suốt (mục cố định, Nâng cao).
        ///
        /// Lượt vá cùng dữ liệu không cấp phát (plan 7.5): chữ ghép và chữ số giữ ở row, chỉ ghép lại khi tên / trạng thái / số / màu mờ
        /// của theme đổi; hàm bấm tạo một lần mỗi row, đọc id và kiểu thu gọn từ row.
        private DebugHubRow Header(string kind, string id, HeaderStyle style, string title, string summary, int count, bool open,
            bool filled)
        {
            var row = Acquire(kind, "section", id, out var fresh);
            if (fresh) BuildClickable(row);
            var cache = row.header;
            if (cache.Text == null || cache.Style != (int)style || cache.Count != count || !string.Equals(cache.Title, title) ||
                !string.Equals(cache.Muted, Palette.MUTED))
            {
                var name = HeaderName(style, title, count);
                var summaryOpen = style is HeaderStyle.Group or HeaderStyle.MutedGroup ? $"{name}  <size=85%><color={Palette.MUTED}>{LogText.NOPARSE}" : null;
                row.header = cache = new DebugHubRow.HeaderText((int)style, title, summary, count, Palette.MUTED, name, summaryOpen,
                    summaryOpen == null ? name : WithSummary(name, summaryOpen, summary), style == HeaderStyle.Advanced ? null : count.ToString());
            }
            else if (!string.Equals(cache.Summary, summary))
                row.header = cache = cache.WithSummary(summary, cache.Open == null ? cache.Name : WithSummary(cache.Name, cache.Open, summary));
            SetLabel(row, cache.Text, null);
            row.headerGroup = style is HeaderStyle.Group or HeaderStyle.MutedGroup;
            row.onClick = row.headerToggle ??= HeaderToggle(row);
            var countText = cache.CountText;
            if (fresh)
            {
                row.label.AddToClassList("row__label--single");
                if (countText != null) Detail(row, countText, true);
                row.chevron = new DebugHubIcon(DebugHubIcon.Symbol.ChevronDown) { name = "Chevron" };
                row.chevron.AddToClassList("row__chevron-icon");
                row.button.Add(row.chevron);
            }
            else if (row.detail != null && countText != null && row.detail.text != countText) row.detail.text = countText;
            row.EnableInClassList("row--group", filled);
            row.EnableInClassList("row--heading", !filled);
            row.chevron.EnableInClassList("row__chevron-icon--closed", !open);
            anchors[id] = row;
            return row;
        }

        /// Bấm tiêu đề: mở / thu (nhóm lệnh: OpenGroup, mỗi lúc một nhóm; mục cố định và Nâng cao: CollapsedSections), giữ tiêu đề
        /// đứng yên.
        private Action HeaderToggle(DebugHubRow row) => () => ToggleKeeping(row.key, () =>
        {
            if (row.headerGroup) OpenGroup.Toggle(row.key);
            else CollapsedSections.Toggle(row.key);
        });

        /// Chevron của một tiêu đề đang chỉ xuống (mục đang mở). Test đọc.
        internal static bool ChevronOpen(DebugHubRow row) =>
            row?.chevron != null && !row.chevron.ClassListContains("row__chevron-icon--closed");

        #region Giữ chỗ cuộn

        /// Mở / thu một tiêu đề rồi dựng lại, **giữ tiêu đề đó đứng yên** trên màn hình; vừa mở thì cuộn thêm vừa đủ cho các row mới
        /// hiện (tiêu đề không trôi lên quá đỉnh). Giữ số px đã cuộn thôi thì nhóm phía trên thu lại (mỗi lúc một nhóm mở) kéo tiêu đề
        /// vừa bấm đi mất. Layout mới chỉ có sau lượt layout kế: RestoreScroll hẹn OnContentSized, nó gọi KeepAnchor.
        private void ToggleKeeping(string id, Action toggle)
        {
            keepAnchor = null;
            if (anchors.TryGetValue(id, out var header) && header.panel != null && !float.IsNaN(header.layout.y))
            {
                keepAnchor = id;
                keepOffset = header.layout.y - scroll.scrollOffset.y;
            }
            toggle();
            Refresh();
        }

        /// Đặt chỗ cuộn cho tiêu đề vừa bấm (sau layout). false khi không có gì để giữ: cuộn về chỗ cũ như mọi lần dựng lại.
        private bool KeepAnchor()
        {
            var id = keepAnchor;
            keepAnchor = null;
            if (id == null || !anchors.TryGetValue(id, out var header) || header.panel == null) return false;
            var top = header.layout.y;
            if (float.IsNaN(top)) return false;
            var y = top - keepOffset;
            var viewport = scroll.contentViewport.layout.height;
            var span = ExpandedSpan(id, header);
            if (span > 0f && viewport > 0f)
            {
                // Đáy phần vừa mở lọt khỏi khung thì cuộn lên đúng phần thiếu, tối đa tới khi tiêu đề chạm đỉnh khung.
                var overflow = keepOffset + span - viewport;
                if (overflow > 0f) y += Mathf.Min(overflow, Mathf.Max(0f, keepOffset));
            }
            scroll.ScrollClamped(y);
            return true;
        }

        /// Chiều cao từ đỉnh tiêu đề tới hết phần nó vừa mở: tới tiêu đề mục kế tiếp bên dưới (khối Nâng cao: tới nhóm kế tiếp), hoặc
        /// hết trang. 0 khi nó đang thu.
        private float ExpandedSpan(string id, DebugHubRow header)
        {
            var index = sectionMarks.FindIndex(mark => mark.Id == id);
            var open = index < 0 ? !CollapsedSections.Collapsed(id, true)
                : sectionMarks[index].Group ? OpenGroup.Is(id) : !CollapsedSections.Contains(id);
            if (!open) return 0f;
            var top = header.layout.y;
            var end = scroll.contentContainer.layout.height;
            foreach (var mark in sectionMarks)
            {
                var markTop = mark.Row.layout.y;
                if (markTop > top + 1f && markTop < end) end = markTop;
            }
            return Mathf.Max(0f, end - top);
        }

        #endregion

        /// Dòng Gần đây: icon chạy lại ở đầu, tên màu accent như row chạy ngay. Luôn rộng cả hàng (nhãn kèm đối số).
        /// <paramref name="confirm"/> (lệnh `.Confirms()`): lần bấm đầu lên cò row, lần hai chạy lại.
        internal void AddRecent(string label, Action onClick, string description = null, bool confirm = false)
        {
            var row = Clickable("recent", "recent", label, label, description, null, out var fresh);
            ArmOnClick(row, confirm, onClick);
            if (!fresh) return;
            row.label.AddToClassList("row__label--accent");
            row.lead = new DebugHubIcon(DebugHubIcon.Symbol.Replay) { name = "Lead" };
            row.lead.AddToClassList("row__lead");
            row.button.Insert(0, row.lead);
        }
    }
}
