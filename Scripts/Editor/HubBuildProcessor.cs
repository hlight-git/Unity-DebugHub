using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hlight.Debug.Hub.Editor
{
    /// Chạy trên bản copy của từng scene khi build (không đụng scene trong project):
    /// - `DEBUG_HUB_DISABLE` bật: gỡ object DebugHub — password hash, trang tự mở khoá, prefab của hub không vào build;
    /// - không bật: password chữ của bản cũ đổi thành hash trước khi ghi vào build.
    internal class HubBuildProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // report null = vào Play trong Editor, không phải build.
            if (report == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var hub in root.GetComponentsInChildren<DebugHub>(true))
                {
                    if (!hub) continue;   // đã huỷ cùng một hub cha ở vòng trước
                    if (HubBuild.Disabled) Object.DestroyImmediate(hub.gameObject);
                    else hub.MigrateLegacyPassword();
                }
            }
        }
    }
}
