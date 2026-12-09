using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hlight.Debug.Hub.Editor
{
    /// Chạy trên bản copy của từng scene khi build (không đụng scene trong project):
    /// - `DEBUG_HUB_DISABLE` bật: gỡ object DebugHub — password hash, trang tự mở khoá, prefab của hub không vào build;
    /// - không bật: password chữ của bản cũ đổi thành hash trước khi ghi vào build; trang tự mở khoá mà host không ở mạng riêng
    ///   thì cảnh báo trong log build (lúc chạy trang đó bị bỏ qua — <see cref="AutoUnlock"/>); trang tick Ip Allowlisted
    ///   thì nhắc thử từ 4G.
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
                    else
                    {
                        hub.MigrateLegacyPassword();
                        WarnAutoUnlock(scene, hub.AutoUnlockSettings);
                    }
                    count++;
                }
            }
            return count;
        }

        /// Trang tự mở khoá không dùng được: log cảnh báo cho người build. Tên miền chờ phân giải tối đa 2 s; máy build không phân
        /// giải được (ngoài công ty) thì im — lúc chạy trong công ty có thể được.
        private static void WarnAutoUnlock(Scene scene, AutoUnlock settings)
        {
            if (settings == null) return;
            foreach (var page in settings.Pages)
            {
                if (!AutoUnlock.Usable(page)) continue;
                string problem;
                if (!AutoUnlock.TryHost(page.url, out var host, out var literal)) problem = "url không phải http(s):// tuyệt đối";
                else if (AutoUnlock.TrustsPublicHost(page))
                {
                    UnityEngine.Debug.Log($"[DebugHub] Scene {scene.name}: trang tự mở khoá {page.url} tick Ip Allowlisted — chỉ an toàn " +
                        "khi server chặn mọi IP ngoài công ty. Đã thử từ 4G (tắt Wi-Fi, không VPN) chưa?");
                    continue;
                }
                else if (literal != null) problem = AutoUnlock.ProblemOf(page, new[] { literal });
                else
                {
                    try
                    {
                        var lookup = System.Net.Dns.GetHostAddressesAsync(host);
                        problem = lookup.Wait(2000) && lookup.Result is { Length: > 0 } addresses ? AutoUnlock.ProblemOf(page, addresses) : null;
                    }
                    catch (System.Exception)
                    {
                        problem = null;
                    }
                }
                if (problem != null)
                    UnityEngine.Debug.LogWarning($"[DebugHub] Scene {scene.name}: trang tự mở khoá {page.url} sẽ bị bỏ qua — {problem}.");
            }
        }
    }
}
