using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Header("Identity")]
    public string monsterId;

    [Header("Stats")]
    public int currentHealth;
    public int maxHealth;
    public int expWorth = 3;

    public HpSliderManager hpSliderManager;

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
        if (hpSliderManager != null)
            hpSliderManager.RefreshSlider(currentHealth);
    }

    public void changeHealth(int amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        if (hpSliderManager != null) hpSliderManager.RefreshSlider(currentHealth);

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
            respawnManager.RespawnEnemy();
        }

        Destroy(gameObject);
    }
}
