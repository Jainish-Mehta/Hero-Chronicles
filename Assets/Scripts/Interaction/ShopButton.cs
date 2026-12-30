using UnityEngine;
using UnityEngine.UI;

public class ShopButton : MonoBehaviour
{
    public CanvasGroup shopCanvas;
    public Button shopButton;
    public ShopManager shopManager;

    private void Start()
    {
        if (shopButton != null)
            shopButton.onClick.AddListener(OpenShop);
    }

    private void OpenShop()
    {
        if (shopManager == null || shopManager.isShopOpen) return;

        PauseManager.RequestPause();
        shopManager.isShopOpen = true;
        shopManager.ToggleShop(true);

        if (shopCanvas != null)
        {
            shopCanvas.alpha = 1f;
            shopCanvas.interactable = true;
            shopCanvas.blocksRaycasts = true;
        }
    }
}
