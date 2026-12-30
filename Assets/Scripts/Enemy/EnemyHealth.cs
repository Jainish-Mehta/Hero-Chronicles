using System;
using UnityEngine;
using UnityEngine.UI;

public class EnemyHealth : MonoBehaviour
{
    [Header("Identity")]
    public string monsterId;

    [Header("Stats")]
    public int currentHealth;
    public int maxHealth = 20;
    public int expWorth = 3;

    [Header("No-Hit Health Regen (Anti-Kite)")]
    [Tooltip("Seconds without taking damage before this enemy begins regenerating.")]
    public float noHitRegenDelay = 4.5f;
    [Tooltip("Fraction of Max Health regenerated per second while unattacked (0.05 = 5% Max HP/s).")]
    [Range(0f, 0.5f)] public float regenPercentPerSecond = 0.05f;

    [Header("Respawn")]
    [Tooltip("Uncheck on Bosses so they respawn via their dedicated Boss respawn timer instead of normal goblin pool.")]
    public bool useGlobalRespawnManager = true;

    public HpSliderManager hpSliderManager;

    [Header("Debug")]
    public bool logDamageSources = true;

    public delegate void MonsterDead(string monsterId, int expWorth);
    public static event MonsterDead OnMonsterDead;

    public event Action<EnemyHealth> OnHealthChanged;
    public event Action<EnemyHealth> OnDied;

    private bool isDead;
    private SpriteRenderer cachedSr;
    private float timeSinceLastDamaged;
    private float regenTickTimer;
    private float regenCarry;

    public bool IsDead => isDead;
    public bool IsDamaged => !isDead && currentHealth < maxHealth;

    public static bool IsHitCollider(Collider2D col)
    {
        if (col == null) return false;
        if (!col.isTrigger) return true;
        return col.gameObject.name == "EnemyHurtbox";
    }

    private void Awake()
    {
        currentHealth = maxHealth;
        cachedSr = GetComponent<SpriteRenderer>();
        if (cachedSr == null) cachedSr = GetComponentInChildren<SpriteRenderer>();
        if (hpSliderManager == null)
            hpSliderManager = GetComponentInChildren<HpSliderManager>(true);
    }

    private void Start()
    {
        if (currentHealth <= 0 || currentHealth > maxHealth)
            currentHealth = maxHealth;

        SyncSliderUI();
    }

    private void Update()
    {
        if (isDead || PauseManager.IsPaused) return;

        if (currentHealth >= maxHealth)
        {
            regenTickTimer = 0f;
            regenCarry = 0f;
            return;
        }

        if (regenPercentPerSecond <= 0f) return;

        timeSinceLastDamaged += Time.deltaTime;
        if (timeSinceLastDamaged < noHitRegenDelay) return;

        regenTickTimer += Time.deltaTime;
        if (regenTickTimer >= 1f)
        {
            regenTickTimer -= 1f;
            regenCarry += maxHealth * regenPercentPerSecond;
            int healAmount = Mathf.FloorToInt(regenCarry);
            if (healAmount > 0)
            {
                regenCarry -= healAmount;
                changeHealth(healAmount);
            }
        }
    }

    public Vector3 GetPopupAnchor()
    {
        if (cachedSr == null)
        {
            cachedSr = GetComponent<SpriteRenderer>();
            if (cachedSr == null) cachedSr = GetComponentInChildren<SpriteRenderer>();
        }
        if (cachedSr != null)
            return new Vector3(cachedSr.bounds.center.x, cachedSr.bounds.max.y + 0.12f, 0f);
        return transform.position + new Vector3(0f, 0.75f, 0f);
    }

