using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ExpManager : MonoBehaviour
{
    public int level;
    public int currentExp;
    public int expToNextLevel = 10;
    public float expMultiplier = 1.05f;
    public Slider expSlider;
    public TMP_Text currentLevelText;

    public static event Action<int> OnLevelUp;

    private void Start()
    {
        level = 1;
        currentExp = 0;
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
            StatsManager.instance.UpdateDamage(1);
            StatsManager.instance.UpdateMaxHealth(5);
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
