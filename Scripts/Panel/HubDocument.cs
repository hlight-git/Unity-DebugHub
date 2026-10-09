using TMPro;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub
{
    /// Thứ tự vẽ của hub, dưới lên trên. UI Toolkit không có z-index: thứ tự con trong cây là thứ tự vẽ. Toast trên
    /// cùng như Canvas bản uGUI: nó hiện cả lúc panel mở (copy, lỗi nhập, kết quả `Stay`) — nằm dưới thì nền tối che, và
    /// bấm vào trúng nền là đóng panel.
    internal enum HubLayer
    {
        Bubble,
        Password,
        Panel,
        Toast,
    }

    /// Cây element chung của cả hub: một UIDocument, bốn lớp theo HubLayer. Dựng lười ở lần hỏi đầu chứ không ở Awake:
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

        /// Một FontAsset cho cả phiên, tạo từ TTF của font TMP mặc định (font game): package không mang font.
        private static FontAsset font;
        private static bool fontLoaded;

        /// Font của chữ dài (trợ giúp, stack trace, log, giá trị): font game là font tiêu đề rất đậm, đọc đoạn dài mệt.
        /// Lấy Liberation Sans của TMP Essentials — nằm trong Resources nên build có TMP nào cũng đã mang sẵn: dùng nó không
        /// làm build nặng thêm (chỉ thêm một atlas động lúc mở hub). Project không có thì chữ dài vẽ bằng font game như cũ.
        private const string BODY_FONT = "Fonts & Materials/LiberationSans SDF - Fallback";
        private static FontAsset body;
        private static bool bodyLoaded;

        private readonly VisualElement[] layers = new VisualElement[4];
        private PanelSettings shared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            font = null;
            fontLoaded = false;
            body = null;
            bodyLoaded = false;
        }

        /// Gán cho element chứa chữ dài; Null (không có font) = kế thừa font game từ gốc.
        internal static StyleFontDefinition BodyFont
        {
            get
            {
                if (!bodyLoaded || ((object)body != null && !body))
                {
                    bodyLoaded = true;
                    var tmp = Resources.Load<TMP_FontAsset>(BODY_FONT);
                    body = tmp && tmp.sourceFontFile ? FontAsset.CreateFontAsset(tmp.sourceFontFile) : null;
                }
                return body ? new StyleFontDefinition(FontDefinition.FromSDFFont(body)) : new StyleFontDefinition(StyleKeyword.Null);
            }
        }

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
            var hubFont = Font();
            return !hubFont || hubFont.HasCharacter((uint)code, false, true);
        }

        private void Build()
        {
            if (layers[0] == null)
            {
                shared = document.panelSettings;
                // Trùng asset thì dùng chung: khỏi một PanelSettings mỗi lần instantiate (test dựng prefab hàng trăm lần).
                if (!Mathf.Approximately(sortingOrder, shared.sortingOrder)) Own().sortingOrder = sortingOrder;
                for (var i = 0; i < layers.Length; i++)
                {
                    layers[i] = new VisualElement { name = ((HubLayer)i).ToString(), pickingMode = PickingMode.Ignore };
                    layers[i].AddToClassList("hub-layer");
                }
            }

            // UIDocument tắt (component hay cả object) là bỏ gốc, bật lại dựng gốc rỗng mới: gắn lại đúng bốn lớp cũ, element
            // mà các component đang giữ đi theo. Gốc còn đó thì chỉ một phép so tham chiếu; đang tắt (null) thì chờ bật lại.
            var root = document.rootVisualElement;
            if (root == null || layers[0].parent == root) return;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("hub");
            root.styleSheets.Add(style);
            if (themeOverride) root.styleSheets.Add(themeOverride);
            var hubFont = Font();
            if (hubFont) root.style.unityFontDefinition = FontDefinition.FromSDFFont(hubFont);
            foreach (var layer in layers) root.Add(layer);
        }

        /// Bản riêng của PanelSettings: đổi trên asset là sửa asset của package (Editor ghi xuống đĩa).
        private PanelSettings Own()
        {
            if (document.panelSettings == shared) document.panelSettings = Instantiate(shared);
            return document.panelSettings;
        }

        private void OnDestroy()
        {
            if (shared && document && document.panelSettings != shared) Destroy(document.panelSettings);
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
