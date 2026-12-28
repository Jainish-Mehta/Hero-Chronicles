using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SettingsPanelUI : MonoBehaviour
{
    public const string PrefMasterVolume = "Dungeon_MasterVolume";
    public const string PrefMasterMuted = "Dungeon_MasterMuted";

    // Hooks for Phase 2 SaveSystem & SceneLoader (zero hard coupling)
    public static event Action OnManualSaveRequested;
    public static event Action OnResetSaveRequested;
    public static event Action OnReturnToTitleRequested;

    public enum SettingsTab
    {
        Audio = 0,
        Gameplay = 1,
        System = 2
    }

    [Header("Mode")]
    public bool isTitleScreenMode = false;

    [Header("Tabs & Pages")]
    public Button audioTabButton;
    public Button gameplayTabButton;
    public Button systemTabButton;
    public GameObject audioPage;
    public GameObject gameplayPage;
    public GameObject systemPage;

    [Header("Audio Tab Controls")]
    public Slider masterSlider;
    public TMP_Text masterValueText;
    public Button masterMuteButton;
    public TMP_Text masterMuteLabel;

    public Slider bgmSlider;
    public TMP_Text bgmValueText;
    public Button bgmMuteButton;
    public TMP_Text bgmMuteLabel;

    public Slider sfxSlider;
    public TMP_Text sfxValueText;
    public Button sfxMuteButton;
    public TMP_Text sfxMuteLabel;

    [Header("Gameplay Tab Controls")]
    public Button damagePopupsToggleButton;
    public TMP_Text damagePopupsToggleLabel;
    public Button regenPopupsToggleButton;
    public TMP_Text regenPopupsToggleLabel;

    [Header("System Tab Controls")]
    public Button saveGameButton;
    public Button returnToTitleButton;
    public Button resetSaveButton;
    public Button quitGameButton;

    [Header("Double-Confirm Reset Modal")]
    public GameObject resetConfirmOverlay;
    public TMP_Text resetConfirmTitleText;
    public TMP_Text resetConfirmBodyText;
    public Button resetConfirmActionButton;
    public TMP_Text resetConfirmActionLabel;
    public Button resetCancelButton;

    [Header("Footer / Close")]
    public Button resumeButton;
    public Button closeButton;

    private SettingsTab currentTab = SettingsTab.Audio;
    private float masterVolume = 1f;
    private bool masterMuted;
    private int resetConfirmStep;

    private static readonly Color ActiveTabTint = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabTint = new Color(0.72f, 0.76f, 0.84f, 1f);
    private static readonly Color ToggleOnColor = new Color(0.54f, 0.82f, 0.62f, 1f);
    private static readonly Color ToggleOffColor = new Color(0.76f, 0.50f, 0.52f, 1f);

    private void Awake()
    {
        LoadAndApplyAudioPrefs();
        BindAllControls();
        HideResetConfirm();
    }

    private void OnEnable()
    {
        SyncAllControlsFromState();
        HideResetConfirm();
        SelectTab(currentTab, playClick: false);
    }

    private void LoadAndApplyAudioPrefs()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, 1f));
        masterMuted = PlayerPrefs.GetInt(PrefMasterMuted, 0) == 1;
        AudioListener.volume = masterMuted ? 0f : masterVolume;
        SFXManager.EnsureInstance();
    }

    private void BindAllControls()
    {
        BindClick(audioTabButton, () => SelectTab(SettingsTab.Audio, true));
        BindClick(gameplayTabButton, () => SelectTab(SettingsTab.Gameplay, true));
        BindClick(systemTabButton, () => SelectTab(SettingsTab.System, true));

        if (masterSlider != null)
        {
            masterSlider.onValueChanged.RemoveAllListeners();
            masterSlider.onValueChanged.AddListener(OnMasterSliderChanged);
        }
        BindClick(masterMuteButton, OnMasterMuteClicked);

        if (bgmSlider != null)
        {
            bgmSlider.onValueChanged.RemoveAllListeners();
            bgmSlider.onValueChanged.AddListener(OnBgmSliderChanged);
        }
        BindClick(bgmMuteButton, OnBgmMuteClicked);

        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveAllListeners();
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
        }
        BindClick(sfxMuteButton, OnSfxMuteClicked);

        BindClick(damagePopupsToggleButton, OnDamagePopupsToggleClicked);
        BindClick(regenPopupsToggleButton, OnRegenPopupsToggleClicked);

        BindClick(saveGameButton, OnSaveGameClicked);
        BindClick(returnToTitleButton, OnReturnToTitleClicked);
        BindClick(resetSaveButton, OnStartResetFlowClicked);
        BindClick(quitGameButton, OnQuitGameClicked);

        BindClick(resetConfirmActionButton, OnAdvanceResetConfirmClicked);
        BindClick(resetCancelButton, HideResetConfirm);

        BindClick(resumeButton, CloseSettings);
        BindClick(closeButton, CloseSettings);
    }

    public void SelectTab(SettingsTab tab, bool playClick = false)
    {
        currentTab = tab;
        if (playClick && SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        if (audioPage != null) audioPage.SetActive(tab == SettingsTab.Audio);
        if (gameplayPage != null) gameplayPage.SetActive(tab == SettingsTab.Gameplay);
        if (systemPage != null) systemPage.SetActive(tab == SettingsTab.System);

        StyleTab(audioTabButton, tab == SettingsTab.Audio);
        StyleTab(gameplayTabButton, tab == SettingsTab.Gameplay);
        StyleTab(systemTabButton, tab == SettingsTab.System);

        if (tab == SettingsTab.System)
        {
            if (saveGameButton != null) saveGameButton.gameObject.SetActive(!isTitleScreenMode);
            if (returnToTitleButton != null) returnToTitleButton.gameObject.SetActive(!isTitleScreenMode);
        }

        SyncAllControlsFromState();
    }

    public void SyncAllControlsFromState()
    {
        // Master
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(masterVolume);
        UpdateAudioRow(masterValueText, masterMuteButton, masterMuteLabel, masterVolume, masterMuted);

        // BGM
        BGMManager bgm = BGMManager.Instance != null
            ? BGMManager.Instance
            : FindAnyObjectByType<BGMManager>(FindObjectsInactive.Include);
        float bgmVol = bgm != null ? bgm.GetVolume() : PlayerPrefs.GetFloat(BGMManager.PrefBgmVolume, 0.5f);
        bool bgmMute = bgm != null ? bgm.IsMuted() : PlayerPrefs.GetInt(BGMManager.PrefBgmMuted, 0) == 1;
        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgmVol);
        UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, bgmVol, bgmMute);

        // SFX
        SFXManager sfx = SFXManager.EnsureInstance();
        float sfxVol = sfx != null ? sfx.GetVolume() : PlayerPrefs.GetFloat(SFXManager.PrefSfxVolume, 0.85f);
        bool sfxMute = sfx != null ? sfx.IsMuted() : PlayerPrefs.GetInt(SFXManager.PrefSfxMuted, 0) == 1;
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfxVol);
        UpdateAudioRow(sfxValueText, sfxMuteButton, sfxMuteLabel, sfxVol, sfxMute);

        // Gameplay toggles
        UpdateToggleVisual(damagePopupsToggleButton, damagePopupsToggleLabel, FloatingDamageManager.GetDamagePopupsEnabled());
        UpdateToggleVisual(regenPopupsToggleButton, regenPopupsToggleLabel, FloatingDamageManager.GetPassiveRegenPopupsEnabled());
    }

    // --- Audio Handlers ---

    private void OnMasterSliderChanged(float value)
    {
        masterVolume = Mathf.Clamp01(value);
        if (masterVolume > 0.01f) masterMuted = false;
        AudioListener.volume = masterMuted ? 0f : masterVolume;
        PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
        PlayerPrefs.SetInt(PrefMasterMuted, masterMuted ? 1 : 0);
        PlayerPrefs.Save();
        UpdateAudioRow(masterValueText, masterMuteButton, masterMuteLabel, masterVolume, masterMuted);
    }

    private void OnMasterMuteClicked()
    {
        masterMuted = !masterMuted;
        AudioListener.volume = masterMuted ? 0f : masterVolume;
        PlayerPrefs.SetInt(PrefMasterMuted, masterMuted ? 1 : 0);
        PlayerPrefs.Save();
        UpdateAudioRow(masterValueText, masterMuteButton, masterMuteLabel, masterVolume, masterMuted);
    }

    private void OnBgmSliderChanged(float value)
    {
        BGMManager bgm = BGMManager.Instance != null
            ? BGMManager.Instance
            : FindAnyObjectByType<BGMManager>(FindObjectsInactive.Include);
        if (bgm != null)
        {
            bgm.SetVolume(value);
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, bgm.GetVolume(), bgm.IsMuted());
        }
        else
        {
            PlayerPrefs.SetFloat(BGMManager.PrefBgmVolume, Mathf.Clamp01(value));
            PlayerPrefs.SetInt(BGMManager.PrefBgmMuted, 0);
            PlayerPrefs.Save();
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, value, false);
        }
    }

    private void OnBgmMuteClicked()
    {
        BGMManager bgm = BGMManager.Instance != null
            ? BGMManager.Instance
            : FindAnyObjectByType<BGMManager>(FindObjectsInactive.Include);
        if (bgm != null)
        {
            bgm.SetMuted(!bgm.IsMuted());
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, bgm.GetVolume(), bgm.IsMuted());
        }
        else
        {
            bool nextMute = PlayerPrefs.GetInt(BGMManager.PrefBgmMuted, 0) == 0;
            PlayerPrefs.SetInt(BGMManager.PrefBgmMuted, nextMute ? 1 : 0);
            PlayerPrefs.Save();
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, PlayerPrefs.GetFloat(BGMManager.PrefBgmVolume, 0.5f), nextMute);
        }
    }

    private void OnSfxSliderChanged(float value)
    {
        SFXManager sfx = SFXManager.EnsureInstance();
        sfx.SetVolume(value);
        UpdateAudioRow(sfxValueText, sfxMuteButton, sfxMuteLabel, sfx.GetVolume(), sfx.IsMuted());
    }

    private void OnSfxMuteClicked()
    {
        SFXManager sfx = SFXManager.EnsureInstance();
        sfx.SetMuted(!sfx.IsMuted());
        UpdateAudioRow(sfxValueText, sfxMuteButton, sfxMuteLabel, sfx.GetVolume(), sfx.IsMuted());
    }

    // --- Gameplay Handlers ---

    private void OnDamagePopupsToggleClicked()
    {
        bool next = !FloatingDamageManager.GetDamagePopupsEnabled();
        FloatingDamageManager.SetDamagePopupsEnabled(next);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        UpdateToggleVisual(damagePopupsToggleButton, damagePopupsToggleLabel, next);
    }

    private void OnRegenPopupsToggleClicked()
    {
        bool next = !FloatingDamageManager.GetPassiveRegenPopupsEnabled();
        FloatingDamageManager.SetPassiveRegenPopupsEnabled(next);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        UpdateToggleVisual(regenPopupsToggleButton, regenPopupsToggleLabel, next);
    }

    // --- System Handlers ---

    private void OnSaveGameClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (OnManualSaveRequested != null)
        {
            OnManualSaveRequested.Invoke();
        }
        else
        {
            GameToastUI.Show("SETTINGS SAVED", "Preferences saved. Full world Save/Load arrives in Phase 2.");
        }
    }

    private void OnReturnToTitleClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        CloseSettings();

        if (OnReturnToTitleRequested != null)
        {
            OnReturnToTitleRequested.Invoke();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene("Home Scene");
    }

    private void OnStartResetFlowClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        resetConfirmStep = 1;
        ShowResetConfirmStep(1);
    }

    private void OnAdvanceResetConfirmClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (resetConfirmStep == 1)
        {
            resetConfirmStep = 2;
            ShowResetConfirmStep(2);
            return;
        }

        ExecuteFullProgressReset();
    }

    private void ShowResetConfirmStep(int step)
    {
        if (resetConfirmOverlay == null) return;
        resetConfirmOverlay.SetActive(true);

        if (step == 1)
        {
            if (resetConfirmTitleText != null) resetConfirmTitleText.text = "RESET PROGRESS (STEP 1 OF 2)";
            if (resetConfirmBodyText != null) resetConfirmBodyText.text = "This will erase your saved level, quests, inventory, gold, and unlocked waypoints.\n\nAudio & gameplay settings will be kept.";
            if (resetConfirmActionLabel != null) resetConfirmActionLabel.text = "CONTINUE";
        }
        else
        {
            if (resetConfirmTitleText != null) resetConfirmTitleText.text = "FINAL CONFIRMATION (STEP 2 OF 2)";
            if (resetConfirmBodyText != null) resetConfirmBodyText.text = "Are you completely sure?\nYour world will restart fresh at Level 1.\nThis action cannot be undone.";
            if (resetConfirmActionLabel != null) resetConfirmActionLabel.text = "ERASE & RESTART";
        }
    }

    private void HideResetConfirm()
    {
        resetConfirmStep = 0;
        if (resetConfirmOverlay != null) resetConfirmOverlay.SetActive(false);
    }

    private void ExecuteFullProgressReset()
    {
        HideResetConfirm();

        // Clear gameplay PlayerPrefs (keep Audio & Gameplay prefs intact)
        PlayerPrefs.DeleteKey(QuickUseSlotUI.EquippedPrefKey);
        TeleportPoint[] waypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] != null && !string.IsNullOrEmpty(waypoints[i].waypointId))
                PlayerPrefs.DeleteKey("Dungeon_WP_" + waypoints[i].waypointId);
        }
        PlayerPrefs.Save();

        if (OnResetSaveRequested != null)
        {
            CloseSettings();
            OnResetSaveRequested.Invoke();
            return;
        }

        // Fallback fresh reload before Phase 2 SaveSystem is installed
        CloseSettings();
        Time.timeScale = 1f;
        DestroyDontDestroyGameplaySingletons();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private static void DestroyDontDestroyGameplaySingletons()
    {
        if (GameManager.Instance != null)
        {
            GameObject gmGo = GameManager.Instance.gameObject;
            GameManager.Instance = null;
            Destroy(gmGo);
        }
        if (QuestManager.Instance != null)
        {
            GameObject qmGo = QuestManager.Instance.gameObject;
            QuestManager.Instance = null;
            Destroy(qmGo);
        }
    }

    private void OnQuitGameClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (OnManualSaveRequested != null) OnManualSaveRequested.Invoke();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void CloseSettings()
    {
        HideResetConfirm();
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (UIManager.Instance != null)
            UIManager.Instance.CloseAllMenus();
    }

    // --- Visual Helpers ---

    private static void UpdateAudioRow(TMP_Text valTxt, Button muteBtn, TMP_Text muteLbl, float vol, bool muted)
    {
        if (valTxt != null)
            valTxt.text = muted ? "MUTED" : $"{Mathf.RoundToInt(vol * 100f)}%";

        if (muteLbl != null)
            muteLbl.text = muted ? "UNMUTE" : "MUTE";

        if (muteBtn != null && muteBtn.targetGraphic != null)
            muteBtn.targetGraphic.color = muted ? ToggleOffColor : ToggleOnColor;
    }

    private static void UpdateToggleVisual(Button btn, TMP_Text lbl, bool isOn)
    {
        if (lbl != null) lbl.text = isOn ? "ON" : "OFF";
        if (btn != null && btn.targetGraphic != null)
            btn.targetGraphic.color = isOn ? ToggleOnColor : ToggleOffColor;
    }

    private static void StyleTab(Button btn, bool active)
    {
        if (btn == null) return;
        if (btn.targetGraphic != null)
            btn.targetGraphic.color = active ? ActiveTabTint : InactiveTabTint;
        btn.transform.localScale = active ? new Vector3(1.05f, 1.05f, 1f) : Vector3.one;
    }

    private static void BindClick(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
    }
}