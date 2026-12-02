using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Phần của panel dựng bằng code, không thêm vào prefab: hai tab ở header (Lệnh / Log, kèm chấm đếm trên
    /// Log), nút `⋯`, ô tìm của trang Lệnh; trong nội dung là tiêu đề mục / dòng nhóm (thu gọn được) và dòng Gần đây.
    ///
    /// Tab, ô tìm và chip nhân bản từ nút ‹ của prefab: cùng nền, bo góc và font (HubFont đã gán cho mọi chữ của hub, kể cả
    /// nút đang tắt). Dựng một lần ở lần dựng trang đầu tiên chứ không ở Awake: Awake của panel không chạy ở EditMode.
    public partial class DebugHubPanel
    {
        private const float CHIP_PADDING = 30f;

        /// Chữ phụ (tab, chip, nút chọn trong row) không dưới ~0,8 lần nhãn row (54): nhỏ hơn thì trên khung điện thoại của Game
        /// view / giả lập chỉ còn 9–10 px.
        private const float TAB_FONT = 46f;
        private const float CHIP_FONT = 44f;


        /// Tên con của row mang icon đầu dòng (Gần đây). Reset tắt nó khi row về pool.
        internal const string LEAD_ICON = "Lead";

        private RectTransform tabStrip;
        private readonly Button[] tabs = new Button[HubTabs.Names.Length];
        private Button searchBar;
        private TMP_Text searchKeyHint;

        /// Tiêu đề các mục của trang đang dựng, theo thứ tự.
        private readonly List<SectionMark> sectionMarks = new();
        private long badgeShown = -1;

        /// Vị trí cuộn của từng tab lúc rời nó: quay lại tab Lệnh là về đúng chỗ đang đọc.
        private readonly float[] tabScroll = { 1f, 1f, 1f };

        private readonly struct SectionMark
        {
            public readonly string Id;
            public readonly string Title;
            public readonly RectTransform Header;
            public readonly bool Group;

            public SectionMark(string id, string title, RectTransform header, bool group = false)
            {
                Id = id;
                Title = title;
                Header = header;
                Group = group;
            }
        }

        /// Panel đang ở gốc một tab: header hiện hai tab thay cho tiêu đề.
        internal bool TabsShown => stack.Count == 1 && stack.Peek().Page.Tab.HasValue;

        /// Tab đang mở; null khi đang ở trang sâu hơn gốc (header có ‹ và tiêu đề) hoặc gốc không phải tab.
        internal HubTab? CurrentTab => TabsShown ? stack.Peek().Page.Tab : null;

        /// Id các mục của trang vừa dựng, theo thứ tự.
        internal List<string> SectionIds => sectionMarks.ConvertAll(mark => mark.Id);

        /// Row tiêu đề của mục có id hoặc tên này; null khi trang không có mục đó.
        internal DebugHubRow SectionHeaderRow(string key)
        {
            foreach (var mark in sectionMarks)
            {
                if (!string.Equals(mark.Id, key, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(mark.Title, key, StringComparison.OrdinalIgnoreCase)) continue;
                return mark.Header ? mark.Header.GetComponent<DebugHubRow>() : null;
            }
            return null;
        }

        /// Row này là tiêu đề một mục của trang vừa dựng.
        internal bool IsSectionHeader(DebugHubRow row) => row && sectionMarks.Exists(mark => mark.Header == row.transform);

        /// Mở nhóm có id hoặc tên này nếu nó đang thu gọn (mỗi lúc một nhóm). false khi không phải nhóm hoặc không có.
        internal bool OpenSection(string key)
        {
            foreach (var mark in sectionMarks)
            {
                if (!string.Equals(mark.Id, key, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(mark.Title, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (!mark.Group) return false;
                if (OpenGroup.Is(mark.Id)) return true;
                OpenGroup.Open(mark.Id);
                Refresh();
                return true;
            }
            return false;
        }

        #region Header

        /// Mọi thứ của header theo trang trên cùng, rồi xếp chỗ. Rebuild, mở/đóng tìm đều qua đây.
        private void ApplyHeader(DebugPage page)
        {
            EnsureChrome();
            var searching = page.Searchable && stack.Peek().SearchOpen;
            var tabbed = TabsShown;
            searchInput.gameObject.SetActive(searching);
            searchInput.SetTextWithoutNotify(query);
            title.gameObject.SetActive(!tabbed);
            title.text = page.Title;
            tabStrip.gameObject.SetActive(tabbed);
            if (tabbed) PaintTabs(page.Tab.Value);
            backButton.gameObject.SetActive(stack.Count > 1);
            // Trang Lệnh có ô tìm riêng dưới tab: kính lúp chỉ hiện lúc đang tìm, để đóng ô tìm.
            searchButton.gameObject.SetActive(page.Searchable && (!page.CommandBar || searching));
            moreButton.gameObject.SetActive(tabbed || page.Menu != null);
            PaintKeep(tabbed);
            searchBar.gameObject.SetActive(page.CommandBar && !searching);
            searchKeyHint.gameObject.SetActive(density == DebugHubDensity.Compact);
            RefreshLogBadge(true);
            ShowSubtitle(page.Subtitle);
            LayoutHeader(page);
        }

        private void EnsureChrome()
        {
            if (tabStrip) return;
            var header = (RectTransform)title.transform.parent;

            tabStrip = NewRect("Tabs", header);
            var row = tabStrip.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = (HubTab)i;
                tabs[i] = CloneBack("Tab " + HubTabs.Names[i], tabStrip, HubTabs.Names[i], TAB_FONT);
                tabs[i].onClick.AddListener(() => ShowTab(tab));
            }

            // Chấm đếm của nút Log cũ: dời sang tab Log, cạnh phải.
            var badge = (RectTransform)logBadge.transform.parent;
            badge.SetParent(tabs[(int)HubTab.Log].transform, false);
            badge.anchorMin = badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-14f, 0f);

            searchBar = CloneBack("SearchBar", header, "Tìm lệnh…", TAB_FONT);
            var hint = searchBar.GetComponentInChildren<TMP_Text>(true);
            hint.alignment = TextAlignmentOptions.MidlineLeft;
            hint.color = Palette.MutedColor;
            hint.rectTransform.offsetMin = new Vector2(104f, 0f);
            hint.rectTransform.offsetMax = new Vector2(-INSET, 0f);
            var lens = Instantiate(searchButton.GetComponentInChildren<DebugHubIcon>(true), searchBar.transform, false);
            lens.gameObject.SetActive(true);
            lens.raycastTarget = false;
            lens.color = Palette.MutedColor;
            var lensRect = lens.rectTransform;
            lensRect.anchorMin = lensRect.anchorMax = new Vector2(0f, 0.5f);
            lensRect.pivot = new Vector2(0.5f, 0.5f);
            lensRect.anchoredPosition = new Vector2(56f, 0f);
            lensRect.sizeDelta = new Vector2(64f, 64f);
            // Ô tìm của trang Lệnh mở bảng lệnh (tìm mờ, gõ luôn tham số); ô tìm trong header vẫn còn cho trang sâu hơn (kính lúp).
            searchBar.onClick.AddListener(() => OpenPalette());

            // Gợi ý phím ở mép phải ô tìm, chỉ ở Gọn (chuột, bàn phím).
            searchKeyHint = Instantiate(hint, searchBar.transform, false);
            searchKeyHint.name = "KeyHint";
            searchKeyHint.text = PaletteKeyHint;
            searchKeyHint.fontSize = CHIP_FONT * 0.9f;
            searchKeyHint.alignment = TextAlignmentOptions.MidlineRight;
            searchKeyHint.rectTransform.offsetMin = new Vector2(INSET, 0f);
            searchKeyHint.rectTransform.offsetMax = new Vector2(-INSET * 1.5f, 0f);

            EnsureKeepButton();
        }

        /// Phím mở bảng lệnh như hiện ở ô tìm: Cmd trên máy Apple, Ctrl nơi khác.
        internal static string PaletteKeyHint =>
            Application.platform is RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor or RuntimePlatform.IPhonePlayer
                ? "Cmd K"
                : "Ctrl K";

        /// Gợi ý phím trên ô tìm của trang Lệnh; null trước khi header dựng.
        internal TMP_Text SearchKeyHint => searchKeyHint;

        /// Nút nhân bản từ ‹: Image + Button + một chữ phủ kín nút. Listener lúc chạy không đi theo bản sao.
        private Button CloneBack(string name, Transform parent, string text, float fontSize)
        {
            var button = Instantiate(backButton, parent, false);
            button.name = name;
            button.gameObject.SetActive(true);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.text = text;
            label.enableAutoSizing = false;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return button;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private void PaintTabs(HubTab current)
        {
            for (var i = 0; i < tabs.Length; i++)
            {
                var on = i == (int)current;
                tabs[i].image.color = on ? Palette.Raised : Palette.Sunken;
                var label = tabs[i].GetComponentInChildren<TMP_Text>(true);
                label.color = on ? Palette.Text : Palette.MutedColor;
                label.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        /// Đổi tab = thay gốc stack (tab chỉ hiện ở gốc nên không có gì phía trên để mất). Tab Lệnh nhớ chỗ đang đọc;
        /// trang log tự lo vị trí của nó (bám log mới).
        internal void ShowTab(HubTab tab)
        {
            if (stack.Count == 0 || !IsOpen) return;
            if (stack.Count == 1 && stack.Peek().Page.Tab == tab) return;
            if (TabsShown && !stack.Peek().Page.IsLog)
                tabScroll[(int)stack.Peek().Page.Tab.Value] = scrollRect.verticalNormalizedPosition;
            stack.Clear();
            query = string.Empty;
            pendingQuery = null;
            var page = HubTabs.PageOf(tab);
            stack.Push(new PageState { Page = page, Scroll = page.IsLog ? 1f : tabScroll[(int)tab] });
            Rebuild();
            RestoreScroll(stack.Peek().Scroll);
        }

        /// Nút `⋯`. Ở gốc tab: thao tác của trang (nếu có) + mục của hub; trang khác: chỉ thao tác của trang.
        internal void OpenMenu()
        {
            if (stack.Count == 0) return;
            var page = stack.Peek().Page;
            var atRoot = TabsShown;
            if (!atRoot && page.Menu == null) return;
            Push(HubMenu.Page(page, atRoot));
        }

        /// Lỗi + cảnh báo Unity chưa xem, như ô đếm trên bong bóng (log native không tính). Ở tab Log thì ẩn: đang xem.
        private void RefreshLogBadge(bool force)
        {
            var seen = LogModel.Shared.Seen;
            var unseen = LogRecorder.CountOf(LogGroup.Error) - seen[(int)LogGroup.Error] +
                         LogRecorder.CountOf(LogGroup.Warning) - seen[(int)LogGroup.Warning];
            if (CurrentTab == HubTab.Log) unseen = 0;
            if (!force && unseen == badgeShown) return;
            badgeShown = unseen;
            logBadge.transform.parent.gameObject.SetActive(unseen > 0);
            if (unseen > 0) logBadge.text = LogText.Badge(unseen);
        }

        #endregion

        #region Content

        private readonly Vector3[] corners = new Vector3[4];

        /// Mép trên của một rect trong toạ độ của Content: đo vị trí mà không phụ thuộc pivot/anchor của row hay của hàng
        /// hai cột.
        private float LocalTop(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            return content.InverseTransformPoint(corners[1]).y;
        }

        /// Tiêu đề một mục của trang lệnh: tên, số mục, chevron (xuống = đang mở), sao nếu có. Trả true khi mục đang mở — người
        /// gọi dựng row bên trong ngay sau đó, nên row hẹp của hai mục không bao giờ ghép chung một hàng (tiêu đề là row rộng, cắt
        /// mạch ghép).
        ///
        /// Hai kiểu: mục cố định (Đã ghim, Gần đây) — tiêu đề mờ không nền, thu gọn nhớ theo máy (CollapsedSections); **nhóm lệnh**
        /// (<paramref name="group"/>) — dòng có nền như một row, mỗi lúc một nhóm mở (OpenGroup), <paramref name="summary"/> là
        /// trạng thái ngắn sau tên (vd. "Lv 12").
        ///
        /// <paramref name="muted"/>: tên nhóm mờ, không đậm (nhóm Hệ thống — của hub, không phải của game).
        internal bool AddSection(string id, string title, int count, bool? favorite = null, Action toggleFavorite = null,
            bool group = false, string summary = null, bool muted = false, bool reserveStar = false)
        {
            var collapsed = group ? !OpenGroup.Is(id) : CollapsedSections.Contains(id);
            var name = muted ? $"<color={Palette.MUTED}>{title}</color>" : $"<b>{title}</b>";
            var text = group
                ? name + (string.IsNullOrEmpty(summary)
                    ? string.Empty
                    : $"  <size=85%><color={Palette.MUTED}>{LogText.Escape(summary)}</color></size>")
                : $"<color={Palette.MUTED}><b>{title}</b></color>";
            var row = Spawn(navTemplate, text);
            row.label.textWrappingMode = TextWrappingModes.NoWrap;
            row.label.overflowMode = TextOverflowModes.Ellipsis;
            if (row.detail)
            {
                row.detail.text = count.ToString();
                row.detail.color = Palette.MutedColor;
            }
            // Mục cố định là tiêu đề, không phải một dòng: không nền (Image alpha 0 vẫn nhận chạm). Nhóm giữ nền của row: danh sách
            // nhóm thu gọn đọc như một danh sách bấm được.
            if (!group && row.TryGetComponent<Image>(out var background)) background.color = Color.clear;
            var chevron = row.transform.Find("Chevron");
            if (chevron)
            {
                chevron.localRotation = Quaternion.Euler(0f, 0f, collapsed ? 0f : -90f);
                if (chevron.TryGetComponent<TMP_Text>(out var arrow)) arrow.color = Palette.MutedColor;
            }
            FitRowColumns(row, true, true);
            anchors[id] = (RectTransform)row.transform;
            row.button.onClick.AddListener(() => ToggleKeeping(id, () =>
            {
                if (group) OpenGroup.Toggle(id);
                else CollapsedSections.Toggle(id);
            }));
            if (favorite == null && group && reserveStar && row.more)
            {
                // Nhóm không sao (Hệ thống) giữa các nhóm có sao: chừa đúng cột sao để số lệnh và chevron thẳng cột với dòng trên.
                row.more.gameObject.SetActive(true);
                row.more.interactable = false;
                if (row.more.TryGetComponent<TMP_Text>(out var blank))
                {
                    blank.text = string.Empty;
                    blank.raycastTarget = false;
                }
                FitRowColumns(row, true, true);
            }
            if (favorite != null)
            {
                // Đặc/rỗng chứ không chỉ khác màu: phân biệt được cả khi không nhìn ra màu.
                // Sao rỗng nhạt như ghim chưa ghim: mỗi dòng nhóm một sao rỗng sáng là cả cột icon chói mà chẳng nói gì.
                var starColor = favorite.Value ? Palette.FavoriteColor : Palette.MutedColor;
                if (!favorite.Value) starColor.a = RowPin.IDLE_ALPHA;
                AttachTrailingAction(favorite.Value ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star, starColor,
                    toggleFavorite);
            }
            sectionMarks.Add(new SectionMark(id, title, (RectTransform)row.transform, group));
            return !collapsed;
        }

        /// Tiêu đề khối **Nâng cao (n)** cuối một nhóm / trang thư mục (lệnh `.Advanced()`): chữ mờ, không nền, chevron. Mặc định thu
        /// gọn; mở thì nhớ theo máy (CollapsedSections, id <paramref name="id"/> = `&lt;id nhóm&gt;#advanced`). Không phải tiêu đề
        /// mục (không vào sectionMarks): row Nâng cao vẫn thuộc nhóm chứa nó. Trả true khi đang mở — người gọi dựng row bên trong.
        internal bool AddAdvanced(string id, int count)
        {
            var open = !CollapsedSections.Collapsed(id, true);
            var row = Spawn(navTemplate, $"<color={Palette.MUTED}>Nâng cao ({count})</color>");
            row.label.textWrappingMode = TextWrappingModes.NoWrap;
            row.label.overflowMode = TextOverflowModes.Ellipsis;
            if (row.TryGetComponent<Image>(out var background)) background.color = Color.clear;
            var chevron = row.transform.Find("Chevron");
            if (chevron)
            {
                chevron.localRotation = Quaternion.Euler(0f, 0f, open ? -90f : 0f);
                if (chevron.TryGetComponent<TMP_Text>(out var arrow)) arrow.color = Palette.MutedColor;
            }
            anchors[id] = (RectTransform)row.transform;
            row.button.onClick.AddListener(() => ToggleKeeping(id, () => CollapsedSections.Toggle(id)));
            return open;
        }

        /// Tiêu đề thu gọn được (mục, nhóm, Nâng cao) của trang đang dựng, theo id: bấm một cái thì nó đứng yên dưới ngón tay.
        private readonly Dictionary<string, RectTransform> anchors = new();

        /// Mở / thu một tiêu đề rồi dựng lại, **giữ tiêu đề đó đứng yên** trên màn hình; vừa mở thì cuộn thêm vừa đủ cho các row mới
        /// hiện (tiêu đề không trôi lên quá đỉnh). Refresh trơn giữ vị trí cuộn chuẩn hoá: trang chưa cuộn được thì vị trí đọc là 0
        /// (= đáy), mở một nhóm cho trang dài ra là nhảy xuống đáy, tiêu đề vừa bấm mất khỏi màn hình; nhóm phía trên thu lại cũng
        /// kéo tiêu đề đi.
        private void ToggleKeeping(string id, Action toggle)
        {
            var content = scrollRect.content;
            var had = anchors.TryGetValue(id, out var header) && header;
            var before = had ? LocalTop(header) : 0f;
            var offset = content.anchoredPosition.y;
            toggle();
            Refresh();
            if (!had || !anchors.TryGetValue(id, out header) || !header) return;

            var viewport = scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var max = Mathf.Max(0f, content.rect.height - viewport.rect.height);
            var top = LocalTop(header);
            // Content neo đỉnh: anchoredPosition.y = số đơn vị đã cuộn. Tiêu đề đứng yên khi khoảng từ đỉnh khung tới nó không đổi.
            var y = offset + before - top;
            var span = ExpandedSpan(id, header);
            if (span > 0f)
            {
                // Khoảng cách từ đỉnh khung tới tiêu đề, và tới đáy phần vừa mở: đáy lọt khỏi khung thì cuộn lên đúng phần thiếu, tối đa
                // tới khi tiêu đề chạm đỉnh khung.
                var headerFromTop = -top - y;
                var overflow = headerFromTop + span - viewport.rect.height;
                if (overflow > 0f) y += Mathf.Min(overflow, Mathf.Max(0f, headerFromTop));
            }
            scrollRect.StopMovement();
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
            SyncScrollbar();
        }

        /// Chiều cao từ đỉnh tiêu đề tới hết phần nó vừa mở: tới tiêu đề mục kế tiếp bên dưới (khối Nâng cao: tới nhóm kế tiếp), hoặc
        /// hết trang. 0 khi nó đang thu.
        private float ExpandedSpan(string id, RectTransform header)
        {
            var index = sectionMarks.FindIndex(mark => mark.Id == id);
            var open = index < 0 ? !CollapsedSections.Collapsed(id, true)
                : sectionMarks[index].Group ? OpenGroup.Is(id) : !CollapsedSections.Contains(id);
            if (!open) return 0f;
            var top = LocalTop(header);
            var end = -scrollRect.content.rect.height;
            foreach (var mark in sectionMarks)
            {
                if (!mark.Header) continue;
                var markTop = LocalTop(mark.Header);
                if (markTop < top - 1f && markTop > end) end = markTop;
            }
            return Mathf.Max(0f, top - end);
        }

        /// Dòng Gần đây: icon chạy lại ở đầu, tên màu accent như row chạy ngay. Luôn rộng cả hàng (nhãn kèm đối số).
        /// <paramref name="confirm"/> (lệnh `.Confirms()`): lần bấm đầu lên cò row, lần hai chạy lại.
        internal void AddRecent(string label, Action onClick, string description = null, bool confirm = false)
        {
            var row = Spawn(buttonTemplate, label, description);
            row.label.color = Palette.Accent;
            AttachLeadingIcon(row, DebugHubIcon.Symbol.Replay);
            row.button.onClick.AddListener(() => ArmOrRun(row, confirm, onClick));
        }

        private static void AttachLeadingIcon(DebugHubRow row, DebugHubIcon.Symbol symbol)
        {
            var lead = row.transform.Find(LEAD_ICON) as RectTransform;
            DebugHubIcon icon;
            if (!lead)
            {
                lead = NewRect(LEAD_ICON, row.transform);
                icon = lead.gameObject.AddComponent<DebugHubIcon>();
                icon.raycastTarget = false;
                lead.anchorMin = lead.anchorMax = new Vector2(0f, 0.5f);
                lead.pivot = new Vector2(0.5f, 0.5f);
                lead.sizeDelta = new Vector2(56f, 56f);
                lead.anchoredPosition = new Vector2(INSET + 28f, 0f);
            }
            else icon = lead.GetComponent<DebugHubIcon>();
            lead.gameObject.SetActive(true);
            icon.symbol = symbol;
            icon.color = Palette.Accent;
            var labelRect = row.label.rectTransform;
            labelRect.offsetMin = new Vector2(INSET + 76f, labelRect.offsetMin.y);
        }

        #endregion
    }
}
