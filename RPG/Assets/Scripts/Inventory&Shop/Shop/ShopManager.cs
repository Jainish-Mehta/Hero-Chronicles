using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum ShopMode
{
    BuyOnlyShop = 0,
    MaterialMerchant = 1
}

public class ShopManager : MonoBehaviour
{
    public static event Action<ShopManager, bool> OnShopStateChanged;

    [SerializeField] private ShopSlot[] shopSlots;
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private ScrollRect shopScrollRect;
    [SerializeField] private Transform slotContentParent;
    [SerializeField] private Button[] categoryTabButtons; // [0]=ITEMS, [1]=WEAPONS, [2]=GEAR

    public Transform player;
    public bool isShopOpen = false;
    public CanvasGroup canvasGroup;
    public ShopMode ActiveShopMode { get; private set; } = ShopMode.BuyOnlyShop;
    public bool CanSellHere => ActiveShopMode == ShopMode.MaterialMerchant;
    private RectTransform shopPanelRect;

    private readonly List<ShopSlot> runtimeSlots = new List<ShopSlot>();
    private bool slotsBootstrapped;

    private static readonly Color ActiveTabColor = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabColor = new Color(0.76f, 0.74f, 0.70f, 0.92f);

    private void Awake()
    {
        BootstrapSlots();
    }

    private void Start()
    {
        ToggleShop(isShopOpen);
    }

    private void BootstrapSlots()
    {
        if (slotsBootstrapped) return;
        slotsBootstrapped = true;

        runtimeSlots.Clear();
        if (shopSlots != null)
        {
            for (int i = 0; i < shopSlots.Length; i++)
            {
                if (shopSlots[i] != null)
                {
                    shopSlots[i].SetShopManager(this);
                    runtimeSlots.Add(shopSlots[i]);
                    if (slotContentParent == null)
                        slotContentParent = shopSlots[i].transform.parent;
                }
            }
        }
    }

    public void SetShopMode(ShopMode mode)
    {
        ActiveShopMode = mode;
        ApplyShopPanelAlignment();
    }

    private void ApplyShopPanelAlignment()
    {
        if (shopPanelRect == null)
        {
            Transform p = transform.Find("ShopPanel");
            if (p != null) shopPanelRect = p as RectTransform;
        }
        if (shopPanelRect != null)
        {
            shopPanelRect.anchoredPosition = CanSellHere
                ? new Vector2(244f, 0f)
                : Vector2.zero;
        }
    }

    public void ToggleShop(bool isShopOpen)
    {
        this.isShopOpen = isShopOpen;
        if (isShopOpen) ApplyShopPanelAlignment();
        OnShopStateChanged?.Invoke(this, isShopOpen);
    }

    public void SetActiveTabVisual(int tabIndex)
    {
        if (categoryTabButtons == null) return;
        for (int i = 0; i < categoryTabButtons.Length; i++)
        {
            Button btn = categoryTabButtons[i];
            if (btn == null) continue;
            bool active = i == tabIndex;
            if (btn.targetGraphic != null)
                btn.targetGraphic.color = active ? ActiveTabColor : InactiveTabColor;
            btn.transform.localScale = active ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
        }
    }

    public void PopulateShopItems(List<ShopItems> shopItems)
    {
        BootstrapSlots();
        int count = shopItems != null ? shopItems.Count : 0;

        // Dynamically expand slot cards inside ScrollRect Content if a tab has >8 items
        if (count > runtimeSlots.Count && runtimeSlots.Count > 0 && slotContentParent != null)
        {
            ShopSlot template = runtimeSlots[0];
            while (runtimeSlots.Count < count)
            {
                ShopSlot clone = Instantiate(template, slotContentParent);
                clone.name = $"ShopSlots ({runtimeSlots.Count})";
                clone.SetShopManager(this);
                runtimeSlots.Add(clone);
            }
        }

        for (int i = 0; i < runtimeSlots.Count; i++)
        {
            ShopSlot slot = runtimeSlots[i];
            if (slot == null) continue;

            if (i < count && shopItems[i] != null && shopItems[i].itemSO != null)
            {
                ShopItems shopItem = shopItems[i];
                slot.Initialize(shopItem.itemSO, shopItem.price);
                slot.gameObject.SetActive(true);
            }
            else
            {
                slot.ClearSlot();
                slot.gameObject.SetActive(false);
            }
        }

        if (shopScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            shopScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void TryBuyItem(ItemSO itemSO, int price)
    {
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null || itemSO == null) return;

        if (inventoryManager.gold < price)
        {
            GameToastUI.Show("NOT ENOUGH GOLD", $"Need {price} gold for {itemSO.itemName}.");
            return;
        }

        if (!inventoryManager.HasSpaceForItem(itemSO))
        {
            GameToastUI.Show("BAG TAB FULL", $"No space left in your {InventoryManager.ResolveCategory(itemSO)} tab.");
            return;
        }

        inventoryManager.AddGold(-price);
        inventoryManager.AddItem(itemSO, 1, player != null ? player.position : Vector3.zero);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
    }

    // Only Material Merchants buy gathered materials; regular shops are Buy-Only
    public void SellItem(ItemSO itemSO)
    {
        if (!CanSellHere || itemSO == null || itemSO.isQuestItem) return;
        if (InventoryManager.ResolveCategory(itemSO) != ItemCategory.Material) return;
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null) return;

        int value = itemSO.EffectiveSellPrice;
        if (value > 0)
            inventoryManager.AddGold(value);
    }
}

[System.Serializable]
public class ShopItems
{
    public ItemSO itemSO;
    public int price;
}