using System;
using UnityEngine;
using TMPro;

public class StatsManager : MonoBehaviour
{
    public static StatsManager instance;
    public StatsUI statsUI;
    public TMP_Text healthText;

    public static event Action<int> OnMaxHealthChanged;
    public static event Action<int> OnHealthChanged;

    [Header("Combat Stats")]
    public int damage;
    public int baseDamage = 1;
    public int bonusDamage = 0;
    public int damageLimit = 999;

    public float weaponRange;
    public float knockbackForce;
    public float knockbackTime;
    public float stunTime;

    [Header("Movement Stats")]
    public float speed = 5f;
    public float baseSpeed = 5f;
    public float bonusSpeed = 0f;
    public float speedLimit = 10f;

    [Header("Health Stats")]
    public int maxHealth;
    public int currentHealth;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            damage = Mathf.Max(1, baseDamage + bonusDamage);
            speed = Mathf.Clamp(baseSpeed + bonusSpeed, 5f, speedLimit);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void UpdateDamage(int amount, bool isPermanent = true)
    {
        if (isPermanent) baseDamage += amount;
        else bonusDamage += amount;

        damage = Mathf.Max(1, baseDamage + bonusDamage);

        if (statsUI != null) statsUI.UpdateAllStats();
        Debug.Log($"Base Dmg: {baseDamage} | Bonus Dmg: {bonusDamage} | Final: {damage}");
    }

    public void UpdateSpeed(int amount, bool isPermanent = true)
    {
        UpdateSpeedFloat(amount, isPermanent);
    }

    public void UpdateSpeedFloat(float amount, bool isPermanent = true)
    {
        if (isPermanent) baseSpeed += amount;
        else bonusSpeed += amount;

        speed = Mathf.Clamp(baseSpeed + bonusSpeed, 5f, speedLimit);

        if (statsUI != null) statsUI.UpdateAllStats();
        Debug.Log($"Base Spd: {baseSpeed} | Bonus Spd: {bonusSpeed} | Final: {speed}");
    }

    public void UpdateWeaponRange(float amount)
    {
        weaponRange = Mathf.Max(0.5f, weaponRange + amount);
        if (statsUI != null) statsUI.UpdateAllStats();
    }

    public void UpdateKnockback(float forceDelta, float stunDelta = 0f)
    {
        knockbackForce = Mathf.Max(0f, knockbackForce + forceDelta);
        stunTime = Mathf.Max(0f, stunTime + stunDelta);
        if (statsUI != null) statsUI.UpdateAllStats();
    }

    public void UpdateMaxHealth(int amount)
    {
        maxHealth = Mathf.Max(1, maxHealth + amount);
        currentHealth = Mathf.Clamp(currentHealth + Mathf.Max(0, amount), 0, maxHealth);
        OnMaxHealthChanged?.Invoke(maxHealth);
        RefreshHealthUI();
        if (statsUI != null) statsUI.UpdateAllStats();
    }

    public void UpdateHealth(int amount)
    {
        currentHealth = Mathf.Clamp(currentHealth + amount, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth);
        RefreshHealthUI();
    }

    private void RefreshHealthUI()
    {
        if (healthText != null)
            healthText.text = "HP: " + currentHealth + "/" + maxHealth;
    }
}