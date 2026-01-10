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
    public string requiredQuestId;
    public QuestState requiredQuestState = QuestState.NotStarted;
    public int priority;

    [Header("Quest Trigger (Optional)")] 
    public string questId; 
    public QuestState questState;

    public bool isConditionMet()
    {
        if (requiredActors != null && requiredActors.Length > 0)
        {
            if (GameManager.Instance.DialogueHistoryTracker == null)
            {
                Debug.LogWarning("DialogueHistoryTracker not found in scene!");
                return false;
            }

            foreach (var actor in requiredActors)
            {
                if (actor == null) continue;
                if (!GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(actor))
                    return false;
            }
        }

        if (requiredLocations.Length > 0)
        {
            if(GameManager.Instance.LocationHistoryTracker == null)
            {
                Debug.LogWarning("LocationHistoryTracker not found in scene!");
                return false;
            }

            foreach (var location in requiredLocations)
            {
                if (location == null) continue;
                if (!GameManager.Instance.LocationHistoryTracker.HasVisited(location))
                    return false;
            }
        }

        if(requiredItems.Length > 0)
        {
            foreach (var item in requiredItems)
            {
                if(!InventoryManager.Instance.HasItem(item))
                {
                    return false;
                }
            }
        }
        
        if (!string.IsNullOrEmpty(requiredQuestId))
        {
            if (QuestManager.Instance == null)
            {
                Debug.LogWarning("QuestManager not found in scene!");
                return false;
            }

            if (QuestManager.Instance.GetQuestState(requiredQuestId) != requiredQuestState)
                return false;
        }

        return true;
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
