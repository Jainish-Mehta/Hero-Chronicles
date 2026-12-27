using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// =============================================================================
// 1. SCENE AUTO-WIRER & SAFE DUPLICATE RENAMER
// =============================================================================
public static class SceneAutoWirerAndRenamer
{
    public static void AutoAssignInspectorFields()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) { Debug.LogWarning("[SceneAutoWirer] No active scene loaded."); return; }

        Undo.SetCurrentGroupName("Auto-Assign Safe Inspector Fields");
        int undoGroup = Undo.GetCurrentGroup();
        int fixes = 0;

        Transform uiManagerTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager");
        if (uiManagerTr != null)
        {
            Component uiManager = uiManagerTr.GetComponent("UIManager");
            if (uiManager != null)
            {
                using (SerializedObject so = new SerializedObject(uiManager))
                {
                    fixes += AssignObjectIfNull(so, "mobileControls", FindByPath(scene, "===Camera===/Player/MobileControls")?.gameObject);
                    fixes += AssignObjectIfNull(so, "characterSwitchHud", FindByPath(scene, "===Camera===/Player/Character Switch")?.gameObject);
                    fixes += AssignObjectIfNull(so, "inventoryHud", FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/Inventory Canvas")?.gameObject);
                    so.ApplyModifiedProperties();
                }
            }
        }

        Transform itemPanel = FindByPath(scene, "SCENE FOLDER/Shop Canvas/ShopPanel/ItemPanel");
        if (itemPanel != null && itemPanel.childCount > 1)
        {
            Component templateInfo = itemPanel.GetChild(0).Find("InfoButton")?.GetComponent("InfoButton");
            if (templateInfo != null)
            {
                using (SerializedObject srcSo = new SerializedObject(templateInfo))
                {
                    for (int i = 1; i < itemPanel.childCount; i++)
                    {
                        Component targetInfo = itemPanel.GetChild(i).Find("InfoButton")?.GetComponent("InfoButton");
                        if (targetInfo == null) continue;
                        using (SerializedObject dstSo = new SerializedObject(targetInfo))
                        {
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "infoCanvas");
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "itemName");
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "itemDescription");
                            fixes += CopyObjArrayIfEmpty(srcSo, dstSo, "itemBuffs");
                            dstSo.ApplyModifiedProperties();
                        }
                    }
                }
            }
        }

        Transform statsCanvasTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas");
        if (statsCanvasTr != null)
        {
            Component statsMgr = statsCanvasTr.GetComponent("StatsManager");
            if (statsMgr != null)
            {
                using (SerializedObject so = new SerializedObject(statsMgr))
                {
                    fixes += SetIntIfDifferent(so, "maxHealth", 20);
                    fixes += SetIntIfDifferent(so, "currentHealth", 20);
                    fixes += SetIntIfDifferent(so, "damageLimit", 999);
                    so.ApplyModifiedProperties();
                }
            }
        }

        Transform mainCamTr = FindByPath(scene, "===Camera===/Main Camera");
        if (mainCamTr != null)
        {
            AudioListener listener = mainCamTr.GetComponent<AudioListener>();
            if (listener != null && !listener.enabled)
            {
                Undo.RecordObject(listener, "Enable Main Camera AudioListener");
                listener.enabled = true;
                fixes++;
            }
        }

        Transform questCanvasTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/QuestCanvas");
        if (questCanvasTr != null)
        {
            Component oldNewQm = questCanvasTr.GetComponent("NewQuestManager");
            if (oldNewQm != null) { Undo.DestroyObjectImmediate(oldNewQm); fixes++; }
        }

        foreach (string path in new[] { "SCENE FOLDER/Terrain/SHOPs/Shop/House1 1_0", "SCENE FOLDER/Terrain/SHOPs/Shop (1)/House1 1_0" })
        {
            Transform houseTr = FindByPath(scene, path);
            if (houseTr == null) continue;
            Component dupShop = houseTr.GetComponent("ShopInteraction");
            if (dupShop is Behaviour b && !b.enabled) { Undo.DestroyObjectImmediate(dupShop); fixes++; }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (fixes > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SceneAutoWirer] Applied {fixes} Inspector assignment/cleanup fixes. Press Ctrl+S to save.");
    }

    public static void AutoRenameSafeDuplicates()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) { Debug.LogWarning("[SceneAutoWirer] No active scene loaded."); return; }

        Undo.SetCurrentGroupName("Auto-Rename Safe Hierarchy Duplicates");
        int undoGroup = Undo.GetCurrentGroup();
        int renamed = 0;

        renamed += RenameExact(scene, "ALL NPCs/Wanderer NPCs /NPC (1)", "NPC_Wanderer_Bob");
        renamed += RenameExact(scene, "ALL NPCs/Colored NPCs/Fetch Item/YellowNPC", "Solomon_FetchItem");
        renamed += RenameExact(scene, "ALL NPCs/Colored NPCs/Collect Some Materials/YellowNPC (1)", "Solomon_GatherMaterials");

        renamed += RenameChildrenSequentially(scene, "ENEMY FOLDER/Enemies", "RedGoblin");
        renamed += RenameChildrenSequentially(scene, "ENEMY FOLDER/Enemy Respawn Points", "EnemyRespawn");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/QuestCanvas/QuestLog/QuestSlots", "QuestSlot");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas/StatsPanel/TitleBanner/TextPanel", "StatsSlot");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/Inventory Canvas/ItemSlots", "InventorySlot");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Shop Canvas/ShopPanel/ItemPanel", "ShopSlot");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Terrain/SHOPs", "Shop");
        renamed += RenameMatchingChildren(scene, "SCENE FOLDER/Terrain/Teleport", "TeleportPoint", "TeleportPoint");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Wood", "Wood");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Bones", "Bone");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Steak", "Steak");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Mushroom", "Mushroom");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Pumpkin", "Pumpkin");

        Undo.CollapseUndoOperations(undoGroup);
        if (renamed > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SceneAutoWirer] Safely renamed {renamed} objects. Press Ctrl+S to save.");
    }

    private static int RenameExact(Scene scene, string path, string newName)
    {
        Transform tr = FindByPath(scene, path);
        if (tr == null || tr.gameObject.name == newName) return 0;
        Undo.RecordObject(tr.gameObject, "Auto Rename Object");
        tr.gameObject.name = newName;
        return 1;
    }

    private static int RenameChildrenSequentially(Scene scene, string parentPath, string prefix)
    {
        Transform parent = FindByPath(scene, parentPath);
        if (parent == null) return 0;
        int count = 0;
        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject child = parent.GetChild(i).gameObject;
            string targetName = $"{prefix}_{i + 1:D2}";
            if (child.name == targetName) continue;
            Undo.RecordObject(child, "Auto Rename Child");
            child.name = targetName;
            count++;
        }
        return count;
    }

    private static int RenameMatchingChildren(Scene scene, string parentPath, string requiredComp, string prefix)
    {
        Transform parent = FindByPath(scene, parentPath);
        if (parent == null) return 0;
        int index = 1, count = 0;
        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (child.GetComponent(requiredComp) == null) continue;
            string targetName = $"{prefix}_{index++:D2}";
            if (child.name == targetName) continue;
            Undo.RecordObject(child, "Auto Rename Matching Child");
            child.name = targetName;
            count++;
        }
        return count;
    }

    private static int AssignObjectIfNull(SerializedObject so, string propName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || prop.objectReferenceValue != null || value == null) return 0;
        prop.objectReferenceValue = value;
        return 1;
    }

    private static int CopyObjPropIfNull(SerializedObject src, SerializedObject dst, string propName)
    {
        SerializedProperty s = src.FindProperty(propName), d = dst.FindProperty(propName);
        if (s == null || d == null || d.objectReferenceValue != null || s.objectReferenceValue == null) return 0;
        d.objectReferenceValue = s.objectReferenceValue;
        return 1;
    }

    private static int CopyObjArrayIfEmpty(SerializedObject src, SerializedObject dst, string propName)
    {
        SerializedProperty s = src.FindProperty(propName), d = dst.FindProperty(propName);
        if (s == null || d == null || !s.isArray || !d.isArray || d.arraySize > 0 || s.arraySize == 0) return 0;
        d.arraySize = s.arraySize;
        for (int i = 0; i < s.arraySize; i++)
            d.GetArrayElementAtIndex(i).objectReferenceValue = s.GetArrayElementAtIndex(i).objectReferenceValue;
        return 1;
    }

    private static int SetIntIfDifferent(SerializedObject so, string propName, int targetValue)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || prop.intValue == targetValue) return 0;
        prop.intValue = targetValue;
        return 1;
    }

    private static Transform FindByPath(Scene scene, string fullPath)
    {
        string[] parts = fullPath.Split('/');
        if (parts.Length == 0) return null;
        Transform current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == parts[0]) { current = root.transform; break; }
        for (int i = 1; i < parts.Length && current != null; i++) current = current.Find(parts[i]);
        return current;
    }
}

