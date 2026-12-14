using System;
using UnityEngine;

namespace Hlight.Debug.Hub
{
    /// Nấc của ngăn kéo khi panel mở. Nấc thấp nhất (dock ghim cạnh bong bóng) là lúc panel đóng.
    public enum DebugHubSheet
    {
        /// Không hết màn — độ sâu do người dùng kéo, nhớ theo máy (mặc định dọc 52% chiều cao, ngang ~46% bề ngang): không nền tối,
        /// chạm ra ngoài xuyên xuống game, lệnh không đóng panel — vừa chỉnh vừa chơi.
        Half,

        /// Toàn vùng an toàn: duyệt nhiều lệnh, đọc log. Lệnh đóng panel như mặc định của nó.
        Full,
    }

    /// Cạnh mà ngăn kéo neo vào. Mỗi hướng màn hình chỉ có hai cạnh dùng được: dọc thì Dưới / Trên (nửa bề ngang điện thoại không đủ
    /// cho một row), ngang thì Phải / Trái (nửa chiều cao màn ngang chỉ đủ vài row).
    internal enum SheetEdge
    {
        Bottom,
        Top,
        Right,
        Left,
    }

    /// Nấc đang dùng và phía của ngăn kéo, lưu theo máy. Đọc lần đầu có người hỏi — máy chưa mở khoá không đọc gì.
    ///
    /// Phía: mặc định dọc neo Dưới (ngón cái với tới, HUD của game ở trên vẫn thấy), ngang neo Phải. "Đổi phía" nhớ **riêng cho từng
    /// hướng**: xoay máy thì ngăn về đúng cạnh đã chọn cho hướng đó.
    internal static class HubSheet
    {
        internal const string KEY = "DebugHub.Sheet";
        internal const string FLIP_PORTRAIT_KEY = "DebugHub.SheetFlipPortrait";
        internal const string FLIP_LANDSCAPE_KEY = "DebugHub.SheetFlipLandscape";
        internal const string HEIGHT_KEY = "DebugHub.SheetHeight";
        internal const string WIDTH_KEY = "DebugHub.SheetWidth";

        /// Nửa màn khi neo Dưới / Trên, lúc chưa kéo lần nào: phần chiều cao vùng an toàn.
        internal const float HALF_HEIGHT = 0.52f;

        /// Nửa màn khi neo Phải / Trái, lúc chưa kéo lần nào: phần bề ngang vùng an toàn, nhưng không hẹp hơn <see cref="MIN_SIDE_WIDTH"/>.
        internal const float HALF_WIDTH = 0.46f;

        /// Độ sâu kéo được của Nửa màn, phần của vùng an toàn dọc trục kéo. Thả nông hơn <see cref="CLOSE_FRACTION"/> (tính cả đà hất)
        /// là đóng; nông hơn <see cref="MIN_FRACTION"/> nhưng chưa tới đó thì ngăn đứng ở MIN_FRACTION; sâu hơn <see cref="FULL_SNAP"/>
        /// là Toàn màn (khỏi phải kéo chính xác tới mép); ở giữa thì ngăn đứng đúng chỗ thả.
        /// MIN_FRACTION: ngăn thấp nhất còn tay nắm, thanh tab và ô tìm (đổi trang, tìm lệnh; hàng đầu chỉ ló mép) trên điện thoại dọc,
        /// để vừa chỉnh vừa thấy gần hết màn chơi. Ngưỡng đóng tách riêng và thấp hơn: kéo xuống thấp hết cỡ không vô tình đóng panel.
        internal const float MIN_FRACTION = 0.18f;
        internal const float CLOSE_FRACTION = 0.1f;
        internal const float FULL_SNAP = 0.94f;

        /// Bề ngang tối thiểu của ngăn cạnh bên, đơn vị canvas (cùng thước với nhãn row 54): đủ một row nhãn + điều khiển.
        internal const float MIN_SIDE_WIDTH = 1000f;

        /// Bản trong RAM của kho này, giữ ở HubState (thay cả bộ là đọc lại HubStore).
        internal sealed class State
        {
            internal DebugHubSheet? detent;
            internal bool? flipPortrait;
            internal bool? flipLandscape;
            internal float? height;
            internal float? width;
        }

        private static State S => HubState.Current.Saved.sheet;

        /// Bắn sau khi nấc hoặc phía đổi (không bắn khi gán lại đúng giá trị đang dùng).
        internal static event Action Changed;

