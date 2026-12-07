using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// "Consumer compile" (plan uitk-mainline mục 7.1): gọi đúng những API công khai mà code game đang dùng, **đúng chữ ký và
    /// cách gọi** của chỗ dùng (tham số đặt tên `live:` / `name`, method group, generic tường minh, null cho mô tả / setter…),
    /// rồi chạy nhẹ để thấy chúng còn làm đúng việc. Đổi chữ ký nào trong số này là file này không compile — tức là vỡ code
    /// của project, phải ghi CHANGELOG. Phần "consumer" chỉ dùng API public (assembly test thấy cả internal, đừng dựa vào).
    ///
    /// Nguồn (đọc 2026-12-07):
    /// - bus-go: `Packages/com.ikit.cheat/DebugHub/DebugHubCheatBackend.cs`, `Assets/Game/DevTools/Creative/CreativeCapture.cs`
    ///   (`GetComponentInParent&lt;DebugHub&gt;`). `RemoteLevelPack` không gọi hub (cheat level đi qua iKit.Cheat).
    /// - ig-harvest-jam: `GameplayCheats`, `PrepareCheats`, `HomeUiRouter`, `MouseCursor`, `GameCanvases`
    ///   (`typeof(DebugHub).Assembly`), `PlayTestHarness` (`Execute(line, out _)`).
    /// Widget (API của nhánh UI Toolkit 4.0.0) có ở cuối: chưa game nào dùng, nhưng là hợp đồng "không đổi" trong CHANGELOG.
    public class ConsumerApiTests
    {
        private enum Camp { Organic, Paid, Purchased }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private GameObject owner;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
            owner = new GameObject("ConsumerApiTests.Owner");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            if (owner) UnityEngine.Object.DestroyImmediate(owner);
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static string Run(string line)
        {
            Assert.IsTrue(DebugHub.Execute(line, out var message), $"'{line}': {message}");
            return message;
        }

        #region bus-go: iKit.Cheat (DebugHubCheatBackend)

        [Test]
        public void CheatBackend_EveryRowKind_RegistersAndRuns()
        {
            var clicks = 0;
            var toggle = false;
            var text = "a";
            var count = 3;
            var ratio = 0.5f;
            Enum camp = Camp.Organic;
            var options = new List<string> { "Low", "High" };
            var picked = 0;

            // Đúng các dòng của DebugHubCheatBackend.Build: owner null, mô tả null, setter null cho nhãn chỉ đọc.
            var button = Track(DebugHub.Add(null, "consumer.cheat.Button", null, () => clicks++).Stays());
            ValueNode on = Track(DebugHub.AddValue<bool>(null, "consumer.cheat.Toggle", null, () => toggle, v => toggle = v));
            ValueNode label = Track(DebugHub.AddValue<string>(null, "consumer.cheat.Label", null, () => "read", null));
            ValueNode field = Track(DebugHub.AddValue<string>(null, "consumer.cheat.Text", null, () => text, v => text = v));
            ValueNode number = Track(DebugHub.AddValue<int>(null, "consumer.cheat.Int", "Từ 0 tới 10.", () => count, v => count = v));
            ValueNode real = Track(DebugHub.AddValue<float>(null, "consumer.cheat.Float", null, () => ratio, v => ratio = v));
            var enumNode = Track(DebugHub.AddValue<Enum>(null, "consumer.cheat.Enum", null, () => camp, v => camp = v));
            enumNode.Declared = typeof(Camp);
            var dropdown = Track(DebugHub.AddValue<string>(null, "consumer.cheat.Dropdown", null, () => options[picked],
                v => picked = options.IndexOf(v)));
            Func<IReadOnlyList<string>> source = () => options;
            dropdown.Options = source;

            // Sau khi đăng ký backend đọc Key (null = path bị từ chối), đặt Label, Priority.
            Assert.IsNotNull(button.Key, "Key null = path bị từ chối");
            button.Label = "+100 Coin";
            button.Priority(3 * 10000 + 1);
            Assert.AreEqual(DismissMode.Stay, button.Dismiss);

            Run("consumer.cheat.Button");
            Run("consumer.cheat.Toggle true");
            Run("consumer.cheat.Text hello");
            Run("consumer.cheat.Int 7");
            Run("consumer.cheat.Float 1.5");
            Run("consumer.cheat.Enum Paid");
            Run("consumer.cheat.Dropdown High");
            StringAssert.Contains("read", Run("consumer.cheat.Label"));
            Assert.IsFalse(DebugHub.Execute("consumer.cheat.Label x", out _), "nhãn chỉ đọc không gán được");

            Assert.AreEqual(1, clicks);
            Assert.IsTrue(toggle);
            Assert.AreEqual("hello", text);
            Assert.AreEqual(7, count);
            Assert.AreEqual(1.5f, ratio);
            Assert.AreEqual(Camp.Paid, camp);
            Assert.AreEqual(1, picked);
            Assert.AreSame(source, dropdown.Options);
            Assert.AreEqual(typeof(bool), on.Declared);
            Assert.IsNull(label.Set);
            Assert.IsNotNull(field.Set);
            Assert.AreEqual(typeof(int), number.Declared);
            Assert.AreEqual(typeof(float), real.Declared);
        }

        [Test]
        public void CheatBackend_RemoveAndVisible()
        {
            var node = DebugHub.Add(null, "consumer.cheat.Gone", null, () => { });
            DebugHub.Remove(node);
            Assert.IsFalse(DebugHub.Execute("consumer.cheat.Gone", out _), "Remove gỡ khỏi registry");

            // Show / Hide / EntryPointEnabled của backend: không có hub (EditMode) thì đọc false, gán là no-op.
            bool visible = DebugHub.Visible;
            DebugHub.Visible = true;
            Assert.IsFalse(visible);
            Assert.IsFalse(DebugHub.Visible);
            DebugHub.Visible = false;
        }

        [Test]
        public void CreativeCaptureAndGameCanvases_FindTheHubComponent()
        {
            // bus-go CreativeCapture: canvas.GetComponentInParent<Hlight.Debug.Hub.DebugHub>(true);
            // ig-harvest-jam GameCanvases: typeof(DebugHub).Assembly. DebugHub phải còn là Component public.
            Assert.IsNull(owner.GetComponentInParent<Hlight.Debug.Hub.DebugHub>(true));
            Assert.AreEqual("Hlight.Debug.Hub", typeof(DebugHub).Assembly.GetName().Name);
            Assert.IsTrue(typeof(MonoBehaviour).IsAssignableFrom(typeof(DebugHub)));
        }

        [Test]
        public void CreativeCapture_HidesTheHubForAShot()
        {
            // bus-go CreativeCapture (bản UI Toolkit không còn Canvas để tắt): using (DebugHub.HideForCapture()) quanh lượt chụp.
            // Không có hub (EditMode) thì không làm gì.
            using (DebugHub.HideForCapture())
            {
            }
        }

        #endregion

        #region ig-harvest-jam

        [Test]
        public void GameplayCheats_ActionsFolderAndChainedFlags()
        {
            var level = 0;
            var next = 0;
            void GoToLevel(int value) => level = value;
            void NextLevel() => next++;

            Track(DebugHub.Add<int>(owner, "consumer.level.goto", "Nhảy tới level bất kỳ.", GoToLevel));
            Track(DebugHub.Add(owner, "consumer.level.next", "Sang level kế tiếp.", NextLevel));
            var info = Track(DebugHub.AddFolder(owner, "consumer.level.info", "Bàn đang chơi.", LevelInfoNodes));
            var shots = Track(DebugHub.Add(owner, "consumer.level.screenshots", "Chụp ảnh mọi level.", NextLevel)
                .Confirms().HidesHub());

            Run("consumer.level.goto 12");
            Run("consumer.level.next");
            Assert.AreEqual(12, level);
            Assert.AreEqual(1, next);

            Assert.IsTrue(shots.Confirm);
            Assert.AreEqual(DismissMode.HideHub, shots.Dismiss);
            // PlayTestHarness gọi Execute thẳng: lệnh .Confirms() vẫn chạy ngay (lên cò chỉ là của row / chip / bảng lệnh).
            Assert.IsTrue(DebugHub.Execute("consumer.level.screenshots", out _));
            Assert.AreEqual(2, next);

            var children = info.Children().ToList();
            Assert.AreEqual(6, children.Count);
            Assert.AreEqual(TextStyle.Bad, ((TextNode)children[0]).Style);
            var table = (FolderNode)children[2];
            Assert.IsTrue(table.Inline, "Node.Section là mục nằm ngay trong trang");
            var grid = (TextNode)table.Children().Single();
            Assert.AreEqual(TextStyle.Table, grid.Style);
            StringAssert.Contains("Cyan", grid.Text);
            var spec = ((FolderNode)children[4]).Children().Cast<ValueNode>().ToList();
            Assert.AreEqual(new object[] { 24, "3 quả" }, spec.Select(v => v.Get()).ToArray());
        }

        private static readonly string[] ColorHeaders = { "", "Color", "Bar", "Bộ", "Quả" };

        private static IEnumerable<DebugNode> LevelInfoNodes()
        {
            yield return Node.Text("Bàn lỗi.", TextStyle.Bad);
            yield return Node.Text("Level 12");
            yield return Node.Section("Màu", new[] { Node.Table(ColorHeaders, new[] { new[] { "1", "Cyan", "██", "2", "6" } }) });
            yield return Node.Section("Tầng", new[] { Node.Table(new[] { "N", "Layer" }, new string[][] { }) });
            yield return Node.Section("Spec", SpecNodes());
            yield return Node.Text("Ghi chú.", TextStyle.Note);
        }

        private static IEnumerable<DebugNode> SpecNodes()
        {
            yield return Node.Value("Object Count", () => 24);
            yield return Node.Value("1 bộ", () => $"{3} quả");
        }

        [Test]
        public void PrepareCheats_ValuesLiveFoldersAndNamedParameters()
        {
            var coin = 100;
            var camp = Camp.Organic;
            var campaign = "";
            var days = 0;
            var canvasOn = true;
            var zego = 0;

            Track(DebugHub.AddValue(owner, "consumer.economy.coin", "Số xu đang có.", () => coin, amount => coin = amount));
            var boosters = Track(DebugHub.AddFolder(owner, "consumer.economy.booster", "Số booster đang có.",
                () => new DebugNode[] { Node.Value("Hammer", () => 2, amount => { }) }, live: true));
            var ui = Track(DebugHub.AddFolder(owner, "consumer.view.ui", "Ẩn/hiện từng canvas.", CanvasNodes, live: true));
            Track(DebugHub.Add(owner, "consumer.sdk.zego", "Mở visualizer SDK.", () => zego++).HidesHub());
            Track(DebugHub.AddFolder(owner, "consumer.info.app", "Bấm một dòng để copy.",
                () => new[] { Node.Value("bundle", () => Application.identifier) }));
            Track(DebugHub.AddValue<GameObject>(owner, "consumer.info.scope", "RootScope đang chạy.", () => owner, null));
            Track(DebugHub.AddValue<Camp>(owner, "consumer.segment.camp", "Tập đang áp.", () => camp, value => camp = value, "camp"));
            Track(DebugHub.Add<string>(owner, "consumer.segment.campaign", "Nhập tên campaign.", value => campaign = value, "campaign"));
            Track(DebugHub.AddValue<int>(owner, "consumer.segment.days", "Giả tuổi tài khoản.", () => days, value => days = value, "days"));
            Track(DebugHub.AddFolder(owner, "consumer.segment.info", "Tập đang áp.",
                () => new DebugNode[] { Node.Text("camp 1") }));

            IEnumerable<DebugNode> CanvasNodes()
            {
                yield return Node.Value("HUD", () => canvasOn, value => canvasOn = value);
            }

            Run("consumer.economy.coin 250");
            Run("consumer.segment.camp Purchased");
            Run("consumer.segment.campaign summer_sale");
            Run("consumer.segment.days 7");
            Run("consumer.sdk.zego");
            StringAssert.Contains("ConsumerApiTests.Owner", Run("consumer.info.scope"));
            Assert.AreEqual(250, coin);
            Assert.AreEqual(Camp.Purchased, camp);
            Assert.AreEqual("summer_sale", campaign);
            Assert.AreEqual(7, days);
            Assert.AreEqual(1, zego);

            Assert.IsTrue(boosters.Live);
            Assert.IsTrue(ui.Live);
            var canvas = (ValueNode)ui.Children().Single();
            canvas.Set(false);
            Assert.IsFalse(canvasOn);
        }

        [Test]
        public void OwnedCommands_DropWhenTheOwnerIsDestroyed()
        {
            // "Owner = this: command tự rụng khỏi Debug Hub khi object này bị Destroy" (GameplayCheats, MouseCursor, HomeUiRouter).
            var scale = 1f;
            var ring = true;
            void EnterGameplay() { }
            Track(DebugHub.AddValue(owner, "consumer.cursor.scale", "Scale bàn tay và ring.", () => scale, value => scale = value));
            Track(DebugHub.AddValue(owner, "consumer.cursor.ring", "Ring lúc thả.", () => ring, value => ring = value));
            Track(DebugHub.Add(owner, "consumer.level.play", "Vào màn đang chơi dở.", EnterGameplay));
            Track(DebugHub.AddValue(null, "consumer.cursor.spawn", "Đẻ/huỷ con trỏ chuột.", () => false, _ => { }));

            Run("consumer.cursor.scale 2");
            Assert.AreEqual(2f, scale);
            Assert.IsTrue(DebugHub.Execute("consumer.level.play", out _));

            UnityEngine.Object.DestroyImmediate(owner);
            Assert.IsFalse(DebugHub.Execute("consumer.level.play", out _), "owner chết thì lệnh không chạy");
            Assert.IsFalse(DebugHub.Execute("consumer.cursor.ring false", out _));
            Assert.IsTrue(ring);
            Assert.IsTrue(DebugHub.Execute("consumer.cursor.spawn", out _), "lệnh không owner sống tiếp");
        }

        #endregion

        #region Widget (API của nhánh UI Toolkit 4.0.0, CHANGELOG: không đổi)

        [Test]
        public void WidgetApi_StillCompilesAndBuildsNodes()
        {
            var hp = 0.4f;
            var widget = Track(DebugHub.AddWidget(owner, "consumer.widget.status", "Trạng thái.",
                () => new StatusWidget(() => Status.Good("OK"))));
            var folder = Track(DebugHub.AddFolder(owner, "consumer.widget.folder", null, () => new DebugNode[]
            {
                Node.Status("Mạng", () => new Status(StatusLevel.Good, "Online")),
                Node.Progress("Tải", () => (3f, 10f)),
                Node.Bars("FPS", () => new[] { ("min", 30f), ("avg", 60f) }),
                Node.Slider("HP", () => hp, value => hp = value, 0f, 1f),
            }));

            Assert.IsNotNull(widget.Widget());
            Assert.AreEqual(4, folder.Children().OfType<WidgetNode>().Count());
            Assert.IsFalse(DebugHub.Execute("consumer.widget.status", out _), "widget chỉ để xem");
        }

        #endregion
    }
}
