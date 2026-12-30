using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("Modal Panels")]
    [SerializeField] private CanvasGroup menuBar;
    [SerializeField] private CanvasGroup statsMenu;
    [SerializeField] private CanvasGroup skillMenu;
    [SerializeField] private CanvasGroup questMenu;
    [SerializeField] private CanvasGroup worldMapMenu;
    [SerializeField] private CanvasGroup bagMenu;
    [SerializeField] private CanvasGroup settingsMenu;
    [SerializeField] private CanvasGroup handbookMenu;

    [Header("Bag Docking (Full-Map Modal vs Left-Docked Sell Mode)")]
    [SerializeField] private RectTransform bagWindowRect;
    [SerializeField] private RectTransform bagSlotsInsetRect;
    [SerializeField] private GridLayoutGroup bagSlotsGrid;
    [SerializeField] private GameObject bagCloseButtonObj;
    [SerializeField] private BagInspectorUI bagInspector;
    [SerializeField] private RectTransform bagTabBarRect;
    [SerializeField] private GameObject equippedGearBarObj;

    [Header("Legacy Toggle (Hidden in Pass B)")]
    [SerializeField] private Image menuToggleImage;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Sprite closeSprite;

    [Header("HUD Auto-Hide Targets")]
    [SerializeField] private GameObject mobileControls;
    [SerializeField] private GameObject characterSwitchHud;
    [SerializeField] private GameObject inventoryHud;
    [SerializeField] private GameObject gameUiHud;
    [SerializeField] private GameObject expHud;
    [SerializeField] private GameObject menuToggleHud;
    [SerializeField] private GameObject minimapHud;
    [SerializeField] private GameObject topRightHud;
    [SerializeField] private GameObject quickUseHud;

    private bool isMenuActive;
    private bool hasExternalQuestPause;
    private bool hasUiPause;
    private bool hasShopPause;
    private bool isShopOpen;
    private ShopManager activeShopManager;

    private CanvasGroup characterSwitchCanvasGroup;
    private CanvasGroup gameUiCanvasGroup;
    private CanvasGroup expCanvasGroup;
    private CanvasGroup menuToggleCanvasGroup;
    private CanvasGroup minimapCanvasGroup;
    private CanvasGroup topRightCanvasGroup;
    private CanvasGroup quickUseCanvasGroup;

    public bool IsAnyModalOpen => isMenuActive || hasExternalQuestPause || isShopOpen;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        if (mobileControls == null) mobileControls = GameObject.Find("MobileControls");
        if (characterSwitchHud == null) characterSwitchHud = GameObject.Find("Character Switch");
        if (inventoryHud == null) inventoryHud = GameObject.Find("Inventory Canvas");
        if (gameUiHud == null) gameUiHud = GameObject.Find("Game UI");
        if (expHud == null) expHud = GameObject.Find("ExpCanvas");
        if (menuToggleHud == null) menuToggleHud = GameObject.Find("MenuToggle");
        if (minimapHud == null) minimapHud = GameObject.Find("MinimapCanvas");
        if (topRightHud == null) topRightHud = GameObject.Find("TopRightHudCanvas");
        if (quickUseHud == null) quickUseHud = GameObject.Find("QuickUseHudCanvas");

        ResolveBagSubPanels();

        characterSwitchCanvasGroup = GetOrAddCanvasGroup(characterSwitchHud);
        gameUiCanvasGroup = GetOrAddCanvasGroup(gameUiHud);
        expCanvasGroup = GetOrAddCanvasGroup(expHud);
        menuToggleCanvasGroup = GetOrAddCanvasGroup(menuToggleHud);
        minimapCanvasGroup = GetOrAddCanvasGroup(minimapHud);
        topRightCanvasGroup = GetOrAddCanvasGroup(topRightHud);
        quickUseCanvasGroup = GetOrAddCanvasGroup(quickUseHud);
    }

    private void ResolveBagSubPanels()
    {
        if (bagWindowRect == null) return;
        if (bagTabBarRect == null)
        {
            Transform t = bagWindowRect.Find("BagCategoryTabBar");
            if (t != null) bagTabBarRect = t as RectTransform;
        }
        if (equippedGearBarObj == null)
        {
            Transform e = bagWindowRect.Find("EquippedGearBar");
            if (e != null) equippedGearBarObj = e.gameObject;
        }
    }

    private void Start()
    {
        ApplyBagFullMapLayout();
        SetMenuState(bagMenu, false);
        SetMenuState(settingsMenu, false);
        SetMenuState(handbookMenu, false);
        SetMenuState(menuBar, false);
    }

    private void OnEnable()
    {
        PauseManager.OnPauseStateChanged += HandlePauseStateChanged;
        ShopManager.OnShopStateChanged += HandleShopStateChanged;
    }

    private void OnDisable()
    {
        PauseManager.OnPauseStateChanged -= HandlePauseStateChanged;
        ShopManager.OnShopStateChanged -= HandleShopStateChanged;
        EnsureUnpaused();
        EnsureShopUnpaused();
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        if (mobileControls != null)
            mobileControls.SetActive(!isPaused);

        if (isPaused && IsDialogueRunning())
        {
            SetHudVisible(false);
        }
        else if (!isPaused && !isMenuActive && !hasExternalQuestPause && !isShopOpen)
        {
            SetHudVisible(true);
        }
    }

    private void HandleShopStateChanged(ShopManager shop, bool open)
    {
        bool wasShopOpen = isShopOpen;
        isShopOpen = open;
        activeShopManager = open ? shop : null;

        if (open)
        {
            if (!wasShopOpen && SFXManager.Instance != null) SFXManager.Instance.PlayMenuOpen();
            EnsureShopPaused();
            SetHudVisible(false);

            bool showSellBag = shop != null && shop.CanSellHere;
            if (showSellBag)
            {
                ApplyBagShopDockedLayout();
                SetMenuState(bagMenu, true);

                InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
                if (inv != null)
                {
                    inv.SelectTab(ItemCategory.Material);
                    inv.RefreshGoldUI();
                }
            }
            else
            {
                SetMenuState(bagMenu, false);
            }
        }
        else
        {
            if (wasShopOpen && SFXManager.Instance != null) SFXManager.Instance.PlayMenuClose();
            SetMenuState(bagMenu, false);
            ApplyBagFullMapLayout();
            EnsureShopUnpaused();
            if (!isMenuActive && !hasExternalQuestPause)
                SetHudVisible(true);
        }
    }

    public void OpenQuestMenu() => TogglePanelByHotkey(questMenu);
    public void OpenSkillMenu() => TogglePanelByHotkey(skillMenu);
    public void OpenStatsMenu() => TogglePanelByHotkey(statsMenu);
    public void ToggleWorldMap() => TogglePanelByHotkey(worldMapMenu);
    public void ToggleSettingsMenu() => TogglePanelByHotkey(settingsMenu);
    public void ToggleHandbookMenu() => TogglePanelByHotkey(handbookMenu);

    public void ToggleBagMenu()
    {
        if (isShopOpen || IsDialogueRunning()) return;
        ApplyBagFullMapLayout();
        TogglePanelByHotkey(bagMenu);
    }

    public void ToggleMenu(CanvasGroup canvasGroup)
    {
        if (isShopOpen || IsDialogueRunning()) return;

        HideAllModalPanels();

        if (canvasGroup != null)
        {
            isMenuActive = true;
            hasExternalQuestPause = false;
            EnsurePaused();

            if (canvasGroup == bagMenu) ApplyBagFullMapLayout();
            SetMenuState(canvasGroup, true);
            SetMenuState(menuBar, false);
            SetHudVisible(false);

            UpdateToggleSprite(true);
            RefreshPanelContents(canvasGroup);
            if (SFXManager.Instance != null) SFXManager.Instance.PlayMenuOpen();
        }
    }

    public void TogglePanelByHotkey(CanvasGroup targetPanel)
    {
        if (targetPanel == null || isShopOpen || IsDialogueRunning()) return;

        bool alreadyOpen = targetPanel.alpha > 0.5f && targetPanel.interactable;
        if (alreadyOpen)
        {
            CloseAllMenus();
            return;
        }

        SetMenuState(menuBar, false);
        HideAllModalPanels();

        isMenuActive = true;
        hasExternalQuestPause = false;
        EnsurePaused();

        if (targetPanel == bagMenu) ApplyBagFullMapLayout();
        SetMenuState(targetPanel, true);
        SetHudVisible(false);

        UpdateToggleSprite(true);
        RefreshPanelContents(targetPanel);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayMenuOpen();
    }

    public void ToggleMainMenu()
    {
        if (isShopOpen)
        {
            CloseActiveShopIfOpen();
            return;
        }

        if (hasUiPause || hasExternalQuestPause || isMenuActive)
        {
            CloseAllMenus();
            return;
        }

        ToggleSettingsMenu();
    }

    public void CloseActiveShopIfOpen()
    {
        if (!isShopOpen) return;
        ShopManager sm = activeShopManager != null
            ? activeShopManager
            : FindAnyObjectByType<ShopManager>(FindObjectsInactive.Include);
        if (sm != null)
        {
            sm.CloseShopFromEscape();
        }
        else
        {
            isShopOpen = false;
            SetMenuState(bagMenu, false);
            ApplyBagFullMapLayout();
            EnsureShopUnpaused();
            SetHudVisible(true);
        }
    }

    public void OpenQuestPanelExternal()
    {
        SetMenuState(menuBar, false);
        HideAllModalPanels();
        SetHudVisible(false);

        hasExternalQuestPause = true;
        isMenuActive = false;
        EnsurePaused();

        SetMenuState(questMenu, true);
        UpdateToggleSprite(true);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayMenuOpen();
    }

    public void CloseQuestPanel() => CloseAllMenus();

    public void CloseAllMenus()
    {
        if (isShopOpen)
        {
            CloseActiveShopIfOpen();
            return;
        }

        bool hadOpenMenu = isMenuActive || hasExternalQuestPause;
        SetMenuState(menuBar, false);
        HideAllModalPanels();

        isMenuActive = false;
        hasExternalQuestPause = false;
        UpdateToggleSprite(false);

        SetHudVisible(true);
        EnsureUnpaused();
        if (hadOpenMenu && SFXManager.Instance != null) SFXManager.Instance.PlayMenuClose();
    }

    private void HideAllModalPanels()
    {
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);
        SetMenuState(worldMapMenu, false);
        SetMenuState(bagMenu, false);
        SetMenuState(settingsMenu, false);
        SetMenuState(handbookMenu, false);
    }

    private void ApplyBagFullMapLayout()
    {
        ResolveBagSubPanels();

        if (bagWindowRect != null)
        {
            bagWindowRect.anchorMin = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchorMax = new Vector2(0.5f, 0.5f);
            bagWindowRect.pivot = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchoredPosition = Vector2.zero;
            bagWindowRect.sizeDelta = new Vector2(1848f, 1012f);
        }

        if (bagTabBarRect != null)
        {
            bagTabBarRect.anchorMin = new Vector2(0f, 1f);
            bagTabBarRect.anchorMax = new Vector2(0.63f, 1f);
            bagTabBarRect.pivot = new Vector2(0.5f, 1f);
            bagTabBarRect.offsetMin = new Vector2(44f, -196f);
            bagTabBarRect.offsetMax = new Vector2(-14f, -138f);
        }

        if (equippedGearBarObj != null)
            equippedGearBarObj.SetActive(true);

        if (bagSlotsInsetRect != null)
        {
            bool hasEquipBar = equippedGearBarObj != null;
            bagSlotsInsetRect.anchorMin = new Vector2(0f, 0f);
            bagSlotsInsetRect.anchorMax = new Vector2(0.63f, 1f);
            bagSlotsInsetRect.offsetMin = new Vector2(44f, 44f);
            bagSlotsInsetRect.offsetMax = new Vector2(-14f, hasEquipBar ? -340f : -206f);
        }

        InventoryManager invFull = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        GridLayoutGroup activeGridFull = (invFull != null && invFull.ActiveBagGrid != null) ? invFull.ActiveBagGrid : bagSlotsGrid;
        if (activeGridFull != null)
        {
            bool hasEquipBar = equippedGearBarObj != null;
            activeGridFull.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            activeGridFull.constraintCount = 4;
            activeGridFull.cellSize = hasEquipBar ? new Vector2(174f, 174f) : new Vector2(210f, 210f);
            activeGridFull.spacing = hasEquipBar ? new Vector2(26f, 20f) : new Vector2(28f, 28f);
            activeGridFull.padding = hasEquipBar ? new RectOffset(28, 28, 18, 24) : new RectOffset(32, 32, 24, 24);
            activeGridFull.childAlignment = TextAnchor.UpperCenter;
        }
        if (invFull != null) invFull.ResetScrollToTop();

        if (bagInspector != null)
            bagInspector.SetInspectorVisible(true);

        if (bagCloseButtonObj != null)
            bagCloseButtonObj.SetActive(true);
    }

    private void ApplyBagShopDockedLayout()
    {
        ResolveBagSubPanels();

        if (bagWindowRect != null)
        {
            // Center-anchored to match ShopPanel (+228, 0): locks exact 24px gap & flush bottom across 4:3, 16:10, 16:9, 20:9 & 21:9!
            bagWindowRect.anchorMin = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchorMax = new Vector2(0.5f, 0.5f);
            bagWindowRect.pivot = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchoredPosition = new Vector2(-672f, -32f);
            bagWindowRect.sizeDelta = new Vector2(432f, 756f);
        }

        if (bagTabBarRect != null)
        {
            bagTabBarRect.anchorMin = new Vector2(0f, 1f);
            bagTabBarRect.anchorMax = new Vector2(1f, 1f);
            bagTabBarRect.pivot = new Vector2(0.5f, 1f);
            bagTabBarRect.offsetMin = new Vector2(26f, -158f);
            bagTabBarRect.offsetMax = new Vector2(-26f, -112f);
        }

        if (equippedGearBarObj != null)
            equippedGearBarObj.SetActive(false);

        if (bagSlotsInsetRect != null)
        {
            bagSlotsInsetRect.anchorMin = Vector2.zero;
            bagSlotsInsetRect.anchorMax = Vector2.one;
            bagSlotsInsetRect.offsetMin = new Vector2(26f, 22f);
            bagSlotsInsetRect.offsetMax = new Vector2(-26f, bagTabBarRect != null ? -166f : -120f);
        }

        InventoryManager invDock = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        GridLayoutGroup activeGridDock = (invDock != null && invDock.ActiveBagGrid != null) ? invDock.ActiveBagGrid : bagSlotsGrid;
        if (activeGridDock != null)
        {
            activeGridDock.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            activeGridDock.constraintCount = 3;
            activeGridDock.cellSize = new Vector2(102f, 102f);
            activeGridDock.spacing = new Vector2(12f, 14f);
            activeGridDock.padding = new RectOffset(10, 10, 12, 20);
            activeGridDock.childAlignment = TextAnchor.UpperCenter;
        }
        if (invDock != null) invDock.ResetScrollToTop();

        if (bagInspector != null)
            bagInspector.SetInspectorVisible(false);

        if (bagCloseButtonObj != null)
            bagCloseButtonObj.SetActive(false);
    }

    private void RefreshPanelContents(CanvasGroup panel)
    {
        if (panel == questMenu)
        {
            QuestLogUI questLogUI = questMenu.GetComponentInChildren<QuestLogUI>(true);
            if (questLogUI != null) questLogUI.RefreshCurrentQuestView();
        }
        else if (panel == statsMenu)
        {
            StatsUI statsUI = statsMenu.GetComponentInChildren<StatsUI>(true);
            if (statsUI != null) statsUI.UpdateAllStats();
        }
        else if (panel == bagMenu)
        {
            InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inv != null)
            {
                inv.RefreshActiveTabUI();
                inv.UpdateTabButtonVisuals();
                inv.RefreshGoldUI();
            }
            if (bagInspector != null)
            {
                bagInspector.RefreshEquipmentSlots();
                bagInspector.EnsureValidSelection();
                bagInspector.RefreshInspector();
            }
        }
        else if (panel == handbookMenu)
        {
            AdventurerHandbookUI hb = handbookMenu.GetComponentInChildren<AdventurerHandbookUI>(true);
            if (hb != null) hb.RefreshContent();
        }
        else if (panel == settingsMenu)
        {
            SettingsPanelUI sp = settingsMenu.GetComponentInChildren<SettingsPanelUI>(true);
            if (sp != null) sp.SyncAllControlsFromState();
        }
    }

    private bool IsDialogueRunning()
    {
        return GameManager.Instance != null &&
               GameManager.Instance.DialogueManager != null &&
               GameManager.Instance.DialogueManager.isDialogueActive;
    }

    private void EnsurePaused()
    {
        if (!hasUiPause)
        {
            hasUiPause = true;
            PauseManager.RequestPause();
        }
    }

    private void EnsureUnpaused()
    {
        if (hasUiPause)
        {
            hasUiPause = false;
            PauseManager.ReleasePause();
        }
    }

    private void EnsureShopPaused()
    {
        if (!hasShopPause)
        {
            hasShopPause = true;
            PauseManager.RequestPause();
        }
    }

    private void EnsureShopUnpaused()
    {
        if (hasShopPause)
        {
            hasShopPause = false;
            PauseManager.ReleasePause();
        }
    }

    private void UpdateToggleSprite(bool isOpen)
    {
        if (menuToggleImage != null && openSprite != null && closeSprite != null)
            menuToggleImage.sprite = isOpen ? closeSprite : openSprite;
    }

    private void SetHudVisible(bool visible)
    {
        SetHudGroup(characterSwitchCanvasGroup, characterSwitchHud, visible);
        SetHudGroup(gameUiCanvasGroup, gameUiHud, visible);
        SetHudGroup(expCanvasGroup, expHud, visible);
        SetHudGroup(minimapCanvasGroup, minimapHud, visible);
        SetHudGroup(topRightCanvasGroup, topRightHud, visible);
        SetHudGroup(quickUseCanvasGroup, quickUseHud, visible);
    }

    private void SetHudGroup(CanvasGroup group, GameObject fallbackObj, bool visible)
    {
        if (group != null)
            SetMenuState(group, visible);
        else if (fallbackObj != null)
            fallbackObj.SetActive(visible);
    }

    private static CanvasGroup GetOrAddCanvasGroup(GameObject target)
    {
        if (target == null) return null;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        return group;
    }

    private void SetMenuState(CanvasGroup canvasGroup, bool isActive)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = isActive ? 1 : 0;
        canvasGroup.interactable = isActive;
        canvasGroup.blocksRaycasts = isActive;
    }
}