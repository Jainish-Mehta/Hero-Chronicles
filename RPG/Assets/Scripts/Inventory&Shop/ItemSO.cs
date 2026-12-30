using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum ItemCategory
{
    Consumable = 0,
    Weapon = 1,
    Gear = 2,
    Material = 3
}

public enum EquipmentSlotType
{
    None = 0,
    Sword = 1,
    Bow = 2,
    Spear = 3,
    Crest = 4,
    Bracers = 5,
    Boots = 6,
    Armour = 7,
    Crown = 8
}

public enum ItemRarity
{
    Common = 0,     // Steel  (#9BA7B4)
    Uncommon = 1,   // Green  (#2ECC71)
    Rare = 2,       // Blue   (#3B9EFF)
    Epic = 3,       // Pink   (#F252B8)
    Legendary = 4   // Yellow (#FFD700)
}

[CreateAssetMenu(fileName = "NewItem", menuName = "Hero Chronicles/Item")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    [TextArea] public string itemDescription;
    public Sprite icon;

    [Header("World Drop Spawn Animation (Optional)")]
    [Tooltip("Optional 128x128 sprite-sheet frames played when this item drops in the world (e.g. G_Spawn, M_Spawn, W_Spawn). Leave empty to use the default drop animation.")]
    public Sprite[] dropSpawnFrames;
    [Tooltip("Playback speed (FPS) for dropSpawnFrames.")]
    public float dropSpawnFps = 12f;

    public bool HasDropSpawnAnimation => dropSpawnFrames != null && dropSpawnFrames.Length > 0;

    public bool isUsable = true;
    public bool isGold;
    public int stackLimit = 2000;

    [Header("Classification & Economy")]
    public ItemCategory category = ItemCategory.Consumable;
    public EquipmentSlotType equipSlot = EquipmentSlotType.None;
    public ItemRarity rarity = ItemRarity.Common;
    public int buyPrice;
    public int sellPrice;
    public bool isQuestItem;
    [Tooltip("Empty = sold everywhere; otherwise displays the regional origin tag.")]
    public string regionTag = "";

    [Header("Health & Flat Combat Stats")]
    [Tooltip("Instant flat Health restored when consumed (strictly capped at Max Health).")]
    public int currentHealth;
    [Tooltip("Bonus instant Heal equal to % of StatsManager.baseMaxHealth (e.g. 12 = +12% Base HP).")]
    public float healBaseHpPercent;
    [Tooltip("Max Health bonus (active while equipped on Gear, or timed buff on Consumables).")]
    public int maxHealth;
    [Tooltip("Legacy flat speed field (prefer speedBoostPercent).")]
    public int speed;
    [Tooltip("Flat Attack Damage bonus (Weapons / Bracers).")]
    public int damage;
    public int defence;
    public float critChance;
    public float critDamage;
    public float stunTime;
    [Tooltip("Flat Health Regen per second (Crest / Crown).")]
    public float hpRegen;

    [Header("Percentage Boosts & Timers")]
    [Tooltip("Percentage Attack Damage boost (e.g. 10 = +10% Damage).")]
    public float damageBoostPercent;
    [Tooltip("Percentage Move Speed boost (e.g. 15 = +15% Move Speed).")]
    public float speedBoostPercent;
    [Tooltip("Pure percentage Health Regen boost (e.g. 30 = +30% Health Regen).")]
    public float regenBoostPercent;
    [Tooltip("Buff duration in seconds (e.g. 5, 8, or 300 for 5 minutes).")]
    public float duration;
    [Tooltip("Cooldown in seconds before reusing this consumable (e.g. 3-4s on instant heals).")]
    public float useCooldown;

    public bool IsEquippable => equipSlot != EquipmentSlotType.None;

    public bool IsWeapon =>
        equipSlot == EquipmentSlotType.Sword ||
        equipSlot == EquipmentSlotType.Bow ||
        equipSlot == EquipmentSlotType.Spear;

    public bool IsGear =>
        equipSlot == EquipmentSlotType.Crest ||
        equipSlot == EquipmentSlotType.Bracers ||
        equipSlot == EquipmentSlotType.Boots ||
        equipSlot == EquipmentSlotType.Armour ||
        equipSlot == EquipmentSlotType.Crown;

    public float EffectiveCooldown
    {
        get
        {
            if (useCooldown > 0f) return useCooldown;
            if (duration > 0f) return Mathf.Min(duration, 10f);
            return 0f;
        }
    }

    public int EffectiveSellPrice
    {
        get
        {
            if (isQuestItem || isGold) return 0;
            if (sellPrice > 0) return sellPrice;
            if (buyPrice > 0) return Mathf.Max(1, buyPrice / 2);
            return 1;
        }
    }

    public const int RarityAscendMergeThreshold = 15; // +15 merges (+75% stats) -> ascends +1 Rarity Grade!

    public ItemRarity GetEffectiveRarity(int enhanceLevel)
    {
        if (!IsEquippable || enhanceLevel < RarityAscendMergeThreshold)
            return rarity;

        int nextGrade = Mathf.Min((int)ItemRarity.Legendary, (int)rarity + 1);
        return (ItemRarity)nextGrade;
    }

    public bool CanAscendRarity() => IsEquippable && rarity < ItemRarity.Legendary;
    public ItemRarity GetNextAscendedRarity() => (ItemRarity)Mathf.Min((int)ItemRarity.Legendary, (int)rarity + 1);

    public string GetRarityDisplayName() => GetRarityDisplayName(rarity);
    public string GetRarityColorHex() => GetRarityColorHex(rarity);
    public Color GetRarityColor() => GetRarityColor(rarity);

    public string GetRarityDisplayName(int enhanceLevel) => GetRarityDisplayName(GetEffectiveRarity(enhanceLevel));
    public string GetRarityColorHex(int enhanceLevel) => GetRarityColorHex(GetEffectiveRarity(enhanceLevel));
    public Color GetRarityColor(int enhanceLevel) => GetRarityColor(GetEffectiveRarity(enhanceLevel));

    public static string GetRarityDisplayName(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Uncommon:  return "UNCOMMON";
            case ItemRarity.Rare:      return "RARE";
            case ItemRarity.Epic:      return "EPIC";
            case ItemRarity.Legendary: return "LEGENDARY";
            default:                   return "COMMON";
        }
    }

    public static string GetRarityColorHex(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Uncommon:  return "#2ECC71"; // Emerald Green
            case ItemRarity.Rare:      return "#3B9EFF"; // Sapphire Blue
            case ItemRarity.Epic:      return "#F252B8"; // Vivid Rose-Pink
            case ItemRarity.Legendary: return "#FFD700"; // Loot Gold / Yellow
            default:                   return "#9BA7B4"; // Brushed Steel
        }
    }

    public static Color GetRarityColor(ItemRarity r)
    {
        switch (r)
        {
            case ItemRarity.Uncommon:  return new Color(0.18f, 0.80f, 0.44f, 1f);
            case ItemRarity.Rare:      return new Color(0.23f, 0.62f, 1.00f, 1f);
            case ItemRarity.Epic:      return new Color(0.95f, 0.32f, 0.72f, 1f);
            case ItemRarity.Legendary: return new Color(1.00f, 0.84f, 0.00f, 1f);
            default:                   return new Color(0.61f, 0.65f, 0.71f, 1f);
        }
    }

    public const int MaxEnhanceLevel = 19; // 1 base + 19 merged copies = 20 total pieces = +100% ALL stats

    public static int GetEnhanceBonusPercent(int enhanceLevel)
    {
        int clamped = Mathf.Clamp(enhanceLevel, 0, MaxEnhanceLevel);
        if (clamped <= 0) return 0;
        if (clamped >= MaxEnhanceLevel) return 100;
        return clamped * 5;
    }

    public static float GetEnhanceMultiplier(int enhanceLevel)
    {
        return 1f + (GetEnhanceBonusPercent(enhanceLevel) / 100f);
    }

    private static int ScaleIntStat(int baseVal, int enhanceLevel)
    {
        if (baseVal == 0 || enhanceLevel <= 0) return baseVal;
        return Mathf.FloorToInt((baseVal * GetEnhanceMultiplier(enhanceLevel)) + 0.5f);
    }

    private static float ScaleFloatStat(float baseVal, int enhanceLevel)
    {
        if (Mathf.Abs(baseVal) < 0.0001f || enhanceLevel <= 0) return baseVal;
        return baseVal * GetEnhanceMultiplier(enhanceLevel);
    }

    public int GetScaledDamage(int enhanceLevel) => IsEquippable ? ScaleIntStat(damage, enhanceLevel) : damage;
    public int GetScaledMaxHealth(int enhanceLevel) => IsEquippable ? ScaleIntStat(maxHealth, enhanceLevel) : maxHealth;
    public int GetScaledDefence(int enhanceLevel) => IsEquippable ? ScaleIntStat(defence, enhanceLevel) : defence;
    public float GetScaledSpeedPercent(int enhanceLevel) => IsEquippable ? ScaleFloatStat(speedBoostPercent, enhanceLevel) : speedBoostPercent;
    public float GetScaledCritChance(int enhanceLevel) => IsEquippable ? ScaleFloatStat(critChance, enhanceLevel) : critChance;
    public float GetScaledCritDamage(int enhanceLevel) => IsEquippable ? ScaleFloatStat(critDamage, enhanceLevel) : critDamage;
    public float GetScaledStunTime(int enhanceLevel) => IsEquippable ? ScaleFloatStat(stunTime, enhanceLevel) : stunTime;
    public float GetScaledHpRegen(int enhanceLevel) => IsEquippable ? ScaleFloatStat(hpRegen, enhanceLevel) : hpRegen;

    public int ComputeHealAmount(int playerBaseMaxHealth)
    {
        int pctPart = healBaseHpPercent > 0.001f
            ? Mathf.FloorToInt((Mathf.Max(1, playerBaseMaxHealth) * (healBaseHpPercent / 100f)) + 0.5f)
            : 0;
        return Mathf.Max(0, currentHealth) + pctPart;
    }

    public string GetSlotDisplayName()
    {
        switch (equipSlot)
        {
            case EquipmentSlotType.Sword: return "SWORD";
            case EquipmentSlotType.Bow: return "BOW";
            case EquipmentSlotType.Spear: return "SPEAR";
            case EquipmentSlotType.Crest: return "CREST";
            case EquipmentSlotType.Bracers: return "BRACERS";
            case EquipmentSlotType.Boots: return "BOOTS";
            case EquipmentSlotType.Armour: return "ARMOUR";
            case EquipmentSlotType.Crown: return "CROWN";
            default:
                if (isQuestItem) return "QUEST ITEM";
                return category == ItemCategory.Consumable ? "CONSUMABLE" : "MATERIAL";
        }
    }

    public static string FormatDurationLabel(float seconds)
    {
        if (seconds <= 0f) return "";
        if (seconds >= 60f)
        {
            float mins = seconds / 60f;
            if (Mathf.Approximately(mins, Mathf.Round(mins)))
                return $"{Mathf.RoundToInt(mins)} min";
            return $"{mins:0.#} min";
        }
        return $"{seconds:0.#}s";
    }

    public List<string> BuildStatLines(bool richColor) => BuildStatLines(richColor, 0);

    public List<string> BuildStatLines(bool richColor, int enhanceLevel)
    {
        var lines = new List<string>();
        string durText = duration > 0f ? $" ({FormatDurationLabel(duration)})" : "";

        int sMaxHp = GetScaledMaxHealth(enhanceLevel);
        int sDmg   = GetScaledDamage(enhanceLevel);
        int sDef   = GetScaledDefence(enhanceLevel);
        float sSpd = GetScaledSpeedPercent(enhanceLevel);
        float sReg = GetScaledHpRegen(enhanceLevel);
        float sCc  = GetScaledCritChance(enhanceLevel);
        float sCd  = GetScaledCritDamage(enhanceLevel);
        float sStn = GetScaledStunTime(enhanceLevel);

        if (currentHealth > 0 && healBaseHpPercent > 0.001f)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{currentHealth} + {healBaseHpPercent:0.#}% Base HP Heal"));
        else if (currentHealth > 0)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{currentHealth} Heal"));
        else if (healBaseHpPercent > 0.001f)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{healBaseHpPercent:0.#}% Base HP Heal"));
        if (sMaxHp != 0)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{sMaxHp} Max Health{durText}"));
        if (sDmg != 0)
            lines.Add(Wrap(richColor, "#FFD966", $"+{sDmg} Damage{durText}"));
        if (damageBoostPercent > 0f)
            lines.Add(Wrap(richColor, "#FFD966", $"+{damageBoostPercent:0.#}% Damage{durText}"));
        if (sDef != 0)
            lines.Add(Wrap(richColor, "#9BD4FF", $"+{sDef} Defence{durText}"));
        if (sSpd > 0f)
            lines.Add(Wrap(richColor, "#7CE8FF", $"+{sSpd:0.#}% Move Speed{durText}"));
        else if (speed != 0)
            lines.Add(Wrap(richColor, "#7CE8FF", $"+{speed} Move Speed{durText}"));
        if (sReg > 0f)
            lines.Add(Wrap(richColor, "#8CFFBA", $"+{sReg:0.##}/s Health Regen{durText}"));
        if (regenBoostPercent > 0f)
            lines.Add(Wrap(richColor, "#8CFFBA", $"+{regenBoostPercent:0.#}% Health Regen{durText}"));
        if (sCc > 0f)
            lines.Add(Wrap(richColor, "#FFB86C", $"+{sCc:0.#}% Crit Chance{durText}"));
        if (sCd > 0f)
            lines.Add(Wrap(richColor, "#FFB86C", $"+{sCd:0.#}% Crit Damage{durText}"));
        if (sStn > 0f)
            lines.Add(Wrap(richColor, "#E0B3FF", $"+{sStn:0.##}s Stun{durText}"));

        return lines;
    }

    public string BuildStatsSummary(bool richColor = true) => BuildStatsSummary(richColor, 0);

    public string BuildStatsSummary(bool richColor, int enhanceLevel)
    {
        List<string> lines = BuildStatLines(richColor, enhanceLevel);
        if (lines.Count == 0)
        {
            if (isQuestItem) return "Quest Item (cannot be sold or dropped).";
            return isUsable ? "Restores or enhances your hero." : "Used for quests or sold to merchants.";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0) sb.AppendLine();
            sb.Append(lines[i]);
        }
        return sb.ToString();
    }

    private static string Wrap(bool richColor, string hex, string text)
    {
        return richColor ? $"<color={hex}>{text}</color>" : text;
    }

    // Legacy compatibility dictionary for InfoButton before Batch 2 upgrade
    public Dictionary<string, int> StatsDict => new Dictionary<string, int>
    {
        { "Heal", currentHealth },
        { "Max Health", maxHealth },
        { "Move Speed", speed },
        { "Damage", damage },
        { "Defence", defence }
    };
}