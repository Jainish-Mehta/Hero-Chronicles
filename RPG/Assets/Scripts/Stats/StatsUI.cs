using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
            statsCanvas = GetComponent<CanvasGroup>() ?? GetComponentInParent<CanvasGroup>();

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

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (UIManager.Instance != null && statsCanvas != null)
            {
                UIManager.Instance.TogglePanelByHotkey(statsCanvas);
                if (statsCanvas.alpha > 0.5f)
                    UpdateAllStats();
            }
        }
    }

    public void SelectCoreTab() => SelectTab(StatsTab.Core);
    public void SelectMagicTab() => SelectTab(StatsTab.Magic);
    public void SelectBuffsTab() => SelectTab(StatsTab.Buffs);

    public void SelectTab(StatsTab tab)
    {
        currentTab = tab;
        UpdateTabVisuals();
        UpdateAllStats();
    }

    // Kept for Player_Combat & Player_Spear compatibility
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

        SetSlot(2, StatsManager.FormatStat("Max HP", sm.baseMaxHealth, sm.bonusMaxHealth, "0", "", slotFontName, matName));
        SetSlot(3, StatsManager.FormatStat("Stun", sm.baseStunTime, sm.bonusStunTime, "0.##", "s", slotFontName, matName));
        SetSlot(4, StatsManager.FormatStat("Defence", sm.baseDefence, sm.bonusDefence, "0", "", slotFontName, matName));
        SetSlot(5, StatsManager.FormatStat("Crit", sm.baseCritChance, sm.bonusCritChance, "0.#", "%", slotFontName, matName));
        SetSlot(6, StatsManager.FormatStat("Crit Dmg", sm.baseCritDamage, sm.bonusCritDamage, "0.#", "%", slotFontName, matName));
        SetSlot(7, StatsManager.FormatStat("Regen", sm.baseHpRegen, sm.bonusHpRegen, "0.##", "/s", slotFontName, matName));
    }

    private void RenderMagicTab(StatsManager sm)
    {
        if (playerCombat == null) playerCombat = FindAnyObjectByType<Player_Combat>();
        if (expManager == null) expManager = FindAnyObjectByType<ExpManager>();

        float atkCd = playerCombat != null ? playerCombat.attackCooldown : 1f;
        string levelStr = expManager != null
            ? $"Lv. {expManager.level} ({expManager.currentExp}/{expManager.expToNextLevel})"
            : "Lv. 1";

        SetSlot(0, $"Range: {sm.weaponRange:0.##}");
        SetSlot(1, $"Knockback: {sm.knockbackForce:0.##}");
        SetSlot(2, $"Atk CD: {atkCd:0.##}s");
        SetSlot(3, levelStr);
        SetSlot(4, $"Fire Magic: Lv.{sm.fireMagicRank}");
        SetSlot(5, $"Ice Magic: Lv.{sm.iceMagicRank}");
        SetSlot(6, $"Thunder: Lv.{sm.thunderMagicRank}");
        SetSlot(7, $"Poison: Lv.{sm.poisonSkillRank}");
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