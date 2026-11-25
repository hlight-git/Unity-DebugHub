using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Bộ ghim (Pins): đọc / ghi dòng lệnh, không trùng, xếp lại, copy / dán bộ ghim, loại chip suy từ node, và sự kiện Added /
    /// Removed của registry mà ghim chết / sống dựa vào. Panel ở PinRowsTests, dock ở PinDockTests.
    public class PinsTests
    {
        public enum Mood { Calm, Happy, Angry }

        [Flags]
        public enum Perks { A = 1, B = 2 }

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            registered.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            prefs.Restore();
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        private static List<string> Lines() => Pins.All.Select(pin => pin.Line).ToList();

        #region Store

        /// Một dòng lệnh = path tới dấu cách đầu tiên + đối số. Path của iKit.Cheat dùng no-break space nên vẫn là một khối.
        [Test]
        public void TryParse_SplitsPathAndArguments_LikeExecute()
        {
            Assert.IsTrue(Pins.TryParse("  level.goto 25  ", out var pin));
            Assert.AreEqual("level.goto", pin.Path);
            Assert.AreEqual("25", pin.Arguments);
            CollectionAssert.AreEqual(new[] { "25" }, pin.Values());
            Assert.AreEqual("goto", pin.Name);

            Assert.IsTrue(Pins.TryParse("prefs.set.str \"a b\" c", out pin));
            CollectionAssert.AreEqual(new[] { "a b", "c" }, pin.Values());

            Assert.IsTrue(Pins.TryParse("Cheat.Coin.+1000 Coin", out pin));
            Assert.AreEqual("Cheat.Coin.+1000 Coin", pin.Path);
            Assert.IsFalse(pin.HasArguments);

            Assert.IsFalse(Pins.TryParse("   ", out _));
            Assert.IsFalse(Pins.TryParse("\"level goto\" 5", out _), "path trong nháy: Execute cũng không tra được");
            Assert.IsFalse(Pins.TryParse(null, out _));
        }

        /// Cùng path (không phân biệt hoa thường) và cùng đối số là một ghim; khác đối số là ghim khác.
        [Test]
        public void Add_RejectsDuplicates_ButKeepsDifferentArguments()
        {
            Assert.IsTrue(Pins.Add("level.goto", "25"));
            Assert.IsFalse(Pins.Add("Level.Goto", "25"));
            Assert.IsTrue(Pins.Add("level.goto", "30"));
            Assert.IsTrue(Pins.Add("coin.add", string.Empty));

            CollectionAssert.AreEqual(new[] { "level.goto 25", "level.goto 30", "coin.add" }, Lines());
            Assert.IsTrue(Pins.Contains("LEVEL.GOTO", "30"));
            Assert.IsTrue(Pins.ContainsPath("level.goto", 1));
            Assert.IsFalse(Pins.ContainsPath("level.goto", 0));
        }

        /// Lưu ngay vào DebugHub.Pins, mỗi ghim một dòng, đúng thứ tự; đọc lại sau khi quên bản trong RAM.
        [Test]
        public void Pins_AreSavedOnePerLine_AndReadBack()
        {
            Pins.Add("level.goto", "25");
            Pins.Add("coin.add", string.Empty);

            Assert.AreEqual("level.goto 25\ncoin.add", PlayerPrefs.GetString(Pins.KEY));
            Pins.Unload();
            CollectionAssert.AreEqual(new[] { "level.goto 25", "coin.add" }, Lines());
        }

        [Test]
        public void Toggle_Remove_Move_KeepOrder_AndRaiseChanged()
        {
            var changes = 0;
            Action count = () => changes++;
            Pins.Changed += count;
            try
            {
                Assert.IsTrue(Pins.Toggle("a.one", string.Empty));
                Pins.Add("a.two", string.Empty);
                Pins.Add("a.three", string.Empty);
                Assert.IsTrue(Pins.Move(0, 2));
                CollectionAssert.AreEqual(new[] { "a.two", "a.three", "a.one" }, Lines());
                Assert.IsFalse(Pins.Move(1, 1), "cùng chỗ: không đổi gì");
                Assert.IsFalse(Pins.Toggle("a.one", string.Empty));
                Assert.IsFalse(Pins.Remove("a.one", string.Empty), "đã bỏ rồi");
                CollectionAssert.AreEqual(new[] { "a.two", "a.three" }, Lines());
                Assert.AreEqual(5, changes, "thêm ×3, xếp lại, bỏ — mỗi lần đổi một lần báo");
            }
            finally { Pins.Changed -= count; }
        }

        /// Copy bộ ghim = các dòng lệnh. Dán: bỏ dòng không đọc được và dòng đã có, giữ dòng mà lệnh chưa đăng ký.
        [Test]
        public void ExportImport_RoundTrips_SkipsBadLines_KeepsUnresolved()
        {
            Pins.Add("level.goto", "25");
            Pins.Add("coin.add", string.Empty);
            var text = Pins.Export();
            Assert.AreEqual("level.goto 25\ncoin.add", text);

            Pins.Add("other.thing", string.Empty);
            var added = Pins.Import("coin.add\r\n\n\"bad path\" 1\nnot.registered.yet 3\r\n", false, out var skipped);
            Assert.AreEqual(1, added, "coin.add đã có");
            Assert.AreEqual(1, skipped);
            CollectionAssert.AreEqual(new[] { "level.goto 25", "coin.add", "other.thing", "not.registered.yet 3" }, Lines());
            Assert.IsFalse(Pins.TryResolve(Pins.All[3], out _), "chưa đăng ký vẫn giữ — scene khác có thể có");

            added = Pins.Import(text, true, out _);
            Assert.AreEqual(2, added);
            CollectionAssert.AreEqual(new[] { "level.goto 25", "coin.add" }, Lines(), "thay cả bộ");
        }

        /// Ghim tra lại theo path và số đối số, như Execute.
        [Test]
        public void TryResolve_MatchesPathAndArgumentCount()
        {
            var one = Track(DebugHub.Add<int>(null, "pinstore.goto", "d", _ => { }));
            Track(DebugHub.Add(null, "pinstore.goto", "d", () => { }));

            Assert.IsTrue(Pins.TryResolve(new Pins.Pin("PinStore.Goto", "5"), out var entry));
            Assert.AreSame(one, entry.Node);
            Assert.IsTrue(Pins.TryResolve(new Pins.Pin("pinstore.goto", string.Empty), out entry));
            Assert.AreNotSame(one, entry.Node);
            Assert.IsFalse(Pins.TryResolve(new Pins.Pin("pinstore.goto", "1 2"), out _));
        }

        [Test]
        public void LabelOf_ShowsArguments_AndValuesAsAssignments()
        {
            Assert.AreEqual("goto", Pins.LabelOf("goto", string.Empty, false));
            StringAssert.StartsWith("goto ", Pins.LabelOf("goto", "25", false));
            StringAssert.Contains("25", Pins.LabelOf("goto", "25", false));
            StringAssert.StartsWith("coin = ", Pins.LabelOf("coin", "50000", true));
        }

        #endregion

        #region Kinds

        /// Ghim thành chip gì: lệnh không tham số = nút chạy, có đối số = preset; giá trị sống theo kiểu; chỉ đọc = ô đọc.
        [Test]
        public void KindOf_FollowsTheNode()
        {
            var flag = false;
            var count = 0;
            var mood = Mood.Calm;
            var perks = Perks.A;
            var text = "x";
            var choice = "a";

            Assert.AreEqual(PinKind.Run, Pins.KindOf(Node.Action("a", () => { }), false));
            Assert.AreEqual(PinKind.Preset, Pins.KindOf(new ActionNode { Parameters = new[] { new DebugParameter("v", typeof(int)) } }, true));
            Assert.AreEqual(PinKind.Switch, Pins.KindOf(Node.Value("f", () => flag, v => flag = v), false));
            Assert.AreEqual(PinKind.Number, Pins.KindOf(Node.Value("c", () => count, v => count = v), false));
            Assert.AreEqual(PinKind.Readout, Pins.KindOf(Node.Value("c", () => count, v => count = v).Confirms(), false),
                "số có Confirms() không có −/+ (như row)");
            Assert.AreEqual(PinKind.Cycle, Pins.KindOf(Node.Value("m", () => mood, v => mood = v), false));
            Assert.AreEqual(PinKind.Readout, Pins.KindOf(Node.Value("p", () => perks, v => perks = v), false), "enum Flags");
            Assert.AreEqual(PinKind.Cycle, Pins.KindOf(Node.Choice("ch", () => choice, v => choice = v, () => new[] { "a", "b" }), false));
            Assert.AreEqual(PinKind.Readout, Pins.KindOf(Node.Value("t", () => text, v => text = v), false));
            Assert.AreEqual(PinKind.Readout, Pins.KindOf(Node.Value("ro", () => count), false));
            Assert.AreEqual(PinKind.Preset, Pins.KindOf(Node.Value("c", () => count, v => count = v), true), "giá trị cố định = nút gán");

            Assert.IsFalse(Pins.CanPin(new FolderNode()));
            Assert.IsFalse(Pins.CanPin(new TextNode()));
        }

        [Test]
        public void TryNextOption_CyclesAndWraps()
        {
            var mood = Mood.Angry;
            Assert.IsTrue(Pins.TryNextOption(Node.Value("m", () => mood, v => mood = v), out var next));
            Assert.AreEqual("Calm", next);

            var choice = "a";
            Assert.IsTrue(Pins.TryNextOption(Node.Choice("ch", () => choice, v => choice = v, () => new[] { "a", "b" }), out next));
            Assert.AreEqual("b", next);
        }

        #endregion

        #region Registry events

        /// Ghim chết / sống dựa vào hai sự kiện này (không quét registry mỗi frame).
        [Test]
        public void Registry_RaisesAddedAndRemoved_AndBumpsVersion()
        {
            var added = new List<DebugRegistry.Entry>();
            var removed = new List<DebugRegistry.Entry>();
            Action<DebugRegistry.Entry> onAdded = added.Add;
            Action<DebugRegistry.Entry> onRemoved = removed.Add;
            DebugRegistry.Added += onAdded;
            DebugRegistry.Removed += onRemoved;
            try
            {
                var version = DebugRegistry.Version;
                var node = DebugHub.Add(null, "pinevents.go", "d", () => { });
                Assert.AreEqual(1, added.Count);
                Assert.AreSame(node, added[0].Node);
                Assert.Greater(DebugRegistry.Version, version);

                var entry = added[0];
                DebugHub.Remove(node);
                Assert.AreEqual(1, removed.Count);
                Assert.AreSame(entry, removed[0]);
                Assert.IsTrue(entry.Detached);
            }
            finally
            {
                DebugRegistry.Added -= onAdded;
                DebugRegistry.Removed -= onRemoved;
            }
        }

        /// Owner bị huỷ (đổi scene): entry bị dọn ở lần đọc registry kế tiếp, lúc đó mới báo Removed.
        [Test]
        public void Registry_OwnerDestroyed_RemovedWhenPruned()
        {
            var owner = new GameObject("pin owner");
            var removed = new List<DebugRegistry.Entry>();
            Action<DebugRegistry.Entry> onRemoved = removed.Add;
            DebugRegistry.Removed += onRemoved;
            try
            {
                DebugHub.Add(owner, "pinevents.owned", "d", () => { });
                Assert.IsTrue(Pins.TryResolve(new Pins.Pin("pinevents.owned", string.Empty), out var entry));

                UnityEngine.Object.DestroyImmediate(owner);
                Assert.IsFalse(entry.Alive);
                Assert.IsFalse(Pins.TryResolve(new Pins.Pin("pinevents.owned", string.Empty), out _));
                CollectionAssert.Contains(removed, entry);
                Assert.IsTrue(entry.Detached);
            }
            finally
            {
                DebugRegistry.Removed -= onRemoved;
                if (owner) UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        /// Gần đây và ghim mã hoá đối số cùng một cách: chuỗi có dấu cách bọc nháy, `$` thật thành `$$`, reference thì không.
        [Test]
        public void TryEncode_MakesARepeatableCommandLine()
        {
            var action = new ActionNode
            {
                Parameters = new[] { new DebugParameter("name", typeof(string)), new DebugParameter("n", typeof(int)) },
            };
            Assert.IsTrue(DebugRegistry.TryEncode(action, new[] { "a b", "3" }, out var encoded));
            Assert.AreEqual("\"a b\" 3", encoded);
            Assert.IsFalse(DebugRegistry.TryEncode(action, new[] { "x", "not a number" }, out _));
        }

        #endregion
    }
}
