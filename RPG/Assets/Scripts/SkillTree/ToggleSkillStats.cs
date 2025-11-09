using UnityEngine;

public class ToggleSkillStats : MonoBehaviour
{
    public  CanvasGroup statsCanvas;
    private bool statsOpen = false;
    void Update()
    {
        if(Input.GetButtonDown("ToggleSkillStats"))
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
