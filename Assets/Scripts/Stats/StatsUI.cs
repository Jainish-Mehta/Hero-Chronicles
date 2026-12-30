using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StatsUI : MonoBehaviour
{
    public enum StatsTab
    {
        Core = 0,
        Magic = 1,
        Buffs = 2
    }

    [Header("Panel & Slots (8 Slots)")]
    public GameObject[] statsSlots;
    public CanvasGroup statsCanvas;

    [Header("Rich-Text Outline Material")]
    public Material blackOutlineMaterial;

    [Header("Tab Buttons")]
    public Button coreTabButton;
    public Button magicTabButton;
    public Button buffsTabButton;

    [Header("Tab Base Colors")]
    public Color coreTabColor = new Color(0.55f, 0.88f, 1f, 1f);
    public Color magicTabColor = new Color(1f, 0.56f, 0.56f, 1f);
    public Color buffsTabColor = new Color(0.70f, 0.94f, 0.72f, 1f);

    [Range(0.2f, 1f)] public float inactiveTabBrightness = 0.62f;
    [Range(0.2f, 1f)] public float inactiveTabAlpha = 0.90f;

    private StatsTab currentTab = StatsTab.Core;
    private Player_Combat playerCombat;
    private ExpManager expManager;
    private string slotFontName;

    private void Awake()
    {
        RegisterOutlineMaterial();

        if (statsCanvas == null)
        {
            statsCanvas = GetComponent<CanvasGroup>();
            if (statsCanvas == null) statsCanvas = GetComponentInParent<CanvasGroup>();
        }

        playerCombat = FindAnyObjectByType<Player_Combat>();
        expManager = FindAnyObjectByType<ExpManager>();

        BindTabButton(coreTabButton, SelectCoreTab);
        BindTabButton(magicTabButton, SelectMagicTab);
        BindTabButton(buffsTabButton, SelectBuffsTab);
    }

    private void OnEnable()
    {
        StatsManager.OnStatsChanged += UpdateAllStats;
        UpdateTabVisuals();
        UpdateAllStats();
    }

    private void OnDisable()
    {
        StatsManager.OnStatsChanged -= UpdateAllStats;
    }

    private void Start()
    {
        UpdateTabVisuals();
        UpdateAllStats();
    }

    // Note: Escape & C hotkeys are handled centrally in TopRightHudController.

    public void SelectCoreTab()  { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SelectTab(StatsTab.Core); }
    public void SelectMagicTab() { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SelectTab(StatsTab.Magic); }
    public void SelectBuffsTab() { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SelectTab(StatsTab.Buffs); }

    public void SelectTab(StatsTab tab)
    {
        currentTab = tab;
        UpdateTabVisuals();
        UpdateAllStats();
    }

    public void UpdateDamage()
    {
        if (currentTab == StatsTab.Core)
            UpdateAllStats();
    }

    private void RegisterOutlineMaterial()
    {
        if (blackOutlineMaterial == null)
            blackOutlineMaterial = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        if (statsSlots != null)
        {
            for (int i = 0; i < statsSlots.Length; i++)
            {
                if (statsSlots[i] == null) continue;
                TMP_Text tmp = statsSlots[i].GetComponentInChildren<TMP_Text>(true);
                if (tmp != null && tmp.font != null)
                {
                    slotFontName = tmp.font.name;
                    MaterialReferenceManager.AddFontAsset(tmp.font);
                    break;
                }
            }
        }

        if (blackOutlineMaterial != null)
        {
            string matName = blackOutlineMaterial.name;
            MaterialReferenceManager.AddFontMaterial(TMP_TextUtilities.GetHashCode(matName), blackOutlineMaterial);
            MaterialReferenceManager.AddFontMaterial(TMP_TextUtilities.GetSimpleHashCode(matName), blackOutlineMaterial);
        }
    }

    private string WrapBlackOutline(string hexColor, string text)
    {
        if (!string.IsNullOrEmpty(slotFontName) && blackOutlineMaterial != null)
            return $"<font=\"{slotFontName}\" material=\"{blackOutlineMaterial.name}\"><color={hexColor}>{text}</color></font>";

        return $"<color={hexColor}>{text}</color>";
    }

    public void UpdateAllStats()
    {
        if (StatsManager.instance == null || statsSlots == null || statsSlots.Length == 0)
            return;

        switch (currentTab)
        {
            case StatsTab.Core:
                RenderCoreTab(StatsManager.instance);
                break;
            case StatsTab.Magic:
                RenderMagicTab(StatsManager.instance);
                break;
            case StatsTab.Buffs:
                RenderBuffsTab(StatsManager.instance);
                break;
        }
    }

    private void RenderCoreTab(StatsManager sm)
    {
        string matName = blackOutlineMaterial != null ? blackOutlineMaterial.name : null;

        SetSlot(0, StatsManager.FormatStat("Damage", sm.baseDamage, sm.bonusDamage, "0", "", slotFontName, matName));

        float effectiveSpeedBonus = sm.speed - sm.baseSpeed;
        string speedLine = StatsManager.FormatStat("Speed", sm.baseSpeed, effectiveSpeedBonus, "0.##", "", slotFontName, matName);
        if (sm.baseSpeed + sm.bonusSpeed > sm.speedLimit + 0.001f)
            speedLine += " " + WrapBlackOutline("#F1C40F", "(MAX)");
        SetSlot(1, speedLine);

        SetSlot(2, StatsManager.FormatStat("Max Health", sm.baseMaxHealth, sm.bonusMaxHealth, "0", "", slotFontName, matName));
        SetSlot(3, StatsManager.FormatStat("Stun", sm.baseStunTime, sm.bonusStunTime, "0.##", "s", slotFontName, matName));
        SetSlot(4, StatsManager.FormatStat("Defence", sm.baseDefence, sm.bonusDefence, "0", "", slotFontName, matName));
        SetSlot(5, StatsManager.FormatStat("Crit", sm.baseCritChance, sm.bonusCritChance, "0.#", "%", slotFontName, matName));
        SetSlot(6, StatsManager.FormatStat("Crit Dmg", sm.baseCritDamage, sm.bonusCritDamage, "0.#", "%", slotFontName, matName));
        SetSlot(7, StatsManager.FormatStat("Health Regen", sm.baseHpRegen, sm.bonusHpRegen, "0.##", "/s", slotFontName, matName));
    }

    private void RenderMagicTab(StatsManager sm)
    {
        PlayerMagicController pmc = PlayerMagicController.Instance != null
            ? PlayerMagicController.Instance
            : FindAnyObjectByType<PlayerMagicController>(FindObjectsInactive.Include);

        float maxE   = pmc != null ? pmc.maxEnergy : 100f;
        float passE  = pmc != null ? pmc.passiveEnergyPerSecond : 2f;
        float meleeE = pmc != null ? pmc.meleeHitEnergyGain : 14f;
        float bowE   = pmc != null ? pmc.bowHitEnergyGain : 10f;
        float fCost  = pmc != null ? pmc.fireEnergyCost : 35f;
        float iCost  = pmc != null ? pmc.iceEnergyCost : 40f;
        float tCost  = pmc != null ? pmc.thunderEnergyCost : 45f;
        float gcd    = pmc != null ? pmc.globalCastLock : 1.25f;

        SetSlot(0, $"Energy: {WrapBlackOutline("#7CE8FF", $"{maxE:0} Max")} (+{passE:0.#}/s)");
        SetSlot(1, $"Hit Gain: {WrapBlackOutline("#6EFF9A", $"+{meleeE:0} Melee")} / +{bowE:0} Bow");
        SetSlot(2, $"Cast Cost: {fCost:0}F / {iCost:0}I / {tCost:0}T");
        SetSlot(3, $"Cast Lock: {gcd:0.##}s GCD");

        if (sm.fireMagicRank > 0)
        {
            SkillManager.GetFireStats(sm.fireMagicRank, out int fDmg, out float fCd, out _);
            SetSlot(4, $"Fire Lv.{sm.fireMagicRank}: {WrapBlackOutline("#FF7838", $"{fDmg} DMG")} ({fCd:0.#}s)");
        }
        else
        {
            SetSlot(4, "Fire [Q]: Locked");
        }

        if (sm.iceMagicRank > 0)
        {
            SkillManager.GetIceStats(sm.iceMagicRank, out int iDmg, out float iFrz, out int iChill, out _, out _);
            SetSlot(5, $"Ice Lv.{sm.iceMagicRank}: {WrapBlackOutline("#7CE8FF", $"{iDmg}+{iChill}x3")} ({iFrz:0.##}s)");
        }
        else
        {
            SetSlot(5, "Ice [E]: Locked");
        }

        if (sm.thunderMagicRank > 0)
        {
            SkillManager.GetThunderStats(sm.thunderMagicRank, out int tDmg, out float tStn, out _, out _);
            SetSlot(6, $"Thunder Lv.{sm.thunderMagicRank}: {WrapBlackOutline("#FFD966", $"{tDmg} DMG")} ({tStn:0.##}s)");
        }
        else
        {
            SetSlot(6, "Thunder [R]: Locked");
        }

        if (sm.poisonSkillRank > 0)
        {
            SkillManager.GetPoisonStats(sm.poisonSkillRank, out int pDps, out _, out float pLs, out _);
            SetSlot(7, $"Poison Lv.{sm.poisonSkillRank}: {WrapBlackOutline("#CC78FF", $"{pDps} DPS")} ({Mathf.RoundToInt(pLs * 100f)}% LS)");
        }
        else
        {
            SetSlot(7, "Poison: Locked");
        }
    }

    private void RenderBuffsTab(StatsManager sm)
    {
        IReadOnlyList<StatsManager.ActiveBuff> buffs = sm.ActiveBuffs;

        if (buffs == null || buffs.Count == 0)
        {
            SetSlot(0, "No Active Buffs");
            for (int i = 1; i < statsSlots.Length; i++)
                SetSlotVisible(i, false);
            return;
        }

        for (int i = 0; i < statsSlots.Length; i++)
        {
            if (i < buffs.Count)
            {
                StatsManager.ActiveBuff b = buffs[i];
                int secs = Mathf.CeilToInt(Mathf.Max(0f, b.remainingTime));
                SetSlot(i, $"{b.sourceName}: {WrapBlackOutline("#2ECC71", b.effectText)} ({secs}s)");
            }
            else
            {
                SetSlotVisible(i, false);
            }
        }
    }

    private void SetSlot(int index, string text)
    {
        if (index < 0 || index >= statsSlots.Length || statsSlots[index] == null)
            return;

        if (!statsSlots[index].activeSelf)
            statsSlots[index].SetActive(true);

        TMP_Text tmp = statsSlots[index].GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.richText = true;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 15f;
            tmp.fontSizeMax = 28f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.margin = new Vector4(12f, 2f, 12f, 2f);
            tmp.text = text;
        }
    }

    private void SetSlotVisible(int index, bool visible)
    {
        if (index < 0 || index >= statsSlots.Length || statsSlots[index] == null)
            return;

        if (statsSlots[index].activeSelf != visible)
            statsSlots[index].SetActive(visible);
    }

    private void UpdateTabVisuals()
    {
        ApplyTabTint(coreTabButton, coreTabColor, currentTab == StatsTab.Core);
        ApplyTabTint(magicTabButton, magicTabColor, currentTab == StatsTab.Magic);
        ApplyTabTint(buffsTabButton, buffsTabColor, currentTab == StatsTab.Buffs);
    }

    private void ApplyTabTint(Button btn, Color baseColor, bool isActive)
    {
        if (btn == null) return;

        if (btn.targetGraphic != null)
        {
            btn.targetGraphic.color = isActive
                ? baseColor
                : new Color(
                    baseColor.r * inactiveTabBrightness,
                    baseColor.g * inactiveTabBrightness,
                    baseColor.b * inactiveTabBrightness,
                    inactiveTabAlpha
                );
        }

        btn.transform.localScale = isActive ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
    }

    private static void BindTabButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        btn.onClick.RemoveListener(action);
        btn.onClick.AddListener(action);
    }
}