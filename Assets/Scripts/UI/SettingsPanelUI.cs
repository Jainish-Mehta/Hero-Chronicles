using System;
using System.Collections.Generic;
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
    private float lastMasterVolume = 1f;
    private bool masterMuted;
    private int resetConfirmStep;

    // Runtime Audio Slider Polish + Bottom-Right "MORE >>" + 2-Column In-Game SFX Mixer
    private bool audioUiPolished;
    private bool isAdvancedAudioOpen;
    private GameObject moreAudioFooterRow;
    private Button moreAudioButton;
    private GameObject advancedAudioViewRoot;
    private readonly List<AdvancedMixerRow> advancedMixerRows = new List<AdvancedMixerRow>(40);

    private class AdvancedMixerRow
    {
        public SfxMixerChannel channel;
        public Slider slider;
        public TMP_Text valueText;
    }

    private static readonly Color ActiveTabTint = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabTint = new Color(0.72f, 0.76f, 0.84f, 1f);
    private static readonly Color ToggleOnColor = new Color(0.54f, 0.82f, 0.62f, 1f);
    private static readonly Color ToggleOffColor = new Color(0.76f, 0.50f, 0.52f, 1f);

    private void Awake()
    {
        LoadAndApplyAudioPrefs();
        BindAllControls();
        EnsureAudioSliderPolishAndMoreSection();
        HideResetConfirm();
    }

    private void OnEnable()
    {
        EnsureAudioSliderPolishAndMoreSection();
        HideAdvancedAudioView(playClick: false);
        SyncAllControlsFromState();
        HideResetConfirm();
        SelectTab(currentTab, playClick: false);
    }

    private void OnDisable()
    {
        if (SFXManager.Instance != null)
            SFXManager.Instance.SaveAllChannelPrefs();
    }

    private void LoadAndApplyAudioPrefs()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, 1f));
        lastMasterVolume = masterVolume >= 0.05f ? masterVolume : 0.50f;
        masterMuted = PlayerPrefs.GetInt(PrefMasterMuted, 0) == 1 || masterVolume <= 0.005f;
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
        BindClick(resetCancelButton, () => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); HideResetConfirm(); });

        BindClick(resumeButton, CloseSettings);
        BindClick(closeButton, CloseSettings);
    }

    public void SelectTab(SettingsTab tab, bool playClick = false)
    {
        currentTab = tab;
        if (playClick && SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        HideAdvancedAudioView(playClick: false);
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
        if (masterVolume <= 0.005f)
        {
            masterVolume = 0f;
            masterMuted = true;
        }
        else
        {
            if (masterVolume >= 0.05f) lastMasterVolume = masterVolume;
            masterMuted = false;
        }
        AudioListener.volume = masterMuted ? 0f : masterVolume;
        PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
        PlayerPrefs.SetInt(PrefMasterMuted, masterMuted ? 1 : 0);
        PlayerPrefs.Save();
        UpdateAudioRow(masterValueText, masterMuteButton, masterMuteLabel, masterVolume, masterMuted);
    }

    private void OnMasterMuteClicked()
    {
        masterMuted = !masterMuted;
        if (!masterMuted && masterVolume <= 0.005f)
            masterVolume = Mathf.Clamp01(lastMasterVolume >= 0.05f ? lastMasterVolume : 0.50f);

        AudioListener.volume = masterMuted ? 0f : masterVolume;
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(masterVolume);
        if (!masterMuted && SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        PlayerPrefs.SetFloat(PrefMasterVolume, masterVolume);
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
            float v = Mathf.Clamp01(value);
            bool muted = v <= 0.005f;
            if (muted) v = 0f;
            PlayerPrefs.SetFloat(BGMManager.PrefBgmVolume, v);
            PlayerPrefs.SetInt(BGMManager.PrefBgmMuted, muted ? 1 : 0);
            PlayerPrefs.Save();
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, v, muted);
        }
    }

    private void OnBgmMuteClicked()
    {
        BGMManager bgm = BGMManager.Instance != null
            ? BGMManager.Instance
            : FindAnyObjectByType<BGMManager>(FindObjectsInactive.Include);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (bgm != null)
        {
            bgm.SetMuted(!bgm.IsMuted());
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgm.GetVolume());
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, bgm.GetVolume(), bgm.IsMuted());
        }
        else
        {
            bool nextMute = PlayerPrefs.GetInt(BGMManager.PrefBgmMuted, 0) == 0;
            float vol = PlayerPrefs.GetFloat(BGMManager.PrefBgmVolume, 0.5f);
            if (!nextMute && vol <= 0.005f) vol = 0.25f;
            PlayerPrefs.SetFloat(BGMManager.PrefBgmVolume, vol);
            PlayerPrefs.SetInt(BGMManager.PrefBgmMuted, nextMute ? 1 : 0);
            PlayerPrefs.Save();
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(vol);
            UpdateAudioRow(bgmValueText, bgmMuteButton, bgmMuteLabel, vol, nextMute);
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
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx.GetVolume());
        if (!sfx.IsMuted()) sfx.PlayUiClick();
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
        HideAdvancedAudioView(playClick: false);
        if (SFXManager.Instance != null)
        {
            SFXManager.Instance.SaveAllChannelPrefs();
            SFXManager.Instance.PlayUiClick();
        }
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

    // =========================================================================
    // AUDIO SLIDER FIT POLISH + BOTTOM-RIGHT "MORE >>" + 2-COLUMN SFX MIXER
    // =========================================================================

    private void EnsureAudioSliderPolishAndMoreSection()
    {
        if (audioUiPolished || audioPage == null) return;
        audioUiPolished = true;

        // 1. Tighten AudioPage spacing & row height slightly so all 3 rows + bottom-right "MORE >>" fit cleanly inside BodyInset
        VerticalLayoutGroup vlg = audioPage.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.padding = new RectOffset(0, 0, 4, 0);
        }

        FixMainAudioRowAndSlider(masterSlider);
        FixMainAudioRowAndSlider(bgmSlider);
        FixMainAudioRowAndSlider(sfxSlider);

        // 2. Add bottom-right "MORE >>" button footer inside AudioPage
        BuildMoreAudioFooterButton();
    }

    private static void FixMainAudioRowAndSlider(Slider slider)
    {
        if (slider == null) return;

        // Compact row height slightly (154 -> 138) so 3 rows + footer fit with generous breathing room
        Transform rowTf = slider.transform.parent;
        if (rowTf != null)
        {
            LayoutElement le = rowTf.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.minHeight = 138f;
                le.preferredHeight = 138f;
            }
        }

        // Fit slider container cleanly inside the lower half of the riveted border (well above bottom edge!)
        RectTransform sRt = slider.GetComponent<RectTransform>();
        if (sRt != null)
        {
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.80f, 0.50f);
            sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.offsetMin = new Vector2(28f, 16f);
            sRt.offsetMax = new Vector2(-24f, -6f);
        }

        // Slim track bar (centered vertically inside slider rect)
        Transform bgTf = slider.transform.Find("Background");
        if (bgTf is RectTransform bgRt)
        {
            bgRt.anchorMin = new Vector2(0f, 0.30f);
            bgRt.anchorMax = new Vector2(1f, 0.70f);
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
        }

        // Match Fill Area strictly to Background vertical bounds so gold fill sits flush inside dark track!
        Transform fillAreaTf = slider.transform.Find("Fill Area");
        if (fillAreaTf is RectTransform faRt)
        {
            faRt.anchorMin = new Vector2(0f, 0.30f);
            faRt.anchorMax = new Vector2(1f, 0.70f);
            faRt.pivot = new Vector2(0.5f, 0.5f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;
        }
        if (slider.fillRect != null)
        {
            slider.fillRect.offsetMin = Vector2.zero;
            slider.fillRect.offsetMax = Vector2.zero;
        }

        // Fit Handle cleanly inside the slider height (zero overshoot past the riveted row border!)
        Transform handleAreaTf = slider.transform.Find("Handle Slide Area");
        if (handleAreaTf is RectTransform haRt)
        {
            haRt.anchorMin = new Vector2(0f, 0.14f);
            haRt.anchorMax = new Vector2(1f, 0.86f);
            haRt.pivot = new Vector2(0.5f, 0.5f);
            haRt.offsetMin = new Vector2(10f, 0f);
            haRt.offsetMax = new Vector2(-10f, 0f);
        }
        if (slider.handleRect != null)
        {
            slider.handleRect.sizeDelta = new Vector2(18f, 0f);
            slider.handleRect.anchoredPosition = new Vector2(slider.handleRect.anchoredPosition.x, 0f);
        }
    }

    private void BuildMoreAudioFooterButton()
    {
        if (moreAudioFooterRow != null || audioPage == null) return;

        int uiLayer = audioPage.layer;
        moreAudioFooterRow = new GameObject("MoreAudioFooter", typeof(RectTransform), typeof(LayoutElement));
        moreAudioFooterRow.transform.SetParent(audioPage.transform, false);
        moreAudioFooterRow.layer = uiLayer;

        LayoutElement le = moreAudioFooterRow.GetComponent<LayoutElement>();
        le.minHeight = 64f;
        le.preferredHeight = 64f;

        // Right-aligned "MORE >>" button sitting at bottom right of Audio section
        Image btnTemplate = masterMuteButton != null ? masterMuteButton.targetGraphic as Image : null;
        TMP_FontAsset font = ResolveSettingsFont();
        Material outlineMat = ResolveSettingsOutlineMaterial();

        GameObject btnGo = new GameObject("MoreAudioBtn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(moreAudioFooterRow.transform, false);
        btnGo.layer = uiLayer;

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(280f, 60f);

        Image img = btnGo.GetComponent<Image>();
        ApplyStyledButtonSprite(img, btnTemplate, new Color(0.68f, 0.84f, 0.96f, 1f), new Color(0.20f, 0.30f, 0.42f, 1f));

        moreAudioButton = btnGo.GetComponent<Button>();
        moreAudioButton.targetGraphic = img;
        moreAudioButton.onClick.AddListener(OpenAdvancedAudioView);

        TMP_Text lbl = CreateAdvText(btnGo.transform, "Label", "MORE AUDIO", 28f, new Color(1f, 0.97f, 0.88f, 1f), TextAlignmentOptions.Center, font, outlineMat);
        lbl.enableAutoSizing = true;
        lbl.fontSizeMin = 20f;
        lbl.fontSizeMax = 28f;
        StretchRect(lbl.rectTransform, 14f, 6f);
    }

    public void OpenAdvancedAudioView()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        EnsureAdvancedAudioViewBuilt();
        if (advancedAudioViewRoot == null) return;

        isAdvancedAudioOpen = true;
        if (audioPage != null) audioPage.SetActive(false);
        advancedAudioViewRoot.SetActive(true);
        advancedAudioViewRoot.transform.SetAsLastSibling();
        RefreshAdvancedAudioSliders();
    }

    public void HideAdvancedAudioView(bool playClick = true)
    {
        if (playClick && isAdvancedAudioOpen && SFXManager.Instance != null)
            SFXManager.Instance.PlayUiClick();

        if (isAdvancedAudioOpen && SFXManager.Instance != null)
            SFXManager.Instance.SaveAllChannelPrefs();

        isAdvancedAudioOpen = false;
        if (advancedAudioViewRoot != null)
            advancedAudioViewRoot.SetActive(false);

        if (audioPage != null && currentTab == SettingsTab.Audio)
            audioPage.SetActive(true);
    }

    private void EnsureAdvancedAudioViewBuilt()
    {
        if (advancedAudioViewRoot != null || audioPage == null || audioPage.transform.parent == null) return;

        Transform bodyInset = audioPage.transform.parent;
        int uiLayer = bodyInset.gameObject.layer;

        TMP_FontAsset titleFont = ResolveSettingsFont();
        Material outlineMat = ResolveSettingsOutlineMaterial();
        TMP_FontAsset bodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (bodyFont == null) bodyFont = titleFont;

        Image btnTemplate = masterMuteButton != null ? masterMuteButton.targetGraphic as Image : null;

        advancedAudioViewRoot = new GameObject("AdvancedAudioMixerPage", typeof(RectTransform));
        advancedAudioViewRoot.transform.SetParent(bodyInset, false);
        advancedAudioViewRoot.layer = uiLayer;

        RectTransform rootRt = advancedAudioViewRoot.GetComponent<RectTransform>();
        RectTransform audioRt = audioPage.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.offsetMin = audioRt != null ? new Vector2(40f, 26f) : new Vector2(40f, 26f);
        rootRt.offsetMax = audioRt != null ? new Vector2(-40f, -26f) : new Vector2(-40f, -26f);
        rootRt.localScale = Vector3.one;

        // 1. Header Bar (Title left | RESET DEFAULTS + << BACK right)
        GameObject hdr = new GameObject("MixerHeader", typeof(RectTransform));
        hdr.transform.SetParent(advancedAudioViewRoot.transform, false);
        hdr.layer = uiLayer;
        RectTransform hdrRt = hdr.GetComponent<RectTransform>();
        hdrRt.anchorMin = new Vector2(0f, 1f);
        hdrRt.anchorMax = new Vector2(1f, 1f);
        hdrRt.pivot = new Vector2(0.5f, 1f);
        hdrRt.offsetMin = new Vector2(4f, -62f);
        hdrRt.offsetMax = new Vector2(-4f, 0f);

        TMP_Text title = CreateAdvText(hdr.transform, "Title", "DETAILED AUDIO MIXER  (38 CHANNELS)", 34f,
            new Color(1.00f, 0.90f, 0.45f, 1f), TextAlignmentOptions.MidlineLeft, titleFont, outlineMat);
        title.enableAutoSizing = true;
        title.fontSizeMin = 24f;
        title.fontSizeMax = 34f;
        RectTransform tRt = title.rectTransform;
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = new Vector2(0.60f, 1f);
        tRt.offsetMin = new Vector2(8f, 2f);
        tRt.offsetMax = new Vector2(-8f, -2f);

        // Reset Defaults Button
        Button resetBtn = CreateAdvButton(hdr.transform, "ResetAudioDefaultsBtn", "RESET DEFAULTS",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-224f, 0f), new Vector2(236f, 52f),
            btnTemplate, new Color(0.84f, 0.56f, 0.56f, 1f), new Color(0.46f, 0.22f, 0.24f, 1f), titleFont, outlineMat, 22f);
        resetBtn.onClick.AddListener(() =>
        {
            SFXManager sfx = SFXManager.EnsureInstance();
            if (sfx != null)
            {
                sfx.ResetAllChannelsToDefaults();
                sfx.PlayUiClick();
            }
            RefreshAdvancedAudioSliders();
        });

        // Back Button
        Button backBtn = CreateAdvButton(hdr.transform, "BackToBasicAudioBtn", "BACK",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0f, 0f), new Vector2(204f, 52f),
            btnTemplate, new Color(0.76f, 0.86f, 0.96f, 1f), new Color(0.24f, 0.30f, 0.40f, 1f), titleFont, outlineMat, 24f);
        backBtn.onClick.AddListener(() => HideAdvancedAudioView(playClick: true));

        // 2. Scrollable 2-Column Container
        GameObject scrollBox = new GameObject("MixerScrollBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
        scrollBox.transform.SetParent(advancedAudioViewRoot.transform, false);
        scrollBox.layer = uiLayer;
        RectTransform sbRt = scrollBox.GetComponent<RectTransform>();
        sbRt.anchorMin = Vector2.zero;
        sbRt.anchorMax = Vector2.one;
        sbRt.offsetMin = new Vector2(0f, 0f);
        sbRt.offsetMax = new Vector2(0f, -72f);

        Image sbBg = scrollBox.GetComponent<Image>();
        sbBg.color = new Color(0.07f, 0.09f, 0.13f, 0.78f);
        sbBg.raycastTarget = true;

        ScrollRect sr = scrollBox.GetComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 36f;

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(scrollBox.transform, false);
        viewport.layer = uiLayer;
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        StretchRect(vpRt, 4f, 4f);
        Image vpImg = viewport.GetComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        vpImg.raycastTarget = true;
        sr.viewport = vpRt;

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        content.layer = uiLayer;
        RectTransform cntRt = content.GetComponent<RectTransform>();
        cntRt.anchorMin = new Vector2(0f, 1f);
        cntRt.anchorMax = new Vector2(1f, 1f);
        cntRt.pivot = new Vector2(0.5f, 1f);
        cntRt.anchoredPosition = Vector2.zero;
        cntRt.sizeDelta = Vector2.zero;

        GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.cellSize = new Vector2(796f, 64f);
        grid.spacing = new Vector2(16f, 10f);
        grid.padding = new RectOffset(12, 12, 10, 12);
        grid.childAlignment = TextAnchor.UpperCenter;

        ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = cntRt;

        // 3. Populate all 38 channels in 2 columns (5 Category Multipliers + 33 Individual SFX)
        advancedMixerRows.Clear();
        SfxMixerChannel[] channels = SFXManager.GetAllMixerChannels();
        for (int i = 0; i < channels.Length; i++)
        {
            AdvancedMixerRow row = CreateAdvancedMixerCell(content.transform, channels[i], bodyFont, titleFont, outlineMat, btnTemplate);
            advancedMixerRows.Add(row);
        }

        advancedAudioViewRoot.SetActive(false);
    }

    private AdvancedMixerRow CreateAdvancedMixerCell(
        Transform parent, SfxMixerChannel ch, TMP_FontAsset bodyFont, TMP_FontAsset titleFont, Material outlineMat, Image btnTemplate)
    {
        int uiLayer = parent.gameObject.layer;
        GameObject cell = new GameObject("Ch_" + ch.key, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        cell.transform.SetParent(parent, false);
        cell.layer = uiLayer;

        Image cellBg = cell.GetComponent<Image>();
        cellBg.color = ch.isCategory
            ? new Color(0.15f, 0.19f, 0.27f, 0.96f)
            : new Color(0.12f, 0.145f, 0.20f, 0.94f);
        cellBg.raycastTarget = false;

        Outline cellOut = cell.GetComponent<Outline>();
        cellOut.effectColor = ch.isCategory
            ? new Color(0.86f, 0.70f, 0.30f, 0.75f)
            : new Color(0.32f, 0.38f, 0.48f, 0.65f);
        cellOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Name (left 254px)
        Color labelCol = ch.isCategory ? new Color(1.00f, 0.88f, 0.46f, 1f) : new Color(0.95f, 0.96f, 0.98f, 1f);
        TMP_Text nameTxt = CreateAdvText(cell.transform, "Name", ch.label, 19f, labelCol, TextAlignmentOptions.MidlineLeft, bodyFont, null);
        nameTxt.fontStyle = FontStyles.Bold;
        nameTxt.enableAutoSizing = true;
        nameTxt.fontSizeMin = 13f;
        nameTxt.fontSizeMax = 19f;
        nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform nRt = nameTxt.rectTransform;
        nRt.anchorMin = new Vector2(0f, 0f);
        nRt.anchorMax = new Vector2(0f, 1f);
        nRt.pivot = new Vector2(0f, 0.5f);
        nRt.offsetMin = new Vector2(14f, 4f);
        nRt.offsetMax = new Vector2(266f, -4f);

        // Sleek Fitted Slider (middle 314px)
        Slider sl = BuildCompactMixerSlider(cell.transform, 274f, 314f);

        // Live Percentage (74px)
        TMP_Text valTxt = CreateAdvText(cell.transform, "Val", "100%", 20f,
            new Color(1.00f, 0.90f, 0.46f, 1f), TextAlignmentOptions.MidlineRight, bodyFont, null);
        valTxt.fontStyle = FontStyles.Bold;
        valTxt.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform vRt = valTxt.rectTransform;
        vRt.anchorMin = new Vector2(0f, 0f);
        vRt.anchorMax = new Vector2(0f, 1f);
        vRt.pivot = new Vector2(0f, 0.5f);
        vRt.offsetMin = new Vector2(594f, 4f);
        vRt.offsetMax = new Vector2(668f, -4f);

        // TEST Button (right 106px)
        Button testBtn = CreateAdvButton(cell.transform, "TestBtn", "TEST",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-12f, 0f), new Vector2(104f, 42f),
            btnTemplate, new Color(0.58f, 0.88f, 0.66f, 1f), new Color(0.22f, 0.46f, 0.30f, 1f), titleFont, outlineMat, 20f);

        SfxMixerChannel captured = ch;
        sl.onValueChanged.AddListener(v =>
        {
            SFXManager sfx = SFXManager.EnsureInstance();
            if (sfx != null) sfx.SetChannelVolume(captured, v, saveImmediately: false);
            valTxt.text = $"{Mathf.RoundToInt(v * 100f)}%";
        });

        testBtn.onClick.AddListener(() =>
        {
            SFXManager sfx = SFXManager.EnsureInstance();
            if (sfx != null) captured.preview?.Invoke(sfx);
        });

        return new AdvancedMixerRow { channel = ch, slider = sl, valueText = valTxt };
    }

    private void RefreshAdvancedAudioSliders()
    {
        SFXManager sfx = SFXManager.EnsureInstance();
        if (sfx == null) return;

        for (int i = 0; i < advancedMixerRows.Count; i++)
        {
            AdvancedMixerRow row = advancedMixerRows[i];
            if (row == null || row.channel == null) continue;
            float val = row.channel.getValue != null ? row.channel.getValue(sfx) : row.channel.defaultValue;
            if (row.slider != null) row.slider.SetValueWithoutNotify(val);
            if (row.valueText != null) row.valueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
        }
    }

    private static Slider BuildCompactMixerSlider(Transform parent, float leftX, float width)
    {
        int uiLayer = parent.gameObject.layer;
        GameObject slGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        slGo.transform.SetParent(parent, false);
        slGo.layer = uiLayer;

        RectTransform sRt = slGo.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 0.5f);
        sRt.anchorMax = new Vector2(0f, 0.5f);
        sRt.pivot = new Vector2(0f, 0.5f);
        sRt.anchoredPosition = new Vector2(leftX, 0f);
        sRt.sizeDelta = new Vector2(width, 32f);

        // Track Background
        GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bg.transform.SetParent(slGo.transform, false);
        bg.layer = uiLayer;
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.30f);
        bgRt.anchorMax = new Vector2(1f, 0.70f);
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        Image bgImg = bg.GetComponent<Image>();
        bgImg.color = new Color(0.06f, 0.08f, 0.12f, 1f);

        // Fill Area + Gold Fill (same height as track!)
        GameObject fa = new GameObject("Fill Area", typeof(RectTransform));
        fa.transform.SetParent(slGo.transform, false);
        fa.layer = uiLayer;
        RectTransform faRt = fa.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.30f);
        faRt.anchorMax = new Vector2(1f, 0.70f);
        faRt.offsetMin = Vector2.zero;
        faRt.offsetMax = Vector2.zero;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fill.transform.SetParent(fa.transform, false);
        fill.layer = uiLayer;
        RectTransform fRt = fill.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero;
        fRt.offsetMax = Vector2.zero;
        Image fImg = fill.GetComponent<Image>();
        fImg.color = new Color(0.86f, 0.68f, 0.24f, 1f);

        // Handle Slide Area + Sleek Handle
        GameObject ha = new GameObject("Handle Slide Area", typeof(RectTransform));
        ha.transform.SetParent(slGo.transform, false);
        ha.layer = uiLayer;
        RectTransform haRt = ha.GetComponent<RectTransform>();
        haRt.anchorMin = new Vector2(0f, 0.12f);
        haRt.anchorMax = new Vector2(1f, 0.88f);
        haRt.offsetMin = new Vector2(8f, 0f);
        haRt.offsetMax = new Vector2(-8f, 0f);

        GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handle.transform.SetParent(ha.transform, false);
        handle.layer = uiLayer;
        RectTransform hRt = handle.GetComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(14f, 0f);
        Image hImg = handle.GetComponent<Image>();
        hImg.color = new Color(0.98f, 0.94f, 0.82f, 1f);

        Slider sl = slGo.GetComponent<Slider>();
        sl.direction = Slider.Direction.LeftToRight;
        sl.minValue = 0f;
        sl.maxValue = 1.5f;
        sl.fillRect = fRt;
        sl.handleRect = hRt;
        sl.targetGraphic = hImg;
        return sl;
    }

    private TMP_FontAsset ResolveSettingsFont()
    {
        if (masterValueText != null && masterValueText.font != null) return masterValueText.font;
        return Resources.Load<TMP_FontAsset>("Fonts & Materials/Bangers SDF");
    }

    private Material ResolveSettingsOutlineMaterial()
    {
        if (masterValueText != null && masterValueText.fontSharedMaterial != null) return masterValueText.fontSharedMaterial;
        return Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");
    }

    private static void ApplyStyledButtonSprite(Image dst, Image srcTemplate, Color spriteTint, Color fallbackColor)
    {
        if (dst == null) return;
        if (srcTemplate != null && srcTemplate.sprite != null)
        {
            dst.sprite = srcTemplate.sprite;
            dst.type = srcTemplate.sprite.border != Vector4.zero ? Image.Type.Sliced : srcTemplate.type;
            dst.pixelsPerUnitMultiplier = srcTemplate.pixelsPerUnitMultiplier > 0.01f ? srcTemplate.pixelsPerUnitMultiplier : 3.6f;
            dst.color = spriteTint;
        }
        else
        {
            dst.color = fallbackColor;
        }
    }

    private static Button CreateAdvButton(
        Transform parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
        Image btnTemplate, Color spriteTint, Color fallbackColor,
        TMP_FontAsset font, Material outlineMat, float fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        ApplyStyledButtonSprite(img, btnTemplate, spriteTint, fallbackColor);

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;

        TMP_Text lbl = CreateAdvText(go.transform, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center, font, outlineMat);
        lbl.enableAutoSizing = true;
        lbl.fontSizeMin = 14f;
        lbl.fontSizeMax = fontSize;
        StretchRect(lbl.rectTransform, 10f, 4f);
        return btn;
    }

    private static TMP_Text CreateAdvText(
        Transform parent, string name, string text, float size, Color col,
        TextAlignmentOptions align, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        go.GetComponent<RectTransform>().localScale = Vector3.one;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = col;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        if (outlineMat != null && font != null &&
            outlineMat.HasProperty("_MainTex") &&
            outlineMat.GetTexture("_MainTex") == font.atlasTexture)
        {
            tmp.fontSharedMaterial = outlineMat;
        }
        return tmp;
    }

    private static void StretchRect(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
        rt.localScale = Vector3.one;
    }
}