using UnityEngine;

public class OpenButtonScrpt : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;

    public void OnOpenButtonClicked()
    {
        canvasGroup.alpha = 1;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }
}
