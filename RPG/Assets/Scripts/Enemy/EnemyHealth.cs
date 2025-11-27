using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public int currentHealth;
    public int maxHealth;
    public int expWorth=3;

    public HpSliderManager hpSliderManager;

    public delegate void MonsterDead(int expWorth);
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
        else if(currentHealth <= 0) 
        {
            OnMonsterDead(expWorth);
            Destroy(gameObject);
        }
    }
}
