using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hlight.Debug.Hub.Editor
{
    /// Inspector của DebugHub: password gõ vào là lưu thành hash (<see cref="HubPassword"/>), không bao giờ hiện lại. Mở
    /// component có password chữ của bản cũ thì đổi sang hash ngay (lưu scene / prefab để giữ). Soát cấu hình tự mở khoá: trang
    /// mà host không ở mạng riêng bị bỏ qua lúc chạy (<see cref="AutoUnlock"/>) — nói ngay ở đây thay vì để người ta tưởng nó chạy;
    /// trang tick "Ip Allowlisted" thì luôn nhắc thử từ 4G.
    [CustomEditor(typeof(DebugHub))]
    internal class DebugHubEditor : UnityEditor.Editor
    {
        private string typed = string.Empty;

        /// Lượt phân giải tên theo host, chung cho mọi Inspector trong phiên Editor: OnInspectorGUI chạy mỗi lần vẽ, không phân giải
        /// lại mỗi lần, cũng không chặn UI chờ DNS.
        private static readonly Dictionary<string, Task<IPAddress[]>> lookups = new();

        private void OnEnable()
        {
            var hub = (DebugHub)target;
            if (!hub) return;
            Undo.RecordObject(hub, "Đổi password Debug Hub sang hash");
            if (hub.MigrateLegacyPassword()) MarkChanged(hub);
        }

        public override void OnInspectorGUI()
        {
            var hub = (DebugHub)target;
            EditorGUILayout.LabelField("Password", hub.HasPassword ? "Đã đặt (lưu dạng hash)" : "Chưa đặt: hub không mở được");
            var weakness = HubPassword.Weakness(typed);
            using (new EditorGUILayout.HorizontalScope())
            {
                typed = EditorGUILayout.PasswordField(new GUIContent("Password mới",
                    $"Gõ rồi bấm Đặt. Chỉ hash được lưu. Ít nhất {HubPassword.MIN_LENGTH} ký tự."), typed);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(typed) || weakness != null))
                {
                    if (GUILayout.Button("Đặt", GUILayout.Width(48)))
                    {
                        Undo.RecordObject(hub, "Đặt password Debug Hub");
                        hub.SetPassword(typed);
                        MarkChanged(hub);
                        typed = string.Empty;
                        GUI.FocusControl(null);
                    }
                }
            }
            if (weakness != null) EditorGUILayout.HelpBox(weakness + " Hash nằm trong build: password ngắn dò offline được.", MessageType.Warning);
            if (HubBuild.Disabled)
                EditorGUILayout.HelpBox("DEBUG_HUB_DISABLE đang bật: build gỡ object này khỏi scene, Play không có hub.", MessageType.Info);
            else DrawAutoUnlockProblems(hub.AutoUnlockSettings);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private void DrawAutoUnlockProblems(AutoUnlock settings)
        {
            if (settings == null) return;
            var problems = new StringBuilder();
            var trusted = new StringBuilder();
            var waiting = false;
            foreach (var page in settings.Pages)
            {
                if (!AutoUnlock.Usable(page)) continue;
                if (AutoUnlock.TrustsPublicHost(page))
                {
                    trusted.Append("• ").Append(page.url).Append('\n');
                    continue;
                }
                var problem = ProblemOf(page, out var pending);
                waiting |= pending;
                if (problem != null) problems.Append("• ").Append(page.url).Append(": ").Append(problem).Append('\n');
            }
            if (problems.Length > 0)
            {
                EditorGUILayout.HelpBox("Tự mở khoá sẽ bỏ qua:\n" + problems.ToString().TrimEnd() +
                    "\nDùng trang chỉ có trong mạng công ty (IP 10.x / 172.16–31.x / 192.168.x).", MessageType.Error);
            }
            if (trusted.Length > 0)
            {
                EditorGUILayout.HelpBox("Trang ở server công khai, tin là đã chặn IP ngoài (Ip Allowlisted):\n" + trusted.ToString().TrimEnd() +
                    "\nPackage không kiểm được điều này. Thử trước mỗi lần phát hành: điện thoại tắt Wi-Fi, dùng 4G, không VPN, mở " +
                    "url — mở được là mọi máy người chơi đều tự mở khoá hub.", MessageType.Warning);
            }
            // Còn tên miền đang phân giải: vẽ lại khi có kết quả.
            if (waiting) Repaint();
        }

        /// Vấn đề của một trang theo Editor (máy đang ở mạng nào thì phân giải theo mạng đó); null khi ổn hoặc chưa biết.
        /// Tên miền không phân giải được ở máy này (ngoài công ty, DNS nội bộ) thì im: lúc chạy máy trong công ty có thể phân giải được.
        internal static string ProblemOf(AutoUnlock.Page page, out bool pending)
        {
            pending = false;
            if (!AutoUnlock.TryHost(page.url, out var host, out var literal)) return "url không phải http(s):// tuyệt đối";
            if (AutoUnlock.TrustsPublicHost(page)) return null;
            if (literal != null) return AutoUnlock.ProblemOf(page, new[] { literal });
            if (!lookups.TryGetValue(host, out var lookup))
            {
                try { lookup = Dns.GetHostAddressesAsync(host); }
                catch { return null; }
                lookups[host] = lookup;
            }
            if (!lookup.IsCompleted)
            {
                pending = true;
                return null;
            }
            if (lookup.IsFaulted || lookup.IsCanceled)
            {
                _ = lookup.Exception;
                return null;
            }
            var result = lookup.Result;
            return result == null || result.Length == 0 ? null : AutoUnlock.ProblemOf(page, result);
        }

        private static void MarkChanged(DebugHub hub)
        {
            EditorUtility.SetDirty(hub);
            if (PrefabUtility.IsPartOfPrefabInstance(hub)) PrefabUtility.RecordPrefabInstancePropertyModifications(hub);
            if (hub.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(hub.gameObject.scene);
        }
    }
}
