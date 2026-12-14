using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hlight.Debug.Hub.Tests
{
    /// Ngăn kéo: neo cạnh theo hướng màn hình + Đổi phía, Nửa / Toàn màn, tay nắm (bấm, kéo), Esc hạ nấc, lệnh đóng panel ở Nửa màn coi như ở
    /// lại, nút ở header, lưu qua phiên + `hub.half` / `hub.flip`; các mục `⋯` (thứ tự, Copy / Dán bộ ghim qua clipboard giả). Panel thật
    /// từ prefab.
    ///
    /// P3d (uitk-mainline): viết lại từ bản uGUI — rect đọc từ layout của UI Toolkit (gốc trên-trái, y xuống) sau TestPanel.Layout thay
    /// RectTransform; tay nắm bấm / kéo bằng sự kiện pointer thật (SheetGrip) thay OnPointerClick / OnBeginDrag. P3f: dòng kết quả trên mép
    /// ngăn (PlacedRect theo toạ độ panel, y xuống) và lệnh hub của bảng lệnh.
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

        private VisualElement Window => TestPanel.WindowOf(panel);

        /// Window trong toạ độ của lớp phủ (lớp phủ phủ cả panel từ gốc 0, 0 — cùng hệ với DockArea).
        private Rect WindowRect()
        {
            TestPanel.Layout(panel);
            return Window.worldBound;
        }

        private Rect Area()
        {
            TestPanel.Layout(panel);
            return panel.Sheet.DockArea();
        }

        private bool Landscape => HubSheet.IsLandscape(Area());

        /// Hướng mà "sâu thêm" ứng với, trong toạ độ panel (y xuống).
        private static Vector2 Inward(SheetEdge edge) => edge switch
        {
            SheetEdge.Bottom => Vector2.down,
            SheetEdge.Top => Vector2.up,
            SheetEdge.Right => Vector2.left,
            _ => Vector2.right,
        };

        private void AssertSheet(SheetEdge edge, bool half)
        {
            var area = Area();
            var rect = WindowRect();
            const float T = SheetController.HANDLE_THICKNESS;
            Assert.Greater(area.width, 10f, "panel EditMode phải có cỡ");
            Assert.AreEqual(edge, panel.DockedEdge);
            if (HubSheet.Spans(edge))
            {
                var depth = (half ? area.height * HubSheet.Fraction(true) : area.height) - T;
                Assert.AreEqual(area.width, rect.width, 1f, "rộng hết vùng an toàn");
                Assert.AreEqual(area.xMin, rect.xMin, 1f);
                Assert.AreEqual(depth, rect.height, 1f, half ? "Nửa màn" : "Toàn màn");
                if (edge == SheetEdge.Bottom) Assert.AreEqual(area.yMax, rect.yMax, 1f, "đứng trên mép dưới vùng an toàn");
                else Assert.AreEqual(area.yMin, rect.yMin, 1f, "treo dưới mép trên vùng an toàn");
            }
            else
            {
                var depth = (half
                    ? Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.Fraction(false), HubSheet.MIN_SIDE_WIDTH))
                    : area.width) - T;
                Assert.AreEqual(area.height, rect.height, 1f, "cao hết vùng an toàn");
                Assert.AreEqual(depth, rect.width, 1f, half ? "Nửa màn" : "Toàn màn");
                if (edge == SheetEdge.Right) Assert.AreEqual(area.xMax, rect.xMax, 1f);
                else Assert.AreEqual(area.xMin, rect.xMin, 1f);
            }
            Assert.IsNull(TestPanel.Find<VisualElement>(panel, "BG"), "không còn nền tối");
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
            Assert.AreEqual(1, HubStore.GetInt(HubSheet.FLIP_PORTRAIT_KEY, 0));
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
            var size = WindowRect().size;
            panel.ShowFromRoot(new DebugPage("Long", p =>
            {
                for (var i = 0; i < 40; i++) p.AddButton("row " + i, () => { });
            }));

            Assert.AreEqual(size, WindowRect().size);
            AssertSheet(NaturalEdge, true);
        }

        /// Nửa màn không phí một dòng cho Đã ghim rỗng; Toàn màn vẫn có (mở ra là lời chỉ cách ghim).
        [Test]
        public void Half_HidesAnEmptyPinsSection_FullKeepsIt()
        {
            Assert.AreEqual(0, Pins.Count);
            panel.Show(CommandsPage.Root());
            Assert.IsTrue(panel.SheetHalf);
            CollectionAssert.DoesNotContain(panel.SectionIds, CommandsPage.PINS_SECTION);

            panel.SetDetent(DebugHubSheet.Full);
            CollectionAssert.Contains(panel.SectionIds, CommandsPage.PINS_SECTION);
        }

        /// Tay nắm: dải ở phía game của window, viên ở giữa.
        [Test]
        public void Handle_SitsOnTheGameSide_OfTheWindow()
        {
            panel.Show(CommandsPage.Root());
            var window = WindowRect();
            var strip = panel.Sheet.Handle.worldBound;
            var pill = panel.Sheet.Handle.Q("Pill").worldBound;

            Assert.AreEqual(SheetController.HANDLE_THICKNESS, HubSheet.Spans(panel.DockedEdge) ? strip.height : strip.width, 0.5f);
            if (panel.DockedEdge == SheetEdge.Bottom) Assert.AreEqual(window.yMin, strip.yMax, 0.5f, "dải ngay trên window");
            if (panel.DockedEdge == SheetEdge.Right) Assert.AreEqual(window.xMin, strip.xMax, 0.5f, "dải ngay trái window");
            Assert.AreEqual(strip.center.x, pill.center.x, 0.5f, "viên ở giữa");
            Assert.AreEqual(strip.center.y, pill.center.y, 0.5f, "viên ở giữa");
        }

        #endregion

        #region Đổi nấc

        [Test]
        public void HeaderButton_TogglesHalfAndFull_AndOnlyShowsAtATabRoot()
        {
            panel.Show(CommandsPage.Root());
            var button = TestPanel.KeepButtonOf(panel);
            Assert.IsTrue(button.Shown(), "gốc tab: có nút");
            Assert.IsTrue(button.ClassListContains("hub-tool--on"), "Nửa màn: sáng");

            TestPanel.Click(button);
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            AssertSheet(NaturalEdge, false);
            Assert.IsFalse(button.ClassListContains("hub-tool--on"), "Toàn màn: mờ");

            TestPanel.Click(button);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
            AssertSheet(NaturalEdge, true);

            panel.Push(new DebugPage("Deep", p => p.AddButton("a", () => { })));
            Assert.IsFalse(button.Shown(), "trang sâu: không có nút");
        }

        [Test]
        public void HandleClick_TogglesHalfAndFull()
        {
            panel.Show(CommandsPage.Root());

            TestPanel.Tap(panel.Sheet.Handle);
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            TestPanel.Tap(panel.Sheet.Handle);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        /// Kéo tay nắm bằng pointer thật: vượt ngưỡng mới là kéo (không đổi nấc như bấm), thả ở đâu ngăn đứng ở đó.
        [Test]
        public void HandleDrag_ByPointer_FollowsTheFinger_AndStaysWhereReleased()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = Area();
            var span = HubSheet.Spans(edge) ? area.height : area.width;
            var before = WindowRect().size;

            var at = TestPanel.Press(panel.Sheet.Handle, Inward(edge) * span * 0.3f);
            Assert.AreNotEqual(before, WindowRect().size, "ngăn đi theo tay");
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "chưa thả: chưa đổi nấc");
            var dragged = HubSheet.Spans(edge) ? WindowRect().height : WindowRect().width;
            // Dừng tay rồi mới nhấc (quá cửa sổ vận tốc): không có đà, điểm chiếu là đúng chỗ tay.
            System.Threading.Thread.Sleep((int)(VelocityTracker.WINDOW * 1000f) + 50);
            TestPanel.Mouse(panel.Sheet.Handle, EventType.MouseUp, at);

            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "chưa tới gần mép: vẫn là Nửa màn");
            var released = HubSheet.Spans(edge) ? WindowRect().height : WindowRect().width;
            Assert.AreEqual(dragged, released, 2f, "đứng đúng chỗ thả, không nhảy về 52%");
            AssertSheet(edge, true);
        }

        /// Kéo gần hết vùng: thả là Toàn; kéo ngược về giữa: Nửa màn đứng đúng chỗ đó và nhớ cho lần mở sau; về sát cạnh: đóng (còn dock
        /// ghim).
        [Test]
        public void Drag_StaysWhereReleased_SnapsFullNearTheEnd_OrCloses()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = Area();
            var span = HubSheet.Spans(edge) ? area.height : area.width;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(Inward(edge) * span * 0.45f);
            panel.Sheet.EndDrag();
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "quá FULL_SNAP: Toàn màn");
            AssertSheet(edge, false);

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(-Inward(edge) * span * 0.6f);
            panel.Sheet.EndDrag();
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent, "về Nửa màn");
            Assert.IsTrue(panel.IsOpen);
            if (HubSheet.Spans(edge))
            {
                Assert.AreEqual(0.4f, HubSheet.Fraction(true), 0.01f, "đứng ở 40%, không nhảy về 52%");
                AssertSheet(edge, true);
                HubSheet.Unload();
                Assert.AreEqual(0.4f, HubSheet.Fraction(true), 0.01f, "nhớ qua lần mở sau (HubStore)");
            }

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(-Inward(edge) * span);
            panel.Sheet.EndDrag();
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

        /// Esc ở trang sâu / khi đang tìm: lùi trang, đóng ô tìm trước khi hạ nấc.
        [Test]
        public void Back_PopsPagesAndClosesSearch_BeforeLowering()
        {
            HubSheet.Assume(DebugHubSheet.Full);
            panel.Show(CommandsPage.Root());
            panel.Push(new DebugPage("Deep", p => p.AddButton("a", () => { })));

            panel.Back();
            Assert.AreEqual(1, panel.StackDepth);
            panel.OpenSearch();
            panel.Back();
            Assert.IsFalse(((VisualElement)TestPanel.Field(panel, "searchRow")).Shown(), "đóng ô tìm");
            Assert.IsFalse(panel.SheetHalf, "chưa hạ nấc");
        }

        /// Panel đóng giữa lúc kéo: lần mở sau về đúng nấc, bấm tay nắm vẫn đổi nấc.
        [Test]
        public void Close_DuringADrag_ForgetsTheDrag()
        {
            panel.Show(CommandsPage.Root());
            TestPanel.Press(panel.Sheet.Handle, Inward(panel.DockedEdge) * 300f);

            panel.Close();
            panel.Show(CommandsPage.Root());

            AssertSheet(NaturalEdge, true);
            Assert.IsNull(panel.Sheet.Handle.panel.GetCapturingElement(PointerId.mousePointerId), "tay nắm nhả pointer");
            TestPanel.Tap(panel.Sheet.Handle);
            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "bấm tay nắm không bị nuốt");
        }

        /// Kéo quá Toàn màn rồi kéo ngược: ngăn đi theo tay ngay (độ sâu bị kẹp lúc kéo).
        [Test]
        public void Drag_PastFull_ThenBack_FollowsTheFingerAtOnce()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = Area();
            var span = HubSheet.Spans(edge) ? area.height : area.width;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(Inward(edge) * span * 3f);
            var full = WindowRect().size;
            panel.Sheet.Drag(-Inward(edge) * 100f);

            Assert.AreNotEqual(full, WindowRect().size);
            panel.Sheet.EndDrag();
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

        /// Đổi nấc bằng nút header: dựng (hoặc vá) trang **một** lần, dù DebugHub cũng nghe HubSheet.Changed và gọi ApplySheet.
        [Test]
        public void DetentButton_RebuildsThePageOnce_WithTheHubListening()
        {
            panel.Show(CommandsPage.Root());
            System.Action hub = panel.ApplySheet;
            HubSheet.Changed += hub;
            try
            {
                var before = panel.Builds;
                TestPanel.Click(TestPanel.KeepButtonOf(panel));
                Assert.IsFalse(HubSheet.Half);
                Assert.AreEqual(before + 1, panel.Builds);

                before = panel.Builds;
                TestPanel.Click(TestPanel.KeepButtonOf(panel));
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
            Assert.AreEqual("Full", HubStore.GetString(HubSheet.KEY, string.Empty));
            HubSheet.Unload();
            Assert.AreEqual(DebugHubSheet.Full, DebugHub.Sheet, "đọc lại từ PlayerPrefs");

            DebugHub.Sheet = DebugHubSheet.Half;
            Assert.AreEqual("Half", HubStore.GetString(HubSheet.KEY, string.Empty));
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
                Assert.AreEqual("Full", HubStore.GetString(HubSheet.KEY, string.Empty));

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

        #endregion

        #region Dòng kết quả, bảng lệnh

        /// Lệnh hub "Nửa màn" / "Toàn màn" của bảng lệnh: mở panel nếu đang đóng, đổi nấc; chữ phụ "đang dùng" theo nấc.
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

        /// Dòng kết quả không nằm dưới mép trên của ngăn Nửa màn neo Dưới; Toàn màn hay panel đóng thì giới hạn biến mất.
        [Test]
        public void ResultLine_StaysAboveTheHalfSheet_AtTheBottomEdge()
        {
            panel.Show(CommandsPage.Root());
            TestPanel.Layout(panel);
            Assume.That(panel.DockedEdge == SheetEdge.Bottom, "chỉ đo được khi Game view dọc");
            var top = panel.DockedTop();
            Assert.IsTrue(top.HasValue);

            panel.ShowReport("xin chào", false);
            Assert.LessOrEqual(panel.Toast.PlacedRect.yMax, top.Value + 0.5f, "dòng nằm trên đỉnh ngăn");

            panel.SetDetent(DebugHubSheet.Full);
            TestPanel.Layout(panel);
            Assert.IsNull(panel.DockedTop());
            panel.Close();
            Assert.IsNull(panel.DockedTop(), "panel đóng: không có ngăn nào che");
        }

        /// Bảng lệnh vẫn là lớp phủ ở đỉnh màn hình khi ngăn nằm ở cạnh: không đóng panel, không đổi nấc.
        [Test]
        public void Palette_StillOpensAtTheTop_WithTheSheetOpen()
        {
            panel.Show(CommandsPage.Root());

            panel.OpenPalette();

            Assert.IsTrue(panel.PaletteOpen);
            Assert.IsTrue(panel.IsOpen, "bảng lệnh không đóng panel");
            AssertSheet(NaturalEdge, true);
            var area = Area();
            var box = panel.PaletteBox.Box.worldBound;
            Assert.Less(box.yMin, area.center.y, "hộp ở nửa trên màn hình");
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
            AssertSheet(NaturalEdge, false);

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
                    Assert.IsFalse(row.more != null && row.more.Shown(), row.label != null ? row.label.text : row.name);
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

        #region Hất và chuyển động

        private float Span(SheetEdge edge)
        {
            var area = Area();
            return HubSheet.Spans(edge) ? area.height : area.width;
        }

        private float Depth()
        {
            var rect = WindowRect();
            return (HubSheet.Spans(panel.DockedEdge) ? rect.height : rect.width) + SheetController.HANDLE_THICKNESS;
        }

        private VisualElement SheetElement => (VisualElement)TestPanel.Field(panel, "sheet");

        private static bool Moved(VisualElement element)
        {
            var translate = element.style.translate;
            if (translate.keyword != StyleKeyword.Undefined) return false;
            return translate.value.x.value != 0f || translate.value.y.value != 0f;
        }

        /// Chạy chuyển động tới khi xong (tối đa 2 s giờ panel), như Update ở 60 fps.
        private int Settle()
        {
            var frames = 0;
            while (panel.Sheet.Moving && frames < 120)
            {
                panel.Sheet.Tick(1f / 60f);
                TestPanel.Layout(panel);
                frames++;
            }
            return frames;
        }

        /// Hất nhẹ tay về mép: dịch rất ít nhưng đà đủ thì đóng — không phải kéo qua 40% Nửa màn.
        [Test]
        public void Fling_TowardTheEdge_Closes()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;

            var speed = Span(edge) * 0.5f / SheetController.PROJECTION;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(-Inward(edge) * 40f);
            panel.Sheet.EndDrag(-Inward(edge) * speed);

            Assert.IsFalse(panel.IsOpen);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        /// Kéo xuống thấp hơn mức thấp nhất nhưng chưa tới ngưỡng đóng: ngăn ở lại, đứng ở MIN_FRACTION (không đóng nhầm khi chỉ muốn
        /// hạ thấp hết cỡ để thấy màn chơi).
        [Test]
        public void Drag_BelowTheLowestDepth_ButAboveCloseLine_StaysAtTheLowest()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            if (!HubSheet.Spans(edge)) Assert.Ignore("ngăn cạnh bên có bề ngang tối thiểu riêng");
            var span = Span(edge);
            var target = (HubSheet.MIN_FRACTION + HubSheet.CLOSE_FRACTION) * 0.5f;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(-Inward(edge) * span * (HubSheet.Fraction(true) - target));
            panel.Sheet.EndDrag();

            Assert.IsTrue(panel.IsOpen, "chưa tới ngưỡng đóng: không đóng");
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
            Assert.AreEqual(HubSheet.MIN_FRACTION, HubSheet.Fraction(true), 0.001f, "đứng ở mức thấp nhất");
            Assert.Less(HubSheet.MIN_FRACTION, 0.25f, "thấp hơn mức cũ (25%)");
        }

        /// Hất ra phía game: lên Toàn màn dù chỉ dịch một chút.
        [Test]
        public void Fling_AwayFromTheEdge_GoesFull()
        {
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;

            // Đà chiếu đủ quá FULL_SNAP từ Nửa màn (cỡ vùng của panel test khác nhau theo máy).
            var speed = Span(edge) * 0.5f / SheetController.PROJECTION;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(Inward(edge) * 40f);
            panel.Sheet.EndDrag(Inward(edge) * speed);

            Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent);
            AssertSheet(edge, false);
        }

        /// Hất về mép từ Toàn màn với đà vừa phải: xuống Nửa màn, không đóng luôn.
        [Test]
        public void Fling_FromFull_LowersToHalf()
        {
            HubSheet.Assume(DebugHubSheet.Full);
            panel.Show(CommandsPage.Root());
            var edge = panel.DockedEdge;
            var area = Area();
            var half = HubSheet.Spans(edge) ? area.height * HubSheet.Fraction(true)
                : Mathf.Min(area.width, Mathf.Max(area.width * HubSheet.Fraction(false), HubSheet.MIN_SIDE_WIDTH));
            var speed = (Span(edge) - half) / SheetController.PROJECTION;

            panel.Sheet.BeginDrag();
            panel.Sheet.Drag(-Inward(edge) * 40f);
            panel.Sheet.EndDrag(-Inward(edge) * speed);

            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(DebugHubSheet.Half, HubSheet.Detent);
        }

        /// Thả chậm sau khi dừng tay: không có đà (cửa sổ vận tốc trống).
        [Test]
        public void VelocityTracker_IsZero_AfterTheFingerStops()
        {
            var tracker = new VelocityTracker();
            tracker.Sample(Vector2.zero, 0f);
            tracker.Sample(new Vector2(0f, 100f), 0.05f);

            Assert.AreEqual(2000f, tracker.VelocityAt(new Vector2(0f, 100f), 0.05f).y, 1f, "đang đi");
            Assert.AreEqual(Vector2.zero, tracker.VelocityAt(new Vector2(0f, 100f), 0.5f), "dừng rồi mới nhấc");
        }

        [Test]
        public void Animated_Open_SlidesInFromTheEdge()
        {
            SheetController.AnimateForTests(true);
            try
            {
                panel.Show(CommandsPage.Root());
                Assert.IsTrue(panel.Sheet.Moving, "mở là trượt vào");
                Assert.IsTrue(Moved(SheetElement), "bắt đầu ngoài mép");

                var frames = Settle();
                Assert.Less(frames, 40, "xong trong khoảng nửa giây");
                Assert.IsFalse(Moved(SheetElement));
                AssertSheet(NaturalEdge, true);
            }
            finally { SheetController.AnimateForTests(null); }
        }

        /// Bấm tay nắm: nấc đổi ngay (lưu, luật lệnh), độ sâu chạy dần tới Toàn màn.
        [Test]
        public void Animated_DetentChange_RunsTheDepth_ButSwitchesTheStateAtOnce()
        {
            SheetController.AnimateForTests(true);
            try
            {
                panel.Show(CommandsPage.Root());
                Settle();
                var half = Depth();

                TestPanel.Tap(panel.Sheet.Handle);
                Assert.AreEqual(DebugHubSheet.Full, HubSheet.Detent, "trạng thái đổi ngay");
                Assert.IsFalse(panel.SheetHalf);
                Assert.IsTrue(panel.Sheet.Moving);
                panel.Sheet.Tick(1f / 60f);
                var mid = Depth();
                Assert.Greater(mid, half + 1f, "đã đi");
                Assert.Less(mid, Span(panel.DockedEdge) - 1f, "chưa tới");

                Settle();
                AssertSheet(NaturalEdge, false);
            }
            finally { SheetController.AnimateForTests(null); }
        }

        /// Nút ×: trượt ra rồi mới đóng; trong lúc trượt không nhận chạm.
        [Test]
        public void Animated_CloseButton_SlidesOut_ThenCloses()
        {
            SheetController.AnimateForTests(true);
            try
            {
                panel.Show(CommandsPage.Root());
                Settle();

                TestPanel.Click(TestPanel.Find<Button>(panel, "Close"));
                Assert.IsTrue(panel.IsOpen, "còn đang trượt ra");
                Assert.IsTrue(panel.Sheet.Closing);

                Settle();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsFalse(panel.Sheet.Closing);

                panel.Show(CommandsPage.Root());
                Settle();
                AssertSheet(NaturalEdge, true);
            }
            finally { SheetController.AnimateForTests(null); }
        }

        /// Mở lại giữa lúc trượt ra: quay đầu, về đúng chỗ, không đóng.
        [Test]
        public void Animated_ReopenWhileClosing_TurnsBack()
        {
            SheetController.AnimateForTests(true);
            try
            {
                panel.Show(CommandsPage.Root());
                Settle();
                panel.Dismiss();
                panel.Sheet.Tick(1f / 60f);

                panel.Show(CommandsPage.Root());
                Assert.IsFalse(panel.Sheet.Closing);
                Settle();
                Assert.IsTrue(panel.IsOpen);
                Assert.IsFalse(Moved(SheetElement));
                AssertSheet(NaturalEdge, true);
            }
            finally { SheetController.AnimateForTests(null); }
        }

        /// Thả tay nắm về mép (có chuyển động): trượt ra từ độ sâu lúc thả, đóng hẳn khi khuất.
        [Test]
        public void Animated_DragToTheEdge_SlidesOutFromWhereItWasReleased()
        {
            SheetController.AnimateForTests(true);
            try
            {
                panel.Show(CommandsPage.Root());
                Settle();
                var edge = panel.DockedEdge;

                panel.Sheet.BeginDrag();
                // Từ 52% xuống còn 7%: dưới ngưỡng đóng (CLOSE_FRACTION 10%).
                panel.Sheet.Drag(-Inward(edge) * Span(edge) * 0.45f);
                var released = Depth();
                panel.Sheet.EndDrag();

                Assert.IsTrue(panel.Sheet.Closing);
                Assert.AreEqual(released, Depth(), 1f, "giữ độ sâu lúc thả");
                Settle();
                Assert.IsFalse(panel.IsOpen);
            }
            finally { SheetController.AnimateForTests(null); }
        }

        #endregion
    }
}
