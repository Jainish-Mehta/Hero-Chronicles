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

    [Header("Locked Visuals")]
    public Color lockedIconTint = new Color(0.36f, 0.38f, 0.44f, 0.72f);
    public Color lockedTextTint = new Color(0.66f, 0.68f, 0.74f, 0.85f);
    public Color unlockedTextTint = new Color(1f, 0.96f, 0.86f, 1f);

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

    public int GetUpgradeCost()
    {
        if (stage <= 1) return 1;
        if (stage == 2) return 3;
        return 6;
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

        if (skillButton != null)
        {
            // Keep all skill slots clickable so players can inspect details, cost & prerequisites even when locked
            ColorBlock cb = skillButton.colors;
            cb.disabledColor = Color.white;
            skillButton.colors = cb;
            skillButton.interactable = true;
        }

        if (skillLevelText != null)
        {
            skillLevelText.text = $"{currentLevel}/{skillSO.maxLevel}";
            skillLevelText.color = isUnlocked ? unlockedTextTint : lockedTextTint;
        }

        if (skillIcon != null)
            skillIcon.color = isUnlocked ? Color.white : lockedIconTint;
    }
}