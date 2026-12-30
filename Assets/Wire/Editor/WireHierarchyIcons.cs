// Editor/WireHierarchyIcons.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // Hierarchy badges use Unity's built-in component icons.
    //
    // L = WireLink.
    // E = WireExport.
    //
    // Objects with both components display two badges side by side.
    // Multiple links on one object share a badge showing the most urgent
    // candidate condition. Select the object for individual details.
    //
    // No component searches or registry scans run inside the hierarchy
    // drawing callback. The shared editor snapshot supplies the badges.
    [InitializeOnLoad]
    internal static class WireHierarchyIcons
    {
        private static Texture linkIcon;
        private static Texture exportIcon;

        private static GUIStyle badgeStyle;

        private static readonly GUIContent LinkTooltip =
            new GUIContent(
                "",
                "WireLink — requests a reference from another GameObject.");

        private static readonly GUIContent ExportTooltip =
            new GUIContent(
                "",
                "WireExport — provides a component to other GameObjects.");

        static WireHierarchyIcons()
        {
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI -= DrawItem;
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += DrawItem;


            WireEditorData.Changed -= Repaint;
            WireEditorData.Changed += Repaint;
        }

        private static void Repaint()
        {
            EditorApplication.RepaintHierarchyWindow();
        }

        private static void EnsureResources()
        {
            if (linkIcon == null)
            {
                linkIcon = EditorGUIUtility.ObjectContent(
                    null,
                    typeof(WireLink)).image;
            }

            if (exportIcon == null)
            {
                exportIcon = EditorGUIUtility.ObjectContent(
                    null,
                    typeof(WireExport)).image;
            }

            if (badgeStyle == null)
            {
                badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(0, 0, 0, 0),
                    fontSize = 9
                };
            }
        }

        private static void DrawItem(
            EntityId instanceId,
            Rect selectionRect)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            if (!WireEditorData.Badges.TryGetValue(
                instanceId,
                out var badge))
            {
                return;
            }

            EnsureResources();

            float right = selectionRect.xMax - 3f;

            if (badge.HasExport)
            {
                Color tint = WireEditorData.Live
                    ? badge.ExportActive
                        ? WireEditorGUI.ExportColor
                        : WireEditorGUI.InactiveColor
                    : WireEditorGUI.InactiveColor;

                DrawBadge(
                    right - 25f,
                    selectionRect,
                    exportIcon,
                    "E",
                    tint,
                    ExportTooltip);

                right -= 27f;
            }

            if (badge.HasLink)
            {
                Color tint = WireEditorData.Live
                    ? WireEditorGUI.ConditionColor(badge.LinkCondition)
                    : WireEditorGUI.InactiveColor;

                DrawBadge(
                    right - 25f,
                    selectionRect,
                    linkIcon,
                    "L",
                    tint,
                    LinkTooltip);
            }
        }

        private static void DrawBadge(
            float x,
            Rect row,
            Texture icon,
            string letter,
            Color color,
            GUIContent tooltip)
        {
            Rect iconRect = new Rect(
                x,
                row.y + (row.height - 14f) * 0.5f,
                14f,
                14f);

            Rect textRect = new Rect(
                x + 14f,
                row.y,
                10f,
                row.height);

            Color previous = GUI.color;

            try
            {
                GUI.color = color;

                if (icon != null)
                {
                    GUI.DrawTexture(
                        iconRect,
                        icon,
                        ScaleMode.ScaleToFit,
                        true);
                }
                else
                {
                    EditorGUI.DrawRect(
                        new Rect(
                            iconRect.x + 3f,
                            iconRect.y + 3f,
                            8f,
                            8f),
                        color);
                }
            }
            finally
            {
                GUI.color = previous;
            }

            badgeStyle.normal.textColor = color;

            GUI.Label(textRect, letter, badgeStyle);

            GUI.Label(
                new Rect(x, row.y, 25f, row.height),
                tooltip,
                GUIStyle.none);
        }
    }
}
