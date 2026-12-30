// Editor/WireAudit.cs
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Wire.Editor
{
    // Configuration auditing uses the same checks as the Wire Monitor.
    //
    // Audit Scene checks the currently loaded scenes together, including
    // additive scenes. In prefab edit mode it checks only the open prefab.
    //
    // Audit All Scenes checks each build scene independently. Projects that
    // intentionally depend on additive scenes or runtime-spawned providers
    // should review missing-export warnings in that context.
    public static class WireAudit
    {
        private const string SceneMenu =
            "Tools/Wire/Audit Scene";

        private const string AllScenesMenu =
            "Tools/Wire/Audit All Scenes";

        [MenuItem(SceneMenu)]
        public static void AuditScene()
        {
            WireEditorData.RefreshNow();

            string context;

            if (WireEditorData.InPrefabStage)
            {
                context = "Open prefab";

                Debug.LogWarning(
                    "[Wire] Prefab edit mode. External scene providers " +
                    "are not included in this audit.");
            }
            else if (WireEditorData.Live)
            {
                context = "Loaded scenes and live global connections";
            }
            else
            {
                context = "Loaded scenes";
            }

            LogCurrentResults(context, true);
        }

        [MenuItem(AllScenesMenu)]
        public static void AuditAllScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning(
                    "[Wire] Exit Play Mode before auditing all scenes.");

                return;
            }

            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                Debug.LogWarning(
                    "[Wire] Exit prefab edit mode before auditing all scenes.");

                return;
            }

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                Debug.LogWarning(
                    "[Wire] Wait for Unity to finish importing or compiling.");

                return;
            }

            // Never silently discard work. Saving is a deliberate user action.
            if (!CanRestoreCurrentSetup())
                return;

            var scenes = EditorBuildSettings.scenes;

            if (scenes.Length == 0)
            {
                Debug.LogWarning(
                    "[Wire] No scenes are listed in Build Settings.");

                return;
            }

            SceneSetup[] originalSetup =
                EditorSceneManager.GetSceneManagerSetup();

            int audited = 0;
            int problems = 0;
            int failed = 0;

            bool cancelled = false;
            bool restored = false;

            try
            {
                for (int i = 0; i < scenes.Length; ++i)
                {
                    string path = scenes[i].path;

                    if (string.IsNullOrEmpty(path))
                    {
                        ++failed;

                        Debug.LogWarning(
                            "[Wire] A scene in Build Settings has no path.");

                        continue;
                    }

                    if (!Application.isBatchMode)
                    {
                        bool stop =
                            EditorUtility.DisplayCancelableProgressBar(
                                "Wire — Audit All Scenes",
                                path,
                                (float)i / scenes.Length);

                        if (stop)
                        {
                            cancelled = true;
                            break;
                        }
                    }

                    try
                    {
                        // Include disabled build-scene entries too: the menu
                        // explicitly audits all scenes listed in Build Settings.
                        Scene scene = EditorSceneManager.OpenScene(
                            path,
                            OpenSceneMode.Single);

                        if (!scene.IsValid() || !scene.isLoaded)
                        {
                            ++failed;

                            Debug.LogError(
                                $"[Wire] Could not load scene: {path}");

                            continue;
                        }

                        WireEditorData.RefreshNow();

                        problems += LogCurrentResults(path, false);
                        ++audited;

                        // An ExecuteAlways script may unexpectedly change a
                        // scene after loading. Never discard those changes
                        // silently by opening the next scene.
                        if (scene.isDirty)
                        {
                            Debug.LogWarning(
                                $"[Wire] Opening {path} caused unsaved changes. " +
                                "The audit has stopped. Review those changes " +
                                "before restoring the original scene setup.");

                            cancelled = true;
                            break;
                        }
                    }
                    catch (Exception exception)
                    {
                        ++failed;

                        Debug.LogError(
                            $"[Wire] Failed to audit {path}.\n{exception}");

                        if (HasDirtyScene())
                        {
                            cancelled = true;
                            break;
                        }
                    }
                }
            }
            finally
            {
                if (!Application.isBatchMode)
                    EditorUtility.ClearProgressBar();

                try
                {
                    bool canRestore = !HasDirtyScene();

                    if (!canRestore && !Application.isBatchMode)
                    {
                        canRestore =
                            EditorSceneManager
                                .SaveCurrentModifiedScenesIfUserWantsTo();
                    }

                    if (canRestore)
                    {
                        EditorSceneManager.RestoreSceneManagerSetup(
                            originalSetup);

                        restored = true;
                    }
                    else
                    {
                        Debug.LogWarning(
                            "[Wire] The original scene setup was not restored " +
                            "because the current scene has unsaved changes.");
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogError(
                        "[Wire] Could not restore the original scene setup.\n" +
                        exception);
                }
                finally
                {
                    WireEditorData.RefreshNow();
                }
            }

            string summary =
                $"[Wire] All-scenes audit " +
                $"{(cancelled ? "stopped" : "complete")}: " +
                $"{audited} scenes checked, {problems} problems, " +
                $"{failed} scene-loading failures. " +
                $"Original scene setup " +
                $"{(restored ? "restored" : "not restored")}.";

            if (problems > 0 || failed > 0 || !restored)
                Debug.LogWarning(summary);
            else
                Debug.Log(summary);
        }

        [MenuItem(AllScenesMenu, true)]
        private static bool ValidateAllScenes()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode &&
                   !EditorApplication.isCompiling &&
                   !EditorApplication.isUpdating &&
                   PrefabStageUtility.GetCurrentPrefabStage() == null;
        }

        private static int LogCurrentResults(
            string context,
            bool logSuccess)
        {
            var problems = WireEditorData.Problems;

            for (int i = 0; i < problems.Count; ++i)
            {
                var problem = problems[i];

                string roleName = problem.Role != null
                    ? problem.Role.name
                    : "No role";

                string message =
                    $"[Wire] {context}\n" +
                    $"{problem.Path}\n" +
                    $"Role: {roleName} | Layer: {problem.Layer}\n" +
                    problem.Message;

                Debug.LogWarning(message, problem.Target);
            }

            string summary =
                $"[Wire] {context}: " +
                $"{WireEditorData.Links.Count} links, " +
                $"{WireEditorData.Exports.Count} configured exports, " +
                $"{WireEditorData.Roles.Count} roles, " +
                $"{problems.Count} problems.";

            if (problems.Count > 0)
                Debug.LogWarning(summary);
            else if (logSuccess)
                Debug.Log(summary);

            return problems.Count;
        }

        private static bool CanRestoreCurrentSetup()
        {
            if (SceneManager.sceneCount == 0)
            {
                Debug.LogWarning(
                    "[Wire] Open a saved scene before auditing all scenes.");

                return false;
            }

            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (!scene.IsValid())
                    continue;

                if (scene.isDirty)
                {
                    Debug.LogWarning(
                        $"[Wire] Save changes to '{scene.name}' before " +
                        "auditing all scenes. No scenes were changed.");

                    return false;
                }

                if (string.IsNullOrEmpty(scene.path))
                {
                    Debug.LogWarning(
                        "[Wire] Save or close the untitled scene before " +
                        "auditing all scenes. No scenes were changed.");

                    return false;
                }
            }

            return true;
        }

        private static bool HasDirtyScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; ++i)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (scene.IsValid() && scene.isDirty)
                    return true;
            }

            return false;
        }
    }
}
