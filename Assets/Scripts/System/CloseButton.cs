using UnityEngine;
using UnityEngine.UI;

public class CloseButton : MonoBehaviour
{
    public CanvasGroup infoCanvas;
    public Button closeButton;
    [SerializeField] private ShopManager shopManager;
    public bool isShopOpen;

    [Tooltip("ON only for the main ShopCloseButton. Keep OFF on InfoPanel's close button.")]
    public bool closesEntireShop = false;

    [Tooltip("Optional child popup (like InfoPanel) to hide automatically when closing the main Shop.")]
    public CanvasGroup secondaryPanelToClose;

    private void Start()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(OnImageClicked);
    }

    private void OnImageClicked()
    {
        HideGroup(infoCanvas);

        if (closesEntireShop)
        {
            HideGroup(secondaryPanelToClose);
            CloseShopState();
        }
    }

    private void CloseShopState()
    {
        if (shopManager != null && shopManager.isShopOpen)
        {
            isShopOpen = false;
            shopManager.isShopOpen = false;
            shopManager.ToggleShop(false);
            PauseManager.ReleasePause();
        }
    }

    private static void HideGroup(CanvasGroup group)
    {
        if (group == null) return;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }
}
