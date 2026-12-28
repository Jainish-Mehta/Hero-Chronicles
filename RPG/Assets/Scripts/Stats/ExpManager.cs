using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ExpManager : MonoBehaviour
{
    public static ExpManager Instance { get; private set; }
    public static int CurrentPlayerLevel => Instance != null ? Mathf.Max(1, Instance.level) : 1;

    public int level = 1;
    public int currentExp;
    public int expToNextLevel = 12;
    public float expMultiplier = 1.25f;

    [Header("Harder Milestone Leveling Curve")]
    public bool useMilestoneCurve = true;
    public int midGameStartLevel = 6;
    public float midGameMultiplier = 2.0f;
    public int lateGameStartLevel = 11;
    public float lateGameMultiplier = 2.6f;
    public int endGameStartLevel = 21;
    public float endGameMultiplier = 3.2f;

    [Header("Level-Up Growth")]
    [Tooltip("Average base damage gained per level (0.6 = 40% lower than the original +1/lvl).")]
    public float damageGrowthPerLevel = 0.6f;
    public int healthGrowthPerLevel = 5;

    public Slider expSlider;
    public TMP_Text currentLevelText;

    public static event Action<int> OnLevelUp;

    private float damageGrowthCarry;
    private bool restoredFromSave;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnLevelUp = null;
    }

    private void Awake()
    {
        Instance = this;
        if (level < 1) level = 1;
        if (expMultiplier < 1.15f) expMultiplier = 1.25f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (!restoredFromSave)
        {
            level = Mathf.Max(1, level);
            currentExp = 0;
            damageGrowthCarry = 0f;
            if (useMilestoneCurve)
                expToNextLevel = ComputeExpRequiredForLevel(level);
        }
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

    public int ComputeExpRequiredForLevel(int currentLvl)
    {
        int lvl = Mathf.Max(1, currentLvl);
        float delta = lvl - 1;
        float baseReq = 12f + delta * 6f + delta * delta * 1.6f;

        float mult = 1f;
        if (lvl >= endGameStartLevel) mult = endGameMultiplier;
        else if (lvl >= lateGameStartLevel) mult = lateGameMultiplier;
        else if (lvl >= midGameStartLevel) mult = midGameMultiplier;

        int raw = Mathf.Max(12, Mathf.RoundToInt(baseReq * mult));
        return raw >= 50 ? Mathf.RoundToInt(raw / 5f) * 5 : raw;
    }

    public void ExportSaveData(GameSaveData data)
    {
        if (data == null) return;
        data.level = Mathf.Max(1, level);
        data.currentExp = Mathf.Max(0, currentExp);
        data.expToNextLevel = Mathf.Max(1, expToNextLevel);
        data.damageGrowthCarry = damageGrowthCarry;
    }

    public void ImportSaveData(GameSaveData data)
    {
        if (data == null) return;
        restoredFromSave = true;
        level = Mathf.Max(1, data.level);
        expToNextLevel = useMilestoneCurve
            ? ComputeExpRequiredForLevel(level)
            : Mathf.Max(1, data.expToNextLevel);
        currentExp = Mathf.Clamp(data.currentExp, 0, Mathf.Max(0, expToNextLevel - 1));
        damageGrowthCarry = Mathf.Max(0f, data.damageGrowthCarry);
        UpdateExpUI();
    }

    public void GainExp(string source, int amount)
    {
        if (amount <= 0) return;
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

        if (useMilestoneCurve)
            expToNextLevel = ComputeExpRequiredForLevel(level);
        else
            expToNextLevel = Mathf.Max(expToNextLevel + 3, Mathf.RoundToInt(expToNextLevel * expMultiplier));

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