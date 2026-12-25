using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;

public class StatsUI : MonoBehaviour
{
    public GameObject[] statsSlots;
    public CanvasGroup statsCanvas;

    private bool statsOpen = false;

    private void Start()
    {
        UpdateAllStats();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.TogglePanelByHotkey(statsCanvas);
                return;
            }

            if (statsOpen)
            {
                PauseManager.ReleasePause();
                UpdateAllStats();
                SetStatsVisible(false);
            }
            else
            {
                PauseManager.RequestPause();
                UpdateAllStats();
                SetStatsVisible(true);
            }
        }
    }

    private void SetStatsVisible(bool visible)
    {
        if (statsCanvas != null)
        {
            statsCanvas.alpha = visible ? 1 : 0;
            statsCanvas.interactable = visible;
            statsCanvas.blocksRaycasts = visible;
        }
        statsOpen = visible;
    }

    public void UpdateDamage()
    {
        SetSlotText(0, "Damage: " + StatsManager.instance.damage);
    }

    public void UpdateSpeed()
    {
        SetSlotText(1, "Speed: " + StatsManager.instance.speed.ToString("0.#"));
    }

    public void UpdateMaxHealth()
    {
        SetSlotText(2, "Max HP: " + StatsManager.instance.maxHealth);
    }

    public void UpdateWeaponRange()
    {
        SetSlotText(3, "Range: " + StatsManager.instance.weaponRange.ToString("0.##"));
    }

    public void UpdateAllStats()
    {
        if (StatsManager.instance == null) return;
        UpdateDamage();
        UpdateSpeed();
        UpdateMaxHealth();
        UpdateWeaponRange();
    }

    private void SetSlotText(int index, string text)
    {
        if (statsSlots == null || index < 0 || index >= statsSlots.Length || statsSlots[index] == null)
            return;

        TMP_Text label = statsSlots[index].GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }
}