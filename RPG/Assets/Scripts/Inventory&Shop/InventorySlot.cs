using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlot : MonoBehaviour, IPointerClickHandler
{
    public ItemSO itemSO;
    public int quantity;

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

    public bool IsCoolingDown => borderRoutine != null;
    public bool IsEmptyAndAvailable => itemSO == null && !IsCoolingDown;

    private void Awake()
    {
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

    public void OnPointerClick(PointerEventData eventData)
    {
        if (quantity <= 0 || itemSO == null) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;

        ResolveManager();

        if (activeShop != null)
        {
            activeShop.SellItem(itemSO);
            quantity--;
            UpdateUI();
            if (inventoryManager != null)
                inventoryManager.NotifyInventoryChanged();
        }
        else
        {
            if (blockUseWhileCoolingDown && IsCoolingDown) return;
            if (inventoryManager != null)
                inventoryManager.UseItem(this);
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
                itemImage.gameObject.SetActive(true);
            }
            if (quantityText != null)
                quantityText.text = quantity.ToString();
        }
        else if (IsCoolingDown && cooldownGhostSprite != null)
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

    public void StartBorderCountdown(float duration, Sprite consumedIcon = null)
    {
        if (borderImage == null || duration <= 0f || !gameObject.activeInHierarchy) return;

        borderImage.type = Image.Type.Filled;
        borderImage.fillMethod = Image.FillMethod.Radial360;
        borderImage.fillOrigin = (int)Image.Origin360.Top;
        borderImage.fillClockwise = false; // Drains clockwise as fillAmount drops 1 -> 0

        cooldownGhostSprite = consumedIcon;
        if (borderRoutine != null) StopCoroutine(borderRoutine);
        borderRoutine = StartCoroutine(BorderCountdown(duration));
    }

    private IEnumerator BorderCountdown(float duration)
    {
        borderImage.fillAmount = 1f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            borderImage.fillAmount = 1f - (elapsed / duration);
            yield return null;
        }

        borderImage.fillAmount = 0f;
        borderRoutine = null;
        cooldownGhostSprite = null;
        UpdateUI();
    }
}