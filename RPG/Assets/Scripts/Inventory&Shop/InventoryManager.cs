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
            goldText.text = gold.ToString();
        }
    }

    private void OnEnable()
    {
        Loot.OnItemLooted += AddItem;
    }

    private void OnDisable()
    {
        Loot.OnItemLooted -= AddItem;
    }

    public void AddItem(ItemSO itemSO,int quantity, Vector3 lootPosition)
    {
        if (itemSO.isGold)
        {
            gold += quantity;
            goldText.text = gold.ToString();
            return;
        }

        foreach (var slot in inventorySlots)
        {
            if (slot.itemSO == itemSO && slot.quantity < itemSO.stackLimit)
            {
                int spaceLeft = itemSO.stackLimit - slot.quantity;
                int quantityToAdd = Mathf.Min(spaceLeft, quantity);
                slot.quantity += quantityToAdd;
                quantity -= quantityToAdd;

                slot.UpdateUI();

                if (quantity <= 0)
                {
                    //sDebug.Log($"Added {quantityToAdd} of {itemSO.itemName} to inventory.");
                    return;
                }
            }
        }

        foreach (var slot in inventorySlots)
        {
            if (slot.itemSO == null)
            {
                int quantityToAdd = Mathf.Min(itemSO.stackLimit, quantity);
                slot.itemSO = itemSO;
                slot.quantity = quantity;
                //Debug.Log($"Added {quantity} of {itemSO.itemName} to inventory.");
                slot.UpdateUI();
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

    public void DropItem(InventorySlot slot,Vector3 player)
    {
        if(slot.itemSO != null && slot.quantity > 0)
        {
            DropLoot(slot.itemSO, 1,player);
            slot.quantity--;
            if(slot.quantity <= 0)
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
        if (slot.itemSO == null || slot.quantity <= 0) return;
        if (slot.itemSO.isUsable)
        {
            Debug.Log(slot.itemSO + " Item used");
            useItem.ApplyItemEffect(slot.itemSO);
            slot.quantity--;
            if (slot.quantity <= 0)
            {
                float duration = slot.itemSO.duration;
                slot.itemSO = null;
                slot.quantity = 0;
                if (duration <= 0f)
                {
                    slot.UpdateUI();
                }
            }
            else
            {
                slot.UpdateUI();
            }
        }
        else
        {
            Debug.Log($"{slot.itemSO.itemName} is not a usable item!");
        }
    }

    public bool HasItem(ItemSO itemSO)
    {
        foreach (var slots in inventorySlots)
        {
            if(slots.itemSO == itemSO && slots.quantity > 0)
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
            if(slot.itemSO  != itemSO)
            {
                continue;
            }
            if(slot.quantity > quantity)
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
