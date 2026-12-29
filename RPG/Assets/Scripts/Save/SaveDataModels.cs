using System;
using System.Collections.Generic;

[Serializable]
public class GameSaveData
{
    public int saveVersion = 2;
    public string savedAtUtc = "";

    // Player Transform, Elevation & Survival
    public bool hasSavedPosition;
    public float playerPosX;
    public float playerPosY;
    public int facingDirection = 1;
    public int sortingOrder = 9;
    public bool isElevated;
    public int currentHealth = 20;
    public bool wasDead;

    // Level & EXP
    public int level = 1;
    public int currentExp;
    public int expToNextLevel = 10;
    public float damageGrowthCarry;
    public float defenceGrowthCarry;

    // Permanent Base Stats & Magic Ranks
    public int baseDamage = 4;
    public int baseMaxHealth = 20;
    public float baseSpeed = 5f;
    public float baseStunTime = 0.25f;
    public int baseDefence;
    public float baseCritChance = 5f;
    public float baseCritDamage = 150f;
    public float baseHpRegen = 0.2f;
    public float weaponRange = 1f;
    public float knockbackForce = 5f;
    public int fireMagicRank;
    public int iceMagicRank;
    public int thunderMagicRank;
    public int poisonSkillRank;

    // Skill Tree & Weapons
    public int availableSkillPoints;
    public List<SkillSlotSaveEntry> skillSlots = new List<SkillSlotSaveEntry>();
    public bool bowUnlocked;
    public bool spearUnlocked;
    public int currentWeapon; // Player_ChangeEquipment.WeaponType as int

    // Inventory, Gold, 4-Tab Bag, 8 Equipment Slots, UTC Timed Buffs & NRE Quick-Use
    public int gold;
    public List<InventorySlotSaveEntry> inventorySlots = new List<InventorySlotSaveEntry>();
    public List<BagTabSlotSaveEntry> bagTabs = new List<BagTabSlotSaveEntry>();
    public List<EquippedSlotSaveEntry> equippedItems = new List<EquippedSlotSaveEntry>();
    public List<TimedBuffSaveEntry> activeTimedBuffs = new List<TimedBuffSaveEntry>();
    public string quickUseItemId = "";

    // Quests, History, Waypoints, Escorts & One-Time Pickups
    public List<ActiveQuestSaveEntry> activeQuests = new List<ActiveQuestSaveEntry>();
    public List<string> activeQuestOrder = new List<string>();
    public List<string> completedQuestIds = new List<string>();
    public List<string> claimedQuestIds = new List<string>();
    public List<string> discoveredLockedQuestIds = new List<string>();
    public List<string> completedEscortQuestIds = new List<string>();
    public List<EscortCheckpointSaveEntry> escortCheckpoints = new List<EscortCheckpointSaveEntry>();
    public List<SettledEscortNpcSaveEntry> settledEscortNpcs = new List<SettledEscortNpcSaveEntry>();
    public string trackedQuestId = "";
    public List<string> visitedLocationIds = new List<string>();
    public List<string> spokenActorIds = new List<string>();
    public List<string> unlockedWaypointIds = new List<string>();
    public List<string> collectedPickupIds = new List<string>();

    // Balance v2.1: 5-Level Milestones, First-Time World Feats SP & One-Time 10-Level Trials
    public List<int> claimedLevelMilestones = new List<int>();
    public List<string> claimedWorldFeatIds = new List<string>();
    public List<string> completedTrialIds = new List<string>();
    public List<TrialProgressSaveEntry> activeTrialProgress = new List<TrialProgressSaveEntry>();
}

[Serializable]
public class SkillSlotSaveEntry
{
    public string slotKey;
    public int currentLevel;
    public bool isUnlocked;
}

[Serializable]
public class InventorySlotSaveEntry
{
    public int slotIndex;
    public string itemId;
    public int quantity;
}

[Serializable]
public class BagTabSlotSaveEntry
{
    public int category;
    public int slotIndex;
    public string itemId;
    public int quantity;
    public int enhanceLevel;
}

[Serializable]
public class EquippedSlotSaveEntry
{
    public int equipSlot;
    public string itemId;
    public int enhanceLevel;
}

[Serializable]
public class ActiveQuestSaveEntry
{
    public string questId;
    public int killProgress;
}

[Serializable]
public class EscortCheckpointSaveEntry
{
    public string questId;
    public int checkpointIndex;
}

[Serializable]
public class SettledEscortNpcSaveEntry
{
    public string questId;
    public string npcName;
    public float destX;
    public float destY;
}

[Serializable]
public class TrialProgressSaveEntry
{
    public string trialId;
    public int primaryCount;
    public int secondaryCount;
}