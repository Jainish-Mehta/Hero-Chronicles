using UnityEngine;

[System.Serializable]
public class QuestTracker
{

    public static event System.Action<QuestSO> OnQuestProgressUpdated;

    public static void NotifyProgressUpdated(QuestSO quest)
    {
        if (quest != null)
            OnQuestProgressUpdated?.Invoke(quest);
    }

    public QuestSO questSO;
    public int currentAmount;

    public QuestTracker(QuestSO so)
    {
        questSO = so;
        currentAmount = 0;
    }

    public void RegisterKill(string monsterId)
    {
        if (questSO != null && string.Equals(questSO.targetMonsterId, monsterId, System.StringComparison.OrdinalIgnoreCase))
        {
            AddProgress(1);
        }
    }

    public bool IsGoalReached()
    {
        if (questSO == null) return false;
        return currentAmount >= questSO.requiredAmount;
    }


    public void AddProgress(int amount)
    {
        if (questSO == null || IsGoalReached()) return;

        currentAmount = Mathf.Min(currentAmount + amount, questSO.requiredAmount);
        Debug.Log($"{questSO.questName} Progress: {currentAmount}/{questSO.requiredAmount}");

        // Notify listeners (like QuestLogUI)
        OnQuestProgressUpdated?.Invoke(questSO);
    }


    public string GetProgressText()
    {
        if (questSO == null) return "No quest assigned";

        if (string.IsNullOrEmpty(questSO.targetMonsterId))
            return null;

        if (currentAmount >= questSO.requiredAmount)
            return "Complete";

        return $"{currentAmount}/{questSO.requiredAmount}";
    }

    public int GetCurrentAmount()
    {
        return currentAmount;
    }
}