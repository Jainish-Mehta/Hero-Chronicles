using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HomeScreenController : MonoBehaviour
{
    private static bool hasPlayedBootIntroThisRun;

    [Header("Banner & Start UI")]
    public TMP_Text titleText;
    public TMP_Text subtitleText;
    public Button backgroundStartButton;
    public Button enterWorldButton;
    public TMP_Text enterWorldButtonLabel;
    public TMP_Text saveSummaryText;
    public TMP_Text pressHintText;
    public Button settingsButton;
    public Button quitButton;

    [Header("Shared 3-Tab Settings Modal (Title Mode)")]
    public CanvasGroup settingsCanvasGroup;
    public SettingsPanelUI settingsPanel;

    [Header("Fixed Background Camera (Movement Disabled)")]
    public Transform dioramaCamera;
    public float driftAmplitudeX = 0f;
    public float driftAmplitudeY = 0f;
    public float driftSpeed = 0f;

    private bool isSettingsOpen;
    private float readyTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasPlayedBootIntroThisRun = false;
    }

    private void Awake()
    {
        Time.timeScale = 1f;
        readyTime = Time.unscaledTime + 0.35f;

        GameManager.DestroyAllPersistentGameplayObjects();
        SaveSystem.EnsureInstance();
        SFXManager.EnsureInstance();

        if (dioramaCamera == null && Camera.main != null)
            dioramaCamera = Camera.main.transform;

        if (backgroundStartButton != null)
        {
            backgroundStartButton.onClick.RemoveAllListeners();
            backgroundStartButton.onClick.AddListener(OnEnterWorldClicked);
        }
        if (enterWorldButton != null)
        {
            enterWorldButton.onClick.RemoveAllListeners();
            enterWorldButton.onClick.AddListener(OnEnterWorldClicked);
        }
        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(ToggleSettings);
        }
        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }

        if (settingsPanel != null)
        {
            settingsPanel.isTitleScreenMode = true;
            if (settingsPanel.closeButton != null)
            {
                settingsPanel.closeButton.onClick.RemoveAllListeners();
                settingsPanel.closeButton.onClick.AddListener(CloseSettings);
            }
            if (settingsPanel.resumeButton != null)
            {
                settingsPanel.resumeButton.onClick.RemoveAllListeners();
                settingsPanel.resumeButton.onClick.AddListener(CloseSettings);
            }
        }

        if (pressHintText != null)
            pressHintText.text = "CLICK OR PRESS TO START";

        SetSettingsVisible(false);
        ApplyConfigTitle();
        RefreshStartButtonState();
    }

    private void Start()
    {
        if (!hasPlayedBootIntroThisRun)
        {
            hasPlayedBootIntroThisRun = true;
            SceneLoaderOverlay.EnsureInstance().PlayBootIntro();
        }
    }

    private void Update()
    {
        // Background stays strictly fixed (no camera drift)
        if (SceneLoaderOverlay.Instance != null && SceneLoaderOverlay.Instance.IsTransitioning)
            return;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ToggleSettings();
                return;
            }

            if (!isSettingsOpen &&
                Time.unscaledTime >= readyTime &&
                Keyboard.current.anyKey.wasPressedThisFrame)
            {
                OnEnterWorldClicked();
            }
        }
    }

    public void ApplyConfigTitle()
    {
        SceneLoaderConfig cfg = SceneLoaderConfig.Load();
        if (cfg == null) return;

        if (titleText != null && !string.IsNullOrWhiteSpace(cfg.gameTitle))
            titleText.text = cfg.gameTitle.ToUpperInvariant();
        if (subtitleText != null)
            subtitleText.text = string.IsNullOrWhiteSpace(cfg.gameSubtitle) ? "" : cfg.gameSubtitle.ToUpperInvariant();
    }

    public void RefreshStartButtonState()
    {
        bool hasSave = SaveSystem.TryPeekSavedLevel(out int savedLevel);
        if (enterWorldButtonLabel != null)
            enterWorldButtonLabel.text = "ENTER WORLD";

        if (saveSummaryText != null)
        {
            saveSummaryText.text = hasSave
                ? $"CONTINUE ADVENTURE  -  LEVEL {savedLevel}"
                : "BEGIN YOUR JOURNEY";
        }
    }

    public void OnEnterWorldClicked()
    {
        if (isSettingsOpen) return;
        if (SceneLoaderOverlay.Instance != null && SceneLoaderOverlay.Instance.IsTransitioning) return;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        bool hasSave = SaveSystem.HasSaveFile();
        SceneLoaderOverlay.EnsureInstance().LoadScene(
            SaveSystem.SinglePlayerSceneName,
            hasSave ? "ENTERING YOUR WORLD..." : "BEGINNING NEW ADVENTURE...",
            teardownGameplayBeforeLoad: true,
            waitForSaveRestore: hasSave);
    }

    public void ToggleSettings()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        SetSettingsVisible(!isSettingsOpen);
    }

    public void CloseSettings()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        SetSettingsVisible(false);
        RefreshStartButtonState();
    }

    private void SetSettingsVisible(bool visible)
    {
        isSettingsOpen = visible;
        if (settingsCanvasGroup != null)
        {
            settingsCanvasGroup.alpha = visible ? 1f : 0f;
            settingsCanvasGroup.interactable = visible;
            settingsCanvasGroup.blocksRaycasts = visible;
        }
        if (visible && settingsPanel != null)
        {
            settingsPanel.SelectTab(SettingsPanelUI.SettingsTab.Audio, playClick: false);
            settingsPanel.SyncAllControlsFromState();
        }
    }

    private void OnQuitClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}