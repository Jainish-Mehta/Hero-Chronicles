using UnityEngine;
using TMPro;

public class StatsManager : MonoBehaviour
{
    public static StatsManager instance;
    public StatsUI statsUI;
    public TMP_Text healthText;

    [Header("Combat Stats")]
    public int damage;
    public float weaponRange;
    public float knockbackForce;
    public float knockbackTime;
    public float stunTime;

    [Header("Movement Stats")]
    public float speed = 5f;

    [Header("Health Stats")]
    public int maxHealth;
    public int currentHealth;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void UpdateMaxHealth(int amount)
    {
        if (healthText != null)
        {
            maxHealth += amount;
            healthText.text = "HP: " + currentHealth + "/" + maxHealth;
        }
    }

    public void UpdateHealth(int amount)
    {
        if (healthText != null)
        {
            currentHealth += amount;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            healthText.text = "HP: " + currentHealth + "/" + maxHealth;
        }
    }

    public void UpdateSpeed(int amount)
    {
        
            speed += amount;
            speed = Mathf.Clamp(speed, 5, 10);
            statsUI.UpdateAllStats();
       
    }
    
    public void UpdateDamage(int amount)
    {

            damage += amount;
            damage = Mathf.Clamp(damage, 1, 10);
            statsUI.UpdateAllStats();

    }
}
