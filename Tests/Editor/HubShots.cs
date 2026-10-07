using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub.Tests
{
    /// Chụp hub ra PNG để đặt bản uGUI cạnh bản UI Toolkit (spec ⑤ §3.3) — không phải test. Chạy trong Play mode với hub
    /// thật: UI Toolkit chỉ dựng chữ trong vòng lặp player. Gọi lúc đang Play qua `unity cmd eval_file`:
    /// return System.Type.GetType("Hlight.Debug.Hub.Tests.HubShots, Hlight.Debug.Hub.Tests").GetMethod("Start").Invoke(null, null);
    /// Xong khi có Temp/debughub-shots/done.txt.
    public static class HubShots
    {
        internal const string FOLDER = "Temp/debughub-shots";
        private const int WIDTH = 1080;
        private const int HEIGHT = 2400;
        private const int SETTLE_FRAMES = 4;
        private static readonly Color Background = new(0.18f, 0.227f, 0.2f);

        private const string STACK =
            "UnityEngine.Debug:LogError (object)\n" +
            "Harvest.Gameplay.ItemPiece:OnPointerUp (UnityEngine.EventSystems.PointerEventData) (at Assets/0_DevRoot/Scripts/ItemPiece.cs:212)\n" +
            "Harvest.Gameplay.TrayController:TryPush (Harvest.Gameplay.ItemPiece) (at Assets/0_DevRoot/Scripts/TrayController.cs:61)\n" +
            "UnityEngine.EventSystems.ExecuteEvents:Execute (UnityEngine.EventSystems.IPointerUpHandler,UnityEngine.EventSystems.BaseEventData)\n";

        /// Thứ tự giữ như LogShots cũ: cảnh sau dựa vào log cảnh trước đã thêm.
        private static readonly (string Name, Action<DebugHubPanel> Arrange)[] Scenes =
        {
            ("root", panel => panel.ShowFromRoot(CommandsPage.Root())),
            ("params", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowContaining(panel, "shots");
                TestPanel.ClickRowContaining(panel, "set");
            }),
            ("member", panel => panel.ShowFromRoot(BrowsePage.At("#UnityEngine.Camera[0]", "Camera"))),
            ("help", panel => panel.ShowFromRoot(HelpPage.Build())),
            ("log", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                panel.Push(LogPage.Build());
            }),
            ("log-detail", panel => OpenDetail(panel, firstError: true)),
            ("log-detail-last", panel => OpenDetail(panel, firstError: false)),
            // Đầu danh sách, Gộp bật, đang cuộn lên khi có log mới: dòng ghi chú, badge ×N và viên "N log mới".
            ("log-top", panel =>
            {
                LogModel.Shared.Follow = false;
                LogModel.Shared.Collapse = true;
                panel.ShowFromRoot(CommandsPage.Root());
                panel.Push(LogPage.Build());
                // Tick trước khi thêm: ba log này phải là "log mới" so với lần kéo đầu, không lẫn vào danh sách ban đầu.
                ((LogView)TestPanel.Field(panel, "logView")).Tick();
                for (var i = 0; i < 3; i++) LogRecorder.Receive($"Combo {i + 3} x Corn", null, LogType.Log);
            }),
            // Stack dài + log lặp 123 lần: window cao tối đa, footer vẫn ghim đáy.
            ("log-detail-long", panel =>
            {
                for (var i = 0; i < 123; i++) LogRecorder.Receive("Spawn failed: pool exhausted", LongStack(), LogType.Error);
                OpenDetail(panel, firstError: false);
            }),
            ("bubble", panel => ShowBubble(panel, 12, 0, 3)),
            ("bubble-99", panel => ShowBubble(panel, 12, 3, 120)),
        };

        private static int scene;
        private static int wait;
        private static GameObject owner;
        private static readonly List<string> written = new();

        public static string Start()
        {
            if (!Application.isPlaying) return "cần Play mode";
            var panel = DebugHub.Panel;
            if (!panel) return "chưa có DebugHub";
            Directory.CreateDirectory(FOLDER);
            File.Delete(Path.Combine(FOLDER, "done.txt"));
            written.Clear();

            LogRecorder.Reset();
            LogModel.ResetShared();
            LogRecorder.Start();
            Seed();
            owner = new GameObject("shots owner");
            DebugHub.Add<string, int>(owner, "shots.set", "Ghi một số vào PlayerPrefs.", (key, value) => { });
            DebugHub.Add(owner, "shots.run", "Lệnh không tham số.", () => { });

            BeginCapture(panel);
            scene = -1;
            Next(panel);
            EditorApplication.update += Tick;
            return "started";
        }

        private static void Tick()
        {
            var panel = DebugHub.Panel;
            if (!Application.isPlaying || !panel)
            {
                Finish(null, "LỖI: Play mode đã tắt giữa chừng");
                return;
            }
            if (--wait > 0) return;
            try
            {
                var path = Path.Combine(FOLDER, Scenes[scene].Name + ".png");
                Capture(panel, path);
                written.Add(path);
                Next(panel);
            }
            catch (Exception exception)
            {
                Finish(panel, "LỖI: " + Scenes[scene].Name + " — " + exception);
            }
        }

        private static void Next(DebugHubPanel panel)
        {
            scene++;
            if (scene >= Scenes.Length)
            {
                Finish(panel, string.Join("\n", written));
                return;
            }
            panel.Close();
            Scenes[scene].Arrange(panel);
            wait = SETTLE_FRAMES;
        }

        private static void Finish(DebugHubPanel panel, string result)
        {
            EditorApplication.update -= Tick;
            if (panel)
            {
                EndCapture(panel);
                panel.ShowFromRoot(CommandsPage.Root());
                panel.Close();
            }
            if (owner) Object.Destroy(owner);
            LogRecorder.Reset();
            LogModel.ResetShared();
            LogRecorder.Start();
            File.WriteAllText(Path.Combine(FOLDER, "done.txt"), result);
        }

        private static void OpenDetail(DebugHubPanel panel, bool firstError)
        {
            panel.ShowFromRoot(CommandsPage.Root());
            panel.Push(LogPage.Build());
            var model = LogModel.Shared;
            model.Pull();
            LogItem pick = null;
            for (var i = 1; i < model.RowCount; i++)
            {
                var item = model.RowAt(i);
                if (item.IsMarker || (firstError && item.Entry.Type != LogType.Error)) continue;
                pick = item;
                if (firstError) break;
            }
            panel.Push(LogDetailPage.For(model, pick));
        }

        private static string LongStack()
        {
            var stack = new System.Text.StringBuilder("UnityEngine.Debug:LogError (object)\n");
            for (var i = 0; i < 14; i++)
            {
                stack.Append($"Harvest.Gameplay.Spawner{i}:Step (Harvest.Gameplay.ItemPiece,System.Int32) (at Assets/Spawner{i}.cs:{20 + i})\n");
                stack.Append("UnityEngine.EventSystems.ExecuteEvents:Execute (UnityEngine.EventSystems.IPointerUpHandler,UnityEngine.EventSystems.BaseEventData)\n");
            }
            return stack.ToString();
        }

        /// Nguyên văn Seed() của LogShots cũ: ảnh hai nhánh phải cùng dữ liệu.
        private static void Seed()
        {
            LogRecorder.Receive("[Boot] RootScope ready in 412 ms", "Harvest.RootScope:Awake () (at Assets/RootScope.cs:38)", LogType.Log);
            LogRecorder.Receive("[Firebase] Remote config fetched, 12 keys", "Harvest.RemoteConfigService:OnFetch () (at Assets/RemoteConfigService.cs:91)", LogType.Log);
            for (var i = 0; i < 4; i++)
                LogRecorder.Receive("[MAX] Interstitial not ready, skipped", "Harvest.AdsManager:ShowInterstitial () (at Assets/AdsManager.cs:144)", LogType.Warning);
            LogRecorder.Mark("level.goto 5");
            LogRecorder.Receive("Load level 5 (preset Level_005)", "Harvest.LevelLoader:Load (int) (at Assets/LevelLoader.cs:57)", LogType.Log);
            LogRecorder.Receive("NullReferenceException: Object reference not set to an instance of an object", STACK, LogType.Error);
            LogRecorder.Receive("Match 3 x Tomato, combo 2", "Harvest.MatchBuffer:Resolve () (at Assets/MatchBuffer.cs:88)", LogType.Log);
            LogRecorder.Receive("Slot full, waiting for match slide", "Harvest.TrayController:Push () (at Assets/TrayController.cs:61)", LogType.Warning);
            LogRecorder.Receive("Failed to load addressable 'Level_006': InvalidKeyException", "Harvest.LevelPreset:LoadAsync (string) (at Assets/LevelPreset.cs:40)", LogType.Error);
            LogRecorder.Receive("[Ads] Banner loaded 320x50", "Harvest.BannerView:OnLoaded () (at Assets/BannerView.cs:23)", LogType.Log);
            LogRecorder.Receive("Set user_properties : <color=green><b>max_level</b></color> - 5 <size=60>List<int></size>", "Harvest.TrackerManager:SetUserProperty (string,object) (at Assets/TrackerManager.cs:55)", LogType.Log);
            LogRecorder.ReceiveNative(System.DateTime.Now, LogType.Log, "AppLovinSdk", "Rewarded ad loaded in 412ms", null);
            LogRecorder.ReceiveNative(System.DateTime.Now, LogType.Warning, "MIUIInput", "[MotionEvent] ViewRootImpl windowName 'UnityPlayerActivity'", null);
        }

        private static void WritePng(RenderTexture texture, string path)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, WIDTH, HEIGHT), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(image);
            }
        }

        #region Chụp — mỗi nhánh một bản (bench: uGUI)

        private static Camera shotCamera;
        private static RenderTexture shotTexture;
        private static RenderMode savedMode;
        private static Camera savedCamera;
        private static float savedDistance;

        /// Canvas sang Screen Space - Camera trỏ vào camera tạm cả phiên chụp: canvas đo theo RenderTexture 1080×2400,
        /// panel tự fit lại trong các frame chờ.
        private static void BeginCapture(DebugHubPanel panel)
        {
            var canvas = panel.GetComponentInParent<Canvas>();
            savedMode = canvas.renderMode;
            savedCamera = canvas.worldCamera;
            savedDistance = canvas.planeDistance;
            shotTexture = new RenderTexture(WIDTH, HEIGHT, 24);
            shotCamera = new GameObject("shot camera").AddComponent<Camera>();
            shotCamera.clearFlags = CameraClearFlags.SolidColor;
            shotCamera.backgroundColor = Background;
            shotCamera.cullingMask = 1 << canvas.gameObject.layer;
            shotCamera.targetTexture = shotTexture;
            shotCamera.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = shotCamera;
            canvas.planeDistance = 1f;
        }

        private static void Capture(DebugHubPanel panel, string path)
        {
            Canvas.ForceUpdateCanvases();
            shotCamera.Render();
            WritePng(shotTexture, path);
        }

        private static void EndCapture(DebugHubPanel panel)
        {
            var canvas = panel.GetComponentInParent<Canvas>();
            canvas.renderMode = savedMode;
            canvas.worldCamera = savedCamera;
            canvas.planeDistance = savedDistance;
            if (shotCamera) Object.Destroy(shotCamera.gameObject);
            if (shotTexture) Object.Destroy(shotTexture);
        }

        /// Bong bóng một mình (panel đóng) dính mép phải, nút repeat dưới entry như sau khi đã chạy một lệnh.
        private static void ShowBubble(DebugHubPanel panel, long logs, long warnings, long errors)
        {
            var root = panel.transform.root;
            var entry = root.GetComponentInChildren<DebugHubEntry>(true);
            entry.Activating = true;
            var bubble = entry.GetComponent<FloatingBubble>();
            typeof(FloatingBubble).GetField("dockedEdge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(bubble, FloatingBubble.Edge.Right);
            var rect = (RectTransform)entry.transform;
            var canvas = (RectTransform)rect.parent;
            rect.anchoredPosition = new Vector2(canvas.rect.width * 0.5f - rect.rect.width * 0.5f - 24f, rect.anchoredPosition.y);
            entry.SetCounts(logs, warnings, errors);
            var repeat = root.GetComponentInChildren<RepeatButton>(true);
            repeat.gameObject.SetActive(true);
            repeat.Present("network.ping");
        }

        #endregion
    }
}
