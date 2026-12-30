using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum ShopMode
{
    BuyOnlyShop = 0,
    MaterialMerchant = 1
}

public class ShopManager : MonoBehaviour
{
    public static event Action<ShopManager, bool> OnShopStateChanged;

    [SerializeField] private ShopSlot[] shopSlots;
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private ScrollRect shopScrollRect;
    [SerializeField] private Transform slotContentParent;
    [SerializeField] private Button[] categoryTabButtons; // [0]=ITEMS, [1]=WEAPONS, [2]=GEAR

    [Header("Merchant Buyback Catalog (Auto-Wired)")]
    [SerializeField] private ItemSO[] buybackMaterials;

    public Transform player;
    public bool isShopOpen = false;
    public CanvasGroup canvasGroup;
    public ShopMode ActiveShopMode { get; private set; } = ShopMode.BuyOnlyShop;
    public string ActiveMerchantName { get; private set; } = "";
    public string ActiveMerchantId { get; private set; } = "default_merchant";
    public bool CanSellHere => ActiveShopMode == ShopMode.MaterialMerchant;
    private RectTransform shopPanelRect;

    private readonly List<ShopSlot> runtimeSlots = new List<ShopSlot>();
    private bool slotsBootstrapped;

    // Merchant Overlay UI (zero new image assets, strictly clipped to ShopPanel 1320x820)
    private GameObject merchantOverlayRoot;
    private TMP_Text merchantTitleText;
    private TMP_Text refreshTimerText;
    private Image selectAllCheckFill;
    private Button selectAllButton;
    private TMP_Text merchantStatusText;
    private TMP_Text selectedTotalText;
    private Button sellSelectedButton;
    private TMP_Text sellSelectedButtonLabel;
    private readonly List<MerchantRowUI> merchantRows = new List<MerchantRowUI>(16);
    private Transform merchantListContent;
    private TMP_FontAsset cachedMerchantFont;
    private Material cachedMerchantOutline;
    private string lastSaleMessage = "";
    private float nextTimerUpdate;

    // Confirm Sale Modal
    private GameObject confirmModalRoot;
    private TMP_Text confirmBodyText;
    private Button confirmSellBtn;
    private Button confirmCancelBtn;

    private class MerchantRowUI
    {
        public ItemSO item;
        public Image rowBg;
        public Button checkBtn;
        public Image checkFill;
        public TMP_Text bagText;
        public TMP_Text limitText;
        public TMP_Text rateText;
        public Button minusBtn;
        public TMP_InputField qtyInput;
        public Button plusBtn;
        public TMP_Text subtotalText;
        public GameObject rowRoot;
        public bool isEquippableNoCap;
        public bool isChecked;
        public int selectedQty;
    }

    private struct PendingSaleEntry
    {
        public ItemSO item;
        public int qty;
        public int subtotalGold;
    }

    private static readonly Color ActiveTabColor = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabColor = new Color(0.76f, 0.74f, 0.70f, 0.92f);
    private static readonly Color RowNormalBg = new Color(0.15f, 0.18f, 0.24f, 0.94f);
    private static readonly Color RowSelectedBg = new Color(0.20f, 0.27f, 0.30f, 0.98f);
    private static readonly Color RowSoldOutBg = new Color(0.13f, 0.13f, 0.16f, 0.78f);

    private void Awake()
    {
        BootstrapSlots();
    }

    private void OnEnable()
    {
        InventoryManager.OnInventoryChanged += HandleInventoryChanged;
        GameCycleManager.OnDailyRefresh += HandleDailyRefresh;
    }

    private void OnDisable()
    {
        InventoryManager.OnInventoryChanged -= HandleInventoryChanged;
        GameCycleManager.OnDailyRefresh -= HandleDailyRefresh;
    }

    private void Start()
    {
        ToggleShop(isShopOpen);
    }

    private void Update()
    {
        if (!isShopOpen) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseShopFromEscape();
            return;
        }

