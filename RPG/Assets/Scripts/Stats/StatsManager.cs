using UnityEngine;
using TMPro;

public class StatsManager : MonoBehaviour
{
    public static StatsManager instance;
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
            healthText.text = "Health: " + currentHealth + "/" + maxHealth;
        }
    }
}
