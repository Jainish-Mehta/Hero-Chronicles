using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public string monsterId;
    public int currentHealth;
    public int maxHealth;
    public int expWorth = 3;

    public HpSliderManager hpSliderManager;

    public delegate void MonsterDead(string monsterId, int expWorth);
    public static event MonsterDead OnMonsterDead;

    private void Start()
    {
        currentHealth = maxHealth;
    }

    public void changeHealth(int amount)
    {
        currentHealth += amount;

        if (hpSliderManager != null)
        {
            hpSliderManager.RefreshSlider(currentHealth);
        }

        if (currentHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }
        else if (currentHealth <= 0)
        {
            if (GameManager.Instance.questManager != null)
            {
                GameManager.Instance.questManager.RegisterMonsterKill(monsterId);
            }

            OnMonsterDead?.Invoke(monsterId, expWorth);

            Destroy(gameObject);
        }

    }
}