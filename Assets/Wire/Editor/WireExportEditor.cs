// Editor/WireExportEditor.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // Reads the actual global registry rather than assuming that an enabled
    // component necessarily has a matching runtime export.
    [CustomEditor(typeof(WireExport))]
    [CanEditMultipleObjects]
    public sealed class WireExportEditor : UnityEditor.Editor
    {
        private SerializedProperty role;
        private SerializedProperty source;
        private SerializedProperty layer;

        private void OnEnable()
        {
            role = serializedObject.FindProperty("role");
            source = serializedObject.FindProperty("source");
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
                    "Assign a WireRole asset. Use the same asset on the " +
                    "WireLinks that need this component.",
                    MessageType.Warning);
            }

            EditorGUILayout.PropertyField(source);

            if (WireEditorGUI.HasMissingReference(source, targets))
            {
                EditorGUILayout.HelpBox(
                    "Assign the component that other GameObjects should receive. " +
                    "Automatic selection works only when exactly one other " +
                    "gameplay script is present on this GameObject.",
                    MessageType.Warning);
            }

            if (!source.hasMultipleDifferentValues &&
                source.objectReferenceValue is Component component &&
                component != null)
            {
                EditorGUILayout.LabelField(
                    "Source type",
                    component.GetType().Name,
                    EditorStyles.miniLabel);
            }

            EditorGUILayout.PropertyField(
                layer,
                WireEditorGUI.LayerLabel);

            if (serializedObject.ApplyModifiedProperties())
                WireEditorData.Invalidate();

            EditorGUILayout.Space(5);

            if (EditorApplication.isPlaying)
                DrawLiveInformation();

            WireEditorGUI.DrawPingRoleButton(role);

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
                    "Prefab edit mode: return to the scene to inspect " +
                    "the connections of a live instance.",
                    MessageType.Info);

                return;
            }

            if (targets.Length != 1)
            {
                EditorGUILayout.HelpBox(
                    "Select one export to inspect its live connection.",
                    MessageType.Info);

                return;
            }

            var export = target as WireExport;

            if (export == null)
                return;

            if (!export.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox(
                    "Not exporting (component disabled or inactive).",
                    MessageType.Info);

                return;
            }

            var selectedRole = role.objectReferenceValue as WireRole;
            var selectedSource = source.objectReferenceValue as Component;

            if (selectedRole == null || selectedSource == null)
            {
                EditorGUILayout.HelpBox(
                    "No valid export configuration. Assign a role and source, " +
                    "then disable and re-enable this export.",
                    MessageType.Warning);

                return;
            }

            bool found = WireEditorData.HasLiveExport(
                selectedRole,
                selectedSource,
                layer.intValue);

            if (found)
            {
                EditorGUILayout.HelpBox(
                    $"Exporting to {selectedRole.name} at layer {layer.intValue}.",
                    MessageType.Info);

                if (!WireEditorData.IsSourceActive(selectedSource))
                {
                    EditorGUILayout.HelpBox(
                        "The export exists, but its source is inactive. " +
                        "Enable the source component and its GameObject.",
                        MessageType.Warning);
                }
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "No matching export in the global registry. " +
                    "If you changed the role, source, or layer during play, " +
                    "disable and re-enable this export to apply the change. " +
                    "Also check the Console for duplicate export errors.",
                    MessageType.Warning);
            }

            // SerializedProperty edits intentionally do not call SetLayer
            // or invoke the runtime lifecycle behind the user's back.
            EditorGUILayout.LabelField(
                "Inspector changes during play may require re-enabling.",
                EditorStyles.wordWrappedMiniLabel);
        }
    }
}
