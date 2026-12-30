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
        ApplyMapHiddenLayer();
    }

    private void ApplyMapHiddenLayer()
    {
        int mapHidden = LayerMask.NameToLayer("MapHidden");
        if (mapHidden < 0) return;

        gameObject.layer = mapHidden;
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null)
                children[i].gameObject.layer = mapHidden;
        }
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
        ApplyMapHiddenLayer();
        UpdateAppearance();
    }

    private void UpdateAppearance()
    {
        if (itemSO != null && sr != null)
        {
            sr.sprite = itemSO.icon;
            this.name = itemSO.itemName;

            // Clamp world visual size so high-res item sheet icons never spawn giant on the ground
            if (sr.sprite != null)
            {
                Vector2 sz = sr.sprite.bounds.size;
                float maxDim = Mathf.Max(sz.x, sz.y);
                if (maxDim > 0.72f)
                {
                    float s = 0.72f / maxDim;
                    transform.localScale = new Vector3(s, s, 1f);
                }
            }

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            SpriteRenderer playerSR = playerObj != null ? playerObj.GetComponent<SpriteRenderer>() : null;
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
            if (SFXManager.Instance != null)
            {
                if (itemSO != null && itemSO.isGold) SFXManager.Instance.PlayCoinTransaction();
                else SFXManager.Instance.PlayItemPickup();
            }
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