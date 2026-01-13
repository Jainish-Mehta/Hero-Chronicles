using UnityEngine;
using System;
using System.Collections.Generic;

public class Loot : MonoBehaviour
{
    public ItemSO itemSO;
    public SpriteRenderer sr;
    public Animator animator;
    public Vector3 lootPosition;

    public bool canBeLooted = true;
    public int quantity;

    public static event Action<ItemSO, int, Vector3> OnItemLooted;

    void Awake()
    {
        lootPosition = transform.position;
        if (itemSO != null)
        {
            UpdateAppearance();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (itemSO == null) return;
        this.name = itemSO.itemName;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && sr != null)
            {
                sr.sprite = itemSO.icon;
            }
        };
    }
#endif

    public void Initialize(ItemSO itemSO, int quantity)
    {
        transform.position = lootPosition;
        this.itemSO = itemSO;
        this.quantity = quantity;
        canBeLooted = false;
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (itemSO != null && sr != null)
        {
            sr.sprite = itemSO.icon;
            this.name = itemSO.itemName;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && canBeLooted)
        {
            animator.Play("LootPickUp");
            OnItemLooted?.Invoke(itemSO, quantity, lootPosition);
            Destroy(gameObject, 1f);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            canBeLooted = true;
        }
    }
}
