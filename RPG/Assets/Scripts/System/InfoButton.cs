using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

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
    }

    private void Start()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(OnImageClicked);
    }

    private void OnImageClicked()
    {
        ItemSO activeItem = (parentSlot != null && parentSlot.itemSO != null)
            ? parentSlot.itemSO
            : itemSO;

        if (activeItem == null) return;

        if (infoCanvas != null)
        {
            infoCanvas.alpha = 1;
            infoCanvas.blocksRaycasts = true;
            infoCanvas.interactable = true;
        }

        if (itemName != null) itemName.text = activeItem.itemName;
        if (itemDescription != null) itemDescription.text = activeItem.itemDescription;

        int j = 0;
        foreach (var kvp in activeItem.StatsDict)
        {
            if (kvp.Value != 0 && j < itemBuffs.Count)
            {
                itemBuffs[j].text = $"  {kvp.Key}: +{kvp.Value}";
                j++;
            }
        }

        // Clear remaining buff slots
        for (; j < itemBuffs.Count; j++)
        {
            itemBuffs[j].text = "";
        }
    }
}
