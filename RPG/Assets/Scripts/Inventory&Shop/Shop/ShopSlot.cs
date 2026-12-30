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
    private Image rarityBackingImage;
    private Image rarityAccentBar;

    private void Awake()
    {
        infoButton = GetComponentInChildren<InfoButton>(true);
        if (shopManager == null)
            shopManager = GetComponentInParent<ShopManager>();
        ConfigureNameTextFit();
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

        ConfigureNameTextFit();
        if (itemNameText != null && itemSO != null)
        {
            itemNameText.text = itemSO.itemName;
            itemNameText.color = Color.white;
        }

        ApplyRarityBacking(itemSO);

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
        ApplyRarityBacking(null);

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

    private void ConfigureNameTextFit()
    {
        if (itemNameText == null) return;
        itemNameText.enableAutoSizing = true;
        itemNameText.fontSizeMin = 11f;
        itemNameText.fontSizeMax = 18.5f;
        itemNameText.textWrappingMode = TextWrappingModes.NoWrap;
        itemNameText.overflowMode = TextOverflowModes.Truncate;
        itemNameText.margin = new Vector4(12f, 0f, 12f, 0f);
    }

    private void ApplyRarityBacking(ItemSO item)
    {
        EnsureRarityBacking();
        if (rarityBackingImage == null) return;

        if (item == null)
        {
            rarityBackingImage.enabled = false;
            if (rarityAccentBar != null) rarityAccentBar.enabled = false;
            return;
        }

        Color rc = item.GetRarityColor();
        rarityBackingImage.enabled = true;
        rarityBackingImage.color = new Color(rc.r * 0.44f, rc.g * 0.44f, rc.b * 0.44f, 0.78f);

        if (rarityAccentBar != null)
        {
            rarityAccentBar.enabled = true;
            rarityAccentBar.color = new Color(rc.r, rc.g, rc.b, 0.92f);
        }
    }

    private void EnsureRarityBacking()
    {
        if (rarityBackingImage != null) return;

        // Clean up any legacy smaller RarityBacking if present on itemImage's parent
        Transform existing = transform.Find("RarityBacking");
        if (existing == null && itemImage != null && itemImage.transform.parent != null)
            existing = itemImage.transform.parent.Find("RarityBacking");

        GameObject bgGo;
        if (existing != null)
        {
            bgGo = existing.gameObject;
            bgGo.transform.SetParent(transform, false);
            rarityBackingImage = bgGo.GetComponent<Image>();
            Transform bar = bgGo.transform.Find("RarityBar");
            if (bar != null) rarityAccentBar = bar.GetComponent<Image>();
        }
        else
        {
            bgGo = new GameObject("RarityBacking", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(transform, false);
            bgGo.layer = gameObject.layer;
            rarityBackingImage = bgGo.GetComponent<Image>();
            rarityBackingImage.raycastTarget = false;
        }

        // Sibling 0 sits directly on top of the root slot background and strictly BEHIND the wood frame children, icon, name & price!
        bgGo.transform.SetSiblingIndex(0);

        // Strictly inside ShopSlot's wooden frame & clear of all 4 iron corner brackets and top name banner
        RectTransform rt = bgGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.088f, 0.088f);
        rt.anchorMax = new Vector2(0.912f, 0.875f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        if (rarityAccentBar == null)
        {
            GameObject barGo = new GameObject("RarityBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            barGo.transform.SetParent(bgGo.transform, false);
            barGo.layer = bgGo.layer;
            RectTransform bRt = barGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 5f);
            rarityAccentBar = barGo.GetComponent<Image>();
            rarityAccentBar.raycastTarget = false;
        }
    }
}