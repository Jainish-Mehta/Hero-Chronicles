using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TopRightHudController : MonoBehaviour
{
    [Header("Top-Right Strip Buttons")]
    public Button handbookButton;
    public Button bagButton;
    public Button skillsButton;
    public Button statsButton;
    public Button settingsButton;

    [Header("Skills Unspent Points Badge")]
    public GameObject skillPointsBadge;
    public TMP_Text skillPointsBadgeText;
    public SkillTreeManager skillTreeManager;

    [Header("Legacy Fallback References (Managed by SettingsPanelUI)")]
    [HideInInspector] public Slider masterVolumeSlider;
    [HideInInspector] public TMP_Text volumeValueText;
    [HideInInspector] public Button resumeButton;
    [HideInInspector] public Button settingsCloseButton;

    private int lastKnownPoints = -1;

    private void Awake()
    {
        if (skillTreeManager == null)
            skillTreeManager = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);

        // Apply saved Master Volume immediately on startup
        float savedVol = PlayerPrefs.GetFloat(SettingsPanelUI.PrefMasterVolume, 1f);
        bool savedMute = PlayerPrefs.GetInt(SettingsPanelUI.PrefMasterMuted, 0) == 1;
        AudioListener.volume = savedMute ? 0f : savedVol;

        BindButton(handbookButton, () =>
        {
            if (UIManager.Instance != null) UIManager.Instance.ToggleHandbookMenu();
        });
        BindButton(bagButton, () =>
        {
            if (UIManager.Instance != null) UIManager.Instance.ToggleBagMenu();
        });
        BindButton(skillsButton, () =>
        {
            if (UIManager.Instance != null) UIManager.Instance.OpenSkillMenu();
        });
        BindButton(statsButton, () =>
        {
            if (UIManager.Instance != null) UIManager.Instance.OpenStatsMenu();
        });
        BindButton(settingsButton, () =>
        {
            if (UIManager.Instance != null) UIManager.Instance.ToggleSettingsMenu();
        });
    }

    private void LateUpdate()
    {
        RefreshSkillPointsBadge();
        HandleHotkeys();
    }

    private void RefreshSkillPointsBadge()
    {
        if (skillPointsBadge == null) return;
        if (skillTreeManager == null)
            skillTreeManager = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);

        int pts = skillTreeManager != null ? skillTreeManager.availablePoints : 0;
        if (pts == lastKnownPoints) return;
        lastKnownPoints = pts;

        skillPointsBadge.SetActive(pts > 0);
        if (skillPointsBadgeText != null)
            skillPointsBadgeText.text = pts > 9 ? "!" : pts.ToString();
    }

    private void HandleHotkeys()
    {
        if (Keyboard.current == null || UIManager.Instance == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (UIManager.Instance.IsAnyModalOpen)
                UIManager.Instance.CloseAllMenus();
            else
                UIManager.Instance.ToggleSettingsMenu();
            return;
        }

        if (Keyboard.current.bKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame)
            UIManager.Instance.ToggleBagMenu();
        else if (Keyboard.current.kKey.wasPressedThisFrame)
            UIManager.Instance.OpenSkillMenu();
        else if (Keyboard.current.cKey.wasPressedThisFrame)
            UIManager.Instance.OpenStatsMenu();
        else if (Keyboard.current.jKey.wasPressedThisFrame)
            UIManager.Instance.OpenQuestMenu();
        else if (Keyboard.current.mKey.wasPressedThisFrame)
            UIManager.Instance.ToggleWorldMap();
        else if (Keyboard.current.hKey.wasPressedThisFrame)
            UIManager.Instance.ToggleHandbookMenu();
    }

    private static void BindButton(Button btn, UnityEngine.Events.UnityAction action)
    {
        if (btn == null) return;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(action);
    }
}