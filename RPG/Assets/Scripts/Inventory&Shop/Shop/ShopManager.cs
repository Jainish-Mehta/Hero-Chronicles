using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine.UI;
using System;
using UnityEngine.EventSystems;

public class ShopManager : MonoBehaviour
{
    public static event Action<ShopManager, bool> OnShopStateChanged;

    [SerializeField] public List<ShopItems> shopItems;
    [SerializeField] private ShopSlot[] shopSlots;
    [SerializeField] private InventoryManager inventoryManager;
    public Transform player;
    public bool isShopOpen=false;
    public CanvasGroup canvasGroup;

    private void Start()
    {
        PopulateShopItems();
        ToggleShop(isShopOpen);
    }

    private void Update()
    {
        if (Input.GetButtonDown("ToggleShop"))
        {
            isShopOpen = !isShopOpen;
            ToggleShop(isShopOpen);
            if (isShopOpen)
            {
                canvasGroup.alpha = 1;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
            else
            {
                canvasGroup.alpha = 0;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }
    }

    public void ToggleShop(bool isShopOpen)
    {
        OnShopStateChanged?.Invoke(this, isShopOpen);
    }

    public void PopulateShopItems()
    {
        for (int i = 0; i < shopItems.Count && i < shopSlots.Length; i++)
        {
            ShopItems shopItem = shopItems[i];
            shopSlots[i].Initialize(shopItem.itemSO, shopItem.price);
            shopSlots[i].gameObject.SetActive(true);
        }

        for (int i = shopItems.Count; i < shopSlots.Length; i++)
        {
            shopSlots[i].gameObject.SetActive(false);
        }
    }

    public void TryBuyItem(ItemSO itemSO, int price)
    {
        if (inventoryManager.gold >= price && itemSO != null)
        {
            if (HasSpaceInInventory(itemSO))
            {
                inventoryManager.gold -= price;
                inventoryManager.goldText.text = inventoryManager.gold.ToString();
                inventoryManager.AddItem(itemSO, 1,player.position);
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
        foreach (var slot in inventoryManager.inventorySlots)
        {
            if (slot.itemSO == null)
            {
                return true;
            }
            else if (slot.itemSO == itemSO && slot.quantity < itemSO.stackLimit)
            {
                return true;
            }
        }
        return false;
    }

    public void SellItem(ItemSO itemSO)
    {
        if(itemSO == null)
            return;
        foreach(var slot in shopSlots)
        { 
            if(slot.itemSO == itemSO)
            {
                inventoryManager.gold += slot.price/2;
                inventoryManager.goldText.text = inventoryManager.gold.ToString();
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