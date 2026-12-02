using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Hlight.Debug.Hub
{
    /// Phím mà hub nghe. Chữ số liền nhau (Digit1 … Digit9) để đọc Alt+N bằng phép cộng.
    internal enum HubKey
    {
        Backquote,
        F1,
        K,
        Slash,
        Escape,
        Enter,
        Space,
        Up,
        Down,
        Left,
        Right,
        Tab,
        P,
        Digit1,
        Digit2,
        Digit3,
        Digit4,
        Digit5,
        Digit6,
        Digit7,
        Digit8,
        Digit9,
    }

    /// Nguồn phím của HubKeyboard. Bản thật đọc bàn phím (<see cref="HubKeyReader"/>); test đưa phím vào bằng tay.
    internal interface IHubKeyReader
    {
        /// Có phím nào vừa nhấn frame này: không thì HubKeyboard khỏi hỏi từng phím.
        bool AnyPressed { get; }

        /// Vừa nhấn frame này.
        bool Pressed(HubKey key);

        /// Đang giữ (lặp ↑/↓/←/→ khi giữ).
        bool Held(HubKey key);

        bool Shift { get; }
        bool Control { get; }
        bool Alt { get; }

        /// Cmd trên máy Apple (Windows key nơi khác).
        bool Command { get; }

        /// Nút trái chuột / ngón tay vừa nhấn frame này. Nửa màn: bấm trong ngăn là làm việc với panel, ngoài ngăn là chơi game.
        bool PointerPressed { get; }

        /// Vị trí con trỏ / ngón tay, toạ độ màn hình (gốc dưới-trái); null khi không có thiết bị trỏ.
        Vector2? PointerPosition { get; }
    }

    /// Đọc bàn phím theo backend nhập đang bật, như KeyPressDebuggerAuthenticationTrigger: chỉ Input System thì hỏi Keyboard.current
    /// (UnityEngine.Input ném), còn lại hỏi Input cũ. Không có bàn phím thì mọi phím là chưa nhấn.
    internal sealed class HubKeyReader : IHubKeyReader
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        private static readonly Key[][] Keys =
        {
            new[] { Key.Backquote }, new[] { Key.F1 }, new[] { Key.K }, new[] { Key.Slash, Key.NumpadDivide },
            new[] { Key.Escape }, new[] { Key.Enter, Key.NumpadEnter }, new[] { Key.Space }, new[] { Key.UpArrow },
            new[] { Key.DownArrow }, new[] { Key.LeftArrow }, new[] { Key.RightArrow }, new[] { Key.Tab }, new[] { Key.P },
            new[] { Key.Digit1, Key.Numpad1 }, new[] { Key.Digit2, Key.Numpad2 }, new[] { Key.Digit3, Key.Numpad3 },
            new[] { Key.Digit4, Key.Numpad4 }, new[] { Key.Digit5, Key.Numpad5 }, new[] { Key.Digit6, Key.Numpad6 },
            new[] { Key.Digit7, Key.Numpad7 }, new[] { Key.Digit8, Key.Numpad8 }, new[] { Key.Digit9, Key.Numpad9 },
        };

        public bool AnyPressed
        {
            get
            {
                var keyboard = Keyboard.current;
                return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
            }
        }

        public bool Pressed(HubKey key)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            foreach (var code in Keys[(int)key])
            {
                if (keyboard[code].wasPressedThisFrame) return true;
            }
            return false;
        }

        public bool Held(HubKey key)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            foreach (var code in Keys[(int)key])
            {
                if (keyboard[code].isPressed) return true;
            }
            return false;
        }

        public bool Shift => Keyboard.current is { } keyboard && keyboard.shiftKey.isPressed;
        public bool Control => Keyboard.current is { } keyboard && keyboard.ctrlKey.isPressed;
        public bool Alt => Keyboard.current is { } keyboard && keyboard.altKey.isPressed;
        public bool Command => Keyboard.current is { } keyboard && (keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed);
        public bool PointerPressed => Pointer.current is { } pointer && pointer.press.wasPressedThisFrame;
        public Vector2? PointerPosition => Pointer.current is { } pointer ? pointer.position.ReadValue() : null;
