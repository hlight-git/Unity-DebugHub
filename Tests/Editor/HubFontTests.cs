using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hlight.Debug.Hub.Tests
{
    /// HubFont thay font của prefab bằng font hệ thống: chữ một dòng bị cắt (NoWrap + Ellipsis / Truncate) phải còn được vẽ. TMP bỏ cả
    /// dòng không vừa chiều cao rect — số trên bong bóng, dòng giờ – nơi gọi của log từng biến mất như vậy.
    public class HubFontTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            if (!TestFont.Current) Assert.Ignore("Máy không có font hệ thống có tiếng Việt: HubFont không thay font nào.");
            // Canvas: TextMeshProUGUI ngoài canvas không dựng mesh, đếm ký tự ra 0 bất kể rect.
            root = new GameObject("root", typeof(RectTransform), typeof(Canvas));
        }

        [TearDown]
        public void TearDown()
        {
            if (root) Object.DestroyImmediate(root);
        }

        private TMP_Text Label(float height, TextOverflowModes overflow = TextOverflowModes.Ellipsis,
            TextWrappingModes wrap = TextWrappingModes.NoWrap)
        {
            var go = new GameObject("label", typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.fontSize = 38f;
            text.text = "42";
            text.overflowMode = overflow;
            text.textWrappingMode = wrap;
            text.rectTransform.sizeDelta = new Vector2(200f, height);
            return text;
        }

        [Test]
        public void Apply_GrowsAClippedSingleLine_SoItIsStillDrawn()
        {
            var text = Label(10f);
            // Đối chứng: cùng font — rect đủ cao thì vẽ (canvas dựng được mesh), rect thấp hơn một dòng thì TMP bỏ cả dòng.
            var fits = Label(200f);
            fits.font = TestFont.Current;
            fits.ForceMeshUpdate();
            Assert.AreEqual(2, fits.textInfo.characterCount, "đối chứng: rect đủ cao thì vẽ");
            var control = Label(10f);
            control.font = TestFont.Current;
            control.ForceMeshUpdate();
            Assert.AreEqual(0, control.textInfo.characterCount, "đối chứng: rect thấp hơn một dòng thì TMP bỏ cả dòng");

            HubFont.Apply(root);

            Assert.AreEqual(TestFont.Current, text.font);
            text.ForceMeshUpdate();
            Assert.AreEqual(2, text.textInfo.characterCount, "sau khi nới, chữ được vẽ");
            Assert.GreaterOrEqual(text.rectTransform.rect.height, HubFont.LineHeight(text) - 0.01f);
        }

        /// Như hàng đếm của bong bóng: layout group của cha đặt chiều cao, hàng cao cố định thấp hơn một dòng. Sửa sizeDelta thì lượt
        /// layout kế ghi đè; Apply báo sàn cho layout (LayoutElement.minHeight) nên sau lượt layout chữ vẫn được vẽ.
        [Test]
        public void Apply_InALayoutRowShorterThanALine_StillDrawsAfterLayout()
        {
            var row = new GameObject("row", typeof(RectTransform));
            row.transform.SetParent(root.transform, false);
            var group = row.AddComponent<HorizontalLayoutGroup>();
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            ((RectTransform)row.transform).sizeDelta = new Vector2(200f, 10f);
            var text = Label(10f);
            text.transform.SetParent(row.transform, false);

            HubFont.Apply(root);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)row.transform);

            text.ForceMeshUpdate();
            Assert.AreEqual(2, text.textInfo.characterCount);
            Assert.GreaterOrEqual(text.rectTransform.rect.height, HubFont.LineHeight(text) - 0.01f);
        }

        [Test]
        public void Apply_LeavesTallEnough_Wrapped_AndOverflowingTextAlone()
        {
            var tall = Label(200f);
            var wrapped = Label(10f, wrap: TextWrappingModes.Normal);
            var overflowing = Label(10f, TextOverflowModes.Overflow);

            HubFont.Apply(root);

            Assert.AreEqual(200f, tall.rectTransform.rect.height, 0.01f, "đủ một dòng: không đổi (chỉ nới, không thu)");
            Assert.AreEqual(10f, wrapped.rectTransform.rect.height, 0.01f, "chữ nhiều dòng tự lo chiều cao");
            Assert.AreEqual(10f, overflowing.rectTransform.rect.height, 0.01f, "Overflow không bỏ dòng");
        }

        /// Hub thật: mọi chữ một dòng bị cắt của prefab (kể cả template đang tắt — chưa qua lượt layout nào) có chỗ cho một dòng sau khi
        /// đổi font: rect đủ cao, hoặc (layout của cha đặt chiều cao) sàn của layout đủ cao.
        [Test]
        public void Prefab_EveryClippedSingleLine_HasRoomForOneLineOfTheHubFont()
        {
            var panel = TestPanel.Build();
            try
            {
                foreach (var text in TestPanel.RootOf(panel).GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.enableAutoSizing || text.textWrappingMode != TextWrappingModes.NoWrap) continue;
                    if (text.overflowMode != TextOverflowModes.Ellipsis && text.overflowMode != TextOverflowModes.Truncate) continue;
                    var line = HubFont.LineHeight(text) - 0.01f;
                    var room = HubFont.HeightDrivenByLayout(text.rectTransform) && text.TryGetComponent<LayoutElement>(out var element)
                        ? element.minHeight
                        : text.rectTransform.rect.height;
                    Assert.GreaterOrEqual(room, line, Path(text.transform));
                }
            }
            finally
            {
                TestPanel.Destroy(panel);
            }
        }

        private static string Path(Transform transform) =>
            transform.parent ? Path(transform.parent) + "/" + transform.name : transform.name;
    }
}
