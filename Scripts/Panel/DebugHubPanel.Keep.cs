using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub
{
    /// "Giữ mở khi chơi" (xem <see cref="HubKeepOpen"/>): nút công tắc ở header, window hạ xuống đáy vùng an toàn, nền tối tắt.
    /// Dòng kết quả đứng trên đỉnh window (<see cref="DockedTop"/>); bảng lệnh vẫn là lớp phủ ở đỉnh màn hình, không phụ thuộc chỗ window.
    public partial class DebugHubPanel
    {
        private Button keepButton;
        private DebugHubIcon keepIcon;
        private Color keepOffColor;
        private readonly Vector3[] dockCorners = new Vector3[4];

        /// Cờ giữ mở mà trang đang hiện được dựng theo; null = chưa dựng. ApplyKeepOpen chỉ dựng lại khi khác.
        private bool? builtKeep;

        /// Đang ở chế độ giữ mở (cờ lưu theo máy).
        internal bool KeepActive => HubKeepOpen.On;

        /// Công tắc: lưu, rồi áp ngay lên panel đang mở. DebugHub cũng nghe <see cref="HubKeepOpen.Changed"/> (cho `hub.keep`) và gọi
        /// <see cref="ApplyKeepOpen"/> — lần gọi sau thấy trang đã dựng theo cờ mới thì thôi, nên chỉ dựng lại một lần.
        internal void SetKeepOpen(bool on)
        {
            HubKeepOpen.On = on;
            ApplyKeepOpen();
        }

        /// Đổi cờ khi panel mở: dựng lại trang đang xem (header sáng/tắt nút, window về chỗ mới), giữ stack và vị trí cuộn. Trang đã
        /// dựng theo cờ hiện tại thì không làm gì. Tắt giữ mở thì bàn phím về panel như cũ (panel che game).
        internal void ApplyKeepOpen()
        {
            if (IsOpen && builtKeep != KeepActive) Refresh();
        }

        /// Bấm vào nền tối quanh window: đóng panel — trừ khi giữ mở (nền đó bị tắt, nhưng chặn thêm ở đây cho chắc).
        internal void BackgroundClicked()
        {
            if (!KeepActive) Close();
        }

        /// Mép trên của window khi giữ mở, trong toạ độ local của <paramref name="space"/>; null khi không giữ mở hoặc panel đóng.
        /// Dòng kết quả không được nằm dưới mép này (bị window che).
        internal float? DockedTop(RectTransform space)
        {
            if (!IsOpen || !KeepActive || !space) return null;
            window.GetWorldCorners(dockCorners);
            return space.InverseTransformPoint(dockCorners[1]).y;
        }

        /// Vùng an toàn của panel, toạ độ local của nó. Chưa nằm dưới canvas (EditMode) thì dùng cỡ màn hình, như <see cref="MaxWindowHeight"/>.
        internal Rect DockArea()
        {
            var root = (RectTransform)transform;
            if (root.rect.height > 0f) return HubScreen.SafeAreaIn(root);
            var canvas = window.GetComponentInParent<Canvas>();
            var scale = Mathf.Max(canvas ? canvas.scaleFactor : 1f, 0.0001f);
            return new Rect(0f, 0f, Screen.width / scale, Screen.height / scale);
        }

        /// Window đáy: neo và pivot về mép dưới, cao cố định <see cref="HubKeepOpen.HEIGHT_FRACTION"/> vùng an toàn, đứng trên mép dưới
        /// vùng đó. Chiều ngang do <see cref="FitWindowToContent"/> đặt như thường.
        private void DockWindow()
        {
            var root = (RectTransform)transform;
            var area = DockArea();
            window.anchorMin = new Vector2(window.anchorMin.x, 0f);
            window.anchorMax = new Vector2(window.anchorMax.x, 0f);
            window.pivot = new Vector2(window.pivot.x, 0f);
            window.sizeDelta = new Vector2(window.sizeDelta.x, Mathf.Max(1f, area.height * HubKeepOpen.HEIGHT_FRACTION));
            window.anchoredPosition = new Vector2(window.anchoredPosition.x, area.yMin - root.rect.yMin);
        }

        /// Nút công tắc cạnh `⋯`: nhân bản từ nút `⋯` (cùng nền, cỡ, vùng bấm), icon cửa sổ nửa dưới tô đặc.
        private void EnsureKeepButton()
        {
            if (keepButton) return;
            keepButton = Instantiate(moreButton, moreButton.transform.parent, false);
            keepButton.name = "Keep";
            keepButton.transform.SetSiblingIndex(moreButton.transform.GetSiblingIndex());
            keepIcon = keepButton.GetComponentInChildren<DebugHubIcon>(true);
            keepIcon.symbol = DebugHubIcon.Symbol.Keep;
            keepOffColor = keepIcon.color;
            keepButton.onClick.RemoveAllListeners();
            keepButton.onClick.AddListener(() => SetKeepOpen(!KeepActive));
        }

        /// Chỉ ở gốc tab (cạnh `⋯`); accent khi đang bật.
        private void PaintKeep(bool shown)
        {
            keepButton.gameObject.SetActive(shown);
            if (shown) keepIcon.color = KeepActive ? AccentColor : keepOffColor;
        }

        /// Chép bộ ghim vào clipboard, mỗi ghim một dòng (xem <see cref="Pins.Export"/>). Hiện dòng kết quả bất kể cài đặt: người dùng vừa xin.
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
    }
}
