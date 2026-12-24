using UnityEngine;

[CreateAssetMenu(fileName = "DialogueSO", menuName = "Dialogue/DialogueNode")]
public class DialogueSO : ScriptableObject
{
    public DialogueLine[] dialogueLines;
    public DialogueOption[] dialogueOptions;

    [Header("Conditional Requirements (Optional)")]
    public ActorSO[] requiredActors;
    public LocationSO[] requiredLocations;
    public ItemSO[] requiredItems;

    [Space(10)]
    [Header("Quest SO Requirement")]
    public QuestSO requiredQuestSO;
    public QuestState soQuestRequirementState = QuestState.NotStarted;

    [Space(5)]
    [Header("Quest String ID Requirement")]
    public string requiredQuestId;
    public QuestState stringQuestRequirementState = QuestState.NotStarted;

    [Space(10)]
    public int priority;

    [Header("Quest Trigger (Optional)")]
    [Tooltip("Trigger a state change using a Scriptable Object reference")]
    public QuestSO questSOToTrigger;
    public QuestState soTriggerState;

    [Space(5)]
    [Tooltip("Trigger a state change using a manual string ID")]
    public string questIdToTrigger;
    public QuestState stringTriggerState;

    public bool isConditionMet(string pendingQuestId = null, QuestState pendingState = QuestState.NotStarted)
    {
        if (requiredActors != null && requiredActors.Length > 0)
        {
            if (GameManager.Instance?.DialogueHistoryTracker == null) return false;
            foreach (var actor in requiredActors)
            {
                if (actor != null && !GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(actor))
                    return false;
            }
        }

        if (requiredLocations != null && requiredLocations.Length > 0)
        {
            if (GameManager.Instance?.LocationHistoryTracker == null) return false;
            foreach (var location in requiredLocations)
            {
                if (location != null && !GameManager.Instance.LocationHistoryTracker.HasVisited(location))
                    return false;
            }
        }

        if (requiredItems != null && requiredItems.Length > 0)
        {
            if (GameManager.Instance?.inventoryManager == null) return false;
            foreach (var item in requiredItems)
            {
                if (item != null && !GameManager.Instance.inventoryManager.HasItem(item))
                    return false;
            }
        }

        if (requiredQuestSO != null)
        {
            var qm = QuestManager.Instance;
            if (qm == null)
            {
                Debug.LogWarning("QuestManager instance missing!");
                return false;
            }

            QuestState currentState = qm.GetQuestState(requiredQuestSO.questId);
            bool accepted = qm.IsQuestAccepted(requiredQuestSO);
            bool readyToTurnIn = qm.IsQuestComplete(requiredQuestSO);
            bool handedIn = qm.IsQuestHandedIn(requiredQuestSO);

            bool matches = soQuestRequirementState switch
            {
                QuestState.NotStarted => currentState == QuestState.NotStarted && !accepted && !handedIn,
                QuestState.InProgress => accepted && !readyToTurnIn && !handedIn,
                QuestState.Completed => readyToTurnIn || handedIn,
                _ => false
            };

            if (!matches) return false;
        }

        if (!string.IsNullOrEmpty(requiredQuestId))
        {
            var qm = QuestManager.Instance;
            if (qm == null)
            {
                Debug.LogWarning("QuestManager instance missing!");
                return false;
            }

            bool matchedByPending = !string.IsNullOrEmpty(pendingQuestId) &&
                                    requiredQuestId == pendingQuestId &&
                                    pendingState == stringQuestRequirementState;

            if (!matchedByPending && qm.GetQuestState(requiredQuestId) != stringQuestRequirementState)
                return false;
        }

        return true;
    }

    public void ExecuteQuestTriggers(bool includeQuestSO = true)
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;

        if (includeQuestSO && questSOToTrigger != null)
        {
            qm.SetQuestState(questSOToTrigger, soTriggerState);
            Debug.Log($"Triggered SO Quest: {questSOToTrigger.questId} to {soTriggerState}");
        }

        if (!string.IsNullOrEmpty(questIdToTrigger))
        {
            qm.SetQuestState(questIdToTrigger, stringTriggerState);
            Debug.Log($"Triggered String Quest: {questIdToTrigger} to {stringTriggerState}");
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
}