// =============================================================================
// 2. NPC OVERHEAD NAME TAG AUTO-SETUP
// =============================================================================
public static class NPCNameTagAutoSetup
{
    private const string ActorFolder = "Assets/Scripts/NPC/ActorSO";
    private static readonly string[] IgnoredActorNames = { "player", "warrior", "bluewarrior", "blue warrior", "traveller", "traveler", "hero", "unknown" };
    private static readonly (string pathContains, string exactLeafName, string targetActorName)[] UniqueIdentityRules =
    {
        ("Collect Some Materials", null, "Garrick"),
        ("Wanderer NPCs", null, "Rowan"),
        ("Greetings", "Villager", "Bram"),
        ("Greetings", "Villager 1", "Cedric"),
        ("Greetings", "Villager 2", "Mira")
    };

    public static void AddOrRefreshAllNpcNameTags()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) { Debug.LogWarning("[NPCNameTag] No active scene loaded."); return; }

        Undo.SetCurrentGroupName("Add / Refresh All NPC Name Tags");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (var rule in UniqueIdentityRules)
            AssignUniqueActorToNpc(scene, rule.pathContains, rule.exactLeafName, rule.targetActorName);

        TMP_FontAsset bangersFont = FindBangersFont();
        NPC[] npcs = Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);

        int count = 0;
        var seenLabels = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var report = new StringBuilder("[NPCNameTag] Updated NPC Name Tags:\n");

        foreach (NPC npc in npcs)
        {
            if (npc == null) continue;
            NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
            if (tag == null) tag = Undo.AddComponent<NPC_NameTag>(npc.gameObject);
            else Undo.RecordObject(tag, "Refresh NPC Name Tag");

            if (tag.fontAsset == null && bangersFont != null) tag.fontAsset = bangersFont;
            if (Mathf.Approximately(tag.yOffset, 1.05f)) tag.yOffset = 1.35f;

            tag.BuildOrRefreshNameTag();
            string label = tag.ResolveDisplayName();
            report.AppendLine($"  - {npc.gameObject.name} -> \"{label}\"");

            if (!seenLabels.TryGetValue(label, out var owners)) { owners = new List<string>(); seenLabels[label] = owners; }
            owners.Add(npc.gameObject.name);
            count++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());

        int duplicateCount = 0;
        foreach (var kvp in seenLabels)
        {
            if (kvp.Value.Count > 1)
            {
                duplicateCount++;
                Debug.LogWarning($"[NPCNameTag] Duplicate label \"{kvp.Key}\" shared by: {string.Join(", ", kvp.Value)}");
            }
        }
        if (duplicateCount == 0) Debug.Log("[NPCNameTag] All NPCs have unique names (0 duplicates).");
    }

    private static void AssignUniqueActorToNpc(Scene scene, string pathContains, string exactLeafName, string targetActorName)
    {
        NPC_Talk[] allTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);
        NPC_Talk targetNpc = null;
        foreach (NPC_Talk talk in allTalks)
        {
            if (talk == null) continue;
            if (!GetHierarchyPath(talk.transform).Contains(pathContains)) continue;
            if (!string.IsNullOrEmpty(exactLeafName) && !string.Equals(talk.gameObject.name, exactLeafName, StringComparison.Ordinal)) continue;
            targetNpc = talk;
            break;
        }
        if (targetNpc == null || targetNpc.Conversations == null || targetNpc.Conversations.Count == 0) return;

        ActorSO currentActor = FindPrimaryNpcActor(targetNpc);
        if (currentActor == null || string.Equals(currentActor.actorName?.Trim(), targetActorName, StringComparison.OrdinalIgnoreCase)) return;

        string newActorPath = $"{ActorFolder}/{targetActorName}.asset";
        ActorSO newActor = AssetDatabase.LoadAssetAtPath<ActorSO>(newActorPath);
        if (newActor == null)
        {
            newActor = Object.Instantiate(currentActor);
            newActor.name = targetActorName;
            newActor.actorName = targetActorName;
            AssetDatabase.CreateAsset(newActor, newActorPath);
            EditorUtility.SetDirty(newActor);
        }
        else if (newActor.actorName != targetActorName) { newActor.actorName = targetActorName; EditorUtility.SetDirty(newActor); }

        var usedByOthers = new HashSet<DialogueSO>();
        foreach (NPC_Talk other in allTalks)
            if (other != null && other != targetNpc && other.Conversations != null)
                foreach (DialogueSO root in other.Conversations) CollectReachableDialogues(root, usedByOthers);

        var clonedMap = new Dictionary<DialogueSO, DialogueSO>();
        Undo.RecordObject(targetNpc, $"Assign {targetActorName} DialogueSOs");
        for (int i = 0; i < targetNpc.Conversations.Count; i++)
        {
            if (targetNpc.Conversations[i] == null) continue;
            targetNpc.Conversations[i] = RewriteActorInGraph(targetNpc.Conversations[i], currentActor, newActor, targetActorName, usedByOthers, clonedMap, new HashSet<DialogueSO>());
        }
        if (targetNpc.currentConversation != null && clonedMap.TryGetValue(targetNpc.currentConversation, out DialogueSO mappedCurrent))
            targetNpc.currentConversation = mappedCurrent;

        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static ActorSO FindPrimaryNpcActor(NPC_Talk talk)
    {
        var visited = new HashSet<DialogueSO>();
        foreach (DialogueSO convo in talk.Conversations)
        {
            ActorSO found = FindPrimaryActorInDialogue(convo, visited);
            if (found != null) return found;
        }
        return null;
    }

    private static ActorSO FindPrimaryActorInDialogue(DialogueSO node, HashSet<DialogueSO> visited)
    {
        if (node == null || !visited.Add(node)) return null;
        if (node.dialogueLines != null)
            foreach (DialogueLine line in node.dialogueLines)
                if (line?.actor != null && !IsIgnoredActor(line.actor.actorName) && !IsIgnoredActor(line.actor.name))
                    return line.actor;
        if (node.dialogueOptions != null)
            foreach (DialogueOption opt in node.dialogueOptions)
            {
                ActorSO found = FindPrimaryActorInDialogue(opt?.nextDialogue, visited);
                if (found != null) return found;
            }
        return null;
    }

    private static DialogueSO RewriteActorInGraph(
        DialogueSO node, ActorSO oldActor, ActorSO newActor, string suffix,
        HashSet<DialogueSO> usedByOthers, Dictionary<DialogueSO, DialogueSO> clonedMap, HashSet<DialogueSO> visited)
    {
        if (node == null) return null;
        if (clonedMap.TryGetValue(node, out DialogueSO alreadyCloned)) return alreadyCloned;

        DialogueSO target = node;
        if (usedByOthers.Contains(node) && ReferencesActor(node, oldActor))
        {
            string origPath = AssetDatabase.GetAssetPath(node);
            string dir = Path.GetDirectoryName(origPath)?.Replace("\\", "/") ?? "Assets/Scripts/NPC/DialogueSO";
            string fileName = Path.GetFileNameWithoutExtension(origPath);
            string newPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{fileName}_{suffix}.asset");
            target = Object.Instantiate(node);
            target.name = $"{fileName}_{suffix}";
            AssetDatabase.CreateAsset(target, newPath);
            clonedMap[node] = target;
        }

        if (!visited.Add(target)) return target;
        bool changed = false;
        if (target.dialogueLines != null)
            for (int i = 0; i < target.dialogueLines.Length; i++)
                if (target.dialogueLines[i] != null && target.dialogueLines[i].actor == oldActor)
                { target.dialogueLines[i].actor = newActor; changed = true; }

        if (target.dialogueOptions != null)
            for (int i = 0; i < target.dialogueOptions.Length; i++)
                if (target.dialogueOptions[i]?.nextDialogue != null)
                {
                    DialogueSO updatedNext = RewriteActorInGraph(target.dialogueOptions[i].nextDialogue, oldActor, newActor, suffix, usedByOthers, clonedMap, visited);
                    if (updatedNext != target.dialogueOptions[i].nextDialogue) { target.dialogueOptions[i].nextDialogue = updatedNext; changed = true; }
                }

        if (changed) EditorUtility.SetDirty(target);
        return target;
    }

    private static bool IsIgnoredActor(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string trimmed = name.Trim();
        foreach (string ignored in IgnoredActorNames)
            if (string.Equals(trimmed, ignored, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool ReferencesActor(DialogueSO node, ActorSO actor)
    {
        if (node?.dialogueLines == null) return false;
        foreach (DialogueLine line in node.dialogueLines) if (line != null && line.actor == actor) return true;
        return false;
    }

    private static void CollectReachableDialogues(DialogueSO node, HashSet<DialogueSO> set)
    {
        if (node == null || !set.Add(node) || node.dialogueOptions == null) return;
        foreach (DialogueOption opt in node.dialogueOptions)
            if (opt?.nextDialogue != null) CollectReachableDialogues(opt.nextDialogue, set);
    }

    private static string GetHierarchyPath(Transform tr)
    {
        string path = tr.name;
        while (tr.parent != null) { tr = tr.parent; path = tr.name + "/" + path; }
        return path;
    }

    private static TMP_FontAsset FindBangersFont()
    {
        string[] guids = AssetDatabase.FindAssets("Bangers SDF t:TMP_FontAsset");
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }
}

// =============================================================================
// 3. PLAYER EQUIPMENT AUTO-WIRER
// =============================================================================
public static class PlayerEquipmentAutoWirer
{
    public static void AutoWireEquipment()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) { Debug.LogWarning("[PlayerEquipmentAutoWirer] No active scene loaded."); return; }

        Transform playerTr = FindByPath(scene, "===Camera===/Player/BlueWarrior");
        if (playerTr == null) { Debug.LogError("[PlayerEquipmentAutoWirer] BlueWarrior not found."); return; }

        Undo.SetCurrentGroupName("Auto-Wire Player Equipment & Switch Buttons");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject playerObj = playerTr.gameObject;
        Animator animator = playerObj.GetComponent<Animator>();
        Player_Movement movement = playerObj.GetComponent<Player_Movement>();
        Player_Combat combat = playerObj.GetComponent<Player_Combat>();
        Player_ChangeEquipment equipment = playerObj.GetComponent<Player_ChangeEquipment>() ?? Undo.AddComponent<Player_ChangeEquipment>(playerObj);
        Player_Bow bow = playerObj.GetComponent<Player_Bow>() ?? Undo.AddComponent<Player_Bow>(playerObj);
        Player_Spear spear = playerObj.GetComponent<Player_Spear>() ?? Undo.AddComponent<Player_Spear>(playerObj);

        Undo.RecordObject(bow, "Wire Player_Bow");
        bow.launchPoint = playerTr.Find("LaunchPoint");
        bow.arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Arrow.prefab");
        bow.animator = animator;
        bow.playerMovement = movement;
        bow.joystick = FindByPath(scene, "===Camera===/Player/MobileControls/Joy Stick")?.GetComponent<SimpleJoystick>();
        bow.enabled = false;

        Undo.RecordObject(spear, "Wire Player_Spear");
        spear.attackPoint = playerTr.Find("AttackPoint");
        spear.statsUI = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas/StatsPanel")?.GetComponent<StatsUI>();
        spear.enemyLayer = LayerMask.GetMask("Enemy");
        spear.animator = animator;
        spear.Player = playerObj;
        spear.enabled = false;

        Undo.RecordObject(equipment, "Wire Player_ChangeEquipment");
        equipment.currentWeapon = Player_ChangeEquipment.WeaponType.Sword;
        equipment.combat = combat;
        equipment.bow = bow;
        equipment.spear = spear;
        equipment.animator = animator;

        if (movement != null)
        {
            Undo.RecordObject(movement, "Wire Player_Movement");
            movement.equipment = equipment;
            movement.playerSpear = spear;
        }

        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Sword", equipment.EquipSword);
        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Bow", equipment.EquipBow);
        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Spear", equipment.EquipSpear);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[PlayerEquipmentAutoWirer] Wired Player_ChangeEquipment, Bow, Spear, and switch buttons. Press Ctrl+S to save.");
    }

    private static void RewireButton(Scene scene, string path, UnityAction action)
    {
        Button btn = FindByPath(scene, path)?.GetComponent<Button>();
        if (btn == null) return;
        Undo.RecordObject(btn, "Rewire Weapon Switch Button");
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        UnityEventTools.AddVoidPersistentListener(btn.onClick, action);
    }

    private static Transform FindByPath(Scene scene, string fullPath)
    {
        string[] parts = fullPath.Split('/');
        if (parts.Length == 0) return null;
        Transform current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == parts[0]) { current = root.transform; break; }
        for (int i = 1; i < parts.Length && current != null; i++) current = current.Find(parts[i]);
        return current;
    }
}