        if (!CanSellHere || refreshTimerText == null) return;
        if (Time.unscaledTime < nextTimerUpdate) return;
        nextTimerUpdate = Time.unscaledTime + 1f;
        UpdateRefreshTimerLabel();
    }

    public void CloseShopFromEscape()
    {
        if (confirmModalRoot != null && confirmModalRoot.activeSelf)
        {
            HideConfirmModal();
            return;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
        ToggleShop(false);
    }

    private void HandleInventoryChanged()
    {
        if (isShopOpen && CanSellHere)
            RefreshMerchantUI();
    }

    private void HandleDailyRefresh(string cycleKey, int seed)
    {
        if (isShopOpen && CanSellHere)
        {
            lastSaleMessage = "Daily merchant limits have refreshed!";
            RefreshMerchantUI();
        }
    }

    private void BootstrapSlots()
    {
        if (slotsBootstrapped) return;
        slotsBootstrapped = true;

        runtimeSlots.Clear();
        if (shopSlots != null)
        {
            for (int i = 0; i < shopSlots.Length; i++)
            {
                if (shopSlots[i] != null)
                {
                    shopSlots[i].SetShopManager(this);
                    runtimeSlots.Add(shopSlots[i]);
                    if (slotContentParent == null)
                        slotContentParent = shopSlots[i].transform.parent;
                }
            }
        }
    }

    public void SetShopMode(ShopMode mode, string merchantName = null, string merchantId = null)
    {
        ActiveShopMode = mode;
        ActiveMerchantName = string.IsNullOrWhiteSpace(merchantName) ? "" : merchantName.Trim();
        ActiveMerchantId = string.IsNullOrWhiteSpace(merchantId) ? "default_merchant" : merchantId.Trim();
        lastSaleMessage = "";
        HideConfirmModal();
        ApplyShopPanelAlignment();
        ApplyShopModeVisuals();
    }

    private void ApplyShopPanelAlignment()
    {
        if (shopPanelRect == null)
        {
            Transform p = transform.Find("ShopPanel");
            if (p != null) shopPanelRect = p as RectTransform;
        }
        if (shopPanelRect != null)
        {
            shopPanelRect.anchoredPosition = CanSellHere
                ? new Vector2(228f, 0f)
                : Vector2.zero;
        }
    }

    private void ApplyShopModeVisuals()
    {
        bool isMerchant = CanSellHere;

        if (categoryTabButtons != null)
        {
            for (int i = 0; i < categoryTabButtons.Length; i++)
            {
                if (categoryTabButtons[i] != null)
                    categoryTabButtons[i].gameObject.SetActive(!isMerchant);
            }
        }

        if (shopScrollRect != null)
        {
            shopScrollRect.gameObject.SetActive(!isMerchant);
        }
        else if (slotContentParent != null)
        {
            slotContentParent.gameObject.SetActive(!isMerchant);
        }

        if (isMerchant)
        {
            EnsureMerchantOverlay();
            HideConfirmModal();
            if (merchantOverlayRoot != null)
                merchantOverlayRoot.SetActive(true);
            ResetSelectionDefaults();
            RefreshMerchantUI();
            UpdateRefreshTimerLabel();
        }
        else if (merchantOverlayRoot != null)
        {
            HideConfirmModal();
            merchantOverlayRoot.SetActive(false);
        }
    }

    public void ToggleShop(bool isShopOpen)
    {
        this.isShopOpen = isShopOpen;
        if (isShopOpen)
        {
            ApplyShopPanelAlignment();
            ApplyShopModeVisuals();
        }
        else
        {
            HideConfirmModal();
        }
        OnShopStateChanged?.Invoke(this, isShopOpen);
    }

    public void SetActiveTabVisual(int tabIndex)
    {
        if (categoryTabButtons == null) return;
        for (int i = 0; i < categoryTabButtons.Length; i++)
        {
            Button btn = categoryTabButtons[i];
            if (btn == null) continue;
            bool active = i == tabIndex;
            if (btn.targetGraphic != null)
                btn.targetGraphic.color = active ? ActiveTabColor : InactiveTabColor;
            btn.transform.localScale = active ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
        }
    }

    public void PopulateShopItems(List<ShopItems> shopItems)
    {
        BootstrapSlots();
        int count = shopItems != null ? shopItems.Count : 0;

        if (count > runtimeSlots.Count && runtimeSlots.Count > 0 && slotContentParent != null)
        {
            ShopSlot template = runtimeSlots[0];
            while (runtimeSlots.Count < count)
            {
                ShopSlot clone = Instantiate(template, slotContentParent);
                clone.name = "ShopSlots (" + runtimeSlots.Count + ")";
                clone.SetShopManager(this);
                runtimeSlots.Add(clone);
            }
        }

        for (int i = 0; i < runtimeSlots.Count; i++)
        {
            ShopSlot slot = runtimeSlots[i];
            if (slot == null) continue;

            if (i < count && shopItems[i] != null && shopItems[i].itemSO != null)
            {
                ShopItems shopItem = shopItems[i];
                slot.Initialize(shopItem.itemSO, shopItem.price);
                slot.gameObject.SetActive(true);
            }
            else
            {
                slot.ClearSlot();
                slot.gameObject.SetActive(false);
            }
        }

        if (shopScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            shopScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void TryBuyItem(ItemSO itemSO, int price)
    {
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null || itemSO == null) return;

        if (inventoryManager.gold < price)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("NOT ENOUGH GOLD", "Need " + price + " gold for " + itemSO.itemName + ".");
            return;
        }

        if (!inventoryManager.HasSpaceForItem(itemSO))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("BAG TAB FULL", "No space left in your " + InventoryManager.ResolveCategory(itemSO) + " tab.");
            return;
        }

        inventoryManager.AddGold(-price);
        inventoryManager.AddItem(itemSO, 1, player != null ? player.position : Vector3.zero);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayCoinTransaction();
    }

    public void SellItem(ItemSO itemSO)
    {
        if (!CanSellHere || itemSO == null || itemSO.isQuestItem) return;
        ItemCategory c = InventoryManager.ResolveCategory(itemSO);
        if (c != ItemCategory.Material && c != ItemCategory.Weapon && c != ItemCategory.Gear) return;
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null) return;

        int value = itemSO.EffectiveSellPrice;
        if (value > 0)
            inventoryManager.AddGold(value);
    }

    public void FocusMerchantItem(ItemSO itemSO)
    {
        if (!isShopOpen || !CanSellHere || itemSO == null) return;
        SyncOwnedEquippableMerchantRows();
        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null || r.item != itemSO) continue;

            int maxSell = GetMaxSellableToday(r.item);
            if (maxSell <= 0)
            {
                lastSaleMessage = itemSO.itemName + " has reached today's buy limit or is empty in bag.";
                RefreshMerchantUI();
                return;
            }

            r.isChecked = true;
            if (r.selectedQty <= 0) r.selectedQty = 1;
            r.selectedQty = Mathf.Clamp(r.selectedQty, 1, maxSell);
            lastSaleMessage = "Selected " + r.selectedQty + "x " + itemSO.itemName + ". Adjust qty with +/- then press Sell Selected.";
            RefreshMerchantUI();
            return;
        }
    }

    // =========================================================================
    // MERCHANT OVERLAY UI (FITS SHOPPANEL 1320x820 WITH ZERO OVERFLOW)
    // =========================================================================

    private void ResetSelectionDefaults()
    {
        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null) continue;
            int maxSell = GetMaxSellableToday(r.item);
            r.isChecked = false;
            r.selectedQty = maxSell > 0 ? 1 : 0;
        }
    }

    private static bool CountsTowardDailyCap(ItemSO item)
    {
        return item != null && !item.IsEquippable;
    }

    private int GetMaxSellableToday(ItemSO item, MerchantRowUI excludeRowForBudget = null)
    {
        if (item == null || item.isQuestItem || item.isGold || item.EffectiveSellPrice <= 0)
            return 0;

        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        int owned = inventoryManager != null ? inventoryManager.GetItemQuantity(item) : 0;
        if (owned <= 0) return 0;

        // Weapons & Gear sell freely to Merchants WITHOUT counting toward the 20 G/day Global Material Cap!
        if (!CountsTowardDailyCap(item))
            return owned;

        GameCycleManager gcm = GameCycleManager.EnsureInstance();
        if (gcm.useGlobalMerchantGoldCap)
        {
            gcm.GetGlobalMerchantGoldBudget(out int remGold, out _, out _);
            int otherGold = 0;
            if (excludeRowForBudget != null)
            {
                for (int i = 0; i < merchantRows.Count; i++)
                {
                    MerchantRowUI other = merchantRows[i];
                    if (other == null || other == excludeRowForBudget || !other.isChecked || other.item == null) continue;
                    if (!CountsTowardDailyCap(other.item)) continue;
                    otherGold += Mathf.Max(0, other.selectedQty) * other.item.EffectiveSellPrice;
                }
            }
            int availGold = Mathf.Max(0, remGold - otherGold);
            int maxByGold = availGold / Mathf.Max(1, item.EffectiveSellPrice);
            return Mathf.Max(0, Mathf.Min(owned, maxByGold));
        }

        gcm.GetMerchantItemLimit(ActiveMerchantId, item, out int remaining, out _, out _);
        return Mathf.Max(0, Mathf.Min(owned, remaining));
    }

    private void EnsureMerchantOverlay()
    {
        if (merchantOverlayRoot != null) return;

        ApplyShopPanelAlignment();
        Transform hostParent = shopPanelRect != null ? (Transform)shopPanelRect : transform;

        TMP_FontAsset font = ResolveShopFont();
        Material outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");
        Sprite buttonSprite = ResolveTemplateButtonSprite();

        // Outer clipped root strictly inside ShopPanel's wooden frame (1320x820 -> 1216x724)
        merchantOverlayRoot = new GameObject("MerchantOverlay", typeof(RectTransform), typeof(RectMask2D));
        merchantOverlayRoot.transform.SetParent(hostParent, false);
        merchantOverlayRoot.layer = hostParent.gameObject.layer;

        RectTransform rootRt = merchantOverlayRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.offsetMin = new Vector2(52f, 48f);
        rootRt.offsetMax = new Vector2(-52f, -48f);
        rootRt.localScale = Vector3.one;

        // 1. Top Header Title (clear of top-right Gold pill & Close X)
        merchantTitleText = CreateLabel(
            merchantOverlayRoot.transform, "MerchantTitle", "MERCHANT", 40f,
            new Color(1.00f, 0.90f, 0.48f, 1f), TextAlignmentOptions.MidlineLeft, font, outlineMat);
        merchantTitleText.enableAutoSizing = true;
        merchantTitleText.fontSizeMin = 28f;
        merchantTitleText.fontSizeMax = 40f;
        merchantTitleText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform titleRt = merchantTitleText.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.offsetMin = new Vector2(12f, -66f);
        titleRt.offsetMax = new Vector2(-340f, -4f);

        // 2. Toolbar Strip: [ ] SELECT ALL (left) + Daily Reset Countdown (right)
        GameObject toolbarGo = CreateUiChild(merchantOverlayRoot.transform, "MerchantToolbar");
        RectTransform tbRt = toolbarGo.GetComponent<RectTransform>();
        tbRt.anchorMin = new Vector2(0f, 1f);
        tbRt.anchorMax = new Vector2(1f, 1f);
        tbRt.pivot = new Vector2(0.5f, 1f);
        tbRt.offsetMin = new Vector2(12f, -124f);
        tbRt.offsetMax = new Vector2(-12f, -72f);

        GameObject saToggleGo = CreateUiChild(toolbarGo.transform, "SelectAllButton");
        RectTransform saTogRt = saToggleGo.GetComponent<RectTransform>();
        saTogRt.anchorMin = new Vector2(0f, 0.5f);
        saTogRt.anchorMax = new Vector2(0f, 0.5f);
        saTogRt.pivot = new Vector2(0f, 0.5f);
        saTogRt.anchoredPosition = new Vector2(0f, 0f);
        saTogRt.sizeDelta = new Vector2(236f, 44f);
        Image saHitBg = saToggleGo.AddComponent<Image>();
        saHitBg.color = new Color(0.14f, 0.17f, 0.22f, 0.72f);
        selectAllButton = saToggleGo.AddComponent<Button>();
        selectAllButton.targetGraphic = saHitBg;
        selectAllButton.onClick.AddListener(OnSelectAllClicked);

        selectAllCheckFill = BuildCheckboxVisual(saToggleGo.transform, new Vector2(8f, 0f), 30f);

        TMP_Text saLbl = CreateLabel(
            saToggleGo.transform, "Label", "SELECT ALL", 23f,
            Color.white, TextAlignmentOptions.MidlineLeft, font, outlineMat);
        saLbl.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform saLblRt = saLbl.rectTransform;
        saLblRt.anchorMin = Vector2.zero;
        saLblRt.anchorMax = Vector2.one;
        saLblRt.offsetMin = new Vector2(48f, 2f);
        saLblRt.offsetMax = new Vector2(-8f, -2f);

        refreshTimerText = CreateLabel(
            toolbarGo.transform, "RefreshTimer", "LIMITS RESET IN 24H 00M", 22f,
            new Color(0.76f, 0.90f, 1.00f, 1f), TextAlignmentOptions.MidlineRight, font, null);
        refreshTimerText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform rtRt = refreshTimerText.rectTransform;
        rtRt.anchorMin = new Vector2(0.45f, 0f);
        rtRt.anchorMax = new Vector2(1f, 1f);
        rtRt.offsetMin = new Vector2(8f, 2f);
        rtRt.offsetMax = new Vector2(-6f, -2f);

        // 3. Scrollable Dark Buyback Box with authentic 9-sliced riveted steel border
        GameObject ratesBox = CreateUiChild(merchantOverlayRoot.transform, "BuybackBox");
        RectTransform boxRt = ratesBox.GetComponent<RectTransform>();
        boxRt.anchorMin = Vector2.zero;
        boxRt.anchorMax = Vector2.one;
        boxRt.offsetMin = new Vector2(12f, 146f);
        boxRt.offsetMax = new Vector2(-12f, -132f);
        Image boxBg = ratesBox.AddComponent<Image>();
        boxBg.raycastTarget = false;

        Transform buybackInsetSrc = shopPanelRect != null ? shopPanelRect.Find("ItemPanel") : null;
        Image buybackFrameSrc = buybackInsetSrc != null ? buybackInsetSrc.GetComponent<Image>() : null;
        if (buybackFrameSrc != null && buybackFrameSrc.sprite != null)
        {
            boxBg.sprite = buybackFrameSrc.sprite;
            boxBg.type = buybackFrameSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : buybackFrameSrc.type;
            boxBg.pixelsPerUnitMultiplier = buybackFrameSrc.pixelsPerUnitMultiplier > 0.01f ? buybackFrameSrc.pixelsPerUnitMultiplier : 2.2f;
            boxBg.color = new Color(0.86f, 0.90f, 0.96f, 1f);
        }
        else
        {
            boxBg.color = new Color(0.10f, 0.12f, 0.16f, 0.88f);
            Outline boxOutline = ratesBox.AddComponent<Outline>();
            boxOutline.effectColor = new Color(0.40f, 0.44f, 0.52f, 0.7f);
            boxOutline.effectDistance = new Vector2(2f, -2f);
        }

        // Pinned Column Header Bar strictly inset inside the riveted steel border
        GameObject colHeader = CreateUiChild(ratesBox.transform, "ColumnHeader");
        RectTransform chRt = colHeader.GetComponent<RectTransform>();
        chRt.anchorMin = new Vector2(0f, 1f);
        chRt.anchorMax = new Vector2(1f, 1f);
        chRt.pivot = new Vector2(0.5f, 1f);
        chRt.offsetMin = new Vector2(18f, -52f);
        chRt.offsetMax = new Vector2(-18f, -16f);
        Image chBg = colHeader.AddComponent<Image>();
        chBg.color = new Color(0.16f, 0.19f, 0.25f, 0.92f);
        chBg.raycastTarget = false;

        Color hdrCol = new Color(1.00f, 0.86f, 0.44f, 1f);
        AddHeaderLabel(colHeader.transform, "SEL",      12f,  52f, hdrCol, TextAlignmentOptions.Center, font);
        AddHeaderLabel(colHeader.transform, "ITEM",    134f, 200f, hdrCol, TextAlignmentOptions.MidlineLeft, font);
        AddHeaderLabel(colHeader.transform, "IN BAG",  346f, 120f, hdrCol, TextAlignmentOptions.Center, font);
        AddHeaderLabel(colHeader.transform, "LIMIT",   474f, 140f, hdrCol, TextAlignmentOptions.Center, font);
        AddHeaderLabel(colHeader.transform, "RATE",    622f,  96f, hdrCol, TextAlignmentOptions.Center, font);
        AddHeaderLabel(colHeader.transform, "QTY",     730f, 224f, hdrCol, TextAlignmentOptions.Center, font);
        AddHeaderLabel(colHeader.transform, "TOTAL",   968f, 160f, hdrCol, TextAlignmentOptions.MidlineRight, font);

        // ScrollRect + RectMask2D Viewport strictly inside the steel border
        GameObject scrollGo = CreateUiChild(ratesBox.transform, "BuybackScrollRect");
        RectTransform scRt = scrollGo.GetComponent<RectTransform>();
        scRt.anchorMin = Vector2.zero;
        scRt.anchorMax = Vector2.one;
        scRt.offsetMin = new Vector2(16f, 16f);
        scRt.offsetMax = new Vector2(-16f, -56f);
        ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 28f;

        GameObject viewportGo = CreateUiChild(scrollGo.transform, "Viewport");
        RectTransform vpRt = viewportGo.GetComponent<RectTransform>();
        StretchFull(vpRt, 0f, 0f);
        Image vpHit = viewportGo.AddComponent<Image>();
        vpHit.color = new Color(0f, 0f, 0f, 0f);
        viewportGo.AddComponent<RectMask2D>();
        sr.viewport = vpRt;

        GameObject contentGo = CreateUiChild(viewportGo.transform, "Content");
        RectTransform cntRt = contentGo.GetComponent<RectTransform>();
        cntRt.anchorMin = new Vector2(0f, 1f);
        cntRt.anchorMax = new Vector2(1f, 1f);
        cntRt.pivot = new Vector2(0.5f, 1f);
        cntRt.offsetMin = Vector2.zero;
        cntRt.offsetMax = Vector2.zero;

        VerticalLayoutGroup vlg = contentGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 8, 8);
        vlg.spacing = 10f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = contentGo.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = cntRt;

        merchantListContent = contentGo.transform;
        cachedMerchantFont = font;
        cachedMerchantOutline = outlineMat;

        List<ItemSO> catalog = ResolveBuybackMaterials();
        merchantRows.Clear();
        for (int i = 0; i < catalog.Count; i++)
        {
            if (catalog[i] == null) continue;
            merchantRows.Add(CreateMerchantRow(contentGo.transform, catalog[i], font, outlineMat));
        }

        // 4. Dedicated Status Strip (14px below dark box, 14px above bottom button - zero overlap)
        GameObject statusStrip = CreateUiChild(merchantOverlayRoot.transform, "StatusStrip");
        RectTransform ssRt = statusStrip.GetComponent<RectTransform>();
        ssRt.anchorMin = new Vector2(0f, 0f);
        ssRt.anchorMax = new Vector2(1f, 0f);
        ssRt.pivot = new Vector2(0.5f, 0f);
        ssRt.offsetMin = new Vector2(12f, 88f);
        ssRt.offsetMax = new Vector2(-12f, 134f);

        merchantStatusText = CreateLabel(
            statusStrip.transform, "StatusText",
            "Quest items are always protected.",
            22f, new Color(0.74f, 0.94f, 0.80f, 1f), TextAlignmentOptions.MidlineLeft, font, null);
        merchantStatusText.enableAutoSizing = true;
        merchantStatusText.fontSizeMin = 16f;
        merchantStatusText.fontSizeMax = 22f;
        merchantStatusText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform msRt = merchantStatusText.rectTransform;
        msRt.anchorMin = new Vector2(0f, 0f);
        msRt.anchorMax = new Vector2(0.62f, 1f);
        msRt.offsetMin = new Vector2(6f, 2f);
        msRt.offsetMax = new Vector2(-8f, -2f);

        selectedTotalText = CreateLabel(
            statusStrip.transform, "SelectedTotal",
            "SELECTED: +0G",
            25f, new Color(1.00f, 0.88f, 0.36f, 1f), TextAlignmentOptions.MidlineRight, font, outlineMat);
        selectedTotalText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform stRt = selectedTotalText.rectTransform;
        stRt.anchorMin = new Vector2(0.62f, 0f);
        stRt.anchorMax = new Vector2(1f, 1f);
        stRt.offsetMin = new Vector2(8f, 2f);
        stRt.offsetMax = new Vector2(-6f, -2f);

        // 5. Bottom SELL SELECTED Button
        GameObject sellGo = CreateUiChild(merchantOverlayRoot.transform, "SellSelectedButton");
        RectTransform sgRt = sellGo.GetComponent<RectTransform>();
        sgRt.anchorMin = new Vector2(0.5f, 0f);
        sgRt.anchorMax = new Vector2(0.5f, 0f);
        sgRt.pivot = new Vector2(0.5f, 0f);
        sgRt.anchoredPosition = new Vector2(0f, 10f);
        sgRt.sizeDelta = new Vector2(440f, 66f);

        Image sellBg = sellGo.AddComponent<Image>();
        if (buttonSprite != null)
        {
            sellBg.sprite = buttonSprite;
            sellBg.type = buttonSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            sellBg.pixelsPerUnitMultiplier = 3.6f;
            sellBg.color = new Color(1.00f, 0.90f, 0.56f, 1f);
        }
        else
        {
            sellBg.color = new Color(0.76f, 0.58f, 0.22f, 1f);
        }

        sellSelectedButton = sellGo.AddComponent<Button>();
        sellSelectedButton.targetGraphic = sellBg;
        sellSelectedButton.onClick.AddListener(OnSellSelectedButtonClicked);

        sellSelectedButtonLabel = CreateLabel(
            sellGo.transform, "Label", "SELL SELECTED", 28f,
            new Color(1f, 0.98f, 0.90f, 1f), TextAlignmentOptions.Center, font, outlineMat);
        StretchFull(sellSelectedButtonLabel.rectTransform, 16f, 6f);

        // 6. Confirmation Modal Overlay (strictly inside merchantOverlayRoot)
        BuildConfirmModal(font, outlineMat, buttonSprite);
    }

    private MerchantRowUI CreateMerchantRow(Transform parent, ItemSO mat, TMP_FontAsset font, Material outlineMat)
    {
        GameObject rowGo = CreateUiChild(parent, "MerchantRow_" + mat.itemName);
        MerchantRowUI ui = new MerchantRowUI { item = mat, rowRoot = rowGo, isEquippableNoCap = mat.IsEquippable };
        LayoutElement le = rowGo.AddComponent<LayoutElement>();
        le.preferredHeight = 92f;
        le.minHeight = 92f;

        ui.rowBg = rowGo.AddComponent<Image>();
        ui.rowBg.color = RowNormalBg;
        ui.rowBg.raycastTarget = false;

        // Checkbox Button (x=12..60)
        GameObject chkGo = CreateUiChild(rowGo.transform, "CheckButton");
        RectTransform chkRt = chkGo.GetComponent<RectTransform>();
        chkRt.anchorMin = new Vector2(0f, 0.5f);
        chkRt.anchorMax = new Vector2(0f, 0.5f);
        chkRt.pivot = new Vector2(0f, 0.5f);
        chkRt.anchoredPosition = new Vector2(14f, 0f);
        chkRt.sizeDelta = new Vector2(44f, 44f);
        Image chkHit = chkGo.AddComponent<Image>();
        chkHit.color = new Color(0f, 0f, 0f, 0f);
        ui.checkBtn = chkGo.AddComponent<Button>();
        ui.checkBtn.targetGraphic = chkHit;
        ui.checkFill = BuildCheckboxVisual(chkGo.transform, new Vector2(4f, 0f), 36f);
        ui.checkBtn.onClick.AddListener(() => OnRowCheckboxClicked(ui));

        // Icon (x=68..122)
        GameObject icGo = CreateUiChild(rowGo.transform, "Icon");
        RectTransform icRt = icGo.GetComponent<RectTransform>();
        icRt.anchorMin = new Vector2(0f, 0.5f);
        icRt.anchorMax = new Vector2(0f, 0.5f);
        icRt.pivot = new Vector2(0f, 0.5f);
        icRt.anchoredPosition = new Vector2(70f, 0f);
        icRt.sizeDelta = new Vector2(54f, 54f);
        Image icImg = icGo.AddComponent<Image>();
        icImg.sprite = mat.icon;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        // Name (x=134..334)
        TMP_Text nameTxt = CreateLabel(
            rowGo.transform, "Name", mat.itemName.ToUpperInvariant(), 23f,
            mat.IsEquippable ? mat.GetRarityColor() : Color.white, TextAlignmentOptions.MidlineLeft, font, outlineMat);
        nameTxt.enableAutoSizing = true;
        nameTxt.fontSizeMin = 18f;
        nameTxt.fontSizeMax = 25f;
        nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(nameTxt.rectTransform, 134f, 200f, 56f);

        // In Bag (x=346..466)
        ui.bagText = CreateLabel(
            rowGo.transform, "InBag", "BAG: 0", 22f,
            new Color(0.80f, 0.86f, 0.92f, 1f), TextAlignmentOptions.Center, font, null);
        ui.bagText.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(ui.bagText.rectTransform, 346f, 120f, 50f);

        // Daily Limit (x=474..614)
        ui.limitText = CreateLabel(
            rowGo.transform, "DailyLimit", "LEFT: 0/0", 22f,
            new Color(0.58f, 0.94f, 1.00f, 1f), TextAlignmentOptions.Center, font, null);
        ui.limitText.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(ui.limitText.rectTransform, 474f, 140f, 50f);

        // Unit Price (x=622..718)
        ui.rateText = CreateLabel(
            rowGo.transform, "Rate", mat.EffectiveSellPrice + "G", 25f,
            new Color(1.00f, 0.86f, 0.34f, 1f), TextAlignmentOptions.Center, font, outlineMat);
        ui.rateText.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(ui.rateText.rectTransform, 622f, 96f, 50f);

        // [-] Button (x=730..780)
        ui.minusBtn = BuildQtyStepButton(rowGo.transform, "MinusBtn", "-", 730f, 50f, font, outlineMat);
        ui.minusBtn.onClick.AddListener(() => AdjustRowQty(ui, -1));

        // Digit Input Box (x=790..892)
        ui.qtyInput = BuildQtyInputBox(rowGo.transform, "QtyInput", 790f, 102f, font);
        ui.qtyInput.onValueChanged.AddListener(val => OnRowQtyInputChanged(ui, val));
        ui.qtyInput.onEndEdit.AddListener(val => OnRowQtyInputEndEdit(ui, val));

        // [+] Button (x=902..952)
        ui.plusBtn = BuildQtyStepButton(rowGo.transform, "PlusBtn", "+", 902f, 50f, font, outlineMat);
        ui.plusBtn.onClick.AddListener(() => AdjustRowQty(ui, 1));

        // Subtotal (x=968..1140)
        ui.subtotalText = CreateLabel(
            rowGo.transform, "Subtotal", "0G", 25f,
            new Color(0.72f, 0.76f, 0.82f, 1f), TextAlignmentOptions.MidlineRight, font, outlineMat);
        ui.subtotalText.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(ui.subtotalText.rectTransform, 968f, 172f, 52f);

        return ui;
    }

    private void BuildConfirmModal(TMP_FontAsset font, Material outlineMat, Sprite buttonSprite)
    {
        confirmModalRoot = CreateUiChild(merchantOverlayRoot.transform, "ConfirmSaleModal");
        StretchFull(confirmModalRoot.GetComponent<RectTransform>(), 0f, 0f);
        Image dim = confirmModalRoot.AddComponent<Image>();
        dim.color = new Color(0.04f, 0.05f, 0.08f, 0.76f);
        dim.raycastTarget = true;

        GameObject dialog = CreateUiChild(confirmModalRoot.transform, "DialogCard");
        RectTransform dRt = dialog.GetComponent<RectTransform>();
        dRt.anchorMin = new Vector2(0.5f, 0.5f);
        dRt.anchorMax = new Vector2(0.5f, 0.5f);
        dRt.pivot = new Vector2(0.5f, 0.5f);
        dRt.sizeDelta = new Vector2(720f, 456f);

        // Solid dark slate core backing behind medieval frame
        Image dBg = dialog.AddComponent<Image>();
        dBg.color = new Color(0.10f, 0.12f, 0.17f, 0.98f);

        // Clone authentic 9-sliced medieval wooden/iron border from ShopPanel
        Image shopFrameSrc = shopPanelRect != null ? shopPanelRect.GetComponent<Image>() : null;
        GameObject frameGo = CreateUiChild(dialog.transform, "ConfirmMedievalFrame");
        StretchFull(frameGo.GetComponent<RectTransform>(), 0f, 0f);
        Image frameImg = frameGo.AddComponent<Image>();
        frameImg.raycastTarget = false;
        if (shopFrameSrc != null && shopFrameSrc.sprite != null)
        {
            frameImg.sprite = shopFrameSrc.sprite;
            frameImg.type = shopFrameSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : shopFrameSrc.type;
            frameImg.pixelsPerUnitMultiplier = shopFrameSrc.pixelsPerUnitMultiplier > 0.01f ? shopFrameSrc.pixelsPerUnitMultiplier : 2.2f;
            frameImg.color = Color.white;
        }
        else
        {
            frameImg.color = new Color(0.14f, 0.17f, 0.22f, 0.98f);
            Outline dOut = frameGo.AddComponent<Outline>();
            dOut.effectColor = new Color(0.86f, 0.68f, 0.30f, 0.95f);
            dOut.effectDistance = new Vector2(4f, -4f);
        }

        // Inner riveted slate plate cleanly inset inside the wooden frame
        Transform itemPanelTf = shopPanelRect != null ? shopPanelRect.Find("ItemPanel") : null;
        Image insetSrc = itemPanelTf != null ? itemPanelTf.GetComponent<Image>() : null;
        GameObject innerPlate = CreateUiChild(dialog.transform, "ConfirmInnerPlate");
        StretchFull(innerPlate.GetComponent<RectTransform>(), 34f, 34f);
        Image innerImg = innerPlate.AddComponent<Image>();
        innerImg.raycastTarget = false;
        if (insetSrc != null && insetSrc.sprite != null)
        {
            innerImg.sprite = insetSrc.sprite;
            innerImg.type = insetSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : insetSrc.type;
            innerImg.pixelsPerUnitMultiplier = insetSrc.pixelsPerUnitMultiplier > 0.01f ? insetSrc.pixelsPerUnitMultiplier : 2.2f;
            innerImg.color = new Color(0.86f, 0.90f, 0.96f, 1f);
        }
        else
        {
            innerImg.color = new Color(0.13f, 0.16f, 0.21f, 0.96f);
        }

        TMP_Text title = CreateLabel(
            innerPlate.transform, "ConfirmTitle", "CONFIRM SALE", 34f,
            new Color(1.00f, 0.88f, 0.42f, 1f), TextAlignmentOptions.Center, font, outlineMat);
        RectTransform tRt = title.rectTransform;
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0.5f, 1f);
        tRt.offsetMin = new Vector2(24f, -66f);
        tRt.offsetMax = new Vector2(-24f, -16f);

        confirmBodyText = CreateLabel(
            innerPlate.transform, "ConfirmBody", "", 23f,
            new Color(0.94f, 0.96f, 0.98f, 1f), TextAlignmentOptions.Center, font, null);
        confirmBodyText.textWrappingMode = TextWrappingModes.Normal;
        confirmBodyText.enableAutoSizing = true;
        confirmBodyText.fontSizeMin = 17f;
        confirmBodyText.fontSizeMax = 24f;
        RectTransform bRt = confirmBodyText.rectTransform;
        bRt.anchorMin = Vector2.zero;
        bRt.anchorMax = Vector2.one;
        bRt.offsetMin = new Vector2(36f, 96f);
        bRt.offsetMax = new Vector2(-36f, -72f);

        // Cancel button (left)
        GameObject cancelGo = CreateUiChild(innerPlate.transform, "CancelSellBtn");
        RectTransform cRt = cancelGo.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0f);
        cRt.anchorMax = new Vector2(0.5f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(-132f, 22f);
        cRt.sizeDelta = new Vector2(224f, 58f);
        Image cImg = cancelGo.AddComponent<Image>();
        if (buttonSprite != null)
        {
            cImg.sprite = buttonSprite;
            cImg.type = buttonSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            cImg.pixelsPerUnitMultiplier = 3.6f;
            cImg.color = Color.white;
        }
        else
        {
            cImg.color = new Color(0.32f, 0.36f, 0.42f, 1f);
        }
        confirmCancelBtn = cancelGo.AddComponent<Button>();
        confirmCancelBtn.targetGraphic = cImg;
        confirmCancelBtn.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); HideConfirmModal(); });
        TMP_Text cLbl = CreateLabel(cancelGo.transform, "Label", "CANCEL", 24f, Color.white, TextAlignmentOptions.Center, font, outlineMat);
        StretchFull(cLbl.rectTransform, 8f, 4f);

        // Confirm Sell button (right)
        GameObject okGo = CreateUiChild(innerPlate.transform, "ConfirmSellBtn");
        RectTransform okRt = okGo.GetComponent<RectTransform>();
        okRt.anchorMin = new Vector2(0.5f, 0f);
        okRt.anchorMax = new Vector2(0.5f, 0f);
        okRt.pivot = new Vector2(0.5f, 0f);
        okRt.anchoredPosition = new Vector2(132f, 22f);
        okRt.sizeDelta = new Vector2(224f, 58f);
        Image okImg = okGo.AddComponent<Image>();
        if (buttonSprite != null)
        {
            okImg.sprite = buttonSprite;
            okImg.type = buttonSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            okImg.pixelsPerUnitMultiplier = 3.6f;
            okImg.color = new Color(0.64f, 0.94f, 0.66f, 1f);
        }
        else
        {
            okImg.color = new Color(0.28f, 0.62f, 0.36f, 1f);
        }
        confirmSellBtn = okGo.AddComponent<Button>();
        confirmSellBtn.targetGraphic = okImg;
        confirmSellBtn.onClick.AddListener(ExecuteConfirmedSale);
        TMP_Text okLbl = CreateLabel(okGo.transform, "Label", "CONFIRM SALE", 24f, Color.white, TextAlignmentOptions.Center, font, outlineMat);
        StretchFull(okLbl.rectTransform, 8f, 4f);

        confirmModalRoot.SetActive(false);
    }

    private void OnSelectAllClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        bool anyEligibleUnchecked = false;
        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null) continue;
            if (GetMaxSellableToday(r.item) > 0 && !r.isChecked)
            {
                anyEligibleUnchecked = true;
                break;
            }
        }

        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null) continue;
            if (!anyEligibleUnchecked)
            {
                r.isChecked = false;
                continue;
            }
            int maxSell = GetMaxSellableToday(r.item, r);
            if (maxSell > 0)
            {
                r.isChecked = true;
                if (r.selectedQty <= 0) r.selectedQty = maxSell;
                r.selectedQty = Mathf.Clamp(r.selectedQty, 1, maxSell);
            }
            else
            {
                r.isChecked = false;
                r.selectedQty = 0;
            }
        }

        RefreshMerchantUI();
    }

    private void OnRowCheckboxClicked(MerchantRowUI row)
    {
        if (row == null) return;
        int maxSell = GetMaxSellableToday(row.item, row);
        if (maxSell <= 0) { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny(); return; }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        row.isChecked = !row.isChecked;
        if (row.isChecked && row.selectedQty <= 0)
            row.selectedQty = 1;
        row.selectedQty = Mathf.Clamp(row.selectedQty, 0, maxSell);
        RefreshMerchantUI();
    }

    private void AdjustRowQty(MerchantRowUI row, int delta)
    {
        if (row == null) return;
        int maxSell = GetMaxSellableToday(row.item, row);
        if (maxSell <= 0) { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny(); return; }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        int next = Mathf.Clamp(row.selectedQty + delta, 0, maxSell);
        row.selectedQty = next;
        row.isChecked = next > 0;
        RefreshMerchantUI();
    }

    private void OnRowQtyInputChanged(MerchantRowUI row, string rawText)
    {
        if (row == null || row.qtyInput == null) return;
        int maxSell = GetMaxSellableToday(row.item, row);
        if (maxSell <= 0)
        {
            row.selectedQty = 0;
            row.isChecked = false;
            return;
        }

        if (string.IsNullOrEmpty(rawText))
        {
            row.selectedQty = 0;
            row.isChecked = false;
            UpdateRowSubtotalAndTotalsOnly();
            return;
        }

        if (!int.TryParse(rawText, out int parsed))
            parsed = 0;

        int clamped = Mathf.Clamp(parsed, 0, maxSell);
        row.selectedQty = clamped;
        row.isChecked = clamped > 0;
        if (parsed != clamped)
            row.qtyInput.SetTextWithoutNotify(clamped.ToString());

        UpdateRowSubtotalAndTotalsOnly();
    }

    private void OnRowQtyInputEndEdit(MerchantRowUI row, string rawText)
    {
        if (row == null) return;
        int maxSell = GetMaxSellableToday(row.item, row);
        if (maxSell <= 0)
        {
            row.selectedQty = 0;
            row.isChecked = false;
        }
        else if (!int.TryParse(rawText, out int parsed) || parsed <= 0)
        {
            row.selectedQty = 0;
            row.isChecked = false;
        }
        else
        {
            row.selectedQty = Mathf.Clamp(parsed, 1, maxSell);
            row.isChecked = true;
        }

        RefreshMerchantUI();
    }

    private List<PendingSaleEntry> GatherPendingSales(out int totalItems, out int totalGold)
    {
        totalItems = 0;
        totalGold = 0;
        var list = new List<PendingSaleEntry>();

        GameCycleManager gcm = GameCycleManager.EnsureInstance();
        int globalRem = int.MaxValue;
        if (gcm.useGlobalMerchantGoldCap)
            gcm.GetGlobalMerchantGoldBudget(out globalRem, out _, out _);

        int cappedGoldUsed = 0;
        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null || !r.isChecked || r.item == null) continue;

            int maxSell = GetMaxSellableToday(r.item);
            int unitPrice = Mathf.Max(1, r.item.EffectiveSellPrice);
            bool usesCap = gcm.useGlobalMerchantGoldCap && CountsTowardDailyCap(r.item);
            if (usesCap)
                maxSell = Mathf.Min(maxSell, Mathf.Max(0, globalRem - cappedGoldUsed) / unitPrice);

            int qty = Mathf.Clamp(r.selectedQty, 0, maxSell);
            if (qty <= 0) continue;

            int sub = qty * unitPrice;
            if (usesCap) cappedGoldUsed += sub;
            list.Add(new PendingSaleEntry { item = r.item, qty = qty, subtotalGold = sub });
            totalItems += qty;
            totalGold += sub;
        }

        return list;
    }

    private void OnSellSelectedButtonClicked()
    {
        List<PendingSaleEntry> pending = GatherPendingSales(out int totalItems, out int totalGold);
        if (pending.Count == 0 || totalItems <= 0 || totalGold <= 0) { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny(); return; }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Sell the following items to " + (string.IsNullOrWhiteSpace(ActiveMerchantName) ? "this Merchant" : ActiveMerchantName) + "?");
        sb.AppendLine();
        for (int i = 0; i < pending.Count; i++)
        {
            PendingSaleEntry e = pending[i];
            sb.AppendLine("  " + e.qty + "x " + e.item.itemName + "  (+" + e.subtotalGold + "g)");
        }
        sb.AppendLine();
        sb.Append("TOTAL: +" + totalGold + " GOLD  (" + totalItems + (totalItems == 1 ? " item)" : " items)"));

        if (confirmBodyText != null) confirmBodyText.text = sb.ToString();
        if (confirmModalRoot != null)
        {
            confirmModalRoot.transform.SetAsLastSibling();
            confirmModalRoot.SetActive(true);
        }
    }

    private void HideConfirmModal()
    {
        if (confirmModalRoot != null)
            confirmModalRoot.SetActive(false);
    }

    private void ExecuteConfirmedSale()
    {
        HideConfirmModal();

        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventoryManager == null) return;

        GameCycleManager gcm = GameCycleManager.EnsureInstance();
        List<PendingSaleEntry> pending = GatherPendingSales(out _, out _);

        int soldItemsTotal = 0;
        int earnedGoldTotal = 0;
        for (int i = 0; i < pending.Count; i++)
        {
            PendingSaleEntry e = pending[i];
            if (inventoryManager.TrySellItemQuantity(e.item, e.qty, out int earned))
            {
                if (CountsTowardDailyCap(e.item))
                    gcm.RecordMerchantItemSold(ActiveMerchantId, e.item, e.qty);
                soldItemsTotal += e.qty;
                earnedGoldTotal += earned;
            }
        }

        if (soldItemsTotal > 0)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayCoinTransaction();
            lastSaleMessage = "Sold " + soldItemsTotal + " item(s) for +" + earnedGoldTotal + " Gold!";
            GameToastUI.Show("SALE COMPLETE", lastSaleMessage);
        }
        else
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            lastSaleMessage = "Nothing could be sold (check bag count or daily limit).";
        }

        ResetSelectionDefaults();
        RefreshMerchantUI();
    }

    private void SyncOwnedEquippableMerchantRows()
    {
        if (merchantListContent == null || inventoryManager == null) return;
        List<ItemSO> ownedEquip = inventoryManager.GetDistinctOwnedEquippables();

        // Ensure a row exists for each owned unequipped Weapon / Gear
        for (int i = 0; i < ownedEquip.Count; i++)
        {
            ItemSO eq = ownedEquip[i];
            if (eq == null || eq.EffectiveSellPrice <= 0) continue;
            bool exists = false;
            for (int r = 0; r < merchantRows.Count; r++)
            {
                if (merchantRows[r] != null && merchantRows[r].item == eq) { exists = true; break; }
            }
            if (!exists)
                merchantRows.Add(CreateMerchantRow(merchantListContent, eq, cachedMerchantFont, cachedMerchantOutline));
        }

        // Hide equippable rows once sold out (owned == 0) so the list stays clean
        for (int r = 0; r < merchantRows.Count; r++)
        {
            MerchantRowUI row = merchantRows[r];
            if (row == null || !row.isEquippableNoCap || row.rowRoot == null) continue;
            int owned = inventoryManager.GetItemQuantity(row.item);
            row.rowRoot.SetActive(owned > 0);
        }
    }

    private void RefreshMerchantUI()
    {
        if (merchantOverlayRoot == null) return;

        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        SyncOwnedEquippableMerchantRows();
        GameCycleManager gcm = GameCycleManager.EnsureInstance();

        if (merchantTitleText != null)
        {
            merchantTitleText.text = string.IsNullOrWhiteSpace(ActiveMerchantName)
                ? "MERCHANT"
                : "MERCHANT  -  " + ActiveMerchantName.ToUpperInvariant();
        }

        int eligibleCount = 0;
        int checkedEligibleCount = 0;

        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null || r.item == null) continue;

            int owned = inventoryManager != null ? inventoryManager.GetItemQuantity(r.item) : 0;
            gcm.GetMerchantItemLimit(ActiveMerchantId, r.item, out int remaining, out int dailyLimit, out _);
            int maxSell = Mathf.Max(0, Mathf.Min(owned, remaining));

            if (maxSell > 0)
            {
                eligibleCount++;
                if (r.isChecked) checkedEligibleCount++;
                r.selectedQty = Mathf.Clamp(r.selectedQty, 0, maxSell);
            }
            else
            {
                r.isChecked = false;
                r.selectedQty = 0;
            }

            bool canInteract = maxSell > 0;
            if (r.rowBg != null)
                r.rowBg.color = !canInteract ? RowSoldOutBg : (r.isChecked ? RowSelectedBg : RowNormalBg);

            if (r.bagText != null)
            {
                r.bagText.text = "BAG: " + owned;
                r.bagText.color = owned > 0
                    ? new Color(0.84f, 0.94f, 0.88f, 1f)
                    : new Color(0.55f, 0.58f, 0.64f, 0.85f);
            }

            if (r.limitText != null)
            {
                if (!CountsTowardDailyCap(r.item))
                {
                    r.limitText.text = "NO CAP";
                    r.limitText.color = new Color(0.45f, 0.94f, 0.58f, 1f);
                }
                else if (gcm.useGlobalMerchantGoldCap)
                {
                    r.limitText.text = remaining > 0 ? ("UP TO " + remaining) : "CAP 0G";
                    r.limitText.color = remaining > 0
                        ? new Color(0.56f, 0.92f, 1.00f, 1f)
                        : new Color(0.62f, 0.64f, 0.70f, 0.85f);
                }
                else
                {
                    r.limitText.text = remaining > 0
                        ? "LEFT: " + remaining + "/" + dailyLimit
                        : "MAXED 0/" + dailyLimit;
                    r.limitText.color = remaining > 0
                        ? new Color(0.56f, 0.92f, 1.00f, 1f)
                        : new Color(1.00f, 0.46f, 0.44f, 1f);
                }
            }

            if (r.checkBtn != null) r.checkBtn.interactable = canInteract;
            if (r.checkFill != null) r.checkFill.enabled = canInteract && r.isChecked;
            if (r.minusBtn != null) r.minusBtn.interactable = canInteract && r.selectedQty > 0;
            int rowBudgetMax = GetMaxSellableToday(r.item, r);
            if (r.plusBtn != null) r.plusBtn.interactable = canInteract && r.selectedQty < rowBudgetMax;
            if (r.qtyInput != null)
            {
                r.qtyInput.interactable = canInteract;
                r.qtyInput.SetTextWithoutNotify(r.selectedQty.ToString());
            }
        }

        if (selectAllButton != null)
            selectAllButton.interactable = eligibleCount > 0;
        if (selectAllCheckFill != null)
            selectAllCheckFill.enabled = eligibleCount > 0 && checkedEligibleCount == eligibleCount;

        UpdateRowSubtotalAndTotalsOnly();
        UpdateRefreshTimerLabel();

        if (merchantStatusText != null)
        {
            merchantStatusText.text = string.IsNullOrEmpty(lastSaleMessage)
                ? "Select items with checkboxes & +/- (quest items protected)."
                : lastSaleMessage;
        }
    }

    private void UpdateRowSubtotalAndTotalsOnly()
    {
        int totalItems = 0;
        int totalGold = 0;

        for (int i = 0; i < merchantRows.Count; i++)
        {
            MerchantRowUI r = merchantRows[i];
            if (r == null || r.item == null) continue;
            int maxSell = GetMaxSellableToday(r.item);
            int qty = Mathf.Clamp(r.selectedQty, 0, maxSell);
            int sub = qty * r.item.EffectiveSellPrice;

            if (r.checkFill != null) r.checkFill.enabled = maxSell > 0 && r.isChecked;
            if (r.subtotalText != null)
            {
                if (r.isChecked && qty > 0)
                {
                    r.subtotalText.text = "+" + sub + "G";
                    r.subtotalText.color = new Color(1.00f, 0.88f, 0.36f, 1f);
                }
                else
                {
                    r.subtotalText.text = "0G";
                    r.subtotalText.color = new Color(0.56f, 0.60f, 0.66f, 0.85f);
                }
            }

            if (r.isChecked && qty > 0)
            {
                totalItems += qty;
                totalGold += sub;
            }
        }

        if (selectedTotalText != null)
            selectedTotalText.text = "SELECTED: +" + totalGold + "G";

        if (sellSelectedButton != null)
            sellSelectedButton.interactable = totalItems > 0 && totalGold > 0;

        if (sellSelectedButtonLabel != null)
        {
            sellSelectedButtonLabel.text = totalItems > 0
                ? "SELL SELECTED  (+" + totalGold + "G)"
                : "SELECT ITEMS TO SELL";
        }
    }

    private void UpdateRefreshTimerLabel()
    {
        if (refreshTimerText == null) return;
        GameCycleManager gcm = GameCycleManager.EnsureInstance();
        if (gcm.useGlobalMerchantGoldCap)
        {
            gcm.GetGlobalMerchantGoldBudget(out int remG, out int capG, out _);
            refreshTimerText.text = "GLOBAL CAP: " + remG + "/" + capG + "G  |  RESETS " + gcm.GetFormattedTimeUntilRefresh();
            refreshTimerText.color = remG <= 0
                ? new Color(1.00f, 0.42f, 0.40f, 1f)
                : new Color(0.76f, 0.90f, 1.00f, 1f);
        }
        else
        {
            refreshTimerText.text = "LIMITS RESET IN " + gcm.GetFormattedTimeUntilRefresh();
        }
    }

    private List<ItemSO> ResolveBuybackMaterials()
    {
        var result = new List<ItemSO>();
        if (buybackMaterials != null)
        {
            for (int i = 0; i < buybackMaterials.Length; i++)
            {
                ItemSO it = buybackMaterials[i];
                if (it != null && !it.isQuestItem && !it.isGold && it.EffectiveSellPrice > 0 && !result.Contains(it))
                    result.Add(it);
            }
        }

        if (result.Count == 0)
        {
            ItemSO[] loadedItems = Resources.FindObjectsOfTypeAll<ItemSO>();
            for (int i = 0; i < loadedItems.Length; i++)
            {
                ItemSO it = loadedItems[i];
                if (it == null || it.isQuestItem || it.isGold) continue;
                if (InventoryManager.ResolveCategory(it) == ItemCategory.Material &&
                    it.EffectiveSellPrice > 0 &&
                    !result.Contains(it))
                {
                    result.Add(it);
                }
            }
        }

        return result;
    }

    // -------------------------------------------------------------------------
    // UI BUILDER HELPERS
    // -------------------------------------------------------------------------

    private TMP_FontAsset ResolveShopFont()
    {
        TMP_Text existing = GetComponentInChildren<TMP_Text>(true);
        if (existing != null && existing.font != null) return existing.font;
        SceneLoaderConfig cfg = SceneLoaderConfig.Load();
        return cfg != null ? cfg.titleFont : null;
    }

    private Sprite ResolveTemplateButtonSprite()
    {
        if (categoryTabButtons != null)
        {
            for (int i = 0; i < categoryTabButtons.Length; i++)
            {
                if (categoryTabButtons[i] != null && categoryTabButtons[i].targetGraphic is Image img && img.sprite != null)
                    return img.sprite;
            }
        }
        return null;
    }

    private static GameObject CreateUiChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static void StretchFull(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
        rt.localScale = Vector3.one;
    }

    private static void SetFixedLeftRect(RectTransform rt, float x, float width, float height)
    {
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(width, height);
        rt.localScale = Vector3.one;
    }

    private static void AddHeaderLabel(Transform parent, string text, float x, float width, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        TMP_Text lbl = CreateLabel(parent, "Hdr_" + text, text, 19f, color, align, font, null);
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        SetFixedLeftRect(lbl.rectTransform, x, width, 30f);
    }

    private static Image BuildCheckboxVisual(Transform parent, Vector2 offset, float boxSize)
    {
        GameObject frameGo = CreateUiChild(parent, "CheckBoxFrame");
        RectTransform fRt = frameGo.GetComponent<RectTransform>();
        fRt.anchorMin = new Vector2(0f, 0.5f);
        fRt.anchorMax = new Vector2(0f, 0.5f);
        fRt.pivot = new Vector2(0f, 0.5f);
        fRt.anchoredPosition = offset;
        fRt.sizeDelta = new Vector2(boxSize, boxSize);

        Image frameBg = frameGo.AddComponent<Image>();
        frameBg.color = new Color(0.08f, 0.10f, 0.14f, 1f);
        frameBg.raycastTarget = false;
        Outline outl = frameGo.AddComponent<Outline>();
        outl.effectColor = new Color(0.84f, 0.72f, 0.36f, 0.9f);
        outl.effectDistance = new Vector2(2f, -2f);

        GameObject fillGo = CreateUiChild(frameGo.transform, "CheckFill");
        RectTransform fillRt = fillGo.GetComponent<RectTransform>();
        StretchFull(fillRt, 6f, 6f);
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.color = new Color(0.42f, 0.94f, 0.56f, 1f);
        fillImg.raycastTarget = false;
        fillImg.enabled = false;
        return fillImg;
    }

    private static Button BuildQtyStepButton(Transform parent, string name, string symbol, float x, float size, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateUiChild(parent, name);
        SetFixedLeftRect(go.GetComponent<RectTransform>(), x, size, size);
        Image bg = go.AddComponent<Image>();
        bg.color = new Color(0.24f, 0.29f, 0.36f, 1f);
        Outline o = go.AddComponent<Outline>();
        o.effectColor = new Color(0.76f, 0.68f, 0.44f, 0.85f);
        o.effectDistance = new Vector2(1.5f, -1.5f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.00f, 0.94f, 0.72f, 1f);
        cb.pressedColor = new Color(0.72f, 0.72f, 0.76f, 1f);
        cb.disabledColor = new Color(0.40f, 0.40f, 0.44f, 0.65f);
        btn.colors = cb;

        TMP_Text lbl = CreateLabel(go.transform, "Lbl", symbol, 32f, Color.white, TextAlignmentOptions.Center, font, outlineMat);
        StretchFull(lbl.rectTransform, 0f, 0f);
        return btn;
    }

    private static TMP_InputField BuildQtyInputBox(Transform parent, string name, float x, float width, TMP_FontAsset font)
    {
        GameObject go = CreateUiChild(parent, name);
        SetFixedLeftRect(go.GetComponent<RectTransform>(), x, width, 50f);
        Image bg = go.AddComponent<Image>();
        bg.color = new Color(0.07f, 0.09f, 0.13f, 1f);
        Outline o = go.AddComponent<Outline>();
        o.effectColor = new Color(0.62f, 0.68f, 0.78f, 0.85f);
        o.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject viewport = CreateUiChild(go.transform, "Text Area");
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        StretchFull(vpRt, 6f, 4f);
        viewport.AddComponent<RectMask2D>();

        GameObject textGo = CreateUiChild(viewport.transform, "Text");
        RectTransform tRt = textGo.GetComponent<RectTransform>();
        StretchFull(tRt, 0f, 0f);
        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = "0";
        tmp.fontSize = 24f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;

        TMP_InputField input = go.AddComponent<TMP_InputField>();
        input.textViewport = vpRt;
        input.textComponent = tmp;
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit = 3;
        input.text = "0";
        input.targetGraphic = bg;
        return input;
    }

    private static TMP_Text CreateLabel(
        Transform parent, string name, string text, float fontSize, Color color,
        TextAlignmentOptions align, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateUiChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        if (outlineMat != null && font != null &&
            outlineMat.HasProperty("_MainTex") &&
            outlineMat.GetTexture("_MainTex") == font.atlasTexture)
        {
            tmp.fontSharedMaterial = outlineMat;
        }
        return tmp;
    }
}

[System.Serializable]
public class ShopItems
{
    public ItemSO itemSO;
    public int price;
}