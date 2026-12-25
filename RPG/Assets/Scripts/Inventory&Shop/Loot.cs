using UnityEngine;
using System;

public class Loot : MonoBehaviour
{
    public ItemSO itemSO;
    public SpriteRenderer sr;
    public Animator animator;
    public Vector3 lootPosition;

    public bool canBeLooted = true;
    public int quantity;

    private bool isPickedUp;

    public static event Action<ItemSO, int, Vector3> OnItemLooted;

    void Awake()
    {
        lootPosition = transform.position;
    }

    private void OnValidate()
    {
        if (itemSO == null) return;
        UpdateAppearance();
    }

    public void Initialize(ItemSO itemSO, int quantity, bool lootNow)
    {
        transform.position = lootPosition;
        this.itemSO = itemSO;
        this.quantity = quantity;
        canBeLooted = lootNow;
        isPickedUp = false;
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (itemSO != null && sr != null)
        {
            sr.sprite = itemSO.icon;
            this.name = itemSO.itemName;

            SpriteRenderer playerSR = GameObject.FindGameObjectWithTag("Player")?.GetComponent<SpriteRenderer>();
            if (playerSR != null)
            {
                sr.sortingOrder = playerSR.sortingOrder - 1;
            }
        }
    }

    void LateUpdate()
    {
        if (sr != null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                SpriteRenderer playerSR = player.GetComponent<SpriteRenderer>();
                if (playerSR != null)
                {
                    sr.sortingOrder = playerSR.sortingOrder - 1;
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isPickedUp) return;

        if (collision.CompareTag("Player") && canBeLooted)
        {
            isPickedUp = true;
            canBeLooted = false;
            if (animator != null) animator.Play("LootPickUp");
            OnItemLooted?.Invoke(itemSO, quantity, lootPosition);
            Destroy(gameObject, 1f);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!isPickedUp && collision.CompareTag("Player"))
        {
            canBeLooted = true;
        }
    }
}
