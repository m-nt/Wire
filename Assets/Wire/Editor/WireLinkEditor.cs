// Editor/WireLinkEditor.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // The inspector reports role-and-layer candidates rather than a definitive
    // resolution state. Only the consumer knows the requested type and ID.
    [CustomEditor(typeof(WireLink))]
    [CanEditMultipleObjects]
    public sealed class WireLinkEditor : UnityEditor.Editor
    {
        private SerializedProperty role;
        private SerializedProperty layer;

        private void OnEnable()
        {
            role = serializedObject.FindProperty("role");
            layer = serializedObject.FindProperty("layer");

            WireEditorData.Changed += Repaint;
        }

        private void OnDisable()
        {
            WireEditorData.Changed -= Repaint;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(role);

            if (WireEditorGUI.HasMissingReference(role, targets))
            {
                EditorGUILayout.HelpBox(
                    "Assign a WireRole asset. A link with no role never resolves.",
                    MessageType.Warning);
            }

            EditorGUILayout.PropertyField(
                layer,
                WireEditorGUI.LayerLabel);

            if (serializedObject.ApplyModifiedProperties())
                WireEditorData.Invalidate();

            EditorGUILayout.Space(5);

            if (EditorApplication.isPlaying)
                DrawLiveInformation();

            using (new EditorGUILayout.HorizontalScope())
            {
                WireEditorGUI.DrawPingRoleButton(role);

                using (new EditorGUI.DisabledScope(
                    !role.hasMultipleDifferentValues &&
                    role.objectReferenceValue == null))
                {
                    if (GUILayout.Button("Find Exports"))
                        WireEditorData.FindMatchingExports(targets);
                }
            }

            if (GUILayout.Button("Open Wire Monitor"))
            {
                var selectedRole = role.hasMultipleDifferentValues
                    ? null
                    : role.objectReferenceValue as WireRole;

                WireMonitorWindow.OpenForRole(selectedRole);
            }
        }

        private void DrawLiveInformation()
        {
            if (WireEditorData.InPrefabStage)
            {
                EditorGUILayout.HelpBox(
                    "Prefab edit mode: live connections belong to scene instances. " +
                    "Return to the scene to inspect them.",
                    MessageType.Info);

                return;
            }

            if (role.hasMultipleDifferentValues ||
                layer.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox(
                    "The selected links use different roles or layers. " +
                    "Select one link to inspect its candidates.",
                    MessageType.Info);

                return;
            }

            var selectedRole = role.objectReferenceValue as WireRole;

            if (selectedRole == null)
                return;

            WireEditorData.CountLiveCandidates(
                selectedRole,
                layer.intValue,
                out int total,
                out int active);

            EditorGUILayout.HelpBox(
                $"{total} exports match this role and layer " +
                $"({active} active in hierarchy).\n" +
                "Counts do not filter by requested type or ID. " +
                "The source component must also be enabled.",
                MessageType.Info);

            if (targets.Length == 1 &&
                target is WireLink link &&
                !link.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox(
                    "This link is inactive. Enable the link and its GameObject " +
                    "before requesting a reference.",
                    MessageType.Warning);
            }

            if (total == 0)
            {
                EditorGUILayout.HelpBox(
                    "No matching exports. Check the Role asset, layer, " +
                    "and whether the provider has been enabled or spawned.",
                    MessageType.Warning);
            }
            else if (active == 0)
            {
                EditorGUILayout.HelpBox(
                    "Matching exports exist, but their sources are inactive. " +
                    "Enable the source components and their GameObjects.",
                    MessageType.Warning);
            }
            else if (total > 1)
            {
                EditorGUILayout.HelpBox(
                    "Several exports match this role and layer. " +
                    "A single-target request must match exactly one provider " +
                    "after type and ID filtering. Inactive matches also count.",
                    MessageType.Info);
            }
        }
    }
}
