using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    public class HubDocumentTests
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";
        private GameObject instance;

        [SetUp]
        public void SetUp() => instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH));

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(instance);

        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] DrawOrder = { "Overlay", "Dock", "Bubble", "Password", "Panel", "Palette", "Toast" };

        /// Thứ tự con = thứ tự vẽ: ô FPS / ô log nổi dưới cùng, bảng lệnh trên panel, dòng kết quả trên cùng. Chỗ trống không nuốt chạm của game.
        [Test]
        public void Layers_StackInDrawOrder_AndLetTouchesThrough()
        {
            var root = instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble).parent;
            CollectionAssert.AreEqual(DrawOrder, root.Children().Select(c => c.name).ToArray());
            Assert.AreEqual(PickingMode.Ignore, root.pickingMode);
            Assert.IsTrue(root.Children().All(c => c.pickingMode == PickingMode.Ignore));
        }

        /// Dòng kết quả hiện cả lúc panel mở (copy, lỗi nhập): nó vẽ trên ngăn kéo (lớp trên cùng), nhưng không bấm được và không chặn
        /// chạm — chạm vào chỗ nó đứng trúng thứ bên dưới (P3f, như bản uGUI).
        [Test]
        public void Toast_WhilePanelIsOpen_IsDrawnAboveThePanel_AndLetsTouchesThrough()
        {
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            panel.Show(new DebugPage("Mở", p => p.AddText("nội dung")));
            panel.ShowReport("đã copy address", false);
            TestPanel.Layout(panel);

            var toast = ((DebugHubToast)TestPanel.Field(panel, "toast")).View;
            var root = toast.parent.parent;
            Assert.AreEqual(root.childCount - 1, root.IndexOf(toast.parent), "lớp trên cùng");
            var picked = toast.panel.Pick(toast.worldBound.center);
            Assert.IsFalse(picked == toast || toast.Contains(picked), "dòng kết quả không nhận chạm");
        }

        /// Máy người chơi chưa mở khoá: DebugHub.Update mỗi frame và DebugHub.Visible = false (ẩn hub) không được dựng
        /// UI nào — không element, không FontAsset. Chỉ còn component trên prefab.
        [Test]
        public void LockedHiddenHub_UpdateAndHide_BuildNothing()
        {
            LogRecorder.Reset();
            var entry = instance.GetComponentInChildren<DebugHubEntry>(true);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            Assert.IsFalse(entry.Activating);

            Update();
            // Thân của DebugHub.Visible = false: instance chỉ có sau Awake, EditMode không gọi.
            entry.Activating = false;
            panel.HideResult();
            panel.Close();

            var layers = (VisualElement[])typeof(HubDocument).GetField("layers", PRIVATE).GetValue(instance.GetComponent<HubDocument>());
            Assert.IsNull(layers[0], "hub đã dựng cây element");
        }

        /// UIDocument tắt rồi bật (tắt component, hay cả object) thì bỏ gốc cũ, dựng gốc rỗng mới. Lớp cũ — kèm element
        /// mà các component đang giữ — phải về gốc mới: qua Layer, và qua DebugHub.Update khi không ai hỏi lại Layer.
        [Test]
        public void UIDocumentToggled_SameLayersRejoinTheNewRoot_WithTheirChildren()
        {
            var document = instance.GetComponent<HubDocument>();
            var ui = instance.GetComponent<UIDocument>();
            var layer = document.Layer(HubLayer.Toast);
            var probe = new VisualElement { name = "Probe" };
            layer.Add(probe);
            var oldRoot = ui.rootVisualElement;

            ui.enabled = false;
            ui.enabled = true;
            Assert.AreNotSame(oldRoot, ui.rootVisualElement, "UIDocument dựng gốc mới khi bật lại");
            Assert.AreSame(layer, document.Layer(HubLayer.Toast));
            var root = ui.rootVisualElement;
            Assert.AreSame(root, layer.parent);
            Assert.AreSame(layer, probe.parent);
            CollectionAssert.AreEqual(DrawOrder, root.Children().Select(c => c.name).ToArray());
            Assert.IsTrue(root.ClassListContains("hub"));
            Assert.AreEqual(PickingMode.Ignore, root.pickingMode);
            Assert.Greater(root.styleSheets.count, 0);
            Assert.IsNotNull(root.style.unityFontDefinition.value.fontAsset);

            ui.enabled = false;
            ui.enabled = true;
            Update();
            Assert.AreSame(ui.rootVisualElement, layer.parent, "DebugHub.Update gắn lại lớp vào gốc mới");
        }

        /// Ký tự font không có thành `?` trước khi vẽ: tra trên chính font hub vẽ (font OS kèm fallback font game, hoặc font
        /// game), không phải font TMP. Không dựng được font nào (TMP không giữ TTF) thì font của theme vẽ — không biết trước
        /// nó có gì, coi như có hết.
        [Test]
        public void HasGlyph_AsksTheHubFont_AndAllowsEverythingWithoutOne()
        {
            Assert.IsTrue(HubDocument.HasGlyph('ứ'));
            Assert.IsFalse(HubDocument.HasGlyph(0x1F634), "font hub không có emoji");

            var font = typeof(HubDocument).GetField("font", BindingFlags.Static | BindingFlags.NonPublic);
            var active = typeof(HubDocument).GetField("activeFont", BindingFlags.Static | BindingFlags.NonPublic);
            var saved = font.GetValue(null);
            var savedActive = active.GetValue(null);
            font.SetValue(null, null);
            active.SetValue(null, null);
            try { Assert.IsTrue(HubDocument.HasGlyph(0x1F634)); }
            finally
            {
                font.SetValue(null, saved);
                active.SetValue(null, savedActive);
            }
        }

        /// Tắt font OS trên component (cổng máy thật trượt): gốc không có class hub--system-font, chữ về font game và cỡ cũ.
        [Test]
        public void SystemFontOff_FallsBackToTheGameFontAndItsSizes()
        {
            var document = instance.GetComponent<HubDocument>();
            typeof(HubDocument).GetField("systemFont", PRIVATE).SetValue(document, false);
            var root = document.Layer(HubLayer.Panel).parent;

            Assert.IsFalse(root.ClassListContains("hub--system-font"));
            Assert.AreSame(HubDocument.GameFont, root.style.unityFontDefinition.value.fontAsset);
        }

        private void Update() =>
            typeof(DebugHub).GetMethod("Update", PRIVATE).Invoke(instance.GetComponent<DebugHub>(), null);

        [Test]
        public void Root_UsesAFontMadeFromTheGameTtf()
        {
            var root = instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble).parent;
            Assert.IsNotNull(root.style.unityFontDefinition.value.fontAsset);
        }

        /// Unity có thể huỷ FontAsset tạo lúc chạy giữa hai lần dựng (UnloadUnusedAssets sau khi nạp scene, hoặc giữa hai
        /// lượt test): tham chiếu tĩnh còn nhưng đã chết — hub dựng sau phải tạo lại chứ không đứng không font.
        [Test]
        public void Font_DestroyedByUnity_IsMadeAgain()
        {
            instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble);
            var cache = typeof(HubDocument).GetField("font", BindingFlags.Static | BindingFlags.NonPublic);
            Object.DestroyImmediate((Object)cache.GetValue(null));

            var other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH));
            try
            {
                var root = other.GetComponent<HubDocument>().Layer(HubLayer.Bubble).parent;
                Assert.IsNotNull(root.style.unityFontDefinition.value.fontAsset);
            }
            finally { Object.DestroyImmediate(other); }
        }

        /// Scene để đúng thứ tự của asset thì dùng chung asset; khác thì một bản riêng — asset của package không bị sửa.
        [Test]
        public void SortingOrder_SameAsAsset_Shares_Different_UsesACopy()
        {
            var ui = instance.GetComponent<UIDocument>();
            var asset = ui.panelSettings;
            // Màn giả lập của assembly test cần bản riêng (targetTexture): tắt cho test này để thấy luật dùng chung của máy thật.
            HubScreen.StopSimulating();
            try
            {
                instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble);
                Assert.AreSame(asset, ui.panelSettings);
            }
            finally { HubScreen.Simulate(RegistryIsolation.SCREEN); }

            var other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH));
            try
            {
                var hub = other.GetComponent<HubDocument>();
                typeof(HubDocument).GetField("sortingOrder", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hub, 10f);
                hub.Layer(HubLayer.Bubble);
                var copy = other.GetComponent<UIDocument>().panelSettings;
                Assert.AreNotSame(asset, copy);
                Assert.AreEqual(10f, copy.sortingOrder);
                Assert.AreEqual(30000f, asset.sortingOrder, "asset của package giữ nguyên");
                Object.DestroyImmediate(copy);
            }
            finally { Object.DestroyImmediate(other); }
        }

        /// Cỡ của cả hub (HubScale qua panel.UiScale) áp lên PanelSettings của bản riêng, không sửa asset của package. Asset là
        /// "Constant Pixel Size": hub tự tính đơn vị panel (HubScale.ScreenUnit) vì "Scale With Screen Size" của UI Toolkit không có
        /// công thức đó.
        [Test]
        public void UiScale_AppliesToAnOwnPanelSettings_AndLeavesTheAssetAlone()
        {
            var ui = instance.GetComponent<UIDocument>();
            var asset = ui.panelSettings;
            Assert.AreEqual(PanelScaleMode.ConstantPixelSize, asset.scaleMode);
            Assert.AreEqual(1f, asset.scale);
            var unit = HubScale.ScreenUnit(HubScreen.Width, HubScreen.Height);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);

            panel.UiScale = HubDensity.COMPACT_SCALE;
            Assert.AreNotSame(asset, ui.panelSettings);
            Assert.AreEqual(unit * HubDensity.COMPACT_SCALE, ui.panelSettings.scale, 0.0001f);
            Assert.AreEqual(1f, asset.scale, "asset của package giữ nguyên");
            var copy = ui.panelSettings;

            panel.UiScale = 1.2f;
            Assert.AreSame(copy, ui.panelSettings, "một bản riêng cho cả phiên");
            Assert.AreEqual(unit * 1.2f, ui.panelSettings.scale, 0.0001f);
        }

        /// Đơn vị panel: trung bình nhân của tỉ lệ ngang / dọc so với 1080×1920 (chữ cùng cỡ khi xoay máy), nhưng khung không thấp hơn
        /// HubScale.MIN_CANVAS_HEIGHT — màn ngang chạm trần (điện thoại nhiều, máy tính bảng ít); màn dọc giữ trung bình nhân.
        [TestCase(1080f, 1920f, 1f)]
        [TestCase(1080f, 2160f, 1.0607f)]
        [TestCase(1080f, 2400f, 1.1180f)]
        [TestCase(1536f, 2048f, 1.2317f)]
        [TestCase(2048f, 1536f, 1.0667f)]
        [TestCase(2658f, 960f, 0.6667f)]
        [TestCase(2400f, 1080f, 0.75f)]
        public void ScreenUnit_GeometricMean_CappedByMinCanvasHeight(float width, float height, float expected)
        {
            Assert.AreEqual(expected, HubScale.ScreenUnit(width, height), 0.0005f);
            Assert.GreaterOrEqual(height / HubScale.ScreenUnit(width, height), HubScale.MIN_CANVAS_HEIGHT - 0.01f);
        }

        /// Gọn thu cả hub 0,6: cùng một panel, nhãn row nhỏ lại đúng tỉ lệ trên màn (pixel), bề ngang tính theo đơn vị panel rộng ra
        /// 1 / 0,6 — lưới hai cột của Gọn đo theo đơn vị này.
        ///
        /// Tên mở đầu "UiScale_" có chủ đích: NUnit chạy theo tên, test này vẽ chữ bằng font của hub nên phải chạy SAU
        /// Font_DestroyedByUnity_IsMadeAgain — font bị huỷ lúc còn glyph chờ trong hàng cập nhật atlas của TextCore thì mọi lần sinh chữ
        /// sau đó (WidgetTests gõ chữ…) ném MissingReferenceException tới khi reload domain.
        [Test]
        public void UiScale_Compact_ShrinksTheWholeHub_AndWidensThePanelInUnits()
        {
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            panel.Show(new DebugPage("Cỡ", p => p.AddButton("row", () => { })));
            panel.UiScale = 1f;
            TestPanel.ApplyPanelSettings(panel);
            TestPanel.Layout(panel);
            var root = instance.GetComponent<UIDocument>().rootVisualElement;
            var comfy = root.layout.width;
            Assume.That(comfy > 10f, "panel EditMode chưa có bề ngang");

            panel.UiScale = HubDensity.COMPACT_SCALE;
            TestPanel.ApplyPanelSettings(panel);
            TestPanel.Layout(panel);

            Assert.AreEqual(comfy / HubDensity.COMPACT_SCALE, root.layout.width, 1f);
        }

        /// Project đổi màu accent và chiều cao row chỉ bằng một USS kéo vào ô Theme Override — không sửa package.
        [Test]
        public void ThemeOverride_ChangesAccentAndRowHeight_WithoutTouchingThePackage()
        {
            var probe = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.hlight.debug-hub/Tests/Editor/Fixtures/ThemeProbe.uss");
            Assert.IsNotNull(probe);
            typeof(HubDocument).GetField("themeOverride", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(instance.GetComponent<HubDocument>(), probe);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            panel.Show(new DebugPage("Theme", page => page.AddNavigation("Mục", new DebugPage("x", _ => { }))));
            TestPanel.Layout(panel);

            var row = TestPanel.Rows(panel)[0];
            Assert.AreEqual(160f, row.layout.height, 1f);
            var chevron = row.Q<Label>(className: "row__chevron");
            // Màu 8-bit làm tròn kênh khác 1e-5 của so sánh Color của Unity: so từng kênh với sai số 0.01.
            var accent = chevron.resolvedStyle.color;
            Assert.AreEqual(1f, accent.r, 0.01f, "accent #FFB86B (r)");
            Assert.AreEqual(0.722f, accent.g, 0.01f, "accent #FFB86B (g)");
            Assert.AreEqual(0.42f, accent.b, 0.01f, "accent #FFB86B (b)");
        }

        /// Màu trong chuỗi rich text (`<color=…>` của Palette) cũng theo Theme Override: đọc lại từ biến --hub-* của gốc
        /// mỗi lần style resolve, không phải hằng trong code.
        [Test]
        public void ThemeOverride_AlsoRecolorsRichText()
        {
            var probe = AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.hlight.debug-hub/Tests/Editor/Fixtures/ThemeProbe.uss");
            typeof(HubDocument).GetField("themeOverride", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(instance.GetComponent<HubDocument>(), probe);
            var panel = instance.GetComponentInChildren<DebugHubPanel>(true);
            try
            {
                panel.Show(new DebugPage("Theme", page => page.AddText("x")));
                TestPanel.Layout(panel);

                Assert.AreEqual("#00FF00", Palette.WARN, "--hub-warn của ThemeProbe");
                Assert.AreEqual("<color=#00FF00>x</color>", Palette.Wrap("x", TextStyle.Warn));
                Assert.AreEqual("#FF7A7E", Palette.BAD, "biến không ghi đè giữ giá trị của package");
            }
            finally { Palette.ResetColors(); }
        }
    }
}
