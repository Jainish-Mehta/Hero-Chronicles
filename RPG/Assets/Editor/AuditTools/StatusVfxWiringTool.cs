using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StatusVfxWiringTool
{
    private const string VfxFolder = "Assets/Prefabs/VFX";
    private const string GoblinPrefabPath = "Assets/Prefabs/RedGoblin.prefab";

    [MenuItem("Dungeon/Wire VFX Prefabs & Enemy Status")]
    public static void WireAll()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Wire VFX Prefabs & Enemy Status");
        int undoGroup = Undo.GetCurrentGroup();

        List<string> report = new List<string>();

        // 1. Wire all 9 VFX prefabs onto SkillManager
        SkillManager sm = Object.FindAnyObjectByType<SkillManager>(FindObjectsInactive.Include);
        if (sm != null)
        {
            Undo.RecordObject(sm, "Wire SkillManager VFX Prefabs");
            sm.fireballProjectilePrefab = LoadVfx("Fireball_Projectile");
            sm.fireballExplosionPrefab = LoadVfx("Fireball_Explosion");
            sm.iceProjectilePrefab = LoadVfx("Ice_Projectile");
            sm.iceRingBurstPrefab = LoadVfx("Ice_RingBurst");
            sm.iceCrystalFreezePrefab = LoadVfx("Ice_CrystalFreeze");
            sm.iceCrystalShatterPrefab = LoadVfx("Ice_CrystalShatter");
            sm.thunderStrikePrefab = LoadVfx("Thunder_Strike");
            sm.poisonSplashPrefab = LoadVfx("Poison_Splash");
            sm.poisonLoopPrefab = LoadVfx("Poison_Loop");
            EditorUtility.SetDirty(sm);
            report.Add("Assigned all 9 VFX prefabs onto SkillManager.");
        }
        else
        {
            report.Add("WARNING: SkillManager not found in scene.");
        }

        // 2. Add EnemyStatusController to RedGoblin.prefab (for future respawned clones)
        if (AssetDatabase.LoadAssetAtPath<GameObject>(GoblinPrefabPath) != null)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(GoblinPrefabPath))
            {
                GameObject root = scope.prefabContentsRoot;
                if (root.GetComponent<EnemyStatusController>() == null)
                {
                    root.AddComponent<EnemyStatusController>();
                    report.Add("Added EnemyStatusController to Assets/Prefabs/RedGoblin.prefab.");
                }
                else
                {
                    report.Add("RedGoblin.prefab already has EnemyStatusController.");
                }
            }
        }

        // 3. Ensure every enemy currently in the scene has EnemyStatusController
        EnemyHealth[] sceneEnemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int addedCount = 0;
        foreach (EnemyHealth eh in sceneEnemies)
        {
            if (eh != null && eh.GetComponent<EnemyStatusController>() == null)
            {
                Undo.AddComponent<EnemyStatusController>(eh.gameObject);
                addedCount++;
            }
        }
        report.Add($"Verified EnemyStatusController on {sceneEnemies.Length} scene enemies ({addedCount} newly added).");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = string.Join("\n• ", report);
        Debug.Log("[StatusVfxWiringTool] Complete:\n• " + summary);
        EditorUtility.DisplayDialog("VFX & Status Wiring Complete", "• " + summary, "OK");
    }

    private static GameObject LoadVfx(string prefabName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{VfxFolder}/{prefabName}.prefab");
        if (prefab == null)
            Debug.LogWarning($"[StatusVfxWiringTool] Missing VFX prefab: {VfxFolder}/{prefabName}.prefab");
        return prefab;
    }
}