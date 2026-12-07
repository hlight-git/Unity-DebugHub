using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using KbStatus = UnityEngine.TouchScreenKeyboard.Status;

namespace Hlight.Debug.Hub.Tests
{
    /// Bàn phím ảo với ô nhập của hub (SoftKeyboard). Không cần máy: trạng thái bàn phím giả qua <see cref="SoftKeyboard.Status"/>, nhịp
    /// DebugHub.Update gọi tay (<see cref="SoftKeyboard.Tick"/>), FocusIn / FocusOut gửi thẳng vào ô (UI Toolkit đóng bàn phím rồi Blur).
    /// Phần chỉ kiểm được trên máy thật (bàn phím thật có báo Done trước khi đóng, giữ trạng thái sau active = false) ở plan mục 8 / 7.7.
    public class SoftKeyboardTests
    {
        private const BindingFlags PRIVATE = BindingFlags.NonPublic | BindingFlags.Instance;

        private readonly List<DebugNode> registered = new();
        private PrefsSnapshot prefs;
        private DebugHubPanel panel;
        private KbStatus? keyboard;
        private bool hadUnlock, hadEntry;
        private string savedUnlock;
        private int savedEntry;

        [SetUp]
        public void SetUp()
        {
            prefs = PrefsSnapshot.CommandPage();
            hadUnlock = HubStore.HasKey(HubAccess.UNLOCK_KEY);
            savedUnlock = HubStore.GetString(HubAccess.UNLOCK_KEY);
            hadEntry = HubStore.HasKey(DebugHub.ENTRY_VISIBLE_KEY);
            savedEntry = HubStore.GetInt(DebugHub.ENTRY_VISIBLE_KEY);
            registered.Clear();
            keyboard = null;
            SoftKeyboard.Reset();
            SoftKeyboard.Status = _ => keyboard;
            panel = TestPanel.Build();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var node in registered) DebugHub.Remove(node);
            registered.Clear();
            TestPanel.Destroy(panel);
            // Sau Destroy (gỡ ô có thể bắn FocusOut): quên ô đang gõ, trả bàn phím thật.
            SoftKeyboard.Reset();
            prefs.Restore();
            LogRecorder.Reset();
            if (hadUnlock) HubStore.SetString(HubAccess.UNLOCK_KEY, savedUnlock);
            else HubStore.DeleteKey(HubAccess.UNLOCK_KEY);
            if (hadEntry) HubStore.SetInt(DebugHub.ENTRY_VISIBLE_KEY, savedEntry);
            else HubStore.DeleteKey(DebugHub.ENTRY_VISIBLE_KEY);
        }

        private T Track<T>(T node) where T : DebugNode
        {
            registered.Add(node);
            return node;
        }

        /// Gõ trên bàn phím ảo rồi kết thúc bằng <paramref name="end"/>: bàn phím hiện (Visible) suốt lúc gõ, nhịp Update ghi trạng thái;
        /// <paramref name="seenByTick"/> = false: bàn phím đổi trạng thái sau nhịp Update của frame đó (UI Toolkit thấy trước) — chỉ còn
        /// trạng thái đọc lúc rời ô. <paramref name="end"/> = null: rời ô khi bàn phím vẫn hiện (chạm ra ngoài).
        private void TypeOnTheSoftKeyboard(TextField field, string text, KbStatus? end, bool seenByTick = true)
        {
            keyboard = KbStatus.Visible;
            TestPanel.FocusIn(field);
            SoftKeyboard.Tick();
            field.value = text;
            SoftKeyboard.Tick();
            if (end != null) keyboard = end;
            if (seenByTick) SoftKeyboard.Tick();
            TestPanel.FocusOut(field);
        }

        #region Nút Xong

        [TestCase(KbStatus.Done, null, true)]
        [TestCase(KbStatus.Done, KbStatus.LostFocus, true)]
        [TestCase(KbStatus.Visible, KbStatus.Done, true)]
        [TestCase(null, KbStatus.Done, true)]
        [TestCase(KbStatus.Canceled, KbStatus.Done, false)]
        [TestCase(KbStatus.LostFocus, KbStatus.Done, false)]
        [TestCase(KbStatus.Canceled, KbStatus.Canceled, false)]
        [TestCase(KbStatus.Visible, KbStatus.LostFocus, false)]
        [TestCase(KbStatus.Visible, KbStatus.Visible, false)]
        [TestCase(null, null, false)]
        public void Submits_OnlyWhenTheKeyboardSaidDone(KbStatus? seen, KbStatus? atFocusOut, bool submits)
        {
            Assert.AreEqual(submits, SoftKeyboard.Submits(seen, atFocusOut));
        }

        /// Ô đối số: Xong chạy như ▶ (onSubmit của TMP ở bản uGUI), kể cả khi Update không kịp thấy Done; Huỷ, chạm ra ngoài, không
        /// có bàn phím ảo (Editor, desktop) thì rời ô chỉ giữ chữ như trước.
        [Test]
        public void ArgsField_DoneRuns_CancelTapOutsideAndNoKeyboardDoNot()
        {
            var runs = new List<int>();
            Track(DebugHub.Add<int>(null, "softkb.goto", "d", runs.Add).Stays());
            panel.ShowFromRoot(CommandsPage.Root());
            var field = TestPanel.SectionRows(panel, "softkb").First(r => r.label.text.StartsWith("goto")).Inline.Args[0];

            TypeOnTheSoftKeyboard(field, "7", KbStatus.Done);
            CollectionAssert.AreEqual(new[] { 7 }, runs, "Xong = ▶");
            Assert.IsNull(SoftKeyboard.Current, "rời ô thì quên ô");

            TypeOnTheSoftKeyboard(field, "8", KbStatus.Done, seenByTick: false);
            CollectionAssert.AreEqual(new[] { 7, 8 }, runs, "Done chỉ đọc được lúc rời ô vẫn là Xong");

            TypeOnTheSoftKeyboard(field, "9", KbStatus.Canceled);
            TypeOnTheSoftKeyboard(field, "10", KbStatus.LostFocus);
            TypeOnTheSoftKeyboard(field, "11", null);
            CollectionAssert.AreEqual(new[] { 7, 8 }, runs, "Huỷ / chạm ra ngoài không chạy");

            keyboard = null;
            TestPanel.FocusIn(field);
            field.value = "12";
            SoftKeyboard.Tick();
            TestPanel.FocusOut(field);
            CollectionAssert.AreEqual(new[] { 7, 8 }, runs, "không có bàn phím ảo: rời ô không chạy (như trước)");
            Assert.AreEqual("12", field.value, "chữ vẫn giữ");
        }

