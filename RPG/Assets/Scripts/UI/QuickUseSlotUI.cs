using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class QuickUseSlotUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public const string EquippedPrefKey = "Dungeon_NRE_EquippedItem";

    [Header("Core References")]
    public InventoryManager inventoryManager;
    public Image itemIconImage;
    public TMP_Text quantityText;
    public GameObject quantityBadgeObj;
    public Image cooldownBorderImage;
    public Image swapCornerBadge;

    [Header("Long-Hold Picker Popup")]
    public GameObject pickerPanel;
    public Transform pickerContent;
    public GameObject pickerBackdrop;
    public TMP_Text emptyPickerLabel;
    public Sprite pickerSlotFrame;
    public Sprite pickerActiveSlotFrame;
    public TMP_FontAsset labelFont;
    public Material labelOutlineMat;

    [Header("Behavior")]
    public float longHoldDuration = 0.35f;

    private ItemSO equippedItem;
    private bool isHolding;
    private bool holdTriggeredPicker;
    private float holdTimer;
    private Coroutine cooldownRoutine;

    public ItemSO EquippedItem => equippedItem;
    private bool IsCoolingDown => cooldownRoutine != null;

    private void Awake()
    {
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        if (pickerBackdrop != null && pickerBackdrop.TryGetComponent(out Button dismissBtn))
        {
            dismissBtn.onClick.RemoveAllListeners();
            dismissBtn.onClick.AddListener(ClosePicker);
        }

        ClosePicker();
    }

    private void OnEnable()
    {
        InventoryManager.OnInventoryChanged += HandleInventoryChanged;
        StartCoroutine(DelayedInitialSync());
    }

    private void OnDisable()
    {
        InventoryManager.OnInventoryChanged -= HandleInventoryChanged;
        isHolding = false;
        holdTriggeredPicker = false;
        ClosePicker();
    }

    private IEnumerator DelayedInitialSync()
    {
        yield return null;
        TryRestoreSavedOrAutoEquip();
        RefreshSlotVisuals();
    }

    private void Update()
    {
        // Desktop [V] hotkey triggers equipped NRE consumable directly
        if (!PauseManager.IsPaused &&
            (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen) &&
            Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
        {
            TryConsumeEquippedItem();
        }

        if (!isHolding || holdTriggeredPicker) return;

        holdTimer += Time.unscaledDeltaTime;
        if (holdTimer >= longHoldDuration)
        {
            holdTriggeredPicker = true;
            isHolding = false;
            OpenPicker();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (pickerPanel != null && pickerPanel.activeSelf)
        {
            ClosePicker();
            return;
        }

        isHolding = true;
        holdTriggeredPicker = false;
        holdTimer = 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        bool wasTap = isHolding && !holdTriggeredPicker;
        isHolding = false;

        if (wasTap)
            TryConsumeEquippedItem();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHolding = false;
    }

    private void HandleInventoryChanged()
    {
        if (equippedItem != null && (!equippedItem.isUsable || equippedItem.IsEquippable || equippedItem.isGold))
            equippedItem = null;
        if (equippedItem == null)
            TryRestoreSavedOrAutoEquip();

        RefreshSlotVisuals();

        if (pickerPanel != null && pickerPanel.activeSelf)
            RebuildPickerChoices();
    }

    private void TryRestoreSavedOrAutoEquip()
    {
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null) return;

        List<ItemSO> usables = inventoryManager.GetDistinctUsableItems();
        if (usables.Count == 0) return;

        string savedName = PlayerPrefs.GetString(EquippedPrefKey, "");
        if (!string.IsNullOrEmpty(savedName))
        {
            for (int i = 0; i < usables.Count; i++)
            {
                if (usables[i] != null && usables[i].itemName == savedName)
                {
                    equippedItem = usables[i];
                    return;
                }
            }
        }

        if (equippedItem == null)
            equippedItem = usables[0];
    }

    public void TryConsumeEquippedItem()
    {
        if (IsCoolingDown) return;
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null) return;

        if (equippedItem == null)
        {
            TryRestoreSavedOrAutoEquip();
            if (equippedItem == null)
            {
                OpenPicker();
                return;
            }
        }

        int qty = inventoryManager.GetItemQuantity(equippedItem);
        if (qty <= 0)
        {
            OpenPicker();
            return;
        }

        if (inventoryManager.TryUseItemBySO(equippedItem, out float cd))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayHeal();
            if (cd > 0f && cooldownBorderImage != null)
            {
                if (cooldownRoutine != null) StopCoroutine(cooldownRoutine);
                cooldownRoutine = StartCoroutine(RunCooldownBorder(cd));
            }
            RefreshSlotVisuals();
        }
    }

    private IEnumerator RunCooldownBorder(float duration)
    {
        cooldownBorderImage.type = Image.Type.Filled;
        cooldownBorderImage.fillMethod = Image.FillMethod.Radial360;
        cooldownBorderImage.fillOrigin = (int)Image.Origin360.Top;
        cooldownBorderImage.fillClockwise = false;
        cooldownBorderImage.fillAmount = 1f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            cooldownBorderImage.fillAmount = 1f - (elapsed / duration);
            yield return null;
        }

        cooldownBorderImage.fillAmount = 0f;
        cooldownRoutine = null;
        RefreshSlotVisuals();
    }

    public void RefreshSlotVisuals()
    {
        int qty = (inventoryManager != null && equippedItem != null)
            ? inventoryManager.GetItemQuantity(equippedItem)
            : 0;

        if (equippedItem != null && itemIconImage != null)
        {
            itemIconImage.sprite = equippedItem.icon;
            itemIconImage.color = qty > 0 ? Color.white : new Color(0.55f, 0.55f, 0.60f, 0.55f);
            itemIconImage.gameObject.SetActive(true);
        }
        else if (itemIconImage != null)
        {
            itemIconImage.gameObject.SetActive(false);
        }

        if (quantityBadgeObj != null)
            quantityBadgeObj.SetActive(equippedItem != null);

        if (quantityText != null)
            quantityText.text = equippedItem != null ? qty.ToString() : "";

        if (swapCornerBadge != null)
            swapCornerBadge.color = Color.white;
    }

    public void OpenPicker()
    {
        if (pickerPanel == null) return;
        RebuildPickerChoices();
        if (pickerBackdrop != null) pickerBackdrop.SetActive(true);
        pickerPanel.SetActive(true);
    }

    public void ClosePicker()
    {
        if (pickerPanel != null) pickerPanel.SetActive(false);
        if (pickerBackdrop != null) pickerBackdrop.SetActive(false);
    }

    private void RebuildPickerChoices()
    {
        if (pickerContent == null) return;

        for (int i = pickerContent.childCount - 1; i >= 0; i--)
            Destroy(pickerContent.GetChild(i).gameObject);

        List<ItemSO> usables = inventoryManager != null
            ? inventoryManager.GetDistinctUsableItems()
            : new List<ItemSO>();

        if (emptyPickerLabel != null)
            emptyPickerLabel.gameObject.SetActive(usables.Count == 0);

        for (int i = 0; i < usables.Count; i++)
        {
            ItemSO candidate = usables[i];
            int totalQty = inventoryManager.GetItemQuantity(candidate);
            CreatePickerItemButton(candidate, totalQty);
        }
    }

    private void CreatePickerItemButton(ItemSO candidate, int totalQty)
    {
        bool isCurrent = candidate == equippedItem;

        GameObject btnGo = new GameObject($"Pick_{candidate.itemName}",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGo.transform.SetParent(pickerContent, false);
        btnGo.layer = pickerContent.gameObject.layer;

        LayoutElement le = btnGo.GetComponent<LayoutElement>();
        le.preferredWidth = 76f;
        le.preferredHeight = 76f;

        Image bg = btnGo.GetComponent<Image>();
        bg.sprite = isCurrent && pickerActiveSlotFrame != null ? pickerActiveSlotFrame : pickerSlotFrame;
        if (bg.sprite != null && bg.sprite.border != Vector4.zero)
        {
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 4f;
        }
        bg.color = Color.white;

        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(btnGo.transform, false);
        iconGo.layer = btnGo.layer;
        RectTransform icRect = iconGo.GetComponent<RectTransform>();
        icRect.anchorMin = new Vector2(0.14f, 0.16f);
        icRect.anchorMax = new Vector2(0.86f, 0.88f);
        icRect.offsetMin = Vector2.zero;
        icRect.offsetMax = Vector2.zero;
        Image icImg = iconGo.GetComponent<Image>();
        icImg.sprite = candidate.icon;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        GameObject qtyGo = new GameObject("Qty", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        qtyGo.transform.SetParent(btnGo.transform, false);
        qtyGo.layer = btnGo.layer;
        RectTransform qRect = qtyGo.GetComponent<RectTransform>();
        qRect.anchorMin = new Vector2(0f, 0f);
        qRect.anchorMax = new Vector2(1f, 0.42f);
        qRect.offsetMin = new Vector2(4f, 3f);
        qRect.offsetMax = new Vector2(-6f, 0f);

        TextMeshProUGUI qTxt = qtyGo.GetComponent<TextMeshProUGUI>();
        qTxt.text = totalQty.ToString();
        qTxt.alignment = TextAlignmentOptions.BottomRight;
        qTxt.fontSize = 18f;
        qTxt.color = new Color(1f, 0.96f, 0.86f, 1f);
        qTxt.raycastTarget = false;
        if (labelFont != null) qTxt.font = labelFont;
        if (labelOutlineMat != null) qTxt.fontSharedMaterial = labelOutlineMat;

        Button btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => SelectQuickUseItem(candidate));
    }

    public void SelectQuickUseItem(ItemSO newItem)
    {
        equippedItem = newItem;
        if (newItem != null)
        {
            PlayerPrefs.SetString(EquippedPrefKey, newItem.itemName);
            PlayerPrefs.Save();
        }
        else
        {
            PlayerPrefs.DeleteKey(EquippedPrefKey);
            PlayerPrefs.Save();
        }
        ClosePicker();
        RefreshSlotVisuals();
    }

    public void ResetEquippedItem()
    {
        SelectQuickUseItem(null);
    }
}