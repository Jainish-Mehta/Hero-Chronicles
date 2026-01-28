using UnityEngine;

public class ShopInteractionToggle : MonoBehaviour
{
    public void OpenItemShop()
    {
        if (ShopInteraction.currentShopInteraction != null)
        {
            ShopInteraction.currentShopInteraction.OpenItemShop();
        }
    }

    public void OpenWeaponShop()
    {
        if (ShopInteraction.currentShopInteraction != null)
        {
            ShopInteraction.currentShopInteraction.OpenWeaponShop();
        }
    }

    public void OpenArmorShop()
    {
        if (ShopInteraction.currentShopInteraction != null)
        {
            ShopInteraction.currentShopInteraction.OpenArmorShop();
        }
    }
}
