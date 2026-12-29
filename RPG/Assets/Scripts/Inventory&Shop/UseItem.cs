using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TimedBuffSaveEntry
{
    public string buffKey;
    public string sourceName;
    public string effectText;
    public long expireUtcTicks;
    public int maxHealthBonus;
    public int defenceBonus;
    public float damagePercent;
    public float speedPercent;
    public float regenPercent;
    public float critChanceBonus;
    public float critDamageBonus;
}

public class UseItem : MonoBehaviour
{
    private class ActiveTimedSlot
    {
        public string buffKey;
        public string sourceName;
        public string effectText;
        public float remainingSeconds;
        public long expireUtcTicks;
        public int maxHealthBonus;
        public int defenceBonus;
        public float damagePercent;
        public float speedPercent;
        public float regenPercent;
        public float critChanceBonus;
        public float critDamageBonus;
        public StatsManager.ActiveBuff uiBuff;
    }

    private readonly Dictionary<string, ActiveTimedSlot> activeSlots = new Dictionary<string, ActiveTimedSlot>(StringComparer.OrdinalIgnoreCase);

    private void Update()
    {
        if (activeSlots.Count == 0 || Time.deltaTime <= 0f) return;

        List<string> expiredKeys = null;
        foreach (var kvp in activeSlots)
        {
            ActiveTimedSlot slot = kvp.Value;
            slot.remainingSeconds -= Time.deltaTime;
            if (slot.uiBuff != null)
                slot.uiBuff.remainingTime = Mathf.Max(0f, slot.remainingSeconds);

            if (slot.remainingSeconds <= 0f)
            {
                if (expiredKeys == null) expiredKeys = new List<string>();
                expiredKeys.Add(kvp.Key);
            }
        }

        if (expiredKeys != null)
        {
            for (int i = 0; i < expiredKeys.Count; i++)
            {
                if (activeSlots.TryGetValue(expiredKeys[i], out ActiveTimedSlot removed))
                {
                    if (StatsManager.instance != null && removed.uiBuff != null)
                        StatsManager.instance.RemoveTimedBuff(removed.uiBuff);
                    activeSlots.Remove(expiredKeys[i]);
                }
            }
            PushTotalsToStatsManager();
        }
    }

