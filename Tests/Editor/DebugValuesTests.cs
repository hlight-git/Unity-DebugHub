using System;
using NUnit.Framework;
using UnityEngine;

namespace Hlight.Debug.Hub.Tests
{
    /// Hợp đồng của DebugValues: kiểu nào parse được, kiểu nào có editor tại chỗ, và
    /// ToText phải quay lại đúng giá trị cũ qua parser của DebugValues (bảng ở DebugValues.Parse.cs).
    public class DebugValuesTests
    {
        private enum Flavor { Sweet, Salty }

        [Test]
        public void CanParse_CoversIdcTable_ButNotArbitraryTypes()
        {
            Assert.IsTrue(DebugValues.CanParse(typeof(int)));
            Assert.IsTrue(DebugValues.CanParse(typeof(Vector3)));
            Assert.IsTrue(DebugValues.CanParse(typeof(Flavor)));
            Assert.IsTrue(DebugValues.CanParse(typeof(GameObject)));
            Assert.IsTrue(DebugValues.CanParse(typeof(int[])));
            Assert.IsFalse(DebugValues.CanParse(typeof(DebugValuesTests)));
        }

        [Test]
        public void IsInlineValue_ExcludesUnityReferencesAndCollections()
        {
            Assert.IsTrue(DebugValues.IsInlineValue(typeof(float)));
            Assert.IsTrue(DebugValues.IsInlineValue(typeof(Color)));
            Assert.IsTrue(DebugValues.IsInlineValue(typeof(Flavor)));

            // Có parser nhưng phải mở ra xem được, không nhét vào một ô text.
            Assert.IsFalse(DebugValues.IsInlineValue(typeof(GameObject)));
            Assert.IsFalse(DebugValues.IsInlineValue(typeof(Transform)));
            Assert.IsFalse(DebugValues.IsInlineValue(typeof(int[])));
            Assert.IsFalse(DebugValues.IsInlineValue(typeof(System.Collections.Generic.List<int>)));
        }

        [Test]
        public void ToText_RoundTripsThroughIdcParser()
        {
            AssertRoundTrip(42, typeof(int));
            AssertRoundTrip(0.5f, typeof(float));
            AssertRoundTrip(true, typeof(bool));
            AssertRoundTrip(Flavor.Salty, typeof(Flavor));
            AssertRoundTrip(new Vector3(1.5f, -2f, 3.25f), typeof(Vector3));
            AssertRoundTrip(new Vector2(1f, 2f), typeof(Vector2));
            AssertRoundTrip(new Color(0.1f, 0.2f, 0.3f, 0.4f), typeof(Color));
            AssertRoundTrip(new Rect(1f, 2f, 3f, 4f), typeof(Rect));
            AssertRoundTrip(new Bounds(new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f)), typeof(Bounds));
            AssertRoundTrip(new Vector3Int(1, 2, 3), typeof(Vector3Int));
        }

        [Test]
        public void ToText_UsesInvariantCulture_NotMachineDecimalSeparator()
        {
            Assert.AreEqual("0.5", DebugValues.ToText(0.5f));
        }

        [Test]
        public void TryToArgument_QuotesValuesThatContainSpaces()
        {
            Assert.IsTrue(DebugValues.TryToArgument(new Vector3(1f, 2f, 3f), typeof(Vector3), out var vector));
            Assert.AreEqual("\"1 2 3\"", vector);

            Assert.IsTrue(DebugValues.TryToArgument(string.Empty, typeof(string), out var empty));
            Assert.AreEqual("\"\"", empty);

            Assert.IsTrue(DebugValues.TryToArgument(7, typeof(int), out var number));
            Assert.AreEqual("7", number);
        }

        /// Bug đã sửa: chữ mở đầu bằng vỏ của SplitArguments (`[ ( { '`) hoặc tận cùng bằng `,` lưu không bọc nháy, nên chạy
        /// lại từ Gần đây / ghim bị bóc mất vỏ (`[boss]` → `boss`, `wave,` → `wave`).
        [Test]
        public void TryToArgument_Text_RoundTripsThroughSplitArguments()
        {
            foreach (var raw in new[] { "[boss]", "(a)", "{x}", "'q'", "wave,", "plain" })
            {
                Assert.IsTrue(DebugValues.TryToArgument(raw, typeof(string), out var text), raw);
                var parts = new System.Collections.Generic.List<string>();
                DebugValues.SplitArguments(text, parts);
                CollectionAssert.AreEqual(new[] { raw }, parts, raw);
            }
            Assert.IsTrue(DebugValues.TryToArgument("plain", typeof(string), out var bare));
            Assert.AreEqual("plain", bare, "chữ thường không bọc nháy");
        }

        /// Chuỗi null không viết được thành đối số ("null" đọc lại là chữ "null"): từ chối, không lưu dòng chạy ra giá trị khác.
        [Test]
        public void TryToArgument_RefusesNullString()
        {
            Assert.IsFalse(DebugValues.TryToArgument(null, typeof(string), out _));
        }

