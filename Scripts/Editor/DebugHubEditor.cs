using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hlight.Debug.Hub.Editor
{
    /// Inspector của DebugHub: password gõ vào là lưu thành hash (<see cref="HubPassword"/>), không bao giờ hiện lại. Mở
    /// component có password chữ của bản cũ thì đổi sang hash ngay (lưu scene / prefab để giữ).
    [CustomEditor(typeof(DebugHub))]
    internal class DebugHubEditor : UnityEditor.Editor
    {
        private string typed = string.Empty;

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
            using (new EditorGUILayout.HorizontalScope())
            {
                typed = EditorGUILayout.PasswordField(new GUIContent("Password mới", "Gõ rồi bấm Đặt. Chỉ hash được lưu."), typed);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(typed)))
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
            if (HubBuild.Disabled)
                EditorGUILayout.HelpBox("DEBUG_HUB_DISABLE đang bật: build gỡ object này khỏi scene, Play không có hub.", MessageType.Info);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private static void MarkChanged(DebugHub hub)
        {
            EditorUtility.SetDirty(hub);
            if (PrefabUtility.IsPartOfPrefabInstance(hub)) PrefabUtility.RecordPrefabInstancePropertyModifications(hub);
            if (hub.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(hub.gameObject.scene);
        }
    }
}
