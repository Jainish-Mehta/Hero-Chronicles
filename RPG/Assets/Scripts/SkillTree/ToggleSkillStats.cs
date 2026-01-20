using UnityEngine;
using UnityEngine.InputSystem;

public class ToggleSkillStats : MonoBehaviour
{
    public  CanvasGroup statsCanvas;
    private bool statsOpen = false;
    void Update()
    {
        if(Keyboard.current.xKey.wasPressedThisFrame)
        {
            if(statsOpen)
            {
                PauseManager.ReleasePause();
                statsCanvas.alpha = 0;
                statsCanvas.blocksRaycasts = false;
                statsOpen = false;
            }
            else
            {
                PauseManager.RequestPause();
                statsCanvas.alpha = 1;
                statsCanvas.blocksRaycasts = true;
                statsOpen = true;
            }

        }
    }
}
