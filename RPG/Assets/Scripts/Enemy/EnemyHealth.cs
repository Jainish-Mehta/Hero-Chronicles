using UnityEngine;
using UnityEngine.UI;

public class EnemyHealth : MonoBehaviour
{
    [Header("Identity")]
    public string monsterId;

    [Header("Stats")]
    public int currentHealth;
    public int maxHealth;
    public int expWorth = 3;

    public HpSliderManager hpSliderManager;

    [Header("Debug")]
    public bool logDamageSources = true;

    public delegate void MonsterDead(string monsterId, int expWorth);
    public static event MonsterDead OnMonsterDead;

    private bool isDead;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = maxHealth;
        if (hpSliderManager == null)
            hpSliderManager = GetComponentInChildren<HpSliderManager>(true);
    }

    private void Start()
    {
        currentHealth = maxHealth;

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
        if (isDead) return;

        int prev = currentHealth;
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        if (hpSliderManager != null) hpSliderManager.RefreshSlider(currentHealth);

        if (logDamageSources && amount < 0)
        {
            Debug.Log($"[EnemyHealth] '{name}' took {-amount} dmg ({prev} -> {currentHealth}/{maxHealth}) at {transform.position}", this);
        }

        if (currentHealth <= 0) Die();
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        OnMonsterDead?.Invoke(monsterId, expWorth);

        LootTable lootTable = GetComponent<LootTable>();
        if (lootTable != null)
        {
            lootTable.SpawnLoot();
        }

        EnemyRespawnManager respawnManager = FindAnyObjectByType<EnemyRespawnManager>();
        if (respawnManager != null)
        {
            respawnManager.RespawnEnemy(transform.position);
        }
        else
        {
            EnemyRespawnManager inactiveMgr = FindAnyObjectByType<EnemyRespawnManager>(FindObjectsInactive.Include);
            if (inactiveMgr != null)
                Debug.LogWarning($"[EnemyHealth] EnemyRespawnManager '{inactiveMgr.name}' is DISABLED in the scene — enable it so goblins respawn.");
            else
                Debug.LogWarning("[EnemyHealth] No EnemyRespawnManager found in the active scene — goblins will not respawn.");
        }

        Destroy(gameObject);
    }
}