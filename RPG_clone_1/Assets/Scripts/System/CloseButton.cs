using UnityEngine;
using UnityEngine.UI;

public class CloseButton : MonoBehaviour
{
    public CanvasGroup infoCanvas;
    public Button closeButton;
    [SerializeField] private ShopManager shopManager;
    public bool isShopOpen;

    void Start()
    {
        closeButton.onClick.AddListener(OnImageClicked);
    }

    void OnImageClicked()
    {
        infoCanvas.alpha = 0;
        infoCanvas.blocksRaycasts = false;
        infoCanvas.interactable = false;
        Extra();
    }

    private void Extra()
    {
        if (shopManager != null)
        {
            isShopOpen = false;
            shopManager.isShopOpen = false;
            shopManager.ToggleShop(isShopOpen);
            PauseManager.ReleasePause();
        }
    }
}