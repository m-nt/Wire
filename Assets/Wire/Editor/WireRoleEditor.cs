// Editor/WireRoleEditor.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // Role assets contain identity only. Connections are found by inspecting
    // the loaded scenes, never by storing scene references inside the asset.
    [CustomEditor(typeof(WireRole))]
    public sealed class WireRoleEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var role = target as WireRole;

            if (role == null)
                return;

            EditorGUILayout.LabelField(
                role.name,
                EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "Assign this same asset to exports and links that belong " +
                "together. Layer 0 is global. Positive layers isolate contexts.",
                MessageType.Info);

            EditorGUILayout.Space(4);

            if (WireEditorData.InPrefabStage)
            {
                EditorGUILayout.HelpBox(
                    "Prefab edit mode: searches are limited to this prefab.",
                    MessageType.Info);
            }

            if (GUILayout.Button("Find all links"))
                WireEditorData.FindByRole(role, true);

            if (GUILayout.Button("Find all exports"))
                WireEditorData.FindByRole(role, false);

            if (GUILayout.Button("Open in Wire Monitor"))
                WireMonitorWindow.OpenForRole(role);

            EditorGUILayout.Space(5);

            string path = AssetDatabase.GetAssetPath(role);

            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(path)))
            {
                if (GUILayout.Button("Copy Asset Path"))
                    EditorGUIUtility.systemCopyBuffer = path;
            }

            if (!string.IsNullOrEmpty(path))
            {
                EditorGUILayout.SelectableLabel(
                    path,
                    EditorStyles.wordWrappedMiniLabel,
                    GUILayout.Height(34));
            }
        }
    }
}
