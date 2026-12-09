using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hlight.Debug.Hub
{
    /// Việc mà DebugHub cần làm trong một frame, sau khi hỏi trigger action.
    internal enum DebugHubAction
    {
        None,
        ShowEntry,
        AskPassword,
    }

    [DefaultExecutionOrder(-100)]
    public class DebugHub : MonoBehaviour
    {
        /// Bong bóng hiện hay ẩn, nhớ qua phiên (spec ① §3.5). Mặc định ẩn: máy reviewer không bao giờ thấy.
        internal const string ENTRY_VISIBLE_KEY = "DebugHub.EntryVisible";

        private static DebugHub instance;

        /// Password dạng hash (<see cref="HubPassword"/>). Đặt qua Inspector (ô Password của DebugHubEditor), không gõ thẳng.
        [SerializeField, HideInInspector] private string passwordHash;

        /// Password dạng chữ của bản ≤ 4.0. Inspector đổi sang hash khi mở component; build tự đổi trong bản copy của scene
        /// (HubBuildProcessor) nên chữ không vào build. Lúc chạy vẫn so được để scene chưa lưu lại không bị khoá ngoài.
        [SerializeField, HideInInspector] private string password;
        [SerializeField] private DebugHubEntry entry;
        [SerializeField] private DebugHubPanel panel;
        [FormerlySerializedAs("console")] [SerializeField] private BuiltinCommands commands;
        [SerializeField] private HubDocument document;
        [Tooltip("Trang nội bộ của công ty: tới được một trang và trang chứa đúng chuỗi = coi như đã gõ đúng password. Android/PC kiểm lúc mở app (mở khoá ngầm, lắc để hiện bong bóng); iOS/macOS chỉ kiểm khi ô password mở.")]
        [SerializeField] private AutoUnlock autoUnlock = new();

        /// Inspector và bộ build soát cấu hình (trang ở IP công khai bị bỏ qua lúc chạy).
        internal AutoUnlock AutoUnlockSettings => autoUnlock;
        [Tooltip("Kênh báo lỗi của project: class con của BugReporter đặt trên chính object này. Trống = không có hub.report.")]
        [SerializeField] private BugReporter reporter;
        [Tooltip("Kênh message của project: class con của MessageSender đặt trên chính object này. Trống = không có hub.message.")]
        [SerializeField] private MessageSender messenger;

        /// Mọi trigger trong danh sách đều được hỏi mỗi frame, bất kể platform/editor window — mỗi
        /// trigger tự biết đọc input của nó có sẵn hay không (không có touchscreen/keyboard thì tự
        /// trả false), nên không cần chọn trước một cách theo nền tảng. Thêm cách trigger mới chỉ
        /// cần viết class con của DebuggerAuthenticationTrigger rồi kéo component vào đây, không
        /// cần sửa file này.
        [SerializeField] private DebuggerAuthenticationTrigger[] triggers;

        private bool unlocked;
        private bool askingPassword;
        private TextField passwordField;

        /// Gõ sai: viền ô đỏ chừng này rồi ô mới đóng — người trong team thấy được là sai (máy không rung, Editor, tablet), mà không
        /// có chữ nào cho người lạ đọc.
        internal const long WRONG_FLASH_MS = 400;
        internal const string WRONG_CLASS = "hub-password--wrong";

        /// Lượt viền đỏ đang chờ đóng ô; hiện ô lần nữa thì lượt cũ hết hiệu lực (không đóng ô mới mở).
        private int wrongFlash;
        private bool checkingNetwork;
        private readonly long[] countsShown = { -1, -1, -1 };
        private Func<bool> triggerPerformed;

        /// Đã nghe đổi mật độ / ngăn kéo / cỡ (lần đầu hub hiện). Cỡ áp qua PanelSettings của HubDocument (DebugHubPanel.UiScale).
        private bool densityWired;

        /// Màn hình / cửa sổ chiếu game lúc áp cỡ lần cuối (HubScale.Signature): khác thì áp lại.
        private Vector4 scaleSignature;

        /// Dock ghim (PinDock): dựng lúc hub hiện lần đầu mà đã có ghim, hoặc lúc ghim cái đầu tiên. pinsWired = đã nghe Pins.Changed.
        private PinDock dock;
        private bool pinsWired;

        /// Bàn phím của hub (`, F1, Ctrl+K, Alt+1–9…): tạo lúc máy mở khoá, trước đó không đọc phím nào.
        private HubKeyboard keyboard;

        /// Ghi chú của game, hiện ở mục "Ghi chú của game" của trang Trợ giúp.
        public static List<string> Notes { get; } = new();

        /// Trang Trợ giúp: mỗi trigger đang gắn tự nói cách dùng nó — cử chỉ trên máy trước, phím (PC/Editor) sau. Không
        /// có hub (EditMode) thì rỗng.
        internal static IReadOnlyList<string> TriggerHints
        {
            get
            {
                var hints = new List<string>();
                if (!instance) return hints;
                foreach (var trigger in instance.triggers.OrderBy(trigger => trigger is KeyPressDebuggerAuthenticationTrigger))
                {
                    if (trigger && trigger.Hint != null) hints.Add(trigger.Hint);
                }
                return hints;
            }
        }

        /// Ẩn/hiện nhanh cả hub từ bất kỳ đâu — cho code game gọi, và cho
        /// <see cref="DismissMode.HideHub"/> dùng sau khi chạy command.
        ///
        /// Ẩn = đóng panel + ẩn entry; panel giữ stack nên gọi lại là về đúng page đang xem. Đường gọi
        /// lại vẫn là trigger (lắc / gõ 4 góc) như khi tắt "Show entry button".
        ///
        /// Bật lại chỉ ăn khi đã xác thực: nếu không, gọi Visible = true từ code game là một đường vòng
        /// qua password.
        ///
        /// Không nhớ qua phiên (xem <see cref="RememberEntry"/>): hub.hide, sdk.max hay code game ẩn tạm để
        /// nhìn game, không phải tester muốn tắt bong bóng ở phiên sau.
        public static bool Visible
        {
            get => instance && instance.entry.Activating;
            set
            {
                if (!instance) return;

                if (value)
                {
                    if (!instance.Unlocked) return;
                    instance.ApplyDensity();
                    instance.entry.Activating = true;
                    instance.WirePins();
                    return;
                }

                // Ẩn cả dòng kết quả: "ẩn hub" là để màn hình sạch (chụp ảnh level, xem UI game),
                // chừa lại một dòng chữ nổi ở đáy thì vẫn dính vào ảnh.
                instance.entry.Activating = false;
                instance.panel.HideResult();
                instance.panel.ClosePalette();
                instance.panel.Close();
            }
        }

        /// Ẩn mọi thứ hub đang vẽ (panel, bảng lệnh, bong bóng, dock ghim, ô FPS, ô log nổi, dòng kết quả) cho tới khi Dispose —
        /// cho code game chụp màn hình sạch. Khác <see cref="Visible"/>: không đóng panel / bảng lệnh, không đổi trạng thái nào;
        /// Dispose là hub hiện lại y như trước. Ẩn có hiệu lực ngay frame gọi: chụp ở cuối frame đó (WaitForEndOfFrame) là không
        /// có hub.
        ///
        /// <code>
        /// using (DebugHub.HideForCapture())
        /// {
        ///     yield return new WaitForEndOfFrame();
        ///     shot = ScreenCapture.CaptureScreenshotAsTexture();
        /// }
        /// </code>
        ///
        /// Lồng nhau được: lượt trong không ẩn thêm gì nên Dispose của nó không hiện lại; lượt ngoài hiện lại. Dispose hai lần không
        /// sao. Không có hub (chưa mở khoá, EditMode, DEBUG_HUB_DISABLE) thì không làm gì.
        public static IDisposable HideForCapture() => new CaptureScope(HubCanvases.HideAll());

        private sealed class CaptureScope : IDisposable
        {
            private List<VisualElement> hidden;

            internal CaptureScope(List<VisualElement> hidden) => this.hidden = hidden;

            public void Dispose()
            {
                HubCanvases.Restore(hidden);
                hidden = null;
            }
        }

        /// Bộ chụp (Tests/HubShots) và widget dựng sẵn mở trang / hiện kết quả qua panel thật. null khi chưa có hub (EditMode).
        internal static DebugHubPanel Panel => instance ? instance.panel : null;

        /// Static giữ nguyên giữa các lần Play khi bật "Enter Play Mode without domain reload",
        /// không xoá thì note bị nhân đôi mỗi lần chạy.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Notes.Clear();
            instance = null;
        }

        /// Chỗ duy nhất ghi bong bóng hiện/ẩn cho phiên sau, chỉ từ thao tác cố ý của tester: kéo vào X, mở
        /// khoá, cử chỉ gọi lại, hub.entry. Save ngay như HubAccess: vuốt tắt app trên Android không có OnApplicationQuit
        /// để Unity tự ghi.
        internal static void RememberEntry(bool visible)
        {
            HubStore.SetInt(ENTRY_VISIBLE_KEY, visible ? 1 : 0);
            HubPrefs.Save();
        }

        private bool Unlocked => unlocked;

        /// Lớp của ô FPS / ô log nổi (<see cref="HubLayer.Overlay"/>), cỡ của hub đã áp (ô có thể bật trong phiên mà bong bóng chưa hiện
        /// lần nào). null khi không có hub (EditMode test, DEBUG_HUB_DISABLE).
        internal static VisualElement OverlayLayer()
        {
            if (!instance) return null;
            instance.PrepareUi();
            return instance.document.Layer(HubLayer.Overlay);
        }

        /// Ô password ở lớp riêng của hub, dựng ở lần hỏi đầu (EditMode test không gọi Awake). Chốt = Enter hoặc rời ô,
        /// như onEndEdit của TMP. Bản uGUI là ô vô hình (scale 0, gõ mù); bản UI Toolkit giữ ô hiện (quyết định P0): khung có viền, chữ gõ
        /// che `•`, con trỏ — không chữ gợi ý nào (người lạ không đọc được đây là ô gì), sai chỉ rung.
        internal TextField PasswordField
        {
            get
            {
                if (passwordField != null) return passwordField;
                // Font không có `•` (font game, tắt font hệ điều hành) thì `*` như mặc định của UI Toolkit. Chỉ tra font khi Play:
                // EditMode test không đụng font thật.
                var mask = Application.isPlaying && !HubDocument.HasGlyph('•') ? '*' : '•';
                // Không chọn hết khi vào ô: ô luôn hiện trống (ShowPassword), chọn hết chỉ để lại dấu "chọn hết" của UI Toolkit
                // (selectIndex = int.MaxValue) làm chữ từ bàn phím ảo hiện nền chọn (SoftKeyboard).
                passwordField = new TextField
                {
                    name = "Password", isPasswordField = true, maskChar = mask, selectAllOnFocus = false, selectAllOnMouseUp = false,
                };
                passwordField.AddToClassList("hub-password");
                passwordField.Show(false);
                Ui.OnSubmit(passwordField, OnAuthenticationInputFieldSubmitted);
                document.Layer(HubLayer.Password).Add(passwordField);
                return passwordField;
            }
        }

        /// Trigger có RequiresAlreadyAuthenticated (ví dụ lắc) chỉ được hỏi khi đã xác thực rồi —
        /// không phải một cách để mở khoá lần đầu, chỉ để gọi lại entry đã ẩn cho tiện.
        internal static bool AnyTriggerPerformed(IReadOnlyList<DebuggerAuthenticationTrigger> triggers, bool authenticated)
        {
            for (var i = 0; i < triggers.Count; i++)
            {
                // Ô trống trong Inspector (trigger bị xoá khỏi object): bỏ qua, không NullReference mỗi frame.
                if (!triggers[i]) continue;
                if (triggers[i].RequiresAlreadyAuthenticated && !authenticated) continue;
                if (triggers[i].IsPerformedTriggerAction()) return true;
            }
            return false;
        }

        /// Đã đặt password (hash, hoặc chữ của bản cũ chưa đổi).
        internal bool HasPassword => !string.IsNullOrEmpty(passwordHash) || !string.IsNullOrEmpty(password);

        /// Đặt password mới: lưu hash, xoá chữ của bản cũ. Rỗng = bỏ password (hub không mở được). Inspector và test gọi.
        internal void SetPassword(string value)
        {
            passwordHash = HubPassword.Hash(value);
            password = string.Empty;
        }

        /// Chữ của bản cũ còn trong ô `password`: đổi sang hash. true khi có đổi (Inspector đánh dấu dirty, build ghi vào bản copy).
        internal bool MigrateLegacyPassword()
        {
            if (string.IsNullOrEmpty(password)) return false;
            if (string.IsNullOrEmpty(passwordHash)) passwordHash = HubPassword.Hash(password);
            password = string.Empty;
            return true;
        }

        internal bool PasswordMatches(string input)
        {
            if (string.IsNullOrEmpty(input)) return false;
            if (!string.IsNullOrEmpty(passwordHash)) return HubPassword.Matches(passwordHash, input);
            return !string.IsNullOrEmpty(password) && HubAccess.FixedTimeEquals(password, input);
        }

        private void Awake()
        {
            // DEBUG_HUB_DISABLE: build đã gỡ object này khỏi scene; còn sót (Play trong Editor, scene nạp ngoài build) thì tự huỷ
            // trước khi đăng ký hay nghe gì.
            if (HubBuild.Disabled || instance)
            {
                Destroy(gameObject);
                return;
            }

            // Chỉ Play: EditMode (test của máy chưa mở khoá gọi Awake) không có DontDestroyOnLoad.
            if (Application.isPlaying) DontDestroyOnLoad(this);
            instance = this;
            // Đăng ký command từ đây chứ không từ Awake của BuiltinCommands: bản trùng bị huỷ ngay trên kia thì
            // không đăng ký gì.
            commands.Initialize();
            Sending.Initialize(reporter, messenger, ShowSent);
            entry.Clicked += OpenCommandTree;
            // Dòng kết quả đứng cạnh bong bóng (bong bóng ẩn thì giữa đáy). Gắn từ đây: Panel tắt sẵn trong prefab, Awake của nó chưa chạy
            // tới lần mở đầu. Hỏi Activating trước View: View dựng bong bóng, máy chưa hiện hub không dựng gì.
            panel.SetResultAnchor(() => entry.Activating && entry.Bubble ? entry.View : null);
            // Mở panel / bảng lệnh mở trang bằng phím khi hub đang ẩn (`hub.hide`): hiện lại như cử chỉ gọi lại.
            panel.Revealing = Reveal;
            panel.Preparing = PrepareUi;
            // Tạo một lần: lambda tạo trong Update là một lần cấp phát mỗi frame trên máy mọi người chơi.
            triggerPerformed = () => AnyTriggerPerformed(triggers, Unlocked);
            unlocked = HubAccess.ReadUnlocked();

            if (!HasPassword)
                UnityEngine.Debug.LogError("[DebugHub] Chưa điền password (Inspector của component DebugHub) — hub không mở được.");

            // Mở khoá rồi và lần trước để bong bóng hiện thì hiện lại, khỏi làm cử chỉ mỗi phiên.
            if (unlocked && HubStore.GetInt(ENTRY_VISIBLE_KEY) == 1) Visible = true;
            if (unlocked) EnsureKeyboard();
            // Ô FPS lần trước bật thì hiện lại, kể cả khi bong bóng ẩn. Chỉ máy đã mở khoá: lệnh chỉ chạy được từ hub.
            if (unlocked) FpsOverlay.Refresh();
            if (unlocked) LogOverlay.Refresh();

            // Log game có `→`, emoji… mà font không có: tra font của hub để đổi ra `?` trước khi vẽ. Chỉ khi Play — EditMode
            // test không đụng font thật. Font hub dựng lười ở lần tra đầu, tức lúc đã có chữ để vẽ.
            if (Application.isPlaying) LogText.HasGlyph = HubDocument.HasGlyph;
        }

        private void Start()
        {
            if (instance == this) CheckNetwork();
        }

        /// Bật Wi-Fi công ty rồi quay lại game là đủ, không phải mở lại app.
        private void OnApplicationFocus(bool focused)
        {
            if (focused && instance == this) CheckNetwork();
        }

        /// Spec ② §3: vào được trang hợp lệ là mở khoá ngay, không chờ ô password (trừ iOS, xem AutoUnlock.ChecksAtLaunch).
        private void CheckNetwork()
        {
            if (Unlocked || checkingNetwork || !autoUnlock.Configured || !AutoUnlock.ChecksAtLaunch(Application.platform)) return;
            checkingNetwork = true;
            StartCoroutine(CheckNetworkThen());
        }

        private IEnumerator CheckNetworkThen()
        {
            yield return autoUnlock.Check(OnNetworkMatched);
            checkingNetwork = false;
        }

        /// Như bản 2.x: vào trang hợp lệ là mở khoá ngầm (bắt đầu ghi log), không bật bong bóng — lắc / vẽ 4 góc mới
        /// hiện, ngay từ lần mở app đầu tiên. Ô password đang mở nghĩa là người dùng vừa làm cử chỉ: đóng ô và hiện
        /// bong bóng như gõ đúng password.
        private void OnNetworkMatched()
        {
            if (Unlocked) return;
            if (askingPassword) AcceptAuthentication();
            else Remember();
        }

        // Bản trùng bị Destroy trong Awake chưa Initialize: `-=` handler chưa đăng ký là no-op.
        private void OnDestroy()
        {
            if (densityWired)
            {
                HubDensity.Changed -= OnDensityChanged;
                HubSheet.Changed -= OnSheetChanged;
                HubScale.Changed -= OnScaleChanged;
            }
            if (pinsWired) Pins.Changed -= RefreshDock;
            dock?.Release();
            // Thoát Play không reload domain: để lại thì code EditMode tra (và thêm glyph vào) font dynamic thật.
            if (instance == this) LogText.HasGlyph = null;
        }

        private void Update()
        {
            document.KeepAttached();
            // Dock ghim: luật ẩn, bám bong bóng, mờ khi rảnh, đọc giá trị 4 lần/giây (chỉ khi hiện). Chưa có ghim thì chưa có dock.
            dock?.Tick(DebugHubPanel.Clock());
            // Bảng lệnh, ô FPS, ô log nổi sống cả khi panel đóng / hub ẩn: nhịp của chúng chạy từ đây. Chưa dựng thì một phép so null.
            panel.TickPalette(DebugHubPanel.Clock());
            FpsOverlay.Tick(Time.unscaledDeltaTime);
            LogOverlay.Tick();
            // Trước EventSystem (thứ tự -100): nhả nút đang giữ selection kịp trước khi Enter / mũi tên tới nó.
            keyboard?.Tick(Time.unscaledTime);
            // Bàn phím ảo của ô đang gõ: ghi trạng thái (Xong / Huỷ) trước khi UI Toolkit đóng nó ở PreLateUpdate.
            SoftKeyboard.Tick();

            // Xoay màn hình, đổi cỡ Game view / Simulator: sàn cỡ chữ tính theo đó nên áp lại. Chỉ sau khi hub hiện lần đầu.
            if (densityWired && HubScale.Signature() != scaleSignature) OnDensityChanged(HubDensity.Current);

            // Ô đếm trên entry = log Unity mới chưa xem theo loại. So số nguyên mỗi frame, chỉ gán chữ khi đổi. Máy không
            // ghi (người chơi) thì không có gì để đếm: khỏi khoá Gate mỗi frame, cả ba 0. Entry ẩn thì không đẩy — đẩy là
            // dựng cả cây UI trên máy chưa mở khoá; countsShown giữ số cũ nên frame đầu entry hiện là bắt kịp.
            if (entry.Activating)
            {
                var recording = LogRecorder.Recording;
                var changed = false;
                for (var group = 0; group < countsShown.Length; group++)
                {
                    var unseen = recording ? LogRecorder.CountOf((LogGroup)group) - LogModel.Shared.Seen[group] : 0;
                    if (unseen == countsShown[group]) continue;
                    countsShown[group] = unseen;
                    changed = true;
                }
                if (changed) entry.SetCounts(countsShown[0], countsShown[1], countsShown[2]);
            }

            switch (DecideAction(panel.IsOpen, entry.Activating, askingPassword, Unlocked, triggerPerformed))
            {
                case DebugHubAction.ShowEntry:
                    // Qua Visible chứ không set entry.Activating trực tiếp: font và mật độ phải áp trước khi entry hiện.
                    Visible = true;
                    RememberEntry(true);
                    break;

                case DebugHubAction.AskPassword:
                    askingPassword = true;
                    ApplyDensity();
                    ShowPassword();
                    StartCoroutine(FocusNextFrame(PasswordField));
                    // Kiểm song song với ô password: ở công ty ô tự đóng, ngoài công ty ô vẫn đó để gõ — UI không
                    // bao giờ chờ mạng. Chỉ Play thật: EditMode test không tick coroutine, không bắn request thật.
                    if (Application.isPlaying && autoUnlock.Configured)
                        StartCoroutine(autoUnlock.Check(OnNetworkMatched));
                    break;
            }
        }

        /// Trigger action là cửa cho cả hai việc: đã xác thực rồi thì nó hiện lại entry, chưa thì nó
        /// mở ô nhập password. Nhờ vậy tắt "Show entry button" mới giữ được sau khi đóng panel —
        /// bật entry ngay khi state là Success thì mỗi frame nó tự hiện lại.
        ///
        /// triggerPerformed là delegate chứ không phải bool: trigger trên mobile có state machine
        /// theo từng touch, hỏi nó lúc không cần sẽ làm hỏng chuỗi bước người dùng đang gõ.
        internal static DebugHubAction DecideAction(bool panelOpen, bool entryVisible, bool processing,
            bool authenticated, Func<bool> triggerPerformed)
        {
            if (panelOpen || entryVisible || processing) return DebugHubAction.None;
            if (triggerPerformed == null || !triggerPerformed()) return DebugHubAction.None;

            return authenticated ? DebugHubAction.ShowEntry : DebugHubAction.AskPassword;
        }

        /// Focus ngay trong frame vừa hiện thì ô chưa có layout. Trên máy, bàn phím ảo có thể không tự bật khi focus bằng
        /// code — khi đó người dùng chạm vào ô (checklist máy thật mục 8).
        private static IEnumerator FocusNextFrame(TextField field)
        {
            yield return null;
            field.Focus();
        }

        private void OnAuthenticationInputFieldSubmitted(string input)
        {
            // Enter rồi rời ô là hai lần chốt (HidePassword cũng rời ô); cờ này chặn lần thứ hai.
            if (!askingPassword) return;
            if (PasswordMatches(input))
            {
                AcceptAuthentication();
                return;
            }
            askingPassword = false;
            if (string.IsNullOrEmpty(input))
            {
                HidePassword();
                return;
            }
            // Chưa mở khoá thì không hiện chữ nào: chữ báo sai là xác nhận cho người lạ rằng đây là cửa có mật khẩu. Rung, và viền
            // ô đỏ một nhịp trước khi đóng — người trong team biết mình gõ sai (cả khi máy không rung), người lạ không có gì để đọc.
            VibrateWrongPassword();
            var field = PasswordField;
            field.Blur();
            field.value = string.Empty;
            field.AddToClassList(WRONG_CLASS);
            var flash = ++wrongFlash;
            field.schedule.Execute(() => FinishWrongFlash(flash)).StartingIn(WRONG_FLASH_MS);
        }

        /// Hết nhịp viền đỏ: đóng ô (trừ khi ô đã được mở lại cho lượt gõ mới). Test gọi tay — EditMode không chạy scheduler.
        internal void FinishWrongFlash(int flash = -1)
        {
            if (flash >= 0 && flash != wrongFlash) return;
            PasswordField.RemoveFromClassList(WRONG_CLASS);
            if (!askingPassword) HidePassword();
        }

        private static void VibrateWrongPassword()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

        /// display:none không lấy focus đi: không Blur thì ô ẩn vẫn giữ focus (phím gõ tiếp vào ô vô hình, bàn phím ảo có
        /// thể còn nằm đó). Gọi sau khi đã hạ askingPassword — Blur bắn chốt lần nữa.
        /// Hiện ô password trống, con trỏ ở đầu, không vùng chọn — kể cả khi lần trước để lại chữ / vùng chọn (Ctrl+A lần trước để lại
        /// selectIndex = int.MaxValue: chữ gõ lần sau sẽ hiện như bị bôi).
        internal void ShowPassword()
        {
            wrongFlash++;
            PasswordField.RemoveFromClassList(WRONG_CLASS);
            PasswordField.value = string.Empty;
            PasswordField.SelectRange(0, 0);
            PasswordField.Show(true);
        }

        private void HidePassword()
        {
            PasswordField.Blur();
            PasswordField.Show(false);
        }

        private void AcceptAuthentication()
        {
            askingPassword = false;
            PasswordField.value = string.Empty;
            HidePassword();
            Remember();
            Visible = true;
            RememberEntry(true);
        }

        private void Remember()
        {
            unlocked = true;
            HubAccess.SaveUnlocked();
            LogRecorder.Start();
            EnsureKeyboard();
        }

        /// Bàn phím chỉ có từ lúc mở khoá. ` / F1 mở panel: hub đang ẩn thì hiện lại trước.
        private void EnsureKeyboard()
        {
            if (keyboard != null) return;
            keyboard = new HubKeyboard(panel) { Unlocked = () => Unlocked };
        }

        /// Bảng lệnh mở khi bong bóng chưa hiện lần nào trong phiên: mật độ phải áp trước, như lúc hub hiện. Font: HubDocument
        /// tự lo (font hệ điều hành dựng lười), không còn bước áp font cho cây object như bản uGUI.
        private void PrepareUi() => ApplyDensity();

        /// Hiện lại hub đang ẩn (`hub.hide`, kéo vào X) vì người dùng vừa mở panel bằng phím / bảng lệnh: cố ý, nên nhớ qua phiên.
        private void Reveal()
        {
            if (!Unlocked || Visible) return;
            Visible = true;
            RememberEntry(true);
        }

        /// Gọi lúc hub sắp hiện (bong bóng, ô password): lần đầu mới đọc mật độ (PlayerPrefs, SystemInfo) và nghe đổi —
        /// máy chưa mở khoá không tốn gì. Gọi lại thì áp lại giá trị hiện tại: game đổi DebugHub.Density lúc hub ẩn vẫn ăn.
        private void ApplyDensity()
        {
            if (!densityWired)
            {
                densityWired = true;
                HubDensity.Changed += OnDensityChanged;
                HubSheet.Changed += OnSheetChanged;
                HubScale.Changed += OnScaleChanged;
            }
            OnDensityChanged(HubDensity.Current);
        }

        /// Một chỗ đổi cỡ cho cả hub: hệ số cỡ (HubScale: mật độ, sàn chữ theo màn hình, A−/A+) — panel, bong bóng, dòng kết
        /// quả, ô password cùng đổi; panel dựng lại trang đang xem (lưới 2 cột), giữ stack.
        /// Hệ số áp lên PanelSettings của HubDocument qua panel.UiScale (bản uGUI chia canvas tham chiếu của CanvasScaler).
        private void OnDensityChanged(DebugHubDensity density)
        {
            scaleSignature = HubScale.Signature();
            var scale = HubScale.Effective(density);
            panel.UiScale = scale;
            panel.Density = density;
        }

        private void OnScaleChanged() => OnDensityChanged(HubDensity.Current);

        /// Nấc hoặc phía của ngăn kéo đổi (tay nắm, `hub.half`, `hub.flip`, code game): panel đang mở về chỗ mới.
        private void OnSheetChanged() => panel.ApplySheet();

        /// Lần đầu hub hiện (đã mở khoá): đọc bộ ghim, nghe nó đổi, dựng dock nếu có ghim. Trước đó không đụng gì của ghim.
        private void WirePins()
        {
            if (!pinsWired)
            {
                pinsWired = true;
                Pins.Changed += RefreshDock;
            }
            RefreshDock();
        }

        /// Dock chỉ dựng khi có ít nhất một ghim (EditMode test không dựng UI thật); đã có thì dựng lại chip ở nhịp kế.
        ///
        /// Dựng lúc nào cũng chuẩn bị UI trước (mật độ — <see cref="PrepareUi"/>): Alt+N trước khi hub hiện lần nào đi thẳng tới
        /// đây. Dock là một lớp trong HubDocument của hub (PinDock), cùng PanelSettings nên cùng thước.
        private void RefreshDock()
        {
            if (dock == null)
            {
                if (!Application.isPlaying || Pins.Count == 0) return;
                PrepareUi();
                var bubble = entry.Bubble;
                dock = PinDock.Create(panel, () => bubble ? entry.View : null, () => entry.Activating,
                    () => bubble && bubble.IsDragging);
                if (dock == null) return;
            }
            dock.MarkDirty();
        }

        /// Chạy ghim thứ <paramref name="index"/> (0 = ghim 1) như bấm chip trên dock: cùng luật xác nhận hai lần, dòng kết quả,
        /// Gần đây, HidesHub. Cho bước bàn phím (Alt+1–9). false khi hub chưa hiện / chưa mở khoá hoặc không có ghim đó.
        internal static bool RunPin(int index)
        {
            if (!instance || !instance.Unlocked) return false;
            // Dock đã có thì chạy thẳng: WirePins đánh dấu dock bẩn, Activate dựng lại mọi chip và mất cò của `.Confirms()` —
            // Alt+N lần hai lại thành lần đầu, lệnh không bao giờ chạy. Ghim đổi thật thì Activate tự dựng lại (Count / Version).
            if (instance.dock == null) instance.WirePins();
            return instance.dock != null && instance.dock.Activate(index);
        }

        /// Gốc panel là tab Lệnh — không còn trang menu trung gian "Debug Hub". Các row cũ của trang đó đều đã có
        /// chỗ riêng: Trợ giúp ở `⋯` và Công cụ dev, Proxima là command console.proxima, "Show entry button" là command
        /// hub.entry (BuiltinCommands.Initialize()). Đóng panel giữ stack: mở lại về đúng trang đang xem.
        private void OpenCommandTree()
        {
            panel.Show(CommandsPage.Root());
        }

        /// Kết quả gửi về sau khi panel đã đóng. Hub đang ẩn (QA ẩn để quay màn hình) thì chỉ còn log, không chèn dòng
        /// chữ vào video.
        private void ShowSent(string text, bool error)
        {
            if (Visible) panel.ShowReport(text, error);
        }

        #region API

        public static ActionNode Add(Object owner, string path, string description, Action run)
        {
            return DebugRegistry.Register(owner, path,
                new ActionNode { Description = description, Invoke = _ => run(), Dismiss = DismissMode.ClosePanel });
        }

        public static ActionNode Add<T1>(Object owner, string path, string description, Action<T1> run, string name = null)
        {
            return DebugRegistry.Register(owner, path, new ActionNode
            {
                Description = description,
                Parameters = new[] { Parameter(run, 0, typeof(T1), name) },
                Invoke = args => run((T1)args[0]),
                Dismiss = DismissMode.ClosePanel,
            });
        }

        public static ActionNode Add<T1, T2>(Object owner, string path, string description, Action<T1, T2> run,
            string name1 = null, string name2 = null)
        {
            return DebugRegistry.Register(owner, path, new ActionNode
            {
                Description = description,
                Parameters = new[]
                {
                    Parameter(run, 0, typeof(T1), name1),
                    Parameter(run, 1, typeof(T2), name2),
                },
                Invoke = args => run((T1)args[0], (T2)args[1]),
                Dismiss = DismissMode.ClosePanel,
            });
        }

        public static ActionNode Add<T1, T2, T3>(Object owner, string path, string description, Action<T1, T2, T3> run,
            string name1 = null, string name2 = null, string name3 = null)
        {
            return DebugRegistry.Register(owner, path, new ActionNode
            {
                Description = description,
                Parameters = new[]
                {
                    Parameter(run, 0, typeof(T1), name1),
                    Parameter(run, 1, typeof(T2), name2),
                    Parameter(run, 2, typeof(T3), name3),
                },
                Invoke = args => run((T1)args[0], (T2)args[1], (T3)args[2]),
                Dismiss = DismissMode.ClosePanel,
            });
        }

        public static ActionNode Add<T1, T2, T3, T4>(Object owner, string path, string description,
            Action<T1, T2, T3, T4> run, string name1 = null, string name2 = null, string name3 = null, string name4 = null)
        {
            return DebugRegistry.Register(owner, path, new ActionNode
            {
                Description = description,
                Parameters = new[]
                {
                    Parameter(run, 0, typeof(T1), name1),
                    Parameter(run, 1, typeof(T2), name2),
                    Parameter(run, 2, typeof(T3), name3),
                    Parameter(run, 3, typeof(T4), name4),
                },
                Invoke = args => run((T1)args[0], (T2)args[1], (T3)args[2], (T4)args[3]),
                Dismiss = DismissMode.ClosePanel,
            });
        }

        public static ValueNode AddValue<T>(Object owner, string path, string description,
            Func<T> get, Action<T> set, string name = null)
        {
            return DebugRegistry.Register(owner, path, new ValueNode
            {
                Description = description,
                Declared = typeof(T),
                Get = () => get(),
                Set = set == null ? null : v => set((T)v),
                Dismiss = DismissMode.Stay,
            });
        }

        public static FolderNode AddFolder(Object owner, string path, string description,
            Func<IEnumerable<DebugNode>> children, bool live = false)
        {
            return DebugRegistry.Register(owner, path,
                new FolderNode { Description = description, Children = children, Live = live });
        }

        /// Widget đặt thẳng trong cây Commands. Trong folder thì dùng Node.Status/Progress/… (spec ⑥ §2).
        public static WidgetNode AddWidget(Object owner, string path, string description, Func<DebugWidget> widget)
        {
            return DebugRegistry.Register(owner, path, new WidgetNode { Description = description, Widget = widget });
        }

        /// Mọi ValueNode khai đúng kiểu <typeparamref name="T"/> hiện bằng widget này thay row mặc định (bậc 2): cả `AddValue`,
        /// `Node.Value` và node hub tự dựng cho inspector. Khớp đúng kiểu khai báo — `Color` không ăn cho `Color?` hay
        /// `Color32`, lớp con không tính. Toàn cục, đăng ký lúc khởi động; đăng ký lại cùng kiểu thì đè, `Register&lt;T&gt;(null)`
        /// gỡ đăng ký. Giá trị của node có thể null: widget phải chịu được. Node.Choice vẫn là trang chọn.
        public static void Register<T>(Func<ValueNode, DebugWidget> widget) => WidgetRegistry.Set(typeof(T), widget);

        public static void Remove(DebugNode node) => DebugRegistry.Remove(node);

        /// Trạng thái ngắn sau tên một nhóm ở trang chủ ("Lv 12", "2.450 coin"): nhiều khi đọc tên nhóm là đủ, khỏi mở. <paramref name="path"/>
        /// là path của nhóm (`Cheat.Level`, hay `Coin` với nhóm gốc). Đọc mỗi lần trang chủ dựng; ném thì không hiện gì (log một lần).
        /// Gọi lại cùng path là thay; <paramref name="summary"/> null là gỡ.
        public static void GroupSummary(string path, Func<string> summary) => GroupSummary(null, path, summary);

        /// Như trên, sống theo <paramref name="owner"/> như lệnh đăng ký: owner bị huỷ (đổi scene) thì tóm tắt rụng.
        public static void GroupSummary(Object owner, string path, Func<string> summary) =>
            DebugRegistry.SetSummary(owner, path, summary);

        /// Bộ ghim đặt sẵn theo việc test ("Test IAP", "Test level"): tester chọn ở hàng chip của mục Đã ghim, dock đổi theo. Mỗi dòng
        /// một ghim, đúng cú pháp `DebugHub.Execute` (`coin.add 1000`, `level.go`). Bộ đặt sẵn chỉ đọc: ghim / bỏ ghim lúc đang xem nó
        /// là sửa bộ "Của tôi" và chuyển sang bộ đó. Gọi lại cùng tên là thay; không có dòng nào là gỡ bộ.
        public static void PinSet(string name, params string[] lines) => Pins.DefineSet(name, lines);

        /// Mật độ của hub: <see cref="DebugHubDensity.Compact"/> (chuột — nhỏ, lưới 2 cột, hover) hoặc
        /// <see cref="DebugHubDensity.Comfy"/> (ngón tay — cỡ như cũ). Đọc lần đầu mới tự chọn (Editor/PC → Compact;
        /// Android/iOS → Compact khi có chuột hoặc là máy ảo, còn lại Comfy). Gán = chọn tay: lưu PlayerPrefs
        /// `DebugHub.Density`, áp ngay (panel đang mở dựng lại trang đang xem, giữ stack). Lệnh `hub.density` gán qua đây.
        public static DebugHubDensity Density
        {
            get => HubDensity.Current;
            set => HubDensity.Set(value);
        }

        /// Bắn sau khi mật độ đổi (không bắn khi gán lại giá trị đang dùng).
        public static event Action<DebugHubDensity> DensityChanged
        {
            add => HubDensity.Changed += value;
            remove => HubDensity.Changed -= value;
        }

        /// Nấc của ngăn kéo khi panel mở: <see cref="DebugHubSheet.Half"/> (nửa màn, vẫn chơi được — mặc định) hoặc
        /// <see cref="DebugHubSheet.Full"/>. Gán = lưu PlayerPrefs `DebugHub.Sheet` và áp ngay lên panel đang mở. Lệnh `hub.half` gán qua đây.
        public static DebugHubSheet Sheet
        {
            get => HubSheet.Detent;
            set => HubSheet.Detent = value;
        }

        /// Ngăn kéo ở phía phụ của hướng màn hình **lúc này**: dọc thì neo Trên (thay vì Dưới), ngang thì neo Trái (thay vì Phải). Nhớ
        /// riêng cho từng hướng (PlayerPrefs `DebugHub.SheetFlipPortrait` / `DebugHub.SheetFlipLandscape`). Lệnh `hub.flip` gán qua đây.
        public static bool SheetFlipped
        {
            get => HubSheet.Flipped(HubSheet.ScreenIsLandscape);
            set => HubSheet.SetFlipped(HubSheet.ScreenIsLandscape, value);
        }

        /// Chạy coroutine chờ một awaitable. Ở trên DebugHub vì nó là MonoBehaviour sống suốt phiên —
        /// node do reflection sinh thì không có chỗ nào để chạy coroutine.
        ///
        /// Kết quả về **sau** khi DebugRegistry.Run đã trả nên nó vào trang log, không vào dòng kết quả
        /// của lần chạy đó.
        internal static void Await(object awaitable, string label)
        {
            if (awaitable == null) return;
            if (!instance)
            {
                // Không có hub (EditMode) thì không có chỗ chạy coroutine: in chính object, như lúc tắt chờ.
                UnityEngine.Debug.Log(DebugValues.ToText(awaitable));
                return;
            }

            instance.StartCoroutine(Awaitables.Wait(awaitable, (result, error) =>
            {
                if (error != null) UnityEngine.Debug.LogError($"{label}: {error.Message}");
                else UnityEngine.Debug.Log($"{label} xong: {DebugValues.ToText(result)}");
            }));
        }

        /// Chạy một coroutine trên hub (sống suốt phiên). false khi chưa có hub (EditMode, DEBUG_HUB_DISABLE): không có gì chạy.
        internal static bool Run(IEnumerator routine)
        {
            if (!instance || !instance.isActiveAndEnabled) return false;
            instance.StartCoroutine(routine);
            return true;
        }

        /// Chờ Task của một kênh gửi (spec ④ §3): cùng vòng chờ với Await, nhưng **không trần thời gian** — hết giờ báo
        /// lỗi trong khi request vẫn có thể thành công thì QA gửi lại thành issue trùng; timeout là việc của Send. Kết
        /// quả/lỗi SendFlow.Finish đọc lại từ chính task nên bỏ qua. Không có hub (EditMode) thì không chờ: test gọi
        /// SendFlow.Finish thẳng.
        internal static void Watch(Task task, Action done)
        {
            if (instance) instance.StartCoroutine(Awaitables.Wait(task, (_, _) => done(), float.PositiveInfinity));
        }

        public static bool Execute(string line, out string message)
        {
            if (HubBuild.Disabled)
            {
                message = "Debug Hub đã tắt trong build này (DEBUG_HUB_DISABLE).";
                return false;
            }
            return DebugRegistry.Execute(line, out message);
        }

        public static bool Execute(string line)
        {
            var ok = Execute(line, out var message);
            if (!ok) UnityEngine.Debug.LogWarning(message);
            return ok;
        }

        /// Tên tham số lấy từ chính delegate nên chỗ đăng ký không phải gõ lại tên.
        private static DebugParameter Parameter(Delegate run, int index, Type type, string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                var parameters = run.Method.GetParameters();
                name = index < parameters.Length ? parameters[index].Name : type.Name;
            }
            return new DebugParameter(name, type);
        }

        #endregion
    }
}
