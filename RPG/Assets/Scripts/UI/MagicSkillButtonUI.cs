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

    [Header("Locked & Energy-Low Visuals")]
    [Tooltip("Keep button visible & disabled with dimmed icon while locked (same as Bow/Spear).")]
    public bool keepVisibleWhenLocked = true;
    public Color lockedIconTint = new Color(0.50f, 0.54f, 0.62f, 0.85f);
    public Color lowEnergyIconTint = new Color(0.62f, 0.72f, 0.84f, 0.92f);
    public Color cooldownOverlayColor = new Color(0f, 0f, 0f, 0.72f);
    public Color lowEnergyOverlayColor = new Color(0.06f, 0.16f, 0.30f, 0.72f);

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

        SetIconsTint(unlocked ? Color.white : lockedIconTint);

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

    private void SetIconsTint(Color tint)
    {
        if (iconImages.Count == 0) CacheIconImages();
        for (int i = 0; i < iconImages.Count; i++)
        {
            if (iconImages[i] != null)
                iconImages[i].color = tint;
        }
    }

    public void UpdateCooldownVisual(float remaining, float total)
    {
        UpdateButtonState(remaining, total, 100f, 0f);
    }

    public void UpdateButtonState(float remainingCd, float totalCd, float currentEnergy, float energyCost)
    {
        if (!IsUnlocked)
        {
            if (castButton != null) castButton.interactable = false;
            if (cooldownOverlay != null) { cooldownOverlay.enabled = false; cooldownOverlay.fillAmount = 0f; }
            if (cooldownText != null) cooldownText.enabled = false;
            return;
        }

        bool onCooldown = remainingCd > 0.01f;
        bool enoughEnergy = energyCost <= 0.01f || currentEnergy + 0.01f >= energyCost;

        if (castButton != null)
            castButton.interactable = !onCooldown && enoughEnergy;

        if (onCooldown)
        {
            SetIconsTint(Color.white);
            if (cooldownOverlay != null)
            {
                cooldownOverlay.color = cooldownOverlayColor;
                cooldownOverlay.enabled = true;
                cooldownOverlay.fillAmount = totalCd > 0.01f ? Mathf.Clamp01(remainingCd / totalCd) : 0f;
            }
            if (cooldownText != null)
            {
                cooldownText.color = Color.white;
                cooldownText.enabled = true;
                cooldownText.text = remainingCd >= 10f ? Mathf.CeilToInt(remainingCd).ToString() : remainingCd.ToString("0.0");
            }
            return;
        }

        if (!enoughEnergy)
        {
            SetIconsTint(lowEnergyIconTint);
            float missingFrac = Mathf.Clamp01(1f - (currentEnergy / energyCost));
            if (cooldownOverlay != null)
            {
                cooldownOverlay.color = lowEnergyOverlayColor;
                cooldownOverlay.enabled = true;
                cooldownOverlay.fillAmount = missingFrac;
            }
            if (cooldownText != null)
            {
                cooldownText.color = new Color(0.56f, 0.88f, 1.00f, 1f);
                cooldownText.enabled = true;
                cooldownText.text = $"{Mathf.CeilToInt(energyCost)}E";
            }
            return;
        }

        SetIconsTint(Color.white);
        if (cooldownOverlay != null)
        {
            cooldownOverlay.enabled = false;
            cooldownOverlay.fillAmount = 0f;
        }
        if (cooldownText != null)
            cooldownText.enabled = false;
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
        if (magicController != null)
            magicController.CastSkill(skillCategory);
    }
}