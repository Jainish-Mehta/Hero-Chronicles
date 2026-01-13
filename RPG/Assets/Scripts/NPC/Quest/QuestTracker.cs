using UnityEngine;

[System.Serializable]
public class QuestTracker
{
    public QuestSO questSO;
    public int currentAmount;

    public QuestTracker(QuestSO so)
    {
        questSO = so;
        currentAmount = 0;
    }

    // ADD THIS METHOD to fix the CS1061 error
    public void RegisterKill(string monsterId)
    {
        // Inside QuestTracker.RegisterKill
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
        currentAmount += amount;

        if (currentAmount > questSO.requiredAmount)
            currentAmount = questSO.requiredAmount;

        Debug.Log($"{questSO.questName} Progress: {currentAmount}/{questSO.requiredAmount}");
    }
}