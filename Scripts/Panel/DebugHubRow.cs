using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Phần gắn thêm vào row sau Add* (Attach*, More). Lượt vá so phần có sẵn với phần được gắn lại để biết cấu trúc có đổi.
    [Flags]
    internal enum RowPart : byte
    {
        None = 0,
        More = 1,
        Swatch = 2,
        Chips = 4,
        Pin = 8,
        Grip = 16,
    }

    /// Một row của panel: element nền + tham chiếu tới phần con, để panel và test khỏi tra theo tên. Phần nào row không
    /// có thì null (row text không có button, row nav không có input…).
    public sealed class DebugHubRow : VisualElement
    {
        public Label label;
        public Button button;
        public Toggle toggle;
        public TextField input;

        /// Chữ phụ: dưới nhãn (giá trị, tên object), hoặc cùng dòng bên phải khi ngắn (số command trong thư mục).
        public Label detail;

        /// Núm của switch, con của checkmark; USS dời nó theo trạng thái :checked.
        public VisualElement knob;

        /// Nút `…` mở page Thao tác, hoặc nút icon (sao yêu thích) — chỉ có khi được gắn.
        public Button more;

        /// Cột chữ (nhãn + chữ phụ dưới nhãn).
        internal VisualElement column;

        // Vá tại chỗ (spec ⑦): khoá để lượt vá nhận ra row cũ, và hành động hiện tại — element gọi qua các field này nên
        // lượt vá chỉ gán lại, không đăng ký lại sự kiện.
        internal string kind;
        internal string key;

        /// Vừa tạo trong lượt này (dựng mới, hoặc row tạm của lượt vá đã lệch): chưa có phần gắn thêm nào để so.
        internal bool fresh;

        internal Action onClick;

        /// Row lên cò được (AddAction, AddRecent): cò và hành động của lượt mới nhất, hàm bấm tạo một lần (ArmOnClick).
        internal bool armConfirm;
        internal Action armAction;
        internal Action armClick;

        /// Nút `…` của row giá trị (AttachActions): đích của lượt mới nhất, hàm mở trang Thao tác tạo một lần.
        internal ValueNode actionsNode;
        internal object actionsCurrent;
        internal Action<DebugNode, string[]> actionsRun;
        internal Action openActions;

        /// Công tắc của ô bool (AddField): hàm gạt tạo một lần.
        internal Action<bool> fieldToggle;

        /// Chip đặt sẵn của row giá trị (AttachValuePresets): node / chip / hàm gán của lượt mới nhất, hàm bấm tạo một lần.
        internal ValueNode presetNode;
        internal System.Collections.Generic.IReadOnlyList<NodePreset> presets;
        internal Action<string> presetSubmit;
        internal Action<int> pressPreset;

        /// Hàng chip bộ ghim (AddChipRow): tên đang hiện (chưa Escape), chip đang chọn, hàm chọn của lượt mới nhất, hàm bấm tạo một lần.
        internal string[] chipLabels;
        internal int chipSelected;
        internal Action<int> chipPick;
        internal Action<int> chipPress;
        internal Action<bool> onToggle;
        internal Action onMore;
        internal FieldState field;

        /// Ô màu (AttachSwatch) và ô chứa widget (AddWidget) — chỉ có ở row tương ứng.
        internal VisualElement swatch;
        internal VisualElement widgetContent;

        /// Chữ phụ ngắn cùng dòng (true) hay dài dưới nhãn: đổi kiểu là cấu trúc đổi.
        internal bool detailCompact;

        /// Phần gắn thêm lượt này đã gắn lại (<see cref="Touch"/>). Lượt vá: phần có sẵn (<see cref="Present"/>) mà lượt này không
        /// gắn là cấu trúc đổi (DebugHubPanel.Settle). Prepare xoá về None mỗi lượt.
        internal RowPart touched;

        /// Attach* / More gọi khi gắn (hay gắn lại) phần của nó.
        internal void Touch(RowPart part) => touched |= part;

        /// Phần gắn thêm row đang có, suy từ chính element — không có cờ riêng nào phải nhớ đặt. Thêm phần mới: thêm vào
        /// <see cref="RowPart"/> và vào đây.
        internal RowPart Present =>
            (more != null ? RowPart.More : RowPart.None) |
            (swatch != null ? RowPart.Swatch : RowPart.None) |
            (Chips != null && Chips.Count > 0 ? RowPart.Chips : RowPart.None) |
            (Pin != null ? RowPart.Pin : RowPart.None) |
            (grip != null ? RowPart.Grip : RowPart.None);

        /// Panel dựng row này: hover / tooltip / `…` theo chuột báo về nó.
        internal DebugHubPanel owner;

        /// Nhãn không kèm dòng phụ, và dòng phụ (mô tả / trạng thái `.Shows()`) như Add* nhận. Panel đo hai phần riêng để cắt dòng
        /// phụ còn một dòng (Gọn) / hai dòng (Thoáng).
        internal string LabelOnly { get; set; }

        /// Chữ nhãn đã ghép lần trước và các phần làm ra nó (DebugHubPanel.Described): lượt vá cùng phần thì khỏi ghép lại.
        internal readonly struct DescribedText
        {
            internal readonly string Label;
            internal readonly string Description;
            internal readonly bool Narrow;
            internal readonly string Dim;
            internal readonly string Text;

            internal DescribedText(string label, string description, bool narrow, string dim, string text)
            {
                Label = label;
                Description = description;
                Narrow = narrow;
                Dim = dim;
                Text = text;
            }
        }

        internal DescribedText described;

        /// Chữ đã ghép của row tiêu đề (DebugHubPanel.Header) và thứ nó ghép từ: kiểu, tên, trạng thái, số, màu mờ của theme. Name =
        /// tên đã ghép, Open = tên + phần mở của trạng thái + `<noparse>` (null: kiểu không có trạng thái), Text = nhãn hiện, CountText = chữ số (null ở
        /// khối Nâng cao — số nằm trong nhãn).
        internal readonly struct HeaderText
        {
            internal readonly int Style;
            internal readonly string Title;
            internal readonly string Summary;
            internal readonly int Count;
            internal readonly string Muted;
            internal readonly string Name;
            internal readonly string Open;
            internal readonly string Text;
            internal readonly string CountText;

            internal HeaderText(int style, string title, string summary, int count, string muted, string name, string open, string text,
                string countText)
            {
                Style = style;
                Title = title;
                Summary = summary;
                Count = count;
                Muted = muted;
                Name = name;
                Open = open;
                Text = text;
                CountText = countText;
            }

            /// Cùng tiêu đề, trạng thái mới.
            internal HeaderText WithSummary(string summary, string text) =>
                new(Style, Title, summary, Count, Muted, Name, Open, text, CountText);
        }

        internal HeaderText header;

        /// Row copy (DebugHubPanel.AddCopyRow): nhãn / giá trị của lượt mới nhất và hàm bấm tạo một lần.
        internal string copyLabel;
        internal string copyValue;
        internal Action copyClick;

        /// Row chevron (DebugHubPanel.Navigation): trang của lượt mới nhất và hàm bấm tạo một lần.
        internal DebugPage navPage;
        internal Action navClick;

        /// Row chọn (DebugHubPanel.AddChoice): lựa chọn / giá trị / hàm đổi của lượt mới nhất, trang chọn tạo một lần (đọc các field
        /// này lúc dựng), và chữ "nhãn: giá trị" đã ghép.
        internal IReadOnlyList<string> choiceOptions;
        internal string choiceCurrent;
        internal Action<string> choiceChanged;
        internal DebugPage? choicePage;
        internal string choiceText;
        internal string choiceTextLabel;
        internal string choiceTextCurrent;

        /// Ghim chết (DebugHubPanel.AddDeadPin): nhãn gạch ngang đã ghép và màu mờ lúc ghép.
        internal string deadText;
        internal string deadMuted;

        /// Số ghim trước nhãn (Gọn, DebugHubPanel.AttachPinOrder): nhãn gốc, số, và chuỗi đã ghép của hai thứ đó.
        internal string badgeBase;
        internal string badge;
        internal string badgeText;

        /// Tiêu đề là nhóm lệnh (mở / thu qua OpenGroup) hay không (CollapsedSections); hàm bấm của tiêu đề, tạo một lần.
        internal bool headerGroup;
        internal Action headerToggle;
        internal string Secondary { get; set; }

        /// Mô tả đầy đủ cho tooltip (Gọn) và dòng đầu của menu giữ dòng. NodeRenderer đặt mô tả của node (dòng phụ có thể là trạng
        /// thái).
        internal string Tooltip { get; set; }

        /// Dòng phụ đang bị cắt `…` (đo sau layout, xem DebugHubPanel.ClampLabel), và số dòng phụ tối đa của lần đo đó (theo mật độ).
        internal bool Clamped { get; set; }
        internal int clampLines;

        /// Row không sáng khi rê (dòng chữ, hàng chip bộ ghim): không phải một dòng bấm được.
        internal bool noHover;

        /// Row hẹp của lưới hai cột (Gọn, trang lưới): nhãn và mô tả chung một dòng cắt `…`. Gán lúc lấy row, đổi là cấu trúc đổi.
        internal bool Narrow { get; set; }

        /// Row phải của một cặp hai cột: không thụt (đã nằm nửa bên phải, thêm lề chỉ làm nhãn ngắn đi).
        internal bool PairRight { get; set; }

        /// Chevron của tiêu đề mục / khối Nâng cao (icon vẽ: ⌄ mở, xoay thành › khi thu); null ở row khác.
        internal DebugHubIcon chevron;

        /// Icon đầu dòng (dòng Gần đây: chạy lại); null ở row khác.
        internal DebugHubIcon lead;

        /// Biểu tượng ghim cuối row (DebugHubPanel.AttachPin); null ở row không ghim được (thư mục, chữ, tiêu đề mục).
        internal RowPin Pin { get; set; }

        /// Tay nắm kéo xếp ở đầu row của mục Đã ghim (DebugHubPanel.AttachPinOrder); null ở row khác.
        internal VisualElement grip;
        internal PinGrip gripHandle;

        /// Tooltip có gì để nói: dòng phụ bị cắt, hoặc khác mô tả (trạng thái `.Shows()`).
        internal bool TooltipNeeded =>
            !string.IsNullOrEmpty(Tooltip) && (Clamped || Tooltip != Secondary);

        /// Nút `…` chỉ hiện khi rê chuột lên row (Gọn, có chuột thật). Cột của nó vẫn chừa chỗ: row không nhảy.
        internal bool MoreOnHover { get; set; }

        /// Chuột đang rê trên row (chỉ Gọn): nền sáng hơn.
        internal bool Lit { get; private set; }

        /// Số bậc thụt lề (row trong nhóm đang mở: 1, trong khối Nâng cao của nhóm: 2).
        internal int Indent { get; private set; }
        private VisualElement guide;

        /// Lớp nền đỏ của row đang lên cò (`.Confirms()`, xem Arming) và lớp loé sau khi chạy.
        private VisualElement armedOverlay;
        internal FlashOverlay flash;

        /// Điều khiển nhập ngay trên row (−/+, nút chọn, ô đối số + ▶); null ở row thường.
        internal InlineControls Inline { get; set; }

        /// Dải chip dưới nhãn (nút đặt sẵn, hàng chọn tham số cuối) hoặc cả row là dải chip (bộ ghim); null khi không có.
        internal ChipStrip Chips { get; set; }

        /// Row đang lên cò (nền đỏ).
        internal bool Armed => armedOverlay != null && armedOverlay.Shown();

        /// Row vừa loé và lớp loé còn đang mờ dần.
        internal bool Flashing => flash != null && flash.Playing;

        /// Trạng thái ô nhập: giá trị đang chốt (khỏi chốt trùng), kiểu, callback mới nhất.
        internal sealed class FieldState
        {
            public string label;
            public Type type;
            public string current;
            public bool allowVars;
            public bool liveCheck;
            public Action<string> onChanged;
            public Action<string> onSubmit;

            /// Lần kiểm (tô đỏ) gần nhất của chữ game đưa: chữ, kiểu, có nhận biến không, và kết quả. Cùng cả ba thì lượt vá khỏi
            /// TryParse lại (plan 7.5: Color / Vector tách chuỗi, giá trị đóng hộp).
            public string checkedText;
            public Type checkedType;
            public bool checkedVars;
            public bool checkedValid;
        }

        internal DebugHubRow(string kind)
        {
            AddToClassList("row");
            if (kind != null) AddToClassList("row--" + kind);
            // Hover chỉ ở Gọn và chỉ chuột: trên màn chạm "enter" tới cùng lúc nhấn mà không có "leave" tới lần chạm sau, row sẽ
            // sáng kẹt (không dùng :hover của USS vì cùng lý do). Panel quyết định có sáng không (mật độ).
            RegisterCallback<PointerEnterEvent>(e =>
            {
                if (e.pointerType != PointerType.touch) Light();
            });
            RegisterCallback<PointerLeaveEvent>(_ => Unlight());
            RegisterCallback<PointerDownEvent>(_ => owner?.HideTooltip(), TrickleDown.TrickleDown);
        }

        /// Chuột vào row. Chỉ sáng khi panel đang ở Gọn; `…` ẩn-khi-không-rê hiện ra, tooltip hẹn giờ.
        internal void Light()
        {
            if (Lit || noHover || owner == null || !owner.HoverEnabled) return;
            Lit = true;
            AddToClassList("row--lit");
            RefreshMore();
            owner.HoverRow(this, true);
        }

        internal void Unlight()
        {
            if (!Lit) return;
            Lit = false;
            RemoveFromClassList("row--lit");
            RefreshMore();
            owner?.HoverRow(this, false);
        }

        /// `…` của row MoreOnHover: hiện khi rê hoặc khi là dòng chọn bằng phím. visibility chứ không display: cột vẫn chừa chỗ, row
        /// không nhảy khi rê.
        internal void RefreshMore()
        {
            if (more == null) return;
            more.style.visibility = MoreOnHover && !Lit && !KeyFocused ? Visibility.Hidden : StyleKeyword.Null;
        }

        /// Dòng đang chọn bằng bàn phím (DebugHubPanel.Keys): viền accent bốn cạnh.
        internal bool KeyFocused { get; private set; }

        private VisualElement ring;

        /// Viền chọn đang hiện (test).
        internal bool RingShown => ring != null && ring.Shown() && ring.parent == this;

        /// Bật / tắt viền chọn: lớp con riêng phủ cả row (absolute, không nhận chạm, không phải ô của hàng flex), luôn là con cuối để
        /// nằm trên nền row, lớp lên cò / loé, tay nắm. Tạo lần đầu, lần sau bật / tắt.
        internal void SetKeyFocus(bool on)
        {
            KeyFocused = on;
            if (on)
            {
                if (ring == null)
                {
                    ring = new VisualElement { name = DebugHubPanel.FOCUS_RING, pickingMode = PickingMode.Ignore };
                    ring.AddToClassList("row__focus");
                    Add(ring);
                }
                ring.Show(true);
                ring.BringToFront();
            }
            else ring?.Show(false);
            RefreshMore();
        }

        /// Thụt <paramref name="depth"/> bậc: nội dung dời vào, nền giữ cả hàng; vạch dọc mờ ở bậc sâu nhất để mắt thấy row thuộc
        /// tiêu đề phía trên. Gán lại mỗi lượt (dựng hay vá) — cùng bậc thì không đổi gì. Tối đa 3 bậc có lề riêng (sâu hơn giữ bậc 3).
        internal void SetIndent(int depth)
        {
            if (Indent == depth) return;
            Indent = depth;
            // Lề trái theo class (USS): row có nút chính (lề của nó nằm trong row__main) và row tự đệm 28 (chữ, công tắc, ô nhập,
            // inline…) cộng bậc thụt vào lề khác nhau — style inline sẽ đè mất lề 28 của loại sau.
            for (var i = 1; i <= 3; i++) EnableInClassList("row--indent" + i, Math.Min(depth, 3) == i);
            // display qua style chỉ để tắt; bật thì trả về USS (dòng chữ không nền ẩn vạch bằng USS).
            if (depth <= 0)
            {
                if (guide != null) guide.style.display = DisplayStyle.None;
                return;
            }
            if (guide == null)
            {
                guide = new VisualElement { name = "IndentGuide", pickingMode = PickingMode.Ignore };
                guide.AddToClassList("row__guide");
                Insert(0, guide);
            }
            guide.style.display = StyleKeyword.Null;
            guide.style.left = DebugHubPanel.INDENT_GUIDE_INSET + DebugHubPanel.INDENT_STEP * (depth - 1);
        }

        /// Lên cò / gỡ cò: lớp đỏ dưới chữ, trên nền row. Lớp con riêng chứ không đổi nền row: nền đã đổi theo hover.
        internal void SetArmed(bool armed)
        {
            if (!armed)
            {
                armedOverlay?.Show(false);
                return;
            }
            if (armedOverlay == null)
            {
                armedOverlay = new VisualElement { name = "Armed", pickingMode = PickingMode.Ignore };
                armedOverlay.AddToClassList("row__armed");
                Insert(0, armedOverlay);
            }
            armedOverlay.Show(true);
        }

        /// Loé (row vừa chạy).
        internal void Flash() => (flash ??= new FlashOverlay(this)).Play();
    }
}
