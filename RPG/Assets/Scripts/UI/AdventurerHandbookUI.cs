using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Genshin-Style Visual Adventurer Codex & Guide (v2) for DUNGEON CHRONICLES.
/// 3-Pane Medieval Layout inside HandbookPanel (1620x920):
///   - Left Sidebar: 7 Category Tabs (auto-clones 7th button into SectionSidebar at runtime):
///       0: BASICS           (Controls, Interact, Quick-Use, Save & Audio)
///       1: COMBAT & MAGIC   (Sword, Bow, Spear, Fire, Ice, Thunder, Poison, Combat Energy & Defence)
///       2: ARMORY           (All Weapons & Gear with rarity tint, stats & Copy Merge)
///       3: ITEMS            (All Consumables, Materials & Gold)
///       4: WORLD & NPCS     (7 Islands [BLUE if discovered], 5 Waypoints [BLUE if unlocked],
///                            Shops, Merchants, + Quest NPCs [BLUE once quest completed])
///       5: BESTIARY         (Torch Goblin [tight-fitted], Elite Goblin, Goblin Warlord Boss [real sprite!])
///       6: QUESTS & LEVEL   (Leveling & EXP Curve, Skill Point Brackets, Level Trials Lv.5-30,
///                            Story/NPC Quests & Guided Escorts)
///   - Middle Pane: Thin-bordered 3-column clickable visual card grid (uncut wood borders, tight sprite fit)
///   - Right Pane:  Crisp mobile-readable showcase with large icon, stats strip, description & clickable Drops/Links
/// </summary>
public class AdventurerHandbookUI : MonoBehaviour
{
    public enum GuideSection
    {
        Controls = 0,       // BASICS
        Combat = 1,         // COMBAT & MAGIC
        Magic = 2,          // ARMORY (Weapons & Gear)
        Quests = 3,         // ITEMS (Consumables & Materials)
        BagAndShop = 4,     // WORLD & NPCS
        Bestiary = 5,       // BESTIARY (Enemies, Elites & Boss)
        QuestsAndLevel = 6  // QUESTS & LEVEL (Trials, Leveling & Quests)
    }

    [Header("Navigation Buttons (6 Scene Buttons + Auto-Added 7th Tab)")]
    public Button[] sectionButtons;
    public Button closeButton;

    [Header("Content Display")]
    public TMP_Text sectionHeadingText;
    public TMP_Text sectionBodyText;
    public ScrollRect contentScrollRect;

    private GuideSection currentSection = GuideSection.Controls;
    private bool sidebarExpanded;

    // Runtime Genshin-style Codex Split UI (built inside existing ContentPane)
    private bool codexBuilt;
    private GameObject codexRoot;
    private ScrollRect gridScrollRect;
    private RectTransform gridViewportRect;
    private Transform gridContent;
    private GridLayoutGroup cardGrid;

    // Right Detail Pane widgets
    private Image detailIconFrame;
    private Image detailRarityWell;
    private Image detailIconImage;
    private TMP_Text detailTitleText;
    private TMP_Text detailBadgeText;
    private GameObject detailStatsBox;
    private TMP_Text detailStatsText;
    private ScrollRect detailDescScroll;
    private TMP_Text detailDescText;
    private GameObject relatedStripRoot;
    private TMP_Text relatedHeaderText;
    private Transform relatedRowContent;

    // Cached visual assets resolved live from scene & SaveAssetRegistry
    private TMP_FontAsset titleFont;
    private TMP_FontAsset bodyFont;
    private Material outlineMat;
    private Image cachedSlotFrameSrc;
    private Sprite cachedPlayerSprite;
    private Sprite cachedGoblinNormalSprite;
    private Sprite cachedGoblinEliteSprite;
    private Sprite cachedGoblinBossSprite;
    private Sprite cachedShopSprite;
    private Sprite cachedMerchantSprite;
    private Sprite cachedWaypointLockedSprite;
    private Sprite cachedWaypointUnlockedSprite;
    private Sprite cachedExpStarSprite;
    private Sprite cachedNpcSprite;
    private readonly Dictionary<SkillCategory, Sprite> cachedSkillIcons = new Dictionary<SkillCategory, Sprite>();
    private readonly Dictionary<EnemyTier, List<ItemSO>> cachedEnemyDrops = new Dictionary<EnemyTier, List<ItemSO>>();
    private readonly Dictionary<string, Sprite> cachedNpcSpritesByName = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private readonly List<CodexEntry> activeEntries = new List<CodexEntry>(48);
    private readonly List<CardWidget> cardPool = new List<CardWidget>(48);
    private readonly List<RelatedChipWidget> relatedPool = new List<RelatedChipWidget>(8);
    private int selectedIndex = -1;

    private static readonly Color ActiveTabColor = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabColor = new Color(0.74f, 0.78f, 0.86f, 1f);
    private static readonly Color SelectedCardFrameTint = new Color(1.00f, 0.95f, 0.76f, 1f);
    private static readonly Color NormalCardFrameTint = Color.white;
    private static readonly Color DefaultWellColor = new Color(0.14f, 0.17f, 0.24f, 0.92f);
    private static readonly Color UnlockedBlueWell = new Color(0.12f, 0.56f, 1.00f, 1f);
    private static readonly Color UnlockedBlueIconTint = new Color(0.58f, 0.92f, 1.00f, 1f);
    private static readonly Color LockedGreyWell = new Color(0.32f, 0.35f, 0.40f, 1f);
    private static readonly Color LockedGreyIconTint = new Color(0.66f, 0.68f, 0.74f, 0.86f);

    private class RelatedLink
    {
        public string label;
        public Sprite icon;
        public Color accentColor;
        public GuideSection targetSection;
        public string targetEntryId;
    }

    private class CodexEntry
    {
        public string id;
        public string cardLabel;
        public string title;
        public string badgeLine;
        public string statsSummary;
        public string description;
        public Sprite icon;
        public Color iconTint = Color.white;
        public Color accentColor = new Color(0.55f, 0.60f, 0.68f, 1f);
        public Color titleColor = new Color(1.00f, 0.90f, 0.48f, 1f);
        public string relatedHeader;
        public List<RelatedLink> relatedLinks;
    }

    private class CardWidget
    {
        public GameObject root;
        public Button button;
        public Image frameImg;
        public Image wellImg;
        public Image iconImg;
        public GameObject selectRim;
        public TMP_Text captionText;
    }

    private class RelatedChipWidget
    {
        public GameObject root;
        public Button button;
        public Image wellImg;
        public Image iconImg;
        public TMP_Text labelText;
    }

