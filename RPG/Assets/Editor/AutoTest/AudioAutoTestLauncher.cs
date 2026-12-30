using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class AudioAutoTestLauncher
{
    private const string HomeScenePath = "Assets/Scenes/Home Scene.unity";
    private const string PrefRestoreScene = "Dungeon_AudioBot_RestoreScene";
    private const string PrefWasRunning = "Dungeon_AudioBot_Running";

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string BackupDir => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "AudioSaveBackup");
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "audio_test_active.txt");
    private static string ReportPath => Path.Combine(ProjectRoot, "AuditBundles", "FullSFXAudit", "AudioAutoTest_Report.txt");

    static AudioAutoTestLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    public static void LaunchAudioAutoTest()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Already Playing", "Stop Play Mode first, then launch the Audio Test Bot.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // 1. Backup player's real save files cleanly so test run NEVER alters real progress
        BackupRealSaves();

        // 2. Remember previous scene & write flag file so AudioAutoTestBot auto-bootstraps
        string prevScene = EditorSceneManager.GetActiveScene().path;
        SessionState.SetString(PrefRestoreScene, prevScene);
        SessionState.SetBool(PrefWasRunning, true);

        Directory.CreateDirectory(Path.GetDirectoryName(ActiveFlagFile));
        File.WriteAllText(ActiveFlagFile, "1");

        // 3. Open Home Scene & enter Play Mode!
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HomeScenePath) != null)
            EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);

        Debug.Log("[AudioAutoTestLauncher] Starting Autonomous Play-Mode Audio Test Bot (real saves backed up safely)...");
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        if (!SessionState.GetBool(PrefWasRunning, false)) return;

        SessionState.SetBool(PrefWasRunning, false);

        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }

        // Restore player's real save files
        RestoreRealSaves();

        // Restore previous scene
        string prevScene = SessionState.GetString(PrefRestoreScene, "");
        if (!string.IsNullOrEmpty(prevScene) && AssetDatabase.LoadAssetAtPath<SceneAsset>(prevScene) != null)
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        if (File.Exists(ReportPath))
        {
            Debug.Log("[AudioAutoTestLauncher] Real saves restored! Opening AudioAutoTest_Report.txt -> " + ReportPath);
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
                    File.Delete(f); // Fresh start for the audio test run
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[AudioAutoTestLauncher] Save backup warning: " + ex.Message);
        }
    }

    public static void EmergencyRestoreAudioBackup()
    {
        SessionState.SetBool(PrefWasRunning, false);
        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }
        if (Directory.Exists(BackupDir))
            RestoreRealSaves();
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
            Debug.LogWarning("[AudioAutoTestLauncher] Save restore warning: " + ex.Message);
        }
    }
}