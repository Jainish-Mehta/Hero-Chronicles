using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SFXSceneAutoWirer
{
    public const string SfxFolder = "Assets/Audio/SFX";
    public static readonly string[] TargetScenes =
    {
        "Assets/Scenes/Home Scene.unity",
        "Assets/Scenes/SinglePlayerScene.unity"
    };

    [MenuItem("Hero Chronicles/Audit Tools/Wire All 33 SFX Clips & Sync Volumes")]
    public static void WireAllSfxIntoScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string prevScenePath = SceneManager.GetActiveScene().path;
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureOptimalAudioImportSettings();

        int scenesUpdated = 0;
        int totalClipsAssigned = 0;
        var missingClips = new List<string>();

        foreach (string scenePath in TargetScenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                Debug.LogWarning($"[SFXAutoWirer] Scene not found: {scenePath}");
                continue;
            }

            Scene sc = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SFXManager mgr = UnityEngine.Object.FindAnyObjectByType<SFXManager>(FindObjectsInactive.Include);
            if (mgr == null)
            {
                GameObject go = new GameObject("SFXManager");
                mgr = go.AddComponent<SFXManager>();
                Debug.Log($"[SFXAutoWirer] Created SFXManager in {scenePath}");
            }

            int assigned = AssignAllClips(mgr, missingClips);
            ApplyRecommendedTunedVolumes(mgr);
            totalClipsAssigned = Math.Max(totalClipsAssigned, assigned);
            EditorUtility.SetDirty(mgr);

            if (scenePath.EndsWith("SinglePlayerScene.unity", StringComparison.OrdinalIgnoreCase))
            {
                PlayerHealth ph = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
                if (ph != null && ph.GetComponent<PlayerFootstepSFX>() == null)
                {
                    ph.gameObject.AddComponent<PlayerFootstepSFX>();
                    EditorUtility.SetDirty(ph.gameObject);
                    Debug.Log($"[SFXAutoWirer] Attached PlayerFootstepSFX to '{ph.gameObject.name}' in SinglePlayerScene.");
                }
            }

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            scenesUpdated++;
            Debug.Log($"[SFXAutoWirer] Saved '{scenePath}' with {assigned}/33 SFX clips wired + tuned volumes synced.");
        }

        if (!string.IsNullOrEmpty(prevScenePath) && AssetDatabase.LoadAssetAtPath<SceneAsset>(prevScenePath) != null)
            EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);

        string msg = $"Wired {totalClipsAssigned}/33 SFX clips & synced tuned volumes across {scenesUpdated} scenes (Home Scene & SinglePlayerScene).";
        if (missingClips.Count > 0)
            msg += "\n\nMissing Audio Clips:\n- " + string.Join("\n- ", missingClips);

        Debug.Log("[SFXAutoWirer] " + msg);
        EditorUtility.DisplayDialog("Hero Chronicles - SFX Auto-Wirer (33 Clips)", msg, "OK");
    }

    public static void SyncVolumesFromSourceToBothScenes(SFXManager source)
    {
        if (source == null) return;
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Exit Play Mode First", "Copy or note your changes, exit Play Mode, then sync volumes across scenes.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Snapshot floats from source
        float uiCat = source.uiCategoryVolume, progCat = source.progressionCategoryVolume, worldCat = source.worldCategoryVolume, combatCat = source.combatCategoryVolume, footCat = source.footstepCategoryVolume;
        float uiClick = source.uiClickVolume, uiDeny = source.uiDenyVolume, menuOpen = source.menuOpenVolume, menuClose = source.menuCloseVolume;
        float pickup = source.itemPickupVolume, heal = source.healVolume, equip = source.equipGearVolume, coin = source.coinTransactionVolume;
        float merge = source.mergeEnhanceVolume, ascend = source.rarityAscendVolume, skill = source.skillConfirmVolume, quest = source.questFanfareVolume, lvlUp = source.levelUpVolume;
        float wpUnl = source.waypointUnlockVolume, wpTp = source.waypointTeleportVolume, ambush = source.ambushAlertVolume;
        float sword = source.swordHitVolume, swing = source.weaponSwingVolume, arrHit = source.arrowHitVolume;
        float fire = source.fireMagicVolume, iceShot = source.iceShotVolume, iceFrz = source.iceFreezeVolume, thunder = source.thunderMagicVolume;
        float mCast = source.magicCastVolume, hImp = source.hitImpactVolume, pDeath = source.playerDeathVolume, eHitP = source.enemyHitPlayerVolume;
        float eDeath = source.enemyDeathVolume, aThunk = source.arrowThunkVolume, poison = source.poisonProcVolume, iShat = source.iceShatterVolume;
        float fGrass = source.footstepGrassVolume, fSand = source.footstepSandVolume, fWood = source.footstepWoodVolume, fStone = source.footstepStoneVolume;

        string prevScene = SceneManager.GetActiveScene().path;
        int synced = 0;
        foreach (string scenePath in TargetScenes)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) continue;
            Scene sc = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SFXManager mgr = UnityEngine.Object.FindAnyObjectByType<SFXManager>(FindObjectsInactive.Include);
            if (mgr == null) continue;

            mgr.uiCategoryVolume = uiCat; mgr.progressionCategoryVolume = progCat; mgr.worldCategoryVolume = worldCat; mgr.combatCategoryVolume = combatCat; mgr.footstepCategoryVolume = footCat;
            mgr.uiClickVolume = uiClick; mgr.uiDenyVolume = uiDeny; mgr.menuOpenVolume = menuOpen; mgr.menuCloseVolume = menuClose;
            mgr.itemPickupVolume = pickup; mgr.healVolume = heal; mgr.equipGearVolume = equip; mgr.coinTransactionVolume = coin;
            mgr.mergeEnhanceVolume = merge; mgr.rarityAscendVolume = ascend; mgr.skillConfirmVolume = skill; mgr.questFanfareVolume = quest; mgr.levelUpVolume = lvlUp;
            mgr.waypointUnlockVolume = wpUnl; mgr.waypointTeleportVolume = wpTp; mgr.ambushAlertVolume = ambush;
            mgr.swordHitVolume = sword; mgr.weaponSwingVolume = swing; mgr.arrowHitVolume = arrHit;
            mgr.fireMagicVolume = fire; mgr.iceShotVolume = iceShot; mgr.iceFreezeVolume = iceFrz; mgr.thunderMagicVolume = thunder;
            mgr.magicCastVolume = mCast; mgr.hitImpactVolume = hImp; mgr.playerDeathVolume = pDeath; mgr.enemyHitPlayerVolume = eHitP;
            mgr.enemyDeathVolume = eDeath; mgr.arrowThunkVolume = aThunk; mgr.poisonProcVolume = poison; mgr.iceShatterVolume = iShat;
            mgr.footstepGrassVolume = fGrass; mgr.footstepSandVolume = fSand; mgr.footstepWoodVolume = fWood; mgr.footstepStoneVolume = fStone;

            EditorUtility.SetDirty(mgr);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            synced++;
        }

        if (!string.IsNullOrEmpty(prevScene) && AssetDatabase.LoadAssetAtPath<SceneAsset>(prevScene) != null)
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        EditorUtility.DisplayDialog("SFX Volumes Synced", $"Synced all 35 volume sliders across {synced} scenes (Home Scene & SinglePlayerScene).", "OK");
    }

    public static void ApplyRecommendedTunedVolumes(SFXManager mgr)
    {
        if (mgr == null) return;
        mgr.uiCategoryVolume = 1.00f;
        mgr.progressionCategoryVolume = 1.00f;
        mgr.worldCategoryVolume = 1.00f;
        mgr.combatCategoryVolume = 1.00f;
        mgr.footstepCategoryVolume = 1.00f;

        mgr.uiClickVolume = 0.30f;
        mgr.uiDenyVolume = 0.15f;
        mgr.menuOpenVolume = 0.15f;
        mgr.menuCloseVolume = 0.15f;

        mgr.itemPickupVolume = 0.13f;
        mgr.healVolume = 0.18f;
        mgr.equipGearVolume = 0.19f;
        mgr.coinTransactionVolume = 0.19f;
        mgr.mergeEnhanceVolume = 0.20f;
        mgr.rarityAscendVolume = 0.20f;
        mgr.skillConfirmVolume = 0.19f;
        mgr.questFanfareVolume = 0.20f;
        mgr.levelUpVolume = 0.20f;

        mgr.waypointUnlockVolume = 0.20f;
        mgr.waypointTeleportVolume = 0.20f;
        mgr.ambushAlertVolume = 0.25f;

        mgr.swordHitVolume = 0.20f;
        mgr.weaponSwingVolume = 0.18f;
        mgr.arrowHitVolume = 0.20f;
        mgr.fireMagicVolume = 0.22f;
        mgr.iceShotVolume = 0.20f;
        mgr.iceFreezeVolume = 0.18f;
        mgr.thunderMagicVolume = 0.22f;

        mgr.magicCastVolume = 0.15f;
        mgr.hitImpactVolume = 0.15f;
        mgr.playerDeathVolume = 0.15f;
        mgr.enemyHitPlayerVolume = 0.15f;
        mgr.enemyDeathVolume = 0.15f;
        mgr.arrowThunkVolume = 0.15f;
        mgr.poisonProcVolume = 0.15f;
        mgr.iceShatterVolume = 0.15f;

        mgr.footstepGrassVolume = 0.10f;
        mgr.footstepSandVolume = 0.10f;
        mgr.footstepWoodVolume = 0.10f;
        mgr.footstepStoneVolume = 0.10f;
    }

    private static void ConfigureOptimalAudioImportSettings()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder });
        int tuned = 0;
        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            if (!path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) &&
                !path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) continue;

            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (importer == null || clip == null) continue;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType desiredLoad = clip.length < 0.75f
                ? AudioClipLoadType.DecompressOnLoad
                : AudioClipLoadType.CompressedInMemory;

            bool dirty = false;
            if (!importer.forceToMono) { importer.forceToMono = true; dirty = true; }
            if (settings.loadType != desiredLoad) { settings.loadType = desiredLoad; dirty = true; }
            if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.85f;
                dirty = true;
            }

            if (dirty)
            {
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                tuned++;
            }
        }
        if (tuned > 0)
            Debug.Log($"[SFXAutoWirer] Optimized AudioImporter settings on {tuned} audio clip(s).");
    }

    private static int AssignAllClips(SFXManager mgr, List<string> missing)
    {
        int count = 0;
        count += BindAny(ref mgr.uiClickClip,          new[] { "SFX_UI_Click.wav" },                          missing);
        count += BindAny(ref mgr.uiDenyClip,           new[] { "SFX_UI_Deny.wav" },                           missing);
        count += BindAny(ref mgr.menuOpenClip,         new[] { "SFX_Menu_Open.wav" },                         missing);
        count += BindAny(ref mgr.menuCloseClip,        new[] { "SFX_Menu_Close.wav" },                        missing);
        count += BindAny(ref mgr.itemPickupClip,       new[] { "SFX_Item_Pickup.wav" },                       missing);
        count += BindAny(ref mgr.healClip,             new[] { "SFX_Heal_Potion.wav" },                       missing);
        count += BindAny(ref mgr.equipGearClip,        new[] { "SFX_Equip_Gear.wav" },                        missing);
        count += BindAny(ref mgr.coinTransactionClip,  new[] { "SFX_Coin_Transaction.wav" },                  missing);
        count += BindAny(ref mgr.mergeEnhanceClip,     new[] { "SFX_Merge_Enhance.wav" },                     missing);
        count += BindAny(ref mgr.rarityAscendClip,     new[] { "SFX_Rarity_Ascend.wav" },                     missing);
        count += BindAny(ref mgr.skillConfirmClip,     new[] { "SFX_Skill_Confirm.wav" },                     missing);
        count += BindAny(ref mgr.questFanfareClip,     new[] { "SFX_Quest_Fanfare.wav" },                     missing);
        count += BindAny(ref mgr.levelUpClip,          new[] { "SFX_Level_Up.wav" },                          missing);
        count += BindAny(ref mgr.waypointUnlockClip,   new[] { "SFX_Waypoint_Unlock.wav" },                   missing);
        count += BindAny(ref mgr.waypointTeleportClip, new[] { "SFX_Waypoint_Teleport.wav" },                 missing);
        count += BindAny(ref mgr.ambushAlertClip,      new[] { "SFX_Ambush_Alert.wav" },                      missing);

        // 7 Combat & Magic Clips (matches converted .wav OR original .mp3 seamlessly!)
        count += BindAny(ref mgr.swordHitClip,         new[] { "SFX_Sword_Hit.wav", "Sword.mp3" },            missing);
        count += BindAny(ref mgr.weaponSwingClip,      new[] { "SFX_Weapon_Swing.wav", "Arrow or Spear.mp3" },missing);
        count += BindAny(ref mgr.arrowHitClip,         new[] { "SFX_Arrow_Hit.wav", "Arrow Hit.mp3" },        missing);
        count += BindAny(ref mgr.fireMagicClip,        new[] { "SFX_Fire_Magic.wav", "Fire Magic.mp3" },      missing);
        count += BindAny(ref mgr.iceShotClip,          new[] { "SFX_Ice_Shot.wav", "Ice Shot.mp3" },          missing);
        count += BindAny(ref mgr.iceFreezeClip,        new[] { "SFX_Ice_Freeze.wav", "Freeze.mp3" },          missing);
        count += BindAny(ref mgr.thunderMagicClip,     new[] { "SFX_Thunder_Magic.wav", "lighting.mp3" },     missing);

        // Legacy fallback slots also populated so 0 slots remain None
        if (mgr.fireMagicClip != null) mgr.magicCastClip = mgr.fireMagicClip;
        if (mgr.swordHitClip != null)  mgr.hitImpactClip = mgr.swordHitClip;

        count += BindAny(ref mgr.playerDeathClip,      new[] { "SFX_Player_Death.wav" },                      missing);
        count += BindAny(ref mgr.enemyHitPlayerClip,   new[] { "SFX_Enemy_Hit_Player.wav" },                  missing);
        count += BindAny(ref mgr.enemyDeathClip,       new[] { "SFX_Enemy_Death.wav" },                       missing);
        count += BindAny(ref mgr.arrowThunkClip,       new[] { "SFX_Arrow_Thunk.wav" },                       missing);
        count += BindAny(ref mgr.poisonProcClip,       new[] { "SFX_Poison_Proc.wav" },                       missing);
        count += BindAny(ref mgr.iceShatterClip,       new[] { "SFX_Ice_Shatter.wav" },                       missing);
        count += BindAny(ref mgr.footstepGrassClip,    new[] { "SFX_Footstep_Grass.wav" },                    missing);
        count += BindAny(ref mgr.footstepSandClip,     new[] { "SFX_Footstep_Sand.wav" },                     missing);
        count += BindAny(ref mgr.footstepWoodClip,     new[] { "SFX_Footstep_Wood.wav" },                     missing);
        count += BindAny(ref mgr.footstepStoneClip,    new[] { "SFX_Footstep_Stone.wav" },                    missing);
        return count;
    }

    private static int BindAny(ref AudioClip field, string[] candidates, List<string> missing)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            string path = SfxFolder + "/" + candidates[i];
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null)
            {
                field = clip;
                return 1;
            }
        }
        string label = string.Join(" / ", candidates);
        if (!missing.Contains(label)) missing.Add(label);
        return 0;
    }
}