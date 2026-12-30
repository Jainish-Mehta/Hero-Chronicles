using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuantityBadgeSync : MonoBehaviour
{
    public TMP_Text targetText;
    public Image badgeImage;

    private void Awake()
    {
        if (badgeImage == null)
            badgeImage = GetComponent<Image>();
    }

    private void LateUpdate()
    {
        if (badgeImage == null || targetText == null) return;

        bool visible = targetText.gameObject.activeInHierarchy &&
                       targetText.enabled &&
                       !string.IsNullOrWhiteSpace(targetText.text);

        if (badgeImage.enabled != visible)
            badgeImage.enabled = visible;
    }
}
