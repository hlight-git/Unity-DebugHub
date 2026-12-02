using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Hlight.Debug.Hub.Editor
{
    /// Cho hub biết Game view / Device Simulator đang chiếu khung game lên màn PC rộng bao nhiêu pixel thật, để
    /// <see cref="HubScale"/> giữ chữ đọc được khi khung bị thu nhỏ. Trong Editor, `Screen.currentResolution` và `Screen.dpi`
    /// là của khung game (Simulator báo luôn số của máy giả), không nói gì về màn PC.
    ///
    /// Ước lượng: khung game vừa khít vùng vẽ của cửa sổ (Game view mặc định thu nhỏ cho vừa; Simulator "Fit to screen"). Người
    /// dùng phóng to Game view (có thanh cuộn) thì chữ to hơn cần một chút — A−/A+ trong `⋯` bù.
    [InitializeOnLoad]
    internal static class GameViewDisplay
    {
        /// Thanh công cụ trên cùng của Game view / Simulator, point.
        private const float TOOLBAR_POINTS = 21f;

        /// Simulator vẽ cả viền máy quanh màn hình: phần màn hình chiếm chừng này của vùng vẽ.
        private const float SIMULATOR_SCREEN_SHARE = 0.9f;

        /// Mỗi chừng này giây mới tìm lại cửa sổ chiếu game (người dùng có thể mở/đóng/đổi tab Game ↔ Simulator).
        private const double LOOKUP_SECONDS = 2.0;

        private static readonly MethodInfo MainPlayModeView = typeof(EditorWindow).Assembly
            .GetType("UnityEditor.PlayModeView")
            ?.GetMethod("GetMainPlayModeView", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private static EditorWindow view;
        private static double nextLookup;

        static GameViewDisplay() => HubScale.EditorViewPixels = ViewPixels;

        private static Vector2 ViewPixels()
        {
            if (!view || EditorApplication.timeSinceStartup >= nextLookup)
            {
                nextLookup = EditorApplication.timeSinceStartup + LOOKUP_SECONDS;
                view = Find();
            }
            if (!view) return Vector2.zero;

            var rect = view.position;
            var points = new Vector2(rect.width, Mathf.Max(0f, rect.height - TOOLBAR_POINTS));
            if (view.GetType().Name == "SimulatorWindow") points *= SIMULATOR_SCREEN_SHARE;
            return points * EditorGUIUtility.pixelsPerPoint;
        }

        /// Cửa sổ đang vẽ game: PlayModeView chính (Game view hoặc Simulator), không có API công khai nên hỏi qua reflection; bản Unity
        /// đổi tên thì lùi về tìm theo tên kiểu.
        private static EditorWindow Find()
        {
            try
            {
                if (MainPlayModeView?.Invoke(null, null) is EditorWindow main) return main;
            }
            catch (Exception)
            {
                // Chữ ký đổi theo bản Unity: lùi về cách dưới.
            }
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                var name = window.GetType().Name;
                if (name == "GameView" || name == "SimulatorWindow") return window;
            }
            return null;
        }
    }
}