// =============================================================================
// 4. STATUS & VFX PREFAB WIRER
// =============================================================================
public static class StatusVfxWiringTool
{
    private const string VfxFolder = "Assets/Prefabs/VFX";
    private const string GoblinPrefabPath = "Assets/Prefabs/RedGoblin.prefab";
    public static void WireAll()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Wire VFX Prefabs & Enemy Status");
        int undoGroup = Undo.GetCurrentGroup();
        var report = new List<string>();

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
        else report.Add("WARNING: SkillManager not found in scene.");

        if (AssetDatabase.LoadAssetAtPath<GameObject>(GoblinPrefabPath) != null)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(GoblinPrefabPath))
            {
                if (scope.prefabContentsRoot.GetComponent<EnemyStatusController>() == null)
                {
                    scope.prefabContentsRoot.AddComponent<EnemyStatusController>();
                    report.Add("Added EnemyStatusController to RedGoblin.prefab.");
                }
                else report.Add("RedGoblin.prefab already has EnemyStatusController.");
            }
        }

        EnemyHealth[] sceneEnemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
        int addedCount = 0;
        foreach (EnemyHealth eh in sceneEnemies)
            if (eh != null && eh.GetComponent<EnemyStatusController>() == null)
            { Undo.AddComponent<EnemyStatusController>(eh.gameObject); addedCount++; }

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
        if (prefab == null) Debug.LogWarning($"[StatusVfxWiringTool] Missing VFX prefab: {VfxFolder}/{prefabName}.prefab");
        return prefab;
    }
}

