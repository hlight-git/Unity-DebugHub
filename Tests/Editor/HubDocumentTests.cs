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

        /// Thứ tự con = thứ tự vẽ: bubble dưới cùng, panel trên cùng. Chỗ trống không nuốt chạm của game.
        [Test]
        public void Layers_StackInDrawOrder_AndLetTouchesThrough()
        {
            var root = instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble).parent;
            CollectionAssert.AreEqual(new[] { "Bubble", "Toast", "Password", "Panel" }, root.Children().Select(c => c.name).ToArray());
            Assert.AreEqual(PickingMode.Ignore, root.pickingMode);
            Assert.IsTrue(root.Children().All(c => c.pickingMode == PickingMode.Ignore));
        }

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
            instance.GetComponent<HubDocument>().Layer(HubLayer.Bubble);
            Assert.AreSame(asset, ui.panelSettings);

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
    }
}
