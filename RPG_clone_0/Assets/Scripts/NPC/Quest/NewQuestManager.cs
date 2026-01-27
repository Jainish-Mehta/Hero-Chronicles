using UnityEngine;
using System.Collections.Generic;

public class NewQuestManager : MonoBehaviour
{
    private Dictionary<QuestSO, Dictionary<OtherObjectives  , int>> questProgress = new();
    private List<QuestSO> completedQuests = new();

    public QuestRewardHandler rewardHandler;

    private void OnEnable()
    {
        QuestEvents.IsQuestComplete += IsQuestComplete;
    }

    private void OnDisable()
    {
        QuestEvents.IsQuestComplete -= IsQuestComplete;
    }

    public bool IsQuestAccepted(QuestSO questSO)
    {
        return questProgress.ContainsKey(questSO);
    }

    public List<QuestSO> GetActiveQuests()
    {
        return new List<QuestSO>(questProgress.Keys);
    }

    public void AcceptQuest(QuestSO questSO)
    {
        questProgress[questSO] = new Dictionary<OtherObjectives, int>();

        foreach (var obj in questSO.objectives)
        {
            UpdateObjectiveProgress(questSO, obj);
        }
    }

    public bool IsQuestComplete(QuestSO questSO)
    {
        if (!questProgress.TryGetValue(questSO, out var progressDict))
        {
            return false;
        }

        foreach (var obj in questSO.objectives)
        {
            UpdateObjectiveProgress(questSO, obj);
        }

        foreach (var obj in questSO.objectives)
        {
            if (progressDict[obj]< obj.requiredAmount)
            {
                return false;
            }
        }
        return true;
    }

    public void CompleteQuest(QuestSO questSO)
    {
        questProgress.Remove(questSO);
        completedQuests.Add(questSO);
        var player = GameObject.FindGameObjectWithTag("Player");

        foreach (var obj in questSO.objectives)
        {
            if(obj.TargetItem != null && obj.requiredAmount > 0)
            {
                GameManager.Instance.inventoryManager.RemoveItem(obj.TargetItem, obj.requiredAmount);
            }
        }

        if (player != null) 
            rewardHandler.DropQuestRewards(questSO, player.transform.position);

        if (questSO.expReward > 0 && GameManager.Instance?.expManager != null)
            GameManager.Instance.expManager.GainExp(questSO.questName, questSO.expReward);
    }

    public bool GetCompleteQuest(QuestSO questSO)
    {
        return completedQuests.Contains(questSO);
    }

    public void UpdateObjectiveProgress(QuestSO questSO,OtherObjectives otherObjectives)
    {
        if (!questProgress.ContainsKey(questSO))
        {
            return;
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
