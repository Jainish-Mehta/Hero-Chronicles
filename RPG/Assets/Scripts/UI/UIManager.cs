using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [SerializeField] private CanvasGroup menuBar;
    private bool isMenuActive;
    private bool hasExternalQuestPause;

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

    private CanvasGroup characterSwitchCanvasGroup;
    private CanvasGroup inventoryCanvasGroup;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        if (mobileControls == null) mobileControls = GameObject.Find("MobileControls");
        if (characterSwitchHud == null) characterSwitchHud = GameObject.Find("Character Switch");
        if (inventoryHud == null) inventoryHud = GameObject.Find("Inventory Canvas");

        characterSwitchCanvasGroup = GetOrAddCanvasGroup(characterSwitchHud);
        inventoryCanvasGroup = GetOrAddCanvasGroup(inventoryHud);
    }

    private void OnEnable()
    {
        PauseManager.OnPauseStateChanged += HandlePauseStateChanged;
    }

    private void OnDisable()
    {
        PauseManager.OnPauseStateChanged -= HandlePauseStateChanged;
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        // Always hide touch joystick/attack when paused (menus, dialogue, shop, quest).
        if (mobileControls != null)
            mobileControls.SetActive(!isPaused);
    }

    public void ToggleMenu(CanvasGroup canvasGroup)
    {
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);

        if (canvasGroup != null)
        {
            SetMenuState(canvasGroup, true);
            SetMenuState(menuBar, false);
            SetHudVisible(false);

            if (canvasGroup == questMenu)
            {
                var questLogUI = questMenu.GetComponentInChildren<QuestLogUI>(true);
                if (questLogUI != null) questLogUI.RefreshCurrentQuestView();
            }
        }
    }

    public void ToggleMainMenu()
    {
        // If QuestCanvas was opened externally (by NPC/QuestBoard), close it cleanly first.
        if (hasExternalQuestPause)
        {
            CloseQuestPanel();
            return;
        }

        isMenuActive = !isMenuActive;

        if (isMenuActive)
            PauseManager.RequestPause();
        else
            PauseManager.ReleasePause();

        SetMenuState(menuBar, isMenuActive);

        if (menuToggleImage != null)
            menuToggleImage.sprite = isMenuActive ? closeSprite : openSprite;

        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetMenuState(questMenu, false);
        SetHudVisible(!isMenuActive);
    }

    public void OpenQuestPanelExternal()
    {
        SetMenuState(menuBar, false);
        SetMenuState(statsMenu, false);
        SetMenuState(skillMenu, false);
        SetHudVisible(false);

        if (!isMenuActive && !hasExternalQuestPause)
        {
            hasExternalQuestPause = true;
            PauseManager.RequestPause();
        }

        SetMenuState(questMenu, true);
    }

    public void CloseQuestPanel()
    {
        SetMenuState(questMenu, false);
        SetMenuState(menuBar, false);

        if (hasExternalQuestPause)
        {
            hasExternalQuestPause = false;
            PauseManager.ReleasePause();
        }
        else if (isMenuActive)
        {
            isMenuActive = false;
            if (menuToggleImage != null)
                menuToggleImage.sprite = openSprite;
            PauseManager.ReleasePause();
        }

        SetHudVisible(true);
    }

    private void SetHudVisible(bool visible)
    {
        if (characterSwitchCanvasGroup != null)
            SetMenuState(characterSwitchCanvasGroup, visible);
        else if (characterSwitchHud != null)
            characterSwitchHud.SetActive(visible);

        if (inventoryCanvasGroup != null)
            SetMenuState(inventoryCanvasGroup, visible);
        else if (inventoryHud != null)
            inventoryHud.SetActive(visible);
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