#else
        private static readonly KeyCode[][] Codes =
        {
            new[] { KeyCode.BackQuote }, new[] { KeyCode.F1 }, new[] { KeyCode.K }, new[] { KeyCode.Slash, KeyCode.KeypadDivide },
            new[] { KeyCode.Escape }, new[] { KeyCode.Return, KeyCode.KeypadEnter }, new[] { KeyCode.Space },
            new[] { KeyCode.UpArrow }, new[] { KeyCode.DownArrow }, new[] { KeyCode.LeftArrow }, new[] { KeyCode.RightArrow },
            new[] { KeyCode.Tab }, new[] { KeyCode.P },
            new[] { KeyCode.Alpha1, KeyCode.Keypad1 }, new[] { KeyCode.Alpha2, KeyCode.Keypad2 }, new[] { KeyCode.Alpha3, KeyCode.Keypad3 },
            new[] { KeyCode.Alpha4, KeyCode.Keypad4 }, new[] { KeyCode.Alpha5, KeyCode.Keypad5 }, new[] { KeyCode.Alpha6, KeyCode.Keypad6 },
            new[] { KeyCode.Alpha7, KeyCode.Keypad7 }, new[] { KeyCode.Alpha8, KeyCode.Keypad8 }, new[] { KeyCode.Alpha9, KeyCode.Keypad9 },
        };

        public bool AnyPressed => Input.anyKeyDown;

        public bool Pressed(HubKey key)
        {
            foreach (var code in Codes[(int)key])
            {
                if (Input.GetKeyDown(code)) return true;
            }
            return false;
        }

        public bool Held(HubKey key)
        {
            foreach (var code in Codes[(int)key])
            {
                if (Input.GetKey(code)) return true;
            }
            return false;
        }

        public bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        public bool Control => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        public bool Alt => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
        public bool Command => Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        public bool PointerPressed => Input.GetMouseButtonDown(0);
        public Vector2? PointerPosition => Input.mousePosition;