        [Test]
        public void TryToArgument_RefusesUnityReferences()
        {
            var go = new GameObject("probe");
            try
            {
                Assert.IsFalse(DebugValues.TryToArgument(go, typeof(GameObject), out _));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TryParse_TreatsFailedUnityLookupAsError_NotAsNull()
        {
            // ParseGameObject (DebugValues.Parse.cs) trả true kể cả khi Find không thấy gì; TryParse phải đổi thành lỗi.
            Assert.IsFalse(DebugValues.TryParse("khong-co-object-ten-nay", typeof(GameObject), out _, out var error));
            Assert.IsNotEmpty(error);

            Assert.IsTrue(DebugValues.TryParse("null", typeof(GameObject), out var explicitNull, out _));
            Assert.IsNull(explicitNull);
        }

        [Test]
        public void TryParse_RejectsGarbage_WithReadableError()
        {
            Assert.IsFalse(DebugValues.TryParse("bảy", typeof(int), out _, out var error));
            StringAssert.Contains("Integer", error);
        }

        [Test]
        public void TryToArgument_AndTryParse_RoundTripNull_ForReferenceTypes()
        {
            // null GameObject should round-trip as "null"
            Assert.IsTrue(DebugValues.TryToArgument(null, typeof(GameObject), out var argText));
            Assert.AreEqual("null", argText);

            Assert.IsTrue(DebugValues.TryParse(argText, typeof(GameObject), out var parsed, out _));
            Assert.IsNull(parsed);
        }

        [Test]
        public void DefaultValueFor_BoolReturnsLiteralFalse()
        {
            Assert.AreEqual("false", DebugValues.DefaultValueFor(typeof(bool)));
        }

        [Test]
        public void DefaultValueFor_EnumReturnsFirstMemberName()
        {
            var defaultEnum = DebugValues.DefaultValueFor(typeof(Flavor));
            Assert.AreEqual("Sweet", defaultEnum);
        }

        [Test]
        public void DefaultValueFor_StringAndCharReturnEmpty()
        {
            Assert.AreEqual(string.Empty, DebugValues.DefaultValueFor(typeof(string)));
            Assert.AreEqual(string.Empty, DebugValues.DefaultValueFor(typeof(char)));
        }

        [Test]
        public void DefaultValueFor_NumericPrimitivesReturnZero()
        {
            Assert.AreEqual("0", DebugValues.DefaultValueFor(typeof(int)));
            Assert.AreEqual("0", DebugValues.DefaultValueFor(typeof(float)));
            Assert.AreEqual("0", DebugValues.DefaultValueFor(typeof(double)));
            Assert.AreEqual("0", DebugValues.DefaultValueFor(typeof(decimal)));
        }

        /// Bug đã sửa: PartsOf(Activator.CreateInstance(type)) dựng một instance thật để hỏi "có
        /// nhiều thành phần không" — với GameObject cái đó rò một GameObject rỗng vào scene, với
        /// Transform/Component/interface/abstract type thì ném exception ngay (không constructor
        /// không tham số công khai). VectorParts.ContainsKey(type) trả lời đúng câu hỏi mà không
        /// cần dựng gì cả.
        [Test]
        public void DefaultValueFor_ComponentTypeWithNoParameterlessCtor_DoesNotThrow_AndDoesNotLeakAGameObject()
        {
            var before = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;

            string result = null;
            Assert.DoesNotThrow(() => result = DebugValues.DefaultValueFor(typeof(Transform)));
            Assert.AreEqual(string.Empty, result, "Transform là reference type — mặc định là chuỗi rỗng, không phải instance dựng ra");

            var after = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
            Assert.AreEqual(before, after, "không được để lại GameObject rác trong scene");
        }

        [Test]
        public void DefaultValueFor_GameObjectType_DoesNotThrow_AndDoesNotLeakAGameObject()
        {
            var before = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;

            string result = null;
            Assert.DoesNotThrow(() => result = DebugValues.DefaultValueFor(typeof(GameObject)));
            Assert.AreEqual(string.Empty, result);

            var after = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
            Assert.AreEqual(before, after, "không được để lại GameObject rác trong scene");
        }

        [Test]
        public void DefaultValueFor_VectorTypesRoundTripThroughParser()
        {
            var defaultVec3 = DebugValues.DefaultValueFor(typeof(Vector3));
            Assert.IsTrue(DebugValues.TryParse(defaultVec3, typeof(Vector3), out var parsed, out var error),
                $"Vector3 default '{defaultVec3}' failed to parse: {error}");
            Assert.IsNotNull(parsed);
            Assert.IsInstanceOf<Vector3>(parsed);
        }

        [Test]
        public void Nullable_ParsesNullOrTheUnderlyingValue()
        {
            Assert.IsTrue(DebugValues.IsInlineValue(typeof(int?)));
            Assert.IsTrue(DebugValues.TryParse(string.Empty, typeof(int?), out var empty, out _));
            Assert.IsNull(empty);
            Assert.IsTrue(DebugValues.TryParse("null", typeof(int?), out var none, out _));
            Assert.IsNull(none);
            Assert.IsTrue(DebugValues.TryParse("7", typeof(int?), out var seven, out _));
            Assert.AreEqual(7, seven);
            Assert.IsFalse(DebugValues.TryParse("x", typeof(int?), out _, out _));
        }

        [Test]
        public void Nullable_RoundTripsAsACommandArgument()
        {
            Assert.IsTrue(DebugValues.TryToArgument(null, typeof(int?), out var text));
            Assert.IsTrue(DebugValues.TryParse(Unquote(text), typeof(int?), out var back, out _));
            Assert.IsNull(back);
        }

        [Test]
        public void DoubleDollar_IsALiteralDollar_NotAVariable()
        {
            Assert.IsTrue(DebugValues.TryParse("$$100", typeof(string), out var value, out var error, allowVars: true), error);
            Assert.AreEqual("$100", value);
        }

        private static string Unquote(string text) => text.Trim('"');

        private static void AssertRoundTrip(object value, Type type)
        {
            var text = DebugValues.ToText(value);
            Assert.IsTrue(DebugValues.TryParse(text, type, out var parsed, out var error),
                $"{type.Name}: ToText ra \"{text}\" mà parse lại không được ({error})");
            Assert.AreEqual(value, parsed, $"{type.Name}: đi qua \"{text}\" rồi về không bằng giá trị cũ");
        }
    }
}
