using UnityEngine;
using System.Collections.Generic;

public class ShopInteraction : MonoBehaviour
{
    public static ShopInteraction currentShopInteraction;

    public CanvasGroup shopButtonCanvas;
    public ShopManager shopManager;

    [SerializeField] public List<ShopItems> shopItems;
    [SerializeField] public List<ShopItems> shopWeapons;
    [SerializeField] public List<ShopItems> shopArmours;
    
    private void Start()
    {
        shopManager.PopulateShopItems(shopItems);
    }


    private void OnCollisionEnter2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
        {
            currentShopInteraction = this;
            shopButtonCanvas.alpha = 1;
            shopButtonCanvas.interactable = true;
            shopButtonCanvas.blocksRaycasts = true;
        }
    }

    private void OnCollisionExit2D(Collision2D other)
    {
        if (other.collider.CompareTag("Player"))
        {
            currentShopInteraction = null;
            shopButtonCanvas.alpha = 0;
            shopButtonCanvas.interactable = false;
            shopButtonCanvas.blocksRaycasts = false;
        }
    }

    public void OpenItemShop()
    {
        shopManager.PopulateShopItems(shopItems);
    }

    public void OpenWeaponShop()
    {
        shopManager.PopulateShopItems(shopWeapons);
    }

    public void OpenArmorShop()
    {
        shopManager.PopulateShopItems(shopArmours);
    }
}
