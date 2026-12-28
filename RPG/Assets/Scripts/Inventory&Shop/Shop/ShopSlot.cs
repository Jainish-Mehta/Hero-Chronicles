using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class ShopSlot : MonoBehaviour
{
    public ItemSO itemSO;
    public TMP_Text itemNameText;
    public TMP_Text priceText;
    public Image itemImage;

    [SerializeField] private ShopManager shopManager;
    public int price;

    private InfoButton infoButton;

    private void Awake()
    {
        infoButton = GetComponentInChildren<InfoButton>(true);
        if (shopManager == null)
            shopManager = GetComponentInParent<ShopManager>();
    }

    public void SetShopManager(ShopManager manager)
    {
        shopManager = manager;
    }

    public void Initialize(ItemSO newItemSO, int price)
    {
        itemSO = newItemSO;
        if (itemImage != null && itemSO != null)
        {
            itemImage.sprite = itemSO.icon;
            itemImage.preserveAspect = true;
        }
        if (itemNameText != null && itemSO != null)
            itemNameText.text = itemSO.itemName;
        this.price = price;
        if (priceText != null)
            priceText.text = price.ToString();

        if (infoButton == null) infoButton = GetComponentInChildren<InfoButton>(true);
        if (infoButton != null) infoButton.itemSO = newItemSO;
    }

    public void ClearSlot()
    {
        itemSO = null;
        price = 0;

        if (infoButton == null) infoButton = GetComponentInChildren<InfoButton>(true);
        if (infoButton != null) infoButton.itemSO = null;
    }

    public void OnBuyButtonClicked()
    {
        if (shopManager == null)
            shopManager = GetComponentInParent<ShopManager>();
        if (shopManager != null && itemSO != null)
            shopManager.TryBuyItem(itemSO, price);
    }
}