    public void SetMaxHealthAndFill(int newMaxHealth)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);
        currentHealth = maxHealth;
        regenTickTimer = 0f;
        regenCarry = 0f;
        SyncSliderUI();
        OnHealthChanged?.Invoke(this);
    }

    public void HealToFull()
    {
        if (isDead || currentHealth >= maxHealth) return;
        int healed = maxHealth - currentHealth;
        currentHealth = maxHealth;
        regenTickTimer = 0f;
        regenCarry = 0f;
        SyncSliderUI();
        OnHealthChanged?.Invoke(this);

        if (healed > 0)
            FloatingDamageManager.SpawnHeal(GetPopupAnchor(), healed);

        if (logDamageSources)
            Debug.Log($"[EnemyHealth] '{name}' reset & healed to full ({currentHealth}/{maxHealth}) after player left range.", this);
    }

    private void SyncSliderUI()
    {
        Slider slider = GetComponentInChildren<Slider>(true);
        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = maxHealth;
            slider.value = currentHealth;
        }

        if (hpSliderManager != null)
            hpSliderManager.RefreshSlider(currentHealth);
    }

    public void changeHealth(int amount)
    {
        changeHealth(amount, DamagePopupType.Normal);
    }

    public void changeHealth(int amount, DamagePopupType popupType)
    {
        if (isDead || amount == 0) return;

        if (amount < 0)
        {
            timeSinceLastDamaged = 0f;
            regenTickTimer = 0f;
            regenCarry = 0f;
        }

        int prev = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        if (hpSliderManager != null) hpSliderManager.RefreshSlider(currentHealth);
        OnHealthChanged?.Invoke(this);

        if (amount < 0)
        {
            FloatingDamageManager.SpawnDamage(GetPopupAnchor(), -amount, popupType);
            if (logDamageSources)
                Debug.Log($"[EnemyHealth] '{name}' took {-amount} dmg ({popupType}, {prev} -> {currentHealth}/{maxHealth}) at {transform.position}", this);
        }
        else if (amount > 0)
        {
            FloatingDamageManager.SpawnHeal(GetPopupAnchor(), amount);
        }

        if (currentHealth <= 0) Die();
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayEnemyDeath();

        OnDied?.Invoke(this);
        OnMonsterDead?.Invoke(monsterId, expWorth);

        EnemyTierController tierCtrl = GetComponent<EnemyTierController>();
        PlayerMagicController.NotifyEnemyKilled(tierCtrl != null ? tierCtrl.tier : EnemyTier.Normal);

        int lootRolls = tierCtrl != null ? tierCtrl.LootRollCount : 1;
        float dropMult = tierCtrl != null ? tierCtrl.LootDropChanceMultiplier : 1f;

        LootTable lootTable = GetComponent<LootTable>();
        if (lootTable != null)
        {
            for (int i = 0; i < lootRolls; i++)
                lootTable.SpawnLoot(dropMult);
        }

        if (tierCtrl != null && tierCtrl.BonusGoldOnDeath > 0)
        {
            InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inv != null) inv.AddGold(tierCtrl.BonusGoldOnDeath);
        }

        EnemyRespawnManager respawnManager = FindAnyObjectByType<EnemyRespawnManager>();
        if (respawnManager != null)
        {
            if (tierCtrl != null && tierCtrl.tier == EnemyTier.Boss)
                respawnManager.RespawnBoss(tierCtrl.HomeSpawnPosition);
            else if (tierCtrl != null && tierCtrl.tier == EnemyTier.Elite && useGlobalRespawnManager)
                respawnManager.RespawnElite(tierCtrl.HomeSpawnPosition);
            else if (useGlobalRespawnManager)
                respawnManager.RespawnEnemy(transform.position);
        }
        else if (useGlobalRespawnManager)
        {
            EnemyRespawnManager inactiveMgr = FindAnyObjectByType<EnemyRespawnManager>(FindObjectsInactive.Include);
            if (inactiveMgr != null)
                Debug.LogWarning($"[EnemyHealth] EnemyRespawnManager '{inactiveMgr.name}' is DISABLED in the scene - enable it so goblins respawn.");
            else
                Debug.LogWarning("[EnemyHealth] No EnemyRespawnManager found in the active scene - goblins will not respawn.");
        }

        Destroy(gameObject);
    }
}