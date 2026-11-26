using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Phần của panel dựng bằng code, không thêm vào prefab: ba tab ở header (Lệnh / Log / Công cụ, kèm chấm đếm trên
    /// Log), nút `⋯`, ô tìm và dải chip của trang Lệnh; trong nội dung là tiêu đề mục (thu gọn được) và dòng Gần đây.
    ///
    /// Tab, ô tìm và chip nhân bản từ nút ‹ của prefab: cùng nền, bo góc và font (HubFont đã gán cho mọi chữ của hub, kể cả
    /// nút đang tắt). Dựng một lần ở lần dựng trang đầu tiên chứ không ở Awake: Awake của panel không chạy ở EditMode.
    public partial class DebugHubPanel
    {
        /// Dải chip dưới ô tìm, trên canvas tham chiếu 1080 như mọi hằng layout khác.
        private const float RAIL_HEIGHT = 112f;
        private const float CHIP_PADDING = 30f;

        /// Chữ phụ (tab, chip, nút chọn trong row) không dưới ~0,8 lần nhãn row (54): nhỏ hơn thì trên khung điện thoại của Game
        /// view / giả lập chỉ còn 9–10 px.
        private const float TAB_FONT = 46f;
        private const float CHIP_FONT = 44f;

        /// Chip "đang đọc" = mục cuối cùng có tiêu đề đã lên tới mép trên vùng cuộn, chừa chừng này đơn vị.
        private const float RAIL_SPY_SLACK = 12f;

        /// Tên con của row mang icon đầu dòng (Gần đây). Reset tắt nó khi row về pool.
        internal const string LEAD_ICON = "Lead";

        private static readonly Color TabOn = new(0.157f, 0.208f, 0.282f);
        private static readonly Color TabOff = new(0.11f, 0.15f, 0.21f);
        private static readonly Color TabText = new(0.949f, 0.961f, 0.98f);
        private static readonly Color ChipOn = new(0.60f, 0.87f, 0.83f, 0.2f);

        private RectTransform tabStrip;
        private readonly Button[] tabs = new Button[HubTabs.Names.Length];
        private Button searchBar;
        private TMP_Text searchKeyHint;
        private ScrollRect rail;
        private RectTransform railContent;
        private readonly List<Button> chips = new();

        /// Tiêu đề các mục của trang đang dựng, theo thứ tự: chip nhảy tới, chip sáng theo mục đang đọc.
        private readonly List<SectionMark> sectionMarks = new();
        private readonly Vector3[] corners = new Vector3[4];
        private string activeChip;
        private float railSpyAt = float.NaN;
        private long badgeShown = -1;

        /// Vị trí cuộn của từng tab lúc rời nó: quay lại tab Lệnh là về đúng chỗ đang đọc.
        private readonly float[] tabScroll = { 1f, 1f, 1f };

        private readonly struct SectionMark
        {
            public readonly string Id;
            public readonly string Title;
            public readonly bool Favorite;
            public readonly RectTransform Header;

            /// Tiêu đề phụ trong một mục (thư mục tầng hai): chip đứng sau chip của mục cha.
            public readonly bool Sub;

            public SectionMark(string id, string title, bool favorite, RectTransform header, bool sub = false)
            {
                Id = id;
                Title = title;
                Favorite = favorite;
                Header = header;
                Sub = sub;
            }
        }

        /// Panel đang ở gốc một tab: header hiện ba tab thay cho tiêu đề.
        internal bool TabsShown => stack.Count == 1 && stack.Peek().Page.Tab.HasValue;

        /// Tab đang mở; null khi đang ở trang sâu hơn gốc (header có ‹ và tiêu đề) hoặc gốc không phải tab.
        internal HubTab? CurrentTab => TabsShown ? stack.Peek().Page.Tab : null;

        /// Id các mục của trang vừa dựng, theo thứ tự (cũng là thứ tự chip).
        internal List<string> SectionIds => sectionMarks.ConvertAll(mark => mark.Id);

        /// Chữ các chip đang hiện trên dải, theo thứ tự (chip của tiêu đề phụ có `› ` đầu). Test đọc.
        internal List<string> ChipLabels
        {
            get
            {
                var labels = new List<string>();
                foreach (var chip in chips)
                {
                    if (chip.gameObject.activeSelf) labels.Add(chip.GetComponentInChildren<TMP_Text>(true).text);
                }
                return labels;
            }
        }

        /// Mục có chip đang sáng; null khi trang không có dải chip.
        internal string ActiveSection => rail && rail.gameObject.activeSelf ? activeChip : null;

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
            rail.gameObject.SetActive(page.CommandBar && !searching);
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
            hint.color = Palette.ToColor(Palette.MUTED);
            hint.rectTransform.offsetMin = new Vector2(104f, 0f);
            hint.rectTransform.offsetMax = new Vector2(-INSET, 0f);
            var lens = Instantiate(searchButton.GetComponentInChildren<DebugHubIcon>(true), searchBar.transform, false);
            lens.gameObject.SetActive(true);
            lens.raycastTarget = false;
            lens.color = Palette.ToColor(Palette.MUTED);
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

            rail = BuildRail(header);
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
                tabs[i].image.color = on ? TabOn : TabOff;
                var label = tabs[i].GetComponentInChildren<TMP_Text>(true);
                label.color = on ? TabText : Palette.ToColor(Palette.MUTED);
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

        #region Rail

        /// Dải chip cuộn ngang: viewport là chính nó (RectMask2D), nền trong suốt để kéo được ở khe giữa hai chip.
        private ScrollRect BuildRail(RectTransform header)
        {
            var viewport = NewRect("Rail", header);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            railContent = NewRect("Chips", viewport);
            railContent.anchorMin = Vector2.zero;
            railContent.anchorMax = new Vector2(0f, 1f);
            railContent.pivot = new Vector2(0f, 0.5f);
            railContent.offsetMin = Vector2.zero;
            railContent.offsetMax = Vector2.zero;
            var group = railContent.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 12f;
            group.padding = new RectOffset(0, 0, 8, 8);
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
            railContent.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = railContent;
            return scroll;
        }

        /// Một chip cho mỗi mục vừa dựng. Gọi sau khi trang dựng xong; chip tái dùng theo thứ tự, thừa thì tắt.
        private void SyncRail()
        {
            if (!rail || !rail.gameObject.activeSelf) return;
            for (var i = 0; i < sectionMarks.Count; i++)
            {
                if (i == chips.Count)
                {
                    var created = CloneBack("Chip", railContent, string.Empty, CHIP_FONT);
                    created.gameObject.AddComponent<LayoutElement>();
                    chips.Add(created);
                }
                var chip = chips[i];
                chip.gameObject.SetActive(true);
                var label = chip.GetComponentInChildren<TMP_Text>(true);
                label.text = sectionMarks[i].Sub ? "› " + sectionMarks[i].Title : sectionMarks[i].Title;
                chip.GetComponent<LayoutElement>().preferredWidth = label.preferredWidth + CHIP_PADDING * 2f;
                chip.onClick.RemoveAllListeners();
                var id = sectionMarks[i].Id;
                chip.onClick.AddListener(() => ScrollToSection(id));
            }
            for (var i = sectionMarks.Count; i < chips.Count; i++) chips[i].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(railContent);
            activeChip = null;
        }

        /// Bấm chip: mục đang thu gọn thì mở ra, rồi cuộn cho tiêu đề mục lên mép trên. Mục cuối không lên tới mép trên
        /// (hết chỗ cuộn) thì chip vẫn sáng theo cú bấm, không theo vị trí.
        internal void ScrollToSection(string id)
        {
            if (CollapsedSections.Contains(id))
            {
                CollapsedSections.Set(id, false);
                Rebuild();
            }
            var index = sectionMarks.FindIndex(mark => mark.Id == id);
            if (index < 0) return;
            Highlight(index);
            var viewport = scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var scrollable = content.rect.height - viewport.rect.height;
            if (scrollable > 0f)
            {
                var offset = content.rect.yMax - LocalTop(sectionMarks[index].Header);
                RestoreScroll(1f - Mathf.Clamp01(offset / scrollable));
            }
            railSpyAt = content.anchoredPosition.y;
        }

        /// Chip sáng theo mục đang đọc. Chỉ tính lại khi vị trí cuộn đổi (hoặc vừa dựng trang).
        private void UpdateRailHighlight(bool force)
        {
            if (!rail || !rail.gameObject.activeSelf || sectionMarks.Count == 0) return;
            var y = content.anchoredPosition.y;
            if (!force && Mathf.Approximately(y, railSpyAt)) return;
            railSpyAt = y;

            var viewport = scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var top = LocalTop(viewport);
            var current = 0;
            for (var i = 0; i < sectionMarks.Count; i++)
            {
                if (!sectionMarks[i].Header || LocalTop(sectionMarks[i].Header) < top - RAIL_SPY_SLACK) break;
                current = i;
            }
            if (!force && sectionMarks[current].Id == activeChip) return;
            Highlight(current);
        }

        private void Highlight(int index)
        {
            activeChip = sectionMarks[index].Id;
            for (var i = 0; i < sectionMarks.Count && i < chips.Count; i++)
            {
                var on = i == index;
                chips[i].image.color = on ? ChipOn : TabOff;
                chips[i].GetComponentInChildren<TMP_Text>(true).color = on
                    ? AccentColor
                    : Palette.ToColor(sectionMarks[i].Favorite ? Palette.FAVORITE : Palette.MUTED);
            }
            RevealChip(index);
        }

        /// Dải chip tự cuộn cho chip đang sáng nằm trong khung.
        private void RevealChip(int index)
        {
            if (index >= chips.Count) return;
            var chip = (RectTransform)chips[index].transform;
            var width = ((RectTransform)rail.transform).rect.width;
            var left = chip.anchoredPosition.x - chip.rect.width * chip.pivot.x;
            var right = left + chip.rect.width;
            var scrolled = -railContent.anchoredPosition.x;
            if (left < scrolled) scrolled = left;
            else if (right > scrolled + width) scrolled = right - width;
            else return;
            rail.StopMovement();
            railContent.anchoredPosition = new Vector2(-Mathf.Max(0f, scrolled), railContent.anchoredPosition.y);
        }

        /// Mép trên của một rect trong toạ độ của Content: đo vị trí mà không phụ thuộc pivot/anchor của row hay của hàng
        /// hai cột.
        private float LocalTop(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            return content.InverseTransformPoint(corners[1]).y;
        }

        #endregion

        #region Content

        /// Tiêu đề một mục của trang lệnh: tên mờ, số mục, chevron (xuống = đang mở), sao nếu có. Bấm là thu gọn / mở,
        /// nhớ theo máy (CollapsedSections). Trả true khi mục đang mở — người gọi dựng row bên trong ngay sau đó, nên
        /// row hẹp của hai mục không bao giờ ghép chung một hàng (tiêu đề là row rộng, cắt mạch ghép).
        internal bool AddSection(string id, string title, int count, bool? favorite = null, Action toggleFavorite = null)
        {
            var collapsed = CollapsedSections.Contains(id);
            var row = Spawn(navTemplate, $"<color={Palette.MUTED}><b>{title}</b></color>");
            row.label.textWrappingMode = TextWrappingModes.NoWrap;
            row.label.overflowMode = TextOverflowModes.Ellipsis;
            if (row.detail)
            {
                row.detail.text = count.ToString();
                row.detail.color = Palette.ToColor(Palette.MUTED);
            }
            // Tiêu đề, không phải một dòng lệnh: không nền. Image vẫn nhận chạm (alpha 0 vẫn raycast).
            if (row.TryGetComponent<Image>(out var background)) background.color = Color.clear;
            var chevron = row.transform.Find("Chevron");
            if (chevron)
            {
                chevron.localRotation = Quaternion.Euler(0f, 0f, collapsed ? 0f : -90f);
                if (chevron.TryGetComponent<TMP_Text>(out var arrow)) arrow.color = Palette.ToColor(Palette.MUTED);
            }
            FitRowColumns(row, true, true);
            row.button.onClick.AddListener(() =>
            {
                CollapsedSections.Toggle(id);
                Refresh();
            });
            if (favorite != null)
            {
                // Đặc/rỗng chứ không chỉ khác màu: phân biệt được cả khi không nhìn ra màu.
                AttachTrailingAction(favorite.Value ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star,
                    Palette.ToColor(favorite.Value ? Palette.FAVORITE : Palette.MUTED), toggleFavorite);
            }
            sectionMarks.Add(new SectionMark(id, title, favorite == true, (RectTransform)row.transform));
            return !collapsed;
        }

        /// Tiêu đề phụ trong một mục: thư mục tầng hai dựng tại chỗ (`Cheat › Coin`). Row chữ nên cũng cắt mạch ghép cặp.
        /// Có <paramref name="id"/> thì nó là một chip trên dải (sau chip của mục cha), bấm là cuộn tới đây và chip sáng theo vị
        /// trí cuộn như tiêu đề mục — gốc như `Cheat` chứa mọi lệnh của game thì dải chỉ có chip của chính thư mục con.
        internal void AddSubheader(string title, int count, string id = null)
        {
            AddText($"<color={Palette.MUTED}><b>{title}</b>  <size=85%>{count}</size></color>");
            if (id == null || spawnedRows.Count == 0) return;
            sectionMarks.Add(new SectionMark(id, title, false, (RectTransform)spawnedRows[spawnedRows.Count - 1].transform, true));
        }

        /// Dòng Gần đây: icon chạy lại ở đầu, tên màu accent như row chạy ngay. Luôn rộng cả hàng (nhãn kèm đối số).
        /// <paramref name="confirm"/> (lệnh `.Confirms()`): lần bấm đầu lên cò row, lần hai chạy lại.
        internal void AddRecent(string label, Action onClick, string description = null, bool confirm = false)
        {
            var row = Spawn(buttonTemplate, label, description);
            row.label.color = AccentColor;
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
            icon.color = AccentColor;
            var labelRect = row.label.rectTransform;
            labelRect.offsetMin = new Vector2(INSET + 76f, labelRect.offsetMin.y);
        }

        #endregion
    }
}
