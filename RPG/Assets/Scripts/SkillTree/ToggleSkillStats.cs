using UnityEngine;
using UnityEngine.InputSystem;

public class ToggleSkillStats : MonoBehaviour
{
    public CanvasGroup statsCanvas;
    private bool statsOpen = false;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.TogglePanelByHotkey(statsCanvas);
                return;
            }

            if (statsOpen)
            {
                PauseManager.ReleasePause();
                SetCanvasVisible(false);
            }
            else
            {
                PauseManager.RequestPause();
                SetCanvasVisible(true);
            }
        }
    }

    private void SetCanvasVisible(bool visible)
    {
        if (statsCanvas != null)
        {
            statsCanvas.alpha = visible ? 1 : 0;
            statsCanvas.interactable = visible;
            statsCanvas.blocksRaycasts = visible;
        }
        statsOpen = visible;
    }
}