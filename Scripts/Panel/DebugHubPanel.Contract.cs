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

        #region Tab, trang, menu

        /// DebugHub gắn: mật độ của hub, áp trước khi bảng lệnh hiện.
        internal Action Preparing { get; set; }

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

        #region Bộ ghim qua clipboard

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