// =============================================================================
// 5. QUEST SO REPAIR & COMBAT BALANCE TOOL
// =============================================================================
public static class QuestSORepairAndBalanceTool
{
    private const string CanonicalSolomonPath = "Assets/Scripts/NPC/ActorSO/Solomon.asset";
    private const string DuplicateSolomonPath = "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Fetch Item Quest Starts/Solomon.asset";

    public static void RepairAllQuestAndDialogueSOs()
    {
        int fixes = 0;

        ActorSO solomon = AssetDatabase.LoadAssetAtPath<ActorSO>(CanonicalSolomonPath);
        ActorSO dupSolomon = AssetDatabase.LoadAssetAtPath<ActorSO>(DuplicateSolomonPath);
        ActorSO shin = AssetDatabase.LoadAssetAtPath<ActorSO>("Assets/Scripts/NPC/ActorSO/Shin.asset");
        ActorSO rio = AssetDatabase.LoadAssetAtPath<ActorSO>("Assets/Scripts/NPC/ActorSO/Rio.asset");
        ActorSO blueBob = AssetDatabase.LoadAssetAtPath<ActorSO>("Assets/Scripts/NPC/ActorSO/BlueActorSO.asset");
        ActorSO redBob = AssetDatabase.LoadAssetAtPath<ActorSO>("Assets/Scripts/NPC/ActorSO/RedActorSO.asset");

        ItemSO purse = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/Scripts/Inventory&Shop/ItemSOs/Purse.asset");
        ItemSO steak = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/Scripts/Inventory&Shop/ItemSOs/Steak.asset");
        ItemSO goldBag = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/Scripts/Inventory&Shop/ItemSOs/GoldBag.asset");
        ItemSO mushroom = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/Scripts/Inventory&Shop/ItemSOs/Mushroom.asset");

        if (solomon != null && dupSolomon != null)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:DialogueSO", new[] { "Assets" }))
            {
                DialogueSO dlg = AssetDatabase.LoadAssetAtPath<DialogueSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (dlg == null || dlg.dialogueLines == null) continue;
                bool changed = false;
                for (int i = 0; i < dlg.dialogueLines.Length; i++)
                    if (dlg.dialogueLines[i].actor == dupSolomon) { dlg.dialogueLines[i].actor = solomon; changed = true; }
                if (changed) { EditorUtility.SetDirty(dlg); fixes++; }
            }
        }

