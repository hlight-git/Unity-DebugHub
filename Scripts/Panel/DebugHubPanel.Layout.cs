using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Layout của panel: header, khung window, scrollbar. Kích thước theo canvas tham chiếu 1080 — khớp prefab.
    ///
    /// Mật độ không đổi hằng nào ở đây: Gọn phóng to canvas tham chiếu (DebugHub đổi CanvasScaler, xem
    /// HubDensity.COMPACT_SCALE) nên mọi hằng đơn vị canvas tự nhỏ lại trên màn hình. Chỉ hai chỗ tính theo pixel thật
    /// phải biết mật độ: trần chiều rộng window và vùng bắt của thanh cuộn.
    public partial class DebugHubPanel
    {
        /// Header: hàng tiêu đề, cộng dòng address khi có, cộng ô tìm khi đang tìm.
        private const float HEADER_HEIGHT = 148f;
        private const float SUBTITLE_HEIGHT = 72f;
        private const float SEARCH_HEIGHT = 144f;

        /// Lề ngang chung của chữ trong header và trong row.
        private const float INSET = 28f;

        /// Từ trên xuống: hàng tiêu đề (hoặc hai tab ở gốc) + nút; dòng address; ô tìm (trang Lệnh: luôn có, là nút mở tìm
        /// khi chưa tìm).
        private void LayoutHeader(DebugPage page)
        {
            var header = (RectTransform)title.transform.parent;
            var hasSubtitle = !string.IsNullOrEmpty(page.Subtitle);
            var searching = page.Searchable && stack.Peek().SearchOpen;
            var searchRow = searching || page.CommandBar;
            var height = HEADER_HEIGHT + (hasSubtitle ? SUBTITLE_HEIGHT : 0f) + (searchRow ? SEARCH_HEIGHT : 0f);
            header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            header.anchoredPosition = new Vector2(0f, -height * 0.5f);

            var toolsWidth = 0f;
            var buttons = (RectTransform)searchButton.transform.parent;
            foreach (Transform child in buttons)
                if (child.gameObject.activeSelf) toolsWidth += LayoutUtility.GetPreferredWidth((RectTransform)child);
            buttons.anchorMin = buttons.anchorMax = Vector2.one;
            buttons.pivot = Vector2.one;
            buttons.anchoredPosition = new Vector2(-160f, -8f);
            buttons.sizeDelta = new Vector2(toolsWidth, 132f);

            var left = stack.Count > 1 ? 180f : 36f;
            var rect = title.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, -140f);
            rect.offsetMax = new Vector2(-172f - toolsWidth, -8f);

            // Hai tab chiếm đúng chỗ của tiêu đề, thấp hơn một chút để không dính mép trên window.
            if (tabStrip)
            {
                tabStrip.anchorMin = new Vector2(0f, 1f);
                tabStrip.anchorMax = Vector2.one;
                tabStrip.pivot = new Vector2(0.5f, 1f);
                tabStrip.offsetMin = new Vector2(left, -132f);
                tabStrip.offsetMax = new Vector2(-172f - toolsWidth, -16f);
            }

            var sub = subtitle.rectTransform;
            sub.anchorMin = new Vector2(0f, 1f);
            sub.anchorMax = Vector2.one;
            sub.offsetMin = new Vector2(INSET, -216f);
            sub.offsetMax = new Vector2(-INSET, -144f);

            // Ô tìm thật và nút mở tìm (trang Lệnh) cùng một chỗ: bấm nút là ô hiện ngay tại đó.
            PlaceSearchRow((RectTransform)searchInput.transform);
            if (searchBar) PlaceSearchRow((RectTransform)searchBar.transform);
            if (searchInput.placeholder is TMP_Text hint)
                hint.text = page.CommandBar ? "Tìm tất cả lệnh…" : $"Tìm trong {page.Title}…";
            searchButton.GetComponentInChildren<DebugHubIcon>(true).color =
                searching ? Palette.Accent : Palette.TextSoft;
            var viewport = (RectTransform)scrollRect.transform;
            var logBar = page.IsLog ? LogView.BAR_HEIGHT : 0f;
            viewport.offsetMax = new Vector2(viewport.offsetMax.x, -height - 12f - logBar);
            logView.PlaceBar(height);
        }

        private static void PlaceSearchRow(RectTransform field)
        {
            field.anchorMin = Vector2.zero;
            field.anchorMax = new Vector2(1f, 0f);
            field.offsetMin = new Vector2(INSET, 8f);
            field.offsetMax = new Vector2(-INSET, 140f);
        }

        private void ShowSubtitle(string address)
        {
            var has = !string.IsNullOrEmpty(address);
            subtitle.gameObject.SetActive(has);
            subtitle.text = has ? LogText.Escape(TailOf(address, 40)) : string.Empty;

        }

        /// Cắt từ đầu: `…RootScope[0].PlayerSave.Profile` nói được mình đang ở đâu, còn
        /// `#Harvest.RootScope[0].Player…` thì không.
        internal static string TailOf(string address, int max)
        {
            return address.Length <= max ? address : "…" + address.Substring(address.Length - max + 1);
        }

        /// Window hẹp hơn chừng này (đơn vị canvas, cùng thước với nhãn row 54) thì lưới Gọn về một cột: mỗi cột cần ~18 ký tự nhãn
        /// cộng công tắc. Đo theo đơn vị canvas chứ không theo pixel: đơn vị canvas đã theo cỡ chữ thật (HubScale), nên đây là số chữ
        /// vừa một cột. Khung điện thoại của Game view / giả lập (window ~1260) một cột; điện thoại thật dùng chuột, PC hai cột.
        internal const float GRID_MIN_WINDOW_WIDTH = 1400f;

        /// Ngưỡng đang dùng; test đặt 0 (lưới luôn bật) hoặc rất lớn (luôn một cột) vì canvas EditMode theo cỡ Game view.
        internal float GridMinWindowWidth { get; set; } = GRID_MIN_WINDOW_WIDTH;

        /// Bề rộng window sắp có (theo nấc và cạnh của ngăn kéo), đủ cho hai cột không. Canvas chưa có cỡ (chưa layout) thì coi là đủ.
        private bool WideEnoughForGrid()
        {
            if (((RectTransform)transform).rect.width <= 0f) return true;
            return PlannedWindowSize().x >= GridMinWindowWidth;
        }

        /// Xếp ngăn kéo (window neo cạnh, cỡ theo nấc — không co theo nội dung, để panel không nhảy khi đổi trang) rồi dựng layout
        /// của nội dung theo bề ngang mới.
        private void FitWindowToContent()
        {
            fittedCanvasSize = ((RectTransform)transform).rect.size;
            fittedSafeArea = HubScreen.SafeArea;
            DockSheet();

            // Hai lần: pass đầu áp chiều rộng cho row, pass sau mới đo được chiều cao của row mà
            // chiều cao phụ thuộc chiều rộng (text wrap). Đo một lần thì page Help co lại còn vài dòng
            // vì text được đo ở width của template. Row cao theo label cũng phải nằm giữa hai pass đó.
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            // Row inline có nhãn quá hẹp: khối điều khiển xuống dòng (cần bề ngang thật, nên sau lượt layout đầu; trước dải chip).
            StackInlineRows();
            // Dải chip xếp theo bề ngang row vừa có, trước khi đo nhãn: nhãn đo trong phần row còn lại phía trên dải.
            FlowStrips();
            GrowRowsToLabel();
            // Hàng hai cột cao theo row cao hơn trong nó — sau khi row đã cao theo label.
            FitPairHeights();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            SyncScrollbar();
        }

        /// Đo theo content đang gắn vào ScrollRect, không theo field `content`: trang log thay content bằng
        /// danh sách của nó và gọi lại đây mỗi lần danh sách đổi chiều cao.
        internal void SyncScrollbar()
        {
            if (!scrollRect.verticalScrollbar) return;
            var viewport = scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            var bar = scrollRect.verticalScrollbar;
            // Giữ track nhìn mảnh nhưng vùng bắt ngón tay đạt tối thiểu 44 px thật (Gọn: 24 px, chuột trỏ chính xác).
            // Chỉ tăng RectTransform sẽ biến scrollbar thành một cột màu dày; raycastPadding cho cùng khả năng kéo mà
            // không đổi hình.
            if (bar.TryGetComponent<Graphic>(out var hitGraphic))
            {
                var canvas = bar.GetComponentInParent<Canvas>();
                var scale = canvas ? canvas.scaleFactor : 1f;
                var visualWidth = ((RectTransform)bar.transform).rect.width;
                var requiredWidth = HubDensity.HitPixelsOf(density) / Mathf.Max(0.01f, scale);
                var padding = Mathf.Max(0f, (requiredWidth - visualWidth) * 0.5f);
                hitGraphic.raycastPadding = new Vector4(padding, 0f, padding, 0f);
            }
            var shown = scrollRect.content;
            var visible = shown.rect.height > viewport.rect.height + 1f;
            bar.gameObject.SetActive(visible);
            // Chiều dài tối thiểu của tay cầm nằm ở prefab (handle +96, Sliding Area −96): ScrollRect tự ghi
            // size mỗi lần cuộn/dựng layout nên một sàn đặt ở đây sẽ bị đè ngay.
            bar.size = Mathf.Clamp01(viewport.rect.height / Mathf.Max(1f, shown.rect.height));
            bar.SetValueWithoutNotify(scrollRect.verticalNormalizedPosition);
        }

        /// Row nào có label wrap quá chỗ dành cho nó (tên + description) thì cao thêm đúng phần thiếu. Template giữ nguyên chiều
        /// cao một dòng nên row không có description không đổi gì.
        ///
        /// Dòng phụ (mô tả / trạng thái) không bao giờ dài cả đoạn: Gọn **một** dòng, Thoáng tối đa **hai**, phần thừa cắt `…` (TMP
        /// Ellipsis trên đúng chiều cao đó). Mô tả đầy đủ ở tooltip (Gọn) và menu giữ dòng. Row bị cắt (hoặc dòng phụ là trạng thái
        /// khác mô tả) được đánh dấu cần tooltip.
        private void GrowRowsToLabel()
        {
            var descriptionLines = density == DebugHubDensity.Compact ? 1 : 2;
            foreach (var row in spawnedRows)
            {
                if (!row || !row.label) continue;

                var label = row.label;
                var wanted = label.preferredHeight;
                if (!string.IsNullOrEmpty(row.Secondary) && label.textWrappingMode != TextWrappingModes.NoWrap && row.LabelOnly != null)
                {
                    var limit = label.GetPreferredValues(row.LabelOnly + DescriptionSample(descriptionLines),
                        label.rectTransform.rect.width, 0f).y;
                    if (wanted > limit + 1f)
                    {
                        wanted = limit;
                        label.overflowMode = TextOverflowModes.Ellipsis;
                        row.TooltipNeeded = true;
                    }
                }
                // Row hẹp (nhãn và dòng phụ chung một dòng, cắt `…`): cần tooltip khi chữ dài hơn row.
                else if (!string.IsNullOrEmpty(row.Secondary) && label.preferredWidth > label.rectTransform.rect.width + 1f)
                    row.TooltipNeeded = true;
                if (!string.IsNullOrEmpty(row.Tooltip) && row.Tooltip != row.Secondary) row.TooltipNeeded = true;

                var extra = wanted - label.rectTransform.rect.height;
                if (extra <= 1f) continue;

                // Label bị một layout group trong row điều khiển (row input) thì phải nới cả nó,
                // không thì row cao ra nhưng chữ vẫn bị cắt.
                if (label.TryGetComponent<LayoutElement>(out var labelElement))
                    labelElement.preferredHeight = wanted;

                // Sửa thẳng sizeDelta chứ không phải LayoutElement.preferredHeight: layout group của
                // content để ChildControlHeight = 0 nên nó lấy sizeDelta của row, không nhìn LayoutElement.
                var rect = (RectTransform)row.transform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, rect.sizeDelta.y + extra);
            }
        }

        /// Đuôi mẫu để đo chiều cao "nhãn + n dòng phụ" (cùng cỡ chữ với dòng phụ thật). Chữ mẫu có dấu chồng trên và chân dưới: TMP
        /// cao dòng theo chữ cao nhất trong dòng, mẫu thấp hơn chữ thật thì mô tả ngắn có dấu cũng bị coi là tràn.
        private static string DescriptionSample(int lines) => lines <= 1
            ? $"\n<size={DescriptionSize}>Ặgỷ</size>"
            : $"\n<size={DescriptionSize}>Ặgỷ\nẶgỷ</size>";
    }
}
