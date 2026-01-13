using UnityEngine;

[CreateAssetMenu(fileName = "DialogueSO", menuName = "Dialogue/DialogueNode")]
public class DialogueSO : ScriptableObject
{
    // 1. Dialogue lines
    public DialogueLine[] dialogueLines;

    // 2. Dialogue options
    public DialogueOption[] dialogueOptions;

    // 3. Conditional Requirements (Optional)
    [Header("Conditional Requirements (Optional)")]
    public ActorSO[] requiredActors;
    public LocationSO[] requiredLocations;
    public ItemSO[] requiredItems;

    // QuestSO requirements
    public QuestSO[] requiredQuestsSO;
    public QuestState[] requiredQuestStatesSO;

    // String quest ID requirements
    public string[] requiredQuestIds;
    public QuestState[] requiredQuestIdStates;

    // Optional priority
    public int priority = 0;

    // 4. Quest Trigger (Optional)
    [Header("Quest Trigger (Optional)")]
    public QuestSO[] questsToTriggerSO;
    public QuestState[] triggerStatesSO;

    public string[] triggerQuestIds;
    public QuestState[] triggerQuestIdStates;

    // 5. Monster Requirements (Optional)
    [Header("Monster Requirements (Optional)")]
    public string[] requiredMonsterIds;
    public int[] requiredMonsterKillCounts;

    // Evaluate all requirements
    public bool isConditionMet()
    {
        // Actor requirements
        if (requiredActors != null && requiredActors.Length > 0)
        {
            if (GameManager.Instance == null || GameManager.Instance.DialogueHistoryTracker == null)
                return false;

            foreach (var actor in requiredActors)
            {
                if (actor == null) continue;
                if (!GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(actor))
                    return false;
            }
        }

        // Location requirements
        if (requiredLocations != null && requiredLocations.Length > 0)
        {
            if (GameManager.Instance == null || GameManager.Instance.LocationHistoryTracker == null)
                return false;

            foreach (var location in requiredLocations)
            {
                if (location == null) continue;
                if (!GameManager.Instance.LocationHistoryTracker.HasVisited(location))
                    return false;
            }
        }

        // Item requirements
        if (requiredItems != null && requiredItems.Length > 0)
        {
            if (GameManager.Instance == null || GameManager.Instance.inventoryManager == null)
                return false;

            foreach (var item in requiredItems)
            {
                if (item == null) continue;
                if (!GameManager.Instance.inventoryManager.HasItem(item))
                    return false;
            }
        }

        // Quest requirements (SO OR string)
        bool questRequirementMet = false;

        // Check QuestSO requirements
        if (requiredQuestsSO != null && requiredQuestsSO.Length > 0 && GameManager.Instance.questManager != null)
        {
            for (int i = 0; i < requiredQuestsSO.Length; i++)
            {
                var quest = requiredQuestsSO[i];
                if (quest == null) continue;

                QuestState requiredState = (requiredQuestStatesSO != null && i < requiredQuestStatesSO.Length)
                    ? requiredQuestStatesSO[i]
                    : QuestState.Completed;

                var currentState = GameManager.Instance.questManager.GetQuestState(quest.questId);
                if (currentState == requiredState)
                {
                    questRequirementMet = true;
                    break; // ✅ one match is enough
                }
            }
        }

        // Check string quest ID requirements
        if (!questRequirementMet && requiredQuestIds != null && requiredQuestIds.Length > 0 && GameManager.Instance.questManager != null)
        {
            for (int i = 0; i < requiredQuestIds.Length; i++)
            {
                string questId = requiredQuestIds[i];
                QuestState requiredState = (requiredQuestIdStates != null && i < requiredQuestIdStates.Length)
                    ? requiredQuestIdStates[i]
                    : QuestState.Completed;

                var currentState = GameManager.Instance.questManager.GetQuestState(questId);
                if (currentState == requiredState)
                {
                    questRequirementMet = true;
                    break; // ✅ one match is enough
                }
            }
        }

        if (!questRequirementMet)
            return false;

        // Monster requirements
        if (requiredMonsterIds != null && requiredMonsterIds.Length > 0)
        {
            if (GameManager.Instance.questManager == null)
                return false;

            for (int i = 0; i < requiredMonsterIds.Length; i++)
            {
                string monsterId = requiredMonsterIds[i];
                int requiredKills = (requiredMonsterKillCounts != null && i < requiredMonsterKillCounts.Length)
                    ? requiredMonsterKillCounts[i]
                    : 1;

                int currentKills = GameManager.Instance.questManager.GetMonsterKillCount(monsterId);
                if (currentKills < requiredKills)
                    return false;
            }
        }

        return true;
    }

    // Trigger quests
    public void TriggerQuests()
    {
        if (GameManager.Instance.questManager == null)
            return;

        bool triggered = false;

        // QuestSO triggers
        if (questsToTriggerSO != null && questsToTriggerSO.Length > 0)
        {
            for (int i = 0; i < questsToTriggerSO.Length; i++)
            {
                var questSO = questsToTriggerSO[i];
                if (questSO == null) continue;

                QuestState stateSO = (triggerStatesSO != null && i < triggerStatesSO.Length)
                    ? triggerStatesSO[i]
                    : QuestState.InProgress;

                GameManager.Instance.questManager.SafeStartOrSetQuest(questSO.questId, stateSO);
                Debug.Log($"Dialogue triggered quest {questSO.questName} → {stateSO}");
                triggered = true;
            }
        }

        // String quest ID triggers (only if no QuestSO triggered, OR remove check if you want both)
        if (!triggered && triggerQuestIds != null && triggerQuestIds.Length > 0)
        {
            for (int i = 0; i < triggerQuestIds.Length; i++)
            {
                string questId = triggerQuestIds[i];
                QuestState state = (triggerQuestIdStates != null && i < triggerQuestIdStates.Length)
                    ? triggerQuestIdStates[i]
                    : QuestState.InProgress;

                GameManager.Instance.questManager.SafeStartOrSetQuest(questId, state);
                Debug.Log($"Dialogue triggered quest {questId} → {state}");
            }
        }
    }
}

[System.Serializable]
public class DialogueLine
{
    public ActorSO actor;
    [TextArea(3, 5)] public string text;
}

[System.Serializable]
public class DialogueOption
{
    public string optionText;
    public DialogueSO nextDialogue;

    [Header("Quest Trigger (Optional)")]
    public bool triggersQuest;
    public QuestSO questToTriggerSO;
    public QuestState triggerStateSO = QuestState.InProgress;

    public string triggerQuestId;
    public QuestState triggerQuestIdState = QuestState.InProgress;

    [Header("Quest Reject (Optional)")]
    public bool rejectsQuest;
    public QuestSO questToRejectSO;
    public string rejectQuestId;
}