        QuestSO fetchPurse = GetOrCreateQuestSO(
            "Assets/Scripts/NPC/QuestSOs/Fetch Purse.asset",
            "Fetch Purse", "Solomon's Lost Purse", 1, "Find Solomon's lost purse at Floating Island SE.", 15);
        SetSingleObjective(fetchPurse, "Purse Collected", purse, 1);
        SetRewards(fetchPurse, (steak, 3));
        fixes++;

        DialogueSO acceptFetch = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Accept Fetch Item Quest.asset");
        if (acceptFetch != null) { acceptFetch.questSOToTrigger = fetchPurse; acceptFetch.soTriggerState = QuestState.InProgress; EditorUtility.SetDirty(acceptFetch); fixes++; }

        DialogueSO declineFetch = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Decline Fetch Item Quest.asset");
        if (declineFetch != null && solomon != null && declineFetch.dialogueLines != null && declineFetch.dialogueLines.Length > 1)
        { declineFetch.dialogueLines[1].actor = solomon; EditorUtility.SetDirty(declineFetch); fixes++; }

        DialogueSO fetchTurnIn = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Fetch Item Quest Starts/Fetch Item Quest Part l.asset");
        if (fetchTurnIn != null)
        {
            fetchTurnIn.dialogueOptions = new DialogueOption[0];
            fetchTurnIn.requiredQuestSO = fetchPurse;
            fetchTurnIn.soQuestRequirementState = QuestState.Completed;
            fetchTurnIn.priority = 10;
            fetchTurnIn.questSOToTrigger = null;
            fetchTurnIn.questIdToTrigger = "";
            if (fetchTurnIn.dialogueLines != null && fetchTurnIn.dialogueLines.Length > 0)
            {
                if (solomon != null) fetchTurnIn.dialogueLines[0].actor = solomon;
                fetchTurnIn.dialogueLines[0].text = "You found my purse! Thank you, Traveller. Here are the 3 meat steaks I promised.";
            }
            EditorUtility.SetDirty(fetchTurnIn);
            fixes++;
        }

