using System.Collections.Generic;
using NUnit.Framework;
using TMPro;

namespace Hlight.Debug.Hub.Tests
{
    /// Cả assembly test chạy trên registry rỗng: node game đăng ký lúc Play (còn lại khi project tắt domain reload) được cất
    /// trước test đầu tiên và trả lại sau test cuối. Không có bước này, trang Lệnh trong test vẽ cả cheat của game và gọi
    /// getter của chúng ngoài Play mode (vd. getter tạo object DontDestroyOnLoad → exception làm đỏ test).
    ///
    /// Cùng lúc: một font test (<see cref="TestFont"/>) cho mọi chữ của hub, và PlayerPrefs không ép ghi đĩa sau từng thao tác.
    [SetUpFixture]
    public class RegistryIsolation
    {
        private List<DebugRegistry.Entry> saved;

        [OneTimeSetUp]
        public void StashGameNodes()
        {
            saved = DebugRegistry.StashEntries();
            TestFont.Install();
            HubPrefs.Deferred = true;
        }

        [OneTimeTearDown]
        public void RestoreGameNodes()
        {
            HubPrefs.Deferred = false;
            UnityEngine.PlayerPrefs.Save();
            TestFont.Uninstall();
            DebugRegistry.RestoreEntries(saved);
        }
    }

    /// Font của chữ hub trong test. Prefab không gán font cho chữ (HubFont gán lúc Play), nên EditMode vẽ bằng font mặc định của
    /// TMP Settings = font của game: trang nhiều tiếng Việt / ký hiệu (Trợ giúp) sinh glyph động vào asset font của game (file bị
    /// sửa) và mỗi lần dựng chậm vài giây. Ở đây tạo **một** font từ font hệ thống như HubFont (dynamic, nhiều atlas, không lưu
    /// thành file) cho cả lượt chạy, đưa vào HubFont; TestPanel.Build gán nó cho mọi chữ của panel vừa dựng.
    internal static class TestFont
    {
        /// Font ký hiệu của hệ điều hành làm fallback (›, ⋯, ▶… mà font chữ thường thiếu): không có thì TMP tìm tiếp ở font game.
        private static readonly string[] Symbols = { "Segoe UI Symbol", "Apple Symbols", "Noto Sans Symbols", "DejaVu Sans" };

        private static TMP_FontAsset font;
        private static TMP_FontAsset symbols;

        internal static TMP_FontAsset Current => font;

        internal static void Install()
        {
            font = HubFont.CreateFromSystem();
            if (font)
            {
                symbols = HubFont.Create(Symbols, null);
                font.fallbackFontAssetTable = symbols ? new List<TMP_FontAsset> { symbols } : new List<TMP_FontAsset>();
            }
            else UnityEngine.Debug.LogWarning("[DebugHub tests] Máy không có font hệ thống có tiếng Việt: test vẽ bằng font mặc định của TMP.");
            // null cũng gán: HubFont không tự tạo font nào trong lúc test.
            HubFont.Use(font);
        }

        internal static void Uninstall()
        {
            HubFont.Forget();
            HubFont.Release(symbols);
            HubFont.Release(font);
            symbols = null;
            font = null;
        }

        /// Gán font test cho mọi chữ dưới <paramref name="root"/> (kể cả template đang tắt), như HubFont.Apply lúc Play.
        internal static void Apply(UnityEngine.GameObject root) => HubFont.Apply(root);
    }
}
