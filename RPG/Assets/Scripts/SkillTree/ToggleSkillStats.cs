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
                Time.timeScale = 1;
                statsCanvas.alpha = 0;
                statsCanvas.blocksRaycasts = false;
                statsOpen = false;
            }
            else
            {
                Time.timeScale = 0;
                statsCanvas.alpha = 1;
                statsCanvas.blocksRaycasts = true;
                statsOpen = true;
            }

        }
    }
}
