using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SkillTreeManager : MonoBehaviour
{
    public static SkillTreeManager Instance { get; private set; }

    public SkillSlot[] skillSlots;
    public TMP_Text pointsText;
    public int availablePoints;

    // Runtime Skill Detail & SP Confirmation Modal (matches existing medieval dark-slate + gold style)
    private GameObject confirmModalRoot;
    private Image modalSkillIcon;
    private TMP_Text modalTitleText;
    private TMP_Text modalMetaText;
    private TMP_Text modalCostText;
    private TMP_Text modalDetailsText;
    private Button modalConfirmButton;
    private TMP_Text modalConfirmLabel;
    private Button modalCancelButton;
    private SkillSlot pendingSlot;
    private CanvasGroup parentPanelCanvasGroup;

    public bool IsConfirmModalOpen => confirmModalRoot != null && confirmModalRoot.activeSelf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        parentPanelCanvasGroup = GetComponentInParent<CanvasGroup>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        SkillSlot.OnAbilityPointSpent += HandleAbilityPointsSpent;
        SkillSlot.OnSkillMaxed += HandleSkillMaxed;
        ExpManager.OnLevelUp += UpdateAbilityPoints;
    }

    private void OnDisable()
    {
        SkillSlot.OnAbilityPointSpent -= HandleAbilityPointsSpent;
        SkillSlot.OnSkillMaxed -= HandleSkillMaxed;
        ExpManager.OnLevelUp -= UpdateAbilityPoints;
        HideConfirmModal();
    }

    private void Start()
    {
        if (skillSlots != null)
        {
            foreach (SkillSlot slot in skillSlots)
            {
                if (slot != null && slot.skillButton != null)
                {
                    SkillSlot captured = slot;
                    captured.skillButton.onClick.AddListener(() => OpenSkillDetailModal(captured));
                }
            }
        }
        UpdateAbilityPoints(0);
    }

    private void Update()
    {
        if (!IsConfirmModalOpen) return;

        // Auto-close if Skills Panel itself was hidden
        if (parentPanelCanvasGroup != null && parentPanelCanvasGroup.alpha < 0.1f)
        {
            HideConfirmModal();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            HideConfirmModal();
    }

    public void OpenSkillDetailModal(SkillSlot skillSlot)
    {
        if (skillSlot == null || skillSlot.skillSO == null) return;

        pendingSlot = skillSlot;
        EnsureConfirmModal();
        if (confirmModalRoot == null) return;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshConfirmModalContent();
        confirmModalRoot.transform.SetAsLastSibling();
        confirmModalRoot.SetActive(true);
    }

    public void HideConfirmModal()
    {
        pendingSlot = null;
        if (confirmModalRoot != null)
            confirmModalRoot.SetActive(false);
    }

    public void ConfirmPendingUpgrade()
    {
        if (pendingSlot == null || pendingSlot.skillSO == null)
        {
            HideConfirmModal();
            return;
        }

        SkillSlot target = pendingSlot;
        if (!target.isUnlocked)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("SKILL LOCKED", BuildMissingPrerequisitesText(target));
            return;
        }

        if (target.currentLevel >= target.skillSO.maxLevel)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            return;
        }

        int cost = target.GetUpgradeCost();
        if (availablePoints < cost)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("NOT ENOUGH SP", $"Stage {target.stage} requires {cost} SP (you have {availablePoints} SP).");
            return;
        }

        target.TryUpgradeSkill();
        if (SFXManager.Instance != null) SFXManager.Instance.PlaySkillConfirm();
        HideConfirmModal();
    }

    private void RefreshConfirmModalContent()
    {
        if (pendingSlot == null || pendingSlot.skillSO == null) return;

        SkillSO so = pendingSlot.skillSO;
        int stage = Mathf.Clamp(pendingSlot.stage, 1, 3);
        int curLv = pendingSlot.currentLevel;
        int maxLv = Mathf.Max(1, so.maxLevel);
        int cost = pendingSlot.GetUpgradeCost();
        bool unlocked = pendingSlot.isUnlocked;
        bool maxed = curLv >= maxLv;
        bool canAfford = availablePoints >= cost;

        if (modalSkillIcon != null)
        {
            modalSkillIcon.sprite = so.skillIcon;
            modalSkillIcon.color = unlocked ? Color.white : pendingSlot.lockedIconTint;
            modalSkillIcon.preserveAspect = true;
            modalSkillIcon.gameObject.SetActive(so.skillIcon != null);
        }

        if (modalTitleText != null)
            modalTitleText.text = string.IsNullOrWhiteSpace(so.skillName) ? so.name : so.skillName.ToUpperInvariant();

        if (modalMetaText != null)
        {
            string statusTag = !unlocked
                ? "<color=#FF7A7A>LOCKED</color>"
                : (maxed ? "<color=#FFD966>MAXED</color>" : "<color=#6EFF9A>UNLOCKED</color>");
            modalMetaText.text = $"STAGE {stage}   |   RANK {curLv}/{maxLv}   |   {statusTag}";
        }

        if (modalCostText != null)
        {
            if (maxed)
            {
                modalCostText.text = "MAXIMUM RANK REACHED";
                modalCostText.color = new Color(1.00f, 0.88f, 0.36f, 1f);
            }
            else if (!unlocked)
            {
                modalCostText.text = $"COST ONCE UNLOCKED: {cost} SP   |   YOU HAVE: {availablePoints} SP";
                modalCostText.color = new Color(1.00f, 0.62f, 0.56f, 1f);
            }
            else if (canAfford)
            {
                modalCostText.text = $"UPGRADE COST: {cost} SP   |   AVAILABLE: {availablePoints} SP";
                modalCostText.color = new Color(0.48f, 0.96f, 0.62f, 1f);
            }
            else
            {
                modalCostText.text = $"NOT ENOUGH SP: NEEDS {cost} SP   (YOU HAVE {availablePoints} SP)";
                modalCostText.color = new Color(1.00f, 0.48f, 0.46f, 1f);
            }
        }

        if (modalDetailsText != null)
            modalDetailsText.text = BuildSkillChangeBreakdown(pendingSlot);

        if (modalConfirmButton != null)
        {
            bool canUpgradeNow = unlocked && !maxed && canAfford;
            // Keep clickable so clicking LOCKED / NEED SP / MAXED plays UI Deny SFX + Toast feedback
            modalConfirmButton.interactable = true;

            if (modalConfirmButton.targetGraphic is Image cImg)
            {
                if (cImg.sprite != null)
                {
                    cImg.color = canUpgradeNow
                        ? new Color(0.62f, 0.96f, 0.68f, 1f)
                        : new Color(0.62f, 0.64f, 0.68f, 0.85f);
                }
                else
                {
                    cImg.color = canUpgradeNow
                        ? new Color(0.28f, 0.62f, 0.36f, 1f)
                        : new Color(0.26f, 0.28f, 0.34f, 0.85f);
                }
            }

            if (modalConfirmLabel != null)
            {
                if (maxed) modalConfirmLabel.text = "MAXED";
                else if (!unlocked) modalConfirmLabel.text = "LOCKED";
                else if (!canAfford) modalConfirmLabel.text = $"NEED {cost} SP";
                else modalConfirmLabel.text = $"UPGRADE (-{cost} SP)";
            }
        }
    }

    private string BuildSkillChangeBreakdown(SkillSlot slot)
    {
        SkillSO so = slot.skillSO;
        int stage = Mathf.Clamp(slot.stage, 1, 3);
        int curLv = slot.currentLevel;
        int maxLv = Mathf.Max(1, so.maxLevel);
        bool maxed = curLv >= maxLv;

        StringBuilder sb = new StringBuilder();

        if (!slot.isUnlocked)
        {
            sb.AppendLine($"<color=#FF7A7A>{BuildMissingPrerequisitesText(slot)}</color>");
            sb.AppendLine();
        }

        switch (so.category)
        {
            case SkillCategory.MaxHealth:
            {
                int hpPer = stage == 1 ? 6 : (stage == 2 ? 11 : 15);
                float regPer = stage == 1 ? 0.12f : (stage == 2 ? 0.18f : 0.24f);
                sb.AppendLine($"<color=#FFD966>Per Rank:</color> +{hpPer} Max Health, +{regPer:0.##}/s Health Regen");
                sb.AppendLine($"<color=#B8C6D8>Current Node:</color> +{curLv * hpPer} Max Health, +{curLv * regPer:0.##}/s Regen");
                if (!maxed)
                    sb.Append($"<color=#6EFF9A>After Upgrade:</color> +{(curLv + 1) * hpPer} Max Health, +{(curLv + 1) * regPer:0.##}/s Regen");
                break;
            }
            case SkillCategory.BrokenHeart:
            {
                float ccPer = stage == 1 ? 2.0f : (stage == 2 ? 4.0f : 6.0f);
                float cdPer = stage == 1 ? 5f : (stage == 2 ? 10f : 15f);
                sb.AppendLine($"<color=#FFD966>Per Rank:</color> +{ccPer:0.#}% Crit Chance, +{cdPer:0.#}% Crit Damage");
                sb.AppendLine($"<color=#B8C6D8>Current Node:</color> +{curLv * ccPer:0.#}% Crit, +{curLv * cdPer:0.#}% Crit Dmg");
                if (!maxed)
                    sb.Append($"<color=#6EFF9A>After Upgrade:</color> +{(curLv + 1) * ccPer:0.#}% Crit, +{(curLv + 1) * cdPer:0.#}% Crit Dmg");
                break;
            }
            case SkillCategory.FireMagic:
            {
                int curTotalRank = ComputeTotalSpellRank(SkillCategory.FireMagic, stage, curLv, 5);
                int nextRank = Mathf.Min(15, curTotalRank + 1);
                sb.AppendLine("<color=#FF7838>Active Spell [Q]  |  Cost: 35 Combat Energy</color>");
                if (curTotalRank > 0)
                {
                    SkillManager.GetFireStats(curTotalRank, out int d0, out float cd0, out float a0);
                    sb.AppendLine($"<color=#B8C6D8>Current (Lv.{curTotalRank}):</color> {d0} AOE DMG  |  {a0:0.0}u AOE  |  {cd0:0.#}s CD");
                }
                else
                {
                    sb.AppendLine("<color=#B8C6D8>Current:</color> Not yet unlocked");
                }
                if (!maxed)
                {
                    SkillManager.GetFireStats(nextRank, out int d1, out float cd1, out float a1);
                    sb.Append($"<color=#6EFF9A>Next (Lv.{nextRank}):</color> {d1} AOE DMG  |  {a1:0.0}u AOE  |  {cd1:0.#}s CD");
                }
                break;
            }
            case SkillCategory.IceMagic:
            {
                int curTotalRank = ComputeTotalSpellRank(SkillCategory.IceMagic, stage, curLv, 5);
                int nextRank = Mathf.Min(15, curTotalRank + 1);
                sb.AppendLine("<color=#7CE8FF>Active Spell [E]  |  Cost: 40 Combat Energy</color>");
                if (curTotalRank > 0)
                {
                    SkillManager.GetIceStats(curTotalRank, out int d0, out float f0, out int c0, out float cd0, out float a0);
                    sb.AppendLine($"<color=#B8C6D8>Current (Lv.{curTotalRank}):</color> {d0}+{c0}x3 DMG  |  {f0:0.##}s Freeze  |  {cd0:0.#}s CD");
                }
                else
                {
                    sb.AppendLine("<color=#B8C6D8>Current:</color> Not yet unlocked");
                }
                if (!maxed)
                {
                    SkillManager.GetIceStats(nextRank, out int d1, out float f1, out int c1, out float cd1, out float a1);
                    sb.Append($"<color=#6EFF9A>Next (Lv.{nextRank}):</color> {d1}+{c1}x3 DMG  |  {f1:0.##}s Freeze  |  {cd1:0.#}s CD");
                }
                break;
            }
            case SkillCategory.ThunderMagic:
            {
                int curTotalRank = ComputeTotalSpellRank(SkillCategory.ThunderMagic, stage, curLv, 5);
                int nextRank = Mathf.Min(15, curTotalRank + 1);
                sb.AppendLine("<color=#FFD966>Active Spell [R]  |  Cost: 45 Combat Energy</color>");
                if (curTotalRank > 0)
                {
                    SkillManager.GetThunderStats(curTotalRank, out int d0, out float s0, out float cd0, out float a0);
                    sb.AppendLine($"<color=#B8C6D8>Current (Lv.{curTotalRank}):</color> {d0} AOE DMG  |  {s0:0.##}s Stun  |  {cd0:0.#}s CD");
                }
                else
                {
                    sb.AppendLine("<color=#B8C6D8>Current:</color> Not yet unlocked");
                }
                if (!maxed)
                {
                    SkillManager.GetThunderStats(nextRank, out int d1, out float s1, out float cd1, out float a1);
                    sb.Append($"<color=#6EFF9A>Next (Lv.{nextRank}):</color> {d1} AOE DMG  |  {s1:0.##}s Stun  |  {cd1:0.#}s CD");
                }
                break;
            }
            case SkillCategory.Poison:
            {
                int curTotalRank = ComputeTotalSpellRank(SkillCategory.Poison, stage, curLv, 2);
                int nextRank = Mathf.Min(6, curTotalRank + 1);
                sb.AppendLine("<color=#CC78FF>Passive On-Hit Poison & Lifesteal  |  0 Energy</color>");
                if (curTotalRank > 0)
                {
                    SkillManager.GetPoisonStats(curTotalRank, out int dps0, out float dur0, out float ls0, out float icd0);
                    sb.AppendLine($"<color=#B8C6D8>Current (Lv.{curTotalRank}):</color> {dps0} DPS x {dur0:0}s  |  {Mathf.RoundToInt(ls0 * 100f)}% Lifesteal  |  {icd0:0}s ICD");
                }
                else
                {
                    sb.AppendLine("<color=#B8C6D8>Current:</color> Not yet unlocked");
                }
                if (!maxed)
                {
                    SkillManager.GetPoisonStats(nextRank, out int dps1, out float dur1, out float ls1, out float icd1);
                    sb.Append($"<color=#6EFF9A>Next (Lv.{nextRank}):</color> {dps1} DPS x {dur1:0}s  |  {Mathf.RoundToInt(ls1 * 100f)}% Lifesteal  |  {icd1:0}s ICD");
                }
                break;
            }
            case SkillCategory.UnlockBow:
                sb.AppendLine("<color=#FFD966>Weapon Style Unlock [2]</color>");
                sb.Append("Unlocks Bow combat for ranged arrow attacks (+10 Combat Energy per hit).");
                break;
            case SkillCategory.UnlockSpear:
                sb.AppendLine("<color=#FFD966>Weapon Style Unlock [3]</color>");
                sb.Append("Unlocks Spear combat for extended-reach melee thrusts (+14 Combat Energy per hit).");
                break;
        }

        if (slot.isUnlocked && !maxed)
        {
            sb.AppendLine();
            sb.AppendLine();
            sb.Append($"<color=#FFE699>Spend {slot.GetUpgradeCost()} Skill Point(s) to upgrade this skill?</color>");
        }

        return sb.ToString();
    }

    private int ComputeTotalSpellRank(SkillCategory cat, int stage, int slotCurLv, int ranksPerStage)
    {
        if (StatsManager.instance != null)
        {
            switch (cat)
            {
                case SkillCategory.FireMagic: return StatsManager.instance.fireMagicRank;
                case SkillCategory.IceMagic: return StatsManager.instance.iceMagicRank;
                case SkillCategory.ThunderMagic: return StatsManager.instance.thunderMagicRank;
                case SkillCategory.Poison: return StatsManager.instance.poisonSkillRank;
            }
        }
        return Mathf.Max(0, (stage - 1) * ranksPerStage + slotCurLv);
    }

    private static string BuildMissingPrerequisitesText(SkillSlot slot)
    {
        if (slot == null || slot.prerequisiteSkillsSlots == null || slot.prerequisiteSkillsSlots.Count == 0)
            return "Locked: Meet previous tier requirement first.";

        StringBuilder sb = new StringBuilder("Requires maxing: ");
        int added = 0;
        for (int i = 0; i < slot.prerequisiteSkillsSlots.Count; i++)
        {
            SkillSlot pre = slot.prerequisiteSkillsSlots[i];
            if (pre == null || pre.skillSO == null) continue;
            if (added > 0) sb.Append(", ");
            sb.Append($"{pre.skillSO.skillName} Stage {pre.stage} ({pre.currentLevel}/{pre.skillSO.maxLevel})");
            added++;
        }
        return added > 0 ? sb.ToString() : "Locked: Max the previous stage first.";
    }

    private void EnsureConfirmModal()
    {
        if (confirmModalRoot != null) return;

        Transform host = transform;
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null) host = parentCanvas.transform;

        TMP_FontAsset titleFont = pointsText != null && pointsText.font != null
            ? pointsText.font
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/Bangers SDF");
        TMP_FontAsset bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (bodyFont == null) bodyFont = titleFont;
        Material outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        // Clone live riveted iron/steel sprites directly from the Skills Panel & SettingsPanelUI (zero hardcoded asset paths!)
        Image innerPanelFrameSrc = FindInnerPanelFrameImage();
        Image slotFrameSrc       = FindSlotFrameImage();
        Image buttonBarSrc       = FindButtonBarImage();

        confirmModalRoot = new GameObject("SkillConfirmModal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        confirmModalRoot.transform.SetParent(host, false);
        confirmModalRoot.layer = host.gameObject.layer;

        RectTransform rootRt = confirmModalRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;
        rootRt.localScale = Vector3.one;

        Image dimBg = confirmModalRoot.GetComponent<Image>();
        dimBg.color = new Color(0.03f, 0.04f, 0.07f, 0.78f);
        Button dimBtn = confirmModalRoot.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(HideConfirmModal);

        // Card Dialog Root (sized with clean padding for the riveted iron inner-panel border)
        GameObject card = new GameObject("SkillDetailCard", typeof(RectTransform));
        card.transform.SetParent(confirmModalRoot.transform, false);
        card.layer = confirmModalRoot.layer;

        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = Vector2.zero;
        cardRt.sizeDelta = new Vector2(720f, 476f);
        cardRt.localScale = Vector3.one;

        // Layer 0: Solid dark slate core backing (prevents background bleed if frame sprite is hollow)
        GameObject backFill = CreateModalChild(card.transform, "CardBackFill");
        RectTransform bfRt = backFill.GetComponent<RectTransform>();
        bfRt.anchorMin = Vector2.zero;
        bfRt.anchorMax = Vector2.one;
        bfRt.offsetMin = new Vector2(10f, 10f);
        bfRt.offsetMax = new Vector2(-10f, -10f);
        Image bfImg = backFill.AddComponent<Image>();
        bfImg.color = new Color(0.11f, 0.135f, 0.185f, 0.98f);
        bfImg.raycastTarget = true;

        // Layer 1: Cloned riveted steel border matching the inner COMBAT / MAGIC panel frame
        GameObject frameGo = CreateModalChild(card.transform, "CardRivetedFrame");
        RectTransform frRt = frameGo.GetComponent<RectTransform>();
        frRt.anchorMin = Vector2.zero;
        frRt.anchorMax = Vector2.one;
        frRt.offsetMin = Vector2.zero;
        frRt.offsetMax = Vector2.zero;
        Image frameImg = frameGo.AddComponent<Image>();
        frameImg.raycastTarget = true;
        if (innerPanelFrameSrc != null && innerPanelFrameSrc.sprite != null)
        {
            ApplyClonedImageStyle(frameImg, innerPanelFrameSrc, Color.white);
        }
        else
        {
            frameImg.color = new Color(0.16f, 0.19f, 0.25f, 0.98f);
            Outline fallbackOut = frameGo.AddComponent<Outline>();
            fallbackOut.effectColor = new Color(0.42f, 0.48f, 0.56f, 0.95f);
            fallbackOut.effectDistance = new Vector2(4f, -4f);
        }

        // Layer 2: Header Bar (padded 28px inside the riveted border)
        GameObject hdr = CreateModalChild(card.transform, "Header");
        RectTransform hdrRt = hdr.GetComponent<RectTransform>();
        hdrRt.anchorMin = new Vector2(0f, 1f);
        hdrRt.anchorMax = new Vector2(1f, 1f);
        hdrRt.pivot = new Vector2(0.5f, 1f);
        hdrRt.offsetMin = new Vector2(28f, -118f);
        hdrRt.offsetMax = new Vector2(-28f, -28f);
        Image hdrBg = hdr.AddComponent<Image>();
        hdrBg.color = new Color(0.15f, 0.19f, 0.26f, 0.92f);
        hdrBg.raycastTarget = false;

        // Skill Icon Frame (clones the riveted SkillSlot iron frame!)
        GameObject icBox = CreateModalChild(hdr.transform, "IconFrame");
        RectTransform icBoxRt = icBox.GetComponent<RectTransform>();
        icBoxRt.anchorMin = new Vector2(0f, 0.5f);
        icBoxRt.anchorMax = new Vector2(0f, 0.5f);
        icBoxRt.pivot = new Vector2(0f, 0.5f);
        icBoxRt.anchoredPosition = new Vector2(12f, 0f);
        icBoxRt.sizeDelta = new Vector2(72f, 72f);
        Image icFrameBg = icBox.AddComponent<Image>();
        icFrameBg.raycastTarget = false;
        if (slotFrameSrc != null && slotFrameSrc.sprite != null)
        {
            ApplyClonedImageStyle(icFrameBg, slotFrameSrc, Color.white);
        }
        else
        {
            icFrameBg.color = new Color(0.08f, 0.10f, 0.15f, 1f);
            Outline icOut = icBox.AddComponent<Outline>();
            icOut.effectColor = new Color(0.46f, 0.52f, 0.60f, 0.9f);
            icOut.effectDistance = new Vector2(2f, -2f);
        }

        GameObject icGo = CreateModalChild(icBox.transform, "SkillIcon");
        RectTransform icRt = icGo.GetComponent<RectTransform>();
        icRt.anchorMin = Vector2.zero;
        icRt.anchorMax = Vector2.one;
        icRt.offsetMin = new Vector2(9f, 9f);
        icRt.offsetMax = new Vector2(-9f, -9f);
        modalSkillIcon = icGo.AddComponent<Image>();
        modalSkillIcon.preserveAspect = true;
        modalSkillIcon.raycastTarget = false;

        modalTitleText = CreateModalText(hdr.transform, "Title", "", 32f, new Color(1.00f, 0.90f, 0.44f, 1f), TextAlignmentOptions.MidlineLeft, titleFont);
        RectTransform tRt = modalTitleText.rectTransform;
        tRt.anchorMin = new Vector2(0f, 0.5f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.offsetMin = new Vector2(98f, 0f);
        tRt.offsetMax = new Vector2(-16f, -6f);

        modalMetaText = CreateModalText(hdr.transform, "Meta", "", 18f, new Color(0.84f, 0.90f, 0.96f, 1f), TextAlignmentOptions.MidlineLeft, bodyFont);
        modalMetaText.fontStyle = FontStyles.Bold;
        RectTransform mRt = modalMetaText.rectTransform;
        mRt.anchorMin = new Vector2(0f, 0f);
        mRt.anchorMax = new Vector2(1f, 0.5f);
        mRt.offsetMin = new Vector2(98f, 8f);
        mRt.offsetMax = new Vector2(-16f, 0f);

        // Layer 3: SP Cost Strip
        GameObject costBar = CreateModalChild(card.transform, "CostBar");
        RectTransform cbRt = costBar.GetComponent<RectTransform>();
        cbRt.anchorMin = new Vector2(0f, 1f);
        cbRt.anchorMax = new Vector2(1f, 1f);
        cbRt.pivot = new Vector2(0.5f, 1f);
        cbRt.offsetMin = new Vector2(28f, -168f);
        cbRt.offsetMax = new Vector2(-28f, -126f);
        Image cbBg = costBar.AddComponent<Image>();
        cbBg.color = new Color(0.08f, 0.10f, 0.15f, 0.92f);
        cbBg.raycastTarget = false;

        modalCostText = CreateModalText(costBar.transform, "CostText", "", 19f, Color.white, TextAlignmentOptions.Center, bodyFont);
        modalCostText.fontStyle = FontStyles.Bold;
        modalCostText.enableAutoSizing = true;
        modalCostText.fontSizeMin = 14f;
        modalCostText.fontSizeMax = 19f;
        RectTransform ctRt = modalCostText.rectTransform;
        ctRt.anchorMin = Vector2.zero;
        ctRt.anchorMax = Vector2.one;
        ctRt.offsetMin = new Vector2(12f, 2f);
        ctRt.offsetMax = new Vector2(-12f, -2f);

        // Layer 4: Details Box (Current -> Next changes)
        GameObject detBox = CreateModalChild(card.transform, "DetailsBox");
        RectTransform dbRt = detBox.GetComponent<RectTransform>();
        dbRt.anchorMin = Vector2.zero;
        dbRt.anchorMax = Vector2.one;
        dbRt.offsetMin = new Vector2(28f, 102f);
        dbRt.offsetMax = new Vector2(-28f, -178f);
        Image dbBg = detBox.AddComponent<Image>();
        dbBg.color = new Color(0.075f, 0.095f, 0.14f, 0.90f);
        dbBg.raycastTarget = false;

        modalDetailsText = CreateModalText(detBox.transform, "DetailsText", "", 19f, new Color(0.94f, 0.96f, 0.98f, 1f), TextAlignmentOptions.TopLeft, bodyFont);
        modalDetailsText.textWrappingMode = TextWrappingModes.Normal;
        modalDetailsText.enableAutoSizing = true;
        modalDetailsText.fontSizeMin = 14f;
        modalDetailsText.fontSizeMax = 19f;
        modalDetailsText.lineSpacing = 6f;
        RectTransform dtRt = modalDetailsText.rectTransform;
        dtRt.anchorMin = Vector2.zero;
        dtRt.anchorMax = Vector2.one;
        dtRt.offsetMin = new Vector2(18f, 12f);
        dtRt.offsetMax = new Vector2(-18f, -12f);

        // Layer 5: Cancel & Confirm Buttons (authentic 9-sliced medieval riveted border matching Confirm Sale & Death Screen!)
        modalCancelButton = BuildModalButton(card.transform, "CancelSkillUpgradeBtn", "CANCEL",
            new Vector2(-154f, 28f), new Vector2(256f, 62f),
            buttonBarSrc, Color.white, new Color(0.28f, 0.32f, 0.40f, 1f), titleFont, outlineMat, out _);
        modalCancelButton.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); HideConfirmModal(); });

        modalConfirmButton = BuildModalButton(card.transform, "ConfirmSkillUpgradeBtn", "UPGRADE",
            new Vector2(154f, 28f), new Vector2(256f, 62f),
            buttonBarSrc, new Color(0.64f, 0.94f, 0.66f, 1f), new Color(0.28f, 0.62f, 0.36f, 1f), titleFont, outlineMat, out modalConfirmLabel);
        modalConfirmButton.onClick.AddListener(ConfirmPendingUpgrade);

        confirmModalRoot.SetActive(false);
    }

    private Image FindInnerPanelFrameImage()
    {
        Transform canvasRoot = null;
        Canvas c = GetComponentInParent<Canvas>();
        if (c != null) canvasRoot = c.transform;

        if (skillSlots != null)
        {
            for (int i = 0; i < skillSlots.Length; i++)
            {
                SkillSlot s = skillSlots[i];
                if (s == null || s.skillSO == null) continue;
                if (s.skillSO.category == SkillCategory.UnlockBow || s.skillSO.category == SkillCategory.UnlockSpear)
                    continue;

                Transform cur = s.transform.parent;
                Image fallback = null;
                int depth = 0;
                while (cur != null && cur != canvasRoot && depth < 6)
                {
                    Image cand = FindFrameImageOnNode(cur);
                    if (cand != null)
                    {
                        Rect r = cand.rectTransform.rect;
                        if (r.width >= 180f && r.height >= 180f)
                        {
                            // Confirm this is an INNER container (has a wider outer frame ancestor like the wooden Skills Panel)
                            if (HasWiderAncestorImage(cur.parent, canvasRoot, r.width + 40f))
                                return cand;

                            if (fallback == null) fallback = cand;
                        }
                    }
                    cur = cur.parent;
                    depth++;
                }

                if (fallback != null) return fallback;
            }
        }

        // Secondary fallback: scan children for Combat / Magic / Inner panel sprite
        Image[] all = GetComponentsInChildren<Image>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Image img = all[i];
            if (img == null || img.sprite == null || img.GetComponent<Button>() != null || img.GetComponent<SkillSlot>() != null) continue;
            string n = img.gameObject.name;
            if (n.IndexOf("Combat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Magic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Inner", StringComparison.OrdinalIgnoreCase) >= 0)
                return img;
        }
        return null;
    }

    private static Image FindFrameImageOnNode(Transform node)
    {
        if (node == null) return null;
        Image selfImg = node.GetComponent<Image>();
        if (selfImg != null && selfImg.sprite != null && node.GetComponent<Button>() == null && node.GetComponent<SkillSlot>() == null)
            return selfImg;

        for (int i = 0; i < node.childCount; i++)
        {
            Transform ch = node.GetChild(i);
            if (ch == null || ch.GetComponent<Button>() != null || ch.GetComponent<SkillSlot>() != null) continue;
            Image chImg = ch.GetComponent<Image>();
            if (chImg == null || chImg.sprite == null) continue;
            string n = ch.name;
            if (n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("BG", StringComparison.OrdinalIgnoreCase) >= 0)
                return chImg;
        }
        return null;
    }

    private static bool HasWiderAncestorImage(Transform start, Transform stopAt, float minWidth)
    {
        Transform p = start;
        int guard = 0;
        while (p != null && p != stopAt && guard < 8)
        {
            Image pImg = p.GetComponent<Image>();
            if (pImg != null && pImg.sprite != null && pImg.rectTransform.rect.width >= minWidth)
                return true;
            p = p.parent;
            guard++;
        }
        return false;
    }

    private Image FindSlotFrameImage()
    {
        if (skillSlots == null) return null;
        for (int i = 0; i < skillSlots.Length; i++)
        {
            SkillSlot s = skillSlots[i];
            if (s == null) continue;
            if (s.skillButton != null && s.skillButton.targetGraphic is Image bImg && bImg.sprite != null)
                return bImg;
            Image selfImg = s.GetComponent<Image>();
            if (selfImg != null && selfImg.sprite != null)
                return selfImg;
        }
        return null;
    }

    private Image FindButtonBarImage()
    {
        // Primary: clone authentic 9-sliced riveted medieval button bar from SettingsPanelUI (matches Confirm Sale & Death Screen!)
        SettingsPanelUI sp = FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (sp != null)
        {
            if (sp.resumeButton != null && sp.resumeButton.targetGraphic is Image rImg && rImg.sprite != null)
                return rImg;
            if (sp.masterMuteButton != null && sp.masterMuteButton.targetGraphic is Image mImg && mImg.sprite != null)
                return mImg;
        }

        // Secondary: clone riveted Skill Points pill bar if present
        if (pointsText != null)
        {
            Transform p = pointsText.transform.parent;
            int guard = 0;
            while (p != null && guard < 4)
            {
                Image img = p.GetComponent<Image>();
                if (img != null && img.sprite != null)
                    return img;
                p = p.parent;
                guard++;
            }
        }
        return null;
    }

    private static void ApplyClonedImageStyle(Image dst, Image src, Color tint)
    {
        if (dst == null || src == null || src.sprite == null) return;
        dst.sprite = src.sprite;
        dst.type = src.sprite.border != Vector4.zero ? Image.Type.Sliced : src.type;
        dst.fillCenter = src.fillCenter;
        dst.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier > 0.01f ? src.pixelsPerUnitMultiplier : 1f;
        dst.color = tint;
    }

    private static GameObject CreateModalChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static TMP_Text CreateModalText(Transform parent, string name, string text, float size, Color col, TextAlignmentOptions align, TMP_FontAsset font)
    {
        GameObject go = CreateModalChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = col;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        return tmp;
    }

    private static Button BuildModalButton(
        Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size,
        Image barSpriteSrc, Color spriteTint, Color fallbackBgColor, TMP_FontAsset font, Material outlineMat, out TMP_Text outLabel)
    {
        GameObject go = CreateModalChild(parent, name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        if (barSpriteSrc != null && barSpriteSrc.sprite != null)
        {
            ApplyClonedImageStyle(img, barSpriteSrc, spriteTint);
            img.pixelsPerUnitMultiplier = 3.6f;
        }
        else
        {
            img.color = fallbackBgColor;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.54f, 0.60f, 0.68f, 0.90f);
            o.effectDistance = new Vector2(2f, -2f);
        }

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.00f, 0.96f, 0.86f, 1f);
        cb.pressedColor = new Color(0.76f, 0.76f, 0.78f, 1f);
        btn.colors = cb;

        outLabel = CreateModalText(go.transform, "Label", label, 24f, Color.white, TextAlignmentOptions.Center, font);
        if (outlineMat != null && font != null &&
            outlineMat.HasProperty("_MainTex") &&
            outlineMat.GetTexture("_MainTex") == font.atlasTexture)
        {
            outLabel.fontSharedMaterial = outlineMat;
        }
        outLabel.enableAutoSizing = true;
        outLabel.fontSizeMin = 16f;
        outLabel.fontSizeMax = 24f;
        RectTransform lRt = outLabel.rectTransform;
        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = new Vector2(18f, 6f);
        lRt.offsetMax = new Vector2(-18f, -6f);

        return btn;
    }

    private void HandleAbilityPointsSpent(SkillSlot skillSlot)
    {
        int cost = skillSlot != null ? skillSlot.GetUpgradeCost() : 1;
        UpdateAbilityPoints(-cost);
    }

    private void HandleSkillMaxed(SkillSlot skillSlot)
    {
        if (skillSlots == null) return;
        foreach (SkillSlot slot in skillSlots)
        {
            if (slot != null && !slot.isUnlocked && slot.CanUnlockSkill())
            {
                slot.Unlock();
            }
        }
    }

    public void UpdateAbilityPoints(int points)
    {
        availablePoints = Mathf.Max(0, availablePoints + points);
        if (pointsText != null)
            pointsText.text = "Skill Points: " + availablePoints.ToString();
    }
}