using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ShopInteraction : MonoBehaviour
{
    public static ShopInteraction currentShopInteraction;

    public CanvasGroup shopButtonCanvas;
    public ShopManager shopManager;
    public ShopMode shopMode = ShopMode.BuyOnlyShop;

    [SerializeField] public List<ShopItems> shopItems;
    [SerializeField] public List<ShopItems> shopWeapons;
    [SerializeField] public List<ShopItems> shopArmours;

    private bool playerInRange;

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
               currentShopInteraction == this &&
               (shopManager == null || !shopManager.isShopOpen);
    }

    private void Update()
    {
        if (!CanOpenShopNow()) return;
        if (PauseManager.IsPaused) return;
        if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;

        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (InteractPromptUI.IsCurrentTarget(this))
                TriggerShopOpen();
        }
    }

    public void TriggerShopOpen()
    {
        currentShopInteraction = this;

        if (shopManager != null)
        {
            shopManager.SetShopMode(shopMode);
            OpenItemShop();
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
                () => "OPEN SHOP",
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

    public void OpenItemShop()
    {
        if (shopManager == null) return;
        shopManager.SetActiveTabVisual(0);
        shopManager.PopulateShopItems(shopItems);
    }

    public void OpenWeaponShop()
    {
        if (shopManager == null) return;
        shopManager.SetActiveTabVisual(1);
        shopManager.PopulateShopItems(shopWeapons);
    }

    public void OpenArmorShop()
    {
        if (shopManager == null) return;
        shopManager.SetActiveTabVisual(2);
        shopManager.PopulateShopItems(shopArmours);
    }
}