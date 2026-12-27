using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public static event Action OnInventoryChanged;
    public static event Action<int> OnGoldChanged;

    public InventorySlot[] inventorySlots;
    public UseItem useItem;
    public int gold;
    public TMP_Text goldText;
    public GameObject lootPrefab;
    public Transform item;

    private void Start()
    {
        if (inventorySlots != null)
        {
            foreach (var slot in inventorySlots)
            {
                if (slot != null) slot.UpdateUI();
            }
        }
        RefreshGoldUI();
        NotifyInventoryChanged();
    }

    private void OnEnable()
    {
        Loot.OnItemLooted += AddItem;
    }

    private void OnDisable()
    {
        Loot.OnItemLooted -= AddItem;
    }

    public void NotifyInventoryChanged()
    {
        OnInventoryChanged?.Invoke();
    }

    public void RefreshGoldUI()
    {
        if (goldText != null)
            goldText.text = gold.ToString();
        OnGoldChanged?.Invoke(gold);
    }

    public void AddGold(int delta)
    {
        gold = Mathf.Max(0, gold + delta);
        RefreshGoldUI();
    }

    public void AddItem(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        if (itemSO == null || quantity <= 0) return;

        if (itemSO.isGold)
        {
            AddGold(quantity);
            return;
        }

        bool changed = false;

        // 1. Stack onto existing matching slots first
        foreach (var slot in inventorySlots)
        {
            if (slot == null) continue;
            if (slot.itemSO == itemSO && slot.quantity > 0 && slot.quantity < itemSO.stackLimit)
            {
                int spaceLeft = itemSO.stackLimit - slot.quantity;
                int quantityToAdd = Mathf.Min(spaceLeft, quantity);
                slot.quantity += quantityToAdd;
                quantity -= quantityToAdd;
                changed = true;

                slot.UpdateUI();

                if (quantity <= 0)
                {
                    NotifyInventoryChanged();
                    return;
                }
            }
        }

        // 2. Place into truly empty slots (skips slots currently finishing a consume cooldown)
        foreach (var slot in inventorySlots)
        {
            if (slot == null) continue;
            if (slot.IsEmptyAndAvailable)
            {
                int quantityToAdd = Mathf.Min(itemSO.stackLimit, quantity);
                slot.itemSO = itemSO;
                slot.quantity = quantityToAdd;
                quantity -= quantityToAdd;
                changed = true;

                slot.UpdateUI();

                if (quantity <= 0)
                {
                    NotifyInventoryChanged();
                    return;
                }
            }
        }

        if (changed)
            NotifyInventoryChanged();

        if (quantity > 0)
        {
            StartCoroutine(DelayedDrop(itemSO, quantity, lootPosition));
        }
    }

    private IEnumerator DelayedDrop(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        yield return new WaitForSeconds(0.55f);
        DropLoot(itemSO, quantity, lootPosition);
    }

    public void DropItem(InventorySlot slot, Vector3 player)
    {
        if (slot != null && slot.itemSO != null && slot.quantity > 0)
        {
            DropLoot(slot.itemSO, 1, player);
            slot.quantity--;
            if (slot.quantity <= 0)
            {
                slot.itemSO = null;
                slot.quantity = 0;
            }
            slot.UpdateUI();
            NotifyInventoryChanged();
        }
    }

    private void DropLoot(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        string rootName = "Consumable Items";
        GameObject rootContainer = GameObject.Find(rootName);
        if (rootContainer == null) rootContainer = new GameObject(rootName);

        Transform specificFolder = rootContainer.transform.Find(itemSO.itemName);
        if (specificFolder == null)
        {
            GameObject newFolder = new GameObject(itemSO.itemName);
            newFolder.transform.SetParent(rootContainer.transform);
            specificFolder = newFolder.transform;
        }

        GameObject lootObj = Instantiate(lootPrefab, lootPosition, Quaternion.identity, specificFolder);
        lootObj.name = itemSO.itemName;

        SpriteRenderer lootSR = lootObj.GetComponent<SpriteRenderer>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (lootSR != null && player != null)
        {
            SpriteRenderer playerSR = player.GetComponent<SpriteRenderer>();
            if (playerSR != null)
            {
                lootSR.sortingOrder = playerSR.sortingOrder - 1;
            }
        }

        Loot lootScript = lootObj.GetComponent<Loot>();
        lootScript.Initialize(itemSO, quantity, false);
    }

    public void UseItem(InventorySlot slot)
    {
        if (slot == null || slot.itemSO == null || slot.quantity <= 0) return;

        ItemSO usedItem = slot.itemSO;
        if (usedItem.isUsable)
        {
            Debug.Log(usedItem + " Item used");
            if (useItem != null) useItem.ApplyItemEffect(usedItem);
            slot.quantity--;

            if (slot.quantity <= 0)
            {
                slot.itemSO = null;
                slot.quantity = 0;
            }

            if (usedItem.duration > 0f)
            {
                slot.StartBorderCountdown(usedItem.duration, usedItem.icon);
            }

            slot.UpdateUI();
            NotifyInventoryChanged();
        }
        else
        {
            Debug.Log($"{usedItem.itemName} is not a usable item!");
        }
    }

    public bool TryUseItemBySO(ItemSO itemSO, out float cooldownDuration)
    {
        cooldownDuration = 0f;
        if (itemSO == null || !itemSO.isUsable || itemSO.isGold) return false;

        InventorySlot slot = FindFirstAvailableSlotWithItem(itemSO);
        if (slot == null) return false;

        cooldownDuration = itemSO.duration;
        UseItem(slot);
        return true;
    }

    public InventorySlot FindFirstAvailableSlotWithItem(ItemSO itemSO)
    {
        if (itemSO == null || inventorySlots == null) return null;
        foreach (var slot in inventorySlots)
        {
            if (slot == null || slot.itemSO != itemSO || slot.quantity <= 0) continue;
            if (slot.blockUseWhileCoolingDown && slot.IsCoolingDown) continue;
            return slot;
        }
        return null;
    }

    public List<ItemSO> GetDistinctUsableItems()
    {
        var result = new List<ItemSO>();
        if (inventorySlots == null) return result;

        foreach (var slot in inventorySlots)
        {
            if (slot == null || slot.itemSO == null || slot.quantity <= 0) continue;
            if (!slot.itemSO.isUsable || slot.itemSO.isGold) continue;
            if (!result.Contains(slot.itemSO))
                result.Add(slot.itemSO);
        }
        return result;
    }

    public bool HasItem(ItemSO itemSO)
    {
        if (inventorySlots == null) return false;
        foreach (var slot in inventorySlots)
        {
            if (slot != null && slot.itemSO == itemSO && slot.quantity > 0)
                return true;
        }
        return false;
    }

    public void RemoveItem(ItemSO itemSO, int quantity)
    {
        if (inventorySlots == null || itemSO == null || quantity <= 0) return;

        bool changed = false;
        for (int i = 0; i < inventorySlots.Length && quantity > 0; i++)
        {
            var slot = inventorySlots[i];
            if (slot == null || slot.itemSO != itemSO)
                continue;

            changed = true;
            if (slot.quantity > quantity)
            {
                slot.quantity -= quantity;
                slot.UpdateUI();
                quantity = 0;
            }
            else
            {
                quantity -= slot.quantity;
                slot.itemSO = null;
                slot.quantity = 0;
                slot.UpdateUI();
            }
        }

        if (changed) NotifyInventoryChanged();
    }

    public int GetItemQuantity(ItemSO itemSO)
    {
        if (inventorySlots == null || itemSO == null) return 0;
        int total = 0;
        foreach (var slot in inventorySlots)
        {
            if (slot != null && slot.itemSO == itemSO)
                total += slot.quantity;
        }
        return total;
    }
}