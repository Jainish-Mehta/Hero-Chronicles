using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillSlot : MonoBehaviour
{
    public List<SkillSlot> prerequisiteSkillsSlots;

    public SkillSO skillSO;
    [Range(1, 3)] public int stage = 1;

    public int currentLevel;
    public bool isUnlocked;

    public Image skillIcon;
    public Button skillButton;
    public TMP_Text skillLevelText;

    public static event Action<SkillSlot> OnAbilityPointSpent;
    public static event Action<SkillSlot> OnSkillMaxed;

    private void OnValidate()
    {
        if (skillSO != null && skillIcon != null)
            UpdateUI();
    }

    private void Start()
    {
        if (skillSO != null && skillIcon != null)
            UpdateUI();
    }

    public void TryUpgradeSkill()
    {
        if (skillSO == null) return;

        if (isUnlocked && currentLevel < skillSO.maxLevel)
        {
            currentLevel++;
            OnAbilityPointSpent?.Invoke(this);

            if (currentLevel >= skillSO.maxLevel)
                OnSkillMaxed?.Invoke(this);

            UpdateUI();
        }
    }

    public bool CanUnlockSkill()
    {
        foreach (SkillSlot slot in prerequisiteSkillsSlots)
        {
            if (slot == null || slot.skillSO == null) continue;
            if (!slot.isUnlocked || slot.currentLevel < slot.skillSO.maxLevel)
                return false;
        }

        return true;
    }

    public void Unlock()
    {
        isUnlocked = true;
        UpdateUI();
    }

    public void UpdateUI()
    {
        if (skillSO == null) return;

        if (skillIcon != null)
            skillIcon.sprite = skillSO.skillIcon;

        if (isUnlocked)
        {
            if (skillButton != null) skillButton.interactable = true;
            if (skillLevelText != null) skillLevelText.text = $"{currentLevel}/{skillSO.maxLevel}";
            if (skillIcon != null) skillIcon.color = Color.white;
        }
        else
        {
            if (skillButton != null) skillButton.interactable = false;
            if (skillLevelText != null) skillLevelText.text = "Locked";
            if (skillIcon != null) skillIcon.color = Color.gray;
        }
    }
}