#endif
    }

    /// Bàn phím của hub (README › Bàn phím). Chỉ có sau khi máy mở khoá: DebugHub tạo lúc đó và gọi <see cref="Tick"/> mỗi frame
    /// từ Update của nó (thứ tự −100: trước EventSystem và PanelEventHandler — nhả nút của hub đang giữ focus kịp, Enter không bấm hộ
    /// nút đó). Máy chưa mở khoá không có object này, không đọc phím nào.
    ///
    /// Phím toàn cục (`` ` ``/F1, Ctrl/Cmd+K, `/`, Alt+1–9, Esc) và phím dòng (↑/↓, Enter/Space, ←/→, P, Alt+↑/↓) đọc ở đây, qua
    /// <see cref="IHubKeyReader"/>. Ô nhập của hub (ô gõ của bảng lệnh, ô số, ô đối số, ô giá trị, ô tìm) là TextField của UI Toolkit:
    /// lúc giữ focus nó nhận KeyDownEvent và tự đọc phím của nó (CommandPalette, DebugHubPanel.Keys) — ở đây bỏ qua, không thì một phím
    /// chạy hai lần. Ô đã xử lý phím trong frame này (UI Toolkit chạy trước, ô vừa rời focus) thì cũng bỏ qua cả frame
    /// (<see cref="DebugHubPanel.KeyTakenThisFrame"/>), thay cho MarkKeySubmit của bản uGUI.
    ///
    /// Đang gõ ở ô nhập của game (uGUI InputField, TMP_InputField, ô chữ UI Toolkit trong UIDocument của game) thì bỏ qua mọi phím.
    /// Nửa màn: phím dòng chỉ ăn khi bàn phím thuộc panel (<see cref="DebugHubPanel.Engaged"/>), không thì để cho game.
    internal sealed class HubKeyboard
    {
        /// Giữ ↑/↓/←/→ chừng này giây thì bắt đầu lặp, mỗi lần cách <see cref="REPEAT_INTERVAL"/>.
        internal const float REPEAT_DELAY = 0.38f;
        internal const float REPEAT_INTERVAL = 0.065f;

        private readonly DebugHubPanel panel;
        private HubKey? repeating;
        private float repeatAt;

        internal IHubKeyReader Keys { get; set; }

        /// Máy đã mở khoá. Chưa thì không nghe phím nào (DebugHub gắn; test chỉnh).
        internal Func<bool> Unlocked { get; set; } = () => true;

        /// Alt+N: chạy ghim thứ N (0 = ghim 1) như bấm chip của dock.
        internal Func<int, bool> RunPin { get; set; } = DebugHub.RunPin;

        /// ` / F1. Mặc định: panel mở thì đóng, đóng thì hiện hub (nếu đang ẩn) rồi mở.
        internal Action TogglePanel { get; set; }

        /// Đang gõ ở một ô nhập (của game, hoặc ô của hub — ô tự đọc phím của nó). Mặc định hỏi <see cref="FocusedInputField"/>; test
        /// đưa vào.
        internal Func<bool> Typing { get; set; }

        /// Ô gõ của bảng lệnh đang giữ focus (nó tự đọc Esc, Enter, Tab, ↑↓). Mặc định hỏi bảng lệnh; test đưa vào.
        internal Func<bool> PaletteTyping { get; set; }

        /// Điểm màn hình nằm trong ngăn của panel (window + tay nắm). Mặc định hỏi panel; test đưa vào.
        internal Func<Vector2?, bool> OverWindow { get; set; }

        internal HubKeyboard(DebugHubPanel panel, IHubKeyReader keys = null)
        {
            this.panel = panel;
            Keys = keys ?? new HubKeyReader();
            OverWindow = panel.OverWindow;
            Typing = () => FocusedInputField(panel) != null;
            PaletteTyping = () => panel.PaletteOpen && panel.PaletteBox.InputFocused;
            TogglePanel = () =>
            {
                if (panel.IsOpen)
                {
                    panel.Close();
                    return;
                }
                panel.Revealing?.Invoke();
                panel.Show(CommandsPage.Root());
            };
        }

        #region Ô nhập đang gõ

        /// Ô nhập đang gõ: ô chữ của hub đang giữ focus (TextField), không thì ô của game — TMP_InputField / InputField của uGUI đang
        /// focus theo EventSystem, hoặc UIDocument của game có ô chữ sửa được đang giữ focus (trả về chính UIDocument). null khi không có.
        /// Chỉ hỏi lúc có phím vừa nhấn (Tick đã lọc), nên quét UIDocument mỗi lần là rẻ.
        internal static object FocusedInputField(DebugHubPanel panel)
        {
            var hub = panel ? panel.FocusedTextInput() : null;
            if (hub != null) return hub;

            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (selected)
            {
                if (selected.TryGetComponent<TMP_InputField>(out var tmp) && tmp.isFocused) return tmp;
                if (selected.TryGetComponent<InputField>(out var legacy) && legacy.isFocused) return legacy;
            }
            return FocusedToolkitField(panel ? panel.Document : null);
        }

        /// UIDocument của game có ô chữ sửa được (TextField, IntegerField…) đang giữ focus; null khi không có. Panel của hub bỏ qua (đã
        /// hỏi ở trên). UIDocument dùng chung PanelSettings thì chung một panel: hỏi panel nào cũng như nhau.
        private static Component FocusedToolkitField(HubDocument hub)
        {
            var hubPanel = hub ? hub.Root?.panel : null;
            foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (!document || !document.isActiveAndEnabled) continue;
                var panel = document.rootVisualElement?.panel;
                if (panel == null || panel == hubPanel) continue;
                if (Editable(panel.focusController?.focusedElement as VisualElement)) return document;
            }
            return null;
        }

        /// Element có focus là (hoặc nằm trong) một ô chữ sửa được. Focus có thể nằm ở chính ô (TextField, IntegerField… — mang class
        /// gốc unity-base-text-field) hoặc ở phần chữ bên trong nó; phần chữ (TextElement) giữ cờ chỉ đọc của ô.
        private static bool Editable(VisualElement focused)
        {
            for (var element = focused; element != null; element = element.parent)
            {
                if (element is ITextEdition edition) return !edition.isReadOnly;
                if (!element.ClassListContains(TextInputBaseField<string>.ussClassName)) continue;
                return element.Q<TextElement>() is ITextEdition inner && !inner.isReadOnly;
            }
            return false;
        }

        #endregion

        /// Một frame. Không phím nào vừa nhấn (và không giữ mũi tên) thì chỉ là hai lần hỏi rẻ.
        internal void Tick(float now)
        {
            if (!Unlocked()) return;
            var keys = Keys;
            // Nửa màn: bấm / chạm quyết định bàn phím thuộc ai — trong ngăn (window, tay nắm) là panel, ngoài (vào game) là game. Bảng
            // lệnh mở thì cú bấm thuộc bảng lệnh, không tính.
            if (panel.IsOpen && panel.SheetHalf && !panel.PaletteOpen && keys.PointerPressed)
            {
                if (OverWindow(keys.PointerPosition)) panel.Engage();
                else panel.Disengage();
            }
            if (repeating.HasValue && !keys.Held(repeating.Value)) repeating = null;
            if (!keys.AnyPressed && !repeating.HasValue) return;
            // Ô của hub vừa tự xử lý phím của frame này (KeyDownEvent tới trước, ô có thể đã rời focus): đọc lại là chạy hai lần.
            if (panel.KeyTakenThisFrame) return;

            var command = keys.Control || keys.Command;
            var alt = keys.Alt;
            var shift = keys.Shift;

            // Bảng lệnh mở: nó giữ bàn phím (chữ đi vào ô của nó).
            if (panel.PaletteOpen)
            {
                Palette(panel.PaletteBox, now, command, shift);
                // Chạy / mở trang bằng Enter của bảng lệnh: người dùng đang ở bàn phím.
                if (!panel.PaletteOpen && panel.IsOpen && keys.Pressed(HubKey.Enter)) panel.Engage();
                return;
            }

            // Ô nhập đang gõ — của game: hub không đụng phím nào; của hub: ô tự đọc Esc, Enter, mũi tên (DebugHubPanel.Keys).
            if (Typing()) return;

            if (command && keys.Pressed(HubKey.K))
            {
                panel.Engage();
                panel.OpenPalette('k');
                return;
            }
            if (!command && !alt && keys.Pressed(HubKey.Slash))
            {
                panel.Engage();
                panel.OpenPalette('/');
                return;
            }
            if (!command && !alt && (keys.Pressed(HubKey.Backquote) || keys.Pressed(HubKey.F1)))
            {
                TogglePanel?.Invoke();
                panel.Engage();
                return;
            }
            if (alt && !command)
            {
                for (var key = HubKey.Digit1; key <= HubKey.Digit9; key++)
                {
                    if (!keys.Pressed(key)) continue;
                    RunPin?.Invoke(key - HubKey.Digit1);
                    return;
                }
            }
            if (keys.Pressed(HubKey.Escape))
            {
                if (panel.IsOpen) panel.Back();
                return;
            }
            if (!panel.IsOpen || command) return;
            if (!panel.RowKeysActive)
            {
                // Nửa màn, bàn phím đang của game: chỉ ↑/↓ lúc con trỏ nằm trên ngăn là cố ý dùng panel.
                if (!(keys.Pressed(HubKey.Up) || keys.Pressed(HubKey.Down)) || !OverWindow(keys.PointerPosition)) return;
                panel.Engage();
            }
            Rows(now, alt, shift);
        }

        /// Phím trên các dòng của panel đang mở.
        private void Rows(float now, bool alt, bool shift)
        {
            var keys = Keys;
            var up = Repeat(HubKey.Up, now);
            if (up || Repeat(HubKey.Down, now))
            {
                panel.ReleaseButtonSelection();
                var delta = up ? -1 : 1;
                if (!alt || !panel.MoveFocusedPin(delta)) panel.MoveFocus(delta);
                return;
            }
            if (alt) return;
            if (keys.Pressed(HubKey.Enter) || keys.Pressed(HubKey.Space))
            {
                panel.ReleaseButtonSelection();
                panel.ActivateFocused();
                return;
            }
            var left = Repeat(HubKey.Left, now);
            if (left || Repeat(HubKey.Right, now))
            {
                panel.ReleaseButtonSelection();
                panel.StepFocused(left ? -1 : 1, shift);
                return;
            }
            if (keys.Pressed(HubKey.P)) panel.PinFocused();
        }

        /// Phím khi bảng lệnh mở. Ô gõ của nó đang giữ focus thì Esc, Enter, Tab, ↑↓ là việc của ô (CommandPalette.OnKeyDown); ở đây
        /// chỉ còn Ctrl/Cmd+K (đóng). Ô không giữ focus (chạm ra chỗ khác của hộp ở Thoáng) thì đọc hết ở đây.
        private void Palette(CommandPalette palette, float now, bool command, bool shift)
        {
            var keys = Keys;
            if (command && keys.Pressed(HubKey.K))
            {
                palette.Close();
                return;
            }
            if (PaletteTyping()) return;
            if (keys.Pressed(HubKey.Escape))
            {
                palette.Close();
                return;
            }
            panel.ReleaseButtonSelection();
            if (Repeat(HubKey.Up, now))
            {
                palette.Move(-1);
                return;
            }
            if (Repeat(HubKey.Down, now))
            {
                palette.Move(1);
                return;
            }
            if (keys.Pressed(HubKey.Enter))
            {
                palette.Submit(shift);
                return;
            }
            if (keys.Pressed(HubKey.Tab)) palette.Complete();
        }

        /// Vừa nhấn, hoặc đang giữ đủ lâu tới nhịp lặp kế.
        private bool Repeat(HubKey key, float now)
        {
            if (Keys.Pressed(key))
            {
                repeating = key;
                repeatAt = now + REPEAT_DELAY;
                return true;
            }
            if (repeating != key || now < repeatAt) return false;
            repeatAt = now + REPEAT_INTERVAL;
            return true;
        }
    }
}
