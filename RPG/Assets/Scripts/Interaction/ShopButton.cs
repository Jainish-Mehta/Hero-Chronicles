using UnityEngine;
using UnityEngine.UI;

public class ShopButton : MonoBehaviour
{
    public CanvasGroup shopCanvas;
    public Button shopButton;
    public ShopManager shopManager;


    void Start()
    {
        shopButton.onClick.AddListener(OpenShop);
    }

    private void OpenShop()
    {
        PauseManager.RequestPause();
        shopManager.ToggleShop(true);
        shopManager.isShopOpen = true;
        shopCanvas.alpha = 1;
        shopCanvas.interactable = true;
        shopCanvas.blocksRaycasts = true;
    }
}
