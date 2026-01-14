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
                    //Debug.Log($"Added {quantityToAdd} of {itemSO.itemName} to inventory.");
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
                Debug.Log($"Added {quantity} of {itemSO.itemName} to inventory.");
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
        // 1. Define the main container name
        string rootName = "Consumable Items";
        GameObject rootContainer = GameObject.Find(rootName);
        if (rootContainer == null) rootContainer = new GameObject(rootName);

        // 2. Find or Create the specific sub-folder for this item
        Transform specificFolder = rootContainer.transform.Find(itemSO.itemName);
        if (specificFolder == null)
        {
            GameObject newFolder = new GameObject(itemSO.itemName);
            newFolder.transform.SetParent(rootContainer.transform);
            specificFolder = newFolder.transform;
        }

        // 3. Instantiate the item
        GameObject lootObj = Instantiate(lootPrefab, lootPosition, Quaternion.identity, specificFolder);
        lootObj.name = itemSO.itemName;

        // --- NEW SORTING LOGIC ---
        // This ensures the item is always behind the player regardless of the floor
        SpriteRenderer lootSR = lootObj.GetComponent<SpriteRenderer>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (lootSR != null && player != null)
        {
            SpriteRenderer playerSR = player.GetComponent<SpriteRenderer>();
            if (playerSR != null)
            {
                // If Player is 10, Item is 9. If Player is 17 (Floor 1), Item is 16.
                lootSR.sortingOrder = playerSR.sortingOrder - 1;
            }
        }

        // 4. Initialize
        Loot lootScript = lootObj.GetComponent<Loot>();
        lootScript.Initialize(itemSO, quantity, false);
    }

    public void UseItem(InventorySlot slot)
    {
        if (slot.itemSO == null || slot.quantity <= 0) return;
        if (slot.itemSO.isUsable)
        {
            useItem.ApplyItemEffect(slot.itemSO);
            slot.quantity--;
            if (slot.quantity <= 0)
            {
                slot.itemSO = null;
                slot.quantity = 0;
            }

            slot.UpdateUI();
            //Debug.Log($"Used {slot.itemSO?.itemName ?? "Item"}");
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
}