        QuestSO gatheringItems = AssetDatabase.LoadAssetAtPath<QuestSO>("Assets/Scripts/NPC/QuestSOs/Gathering Items.asset");
        if (gatheringItems != null && gatheringItems.expReward <= 0) { gatheringItems.expReward = 15; EditorUtility.SetDirty(gatheringItems); fixes++; }

        DialogueSO collectOffer = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Gathering Quest/Collect some materials.asset");
        if (collectOffer != null) { collectOffer.soTriggerState = QuestState.InProgress; EditorUtility.SetDirty(collectOffer); fixes++; }

        DialogueSO collectComplete = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Gathering Quest/Collect some materials Complete.asset");
        if (collectComplete != null) { collectComplete.questIdToTrigger = ""; collectComplete.stringTriggerState = QuestState.NotStarted; EditorUtility.SetDirty(collectComplete); fixes++; }

        fixes += ReplaceActorInDialogue("Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Shin/World Tour Quest Part I(Meeting with Mr. Shin).asset", "PurpleActorSO", shin);
        foreach (string path in new[]
        {
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/World Tour Quest Part Il(Meet Mr. Rio).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Accept Request(World Tour Quest).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Decline Request(World Tour Quest).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Request Completed (World Tour Quest) 1.asset"
        }) fixes += ReplaceActorInDialogue(path, "RedActorSO", rio);

