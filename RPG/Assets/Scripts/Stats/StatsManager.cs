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

    [Tooltip("Passive HP regenerated per second while alive.")]
    public float hpRegen = 0.2f;
    public float baseHpRegen = 0.2f;
    public float bonusHpRegen = 0f;

    [Header("Skill / Magic Ranks (Displayed on Magic Tab)")]
    public int fireMagicRank = 0;
    public int iceMagicRank = 0;
    public int thunderMagicRank = 0;
    public int poisonSkillRank = 0;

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
        else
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

    public void RecalculateAllStats(bool notifyUI = true)
    {
        damage = Mathf.Clamp(baseDamage + bonusDamage, 1, damageLimit);
        speed = Mathf.Clamp(baseSpeed + bonusSpeed, 1f, speedLimit);
        maxHealth = Mathf.Max(1, baseMaxHealth + bonusMaxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        stunTime = Mathf.Max(0f, baseStunTime + bonusStunTime);
        defence = Mathf.Max(0, baseDefence + bonusDefence);
        critChance = Mathf.Clamp(baseCritChance + bonusCritChance, 0f, 100f);
        critDamage = Mathf.Max(100f, baseCritDamage + bonusCritDamage);
        hpRegen = Mathf.Max(0f, baseHpRegen + bonusHpRegen);

        if (notifyUI) NotifyStatsUpdated();
    }

    // --- Timed Buff Tracking (for Buffs Tab) ---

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
        {
            NotifyStatsUpdated();
        }
    }

    // --- Combat Calculations ---

    public int CalculateHitDamage(out bool isCrit)
    {
        isCrit = critChance > 0f && UnityEngine.Random.Range(0f, 100f) < critChance;
        if (!isCrit) return damage;
        return Mathf.Max(damage, Mathf.RoundToInt(damage * (critDamage / 100f)));
    }

    public int CalculateHitDamage()
    {
        return CalculateHitDamage(out _);
    }

    public int ApplyDefence(int incomingDamage)
    {
        if (incomingDamage <= 0) return 0;
        return Mathf.Max(1, incomingDamage - defence);
    }

    // --- Stat Updaters (Permanent + Temporary Bonuses) ---

    public void UpdateDamage(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDamage = Mathf.Max(1, baseDamage + amount);
        else bonusDamage += amount;

        damage = Mathf.Clamp(baseDamage + bonusDamage, 1, damageLimit);
        NotifyStatsUpdated();
    }

    public void UpdateSpeed(int amount, bool isPermanent = true)
    {
        UpdateSpeedFloat(amount, isPermanent);
    }

    public void UpdateSpeedFloat(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseSpeed = Mathf.Max(1f, baseSpeed + amount);
        else bonusSpeed += amount;

        speed = Mathf.Clamp(baseSpeed + bonusSpeed, 1f, speedLimit);
        NotifyStatsUpdated();
    }

    public void UpdateMaxHealth(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseMaxHealth = Mathf.Max(1, baseMaxHealth + amount);
        else bonusMaxHealth += amount;

        maxHealth = Mathf.Max(1, baseMaxHealth + bonusMaxHealth);
        currentHealth = Mathf.Clamp(currentHealth + Mathf.Max(0, amount), 0, maxHealth);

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
        else bonusStunTime += amount;

        stunTime = Mathf.Max(0f, baseStunTime + bonusStunTime);
        NotifyStatsUpdated();
    }

    public void UpdateDefence(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDefence = Mathf.Max(0, baseDefence + amount);
        else bonusDefence += amount;

        defence = Mathf.Max(0, baseDefence + bonusDefence);
        NotifyStatsUpdated();
    }

    public void UpdateCritChance(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseCritChance = Mathf.Clamp(baseCritChance + amount, 0f, 100f);
        else bonusCritChance += amount;

        critChance = Mathf.Clamp(baseCritChance + bonusCritChance, 0f, 100f);
        NotifyStatsUpdated();
    }

    public void UpdateCritDamage(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseCritDamage = Mathf.Max(100f, baseCritDamage + amount);
        else bonusCritDamage += amount;

        critDamage = Mathf.Max(100f, baseCritDamage + bonusCritDamage);
        NotifyStatsUpdated();
    }

    public void UpdateHpRegen(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseHpRegen = Mathf.Max(0f, baseHpRegen + amount);
        else bonusHpRegen += amount;

        hpRegen = Mathf.Max(0f, baseHpRegen + bonusHpRegen);
        NotifyStatsUpdated();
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

    private void RefreshHealthUI()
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
                : $"HP: {currentHealth}/{maxHealth}";
        }
    }
}