    private void Awake()
    {
        EnsureSevenSidebarTabs();
        ApplySidebarCategoryLabels();

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseAllMenus();
            });
        }

        CacheLiveSpritesAndData();
        EnsureCodexLayoutBuilt();
    }

    private void OnEnable()
    {
        EnsureSevenSidebarTabs();
        CacheLiveSpritesAndData();
        EnsureCodexLayoutBuilt();
        RefreshContent();
    }

    private void OnRectTransformDimensionsChange()
    {
        UpdateResponsiveGridCellSize();
    }

    public void SelectSection(GuideSection section)
    {
        currentSection = section;
        selectedIndex = 0;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshContent();
    }

    public void JumpToEntry(GuideSection section, string entryId)
    {
        currentSection = section;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshContent(selectEntryId: entryId);
    }

    public void RefreshContent() => RefreshContent(null);

    private void RefreshContent(string selectEntryId)
    {
        EnsureSevenSidebarTabs();
        ApplySidebarCategoryLabels();
        CacheLiveSpritesAndData();
        EnsureCodexLayoutBuilt();
        UpdateTabVisuals();

        BuildEntriesForSection(currentSection, activeEntries);

        if (sectionHeadingText != null)
            sectionHeadingText.text = $"{GetSectionHeading(currentSection)}  ({activeEntries.Count})";

        if (contentScrollRect != null)
            contentScrollRect.gameObject.SetActive(false);

        if (codexRoot != null)
            codexRoot.SetActive(true);

        UpdateResponsiveGridCellSize();
        RenderCardGrid();

        if (activeEntries.Count == 0)
        {
            selectedIndex = -1;
            ClearDetailPane();
        }
        else
        {
            int targetIdx = 0;
            if (!string.IsNullOrEmpty(selectEntryId))
            {
                for (int i = 0; i < activeEntries.Count; i++)
                {
                    if (string.Equals(activeEntries[i].id, selectEntryId, StringComparison.OrdinalIgnoreCase))
                    {
                        targetIdx = i;
                        break;
                    }
                }
            }
            else if (selectedIndex >= 0 && selectedIndex < activeEntries.Count)
            {
                targetIdx = selectedIndex;
            }
            SelectEntry(targetIdx, playClick: false);
        }

        if (gridScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            gridScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    // =========================================================================
    // 7-CATEGORY SIDEBAR AUTO-EXPANSION (ZERO SCENE YAML EDITS REQUIRED!)
    // =========================================================================

    private void EnsureSevenSidebarTabs()
    {
        if (sidebarExpanded && sectionButtons != null && sectionButtons.Length >= 7) return;

        Transform sidebar = transform.Find("SectionSidebar");
        if (sidebar != null)
        {
            VerticalLayoutGroup vlg = sidebar.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 10f;
                vlg.padding = new RectOffset(20, 20, 18, 18);
            }
        }

        if (sectionButtons != null && sectionButtons.Length == 6 && sectionButtons[5] != null)
        {
            Transform existing6 = sidebar != null ? sidebar.Find("SecBtn_6") : null;
            Button btn6;
            if (existing6 != null && existing6.TryGetComponent(out Button found6))
            {
                btn6 = found6;
            }
            else
            {
                GameObject clone = Instantiate(sectionButtons[5].gameObject, sectionButtons[5].transform.parent);
                clone.name = "SecBtn_6";
                clone.transform.localScale = Vector3.one;
                btn6 = clone.GetComponent<Button>();
            }

            Button[] expanded = new Button[7];
            for (int i = 0; i < 6; i++) expanded[i] = sectionButtons[i];
            expanded[6] = btn6;
            sectionButtons = expanded;
        }

        if (sectionButtons != null)
        {
            for (int i = 0; i < sectionButtons.Length; i++)
            {
                if (sectionButtons[i] == null) continue;
                int captured = i;
                sectionButtons[i].onClick.RemoveAllListeners();
                sectionButtons[i].onClick.AddListener(() => SelectSection((GuideSection)captured));
            }
        }

        sidebarExpanded = true;
    }

    private void ApplySidebarCategoryLabels()
    {
        if (sectionButtons == null) return;
        string[] labels = { "BASICS", "COMBAT & MAGIC", "ARMORY", "ITEMS", "WORLD & NPCS", "BESTIARY", "QUESTS & LEVEL" };
        for (int i = 0; i < sectionButtons.Length && i < labels.Length; i++)
        {
            if (sectionButtons[i] == null) continue;
            TMP_Text lbl = sectionButtons[i].GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = labels[i];
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 18f;
                lbl.fontSizeMax = 26f;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.extraPadding = true;
            }
        }
    }

    private void UpdateTabVisuals()
    {
        if (sectionButtons == null) return;
        for (int i = 0; i < sectionButtons.Length; i++)
        {
            if (sectionButtons[i] == null) continue;
            bool active = i == (int)currentSection;
            if (sectionButtons[i].targetGraphic != null)
                sectionButtons[i].targetGraphic.color = active ? ActiveTabColor : InactiveTabColor;
            sectionButtons[i].transform.localScale = active ? new Vector3(1.03f, 1.03f, 1f) : Vector3.one;
        }
    }

    private static string GetSectionHeading(GuideSection section)
    {
        switch (section)
        {
            case GuideSection.Controls:       return "BASICS & CONTROLS";
            case GuideSection.Combat:         return "COMBAT, WEAPONS & MAGIC";
            case GuideSection.Magic:          return "ARMORY - WEAPONS & GEAR";
            case GuideSection.Quests:         return "ITEMS, CONSUMABLES & MATERIALS";
            case GuideSection.BagAndShop:     return "WORLD, ISLANDS & NPCS";
            case GuideSection.Bestiary:       return "BESTIARY - ENEMIES & BOSSES";
            case GuideSection.QuestsAndLevel: return "QUESTS, TRIALS & LEVELING";
            default:                          return "ADVENTURER CODEX";
        }
    }

    // =========================================================================
    // LIVE SPRITE & GAME-DATA CACHING (REAL BOSS SPRITE + NPC PORTRAITS + WAYPOINTS)
    // =========================================================================

    private void CacheLiveSpritesAndData()
    {
        if (titleFont == null)
        {
            titleFont = sectionHeadingText != null && sectionHeadingText.font != null
                ? sectionHeadingText.font
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/Bangers SDF");
        }
        if (bodyFont == null)
            bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF") ?? titleFont;
        if (outlineMat == null)
            outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        if (cachedSlotFrameSrc == null)
        {
            InventorySlot invSlot = FindAnyObjectByType<InventorySlot>(FindObjectsInactive.Include);
            if (invSlot != null && invSlot.TryGetComponent(out Image slotImg) && slotImg.sprite != null)
                cachedSlotFrameSrc = slotImg;
            else
            {
                EquipmentSlotUI eqSlot = FindAnyObjectByType<EquipmentSlotUI>(FindObjectsInactive.Include);
                if (eqSlot != null && eqSlot.TryGetComponent(out Image eqImg) && eqImg.sprite != null)
                    cachedSlotFrameSrc = eqImg;
            }
        }

        if (cachedPlayerSprite == null)
        {
            GameObject pl = GameObject.FindGameObjectWithTag("Player");
            if (pl != null)
            {
                SpriteRenderer sr = pl.GetComponent<SpriteRenderer>() ?? pl.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && sr.sprite != null) cachedPlayerSprite = sr.sprite;
            }
        }

        if (cachedExpStarSprite == null)
        {
            QuestLogUI qLog = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
            if (qLog != null && qLog.expRewardIcon != null) cachedExpStarSprite = qLog.expRewardIcon;
        }

        if (cachedSkillIcons.Count < 6)
        {
            SkillTreeManager stm = SkillTreeManager.Instance ?? FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
            if (stm != null && stm.skillSlots != null)
            {
                for (int i = 0; i < stm.skillSlots.Length; i++)
                {
                    SkillSlot sl = stm.skillSlots[i];
                    if (sl != null && sl.skillSO != null && sl.skillSO.skillIcon != null && !cachedSkillIcons.ContainsKey(sl.skillSO.category))
                        cachedSkillIcons[sl.skillSO.category] = sl.skillSO.skillIcon;
                }
            }
        }

        // Enemies: ALWAYS prefer the actual enemy SpriteRenderer (real Goblin Warlord Boss sprite!) over skull HUD emblem
        if (cachedGoblinNormalSprite == null || cachedGoblinEliteSprite == null || cachedGoblinBossSprite == null || cachedEnemyDrops.Count < 3)
        {
            EnemyTierController[] enemies = FindObjectsByType<EnemyTierController>(FindObjectsInactive.Include);
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyTierController e = enemies[i];
                if (e == null) continue;

                SpriteRenderer sr = e.GetComponent<SpriteRenderer>() ?? e.GetComponentInChildren<SpriteRenderer>(true);
                Sprite sp = (sr != null && sr.sprite != null) ? sr.sprite : e.bossPortraitSprite;

                if (e.tier == EnemyTier.Normal && cachedGoblinNormalSprite == null && sp != null)
                    cachedGoblinNormalSprite = sp;
                else if (e.tier == EnemyTier.Elite && cachedGoblinEliteSprite == null && sp != null)
                    cachedGoblinEliteSprite = sp;
                else if (e.tier == EnemyTier.Boss && cachedGoblinBossSprite == null && sp != null)
                    cachedGoblinBossSprite = sp;

                if (!cachedEnemyDrops.ContainsKey(e.tier))
                {
                    LootTable lt = e.GetComponent<LootTable>();
                    if (lt != null && lt.lootEntries != null && lt.lootEntries.Count > 0)
                    {
                        var dropList = new List<ItemSO>();
                        for (int k = 0; k < lt.lootEntries.Count; k++)
                        {
                            ItemSO di = lt.lootEntries[k] != null ? lt.lootEntries[k].item : null;
                            if (di != null && !dropList.Contains(di)) dropList.Add(di);
                        }
                        if (dropList.Count > 0) cachedEnemyDrops[e.tier] = dropList;
                    }
                }
            }
        }

        // Shops & Merchants
        if (cachedShopSprite == null || cachedMerchantSprite == null)
        {
            ShopInteraction[] shops = FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
            for (int i = 0; i < shops.Length; i++)
            {
                ShopInteraction s = shops[i];
                if (s == null) continue;
                SpriteRenderer sr = s.GetComponent<SpriteRenderer>() ?? s.GetComponentInChildren<SpriteRenderer>(true);
                if (sr == null || sr.sprite == null) continue;
                if (s.shopMode == ShopMode.BuyOnlyShop && cachedShopSprite == null) cachedShopSprite = sr.sprite;
                if (s.shopMode == ShopMode.MaterialMerchant && cachedMerchantSprite == null) cachedMerchantSprite = sr.sprite;
            }
        }

        // Waypoints: cache locked & unlocked tower sprites cleanly
        if (cachedWaypointLockedSprite == null || cachedWaypointUnlockedSprite == null)
        {
            TeleportPoint[] wps = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
            for (int i = 0; i < wps.Length; i++)
            {
                TeleportPoint wp = wps[i];
                if (wp == null) continue;
                if (cachedWaypointLockedSprite == null)
                {
                    cachedWaypointLockedSprite = wp.lockedWorldSprite;
                    if (cachedWaypointLockedSprite == null)
                    {
                        SpriteRenderer sr = wp.GetComponent<SpriteRenderer>();
                        if (sr != null && sr.sprite != null) cachedWaypointLockedSprite = sr.sprite;
                    }
                    if (cachedWaypointLockedSprite == null) cachedWaypointLockedSprite = wp.lockedBottomSprite;
                }
                if (cachedWaypointUnlockedSprite == null)
                {
                    cachedWaypointUnlockedSprite = wp.unlockedWorldSprite ?? cachedWaypointLockedSprite;
                }
            }
        }

        // Cache NPC sprites by name (from ActorSO portraits + live scene NPC SpriteRenderers)
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg != null && reg.actors != null)
        {
            for (int i = 0; i < reg.actors.Count; i++)
            {
                ActorSO a = reg.actors[i];
                if (a == null || a.portrait == null) continue;
                if (cachedNpcSprite == null) cachedNpcSprite = a.portrait;
                if (!string.IsNullOrWhiteSpace(a.actorName) && !cachedNpcSpritesByName.ContainsKey(a.actorName))
                    cachedNpcSpritesByName[a.actorName] = a.portrait;
                if (!string.IsNullOrWhiteSpace(a.name) && !cachedNpcSpritesByName.ContainsKey(a.name))
                    cachedNpcSpritesByName[a.name] = a.portrait;
            }
        }

        if (cachedNpcSpritesByName.Count < 4)
        {
            NPC[] npcs = FindObjectsByType<NPC>(FindObjectsInactive.Include);
            for (int i = 0; i < npcs.Length; i++)
            {
                NPC n = npcs[i];
                if (n == null) continue;
                SpriteRenderer sr = n.GetComponent<SpriteRenderer>() ?? n.GetComponentInChildren<SpriteRenderer>(true);
                if (sr == null || sr.sprite == null) continue;
                string clean = n.gameObject.name.Replace("NPC_", "").Trim();
                if (!string.IsNullOrEmpty(clean) && !cachedNpcSpritesByName.ContainsKey(clean))
                    cachedNpcSpritesByName[clean] = sr.sprite;
                if (cachedNpcSprite == null) cachedNpcSprite = sr.sprite;
            }
        }
    }

    private Sprite ResolveActorSprite(ActorSO actor)
    {
        if (actor != null && actor.portrait != null) return actor.portrait;
        if (actor != null && !string.IsNullOrWhiteSpace(actor.actorName) && cachedNpcSpritesByName.TryGetValue(actor.actorName, out Sprite s1))
            return s1;
        if (actor != null && !string.IsNullOrWhiteSpace(actor.name) && cachedNpcSpritesByName.TryGetValue(actor.name, out Sprite s2))
            return s2;
        return cachedNpcSprite ?? cachedPlayerSprite;
    }

    private Sprite ResolveSkillSprite(SkillCategory cat, EquipmentSlotType fallbackSlot = EquipmentSlotType.None)
    {
        if (cachedSkillIcons.TryGetValue(cat, out Sprite sp) && sp != null) return sp;
        if (fallbackSlot != EquipmentSlotType.None && EquipmentManager.Instance != null)
            return EquipmentManager.Instance.GetEmptySlotSilhouette(fallbackSlot);
        return cachedPlayerSprite;
    }

    private Sprite ResolveItemSprite(SaveAssetRegistry reg, string key)
    {
        ItemSO item = reg != null ? reg.FindItem(key) : null;
        return item != null ? item.icon : null;
    }

    private Sprite ResolveSilhouette(EquipmentSlotType slot)
    {
        return EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEmptySlotSilhouette(slot) : null;
    }

    // =========================================================================
    // RUNTIME 3-PANE VISUAL CODEX UI BUILDER (THIN BORDERS + SHARP MOBILE TEXT)
    // =========================================================================

    private void EnsureCodexLayoutBuilt()
    {
        if (codexBuilt && codexRoot != null) return;

        Transform contentPane = transform.Find("ContentPane");
        if (contentPane == null && sectionHeadingText != null) contentPane = sectionHeadingText.transform.parent;
        if (contentPane == null) return;

        codexBuilt = true;

        if (sectionHeadingText != null)
        {
            RectTransform hRt = sectionHeadingText.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.offsetMin = new Vector2(30f, -78f);
            hRt.offsetMax = new Vector2(-30f, -20f);
            sectionHeadingText.enableAutoSizing = true;
            sectionHeadingText.fontSizeMin = 24f;
            sectionHeadingText.fontSizeMax = 36f;
            sectionHeadingText.textWrappingMode = TextWrappingModes.NoWrap;
            sectionHeadingText.alignment = TextAlignmentOptions.MidlineLeft;
            sectionHeadingText.extraPadding = true;
        }

        codexRoot = CreateUiChild(contentPane, "CodexSplitRoot");
        RectTransform rootRt = codexRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = new Vector2(24f, 24f);
        rootRt.offsetMax = new Vector2(-24f, -84f);

        // ---------------------------------------------------------------------
        // MIDDLE PANE: Clickable Visual Card Grid (left 46% of ContentPane)
        // ---------------------------------------------------------------------
        GameObject gridPanel = CreateUiChild(codexRoot.transform, "CodexGridPanel");
        RectTransform gpRt = gridPanel.GetComponent<RectTransform>();
        gpRt.anchorMin = new Vector2(0f, 0f);
        gpRt.anchorMax = new Vector2(0.46f, 1f);
        gpRt.offsetMin = Vector2.zero;
        gpRt.offsetMax = Vector2.zero;

        Image gpBg = gridPanel.AddComponent<Image>();
        gpBg.color = new Color(0.085f, 0.105f, 0.145f, 0.92f);
        gpBg.raycastTarget = false;
        Outline gpOut = gridPanel.AddComponent<Outline>();
        gpOut.effectColor = new Color(0.42f, 0.48f, 0.58f, 0.75f);
        gpOut.effectDistance = new Vector2(2f, -2f);

        GameObject scrollGo = CreateUiChild(gridPanel.transform, "CardGridScroll");
        StretchFull(scrollGo.GetComponent<RectTransform>(), 8f, 8f);
        gridScrollRect = scrollGo.AddComponent<ScrollRect>();
        gridScrollRect.horizontal = false;
        gridScrollRect.vertical = true;
        gridScrollRect.movementType = ScrollRect.MovementType.Clamped;
        gridScrollRect.scrollSensitivity = 30f;

        GameObject vpGo = CreateUiChild(scrollGo.transform, "Viewport");
        gridViewportRect = vpGo.GetComponent<RectTransform>();
        StretchFull(gridViewportRect, 0f, 0f);
        Image vpImg = vpGo.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        vpGo.AddComponent<RectMask2D>();
        gridScrollRect.viewport = gridViewportRect;

        GameObject gridContGo = CreateUiChild(vpGo.transform, "GridContent");
        RectTransform gcRt = gridContGo.GetComponent<RectTransform>();
        gcRt.anchorMin = new Vector2(0f, 1f);
        gcRt.anchorMax = new Vector2(1f, 1f);
        gcRt.pivot = new Vector2(0.5f, 1f);
        gcRt.offsetMin = Vector2.zero;
        gcRt.offsetMax = Vector2.zero;

        cardGrid = gridContGo.AddComponent<GridLayoutGroup>();
        cardGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        cardGrid.constraintCount = 3;
        cardGrid.padding = new RectOffset(10, 10, 10, 14);
        cardGrid.spacing = new Vector2(12f, 12f);
        cardGrid.cellSize = new Vector2(148f, 166f);
        cardGrid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter gridCsf = gridContGo.AddComponent<ContentSizeFitter>();
        gridCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        gridScrollRect.content = gcRt;
        gridContent = gridContGo.transform;

        // ---------------------------------------------------------------------
        // RIGHT PANE: Selected Entry Showcase & Sharp Mobile-Readable Description (right 52%)
        // ---------------------------------------------------------------------
        GameObject detailPanel = CreateUiChild(codexRoot.transform, "CodexDetailPanel");
        RectTransform dpRt = detailPanel.GetComponent<RectTransform>();
        dpRt.anchorMin = new Vector2(0.48f, 0f);
        dpRt.anchorMax = new Vector2(1f, 1f);
        dpRt.offsetMin = Vector2.zero;
        dpRt.offsetMax = Vector2.zero;

        Image dpBg = detailPanel.AddComponent<Image>();
        dpBg.color = new Color(0.095f, 0.115f, 0.160f, 0.94f);
        dpBg.raycastTarget = false;
        Outline dpOut = detailPanel.AddComponent<Outline>();
        dpOut.effectColor = new Color(0.76f, 0.62f, 0.30f, 0.65f);
        dpOut.effectDistance = new Vector2(2f, -2f);

        GameObject topRule = CreateUiChild(detailPanel.transform, "TopAccentRule");
        RectTransform trRt = topRule.GetComponent<RectTransform>();
        trRt.anchorMin = new Vector2(0f, 1f);
        trRt.anchorMax = new Vector2(1f, 1f);
        trRt.pivot = new Vector2(0.5f, 1f);
        trRt.offsetMin = new Vector2(18f, -5f);
        trRt.offsetMax = new Vector2(-18f, -2f);
        Image trImg = topRule.AddComponent<Image>();
        trImg.color = new Color(0.88f, 0.70f, 0.30f, 0.75f);
        trImg.raycastTarget = false;

        GameObject detailInner = CreateUiChild(detailPanel.transform, "DetailInner");
        StretchFull(detailInner.GetComponent<RectTransform>(), 18f, 16f);

        // 1. Header Strip (Top 118px)
        GameObject hdrGo = CreateUiChild(detailInner.transform, "DetailHeader");
        RectTransform hdRt = hdrGo.GetComponent<RectTransform>();
        hdRt.anchorMin = new Vector2(0f, 1f);
        hdRt.anchorMax = new Vector2(1f, 1f);
        hdRt.pivot = new Vector2(0.5f, 1f);
        hdRt.offsetMin = new Vector2(0f, -118f);
        hdRt.offsetMax = Vector2.zero;

        // Large Showcase Icon Frame (112x112 left, thin border + uncut inner well + tight sprite clip)
        GameObject icFrameGo = CreateUiChild(hdrGo.transform, "ShowcaseIconFrame");
        RectTransform ifRt = icFrameGo.GetComponent<RectTransform>();
        ifRt.anchorMin = new Vector2(0f, 0.5f);
        ifRt.anchorMax = new Vector2(0f, 0.5f);
        ifRt.pivot = new Vector2(0f, 0.5f);
        ifRt.anchoredPosition = Vector2.zero;
        ifRt.sizeDelta = new Vector2(112f, 112f);

        detailIconFrame = icFrameGo.AddComponent<Image>();
        ApplySlotFrameSprite(detailIconFrame, Color.white, ppuMultiplier: 8.4f);

        GameObject wellGo = CreateUiChild(icFrameGo.transform, "RarityWell");
        StretchFull(wellGo.GetComponent<RectTransform>(), 10f, 10f);
        detailRarityWell = wellGo.AddComponent<Image>();
        detailRarityWell.color = DefaultWellColor;
        detailRarityWell.raycastTarget = false;

        GameObject icClip = CreateUiChild(icFrameGo.transform, "IconClip");
        StretchFull(icClip.GetComponent<RectTransform>(), 13f, 13f);
        icClip.AddComponent<RectMask2D>();

        GameObject icGo = CreateUiChild(icClip.transform, "ShowcaseIcon");
        StretchFull(icGo.GetComponent<RectTransform>(), 0f, 0f);
        detailIconImage = icGo.AddComponent<Image>();
        detailIconImage.preserveAspect = true;
        detailIconImage.raycastTarget = false;

        // Entry Title & Badge Line (sharp mobile-sized text)
        detailTitleText = CreateText(hdrGo.transform, "EntryTitle", "", 36f, new Color(1.00f, 0.90f, 0.48f, 1f), TextAlignmentOptions.MidlineLeft, titleFont, outlineMat);
        detailTitleText.enableAutoSizing = true;
        detailTitleText.fontSizeMin = 24f;
        detailTitleText.fontSizeMax = 36f;
        detailTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform dtRt = detailTitleText.rectTransform;
        dtRt.anchorMin = new Vector2(0f, 0.46f);
        dtRt.anchorMax = new Vector2(1f, 1f);
        dtRt.offsetMin = new Vector2(128f, 0f);
        dtRt.offsetMax = new Vector2(-4f, -4f);

        detailBadgeText = CreateText(hdrGo.transform, "EntryBadge", "", 20f, new Color(0.80f, 0.90f, 1.00f, 1f), TextAlignmentOptions.TopLeft, bodyFont, null);
        detailBadgeText.fontStyle = FontStyles.Bold;
        detailBadgeText.enableAutoSizing = true;
        detailBadgeText.fontSizeMin = 15f;
        detailBadgeText.fontSizeMax = 20f;
        detailBadgeText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform dbRt = detailBadgeText.rectTransform;
        dbRt.anchorMin = new Vector2(0f, 0f);
        dbRt.anchorMax = new Vector2(1f, 0.46f);
        dbRt.offsetMin = new Vector2(128f, 2f);
        dbRt.offsetMax = new Vector2(-4f, 0f);

        // 2. Compact Stats / Key Info Strip
        detailStatsBox = CreateUiChild(detailInner.transform, "DetailStatsBox");
        RectTransform sbRt = detailStatsBox.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(0f, 1f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(0.5f, 1f);
        sbRt.offsetMin = new Vector2(0f, -210f);
        sbRt.offsetMax = new Vector2(0f, -126f);
        Image sbImg = detailStatsBox.AddComponent<Image>();
        sbImg.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
        sbImg.raycastTarget = false;
        Outline sbOut = detailStatsBox.AddComponent<Outline>();
        sbOut.effectColor = new Color(0.38f, 0.46f, 0.60f, 0.72f);
        sbOut.effectDistance = new Vector2(1.5f, -1.5f);

        detailStatsText = CreateText(detailStatsBox.transform, "StatsText", "", 20f, Color.white, TextAlignmentOptions.MidlineLeft, bodyFont, null);
        detailStatsText.fontStyle = FontStyles.Bold;
        detailStatsText.enableAutoSizing = true;
        detailStatsText.fontSizeMin = 15f;
        detailStatsText.fontSizeMax = 20f;
        detailStatsText.lineSpacing = 4f;
        detailStatsText.textWrappingMode = TextWrappingModes.Normal;
        StretchFull(detailStatsText.rectTransform, 14f, 6f);

        // 3. Scrollable Readable Description Area (crisp 22pt Bold LiberationSans for mobile legibility!)
        GameObject descScrollGo = CreateUiChild(detailInner.transform, "DescriptionScroll");
        RectTransform dsRt = descScrollGo.GetComponent<RectTransform>();
        dsRt.anchorMin = Vector2.zero;
        dsRt.anchorMax = Vector2.one;
        dsRt.offsetMin = new Vector2(0f, 118f);
        dsRt.offsetMax = new Vector2(0f, -220f);

        Image dsBg = descScrollGo.AddComponent<Image>();
        dsBg.color = new Color(0.065f, 0.080f, 0.115f, 0.78f);
        detailDescScroll = descScrollGo.AddComponent<ScrollRect>();
        detailDescScroll.horizontal = false;
        detailDescScroll.vertical = true;
        detailDescScroll.movementType = ScrollRect.MovementType.Clamped;
        detailDescScroll.scrollSensitivity = 26f;

        GameObject descVp = CreateUiChild(descScrollGo.transform, "Viewport");
        RectTransform dvpRt = descVp.GetComponent<RectTransform>();
        StretchFull(dvpRt, 0f, 0f);
        Image dvpImg = descVp.AddComponent<Image>();
        dvpImg.color = new Color(0f, 0f, 0f, 0f);
        descVp.AddComponent<RectMask2D>();
        detailDescScroll.viewport = dvpRt;

        GameObject descContent = CreateUiChild(descVp.transform, "Content");
        RectTransform dcRt = descContent.GetComponent<RectTransform>();
        dcRt.anchorMin = new Vector2(0f, 1f);
        dcRt.anchorMax = new Vector2(1f, 1f);
        dcRt.pivot = new Vector2(0.5f, 1f);
        dcRt.offsetMin = Vector2.zero;
        dcRt.offsetMax = Vector2.zero;

        VerticalLayoutGroup dvlg = descContent.AddComponent<VerticalLayoutGroup>();
        dvlg.padding = new RectOffset(16, 16, 14, 16);
        dvlg.childControlWidth = true;
        dvlg.childControlHeight = true;
        dvlg.childForceExpandWidth = true;
        dvlg.childForceExpandHeight = false;

        ContentSizeFitter dcsf = descContent.AddComponent<ContentSizeFitter>();
        dcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        detailDescScroll.content = dcRt;

        detailDescText = CreateText(descContent.transform, "BodyText", "", 22f, new Color(0.95f, 0.97f, 1.00f, 1f), TextAlignmentOptions.TopLeft, bodyFont, null);
        detailDescText.fontStyle = FontStyles.Bold;
        detailDescText.textWrappingMode = TextWrappingModes.Normal;
        detailDescText.lineSpacing = 8f;

        // 4. Bottom "Possible Drops / Related Items" Clickable Strip
        relatedStripRoot = CreateUiChild(detailInner.transform, "RelatedItemsStrip");
        RectTransform relRt = relatedStripRoot.GetComponent<RectTransform>();
        relRt.anchorMin = new Vector2(0f, 0f);
        relRt.anchorMax = new Vector2(1f, 0f);
        relRt.pivot = new Vector2(0.5f, 0f);
        relRt.offsetMin = Vector2.zero;
        relRt.offsetMax = new Vector2(0f, 112f);

        relatedHeaderText = CreateText(relatedStripRoot.transform, "RelatedHeader", "POSSIBLE DROPS", 18f, new Color(1.00f, 0.88f, 0.44f, 1f), TextAlignmentOptions.MidlineLeft, bodyFont, null);
        relatedHeaderText.fontStyle = FontStyles.Bold;
        RectTransform rhRt = relatedHeaderText.rectTransform;
        rhRt.anchorMin = new Vector2(0f, 1f);
        rhRt.anchorMax = new Vector2(1f, 1f);
        rhRt.pivot = new Vector2(0.5f, 1f);
        rhRt.offsetMin = new Vector2(2f, -26f);
        rhRt.offsetMax = new Vector2(-2f, 0f);

        GameObject rowGo = CreateUiChild(relatedStripRoot.transform, "RelatedRow");
        RectTransform rrRt = rowGo.GetComponent<RectTransform>();
        rrRt.anchorMin = new Vector2(0f, 0f);
        rrRt.anchorMax = new Vector2(1f, 1f);
        rrRt.offsetMin = Vector2.zero;
        rrRt.offsetMax = new Vector2(0f, -28f);

        HorizontalLayoutGroup hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        relatedRowContent = rowGo.transform;
    }

    private void UpdateResponsiveGridCellSize()
    {
        if (cardGrid == null || gridViewportRect == null) return;
        float availW = gridViewportRect.rect.width;
        if (availW < 200f) availW = 486f;
        float pad = cardGrid.padding.left + cardGrid.padding.right;
        float spacing = cardGrid.spacing.x * 2f;
        float cellW = Mathf.Clamp(Mathf.Floor((availW - pad - spacing) / 3f), 116f, 174f);
        float cellH = Mathf.Round(cellW * 1.12f);
        cardGrid.cellSize = new Vector2(cellW, cellH);
    }

    // =========================================================================
    // CARD GRID RENDERING, TIGHT SPRITE AUTO-FIT & CLEAN SELECTION
    // =========================================================================

    private void RenderCardGrid()
    {
        if (gridContent == null) return;

        while (cardPool.Count < activeEntries.Count)
            cardPool.Add(CreateCardWidget(gridContent, cardPool.Count));

        for (int i = 0; i < cardPool.Count; i++)
        {
            CardWidget cw = cardPool[i];
            if (i >= activeEntries.Count)
            {
                cw.root.SetActive(false);
                continue;
            }

            CodexEntry entry = activeEntries[i];
            cw.root.SetActive(true);
            cw.captionText.text = entry.cardLabel;

            Color ac = entry.accentColor;
            cw.wellImg.color = new Color(ac.r * 0.44f, ac.g * 0.44f, ac.b * 0.44f, 0.84f);

            if (entry.icon != null)
            {
                cw.iconImg.sprite = entry.icon;
                cw.iconImg.color = entry.iconTint;
                cw.iconImg.enabled = true;
                FitSpriteTightlyInMask(cw.iconImg, entry.icon);
            }
            else
            {
                cw.iconImg.sprite = null;
                cw.iconImg.enabled = false;
            }

            int captured = i;
            cw.button.onClick.RemoveAllListeners();
            cw.button.onClick.AddListener(() => SelectEntry(captured, playClick: true));
        }
    }

    private void SelectEntry(int index, bool playClick)
    {
        if (index < 0 || index >= activeEntries.Count) return;
        selectedIndex = index;
        if (playClick && SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        for (int i = 0; i < activeEntries.Count && i < cardPool.Count; i++)
        {
            bool isSel = i == selectedIndex;
            cardPool[i].frameImg.color = isSel ? SelectedCardFrameTint : NormalCardFrameTint;
            cardPool[i].selectRim.SetActive(isSel);
            cardPool[i].root.transform.localScale = isSel ? new Vector3(1.03f, 1.03f, 1f) : Vector3.one;
        }

        PopulateDetailPane(activeEntries[selectedIndex]);
    }

    private void PopulateDetailPane(CodexEntry e)
    {
        if (e == null) { ClearDetailPane(); return; }

        if (detailTitleText != null)
        {
            detailTitleText.text = e.title.ToUpperInvariant();
            detailTitleText.color = e.titleColor;
        }

        if (detailBadgeText != null)
            detailBadgeText.text = e.badgeLine ?? "";

        if (detailRarityWell != null)
        {
            Color ac = e.accentColor;
            detailRarityWell.color = new Color(ac.r * 0.46f, ac.g * 0.46f, ac.b * 0.46f, 0.88f);
        }

        if (detailIconImage != null)
        {
            detailIconImage.sprite = e.icon;
            detailIconImage.enabled = e.icon != null;
            detailIconImage.color = e.iconTint;
            if (e.icon != null) FitSpriteTightlyInMask(detailIconImage, e.icon);
        }

        bool hasStats = !string.IsNullOrWhiteSpace(e.statsSummary);
        if (detailStatsBox != null) detailStatsBox.SetActive(hasStats);
        if (detailStatsText != null) detailStatsText.text = hasStats ? e.statsSummary : "";

        bool hasRelated = e.relatedLinks != null && e.relatedLinks.Count > 0;
        if (relatedStripRoot != null) relatedStripRoot.SetActive(hasRelated);

        if (detailDescScroll != null)
        {
            RectTransform dsRt = detailDescScroll.GetComponent<RectTransform>();
            dsRt.offsetMin = new Vector2(0f, hasRelated ? 118f : 4f);
            dsRt.offsetMax = new Vector2(0f, hasStats ? -220f : -128f);
        }

        if (detailDescText != null)
            detailDescText.text = e.description ?? "";

        if (hasRelated)
        {
            if (relatedHeaderText != null)
                relatedHeaderText.text = string.IsNullOrWhiteSpace(e.relatedHeader) ? "RELATED ITEMS" : e.relatedHeader;

            RenderRelatedStrip(e.relatedLinks);
        }

        if (detailDescScroll != null)
        {
            Canvas.ForceUpdateCanvases();
            detailDescScroll.verticalNormalizedPosition = 1f;
        }
    }

    private void ClearDetailPane()
    {
        if (detailTitleText != null) detailTitleText.text = "";
        if (detailBadgeText != null) detailBadgeText.text = "";
        if (detailStatsText != null) detailStatsText.text = "";
        if (detailDescText != null) detailDescText.text = "";
        if (detailIconImage != null) detailIconImage.enabled = false;
        if (relatedStripRoot != null) relatedStripRoot.SetActive(false);
    }

    private void RenderRelatedStrip(List<RelatedLink> links)
    {
        if (relatedRowContent == null) return;

        int maxChips = Mathf.Min(links.Count, 6);
        while (relatedPool.Count < maxChips)
            relatedPool.Add(CreateRelatedChip(relatedRowContent, relatedPool.Count));

        for (int i = 0; i < relatedPool.Count; i++)
        {
            RelatedChipWidget chip = relatedPool[i];
            if (i >= maxChips)
            {
                chip.root.SetActive(false);
                continue;
            }

            RelatedLink lk = links[i];
            chip.root.SetActive(true);
            Color ac = lk.accentColor;
            chip.wellImg.color = new Color(ac.r * 0.45f, ac.g * 0.45f, ac.b * 0.45f, 0.84f);
            chip.iconImg.sprite = lk.icon;
            chip.iconImg.enabled = lk.icon != null;
            if (lk.icon != null) FitSpriteTightlyInMask(chip.iconImg, lk.icon);
            chip.labelText.text = lk.label ?? "";

            GuideSection targetSec = lk.targetSection;
            string targetId = lk.targetEntryId;
            chip.button.onClick.RemoveAllListeners();
            chip.button.onClick.AddListener(() => JumpToEntry(targetSec, targetId));
        }
    }

    /// <summary>
    /// Uses Unity's tight-mesh Sprite.vertices (works in Editor & Standalone builds without isReadable)
    /// to automatically zoom heavily padded sprites (BlueWarrior, NPCs, Torch Goblin, Wood, Gold) so
    /// every character and item fills its Codex card cleanly!
    /// </summary>
    private static void FitSpriteTightlyInMask(Image iconImg, Sprite sp)
    {
        if (iconImg == null) return;
        RectTransform rt = iconImg.rectTransform;
        rt.localScale = Vector3.one;
        rt.anchoredPosition = Vector2.zero;

        if (sp == null) return;
        Vector2[] verts = sp.vertices;
        Bounds b = sp.bounds;
        if (verts == null || verts.Length < 3 || b.size.x <= 0.0001f || b.size.y <= 0.0001f)
            return;

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector2 v = verts[i];
            if (v.x < minX) minX = v.x;
            if (v.x > maxX) maxX = v.x;
            if (v.y < minY) minY = v.y;
            if (v.y > maxY) maxY = v.y;
        }

        float fillX = (maxX - minX) / b.size.x;
        float fillY = (maxY - minY) / b.size.y;
        float fillMax = Mathf.Max(fillX, fillY);

        if (fillMax > 0.08f && fillMax < 0.84f)
        {
            float zoom = Mathf.Clamp(0.88f / fillMax, 1f, 2.75f);
            rt.localScale = new Vector3(zoom, zoom, 1f);

            // Re-center based on tight content center relative to full sprite bounds center
            float normDx = ((minX + maxX) * 0.5f - b.center.x) / b.size.x;
            float normDy = ((minY + maxY) * 0.5f - b.center.y) / b.size.y;
            Rect parentRect = rt.parent is RectTransform prt ? prt.rect : new Rect(0, 0, 100, 100);
            float baseW = Mathf.Max(40f, parentRect.width);
            float baseH = Mathf.Max(40f, parentRect.height);
            rt.anchoredPosition = new Vector2(-normDx * baseW * zoom, -normDy * baseH * zoom);
        }
    }

    private CardWidget CreateCardWidget(Transform parent, int index)
    {
        GameObject root = CreateUiChild(parent, "CodexCard_" + index);
        Image frameImg = root.AddComponent<Image>();
        // High ppuMultiplier (7.2f) makes BackingUI_0's riveted wooden border sleek & thin (~9px)!
        ApplySlotFrameSprite(frameImg, NormalCardFrameTint, ppuMultiplier: 7.2f);

        Button btn = root.AddComponent<Button>();
        btn.targetGraphic = frameImg;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.00f, 0.96f, 0.86f, 1f);
        cb.pressedColor = new Color(0.86f, 0.84f, 0.80f, 1f);
        btn.colors = cb;

        // Inner rarity/tier well strictly inside the thin wood border (NEVER cuts border!)
        GameObject wellGo = CreateUiChild(root.transform, "Well");
        StretchFull(wellGo.GetComponent<RectTransform>(), 11f, 11f);
        Image wellImg = wellGo.AddComponent<Image>();
        wellImg.color = DefaultWellColor;
        wellImg.raycastTarget = false;

        // Crisp 2.5px hollow golden selection rim (4 thin strips, ZERO yellow wash over the icon!)
        GameObject selRim = CreateHollowBorderRim(root.transform, "SelectedRim", inset: 10f, thickness: 3f, new Color(1.00f, 0.88f, 0.34f, 1f));
        selRim.SetActive(false);

        // Clipped Icon Box strictly inside well & above caption bar
        GameObject icClip = CreateUiChild(root.transform, "IconClip");
        RectTransform icClipRt = icClip.GetComponent<RectTransform>();
        icClipRt.anchorMin = Vector2.zero;
        icClipRt.anchorMax = Vector2.one;
        icClipRt.offsetMin = new Vector2(15f, 40f);
        icClipRt.offsetMax = new Vector2(-15f, -15f);
        icClip.AddComponent<RectMask2D>();

        GameObject icGo = CreateUiChild(icClip.transform, "Icon");
        StretchFull(icGo.GetComponent<RectTransform>(), 0f, 0f);
        Image iconImg = icGo.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // Bottom Caption Bar strictly inside well (never overlaps border!)
        GameObject capBgGo = CreateUiChild(root.transform, "CaptionBar");
        RectTransform capRt = capBgGo.GetComponent<RectTransform>();
        capRt.anchorMin = new Vector2(0f, 0f);
        capRt.anchorMax = new Vector2(1f, 0f);
        capRt.pivot = new Vector2(0.5f, 0f);
        capRt.offsetMin = new Vector2(11f, 11f);
        capRt.offsetMax = new Vector2(-11f, 39f);
        Image capBg = capBgGo.AddComponent<Image>();
        capBg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);
        capBg.raycastTarget = false;

        TMP_Text capTxt = CreateText(capBgGo.transform, "Caption", "", 17f, Color.white, TextAlignmentOptions.Center, bodyFont, null);
        capTxt.fontStyle = FontStyles.Bold;
        capTxt.enableAutoSizing = true;
        capTxt.fontSizeMin = 12f;
        capTxt.fontSizeMax = 17f;
        capTxt.textWrappingMode = TextWrappingModes.NoWrap;
        capTxt.overflowMode = TextOverflowModes.Truncate;
        StretchFull(capTxt.rectTransform, 4f, 1f);

        return new CardWidget
        {
            root = root,
            button = btn,
            frameImg = frameImg,
            wellImg = wellImg,
            iconImg = iconImg,
            selectRim = selRim,
            captionText = capTxt
        };
    }

    private RelatedChipWidget CreateRelatedChip(Transform parent, int index)
    {
        GameObject root = CreateUiChild(parent, "RelatedChip_" + index);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(78f, 78f);

        Image frameImg = root.AddComponent<Image>();
        ApplySlotFrameSprite(frameImg, Color.white, ppuMultiplier: 10.5f);

        Button btn = root.AddComponent<Button>();
        btn.targetGraphic = frameImg;

        GameObject wellGo = CreateUiChild(root.transform, "Well");
        StretchFull(wellGo.GetComponent<RectTransform>(), 8f, 8f);
        Image wellImg = wellGo.AddComponent<Image>();
        wellImg.color = DefaultWellColor;
        wellImg.raycastTarget = false;

        GameObject icClip = CreateUiChild(root.transform, "IconClip");
        RectTransform icRt = icClip.GetComponent<RectTransform>();
        icRt.anchorMin = Vector2.zero;
        icRt.anchorMax = Vector2.one;
        icRt.offsetMin = new Vector2(10f, 24f);
        icRt.offsetMax = new Vector2(-10f, -10f);
        icClip.AddComponent<RectMask2D>();

        GameObject icGo = CreateUiChild(icClip.transform, "Icon");
        StretchFull(icGo.GetComponent<RectTransform>(), 0f, 0f);
        Image iconImg = icGo.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        GameObject lblBg = CreateUiChild(root.transform, "LblBar");
        RectTransform lbRt = lblBg.GetComponent<RectTransform>();
        lbRt.anchorMin = new Vector2(0f, 0f);
        lbRt.anchorMax = new Vector2(1f, 0f);
        lbRt.pivot = new Vector2(0.5f, 0f);
        lbRt.offsetMin = new Vector2(8f, 8f);
        lbRt.offsetMax = new Vector2(-8f, 24f);
        Image lbImg = lblBg.AddComponent<Image>();
        lbImg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);
        lbImg.raycastTarget = false;

        TMP_Text lbl = CreateText(lblBg.transform, "Label", "", 12f, Color.white, TextAlignmentOptions.Center, bodyFont, null);
        lbl.fontStyle = FontStyles.Bold;
        lbl.enableAutoSizing = true;
        lbl.fontSizeMin = 9f;
        lbl.fontSizeMax = 12f;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        lbl.overflowMode = TextOverflowModes.Truncate;
        StretchFull(lbl.rectTransform, 2f, 0f);

        return new RelatedChipWidget
        {
            root = root,
            button = btn,
            wellImg = wellImg,
            iconImg = iconImg,
            labelText = lbl
        };
    }

    private static GameObject CreateHollowBorderRim(Transform parent, string name, float inset, float thickness, Color col)
    {
        GameObject rim = CreateUiChild(parent, name);
        StretchFull(rim.GetComponent<RectTransform>(), inset, inset);

        AddRimEdge(rim.transform, "Top",    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -thickness), Vector2.zero, col);
        AddRimEdge(rim.transform, "Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, thickness), col);
        AddRimEdge(rim.transform, "Left",   new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(thickness, 0), col);
        AddRimEdge(rim.transform, "Right",  new Vector2(1, 0), new Vector2(1, 1), new Vector2(-thickness, 0), Vector2.zero, col);
        return rim;
    }

    private static void AddRimEdge(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
    {
        GameObject e = CreateUiChild(parent, name);
        RectTransform rt = e.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        Image img = e.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
    }

    // =========================================================================
    // 7-CATEGORY DATA BUILDERS
    // =========================================================================

    private void BuildEntriesForSection(GuideSection section, List<CodexEntry> list)
    {
        list.Clear();
        SaveAssetRegistry reg = SaveAssetRegistry.Load();

        switch (section)
        {
            case GuideSection.Controls:       BuildBasicsEntries(reg, list); break;
            case GuideSection.Combat:         BuildCombatAndMagicEntries(reg, list); break;
            case GuideSection.Magic:          BuildArmoryEntries(reg, list); break;
            case GuideSection.Quests:         BuildItemsEntries(reg, list); break;
            case GuideSection.BagAndShop:     BuildWorldAndNpcEntries(reg, list); break;
            case GuideSection.Bestiary:       BuildBestiaryEntries(reg, list); break;
            case GuideSection.QuestsAndLevel: BuildQuestsAndLevelEntries(reg, list); break;
        }
    }

    private void BuildBasicsEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        list.Add(new CodexEntry
        {
            id = "basics_move",
            cardLabel = "Movement",
            title = "Movement & Exploration",
            badgeLine = "CONTROLS  |  KEYBOARD & MOBILE",
            statsSummary = "<color=#8CE8FF>Move:</color> W A S D / Arrow Keys   |   <color=#8CE8FF>Mobile:</color> Left Joystick",
            description =
                "Explore all 7 islands connected by wooden bridges and coastal yellow beaches.\n\n" +
                "<color=#FFD966>Elevation & Stairs:</color> Walk up stone stairways to reach elevated plateaus. Unstaired stone cliffs are solid mountains.\n\n" +
                "<color=#FFD966>Safe Exploration:</color> Every beach shoreline and river bank is sealed so you can roam coastlines freely without falling into the ocean.",
            icon = cachedPlayerSprite,
            accentColor = new Color(0.28f, 0.72f, 1.00f, 1f),
            relatedHeader = "EXPLORE WORLD",
            relatedLinks = new List<RelatedLink>
            {
                new RelatedLink { label = "Waypoints", icon = cachedWaypointUnlockedSprite ?? cachedWaypointLockedSprite, accentColor = UnlockedBlueWell, targetSection = GuideSection.BagAndShop, targetEntryId = "world_waypoints" },
                new RelatedLink { label = "Shops", icon = cachedShopSprite, accentColor = new Color(1.00f, 0.82f, 0.36f, 1f), targetSection = GuideSection.BagAndShop, targetEntryId = "world_shops" }
            }
        });

        list.Add(new CodexEntry
        {
            id = "basics_interact",
            cardLabel = "Interact [F]",
            title = "Unified Interact [F]",
            badgeLine = "CONTROLS  |  NPCS, SHOPS & WAYPOINTS",
            statsSummary = "<color=#8CE8FF>Key:</color> F (or tap on-screen prompt)   |   <color=#8CE8FF>Close:</color> Esc",
            description =
                "Press <color=#8CE8FF>F</color> whenever a prompt appears near an interactive character or structure:\n\n" +
                "  - <color=#FFFFFF>Villagers & Quest Givers:</color> Talk, accept quests, and turn in completed objectives.\n" +
                "  - <color=#FFFFFF>Buy-Only Shops:</color> Purchase regional weapons, armor, and 5-minute buff brews.\n" +
                "  - <color=#FFFFFF>Merchants (Tolan & Corin):</color> Bulk-sell surplus materials & extra gear for Gold.\n" +
                "  - <color=#FFFFFF>Teleport Waypoints:</color> Unlock and fast-travel between discovered islands.",
            icon = cachedNpcSprite ?? cachedShopSprite ?? cachedPlayerSprite,
            accentColor = new Color(0.95f, 0.80f, 0.34f, 1f),
            relatedHeader = "KEY DESTINATIONS",
            relatedLinks = new List<RelatedLink>
            {
                new RelatedLink { label = "Merchants", icon = cachedMerchantSprite ?? ResolveItemSprite(reg, "GoldBag"), accentColor = new Color(0.32f, 0.90f, 0.56f, 1f), targetSection = GuideSection.BagAndShop, targetEntryId = "world_merchants" },
                new RelatedLink { label = "Quests", icon = cachedExpStarSprite, accentColor = new Color(1.00f, 0.86f, 0.36f, 1f), targetSection = GuideSection.QuestsAndLevel, targetEntryId = "ql_story" }
            }
        });

        list.Add(new CodexEntry
        {
            id = "basics_combat",
            cardLabel = "Attack & Swap",
            title = "Attack, Weapons & Magic",
            badgeLine = "CONTROLS  |  COMBAT HOTKEYS",
            statsSummary = "<color=#8CE8FF>Attack:</color> Space   |   <color=#8CE8FF>Weapons:</color> 1 / 2 / 3   |   <color=#FF9966>Magic:</color> Q / E / R",
            description =
                "Switch seamlessly between three weapon styles and three active spells in real time:\n\n" +
                "  - <color=#FFFFFF>[1] Sword</color> (Starter)  |  <color=#FFFFFF>[2] Bow</color> & <color=#FFFFFF>[3] Spear</color> (Unlock in Skill Tree [K]).\n" +
                "  - <color=#FF7838>[Q] Fireball</color>  |  <color=#7CE8FF>[E] Ice Shard</color>  |  <color=#FFF070>[R] Thunder Drop</color>.\n" +
                "  - Landing weapon hits restores <color=#7CE8FF>Combat Energy</color> to fuel your spells.",
            icon = ResolveItemSprite(reg, "IronSword") ?? ResolveSilhouette(EquipmentSlotType.Sword),
            accentColor = new Color(1.00f, 0.48f, 0.32f, 1f),
            relatedHeader = "COMBAT GUIDES",
            relatedLinks = new List<RelatedLink>
            {
                new RelatedLink { label = "Sword", icon = ResolveSilhouette(EquipmentSlotType.Sword) ?? ResolveItemSprite(reg, "IronSword"), accentColor = new Color(0.86f, 0.88f, 0.94f, 1f), targetSection = GuideSection.Combat, targetEntryId = "cm_sword" },
                new RelatedLink { label = "Fire [Q]", icon = ResolveSkillSprite(SkillCategory.FireMagic), accentColor = new Color(1.00f, 0.46f, 0.22f, 1f), targetSection = GuideSection.Combat, targetEntryId = "cm_fire" }
            }
        });

        list.Add(new CodexEntry
        {
            id = "basics_quickuse",
            cardLabel = "Quick-Use [V]",
            title = "Quick-Use Consumable (NRE)",
            badgeLine = "CONTROLS  |  INSTANT HEAL & BUFFS",
            statsSummary = "<color=#8CE8FF>Tap V:</color> Consume Pinned Item   |   <color=#8CE8FF>Hold 0.35s:</color> Swap Slot",
            description =
                "Pin your favorite potion or food directly from the Bag Inspector (<color=#8CE8FF>PIN TO NRE</color>) so you can heal mid-fight without opening menus.\n\n" +
                "<color=#FFD966>Healing Scaling:</color> Potions and cooked food restore <color=#6EFF9A>Flat HP + % of your Base Max Health</color>, staying useful at higher levels.\n\n" +
                "<color=#FFD966>Cooldown Ring:</color> A radial cooldown drains around the slot after consuming.",
            icon = ResolveItemSprite(reg, "HealthPotion") ?? ResolveItemSprite(reg, "Steak"),
            accentColor = new Color(0.28f, 0.88f, 0.48f, 1f),
            relatedHeader = "POPULAR CONSUMABLES",
            relatedLinks = BuildItemLinks(reg, new[] { "HealthPotion", "Steak", "VitalityBrew" })
        });

        list.Add(new CodexEntry
        {
            id = "basics_menus",
            cardLabel = "Menus & Map",
            title = "Menus, Hotkeys & Tracking",
            badgeLine = "NAVIGATION  |  ALL GAME WINDOWS",
            statsSummary = "<color=#8CE8FF>B/I</color> Bag  |  <color=#8CE8FF>K</color> Skills  |  <color=#8CE8FF>C</color> Stats  |  <color=#8CE8FF>J</color> Quests  |  <color=#8CE8FF>M</color> Map  |  <color=#8CE8FF>H</color> Guide",
            description =
                "All major windows pause the world cleanly while open:\n\n" +
                "  - <color=#8CE8FF>B or I:</color> 144-slot 4-tab Bag, Copy Merge enhancement & 8 Equipped slots.\n" +
                "  - <color=#8CE8FF>K:</color> Skill Tree (spend Skill Points on Weapons, Magic, HP & Crit).\n" +
                "  - <color=#8CE8FF>C:</color> Character Stats (Core stats, Magic ranks & live UTC buff timers).\n" +
                "  - <color=#8CE8FF>J & M:</color> Quest Log with live golden Smart A* bridge trail on the World Map.\n" +
                "  - <color=#8CE8FF>Esc:</color> Close active menu or open Settings (Audio Mixer, Gameplay, Save).",
            icon = ResolveItemSprite(reg, "GoldBag") ?? cachedExpStarSprite,
            accentColor = new Color(0.84f, 0.64f, 1.00f, 1f)
        });

        list.Add(new CodexEntry
        {
            id = "basics_save",
            cardLabel = "Save & Audio",
            title = "World Save v2 & Audio Mixer",
            badgeLine = "SYSTEM  |  PERSISTENCE & SETTINGS",
            statsSummary = "<color=#6EFF9A>World Save v2:</color> JSON Progress   |   <color=#7CE8FF>Audio Mixer:</color> 38 Live Channels",
            description =
                "<color=#FFD966>Two-Layer Save System:</color>\n" +
                "  - Gameplay progress (Bag, Equipped gear, Merge levels, Quests, Level Trials, Waypoints, Discovered Islands, UTC buff timers & Merchant daily caps) saves to JSON via <color=#8CE8FF>Settings -> System -> Save Game</color>.\n" +
                "  - Audio volumes, Mute toggles, and all <color=#7CE8FF>38 SFX Mixer channels</color> (under Settings -> Audio -> MORE AUDIO) persist separately in PlayerPrefs so your mix survives New Game / Reset.",
            icon = cachedExpStarSprite ?? cachedWaypointLockedSprite,
            accentColor = new Color(0.45f, 0.90f, 0.78f, 1f)
        });
    }

    private void BuildCombatAndMagicEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        int fireR = StatsManager.instance != null ? Mathf.Max(0, StatsManager.instance.fireMagicRank) : 0;
        int iceR = StatsManager.instance != null ? Mathf.Max(0, StatsManager.instance.iceMagicRank) : 0;
        int thunR = StatsManager.instance != null ? Mathf.Max(0, StatsManager.instance.thunderMagicRank) : 0;
        int poisR = StatsManager.instance != null ? Mathf.Max(0, StatsManager.instance.poisonSkillRank) : 0;

        list.Add(new CodexEntry
        {
            id = "cm_sword",
            cardLabel = "Sword [1]",
            title = "Sword Combat Style [1]",
            badgeLine = "WEAPON STYLE  |  MELEE SLASH  |  STARTER",
            statsSummary = "<color=#7CE8FF>Energy Gain:</color> +14 Energy / hit   |   <color=#FFD966>Stats:</color> Active Weapon + All 5 Gear",
            description =
                "Fast close-range melee slashes unlocked from Level 1. Ideal for building Combat Energy quickly and pressuring Torch Goblins.\n\n" +
                "<color=#FFD966>Active Weapon Rule:</color> Only the weapon currently equipped in your active hand contributes weapon stats, while all 5 Gear slots (Crest, Bracers, Boots, Armour, Crown) apply continuously.",
            icon = ResolveItemSprite(reg, "IronSword") ?? ResolveSilhouette(EquipmentSlotType.Sword),
            accentColor = new Color(0.76f, 0.84f, 0.94f, 1f),
            relatedHeader = "SWORDS IN ARMORY",
            relatedLinks = BuildItemLinks(reg, new[] { "IronSword", "MilitiaBroadsword", "CorsairsSabre" })
        });

        list.Add(new CodexEntry
        {
            id = "cm_bow",
            cardLabel = "Bow [2]",
            title = "Bow Combat Style [2]",
            badgeLine = "WEAPON STYLE  |  RANGED ARROWS  |  UNLOCK IN [K]",
            statsSummary = "<color=#7CE8FF>Energy Gain:</color> +10 Energy / hit   |   <color=#6EFF9A>Range:</color> Fires cleanly across rivers",
            description =
                "Unlock the Bow node in the <color=#8CE8FF>Skill Tree [K]</color> to loose rapid ranged arrows.\n\n" +
                "<color=#FFD966>Tactical Edge:</color> Great for tagging kiting enemies, poking Elites safely between swings, and chipping bosses while preserving HP.",
            icon = ResolveSkillSprite(SkillCategory.UnlockBow, EquipmentSlotType.Bow),
            accentColor = new Color(0.36f, 0.86f, 0.56f, 1f),
            relatedHeader = "BOWS IN ARMORY",
            relatedLinks = BuildItemLinks(reg, new[] { "HuntersShortbow", "OakwoodLongbow", "RecurveWarbow" })
        });

        list.Add(new CodexEntry
        {
            id = "cm_spear",
            cardLabel = "Spear [3]",
            title = "Spear Combat Style [3]",
            badgeLine = "WEAPON STYLE  |  EXTENDED REACH  |  UNLOCK IN [K]",
            statsSummary = "<color=#7CE8FF>Energy Gain:</color> +14 Energy / hit   |   <color=#FFD966>Reach:</color> Extended melee thrust",
            description =
                "Unlock the Spear node in the <color=#8CE8FF>Skill Tree [K]</color> for extended-reach thrusts that hit enemies from outside goblin torch swing range while still generating full melee Combat Energy.",
            icon = ResolveSkillSprite(SkillCategory.UnlockSpear, EquipmentSlotType.Spear),
            accentColor = new Color(0.45f, 0.72f, 1.00f, 1f),
            relatedHeader = "SPEARS IN ARMORY",
            relatedLinks = BuildItemLinks(reg, new[] { "AshwoodSpear", "GuardsHalberd", "TridentPike" })
        });

        SkillManager.GetFireStats(Mathf.Max(1, fireR), out int fDmg, out float fCd, out float fAoe);
        SkillManager.GetFireStats(15, out int fMaxDmg, out float fMaxCd, out float fMaxAoe);
        list.Add(new CodexEntry
        {
            id = "cm_fire",
            cardLabel = "Fireball [Q]",
            title = "Fireball [Q]",
            badgeLine = fireR > 0 ? $"ACTIVE MAGIC  |  YOUR RANK: LV.{fireR}/15" : "ACTIVE MAGIC  |  UNLOCK IN SKILL TREE [K]",
            statsSummary = $"<color=#FF7838>Cost:</color> 35 Energy  |  <color=#FFD966>DMG:</color> {(fireR > 0 ? fDmg : 15)} -> {fMaxDmg} AOE  |  <color=#8CE8FF>CD:</color> {fCd:0.#}s -> {fMaxCd:0.#}s",
            description =
                $"Launches an explosive fireball that detonates on impact, dealing heavy area-of-effect Fire damage in a <color=#FF9966>{fAoe:0.0}u -> {fMaxAoe:0.0}u</color> blast radius.\n\n" +
                "<color=#FFD966>Upgrade Costs:</color> Stage 1 (Lv.1-5) = 1 SP/rank, Stage 2 (Lv.6-10) = 3 SP/rank, Stage 3 (Lv.11-15) = 6 SP/rank.",
            icon = ResolveSkillSprite(SkillCategory.FireMagic),
            accentColor = new Color(1.00f, 0.44f, 0.18f, 1f),
            titleColor = new Color(1.00f, 0.56f, 0.28f, 1f)
        });

        SkillManager.GetIceStats(Mathf.Max(1, iceR), out int iDmg, out float iFrz, out int iChl, out float iCd, out float iAoe);
        SkillManager.GetIceStats(15, out int iMaxDmg, out float iMaxFrz, out int iMaxChl, out _, out _);
        list.Add(new CodexEntry
        {
            id = "cm_ice",
            cardLabel = "Ice Shard [E]",
            title = "Ice Shard [E]",
            badgeLine = iceR > 0 ? $"ACTIVE MAGIC  |  YOUR RANK: LV.{iceR}/15" : "ACTIVE MAGIC  |  UNLOCK IN SKILL TREE [K]",
            statsSummary = $"<color=#7CE8FF>Cost:</color> 40 Energy  |  <color=#FFD966>DMG:</color> {iDmg}+{iChl}x3 -> {iMaxDmg}+{iMaxChl}x3  |  <color=#7CE8FF>Freeze:</color> {iFrz:0.##}s -> {iMaxFrz:0.##}s",
            description =
                $"Fires a glacial shard that bursts in a <color=#7CE8FF>{iAoe:0.0}u</color> radius, freezing Normal and Elite enemies solid while ticking bonus chill damage.\n\n" +
                "<color=#FF9E8A>Boss Note:</color> The Goblin Warlord Boss is Freeze & Stun Immune, but still takes full Ice impact & chill damage.",
            icon = ResolveSkillSprite(SkillCategory.IceMagic),
            accentColor = new Color(0.28f, 0.82f, 1.00f, 1f),
            titleColor = new Color(0.56f, 0.92f, 1.00f, 1f)
        });

        SkillManager.GetThunderStats(Mathf.Max(1, thunR), out int tDmg, out float tStn, out float tCd, out float tAoe);
        SkillManager.GetThunderStats(15, out int tMaxDmg, out float tMaxStn, out float tMaxCd, out _);
        list.Add(new CodexEntry
        {
            id = "cm_thunder",
            cardLabel = "Thunder [R]",
            title = "Thunder Drop [R]",
            badgeLine = thunR > 0 ? $"ACTIVE MAGIC  |  YOUR RANK: LV.{thunR}/15" : "ACTIVE MAGIC  |  UNLOCK IN SKILL TREE [K]",
            statsSummary = $"<color=#FFF070>Cost:</color> 45 Energy  |  <color=#FFD966>DMG:</color> {tDmg} -> {tMaxDmg} AOE  |  <color=#FFF070>Stun:</color> {tStn:0.##}s -> {tMaxStn:0.##}s",
            description =
                $"Calls down an instant lightning bolt that slams all nearby enemies in a <color=#FFF070>{tAoe:0.0}u</color> zone for massive shock damage and a reliable interrupt Stun.\n\n" +
                $"<color=#FFD966>Cooldown:</color> Scales from {tCd:0.#}s down to {tMaxCd:0.#}s at max rank.",
            icon = ResolveSkillSprite(SkillCategory.ThunderMagic),
            accentColor = new Color(1.00f, 0.88f, 0.24f, 1f),
            titleColor = new Color(1.00f, 0.94f, 0.44f, 1f)
        });

        SkillManager.GetPoisonStats(Mathf.Max(1, poisR), out int pDps, out float pDur, out float pLs, out float pIcd);
        SkillManager.GetPoisonStats(6, out int pMaxDps, out float pMaxDur, out float pMaxLs, out float pMaxIcd);
        list.Add(new CodexEntry
        {
            id = "cm_poison",
            cardLabel = "Poison",
            title = "Venom Strike (Passive)",
            badgeLine = poisR > 0 ? $"PASSIVE SKILL  |  YOUR RANK: LV.{poisR}/6" : "PASSIVE SKILL  |  0 ENERGY COST",
            statsSummary = $"<color=#CC78FF>DPS:</color> {pDps} -> {pMaxDps} x {pDur:0}-{pMaxDur:0}s  |  <color=#6EFF9A>Lifesteal:</color> {Mathf.RoundToInt(pLs * 100f)}% -> {Mathf.RoundToInt(pMaxLs * 100f)}%",
            description =
                "Your attacks automatically inflict a toxic venom splash with zero Combat Energy cost, healing you for a percentage of the poison damage dealt.\n\n" +
                $"<color=#FFD966>Internal Cooldown:</color> Improves from {pIcd:0}s down to {pMaxIcd:0}s at Rank 6.",
            icon = ResolveSkillSprite(SkillCategory.Poison),
            accentColor = new Color(0.76f, 0.36f, 0.96f, 1f),
            titleColor = new Color(0.84f, 0.56f, 1.00f, 1f)
        });

        list.Add(new CodexEntry
        {
            id = "cm_energy",
            cardLabel = "Energy & Def",
            title = "Combat Energy & Hybrid Defence",
            badgeLine = "CORE COMBAT MECHANICS  |  V2.1",
            statsSummary = "<color=#7CE8FF>Pool:</color> 100 Energy (+2/s)  |  <color=#6EFF9A>Kills:</color> +12 / +20 / +35 Energy",
            description =
                "<color=#FFD966>Shared Combat Energy:</color> Every spell draws from your 100-point blue Energy bar (1.25s cast lock). Stay aggressive with weapons to refill it quickly.\n\n" +
                "<color=#FFD966>Hybrid Defence:</color> Smoothly reduces both small hits and heavy Boss strikes (minimum 1 DMG).\n\n" +
                "<color=#FFD966>Damage Colors:</color> White = Physical | Gold = Crit | Orange = Fire | Cyan = Ice | Yellow = Thunder | Purple = Poison | Green = Heal.",
            icon = ResolveSkillSprite(SkillCategory.MaxHealth) ?? cachedExpStarSprite,
            accentColor = new Color(0.30f, 0.88f, 0.64f, 1f),
            relatedHeader = "LEVELING & SP GUIDE",
            relatedLinks = new List<RelatedLink>
            {
                new RelatedLink { label = "Leveling", icon = cachedExpStarSprite, accentColor = new Color(1.00f, 0.86f, 0.34f, 1f), targetSection = GuideSection.QuestsAndLevel, targetEntryId = "ql_leveling" }
            }
        });
    }

    private void BuildArmoryEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        if (reg == null || reg.items == null) return;
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        var equipList = new List<ItemSO>();
        for (int i = 0; i < reg.items.Count; i++)
        {
            ItemSO it = reg.items[i];
            if (it != null && it.IsEquippable) equipList.Add(it);
        }

        equipList.Sort((a, b) =>
        {
            int wCmp = (a.IsWeapon ? 0 : 1).CompareTo(b.IsWeapon ? 0 : 1);
            if (wCmp != 0) return wCmp;
            int sCmp = ((int)a.equipSlot).CompareTo((int)b.equipSlot);
            if (sCmp != 0) return sCmp;
            int rCmp = ((int)a.rarity).CompareTo((int)b.rarity);
            if (rCmp != 0) return rCmp;
            return string.Compare(a.itemName, b.itemName, StringComparison.OrdinalIgnoreCase);
        });

        for (int i = 0; i < equipList.Count; i++)
        {
            ItemSO it = equipList[i];
            int owned = inv != null ? inv.GetItemQuantity(it) : 0;
            bool isEquipped = EquipmentManager.Instance != null && EquipmentManager.Instance.GetEquipped(it.equipSlot) == it;
            string statusTag = isEquipped ? "<color=#6EFF9A>EQUIPPED</color>" : (owned > 0 ? $"<color=#8CE8FF>OWNED ({owned})</color>" : "<color=#9BA7B4>SHOP / DROP</color>");
            string region = string.IsNullOrWhiteSpace(it.regionTag) ? "Global" : it.regionTag;

            StringBuilder desc = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(it.itemDescription))
            {
                desc.AppendLine(it.itemDescription.Trim());
                desc.AppendLine();
            }
            desc.AppendLine("<color=#FFD966>Base Stats:</color>");
            desc.AppendLine(it.BuildStatsSummary(true, 0));
            desc.AppendLine();
            desc.AppendLine("<color=#6EFF9A>Copy Merge Enhancement:</color> Merge duplicate copies in your Bag for +5% ALL stats per merge up to <color=#FFD966>+19 (+100% MAX)</color>. Reaching <color=#FFD966>+15</color> ascends Rarity by +1 tier!");
            desc.Append($"<color=#8CE8FF>Economy:</color> Buy {it.buyPrice}G  |  Merchant Sell {it.EffectiveSellPrice}G (<color=#6EFF9A>No Daily Cap</color>)");

            list.Add(new CodexEntry
            {
                id = SaveAssetRegistry.GetItemKey(it),
                cardLabel = ShortCardLabel(it.itemName),
                title = it.itemName,
                badgeLine = $"{it.GetRarityDisplayName()} {it.GetSlotDisplayName()}   |   {region.ToUpperInvariant()}   |   {statusTag}",
                statsSummary = it.BuildStatsSummary(true, 0).Replace("\n", "   |   "),
                description = desc.ToString(),
                icon = it.icon,
                accentColor = it.GetRarityColor(),
                titleColor = it.GetRarityColor(),
                relatedHeader = "WHERE TO BUY / SELL",
                relatedLinks = new List<RelatedLink>
                {
                    new RelatedLink { label = "Shops", icon = cachedShopSprite, accentColor = new Color(0.45f, 0.72f, 1.00f, 1f), targetSection = GuideSection.BagAndShop, targetEntryId = "world_shops" },
                    new RelatedLink { label = "Merchants", icon = cachedMerchantSprite ?? ResolveItemSprite(reg, "GoldBag"), accentColor = new Color(0.32f, 0.90f, 0.56f, 1f), targetSection = GuideSection.BagAndShop, targetEntryId = "world_merchants" }
                }
            });
        }
    }

    private void BuildItemsEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        if (reg == null || reg.items == null) return;
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        var itemList = new List<ItemSO>();
        for (int i = 0; i < reg.items.Count; i++)
        {
            ItemSO it = reg.items[i];
            if (it != null && !it.IsEquippable) itemList.Add(it);
        }

        itemList.Sort((a, b) =>
        {
            int cCmp = ((int)a.category).CompareTo((int)b.category);
            if (cCmp != 0) return cCmp;
            return string.Compare(a.itemName, b.itemName, StringComparison.OrdinalIgnoreCase);
        });

        for (int i = 0; i < itemList.Count; i++)
        {
            ItemSO it = itemList[i];
            int owned = inv != null ? inv.GetItemQuantity(it) : 0;
            string kindTag = it.isGold ? "CURRENCY" : it.GetSlotDisplayName();
            string ownedTag = it.isGold ? "CURRENCY" : $"IN BAG: {owned}";

            string statsLine;
            if (it.isGold)
                statsLine = "<color=#FFD966>Currency:</color> Spent at Hearthvale & Stormridge Shops";
            else if (it.category == ItemCategory.Consumable)
                statsLine = it.BuildStatsSummary(true, 0).Replace("\n", "   |   ") +
                            (it.EffectiveCooldown > 0f ? $"   |   <color=#8CE8FF>CD:</color> {it.EffectiveCooldown:0.#}s" : "");
            else
                statsLine = $"<color=#FFD966>Merchant Rate:</color> {it.EffectiveSellPrice}G each   |   <color=#8CE8FF>Global Cap:</color> 20G / Day";

            StringBuilder desc = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(it.itemDescription))
            {
                desc.AppendLine(it.itemDescription.Trim());
                desc.AppendLine();
            }
            if (it.isGold)
            {
                desc.Append("Collected from world Gold Bags, enemy drops, quests, and selling surplus items to Merchant Tolan or Merchant Corin.");
            }
            else if (it.category == ItemCategory.Consumable)
            {
                desc.AppendLine("<color=#FFD966>Effects:</color>");
                desc.AppendLine(it.BuildStatsSummary(true, 0));
                if (it.buyPrice > 0) desc.AppendLine($"\n<color=#8CE8FF>Shop Price:</color> {it.buyPrice}G");
                desc.Append("\nTip: Pin this item in your Bag Inspector to consume it anytime with <color=#8CE8FF>[V]</color>.");
            }
            else
            {
                desc.AppendLine($"Gathered across the islands or dropped by enemies. Sell surplus stacks to <color=#6EFF9A>Merchant Tolan</color> or <color=#6EFF9A>Merchant Corin</color> for <color=#FFD966>{it.EffectiveSellPrice}G</color> each (shared 20G/day global cap).");
                if (it.isQuestItem)
                    desc.Append("\n<color=#FFD966>Quest Protected:</color> Cannot be dropped or sold.");
            }

            list.Add(new CodexEntry
            {
                id = SaveAssetRegistry.GetItemKey(it),
                cardLabel = ShortCardLabel(it.itemName),
                title = it.itemName,
                badgeLine = $"{kindTag}   |   {it.GetRarityDisplayName()}   |   {ownedTag}",
                statsSummary = statsLine,
                description = desc.ToString(),
                icon = it.icon,
                accentColor = it.isGold ? new Color(1.00f, 0.84f, 0.20f, 1f) : it.GetRarityColor(),
                titleColor = it.isGold ? new Color(1.00f, 0.88f, 0.36f, 1f) : it.GetRarityColor()
            });
        }
    }

    private void BuildWorldAndNpcEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        LocationHistoryTracker locTracker = (GameManager.Instance != null && GameManager.Instance.LocationHistoryTracker != null)
            ? GameManager.Instance.LocationHistoryTracker
            : FindAnyObjectByType<LocationHistoryTracker>(FindObjectsInactive.Include);

        TeleportPoint[] allWps = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        int unlockedWpCount = 0;
        for (int w = 0; w < allWps.Length; w++)
            if (allWps[w] != null && allWps[w].IsUnlocked) unlockedWpCount++;

        // 1. All 7 Islands â€” turns GLOWING BLUE when discovered (or its waypoint is unlocked)!
        var islands = new (string id, string name, string role, string desc)[]
        {
            ("isl_hearthvale", "Hearthvale Crossing", "STARTING HUB  |  SHOP & MERCHANT TOLAN",
             "Central green heartland and starting respawn hub. Features Elder Maren, Hearthvale Buy-Only Shop, Merchant Tolan, and central bridges to every outer coast."),
            ("isl_sunwashed", "Sunwashed Sands", "NW COAST  |  WIDE GOLDEN BEACHES",
             "Sunlit northwestern island lined with wide accessible yellow sand beaches, Waypoint Tower, and coastal goblin scouting camps."),
            ("isl_windspire", "Windspire Isle", "NE ISLAND  |  NORTHERN SHORELINE",
             "Compact northeastern island bridged from Redfang Camp, home to traveler Rio and northern coastal foraging spots."),
            ("isl_redfang", "Redfang Camp", "EAST STRONGHOLD  |  BOSS ARENA",
             "Heavily fortified eastern island controlled by Torch Goblin warbands and the <color=#FF6B6B>Goblin Warlord Boss</color>. Unlock its Waypoint Tower for quick return runs."),
            ("isl_stormridge", "Stormridge", "SOUTH-CENTRAL  |  SHOP & MERCHANT CORIN",
             "Sprawling southern highland framed by massive unstaired stone mountain ridges. Houses Stormridge Shop (higher-tier gear), Merchant Corin, and a Waypoint Tower."),
            ("isl_skyreach", "Shattered Skyreach", "SE ISLE  |  ELITE GROUNDS",
             "Rugged southeastern outpost across the river from Stormridge, guarded by an <color=#FFD966>Elite Goblin</color> and stocked with gold bags and timber."),
            ("isl_tidewatch", "Tidewatch Port", "SW HARBOUR  |  ELITE GROUNDS",
             "Southwestern coastal port featuring terraced stone plateaus, a Waypoint Tower, Mira's escort route, and a patrolling <color=#FFD966>Elite Goblin</color>.")
        };

        for (int i = 0; i < islands.Length; i++)
        {
            var isl = islands[i];
            bool unlocked = IsIslandUnlocked(isl.name, reg, locTracker, allWps);
            string stateTag = unlocked ? "<color=#5CE1FF>DISCOVERED</color>" : "<color=#9BA7B4>UNDISCOVERED</color>";

            list.Add(new CodexEntry
            {
                id = isl.id,
                cardLabel = ShortCardLabel(isl.name),
                title = isl.name,
                badgeLine = $"ISLAND   |   {stateTag}   |   {isl.role}",
                statsSummary = unlocked
                    ? "<color=#5CE1FF>Status:</color> Discovered & Charted (+1 SP Feat)   |   <color=#8CE8FF>Map:</color> Press [M]"
                    : "<color=#9BA7B4>Status:</color> Not yet visited â€” travel here to earn +1 Exploration SP!",
                description = isl.desc + "\n\nUse <color=#8CE8FF>World Map [M]</color> to view all 7 islands, unlocked Waypoints, Shops, Merchants, and your active golden A* quest path.",
                icon = unlocked ? (cachedWaypointUnlockedSprite ?? cachedWaypointLockedSprite) : cachedWaypointLockedSprite,
                iconTint = unlocked ? UnlockedBlueIconTint : LockedGreyIconTint,
                accentColor = unlocked ? UnlockedBlueWell : LockedGreyWell,
                titleColor = unlocked ? new Color(0.45f, 0.88f, 1.00f, 1f) : new Color(0.84f, 0.86f, 0.90f, 1f)
            });
        }

        // 2. Waypoints summary card (turns BLUE once any waypoint is attuned)
        bool anyWpUnlocked = unlockedWpCount > 0;
        list.Add(new CodexEntry
        {
            id = "world_waypoints",
            cardLabel = $"Waypoints {unlockedWpCount}/{Mathf.Max(5, allWps.Length)}",
            title = "Teleport Waypoint Towers",
            badgeLine = anyWpUnlocked
                ? $"FAST TRAVEL   |   <color=#5CE1FF>{unlockedWpCount}/{Mathf.Max(5, allWps.Length)} ATTUNED</color>"
                : "FAST TRAVEL   |   <color=#9BA7B4>0 ATTUNED</color>",
            statsSummary = "<color=#6CEEFF>Unlock Bonus:</color> +1 Skill Point per Tower   |   <color=#8CE8FF>Travel:</color> Press [F] or World Map [M]",
            description =
                "Approach any inactive stone Waypoint Tower and press <color=#8CE8FF>[F]</color> to attune it.\n\n" +
                "Once unlocked, open the <color=#8CE8FF>World Map [M]</color> and click any active blue Waypoint to fast-travel instantaneously across islands.",
            icon = anyWpUnlocked ? (cachedWaypointUnlockedSprite ?? cachedWaypointLockedSprite) : cachedWaypointLockedSprite,
            iconTint = anyWpUnlocked ? UnlockedBlueIconTint : LockedGreyIconTint,
            accentColor = anyWpUnlocked ? UnlockedBlueWell : LockedGreyWell,
            titleColor = anyWpUnlocked ? new Color(0.45f, 0.88f, 1.00f, 1f) : Color.white
        });

        // 3. Buy-Only Shops (always blue once Hearthvale is visited)
        bool shopsUnlocked = IsIslandUnlocked("Hearthvale Crossing", reg, locTracker, allWps);
        list.Add(new CodexEntry
        {
            id = "world_shops",
            cardLabel = "Buy Shops",
            title = "Hearthvale & Stormridge Shops",
            badgeLine = shopsUnlocked ? "SERVICES  |  <color=#5CE1FF>UNLOCKED</color>  |  BUY-ONLY SHOPS" : "SERVICES  |  BUY-ONLY SHOPS",
            statsSummary = "<color=#FFD966>Stock:</color> Items, Weapons & Regional Gear   |   <color=#8CE8FF>Interact:</color> Press [F]",
            description =
                "Both village shops sell consumables, weapons, and armor organized into <color=#FFFFFF>ITEMS, WEAPONS, and GEAR</color> tabs. Click the <color=#7CE8FF>(i)</color> icon on any card to inspect full stats before buying.\n\n" +
                "Buy-only shops do not purchase items; visit Merchant Tolan or Merchant Corin to sell.",
            icon = cachedShopSprite ?? ResolveItemSprite(reg, "GoldBag"),
            accentColor = shopsUnlocked ? UnlockedBlueWell : LockedGreyWell,
            titleColor = shopsUnlocked ? new Color(0.55f, 0.90f, 1.00f, 1f) : Color.white,
            relatedHeader = "FEATURED GEAR",
            relatedLinks = BuildItemLinks(reg, new[] { "IronSword", "HuntersShortbow", "HealthPotion" })
        });

        // 4. Material Merchants
        GameCycleManager gcm = GameCycleManager.EnsureInstance();
        gcm.GetGlobalMerchantGoldBudget(out int remG, out int capG, out _);
        list.Add(new CodexEntry
        {
            id = "world_merchants",
            cardLabel = "Merchants",
            title = "Merchant Tolan & Merchant Corin",
            badgeLine = $"SERVICES  |  <color=#5CE1FF>UNLOCKED</color>  |  CAP: {remG}/{capG}G",
            statsSummary = $"<color=#FFD966>Materials Cap:</color> {remG}/{capG}G Remaining   |   <color=#6EFF9A>Weapons & Gear:</color> NO DAILY CAP",
            description =
                "Find <color=#6EFF9A>Merchant Tolan</color> in Hearthvale Crossing and <color=#6EFF9A>Merchant Corin</color> in Stormridge (emerald markers on World Map [M]).\n\n" +
                "  - Use checkboxes, <color=#8CE8FF>SELECT ALL</color>, and <color=#8CE8FF>+ / -</color> to bulk-sell surplus materials up to the shared 20G/day cap.\n" +
                "  - Unequipped Weapons & Gear sell freely with <color=#6EFF9A>no daily limit</color>.\n" +
                "  - Quest items are always protected from accidental sale.",
            icon = cachedMerchantSprite ?? ResolveItemSprite(reg, "GoldBag"),
            accentColor = UnlockedBlueWell,
            titleColor = new Color(0.55f, 0.90f, 1.00f, 1f),
            relatedHeader = "TOP SELL MATERIALS",
            relatedLinks = BuildItemLinks(reg, new[] { "Wood", "Bone", "Pumpkin" })
        });

        // 5. Dynamically Add Unlocked Quest NPCs once their Quest is Completed! (Turned BLUE!)
        QuestManager qm = QuestManager.Instance;
        if (qm != null && reg != null && reg.quests != null)
        {
            var completedQuestsByActor = new Dictionary<ActorSO, List<QuestSO>>();
            for (int i = 0; i < reg.quests.Count; i++)
            {
                QuestSO q = reg.quests[i];
                if (q == null || !qm.IsQuestHandedIn(q)) continue;

                if (q.involvedActors != null)
                {
                    for (int a = 0; a < q.involvedActors.Count; a++)
                    {
                        ActorSO act = q.involvedActors[a];
                        if (act == null) continue;
                        if (!completedQuestsByActor.ContainsKey(act)) completedQuestsByActor[act] = new List<QuestSO>();
                        if (!completedQuestsByActor[act].Contains(q)) completedQuestsByActor[act].Add(q);
                    }
                }
                if (q.escortActor != null)
                {
                    if (!completedQuestsByActor.ContainsKey(q.escortActor)) completedQuestsByActor[q.escortActor] = new List<QuestSO>();
                    if (!completedQuestsByActor[q.escortActor].Contains(q)) completedQuestsByActor[q.escortActor].Add(q);
                }
            }

            foreach (var kv in completedQuestsByActor)
            {
                ActorSO actor = kv.Key;
                List<QuestSO> doneQuests = kv.Value;
                string actorTitle = string.IsNullOrWhiteSpace(actor.actorName) ? actor.name : actor.actorName;

                StringBuilder qNames = new StringBuilder();
                for (int k = 0; k < doneQuests.Count; k++)
                    qNames.AppendLine("  - <color=#6EFF9A>[COMPLETED]</color> " + doneQuests[k].questName);

                list.Add(new CodexEntry
                {
                    id = "npc_" + SaveAssetRegistry.GetActorKey(actor),
                    cardLabel = ShortCardLabel(actorTitle),
                    title = actorTitle,
                    badgeLine = $"ALLY NPC   |   <color=#5CE1FF>UNLOCKED ({doneQuests.Count} QUEST{(doneQuests.Count == 1 ? "" : "S")} COMPLETE)</color>",
                    statsSummary = $"<color=#5CE1FF>Status:</color> Trusted Ally   |   <color=#6EFF9A>Completed Quests:</color> {doneQuests.Count}",
                    description =
                        $"You have aided <color=#FFFFFF>{actorTitle}</color> and completed their questline across the islands.\n\n" +
                        "<color=#FFD966>Completed Quests:</color>\n" + qNames.ToString(),
                    icon = ResolveActorSprite(actor),
                    iconTint = Color.white,
                    accentColor = UnlockedBlueWell,
                    titleColor = new Color(0.55f, 0.90f, 1.00f, 1f)
                });
            }
        }
    }

    private bool IsIslandUnlocked(string islandName, SaveAssetRegistry reg, LocationHistoryTracker tracker, TeleportPoint[] wps)
    {
        // Starting island is always discovered
        if (string.Equals(islandName, "Hearthvale Crossing", StringComparison.OrdinalIgnoreCase))
            return true;

        if (tracker != null && reg != null)
        {
            LocationSO loc = reg.FindLocation(islandName);
            if (loc != null && tracker.HasVisited(loc))
                return true;

            if (reg.locations != null)
            {
                for (int i = 0; i < reg.locations.Count; i++)
                {
                    LocationSO l = reg.locations[i];
                    if (l != null &&
                        ((!string.IsNullOrEmpty(l.displayName) && l.displayName.IndexOf(islandName, StringComparison.OrdinalIgnoreCase) >= 0) ||
                         (!string.IsNullOrEmpty(l.name) && l.name.IndexOf(islandName, StringComparison.OrdinalIgnoreCase) >= 0)) &&
                        tracker.HasVisited(l))
                    {
                        return true;
                    }
                }
            }
        }

        if (wps != null)
        {
            for (int i = 0; i < wps.Length; i++)
            {
                TeleportPoint wp = wps[i];
                if (wp == null || !wp.IsUnlocked) continue;
                if ((!string.IsNullOrEmpty(wp.regionName) && wp.regionName.IndexOf(islandName, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(wp.waypointName) && wp.waypointName.IndexOf(islandName, StringComparison.OrdinalIgnoreCase) >= 0))
                    return true;
            }
        }

        return false;
    }

    private void BuildBestiaryEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        int pLvl = Mathf.Max(1, ExpManager.CurrentPlayerLevel);
        int bracketLv = EnemyTierController.ComputeWorldBracketEnemyLevel(pLvl, 10, 20);
        int bracketNum = EnemyTierController.ComputeWorldBracketIndex(pLvl, 10) + 1;

        float normBand = pLvl <= 10 ? 1.00f : (pLvl <= 20 ? 1.15f : (pLvl <= 40 ? 1.30f : 1.65f));
        int normHp = Mathf.FloorToInt((24 + (pLvl - 1) * 5) * normBand + 0.5f);
        int normDmg = 3 + Mathf.FloorToInt((pLvl - 1) * 0.45f);
        int normExp = 3 + Mathf.FloorToInt((pLvl - 1) * 0.5f);

        list.Add(new CodexEntry
        {
            id = "enemy_normal",
            cardLabel = "Torch Goblin",
            title = "Torch Goblin",
            badgeLine = $"NORMAL ENEMY   |   LIVE LEVEL: LV.{pLvl}   |   VULNERABLE TO ALL CC",
            statsSummary = $"<color=#6EFF9A>Live HP:</color> {normHp}  |  <color=#FF7866>DMG:</color> {normDmg}  |  <color=#FFD966>EXP:</color> {normExp}  |  <color=#7CE8FF>Kill Energy:</color> +12E",
            description =
                "Agile Redfang scouts patrolling every island's roads and groves. They rush in with flaming torches and pack together in small warbands.\n\n" +
                "<color=#FFD966>Scaling & Anti-Kite:</color> Scales smoothly with Player Level (HP bands ramp at Lv.11+, Lv.21+, Lv.41+). Regenerates <color=#6EFF9A>5% Max HP/s</color> after 4.5s without taking damage.\n\n" +
                "<color=#7CE8FF>Weakness:</color> Vulnerable to Knockback, Ice Freeze [E], Thunder Stun [R], and Poison Lifesteal.",
            icon = cachedGoblinNormalSprite,
            accentColor = new Color(0.66f, 0.72f, 0.80f, 1f),
            titleColor = Color.white,
            relatedHeader = "POSSIBLE DROPS (CLICK TO INSPECT)",
            relatedLinks = BuildEnemyDropLinks(EnemyTier.Normal, reg, new[] { "GoldBag", "Steak", "Bone", "Wood" })
        });

        int eliteHp = bracketNum == 1 ? 123 : (bracketNum == 2 ? 320 : 600);
        int eliteDmg = bracketNum == 1 ? 9 : (bracketNum == 2 ? 24 : 40);
        int eliteExp = bracketNum == 1 ? 28 : (bracketNum == 2 ? 55 : 95);
        int eliteGold = 3 + bracketNum * 2;

        list.Add(new CodexEntry
        {
            id = "enemy_elite",
            cardLabel = $"Elite (Lv.{bracketLv})",
            title = "Elite Goblin",
            badgeLine = $"ELITE ENEMY   |   BRACKET: LV.{bracketLv}   |   KNOCKBACK IMMUNE",
            statsSummary = $"<color=#6EFF9A>Live HP:</color> {eliteHp}  |  <color=#FF7866>DMG:</color> {eliteDmg}  |  <color=#FFD966>Reward:</color> {eliteExp} EXP + {eliteGold}G  |  <color=#7CE8FF>+20E</color>",
            description =
                "Armored veteran goblins guarding <color=#FFFFFF>Tidewatch Port</color> and <color=#FFFFFF>Shattered Skyreach</color>. They shrug off weapon knockback and hit far harder than standard scouts.\n\n" +
                "<color=#FFD966>World Bracket Scaling (v2.1):</color>\n" +
                "  - <color=#FFFFFF>Lv.20 (Player 1-10):</color> 123 HP / 9 DMG / 28 EXP / 5G\n" +
                "  - <color=#FFFFFF>Lv.40 (Player 11-20):</color> 320 HP / 24 DMG / 55 EXP / 7G\n" +
                "  - <color=#FFFFFF>Lv.60 (Player 21-30):</color> 600 HP / 40 DMG / 95 EXP / 9G\n\n" +
                "<color=#6EFF9A>First Kill Feat:</color> +3 Bonus Skill Points per bracket! Regenerates 3% HP/s after 4.5s unhit. Still vulnerable to Ice Freeze [E] & Thunder Stun [R].",
            icon = cachedGoblinEliteSprite ?? cachedGoblinNormalSprite,
            accentColor = new Color(1.00f, 0.62f, 0.18f, 1f),
            titleColor = new Color(1.00f, 0.80f, 0.34f, 1f),
            relatedHeader = "POSSIBLE DROPS (2x ROLLS + BONUS GOLD)",
            relatedLinks = BuildEnemyDropLinks(EnemyTier.Elite, reg, new[] { "GoldBag", "Steak", "Bone", "Wood" })
        });

        int bossHp = bracketNum == 1 ? 334 : (bracketNum == 2 ? 646 : 1207);
        int bossDmg = bracketNum == 1 ? 18 : (bracketNum == 2 ? 36 : 59);
        int bossExp = bracketNum == 1 ? 80 : (bracketNum == 2 ? 160 : 280);
        int bossGold = 10 + bracketNum * 5;

        list.Add(new CodexEntry
        {
            id = "enemy_boss",
            cardLabel = $"Boss (Lv.{bracketLv})",
            title = "Goblin Warlord Boss",
            badgeLine = $"WORLD BOSS   |   BRACKET: LV.{bracketLv}   |   FULL CC IMMUNE",
            statsSummary = $"<color=#6EFF9A>Live HP:</color> {bossHp}  |  <color=#FF7866>DMG:</color> {bossDmg}  |  <color=#FFD966>Reward:</color> {bossExp} EXP + {bossGold}G  |  <color=#7CE8FF>+35E</color>",
            description =
                "The towering commander of <color=#FFFFFF>Redfang Camp</color>. Immune to Knockback, Freeze, and Stunâ€”bring upgraded armor, 5-minute shop buffs, and Quick-Use heals before challenging his arena.\n\n" +
                "<color=#FFD966>World Bracket Scaling (v2.1):</color>\n" +
                "  - <color=#FFFFFF>Lv.20 (Player 1-10):</color> 334 HP / 18 DMG / 80 EXP / 15G\n" +
                "  - <color=#FFFFFF>Lv.40 (Player 11-20):</color> 646 HP / 36 DMG / 160 EXP / 20G\n" +
                "  - <color=#FFFFFF>Lv.60 (Player 21-30):</color> 1207 HP / 59 DMG / 280 EXP / 25G\n\n" +
                "<color=#6EFF9A>First Kill Feat:</color> +5 Bonus Skill Points per bracket! Regenerates 3% HP/s after 4.5s unhit and resets to home arena if kited away.",
            icon = cachedGoblinBossSprite ?? cachedGoblinEliteSprite ?? cachedGoblinNormalSprite,
            accentColor = new Color(0.95f, 0.22f, 0.36f, 1f),
            titleColor = new Color(1.00f, 0.42f, 0.46f, 1f),
            relatedHeader = "POSSIBLE DROPS (3x ROLLS + BONUS GOLD)",
            relatedLinks = BuildEnemyDropLinks(EnemyTier.Boss, reg, new[] { "GoldBag", "Steak", "Bone", "Wood" })
        });
    }

    // =========================================================================
    // NEW 7TH CATEGORY: QUESTS & LEVEL (Trials, Leveling Curve, Story & Escorts)
    // =========================================================================

    private void BuildQuestsAndLevelEntries(SaveAssetRegistry reg, List<CodexEntry> list)
    {
        int pLvl = Mathf.Max(1, ExpManager.CurrentPlayerLevel);
        QuestManager qm = QuestManager.Instance;

        list.Add(new CodexEntry
        {
            id = "ql_leveling",
            cardLabel = $"Leveling (Lv.{pLvl})",
            title = "Player Leveling & EXP Curve",
            badgeLine = $"PROGRESSION   |   YOUR LEVEL: LV.{pLvl}",
            statsSummary = "<color=#6EFF9A>Per Level:</color> +5 Max HP, +0.6 DMG, +1 DEF/4 Lv  |  <color=#FFD966>SP:</color> +1 / +2 / +3",
            description =
                "<color=#FFD966>Level-Up Stat Growth:</color>\n" +
                "  - Every level grants <color=#6EFF9A>+5 Max Health</color>, <color=#FFD966>+0.6 Base Attack Damage</color>, and <color=#9BD4FF>+1 Base Defence every 4 levels</color> (Lv.4, 8, 12...).\n" +
                "  - Skill Points per level scale by bracket: <color=#FFD966>+1 SP</color> (Lv.1-10), <color=#FFD966>+2 SP</color> (Lv.11-20), <color=#FFD966>+3 SP</color> (Lv.21+).\n\n" +
                "<color=#FFD966>EXP Curve Bands (v2.1):</color> Ramps smoothly at <color=#FFB86C>2.0x (Lv.6+)</color>, <color=#FFB86C>2.6x (Lv.11+)</color>, and <color=#FFB86C>3.2x (Lv.21+)</color>.",
            icon = cachedExpStarSprite ?? cachedPlayerSprite,
            accentColor = UnlockedBlueWell,
            titleColor = new Color(1.00f, 0.90f, 0.44f, 1f)
        });

        list.Add(new CodexEntry
        {
            id = "ql_story",
            cardLabel = "Story Quests",
            title = "NPC Quests & Smart A* Tracking",
            badgeLine = "QUEST LOG [J]   |   GOLD & BLUE MARKERS",
            statsSummary = "<color=#FFD966>Markers:</color> Gold (!) Long/Mid  |  Blue (!) Quick/Regular  |  <color=#8CE8FF>Track:</color> [J]",
            description =
                "Speak to villagers marked with <color=#FFD966>!</color> or <color=#5CE1FF>?</color> across all 7 islands to accept quests and multi-chapter story chains.\n\n" +
                "<color=#FFD966>Smart A* Guide Trail:</color> Press <color=#8CE8FF>TRACK</color> in Quest Log [J] to draw a live golden path across wooden bridges on both your Minimap and World Map [M].\n\n" +
                "<color=#5CE1FF>NPC Archive:</color> Completing an NPC's quest unlocks their ally card in <color=#FFFFFF>WORLD & NPCS</color>!",
            icon = cachedNpcSprite ?? cachedExpStarSprite,
            accentColor = new Color(0.96f, 0.80f, 0.30f, 1f)
        });

        list.Add(new CodexEntry
        {
            id = "ql_escort",
            cardLabel = "Escort Quests",
            title = "Guided Escorts & Save Checkpoints",
            badgeLine = "QUEST TYPE   |   COMPANION PROTECTION",
            statsSummary = "<color=#6CEEFF>Away Status:</color> Invulnerable (SAFE)   |   <color=#6EFF9A>Progress:</color> Saved at Checkpoints",
            description =
                "Escort companions walk along mapped island routes toward their destination.\n\n" +
                "  - <color=#6CEEFF>Safe Pause:</color> If you step far away, your companion pauses safely and becomes invulnerable until you return.\n" +
                "  - <color=#6EFF9A>Checkpoints:</color> Reaching route checkpoints saves your escort progress permanently.\n" +
                "  - Watch out for <color=#FF7A7A>Ambush Alerts</color> along the road!",
            icon = cachedPlayerSprite,
            accentColor = new Color(0.36f, 0.84f, 0.96f, 1f)
        });

        // Live Level Challenge Trials (Lv. 5, 10, 15, 20, 25, 30) straight from SaveAssetRegistry!
        var trials = new List<QuestSO>();
        if (reg != null && reg.quests != null)
        {
            for (int i = 0; i < reg.quests.Count; i++)
            {
                QuestSO q = reg.quests[i];
                if (q != null && q.isLevelMilestoneQuest) trials.Add(q);
            }
        }
        trials.Sort((a, b) => a.EffectiveRequiredLevel.CompareTo(b.EffectiveRequiredLevel));

        for (int i = 0; i < trials.Count; i++)
        {
            QuestSO tq = trials[i];
            int reqLv = tq.EffectiveRequiredLevel;
            bool done = qm != null && qm.IsQuestHandedIn(tq);
            bool active = qm != null && qm.IsQuestAccepted(tq);
            bool unlocked = pLvl >= reqLv || active || done;

            string statusTag = done
                ? "<color=#5CE1FF>COMPLETED</color>"
                : (active ? "<color=#FFD966>ACTIVE IN [J]</color>"
                : (unlocked ? "<color=#6EFF9A>UNLOCKED</color>" : $"<color=#9BA7B4>LOCKED (LV.{reqLv})</color>"));

            Color cardAccent = done ? UnlockedBlueWell : (active ? new Color(0.96f, 0.78f, 0.24f, 1f) : LockedGreyWell);
            Color iconTint = (done || active || unlocked) ? Color.white : LockedGreyIconTint;

            StringBuilder desc = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(tq.description))
            {
                desc.AppendLine(tq.description.Trim());
                desc.AppendLine();
            }
            desc.AppendLine($"<color=#FFD966>Unlock Requirement:</color> Reach Player Level {reqLv}.");
            desc.AppendLine($"<color=#6EFF9A>Rewards:</color> +{tq.expReward} EXP" + (tq.bonusSkillPoints > 0 ? $"  |  +{tq.bonusSkillPoints} Bonus Skill Points" : ""));
            desc.Append("\nSelf-claimable directly inside <color=#8CE8FF>Quest Log [J]</color> once all trial objectives are met!");

            list.Add(new CodexEntry
            {
                id = "trial_" + SaveAssetRegistry.GetQuestKey(tq),
                cardLabel = $"Lv.{reqLv} Trial",
                title = tq.questName,
                badgeLine = $"LEVEL CHALLENGE TRIAL   |   REQ LV.{reqLv}   |   {statusTag}",
                statsSummary = $"<color=#FFD966>EXP:</color> +{tq.expReward}   |   <color=#6CEEFF>Bonus SP:</color> +{tq.bonusSkillPoints}   |   <color=#8CE8FF>Claim:</color> Quest Log [J]",
                description = desc.ToString(),
                icon = cachedExpStarSprite,
                iconTint = iconTint,
                accentColor = cardAccent,
                titleColor = done ? new Color(0.55f, 0.90f, 1.00f, 1f) : new Color(1.00f, 0.90f, 0.44f, 1f)
            });
        }
    }

    private List<RelatedLink> BuildEnemyDropLinks(EnemyTier tier, SaveAssetRegistry reg, string[] fallbackIds)
    {
        var links = new List<RelatedLink>();
        var added = new HashSet<ItemSO>();

        if (cachedEnemyDrops.TryGetValue(tier, out List<ItemSO> liveDrops) && liveDrops != null)
        {
            for (int i = 0; i < liveDrops.Count; i++)
            {
                ItemSO it = liveDrops[i];
                if (it == null || !added.Add(it)) continue;
                links.Add(MakeItemLink(it));
            }
        }

        if (links.Count == 0 && reg != null && fallbackIds != null)
        {
            for (int i = 0; i < fallbackIds.Length; i++)
            {
                ItemSO it = reg.FindItem(fallbackIds[i]);
                if (it == null || !added.Add(it)) continue;
                links.Add(MakeItemLink(it));
            }
        }
        return links;
    }

    private static List<RelatedLink> BuildItemLinks(SaveAssetRegistry reg, string[] keys)
    {
        var links = new List<RelatedLink>();
        if (reg == null || keys == null) return links;
        for (int i = 0; i < keys.Length; i++)
        {
            ItemSO it = reg.FindItem(keys[i]);
            if (it == null) continue;
            links.Add(MakeItemLink(it));
        }
        return links;
    }

    private static RelatedLink MakeItemLink(ItemSO it)
    {
        return new RelatedLink
        {
            label = ShortCardLabel(it.itemName),
            icon = it.icon,
            accentColor = it.isGold ? new Color(1.00f, 0.84f, 0.20f, 1f) : it.GetRarityColor(),
            targetSection = it.IsEquippable ? GuideSection.Magic : GuideSection.Quests,
            targetEntryId = SaveAssetRegistry.GetItemKey(it)
        };
    }

    private static string ShortCardLabel(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "Item";
        string s = fullName.Trim();
        return s.Length <= 15 ? s : s.Substring(0, 14) + ".";
    }

    // =========================================================================
    // UI PRIMITIVE HELPERS
    // =========================================================================

    private void ApplySlotFrameSprite(Image dst, Color tint, float ppuMultiplier)
    {
        if (dst == null) return;
        if (cachedSlotFrameSrc != null && cachedSlotFrameSrc.sprite != null)
        {
            dst.sprite = cachedSlotFrameSrc.sprite;
            dst.type = cachedSlotFrameSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : cachedSlotFrameSrc.type;
            dst.pixelsPerUnitMultiplier = ppuMultiplier;
            dst.color = tint;
        }
        else
        {
            dst.color = new Color(0.18f, 0.21f, 0.28f, 0.96f) * tint;
        }
    }

    private static GameObject CreateUiChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static void StretchFull(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
        rt.localScale = Vector3.one;
    }

    private static TMP_Text CreateText(
        Transform parent, string name, string text, float fontSize, Color color,
        TextAlignmentOptions align, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateUiChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.extraPadding = true;
        if (font != null) tmp.font = font;
        if (outlineMat != null && font != null &&
            outlineMat.HasProperty("_MainTex") &&
            outlineMat.GetTexture("_MainTex") == font.atlasTexture)
        {
            tmp.fontSharedMaterial = outlineMat;
        }
        return tmp;
    }
}