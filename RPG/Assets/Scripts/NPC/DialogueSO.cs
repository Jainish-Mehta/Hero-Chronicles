using UnityEngine;

[CreateAssetMenu(fileName = "DialogueSO", menuName = "Dialogue/DialogueNode")]
public class DialogueSO : ScriptableObject
{
    public DialogueLine[] dialogueLines;
    public DialogueOption[] dialogueOptions;

    [Header("Conditional Requirements (Optional)")]
    public ActorSO[] requiredActors;
    public string requiredQuestId;
    public QuestState requiredQuestState = QuestState.NotStarted;
    public int priority; // higher = more important

    [Header("Quest Trigger (Optional)")] 
    public string questId; 
    public QuestState questState;

    public bool isConditionMet()
    {
        // Actor requirements
        if (requiredActors != null && requiredActors.Length > 0)
        {
            if (DialogueHistoryTracker.Instance == null)
            {
                Debug.LogWarning("DialogueHistoryTracker not found in scene!");
                return false;
            }

            foreach (var actor in requiredActors)
            {
                if (actor == null) continue; // guard against missing actor asset
                if (!DialogueHistoryTracker.Instance.HasSpokenWith(actor))
                    return false;
            }
        }

        // Quest requirements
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
