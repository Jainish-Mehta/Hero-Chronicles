using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewQuest", menuName = "Quests/Quest")]
public class QuestSO : ScriptableObject
{
    [Header("Identity")]
    public string questId; // The unique ID used by QuestManager
    public string questName;
    [TextArea(3, 5)] public string description;

    [Header("Requirements (Example)")]
    public string targetMonsterId;
    public int requiredAmount=1;

    [Header("Rewards")]
    public int expReward;
    public List<ItemSO> rewardItems = new List<ItemSO>();
}