using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Chữ của hub vẽ bằng font hệ thống của máy, không bằng font mặc định của TMP Settings (là font game: thường
    /// chỉ có đủ chữ game cần, thiếu dấu tiếng Việt như ơ ư ự). Font game vẫn là đường lui khi máy không có font
    /// nào trong danh sách.
    ///
    /// Tạo lúc hub hiện lần đầu chứ không lúc mở app: máy người chơi không bao giờ mở hub thì không nạp file font,
    /// không cấp atlas.
    internal static class HubFont
    {
        /// Font hệ thống phổ biến có đủ tiếng Việt, theo thứ tự thử: Android, Windows, Apple, rồi Arial.
        internal static readonly string[] Families = { "Roboto", "Noto Sans", "Segoe UI", "Helvetica Neue", "Arial" };

        private const string Style = "Regular";

        /// Font phải vẽ được mấy chữ này mới được nhận (font hệ thống cùng tên có thể là bản cắt bớt).
        internal const string Probe = "ơưựẫđ";

        private static bool tried;
        private static TMP_FontAsset font;

        /// Font đã tạo, null khi chưa tạo hoặc máy không có font nào hợp.
        internal static TMP_FontAsset Current => font;

        /// Gán font hệ thống cho mọi chữ dưới root, kể cả template đang tắt: row nhân bản từ template sau này mang
        /// sẵn font (và cỡ rect đã nới, xem <see cref="FitLine"/>). Không tìm được font hợp thì để nguyên (TMP dùng font mặc định).
        internal static void Apply(GameObject root)
        {
            var hubFont = Get();
            if (!hubFont) return;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == hubFont) continue;
                text.font = hubFont;
                FitLine(text);
            }
        }

        /// Chữ một dòng bị cắt (NoWrap + Ellipsis / Truncate) cao ít nhất một dòng của font nó đang dùng.
        ///
        /// Rect trong prefab đo theo font lúc dựng prefab. Font hệ thống thay vào có ascender − descender lớn hơn thì TMP không cắt dòng
        /// đó mà **bỏ cả dòng** (Ellipsis / Truncate chỉ giữ dòng vừa chiều cao): số trên bong bóng, dòng giờ – nơi gọi của log biến
        /// mất. Chỉ nới, không bao giờ thu; chữ wrap nhiều dòng và AutoSize tự lo chiều cao nên bỏ qua.
        ///
        /// Chữ mà layout group của cha đặt chiều cao (hàng đếm của bong bóng: cao cố định 48) thì sửa sizeDelta vô ích — lượt layout kế
        /// ghi đè. Khi đó báo cho layout một sàn: LayoutElement.minHeight = một dòng (layout group không ép con thấp hơn min của nó).
        internal static void FitLine(TMP_Text text)
        {
            if (!text || !text.font || text.enableAutoSizing || text.textWrappingMode != TextWrappingModes.NoWrap) return;
            if (text.overflowMode != TextOverflowModes.Ellipsis && text.overflowMode != TextOverflowModes.Truncate) return;
            var line = LineHeight(text);
            var rect = text.rectTransform;
            if (HeightDrivenByLayout(rect))
            {
                if (!text.TryGetComponent<LayoutElement>(out var element)) element = text.gameObject.AddComponent<LayoutElement>();
                if (element.minHeight < line) element.minHeight = line;
                return;
            }
            var missing = line - rect.rect.height;
            if (missing <= 0f) return;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, rect.sizeDelta.y + missing);
        }

        /// Chiều cao của rect do layout group của cha đặt (HorizontalLayoutGroup / VerticalLayoutGroup có Control Child Size › Height).
        internal static bool HeightDrivenByLayout(RectTransform rect) =>
            rect.parent && rect.parent.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var group) && group.childControlHeight;

        /// Chiều cao TMP cần để giữ một dòng: ascender − descender của font theo cỡ chữ, cộng lề trên / dưới của chữ.
        internal static float LineHeight(TMP_Text text)
        {
            var face = text.font.faceInfo;
            if (face.pointSize <= 0f) return 0f;
            var scale = text.fontSize / face.pointSize * face.scale;
            // Làm tròn lên một chút: TMP so bằng `>` với sai số 0,0001, đúng bằng thì vẫn bỏ dòng.
            return (face.ascentLine - face.descentLine) * scale + text.margin.y + text.margin.w + 0.5f;
        }

        private static TMP_FontAsset Get()
        {
            if (tried) return font;
            tried = true;
            font = CreateFromSystem();
            if (!font) UnityEngine.Debug.LogWarning("[DebugHub] Không tìm được font hệ thống có tiếng Việt, dùng font mặc định của TMP.");
            return font;
        }

        /// Font asset mới từ font hệ thống đầu tiên trong <see cref="Families"/> vẽ được <see cref="Probe"/> (dynamic, nhiều atlas,
        /// không lưu thành file); null khi máy không có font nào hợp. Không cache: <see cref="Get"/> cache, test tự giữ bản của nó.
        internal static TMP_FontAsset CreateFromSystem() => Create(Families, Probe);

        /// Như <see cref="CreateFromSystem"/> với danh sách tên và chuỗi thử của người gọi (test thêm font ký hiệu làm fallback).
        internal static TMP_FontAsset Create(string[] families, string probe)
        {
            var installed = Font.GetOSInstalledFontNames() ?? Array.Empty<string>();
            foreach (var family in families)
            {
                // Tra trước: CreateFontAsset(family, style) tự log một dòng mỗi tên không có trên máy.
                if (Array.IndexOf(installed, family) < 0) continue;

                var candidate = TMP_FontAsset.CreateFontAsset(family, Style);
                if (!candidate) continue;
                if (string.IsNullOrEmpty(probe) || candidate.HasCharacters(probe, out uint[] _, false, true))
                {
                    candidate.name = "DebugHub " + family;
                    return candidate;
                }
                Release(candidate);
            }
            return null;
        }

        /// Huỷ một font asset tạo lúc chạy cùng atlas và material của nó. EditMode (test) không gọi được Object.Destroy.
        internal static void Release(TMP_FontAsset asset)
        {
            if (!asset) return;
            foreach (var atlas in asset.atlasTextures) Destroy(atlas);
            Destroy(asset.material);
            Destroy(asset);
        }

        private static void Destroy(Object target)
        {
            if (!target) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        /// Test: mọi chữ của hub dùng <paramref name="given"/> (kể cả null = để nguyên font của prefab), không tạo font hệ thống nào.
        /// Font do người gọi tạo và huỷ; <see cref="Forget"/> trả về như cũ.
        internal static void Use(TMP_FontAsset given)
        {
            font = given;
            tried = true;
        }

        /// Quên font đã tạo / đã gán: lần hiện sau tạo lại. Không huỷ asset.
        internal static void Forget()
        {
            tried = false;
            font = null;
        }

        /// Thoát Play không reload domain: asset tạo lúc chạy đã bị huỷ, phải tạo lại ở lần Play sau.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Forget();
    }
}
