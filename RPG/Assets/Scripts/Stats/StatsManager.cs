using UnityEngine;
using TMPro;

public class StatsManager : MonoBehaviour
{
    public static StatsManager instance;
    public StatsUI statsUI;
    public TMP_Text healthText;

    [Header("Combat Stats")]
    // The "damage" variable will now be the CALCULATED result used by the game
    public int damage;
    private int baseDamage = 1;      // Permanent wood bonus
    public int bonusDamage = 0;    // Temporary steak bonus
    public int damageLimit = 10;

    public float weaponRange;
    public float knockbackForce;
    public float knockbackTime;
    public float stunTime;

    [Header("Movement Stats")]
    public float speed = 5f;        // The CALCULATED result
    private float baseSpeed = 5f;   // Permanent wood bonus
    private float bonusSpeed = 0f;  // Temporary potion bonus
    public float speedLimit = 10f;

    [Header("Health Stats")]
    public int maxHealth;
    public int currentHealth;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    // --- DAMAGE LOGIC ---
    public void UpdateDamage(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDamage += amount;
        else bonusDamage += amount;

        // Recalculate and Clamp
        damage = Mathf.Clamp(baseDamage + bonusDamage, 1, damageLimit);

        if (statsUI != null) statsUI.UpdateAllStats();
        Debug.Log($"Base Dmg: {baseDamage} | Bonus Dmg: {bonusDamage} | Final: {damage}");
    }

    // --- SPEED LOGIC ---
    public void UpdateSpeed(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseSpeed += amount;
        else bonusSpeed += (float)amount;

        // Recalculate and Clamp
        speed = Mathf.Clamp(baseSpeed + bonusSpeed, 5, speedLimit);

        if (statsUI != null) statsUI.UpdateAllStats();
        Debug.Log($"Base Spd: {baseSpeed} | Bonus Spd: {bonusSpeed} | Final: {speed}");
    }

    // --- HEALTH LOGIC ---
    public void UpdateMaxHealth(int amount)
    {
        maxHealth += amount;
        RefreshHealthUI();
    }

    public void UpdateHealth(int amount)
    {
        currentHealth += amount;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        RefreshHealthUI();
    }

    private void RefreshHealthUI()
    {
        if (healthText != null)
            healthText.text = "HP: " + currentHealth + "/" + maxHealth;
    }
}