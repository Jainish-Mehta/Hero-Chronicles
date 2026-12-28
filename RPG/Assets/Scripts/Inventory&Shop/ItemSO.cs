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

[CreateAssetMenu(fileName = "NewItem", menuName = "Dungeon/Item")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    [TextArea] public string itemDescription;
    public Sprite icon;

    public bool isUsable = true;
    public bool isGold;
    public int stackLimit = 2000;

    [Header("Classification & Economy")]
    public ItemCategory category = ItemCategory.Consumable;
    public EquipmentSlotType equipSlot = EquipmentSlotType.None;
    public int buyPrice;
    public int sellPrice;
    public bool isQuestItem;
    [Tooltip("Empty = sold everywhere; otherwise displays the regional origin tag.")]
    public string regionTag = "";

    [Header("Health & Flat Combat Stats")]
    [Tooltip("Instant Health restored when consumed (strictly capped at Max Health).")]
    public int currentHealth;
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

    public List<string> BuildStatLines(bool richColor)
    {
        var lines = new List<string>();
        string durText = duration > 0f ? $" ({FormatDurationLabel(duration)})" : "";

        if (currentHealth > 0)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{currentHealth} Heal"));
        if (maxHealth != 0)
            lines.Add(Wrap(richColor, "#6EFF9A", $"+{maxHealth} Max Health{durText}"));
        if (damage != 0)
            lines.Add(Wrap(richColor, "#FFD966", $"+{damage} Damage{durText}"));
        if (damageBoostPercent > 0f)
            lines.Add(Wrap(richColor, "#FFD966", $"+{damageBoostPercent:0.#}% Damage{durText}"));
        if (defence != 0)
            lines.Add(Wrap(richColor, "#9BD4FF", $"+{defence} Defence{durText}"));
        if (speedBoostPercent > 0f)
            lines.Add(Wrap(richColor, "#7CE8FF", $"+{speedBoostPercent:0.#}% Move Speed{durText}"));
        else if (speed != 0)
            lines.Add(Wrap(richColor, "#7CE8FF", $"+{speed} Move Speed{durText}"));
        if (hpRegen > 0f)
            lines.Add(Wrap(richColor, "#8CFFBA", $"+{hpRegen:0.##}/s Health Regen{durText}"));
        if (regenBoostPercent > 0f)
            lines.Add(Wrap(richColor, "#8CFFBA", $"+{regenBoostPercent:0.#}% Health Regen{durText}"));
        if (critChance > 0f)
            lines.Add(Wrap(richColor, "#FFB86C", $"+{critChance:0.#}% Crit Chance{durText}"));
        if (critDamage > 0f)
            lines.Add(Wrap(richColor, "#FFB86C", $"+{critDamage:0.#}% Crit Damage{durText}"));
        if (stunTime > 0f)
            lines.Add(Wrap(richColor, "#E0B3FF", $"+{stunTime:0.##}s Stun{durText}"));

        return lines;
    }

    public string BuildStatsSummary(bool richColor = true)
    {
        List<string> lines = BuildStatLines(richColor);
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