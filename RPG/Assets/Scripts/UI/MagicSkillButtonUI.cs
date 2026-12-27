using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MagicSkillButtonUI : MonoBehaviour
{
    public SkillCategory skillCategory = SkillCategory.FireMagic;
    public Button castButton;
    public Image cooldownOverlay;
    public TMP_Text cooldownText;

    [Header("Locked Visuals (Matches Bow & Spear HUD)")]
    [Tooltip("Keep button visible & disabled with dimmed icon while locked (same as Bow/Spear).")]
    public bool keepVisibleWhenLocked = true;
    public Color lockedIconTint = new Color(0.50f, 0.54f, 0.62f, 0.85f);

    private PlayerMagicController magicController;
    private readonly List<Image> iconImages = new List<Image>();

    private void Awake()
    {
        if (castButton == null) castButton = GetComponent<Button>();
        CacheIconImages();
    }

    private void Start()
    {
        RefreshVisibility();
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
        RefreshVisibility();
    }

    private void OnDisable()
    {
        SkillManager.OnSkillRankChanged -= HandleRankChanged;
    }

    private void CacheIconImages()
    {
        iconImages.Clear();
        Image rootImg = castButton != null ? castButton.GetComponent<Image>() : GetComponent<Image>();

        foreach (Image img in GetComponentsInChildren<Image>(true))
        {
            if (img == null || img == cooldownOverlay) continue;
            if (img == rootImg) continue;
            string n = img.gameObject.name.ToLowerInvariant();
            if (n.Contains("cooldown") || n.Contains("frame") || n.Contains("border") || n.Contains("backing"))
                continue;
            iconImages.Add(img);
        }

        if (iconImages.Count == 0 && rootImg != null && rootImg != cooldownOverlay)
            iconImages.Add(rootImg);
    }

    private void HandleRankChanged(SkillCategory changed, int newRank)
    {
        if (changed == skillCategory)
            RefreshVisibility();
    }

    public bool IsUnlocked => GetCurrentRank() > 0;

    public void RefreshVisibility()
    {
        bool unlocked = IsUnlocked;

        if (!keepVisibleWhenLocked)
        {
            if (gameObject.activeSelf != unlocked)
                gameObject.SetActive(unlocked);
            return;
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (castButton != null)
        {
            ColorBlock cb = castButton.colors;
            cb.disabledColor = Color.white;
            castButton.colors = cb;
            if (!unlocked) castButton.interactable = false;
        }

        if (iconImages.Count == 0) CacheIconImages();
        Color targetTint = unlocked ? Color.white : lockedIconTint;
        for (int i = 0; i < iconImages.Count; i++)
        {
            if (iconImages[i] != null)
                iconImages[i].color = targetTint;
        }

        if (!unlocked)
        {
            if (cooldownOverlay != null)
            {
                cooldownOverlay.enabled = false;
                cooldownOverlay.fillAmount = 0f;
            }
            if (cooldownText != null)
                cooldownText.enabled = false;
        }
    }

    public void UpdateCooldownVisual(float remaining, float total)
    {
        if (!IsUnlocked)
        {
            if (castButton != null) castButton.interactable = false;
            if (cooldownOverlay != null) { cooldownOverlay.enabled = false; cooldownOverlay.fillAmount = 0f; }
            if (cooldownText != null) cooldownText.enabled = false;
            return;
        }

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
        if (!IsUnlocked) return;
        magicController?.CastSkill(skillCategory);
    }
}