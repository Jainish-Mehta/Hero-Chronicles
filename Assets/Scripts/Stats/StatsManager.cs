using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatsManager : MonoBehaviour
{
    [Serializable]
    public class ActiveBuff
    {
        public string sourceName;
        public string effectText;
        public float remainingTime;
    }

    public struct EquipmentStatBlock
    {
        public int damage;
        public int maxHealth;
        public int defence;
        public float speedPercent;
        public float critChance;
        public float critDamage;
        public float stunTime;
        public float hpRegen;
    }

    public static StatsManager instance;
    public StatsUI statsUI;
    public TMP_Text healthText;
    public Slider healthSlider;

    public static event Action<int> OnMaxHealthChanged;
    public static event Action<int> OnHealthChanged;
    public static event Action OnStatsChanged;

    [Header("Combat Stats")]
    public int damage;
    public int baseDamage = 4;
    public int bonusDamage = 0;
    public int damageLimit = 999;

    public float weaponRange = 1f;
    public float knockbackForce = 5f;
    public float knockbackTime = 0.2f;

    public float stunTime = 0.25f;
    public float baseStunTime = 0.25f;
    public float bonusStunTime = 0f;

    [Header("Defence & Crit Stats")]
    public int defence = 0;
    public int baseDefence = 0;
    public int bonusDefence = 0;

    [Tooltip("Critical hit chance percentage (0 - 100).")]
    public float critChance = 5f;
    public float baseCritChance = 5f;
    public float bonusCritChance = 0f;

    [Tooltip("Critical hit damage percentage (e.g. 150 = 1.5x damage).")]
    public float critDamage = 150f;
    public float baseCritDamage = 150f;
    public float bonusCritDamage = 0f;

    [Header("Movement Stats")]
    public float speed = 5f;
    public float baseSpeed = 5f;
    public float bonusSpeed = 0f;
    public float speedLimit = 15f;

    [Header("Health & Regen Stats")]
    public int maxHealth = 20;
    public int baseMaxHealth = 20;
    public int bonusMaxHealth = 0;
    public int currentHealth = 20;

    [Tooltip("Passive Health regenerated per second while alive.")]
    public float hpRegen = 0.2f;
    public float baseHpRegen = 0.2f;
    public float bonusHpRegen = 0f;

    [Header("Skill / Magic Ranks (Displayed on Magic Tab)")]
    public int fireMagicRank = 0;
    public int iceMagicRank = 0;
    public int thunderMagicRank = 0;
    public int poisonSkillRank = 0;

    // Separate Equipment layer (replaced atomically by EquipmentManager - zero drift)
    private EquipmentStatBlock equipStats;

    // Separate Timed Consumable Buff layer (flat + percentage)
    private int timedFlatDamage;
    private int timedMaxHealth;
    private int timedDefence;
    private float timedFlatSpeed;
    private float timedStunTime;
    private float timedCritChance;
    private float timedCritDamage;
    private float timedFlatHpRegen;
    private float timedDamagePercent;
    private float timedSpeedPercent;
    private float timedRegenPercent;

    private readonly List<ActiveBuff> activeBuffs = new List<ActiveBuff>();
    public IReadOnlyList<ActiveBuff> ActiveBuffs => activeBuffs;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            InitializeDefaultsFromScene();
            RecalculateAllStats(notifyUI: false);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        RefreshHealthUI();
    }

    private void Update()
    {
        if (activeBuffs.Count == 0 || Time.deltaTime <= 0f) return;

        bool expiredAny = false;
        for (int i = activeBuffs.Count - 1; i >= 0; i--)
        {
            activeBuffs[i].remainingTime -= Time.deltaTime;
            if (activeBuffs[i].remainingTime <= 0f)
            {
                activeBuffs.RemoveAt(i);
                expiredAny = true;
            }
        }

        if (expiredAny) NotifyStatsUpdated();
    }

    private void InitializeDefaultsFromScene()
    {
        if (baseMaxHealth <= 0) baseMaxHealth = maxHealth > 0 ? maxHealth : 20;
        if (baseDamage <= 0) baseDamage = damage > 0 ? damage : 4;
        if (baseSpeed <= 0f) baseSpeed = speed > 0f ? speed : 5f;
        if (baseStunTime <= 0f) baseStunTime = stunTime > 0f ? stunTime : 0.25f;
        if (baseCritDamage < 100f) baseCritDamage = 150f;
        if (speedLimit < baseSpeed) speedLimit = Mathf.Max(10f, baseSpeed);
    }

    public void ExportSaveData(GameSaveData data)
    {
        if (data == null) return;
        data.baseDamage = baseDamage;
        data.baseMaxHealth = baseMaxHealth;
        data.baseSpeed = baseSpeed;
        data.baseStunTime = baseStunTime;
        data.baseDefence = baseDefence;
        data.baseCritChance = baseCritChance;
        data.baseCritDamage = baseCritDamage;
        data.baseHpRegen = baseHpRegen;
        data.weaponRange = weaponRange;
        data.knockbackForce = knockbackForce;
        data.fireMagicRank = fireMagicRank;
        data.iceMagicRank = iceMagicRank;
        data.thunderMagicRank = thunderMagicRank;
        data.poisonSkillRank = poisonSkillRank;
    }

    public void ImportSaveData(GameSaveData data)
    {
        if (data == null) return;

        ClearAllTimedBuffStats(notifyUI: false);
        activeBuffs.Clear();

        baseDamage = Mathf.Max(1, data.baseDamage);
        baseMaxHealth = Mathf.Max(1, data.baseMaxHealth);
        baseSpeed = Mathf.Max(1f, data.baseSpeed);
        baseStunTime = Mathf.Max(0f, data.baseStunTime);
        baseDefence = Mathf.Max(0, data.baseDefence);
        baseCritChance = Mathf.Clamp(data.baseCritChance, 0f, 100f);
        baseCritDamage = Mathf.Max(100f, data.baseCritDamage);
        baseHpRegen = Mathf.Max(0f, data.baseHpRegen);
        weaponRange = Mathf.Max(0.5f, data.weaponRange);
        knockbackForce = Mathf.Max(0f, data.knockbackForce);
        fireMagicRank = Mathf.Max(0, data.fireMagicRank);
        iceMagicRank = Mathf.Max(0, data.iceMagicRank);
        thunderMagicRank = Mathf.Max(0, data.thunderMagicRank);
        poisonSkillRank = Mathf.Max(0, data.poisonSkillRank);

        RecalculateAllStats(notifyUI: true);
        RefreshHealthUI();
    }

    public void SetEquipmentBonuses(EquipmentStatBlock newEquipStats, bool notifyUI = true)
    {
        equipStats = newEquipStats;
        RecalculateAllStats(notifyUI);
    }

    public void SetTimedBuffTotals(
        int maxHealthBonus,
        int defenceBonus,
        float damagePercent,
        float speedPercent,
        float regenPercent,
        float critChanceBonus,
        float critDamageBonus,
        bool notifyUI = true)
    {
        timedMaxHealth = Mathf.Max(0, maxHealthBonus);
        timedDefence = Mathf.Max(0, defenceBonus);
        timedDamagePercent = Mathf.Max(0f, damagePercent);
        timedSpeedPercent = Mathf.Max(0f, speedPercent);
        timedRegenPercent = Mathf.Max(0f, regenPercent);
        timedCritChance = Mathf.Max(0f, critChanceBonus);
        timedCritDamage = Mathf.Max(0f, critDamageBonus);
        RecalculateAllStats(notifyUI);
    }

    public void ClearAllTimedBuffStats(bool notifyUI = true)
    {
        timedFlatDamage = 0;
        timedMaxHealth = 0;
        timedDefence = 0;
        timedFlatSpeed = 0f;
        timedStunTime = 0f;
        timedCritChance = 0f;
        timedCritDamage = 0f;
        timedFlatHpRegen = 0f;
        timedDamagePercent = 0f;
        timedSpeedPercent = 0f;
        timedRegenPercent = 0f;
        if (notifyUI) RecalculateAllStats(notifyUI: true);
    }

    public void RecalculateAllStats(bool notifyUI = true)
    {
        int prevMaxHealth = maxHealth;

        // 1. Damage: (base + equip + flatBuff) * (1 + buffDamage%)
        int prePctDmg = Mathf.Max(1, baseDamage + equipStats.damage + timedFlatDamage);
        int pctDmgDelta = timedDamagePercent > 0.001f
            ? Mathf.Max(1, Mathf.RoundToInt(prePctDmg * (timedDamagePercent / 100f)))
            : 0;
        damage = Mathf.Clamp(prePctDmg + pctDmgDelta, 1, damageLimit);
        bonusDamage = damage - baseDamage;

        // 2. Move Speed: baseSpeed * (1 + (equipSpeed% + buffSpeed%) / 100) + flatBuff
        float totalSpeedPct = equipStats.speedPercent + timedSpeedPercent;
        speed = Mathf.Clamp(baseSpeed * (1f + totalSpeedPct / 100f) + timedFlatSpeed, 1f, speedLimit);
        bonusSpeed = speed - baseSpeed;

        // 3. Max Health (strictly capacity - swapping gear/buffs never grants free phantom heals)
        maxHealth = Mathf.Max(1, baseMaxHealth + equipStats.maxHealth + timedMaxHealth);
        bonusMaxHealth = maxHealth - baseMaxHealth;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

        // 4. Stun Time
        stunTime = Mathf.Max(0f, baseStunTime + equipStats.stunTime + timedStunTime);
        bonusStunTime = stunTime - baseStunTime;

        // 5. Defence
        defence = Mathf.Max(0, baseDefence + equipStats.defence + timedDefence);
        bonusDefence = defence - baseDefence;

        // 6. Crit Chance & Crit Damage
        critChance = Mathf.Clamp(baseCritChance + equipStats.critChance + timedCritChance, 0f, 100f);
        bonusCritChance = critChance - baseCritChance;

        critDamage = Mathf.Max(100f, baseCritDamage + equipStats.critDamage + timedCritDamage);
        bonusCritDamage = critDamage - baseCritDamage;

        // 7. Health Regen: pure percentage boost on (base + equip + flat)
        float prePctRegen = Mathf.Max(0f, baseHpRegen + equipStats.hpRegen + timedFlatHpRegen);
        hpRegen = Mathf.Max(0f, prePctRegen * (1f + timedRegenPercent / 100f));
        bonusHpRegen = hpRegen - baseHpRegen;

        if (maxHealth != prevMaxHealth)
        {
            OnMaxHealthChanged?.Invoke(maxHealth);
            RefreshHealthUI();
        }

        if (notifyUI) NotifyStatsUpdated();
    }

    public ActiveBuff AddTimedBuff(string sourceName, string effectText, float duration)
    {
        var buff = new ActiveBuff
        {
            sourceName = string.IsNullOrWhiteSpace(sourceName) ? "Buff" : sourceName,
            effectText = effectText,
            remainingTime = Mathf.Max(0f, duration)
        };
        activeBuffs.Add(buff);
        NotifyStatsUpdated();
        return buff;
    }

    public void RemoveTimedBuff(ActiveBuff buff)
    {
        if (buff != null && activeBuffs.Remove(buff))
            NotifyStatsUpdated();
    }

    public int CalculateHitDamage(out bool isCrit)
    {
        isCrit = critChance > 0f && UnityEngine.Random.Range(0f, 100f) < critChance;
        if (!isCrit) return damage;
        return Mathf.Max(damage, Mathf.RoundToInt(damage * (critDamage / 100f)));
    }

    public int CalculateHitDamage() => CalculateHitDamage(out _);

    public int ApplyDefence(int incomingDamage)
    {
        if (incomingDamage <= 0) return 0;
        if (defence <= 0) return incomingDamage;

        // Hybrid A+B DEF mitigation:
        // Small hits feel solid; Lv.60 Boss 59 DMG lands right in 40-44 DMG at endgame 9-12 DEF (never <= 30).
        float pctScaled = incomingDamage * (100f / (100f + defence * 3.0f));
        int flatBonus = Mathf.FloorToInt(defence * 0.25f);
        int mitigated = Mathf.FloorToInt(pctScaled + 0.5f) - flatBonus;
        return Mathf.Max(1, mitigated);
    }

    public void UpdateDamage(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDamage = Mathf.Max(1, baseDamage + amount);
        else timedFlatDamage += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateSpeed(int amount, bool isPermanent = true) => UpdateSpeedFloat(amount, isPermanent);

    public void UpdateSpeedFloat(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseSpeed = Mathf.Max(1f, baseSpeed + amount);
        else timedFlatSpeed += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateMaxHealth(int amount, bool isPermanent = true)
    {
        if (isPermanent)
        {
            baseMaxHealth = Mathf.Max(1, baseMaxHealth + amount);
            RecalculateAllStats(notifyUI: false);
            if (amount > 0)
                currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        }
        else
        {
            timedMaxHealth = Mathf.Max(0, timedMaxHealth + amount);
            RecalculateAllStats(notifyUI: false);
        }

        OnMaxHealthChanged?.Invoke(maxHealth);
        RefreshHealthUI();
        NotifyStatsUpdated();
    }

    public void UpdateHealth(int amount)
    {
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth);
        RefreshHealthUI();
    }

    public void UpdateStunTime(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseStunTime = Mathf.Max(0f, baseStunTime + amount);
        else timedStunTime += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateDefence(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDefence = Mathf.Max(0, baseDefence + amount);
        else timedDefence = Mathf.Max(0, timedDefence + amount);
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateCritChance(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseCritChance = Mathf.Clamp(baseCritChance + amount, 0f, 100f);
        else timedCritChance += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateCritDamage(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseCritDamage = Mathf.Max(100f, baseCritDamage + amount);
        else timedCritDamage += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateHpRegen(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseHpRegen = Mathf.Max(0f, baseHpRegen + amount);
        else timedFlatHpRegen += amount;
        RecalculateAllStats(notifyUI: true);
    }

    public void UpdateWeaponRange(float amount)
    {
        weaponRange = Mathf.Max(0.5f, weaponRange + amount);
        NotifyStatsUpdated();
    }

    public void UpdateKnockback(float forceDelta, float stunDelta = 0f)
    {
        knockbackForce = Mathf.Max(0f, knockbackForce + forceDelta);
        if (!Mathf.Approximately(stunDelta, 0f))
            UpdateStunTime(stunDelta, true);
        else
            NotifyStatsUpdated();
    }

    public void IncrementMagicRank(string skillKey)
    {
        switch (skillKey)
        {
            case "Fire": fireMagicRank++; break;
            case "Ice": iceMagicRank++; break;
            case "Thunder": thunderMagicRank++; break;
            case "Poison": poisonSkillRank++; break;
        }
        NotifyStatsUpdated();
    }

    public static string FormatStat(
        string label,
        float baseVal,
        float bonusVal,
        string numberFormat = "0.##",
        string suffix = "",
        string fontName = null,
        string outlineMaterialName = null)
    {
        string baseStr = baseVal.ToString(numberFormat) + suffix;
        if (Mathf.Abs(bonusVal) < 0.0001f)
            return $"{label}: {baseStr}";

        string sign = bonusVal > 0f ? "+" : "";
        string color = bonusVal > 0f ? "#2ECC71" : "#E74C3C";
        string bonusStr = sign + bonusVal.ToString(numberFormat) + suffix;

        if (!string.IsNullOrEmpty(fontName) && !string.IsNullOrEmpty(outlineMaterialName))
            return $"{label}: {baseStr} <font=\"{fontName}\" material=\"{outlineMaterialName}\"><color={color}>({bonusStr})</color></font>";

        return $"{label}: {baseStr} <color={color}>({bonusStr})</color>";
    }

    private void NotifyStatsUpdated()
    {
        OnStatsChanged?.Invoke();
        if (statsUI != null) statsUI.UpdateAllStats();
    }

    public void RefreshHealthUI()
    {
        if (healthSlider != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = Mathf.Max(1, maxHealth);
            healthSlider.value = Mathf.Clamp(currentHealth, 0, maxHealth);
        }

        if (healthText != null)
        {
            healthText.text = healthSlider != null
                ? $"{currentHealth} / {maxHealth}"
                : $"Health: {currentHealth}/{maxHealth}";
        }
    }
}