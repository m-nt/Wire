// Editor/WireEditorData.cs
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Wire.Editor
{
    // Shared read-only snapshot used by the inspectors, monitor, hierarchy,
    // scene lines, and audit commands.
    //
    // Play mode:
    //   Candidates come from the real global registry, including components
    //   registered directly by gameplay code without a WireExport component.
    //
    // Edit mode:
    //   Candidates are estimated from enabled, configured WireExports.
    //   Runtime-spawned objects and manually registered providers cannot be
    //   predicted. Missing-provider warnings may therefore be intentional.
    //
    // Prefab edit mode:
    //   Only the open prefab is audited. Its configuration is never mixed
    //   with the main scene's live registry.
    //
    // No scene search runs inside hierarchy drawing, scene-line drawing,
    // or individual monitor rows. Collections and serialized readers are
    // reused between refreshes.
    [InitializeOnLoad]
    internal static class WireEditorData
    {
        internal enum Condition
        {
            Inactive = 0,
            OneActive = 1,
            MultipleActive = 2,
            NoActive = 3
        }

        internal sealed class Member : IDisposable
        {
            internal readonly MonoBehaviour Target;

            private readonly SerializedObject serialized;
            private readonly SerializedProperty roleProperty;
            private readonly SerializedProperty layerProperty;
            private readonly SerializedProperty sourceProperty;

            internal WireRole Role;
            internal Component Source;

            internal int Layer;
            internal int Total;
            internal int Active;

            internal bool Enabled;

            internal string Path;

            internal int LastSeen;

            internal Member(MonoBehaviour target)
            {
                Target = target;

                serialized = new SerializedObject(target);

                roleProperty = serialized.FindProperty("role");
                layerProperty = serialized.FindProperty("layer");

                if (target is WireExport)
                {
                    sourceProperty =
                        serialized.FindProperty("source");
                }
            }

            internal void Read(int revision)
            {
                LastSeen = revision;

                serialized.UpdateIfRequiredOrScript();

                Role = roleProperty.objectReferenceValue as WireRole;
                Layer = layerProperty.intValue;

                Source = sourceProperty != null
                    ? sourceProperty.objectReferenceValue as Component
                    : null;

                Enabled =
                    Target.enabled &&
                    Target.gameObject.activeInHierarchy;

                Path = GetPath(Target.transform);

                Total = 0;
                Active = 0;
            }

            public void Dispose()
            {
                serialized.Dispose();
            }
        }

        internal readonly struct Candidate
        {
            internal readonly WireRole Role;
            internal readonly Component Source;

            internal readonly int Layer;
            internal readonly ulong? Id;

            internal readonly bool Active;
            internal readonly string Path;

            internal Candidate(
                WireRole role,
                Component source,
                int layer,
                ulong? id)
            {
                Role = role;
                Source = source;

                Layer = layer;
                Id = id;

                Active = IsSourceActive(source);

                Path = source != null
                    ? GetPath(source.transform)
                    : "Missing source";
            }
        }

        internal readonly struct Problem
        {
            internal readonly Object Target;
            internal readonly WireRole Role;

            internal readonly int Layer;
            internal readonly string Path;
            internal readonly string Message;

            internal Problem(
                Object target,
                WireRole role,
                int layer,
                string path,
                string message)
            {
                Target = target;
                Role = role;

                Layer = layer;
                Path = path;
                Message = message;
            }
        }

        internal struct Badge
        {
            internal bool HasLink;
            internal bool HasExport;

            internal bool ExportActive;
            internal Condition LinkCondition;
        }

        private struct Counts
        {
            internal int Total;
            internal int Active;

            internal void Add(bool active)
            {
                ++Total;

                if (active)
                    ++Active;
            }

            internal void Add(Counts other)
            {
                Total += other.Total;
                Active += other.Active;
            }
        }

        private const double RefreshInterval = 0.5;

        internal static event Action Changed;

        internal static readonly List<Member> Links =
            new List<Member>(128);

        internal static readonly List<Member> Exports =
            new List<Member>(128);

        internal static readonly List<Candidate> Candidates =
            new List<Candidate>(128);

        internal static readonly List<Problem> Problems =
            new List<Problem>(64);

        internal static readonly List<WireRole> Roles =
            new List<WireRole>(64);

        internal static readonly List<int> Layers =
            new List<int>(16);

        internal static readonly Dictionary<EntityId, Badge> Badges =
            new Dictionary<EntityId, Badge>(256);


        private static readonly Dictionary<MonoBehaviour, Member> memberCache =
            new Dictionary<MonoBehaviour, Member>(256);

        private static readonly List<MonoBehaviour> expiredMembers =
            new List<MonoBehaviour>(64);

        private static readonly Dictionary<Transform, string> pathCache =
            new Dictionary<Transform, string>(512);

        private static readonly HashSet<WireRole> roleSet =
            new HashSet<WireRole>();

        private static readonly HashSet<int> layerSet =
            new HashSet<int>();

        private static readonly Dictionary<WireRole, Counts> roleCounts =
            new Dictionary<WireRole, Counts>(64);

        private static readonly Dictionary<(WireRole role, int layer), Counts>
            layerCounts =
                new Dictionary<(WireRole role, int layer), Counts>(128);

        private static readonly HashSet<(
            WireRole role,
            Component source,
            int layer)> duplicateKeys =
                new HashSet<(WireRole role, Component source, int layer)>();

        private static readonly List<(
            WireRole role,
            WireScope.EntryInfo entry)> runtimeEntries =
                new List<(WireRole role, WireScope.EntryInfo entry)>(128);

        private static readonly List<GameObject> sceneRoots =
            new List<GameObject>(256);

        private static readonly List<WireLink> linkBuffer =
            new List<WireLink>(128);

        private static readonly List<WireExport> exportBuffer =
            new List<WireExport>(128);

        private static readonly HashSet<GameObject> selectionSet =
            new HashSet<GameObject>();

        private static readonly List<Object> selectionBuffer =
            new List<Object>(64);

        private static readonly Comparison<WireRole> roleComparison =
            CompareRoles;

        private static bool dirty = true;
        private static bool hierarchyDirty = true;
        private static bool refreshing;

        private static int revision;
        private static double nextRefresh;

        private static GameObject previousPrefabRoot;

        internal static bool InPrefabStage =>
            PrefabStageUtility.GetCurrentPrefabStage() != null;

        internal static bool Live =>
            EditorApplication.isPlaying && !InPrefabStage;

        static WireEditorData()
        {
            EditorApplication.update -= Update;
            EditorApplication.update += Update;

            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;

            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.projectChanged += OnProjectChanged;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            Undo.undoRedoPerformed -= OnUndoRedo;
            Undo.undoRedoPerformed += OnUndoRedo;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;

            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorSceneManager.sceneClosed += OnSceneClosed;

            ObjectChangeEvents.changesPublished -= OnObjectChanges;
            ObjectChangeEvents.changesPublished += OnObjectChanges;

            AssemblyReloadEvents.beforeAssemblyReload -= ReleaseReaders;
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseReaders;

            EditorApplication.quitting -= ReleaseReaders;
            EditorApplication.quitting += ReleaseReaders;

            EditorApplication.delayCall += InitialRefresh;
        }

        private static void InitialRefresh()
        {
            if (!EditorApplication.isCompiling &&
                !EditorApplication.isUpdating)
            {
                RefreshNow();
            }
        }

        internal static void Invalidate()
        {
            dirty = true;
        }

        private static void OnHierarchyChanged()
        {
            hierarchyDirty = true;
            dirty = true;
        }

        private static void OnProjectChanged()
        {
            hierarchyDirty = true;
            dirty = true;
        }

        private static void OnUndoRedo()
        {
            hierarchyDirty = true;
            dirty = true;
        }

        private static void OnPlayModeChanged(
            PlayModeStateChange state)
        {
            ReleaseReaders();

            nextRefresh = 0;
            hierarchyDirty = true;
            dirty = true;
        }

        private static void OnSceneOpened(
            Scene scene,
            OpenSceneMode mode)
        {
            OnHierarchyChanged();
        }

        private static void OnSceneClosed(Scene scene)
        {
            OnHierarchyChanged();
        }

        private static void OnObjectChanges(
            ref ObjectChangeEventStream stream)
        {
            // Play-mode property changes can occur every frame. The timed
            // refresh already handles those without refreshing for every
            // transform movement or gameplay property update.
            if (EditorApplication.isPlaying)
                return;

            for (int i = 0; i < stream.length; ++i)
            {
                switch (stream.GetEventType(i))
                {
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    case ObjectChangeKind.ChangeGameObjectStructure:
                    case ObjectChangeKind.ChangeGameObjectParent:
                    case ObjectChangeKind.CreateGameObjectHierarchy:
                    case ObjectChangeKind.DestroyGameObjectHierarchy:
                    case ObjectChangeKind.ChangeAssetObjectProperties:
                        hierarchyDirty = true;
                        dirty = true;
                        return;
                }
            }
        }

        private static void Update()
        {
            if (refreshing ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                return;
            }

            var stage = PrefabStageUtility.GetCurrentPrefabStage();

            GameObject prefabRoot = stage != null
                ? stage.prefabContentsRoot
                : null;

            if (prefabRoot != previousPrefabRoot)
            {
                previousPrefabRoot = prefabRoot;
                hierarchyDirty = true;
                dirty = true;
            }

            double now = EditorApplication.timeSinceStartup;

            if (!dirty)
            {
                if (!EditorApplication.isPlaying ||
                    now < nextRefresh)
                {
                    return;
                }
            }

            RefreshNow();
        }

        internal static void RefreshNow()
        {
            if (refreshing)
                return;

            refreshing = true;

            try
            {
                ++revision;

                nextRefresh =
                    EditorApplication.timeSinceStartup +
                    RefreshInterval;

                dirty = false;

                if (hierarchyDirty)
                {
                    pathCache.Clear();
                    hierarchyDirty = false;
                }

                ClearSnapshot();

                var stage = PrefabStageUtility.GetCurrentPrefabStage();

                previousPrefabRoot = stage != null
                    ? stage.prefabContentsRoot
                    : null;

                if (previousPrefabRoot != null)
                {
                    GatherRoot(previousPrefabRoot);
                }
                else if (EditorApplication.isPlaying)
                {
                    GatherPlayModeObjects();
                }
                else
                {
                    GatherLoadedScenes();
                }

                RemoveExpiredMembers();

                AuditConfiguredExports();

                if (Live)
                    ReadRuntimeCandidates();
                else
                    ReadConfiguredCandidates();

                BuildCandidateCounts();
                AuditLinks();
                BuildBadges();

                Roles.Sort(roleComparison);
                Layers.Sort();
            }
            finally
            {
                refreshing = false;
            }

            Changed?.Invoke();
        }

        private static void ClearSnapshot()
        {
            Links.Clear();
            Exports.Clear();

            Candidates.Clear();
            Problems.Clear();

            Roles.Clear();
            Layers.Clear();

            Badges.Clear();

            roleSet.Clear();
            layerSet.Clear();

            duplicateKeys.Clear();

            roleCounts.Clear();
            layerCounts.Clear();

            runtimeEntries.Clear();
        }

        private static void GatherLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (!scene.IsValid() ||
                    !scene.isLoaded ||
                    EditorSceneManager.IsPreviewScene(scene))
                {
                    continue;
                }

                sceneRoots.Clear();

                // Unity's list overload avoids allocating a root array.
                // Its capacity should exceed the scene root count.
                if (sceneRoots.Capacity <= scene.rootCount)
                    sceneRoots.Capacity = scene.rootCount + 16;

                scene.GetRootGameObjects(sceneRoots);

                for (int j = 0; j < sceneRoots.Count; ++j)
                {
                    if (sceneRoots[j] != null)
                        GatherRoot(sceneRoots[j]);
                }
            }
        }

        private static void GatherPlayModeObjects()
        {
            // FindObjectsByType includes runtime-spawned and persistent
            // DontDestroyOnLoad objects which are not all reachable through
            // SceneManager.GetSceneAt.
            //
            // Unity returns an array for this API. These are the only two
            // scene-search arrays requested per timed play-mode refresh.
            // No search is performed per inspector, link, or hierarchy row.
            var links = Object.FindObjectsByType<WireLink>(
                FindObjectsInactive.Include);

            var exports = Object.FindObjectsByType<WireExport>(
                FindObjectsInactive.Include);


            for (int i = 0; i < links.Length; ++i)
            {
                var link = links[i];

                if (IsSceneComponent(link))
                    AddMember(link, Links);
            }

            for (int i = 0; i < exports.Length; ++i)
            {
                var export = exports[i];

                if (IsSceneComponent(export))
                    AddMember(export, Exports);
            }
        }

        private static bool IsSceneComponent(Component component)
        {
            return component != null &&
                   component.gameObject.scene.IsValid() &&
                   component.gameObject.scene.isLoaded &&
                   !EditorUtility.IsPersistent(component) &&
                   !EditorSceneManager.IsPreviewSceneObject(component);
        }

        private static void GatherRoot(GameObject root)
        {
            linkBuffer.Clear();
            exportBuffer.Clear();

            root.GetComponentsInChildren(true, linkBuffer);
            root.GetComponentsInChildren(true, exportBuffer);

            for (int i = 0; i < linkBuffer.Count; ++i)
            {
                if (linkBuffer[i] != null)
                    AddMember(linkBuffer[i], Links);
            }

            for (int i = 0; i < exportBuffer.Count; ++i)
            {
                if (exportBuffer[i] != null)
                    AddMember(exportBuffer[i], Exports);
            }
        }

        private static void AddMember(
            MonoBehaviour target,
            List<Member> destination)
        {
            if (!memberCache.TryGetValue(target, out var member))
            {
                member = new Member(target);
                memberCache.Add(target, member);
            }

            member.Read(revision);

            destination.Add(member);

            AddRole(member.Role);
            AddLayer(member.Layer);
        }

        private static void RemoveExpiredMembers()
        {
            expiredMembers.Clear();

            foreach (var pair in memberCache)
            {
                if (pair.Key == null ||
                    pair.Value.LastSeen != revision)
                {
                    expiredMembers.Add(pair.Key);
                }
            }

            for (int i = 0; i < expiredMembers.Count; ++i)
            {
                var key = expiredMembers[i];

                if (memberCache.TryGetValue(key, out var member))
                {
                    member.Dispose();
                    memberCache.Remove(key);
                }
            }

            if (expiredMembers.Count > 0)
                pathCache.Clear();

            expiredMembers.Clear();
        }

        private static void ReleaseReaders()
        {
            foreach (var pair in memberCache)
                pair.Value.Dispose();

            memberCache.Clear();
            expiredMembers.Clear();

            pathCache.Clear();

            sceneRoots.Clear();
            linkBuffer.Clear();
            exportBuffer.Clear();

            selectionSet.Clear();
            selectionBuffer.Clear();

            ClearSnapshot();

            previousPrefabRoot = null;
            dirty = true;
            hierarchyDirty = true;
        }

        private static void AuditConfiguredExports()
        {
            duplicateKeys.Clear();

            for (int i = 0; i < Exports.Count; ++i)
            {
                var export = Exports[i];

                if (export.Role == null)
                {
                    AddProblem(
                        export,
                        "Export has no role. Assign the same WireRole asset " +
                        "used by its links.");
                }

                if (export.Source == null)
                {
                    AddProblem(
                        export,
                        "Export has no assigned source. Assign the component " +
                        "that other GameObjects should receive. Automatic " +
                        "selection requires exactly one other gameplay script.");
                }

                if (export.Role == null ||
                    export.Source == null)
                {
                    continue;
                }

                var key = (
                    export.Role,
                    export.Source,
                    export.Layer);

                if (!duplicateKeys.Add(key))
                {
                    AddProblem(
                        export,
                        "Duplicate export configuration. The same component " +
                        "already uses this role and layer. Remove the extra " +
                        "export or choose a different layer.");
                }

                if (Live &&
                    export.Enabled &&
                    !HasLiveExport(
                        export.Role,
                        export.Source,
                        export.Layer))
                {
                    AddProblem(
                        export,
                        "This enabled export has no matching live connection. " +
                        "Check the Console, then disable and re-enable the " +
                        "export if its settings changed during play.");
                }
            }
        }

        private static void ReadRuntimeCandidates()
        {
            duplicateKeys.Clear();

            WireScope.Instance.CopyEntriesTo(runtimeEntries);

            for (int i = 0; i < runtimeEntries.Count; ++i)
            {
                var item = runtimeEntries[i];

                var role = item.role;
                var entry = item.entry;

                if (role == null)
                    continue;

                AddRole(role);
                AddLayer(entry.Layer);

                // Match Wire<T>.Scan's destroyed-object handling.
                if (entry.Source == null)
                {
                    Problems.Add(new Problem(
                        role,
                        role,
                        entry.Layer,
                        role.name,
                        "An export points to a destroyed source. " +
                        "Remove the connection when destroying the provider."));

                    continue;
                }

                var key = (
                    role,
                    entry.Source,
                    entry.Layer);

                if (!duplicateKeys.Add(key))
                {
                    Problems.Add(new Problem(
                        entry.Source,
                        role,
                        entry.Layer,
                        GetPath(entry.Source.transform),
                        "The same component exports this role and layer " +
                        "more than once. Remove the duplicate connection."));
                }

                Candidates.Add(new Candidate(
                    role,
                    entry.Source,
                    entry.Layer,
                    entry.Id));
            }

            // A failed manual duplicate registration cannot appear in this
            // snapshot because WireScope rejects it before insertion.
            // Unity's Console retains the original exception in that case.
        }

        private static void ReadConfiguredCandidates()
        {
            for (int i = 0; i < Exports.Count; ++i)
            {
                var export = Exports[i];

                if (export.Role == null ||
                    export.Source == null ||
                    !export.Enabled)
                {
                    continue;
                }

                Candidates.Add(new Candidate(
                    export.Role,
                    export.Source,
                    export.Layer,
                    null));
            }
        }

        // Candidate totals are aggregated by role and layer once.
        //
        // A global link requests the complete role count.
        // A positive layer requests its own count plus the global count.
        // Global exports are never counted twice.
        private static void BuildCandidateCounts()
        {
            for (int i = 0; i < Candidates.Count; ++i)
            {
                var candidate = Candidates[i];

                if (candidate.Role == null ||
                    candidate.Source == null)
                {
                    continue;
                }

                roleCounts.TryGetValue(
                    candidate.Role,
                    out var total);

                total.Add(candidate.Active);

                roleCounts[candidate.Role] = total;

                var key = (
                    candidate.Role,
                    candidate.Layer);

                layerCounts.TryGetValue(
                    key,
                    out var layerTotal);

                layerTotal.Add(candidate.Active);

                layerCounts[key] = layerTotal;
            }
        }

        private static Counts GetCounts(
            WireRole role,
            int layer)
        {
            if (role == null)
                return default;

            if (layer == 0)
            {
                roleCounts.TryGetValue(role, out var all);
                return all;
            }

            layerCounts.TryGetValue(
                (role, layer),
                out var matching);

            layerCounts.TryGetValue(
                (role, 0),
                out var global);

            matching.Add(global);

            return matching;
        }

        private static void AuditLinks()
        {
            for (int i = 0; i < Links.Count; ++i)
            {
                var link = Links[i];

                if (link.Role == null)
                {
                    AddProblem(
                        link,
                        "Link has no role. Assign a WireRole asset. " +
                        "A link with no role never resolves.");

                    continue;
                }

                Counts counts = GetCounts(
                    link.Role,
                    link.Layer);

                link.Total = counts.Total;
                link.Active = counts.Active;

                if (link.Total == 0)
                {
                    AddProblem(
                        link,
                        Live
                            ? "No matching exports. Check the role, layer, " +
                              "and whether the provider has been enabled " +
                              "or spawned."
                            : "No matching configured exports. Check the role " +
                              "and layer. A runtime-spawned provider or " +
                              "another scene may supply this reference.");

                    continue;
                }

                if (link.Active == 0)
                {
                    AddProblem(
                        link,
                        "Matching exports exist, but none of their sources " +
                        "are active. Enable the source components and " +
                        "their GameObjects.");

                    continue;
                }

                if (link.Active > 1)
                {
                    AddProblem(
                        link,
                        "Multiple active candidates. If this link requests " +
                        "one provider, check the requested type, ID, and " +
                        "layer. Layer 0 matches every layer.");

                    continue;
                }

                if (link.Total > 1)
                {
                    AddProblem(
                        link,
                        "One active candidate and additional inactive " +
                        "candidates match. Single-target reads count matching " +
                        "types and IDs before checking whether they are active.");
                }
            }
        }

        private static void AddProblem(
            Member member,
            string message)
        {
            Problems.Add(new Problem(
                member.Target,
                member.Role,
                member.Layer,
                member.Path,
                message));
        }

        private static void BuildBadges()
        {
            for (int i = 0; i < Links.Count; ++i)
            {
                var link = Links[i];

                if (link.Target == null)
                    continue;

                var id = link.Target.gameObject.GetEntityId();

                Badges.TryGetValue(id, out var badge);

                Condition condition = GetCondition(link);

                if (!badge.HasLink ||
                    (int)condition > (int)badge.LinkCondition)
                {
                    badge.LinkCondition = condition;
                }

                badge.HasLink = true;

                Badges[id] = badge;
            }

            for (int i = 0; i < Exports.Count; ++i)
            {
                var export = Exports[i];

                if (export.Target == null)
                    continue;

                var id = export.Target.gameObject.GetEntityId();

                Badges.TryGetValue(id, out var badge);

                badge.HasExport = true;

                if (export.Enabled &&
                    export.Role != null &&
                    IsSourceActive(export.Source) &&
                    (!Live || HasLiveExport(
                        export.Role,
                        export.Source,
                        export.Layer)))
                {
                    badge.ExportActive = true;
                }

                Badges[id] = badge;
            }
        }

        internal static Condition GetCondition(Member link)
        {
            if (link.Target == null ||
                !link.Enabled ||
                link.Role == null)
            {
                return Condition.Inactive;
            }

            if (link.Active == 0)
                return Condition.NoActive;

            if (link.Active > 1)
                return Condition.MultipleActive;

            return Condition.OneActive;
        }

        internal static bool LayersMatch(
            int linkLayer,
            int exportLayer)
        {
            return linkLayer == 0 ||
                   exportLayer == 0 ||
                   linkLayer == exportLayer;
        }

        // "Active" follows the same activity gates as the runtime scan.
        // This is intentionally independent of type and ID filtering.
        internal static bool IsSourceActive(Component source)
        {
            if (source == null ||
                !source.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (source is Behaviour behaviour)
            {
                return EditorApplication.isPlaying
                    ? behaviour.isActiveAndEnabled
                    : behaviour.enabled;
            }

            return true;
        }

        // Used by inspectors when the user changes a serialized property.
        // Reads the current registry directly rather than waiting for the next
        // shared half-second snapshot.
        internal static void CountLiveCandidates(
            WireRole role,
            int layer,
            out int total,
            out int active)
        {
            total = 0;
            active = 0;

            if (!Live || role == null)
                return;

            var entries = WireScope.Instance.GetEntries(role);

            for (int i = 0; i < entries.Count; ++i)
            {
                var entry = entries[i];

                if (!LayersMatch(layer, entry.Layer))
                    continue;

                Component source = entry.Source;

                if (source == null)
                    continue;

                ++total;

                if (IsSourceActive(source))
                    ++active;
            }
        }

        // A component, role, and layer identify a matching runtime export.
        // The registry deliberately does not disclose who owns its lease.
        internal static bool HasLiveExport(
            WireRole role,
            Component source,
            int layer)
        {
            if (!Live ||
                role == null ||
                source == null)
            {
                return false;
            }

            var entries = WireScope.Instance.GetEntries(role);

            for (int i = 0; i < entries.Count; ++i)
            {
                var entry = entries[i];

                if (entry.Source != null &&
                    entry.Source == source &&
                    entry.Layer == layer)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddRole(WireRole role)
        {
            if (role != null && roleSet.Add(role))
                Roles.Add(role);
        }

        private static void AddLayer(int layer)
        {
            if (layerSet.Add(layer))
                Layers.Add(layer);
        }

        private static int CompareRoles(
            WireRole left,
            WireRole right)
        {
            if (left == right)
                return 0;

            if (left == null)
                return 1;

            if (right == null)
                return -1;

            int nameComparison = string.Compare(
                left.name,
                right.name,
                StringComparison.OrdinalIgnoreCase);

            if (nameComparison != 0)
                return nameComparison;

            return left.GetEntityId().CompareTo(
                right.GetEntityId());
        }

        private static string GetPath(Transform transform)
        {
            if (transform == null)
                return "Missing GameObject";

            if (pathCache.TryGetValue(transform, out string cached))
                return cached;

            string result;

            if (transform.parent != null)
            {
                result =
                    GetPath(transform.parent) +
                    "/" +
                    transform.name;
            }
            else
            {
                Scene scene = transform.gameObject.scene;

                string sceneName =
                    string.IsNullOrEmpty(scene.name)
                        ? "Untitled"
                        : scene.name;

                result =
                    sceneName +
                    " / " +
                    transform.name;
            }

            pathCache[transform] = result;

            return result;
        }

        // Searches are explicit user actions. Selection changes do not alter
        // scene objects, prefab contents, serialized fields, or runtime state.
        internal static void FindByRole(
            WireRole role,
            bool findLinks)
        {
            if (role == null)
                return;

            RefreshNow();

            BeginSelection();

            var members = findLinks ? Links : Exports;

            for (int i = 0; i < members.Count; ++i)
            {
                var member = members[i];

                if (member.Role == role &&
                    member.Target != null)
                {
                    AddSelection(member.Target.gameObject);
                }
            }

            if (!findLinks && Live)
            {
                // Include providers registered directly by gameplay code.
                for (int i = 0; i < Candidates.Count; ++i)
                {
                    var candidate = Candidates[i];

                    if (candidate.Role == role &&
                        candidate.Source != null &&
                        !HasConfiguredExport(candidate))
                    {
                        AddSelection(
                            candidate.Source.gameObject);
                    }
                }
            }

            FinishSelection(
                findLinks
                    ? $"links using '{role.name}'"
                    : $"exports using '{role.name}'",
                role);
        }

        internal static void FindMatchingExports(Object[] selectedLinks)
        {
            if (selectedLinks == null || selectedLinks.Length == 0)
                return;

            RefreshNow();

            BeginSelection();

            for (int i = 0; i < selectedLinks.Length; ++i)
            {
                if (!(selectedLinks[i] is WireLink link) ||
                    link == null)
                {
                    continue;
                }

                using (var serialized = new SerializedObject(link))
                {
                    var role = serialized
                        .FindProperty("role")
                        .objectReferenceValue as WireRole;

                    int layer = serialized
                        .FindProperty("layer")
                        .intValue;

                    if (role == null)
                        continue;

                    // Include disabled configurations so the user can locate
                    // and fix providers that are not currently available.
                    for (int j = 0; j < Exports.Count; ++j)
                    {
                        var export = Exports[j];

                        if (export.Role == role &&
                            LayersMatch(layer, export.Layer) &&
                            export.Target != null)
                        {
                            AddSelection(
                                export.Target.gameObject);
                        }
                    }

                    if (!Live)
                        continue;

                    for (int j = 0; j < Candidates.Count; ++j)
                    {
                        var candidate = Candidates[j];

                        if (candidate.Role == role &&
                            LayersMatch(layer, candidate.Layer) &&
                            candidate.Source != null &&
                            !HasConfiguredExport(candidate))
                        {
                            AddSelection(
                                candidate.Source.gameObject);
                        }
                    }
                }
            }

            FinishSelection(
                "matching exports",
                selectedLinks[0]);
        }

        private static bool HasConfiguredExport(Candidate candidate)
        {
            for (int i = 0; i < Exports.Count; ++i)
            {
                var export = Exports[i];

                if (export.Role == candidate.Role &&
                    export.Source == candidate.Source &&
                    export.Layer == candidate.Layer)
                {
                    return true;
                }
            }

            return false;
        }

        private static void BeginSelection()
        {
            selectionSet.Clear();
            selectionBuffer.Clear();
        }

        private static void AddSelection(GameObject go)
        {
            if (go != null && selectionSet.Add(go))
                selectionBuffer.Add(go);
        }

        private static void FinishSelection(
            string description,
            Object context)
        {
            if (selectionBuffer.Count == 0)
            {
                Debug.LogWarning(
                    $"[Wire] No {description} found in the loaded scenes. " +
                    "Check the role, layer, and whether the provider exists.",
                    context);

                return;
            }

            // Unity's Selection API requires an array. Allocate only when
            // the user explicitly requests a search, never during refresh.
            Selection.objects = selectionBuffer.ToArray();

            EditorGUIUtility.PingObject(selectionBuffer[0]);

            Debug.Log(
                $"[Wire] Selected {selectionBuffer.Count} GameObjects " +
                $"with {description}.",
                context);
        }
    }
}
