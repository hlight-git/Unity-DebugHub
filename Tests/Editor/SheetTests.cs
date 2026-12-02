using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Hlight.Debug.Hub.Tests
{
    /// Ngăn kéo: neo cạnh theo hướng màn hình + Đổi phía, Nửa / Toàn màn, tay nắm (bấm, kéo), Esc hạ nấc, lệnh đóng panel ở Nửa màn coi như ở
    /// lại, nút ở header, lưu qua phiên + `hub.half` / `hub.flip`, dòng kết quả đứng trên ngăn; các mục `⋯` (thứ tự, Copy / Dán bộ ghim qua
    /// clipboard giả). Panel thật từ prefab.
    public class SheetTests
    {
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private string clipboard;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            clipboard = string.Empty;
            HubClipboard.Use(() => clipboard, text => clipboard = text);
            panel = TestPanel.Build();
            // Mặc định của sản phẩm (chưa lưu gì): Nửa màn, phía chính.
            HubSheet.Unload();
        }

        [TearDown]
        public void TearDown()
        {
            HubClipboard.Reset();
            TestPanel.Destroy(panel);
            prefs.Restore();
        }

        private RectTransform Window => TestPanel.WindowOf(panel);
        private RectTransform Root => (RectTransform)panel.transform;

        /// Window trong toạ độ local của panel (neo và pivot ở góc dưới trái, xem DebugHubPanel.Place).
        private Rect WindowRect() => new(Window.anchoredPosition + Root.rect.min, Window.sizeDelta);

        private bool Landscape => HubSheet.IsLandscape(panel.DockArea());

        /// Hướng mà "sâu thêm" ứng với, trong toạ độ local của panel.
        private Vector2 Inward(SheetEdge edge) => edge switch
        {
            SheetEdge.Bottom => Vector2.up,
            SheetEdge.Top => Vector2.down,
            SheetEdge.Right => Vector2.left,
            _ => Vector2.right,
        };

        private void AssertSheet(SheetEdge edge, bool half)
        {
            var area = panel.DockArea();
            var rect = WindowRect();
            const float T = DebugHubPanel.HANDLE_THICKNESS;
            Assert.AreEqual(edge, panel.DockedEdge);
            if (HubSheet.Spans(edge))
            {
                var depth = (half ? area.height * HubSheet.HALF_HEIGHT : area.height) - T;
                Assert.AreEqual(area.width, rect.width, 1f, "rộng hết vùng an toàn");
                Assert.AreEqual(area.xMin, rect.xMin, 1f);
                Assert.AreEqual(depth, rect.height, 1f, half ? "Nửa màn" : "Toàn màn");
                if (edge == SheetEdge.Bottom) Assert.AreEqual(area.yMin, rect.yMin, 1f, "đứng trên mép dưới vùng an toàn");
                else Assert.AreEqual(area.yMax, rect.yMax, 1f, "treo dưới mép trên vùng an toàn");
            }
            else
            {
                var depth = (half
                    ? Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.HALF_WIDTH, HubSheet.MIN_SIDE_WIDTH))
                    : area.width) - T;
                Assert.AreEqual(area.height, rect.height, 1f, "cao hết vùng an toàn");
                Assert.AreEqual(depth, rect.width, 1f, half ? "Nửa màn" : "Toàn màn");
                if (edge == SheetEdge.Right) Assert.AreEqual(area.xMax, rect.xMax, 1f);
                else Assert.AreEqual(area.xMin, rect.xMin, 1f);
            }
            Assert.IsFalse(TestPanel.BackgroundOf(panel).gameObject.activeSelf, "không còn nền tối");
        }

        private SheetEdge NaturalEdge => Landscape ? SheetEdge.Right : SheetEdge.Bottom;
        private SheetEdge FlippedEdge => Landscape ? SheetEdge.Left : SheetEdge.Top;

        #region Cạnh

        [TestCase(1080f, 2340f, false, ExpectedResult = "Bottom")]
        [TestCase(1080f, 2340f, true, ExpectedResult = "Top")]
        [TestCase(2340f, 1080f, false, ExpectedResult = "Right")]
        [TestCase(2340f, 1080f, true, ExpectedResult = "Left")]
        public string EdgeOf_TwoEdgesPerOrientation(float width, float height, bool flipped)
        {
            HubSheet.Assume(DebugHubSheet.Half, flipped);
            return HubSheet.EdgeOf(new Rect(0f, 0f, width, height)).ToString();
        }

        /// Đổi phía nhớ riêng cho từng hướng: xoay máy thì về cạnh đã chọn cho hướng đó.
        [Test]
        public void Flip_IsRememberedPerOrientation()
        {
            HubSheet.SetFlipped(false, true);

            Assert.IsTrue(HubSheet.Flipped(false));
            Assert.IsFalse(HubSheet.Flipped(true));
            Assert.AreEqual(1, PlayerPrefs.GetInt(HubSheet.FLIP_PORTRAIT_KEY, 0));
            HubSheet.Unload();
            Assert.IsTrue(HubSheet.Flipped(false), "đọc lại từ PlayerPrefs");
        }

        #endregion

        #region Layout

        [Test]
        public void Default_IsHalf_AtTheNaturalEdge()
        {
            panel.Show(CommandsPage.Root());

            Assert.IsTrue(panel.SheetHalf);
            AssertSheet(NaturalEdge, true);
        }

        [Test]
        public void Full_FillsTheSafeArea_InBothDensities()
        {
            HubSheet.Assume(DebugHubSheet.Full);
            foreach (var density in new[] { DebugHubDensity.Comfy, DebugHubDensity.Compact })
            {
                panel.Density = density;
                panel.ShowFromRoot(CommandsPage.Root());
                AssertSheet(NaturalEdge, false);
            }
        }

        [Test]
        public void Flipped_DocksAtTheOtherEdge()
        {
            HubSheet.Assume(DebugHubSheet.Half, true);
            panel.Show(CommandsPage.Root());
            AssertSheet(FlippedEdge, true);

            HubSheet.SetFlipped(Landscape, false);
            panel.ApplySheet();
            AssertSheet(NaturalEdge, true);
        }

        /// Cỡ cố định kể cả khi trang rất ngắn hay rất dài (không nhảy khi đổi trang).
        [Test]
        public void Half_SizeDoesNotFollowTheContent()
        {
            panel.Show(new DebugPage("Short", p => p.AddButton("a", () => { })));
            var size = Window.sizeDelta;
            panel.ShowFromRoot(new DebugPage("Long", p =>
            {
                for (var i = 0; i < 40; i++) p.AddButton("row " + i, () => { });
            }));

            Assert.AreEqual(size, Window.sizeDelta);
            AssertSheet(NaturalEdge, true);
        }

        /// Tay nắm: dải ở phía game, nằm sau window (window phủ phần lấn) để hai mảnh liền một khối.
        [Test]
        public void Handle_SitsOnTheGameSide_BehindTheWindow()
        {
            panel.Show(CommandsPage.Root());

            var handle = panel.Handle;
            Assert.IsNotNull(handle);
            Assert.Less(handle.GetSiblingIndex(), Window.GetSiblingIndex());
            var strip = new Rect(handle.anchoredPosition + Root.rect.min, handle.sizeDelta);
            var window = WindowRect();
            if (panel.DockedEdge == SheetEdge.Bottom) Assert.Greater(strip.yMax, window.yMax, "lộ ra phía trên window");
            if (panel.DockedEdge == SheetEdge.Right) Assert.Less(strip.xMin, window.xMin, "lộ ra phía trái window");
        }

        #endregion

        #region Đổi nấc

        [Test]
        public void HeaderButton_TogglesHalfAndFull_AndOnlyShowsAtATabRoot()
        {
            panel.Show(CommandsPage.Root());
            var button = TestPanel.KeepButtonOf(panel);
            Assert.IsTrue(button.gameObject.activeSelf, "gốc tab: có nút");

            button.onClick.Invoke();
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            AssertSheet(NaturalEdge, false);

            button.onClick.Invoke();
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
            AssertSheet(NaturalEdge, true);

            panel.Push(new DebugPage("Deep", p => p.AddButton("a", () => { })));
            Assert.IsFalse(button.gameObject.activeSelf, "trang sâu: không có nút");
        }

        [Test]
        public void HandleClick_TogglesHalfAndFull()
        {
            panel.Show(CommandsPage.Root());
            var handle = panel.Handle.GetComponent<SheetHandle>();

            handle.OnPointerClick(new PointerEventData(null));
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            handle.OnPointerClick(new PointerEventData(null));
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        /// Kéo về phía game qua giữa Nửa và Toàn: thả là Toàn; kéo ngược về sát cạnh: thả là đóng (còn dock ghim).
        [Test]
        public void Drag_SnapsToTheNearestDetent_OrCloses()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = panel.DockArea();
            var span = HubSheet.Spans(edge) ? area.height : area.width;

            panel.BeginSheetDrag();
            panel.DragSheet(Inward(edge) * span * 0.4f);
            panel.EndSheetDrag();
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            AssertSheet(edge, false);

            panel.BeginSheetDrag();
            panel.DragSheet(-Inward(edge) * span * 0.6f);
            panel.EndSheetDrag();
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "về Nửa màn");
            Assert.IsTrue(panel.IsOpen);

            panel.BeginSheetDrag();
            panel.DragSheet(-Inward(edge) * span);
            panel.EndSheetDrag();
            Assert.IsFalse(panel.IsOpen, "kéo về sát cạnh: đóng");
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "mở lại vẫn Nửa màn");
        }

        /// Esc ở gốc tab: Toàn → Nửa → đóng.
        [Test]
        public void Back_LowersOneDetent_ThenCloses()
        {
            HubSheet.Assume(DebugHubSheet.Full);
            panel.Show(CommandsPage.Root());

            panel.Back();
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(panel.SheetHalf);
            AssertSheet(NaturalEdge, true);
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "hạ tạm cho lần mở này, không đổi lựa chọn đã lưu");

            panel.Back();
            Assert.IsFalse(panel.IsOpen);

            panel.Show(CommandsPage.Root());
            Assert.IsFalse(panel.SheetHalf, "mở lại: về nấc đã lưu");
        }

        /// Panel đóng giữa lúc kéo (không có OnEndDrag): lần mở sau về đúng nấc, bấm tay nắm vẫn đổi nấc.
        [Test]
        public void Close_DuringADrag_ForgetsTheDrag()
        {
            panel.Show(CommandsPage.Root());
            var handle = panel.Handle.GetComponent<SheetHandle>();
            handle.OnBeginDrag(new PointerEventData(null));
            panel.DragSheet(Inward(panel.DockedEdge) * 300f);

            panel.Close();
            panel.Show(CommandsPage.Root());

            AssertSheet(NaturalEdge, true);
            handle.OnPointerClick(new PointerEventData(null));
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "bấm tay nắm không bị nuốt");
        }

        /// Kéo quá Toàn màn rồi kéo ngược: ngăn đi theo tay ngay (độ sâu bị kẹp lúc kéo).
        [Test]
        public void Drag_PastFull_ThenBack_FollowsTheFingerAtOnce()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = panel.DockArea();
            var span = HubSheet.Spans(edge) ? area.height : area.width;

            panel.BeginSheetDrag();
            panel.DragSheet(Inward(edge) * span * 3f);
            var full = WindowRect().size;
            panel.DragSheet(-Inward(edge) * 100f);

            Assert.AreNotEqual(full, WindowRect().size);
            panel.EndSheetDrag();
        }

        /// Nửa màn: lệnh mặc định (đóng panel sau khi chạy) coi như `.Stays()` — panel nằm đó trong lúc chơi. Toàn màn đóng như cũ.
        [Test]
        public void ClosePanelCommands_StayOnHalf_CloseOnFull()
        {
            var ran = 0;
            var node = DebugHub.Add(null, "keeprun.go", "d", () => ran++);
            try
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowInSection(panel, "keeprun", "go");
                Assert.AreEqual(1, ran);
                Assert.IsTrue(panel.IsOpen, "Nửa màn: không đóng");

                panel.SetDetent(DebugHubSheet.Full);
                TestPanel.ClickRowInSection(panel, "keeprun", "go");
                Assert.AreEqual(2, ran);
                Assert.IsFalse(panel.IsOpen, "Toàn màn: đóng như cũ");
            }
            finally
            {
                DebugHub.Remove(node);
            }
        }

        #endregion

        #region State

        /// Đổi nấc bằng nút header: dựng lại trang **một** lần, dù DebugHub cũng nghe HubSheet.Changed và gọi ApplySheet.
        [Test]
        public void DetentButton_RebuildsThePageOnce_WithTheHubListening()
        {
            panel.Show(CommandsPage.Root());
            System.Action hub = panel.ApplySheet;
            HubSheet.Changed += hub;
            try
            {
                var before = panel.Builds;
                TestPanel.KeepButtonOf(panel).onClick.Invoke();
                Assert.IsFalse(HubSheet.Half);
                Assert.AreEqual(before + 1, panel.Builds);

                before = panel.Builds;
                TestPanel.KeepButtonOf(panel).onClick.Invoke();
                Assert.AreEqual(before + 1, panel.Builds);
            }
            finally
            {
                HubSheet.Changed -= hub;
            }
        }

        /// Chỉ đổi phía: xếp lại chỗ, không dựng lại trang.
        [Test]
        public void Flip_RepositionsWithoutRebuilding()
        {
            panel.Show(CommandsPage.Root());
            var before = panel.Builds;

            HubSheet.SetFlipped(Landscape, true);
            panel.ApplySheet();

            Assert.AreEqual(before, panel.Builds);
            AssertSheet(FlippedEdge, true);
        }

        [Test]
        public void Detent_IsPersisted_AndReadBack()
        {
            panel.Show(CommandsPage.Root());

            panel.SetDetent(DebugHubSheet.Full);
            Assert.AreEqual("Full", PlayerPrefs.GetString(HubSheet.KEY, string.Empty));
            HubSheet.Unload();
            Assert.AreEqual(DebugHubSheet.Full, DebugHub.Sheet, "đọc lại từ PlayerPrefs");

            DebugHub.Sheet = DebugHubSheet.Half;
            Assert.AreEqual("Half", PlayerPrefs.GetString(HubSheet.KEY, string.Empty));
        }

        [Test]
        public void HubHalfAndFlipCommands_AreBoolsThatPersist()
        {
            var go = new GameObject("builtin");
            try
            {
                go.AddComponent<BuiltinCommands>().Initialize();
                Assert.IsTrue(DebugRegistry.Find("hub.half", out var half));
                var node = (ValueNode)half.Node;
                Assert.AreEqual(typeof(bool), node.Declared);
                Assert.AreEqual(true, node.Get(), "mặc định Nửa màn");
                node.Set(false);
                Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
                Assert.AreEqual("Full", PlayerPrefs.GetString(HubSheet.KEY, string.Empty));

                Assert.IsTrue(DebugRegistry.Find("hub.flip", out var flip));
                var flipNode = (ValueNode)flip.Node;
                Assert.AreEqual(false, flipNode.Get());
                flipNode.Set(true);
                Assert.IsTrue(HubSheet.Flipped(HubSheet.ScreenIsLandscape));
                Assert.IsFalse(HubSheet.Flipped(!HubSheet.ScreenIsLandscape), "chỉ hướng đang dùng");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PaletteCommands_SetTheDetentAndOpenThePanel()
        {
            var palette = panel.PaletteBox;
            var full = palette.HubCommands.First(c => c.Name == "Toàn màn");
            var half = palette.HubCommands.First(c => c.Name == "Nửa màn");
            Assert.IsNull(full.Detail());
            Assert.AreEqual("đang dùng", half.Detail());

            full.Run();

            Assert.IsTrue(panel.IsOpen, "bảng lệnh mở panel để thấy kết quả");
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            Assert.AreEqual("đang dùng", full.Detail());
            AssertSheet(NaturalEdge, false);

            half.Run();
            AssertSheet(NaturalEdge, true);
        }

        #endregion

        #region Result line and palette

        /// Dòng kết quả không nằm dưới mép trên của ngăn Nửa màn neo Dưới; Toàn màn hay cạnh khác thì giới hạn biến mất.
        [Test]
        public void ResultLine_StaysAboveTheHalfSheet_AtTheBottomEdge()
        {
            panel.Show(CommandsPage.Root());
            Assume.That(panel.DockedEdge == SheetEdge.Bottom, "chỉ đo được khi Game view dọc");
            var toast = TestPanel.ToastOf(panel).GetComponent<DebugHubToast>();
            var parent = (RectTransform)toast.transform.parent;
            Assume.That(parent.rect.height > 0f, "EditMode không dựng được canvas thật");
            var top = panel.DockedTop(parent);
            Assert.IsTrue(top.HasValue);

            panel.ShowReport("xin chào", false);
            Assert.GreaterOrEqual(toast.PlacedRect.yMin, top.Value - 0.5f, "dòng nằm trên đỉnh ngăn");

            panel.SetDetent(DebugHubSheet.Full);
            Assert.IsNull(panel.DockedTop(parent));
            panel.Close();
            Assert.IsNull(panel.DockedTop(parent), "panel đóng: không có ngăn nào che");
        }

        /// Bảng lệnh vẫn là lớp phủ ở đỉnh màn hình khi ngăn nằm ở cạnh.
        [Test]
        public void Palette_StillOpensAtTheTop_WithTheSheetOpen()
        {
            panel.Show(CommandsPage.Root());

            panel.OpenPalette();

            Assert.IsTrue(panel.PaletteOpen);
            Assert.IsTrue(panel.IsOpen, "bảng lệnh không đóng panel");
            AssertSheet(NaturalEdge, true);
        }

        #endregion

        #region Menu

        private List<string> MenuLabels()
        {
            panel.Show(CommandsPage.Root());
            panel.OpenMenu();
            return TestPanel.LabelsOf(panel);
        }

        [Test]
        public void Menu_HasTheHubItemsInOrder()
        {
            var labels = MenuLabels();

            int At(string start) => labels.FindIndex(l => l.StartsWith(start));
            var order = new[] { "Mật độ", "Dòng kết quả", "Cỡ panel", "Copy bộ ghim", "Dán bộ ghim", "Công cụ dev", "Trợ giúp" };
            var indexes = order.Select(At).ToList();
            CollectionAssert.DoesNotContain(indexes, -1, string.Join(" | ", labels));
            CollectionAssert.AreEqual(indexes.OrderBy(i => i).ToList(), indexes, "đúng thứ tự");
        }

        /// Lệnh cài đặt dựng sẵn (OffPage) có row trong `⋯`, đúng thứ tự, khi BuiltinCommands đã đăng ký.
        [Test]
        public void Menu_HasTheBuiltinSettingRows_InOrder()
        {
            var go = new GameObject("builtin");
            try
            {
                go.AddComponent<BuiltinCommands>().Initialize();
                var labels = MenuLabels();
                // Row của lệnh có thể mở đầu bằng thẻ màu (tên lệnh chạy ngay tô accent): tìm theo chữ.
                int At(string start) => labels.FindIndex(l => l.Contains(start));
                var order = new[] { "Cỡ chữ", "Mật độ", "Dòng kết quả", "Cỡ panel", "Đổi phía", "Dock ghim", "Bong bóng", "Ẩn hub" };
                var indexes = order.Select(At).ToList();
                CollectionAssert.DoesNotContain(indexes, -1, string.Join(" | ", labels));
                CollectionAssert.AreEqual(indexes.OrderBy(i => i).ToList(), indexes, "đúng thứ tự");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Menu_SheetChoice_SwitchesTheDetent()
        {
            MenuLabels();
            Assert.AreEqual(HubMenu.HALF, TestPanel.SelectedSegment(panel, "Cỡ panel"), "mặc định Nửa màn");

            TestPanel.PickSegment(panel, "Cỡ panel", HubMenu.FULL);
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            Assert.AreEqual(HubMenu.FULL, TestPanel.SelectedSegment(panel, "Cỡ panel"), "trang dựng lại tô đúng lựa chọn");

            TestPanel.PickSegment(panel, "Cỡ panel", HubMenu.HALF);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        /// Row cài đặt trong `⋯` không có nút `…`: công tắc cùng cột, mô tả có chỗ.
        [Test]
        public void Menu_SettingRows_HaveNoMoreButton()
        {
            var go = new GameObject("builtin");
            try
            {
                go.AddComponent<BuiltinCommands>().Initialize();
                MenuLabels();
                foreach (var row in TestPanel.Rows(panel))
                    Assert.IsFalse(row.more && row.more.gameObject.activeSelf, row.label ? row.label.text : row.name);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Menu_CopyLabel_CarriesThePinCount()
        {
            Pins.Add("keep.a", string.Empty);
            Pins.Add("keep.b", "5");

            var labels = MenuLabels();

            Assert.IsTrue(labels.Exists(l => l.Contains("Copy bộ ghim (2)")), string.Join(" | ", labels));
        }

        [Test]
        public void CopyPins_PutsOnePinPerLineOnTheClipboard_AndReports()
        {
            Pins.Add("keep.a", string.Empty);
            Pins.Add("keep.b", "5");
            MenuLabels();

            TestPanel.ClickRowContaining(panel, "Copy bộ ghim");

            Assert.AreEqual("keep.a\nkeep.b 5", clipboard);
            Assert.AreEqual("Đã copy 2 ghim", panel.LastResult);
        }

        [Test]
        public void CopyPins_WithNothingPinned_ReportsAnError()
        {
            MenuLabels();

            TestPanel.ClickRowContaining(panel, "Copy bộ ghim");

            Assert.AreEqual(string.Empty, clipboard);
            StringAssert.Contains("Chưa ghim", panel.LastResult);
        }

        [Test]
        public void PastePins_AddsLinesAfterTheExistingSet_AndCountsSkipped()
        {
            Pins.Add("keep.old", string.Empty);
            clipboard = "keep.old\nkeep.new 3\n\"quoted\"\nkeep.other";
            MenuLabels();

            TestPanel.ClickRowContaining(panel, "Dán bộ ghim");

            Assert.AreEqual("Đã thêm 2 ghim, bỏ 1 dòng", panel.LastResult);
            CollectionAssert.AreEqual(new[] { "keep.old", "keep.new", "keep.other" }, Pins.All.Select(pin => pin.Path).ToArray());
        }

        [Test]
        public void PastePins_FromAnEmptyClipboard_ReportsAnError()
        {
            clipboard = "  \n";
            MenuLabels();
            TestPanel.ClickRowContaining(panel, "Dán bộ ghim");
            StringAssert.Contains("trống", panel.LastResult);
            Assert.AreEqual(0, Pins.Count);
        }

        [Test]
        public void PastePins_WithNoValidLine_ReportsAnError_AndChangesNothing()
        {
            clipboard = "\"a b\"\n(x)";
            MenuLabels();
            TestPanel.ClickRowContaining(panel, "Dán bộ ghim");
            StringAssert.Contains("không có dòng ghim hợp lệ", panel.LastResult);
            Assert.AreEqual(0, Pins.Count);
        }

        [Test]
        public void PalettePasteCommand_UsesTheSameClipboardPath()
        {
            clipboard = "keep.p 1";
            var command = panel.PaletteBox.HubCommands.First(c => c.Name == "Dán bộ ghim");

            command.Run();

            Assert.AreEqual(1, Pins.Count);
            Assert.AreEqual("Đã thêm 1 ghim, bỏ 0 dòng", panel.LastResult);
        }

        #endregion
    }
}