        /// Nấc mở panel lần sau. Mặc định Nửa màn.
        internal static DebugHubSheet Detent
        {
            get => S.detent ??= HubStore.GetString(KEY, string.Empty) == nameof(DebugHubSheet.Full)
                ? DebugHubSheet.Full
                : DebugHubSheet.Half;
            set
            {
                if (Detent == value) return;
                S.detent = value;
                HubStore.SetString(KEY, value.ToString());
                HubPrefs.Save();
                Changed?.Invoke();
            }
        }

        internal static bool Half => Detent == DebugHubSheet.Half;

        /// Độ sâu của Nửa màn theo trục kéo (<paramref name="spans"/>: neo Dưới / Trên — phần chiều cao; ngược lại phần bề ngang), lần
        /// thả gần nhất, kẹp trong [<see cref="MIN_FRACTION"/>, <see cref="FULL_SNAP"/>).
        internal static float Fraction(bool spans)
        {
            var value = spans
                ? S.height ??= HubStore.GetFloat(HEIGHT_KEY, HALF_HEIGHT)
                : S.width ??= HubStore.GetFloat(WIDTH_KEY, HALF_WIDTH);
            return float.IsNaN(value) ? (spans ? HALF_HEIGHT : HALF_WIDTH) : Mathf.Clamp(value, MIN_FRACTION, FULL_SNAP);
        }

        internal static void SetFraction(bool spans, float value)
        {
            value = Mathf.Clamp(value, MIN_FRACTION, FULL_SNAP);
            if (Mathf.Approximately(Fraction(spans), value)) return;
            if (spans) S.height = value;
            else S.width = value;
            HubStore.SetFloat(spans ? HEIGHT_KEY : WIDTH_KEY, value);
            HubPrefs.Save();
        }

        /// Đã đổi phía cho hướng này chưa (dọc: lên Trên; ngang: sang Trái).
        internal static bool Flipped(bool landscape)
        {
            return landscape
                ? S.flipLandscape ??= HubStore.GetInt(FLIP_LANDSCAPE_KEY, 0) == 1
                : S.flipPortrait ??= HubStore.GetInt(FLIP_PORTRAIT_KEY, 0) == 1;
        }

        internal static void SetFlipped(bool landscape, bool value)
        {
            if (Flipped(landscape) == value) return;
            if (landscape) S.flipLandscape = value;
            else S.flipPortrait = value;
            HubStore.SetInt(landscape ? FLIP_LANDSCAPE_KEY : FLIP_PORTRAIT_KEY, value ? 1 : 0);
            HubPrefs.Save();
            Changed?.Invoke();
        }

        /// Ngang khi vùng an toàn rộng hơn cao.
        internal static bool IsLandscape(Rect area) => area.width > area.height;

        /// Hướng của màn hình lúc này (cho lệnh và menu, khi chưa có panel để đo), cùng cách panel tính: theo vùng an toàn.
        internal static bool ScreenIsLandscape => IsLandscape(HubScreen.SafeArea);

        internal static SheetEdge EdgeOf(Rect area)
        {
            var landscape = IsLandscape(area);
            var flipped = Flipped(landscape);
            return landscape ? flipped ? SheetEdge.Left : SheetEdge.Right : flipped ? SheetEdge.Top : SheetEdge.Bottom;
        }

        /// Ngăn trải theo bề ngang (Dưới / Trên): kéo theo trục dọc.
        internal static bool Spans(SheetEdge edge) => edge == SheetEdge.Bottom || edge == SheetEdge.Top;

        /// Test: dùng giá trị này trong RAM, không ghi PlayerPrefs (Unload là quên). Panel dựng riêng cho test mặc định Toàn màn, đúng
        /// phía: các luật cũ của panel (lệnh đóng panel, phím dòng) là luật của Toàn màn.
        internal static void Assume(DebugHubSheet value, bool flipped = false)
        {
            S.detent = value;
            S.flipPortrait = flipped;
            S.flipLandscape = flipped;
            S.height = HALF_HEIGHT;
            S.width = HALF_WIDTH;
        }

        /// Quên bản đã đọc: lần hỏi kế tiếp đọc lại PlayerPrefs. Cho test.
        internal static void Unload()
        {
            S.detent = null;
            S.flipPortrait = null;
            S.flipLandscape = null;
            S.height = null;
            S.width = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;
    }
}
