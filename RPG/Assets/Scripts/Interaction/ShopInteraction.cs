using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ShopInteraction : MonoBehaviour
{
    public static ShopInteraction currentShopInteraction;

    public CanvasGroup shopButtonCanvas;
    public ShopManager shopManager;
    public ShopMode shopMode = ShopMode.BuyOnlyShop;

    [Header("Merchant Identity")]
    [Tooltip("Stable unique ID used for daily buyback limits (e.g. 'hearthvale_merchant').")]
    public string merchantId = "";
    [Tooltip("Shown on [F] prompt & Merchant header (e.g. 'Tolan' -> 'MERCHANT - TOLAN').")]
    public string merchantDisplayName = "";

    [SerializeField] public List<ShopItems> shopItems;
    [SerializeField] public List<ShopItems> shopWeapons;
    [SerializeField] public List<ShopItems> shopArmours;

    private bool playerInRange;

    public string EffectiveMerchantId =>
        string.IsNullOrWhiteSpace(merchantId) ? gameObject.name : merchantId.Trim();

    private void Start()
    {
        if (shopButtonCanvas != null)
        {
            shopButtonCanvas.alpha = 0f;
            shopButtonCanvas.interactable = false;
            shopButtonCanvas.blocksRaycasts = false;
        }
    }

    private void OnDisable()
    {
        if (currentShopInteraction == this)
            currentShopInteraction = null;
        InteractPromptUI.UnregisterTarget(this);
    }

    private bool CanOpenShopNow()
    {
        return playerInRange &&
               (shopManager == null || !shopManager.isShopOpen);
    }

    private string GetInteractPromptLabel()
    {
        if (shopMode == ShopMode.MaterialMerchant)
        {
            return string.IsNullOrWhiteSpace(merchantDisplayName)
                ? "MERCHANT"
                : "MERCHANT  -  " + merchantDisplayName.Trim().ToUpperInvariant();
        }

        return string.IsNullOrWhiteSpace(merchantDisplayName)
            ? "OPEN SHOP"
            : "OPEN  -  " + merchantDisplayName.Trim().ToUpperInvariant();
    }

    private void Update()
    {
        if (!CanOpenShopNow()) return;
        if (PauseManager.IsPaused) return;
        if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;

        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (InteractPromptUI.IsCurrentTarget(this))
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                TriggerShopOpen();
            }
        }
    }

    public void TriggerShopOpen()
    {
        currentShopInteraction = this;

        if (shopManager != null)
        {
            shopManager.SetShopMode(shopMode, merchantDisplayName, EffectiveMerchantId);
            if (shopMode != ShopMode.MaterialMerchant)
                OpenItemShopInternal(false);
            shopManager.ToggleShop(true);
            if (shopManager.canvasGroup != null)
            {
                shopManager.canvasGroup.alpha = 1f;
                shopManager.canvasGroup.interactable = true;
                shopManager.canvasGroup.blocksRaycasts = true;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
            SetInRange(true);
    }

    private void OnCollisionExit2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
            SetInRange(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.isTrigger && other.CompareTag("Player"))
            SetInRange(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.isTrigger && other.CompareTag("Player"))
            SetInRange(false);
    }

    private void SetInRange(bool inRange)
    {
        playerInRange = inRange;
        if (inRange)
        {
            currentShopInteraction = this;
            InteractPromptUI.RegisterTarget(
                this,
                InteractPromptUI.PromptKind.Shop,
                GetInteractPromptLabel,
                TriggerShopOpen,
                CanOpenShopNow);
        }
        else
        {
            if (currentShopInteraction == this)
                currentShopInteraction = null;
            InteractPromptUI.UnregisterTarget(this);
        }

        bool useLegacyCanvas = InteractPromptUI.Instance == null;
        if (shopButtonCanvas != null)
        {
            bool showLegacy = inRange && useLegacyCanvas;
            shopButtonCanvas.alpha = showLegacy ? 1f : 0f;
            shopButtonCanvas.interactable = showLegacy;
            shopButtonCanvas.blocksRaycasts = showLegacy;
        }
    }

    public void OpenItemShop() => OpenItemShopInternal(true);

    private void OpenItemShopInternal(bool playClick)
    {
        if (shopManager == null) return;
        if (playClick && SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        shopManager.SetActiveTabVisual(0);
        shopManager.PopulateShopItems(shopItems);
    }

    public void OpenWeaponShop()
    {
        if (shopManager == null) return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        shopManager.SetActiveTabVisual(1);
        shopManager.PopulateShopItems(shopWeapons);
    }

    public void OpenArmorShop()
    {
        if (shopManager == null) return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        shopManager.SetActiveTabVisual(2);
        shopManager.PopulateShopItems(shopArmours);
    }
}