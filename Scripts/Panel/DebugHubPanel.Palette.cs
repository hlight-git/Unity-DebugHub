using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// Bảng lệnh (<see cref="CommandPalette"/>) dựng từ chính các mảnh của panel: nền của window, ô nhập của row, nút nhân bản từ ‹
    /// (font của hub đi theo). Nằm trên canvas của hub, cạnh panel chứ không trong panel: mở được khi panel đóng.
    public partial class DebugHubPanel
    {
        private const float PALETTE_NAME_FONT = 40f;
        private const float PALETTE_DETAIL_FONT = 34f;
        private const float PALETTE_SMALL_FONT = 30f;
        private const float PALETTE_DETAIL_WIDTH = 300f;

        private CommandPalette palette;

        /// Bảng lệnh; dựng lần đầu có người hỏi.
        internal CommandPalette PaletteBox => palette ? palette : palette = BuildPalette();

        internal bool PaletteOpen => palette && palette.IsOpen;

        /// Mở bảng lệnh. <paramref name="typed"/>: phím vừa mở nó (`/`, `k`), để không lọt vào ô gõ.
        internal void OpenPalette(char typed = '\0')
        {
            Preparing?.Invoke();
            PaletteBox.Open(typed);
        }

        /// DebugHub gắn: font và mật độ của hub, áp trước khi bảng lệnh hiện — hub có thể chưa hiện lần nào trong phiên (bong bóng ẩn).
        internal Action Preparing { get; set; }

        internal void ClosePalette()
        {
            if (palette) palette.Close();
        }

        /// DebugHub gắn: hub đang ẩn (`hub.hide`) thì hiện lại trước khi mở panel bằng phím / bảng lệnh.
        internal Action Revealing { get; set; }

        /// Mở panel (nếu đang đóng) ở gốc tab <paramref name="tab"/>.
        internal void OpenTab(HubTab tab)
        {
            if (!IsOpen)
            {
                Revealing?.Invoke();
                Show(CommandsPage.Root());
            }
            ShowTab(tab);
        }

        /// Mở panel (nếu đang đóng) rồi đẩy <paramref name="page"/> lên.
        internal void OpenPage(DebugPage page)
        {
            if (!IsOpen)
            {
                Revealing?.Invoke();
                Show(CommandsPage.Root());
            }
            Push(page);
        }

        private CommandPalette BuildPalette()
        {
            var parent = transform.parent ? transform.parent : transform;
            var root = NewRect("DebugHub Palette", parent);
            Stretch(root);
            root.gameObject.SetActive(false);
            var created = root.gameObject.AddComponent<CommandPalette>();

            // Nền: bấm ra ngoài hộp là đóng. Con riêng, không phải root: chạm vào hộp nổi lên root thì không đụng nút này.
            var backdrop = NewRect("Backdrop", root);
            Stretch(backdrop);
            backdrop.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(created.Close);

            var box = NewRect("Box", root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
            box.pivot = new Vector2(0.5f, 1f);
            var background = box.gameObject.AddComponent<Image>();
            if (window.TryGetComponent<Image>(out var windowImage))
            {
                background.sprite = windowImage.sprite;
                background.type = windowImage.type;
                background.pixelsPerUnitMultiplier = windowImage.pixelsPerUnitMultiplier;
                background.color = windowImage.color;
            }
            else background.color = new Color(0.09f, 0.12f, 0.17f, 0.98f);
            var column = box.gameObject.AddComponent<VerticalLayoutGroup>();
            var pad = Mathf.RoundToInt(CommandPalette.PADDING);
            column.padding = new RectOffset(pad, pad, pad, pad);
            column.spacing = 8f;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var field = CloneInput("Input", box);
            field.contentType = TMP_InputField.ContentType.Standard;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = 0;
            field.onFocusSelectAll = false;
            field.restoreOriginalTextOnEscape = false;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            if (field.placeholder is TMP_Text placeholder)
            {
                placeholder.text = CommandPalette.PLACEHOLDER;
                placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            }
            Fix(field.gameObject, CommandPalette.INPUT_HEIGHT);

            var viewport = NewRect("List", box);
            viewport.gameObject.AddComponent<RectMask2D>();
            // Nền trong suốt: kéo cuộn được ở khe giữa hai dòng.
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var listLayout = viewport.gameObject.AddComponent<LayoutElement>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            var items = NewRect("Items", viewport);
            items.anchorMin = new Vector2(0f, 1f);
            items.anchorMax = Vector2.one;
            items.pivot = new Vector2(0.5f, 1f);
            items.offsetMin = items.offsetMax = Vector2.zero;
            var list = items.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = CommandPalette.SPACING;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            items.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = items;

            var hints = PaletteText(box, "Hints");
            Fix(hints.gameObject, CommandPalette.FOOTER_HEIGHT);
            hints.alignment = TextAlignmentOptions.MidlineLeft;

            created.Init(this, root, box, field, scroll, listLayout, hints, PaletteRow, PaletteText);
            return created;
        }

        /// Một dòng của bảng: nút nhân bản từ ‹ (nền trong suốt tới khi được chọn), tên bên trái, chữ phụ bên phải.
        private CommandPalette.PaletteRow PaletteRow(Transform parent)
        {
            var button = CloneBack("Item", parent, string.Empty, PALETTE_NAME_FONT);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.image.color = Color.clear;
            var name = button.GetComponentInChildren<TMP_Text>(true);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            name.richText = true;
            var nameRect = name.rectTransform;
            nameRect.anchorMin = Vector2.zero;
            nameRect.anchorMax = Vector2.one;
            nameRect.offsetMin = new Vector2(INSET, 0f);
            nameRect.offsetMax = new Vector2(-(INSET + PALETTE_DETAIL_WIDTH), 0f);

            var detail = Instantiate(name, button.transform, false);
            detail.name = "Detail";
            detail.fontSize = PALETTE_DETAIL_FONT;
            detail.alignment = TextAlignmentOptions.MidlineRight;
            var detailRect = detail.rectTransform;
            detailRect.anchorMin = new Vector2(1f, 0f);
            detailRect.anchorMax = Vector2.one;
            detailRect.pivot = new Vector2(1f, 0.5f);
            detailRect.offsetMin = new Vector2(-(INSET + PALETTE_DETAIL_WIDTH), 0f);
            detailRect.offsetMax = new Vector2(-INSET, 0f);

            Fix(button.gameObject, CommandPalette.ITEM_HEIGHT);
            var layout = button.GetComponent<LayoutElement>();
            return new CommandPalette.PaletteRow { Button = button, Name = name, Detail = detail, Layout = layout };
        }

        /// Chữ nhỏ mờ (tiêu đề nhóm, gợi ý phím, dòng "không có lệnh khớp"): nhân bản nhãn của nút ‹ để mang font của hub.
        private TMP_Text PaletteText(Transform parent, string name)
        {
            var source = backButton.GetComponentInChildren<TMP_Text>(true);
            var text = Instantiate(source, parent, false);
            text.name = name;
            text.gameObject.SetActive(true);
            text.enableAutoSizing = false;
            text.fontSize = PALETTE_SMALL_FONT;
            text.fontStyle = FontStyles.Normal;
            text.color = Palette.ToColor(Palette.MUTED);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.margin = new Vector4(INSET, 0f, INSET, 0f);
            Fix(text.gameObject, CommandPalette.GROUP_HEIGHT);
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Fix(GameObject go, float height)
        {
            if (!go.TryGetComponent<LayoutElement>(out var element)) element = go.AddComponent<LayoutElement>();
            element.preferredHeight = element.minHeight = height;
        }
    }
}
