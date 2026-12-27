using TMPro;
using UnityEngine;

public enum EnemyTier
{
    Normal,
    Elite,
    Boss
}

public class EnemyTierController : MonoBehaviour
{
    [Header("Tier Identity")]
    public EnemyTier tier = EnemyTier.Normal;
    public string displayName = "Red Goblin";
    public int scaledLevel = 1;

    [Header("Dynamic Level Scaling (Base Lv.1 -> Player Level L)")]
    public bool scaleWithPlayerLevel = true;
    public int baseLv1Health = 24;
    public int healthPerPlayerLevel = 5;
    public int baseLv1Damage = 3;
    public float damagePerPlayerLevel = 0.6f;
    public int baseLv1Exp = 3;
    public float expPerPlayerLevel = 0.5f;

    [Header("Tier Multipliers")]
    public float eliteHealthMultiplier = 2.5f;
    public float eliteDamageMultiplier = 2.0f;
    public float eliteExpMultiplier = 2.4f;
    public int eliteBonusGold = 5;

    public float bossHealthMultiplier = 4.7f;
    public float bossDamageMultiplier = 3.0f;
    public float bossExpMultiplier = 6.0f;
    public int bossBonusGold = 21;

    [Header("Rewards Scaling")]
    [Range(0.1f, 2f)] public float eliteLootChanceMultiplier = 0.60f;
    [Range(0.1f, 2f)] public float bossLootChanceMultiplier = 0.60f;

    [Header("Relative Movement Speed (Synced to Live Player Speed)")]
    public bool matchPlayerSpeed = true;
    [Range(0.2f, 1.5f)] public float elitePlayerSpeedRatio = 0.75f;
    [Range(0.1f, 1.5f)] public float bossPlayerSpeedRatio = 0.30f;

    [Header("Boss Encounter Settings")]
    public float bossBarActivationRange = 11f;
    public Sprite bossPortraitSprite;

    [Header("Optional Visuals")]
    public Transform groundAuraTransform;
    public float auraPulseSpeed = 2.4f;
    public TMP_Text levelBadgeText;

    private EnemyHealth enemyHealth;
    private Enemy_Combat enemyCombat;
    private SpriteRenderer mainSr;
    private SpriteRenderer auraSr;
    private Vector3 auraBaseScale = Vector3.one;
    private Vector3 homeSpawnPosition;
    private bool initialized;

    public int LootRollCount => tier == EnemyTier.Boss ? 3 : (tier == EnemyTier.Elite ? 2 : 1);
    public float LootDropChanceMultiplier => tier == EnemyTier.Boss ? bossLootChanceMultiplier : (tier == EnemyTier.Elite ? eliteLootChanceMultiplier : 1f);
    public int BonusGoldOnDeath => tier == EnemyTier.Boss ? bossBonusGold : (tier == EnemyTier.Elite ? eliteBonusGold : 0);
    public Vector3 HomeSpawnPosition => homeSpawnPosition;
    public EnemyHealth Health => enemyHealth;

    public bool IsKnockbackImmune => tier == EnemyTier.Elite || tier == EnemyTier.Boss;
    public bool IsFreezeAndStunImmune => tier == EnemyTier.Boss;
    public bool ShouldReturnToHome => tier == EnemyTier.Boss;
    public bool ShouldMatchPlayerSpeed => matchPlayerSpeed && (tier == EnemyTier.Elite || tier == EnemyTier.Boss);
    public float PlayerSpeedRatio => tier == EnemyTier.Boss ? bossPlayerSpeedRatio : (tier == EnemyTier.Elite ? elitePlayerSpeedRatio : 1f);

    private void Awake()
    {
        enemyHealth = GetComponent<EnemyHealth>();
        enemyCombat = GetComponent<Enemy_Combat>();
        mainSr = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
        homeSpawnPosition = transform.position;

        if (groundAuraTransform == null)
            groundAuraTransform = transform.Find("TierAuraRing");

        if (groundAuraTransform != null)
        {
            auraSr = groundAuraTransform.GetComponent<SpriteRenderer>();
            auraBaseScale = groundAuraTransform.localScale;
        }
    }

    private void Start()
    {
        ApplyLevelScaling();
        if (tier == EnemyTier.Boss)
            BossHudBarUI.RegisterBoss(this);
    }

    private void OnDestroy()
    {
        if (tier == EnemyTier.Boss)
            BossHudBarUI.UnregisterBoss(this);
    }

    private void LateUpdate()
    {
        if (groundAuraTransform != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * auraPulseSpeed) * 0.05f;
            float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
            groundAuraTransform.localScale = new Vector3(
                Mathf.Abs(auraBaseScale.x) * pulse * parentSign,
                auraBaseScale.y * pulse,
                auraBaseScale.z);

            if (auraSr != null && mainSr != null)
            {
                auraSr.sortingLayerID = mainSr.sortingLayerID;
                auraSr.sortingOrder = mainSr.sortingOrder - 1;
            }
        }
    }

    public void ApplyLevelScaling()
    {
        if (initialized) return;
        initialized = true;

        int level = scaleWithPlayerLevel ? ExpManager.CurrentPlayerLevel : Mathf.Max(1, scaledLevel);
        scaledLevel = Mathf.Max(1, level);

        float hpMult  = tier == EnemyTier.Boss ? bossHealthMultiplier : (tier == EnemyTier.Elite ? eliteHealthMultiplier : 1f);
        float dmgMult = tier == EnemyTier.Boss ? bossDamageMultiplier : (tier == EnemyTier.Elite ? eliteDamageMultiplier : 1f);
        float expMult = tier == EnemyTier.Boss ? bossExpMultiplier    : (tier == EnemyTier.Elite ? eliteExpMultiplier    : 1f);

        int baseHp  = baseLv1Health + (scaledLevel - 1) * healthPerPlayerLevel;
        int baseDmg = baseLv1Damage + Mathf.FloorToInt((scaledLevel - 1) * damagePerPlayerLevel);
        int baseExp = baseLv1Exp    + Mathf.FloorToInt((scaledLevel - 1) * expPerPlayerLevel);

        int finalHp  = Mathf.Max(1, Mathf.RoundToInt(baseHp * hpMult));
        int finalDmg = Mathf.Max(1, Mathf.RoundToInt(baseDmg * dmgMult));
        int finalExp = Mathf.Max(1, Mathf.RoundToInt(baseExp * expMult));

        if (enemyHealth != null)
        {
            enemyHealth.expWorth = finalExp;
            enemyHealth.SetMaxHealthAndFill(finalHp);
            if (tier == EnemyTier.Boss)
                enemyHealth.useGlobalRespawnManager = false;
        }

        if (enemyCombat != null)
            enemyCombat.damage = finalDmg;

        if (levelBadgeText != null)
            levelBadgeText.text = tier == EnemyTier.Elite ? $"LV.{scaledLevel}" : $"Lv.{scaledLevel}";
    }
}