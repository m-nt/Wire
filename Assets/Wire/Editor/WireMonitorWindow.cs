// Editor/WireMonitorWindow.cs
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Wire.Editor
{
    // A read-only view of Wire connections.
    //
    // Edit mode audits serialized configuration.
    // Play mode additionally reads the real global registry.
    //
    // Candidate counts intentionally ignore requested types and IDs because
    // the monitor cannot know what individual gameplay callers request.
    public sealed class WireMonitorWindow : EditorWindow
    {
        private const string HelpText =
            "Wire connects things outside the GameObject. " +
            "Same-object references use GetComponent. " +
            "Layers isolate contexts (e.g. split-screen).";

        private const string EditModeText =
            "Edit mode — showing configuration audit only; " +
            "live registry requires play mode.";

        private const int AllLayers = -1;

        [SerializeField] private WireRole selectedRole;
        [SerializeField] private string search = "";
        [SerializeField] private int selectedLayer = AllLayers;

        private Vector2 problemScroll;
        private Vector2 roleScroll;
        private Vector2 detailScroll;

        private readonly HashSet<(Component source, int layer)> expanded =
            new HashSet<(Component source, int layer)>();

        private readonly HashSet<WireRole> filteredRoles =
            new HashSet<WireRole>();

        private GUIStyle rowStyle;
        private GUIStyle selectedRowStyle;
        private GUIStyle sectionStyle;
        private GUIStyle problemStyle;

        [MenuItem("Window/Wire Monitor")]
        [MenuItem("Tools/Wire/Open Monitor")]
        public static void Open()
        {
            var window = GetWindow<WireMonitorWindow>();

            window.titleContent = new GUIContent("Wire Monitor");
            window.minSize = new Vector2(650, 400);
            window.Show();

            WireEditorData.RefreshNow();
        }

        internal static void OpenForRole(WireRole role)
        {
            Open();

            var window = GetWindow<WireMonitorWindow>();

            window.search = "";
            window.selectedLayer = AllLayers;
            window.SelectRole(role);
            window.Focus();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Wire Monitor");
            minSize = new Vector2(650, 400);

            WireEditorData.Changed -= OnDataChanged;
            WireEditorData.Changed += OnDataChanged;

            WireEditorData.Invalidate();
        }

        private void OnDisable()
        {
            WireEditorData.Changed -= OnDataChanged;
        }

        private void OnDataChanged()
        {
            if (selectedLayer != AllLayers &&
                !WireEditorData.Layers.Contains(selectedLayer))
            {
                selectedLayer = AllLayers;
            }

            Repaint();
        }

        private void EnsureStyles()
        {
            if (rowStyle != null)
                return;

            rowStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(6, 4, 3, 3)
            };

            selectedRowStyle = new GUIStyle(rowStyle)
            {
                fontStyle = FontStyle.Bold
            };

            sectionStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                padding = new RectOffset(4, 4, 3, 3)
            };

            problemStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                padding = new RectOffset(6, 6, 4, 4)
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            EditorGUILayout.HelpBox(HelpText, MessageType.Info);

            if (WireEditorData.InPrefabStage)
            {
                EditorGUILayout.HelpBox(
                    "Prefab edit mode — showing configuration inside this " +
                    "prefab only. External scene connections are not available. " +
                    "Missing external exports may be intentional.",
                    MessageType.Warning);
            }
            else if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    EditModeText,
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.LabelField(
                    "Live global connections • refresh every 0.5 seconds",
                    EditorStyles.miniLabel);
            }

            DrawToolbar();

            DrawProblems();

            if (!WireEditorData.Live)
                return;

            EditorGUILayout.Space(3);

            EditorGUILayout.LabelField(
                "Counts use role and layer only. Requested type and ID " +
                "may narrow the candidates.",
                EditorStyles.wordWrappedMiniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRoles();
                DrawDetails();
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(
                    "Search",
                    EditorStyles.miniLabel,
                    GUILayout.Width(42));

                search = GUILayout.TextField(
                    search ?? "",
                    EditorStyles.toolbarSearchField,
                    GUILayout.MinWidth(100),
                    GUILayout.ExpandWidth(true));

                if (GUILayout.Button(
                    "Clear",
                    EditorStyles.toolbarButton,
                    GUILayout.Width(42)))
                {
                    search = "";
                    GUI.FocusControl(null);
                }

                string layerText = selectedLayer == AllLayers
                    ? "All layers"
                    : $"Layer {selectedLayer}";

                if (GUILayout.Button(
                    layerText,
                    EditorStyles.toolbarDropDown,
                    GUILayout.Width(100)))
                {
                    ShowLayerMenu();
                }

                if (GUILayout.Button(
                    "Refresh",
                    EditorStyles.toolbarButton,
                    GUILayout.Width(65)))
                {
                    WireEditorData.RefreshNow();
                }
            }
        }

        private void ShowLayerMenu()
        {
            var menu = new GenericMenu();

            menu.AddItem(
                new GUIContent("All"),
                selectedLayer == AllLayers,
                () => SetLayerFilter(AllLayers));

            var layers = WireEditorData.Layers;

            for (int i = 0; i < layers.Count; ++i)
            {
                int value = layers[i];

                menu.AddItem(
                    new GUIContent($"Layer {value}"),
                    selectedLayer == value,
                    () => SetLayerFilter(value));
            }

            menu.ShowAsContext();
        }

        private void SetLayerFilter(int value)
        {
            selectedLayer = value;
            Repaint();
        }

        private void DrawProblems()
        {
            var problems = WireEditorData.Problems;

            int visible = 0;

            for (int i = 0; i < problems.Count; ++i)
            {
                var problem = problems[i];

                if (MatchesFilter(
                    problem.Role,
                    problem.Layer,
                    problem.Path))
                {
                    ++visible;
                }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Problems ({visible})",
                    sectionStyle);

                if (visible == 0)
                {
                    EditorGUILayout.LabelField(
                        problems.Count == 0
                            ? "No configuration problems found."
                            : "No problems match the current filters.",
                        EditorStyles.miniLabel);

                    return;
                }

                float availableHeight = WireEditorData.Live
                    ? Mathf.Clamp(position.height * 0.28f, 70f, 220f)
                    : Mathf.Max(90f, position.height - 165f);

                problemScroll = EditorGUILayout.BeginScrollView(
                    problemScroll,
                    GUILayout.MaxHeight(availableHeight));

                for (int i = 0; i < problems.Count; ++i)
                {
                    var problem = problems[i];

                    if (!MatchesFilter(
                        problem.Role,
                        problem.Layer,
                        problem.Path))
                    {
                        continue;
                    }

                    string roleName = problem.Role != null
                        ? problem.Role.name
                        : "No role";

                    string text =
                        $"{problem.Path}  •  {roleName}  •  Layer {problem.Layer}\n" +
                        problem.Message;

                    var content = new GUIContent(
                        text,
                        "Click to locate this object.");

                    if (GUILayout.Button(
                        content,
                        problemStyle,
                        GUILayout.ExpandWidth(true)))
                    {
                        WireEditorGUI.Ping(problem.Target);
                    }

                    var line = EditorGUILayout.GetControlRect(
                        false,
                        1f);

                    EditorGUI.DrawRect(
                        line,
                        new Color(0.5f, 0.5f, 0.5f, 0.18f));
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawRoles()
        {
            float width = Mathf.Clamp(
                position.width * 0.27f,
                165f,
                300f);

            using (new EditorGUILayout.VerticalScope(
                EditorStyles.helpBox,
                GUILayout.Width(width),
                GUILayout.ExpandHeight(true)))
            {
                BuildFilteredRoleSet();

                EditorGUILayout.LabelField(
                    $"Roles ({filteredRoles.Count})",
                    sectionStyle);

                roleScroll = EditorGUILayout.BeginScrollView(roleScroll);

                var roles = WireEditorData.Roles;

                for (int i = 0; i < roles.Count; ++i)
                {
                    var role = roles[i];

                    if (role == null || !filteredRoles.Contains(role))
                        continue;

                    bool selected = selectedRole == role;

                    Rect rect = EditorGUILayout.GetControlRect(
                        false,
                        23f);

                    if (selected)
                    {
                        EditorGUI.DrawRect(
                            rect,
                            new Color(0.20f, 0.48f, 0.82f, 0.33f));
                    }

                    if (GUI.Button(
                        rect,
                        new GUIContent(
                            role.name,
                            AssetDatabase.GetAssetPath(role)),
                        selected ? selectedRowStyle : rowStyle))
                    {
                        SelectRole(role);
                    }
                }

                if (filteredRoles.Count == 0)
                {
                    EditorGUILayout.LabelField(
                        "No matching roles.",
                        EditorStyles.wordWrappedMiniLabel);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void BuildFilteredRoleSet()
        {
            filteredRoles.Clear();

            var roles = WireEditorData.Roles;

            if (string.IsNullOrWhiteSpace(search) &&
                selectedLayer == AllLayers)
            {
                for (int i = 0; i < roles.Count; ++i)
                {
                    if (roles[i] != null)
                        filteredRoles.Add(roles[i]);
                }

                return;
            }

            var candidates = WireEditorData.Candidates;

            for (int i = 0; i < candidates.Count; ++i)
            {
                var candidate = candidates[i];

                if (candidate.Role != null &&
                    MatchesFilter(
                        candidate.Role,
                        candidate.Layer,
                        candidate.Path))
                {
                    filteredRoles.Add(candidate.Role);
                }
            }

            AddMatchingConfiguredRoles(WireEditorData.Links);
            AddMatchingConfiguredRoles(WireEditorData.Exports);
        }

        private void AddMatchingConfiguredRoles(
            List<WireEditorData.Member> members)
        {
            for (int i = 0; i < members.Count; ++i)
            {
                var member = members[i];

                if (member.Role != null &&
                    MatchesFilter(
                        member.Role,
                        member.Layer,
                        member.Path))
                {
                    filteredRoles.Add(member.Role);
                }
            }
        }

        private void SelectRole(WireRole role)
        {
            selectedRole = role;
            detailScroll = Vector2.zero;
            expanded.Clear();

            Repaint();
        }

        private void DrawDetails()
        {
            using (new EditorGUILayout.VerticalScope(
                EditorStyles.helpBox,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true)))
            {
                if (selectedRole == null)
                {
                    EditorGUILayout.HelpBox(
                        "Select a role to see its exports and links.",
                        MessageType.Info);

                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        selectedRole.name,
                        sectionStyle);

                    if (GUILayout.Button(
                        "Ping Role Asset",
                        GUILayout.Width(110)))
                    {
                        EditorGUIUtility.PingObject(selectedRole);
                    }
                }

                if (selectedLayer != AllLayers)
                {
                    EditorGUILayout.LabelField(
                        "The filter shows objects configured on this layer. " +
                        "Candidate counts still include wildcard matches.",
                        EditorStyles.wordWrappedMiniLabel);
                }

                detailScroll = EditorGUILayout.BeginScrollView(detailScroll);

                DrawExports();
                EditorGUILayout.Space(8);
                DrawLinks();

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawExports()
        {
            var candidates = WireEditorData.Candidates;

            int visible = 0;

            for (int i = 0; i < candidates.Count; ++i)
            {
                var candidate = candidates[i];

                if (candidate.Role == selectedRole &&
                    MatchesFilter(
                        candidate.Role,
                        candidate.Layer,
                        candidate.Path))
                {
                    ++visible;
                }
            }

            EditorGUILayout.LabelField(
                $"Exports ({visible})",
                sectionStyle);

            if (visible == 0)
            {
                EditorGUILayout.HelpBox(
                    "No live exports match this view. Check the provider's " +
                    "role, layer, source, and enabled state.",
                    MessageType.Info);
            }

            for (int i = 0; i < candidates.Count; ++i)
            {
                var candidate = candidates[i];

                if (candidate.Role != selectedRole ||
                    !MatchesFilter(
                        candidate.Role,
                        candidate.Layer,
                        candidate.Path))
                {
                    continue;
                }

                DrawExportRow(candidate);
            }

            DrawUnavailableExports();
        }

        private void DrawExportRow(WireEditorData.Candidate candidate)
        {
            var source = candidate.Source;

            if (source == null)
                return;

            var key = (source, candidate.Layer);

            bool open = expanded.Contains(key);

            using (new EditorGUILayout.HorizontalScope())
            {
                Rect foldoutRect = GUILayoutUtility.GetRect(
                    16f,
                    21f,
                    GUILayout.Width(16f));

                bool next = EditorGUI.Foldout(
                    foldoutRect,
                    open,
                    GUIContent.none);

                if (next != open)
                {
                    open = next;

                    if (open)
                        expanded.Add(key);
                    else
                        expanded.Remove(key);
                }

                DrawStatusDot(
                    candidate.Active
                        ? WireEditorGUI.ReadyColor
                        : WireEditorGUI.InactiveColor);

                string state = candidate.Active
                    ? "Active"
                    : "Inactive";

                string label =
                    $"[Layer {candidate.Layer}] " +
                    $"{source.GetType().Name} — {candidate.Path} — {state}";

                if (GUILayout.Button(
                    new GUIContent(label, label),
                    rowStyle,
                    GUILayout.Height(22f),
                    GUILayout.ExpandWidth(true)))
                {
                    WireEditorGUI.Ping(source);
                }
            }

            if (!open)
                return;

            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.LabelField(
                    "Type",
                    source.GetType().FullName,
                    EditorStyles.miniLabel);

                EditorGUILayout.LabelField(
                    "ID",
                    candidate.Id.HasValue
                        ? candidate.Id.Value.ToString()
                        : "Not specified",
                    EditorStyles.miniLabel);

                EditorGUILayout.LabelField(
                    candidate.Path,
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawUnavailableExports()
        {
            var exports = WireEditorData.Exports;

            bool headerDrawn = false;

            for (int i = 0; i < exports.Count; ++i)
            {
                var export = exports[i];

                if (export.Role != selectedRole ||
                    !MatchesFilter(
                        export.Role,
                        export.Layer,
                        export.Path))
                {
                    continue;
                }

                if (export.Source != null &&
                    export.Enabled &&
                    WireEditorData.HasLiveExport(
                        export.Role,
                        export.Source,
                        export.Layer))
                {
                    continue;
                }

                if (!headerDrawn)
                {
                    EditorGUILayout.Space(5);

                    EditorGUILayout.LabelField(
                        "Configured but unavailable",
                        EditorStyles.boldLabel);

                    headerDrawn = true;
                }

                string reason;

                if (export.Source == null)
                    reason = "Assign a source";
                else if (!export.Enabled)
                    reason = "Disabled or inactive";
                else
                    reason = "No matching live export";

                string label =
                    $"[Layer {export.Layer}] {export.Path} — {reason}";

                if (GUILayout.Button(
                    new GUIContent(label, label),
                    rowStyle,
                    GUILayout.Height(22f)))
                {
                    WireEditorGUI.Ping(export.Target);
                }
            }
        }

        private void DrawLinks()
        {
            var links = WireEditorData.Links;

            int visible = 0;

            for (int i = 0; i < links.Count; ++i)
            {
                var link = links[i];

                if (link.Role == selectedRole &&
                    MatchesFilter(
                        link.Role,
                        link.Layer,
                        link.Path))
                {
                    ++visible;
                }
            }

            EditorGUILayout.LabelField(
                $"Links ({visible})",
                sectionStyle);

            if (visible == 0)
            {
                EditorGUILayout.LabelField(
                    "No links match this view.",
                    EditorStyles.miniLabel);

                return;
            }

            for (int i = 0; i < links.Count; ++i)
            {
                var link = links[i];

                if (link.Role != selectedRole ||
                    !MatchesFilter(
                        link.Role,
                        link.Layer,
                        link.Path))
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawStatusDot(WireEditorGUI.LinkColor(link));

                    string inactive = link.Enabled
                        ? ""
                        : " — Link inactive";

                    string label =
                        $"[Layer {link.Layer}] {link.Path} — " +
                        $"{link.Total} candidates ({link.Active} active)" +
                        inactive;

                    if (GUILayout.Button(
                        new GUIContent(label, label),
                        rowStyle,
                        GUILayout.Height(22f),
                        GUILayout.ExpandWidth(true)))
                    {
                        WireEditorGUI.Ping(link.Target);
                    }
                }
            }
        }

        private static void DrawStatusDot(Color color)
        {
            Rect rect = GUILayoutUtility.GetRect(
                10f,
                20f,
                GUILayout.Width(10f));

            rect.y += 6f;
            rect.height = 8f;
            rect.width = 8f;

            EditorGUI.DrawRect(rect, color);
        }

        private bool MatchesFilter(
            WireRole role,
            int layer,
            string path)
        {
            if (selectedLayer != AllLayers &&
                selectedLayer != layer)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(search))
                return true;

            if (role != null &&
                role.name.IndexOf(
                    search,
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return path != null &&
                   path.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
