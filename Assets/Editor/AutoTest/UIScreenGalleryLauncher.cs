using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class UIScreenGalleryLauncher
{
    private const string HomeScenePath = "Assets/Scenes/Home Scene.unity";
    private const string PrefRestoreScene = "Dungeon_UIGallery_RestoreScene";
    private const string PrefWasRunning = "Dungeon_UIGallery_Running";

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string BackupDir => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "UIGallerySaveBackup");
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "ui_gallery_active.txt");
    private static string OutputDir => Path.Combine(ProjectRoot, "AuditBundles", "UIScreenGallery");
    private static string GalleryHtmlPath => Path.Combine(OutputDir, "INDEX_UI_Gallery.html");

    static UIScreenGalleryLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    public static void LaunchUIScreenGallery()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Already Playing", "Stop Play Mode first, then launch the UI Screen Gallery Exporter.", "OK");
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

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HomeScenePath) != null)
            EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);

        Debug.Log("[UIScreenGalleryLauncher] Launching Play-Mode UI Screen Gallery Bot (real saves safely backed up)...");
        EditorApplication.isPlaying = true;
    }

    public static void OpenGalleryFolder()
    {
        Directory.CreateDirectory(OutputDir);
        if (File.Exists(GalleryHtmlPath))
            EditorUtility.RevealInFinder(GalleryHtmlPath);
        else
            EditorUtility.RevealInFinder(OutputDir);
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

        if (File.Exists(GalleryHtmlPath))
        {
            Debug.Log("[UIScreenGalleryLauncher] Real saves restored! UI Screen Gallery ready -> " + GalleryHtmlPath);
            EditorUtility.RevealInFinder(GalleryHtmlPath);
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
            Debug.LogWarning("[UIScreenGalleryLauncher] Save backup warning: " + ex.Message);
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
            Debug.LogWarning("[UIScreenGalleryLauncher] Save restore warning: " + ex.Message);
        }
    }
}