        /// Ô gõ của bảng lệnh: Xong = Enter trên dòng đang chọn; Huỷ thì bảng vẫn mở, không chạy gì.
        [Test]
        public void PaletteInput_DoneRunsTheSelectedLine_CancelDoesNot()
        {
            var runs = 0;
            Track(DebugHub.Add(null, "softkb.zzqx", "d", () => runs++));
            var palette = panel.PaletteBox;

            panel.OpenPalette();
            TypeOnTheSoftKeyboard(palette.Input, "zzqx", KbStatus.Canceled);
            Assert.AreEqual("softkb.zzqx", palette.SelectedItem?.Entry?.Path, "dòng đầu là lệnh vừa gõ");
            Assert.AreEqual(0, runs);
            Assert.IsTrue(palette.IsOpen, "Huỷ: bảng còn mở");

            TypeOnTheSoftKeyboard(palette.Input, "zzqx", KbStatus.Done);
            Assert.AreEqual(1, runs, "Xong chạy dòng đang chọn");
            Assert.IsFalse(palette.IsOpen);
        }

        /// Ô password: Xong là thử mở khoá (rời ô là chốt như onEndEdit của TMP — cũng đúng với Xong).
        [Test]
        public void PasswordField_DoneTriesTheUnlock()
        {
            HubStore.DeleteKey(HubAccess.UNLOCK_KEY);
            var hub = Hub();
            hub.SetPassword("right");
            hub.ShowPassword();
            typeof(DebugHub).GetField("askingPassword", PRIVATE).SetValue(hub, true);

            TypeOnTheSoftKeyboard(hub.PasswordField, "right", KbStatus.Done);

            Assert.IsTrue(HubAccess.ReadUnlocked());
            Assert.IsFalse(hub.PasswordField.Shown());
        }

        #endregion

        #region Chữ không bị bôi

        /// Nguyên nhân: SelectAll của UI Toolkit đặt selectIndex = int.MaxValue; chữ tới không qua gõ phím (bàn phím ảo: UpdateText) nằm
        /// trọn trong vùng chọn. Có bàn phím ảo thì chữ đổi = con trỏ về cuối, không vùng chọn; không có thì để nguyên như UI Toolkit.
        [Test]
        public void TextFromTheSoftKeyboard_IsNotSelected()
        {
            Track(DebugHub.Add<int>(null, "softkb.goto", "d", _ => { }));
            panel.ShowFromRoot(CommandsPage.Root());
            var field = TestPanel.SectionRows(panel, "softkb").First(r => r.label.text.StartsWith("goto")).Inline.Args[0];
            Assert.IsTrue(field.selectAllOnFocus, "ô đối số vẫn chọn hết khi vào ô (onFocusSelectAll của TMP)");

            field.value = string.Empty;
            field.SelectAll();
            field.value = "12";
            // selectIndex đọc ra là int.MaxValue kẹp theo số ký tự của TextHandle — EditMode không sinh chữ nên số đó không chắc là 2.
            Assert.AreEqual(0, field.cursorIndex, "không bàn phím ảo: UI Toolkit giữ vùng chọn (gốc của lỗi)");
            Assert.Greater(field.selectIndex, 0);

            keyboard = KbStatus.Visible;
            TestPanel.FocusIn(field);
            field.value = string.Empty;
            field.SelectAll();
            field.value = "34";
            Assert.AreEqual(2, field.cursorIndex, "bàn phím ảo: con trỏ cuối chữ");
            Assert.AreEqual(2, field.selectIndex, "không vùng chọn");
        }

        /// Ô password: không chọn hết khi vào ô; mỗi lần hiện là ô trống, không vùng chọn (kể cả vùng "chọn hết" lần trước để lại); chữ
        /// từ bàn phím ảo không bị bôi.
        [Test]
        public void PasswordField_ShowsEmpty_WithoutSelection_EveryTime()
        {
            var hub = Hub();
            var field = hub.PasswordField;
            Assert.IsFalse(field.selectAllOnFocus);
            Assert.IsFalse(field.selectAllOnMouseUp);

            field.value = "old";
            field.SelectAll();
            hub.ShowPassword();
            Assert.IsTrue(field.Shown());
            Assert.AreEqual(string.Empty, field.value);
            Assert.AreEqual(0, field.cursorIndex);
            Assert.AreEqual(0, field.selectIndex);
            field.value = "abc";
            Assert.AreEqual(field.cursorIndex, field.selectIndex, "vùng chọn cũ không ôm chữ mới");

            keyboard = KbStatus.Visible;
            hub.ShowPassword();
            TestPanel.FocusIn(field);
            field.value = "1";
            field.value = "12";
            Assert.AreEqual(2, field.cursorIndex);
            Assert.AreEqual(2, field.selectIndex);
        }

        #endregion

        private DebugHub Hub() => panel.transform.root.GetComponentInChildren<DebugHub>(true);
    }
}
