using UnityEngine;
using System;
using System.Collections;

public class Loot : MonoBehaviour
{
    public ItemSO itemSO;
    public SpriteRenderer sr;
    public Animator animator;
    public Vector3 lootPosition;

    public bool canBeLooted = true;
    public int quantity;

    private bool isPickedUp;
    private Coroutine dropSpawnRoutine;
    private bool animatorWasEnabledBeforeSpawn;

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
        StopDropSpawnAnimation(restoreRestingSprite: false);

        transform.position = lootPosition;
        this.itemSO = itemSO;
        this.quantity = quantity;
        canBeLooted = lootNow;
        isPickedUp = false;
        ApplyMapHiddenLayer();
        UpdateAppearance();

        // Play custom 128x128 sprite-sheet spawn animation for items that define dropSpawnFrames (Gold, Steak, Wood).
        // All other items leave dropSpawnFrames empty and seamlessly keep using the default drop animation!
        if (this.itemSO != null && this.itemSO.HasDropSpawnAnimation && sr != null && gameObject.activeInHierarchy)
        {
            dropSpawnRoutine = StartCoroutine(PlayDropSpawnAnimationRoutine());
        }
    }

    private IEnumerator PlayDropSpawnAnimationRoutine()
    {
        Sprite[] frames = itemSO.dropSpawnFrames;
        if (frames == null || frames.Length == 0 || sr == null)
        {
            dropSpawnRoutine = null;
            yield break;
        }

        // Pause generic Animator during the custom frame sequence so it never fights sr.sprite
        animatorWasEnabledBeforeSpawn = animator != null && animator.enabled;
        if (animatorWasEnabledBeforeSpawn) animator.enabled = false;

        transform.localScale = new Vector3(0.84f, 0.84f, 1f);
        float frameDelay = 1f / Mathf.Clamp(itemSO.dropSpawnFps, 4f, 30f);

        for (int i = 0; i < frames.Length; i++)
        {
            if (isPickedUp) break;
            if (frames[i] != null) sr.sprite = frames[i];
            yield return new WaitForSeconds(frameDelay);
        }

        dropSpawnRoutine = null;
        if (!isPickedUp)
        {
            if (sr != null && itemSO != null && itemSO.icon != null)
                sr.sprite = itemSO.icon;
            if (animator != null && animatorWasEnabledBeforeSpawn)
                animator.enabled = true;
        }
    }

    private void StopDropSpawnAnimation(bool restoreRestingSprite)
    {
        if (dropSpawnRoutine != null)
        {
            StopCoroutine(dropSpawnRoutine);
            dropSpawnRoutine = null;
            if (animator != null && animatorWasEnabledBeforeSpawn)
                animator.enabled = true;
        }
        if (restoreRestingSprite && sr != null && itemSO != null && itemSO.icon != null)
        {
            sr.sprite = itemSO.icon;
        }
    }

    private void UpdateAppearance()
    {
        if (itemSO != null && sr != null)
        {
            sr.sprite = itemSO.icon;
            this.name = itemSO.itemName;

            // Keep native 1:1 scale for 128x128 padded Tiny Swords drop-animation items (Gold, Steak, Wood);
            // clamp high-res edge-to-edge UI icons (Sheet_Consumables, Gear, Weapons, Crown) to 0.72u.
            if (itemSO.HasDropSpawnAnimation)
            {
                transform.localScale = new Vector3(0.84f, 0.84f, 1f);
            }
            else if (sr.sprite != null)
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
            StopDropSpawnAnimation(restoreRestingSprite: true);
            if (SFXManager.Instance != null)
            {
                if (itemSO != null && itemSO.isGold) SFXManager.Instance.PlayCoinTransactionAt(transform.position);
                else SFXManager.Instance.PlayItemPickupAt(transform.position);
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