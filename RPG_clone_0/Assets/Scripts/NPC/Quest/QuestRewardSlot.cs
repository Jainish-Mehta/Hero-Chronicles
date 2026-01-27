using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuestRewardSlot : MonoBehaviour
{
    public Image rewardImage;
    public TMP_Text rewardText;

    public void DisplayReward(Sprite sprite, int quantity)
    {
        rewardImage.sprite = sprite;
        rewardText.text = quantity.ToString();
    }
}
