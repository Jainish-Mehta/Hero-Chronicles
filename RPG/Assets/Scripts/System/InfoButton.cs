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

    void Start()
    {
        closeButton.onClick.AddListener(OnImageClicked);
    }

    void OnImageClicked()
    {
        infoCanvas.alpha = 1;
        infoCanvas.blocksRaycasts = true;
        infoCanvas.interactable = true;

        if (itemSO != null)
        {
            itemName.text = itemSO.itemName;
            itemDescription.text = itemSO.itemDescription;

            int j = 0;
            foreach (var kvp in itemSO.StatsDict)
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
}
