using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public class IterationDCleanupWindow : EditorWindow
{
    private bool unifyFadeCanvases = true;
    private bool removeDisabledLegacyScene = true;
    private bool tidyGameManagerPersistentList = true;

    private bool hasScanned;
    private string previewText = string.Empty;
    private string statusMessage = string.Empty;
    private Vector2 scrollPos;

    private FadeInOut primaryFade;
    private FadeInOut duplicateFade;
    private GameObject duplicateFadeCanvasRoot;
    private readonly List<string> fadeWiringChanges = new List<string>();
    private bool needsControllerCopy;
    private bool needsAnimatorAssign;

    private GameObject legacySceneRoot;
    private GameManager targetGameManager;
    private int childEntriesInPersistentList;

    [MenuItem("Dungeon/Audit/Iteration D - Scene & Script Cleanup", false, 31)]
    public static void OpenWindow()
    {
        var win = GetWindow<IterationDCleanupWindow>("Iteration D Cleanup");
        win.minSize = new Vector2(640f, 620f);
        win.RunDryRunScan();
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("Iteration D: Scene Consolidation & Fade Unification", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Inspects FadeInOut wiring across PlayerHealth, SceneChanger, and TeleportPoints, " +
            "checks legacy disabled 'Scene [OFF]', and tidies GameManager.persistentObjects. " +
            "All edits are Undo-safe (Ctrl+Z).",
            MessageType.Info);

        if (!string.IsNullOrEmpty(statusMessage))
            EditorGUILayout.HelpBox(statusMessage, MessageType.Info);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("1. Cleanup Actions", EditorStyles.boldLabel);
            unifyFadeCanvases = EditorGUILayout.ToggleLeft(
                "Unify duplicate Fade canvases onto persistent '===Camera===/Black (1)/BlackImg' and delete 'Teleport/Black'",
                unifyFadeCanvases);
            removeDisabledLegacyScene = EditorGUILayout.ToggleLeft(
                "Remove disabled legacy 'Scene [OFF]' root (containing ElevationController / Relay)",
                removeDisabledLegacyScene);
            tidyGameManagerPersistentList = EditorGUILayout.ToggleLeft(
                "Tidy GameManager.persistentObjects to root '===Camera===' only",
                tidyGameManagerPersistentList);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Active Scene (Dry-Run)", GUILayout.Height(26)))
                    RunDryRunScan();

                EditorGUI.BeginDisabledGroup(!hasScanned);
                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Width(190), GUILayout.Height(26)))
                {
                    EditorGUIUtility.systemCopyBuffer = previewText;
                    Debug.Log("[IterationD] Copied dry-run preview to clipboard.");
                }
                EditorGUI.EndDisabledGroup();
            }
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("2. Dry-Run Report", EditorStyles.boldLabel);
            if (!hasScanned)
            {
                EditorGUILayout.HelpBox("Click 'Scan Active Scene (Dry-Run)' to inspect wiring.", MessageType.None);
            }
            else
            {
                EditorGUILayout.TextArea(previewText, GUILayout.MinHeight(290));
            }
        }

        EditorGUILayout.Space(6);

        bool hasWork = HasActionableWork();
        EditorGUI.BeginDisabledGroup(!hasScanned || !hasWork);
        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
        if (GUILayout.Button("Apply Selected Iteration D Cleanup (Undo-Safe)", GUILayout.Height(34)))
        {
            ApplyCleanup();
        }
        GUI.backgroundColor = prev;
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.EndScrollView();
    }

    private void RunDryRunScan()
    {
        hasScanned = true;
        statusMessage = string.Empty;
        primaryFade = null;
        duplicateFade = null;
        duplicateFadeCanvasRoot = null;
        fadeWiringChanges.Clear();
        needsControllerCopy = false;
        needsAnimatorAssign = false;
        legacySceneRoot = null;
        targetGameManager = null;
        childEntriesInPersistentList = 0;

        Scene scene = SceneManager.GetActiveScene();
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("ITERATION D DRY-RUN AUDIT");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Active Scene: {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine();

        // 1. Inspect FadeInOut canvases & all callers
        FadeInOut[] allFades = Object.FindObjectsByType<FadeInOut>(FindObjectsInactive.Include);
        sb.AppendLine($"[1] FadeInOut Instances Found ({allFades.Length}):");
        foreach (FadeInOut f in allFades)
        {
            if (f == null) continue;
            string path = GetPath(f.transform);
            Animator anim = f.animator != null ? f.animator : f.GetComponent<Animator>();
            string ctrlName = anim != null && anim.runtimeAnimatorController != null
                ? anim.runtimeAnimatorController.name
                : "NONE";
            sb.AppendLine($"  - {path} | animatorField={(f.animator ? "OK" : "NULL")} | controller={ctrlName} | fadeDuration={f.fadeDuration}");

            if (path.StartsWith("===Camera===/", StringComparison.Ordinal))
                primaryFade = f;
            else if (path.Contains("/Teleport/"))
            {
                duplicateFade = f;
                duplicateFadeCanvasRoot = f.transform.parent != null ? f.transform.parent.gameObject : f.gameObject;
            }
        }

        if (primaryFade == null && allFades.Length > 0)
            primaryFade = allFades[0];

        if (primaryFade != null)
        {
            Animator primaryAnim = primaryFade.animator != null ? primaryFade.animator : primaryFade.GetComponent<Animator>();
            Animator dupAnim = duplicateFade != null
                ? (duplicateFade.animator != null ? duplicateFade.animator : duplicateFade.GetComponent<Animator>())
                : null;

            if (primaryFade.animator == null && primaryAnim != null)
                needsAnimatorAssign = true;

            if (primaryAnim != null && primaryAnim.runtimeAnimatorController == null &&
                dupAnim != null && dupAnim.runtimeAnimatorController != null)
            {
                needsControllerCopy = true;
                sb.AppendLine($"  * NOTE: Primary Fade has no AnimatorController; will copy '{dupAnim.runtimeAnimatorController.name}' from duplicate before deleting it.");
            }
        }

        sb.AppendLine();
        sb.AppendLine("  FadeInOut Callers:");

        foreach (PlayerHealth ph in Object.FindObjectsByType<PlayerHealth>(FindObjectsInactive.Include))
        {
            string cur = ph.fadeController != null ? GetPath(ph.fadeController.transform) : "NULL";
            sb.AppendLine($"  - PlayerHealth ({GetPath(ph.transform)}) -> {cur}");
            if (primaryFade != null && ph.fadeController != primaryFade)
                fadeWiringChanges.Add($"Rewire PlayerHealth.fadeController -> {GetPath(primaryFade.transform)}");
        }

        foreach (SceneChanger sc in Object.FindObjectsByType<SceneChanger>(FindObjectsInactive.Include))
        {
            string cur = sc.fadeController != null ? GetPath(sc.fadeController.transform) : "NULL";
            sb.AppendLine($"  - SceneChanger ({GetPath(sc.transform)}) -> {cur}");
            if (primaryFade != null && sc.fadeController != primaryFade)
                fadeWiringChanges.Add($"Rewire SceneChanger.fadeController -> {GetPath(primaryFade.transform)}");
        }

        foreach (TeleportPoint tp in Object.FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include))
        {
            string cur = tp.fadeInOut != null ? GetPath(tp.fadeInOut.transform) : "NULL";
            sb.AppendLine($"  - TeleportPoint ({GetPath(tp.transform)}) -> {cur}");
            if (primaryFade != null && tp.fadeInOut != primaryFade)
                fadeWiringChanges.Add($"Rewire {tp.name}.fadeInOut -> {GetPath(primaryFade.transform)}");
        }

        if (fadeWiringChanges.Count > 0 || duplicateFadeCanvasRoot != null || needsAnimatorAssign || needsControllerCopy)
        {
            sb.AppendLine("  Planned Fade Actions:");
            if (needsAnimatorAssign) sb.AppendLine("  * Assign primaryFade.animator from same GameObject.");
            if (needsControllerCopy) sb.AppendLine("  * Copy RuntimeAnimatorController from duplicate Fade to primary Fade.");
            foreach (string c in fadeWiringChanges) sb.AppendLine("  * " + c);
            if (duplicateFadeCanvasRoot != null)
                sb.AppendLine($"  * Delete duplicate Fade Canvas: {GetPath(duplicateFadeCanvasRoot.transform)}");
        }
        else
        {
            sb.AppendLine("  (Fade wiring already unified and clean)");
        }

        sb.AppendLine();

        // 2. Inspect disabled legacy 'Scene [OFF]'
        sb.AppendLine("[2] Legacy Disabled 'Scene [OFF]' Root:");
        if (scene.IsValid())
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeSelf && string.Equals(root.name, "Scene", StringComparison.Ordinal))
                {
                    bool hasLegacyElevation = root.GetComponentsInChildren<MonoBehaviour>(true)
                        .Any(mb => mb != null && (mb.GetType().Name == "ElevationController" || mb.GetType().Name == "Relay"));
                    if (hasLegacyElevation)
                    {
                        legacySceneRoot = root;
                        int childCount = root.GetComponentsInChildren<Transform>(true).Length;
                        sb.AppendLine($"  * Found inactive '{root.name}' ({childCount} objects, contains legacy ElevationController/Relay) -> WILL DELETE");
                        break;
                    }
                }
            }
        }
        if (legacySceneRoot == null)
            sb.AppendLine("  (None found - already removed)");

        sb.AppendLine();

        // 3. Inspect GameManager.persistentObjects
        sb.AppendLine("[3] GameManager.persistentObjects:");
        targetGameManager = Object.FindAnyObjectByType<GameManager>(FindObjectsInactive.Include);
        if (targetGameManager != null && targetGameManager.persistentObjects != null)
        {
            foreach (GameObject go in targetGameManager.persistentObjects)
            {
                if (go == null) continue;
                bool isRoot = go.transform.parent == null;
                if (!isRoot) childEntriesInPersistentList++;
                sb.AppendLine($"  - {go.name} ({(isRoot ? "ROOT - keep" : "CHILD - redundant")})");
            }
            if (childEntriesInPersistentList > 0)
                sb.AppendLine($"  * Will remove {childEntriesInPersistentList} child entry/entries, keeping only root object(s).");
            else
                sb.AppendLine("  (Already root-only)");
        }
        else
        {
            sb.AppendLine("  (No GameManager found)");
        }

        previewText = sb.ToString();
    }

    private bool HasActionableWork()
    {
        bool fadeWork = unifyFadeCanvases &&
                        (fadeWiringChanges.Count > 0 || duplicateFadeCanvasRoot != null || needsAnimatorAssign || needsControllerCopy);
        bool sceneWork = removeDisabledLegacyScene && legacySceneRoot != null;
        bool gmWork = tidyGameManagerPersistentList && targetGameManager != null && childEntriesInPersistentList > 0;
        return fadeWork || sceneWork || gmWork;
    }

    private void ApplyCleanup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        Undo.SetCurrentGroupName("Iteration D Scene Cleanup");
        int undoGroup = Undo.GetCurrentGroup();
        int actionsApplied = 0;

        if (unifyFadeCanvases && primaryFade != null)
        {
            Animator primaryAnim = primaryFade.animator != null ? primaryFade.animator : primaryFade.GetComponent<Animator>();

            if (needsAnimatorAssign && primaryAnim != null)
            {
                Undo.RecordObject(primaryFade, "Assign Primary Fade Animator");
                primaryFade.animator = primaryAnim;
                EditorUtility.SetDirty(primaryFade);
                actionsApplied++;
            }

            if (needsControllerCopy && duplicateFade != null && primaryAnim != null)
            {
                Animator dupAnim = duplicateFade.animator != null ? duplicateFade.animator : duplicateFade.GetComponent<Animator>();
                if (dupAnim != null && dupAnim.runtimeAnimatorController != null)
                {
                    Undo.RecordObject(primaryAnim, "Copy Fade AnimatorController");
                    primaryAnim.runtimeAnimatorController = dupAnim.runtimeAnimatorController;
                    EditorUtility.SetDirty(primaryAnim);
                    actionsApplied++;
                }
            }

            foreach (PlayerHealth ph in Object.FindObjectsByType<PlayerHealth>(FindObjectsInactive.Include))
            {
                if (ph.fadeController != primaryFade)
                {
                    Undo.RecordObject(ph, "Unify PlayerHealth Fade");
                    ph.fadeController = primaryFade;
                    EditorUtility.SetDirty(ph);
                    actionsApplied++;
                }
            }

            foreach (SceneChanger sc in Object.FindObjectsByType<SceneChanger>(FindObjectsInactive.Include))
            {
                if (sc.fadeController != primaryFade)
                {
                    Undo.RecordObject(sc, "Unify SceneChanger Fade");
                    sc.fadeController = primaryFade;
                    EditorUtility.SetDirty(sc);
                    actionsApplied++;
                }
            }

            foreach (TeleportPoint tp in Object.FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include))
            {
                if (tp.fadeInOut != primaryFade)
                {
                    Undo.RecordObject(tp, "Unify TeleportPoint Fade");
                    tp.fadeInOut = primaryFade;
                    EditorUtility.SetDirty(tp);
                    actionsApplied++;
                }
            }

            if (duplicateFadeCanvasRoot != null)
            {
                Undo.DestroyObjectImmediate(duplicateFadeCanvasRoot);
                actionsApplied++;
            }
        }

        if (removeDisabledLegacyScene && legacySceneRoot != null)
        {
            Undo.DestroyObjectImmediate(legacySceneRoot);
            actionsApplied++;
        }

        if (tidyGameManagerPersistentList && targetGameManager != null && targetGameManager.persistentObjects != null && childEntriesInPersistentList > 0)
        {
            Undo.RecordObject(targetGameManager, "Tidy GameManager Persistent Objects");
            targetGameManager.persistentObjects = targetGameManager.persistentObjects
                .Where(go => go != null && go.transform.parent == null)
                .Distinct()
                .ToArray();
            EditorUtility.SetDirty(targetGameManager);
            actionsApplied++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        string msg = $"Applied {actionsApplied} Iteration D cleanup action(s). Press Ctrl+S to save SinglePlayerScene.";
        Debug.Log("[IterationD] " + msg);
        RunDryRunScan();
        statusMessage = msg;
    }

    private static string GetPath(Transform tr)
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