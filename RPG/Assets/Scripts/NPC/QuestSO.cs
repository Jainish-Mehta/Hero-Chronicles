using UnityEngine;

[CreateAssetMenu(fileName = "QuestSO", menuName = "Quest/Quest")]
public class QuestSO : ScriptableObject
{
    public string questId;
    public string questName;
    [TextArea] public string description;

    public QuestState initialState = QuestState.NotStarted;
    [HideInInspector] public QuestState currentState = QuestState.NotStarted;

    [Header("Objectives")]
    public QuestObjective[] objectives;

    [Header("Rewards")]
    public int expReward = 0;
    public ItemSO[] rewardItems;
}

[System.Serializable]
public class QuestObjective
{
    public string monsterId;
    public int requiredKills = 1;
    public int currentKills = 0;

    public bool IsComplete => currentKills >= requiredKills;
}

public enum QuestState
{
    NotStarted,
    InProgress,
    Completed
}
