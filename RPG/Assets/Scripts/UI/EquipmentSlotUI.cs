using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EquipmentSlotUI : MonoBehaviour, IPointerClickHandler
{
    public EquipmentSlotType slotType;
    public Image frameImage;
    public Image silhouetteImage;
    public Image itemIconImage;
    public TMP_Text slotLabelText;

    private bool isSelected;
    private float lastClickTime;

    private static readonly Color SelectedFrameTint = new Color(1.00f, 0.90f, 0.52f, 1f);
    private static readonly Color ActiveWeaponFrameTint = new Color(0.84f, 0.96f, 1.00f, 1f);
    private static readonly Color EmptySilhouetteTint = new Color(0.86f, 0.88f, 0.92f, 0.72f);

    private void Awake()
    {
        if (frameImage == null) frameImage = GetComponent<Image>();
    }

    private void OnEnable()
    {
        EquipmentManager.OnEquipmentChanged += RefreshVisual;
        RefreshVisual();
    }

    private void OnDisable()
    {
        EquipmentManager.OnEquipmentChanged -= RefreshVisual;
    }

    public ItemSO GetEquippedItem()
    {
        return EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquipped(slotType) : null;
    }

    public void SetSelectedVisual(bool selected)
    {
        isSelected = selected;
        UpdateFrameTint();
    }

    public void RefreshVisual()
    {
        ItemSO equipped = GetEquippedItem();
        Sprite silhouette = EquipmentManager.Instance != null
            ? EquipmentManager.Instance.GetEmptySlotSilhouette(slotType)
            : null;

        if (itemIconImage != null)
        {
            bool hasItem = equipped != null && equipped.icon != null;
            itemIconImage.sprite = hasItem ? equipped.icon : null;
            itemIconImage.preserveAspect = true;
            itemIconImage.color = Color.white;
            itemIconImage.gameObject.SetActive(hasItem);
        }

        if (silhouetteImage != null)
        {
            bool showSil = equipped == null && silhouette != null;
            silhouetteImage.sprite = silhouette;
            silhouetteImage.preserveAspect = true;
            silhouetteImage.color = EmptySilhouetteTint;
            silhouetteImage.gameObject.SetActive(showSil);
        }

        UpdateFrameTint();
    }

    private void UpdateFrameTint()
    {
        if (frameImage == null) frameImage = GetComponent<Image>();
        if (frameImage == null) return;

        if (isSelected)
        {
            frameImage.color = SelectedFrameTint;
            return;
        }

        bool isActiveWeapon = EquipmentManager.Instance != null &&
                              EquipmentManager.Instance.IsWeaponSlotCurrentlyActive(slotType);
        frameImage.color = isActiveWeapon ? ActiveWeaponFrameTint : Color.white;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (BagInspectorUI.Instance == null || !BagInspectorUI.Instance.IsInspectorActive) return;

        ItemSO equipped = GetEquippedItem();
        if (equipped == null)
        {
            // Clicking an empty slot switches the Bag tab to Weapons or Gear so player can equip quickly
            InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inv != null)
            {
                ItemCategory targetTab = (slotType == EquipmentSlotType.Sword ||
                                          slotType == EquipmentSlotType.Bow ||
                                          slotType == EquipmentSlotType.Spear)
                    ? ItemCategory.Weapon
                    : ItemCategory.Gear;
                inv.SelectTab(targetTab);
                if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
            }
            return;
        }

        bool isDoubleClick = (Time.unscaledTime - lastClickTime) < 0.30f && isSelected;
        lastClickTime = Time.unscaledTime;

        if (isDoubleClick)
        {
            InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inv != null && inv.UnequipToBag(slotType))
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                BagInspectorUI.Instance.ClearSelection();
                BagInspectorUI.Instance.EnsureValidSelection();
                BagInspectorUI.Instance.RefreshInspector();
            }
            return;
        }

        BagInspectorUI.Instance.SelectEquippedSlot(this);
    }
}