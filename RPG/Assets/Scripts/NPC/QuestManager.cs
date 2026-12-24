using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;
    public QuestRewardHandler rewardHandler;

    private Dictionary<string, QuestState> questStates = new Dictionary<string, QuestState>();
    private Dictionary<string, QuestTracker> activeTrackers = new Dictionary<string, QuestTracker>();
    private HashSet<string> claimedQuests = new HashSet<string>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable() { EnemyHealth.OnMonsterDead += HandleMonsterDead; }
    private void OnDisable() { EnemyHealth.OnMonsterDead -= HandleMonsterDead; }

    private void HandleMonsterDead(string monsterId, int expWorth)
    {
        // ExpManager already subscribes to EnemyHealth.OnMonsterDead; do not award EXP twice here.
        foreach (var tracker in activeTrackers.Values.ToList())
        {
            if (GetQuestState(tracker.questSO.questId) == QuestState.InProgress &&
                tracker.questSO.targetMonsterId == monsterId)
            {
                tracker.RegisterKill(monsterId);
                if (tracker.IsGoalReached())
                {
                    Debug.Log($"<color=green>GOAL REACHED!</color> {tracker.questSO.questName}");
                    SetQuestState(tracker.questSO.questId, QuestState.Completed);
                }
            }
        }
    }

    public void TryHandInQuest(QuestSO quest, Vector3 npcPosition)
    {
        if (quest == null || claimedQuests.Contains(quest.questId)) return;

        if (GameManager.Instance?.newQuestManager != null &&
            GameManager.Instance.newQuestManager.GetCompleteQuest(quest))
        {
            claimedQuests.Add(quest.questId);
            return;
        }

        if (GetQuestState(quest.questId) == QuestState.Completed)
        {
            claimedQuests.Add(quest.questId);

            if (rewardHandler != null)
                rewardHandler.DropQuestRewards(quest, npcPosition);

            if (quest.expReward > 0 && GameManager.Instance?.expManager != null)
                GameManager.Instance.expManager.GainExp(quest.questName, quest.expReward);

            activeTrackers.Remove(quest.questId);
        }
    }

    public void MarkQuestClaimed(string questId)
    {
        if (!string.IsNullOrEmpty(questId))
        {
            claimedQuests.Add(questId);
            activeTrackers.Remove(questId);
        }
    }

    public void SetQuestState(QuestSO questSO, QuestState state)
    {
        if (questSO == null) return;
        if (state == QuestState.InProgress && !activeTrackers.ContainsKey(questSO.questId))
            activeTrackers.Add(questSO.questId, new QuestTracker(questSO));

        SetQuestState(questSO.questId, state);
    }

    public void SetQuestState(string questId, QuestState state)
    {
        if (!string.IsNullOrEmpty(questId)) questStates[questId] = state;
    }

    public QuestState GetQuestState(string questId) =>
        !string.IsNullOrEmpty(questId) && questStates.TryGetValue(questId, out var state)
            ? state
            : QuestState.NotStarted;

    public QuestState GetQuestState(QuestSO questSO) => GetQuestState(questSO?.questId);

    public QuestTracker GetActiveTracker(string questId)
    {
        if (!string.IsNullOrEmpty(questId) && activeTrackers.TryGetValue(questId, out var tracker))
            return tracker;
        return null;
    }
}
