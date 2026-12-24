using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [SerializeField] private CanvasGroup menuBar;
    private bool isMenuActive;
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

    private void Awake()
    {
        if (mobileControls == null) mobileControls = GameObject.Find("MobileControls");
        if (characterSwitchHud == null) characterSwitchHud = GameObject.Find("Character Switch");
        if (inventoryHud == null) inventoryHud = GameObject.Find("Inventory Canvas");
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

    private void SetHudVisible(bool visible)
    {
        if (characterSwitchHud != null) characterSwitchHud.SetActive(visible);
        if (inventoryHud != null) inventoryHud.SetActive(visible);
    }

    private void SetMenuState(CanvasGroup canvasGroup, bool isActive)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = isActive ? 1 : 0;
        canvasGroup.interactable = isActive;
        canvasGroup.blocksRaycasts = isActive;
    }
}
