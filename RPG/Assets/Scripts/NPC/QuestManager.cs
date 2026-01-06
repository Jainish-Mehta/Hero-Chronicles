using UnityEngine;
using System.Collections.Generic;

public enum QuestState { NotStarted, InProgress, Completed }

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;

    private Dictionary<string, QuestState> questStates = new Dictionary<string, QuestState>();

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


    public void SetQuestState(string questId, QuestState state)
    {
        questStates[questId] = state;
        Debug.Log($"Quest {questId} set to {state}");
    }

    public QuestState GetQuestState(string questId)
    {
        if (questStates.TryGetValue(questId, out var state))
            return state;
        return QuestState.NotStarted;
    }
}