        DialogueSO rioDecline = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Decline Request(World Tour Quest).asset");
        if (rioDecline != null) { rioDecline.questIdToTrigger = "Meeting with Rio ll"; rioDecline.stringTriggerState = QuestState.Completed; EditorUtility.SetDirty(rioDecline); fixes++; }

        QuestSO lostBrothers = GetOrCreateQuestSO(
            "Assets/Scripts/NPC/QuestSOs/Lost Brothers.asset",
            "LostBrothers", "Lost Brothers", 1, "Find Purple Bob's missing brothers: Blue Bob and Red Bob.", 20);
        SetTwoObjectives(lostBrothers, "Find Blue Bob", blueBob, 1, "Find Red Bob", redBob, 1);
        SetRewards(lostBrothers, (goldBag, 3), (mushroom, 2));
        fixes++;

        DialogueSO lbStart = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Lost Brothers/Lost Brothers l.asset");
        if (lbStart != null) { lbStart.questSOToTrigger = lostBrothers; lbStart.soTriggerState = QuestState.InProgress; lbStart.questIdToTrigger = ""; EditorUtility.SetDirty(lbStart); fixes++; }

        DialogueSO lbEnd = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Lost Brothers/Lost Brothers lll.asset");
        if (lbEnd != null) { lbEnd.requiredQuestSO = lostBrothers; lbEnd.soQuestRequirementState = QuestState.Completed; EditorUtility.SetDirty(lbEnd); fixes++; }

        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floating Island.asset", "Floating Island");
        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floating Island SE.asset", "Floating Island SE");
        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floaing Island.asset", "Floating Island");
        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floaing Island SE.asset", "Floating Island SE");

        if (purse != null && purse.itemDescription.Contains("Gold Bag"))
        { purse.itemDescription = "Solomon's lost purse found on Floating Island SE."; EditorUtility.SetDirty(purse); fixes++; }

