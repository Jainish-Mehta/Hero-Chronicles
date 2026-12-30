using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ColliderLeakTestLauncher
{
    private const string SinglePlayerScenePath = "Assets/Scenes/SinglePlayerScene.unity";
    private const string PrefRestoreScene = "Dungeon_ColliderBot_RestoreScene";
    private const string PrefWasRunning = "Dungeon_ColliderBot_Running";

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string BackupDir => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "ColliderSaveBackup");
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "collider_test_active.txt");
    private static string ReportPath => Path.Combine(ProjectRoot, "AuditBundles", "ColliderLeakTest", "ColliderLeakTest_Report.txt");

    static ColliderLeakTestLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    public static void LaunchColliderLeakTest()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Already Playing", "Stop Play Mode first, then launch the Collider Leak Test Bot.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        BackupRealSaves();

        string prevScene = EditorSceneManager.GetActiveScene().path;
        SessionState.SetString(PrefRestoreScene, prevScene);
        SessionState.SetBool(PrefWasRunning, true);

        Directory.CreateDirectory(Path.GetDirectoryName(ActiveFlagFile));
        File.WriteAllText(ActiveFlagFile, "1");

        // If the user currently has the Temp Sealed Test Scene open, test THAT scene directly!
        bool isTempTestScene = !string.IsNullOrEmpty(prevScene) &&
                               prevScene.IndexOf("_TempColliderTest", StringComparison.OrdinalIgnoreCase) >= 0;

        if (!isTempTestScene && AssetDatabase.LoadAssetAtPath<SceneAsset>(SinglePlayerScenePath) != null)
            EditorSceneManager.OpenScene(SinglePlayerScenePath, OpenSceneMode.Single);

        Debug.Log($"[ColliderLeakTestLauncher] Starting Collider Reachability & Leak Bot on '{EditorSceneManager.GetActiveScene().path}'...");
        EditorApplication.isPlaying = true;
    }

    public static void EmergencyRestoreBackup()
    {
        SessionState.SetBool(PrefWasRunning, false);
        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }
        if (Directory.Exists(BackupDir))
            RestoreRealSaves();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (!SessionState.GetBool(PrefWasRunning, false)) return;

        SessionState.SetBool(PrefWasRunning, false);
        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }

        RestoreRealSaves();

        string prevScene = SessionState.GetString(PrefRestoreScene, "");
        if (!string.IsNullOrEmpty(prevScene) && AssetDatabase.LoadAssetAtPath<SceneAsset>(prevScene) != null)
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        if (File.Exists(ReportPath))
        {
            Debug.Log("[ColliderLeakTestLauncher] Real saves restored! Opening ColliderLeakTest_Report.txt -> " + ReportPath);
            EditorUtility.RevealInFinder(ReportPath);
        }
    }

    private static void BackupRealSaves()
    {
        try
        {
            if (Directory.Exists(BackupDir)) Directory.Delete(BackupDir, true);
            Directory.CreateDirectory(BackupDir);

            string pDir = Application.persistentDataPath;
            if (Directory.Exists(pDir))
            {
                foreach (string f in Directory.GetFiles(pDir, "*.json"))
                {
                    File.Copy(f, Path.Combine(BackupDir, Path.GetFileName(f)), true);
                    File.Delete(f);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ColliderLeakTestLauncher] Save backup warning: " + ex.Message);
        }
    }

    private static void RestoreRealSaves()
    {
        try
        {
            string pDir = Application.persistentDataPath;
            if (Directory.Exists(pDir))
            {
                foreach (string f in Directory.GetFiles(pDir, "*.json"))
                    File.Delete(f);
            }

            if (Directory.Exists(BackupDir))
            {
                foreach (string f in Directory.GetFiles(BackupDir, "*.json"))
                    File.Copy(f, Path.Combine(pDir, Path.GetFileName(f)), true);
                Directory.Delete(BackupDir, true);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[ColliderLeakTestLauncher] Save restore warning: " + ex.Message);
        }
    }
}