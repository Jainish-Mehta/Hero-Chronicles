using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ModeSelector : MonoBehaviour
{
    [Header("Main Selection UI")]
    public GameObject selectionCanvas; // The container for Host/Join/Code buttons

    [Header("Sub-Panels")]
    public GameObject createPanel;
    public GameObject listPanel;
    public GameObject useCodePanel;
    public GameObject codeButton;

    [Header("Background Elements")]
    public GameObject listBackground; // Your background image

    public TMP_Text USE;
    public TMP_Text Back;

    [Header("Logic Components to Freeze")]
    [Tooltip("Drag the specific scripts (MobileCreateSession, etc.) here.")]
    public MonoBehaviour hostLogicScript;
    public MonoBehaviour listLogicScript;
    public MonoBehaviour codeLogicScript;

    [Header("Main Buttons")]
    public Button hostModeButton;
    public Button joinModeButton;
    public Button useCodeButton;

    private void Start()
    {
        // Force everything to a clean state at the start
        OnBackClicked();

        // Setup Button Listeners
        if (hostModeButton != null) hostModeButton.onClick.AddListener(OnHostClicked);
        if (joinModeButton != null) joinModeButton.onClick.AddListener(OnJoinClicked);
        if (useCodeButton != null) useCodeButton.onClick.AddListener(OnUseCodeClicked);
    }

    public void OnHostClicked()
    {
        // 1. Hide the main menu buttons
        selectionCanvas?.SetActive(false);

        // 2. Hide the background and Join UI elements explicitly
        listBackground?.SetActive(false);
        listPanel?.SetActive(false); // Add this to ensure Join list is gone
        useCodePanel?.SetActive(false); // Add this to ensure Code entry is gone
        codeButton?.SetActive(false);

        // 3. Show ONLY the host/create panel
        ShowOnlyPanel(createPanel);

        // 4. Kill the logic for searching for rooms
        ToggleLogic(true, false, false);
    }

    public void OnJoinClicked()
    {
        // Change: Instead of hiding the whole selection UI, 
        // we keep it active so the "Use Code" button is still reachable.
        // Or, if you want it to look like a separate page, use the logic below:

        selectionCanvas?.SetActive(false);
        listBackground?.SetActive(true);
        codeButton?.SetActive(true);
        USE.gameObject.SetActive(true);
        Back.gameObject.SetActive(false);
        ShowOnlyPanel(listPanel);

        // This ensures the List Logic is running so it can find rooms
        ToggleLogic(false, true, true);
    }

    public void OnUseCodeClicked()
    {
        // Toggle Logic
        if (useCodePanel != null && useCodePanel.activeSelf)
        {
            OnJoinClicked();
            return;
        }

        selectionCanvas?.SetActive(false); // Hide buttons so the Input Field is clear
        listBackground?.SetActive(false);
        ShowOnlyPanel(useCodePanel);
        ToggleLogic(false, false, true);
        Back.gameObject.SetActive(true);
        USE.gameObject.SetActive(false);
    }

    public void OnBackClicked()
    {
        // Disable all multiplayer logic so they don't run in the background
        ToggleLogic(false, false, false);

        // Reset UI visibility
        if (createPanel != null) createPanel.SetActive(false);
        if (listPanel != null) listPanel.SetActive(false);
        if (useCodePanel != null) useCodePanel.SetActive(false);
        if (listBackground != null) listBackground.SetActive(false);

        if (selectionCanvas != null) selectionCanvas.SetActive(true);
    }

    private void ShowOnlyPanel(GameObject panelToShow)
    {
        if (createPanel != null) createPanel.SetActive(panelToShow == createPanel);
        if (listPanel != null) listPanel.SetActive(panelToShow == listPanel);
        if (useCodePanel != null) useCodePanel.SetActive(panelToShow == useCodePanel);
    }

    private void ToggleLogic(bool host, bool list, bool code)
    {
        //if (hostLogicScript != null) hostLogicScript.enabled = host;
        if (listLogicScript != null) listLogicScript.enabled = list;
        if (codeLogicScript != null) codeLogicScript.enabled = code;
    }
}