using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections;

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
    private Coroutine borderRoutine;

    private void Start()
    {
        inventoryManager = GetComponentInParent<InventoryManager>();
    }

    private void OnEnable()
    {
        ShopManager.OnShopStateChanged += HandleShopStateChanged;
    }

    private void OnDisable()
    {
        ShopManager.OnShopStateChanged -= HandleShopStateChanged;
    }

    private void HandleShopStateChanged(ShopManager shopManager, bool isActive)
    {
        activeShop = isActive ? shopManager : null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (quantity > 0)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                if (activeShop != null)
                {
                    activeShop.SellItem(itemSO);
                    quantity--;
                    UpdateUI();
                }
                else
                {
                 

                    if (itemSO != null && itemSO.isUsable)
                    {
                        StartBorderCountdown(itemSO.duration);
                    }

                    inventoryManager.UseItem(this);

                }
            }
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
            itemImage.sprite = itemSO.icon;
            itemImage.gameObject.SetActive(true);
            quantityText.text = quantity.ToString();
        }
        else
        {
            itemImage.gameObject.SetActive(false);
            quantityText.text = "";
        }
    }

    public void StartBorderCountdown(float duration)
    {
        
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
        UpdateUI();
    }
}
