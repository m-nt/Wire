// Editor/WireSceneViewOverlay.cs
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // Scene lines visualize possible connections, not confirmed gameplay reads.
    //
    // Green: one active candidate.
    // Yellow: multiple active candidates.
    // Red: no active candidate.
    // Gray: inactive link or missing role.
    //
    // A short marker is drawn when no export endpoint exists.
    // The type and optional ID requested by gameplay are not available here.
    [InitializeOnLoad]
    internal static class WireSceneViewOverlay
    {
        private const string MenuPath =
            "Tools/Wire/Toggle Scene Lines";

        private const string PlayPreference =
            "Wire.SceneLines.Play";

        private const string EditPreference =
            "Wire.SceneLines.Edit";

        private const int MaximumLinesPerLink = 8;

        private static GUIStyle labelStyle;

        static WireSceneViewOverlay()
        {
            SceneView.duringSceneGui -= DrawScene;
            SceneView.duringSceneGui += DrawScene;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            WireEditorData.Changed -= OnDataChanged;
            WireEditorData.Changed += OnDataChanged;
        }

        private static bool Enabled
        {
            get
            {
                return EditorApplication.isPlaying
                    ? EditorPrefs.GetBool(PlayPreference, true)
                    : EditorPrefs.GetBool(EditPreference, false);
            }
            set
            {
                EditorPrefs.SetBool(
                    EditorApplication.isPlaying
                        ? PlayPreference
                        : EditPreference,
                    value);
            }
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            Enabled = !Enabled;

            Menu.SetChecked(MenuPath, Enabled);

            if (Enabled)
                WireEditorData.RefreshNow();

            SceneView.RepaintAll();
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateToggle()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void OnPlayModeChanged(
            PlayModeStateChange state)
        {
            Menu.SetChecked(MenuPath, Enabled);
            SceneView.RepaintAll();
        }

        private static void OnDataChanged()
        {
            if (Enabled)
                SceneView.RepaintAll();
        }

        private static void DrawScene(SceneView sceneView)
        {
            if (!Enabled ||
                Event.current.type != EventType.Repaint)
            {
                return;
            }

            var drawingView = SceneView.currentDrawingSceneView;

            if (drawingView == null)
                drawingView = sceneView;

            Camera camera = drawingView.camera;

            if (camera == null)
                return;

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleLeft
                };
            }

            Color previousColor = Handles.color;

            try
            {
                var links = WireEditorData.Links;

                for (int i = 0; i < links.Count; ++i)
                    DrawLink(camera, links[i]);
            }
            finally
            {
                Handles.color = previousColor;
            }
        }

        private static void DrawLink(
            Camera camera,
            WireEditorData.Member link)
        {
            if (link.Target == null)
                return;

            var go = link.Target.gameObject;

            // Inactive GameObjects cannot resolve and may appear far away
            // from their active scene positions when pooled.
            if (!go.activeInHierarchy)
                return;

            if (SceneVisibilityManager.instance.IsHidden(go))
                return;

            Vector3 start = link.Target.transform.position;

            bool startVisible = IsVisible(camera, start);

            Color color = WireEditorGUI.LinkColor(link);

            Handles.color = color;

            if (link.Role == null || link.Total == 0)
            {
                if (!startVisible)
                    return;

                string message = link.Role == null
                    ? "No role"
                    : "No candidates";

                if (!link.Enabled)
                    message = "Link inactive";

                DrawMarker(start, color, message);
                return;
            }

            var candidates = WireEditorData.Candidates;

            int drawn = 0;

            for (int i = 0; i < candidates.Count; ++i)
            {
                var candidate = candidates[i];

                if (candidate.Source == null ||
                    candidate.Role != link.Role ||
                    !WireEditorData.LayersMatch(
                        link.Layer,
                        candidate.Layer))
                {
                    continue;
                }

                if (drawn >= MaximumLinesPerLink)
                    break;

                var sourceObject = candidate.Source.gameObject;

                if (SceneVisibilityManager.instance.IsHidden(sourceObject))
                    continue;

                Vector3 end = candidate.Source.transform.position;

                if (!startVisible && !IsVisible(camera, end))
                    continue;

                Color lineColor = color;

                if (!candidate.Active)
                    lineColor.a *= 0.45f;

                Handles.color = lineColor;

                if ((end - start).sqrMagnitude < 0.000001f)
                {
                    float radius =
                        HandleUtility.GetHandleSize(start) * 0.06f;

                    Handles.DrawWireDisc(
                        start,
                        camera.transform.forward,
                        radius);
                }
                else
                {
                    Handles.DrawLine(start, end, 2f);
                }

                ++drawn;
            }

            if (!startVisible)
                return;

            Handles.color = color;

            float size = HandleUtility.GetHandleSize(start);

            if (link.Total > MaximumLinesPerLink)
            {
                int additional =
                    link.Total - MaximumLinesPerLink;

                DrawLabel(
                    start + Vector3.up * size * 0.17f,
                    color,
                    $"+{additional} more");
            }

            if (!link.Enabled)
            {
                DrawLabel(
                    start + Vector3.up * size * 0.32f,
                    color,
                    "Link inactive");
            }
            else if (link.Active == 0)
            {
                DrawLabel(
                    start + Vector3.up * size * 0.32f,
                    color,
                    "No active candidates");
            }
        }

        private static void DrawMarker(
            Vector3 position,
            Color color,
            string text)
        {
            float size = HandleUtility.GetHandleSize(position);

            Vector3 end =
                position + Vector3.up * size * 0.22f;

            Handles.color = color;
            Handles.DrawLine(position, end, 2f);

            DrawLabel(end, color, text);
        }

        private static void DrawLabel(
            Vector3 position,
            Color color,
            string text)
        {
            labelStyle.normal.textColor = color;

            Handles.Label(position, text, labelStyle);
        }

        private static bool IsVisible(
            Camera camera,
            Vector3 position)
        {
            Vector3 point =
                camera.WorldToViewportPoint(position);

            return point.z >= camera.nearClipPlane &&
                   point.z <= camera.farClipPlane &&
                   point.x >= 0f &&
                   point.x <= 1f &&
                   point.y >= 0f &&
                   point.y <= 1f;
        }
    }
}
