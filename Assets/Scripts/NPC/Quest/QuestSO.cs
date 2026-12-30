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

[System.Serializable]
public class EscortAmbushZone
{
    [Tooltip("Outer Big Zone center: triggers spawn when the Escort NPC enters while Player is nearby.")]
    public Vector2 bigTriggerCenter;
    [Tooltip("Outer Big Zone radius (gives Player early warning and time to protect NPC).")]
    public float bigTriggerRadius = 8.0f;

    [Tooltip("Inner Drop Zone center: ambush enemies spawn here and engage NPC/Player.")]
    public Vector2 dropZoneCenter;
    public float dropZoneRadius = 2.2f;

    [Range(1, 5)] public int enemyCount = 2;
    [Tooltip("How many of the spawned ambush enemies specifically rush the Escort NPC first.")]
    [Range(0, 5)] public int npcFocusedCount = 1;
    [Tooltip("Checkpoint index this ambush belongs to (0 = before Checkpoint 1, 1 = after Checkpoint 1, etc.).")]
    public int segmentIndex = 0;
}

[CreateAssetMenu(fileName = "NewQuest", menuName = "Quests/Quest")]
public class QuestSO : ScriptableObject
{
    public string questId;
    public string questName;
    public int questLevel = 1;
    [TextArea(3, 5)] public string description;

    [Header("Quest Length / Marker Color (Gold = Long/Mid, Blue = Quick/Regular)")]
    public QuestLengthTier lengthTier = QuestLengthTier.Auto;

    [Header("Gating & Progression (Genshin-Style Locks)")]
    [Tooltip("Minimum Player Level required to accept this quest (<= 1 means unlocked immediately).")]
    public int requiredPlayerLevel = 1;
    [Tooltip("Optional prerequisite quest that must be handed in before this quest unlocks.")]
    public QuestSO prerequisiteQuest;

    [Header("Multi-Part / Collapsible Sub-Quests")]
    [Tooltip("Optional parent quest if this asset is a chapter/sub-quest.")]
    public QuestSO parentQuest;
    [Tooltip("Ordered sub-quests (each completed sub-quest acts as a permanent Quest Save Point).")]
    public List<QuestSO> subQuests = new List<QuestSO>();

    [Header("FIFO NPC Ownership (Prevents Quest Collisions)")]
    [Tooltip("NPCs actively occupied by this quest while in progress.")]
    public List<ActorSO> involvedActors = new List<ActorSO>();

    public string targetMonsterId;
    public int requiredAmount;

    public int expReward;
    [Tooltip("Optional bonus Skill Points granted when this quest is completed.")]
    public int bonusSkillPoints;
    [Tooltip("True = Level Milestone Challenge Quest (auto-added to [J] at Required Level; claimed in [J] once objectives are met).")]
    public bool isLevelMilestoneQuest;
    public List<QuestReward> rewardItems = new List<QuestReward>();

    public List<OtherObjectives> objectives = new List<OtherObjectives>();

    [Header("Escort Quest Settings (Guided Player-Follows-NPC)")]
    public bool isEscortQuest;
    [Tooltip("True = repeatable/daily escort (resets NPC home). False = story escort (NPC patrols at destination permanently).")]
    public bool isRepeatableOrDaily;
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

    [Header("Escort HP, Save Points & Two-Zone Ambushes")]
    public int escortMaxHealth = 60;
    [Tooltip("Ordered world checkpoints along the route. Intermediate points are Quest Save Points; last point is destination.")]
    public List<Vector2> escortCheckpoints = new List<Vector2>();
    [Tooltip("Two-zone ambush triggers (Big Trigger Zone -> Inner Drop Zone).")]
    public List<EscortAmbushZone> escortAmbushZones = new List<EscortAmbushZone>();

    public int EffectiveRequiredLevel => Mathf.Max(1, requiredPlayerLevel > 0 ? requiredPlayerLevel : questLevel);
    public bool HasSubQuests => subQuests != null && subQuests.Count > 0;
    public bool IsSubQuest => parentQuest != null;

    public QuestLengthTier GetEffectiveLengthTier()
    {
        if (lengthTier != QuestLengthTier.Auto)
            return lengthTier;

        if (HasSubQuests) return QuestLengthTier.Long;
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