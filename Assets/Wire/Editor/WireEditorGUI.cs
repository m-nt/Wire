// Editor/WireEditorGUI.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // Shared labels, colors, and Inspector utilities.
    // Colors describe candidates, not the result of a typed gameplay request.
    internal static class WireEditorGUI
    {
        internal static readonly GUIContent LayerLabel =
            new GUIContent(
                "Layer",
                "0 = sees any export (global). " +
                "N > 0 = sees only exports at layer N or 0.");

        internal static readonly Color ReadyColor =
            new Color(0.25f, 0.86f, 0.44f, 1f);

        internal static readonly Color MultipleColor =
            new Color(1f, 0.77f, 0.18f, 1f);

        internal static readonly Color MissingColor =
            new Color(1f, 0.32f, 0.28f, 1f);

        internal static readonly Color InactiveColor =
            new Color(0.62f, 0.62f, 0.62f, 1f);

        internal static readonly Color ExportColor =
            new Color(0.32f, 0.75f, 1f, 1f);

        internal static Color LinkColor(
            WireEditorData.Member link)
        {
            return ConditionColor(
                WireEditorData.GetCondition(link));
        }

        internal static Color ConditionColor(
            WireEditorData.Condition condition)
        {
            switch (condition)
            {
                case WireEditorData.Condition.OneActive:
                    return ReadyColor;

                case WireEditorData.Condition.MultipleActive:
                    return MultipleColor;

                case WireEditorData.Condition.NoActive:
                    return MissingColor;

                default:
                    return InactiveColor;
            }
        }

        internal static void DrawPingRoleButton(
            SerializedProperty role)
        {
            bool available =
                !role.hasMultipleDifferentValues &&
                role.objectReferenceValue != null;

            using (new EditorGUI.DisabledScope(!available))
            {
                if (GUILayout.Button("Ping Role Asset"))
                {
                    EditorGUIUtility.PingObject(
                        role.objectReferenceValue);
                }
            }
        }

        // Mixed selections must not be mistaken for a missing reference.
        // Inspect individual serialized values only when the selection differs.
        internal static bool HasMissingReference(
            SerializedProperty property,
            Object[] targets)
        {
            if (!property.hasMultipleDifferentValues)
                return property.objectReferenceValue == null;

            for (int i = 0; i < targets.Length; ++i)
            {
                if (targets[i] == null)
                    continue;

                using (var serialized = new SerializedObject(targets[i]))
                {
                    var individual = serialized.FindProperty(
                        property.propertyPath);

                    if (individual != null &&
                        individual.objectReferenceValue == null)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal static void Ping(Object target)
        {
            if (target == null)
                return;

            if (target is Component component)
                EditorGUIUtility.PingObject(component.gameObject);
            else
                EditorGUIUtility.PingObject(target);
        }
    }
}
