using System.Collections.Generic;
using UnityEngine;

public enum QuestLengthTier
{
    Auto = 0,
    Quick = 1,      // Blue ! / ?
    Regular = 2,    // Blue ! / ?
    Mid = 3,        // Gold ! / ?
    Long = 4        // Gold ! / ?
}

[CreateAssetMenu(fileName = "NewQuest", menuName = "Quests/Quest")]
public class QuestSO : ScriptableObject
{
    public string questId;
    public string questName;
    public int questLevel;
    [TextArea(3, 5)] public string description;

    [Header("Quest Length / Marker Color (Gold = Long/Mid, Blue = Quick/Regular)")]
    public QuestLengthTier lengthTier = QuestLengthTier.Auto;

    public string targetMonsterId;
    public int requiredAmount;

    public int expReward;
    public List<QuestReward> rewardItems = new List<QuestReward>();

    public List<OtherObjectives> objectives = new List<OtherObjectives>();

    [Header("Escort Quest Settings (Optional)")]
    public bool isEscortQuest;
    [Tooltip("Companion ActorSO to escort (matches NPC_Talk / NPC_NameTag in scene).")]
    public ActorSO escortActor;
    [Tooltip("Optional fallback GameObject or display name if escortActor is empty.")]
    public string escortNpcNameOverride;
    [Tooltip("Destination LocationSO where the companion must arrive safely.")]
    public LocationSO escortDestinationLocation;
    [Tooltip("Fallback world destination if escortDestinationLocation is not assigned.")]
    public Vector2 escortDestinationPoint;
    public float escortArrivalRadius = 3.2f;
    public string escortObjectiveDescription = "Escort companion safely to the destination";

    public QuestLengthTier GetEffectiveLengthTier()
    {
        if (lengthTier != QuestLengthTier.Auto)
            return lengthTier;

        if (isEscortQuest) return QuestLengthTier.Mid;
        int objCount = objectives != null ? objectives.Count : 0;
        if (objCount >= 3 || requiredAmount >= 8) return QuestLengthTier.Long;
        if (objCount >= 2 || requiredAmount >= 5) return QuestLengthTier.Mid;
        if (requiredAmount <= 2 && objCount <= 1) return QuestLengthTier.Quick;
        return QuestLengthTier.Regular;
    }

    public bool UsesGoldenMarker()
    {
        QuestLengthTier tier = GetEffectiveLengthTier();
        return tier == QuestLengthTier.Long || tier == QuestLengthTier.Mid;
    }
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