using UnityEngine;
using TMPro;
using System.Collections;

public class InventoryManager : MonoBehaviour
{
    public InventorySlot[] inventorySlots;
    public UseItem useItem;
    public int gold;
    public TMP_Text goldText;
    public GameObject lootPrefab;
    public Transform item;

    private void Start()
    {
        foreach (var slot in inventorySlots)
        {
            slot.UpdateUI();
        }
        if (goldText != null)
            goldText.text = gold.ToString();
    }

    private void OnEnable()
    {
        Loot.OnItemLooted += AddItem;
    }

    private void OnDisable()
    {
        Loot.OnItemLooted -= AddItem;
    }

    public void AddItem(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        if (itemSO == null || quantity <= 0) return;

        if (itemSO.isGold)
        {
            gold += quantity;
            if (goldText != null) goldText.text = gold.ToString();
            return;
        }

        // 1. Stack onto existing matching slots first
        foreach (var slot in inventorySlots)
        {
            if (slot.itemSO == itemSO && slot.quantity > 0 && slot.quantity < itemSO.stackLimit)
            {
                int spaceLeft = itemSO.stackLimit - slot.quantity;
                int quantityToAdd = Mathf.Min(spaceLeft, quantity);
                slot.quantity += quantityToAdd;
                quantity -= quantityToAdd;

                slot.UpdateUI();

                if (quantity <= 0)
                    return;
            }
        }

        // 2. Place into truly empty slots (skips slots currently finishing a consume cooldown)
        foreach (var slot in inventorySlots)
        {
            if (slot.IsEmptyAndAvailable)
            {
                int quantityToAdd = Mathf.Min(itemSO.stackLimit, quantity);
                slot.itemSO = itemSO;
                slot.quantity = quantityToAdd;
                quantity -= quantityToAdd;

                slot.UpdateUI();

                if (quantity <= 0)
                    return;
            }
        }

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
            useItem.ApplyItemEffect(usedItem);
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
        }
        else
        {
            Debug.Log($"{usedItem.itemName} is not a usable item!");
        }
    }

    public bool HasItem(ItemSO itemSO)
    {
        foreach (var slots in inventorySlots)
        {
            if (slots.itemSO == itemSO && slots.quantity > 0)
            {
                return true;
            }
        }
        return false;
    }

    public void RemoveItem(ItemSO itemSO, int quantity)
    {
        for (int i = 0; i < inventorySlots.Length; i++)
        {
            var slot = inventorySlots[i];
            if (slot.itemSO != itemSO)
                continue;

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
    }

    public int GetItemQuantity(ItemSO itemSO)
    {
        int total = 0;
        foreach (var slots in inventorySlots)
        {
            if (slots.itemSO == itemSO)
            {
                total += slots.quantity;
            }
        }
        return total;
    }
}
