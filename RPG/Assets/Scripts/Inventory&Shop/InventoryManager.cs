using UnityEngine;
using TMPro;
using System.Collections;

public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance;
    public InventorySlot[] inventorySlots;
    public UseItem useItem;
    public int gold;
    public TMP_Text goldText;
    public GameObject lootPrefab;
    public Transform item;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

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
                    Debug.Log($"Added {quantityToAdd} of {itemSO.itemName} to inventory.");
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
        Loot loot= Instantiate(lootPrefab, lootPosition, Quaternion.identity).GetComponent<Loot>();
        loot.Initialize(itemSO, quantity);
    }

    public void UseItem(InventorySlot slot)
    {
        if(slot.itemSO!=null && slot.quantity > 0)
        {
            useItem.ApplyItemEffect(slot.itemSO);

            slot.quantity--;
            if(slot.quantity <= 0)
            {
                slot.itemSO = null;
                slot.quantity = 0;
            }
            slot.UpdateUI();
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
