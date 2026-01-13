using UnityEngine;
using System.Collections.Generic;

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;

    // Tracks the current state (NotStarted, InProgress, etc.)
    private Dictionary<string, QuestState> questStates = new Dictionary<string, QuestState>();

    // Tracks the actual numbers (Kill counts, progress)
    private Dictionary<string, QuestTracker> activeTrackers = new Dictionary<string, QuestTracker>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        // Listen for monster deaths (String-based)
        EnemyHealth.OnMonsterDead += HandleMonsterDead;
    }

    private void OnDisable()
    {
        EnemyHealth.OnMonsterDead -= HandleMonsterDead;
    }

    private void HandleMonsterDead(string monsterId, int expWorth)
    {
        // 1. Handle Experience First
        if (GameManager.Instance != null && GameManager.Instance.expManager != null)
        {
            GameManager.Instance.expManager.GainExp(monsterId, expWorth);
        }

        // --- TROUBLESHOOTING START ---
        Debug.Log($"[Quest Check] Total Active Trackers: {activeTrackers.Count}");

        // 2. Loop through all trackers to find the right one
        foreach (var tracker in activeTrackers.Values)
        {
            string target = tracker.questSO.targetMonsterId;
            QuestState currentState = GetQuestState(tracker.questSO.questId);

            Debug.Log($"[Quest Check] Checking Quest: {tracker.questSO.questId} | State: {currentState} | Looking for: {target} | Received: {monsterId}");

            if (currentState == QuestState.InProgress)
            {
                if (target == monsterId)
                {
                    // Now 'tracker' is valid and we can use it
                    tracker.RegisterKill(monsterId);
                    Debug.Log($"[Quest Check] Progress Match! New Count: {tracker.currentAmount}");

                    // 3. Check for completion INSIDE the loop
                    if (tracker.IsGoalReached())
                    {
                        Debug.Log($"<color=green>SUCCESS!</color> {tracker.questSO.questName} is now complete.");
                        SetQuestState(tracker.questSO.questId, QuestState.Completed);

                        // Trigger rewards if you have them
                        GiveRewards(tracker.questSO);
                    }
                }
            }
        }
    }

    private void GiveRewards(QuestSO quest)
    {
        Debug.Log($"Giving rewards for {quest.questName}!");
        // Add your reward logic here (inventory items, bonus gold, etc.)
    }

    // --- SCRIPTABLE OBJECT BASED METHODS ---

    public void SetQuestState(QuestSO questSO, QuestState state)
    {
        if (questSO == null) return;

        // If starting a quest, create a tracker for it
        if (state == QuestState.InProgress && !activeTrackers.ContainsKey(questSO.questId))
        {
            activeTrackers.Add(questSO.questId, new QuestTracker(questSO));
            Debug.Log($"<color=green>SUCCESS:</color> Tracker created for {questSO.questId}. Target: {questSO.targetMonsterId}");
        }

        SetQuestState(questSO.questId, state);
    }

    public QuestState GetQuestState(QuestSO questSO)
    {
        if (questSO == null) return QuestState.NotStarted;
        return GetQuestState(questSO.questId);
    }

    // --- STRING BASED METHODS ---

    public void SetQuestState(string questId, QuestState state)
    {
        if (string.IsNullOrEmpty(questId)) return;

        questStates[questId] = state;
        Debug.Log($"Quest ID: {questId} set to state: {state}");
    }

    public QuestState GetQuestState(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return QuestState.NotStarted;
        if (questStates.TryGetValue(questId, out var state)) return state;
        return QuestState.NotStarted;
    }
}