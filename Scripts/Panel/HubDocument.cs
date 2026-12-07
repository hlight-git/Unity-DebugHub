using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thứ tự vẽ của hub, dưới lên trên. UI Toolkit không có z-index: thứ tự con trong cây là thứ tự vẽ. Dòng kết quả (Toast) trên
    /// cùng như bản uGUI: nó hiện cả lúc panel / bảng lệnh mở (copy, lỗi nhập, ghim từ bảng lệnh). Bảng lệnh ngay dưới nó, trên panel
    /// (mở được cả khi panel đóng, nằm đè panel khi panel mở). Ô FPS / ô log nổi (Overlay) và dock ghim (PinDock) dưới bong bóng như
    /// canvas 32766 của bản uGUI (ngay dưới canvas hub): panel mở thì che chúng, chip không đè bong bóng.
    internal enum HubLayer
    {
        Overlay,
        Dock,
        Bubble,
        Password,
        Panel,
        Palette,
        Toast,
    }

    /// Cây element chung của cả hub: một UIDocument, các lớp theo HubLayer. Dựng lười ở lần hỏi đầu chứ không ở Awake:
    /// EditMode test instantiate prefab không gọi Awake, và component nào hỏi trước thì thứ tự lớp vẫn đúng.
    [RequireComponent(typeof(UIDocument))]
    public class HubDocument : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private StyleSheet style;
        [Tooltip("So với sortingOrder của Canvas Overlay trong game: lớn hơn = nằm trên và nhận chạm trước.")]
        [SerializeField] private float sortingOrder = 30000f;
        [Tooltip("USS của project, thêm sau USS của package: ghi đè biến --hub-* mà không sửa package.")]
        [SerializeField] private StyleSheet themeOverride;
        [Tooltip("Chữ nội dung (row, log, ô nhập) dùng font của hệ điều hành — dễ đọc chữ dài, 0 byte build. Tắt, hoặc máy " +
                 "không có họ font nào trong danh sách, thì mọi chữ dùng font game như trước.")]
        [SerializeField] private bool systemFont = true;

        /// Một FontAsset cho cả phiên, tạo từ TTF của font TMP mặc định (font game): package không mang font. Mọi chữ của hub (kể
        /// cả tiêu đề trang) dùng font OS khi có, font này khi không có và làm fallback cho glyph font OS thiếu.
        private static FontAsset font;
        private static bool fontLoaded;

        /// Họ font OS thử lần lượt, cái đầu tiên máy có thì dùng: Android (Roboto), iOS/macOS (SF, Helvetica Neue),
        /// Windows (Segoe UI), Linux (Noto Sans). Đều có đủ dấu tiếng Việt; font game làm fallback cho glyph thiếu.
        private static readonly string[] ContentFamilies = { "Roboto", "SF Pro Text", "Helvetica Neue", "Segoe UI", "Noto Sans" };
        private static FontAsset contentFont;
        private static bool contentLoaded;

        /// Font chữ nội dung đang vẽ (font OS hoặc font game) — HasGlyph tra đúng font này.
        private static FontAsset activeFont;

        private readonly VisualElement[] layers = new VisualElement[7];
        private PanelSettings shared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            font = null;
            fontLoaded = false;
            contentFont = null;
            contentLoaded = false;
            activeFont = null;
        }

        /// Font game (tạo từ TTF của font TMP mặc định). null = TMP không giữ TTF, dùng font của theme.
        internal static FontAsset GameFont => Font();

        /// Gốc của cả hub (mọi lớp); null khi UIDocument đang tắt hoặc chưa dựng lớp nào. HubCanvases ẩn nó khi chụp ảnh báo lỗi.
        internal VisualElement Root => layers[0] != null && document ? document.rootVisualElement : null;

        internal VisualElement Layer(HubLayer layer)
        {
            Build();
            return layers[(int)layer];
        }

        /// Bộ chụp (Tests/HubShots) vẽ hub vào RenderTexture thay vì màn hình; null = về màn hình.
        internal void RenderTo(RenderTexture target)
        {
            Build();
            Own().targetTexture = target;
        }

        /// DebugHub gọi mỗi frame: component giữ sẵn element của mình, không hỏi lại Layer — gốc bị thay thì chỉ ở đây
        /// mới gắn lại. Chưa dựng thì thôi: máy chưa mở khoá không dựng gì.
        internal void KeepAttached()
        {
            if (layers[0] != null) Build();
        }

        /// Font của hub có code point này không — LogText đổi ký tự thiếu ra `?` trước khi vẽ. Tra đúng font hub vẽ; glyph
        /// mới vào atlas động của chính nó, không đụng atlas TMP của game. Không dựng được font thì font của theme vẽ: không
        /// biết trước nó có gì, coi như có hết.
        internal static bool HasGlyph(int code)
        {
            var hubFont = activeFont ? activeFont : Font();
            // Tra cả fallback: font OS thiếu glyph thì font game vẽ.
            return !hubFont || hubFont.HasCharacter((uint)code, true, true);
        }

        private void Build()
        {
            if (layers[0] == null)
            {
                if (!shared) shared = document.panelSettings;
                // Trùng asset thì dùng chung: khỏi một PanelSettings mỗi lần instantiate (test dựng prefab hàng trăm lần).
                if (!Mathf.Approximately(sortingOrder, shared.sortingOrder)) Own().sortingOrder = sortingOrder;
                // Màn giả lập (test): layout theo cỡ giả, không theo Game view của editor.
                if (HubScreen.SimulatedTarget is { } simulated)
                {
                    Own().targetTexture = simulated;
                    HubScreen.ApplySimulated?.Invoke(document.panelSettings);
                }
                for (var i = 0; i < layers.Length; i++)
                {
                    layers[i] = new VisualElement { name = ((HubLayer)i).ToString(), pickingMode = PickingMode.Ignore };
                    layers[i].AddToClassList("hub-layer");
                }
                // Ảnh chụp báo lỗi ẩn gốc của hub một frame: chỉ hub đã dựng lớp (máy đã mở khoá) mới có gì để ẩn.
                HubCanvases.Add(this);
            }

            // UIDocument tắt (component hay cả object) là bỏ gốc, bật lại dựng gốc rỗng mới: gắn lại đúng các lớp cũ, element
            // mà các component đang giữ đi theo. Gốc còn đó thì chỉ một phép so tham chiếu; đang tắt (null) thì chờ bật lại.
            var root = document.rootVisualElement;
            if (root == null || layers[0].parent == root) return;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("hub");
            root.styleSheets.Add(style);
            if (themeOverride) root.styleSheets.Add(themeOverride);
            // Màu trong rich text đọc lại từ biến --hub-* của gốc mỗi lần style resolve (theme override nằm ngay trên gốc).
            root.UnregisterCallback<CustomStyleResolvedEvent>(OnStyleResolved);
            root.RegisterCallback<CustomStyleResolvedEvent>(OnStyleResolved);
            var content = systemFont ? ContentFont() : null;
            activeFont = content ? content : Font();
            if (activeFont) root.style.unityFontDefinition = FontDefinition.FromSDFFont(activeFont);
            // Cỡ chữ theo font: font OS x-height lớn hơn font game (display, đậm) nên cùng độ đọc ở cỡ nhỏ hơn — Tokens.uss.
            root.EnableInClassList("hub--system-font", content != null);
            foreach (var layer in layers) root.Add(layer);
        }

        private static void OnStyleResolved(CustomStyleResolvedEvent evt) => Palette.Apply(evt.customStyle);

        /// Hệ số cỡ của cả hub (HubScale.Effective, DebugHubPanel.UiScale). Asset là "Constant Pixel Size": một đơn vị panel =
        /// PanelSettings.scale pixel, và scale = HubScale.ScreenUnit(màn) × hệ số — khung tham chiếu 1080×1920 như CanvasScaler của
        /// bản uGUI (hằng trong USS là đơn vị canvas cũ), công thức ở HubScale.ScreenUnit. Một chỗ đổi cỡ: mọi lớp (panel, bong bóng, dòng kết quả, ô password) theo. Màn
        /// đổi cỡ (xoay máy) thì DebugHub gọi lại qua HubScale.Signature. Gán đúng giá trị đang có thì không làm gì; lần đầu khác asset
        /// thì lấy bản riêng của asset (một lần) — không dựng lớp nào, máy chưa mở khoá vẫn không tốn gì.
        internal void SetScale(float value)
        {
            var settings = document ? document.panelSettings : null;
            if (!settings || value <= 0f) return;
            var target = settings.targetTexture;
            var scale = HubScale.ScreenUnit(target ? target.width : HubScreen.Width, target ? target.height : HubScreen.Height) * value;
            if (Mathf.Approximately(settings.scale, scale)) return;
            Own().scale = scale;
        }

        /// Bản riêng của PanelSettings: đổi trên asset là sửa asset của package (Editor ghi xuống đĩa). Đổi panelSettings của
        /// UIDocument là chuyển cây element sang panel mới (gốc giữ nguyên) — nên chỉ làm một lần, lần đầu cần.
        private PanelSettings Own()
        {
            if (!shared) shared = document.panelSettings;
            if (document.panelSettings == shared) document.panelSettings = Instantiate(shared);
            return document.panelSettings;
        }

        private void OnDestroy()
        {
            var own = document ? document.panelSettings : null;
            if (!shared || !own || own == shared) return;
            // Test EditMode huỷ prefab bằng DestroyImmediate: Destroy ở EditMode chỉ ghi lỗi.
            if (Application.isPlaying) Destroy(own);
            else DestroyImmediate(own);
        }

        /// Font OS đầu tiên có trong ContentFamilies, fallback về font game. Tạo một lần mỗi phiên như Font().
        private static FontAsset ContentFont()
        {
            if (contentLoaded && ((object)contentFont == null || contentFont)) return contentFont;
            contentLoaded = true;
            contentFont = null;
            // Hỏi máy có họ nào trước: CreateFontAsset với họ không có ghi một warning mỗi lần — log của game thêm rác.
            // Danh sách rỗng (nền tảng không liệt kê được) thì cứ thử thẳng.
            var installed = new HashSet<string>(UnityEngine.Font.GetOSInstalledFontNames() ?? System.Array.Empty<string>(),
                System.StringComparer.OrdinalIgnoreCase);
            foreach (var family in ContentFamilies)
            {
                if (installed.Count > 0 && !installed.Contains(family)) continue;
                var candidate = FontAsset.CreateFontAsset(family, "Regular");
                if (!candidate) continue;
                var game = Font();
                if (game) candidate.fallbackFontAssetTable = new List<FontAsset> { game };
                contentFont = candidate;
                break;
            }
            return contentFont;
        }

        private static FontAsset Font()
        {
            // Unity có thể huỷ FontAsset tạo lúc chạy (UnloadUnusedAssets): tham chiếu C# còn, `font == null` thì đã chết —
            // tạo lại. C# null (TMP không giữ TTF, đã cảnh báo một lần) thì giữ nguyên, khỏi cảnh báo lại.
            if (fontLoaded && ((object)font == null || font)) return font;
            fontLoaded = true;
            var tmp = TMP_Settings.defaultFontAsset;
            var source = tmp ? tmp.sourceFontFile : null;
            if (!source)
            {
                UnityEngine.Debug.LogWarning("[DebugHub] Font TMP mặc định không giữ TTF (không phải Dynamic) — hub dùng font của theme, có thể thiếu dấu tiếng Việt.");
                return null;
            }
            font = FontAsset.CreateFontAsset(source);
            return font;
        }
    }
}
