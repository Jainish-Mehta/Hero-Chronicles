using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ExpManager : MonoBehaviour
{
    public static ExpManager Instance { get; private set; }
    public static int CurrentPlayerLevel => Instance != null ? Mathf.Max(1, Instance.level) : 1;

    public int level = 1;
    public int currentExp;
    public int expToNextLevel = 10;
    public float expMultiplier = 1.05f;

    [Header("Level-Up Growth")]
    [Tooltip("Average base damage gained per level (0.6 = 40% lower than the original +1/lvl).")]
    public float damageGrowthPerLevel = 0.6f;
    public int healthGrowthPerLevel = 5;

    public Slider expSlider;
    public TMP_Text currentLevelText;

    public static event Action<int> OnLevelUp;

    private float damageGrowthCarry;

    private void Awake()
    {
        Instance = this;
        if (level < 1) level = 1;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        level = Mathf.Max(1, level);
        currentExp = 0;
        damageGrowthCarry = 0f;
        UpdateExpUI();
    }

    private void OnEnable()
    {
        EnemyHealth.OnMonsterDead += GainExp;
    }

    private void OnDisable()
    {
        EnemyHealth.OnMonsterDead -= GainExp;
    }

    public void GainExp(string source, int amount)
    {
        Debug.Log("Gain " + amount + " Exp from " + source);
        currentExp += amount;
        while (currentExp >= expToNextLevel)
        {
            LevelUp();
        }
        UpdateExpUI();
    }

    private void LevelUp()
    {
        level++;
        currentExp -= expToNextLevel;
        expToNextLevel = Mathf.RoundToInt(expToNextLevel * expMultiplier);

        if (StatsManager.instance != null)
        {
            damageGrowthCarry += damageGrowthPerLevel;
            int dmgGain = Mathf.FloorToInt(damageGrowthCarry + 0.0001f);
            if (dmgGain > 0)
            {
                damageGrowthCarry -= dmgGain;
                StatsManager.instance.UpdateDamage(dmgGain);
            }

            StatsManager.instance.UpdateMaxHealth(healthGrowthPerLevel);
        }

        OnLevelUp?.Invoke(1);
    }

    public void UpdateExpUI()
    {
        if (expSlider != null)
        {
            expSlider.maxValue = expToNextLevel;
            expSlider.value = currentExp;
        }

        if (currentLevelText != null)
            currentLevelText.text = "Level: " + level.ToString();
    }
}