using UnityEngine;
using UnityEngine.UI;

public class DeleteItem : MonoBehaviour
{
    public Transform player;
    public Button imageButton;
    private InventoryManager inventoryManager;

    void Start()
    {
        inventoryManager = GetComponentInParent<InventoryManager>();
        imageButton.onClick.AddListener(OnImageClicked);
    }

    void OnImageClicked()
    {
        InventorySlot slot = GetComponentInParent<InventorySlot>();
        if (slot != null && inventoryManager != null)
        {
            inventoryManager.DropItem(slot,player.position);
            Debug.Log("Deleted item from slot: " + slot.name);
        }
        else
        {
            Debug.LogWarning("InventorySlot or InventoryManager not found.");
        }
    }
}