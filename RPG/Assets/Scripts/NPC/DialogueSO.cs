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

    public bool isConditionMet()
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
            if (QuestManager.Instance == null)
            {
                Debug.LogWarning("QuestManager instance missing!");
                return false;
            }

            var newQM = GameManager.Instance?.newQuestManager;
            QuestState currentState = QuestManager.Instance.GetQuestState(requiredQuestSO.questId);
            bool acceptedInNew = newQM != null && newQM.IsQuestAccepted(requiredQuestSO);
            bool readyToTurnIn = newQM != null && newQM.IsQuestComplete(requiredQuestSO);
            bool handedIn = newQM != null && newQM.GetCompleteQuest(requiredQuestSO);

            bool matches = soQuestRequirementState switch
            {
                QuestState.NotStarted => currentState == QuestState.NotStarted && !acceptedInNew && !handedIn,
                QuestState.InProgress => (currentState == QuestState.InProgress || acceptedInNew) && !handedIn,
                QuestState.Completed => currentState == QuestState.Completed || readyToTurnIn || handedIn,
                _ => false
            };

            if (!matches) return false;
        }

        if (!string.IsNullOrEmpty(requiredQuestId))
        {
            if (QuestManager.Instance == null)
            {
                Debug.LogWarning("QuestManager instance missing!");
                return false;
            }

            if (QuestManager.Instance.GetQuestState(requiredQuestId) != stringQuestRequirementState)
                return false;
        }

        return true;
    }

    public void ExecuteQuestTriggers()
    {
        if (QuestManager.Instance == null) return;

        if (questSOToTrigger != null)
        {
            QuestManager.Instance.SetQuestState(questSOToTrigger, soTriggerState);
            if (soTriggerState == QuestState.InProgress && GameManager.Instance?.newQuestManager != null)
                GameManager.Instance.newQuestManager.AcceptQuest(questSOToTrigger);

            Debug.Log($"Triggered SO Quest: {questSOToTrigger.questId} to {soTriggerState}");
        }

        if (!string.IsNullOrEmpty(questIdToTrigger))
        {
            QuestManager.Instance.SetQuestState(questIdToTrigger, stringTriggerState);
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
