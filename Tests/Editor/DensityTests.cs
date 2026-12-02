using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Mật độ Gọn / Thoáng: tự chọn, lưu, row hẹp. P2 chỉ mang phần không vẽ; test lưới hai cột / hover / đổi mật độ giữ stack
    /// (P3c, P3d, P3a) còn ở `ugui-final`, xem reports/uitk-mainline/tests.csv.
    public class DensityTests
    {
        private bool hadSaved;
        private string saved;

        [SetUp]
        public void SetUp()
        {
            hadSaved = HubStore.HasKey(HubDensity.KEY);
            saved = HubStore.GetString(HubDensity.KEY, string.Empty);
            HubDensity.Unload();
        }

        [TearDown]
        public void TearDown()
        {
            if (hadSaved) HubStore.SetString(HubDensity.KEY, saved);
            else HubStore.DeleteKey(HubDensity.KEY);
            HubDensity.Unload();
        }

        #region Tự chọn và lưu

        [TestCase(false, false, "", "", ExpectedResult = DebugHubDensity.Compact)]   // Editor, PC, Mac
        [TestCase(true, false, "samsung SM-A055F", "Mali-G52", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase(true, true, "samsung SM-A055F", "Mali-G52", ExpectedResult = DebugHubDensity.Compact)] // cắm chuột
        [TestCase(true, false, "Google sdk_gphone64_x86_64", "Android Emulator OpenGL ES Translator (Google SwiftShader)",
            ExpectedResult = DebugHubDensity.Compact)]                                                  // máy ảo Android Studio
        [TestCase(true, false, "samsung SM-S908N", "NVIDIA GeForce GTX 1650/PCIe/SSE2",
            ExpectedResult = DebugHubDensity.Compact)]                                                  // giả lập giữ tên máy thật
        [TestCase(true, false, "NVIDIA SHIELD Android TV", "NVIDIA Tegra X1", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase(true, false, null, null, ExpectedResult = DebugHubDensity.Comfy)]
        public DebugHubDensity AutoPick_ByPointerAndEmulatorMarkers(bool mobile, bool mouse, string model, string gpu) =>
            HubDensity.AutoPick(mobile, mouse, model, gpu);

        [TestCase("Comfy", ExpectedResult = DebugHubDensity.Comfy)]
        [TestCase("Compact", ExpectedResult = DebugHubDensity.Compact)]
        [TestCase("", ExpectedResult = DebugHubDensity.Compact)]       // chưa chọn tay: đoán
        [TestCase("Huge", ExpectedResult = DebugHubDensity.Compact)]   // bản lưu hỏng: đoán
        [TestCase("7", ExpectedResult = DebugHubDensity.Compact)]      // số ngoài enum: đoán
        public DebugHubDensity Resolve_SavedChoiceWins_OtherwiseAutoPick(string stored) =>
            HubDensity.Resolve(stored, () => DebugHubDensity.Compact);

        [Test]
        public void Setting_Persists_AndRaisesChangedOnlyWhenItChanges()
        {
            DebugHub.Density = DebugHubDensity.Comfy;
            var seen = new List<DebugHubDensity>();
            void Record(DebugHubDensity value) => seen.Add(value);
            DebugHub.DensityChanged += Record;
            try
            {
                DebugHub.Density = DebugHubDensity.Compact;
                DebugHub.Density = DebugHubDensity.Compact;
                CollectionAssert.AreEqual(new[] { DebugHubDensity.Compact }, seen);
                Assert.AreEqual("Compact", HubStore.GetString(HubDensity.KEY));

                HubDensity.Unload();
                Assert.AreEqual(DebugHubDensity.Compact, DebugHub.Density, "mở app lại đọc đúng bản đã chọn");
            }
            finally { DebugHub.DensityChanged -= Record; }
        }

        #endregion

        #region Row hẹp

        [Test]
        public void Narrow_IsRunNowActionsAndWritableBools_Only()
        {
            Assert.IsTrue(NodeRenderer.IsNarrow(Node.Action("run", () => { })));
            Assert.IsTrue(NodeRenderer.IsNarrow(Node.Value("flag", () => true, v => { })));

            Assert.IsFalse(NodeRenderer.IsNarrow(new ActionNode
                { Label = "take", Parameters = new[] { new DebugParameter("amount", typeof(int)) } }));
            Assert.IsFalse(NodeRenderer.IsNarrow(new ActionNode { Label = "wait", Awaitable = true }));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value<bool>("readonly", () => true, null)));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value("number", () => 1, v => { })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Value("mode", () => DebugHubDensity.Comfy, v => { })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Choice("to", () => "a", v => { }, () => new[] { "a" })));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Folder("folder", () => new DebugNode[0])));
            Assert.IsFalse(NodeRenderer.IsNarrow(Node.Text("text")));
        }

        #endregion

        #region Lưới hai cột

        #endregion

        #region Hover

        #endregion

    }
}
