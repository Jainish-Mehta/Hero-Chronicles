using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlot : MonoBehaviour, IPointerClickHandler
{
    public ItemSO itemSO;
    public int quantity;
    public int enhanceLevel;
    [HideInInspector] public int tabSlotIndex = -1;

    public Image itemImage;
    public TMP_Text quantityText;

    public InventoryManager inventoryManager;
    private static ShopManager activeShop;

    [Header("Cooldown Border")]
    public Image borderImage;
    [Tooltip("Prevents re-consuming this slot while its cooldown border is still draining.")]
    public bool blockUseWhileCoolingDown = true;

    private Coroutine borderRoutine;
    private Sprite cooldownGhostSprite;
    private Image slotFrameImage;
    private Image rarityBackingImage;
    private bool isSelected;
    private float lastClickTime;

    public bool IsCoolingDown =>
        borderRoutine != null ||
        (inventoryManager != null && itemSO != null && inventoryManager.IsItemCoolingDown(itemSO));

    public bool IsEmptyAndAvailable => itemSO == null && borderRoutine == null;

    private void Awake()
    {
        slotFrameImage = GetComponent<Image>();
        ResolveManager();
    }

    private void Start()
    {
        ResolveManager();
    }

    private void ResolveManager()
    {
        if (inventoryManager == null)
            inventoryManager = GetComponentInParent<InventoryManager>();
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        ShopManager.OnShopStateChanged += HandleShopStateChanged;
        SyncCooldownVisualFromManager();
    }

    private void OnDisable()
    {
        ShopManager.OnShopStateChanged -= HandleShopStateChanged;

        if (borderRoutine != null)
        {
            StopCoroutine(borderRoutine);
            borderRoutine = null;
            cooldownGhostSprite = null;
            if (borderImage != null) borderImage.fillAmount = 0f;
            UpdateUI();
        }
    }

    private void HandleShopStateChanged(ShopManager shopManager, bool isActive)
    {
        activeShop = isActive ? shopManager : null;
    }

    public void SetSelectedVisual(bool selected)
    {
        isSelected = selected;
        if (slotFrameImage == null) slotFrameImage = GetComponent<Image>();
        if (slotFrameImage != null)
        {
            slotFrameImage.color = isSelected
                ? new Color(1.00f, 0.90f, 0.52f, 1f)
                : Color.white;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (quantity <= 0 || itemSO == null) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;

        ResolveManager();

        // 1. At Shop: no accidental click-to-sell; focus item row in Merchant panel
        if (activeShop != null)
        {
            if (!activeShop.CanSellHere)
            {
                GameToastUI.Show("BUY-ONLY SHOP", "This shop does not buy items. Visit a Merchant to sell.");
                return;
            }
            activeShop.FocusMerchantItem(itemSO);
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
            return;
        }

        // 2. Full-Map Bag with Inspector active: single click inspects, double-click equips or consumes
        if (BagInspectorUI.Instance != null && BagInspectorUI.Instance.IsInspectorActive)
        {
            bool isDoubleClick = (Time.unscaledTime - lastClickTime) < 0.30f && isSelected;
            lastClickTime = Time.unscaledTime;

            if (isDoubleClick)
            {
                if (itemSO.IsEquippable && inventoryManager != null)
                {
                    if (inventoryManager.EquipFromBagSlot(this))
                    {
                        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                        BagInspectorUI.Instance.EnsureValidSelection();
                        BagInspectorUI.Instance.RefreshInspector();
                    }
                    return;
                }

                if (itemSO.isUsable && !(blockUseWhileCoolingDown && IsCoolingDown) && inventoryManager != null)
                {
                    inventoryManager.UseItem(this);
                    if (SFXManager.Instance != null) SFXManager.Instance.PlayHeal();
                    return;
                }
            }

            BagInspectorUI.Instance.SelectSlot(this);
            return;
        }

        // 3. Fallback direct use
        if (itemSO.isUsable && !(blockUseWhileCoolingDown && IsCoolingDown) && inventoryManager != null)
        {
            inventoryManager.UseItem(this);
            if (SFXManager.Instance != null) SFXManager.Instance.PlayHeal();
        }
    }

    public void UpdateUI()
    {
        if (quantity <= 0)
        {
            itemSO = null;
            quantity = 0;
        }

        ApplyRarityBacking(itemSO);

        if (itemSO != null)
        {
            if (itemImage != null)
            {
                itemImage.sprite = itemSO.icon;
                itemImage.color = Color.white;
                itemImage.preserveAspect = true;
                itemImage.gameObject.SetActive(true);
            }

            if (quantityText != null)
            {
                if (itemSO.IsEquippable && enhanceLevel > 0)
                {
                    quantityText.text = "+" + enhanceLevel;
                    quantityText.color = new Color(1.00f, 0.86f, 0.30f, 1f);
                }
                else
                {
                    bool hideSingleEquipQty = itemSO.IsEquippable && quantity <= 1;
                    quantityText.text = hideSingleEquipQty ? "" : quantity.ToString();
                    quantityText.color = Color.white;
                }
            }
        }
        else if (borderRoutine != null && cooldownGhostSprite != null)
        {
            if (itemImage != null)
            {
                itemImage.sprite = cooldownGhostSprite;
                itemImage.color = new Color(1f, 1f, 1f, 0.55f);
                itemImage.gameObject.SetActive(true);
            }
            if (quantityText != null)
                quantityText.text = "";
        }
        else
        {
            ApplyRarityBacking(null);
            if (itemImage != null)
            {
                itemImage.color = Color.white;
                itemImage.gameObject.SetActive(false);
            }
            if (quantityText != null)
                quantityText.text = "";
        }
    }

    public void SyncCooldownVisualFromManager()
    {
        if (borderImage == null) return;

        ResolveManager();
        if (inventoryManager != null && itemSO != null &&
            inventoryManager.TryGetItemCooldown(itemSO, out float rem, out float total) &&
            gameObject.activeInHierarchy)
        {
            if (borderRoutine != null) StopCoroutine(borderRoutine);
            borderRoutine = StartCoroutine(BorderCountdownRemaining(rem, total));
            return;
        }

        if (borderRoutine != null && itemSO == null && cooldownGhostSprite != null)
            return;

        if (borderRoutine != null)
        {
            StopCoroutine(borderRoutine);
            borderRoutine = null;
            cooldownGhostSprite = null;
        }
        borderImage.fillAmount = 0f;
    }

    public void StartBorderCountdown(float duration, Sprite consumedIcon = null)
    {
        if (borderImage == null || duration <= 0f || !gameObject.activeInHierarchy) return;

        SetupBorderImage();
        cooldownGhostSprite = consumedIcon;
        if (borderRoutine != null) StopCoroutine(borderRoutine);
        borderRoutine = StartCoroutine(BorderCountdownRemaining(duration, duration));
    }

    private void SetupBorderImage()
    {
        borderImage.type = Image.Type.Filled;
        borderImage.fillMethod = Image.FillMethod.Radial360;
        borderImage.fillOrigin = (int)Image.Origin360.Top;
        borderImage.fillClockwise = false;
    }

    private IEnumerator BorderCountdownRemaining(float remaining, float totalDuration)
    {
        SetupBorderImage();
        float safeTotal = Mathf.Max(0.01f, totalDuration);
        float timer = remaining;

        while (timer > 0f)
        {
            borderImage.fillAmount = Mathf.Clamp01(timer / safeTotal);
            timer -= Time.deltaTime;
            yield return null;
        }

        borderImage.fillAmount = 0f;
        borderRoutine = null;
        cooldownGhostSprite = null;
        UpdateUI();
    }

    private void ApplyRarityBacking(ItemSO item)
    {
        if (itemImage == null) return;
        if (rarityBackingImage == null)
        {
            Transform parent = itemImage.transform.parent;
            if (parent == null) return;
            Transform existing = parent.Find("RarityBacking");
            if (existing != null)
            {
                rarityBackingImage = existing.GetComponent<Image>();
            }
            else
            {
                GameObject bgGo = new GameObject("RarityBacking", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bgGo.transform.SetParent(transform, false);
                bgGo.layer = gameObject.layer;
                bgGo.transform.SetSiblingIndex(0);
                rarityBackingImage = bgGo.GetComponent<Image>();
                rarityBackingImage.raycastTarget = false;
            }
        }

        if (rarityBackingImage == null) return;
        rarityBackingImage.transform.SetSiblingIndex(0);
        RectTransform bgRt = rarityBackingImage.rectTransform;
        bgRt.anchorMin = new Vector2(0.130f, 0.130f);
        bgRt.anchorMax = new Vector2(0.870f, 0.870f);
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        bgRt.localScale = Vector3.one;
        if (item == null)
        {
            rarityBackingImage.enabled = false;
            return;
        }

        Color rc = item.GetRarityColor(enhanceLevel);
        rarityBackingImage.enabled = true;
        rarityBackingImage.color = new Color(rc.r * 0.46f, rc.g * 0.46f, rc.b * 0.46f, 0.72f);
    }
}