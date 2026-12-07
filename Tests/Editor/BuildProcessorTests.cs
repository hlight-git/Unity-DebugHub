using Hlight.Debug.Hub.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hlight.Debug.Hub.Tests
{
    /// Bước build của hub (plan uitk-mainline mục 7.6): `HubBuildProcessor` trên bản copy của scene và `LocalNetworkUsage` của iOS.
    /// `HubBuild.Disabled` là define lúc compile nên test gọi thẳng phần việc với cờ đưa vào (`Process(scene, disabled)`,
    /// `Needed(platform, disabled)`) — chạy cả hai nhánh mà không đổi define của project. Scene là preview scene (tách khỏi scene
    /// đang mở, không lưu), đóng ở TearDown: không đụng scene thật.
    public class BuildProcessorTests
    {
        private const string PREFAB_PATH = "Packages/com.hlight.debug-hub/Prefabs/DebugHub.prefab";
        private const string LEGACY = "old-secret";

        private Scene scene;
        private GameObject game;
        private DebugHub hub;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            game = new GameObject("GameRoot");
            SceneManager.MoveGameObjectToScene(game, scene);
            // Như scene đầu của project: instance của prefab, password chữ của bản cũ còn trong override.
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH), scene);
            hub = instance.GetComponent<DebugHub>();
            var serialized = new SerializedObject(hub);
            serialized.FindProperty("passwordHash").stringValue = string.Empty;
            serialized.FindProperty("password").stringValue = LEGACY;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        private static string Field(DebugHub target, string name) => new SerializedObject(target).FindProperty(name).stringValue;

        [Test]
        public void Disabled_RemovesEveryHub_KeepsTheGame()
        {
            // Hub thứ hai lồng dưới object của game: cũng phải đi (GetComponentsInChildren, cả object tắt).
            var nested = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH), scene);
            nested.transform.SetParent(game.transform);
            nested.SetActive(false);

            Assert.AreEqual(2, HubBuildProcessor.Process(scene, disabled: true));

            Assert.IsTrue(hub == null, "object DebugHub gỡ khỏi bản copy của scene");
            Assert.IsTrue(nested == null);
            Assert.IsTrue(game != null, "object của game giữ nguyên");
            foreach (var root in scene.GetRootGameObjects())
                Assert.IsEmpty(root.GetComponentsInChildren<DebugHub>(true), "không còn DebugHub nào trong scene build");
        }

        [Test]
        public void Enabled_TurnsTheLegacyPasswordIntoAHash()
        {
            Assert.AreEqual(1, HubBuildProcessor.Process(scene, disabled: false));

            Assert.IsTrue(hub != null, "hub ở lại");
            Assert.AreEqual(string.Empty, Field(hub, "password"), "chữ không vào build");
            Assert.IsTrue(HubPassword.IsHash(Field(hub, "passwordHash")));
            Assert.IsTrue(hub.PasswordMatches(LEGACY), "password cũ vẫn mở được");
        }

        [Test]
        public void EnteringPlayMode_LeavesTheSceneAlone()
        {
            // report null = Play trong Editor: không gỡ, không đổi password (scene thật đang mở).
            new HubBuildProcessor().OnProcessScene(scene, null);

            Assert.IsTrue(hub != null);
            Assert.AreEqual(LEGACY, Field(hub, "password"));
        }

        [Test]
        public void LocalNetworkUsage_OnlyForIosBuildsWithTheHub()
        {
            Assert.IsTrue(LocalNetworkUsage.Needed(BuildTarget.iOS, disabled: false));
            Assert.IsFalse(LocalNetworkUsage.Needed(BuildTarget.iOS, disabled: true), "DEBUG_HUB_DISABLE: không có NSLocalNetworkUsageDescription");
            Assert.IsFalse(LocalNetworkUsage.Needed(BuildTarget.Android, disabled: false));
            Assert.IsFalse(LocalNetworkUsage.Needed(BuildTarget.StandaloneWindows64, disabled: false));
        }

#if UNITY_IOS
        /// Chỉ chạy khi nền tảng đang chọn là iOS (phần sửa Info.plist chỉ compile khi đó).
        [Test]
        public void LocalNetworkUsage_AddsTheKey_KeepsTheGamesOwn()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "debughub-Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.WriteToFile(path);
            Assert.IsTrue(LocalNetworkUsage.AddKey(path));
            plist.ReadFromFile(path);
            Assert.AreEqual(LocalNetworkUsage.DESCRIPTION, plist.root[LocalNetworkUsage.KEY].AsString());

            plist.root.SetString(LocalNetworkUsage.KEY, "Lời của game.");
            plist.WriteToFile(path);
            Assert.IsFalse(LocalNetworkUsage.AddKey(path));
            plist.ReadFromFile(path);
            Assert.AreEqual("Lời của game.", plist.root[LocalNetworkUsage.KEY].AsString());
            System.IO.File.Delete(path);
        }
#endif
    }
}
