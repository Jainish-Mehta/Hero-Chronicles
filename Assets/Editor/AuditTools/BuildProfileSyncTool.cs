using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

/// <summary>
/// Permanent Unity 6 Build Profile, Active Platform, Scene List & Branding Sync Tool for Hero Chronicles.
/// Fetches all Build Profiles matching the active platform (and all project profiles),
/// fixes Global + Profile Scene Lists (Home Scene -> SinglePlayerScene), clears stale Dungeon/RPG
/// PlayerSettings overrides, and syncs Hero Chronicles naming, version, package IDs, and app icons.
/// </summary>
[InitializeOnLoad]
public class BuildProfileSyncTool : EditorWindow
{
    private const string AutoFixSessionKey = "HeroChronicles_BuildProfileAutoSync_v2_JStudios";

    public const string TargetCompanyName = "JStudios";
    public const string TargetProductName = "Hero Chronicles";
    public const string TargetVersion     = "0.0.2";
    public const string TargetPackageId   = "com.JStudios.HeroChronicles";

    private static readonly string[] RequiredScenes =
    {
        "Assets/Scenes/Home Scene.unity",
        "Assets/Scenes/SinglePlayerScene.unity"
    };

    private const string IconFgPath     = "Assets/UI Elements/AppIcons/HeroChronicles_Icon_Foreground.png";
    private const string IconBgPath     = "Assets/UI Elements/AppIcons/HeroChronicles_Icon_Background.png";
    private const string IconLegacyPath = "Assets/UI Elements/AppIcons/HeroChronicles_Icon_Legacy.png";

    private class ProfileInfo
    {
        public BuildProfile profile;
        public string assetPath;
        public string name;
        public BuildTarget buildTarget;
        public bool matchesActivePlatform;
        public bool isActiveProfile;
        public string[] scenePaths;
        public bool hasStaleScenes;
        public bool hasPlayerSettingsOverride;
        public bool hasStaleBranding;
        public string statusSummary;
    }

    private readonly List<ProfileInfo> fetchedProfiles = new List<ProfileInfo>();
    private Vector2 scrollPos;
    private string lastReport = "";
    private bool showAllPlatforms = true;

