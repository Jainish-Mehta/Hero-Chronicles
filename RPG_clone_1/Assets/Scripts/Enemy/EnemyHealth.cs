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

    private void Start() => currentHealth = maxHealth;

    public void changeHealth(int amount)
    {
        currentHealth += amount;
        if (hpSliderManager != null) hpSliderManager.RefreshSlider(currentHealth);

        if (currentHealth <= 0) Die();
    }

    private void Die()
    {
        OnMonsterDead?.Invoke(monsterId, expWorth);

        LootTable lootTable = GetComponent<LootTable>();
        if (lootTable != null)
        {
            lootTable.SpawnLoot();
        }
        else
        {
            Debug.LogWarning($"Enemy {gameObject.name} died but has no LootTable component!");
        }

        EnemyRespawnManager respawnManager = FindFirstObjectByType<EnemyRespawnManager>();
        if (respawnManager != null)
        {
            respawnManager.RespawnEnemy();
        }

        Destroy(gameObject);
    }
}