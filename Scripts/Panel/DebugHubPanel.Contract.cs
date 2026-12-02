using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Hợp đồng giữa phần logic mang từ bản uGUI (CommandsPage, HubMenu, PinMenu, NodeRenderer, DebugHub…) và panel UI Toolkit
    /// (plan 2026-12-02-uitk-mainline, P2). Mỗi member có đủ chữ ký; cái nào cần lớp vẽ mới thì tạm dựng bằng row sẵn có của
    /// panel hoặc không làm gì, ghi `P3x` = vùng sẽ viết lại ở bảng P3 của plan. Phần không vẽ gì (ghim, xác nhận, mục thu gọn,
    /// bộ ghim qua clipboard) làm thật ở đây.
    public partial class DebugHubPanel
    {
        #region Hằng

        /// Số nút chọn tối đa trong một row (enum / Node.Choice ít lựa chọn).
        internal const int MAX_SEGMENTS = 4;

        /// Tổng số ký tự của mọi lựa chọn để còn nằm vừa một row.
        private const int SEGMENT_MAX_CHARS = 32;

        /// Giờ thật dùng cho lên cò / giữ dòng / hẹn giờ. Test thay bằng đồng hồ giả.
        internal static Func<float> Clock = () => Time.unscaledTime;

        #endregion

        #region Cỡ, mật độ, ngăn kéo (P3d)

        private float uiScale;
        private DebugHubDensity density = DebugHubDensity.Comfy;

        /// Hệ số cỡ mà DebugHub đang áp (HubScale.Effective). Chưa gán (panel dựng riêng, test) thì theo mật độ.
        /// P3d: áp lên PanelSettings của HubDocument.
        internal float UiScale
        {
            get => uiScale > 0f ? uiScale : HubDensity.ScaleOf(density);
            set => uiScale = value;
        }

        /// Mật độ của panel. Mặc định Thoáng; DebugHub gán giá trị thật (<see cref="HubDensity"/>) lúc hub hiện và mỗi lần nó
        /// đổi. Đổi lúc panel mở thì dựng lại trang đang xem. P3d: Gọn / Thoáng đổi cỡ row, lưới 2 cột (P3c).
        internal DebugHubDensity Density
        {
            get => density;
            set
            {
                if (density == value) return;
                density = value;
                Refresh();
            }
        }

        /// P3d: ngăn kéo Nửa / Toàn. Panel UI Toolkit hiện vẫn là cửa sổ giữa màn (như Toàn màn): lệnh đóng panel vẫn đóng.
        internal bool SheetHalf => false;

        /// Đổi nấc: lưu (HubSheet), rồi áp lên panel đang mở.
        internal void SetDetent(DebugHubSheet value)
        {
            HubSheet.Detent = value;
            ApplySheet();
        }

        /// P3d: nấc hoặc phía của ngăn kéo đổi khi panel mở — xếp lại chỗ / dựng lại theo nấc.
        internal void ApplySheet() { }

        #endregion

        #region Dòng kết quả, bảng lệnh, tab (P3f, P3d)

        /// P3f: dòng kết quả đứng cạnh bong bóng (phía ngược dock). Chưa làm: dòng kết quả ở giữa đáy như bản UI Toolkit cũ.
        internal void SetResultAnchor(Func<UnityEngine.UIElements.VisualElement> bubble) { }

        /// Hiện dòng kết quả không qua cài đặt "Tất cả" (`hub.results`): lỗi, kết quả của lệnh `.Reports()`, "Đang gửi…".
        /// P3f: ShowResult của bản bus-go chỉ hiện lỗi trừ khi bật "Tất cả"; panel UI Toolkit hiện vẫn hiện mọi kết quả.
        /// <paramref name="logSeq"/>: vạch log của lần chạy (bấm dòng kết quả mở log tại đó, bản UI Toolkit).
        internal void ShowReport(string text, bool error, long logSeq = 0) => ShowResult(text, error, logSeq);

        /// DebugHub gắn: mật độ của hub, áp trước khi bảng lệnh hiện.
        internal Action Preparing { get; set; }

        /// DebugHub gắn: hub đang ẩn (`hub.hide`) thì hiện lại trước khi mở panel bằng phím / bảng lệnh.
        internal Action Revealing { get; set; }

        /// P3f: bảng lệnh (Ctrl/Cmd+K, `/`, ô tìm của trang Lệnh). Chưa có.
        internal bool PaletteOpen => false;

        /// P3f: mở bảng lệnh. Chưa có: mở ô tìm của trang đang xem.
        internal void OpenPalette(char typed = '\0')
        {
            Preparing?.Invoke();
            if (!IsOpen)
            {
                Revealing?.Invoke();
                Show(CommandsPage.Root());
            }
            OpenSearch();
        }

        /// P3f: đóng bảng lệnh. Chưa có bảng lệnh: không có gì để đóng.
        internal void ClosePalette() { }

        /// Panel đang ở gốc một tab (đáy stack là trang Lệnh / Log). P3d: header hai tab.
        internal bool TabsShown => stack.Count == 1 && stack.Peek().Page.Tab.HasValue;

        /// Tab đang mở; null khi đang ở trang sâu hơn gốc.
        internal HubTab? CurrentTab => TabsShown ? stack.Peek().Page.Tab : null;

        /// Đổi tab = thay gốc stack. P3d: nhớ chỗ cuộn của từng tab.
        internal void ShowTab(HubTab tab)
        {
            if (stack.Count == 0 || !IsOpen) return;
            if (stack.Count == 1 && stack.Peek().Page.Tab == tab) return;
            stack.Clear();
            query = string.Empty;
            pendingQuery = null;
            stack.Push(new PageState { Page = HubTabs.PageOf(tab) });
            Rebuild();
            RestoreScroll(0f);
        }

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

        /// Nút `⋯`. Ở gốc tab: thao tác của trang (nếu có) + mục của hub (HubMenu); trang khác: chỉ thao tác của trang.
        internal void OpenMenu()
        {
            if (stack.Count == 0) return;
            var page = stack.Peek().Page;
            var atRoot = TabsShown;
            if (!atRoot && page.Menu == null) return;
            Push(HubMenu.Page(page, atRoot));
        }

        #endregion

        #region Mục thu gọn của trang Lệnh (P3c)

        /// Tiêu đề một mục của trang lệnh. Trả true khi mục đang mở — người gọi dựng row bên trong ngay sau đó.
        /// Mục cố định (Đã ghim, Gần đây) thu gọn nhớ theo máy (CollapsedSections); nhóm lệnh (<paramref name="group"/>) mỗi lúc
        /// một nhóm mở (OpenGroup). P3c: tạm là một row bấm được (tên, trạng thái ngắn, số mục, sao), chưa giữ tiêu đề đứng yên
        /// khi mở / thu.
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
            var row = Clickable("section", "nav", "section:" + id, text, null, () =>
            {
                if (group) OpenGroup.Toggle(id);
                else CollapsedSections.Toggle(id);
                Refresh();
            }, out var fresh);
            var detail = (collapsed ? "› " : "⌄ ") + count;
            if (fresh) Detail(row, detail, true);
            else if (row.detail != null) row.detail.text = detail;
            if (favorite != null)
            {
                var starColor = Palette.ToColor(favorite.Value ? Palette.FAVORITE : Palette.MUTED);
                AttachTrailingAction(favorite.Value ? DebugHubIcon.Symbol.StarFilled : DebugHubIcon.Symbol.Star, starColor,
                    toggleFavorite);
            }
            sectionIds.Add(id);
            return !collapsed;
        }

        /// Tiêu đề khối **Nâng cao (n)** cuối một nhóm / trang thư mục. Mặc định thu gọn; mở thì nhớ theo máy
        /// (CollapsedSections). Trả true khi đang mở. P3c: tạm là một row bấm được.
        internal bool AddAdvanced(string id, int count)
        {
            var open = !CollapsedSections.Collapsed(id, true);
            var row = Clickable("advanced", "nav", "advanced:" + id, $"<color={Palette.MUTED}>Nâng cao ({count})</color>", null,
                () =>
                {
                    CollapsedSections.Toggle(id);
                    Refresh();
                }, out var fresh);
            var detail = open ? "⌄" : "›";
            if (fresh) Detail(row, detail, true);
            else if (row.detail != null) row.detail.text = detail;
            return open;
        }

        /// Id các mục của trang vừa dựng, theo thứ tự.
        private readonly List<string> sectionIds = new();

        internal List<string> SectionIds => new(sectionIds);

        /// Mở nhóm có id này nếu nó đang thu gọn (mỗi lúc một nhóm). false khi không có nhóm đó trên trang.
        internal bool OpenSection(string key)
        {
            foreach (var id in sectionIds)
            {
                if (!string.Equals(id, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (OpenGroup.Is(id)) return true;
                OpenGroup.Open(id);
                Refresh();
                return true;
            }
            return false;
        }

        /// Dòng Gần đây. P3c: tạm là row chạy ngay (chưa có icon chạy lại ở đầu). <paramref name="confirm"/>: xem ArmOrRun.
        internal void AddRecent(string label, Action onClick, string description = null, bool confirm = false) =>
            AddAction(label, onClick, description, confirm: confirm);

        /// P3a: dựng <paramref name="build"/> thụt vào một bậc (row của nhóm đang mở, Nâng cao). Chưa thụt.
        internal void Indented(Action build) => build?.Invoke();

        /// P3c: dựng <paramref name="build"/> mà không ghép row hẹp thành hai cột. Chưa có lưới 2 cột.
        internal void WithoutGrid(Action build) => build?.Invoke();

        /// Đang dựng row không có nút `…` (xem <see cref="WithoutRowActions"/>).
        private bool withoutRowActions;

        /// Dựng <paramref name="build"/> mà không gắn `…` (Thao tác) cho row giá trị: menu cài đặt của hub.
        internal void WithoutRowActions(Action build)
        {
            var was = withoutRowActions;
            withoutRowActions = true;
            try { build?.Invoke(); }
            finally { withoutRowActions = was; }
        }

        /// P3a: mô tả đầy đủ của row vừa dựng (tooltip ở Gọn, dòng đầu của menu giữ dòng). Chưa có tooltip.
        internal void DescribeLastRow(string description) { }

        #endregion

        #region Xác nhận hai lần bấm (P3a)

        private bool confirmedRun;

        /// Lệnh đang chạy là lần bấm thứ hai của xác nhận trên row: trang xác nhận không hiện nữa.
        internal bool IsConfirmed => confirmedRun;

        /// Chạy <paramref name="run"/> như đã qua bước xác nhận. Đồng bộ — cờ tắt ngay khi run xong.
        internal void RunConfirmed(Action run)
        {
            var was = confirmedRun;
            confirmedRun = true;
            try { run?.Invoke(); }
            finally { confirmedRun = was; }
        }

        /// Bấm một row chạy lệnh. P3a: lên cò trên row (bấm hai lần) chưa có — lệnh `.Confirms()` chạy không qua RunConfirmed nên
        /// CommandsPage.Run / NodeRenderer vẫn mở trang xác nhận như bản UI Toolkit cũ.
        internal void ArmOrRun(DebugHubRow row, bool confirm, Action run, string key = null, string note = null) =>
            run?.Invoke();

        #endregion

        #region Row nhập tại chỗ (P3b)

        /// Enum / Node.Choice vừa số lựa chọn và độ dài để nằm trong một row.
        internal static bool CanSegment(IReadOnlyList<string> options)
        {
            var count = 0;
            var chars = 0;
            foreach (var option in options)
            {
                if (option == null) continue;
                count++;
                chars += option.Length;
            }
            return count >= 1 && count <= MAX_SEGMENTS && chars <= SEGMENT_MAX_CHARS;
        }

        /// Row số ghi được `tên [−] giá trị [+]`. P3b: tạm là ô nhập thường (chốt qua <paramref name="onSubmit"/>).
        internal void AddStepper(string label, ValueNode node, string current, Action<string> onSubmit,
            string description = null) =>
            AddField(label, node.Declared, current, null, onSubmit, description);

        /// `tên [A][B][C]`: nút chọn trong row. P3b: tạm là row chọn mở trang lựa chọn (AddChoice).
        internal void AddSegments(string label, IReadOnlyList<string> options, string current, Action<string> onPick,
            Func<string> read, string description = null) =>
            AddChoice(label, options, current, onPick, description);

        /// Lệnh 1–2 tham số đơn giản `tên [ô] [ô] [▶]`. P3b: tạm là row mở trang nhập tham số (ParamsPage nhớ đối số qua LastArgs).
        internal void AddArgsAction(string label, ActionNode node, Action<DebugNode, string[]> run,
            string description = null) =>
            AddNavigation(label, ParamsPage.For(node, run), description);

        /// P3b: hàng nút đặt sẵn (`.Presets()`) của row số vừa dựng. Chưa có.
        internal void AttachValuePresets(ValueNode node, Action<string> submit) { }

        /// P3e: hàng chip chọn bộ ghim. Chưa có.
        internal void AddChipRow(IReadOnlyList<string> labels, int selected, Action<int> pick) { }

        #endregion

        #region Ghim (P3e)

        /// P3e: biểu tượng ghim cuối row vừa dựng, giữ row / chuột phải mở PinMenu. Chưa có.
        internal void AttachPin(PinTarget target) { }

        /// P3e: row vừa dựng là ghim thứ <paramref name="index"/> của mục Đã ghim (tay nắm kéo xếp, số 1–9 ở Gọn). Chưa có.
        internal void AttachPinOrder(int index) { }

        /// Ghim chết: nhãn mờ gạch ngang, dòng phụ "chưa có trong cảnh này". Bấm là báo lại ở dòng kết quả.
        /// P3e: tạm là row thường.
        internal void AddDeadPin(string label, Action onClick) =>
            AddButton($"<color={Palette.MUTED}><s>{label}</s></color>", onClick, "chưa có trong cảnh này");

        /// Bấm biểu tượng ghim: ghim / bỏ ghim đúng đối số của dòng lúc này.
        internal void TogglePin(PinTarget target)
        {
            var arguments = target.Arguments();
            if (arguments == null)
            {
                ShowResult($"{target.Name}: tham số chưa hợp lệ (hoặc là object), không ghim được.", true);
                return;
            }
            SetPinned(target, arguments, !Pins.Contains(target.Path, arguments));
        }

        /// Ghim / bỏ ghim một dòng lệnh rồi dựng lại trang (mục Đã ghim). Ghim mới thì dock mở ra nếu đang thu gọn.
        internal void SetPinned(PinTarget target, string arguments, bool pin)
        {
            var label = Pins.LabelOf(target.Name, arguments, target.IsValue);
            if (pin)
            {
                if (!Pins.Add(target.Path, arguments)) return;
                PinDock.Collapsed = false;
                ShowResult($"Đã ghim \"{label}\"", false);
            }
            else
            {
                if (!Pins.Remove(target.Path, arguments)) return;
                ShowResult($"Đã bỏ ghim \"{label}\"", false);
            }
            Refresh();
        }

        /// Menu ghim của một dòng (giữ / chuột phải): Ghim / Bỏ ghim, Ghim preset, Copy dòng lệnh, Copy giá trị.
        internal void OpenPinMenu(PinTarget target)
        {
            if (target == null || !IsOpen) return;
            Push(PinMenu.For(target));
        }

        /// Chép bộ ghim vào clipboard, mỗi ghim một dòng (xem <see cref="Pins.Export"/>). Hiện dòng kết quả bất kể cài đặt.
        internal void CopyPinSet()
        {
            if (Pins.Count == 0)
            {
                ShowReport("Chưa ghim gì để copy.", true);
                return;
            }
            HubClipboard.Text = Pins.Export();
            ShowReport($"Đã copy {Pins.Count} ghim", false);
            Refresh();
        }

        /// Dán bộ ghim từ clipboard: thêm vào cuối bộ hiện có (không thay), bỏ dòng không đọc được và dòng đã có.
        internal void PastePinSet()
        {
            var text = HubClipboard.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                ShowReport("Clipboard trống, không có ghim nào để dán.", true);
                return;
            }
            var lines = 0;
            foreach (var line in text.Split('\n'))
            {
                if (line.Trim().Length > 0) lines++;
            }
            var added = Pins.Import(text, false, out var skipped);
            if (lines - skipped <= 0)
            {
                ShowReport("Clipboard không có dòng ghim hợp lệ.", true);
                return;
            }
            ShowReport($"Đã thêm {added} ghim, bỏ {skipped} dòng", false);
            Refresh();
        }

        #endregion
    }
}
