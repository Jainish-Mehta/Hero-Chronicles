using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlot : MonoBehaviour, IPointerClickHandler
{
    public ItemSO itemSO;
    public int quantity;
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

        // 1. At Shop: only Material Merchants buy materials; regular Shops are Buy-Only
        if (activeShop != null)
        {
            if (!activeShop.CanSellHere)
            {
                GameToastUI.Show("BUY-ONLY SHOP", "This shop does not buy items. Visit a Material Merchant to sell mats.");
                return;
            }
            if (inventoryManager != null && inventoryManager.TrySellSlot(this, out int earned))
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
            }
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
                // Hide "1" badge on unstackable equipment so icons look crisp
                bool hideSingleEquipQty = itemSO.IsEquippable && quantity <= 1;
                quantityText.text = hideSingleEquipQty ? "" : quantity.ToString();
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
}