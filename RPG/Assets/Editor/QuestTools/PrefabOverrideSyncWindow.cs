using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public class PrefabOverrideSyncWindow : EditorWindow
{
    private const string AutoApplyPrefKey = "Dungeon_PrefabSync_AutoApplyOnSave";
    private const string SkipNpcPrefKey = "Dungeon_PrefabSync_SkipPerInstanceNpc";

    private static readonly HashSet<string> PerInstanceNpcTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "NPC", "NPC_Talk", "NPC_NameTag", "NPC_Wanderer", "NPC_Movement"
    };

    private static bool isAutoApplying;

    private readonly List<PrefabGroupPlan> groups = new List<PrefabGroupPlan>();
    private bool hasScanned;
    private string lastStatusMessage = string.Empty;
    private string lastLogFilePath = string.Empty;
    private Vector2 scrollPos;

    private class InstanceOverrideEntry
    {
        public GameObject InstanceRoot;
        public string HierarchyPath;
        public int TotalOverrides;
        public int SkippedNpcOverrides;
        public readonly List<string> OverrideSummaries = new List<string>();
    }

    private class PrefabGroupPlan
    {
        public string PrefabAssetPath;
        public string PrefabName;
        public bool Include = true;
        public int SelectedMasterIndex;
        public readonly List<InstanceOverrideEntry> Instances = new List<InstanceOverrideEntry>();
        public bool HasConflict => Instances.Count > 1;
    }

    static PrefabOverrideSyncWindow()
    {
        EditorSceneManager.sceneSaving -= OnSceneSaving;
        EditorSceneManager.sceneSaving += OnSceneSaving;
    }

    private static bool AutoApplyOnSave
    {
        get => EditorPrefs.GetBool(AutoApplyPrefKey, false);
        set => EditorPrefs.SetBool(AutoApplyPrefKey, value);
    }

    private static bool SkipPerInstanceNpcComponents
    {
        get => EditorPrefs.GetBool(SkipNpcPrefKey, true);
        set => EditorPrefs.SetBool(SkipNpcPrefKey, value);
    }

    [MenuItem("Dungeon/Quest Tools/Prefab Override Sync & Auto-Apply", false, 28)]
    public static void OpenWindow()
    {
        var win = GetWindow<PrefabOverrideSyncWindow>("Prefab Override Sync");
        win.minSize = new Vector2(640f, 660f);
        win.RunScan();
    }

    private static string GetSyncLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "PrefabSync");
    }

    private static string GetPreviewLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Previews");
    }

    private static void OnSceneSaving(Scene scene, string path)
    {
        if (isAutoApplying || !AutoApplyOnSave || EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid())
            return;

        isAutoApplying = true;
        try
        {
            List<PrefabGroupPlan> scan = BuildScanGroups(scene, SkipPerInstanceNpcComponents);
            var safeGroups = scan.Where(g => !g.HasConflict).ToList();
            int conflictedCount = scan.Count - safeGroups.Count;

            if (safeGroups.Count == 0)
            {
                if (conflictedCount > 0)
                    Debug.LogWarning($"[PrefabSync] {conflictedCount} prefab(s) have multiple modified instances (conflicts). Open 'Dungeon -> Quest Tools -> Prefab Override Sync & Auto-Apply' to choose which instance to apply.");
                return;
            }

            string logPath;
            int appliedPrefabs = ApplyGroups(safeGroups, SkipPerInstanceNpcComponents, "Auto-Apply on Scene Save", out logPath);

            if (appliedPrefabs > 0)
            {
                Debug.Log($"[PrefabSync] Auto-applied overrides to {appliedPrefabs} prefab asset(s) on save. Log: {logPath}");
            }

            if (conflictedCount > 0)
            {
                Debug.LogWarning($"[PrefabSync] Skipped {conflictedCount} conflicted prefab(s) during auto-save sync. Open Prefab Override Sync to resolve.");
            }
        }
        finally
        {
            isAutoApplying = false;
        }
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("Prefab Override Sync & Auto-Apply", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Applies scene Prefab Overrides back to their .prefab assets so changes persist across all instances and runtime spawns (like EnemyRespawnManager). " +
            "Protects per-instance NPC dialogue/patrol data and flags multi-instance conflicts before overwriting.",
            MessageType.Info);

        if (!string.IsNullOrEmpty(lastStatusMessage))
        {
            EditorGUILayout.HelpBox(lastStatusMessage, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!string.IsNullOrEmpty(lastLogFilePath) && File.Exists(lastLogFilePath))
                {
                    if (GUILayout.Button("Reveal Latest Sync Log", GUILayout.Height(24)))
                        EditorUtility.RevealInFinder(lastLogFilePath);
                }

                if (GUILayout.Button("Open QuestLogs/PrefabSync Folder", GUILayout.Height(24)))
                {
                    string dir = GetSyncLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
            EditorGUILayout.Space(6);
        }

        DrawSettingsSection();
        EditorGUILayout.Space(8);
        DrawDirectPrefabFixesSection();
        EditorGUILayout.Space(8);
        DrawPreviewAndApplySection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawSettingsSection()
    {
        EditorGUILayout.LabelField("1. Sync & Auto-Apply Rules", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            bool autoSave = EditorGUILayout.ToggleLeft(
                "Auto-Apply safe (non-conflicting) Prefab Overrides automatically on Ctrl+S",
                AutoApplyOnSave);
            if (autoSave != AutoApplyOnSave)
                AutoApplyOnSave = autoSave;

            EditorGUI.BeginChangeCheck();
            bool skipNpc = EditorGUILayout.ToggleLeft(
                "Skip per-instance NPC components (NPC, NPC_Talk, NPC_NameTag, NPC_Wanderer, NPC_Movement)",
                SkipPerInstanceNpcComponents);
            if (EditorGUI.EndChangeCheck())
            {
                SkipPerInstanceNpcComponents = skipNpc;
                if (hasScanned) RunScan();
            }

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Active Scene for Prefab Overrides", GUILayout.Height(28)))
                    RunScan();

                if (GUILayout.Button("Open PrefabSync Logs", GUILayout.Width(160), GUILayout.Height(28)))
                {
                    string dir = GetSyncLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
        }
    }

    private void DrawDirectPrefabFixesSection()
    {
        EditorGUILayout.LabelField("2. Direct Project Prefab Asset Audit (Even If Not In Scene)", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField(
                "Patches every Enemy .prefab in Assets/: sets Enemy_Combat.dealContactDamage = false and removes legacy 'Enemy' script if paired with Enemy_Combat.",
                EditorStyles.wordWrappedMiniLabel);

            if (GUILayout.Button("Audit & Fix All Enemy .prefab Assets Directly", GUILayout.Height(26)))
            {
                FixEnemyPrefabsDirectly();
            }
        }
    }

    private void DrawPreviewAndApplySection()
    {
        EditorGUILayout.LabelField("3. Scene Prefab Overrides Dry-Run Preview", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            if (!hasScanned)
            {
                EditorGUILayout.HelpBox("Click 'Scan Active Scene for Prefab Overrides' to inspect modified prefabs.", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Height(24)))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildPreviewReport();
                    Debug.Log("[PrefabSync] Copied dry-run preview to clipboard.");
                }

                if (GUILayout.Button("Export Preview (.txt)", GUILayout.Height(24)))
                {
                    ExportPreviewReport();
                }
            }
            EditorGUILayout.Space(4);

            if (groups.Count == 0)
            {
                EditorGUILayout.HelpBox("All prefab instances in the active scene are cleanly synced with their .prefab assets (0 unapplied overrides).", MessageType.Info);
                return;
            }

            foreach (PrefabGroupPlan group in groups)
            {
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    string badge = group.HasConflict
                        ? $"[CONFLICT: {group.Instances.Count} instances modified]"
                        : "[SAFE]";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        group.Include = EditorGUILayout.ToggleLeft(
                            $"{badge}  {group.PrefabName}  ({group.PrefabAssetPath})",
                            group.Include,
                            EditorStyles.boldLabel);

                        if (GUILayout.Button("Ping Prefab", GUILayout.Width(85)))
                        {
                            Object asset = AssetDatabase.LoadAssetAtPath<Object>(group.PrefabAssetPath);
                            if (asset != null) EditorGUIUtility.PingObject(asset);
                        }
                    }

                    if (!group.Include) continue;

                    if (group.HasConflict)
                    {
                        EditorGUILayout.HelpBox(
                            "Multiple instances of this prefab have overrides. Pick the master instance to apply to the .prefab asset:",
                            MessageType.Warning);

                        string[] options = group.Instances
                            .Select(e => $"{e.HierarchyPath} ({e.TotalOverrides} override(s))")
                            .ToArray();
                        group.SelectedMasterIndex = EditorGUILayout.Popup("Master Instance", group.SelectedMasterIndex, options);
                    }

                    InstanceOverrideEntry activeEntry = group.Instances[Mathf.Clamp(group.SelectedMasterIndex, 0, group.Instances.Count - 1)];

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"  Source Instance: {activeEntry.HierarchyPath}", EditorStyles.miniBoldLabel);
                        if (GUILayout.Button("Select", GUILayout.Width(60)))
                        {
                            Selection.activeGameObject = activeEntry.InstanceRoot;
                            EditorGUIUtility.PingObject(activeEntry.InstanceRoot);
                        }
                    }

                    foreach (string line in activeEntry.OverrideSummaries)
                    {
                        EditorGUILayout.LabelField("    • " + line, EditorStyles.wordWrappedMiniLabel);
                    }

                    if (activeEntry.SkippedNpcOverrides > 0)
                    {
                        EditorGUILayout.LabelField(
                            $"    (Skipping {activeEntry.SkippedNpcOverrides} per-instance NPC override(s) to protect shared prefabs)",
                            EditorStyles.miniLabel);
                    }
                }
            }

            int selectedCount = groups.Count(g => g.Include);
            EditorGUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginDisabledGroup(selectedCount == 0);
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
                if (GUILayout.Button($"Apply Selected Prefabs & Write Log ({selectedCount})", GUILayout.Height(34)))
                {
                    var toApply = groups.Where(g => g.Include).ToList();
                    int applied = ApplyGroups(toApply, SkipPerInstanceNpcComponents, "Manual Prefab Override Sync", out lastLogFilePath);
                    lastStatusMessage = $"Applied overrides to {applied} prefab asset(s). Log saved to QuestLogs/PrefabSync/. Press Ctrl+S to save the scene.";
                    Debug.Log("[PrefabSync] " + lastStatusMessage);
                    RunScan();
                }
                GUI.backgroundColor = prevBg;
                EditorGUI.EndDisabledGroup();
            }
        }
    }

    private void RunScan()
    {
        groups.Clear();
        hasScanned = true;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        groups.AddRange(BuildScanGroups(scene, SkipPerInstanceNpcComponents));

        // Uncheck conflicted prefabs by default so the user consciously picks the master instance
        foreach (PrefabGroupPlan g in groups)
        {
            if (g.HasConflict) g.Include = false;
        }
    }

    private static List<PrefabGroupPlan> BuildScanGroups(Scene scene, bool skipPerInstanceNpc)
    {
        var grouped = new Dictionary<string, PrefabGroupPlan>(StringComparer.OrdinalIgnoreCase);

        foreach (GameObject rootObj in scene.GetRootGameObjects())
        {
            CollectModifiedPrefabRoots(rootObj.transform, grouped, skipPerInstanceNpc);
        }

        return grouped.Values
            .OrderBy(g => g.HasConflict ? 0 : 1)
            .ThenBy(g => g.PrefabName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void CollectModifiedPrefabRoots(
        Transform current,
        Dictionary<string, PrefabGroupPlan> grouped,
        bool skipPerInstanceNpc)
    {
        if (current == null) return;

        GameObject go = current.gameObject;
        if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (!string.IsNullOrEmpty(prefabPath) &&
                PrefabUtility.GetPrefabInstanceStatus(go) == PrefabInstanceStatus.Connected &&
                PrefabUtility.HasPrefabInstanceAnyOverrides(go, false))
            {
                InstanceOverrideEntry entry = InspectInstanceOverrides(go, skipPerInstanceNpc);
                if (entry.TotalOverrides > 0)
                {
                    if (!grouped.TryGetValue(prefabPath, out PrefabGroupPlan plan))
                    {
                        plan = new PrefabGroupPlan
                        {
                            PrefabAssetPath = prefabPath,
                            PrefabName = Path.GetFileNameWithoutExtension(prefabPath)
                        };
                        grouped[prefabPath] = plan;
                    }
                    plan.Instances.Add(entry);
                }
            }
            return; // Outermost prefab root already covers its nested hierarchy
        }

        for (int i = 0; i < current.childCount; i++)
        {
            CollectModifiedPrefabRoots(current.GetChild(i), grouped, skipPerInstanceNpc);
        }
    }

    private static InstanceOverrideEntry InspectInstanceOverrides(GameObject instanceRoot, bool skipPerInstanceNpc)
    {
        var entry = new InstanceOverrideEntry
        {
            InstanceRoot = instanceRoot,
            HierarchyPath = GetHierarchyPath(instanceRoot.transform)
        };

        foreach (ObjectOverride ov in PrefabUtility.GetObjectOverrides(instanceRoot, false))
        {
            if (ov?.instanceObject == null) continue;
            if (ShouldSkipObjectOverride(ov.instanceObject, instanceRoot, skipPerInstanceNpc))
            {
                if (IsPerInstanceNpcObject(ov.instanceObject)) entry.SkippedNpcOverrides++;
                continue;
            }

            entry.TotalOverrides++;
            entry.OverrideSummaries.Add($"Modified: {DescribeObject(ov.instanceObject, instanceRoot)}");
        }

        foreach (AddedComponent ac in PrefabUtility.GetAddedComponents(instanceRoot))
        {
            if (ac?.instanceComponent == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(ac.instanceComponent))
            {
                entry.SkippedNpcOverrides++;
                continue;
            }

            entry.TotalOverrides++;
            entry.OverrideSummaries.Add($"Added Component: {ac.instanceComponent.GetType().Name} on {ac.instanceComponent.gameObject.name}");
        }

        foreach (RemovedComponent rc in PrefabUtility.GetRemovedComponents(instanceRoot))
        {
            if (rc?.assetComponent == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(rc.assetComponent))
            {
                entry.SkippedNpcOverrides++;
                continue;
            }

            entry.TotalOverrides++;
            entry.OverrideSummaries.Add($"Removed Component: {rc.assetComponent.GetType().Name}");
        }

        foreach (AddedGameObject ago in PrefabUtility.GetAddedGameObjects(instanceRoot))
        {
            if (ago?.instanceGameObject == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(ago.instanceGameObject))
            {
                entry.SkippedNpcOverrides++;
                continue;
            }

            entry.TotalOverrides++;
            entry.OverrideSummaries.Add($"Added GameObject: {ago.instanceGameObject.name}");
        }

        foreach (RemovedGameObject rgo in PrefabUtility.GetRemovedGameObjects(instanceRoot))
        {
            if (rgo?.assetGameObject == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(rgo.assetGameObject))
            {
                entry.SkippedNpcOverrides++;
                continue;
            }

            entry.TotalOverrides++;
            entry.OverrideSummaries.Add($"Removed GameObject: {rgo.assetGameObject.name}");
        }

        return entry;
    }

    private static int ApplyGroups(
        List<PrefabGroupPlan> targetGroups,
        bool skipPerInstanceNpc,
        string reason,
        out string logFilePath)
    {
        DateTime now = DateTime.Now;
        Scene scene = SceneManager.GetActiveScene();
        var log = new StringBuilder();
        log.AppendLine("============================================================");
        log.AppendLine($"PREFAB OVERRIDE SYNC LOG ({reason})");
        log.AppendLine("============================================================");
        log.AppendLine($"Timestamp    : {now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        log.AppendLine();

        int appliedPrefabs = 0;

        foreach (PrefabGroupPlan group in targetGroups)
        {
            if (group.Instances.Count == 0) continue;

            InstanceOverrideEntry master = group.Instances[Mathf.Clamp(group.SelectedMasterIndex, 0, group.Instances.Count - 1)];
            GameObject root = master.InstanceRoot;
            if (root == null) continue;

            log.AppendLine($"[PREFAB] {group.PrefabAssetPath}");
            log.AppendLine($"  Source Instance: {master.HierarchyPath}");

            try
            {
                if (master.SkippedNpcOverrides == 0)
                {
                    // Clean full apply — exact equivalent of Inspector 'Overrides -> Apply All'
                    // Automatically preserves root Transform position & rotation
                    PrefabUtility.ApplyPrefabInstance(root, InteractionMode.AutomatedAction);
                    foreach (string s in master.OverrideSummaries)
                        log.AppendLine("  - [APPLIED] " + s);
                }
                else
                {
                    // Selective apply so per-instance NPC components are left untouched
                    ApplySelectively(root, group.PrefabAssetPath, skipPerInstanceNpc, log);
                }

                appliedPrefabs++;
            }
            catch (Exception ex)
            {
                log.AppendLine($"  - [ERROR] Failed to apply: {ex.Message}");
                Debug.LogError($"[PrefabSync] Error applying '{group.PrefabAssetPath}' from '{master.HierarchyPath}': {ex.Message}");
            }

            log.AppendLine();
        }

        AssetDatabase.SaveAssets();
        if (scene.IsValid() && !isAutoApplying)
            EditorSceneManager.MarkSceneDirty(scene);

        string logsDir = GetSyncLogsDirectory();
        Directory.CreateDirectory(logsDir);
        string fileName = $"PrefabSync_{now:yyyyMMdd_HHmmss}.txt";
        logFilePath = Path.Combine(logsDir, fileName);
        File.WriteAllText(logFilePath, log.ToString(), Encoding.UTF8);

        string historyPath = Path.Combine(logsDir, "prefabsync_history.log");
        File.AppendAllText(
            historyPath,
            $"[{now:yyyy-MM-dd HH:mm:ss}] Reason='{reason}' | AppliedPrefabs={appliedPrefabs} | Log={fileName}{Environment.NewLine}",
            Encoding.UTF8);

        return appliedPrefabs;
    }

    private static void ApplySelectively(GameObject instanceRoot, string prefabAssetPath, bool skipPerInstanceNpc, StringBuilder log)
    {
        foreach (AddedGameObject ago in PrefabUtility.GetAddedGameObjects(instanceRoot))
        {
            if (ago?.instanceGameObject == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(ago.instanceGameObject)) continue;
            ago.Apply(prefabAssetPath, InteractionMode.AutomatedAction);
            log.AppendLine($"  - [APPLIED AddedGO] {ago.instanceGameObject.name}");
        }

        foreach (AddedComponent ac in PrefabUtility.GetAddedComponents(instanceRoot))
        {
            if (ac?.instanceComponent == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(ac.instanceComponent)) continue;
            ac.Apply(prefabAssetPath, InteractionMode.AutomatedAction);
            log.AppendLine($"  - [APPLIED AddedComp] {ac.instanceComponent.GetType().Name}");
        }

        foreach (ObjectOverride ov in PrefabUtility.GetObjectOverrides(instanceRoot, false))
        {
            if (ov?.instanceObject == null) continue;
            if (ShouldSkipObjectOverride(ov.instanceObject, instanceRoot, skipPerInstanceNpc)) continue;
            string desc = DescribeObject(ov.instanceObject, instanceRoot);
            ov.Apply(prefabAssetPath, InteractionMode.AutomatedAction);
            log.AppendLine($"  - [APPLIED Modified] {desc}");
        }

        foreach (RemovedComponent rc in PrefabUtility.GetRemovedComponents(instanceRoot))
        {
            if (rc?.assetComponent == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(rc.assetComponent)) continue;
            string name = rc.assetComponent.GetType().Name;
            rc.Apply(prefabAssetPath, InteractionMode.AutomatedAction);
            log.AppendLine($"  - [APPLIED RemovedComp] {name}");
        }

        foreach (RemovedGameObject rgo in PrefabUtility.GetRemovedGameObjects(instanceRoot))
        {
            if (rgo?.assetGameObject == null) continue;
            if (skipPerInstanceNpc && IsPerInstanceNpcObject(rgo.assetGameObject)) continue;
            string name = rgo.assetGameObject.name;
            rgo.Apply(prefabAssetPath, InteractionMode.AutomatedAction);
            log.AppendLine($"  - [APPLIED RemovedGO] {name}");
        }
    }

    private void FixEnemyPrefabsDirectly()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        DateTime now = DateTime.Now;
        var log = new StringBuilder();
        log.AppendLine("============================================================");
        log.AppendLine("DIRECT ENEMY PREFAB ASSET AUDIT & FIX LOG");
        log.AppendLine("============================================================");
        log.AppendLine($"Timestamp : {now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine();

        int inspected = 0;
        int modified = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefabAsset == null) continue;

            if (prefabAsset.GetComponentInChildren<Enemy_Combat>(true) == null)
                continue;

            inspected++;
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            bool dirty = false;

            try
            {
                foreach (Enemy_Combat combat in contents.GetComponentsInChildren<Enemy_Combat>(true))
                {
                    var so = new SerializedObject(combat);
                    SerializedProperty contactProp = so.FindProperty("dealContactDamage");
                    if (contactProp != null && contactProp.boolValue)
                    {
                        contactProp.boolValue = false;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        dirty = true;
                        log.AppendLine($"  - {path}: Set Enemy_Combat.dealContactDamage = false");
                    }

                    // Remove legacy 'Enemy' touch-damage script if attached on the same object as Enemy_Combat
                    Component legacyEnemy = combat.gameObject.GetComponent("Enemy");
                    if (legacyEnemy != null)
                    {
                        DestroyImmediate(legacyEnemy, true);
                        dirty = true;
                        log.AppendLine($"  - {path}: Removed legacy 'Enemy' touch-damage script from '{combat.gameObject.name}'");
                    }
                }

                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    modified++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        AssetDatabase.SaveAssets();

        string logsDir = GetSyncLogsDirectory();
        Directory.CreateDirectory(logsDir);
        string fileName = $"EnemyPrefabAudit_{now:yyyyMMdd_HHmmss}.txt";
        lastLogFilePath = Path.Combine(logsDir, fileName);
        if (modified == 0) log.AppendLine("  (All Enemy prefabs already clean!)");
        File.WriteAllText(lastLogFilePath, log.ToString(), Encoding.UTF8);

        lastStatusMessage = $"Inspected {inspected} Enemy prefab(s) -> fixed {modified}. Saved log to QuestLogs/PrefabSync/{fileName}.";
        Debug.Log("[PrefabSync] " + lastStatusMessage);
        RunScan();
    }

    private string BuildPreviewReport()
    {
        Scene scene = SceneManager.GetActiveScene();
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("PREFAB OVERRIDE SYNC DRY-RUN PREVIEW");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Timestamp    : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine($"Modified Prefabs: {groups.Count} | Conflicts: {groups.Count(g => g.HasConflict)}");
        sb.AppendLine();

        foreach (PrefabGroupPlan g in groups)
        {
            string tag = g.HasConflict ? $"[CONFLICT x{g.Instances.Count}]" : "[SAFE]";
            sb.AppendLine($"{tag} {g.PrefabName} ({g.PrefabAssetPath})");
            foreach (InstanceOverrideEntry inst in g.Instances)
            {
                sb.AppendLine($"  Instance: {inst.HierarchyPath} ({inst.TotalOverrides} override(s), skipped NPC={inst.SkippedNpcOverrides})");
                foreach (string s in inst.OverrideSummaries)
                    sb.AppendLine($"    - {s}");
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private void ExportPreviewReport()
    {
        string dir = GetPreviewLogsDirectory();
        Directory.CreateDirectory(dir);
        string fileName = $"PrefabSyncPreview_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        string fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, BuildPreviewReport(), Encoding.UTF8);
        Debug.Log($"[PrefabSync] Exported dry-run preview to: {fullPath}");
        EditorUtility.RevealInFinder(fullPath);
    }

    private static bool ShouldSkipObjectOverride(Object obj, GameObject instanceRoot, bool skipPerInstanceNpc)
    {
        if (obj == null) return true;
        if (obj == instanceRoot.transform) return true;
        if (skipPerInstanceNpc && IsPerInstanceNpcObject(obj)) return true;
        return false;
    }

    private static bool IsPerInstanceNpcObject(Object obj)
    {
        if (obj == null) return false;
        if (PerInstanceNpcTypes.Contains(obj.GetType().Name)) return true;

        if (obj is Component comp && IsUnderNameTagHierarchy(comp.transform)) return true;
        if (obj is GameObject go && IsUnderNameTagHierarchy(go.transform)) return true;
        return false;
    }

    private static bool IsUnderNameTagHierarchy(Transform tr)
    {
        while (tr != null)
        {
            if (string.Equals(tr.name, "NPC_NameTag", StringComparison.OrdinalIgnoreCase))
                return true;
            tr = tr.parent;
        }
        return false;
    }

    private static string DescribeObject(Object obj, GameObject root)
    {
        if (obj is Component c)
        {
            string rel = c.gameObject == root ? root.name : $"{c.gameObject.name}";
            return $"{c.GetType().Name} on '{rel}'";
        }
        return obj.name;
    }

    private static string GetHierarchyPath(Transform tr)
    {
        string path = tr.name;
        while (tr.parent != null)
        {
            tr = tr.parent;
            path = tr.name + "/" + path;
        }
        return path;
    }
}
