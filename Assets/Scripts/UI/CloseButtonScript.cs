using UnityEngine;

public class CloseButtonScript : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;

    public void OnCloseButtonClicked()
    {
        canvasGroup.alpha = 0;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }
}
