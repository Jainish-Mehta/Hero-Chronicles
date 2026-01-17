using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewQuest", menuName = "Quests/Quest")]
public class QuestSO : ScriptableObject
{
    public string questId;
    public string questName;
    public int questLevel;
    [TextArea(3, 5)] public string description;

    public string targetMonsterId;
    public int requiredAmount = 1;

    public int expReward;
    public List<QuestReward> rewardItems = new List<QuestReward>();

    public List<OtherObjectives> objectives = new List<OtherObjectives>();
}

[System.Serializable]
public class OtherObjectives
{
    public string description;

    [SerializeField] private Object target;

    public ItemSO TargetItem => target as ItemSO;
    public ActorSO TargetActor => target as ActorSO;
    public LocationSO TargetLocation => target as LocationSO;

    public int requiredAmount;
    public int currentAmount;

    public bool IsComplete => currentAmount >= requiredAmount;
}

[System.Serializable]
public class QuestReward
{
    public ItemSO item;
    public int amount = 1;
}
