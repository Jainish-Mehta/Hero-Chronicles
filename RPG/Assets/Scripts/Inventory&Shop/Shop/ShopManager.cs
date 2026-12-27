using System;
using System.Collections.Generic;
using UnityEngine;

public class ShopManager : MonoBehaviour
{
    public static event Action<ShopManager, bool> OnShopStateChanged;

    [SerializeField] private ShopSlot[] shopSlots;
    [SerializeField] private InventoryManager inventoryManager;
    public Transform player;
    public bool isShopOpen = false;
    public CanvasGroup canvasGroup;

    private void Start()
    {
        ToggleShop(isShopOpen);
    }

    public void ToggleShop(bool isShopOpen)
    {
        this.isShopOpen = isShopOpen;
        OnShopStateChanged?.Invoke(this, isShopOpen);
    }

    public void PopulateShopItems(List<ShopItems> shopItems)
    {
        int count = shopItems != null ? shopItems.Count : 0;

        for (int i = 0; i < count && i < shopSlots.Length; i++)
        {
            ShopItems shopItem = shopItems[i];
            shopSlots[i].Initialize(shopItem.itemSO, shopItem.price);
            shopSlots[i].gameObject.SetActive(true);
        }

        for (int i = count; i < shopSlots.Length; i++)
        {
            shopSlots[i].ClearSlot();
            shopSlots[i].gameObject.SetActive(false);
        }
    }

    public void TryBuyItem(ItemSO itemSO, int price)
    {
        if (inventoryManager == null || itemSO == null) return;

        if (inventoryManager.gold >= price)
        {
            if (HasSpaceInInventory(itemSO))
            {
                inventoryManager.AddGold(-price);
                inventoryManager.AddItem(itemSO, 1, player != null ? player.position : Vector3.zero);
                Debug.Log("Purchased " + itemSO.itemName);
            }
            else
            {
                Debug.Log("Not enough space in inventory!");
            }
        }
        else
        {
            Debug.Log("Not enough gold!");
        }
    }

    private bool HasSpaceInInventory(ItemSO itemSO)
    {
        if (inventoryManager == null || inventoryManager.inventorySlots == null) return false;
        foreach (var slot in inventoryManager.inventorySlots)
        {
            if (slot == null) continue;
            if (slot.itemSO == null)
                return true;
            if (slot.itemSO == itemSO && slot.quantity < itemSO.stackLimit)
                return true;
        }
        return false;
    }

    public void SellItem(ItemSO itemSO)
    {
        if (itemSO == null || inventoryManager == null)
            return;

        foreach (var slot in shopSlots)
        {
            if (slot == null || !slot.gameObject.activeInHierarchy || slot.itemSO == null)
                continue;

            if (slot.itemSO == itemSO)
            {
                inventoryManager.AddGold(slot.price / 2);
                Debug.Log("Sold " + itemSO.itemName);
                return;
            }
        }
    }
}

[System.Serializable]
public class ShopItems
{
    public ItemSO itemSO;
    public int price;
}