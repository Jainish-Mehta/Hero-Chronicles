using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    public ItemSO itemData;
    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Setup(ItemSO data)
    {
        itemData = data;
        // Automatically set the sprite in the world to match the SO icon
        if (spriteRenderer != null && itemData != null)
        {
            spriteRenderer.sprite = itemData.icon;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            // Logic to add to Inventory
            // InventoryManager.Instance.AddItem(itemData);

            Debug.Log($"Picked up: {itemData.itemName}");
            Destroy(gameObject);
        }
    }
}