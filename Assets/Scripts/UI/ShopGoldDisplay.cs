using System.Reflection;
using TMPro;
using UnityEngine;

public class ShopGoldDisplay : MonoBehaviour
{
    public TMP_Text goldLabel;
    public TMP_Text sourceHudGoldText;

    private InventoryManager cachedInv;
    private FieldInfo goldField;
    private PropertyInfo goldProp;
    private bool reflectionChecked;

    private void LateUpdate()
    {
        if (goldLabel == null) return;

        if (sourceHudGoldText != null && !string.IsNullOrEmpty(sourceHudGoldText.text))
        {
            if (goldLabel.text != sourceHudGoldText.text)
                goldLabel.text = sourceHudGoldText.text;
            return;
        }

        if (TryReadInventoryGold(out int goldValue))
        {
            string s = goldValue.ToString();
            if (goldLabel.text != s)
                goldLabel.text = s;
        }
    }

    private bool TryReadInventoryGold(out int value)
    {
        value = 0;
        if (cachedInv == null)
        {
            if (GameManager.Instance != null)
                cachedInv = GameManager.Instance.inventoryManager;
            if (cachedInv == null)
                cachedInv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        }
        if (cachedInv == null) return false;

        if (!reflectionChecked)
        {
            reflectionChecked = true;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            goldField = cachedInv.GetType().GetField("gold", flags) ?? cachedInv.GetType().GetField("Gold", flags);
            goldProp = cachedInv.GetType().GetProperty("gold", flags) ?? cachedInv.GetType().GetProperty("Gold", flags);
        }

        if (goldField != null && goldField.FieldType == typeof(int))
        {
            value = (int)goldField.GetValue(cachedInv);
            return true;
        }
        if (goldProp != null && goldProp.PropertyType == typeof(int))
        {
            value = (int)goldProp.GetValue(cachedInv);
            return true;
        }
        return false;
    }
}
