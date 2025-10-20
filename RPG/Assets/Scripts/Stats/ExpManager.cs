using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using TMPro;

public class ExpManager : MonoBehaviour
{
    public int level;
    public int currentExp;
    public int expToNextLevel=10;
    public float expMultiplier=1.2f;
    public Slider expSlider;
    public TMP_Text currentLevelText;

    private void Start()
    {
        level = 1;
        currentExp = 0;
        UpdateExpUI();
    }

    private void Update()
    {
        if(Input.GetKeyDown(KeyCode.E))
        {
            GainExp(5);
            Debug.Log("Gained 5 EXP. Current EXP: " + currentExp + "/" + expToNextLevel + " | Level: " + level);
        }
    }

    private void OnEnable()
    {
        EnemyHealth.OnMonsterDead += GainExp;
    }

    private void OnDisable()
    {
        EnemyHealth.OnMonsterDead -= GainExp;
    }

    public void GainExp(int amount)
    {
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
    }

    public void UpdateExpUI()
    {
        expSlider.maxValue = expToNextLevel;
        expSlider.value = currentExp;
        currentLevelText.text = "Level: " + level.ToString();
    }
}
