using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class QuestSORepairAndBalanceTool
{
    private const string CanonicalSolomonPath = "Assets/Scripts/NPC/ActorSO/Solomon.asset";
    private const string DuplicateSolomonPath = "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Fetch Item Quest Starts/Solomon.asset";

    public static void RepairAllQuestAndDialogueSOs()
    {
        int fixes = 0;

        // Load core assets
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

        // 1. Consolidate duplicate Solomon ActorSO across all DialogueSOs
        if (solomon != null && dupSolomon != null)
        {
            string[] dlgGuids = AssetDatabase.FindAssets("t:DialogueSO", new[] { "Assets" });
            foreach (string guid in dlgGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                DialogueSO dlg = AssetDatabase.LoadAssetAtPath<DialogueSO>(path);
                if (dlg == null || dlg.dialogueLines == null) continue;

                bool changed = false;
                for (int i = 0; i < dlg.dialogueLines.Length; i++)
                {
                    if (dlg.dialogueLines[i].actor == dupSolomon)
                    {
                        dlg.dialogueLines[i].actor = solomon;
                        changed = true;
                    }
                }
                if (changed)
                {
                    EditorUtility.SetDirty(dlg);
                    fixes++;
                }
            }
        }

        // 2. Create or update "Fetch Purse" QuestSO (Solomon's real Fetch Item quest)
        QuestSO fetchPurse = GetOrCreateQuestSO(
            "Assets/Scripts/NPC/QuestSOs/Fetch Purse.asset",
            questId: "Fetch Purse",
            questName: "Solomon's Lost Purse",
            questLevel: 1,
            description: "Find Solomon's lost purse at Floating Island SE.",
            expReward: 15
        );
        SetSingleObjective(fetchPurse, "Purse Collected", purse, 1);
        SetRewards(fetchPurse, (steak, 3));
        fixes++;

        // 3. Fix Solomon (Fetch Item) DialogueSOs
        DialogueSO acceptFetch = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Accept Fetch Item Quest.asset");
        if (acceptFetch != null)
        {
            acceptFetch.questSOToTrigger = fetchPurse;
            acceptFetch.soTriggerState = QuestState.InProgress;
            EditorUtility.SetDirty(acceptFetch);
            fixes++;
        }

        DialogueSO declineFetch = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Decline Fetch Item Quest.asset");
        if (declineFetch != null && solomon != null && declineFetch.dialogueLines != null && declineFetch.dialogueLines.Length > 1)
        {
            declineFetch.dialogueLines[1].actor = solomon;
            EditorUtility.SetDirty(declineFetch);
            fixes++;
        }

        // Remove Alec cross-wire on "Fetch Item Quest Part l" & turn it into a clean turn-in node
        DialogueSO fetchTurnIn = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Fetch Item Quest Starts/Fetch Item Quest Part l.asset");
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

        // 4. Fix Solomon #2 (Collect Some Materials) & Gathering Items EXP
        QuestSO gatheringItems = AssetDatabase.LoadAssetAtPath<QuestSO>("Assets/Scripts/NPC/QuestSOs/Gathering Items.asset");
        if (gatheringItems != null && gatheringItems.expReward <= 0)
        {
            gatheringItems.expReward = 15;
            EditorUtility.SetDirty(gatheringItems);
            fixes++;
        }

        DialogueSO collectOffer = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Gathering Quest/Collect some materials.asset");
        if (collectOffer != null)
        {
            collectOffer.soTriggerState = QuestState.InProgress;
            EditorUtility.SetDirty(collectOffer);
            fixes++;
        }

        DialogueSO collectComplete = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Gathering Quest/Collect some materials Complete.asset");
        if (collectComplete != null)
        {
            collectComplete.questIdToTrigger = "";
            collectComplete.stringTriggerState = QuestState.NotStarted;
            EditorUtility.SetDirty(collectComplete);
            fixes++;
        }

        // 5. Fix World Tour (Shin & Rio portraits + Rio Decline softlock)
        fixes += ReplaceActorInDialogue(
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Shin/World Tour Quest Part I(Meeting with Mr. Shin).asset",
            "PurpleActorSO", shin);

        string[] rioDialogues =
        {
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/World Tour Quest Part Il(Meet Mr. Rio).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Accept Request(World Tour Quest).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Decline Request(World Tour Quest).asset",
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Request Completed (World Tour Quest) 1.asset"
        };
        foreach (string path in rioDialogues)
            fixes += ReplaceActorInDialogue(path, "RedActorSO", rio);

        DialogueSO rioDecline = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/World Tour Quest/Tour Starts/Rio/Decline Request(World Tour Quest).asset");
        if (rioDecline != null)
        {
            rioDecline.questIdToTrigger = "Meeting with Rio ll";
            rioDecline.stringTriggerState = QuestState.Completed;
            EditorUtility.SetDirty(rioDecline);
            fixes++;
        }

        // 6. Create "Lost Brothers" QuestSO & wire PurpleBob rewards (stops infinite loop)
        QuestSO lostBrothers = GetOrCreateQuestSO(
            "Assets/Scripts/NPC/QuestSOs/Lost Brothers.asset",
            questId: "LostBrothers",
            questName: "Lost Brothers",
            questLevel: 1,
            description: "Find Purple Bob's missing brothers: Blue Bob and Red Bob.",
            expReward: 20
        );
        SetTwoObjectives(lostBrothers, "Find Blue Bob", blueBob, 1, "Find Red Bob", redBob, 1);
        SetRewards(lostBrothers, (goldBag, 3), (mushroom, 2));
        fixes++;

        DialogueSO lbStart = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Lost Brothers/Lost Brothers l.asset");
        if (lbStart != null)
        {
            lbStart.questSOToTrigger = lostBrothers;
            lbStart.soTriggerState = QuestState.InProgress;
            // Clear direct string trigger so declining the quest offer keeps LostBrothers NotStarted.
            lbStart.questIdToTrigger = "";
            EditorUtility.SetDirty(lbStart);
            fixes++;
        }

        DialogueSO lbEnd = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Lost Brothers/Lost Brothers lll.asset");
        if (lbEnd != null)
        {
            lbEnd.requiredQuestSO = lostBrothers;
            lbEnd.soQuestRequirementState = QuestState.Completed;
            EditorUtility.SetDirty(lbEnd);
            fixes++;
        }

        // 7. Fix LocationSO display typos & Purse description
        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floaing Island.asset", "Floating Island");
        fixes += FixLocationDisplayName("Assets/Scripts/NPC/LocationsSOs/Floaing Island SE.asset", "Floating Island SE");

        if (purse != null && purse.itemDescription.Contains("Gold Bag"))
        {
            purse.itemDescription = "Solomon's lost purse found on Floating Island SE.";
            EditorUtility.SetDirty(purse);
            fixes++;
        }

        // 8. Reset stale scene currentConversation on Fetch Item YellowNPC
        Scene activeScene = SceneManager.GetActiveScene();
        DialogueSO fetchPrelude = AssetDatabase.LoadAssetAtPath<DialogueSO>(
            "Assets/Scripts/NPC/DialogueSO/Fetch Item Quest/Prelude/Fetch Item Quest(Prelude).asset");
        if (activeScene.IsValid() && fetchPrelude != null)
        {
            foreach (NPC_Talk talk in Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (talk.Conversations != null && talk.Conversations.Contains(fetchPrelude) && talk.currentConversation != fetchPrelude)
                {
                    Undo.RecordObject(talk, "Fix Solomon default conversation");
                    talk.currentConversation = fetchPrelude;
                    EditorSceneManager.MarkSceneDirty(activeScene);
                    fixes++;
                }
            }
        }

        AssetDatabase.SaveAssets();

        // Remove duplicate Solomon.asset now that all DialogueSOs point to canonical ActorSO/Solomon.asset
        if (dupSolomon != null && solomon != null)
        {
            AssetDatabase.DeleteAsset(DuplicateSolomonPath);
            fixes++;
        }

        AssetDatabase.Refresh();
        Debug.Log($"[QuestSORepair] Completed Iteration B2 SO repairs ({fixes} updates). Press Ctrl+S to save scene.");
    }

    public static void RebalanceCombatDifficulty(int targetPlayerBaseDmg = 4, int targetGoblinHp = 20, int targetGoblinDmg = 3)
    {

        Undo.SetCurrentGroupName("Rebalance Combat Difficulty");
        int undoGroup = Undo.GetCurrentGroup();
        int updates = 0;

        // 1. Update active StatsManager in open scene
        Scene scene = SceneManager.GetActiveScene();
        foreach (StatsManager sm in Object.FindObjectsByType<StatsManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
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

        // 2. Update all RedGoblin instances in open scene
        foreach (EnemyHealth eh in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            updates += ApplyGoblinStats(eh.gameObject, targetGoblinHp, targetGoblinDmg);
        }

        // 3. Update RedGoblin.prefab so respawned enemies match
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

        Debug.Log($"[CombatBalance] Rebalanced Player baseDamage={targetPlayerBaseDmg}, RedGoblin HP={targetGoblinHp}, Goblin Dmg={targetGoblinDmg} ({updates} updates). Press Ctrl+S to save scene.");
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
                    if (dmgProp.propertyType == SerializedPropertyType.Float)
                        dmgProp.floatValue = dmg;
                    else if (dmgProp.propertyType == SerializedPropertyType.Integer)
                        dmgProp.intValue = dmg;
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
        if (quest == null)
        {
            quest = ScriptableObject.CreateInstance<QuestSO>();
            AssetDatabase.CreateAsset(quest, path);
        }

        quest.questId = questId;
        quest.questName = questName;
        quest.questLevel = questLevel;
        quest.description = description;
        quest.expReward = expReward;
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
        {
            if (r.item != null)
                quest.rewardItems.Add(new QuestReward { item = r.item, amount = r.amount });
        }
        EditorUtility.SetDirty(quest);
    }

    private static int ReplaceActorInDialogue(string assetPath, string oldActorAssetName, ActorSO newActor)
    {
        if (newActor == null) return 0;
        DialogueSO dlg = AssetDatabase.LoadAssetAtPath<DialogueSO>(assetPath);
        if (dlg == null || dlg.dialogueLines == null) return 0;

        bool changed = false;
        for (int i = 0; i < dlg.dialogueLines.Length; i++)
        {
            if (dlg.dialogueLines[i].actor != null && dlg.dialogueLines[i].actor.name == oldActorAssetName)
            {
                dlg.dialogueLines[i].actor = newActor;
                changed = true;
            }
        }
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
            if (prop != null && prop.stringValue != cleanName)
            {
                prop.stringValue = cleanName;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(loc);
                return 1;
            }
        }
        return 0;
    }
}

