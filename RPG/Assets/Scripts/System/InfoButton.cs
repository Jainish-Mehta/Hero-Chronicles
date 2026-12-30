using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InfoButton : MonoBehaviour
{
    public CanvasGroup infoCanvas;
    public Button closeButton;
    public ItemSO itemSO;
    public TMP_Text itemName;
    public TMP_Text itemDescription;
    [SerializeField] public List<TextMeshProUGUI> itemBuffs;

    private ShopSlot parentSlot;

    private void Awake()
    {
        parentSlot = GetComponentInParent<ShopSlot>();
        if (closeButton == null) closeButton = GetComponent<Button>();
    }

    private void Start()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(OnImageClicked);
            closeButton.onClick.AddListener(OnImageClicked);
        }
    }

    private void OnImageClicked()
    {
        if (parentSlot == null) parentSlot = GetComponentInParent<ShopSlot>();
        ItemSO activeItem = (parentSlot != null && parentSlot.itemSO != null)
            ? parentSlot.itemSO
            : itemSO;

        if (activeItem == null) return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        if (infoCanvas != null)
        {
            infoCanvas.alpha = 1f;
            infoCanvas.blocksRaycasts = true;
            infoCanvas.interactable = true;
        }

        if (itemName != null)
        {
            itemName.text = activeItem.itemName;
            itemName.color = activeItem.GetRarityColor();
        }

        if (itemDescription != null)
        {
            string rarityTag = activeItem.GetRarityDisplayName();
            string tagPrefix;
            if (!string.IsNullOrWhiteSpace(activeItem.regionTag))
                tagPrefix = $"[{rarityTag} | {activeItem.regionTag} - {activeItem.GetSlotDisplayName()}] ";
            else if (activeItem.IsEquippable)
                tagPrefix = $"[{rarityTag} | {activeItem.GetSlotDisplayName()}] ";
            else
                tagPrefix = $"[{rarityTag}] ";

            itemDescription.text = tagPrefix + (activeItem.itemDescription ?? "");
        }

        List<string> lines = activeItem.BuildStatLines(richColor: false);
        if (InventoryManager.ResolveCategory(activeItem) == ItemCategory.Material &&
            activeItem.EffectiveSellPrice > 0 &&
            lines.Count < itemBuffs.Count)
        {
            lines.Add($"Merchant Value: {activeItem.EffectiveSellPrice}g");
        }

        for (int i = 0; i < itemBuffs.Count; i++)
        {
            if (itemBuffs[i] == null) continue;
            itemBuffs[i].text = i < lines.Count ? $"  {lines[i]}" : "";
        }
    }
}