using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [SerializeField] private CanvasGroup menuBar;
    private bool isMenuActive;
    private bool hasExternalQuestPause;
    private bool hasUiPause;

    [SerializeField] private CanvasGroup statsMenu;
    [SerializeField] private CanvasGroup skillMenu;
    [SerializeField] private CanvasGroup questMenu;

    [SerializeField] private Image menuToggleImage;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Sprite closeSprite;

    [Header("Optional HUD Auto-Hide")]
    [SerializeField] private GameObject mobileControls;
    [SerializeField] private GameObject characterSwitchHud;
    [SerializeField] private GameObject inventoryHud;
    [SerializeField] private GameObject gameUiHud;
    [SerializeField] private GameObject expHud;

    private CanvasGroup characterSwitchCanvasGroup;
    private CanvasGroup inventoryCanvasGroup;
    private CanvasGroup gameUiCanvasGroup;
    private CanvasGroup expCanvasGroup;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        if (mobileControls == null) mobileControls = GameObject.Find("MobileControls");
        if (characterSwitchHud == null) characterSwitchHud = GameObject.Find("Character Switch");
        if (inventoryHud == null) inventoryHud = GameObject.Find("Inventory Canvas");
        if (gameUiHud == null) gameUiHud = GameObject.Find("Game UI");
        if (expHud == null) expHud = GameObject.Find("ExpCanvas");

        characterSwitchCanvasGroup = GetOrAddCanvasGroup(characterSwitchHud);
        inventoryCanvasGroup = GetOrAddCanvasGroup(inventoryHud);
        gameUiCanvasGroup = GetOrAddCanvasGroup(gameUiHud);
        expCanvasGroup = GetOrAddCanvasGroup(expHud);
    }

    private void OnEnable()
    {
        PauseManager.OnPauseStateChanged += HandlePauseStateChanged;
    }

    private void OnDisable()
    {
        PauseManager.OnPauseStateChanged -= HandlePauseStateChanged;
        EnsureUnpaused();
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        // Always hide touch joystick/attack when paused (menus, dialogue, shop, quest).
        if (mobileControls != null)
            mobileControls.SetActive(!isPaused);
    }

    public void ToggleMenu(CanvasGroup canvasGroup)
    {
        if (IsDialogueRunning()) return;

        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);

        if (canvasGroup != null)
        {
            isMenuActive = true;
            hasExternalQuestPause = false;
            EnsurePaused();

            SetMenuState(canvasGroup, true);
            SetMenuState(menuBar, false);
            SetHudVisible(false);
            UpdateToggleSprite(true);
            RefreshPanelContents(canvasGroup);
        }
    }

    public void TogglePanelByHotkey(CanvasGroup targetPanel)
    {
        if (targetPanel == null || IsDialogueRunning()) return;

        bool alreadyOpen = targetPanel.alpha > 0.5f && targetPanel.interactable;
        if (alreadyOpen)
        {
            CloseAllMenus();
            return;
        }

        SetMenuState(menuBar, false);
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);

        isMenuActive = true;
        hasExternalQuestPause = false;
        EnsurePaused();

        SetMenuState(targetPanel, true);
        SetHudVisible(false);
        UpdateToggleSprite(true);
        RefreshPanelContents(targetPanel);
    }

    public void ToggleMainMenu()
    {
        if (hasUiPause || hasExternalQuestPause || isMenuActive)
        {
            CloseAllMenus();
            return;
        }

        if (IsDialogueRunning()) return;

        isMenuActive = true;
        EnsurePaused();

        SetMenuState(menuBar, true);
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);
        SetHudVisible(false);
        UpdateToggleSprite(true);
    }

    public void OpenQuestPanelExternal()
    {
        SetMenuState(menuBar, false);
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetHudVisible(false);

        hasExternalQuestPause = true;
        isMenuActive = false;
        EnsurePaused();

        SetMenuState(questMenu, true);
        UpdateToggleSprite(true);
    }

    public void CloseQuestPanel()
    {
        CloseAllMenus();
    }

    public void CloseAllMenus()
    {
        SetMenuState(menuBar, false);
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);

        isMenuActive = false;
        hasExternalQuestPause = false;
        UpdateToggleSprite(false);
        SetHudVisible(true);
        EnsureUnpaused();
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
        if (menuToggleImage != null)
            menuToggleImage.sprite = isOpen ? closeSprite : openSprite;
    }

    private void SetHudVisible(bool visible)
    {
        SetHudGroup(characterSwitchCanvasGroup, characterSwitchHud, visible);
        SetHudGroup(inventoryCanvasGroup, inventoryHud, visible);
        SetHudGroup(gameUiCanvasGroup, gameUiHud, visible);
        SetHudGroup(expCanvasGroup, expHud, visible);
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