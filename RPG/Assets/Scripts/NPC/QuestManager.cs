using UnityEngine;
using System.Collections.Generic;

public class QuestManager : MonoBehaviour
{

    private Dictionary<string, QuestSO> quests = new Dictionary<string, QuestSO>();


    private void OnDestroy()
    {
        EnemyHealth.OnMonsterDead -= HandleMonsterDead;
    }

    private void HandleMonsterDead(string monsterId, int expWorth)
    {
        RegisterMonsterKill(monsterId);
    }

    public void AddQuest(QuestSO quest)
    {
        if (quest == null || string.IsNullOrEmpty(quest.questId))
        {
            Debug.LogWarning("Attempted to add null/invalid quest.");
            return;
        }

        if (quests.TryGetValue(quest.questId, out var existingQuest))
        {
            if (existingQuest.currentState == QuestState.InProgress ||
                existingQuest.currentState == QuestState.Completed)
            {
                Debug.Log($"Quest {quest.questName} already active or completed. Cannot start again.");
                return;
            }
        }

        quests[quest.questId] = quest;
        quest.currentState = QuestState.InProgress;
        Debug.Log($"Quest {quest.questName} started!");
    }

    public void SafeStartOrSetQuest(string questId, QuestState desiredState)
    {
        // If quest exists, set state with guard; if not, try to find a QuestSO by id in resources or just log
        if (quests.TryGetValue(questId, out var quest))
        {
            // Prevent re-start if already progressed beyond NotStarted
            if (quest.currentState == QuestState.InProgress || quest.currentState == QuestState.Completed)
            {
                if (desiredState == QuestState.InProgress)
                {
                    Debug.Log($"Quest {quest.questName} already {quest.currentState}, not re-starting.");
                    return;
                }
            }

            quest.currentState = desiredState;
            Debug.Log($"Quest {quest.questName} set to {desiredState}");
            if (desiredState == QuestState.Completed)
                GrantRewards(quest);
        }
        else
        {
            Debug.LogWarning($"Quest with ID {questId} not found in manager. Ensure it's added via AddQuest() or preloaded.");
        }
    }

    public void SetQuestState(string questId, QuestState state)
    {
        if (quests.TryGetValue(questId, out var quest))
        {
            quest.currentState = state;
            Debug.Log($"Quest {quest.questName} set to {state}");
            if (state == QuestState.Completed)
                GrantRewards(quest);
        }
        else
        {
            Debug.LogWarning($"Quest with ID {questId} not found!");
        }
    }

    public QuestState GetQuestState(string questId)
    {
        if (quests.TryGetValue(questId, out var quest))
            return quest.currentState;
        return QuestState.NotStarted;
    }

    public void RegisterMonsterKill(string monsterId)
    {
        foreach (var quest in quests.Values)
        {
            if (quest.currentState == QuestState.InProgress && quest.objectives != null)
            {
                bool allComplete = true;

                foreach (var obj in quest.objectives)
                {
                    if (obj == null) continue;

                    if (!string.IsNullOrEmpty(obj.monsterId) && obj.monsterId == monsterId)
                    {
                        obj.currentKills++;
                        Debug.Log($"{quest.questName}: {obj.currentKills}/{obj.requiredKills} {monsterId} defeated");
                    }

                    if (!obj.IsComplete) allComplete = false;
                }

                if (allComplete)
                {
                    quest.currentState = QuestState.Completed;
                    Debug.Log($"Quest {quest.questName} completed!");
                    GrantRewards(quest);
                }
            }
        }
    }

    public int GetMonsterKillCount(string monsterId)
    {
        int totalKills = 0;

        foreach (var quest in quests.Values)
        {
            if (quest.objectives == null) continue;

            foreach (var obj in quest.objectives)
            {
                if (obj == null) continue;
                if (obj.monsterId == monsterId)
                {
                    totalKills += obj.currentKills;
                }
            }
        }

        return totalKills;
    }

    private void GrantRewards(QuestSO quest)
    {
        if (quest.expReward > 0) 
        {
            GameManager.Instance.expManager.GainExp("Quest Reward",quest.expReward);
            Debug.Log($"Granted {quest.expReward} EXP"); 
        }
        Debug.Log($"Rewards granted: {quest.expReward} EXP");
        foreach (var item in quest.rewardItems)
        {
            if (item == null) continue;
            // Give 1 of each at origin; adjust as needed
            GameManager.Instance.inventoryManager.AddItem(item, 1, Vector3.zero);
        }
    }
}
