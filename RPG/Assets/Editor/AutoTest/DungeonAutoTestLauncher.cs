using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class DungeonAutoTestLauncher
{
    private const string TempSceneFolder = "Assets/_AutoTestTemp";
    private const string RealHomeScene = "Assets/Scenes/Home Scene.unity";
    private const string RealSinglePlayerScene = "Assets/Scenes/SinglePlayerScene.unity";
    private const string TempHomeScene = "Assets/_AutoTestTemp/Home Scene.unity";
    private const string TempSinglePlayerScene = "Assets/_AutoTestTemp/SinglePlayerScene.unity";

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string BackupDir => Path.Combine(ProjectRoot, "Library", "AutoTestBackup");
    private static string ActiveRunFile => Path.Combine(BackupDir, "active_run.txt");
    private static string BuildSettingsBackupFile => Path.Combine(BackupDir, "build_settings_backup.json");
    private static string SaveBackupFile => Path.Combine(BackupDir, "hero_chronicles_save_backup.json");
    private static string PrefsBackupFile => Path.Combine(BackupDir, "prefs_backup.json");

    [Serializable]
    private class BuildSceneEntry
    {
        public string path;
        public bool enabled;
    }

    [Serializable]
    private class BuildSettingsBackup
    {
        public string previousOpenScene = "";
        public List<BuildSceneEntry> scenes = new List<BuildSceneEntry>();
    }

    [Serializable]
    private class PrefBackup
    {
        public bool hadSaveFile;
        public bool hadCyclePref;
        public string cyclePrefValue;
        public bool hadQuickUsePref;
        public string quickUsePrefValue;
        public List<string> waypointKeys = new List<string>();
        public List<int> waypointVals = new List<int>();
    }

    static DungeonAutoTestLauncher()
    {
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;

        // Crash-safe recovery: if Editor reopened while a temp backup still exists and we're in Edit Mode, restore cleanly!
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(BuildSettingsBackupFile))
            {
                Debug.Log("[DungeonAutoTestLauncher] Recovering original scenes, BuildSettings & save from interrupted Auto-Test...");
                RestoreEverythingAfterRun(openReportFolder: false);
            }
        };
    }

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run 1 of 3: Home, Combat, Skills, Bag, Shops, Merchants + Starter Quests", priority = 1)]
    public static void StartRun1() => LaunchIsolatedRun(1, startOnHomeScene: true);

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run 2 of 3: Tree UI, Locks, FIFO, Guided Escorts (Cedric + Mira) + Waypoints", priority = 2)]
    public static void StartRun2() => LaunchIsolatedRun(2, startOnHomeScene: false);

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run 3 of 3: Outer Quests, Solo Elites, Boss Arena, Death + Save-Reload 100%", priority = 3)]
    public static void StartRun3() => LaunchIsolatedRun(3, startOnHomeScene: false);

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run Audio Test Bot: All 33 SFX, UI Clicks, Footsteps, Weapons + Magic", priority = 4)]
    public static void StartAudioBot() => AudioAutoTestLauncher.LaunchAudioAutoTest();

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run Collider Leak Test Bot: Full Map, 7 Islands + All Bridges", priority = 5)]
    public static void StartColliderLeakBot() => ColliderLeakTestLauncher.LaunchColliderLeakTest();

    [MenuItem("Hero Chronicles/Auto-Test Suite/Run UI Screen Gallery Bot: Capture ALL Menus, Tabs + Modals", priority = 6)]
    public static void StartUIScreenGallery() => UIScreenGalleryLauncher.LaunchUIScreenGallery();

    [MenuItem("Hero Chronicles/Auto-Test Suite/Open SFX Soundboard + Bug Scanner Window", priority = 7)]
    public static void OpenSfxTesterWindow() => SFXAuditTesterWindow.OpenWindow();

    [MenuItem("Hero Chronicles/Auto-Test Suite/Open Auto-Test Reports Folder", priority = 20)]
    public static void OpenReportsFolder()
    {
        string dir = Path.Combine(ProjectRoot, "AuditBundles", "AutoTestReports");
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }

    [MenuItem("Hero Chronicles/Auto-Test Suite/Open Audio Test Reports Folder", priority = 21)]
    public static void OpenAudioReportsFolder()
    {
        string dir = Path.Combine(ProjectRoot, "AuditBundles", "FullSFXAudit");
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }

    [MenuItem("Hero Chronicles/Auto-Test Suite/Open Collider Leak Reports Folder", priority = 22)]
    public static void OpenColliderReportsFolder()
    {
        string dir = Path.Combine(ProjectRoot, "AuditBundles", "ColliderLeakTest");
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }

    [MenuItem("Hero Chronicles/Auto-Test Suite/Open UI Screen Gallery Folder", priority = 23)]
    public static void OpenUIGalleryFolder() => UIScreenGalleryLauncher.OpenGalleryFolder();

    [MenuItem("Hero Chronicles/Auto-Test Suite/Emergency Restore Real Scenes + Save", priority = 24)]
    public static void EmergencyRestore()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        RestoreEverythingAfterRun(openReportFolder: false);
        AudioAutoTestLauncher.EmergencyRestoreAudioBackup();
        ColliderLeakTestLauncher.EmergencyRestoreBackup();
        UIScreenGalleryLauncher.EmergencyRestoreBackup();
        EditorUtility.DisplayDialog("Restored", "Original scenes, BuildSettings, and real save file have been restored.", "OK");
    }

    [MenuItem("Hero Chronicles/Auto-Test Suite/Cleanup + Remove Auto-Test Suite", priority = 40)]
    public static void UninstallSuite()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before removing the Auto-Test Suite.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Remove Auto-Test Suite?",
            "This will restore any active backup and delete:\n- Assets/Editor/AutoTest/\n- Assets/Scripts/AutoTest/\n\nYour real scenes, saves, and exported reports in AuditBundles/AutoTestReports/ will NOT be deleted.",
            "Remove", "Cancel"))
        {
            return;
        }

        if (File.Exists(BuildSettingsBackupFile))
            RestoreEverythingAfterRun(openReportFolder: false);
        AudioAutoTestLauncher.EmergencyRestoreAudioBackup();
        ColliderLeakTestLauncher.EmergencyRestoreBackup();

        if (AssetDatabase.IsValidFolder(TempSceneFolder))
            AssetDatabase.DeleteAsset(TempSceneFolder);
        if (AssetDatabase.IsValidFolder("Assets/Scripts/AutoTest"))
            AssetDatabase.DeleteAsset("Assets/Scripts/AutoTest");
        if (AssetDatabase.IsValidFolder("Assets/Editor/AutoTest"))
            AssetDatabase.DeleteAsset("Assets/Editor/AutoTest");

        AssetDatabase.Refresh();
        Debug.Log("[DungeonAutoTestLauncher] Auto-Test Suite removed cleanly.");
    }

    private static void LaunchIsolatedRun(int runNumber, bool startOnHomeScene)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Already Playing", "Stop Play Mode before starting an Auto-Test run.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (!File.Exists(RealHomeScene) || !File.Exists(RealSinglePlayerScene))
        {
            EditorUtility.DisplayDialog("Missing Scenes", "Expected both:\n- " + RealHomeScene + "\n- " + RealSinglePlayerScene, "OK");
            return;
        }

        try
        {
            Directory.CreateDirectory(BackupDir);

            // 1. Backup real EditorBuildSettings & current open scene
            if (!File.Exists(BuildSettingsBackupFile))
            {
                var bsBackup = new BuildSettingsBackup();
                bsBackup.previousOpenScene = EditorSceneManager.GetActiveScene().path;
                var currentScenes = EditorBuildSettings.scenes;
                for (int i = 0; i < currentScenes.Length; i++)
                {
                    bsBackup.scenes.Add(new BuildSceneEntry
                    {
                        path = currentScenes[i].path,
                        enabled = currentScenes[i].enabled
                    });
                }
                File.WriteAllText(BuildSettingsBackupFile, JsonUtility.ToJson(bsBackup, true), new UTF8Encoding(false));
            }

            // 2. Backup real Save file & gameplay PlayerPrefs
            BackupPlayerSaveAndPrefs();

            // 3. Create 100% isolated copies of BOTH scenes under Assets/_AutoTestTemp/
            if (AssetDatabase.IsValidFolder(TempSceneFolder))
                AssetDatabase.DeleteAsset(TempSceneFolder);

            AssetDatabase.CreateFolder("Assets", "_AutoTestTemp");
            if (!AssetDatabase.CopyAsset(RealHomeScene, TempHomeScene))
                throw new Exception("Failed to copy " + RealHomeScene);
            if (!AssetDatabase.CopyAsset(RealSinglePlayerScene, TempSinglePlayerScene))
                throw new Exception("Failed to copy " + RealSinglePlayerScene);
            AssetDatabase.Refresh();

            // 4. Point EditorBuildSettings strictly at the isolated temp scene copies
            var tempBuildScenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(TempHomeScene, true),
                new EditorBuildSettingsScene(TempSinglePlayerScene, true)
            };
            EditorBuildSettings.scenes = tempBuildScenes.ToArray();

            // 5. Clear test save & PlayerPrefs so the run starts cleanly
            ClearTestSaveAndPrefs();

            // 6. Write active run flag for runtime bot
            File.WriteAllText(ActiveRunFile, runNumber.ToString(), new UTF8Encoding(false));

            // 7. Open starting isolated scene copy & enter Play Mode!
            string entryScene = startOnHomeScene ? TempHomeScene : TempSinglePlayerScene;
            EditorSceneManager.OpenScene(entryScene, OpenSceneMode.Single);

            Debug.Log("[DungeonAutoTestLauncher] Starting isolated Auto-Test Run " + runNumber + "/3 on temp copies (" + entryScene + "). Do not touch controls!");
            EditorApplication.isPlaying = true;
        }
        catch (Exception ex)
        {
            Debug.LogError("[DungeonAutoTestLauncher] Failed launching Auto-Test: " + ex);
            RestoreEverythingAfterRun(openReportFolder: false);
            EditorUtility.DisplayDialog("Auto-Test Launch Failed", ex.Message, "OK");
        }
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && File.Exists(BuildSettingsBackupFile))
        {
            bool completedNormally = !File.Exists(ActiveRunFile);
            RestoreEverythingAfterRun(openReportFolder: completedNormally);
        }
    }

    private static void BackupPlayerSaveAndPrefs()
    {
        if (File.Exists(PrefsBackupFile)) return;

        var pb = new PrefBackup();

        string savePath = SaveSystem.SaveFilePath;
        if (File.Exists(savePath))
        {
            pb.hadSaveFile = true;
            File.Copy(savePath, SaveBackupFile, overwrite: true);
        }

        if (PlayerPrefs.HasKey(GameCycleManager.CyclePrefKey))
        {
            pb.hadCyclePref = true;
            pb.cyclePrefValue = PlayerPrefs.GetString(GameCycleManager.CyclePrefKey, "");
        }

        if (PlayerPrefs.HasKey(QuickUseSlotUI.EquippedPrefKey))
        {
            pb.hadQuickUsePref = true;
            pb.quickUsePrefValue = PlayerPrefs.GetString(QuickUseSlotUI.EquippedPrefKey, "");
        }

        // Capture any unlocked waypoint prefs from the real scene
        string[] knownWpIds = DiscoverAllWaypointPrefKeys();
        for (int i = 0; i < knownWpIds.Length; i++)
        {
            string k = knownWpIds[i];
            if (PlayerPrefs.HasKey(k))
            {
                pb.waypointKeys.Add(k);
                pb.waypointVals.Add(PlayerPrefs.GetInt(k, 0));
            }
        }

        File.WriteAllText(PrefsBackupFile, JsonUtility.ToJson(pb, true), new UTF8Encoding(false));
    }

    private static void ClearTestSaveAndPrefs()
    {
        try
        {
            if (File.Exists(SaveSystem.SaveFilePath)) File.Delete(SaveSystem.SaveFilePath);
            string tmp = SaveSystem.SaveFilePath + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
        }
        catch { }

        PlayerPrefs.DeleteKey(GameCycleManager.CyclePrefKey);
        PlayerPrefs.DeleteKey(QuickUseSlotUI.EquippedPrefKey);

        string[] wpKeys = DiscoverAllWaypointPrefKeys();
        for (int i = 0; i < wpKeys.Length; i++)
            PlayerPrefs.DeleteKey(wpKeys[i]);

        PlayerPrefs.Save();
    }

    private static string[] DiscoverAllWaypointPrefKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Dungeon_WP_TeleportationPoint",
            "Dungeon_WP_TeleportationPoint (1)",
            "Dungeon_WP_TeleportationPoint (2)",
            "Dungeon_WP_TeleportationPoint (3)",
            "Dungeon_WP_TeleportationPoint (4)"
        };

        // Also scan SinglePlayerScene YAML for waypointId values so every waypoint key is backed up & cleared
        try
        {
            if (File.Exists(RealSinglePlayerScene))
            {
                string raw = File.ReadAllText(RealSinglePlayerScene);
                var matches = System.Text.RegularExpressions.Regex.Matches(raw, @"(?m)^\s*waypointId:\s*(.+?)\s*$");
                foreach (System.Text.RegularExpressions.Match m in matches)
                {
                    string val = m.Groups[1].Value.Trim().Trim('\'', '"');
                    if (!string.IsNullOrEmpty(val))
                        keys.Add("Dungeon_WP_" + val);
                }
            }
        }
        catch { }

        var arr = new string[keys.Count];
        keys.CopyTo(arr);
        return arr;
    }

    private static void RestoreEverythingAfterRun(bool openReportFolder)
    {
        try
        {
            if (File.Exists(ActiveRunFile))
                File.Delete(ActiveRunFile);

            // 1. Restore original EditorBuildSettings
            string prevScene = RealSinglePlayerScene;
            if (File.Exists(BuildSettingsBackupFile))
            {
                BuildSettingsBackup b = JsonUtility.FromJson<BuildSettingsBackup>(File.ReadAllText(BuildSettingsBackupFile));
                if (b != null)
                {
                    if (!string.IsNullOrEmpty(b.previousOpenScene) && File.Exists(b.previousOpenScene))
                        prevScene = b.previousOpenScene;

                    if (b.scenes != null && b.scenes.Count > 0)
                    {
                        var restored = new EditorBuildSettingsScene[b.scenes.Count];
                        for (int i = 0; i < b.scenes.Count; i++)
                            restored[i] = new EditorBuildSettingsScene(b.scenes[i].path, b.scenes[i].enabled);
                        EditorBuildSettings.scenes = restored;
                    }
                }
                File.Delete(BuildSettingsBackupFile);
            }

            // 2. Re-open real scene BEFORE deleting Assets/_AutoTestTemp/
            if (File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            // 3. Delete isolated scene copies
            if (AssetDatabase.IsValidFolder(TempSceneFolder))
            {
                AssetDatabase.DeleteAsset(TempSceneFolder);
                AssetDatabase.Refresh();
            }

            // 4. Restore real Save file & PlayerPrefs
            ClearTestSaveAndPrefs();
            if (File.Exists(PrefsBackupFile))
            {
                PrefBackup pb = JsonUtility.FromJson<PrefBackup>(File.ReadAllText(PrefsBackupFile));
                if (pb != null)
                {
                    if (pb.hadSaveFile && File.Exists(SaveBackupFile))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(SaveSystem.SaveFilePath));
                        File.Copy(SaveBackupFile, SaveSystem.SaveFilePath, overwrite: true);
                    }
                    if (pb.hadCyclePref)
                        PlayerPrefs.SetString(GameCycleManager.CyclePrefKey, pb.cyclePrefValue ?? "");
                    if (pb.hadQuickUsePref)
                        PlayerPrefs.SetString(QuickUseSlotUI.EquippedPrefKey, pb.quickUsePrefValue ?? "");
                    if (pb.waypointKeys != null && pb.waypointVals != null)
                    {
                        int n = Mathf.Min(pb.waypointKeys.Count, pb.waypointVals.Count);
                        for (int i = 0; i < n; i++)
                            PlayerPrefs.SetInt(pb.waypointKeys[i], pb.waypointVals[i]);
                    }
                    PlayerPrefs.Save();
                }
                File.Delete(PrefsBackupFile);
            }
            if (File.Exists(SaveBackupFile)) File.Delete(SaveBackupFile);

            Debug.Log("[DungeonAutoTestLauncher] Restored real scenes, EditorBuildSettings, and player save cleanly.");

            if (openReportFolder)
            {
                string reportsDir = Path.Combine(ProjectRoot, "AuditBundles", "AutoTestReports");
                if (Directory.Exists(reportsDir))
                    EditorUtility.RevealInFinder(reportsDir);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[DungeonAutoTestLauncher] Restore warning: " + ex);
        }
    }
}