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
            Process(scene, HubBuild.Disabled);
        }

        /// Phần việc trên scene, tách khỏi <see cref="OnProcessScene"/> để test chạy được cả hai nhánh: `HubBuild.Disabled` là
        /// define lúc compile, Editor đang chạy chỉ có một nhánh. Trả số hub đã gỡ / đã xét.
        internal static int Process(Scene scene, bool disabled)
        {
            var count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var hub in root.GetComponentsInChildren<DebugHub>(true))
                {
                    if (!hub) continue;   // đã huỷ cùng một hub cha ở vòng trước
                    if (disabled) Object.DestroyImmediate(hub.gameObject);
                    else hub.MigrateLegacyPassword();
                    count++;
                }
            }
            return count;
        }
    }
}
