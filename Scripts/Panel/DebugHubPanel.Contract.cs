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
        #region Cỡ, mật độ

        private float uiScale;
        private DebugHubDensity density = DebugHubDensity.Comfy;

        /// Hệ số cỡ của cả hub mà DebugHub đang áp (HubScale.Effective: mật độ, sàn chữ theo màn hình, A−/A+). Gán = áp lên
        /// PanelSettings của HubDocument (thay CanvasScaler của bản uGUI): panel, bong bóng, dòng kết quả, ô password cùng đổi, mọi
        /// hằng đơn vị panel của USS nhỏ / to theo. Chưa gán (panel dựng riêng, test) thì đọc ra theo mật độ, không áp gì.
        internal float UiScale
        {
            get => uiScale > 0f ? uiScale : HubDensity.ScaleOf(density);
            set
            {
                uiScale = value;
                if (value > 0f && document) document.SetScale(value);
            }
        }

        /// Mật độ của panel. Mặc định Thoáng; DebugHub gán giá trị thật (<see cref="HubDensity"/>) lúc hub hiện và mỗi lần nó
        /// đổi (cùng lúc với <see cref="UiScale"/>). Đổi lúc panel mở thì làm mới trang đang xem, giữ stack (Gọn: lưới hai cột, xem
        /// DebugHubPanel.Grid; điều khiển trong row nhỏ hơn; gợi ý phím trên ô tìm).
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

        #endregion

        #region Dòng kết quả, bảng lệnh, tab (P3f)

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

        #region Row không có `…`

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


        #endregion

        #region Ghim (P3e)

        /// P3e: biểu tượng ghim cuối row vừa dựng, giữ row / chuột phải mở PinMenu. Chưa có.
        internal void AttachPin(PinTarget target) { }

        /// P3e: row vừa dựng là ghim thứ <paramref name="index"/> của mục Đã ghim (tay nắm kéo xếp, số 1–9 ở Gọn). Chưa có.
        internal void AttachPinOrder(int index) { }

        /// Ghim chết: nhãn mờ gạch ngang, dòng phụ "chưa có trong cảnh này". Bấm là báo lại ở dòng kết quả. Khoá là nhãn gốc (chữ
        /// hiện có markup). P3e: tay nắm / biểu tượng ghim của nó (AttachPin, AttachPinOrder).
        internal void AddDeadPin(string label, Action onClick) =>
            Clickable("deadpin", null, label, $"<color={Palette.MUTED}><s>{label}</s></color>", "chưa có trong cảnh này", onClick,
                out _);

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
