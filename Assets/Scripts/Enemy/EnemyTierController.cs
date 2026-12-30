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

    [Header("3-Pane Visual Bracket Leveling (Elites & Bosses)")]
    [Tooltip("ON: Player Lv.1-10 -> Lv.20, Lv.11-20 -> Lv.40, Lv.21-30 -> Lv.60, etc.")]
    public bool useWorldBracketForElitesAndBosses = true;
    public int playerLevelsPerBracket = 10;
    public int enemyLevelStepPerBracket = 20;

    [Header("Normal Enemy Dynamic Scaling (Base Lv.1 -> Player Level L)")]
    public bool scaleWithPlayerLevel = true;
    public int baseLv1Health = 24;
    public int healthPerPlayerLevel = 5;
    public int baseLv1Damage = 3;
    public float damagePerPlayerLevel = 0.45f;
    public int baseLv1Exp = 3;
    public float expPerPlayerLevel = 0.5f;

    [Header("Legacy Multipliers & Scarce Gold Rewards")]
    public float eliteHealthMultiplier = 2.5f;
    public float eliteDamageMultiplier = 2.0f;
    public float eliteExpMultiplier = 2.4f;
    public int eliteBonusGold = 5;

    public float bossHealthMultiplier = 4.7f;
    public float bossDamageMultiplier = 3.0f;
    public float bossExpMultiplier = 6.0f;
    public int bossBonusGold = 15;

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
    private int activeBonusGold;
    private bool initialized;

    private static readonly Color DangerBadgeColor = new Color(1.00f, 0.38f, 0.36f, 1f);
    private static readonly Color NormalBadgeColor = new Color(1.00f, 0.96f, 0.86f, 1f);

    public int LootRollCount => tier == EnemyTier.Boss ? 3 : (tier == EnemyTier.Elite ? 2 : 1);
    public float LootDropChanceMultiplier => tier == EnemyTier.Boss ? bossLootChanceMultiplier : (tier == EnemyTier.Elite ? eliteLootChanceMultiplier : 1f);
    public int BonusGoldOnDeath => activeBonusGold;
    public Vector3 HomeSpawnPosition => homeSpawnPosition;
    public EnemyHealth Health => enemyHealth;

    public bool IsKnockbackImmune => tier == EnemyTier.Elite || tier == EnemyTier.Boss;
    public bool IsFreezeAndStunImmune => tier == EnemyTier.Boss;
    public bool ShouldReturnToHome => tier == EnemyTier.Boss;
    public bool ShouldMatchPlayerSpeed => matchPlayerSpeed && (tier == EnemyTier.Elite || tier == EnemyTier.Boss);
    public float PlayerSpeedRatio => tier == EnemyTier.Boss ? bossPlayerSpeedRatio : (tier == EnemyTier.Elite ? elitePlayerSpeedRatio : 1f);

    public static int ComputeWorldBracketIndex(int playerLevel, int levelsPerBracket = 10)
    {
        int safeStep = Mathf.Max(1, levelsPerBracket);
        return Mathf.Max(0, (Mathf.Max(1, playerLevel) - 1) / safeStep);
    }

    public static int ComputeWorldBracketEnemyLevel(int playerLevel, int levelsPerBracket = 10, int enemyLevelStep = 20)
    {
        int bracketIdx = ComputeWorldBracketIndex(playerLevel, levelsPerBracket);
        return (bracketIdx + 1) * Mathf.Max(1, enemyLevelStep);
    }

    private void Awake()
    {
        enemyHealth = GetComponent<EnemyHealth>();
        enemyCombat = GetComponent<Enemy_Combat>();
        mainSr = GetComponent<SpriteRenderer>();
        if (mainSr == null) mainSr = GetComponentInChildren<SpriteRenderer>();
        homeSpawnPosition = transform.position;

        if (groundAuraTransform == null)
            groundAuraTransform = transform.Find("TierAuraRing");

        if (groundAuraTransform != null)
        {
            auraSr = groundAuraTransform.GetComponent<SpriteRenderer>();
            auraBaseScale = groundAuraTransform.localScale;
        }

        HideVisualDecorFromMaps();
    }

    private void HideVisualDecorFromMaps()
    {
        int mapHidden = LayerMask.NameToLayer("MapHidden");
        if (mapHidden < 0) return;

        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform ch = children[i];
            if (ch == null || ch == transform) continue;

            string n = ch.name;
            bool isDecor = n == "TierAuraRing" ||
                           n == "EliteCrownBadge" ||
                           n == "BossCrestBadge" ||
                           n == "PixelFrameOverlay";

            if (isDecor || (ch.gameObject.layer == 0 && ch.GetComponent<SpriteRenderer>() != null && ch.GetComponent<Collider2D>() == null))
            {
                ch.gameObject.layer = mapHidden;
            }
        }
    }

    private void OnEnable()
    {
        ExpManager.OnLevelUp += HandlePlayerLevelUp;
    }

    private void OnDisable()
    {
        ExpManager.OnLevelUp -= HandlePlayerLevelUp;
    }

    private void Start()
    {
        ApplyLevelScaling(forceRescale: false);
        if (tier == EnemyTier.Boss)
            BossHudBarUI.RegisterBoss(this);
    }

    private void OnDestroy()
    {
        if (tier == EnemyTier.Boss)
            BossHudBarUI.UnregisterBoss(this);
    }

    private void HandlePlayerLevelUp(int newPlayerLevel)
    {
        if (!scaleWithPlayerLevel) return;
        if (enemyHealth != null && (enemyHealth.IsDead || enemyHealth.IsDamaged)) return;

        ApplyLevelScaling(forceRescale: true);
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

    public void ApplyLevelScaling() => ApplyLevelScaling(forceRescale: false);

    public void ApplyLevelScaling(bool forceRescale)
    {
        if (initialized && !forceRescale) return;
        initialized = true;

        int playerLvl = Mathf.Max(1, ExpManager.CurrentPlayerLevel);
        int finalHp;
        int finalDmg;
        int finalExp;

        if (tier != EnemyTier.Normal && useWorldBracketForElitesAndBosses && scaleWithPlayerLevel)
        {
            // V2.1 World-Bracket Scaling:
            // Player Lv.1-10 -> Lv.20 | Lv.11-20 -> Lv.40 | Lv.21-30 -> Lv.60 ...
            int bracketIdx = ComputeWorldBracketIndex(playerLvl, playerLevelsPerBracket);
            int bracketNum = bracketIdx + 1;
            scaledLevel = ComputeWorldBracketEnemyLevel(playerLvl, playerLevelsPerBracket, enemyLevelStepPerBracket);

            if (tier == EnemyTier.Elite)
            {
                int baseEliteHp  = Mathf.Max(20, Mathf.RoundToInt(16f + scaledLevel * 3.0f + scaledLevel * scaledLevel * 0.015f));
                int baseEliteDmg = Mathf.Max(4, Mathf.RoundToInt(scaledLevel * 0.30f));
                float hpMult  = bracketNum == 1 ? 1.5f : (bracketNum == 2 ? 2.0f : 2.4f);
                float dmgMult = bracketNum == 1 ? 1.5f : (bracketNum == 2 ? 2.0f : 2.2f);

                // V2.1 Elite: Lv.20 = 123/9 (28 EXP), Lv.40 = 320/24 (55 EXP), Lv.60 = 600/40 (95 EXP)
                finalHp  = Mathf.Max(20, Mathf.FloorToInt(baseEliteHp * hpMult + 0.5f));
                finalDmg = Mathf.Max(4, Mathf.FloorToInt(baseEliteDmg * dmgMult + 0.5f));
                finalExp = bracketNum == 1 ? 28 : (bracketNum == 2 ? 55 : (95 + (bracketNum - 3) * 45));
                activeBonusGold = 3 + bracketNum * 2; // 5g, 7g, 9g...
            }
            else
            {
                int baseBossHp  = Mathf.Max(40, Mathf.RoundToInt(35f + scaledLevel * 6.0f + scaledLevel * scaledLevel * 0.030f));
                int baseBossDmg = Mathf.Max(6, Mathf.RoundToInt(scaledLevel * 0.45f));
                float hpMult  = bracketNum == 1 ? 2.0f : (bracketNum == 2 ? 2.0f : 2.4f);
                float dmgMult = bracketNum == 1 ? 2.0f : (bracketNum == 2 ? 2.0f : 2.2f);

                // V2.1 Boss: Lv.20 = 334/18 (80 EXP), Lv.40 = 646/36 (160 EXP), Lv.60 = 1207/59 (280 EXP)
                finalHp  = Mathf.Max(40, Mathf.FloorToInt(baseBossHp * hpMult + 0.5f));
                finalDmg = Mathf.Max(6, Mathf.FloorToInt(baseBossDmg * dmgMult + 0.5f));
                finalExp = bracketNum == 1 ? 80 : (bracketNum == 2 ? 160 : (280 + (bracketNum - 3) * 140));
                activeBonusGold = 10 + bracketNum * 5; // 15g, 20g, 25g...
            }
        }
        else
        {
            // Normal enemies track player level with smooth V2.1 HP bands (1.0x / 1.15x / 1.30x / 1.65x)
            scaledLevel = scaleWithPlayerLevel ? playerLvl : Mathf.Max(1, scaledLevel);

            float normalBandHpMult = scaledLevel <= 10 ? 1.00f
                                   : (scaledLevel <= 20 ? 1.15f
                                   : (scaledLevel <= 40 ? 1.30f : 1.65f));

            float hpMult  = tier == EnemyTier.Boss ? bossHealthMultiplier : (tier == EnemyTier.Elite ? eliteHealthMultiplier : normalBandHpMult);
            float dmgMult = tier == EnemyTier.Boss ? bossDamageMultiplier : (tier == EnemyTier.Elite ? eliteDamageMultiplier : 1f);
            float expMult = tier == EnemyTier.Boss ? bossExpMultiplier    : (tier == EnemyTier.Elite ? eliteExpMultiplier    : 1f);

            int baseHp  = baseLv1Health + (scaledLevel - 1) * healthPerPlayerLevel;
            int baseDmg = baseLv1Damage + Mathf.FloorToInt((scaledLevel - 1) * damagePerPlayerLevel);
            int baseExp = baseLv1Exp    + Mathf.FloorToInt((scaledLevel - 1) * expPerPlayerLevel);

            finalHp  = Mathf.Max(1, Mathf.FloorToInt(baseHp * hpMult + 0.5f));
            finalDmg = Mathf.Max(1, Mathf.FloorToInt(baseDmg * dmgMult + 0.5f));
            finalExp = Mathf.Max(1, Mathf.FloorToInt(baseExp * expMult + 0.5f));
            activeBonusGold = tier == EnemyTier.Boss ? bossBonusGold : (tier == EnemyTier.Elite ? eliteBonusGold : 0);
        }

        if (enemyHealth != null)
        {
            enemyHealth.expWorth = finalExp;
            enemyHealth.regenPercentPerSecond = (tier == EnemyTier.Normal) ? 0.05f : 0.03f;
            enemyHealth.SetMaxHealthAndFill(finalHp);
            if (tier == EnemyTier.Boss)
                enemyHealth.useGlobalRespawnManager = false;
        }

        if (enemyCombat != null)
            enemyCombat.damage = finalDmg;

        if (levelBadgeText != null)
        {
            levelBadgeText.text = tier == EnemyTier.Elite ? $"LV.{scaledLevel}" : $"Lv.{scaledLevel}";
            levelBadgeText.color = (scaledLevel >= playerLvl + 10) ? DangerBadgeColor : NormalBadgeColor;
        }
    }
}