using UnityEngine;
using System.Collections.Generic;

public class NewQuestManager : MonoBehaviour
{
    private Dictionary<QuestSO, Dictionary<OtherObjectives  , int>> questProgress = new();


    public void UpdateObjectiveProgress(QuestSO questSO,OtherObjectives otherObjectives)
    {
        if (!questProgress.ContainsKey(questSO))
        {
            questProgress[questSO] = new Dictionary<OtherObjectives, int>();
        }

            var progressDictionary = questProgress[questSO];
            int newAmount = 0;

            if (otherObjectives.TargetItem != null)
            {
                newAmount = GameManager.Instance.inventoryManager.GetItemQuantity(otherObjectives.TargetItem);
            }
            else if (otherObjectives.TargetLocation != null && GameManager.Instance.LocationHistoryTracker.HasVisited(otherObjectives.TargetLocation))
            {
                newAmount = otherObjectives.requiredAmount;
            }
            else if(otherObjectives.TargetActor != null && GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(otherObjectives.TargetActor))
            {
                newAmount = otherObjectives.requiredAmount;
            }
        progressDictionary[otherObjectives]= newAmount;
    }

    public string GetProgressText(QuestSO questSO, OtherObjectives questObjective)
    {
        int currentAmount = GetCurrentAmount(questSO, questObjective);
        if (currentAmount >= questObjective.requiredAmount)
        {
            return "Complete";
        }
        else if (questObjective.TargetItem != null)
        {
            return $"{currentAmount}/{questObjective.requiredAmount}";
        }
        else
        {
            return "In Progress";
        }
    }

    public int GetCurrentAmount(QuestSO questSO, OtherObjectives otherObjectives)
    {
        if (questProgress.TryGetValue(questSO, out var otherObjectivesDictionary))
        {
            if (otherObjectivesDictionary.TryGetValue(otherObjectives, out int amount))
            {
                return amount;
            }
        }
        return 0;
    }
}
