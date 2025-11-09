using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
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
        if(itemSO != null)
        {
            itemName.text = itemSO.itemName;
            itemDescription.text = itemSO.itemDescription;
            int j = 0;
            for(int i=0; i<4; i++)
            {
                if(itemSO.StatsArray[i] != 0)
                {                    
                    switch(i)
                    {
                        case 0:
                            itemBuffs[j].text = "  Current Health: +" + itemSO.StatsArray[i].ToString();
                            break;
                        case 1:
                            itemBuffs[j].text = "  Max Health: +" + itemSO.StatsArray[i].ToString();
                            break;
                        case 2:
                            itemBuffs[j].text = "  Speed: +" + itemSO.StatsArray[i].ToString();
                            break;
                        case 3:
                            itemBuffs[j].text = "  Damage: +" + itemSO.StatsArray[i].ToString();
                            break;
                    }
                    j++;
                }
            }
            for(; j<itemBuffs.Count; j++)
            {
                itemBuffs[j].text = "";
            }
        }
    }
}