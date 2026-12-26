using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MagicSkillButtonUI : MonoBehaviour
{
    public SkillCategory skillCategory = SkillCategory.FireMagic;
    public Button castButton;
    public Image cooldownOverlay;
    public TMP_Text cooldownText;

    private PlayerMagicController magicController;

    private void Awake()
    {
        if (castButton == null) castButton = GetComponent<Button>();
    }

    public void Bind(PlayerMagicController controller)
    {
        magicController = controller;
        if (castButton != null)
        {
            castButton.onClick.RemoveListener(HandleClick);
            castButton.onClick.AddListener(HandleClick);
        }
        RefreshVisibility();
    }

    private void OnEnable()
    {
        SkillManager.OnSkillRankChanged += HandleRankChanged;
    }

    private void OnDisable()
    {
        SkillManager.OnSkillRankChanged -= HandleRankChanged;
    }

    private void HandleRankChanged(SkillCategory changed, int newRank)
    {
        if (changed == skillCategory)
            RefreshVisibility();
    }

    public void RefreshVisibility()
    {
        bool unlocked = GetCurrentRank() > 0;
        if (gameObject.activeSelf != unlocked)
            gameObject.SetActive(unlocked);
    }

    public void UpdateCooldownVisual(float remaining, float total)
    {
        bool onCooldown = remaining > 0.01f;

        if (castButton != null)
            castButton.interactable = !onCooldown;

        if (cooldownOverlay != null)
        {
            cooldownOverlay.enabled = onCooldown;
            cooldownOverlay.fillAmount = (onCooldown && total > 0.01f) ? Mathf.Clamp01(remaining / total) : 0f;
        }

        if (cooldownText != null)
        {
            cooldownText.enabled = onCooldown;
            if (onCooldown)
                cooldownText.text = remaining >= 10f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0");
        }
    }

    private int GetCurrentRank()
    {
        if (StatsManager.instance == null) return 0;
        return skillCategory switch
        {
            SkillCategory.FireMagic => StatsManager.instance.fireMagicRank,
            SkillCategory.IceMagic => StatsManager.instance.iceMagicRank,
            SkillCategory.ThunderMagic => StatsManager.instance.thunderMagicRank,
            _ => 0
        };
    }

    private void HandleClick()
    {
        magicController?.CastSkill(skillCategory);
    }
}