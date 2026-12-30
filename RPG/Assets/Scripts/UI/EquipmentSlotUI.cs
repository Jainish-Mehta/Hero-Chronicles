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
    private Image rarityBackingImage;
    private TMP_Text enhanceBadgeText;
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

        int enh = (equipped != null && EquipmentManager.Instance != null)
            ? EquipmentManager.Instance.GetEquippedEnhanceLevel(slotType)
            : 0;
        ApplyRarityBacking(equipped, enh);
        UpdateEnhanceBadge(equipped);
        if (slotLabelText != null)
            slotLabelText.color = equipped != null ? equipped.GetRarityColor(enh) : new Color(0.82f, 0.85f, 0.90f, 0.92f);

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

    private void ApplyRarityBacking(ItemSO item, int enhanceLevel)
    {
        if (itemIconImage == null) return;
        if (rarityBackingImage == null)
        {
            Transform parent = itemIconImage.transform.parent;
            if (parent == null) return;
            Transform existing = parent.Find("RarityBacking");
            if (existing != null)
            {
                rarityBackingImage = existing.GetComponent<Image>();
            }
            else
            {
                GameObject bgGo = new GameObject("RarityBacking", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bgGo.transform.SetParent(transform, false);
                bgGo.layer = gameObject.layer;
                bgGo.transform.SetSiblingIndex(0);
                rarityBackingImage = bgGo.GetComponent<Image>();
                rarityBackingImage.raycastTarget = false;
            }
        }

        if (rarityBackingImage == null) return;
        rarityBackingImage.transform.SetSiblingIndex(0);
        RectTransform bgRt = rarityBackingImage.rectTransform;
        bgRt.anchorMin = new Vector2(0.130f, 0.130f);
        bgRt.anchorMax = new Vector2(0.870f, 0.870f);
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        bgRt.localScale = Vector3.one;
        if (item == null)
        {
            rarityBackingImage.enabled = false;
            return;
        }

        Color rc = item.GetRarityColor(enhanceLevel);
        rarityBackingImage.enabled = true;
        rarityBackingImage.color = new Color(rc.r * 0.46f, rc.g * 0.46f, rc.b * 0.46f, 0.72f);
    }

    private void UpdateEnhanceBadge(ItemSO item)
    {
        int enh = (item != null && EquipmentManager.Instance != null)
            ? EquipmentManager.Instance.GetEquippedEnhanceLevel(slotType)
            : 0;

        if (enh <= 0)
        {
            if (enhanceBadgeText != null) enhanceBadgeText.gameObject.SetActive(false);
            return;
        }

        if (enhanceBadgeText == null)
        {
            Transform existing = transform.Find("EnhanceBadge");
            if (existing != null)
            {
                enhanceBadgeText = existing.GetComponent<TMP_Text>();
            }
            else
            {
                GameObject go = new GameObject("EnhanceBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.transform.SetParent(transform, false);
                go.layer = gameObject.layer;
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-6f, -4f);
                rt.sizeDelta = new Vector2(56f, 26f);
                TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
                tmp.fontSize = 18f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(1.00f, 0.86f, 0.30f, 1f);
                tmp.alignment = TextAlignmentOptions.TopRight;
                tmp.raycastTarget = false;
                if (slotLabelText != null && slotLabelText.font != null) tmp.font = slotLabelText.font;
                enhanceBadgeText = tmp;
            }
        }

        if (enhanceBadgeText != null)
        {
            enhanceBadgeText.gameObject.SetActive(true);
            enhanceBadgeText.text = "+" + enh;
        }
    }
}