        Scene activeScene = SceneManager.GetActiveScene();
        DialogueSO fetchPrelude = AssetDatabase.LoadAssetAtPath<DialogueSO>("Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Fetch Item Quest(Prelude).asset");
        if (activeScene.IsValid() && fetchPrelude != null)
        {
            foreach (NPC_Talk talk in Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include))
                if (talk.Conversations != null && talk.Conversations.Contains(fetchPrelude) && talk.currentConversation != fetchPrelude)
                { Undo.RecordObject(talk, "Fix Solomon default conversation"); talk.currentConversation = fetchPrelude; EditorSceneManager.MarkSceneDirty(activeScene); fixes++; }
        }

        AssetDatabase.SaveAssets();
        if (dupSolomon != null && solomon != null) { AssetDatabase.DeleteAsset(DuplicateSolomonPath); fixes++; }
        AssetDatabase.Refresh();
        Debug.Log($"[QuestSORepair] Completed SO repairs ({fixes} updates). Press Ctrl+S to save scene.");
    }

    public static void RebalanceCombatDifficulty(int targetPlayerBaseDmg = 4, int targetGoblinHp = 20, int targetGoblinDmg = 3)
    {
        Undo.SetCurrentGroupName("Rebalance Combat Difficulty");
        int undoGroup = Undo.GetCurrentGroup();
        int updates = 0;

        Scene scene = SceneManager.GetActiveScene();
        foreach (StatsManager sm in Object.FindObjectsByType<StatsManager>(FindObjectsInactive.Include))
        {
            if (!sm.gameObject.activeInHierarchy) continue;
            using (SerializedObject so = new SerializedObject(sm))
            {
                so.FindProperty("baseDamage").intValue = targetPlayerBaseDmg;
                so.FindProperty("damage").intValue = targetPlayerBaseDmg;
                so.ApplyModifiedProperties();
                updates++;
            }
        }

        foreach (EnemyHealth eh in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))
            updates += ApplyGoblinStats(eh.gameObject, targetGoblinHp, targetGoblinDmg);

        string prefabPath = "Assets/Prefabs/RedGoblin.prefab";
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
        if (prefabRoot != null)
        {
            updates += ApplyGoblinStats(prefabRoot, targetGoblinHp, targetGoblinDmg);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CombatBalance] Rebalanced Player dmg={targetPlayerBaseDmg}, Goblin HP={targetGoblinHp}, Goblin dmg={targetGoblinDmg} ({updates} updates).");
    }

    private static int ApplyGoblinStats(GameObject goblin, int maxHp, int dmg)
    {
        int count = 0;
        EnemyHealth eh = goblin.GetComponent<EnemyHealth>();
        if (eh != null)
        {
            using (SerializedObject so = new SerializedObject(eh))
            {
                so.FindProperty("maxHealth").intValue = maxHp;
                so.FindProperty("currentHealth").intValue = maxHp;
                so.ApplyModifiedProperties();
                count++;
            }
        }
        Enemy_Combat ec = goblin.GetComponent<Enemy_Combat>();
        if (ec != null)
        {
            using (SerializedObject so = new SerializedObject(ec))
            {
                SerializedProperty dmgProp = so.FindProperty("damage");
                if (dmgProp != null)
                {
                    if (dmgProp.propertyType == SerializedPropertyType.Float) dmgProp.floatValue = dmg;
                    else if (dmgProp.propertyType == SerializedPropertyType.Integer) dmgProp.intValue = dmg;
                    so.ApplyModifiedProperties();
                    count++;
                }
            }
        }
        Slider slider = goblin.GetComponentInChildren<Slider>(true);
        if (slider != null)
        {
            using (SerializedObject so = new SerializedObject(slider))
            {
                so.FindProperty("m_MaxValue").floatValue = maxHp;
                so.FindProperty("m_Value").floatValue = maxHp;
                so.ApplyModifiedProperties();
                count++;
            }
        }
        return count;
    }

    private static QuestSO GetOrCreateQuestSO(string path, string questId, string questName, int questLevel, string description, int expReward)
    {
        QuestSO quest = AssetDatabase.LoadAssetAtPath<QuestSO>(path);
        if (quest == null) { quest = ScriptableObject.CreateInstance<QuestSO>(); AssetDatabase.CreateAsset(quest, path); }
        quest.questId = questId; quest.questName = questName; quest.questLevel = questLevel;
        quest.description = description; quest.expReward = expReward;
        EditorUtility.SetDirty(quest);
        return quest;
    }

    private static void SetSingleObjective(QuestSO quest, string desc, Object target, int reqAmount)
    {
        using (SerializedObject so = new SerializedObject(quest))
        {
            SerializedProperty list = so.FindProperty("objectives");
            list.arraySize = 1;
            SerializedProperty elem = list.GetArrayElementAtIndex(0);
            elem.FindPropertyRelative("description").stringValue = desc;
            elem.FindPropertyRelative("target").objectReferenceValue = target;
            elem.FindPropertyRelative("requiredAmount").intValue = reqAmount;
            elem.FindPropertyRelative("currentAmount").intValue = 0;
            so.ApplyModifiedProperties();
        }
        EditorUtility.SetDirty(quest);
    }

    private static void SetTwoObjectives(QuestSO quest, string desc1, Object t1, int req1, string desc2, Object t2, int req2)
    {
        using (SerializedObject so = new SerializedObject(quest))
        {
            SerializedProperty list = so.FindProperty("objectives");
            list.arraySize = 2;
            SerializedProperty e0 = list.GetArrayElementAtIndex(0);
            e0.FindPropertyRelative("description").stringValue = desc1;
            e0.FindPropertyRelative("target").objectReferenceValue = t1;
            e0.FindPropertyRelative("requiredAmount").intValue = req1;
            e0.FindPropertyRelative("currentAmount").intValue = 0;
            SerializedProperty e1 = list.GetArrayElementAtIndex(1);
            e1.FindPropertyRelative("description").stringValue = desc2;
            e1.FindPropertyRelative("target").objectReferenceValue = t2;
            e1.FindPropertyRelative("requiredAmount").intValue = req2;
            e1.FindPropertyRelative("currentAmount").intValue = 0;
            so.ApplyModifiedProperties();
        }
        EditorUtility.SetDirty(quest);
    }

    private static void SetRewards(QuestSO quest, params (ItemSO item, int amount)[] rewards)
    {
        quest.rewardItems.Clear();
        foreach (var r in rewards)
            if (r.item != null) quest.rewardItems.Add(new QuestReward { item = r.item, amount = r.amount });
        EditorUtility.SetDirty(quest);
    }

    private static int ReplaceActorInDialogue(string assetPath, string oldActorAssetName, ActorSO newActor)
    {
        if (newActor == null) return 0;
        DialogueSO dlg = AssetDatabase.LoadAssetAtPath<DialogueSO>(assetPath);
        if (dlg == null || dlg.dialogueLines == null) return 0;
        bool changed = false;
        for (int i = 0; i < dlg.dialogueLines.Length; i++)
            if (dlg.dialogueLines[i].actor != null && dlg.dialogueLines[i].actor.name == oldActorAssetName)
            { dlg.dialogueLines[i].actor = newActor; changed = true; }
        if (changed) EditorUtility.SetDirty(dlg);
        return changed ? 1 : 0;
    }

    private static int FixLocationDisplayName(string assetPath, string cleanName)
    {
        LocationSO loc = AssetDatabase.LoadAssetAtPath<LocationSO>(assetPath);
        if (loc == null) return 0;
        using (SerializedObject so = new SerializedObject(loc))
        {
            SerializedProperty prop = so.FindProperty("displayName");
            if (prop != null && prop.stringValue != cleanName) { prop.stringValue = cleanName; so.ApplyModifiedProperties(); EditorUtility.SetDirty(loc); return 1; }
        }
        return 0;
    }
}
