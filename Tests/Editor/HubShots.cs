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

        /// Mỗi cảnh có hai pha: Arrange rồi chờ SETTLE_FRAMES frame; Then (nếu có) rồi lại chờ — cho việc chỉ làm được
        /// sau khi trang đã dựng xong. Thứ tự giữ như LogShots cũ: cảnh sau dựa vào log cảnh trước đã thêm.
        private static readonly (string Name, Action<DebugHubPanel> Arrange, Action<DebugHubPanel> Then)[] Scenes =
        {
            ("root", panel => panel.ShowFromRoot(CommandsPage.Root()), null),
            ("params", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowContaining(panel, "shots");
                TestPanel.ClickRowContaining(panel, "set");
            }, null),
            ("folder", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowContaining(panel, "shots");
            }, null),
            ("confirm", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowContaining(panel, "shots");
                TestPanel.ClickRowContaining(panel, "wipe");
            }, null),
            ("member", panel => panel.ShowFromRoot(BrowsePage.At("#UnityEngine.Camera[0]", "Camera")), null),
            ("help", panel => panel.ShowFromRoot(HelpPage.Build()), null),
            ("log", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                panel.OpenTab(HubTab.Log, LogPage.Build());
            }, null),
            ("log-detail", panel => OpenDetail(panel, firstError: true), null),
            ("log-detail-last", panel => OpenDetail(panel, firstError: false), null),
            // Đầu danh sách, Gộp bật, đang cuộn lên khi có log mới: dòng ghi chú, badge ×N và viên "N log mới".
            // Hai pha vì LogView thật tự tính Follow từ sự kiện ScrollRect rồi bám đáy: phải đợi trang mở xong, cuộn
            // lên đầu bằng API của panel (LogView tự tắt Follow), rồi mới thêm ba log — lúc đó chúng là "log mới".
            ("log-top", panel =>
            {
                LogModel.Shared.Collapse = true;
                panel.ShowFromRoot(CommandsPage.Root());
                panel.OpenTab(HubTab.Log, LogPage.Build());
            }, panel =>
            {
                panel.BenchScroll(0f);
                for (var i = 0; i < 3; i++) LogRecorder.Receive($"Combo {i + 3} x Corn", null, LogType.Log);
            }),
            // Stack dài + log lặp 123 lần: window cao tối đa, footer vẫn ghim đáy.
            ("log-detail-long", panel =>
            {
                for (var i = 0; i < 123; i++) LogRecorder.Receive("Spawn failed: pool exhausted", LongStack(), LogType.Error);
                OpenDetail(panel, firstError: false);
            }, null),
            ("toast", panel =>
            {
                panel.Close();
                panel.ShowResult("economy.add_coin: Coin đã chạm trần 99 999", true);
            }, null),
            ("bubble", ShowBubble, panel => DockBubble(panel, 12, 0, 3)),
            ("bubble-99", ShowBubble, panel => DockBubble(panel, 12, 3, 120)),
            // Cuối cùng: chạy một lệnh là gốc Lệnh có mục "Vừa chạy" — cảnh trước bấm "shots" sẽ trúng dòng đó.
            ("root-recent", panel =>
            {
                panel.ShowFromRoot(CommandsPage.Root());
                TestPanel.ClickRowContaining(panel, "shots");
                TestPanel.ClickRowContaining(panel, "run");
                panel.ShowFromRoot(CommandsPage.Root());
            }, null),
        };

        private static int scene;
        /// Time.frameCount lúc pha hiện tại bắt đầu: chờ theo frame của player, không theo nhịp EditorApplication.update.
        private static int phaseStart;
        private static bool thenDone;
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

            try
            {
                LogRecorder.Reset();
                LogModel.ResetShared();
                LogRecorder.Start();
                Seed();
                owner = new GameObject("shots owner");
                DebugHub.Add<string, int>(owner, "shots.set", "Ghi một số vào PlayerPrefs.", (key, value) => { });
                DebugHub.Add(owner, "shots.run", "Lệnh không tham số.", () => { });
                DebugHub.Add(owner, "shots.wipe", "Lệnh phải xác nhận.", () => { }).Confirms();
                DebugHub.AddValue(owner, "shots.speed", "Số chạy tại chỗ.", () => 1.5f, _ => { });
                DebugHub.AddValue(owner, "shots.on", null, () => true, _ => { });

                BeginCapture(panel);
                // Cảnh đầu do Tick dựng (scene < 0): lỗi ở đó cũng đi qua cùng try/catch và vẫn ra done.txt.
                scene = -1;
                EditorApplication.update += Tick;
                return "started";
            }
            catch (Exception exception)
            {
                Finish(panel, "LỖI: khởi động — " + exception);
                return "LỖI: khởi động — " + exception.Message;
            }
        }

        private static void Tick()
        {
            var panel = DebugHub.Panel;
            if (!Application.isPlaying || !panel)
            {
                Finish(null, "LỖI: Play mode đã tắt giữa chừng");
                return;
            }
            try
            {
                if (scene < 0)
                {
                    Next(panel);
                    return;
                }
                if (Time.frameCount < phaseStart + SETTLE_FRAMES) return;
                var current = Scenes[scene];
                if (current.Then != null && !thenDone)
                {
                    thenDone = true;
                    current.Then(panel);
                    phaseStart = Time.frameCount;
                    return;
                }
                var path = Path.Combine(FOLDER, current.Name + ".png");
                Capture(panel, path);
                written.Add(path);
                Next(panel);
            }
            catch (Exception exception)
            {
                Finish(panel, "LỖI: " + (scene >= 0 ? Scenes[scene].Name : "cảnh đầu") + " — " + exception);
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
            thenDone = false;
            phaseStart = Time.frameCount;
        }

        private static void Finish(DebugHubPanel panel, string result)
        {
            EditorApplication.update -= Tick;
            try
            {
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
            }
            finally
            {
                // Dọn dẹp có ném cũng phải ra done.txt: bên chạy tự động chỉ chờ đúng file này.
                File.WriteAllText(Path.Combine(FOLDER, "done.txt"), result);
            }
        }

        private static void OpenDetail(DebugHubPanel panel, bool firstError)
        {
            panel.ShowFromRoot(CommandsPage.Root());
            panel.OpenTab(HubTab.Log, LogPage.Build());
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

        #region Chụp — mỗi nhánh một bản (uitk: UI Toolkit)

        private static RenderTexture shotTexture;
        private static bool entryWasActive;

        private const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        private static DebugHubEntry EntryOf(DebugHubPanel panel) => panel.transform.root.GetComponentInChildren<DebugHubEntry>(true);

        private static RepeatButton RepeatOf(DebugHubPanel panel) => panel.transform.root.GetComponentInChildren<RepeatButton>(true);

        /// Panel vẽ vào RenderTexture 1080×2400 cả phiên chụp: panel tự scale theo texture, chữ dựng trong vòng lặp
        /// player ở các frame chờ. Bong bóng và nút repeat thật của phiên chạy bị ẩn: không thì chúng lọt vào mọi
        /// ảnh; chỉ hai cảnh bubble tự bật lại.
        private static void BeginCapture(DebugHubPanel panel)
        {
            var entry = EntryOf(panel);
            entryWasActive = entry.Activating;
            entry.Activating = false;
            RepeatOf(panel).SetShown(false);

            shotTexture = new RenderTexture(WIDTH, HEIGHT, 24);
            var document = panel.GetComponentInParent<HubDocument>();
            document.RenderTo(shotTexture);
            var settings = document.GetComponent<UnityEngine.UIElements.UIDocument>().panelSettings;
            settings.clearColor = true;
            // PanelSettings xoá bằng giá trị linear nguyên văn, camera của bản uGUI thì đổi từ sRGB: không đổi ở đây thì
            // nền ảnh sáng hơn bản uGUI (0.18 linear ≈ 118/255 thay vì 46/255).
            settings.colorClearValue = QualitySettings.activeColorSpace == ColorSpace.Linear ? Background.linear : Background;
        }

        private static void Capture(DebugHubPanel panel, string path) => WritePng(shotTexture, path);

        private static void EndCapture(DebugHubPanel panel)
        {
            var document = panel.GetComponentInParent<HubDocument>();
            document.GetComponent<UnityEngine.UIElements.UIDocument>().panelSettings.clearColor = false;
            document.RenderTo(null);
            if (shotTexture) Object.Destroy(shotTexture);

            // Tắt rồi bật lại (chứ không chỉ gán entryWasActive): DockBubble đã dời bubble sang mép phải, OnEnable của
            // FloatingBubble dựng lại vị trí từ PlayerPrefs của tester.
            var entry = EntryOf(panel);
            entry.Activating = false;
            entry.Activating = entryWasActive;
            RepeatOf(panel).Refresh();
        }

        /// Pha một của cảnh bubble: bật bong bóng một mình (panel đóng). Chưa đặt chỗ được — element vừa hiện chưa có
        /// layout; các frame chờ cho nó layout và cho FloatingBubble tự đặt chỗ từ PlayerPrefs (TryInitialize).
        private static void ShowBubble(DebugHubPanel panel) => EntryOf(panel).Activating = true;

        /// Pha hai: dính mép phải, nút repeat cạnh entry như sau khi đã chạy một lệnh. Sau TryInitialize mới ghim, không
        /// thì nó ghi đè bằng chỗ trong PlayerPrefs. Lò xo ghim ở chỗ đặt: `target` trùng vị trí, vận tốc 0 — không thì
        /// nó trượt về mép cũ ngay trong các frame chờ. Số đếm gán ở pha này cho sát lúc chụp: log thật của game tới
        /// giữa chừng thì DebugHub.Update ghi đè bằng số chưa xem.
        private static void DockBubble(DebugHubPanel panel, long logs, long warnings, long errors)
        {
            var entry = EntryOf(panel);
            entry.SetCounts(logs, warnings, errors);
            var bubble = entry.GetComponent<FloatingBubble>();
            typeof(FloatingBubble).GetField("dockedEdge", Private).SetValue(bubble, FloatingBubble.Edge.Right);
            var screen = entry.View.parent.layout.size;
            var spot = new Vector2(screen.x * 0.5f - bubble.Size.x * 0.5f - 24f, bubble.Position.y);
            typeof(FloatingBubble).GetProperty("Position", Private).SetValue(bubble, spot);
            typeof(FloatingBubble).GetField("target", Private).SetValue(bubble, spot);
            typeof(FloatingBubble).GetField("springVelocity", Private).SetValue(bubble, Vector2.zero);
            var repeat = RepeatOf(panel);
            repeat.SetShown(true);
            repeat.Present("network.ping");
        }

        #endregion
    }
}
