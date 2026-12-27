using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TopRightHudController : MonoBehaviour
{
    private const string VolumePrefKey = "Dungeon_MasterVolume";

    [Header("Top-Right Strip Buttons")]
    public Button bagButton;
    public Button skillsButton;
    public Button statsButton;
    public Button settingsButton;

    [Header("Skills Unspent Points Badge")]
    public GameObject skillPointsBadge;
    public TMP_Text skillPointsBadgeText;
    public SkillTreeManager skillTreeManager;

    [Header("Settings / Pause Panel")]
    public Slider masterVolumeSlider;
    public TMP_Text volumeValueText;
    public Button resumeButton;
    public Button settingsCloseButton;

    private int lastKnownPoints = -1;

    private void Awake()
    {
        if (skillTreeManager == null)
            skillTreeManager = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);

        float savedVol = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
        AudioListener.volume = savedVol;

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.SetValueWithoutNotify(savedVol);
            masterVolumeSlider.onValueChanged.RemoveAllListeners();
            masterVolumeSlider.onValueChanged.AddListener(HandleVolumeChanged);
        }
        UpdateVolumeLabel(savedVol);

        if (bagButton != null)
        {
            bagButton.onClick.RemoveAllListeners();
            bagButton.onClick.AddListener(() => UIManager.Instance?.ToggleBagMenu());
        }
        if (skillsButton != null)
        {
            skillsButton.onClick.RemoveAllListeners();
            skillsButton.onClick.AddListener(() => UIManager.Instance?.OpenSkillMenu());
        }
        if (statsButton != null)
        {
            statsButton.onClick.RemoveAllListeners();
            statsButton.onClick.AddListener(() => UIManager.Instance?.OpenStatsMenu());
        }
        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(() => UIManager.Instance?.ToggleSettingsMenu());
        }
        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveAllListeners();
            resumeButton.onClick.AddListener(() => UIManager.Instance?.CloseAllMenus());
        }
        if (settingsCloseButton != null)
        {
            settingsCloseButton.onClick.RemoveAllListeners();
            settingsCloseButton.onClick.AddListener(() => UIManager.Instance?.CloseAllMenus());
        }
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
    }

    private void HandleVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumePrefKey, value);
        PlayerPrefs.Save();
        UpdateVolumeLabel(value);
    }

    private void UpdateVolumeLabel(float value)
    {
        if (volumeValueText != null)
            volumeValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }
}