using System;
using UnityEngine;

public class SkillManager : MonoBehaviour
{
    public static SkillManager Instance { get; private set; }
    public static event Action<SkillCategory, int> OnSkillRankChanged;

    [Header("Player References (Auto-Wired)")]
    public Player_Combat combat;
    public Player_Spear spearCombat;
    public Player_ChangeEquipment equipment;

    [Header("Debug")]
    public bool logSkillUpgrades = true;

    [Header("Spell & Status VFX Prefabs (Auto-Wired)")]
    public GameObject fireballProjectilePrefab;
    public GameObject fireballExplosionPrefab;
    public GameObject iceProjectilePrefab;
    public GameObject iceRingBurstPrefab;
    public GameObject iceCrystalFreezePrefab;
    public GameObject iceCrystalShatterPrefab;
    public GameObject thunderStrikePrefab;
    public GameObject poisonSplashPrefab;
    public GameObject poisonLoopPrefab;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        ResolveReferences();
    }

    private void OnEnable()
    {
        SkillSlot.OnAbilityPointSpent += HandleAbilityPointsSpent;
    }

    private void OnDisable()
    {
        SkillSlot.OnAbilityPointSpent -= HandleAbilityPointsSpent;
    }

    private void ResolveReferences()
    {
        if (combat == null) combat = FindAnyObjectByType<Player_Combat>(FindObjectsInactive.Include);
        if (spearCombat == null) spearCombat = FindAnyObjectByType<Player_Spear>(FindObjectsInactive.Include);
        if (equipment == null) equipment = FindAnyObjectByType<Player_ChangeEquipment>(FindObjectsInactive.Include);
    }

    private void HandleAbilityPointsSpent(SkillSlot slot)
    {
        if (slot == null || slot.skillSO == null) return;

        StatsManager sm = StatsManager.instance;
        if (sm == null)
        {
            Debug.LogError("[SkillManager] StatsManager.instance is null.");
            return;
        }

        ResolveReferences();
        int stage = Mathf.Clamp(slot.stage, 1, 3);
        SkillCategory category = slot.skillSO.category;

        switch (category)
        {
            case SkillCategory.MaxHealth:
                int hpGain = stage == 1 ? 4 : (stage == 2 ? 7 : 10);
                float regenGain = stage == 1 ? 0.08f : (stage == 2 ? 0.12f : 0.16f);
                sm.UpdateMaxHealth(hpGain, true);
                sm.UpdateHpRegen(regenGain, true);
                LogUpgrade(slot, $"+{hpGain} Max Health, +{regenGain:0.##}/s Health Regen");
                break;

            case SkillCategory.BrokenHeart:
                float critGain = stage == 1 ? 2.5f : (stage == 2 ? 5f : 7.5f);
                float critDmgGain = stage == 1 ? 10f : (stage == 2 ? 20f : 30f);
                sm.UpdateCritChance(critGain, true);
                sm.UpdateCritDamage(critDmgGain, true);
                LogUpgrade(slot, $"+{critGain:0.#}% Crit, +{critDmgGain:0.#}% Crit Dmg");
                break;

            case SkillCategory.Poison:
                sm.IncrementMagicRank("Poison");
                OnSkillRankChanged?.Invoke(category, sm.poisonSkillRank);
                GetPoisonStats(sm.poisonSkillRank, out int pDps, out float pDur, out float pLife, out float pIcd);
                LogUpgrade(slot, $"Poison Rank {sm.poisonSkillRank} ({pDps} DPS, {pDur:0.#}s, {pLife * 100f:0}% Lifesteal, {pIcd:0.#}s ICD)");
                break;

            case SkillCategory.FireMagic:
                sm.IncrementMagicRank("Fire");
                OnSkillRankChanged?.Invoke(category, sm.fireMagicRank);
                GetFireStats(sm.fireMagicRank, out int fDmg, out float fCd, out float fAoe);
                LogUpgrade(slot, $"Fire Rank {sm.fireMagicRank} ({fDmg} AOE Dmg, {fCd:0.#}s CD, {fAoe:0.#} radius)");
                break;

            case SkillCategory.IceMagic:
                sm.IncrementMagicRank("Ice");
                OnSkillRankChanged?.Invoke(category, sm.iceMagicRank);
                GetIceStats(sm.iceMagicRank, out int iceHitDmg, out float freezeSec, out int chillTick, out float iCd, out float iAoe);
                LogUpgrade(slot, $"Ice Rank {sm.iceMagicRank} ({iceHitDmg} Hit + {chillTick}x3 Chill, {freezeSec:0.##}s Freeze, {iCd:0.#}s CD)");
                break;

            case SkillCategory.ThunderMagic:
                sm.IncrementMagicRank("Thunder");
                OnSkillRankChanged?.Invoke(category, sm.thunderMagicRank);
                GetThunderStats(sm.thunderMagicRank, out int tDmg, out float tStun, out float tCd, out float tAoe);
                LogUpgrade(slot, $"Thunder Rank {sm.thunderMagicRank} ({tDmg} AOE Dmg, {tStun:0.##}s Stun, {tCd:0.#}s CD, {tAoe:0.#} radius)");
                break;

            case SkillCategory.UnlockBow:
                if (equipment != null) equipment.UnlockBow();
                OnSkillRankChanged?.Invoke(category, 1);
                LogUpgrade(slot, "Unlocked Bow Switching");
                break;

            case SkillCategory.UnlockSpear:
                if (equipment != null) equipment.UnlockSpear();
                OnSkillRankChanged?.Invoke(category, 1);
                LogUpgrade(slot, "Unlocked Spear Switching");
                break;
        }
    }

    public static void GetFireStats(int rank, out int damage, out float cooldown, out float aoeRadius)
    {
        int r = Mathf.Clamp(rank, 1, 15);
        if (r <= 5) { damage = 10 + (r - 1) * 3; cooldown = 6f; aoeRadius = 1.6f; }
        else if (r <= 10) { damage = 28 + (r - 6) * 6; cooldown = 5.5f; aoeRadius = 2.0f; }
        else { damage = 62 + (r - 11) * 10; cooldown = 5f; aoeRadius = 2.4f; }
    }

    public static void GetIceStats(int rank, out int impactDamage, out float freezeDuration, out int chillDamagePerTick, out float cooldown, out float aoeRadius)
    {
        int r = Mathf.Clamp(rank, 1, 15);
        if (r <= 5)
        {
            impactDamage = 4 + (r - 1);
            freezeDuration = 1.6f + (r - 1) * 0.15f;
            chillDamagePerTick = 2;
            cooldown = 9f;
            aoeRadius = 1.8f;
        }
        else if (r <= 10)
        {
            impactDamage = 10 + (r - 6) * 2;
            freezeDuration = 2.4f + (r - 6) * 0.20f;
            chillDamagePerTick = 4;
            cooldown = 8.5f;
            aoeRadius = 2.2f;
        }
        else
        {
            impactDamage = 21 + (r - 11) * 3;
            freezeDuration = 3.45f + (r - 11) * 0.25f;
            chillDamagePerTick = 6;
            cooldown = 8f;
            aoeRadius = 2.6f;
        }
    }

    public static void GetThunderStats(int rank, out int damage, out float stunDuration, out float cooldown, out float aoeRadius)
    {
        int r = Mathf.Clamp(rank, 1, 15);
        if (r <= 5) { damage = 10 + (r - 1) * 3; stunDuration = 1.0f + (r - 1) * 0.10f; cooldown = 8f; aoeRadius = 1.7f; }
        else if (r <= 10) { damage = 28 + (r - 6) * 6; stunDuration = 1.52f + (r - 6) * 0.12f; cooldown = 7.5f; aoeRadius = 2.1f; }
        else { damage = 62 + (r - 11) * 10; stunDuration = 2.15f + (r - 11) * 0.15f; cooldown = 7f; aoeRadius = 2.5f; }
    }

    public static void GetPoisonStats(int rank, out int dps, out float duration, out float lifestealRatio, out float icd)
    {
        int r = Mathf.Clamp(rank, 1, 6);
        if (r <= 2) { dps = 2 + (r - 1); duration = 4f; lifestealRatio = 0.35f; icd = 14f; }
        else if (r <= 4) { dps = 5 + (r - 3) * 2; duration = 4f; lifestealRatio = 0.40f; icd = 11f; }
        else { dps = 10 + (r - 5) * 3; duration = 5f; lifestealRatio = 0.45f; icd = 8f; }
    }

    private void LogUpgrade(SkillSlot slot, string summary)
    {
        if (logSkillUpgrades)
            Debug.Log($"[SkillManager] {slot.skillSO.skillName} (Stage {slot.stage} Lv.{slot.currentLevel}): {summary}");
    }
}