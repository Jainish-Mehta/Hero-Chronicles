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

    [Header("Bag Docking (Centered Modal vs Left-Docked Sell Mode)")]
    [SerializeField] private RectTransform bagWindowRect;
    [SerializeField] private GridLayoutGroup bagSlotsGrid;
    [SerializeField] private GameObject bagCloseButtonObj;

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
    private bool isShopOpen;

    private CanvasGroup characterSwitchCanvasGroup;
    private CanvasGroup gameUiCanvasGroup;
    private CanvasGroup expCanvasGroup;
    private CanvasGroup menuToggleCanvasGroup;
    private CanvasGroup minimapCanvasGroup;
    private CanvasGroup topRightCanvasGroup;
    private CanvasGroup quickUseCanvasGroup;

    public bool IsAnyModalOpen => isMenuActive || hasExternalQuestPause;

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

        characterSwitchCanvasGroup = GetOrAddCanvasGroup(characterSwitchHud);
        gameUiCanvasGroup = GetOrAddCanvasGroup(gameUiHud);
        expCanvasGroup = GetOrAddCanvasGroup(expHud);
        menuToggleCanvasGroup = GetOrAddCanvasGroup(menuToggleHud);
        minimapCanvasGroup = GetOrAddCanvasGroup(minimapHud);
        topRightCanvasGroup = GetOrAddCanvasGroup(topRightHud);
        quickUseCanvasGroup = GetOrAddCanvasGroup(quickUseHud);
    }

    private void Start()
    {
        // Start with Bag & Settings cleanly closed
        ApplyBagCenteredLayout();
        SetMenuState(bagMenu, false);
        SetMenuState(settingsMenu, false);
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
        isShopOpen = open;

        if (open)
        {
            SetHudVisible(false);
            // Dock 12-slot Bag neatly on the left side of ShopPanel for instant 1-tap selling
            ApplyBagShopDockedLayout();
            SetMenuState(bagMenu, true);
        }
        else
        {
            SetMenuState(bagMenu, false);
            ApplyBagCenteredLayout();
            if (!isMenuActive && !hasExternalQuestPause)
                SetHudVisible(true);
        }
    }

    public void OpenQuestMenu() => TogglePanelByHotkey(questMenu);
    public void OpenSkillMenu() => TogglePanelByHotkey(skillMenu);
    public void OpenStatsMenu() => TogglePanelByHotkey(statsMenu);
    public void ToggleWorldMap() => TogglePanelByHotkey(worldMapMenu);
    public void ToggleSettingsMenu() => TogglePanelByHotkey(settingsMenu);

    public void ToggleBagMenu()
    {
        if (isShopOpen || IsDialogueRunning()) return;
        ApplyBagCenteredLayout();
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

            if (canvasGroup == bagMenu) ApplyBagCenteredLayout();
            SetMenuState(canvasGroup, true);
            SetMenuState(menuBar, false);
            SetHudVisible(false);

            UpdateToggleSprite(true);
            RefreshPanelContents(canvasGroup);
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

        if (targetPanel == bagMenu) ApplyBagCenteredLayout();
        SetMenuState(targetPanel, true);
        SetHudVisible(false);

        UpdateToggleSprite(true);
        RefreshPanelContents(targetPanel);
    }

    public void ToggleMainMenu()
    {
        if (isShopOpen) return;

        if (hasUiPause || hasExternalQuestPause || isMenuActive)
        {
            CloseAllMenus();
            return;
        }

        ToggleSettingsMenu();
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
    }

    public void CloseQuestPanel() => CloseAllMenus();

    public void CloseAllMenus()
    {
        SetMenuState(menuBar, false);
        HideAllModalPanels();

        isMenuActive = false;
        hasExternalQuestPause = false;
        UpdateToggleSprite(false);

        if (!isShopOpen)
            SetHudVisible(true);

        EnsureUnpaused();
    }

    private void HideAllModalPanels()
    {
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);
        SetMenuState(worldMapMenu, false);
        SetMenuState(bagMenu, false);
        SetMenuState(settingsMenu, false);
    }

    private void ApplyBagCenteredLayout()
    {
        if (bagWindowRect != null)
        {
            bagWindowRect.anchorMin = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchorMax = new Vector2(0.5f, 0.5f);
            bagWindowRect.pivot = new Vector2(0.5f, 0.5f);
            bagWindowRect.anchoredPosition = new Vector2(0f, -8f);
            bagWindowRect.sizeDelta = new Vector2(740f, 640f);
        }

        if (bagSlotsGrid != null)
        {
            bagSlotsGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bagSlotsGrid.constraintCount = 4;
            bagSlotsGrid.cellSize = new Vector2(128f, 128f);
            bagSlotsGrid.spacing = new Vector2(22f, 22f);
            bagSlotsGrid.padding = new RectOffset(28, 28, 24, 24);
            bagSlotsGrid.childAlignment = TextAnchor.MiddleCenter;
        }

        if (bagCloseButtonObj != null)
            bagCloseButtonObj.SetActive(true);
    }

    private void ApplyBagShopDockedLayout()
    {
        if (bagWindowRect != null)
        {
            // Fits cleanly in the 459px left margin beside ShopPanel (no overlap!)
            bagWindowRect.anchorMin = new Vector2(0f, 0.5f);
            bagWindowRect.anchorMax = new Vector2(0f, 0.5f);
            bagWindowRect.pivot = new Vector2(0f, 0.5f);
            bagWindowRect.anchoredPosition = new Vector2(14f, -64f);
            bagWindowRect.sizeDelta = new Vector2(432f, 756f);
        }

        if (bagSlotsGrid != null)
        {
            bagSlotsGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bagSlotsGrid.constraintCount = 3;
            bagSlotsGrid.cellSize = new Vector2(106f, 106f);
            bagSlotsGrid.spacing = new Vector2(14f, 16f);
            bagSlotsGrid.padding = new RectOffset(16, 16, 18, 18);
            bagSlotsGrid.childAlignment = TextAnchor.MiddleCenter;
        }

        if (bagCloseButtonObj != null)
            bagCloseButtonObj.SetActive(false);
    }

    private void RefreshPanelContents(CanvasGroup panel)
    {
        if (panel == questMenu)
        {
            var questLogUI = questMenu.GetComponentInChildren<QuestLogUI>(true);
            if (questLogUI != null) questLogUI.RefreshCurrentQuestView();
        }
        else if (panel == statsMenu)
        {
            var statsUI = statsMenu.GetComponentInChildren<StatsUI>(true);
            if (statsUI != null) statsUI.UpdateAllStats();
        }
        else if (panel == bagMenu)
        {
            var inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inv != null) inv.RefreshGoldUI();
        }
    }

    private bool IsDialogueRunning()
    {
        return GameManager.Instance?.DialogueManager != null &&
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