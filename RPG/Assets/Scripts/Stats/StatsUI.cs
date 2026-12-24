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
        if (StatsManager.instance == null || statsSlots == null || statsSlots.Length < 1 || statsSlots[0] == null) return;
        statsSlots[0].GetComponentInChildren<TMP_Text>().text = "Damage: " + StatsManager.instance.damage.ToString();
    }

    public void UpdateSpeed()
    {
        if (StatsManager.instance == null || statsSlots == null || statsSlots.Length < 2 || statsSlots[1] == null) return;
        statsSlots[1].GetComponentInChildren<TMP_Text>().text = "Speed: " + StatsManager.instance.speed.ToString();
    }

    public void UpdateAllStats()
    {
        UpdateDamage();
        UpdateSpeed();
    }
}
