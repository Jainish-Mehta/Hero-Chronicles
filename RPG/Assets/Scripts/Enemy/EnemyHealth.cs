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
        // 1. Signal Quest system
        OnMonsterDead?.Invoke(monsterId, expWorth);

        // 2. Trigger the LootTable
        LootTable lootTable = GetComponent<LootTable>();
        if (lootTable != null)
        {
            lootTable.SpawnLoot();
        }
        else
        {
            Debug.LogWarning($"Enemy {gameObject.name} died but has no LootTable component!");
        }

        // 3. Clean up enemy
        Destroy(gameObject);
    }
}