    static BuildProfileSyncTool()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(AutoFixSessionKey, false)) return;
            SessionState.SetBool(AutoFixSessionKey, true);

            // Auto-run once on install/first compile to fix stale scenes, naming & overrides immediately
            string report = RunFullSync(activePlatformOnly: false, showDialog: false);
            Debug.Log("[BuildProfileSyncTool] Auto-sync completed:\n" + report);
        };
    }

    [MenuItem("Hero Chronicles/Audit Tools/Build Profiles & Active Platform Sync", priority = 5)]
    public static void OpenWindow()
    {
        var win = GetWindow<BuildProfileSyncTool>("Build Profile Sync");
        win.minSize = new Vector2(640f, 520f);
        win.RefreshFetch();
        win.Show();
    }

    [MenuItem("Hero Chronicles/Audit Tools/Quick Fix Active Platform Build Profiles", priority = 6)]
    public static void SyncActivePlatformInteractive()
    {
        RunFullSync(activePlatformOnly: true, showDialog: true);
    }

    [MenuItem("Hero Chronicles/Audit Tools/Quick Fix ALL Build Profiles (Android + Windows)", priority = 7)]
    public static void SyncAllPlatformsInteractive()
    {
        RunFullSync(activePlatformOnly: false, showDialog: true);
    }

    private void OnEnable()
    {
        RefreshFetch();
    }

    private void OnFocus()
    {
        RefreshFetch();
    }

    private void RefreshFetch()
    {
        fetchedProfiles.Clear();
        BuildTarget activeTarget = EditorUserBuildSettings.activeBuildTarget;
        BuildProfile activeProfile = GetActiveBuildProfileSafe();

        foreach (BuildProfile bp in FindAllBuildProfiles())
        {
            if (bp == null) continue;
            string path = AssetDatabase.GetAssetPath(bp);
            BuildTarget bt = ReadProfileBuildTarget(bp);
            string[] scenes = ReadProfileScenePaths(bp);
            bool hasPsOverride = HasPlayerSettingsOverride(bp, path, out bool staleBrand);
            bool staleScenes = AreScenesStale(scenes);

            var info = new ProfileInfo
            {
                profile = bp,
                assetPath = path,
                name = bp.name,
                buildTarget = bt,
                matchesActivePlatform = (bt == activeTarget),
                isActiveProfile = (activeProfile != null && activeProfile == bp),
                scenePaths = scenes,
                hasStaleScenes = staleScenes,
                hasPlayerSettingsOverride = hasPsOverride,
                hasStaleBranding = staleBrand
            };

            List<string> issues = new List<string>();
            if (staleScenes) issues.Add("Stale/Missing Scenes");
            if (staleBrand) issues.Add("Stale Dungeon/RPG Override");
            else if (hasPsOverride) issues.Add("Local PlayerSettings Override");

            info.statusSummary = issues.Count == 0
                ? "CLEAN (Matches Hero Chronicles + Home/SinglePlayer)"
                : "NEEDS FIX: " + string.Join(", ", issues);

            fetchedProfiles.Add(info);
        }

        // Sort: Active profile first, then matching active platform, then alphabetical
        fetchedProfiles.Sort((a, b) =>
        {
            int c = b.isActiveProfile.CompareTo(a.isActiveProfile);
            if (c != 0) return c;
            c = b.matchesActivePlatform.CompareTo(a.matchesActivePlatform);
            if (c != 0) return c;
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });

        Repaint();
    }

    private void OnGUI()
    {
        BuildTarget activeTarget = EditorUserBuildSettings.activeBuildTarget;
        BuildProfile activeProfile = GetActiveBuildProfileSafe();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Hero Chronicles - Build Profiles & Active Platform Sync", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            $"Active Platform: {activeTarget}\n" +
            $"Active Build Profile: {(activeProfile != null ? activeProfile.name : "(Platform Default / None)")}\n" +
            $"Global PlayerSettings: {PlayerSettings.companyName} / {PlayerSettings.productName} v{PlayerSettings.bundleVersion}",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Fetch Active Platform Profiles", GUILayout.Height(28)))
        {
            RefreshFetch();
            lastReport = BuildFetchSummary(activeTarget);
        }
        if (GUILayout.Button("Fix Active Platform Profiles", GUILayout.Height(28)))
        {
            lastReport = RunFullSync(activePlatformOnly: true, showDialog: true);
            RefreshFetch();
        }
        if (GUILayout.Button("Fix ALL Profiles (Android + Win)", GUILayout.Height(28)))
        {
            lastReport = RunFullSync(activePlatformOnly: false, showDialog: true);
            RefreshFetch();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open Prefab Override Sync (Pre-Build)", GUILayout.Height(24)))
        {
            OpenPrefabOverrideSyncSafe();
        }
        if (GUILayout.Button("Open Unity Build Profiles Window", GUILayout.Height(24)))
        {
            EditorApplication.ExecuteMenuItem("File/Build Profiles");
        }
        showAllPlatforms = GUILayout.Toggle(showAllPlatforms, "Show All Platforms", "Button", GUILayout.Width(140), GUILayout.Height(24));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        // Global Scene List Card
        EditorGUILayout.LabelField("Global Scene List (EditorBuildSettings)", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical("box");
        EditorBuildSettingsScene[] globalScenes = EditorBuildSettings.scenes;
        if (globalScenes == null || globalScenes.Length == 0)
        {
            EditorGUILayout.LabelField("  [EMPTY] No scenes in Global Scene List.");
        }
        else
        {
            for (int i = 0; i < globalScenes.Length; i++)
            {
                string mark = globalScenes[i].enabled ? "[ON] " : "[OFF]";
                EditorGUILayout.LabelField($"  {i}: {mark} {globalScenes[i].path}");
            }
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(6);
        int activeMatchCount = 0;
        foreach (var p in fetchedProfiles) if (p.matchesActivePlatform) activeMatchCount++;
        EditorGUILayout.LabelField(
            $"Fetched Build Profiles ({activeMatchCount} matching active platform '{activeTarget}', {fetchedProfiles.Count} total)",
            EditorStyles.boldLabel);

        if (fetchedProfiles.Count == 0)
        {
            EditorGUILayout.HelpBox("No BuildProfile assets found under Assets/.", MessageType.Warning);
        }
        else
        {
            foreach (ProfileInfo info in fetchedProfiles)
            {
                if (!showAllPlatforms && !info.matchesActivePlatform) continue;

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                string badge = info.isActiveProfile
                    ? "[ACTIVE PROFILE]"
                    : (info.matchesActivePlatform ? "[ACTIVE PLATFORM]" : "[OTHER PLATFORM]");
                EditorGUILayout.LabelField($"{badge} {info.name} ({info.buildTarget})", EditorStyles.boldLabel);
                if (GUILayout.Button("Select", GUILayout.Width(65)))
                {
                    Selection.activeObject = info.profile;
                    EditorGUIUtility.PingObject(info.profile);
                }
                if (GUILayout.Button("Fix This", GUILayout.Width(75)))
                {
                    StringBuilder sb = new StringBuilder();
                    SyncGlobalSettingsAndIcons(sb);
                    FixSingleProfile(info.profile, sb);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                    lastReport = sb.ToString();
                    RefreshFetch();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField("Path: " + info.assetPath, EditorStyles.miniLabel);

                Color prevCol = GUI.contentColor;
                GUI.contentColor = (info.hasStaleScenes || info.hasStaleBranding || info.hasPlayerSettingsOverride)
                    ? new Color(1f, 0.55f, 0.45f)
                    : new Color(0.55f, 0.95f, 0.60f);
                EditorGUILayout.LabelField("Status: " + info.statusSummary, EditorStyles.boldLabel);
                GUI.contentColor = prevCol;

                string scText = (info.scenePaths == null || info.scenePaths.Length == 0)
                    ? "(Inherits Global Scene List)"
                    : string.Join("  ->  ", info.scenePaths);
                EditorGUILayout.LabelField("Scenes: " + scText, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.EndVertical();
            }
        }

        if (!string.IsNullOrEmpty(lastReport))
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Last Sync / Fetch Report", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(lastReport, GUILayout.MinHeight(110));
        }

        EditorGUILayout.EndScrollView();
    }

    private string BuildFetchSummary(BuildTarget activeTarget)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"Fetched Build Profiles for Active Platform: {activeTarget}");
        foreach (ProfileInfo info in fetchedProfiles)
        {
            if (!info.matchesActivePlatform) continue;
            sb.AppendLine($"  - {info.name} ({info.assetPath}) | Active={info.isActiveProfile} | {info.statusSummary}");
        }
        return sb.ToString();
    }

    public static string RunFullSync(bool activePlatformOnly, bool showDialog)
    {
        StringBuilder sb = new StringBuilder();
        BuildTarget activeTarget = EditorUserBuildSettings.activeBuildTarget;
        sb.AppendLine($"=== Hero Chronicles Build Profile Sync (Active Platform: {activeTarget}) ===");

        // 1. Sync Global Scene List, Global PlayerSettings & Blue Warrior App Icons
        SyncGlobalSettingsAndIcons(sb);

        // 2. Fetch and fix matching Build Profiles
        List<BuildProfile> allProfiles = FindAllBuildProfiles();
        int fixedCount = 0;
        foreach (BuildProfile bp in allProfiles)
        {
            if (bp == null) continue;
            BuildTarget bt = ReadProfileBuildTarget(bp);
            if (activePlatformOnly && bt != activeTarget) continue;

            FixSingleProfile(bp, sb);
            fixedCount++;
        }

        // Fallback: if activePlatformOnly matched 0 profiles, still report clearly
        if (fixedCount == 0 && activePlatformOnly)
        {
            sb.AppendLine($"[INFO] No custom BuildProfile asset matched active platform {activeTarget}; Global Scene List & PlayerSettings were still synced.");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        string report = sb.ToString();
        Debug.Log("[BuildProfileSyncTool]\n" + report);

        if (showDialog)
        {
            EditorUtility.DisplayDialog(
                "Hero Chronicles - Build Profile Sync Complete",
                report,
                "OK");
        }

        return report;
    }

    private static void SyncGlobalSettingsAndIcons(StringBuilder sb)
    {
        // 1. Global Scene List (Home Scene = 0, SinglePlayerScene = 1)
        List<EditorBuildSettingsScene> cleanScenes = new List<EditorBuildSettingsScene>();
        foreach (string p in RequiredScenes)
        {
            if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), p)))
                cleanScenes.Add(new EditorBuildSettingsScene(p, true));
            else
                sb.AppendLine($"[WARN] Missing required scene on disk: {p}");
        }

        if (cleanScenes.Count > 0)
        {
            EditorBuildSettings.scenes = cleanScenes.ToArray();
            sb.AppendLine($"[OK] Global Scene List synced ({cleanScenes.Count} scenes: Home Scene [0], SinglePlayerScene [1]).");
        }

        // 2. Global PlayerSettings Naming, Version & Package IDs
        PlayerSettings.companyName = TargetCompanyName;
        PlayerSettings.productName = TargetProductName;
        PlayerSettings.bundleVersion = TargetVersion;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, TargetPackageId);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, TargetPackageId);
        sb.AppendLine($"[OK] Global PlayerSettings: {TargetCompanyName} / {TargetProductName} v{TargetVersion} ({TargetPackageId}).");

        // 3. Blue Warrior 1024x1024 App Icons (Default + Windows + Android Adaptive/Round/Legacy)
        SyncAppIcons(sb);
    }

    private static void SyncAppIcons(StringBuilder sb)
    {
        ConfigureIconImporter(IconFgPath);
        ConfigureIconImporter(IconBgPath);
        ConfigureIconImporter(IconLegacyPath);

        Texture2D fgTex     = AssetDatabase.LoadAssetAtPath<Texture2D>(IconFgPath);
        Texture2D bgTex     = AssetDatabase.LoadAssetAtPath<Texture2D>(IconBgPath);
        Texture2D legacyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconLegacyPath);

        if (fgTex == null || bgTex == null || legacyTex == null)
        {
            sb.AppendLine("[SKIP] App icons under Assets/UI Elements/AppIcons/ not all present; skipped icon re-wiring.");
            return;
        }

        // Default Icon
        int[] defSizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown, IconKind.Any);
        Texture2D[] defIcons = new Texture2D[Mathf.Max(1, defSizes != null ? defSizes.Length : 1)];
        for (int i = 0; i < defIcons.Length; i++) defIcons[i] = legacyTex;
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, defIcons, IconKind.Any);

        // Windows Standalone Icons
        int[] winSizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
        if (winSizes != null && winSizes.Length > 0)
        {
            Texture2D[] winIcons = new Texture2D[winSizes.Length];
            for (int i = 0; i < winIcons.Length; i++) winIcons[i] = legacyTex;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, winIcons, IconKind.Application);
        }

        // Android Icons (Adaptive Bg+Fg, Round, Legacy)
        PlatformIconKind[] androidKinds = PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android);
        int androidSlots = 0;
        if (androidKinds != null)
        {
            foreach (PlatformIconKind kind in androidKinds)
            {
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                if (slots == null || slots.Length == 0) continue;

                string label = kind.ToString();
                bool isAdaptive = slots[0].maxLayerCount >= 2 ||
                                  label.IndexOf("Adaptive", StringComparison.OrdinalIgnoreCase) >= 0;

                for (int i = 0; i < slots.Length; i++)
                {
                    if (isAdaptive)
                    {
                        slots[i].SetTexture(bgTex, 0);
                        slots[i].SetTexture(fgTex, 1);
                    }
                    else
                    {
                        slots[i].SetTexture(legacyTex, 0);
                    }
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
                androidSlots += slots.Length;
            }
        }
        sb.AppendLine($"[OK] App Icons synced (Default, Windows & {androidSlots} Android Adaptive/Round/Legacy slots).");
    }

    private static void ConfigureIconImporter(string assetPath)
    {
        TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (imp == null) return;
        bool changed = false;
        if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; changed = true; }
        if (imp.npotScale != TextureImporterNPOTScale.None) { imp.npotScale = TextureImporterNPOTScale.None; changed = true; }
        if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
        if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; changed = true; }
        if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
        if (!imp.sRGBTexture) { imp.sRGBTexture = true; changed = true; }
        if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (changed) imp.SaveAndReimport();
    }

    private static void FixSingleProfile(BuildProfile bp, StringBuilder sb)
    {
        if (bp == null) return;
        string path = AssetDatabase.GetAssetPath(bp);
        BuildTarget bt = ReadProfileBuildTarget(bp);

        // 1. Set clean scenes directly via official BuildProfile.scenes API (removes MultiplayerScene & _Recovery!)
        List<EditorBuildSettingsScene> cleanScenes = new List<EditorBuildSettingsScene>();
        foreach (string p in RequiredScenes)
        {
            if (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), p)))
                cleanScenes.Add(new EditorBuildSettingsScene(p, true));
        }

        try
        {
            bp.scenes = cleanScenes.ToArray();
        }
        catch (Exception ex)
        {
            sb.AppendLine($"[WARN] Could not assign bp.scenes on {bp.name}: {ex.Message}");
        }

        // Disable local scene override flag if serialized in this Unity 6 build so it also mirrors Global Scene List
        SerializedObject so = new SerializedObject(bp);
        SerializedProperty overrideGlobalProp = so.FindProperty("m_OverrideGlobalScenes");
        if (overrideGlobalProp != null && overrideGlobalProp.propertyType == SerializedPropertyType.Boolean)
            overrideGlobalProp.boolValue = false;

        // 2. Clear stale local PlayerSettings override (Dungeon / RPG / 1.0.3) via Unity API reflection + SerializedObject
        bool clearedViaApi = TryClearProfilePlayerSettingsViaReflection(bp);

        SerializedProperty psYamlProp = so.FindProperty("m_PlayerSettingsYaml");
        if (psYamlProp != null)
        {
            if (psYamlProp.isArray)
            {
                psYamlProp.ClearArray();
            }
            else
            {
                SerializedProperty iter = psYamlProp.Copy();
                SerializedProperty end = psYamlProp.GetEndProperty();
                while (iter.Next(true) && !SerializedProperty.EqualContents(iter, end))
                {
                    if (iter.isArray && iter.propertyType != SerializedPropertyType.String)
                    {
                        iter.ClearArray();
                    }
                }
            }
        }

        SerializedProperty psObjProp = so.FindProperty("m_PlayerSettings");
        if (psObjProp != null && psObjProp.propertyType == SerializedPropertyType.ObjectReference)
            psObjProp.objectReferenceValue = null;

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bp);
        AssetDatabase.SaveAssets();

        // 3. Final YAML safety verification on disk: ensure ZERO stale Dungeon/RPG lines remain in m_PlayerSettingsYaml
        bool diskSanitized = SanitizeStaleProfileYamlIfNeeded(path);
        if (diskSanitized)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        sb.AppendLine($"[FIXED] Profile '{bp.name}' ({bt}) -> Scenes: Home Scene + SinglePlayerScene | Stale PlayerSettings Override Cleared (api={clearedViaApi}, yamlClean={diskSanitized}).");
    }

    private static bool TryClearProfilePlayerSettingsViaReflection(BuildProfile bp)
    {
        if (bp == null) return false;
        Type t = bp.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        foreach (string methodName in new[] { "RemovePlayerSettings", "ClearPlayerSettings", "ResetPlayerSettings" })
        {
            MethodInfo mi = t.GetMethod(methodName, flags, null, Type.EmptyTypes, null);
            if (mi != null)
            {
                try
                {
                    mi.Invoke(bp, null);
                    return true;
                }
                catch { }
            }
        }

        PropertyInfo psProp = t.GetProperty("playerSettings", flags);
        if (psProp != null && psProp.CanWrite)
        {
            try
            {
                psProp.SetValue(bp, null, null);
                return true;
            }
            catch { }
        }

        return false;
    }

    private static bool SanitizeStaleProfileYamlIfNeeded(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return false;
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        if (!File.Exists(fullPath)) return false;

        string text = File.ReadAllText(fullPath, Encoding.UTF8);
        bool hasStale = text.IndexOf("companyName: Dungeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        text.IndexOf("productName: RPG", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        text.IndexOf("bundleVersion: 1.0.3", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        text.IndexOf("MultiplayerScene", StringComparison.OrdinalIgnoreCase) >= 0;

        if (!hasStale) return false;

        // Replace any populated m_PlayerSettingsYaml list cleanly with empty key (matching Unity's Windows.asset format)
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        List<string> outLines = new List<string>(lines.Length);
        bool skippingYamlBlock = false;
        int yamlIndent = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string ln = lines[i];
            if (!skippingYamlBlock)
            {
                int idx = ln.IndexOf("m_PlayerSettingsYaml:", StringComparison.Ordinal);
                if (idx >= 0)
                {
                    yamlIndent = idx;
                    outLines.Add(new string(' ', yamlIndent) + "m_PlayerSettingsYaml:");
                    skippingYamlBlock = true;
                    continue;
                }
                outLines.Add(ln);
            }
            else
            {
                // Keep skipping indented child lines under m_PlayerSettingsYaml: (e.g., "    - line: ...")
                string trimmed = ln.TrimStart(' ');
                int curIndent = ln.Length - trimmed.Length;
                if (string.IsNullOrEmpty(trimmed) || curIndent > yamlIndent || (curIndent == yamlIndent && trimmed.StartsWith("-")))
                {
                    continue;
                }
                skippingYamlBlock = false;
                outLines.Add(ln);
            }
        }

        string cleaned = string.Join("\n", outLines);
        if (cleaned != text.Replace("\r\n", "\n"))
        {
            File.WriteAllText(fullPath, cleaned, new UTF8Encoding(false));
            return true;
        }
        return false;
    }

    private static List<BuildProfile> FindAllBuildProfiles()
    {
        List<BuildProfile> result = new List<BuildProfile>();
        string[] guids = AssetDatabase.FindAssets("t:BuildProfile");
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (guids != null)
        {
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(path) || !seen.Add(path)) continue;
                BuildProfile bp = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (bp != null) result.Add(bp);
            }
        }

        // Also scan Assets/Settings/Build Profiles explicitly in case a profile was freshly reimported
        string bpFolder = "Assets/Settings/Build Profiles";
        if (AssetDatabase.IsValidFolder(bpFolder))
        {
            string[] extraGuids = AssetDatabase.FindAssets("", new[] { bpFolder });
            foreach (string g in extraGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || !seen.Add(path))
                    continue;
                BuildProfile bp = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (bp != null) result.Add(bp);
            }
        }

        return result;
    }

    private static BuildProfile GetActiveBuildProfileSafe()
    {
        try
        {
            return BuildProfile.GetActiveBuildProfile();
        }
        catch
        {
            return null;
        }
    }

    private static BuildTarget ReadProfileBuildTarget(BuildProfile bp)
    {
        if (bp == null) return BuildTarget.NoTarget;
        try
        {
            SerializedObject so = new SerializedObject(bp);
            SerializedProperty prop = so.FindProperty("m_BuildTarget");
            if (prop != null) return (BuildTarget)prop.intValue;
        }
        catch { }
        return BuildTarget.NoTarget;
    }

    private static string[] ReadProfileScenePaths(BuildProfile bp)
    {
        if (bp == null) return Array.Empty<string>();
        try
        {
            EditorBuildSettingsScene[] sc = bp.scenes;
            if (sc == null || sc.Length == 0) return Array.Empty<string>();
            string[] paths = new string[sc.Length];
            for (int i = 0; i < sc.Length; i++)
                paths[i] = (sc[i].enabled ? "[ON] " : "[OFF] ") + sc[i].path;
            return paths;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static bool AreScenesStale(string[] sceneEntries)
    {
        if (sceneEntries == null || sceneEntries.Length == 0)
            return false; // empty = inherits global scene list (we also check global list separately)

        bool hasHome = false;
        bool hasSingle = false;
        foreach (string s in sceneEntries)
        {
            if (s.IndexOf("MultiplayerScene", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("_Recovery", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("[ON]", StringComparison.Ordinal) >= 0 && s.IndexOf("Home Scene.unity", StringComparison.OrdinalIgnoreCase) >= 0) hasHome = true;
            if (s.IndexOf("[ON]", StringComparison.Ordinal) >= 0 && s.IndexOf("SinglePlayerScene.unity", StringComparison.OrdinalIgnoreCase) >= 0) hasSingle = true;
        }
        return !(hasHome && hasSingle);
    }

    private static bool HasPlayerSettingsOverride(BuildProfile bp, string assetPath, out bool hasStaleBranding)
    {
        hasStaleBranding = false;
        if (string.IsNullOrEmpty(assetPath)) return false;
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        if (!File.Exists(fullPath)) return false;

        string txt = File.ReadAllText(fullPath, Encoding.UTF8);
        bool hasYamlLines = txt.IndexOf("- line: '|", StringComparison.Ordinal) >= 0;
        hasStaleBranding = txt.IndexOf("companyName: Dungeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           txt.IndexOf("productName: RPG", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           txt.IndexOf("bundleVersion: 1.0.3", StringComparison.OrdinalIgnoreCase) >= 0;
        return hasYamlLines || hasStaleBranding;
    }

    private static void OpenPrefabOverrideSyncSafe()
    {
        // Invoke PrefabOverrideSyncWindow via reflection so there is zero hard compile dependency on its method name
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType("PrefabOverrideSyncWindow");
            if (t == null) continue;
            foreach (string mName in new[] { "OpenWindow", "ShowWindow" })
            {
                MethodInfo mi = t.GetMethod(mName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (mi != null && mi.GetParameters().Length == 0)
                {
                    mi.Invoke(null, null);
                    return;
                }
            }
            EditorWindow.GetWindow(t).Show();
            return;
        }
        EditorUtility.DisplayDialog("Prefab Override Sync", "PrefabOverrideSyncWindow not found in loaded Editor assemblies.", "OK");
    }
}