    public void ApplyItemEffect(ItemSO itemSO)
    {
        if (itemSO == null || StatsManager.instance == null) return;
        if (!itemSO.isUsable || itemSO.IsEquippable || itemSO.isGold) return;

        string label = string.IsNullOrWhiteSpace(itemSO.itemName) ? itemSO.name : itemSO.itemName;

        // 1. Instant Heal: Flat + % of StatsManager.baseMaxHealth (strictly capped at current Max Health)
        int healAmount = itemSO.ComputeHealAmount(StatsManager.instance.baseMaxHealth);
        if (healAmount > 0)
            StatsManager.instance.UpdateHealth(healAmount);

        // 2. Timed buffs only (consumables never grant permanent Max Health / Damage exploits)
        float dur = itemSO.duration;
        if (dur <= 0f) return;

        // Max Health boost (e.g. Fortitude Brew: +10 Max Health for 5 min, refreshes instead of stacking)
        if (itemSO.maxHealth > 0)
        {
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "MaxHealth",
                sourceName = label,
                effectText = $"+{itemSO.maxHealth} Max Health",
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                maxHealthBonus = itemSO.maxHealth
            });
        }

        // Percentage Damage boost (e.g. Steak +10%, Spiced Ember Stew +20%)
        if (itemSO.damageBoostPercent > 0f)
        {
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "DamagePct",
                sourceName = label,
                effectText = $"+{itemSO.damageBoostPercent:0.#}% Damage",
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                damagePercent = itemSO.damageBoostPercent
            });
        }

        // Percentage Move Speed boost (e.g. Swiftness Tonic +10%, Gale Draft +20%)
        if (itemSO.speedBoostPercent > 0f)
        {
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "SpeedPct",
                sourceName = label,
                effectText = $"+{itemSO.speedBoostPercent:0.#}% Move Speed",
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                speedPercent = itemSO.speedBoostPercent
            });
        }

        // Pure Percentage Health Regen boost (e.g. Vitality Brew +30% for 5s)
        if (itemSO.regenBoostPercent > 0f)
        {
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "RegenPct",
                sourceName = label,
                effectText = $"+{itemSO.regenBoostPercent:0.#}% Health Regen",
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                regenPercent = itemSO.regenBoostPercent
            });
        }

        // Timed Defence boost (e.g. Village Honeybread +1 Defence)
        if (itemSO.defence > 0)
        {
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "Defence",
                sourceName = label,
                effectText = $"+{itemSO.defence} Defence",
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                defenceBonus = itemSO.defence
            });
        }

        // Timed Crit boost (e.g. Hawkeye Elixir +12% Crit Chance, +20% Crit Damage)
        if (itemSO.critChance > 0f || itemSO.critDamage > 0f)
        {
            string eff = itemSO.critChance > 0f && itemSO.critDamage > 0f
                ? $"+{itemSO.critChance:0.#}% Crit, +{itemSO.critDamage:0.#}% Crit Dmg"
                : (itemSO.critChance > 0f ? $"+{itemSO.critChance:0.#}% Crit Chance" : $"+{itemSO.critDamage:0.#}% Crit Dmg");

            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = "Crit",
                sourceName = label,
                effectText = eff,
                remainingSeconds = dur,
                expireUtcTicks = DateTime.UtcNow.AddSeconds(dur).Ticks,
                critChanceBonus = itemSO.critChance,
                critDamageBonus = itemSO.critDamage
            });
        }

        PushTotalsToStatsManager();
    }

    private void SetOrRefreshTimedSlot(ActiveTimedSlot incoming)
    {
        if (activeSlots.TryGetValue(incoming.buffKey, out ActiveTimedSlot existing))
        {
            if (StatsManager.instance != null && existing.uiBuff != null)
                StatsManager.instance.RemoveTimedBuff(existing.uiBuff);
        }

        if (StatsManager.instance != null)
            incoming.uiBuff = StatsManager.instance.AddTimedBuff(incoming.sourceName, incoming.effectText, incoming.remainingSeconds);

        activeSlots[incoming.buffKey] = incoming;
    }

    private void PushTotalsToStatsManager()
    {
        if (StatsManager.instance == null) return;

        int maxHp = 0;
        int def = 0;
        float dmgPct = 0f;
        float spdPct = 0f;
        float regPct = 0f;
        float critC = 0f;
        float critD = 0f;

        foreach (var slot in activeSlots.Values)
        {
            maxHp += slot.maxHealthBonus;
            def += slot.defenceBonus;
            dmgPct += slot.damagePercent;
            spdPct += slot.speedPercent;
            regPct += slot.regenPercent;
            critC += slot.critChanceBonus;
            critD += slot.critDamageBonus;
        }

        StatsManager.instance.SetTimedBuffTotals(maxHp, def, dmgPct, spdPct, regPct, critC, critD, notifyUI: true);
    }

    public void ClearAllTimedBuffs()
    {
        if (StatsManager.instance != null)
        {
            foreach (var slot in activeSlots.Values)
            {
                if (slot.uiBuff != null)
                    StatsManager.instance.RemoveTimedBuff(slot.uiBuff);
            }
        }
        activeSlots.Clear();
        PushTotalsToStatsManager();
    }

    // Export using real-world UTC expiry timestamps so quitting past expiry ends the buff,
    // while returning within the window keeps exact remaining time.
    public List<TimedBuffSaveEntry> ExportActiveTimedBuffs()
    {
        var list = new List<TimedBuffSaveEntry>();
        DateTime now = DateTime.UtcNow;

        foreach (var slot in activeSlots.Values)
        {
            if (slot.remainingSeconds <= 0.5f) continue;
            list.Add(new TimedBuffSaveEntry
            {
                buffKey = slot.buffKey,
                sourceName = slot.sourceName,
                effectText = slot.effectText,
                expireUtcTicks = now.AddSeconds(slot.remainingSeconds).Ticks,
                maxHealthBonus = slot.maxHealthBonus,
                defenceBonus = slot.defenceBonus,
                damagePercent = slot.damagePercent,
                speedPercent = slot.speedPercent,
                regenPercent = slot.regenPercent,
                critChanceBonus = slot.critChanceBonus,
                critDamageBonus = slot.critDamageBonus
            });
        }
        return list;
    }

    public void ImportActiveTimedBuffs(List<TimedBuffSaveEntry> savedBuffs)
    {
        ClearAllTimedBuffs();
        if (savedBuffs == null || savedBuffs.Count == 0) return;

        DateTime now = DateTime.UtcNow;
        for (int i = 0; i < savedBuffs.Count; i++)
        {
            TimedBuffSaveEntry entry = savedBuffs[i];
            if (entry == null || string.IsNullOrEmpty(entry.buffKey) || entry.expireUtcTicks <= 0) continue;

            double remaining = (new DateTime(entry.expireUtcTicks, DateTimeKind.Utc) - now).TotalSeconds;
            if (remaining <= 0.5) continue;

            float rem = (float)remaining;
            SetOrRefreshTimedSlot(new ActiveTimedSlot
            {
                buffKey = entry.buffKey,
                sourceName = entry.sourceName,
                effectText = entry.effectText,
                remainingSeconds = rem,
                expireUtcTicks = entry.expireUtcTicks,
                maxHealthBonus = entry.maxHealthBonus,
                defenceBonus = entry.defenceBonus,
                damagePercent = entry.damagePercent,
                speedPercent = entry.speedPercent,
                regenPercent = entry.regenPercent,
                critChanceBonus = entry.critChanceBonus,
                critDamageBonus = entry.critDamageBonus
            });
        }

        PushTotalsToStatsManager();
    }
}