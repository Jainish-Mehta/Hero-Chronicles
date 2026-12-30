using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public class BagItemEntry
{
    public ItemSO itemSO;
    public int quantity;
    public int enhanceLevel;
}

public class InventoryManager : MonoBehaviour
{
    public const int TabCount = 4;
    public const int SlotsPerTab = 36;

    public static event Action OnInventoryChanged;
    public static event Action<int> OnGoldChanged;
    public static event Action<ItemCategory> OnBagTabChanged;

    [Header("Visible 12 UI Slots (Shared View Across 4 Category Tabs)")]
    public InventorySlot[] inventorySlots;
    public UseItem useItem;
    public int gold;
    public TMP_Text goldText;
    public GameObject lootPrefab;
    public Transform item;

    [Header("4-Tab Bag State & Buttons")]
    public ItemCategory activeTab = ItemCategory.Consumable;
    public Button[] tabButtons; // [0]=Consumable, [1]=Weapon, [2]=Gear, [3]=Material

    private readonly BagItemEntry[][] tabStorage = new BagItemEntry[TabCount][];
    private readonly Dictionary<ItemSO, float> itemCooldownEndTimes = new Dictionary<ItemSO, float>();
    private readonly Dictionary<ItemSO, float> itemCooldownDurations = new Dictionary<ItemSO, float>();
    private bool storageInitialized;
    private bool scrollUiBootstrapped;
    public ScrollRect BagScrollRect { get; private set; }
    public GridLayoutGroup ActiveBagGrid { get; private set; }

    private static readonly Color ActiveTabColor = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabColor = new Color(0.74f, 0.72f, 0.68f, 0.92f);

    private void Awake()
    {
        EnsureStorageInitialized();
        BootstrapScrollableBagUI();
        BindTabButtons();
    }

    private void Start()
    {
        EnsureStorageInitialized();
        SeedFromInitialSceneSlotsIfNeeded();
        RefreshActiveTabUI();
        UpdateTabButtonVisuals();
        RefreshGoldUI();
        NotifyInventoryChanged();
    }

    private void OnEnable()
    {
        Loot.OnItemLooted += AddItem;
    }

    private void OnDisable()
    {
        Loot.OnItemLooted -= AddItem;
    }

    public void EnsureStorageInitialized()
    {
        if (storageInitialized) return;
        storageInitialized = true;

        for (int t = 0; t < TabCount; t++)
        {
            tabStorage[t] = new BagItemEntry[SlotsPerTab];
            for (int s = 0; s < SlotsPerTab; s++)
                tabStorage[t][s] = new BagItemEntry();
        }
    }

    private void SeedFromInitialSceneSlotsIfNeeded()
    {
        if (inventorySlots == null) return;
        for (int i = 0; i < inventorySlots.Length; i++)
        {
            InventorySlot slot = inventorySlots[i];
            if (slot == null) continue;
            slot.tabSlotIndex = i;
            if (slot.itemSO != null && slot.quantity > 0)
            {
                ItemSO initialItem = slot.itemSO;
                int initialQty = slot.quantity;
                slot.itemSO = null;
                slot.quantity = 0;
                AddItemToStorageOnly(initialItem, initialQty);
            }
        }
    }

    private void BindTabButtons()
    {
        if (tabButtons == null) return;
        for (int i = 0; i < tabButtons.Length && i < TabCount; i++)
        {
            Button btn = tabButtons[i];
            if (btn == null) continue;
            ItemCategory cat = (ItemCategory)i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SelectTab(cat); });
        }
    }

    public static ItemCategory ResolveCategory(ItemSO itemSO)
    {
        if (itemSO == null) return ItemCategory.Material;
        if (itemSO.IsWeapon) return ItemCategory.Weapon;
        if (itemSO.IsGear) return ItemCategory.Gear;
        if (itemSO.category == ItemCategory.Consumable && itemSO.isUsable && !itemSO.isGold)
            return ItemCategory.Consumable;
        if (itemSO.category == ItemCategory.Weapon) return ItemCategory.Weapon;
        if (itemSO.category == ItemCategory.Gear) return ItemCategory.Gear;
        return itemSO.isUsable && !itemSO.isGold ? ItemCategory.Consumable : ItemCategory.Material;
    }

    public void SelectTab(ItemCategory category)
    {
        EnsureStorageInitialized();
        activeTab = category;
        RefreshActiveTabUI();
        UpdateTabButtonVisuals();
        ResetScrollToTop();
        OnBagTabChanged?.Invoke(activeTab);

        if (BagInspectorUI.Instance != null && BagInspectorUI.Instance.IsInspectorActive)
        {
            BagInspectorUI.Instance.ClearSelection();
            BagInspectorUI.Instance.EnsureValidSelection();
            BagInspectorUI.Instance.RefreshInspector();
        }
    }

    public void UpdateTabButtonVisuals()
    {
        if (tabButtons == null) return;
        int activeIdx = (int)activeTab;
        for (int i = 0; i < tabButtons.Length && i < TabCount; i++)
        {
            Button btn = tabButtons[i];
            if (btn == null) continue;
            bool isSelected = i == activeIdx;
            if (btn.targetGraphic != null)
                btn.targetGraphic.color = isSelected ? ActiveTabColor : InactiveTabColor;
            btn.transform.localScale = isSelected ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
        }
    }

    public void CompactCategoryTab(ItemCategory category)
    {
        EnsureStorageInitialized();
        int tabIdx = Mathf.Clamp((int)category, 0, TabCount - 1);
        BagItemEntry[] bucket = tabStorage[tabIdx];

        int writeIdx = 0;
        for (int readIdx = 0; readIdx < SlotsPerTab; readIdx++)
        {
            if (bucket[readIdx].itemSO != null && bucket[readIdx].quantity > 0)
            {
                if (writeIdx != readIdx)
                {
                    bucket[writeIdx].itemSO = bucket[readIdx].itemSO;
                    bucket[writeIdx].quantity = bucket[readIdx].quantity;
                    bucket[writeIdx].enhanceLevel = bucket[readIdx].enhanceLevel;
                    bucket[readIdx].itemSO = null;
                    bucket[readIdx].quantity = 0;
                    bucket[readIdx].enhanceLevel = 0;
                }
                writeIdx++;
            }
            else
            {
                bucket[readIdx].itemSO = null;
                bucket[readIdx].quantity = 0;
                bucket[readIdx].enhanceLevel = 0;
            }
        }
    }

    public List<ItemSO> GetDistinctOwnedEquippables()
    {
        EnsureStorageInitialized();
        var result = new List<ItemSO>();
        int[] equipTabs = { (int)ItemCategory.Weapon, (int)ItemCategory.Gear };
        for (int t = 0; t < equipTabs.Length; t++)
        {
            BagItemEntry[] bucket = tabStorage[equipTabs[t]];
            for (int i = 0; i < SlotsPerTab; i++)
            {
                ItemSO it = bucket[i].itemSO;
                if (it != null && bucket[i].quantity > 0 && it.IsEquippable && !it.isQuestItem && !result.Contains(it))
                    result.Add(it);
            }
        }
        return result;
    }

    public void BootstrapScrollableBagUI()
    {
        if (scrollUiBootstrapped) return;
        if (inventorySlots == null || inventorySlots.Length == 0 || inventorySlots[0] == null) return;
        scrollUiBootstrapped = true;

        Transform origParent = inventorySlots[0].transform.parent;
        if (origParent == null) return;

        GridLayoutGroup origGrid = origParent.GetComponent<GridLayoutGroup>();
        if (origParent.GetComponentInParent<ScrollRect>() == null)
        {
            // Wrap existing BagSlotsInset cleanly in ScrollRect + RectMask2D Viewport + Content Grid
            ScrollRect sr = origParent.GetComponent<ScrollRect>();
            if (sr == null) sr = origParent.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 32f;

            GameObject vpGo = new GameObject("BagScrollViewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(origParent, false);
            vpGo.layer = origParent.gameObject.layer;
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            vpRt.localScale = Vector3.one;
            Image vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;

            GameObject contentGo = new GameObject("BagScrollContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            contentGo.layer = origParent.gameObject.layer;
            RectTransform cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = Vector2.zero;
            cRt.localScale = Vector3.one;

            GridLayoutGroup newGrid = contentGo.GetComponent<GridLayoutGroup>();
            if (origGrid != null)
            {
                newGrid.cellSize = origGrid.cellSize;
                newGrid.spacing = origGrid.spacing;
                newGrid.padding = new RectOffset(origGrid.padding.left, origGrid.padding.right, origGrid.padding.top, origGrid.padding.bottom);
                newGrid.constraint = origGrid.constraint;
                newGrid.constraintCount = origGrid.constraintCount;
                newGrid.startCorner = origGrid.startCorner;
                newGrid.startAxis = origGrid.startAxis;
                origGrid.enabled = false;
            }
            newGrid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = vpRt;
            sr.content = cRt;
            BagScrollRect = sr;
            ActiveBagGrid = newGrid;

            for (int i = 0; i < inventorySlots.Length; i++)
            {
                if (inventorySlots[i] != null)
                    inventorySlots[i].transform.SetParent(contentGo.transform, false);
            }
        }
        else
        {
            BagScrollRect = origParent.GetComponentInParent<ScrollRect>();
            ActiveBagGrid = origGrid != null ? origGrid : origParent.GetComponentInChildren<GridLayoutGroup>(true);
        }

        // Expand visible UI slots from 12 -> 36 per tab (144 total bag slots across 4 tabs!)
        if (ActiveBagGrid != null && inventorySlots.Length < SlotsPerTab)
        {
            var expanded = new List<InventorySlot>(SlotsPerTab);
            for (int i = 0; i < inventorySlots.Length; i++)
                if (inventorySlots[i] != null) expanded.Add(inventorySlots[i]);

            InventorySlot template = expanded[0];
            while (expanded.Count < SlotsPerTab)
            {
                InventorySlot clone = Instantiate(template, ActiveBagGrid.transform);
                clone.name = "InventorySlot (" + expanded.Count + ")";
                clone.itemSO = null;
                clone.quantity = 0;
                clone.enhanceLevel = 0;
                clone.inventoryManager = this;
                expanded.Add(clone);
            }
            inventorySlots = expanded.ToArray();
        }
    }

    public int CountMergeableDuplicatesInBag(ItemSO targetItem, InventorySlot excludeBagSlot = null)
    {
        if (targetItem == null || !targetItem.IsEquippable) return 0;
        EnsureStorageInitialized();

        int tabIdx = (int)ResolveCategory(targetItem);
        BagItemEntry[] bucket = tabStorage[tabIdx];
        BagItemEntry excludedEntry = excludeBagSlot != null ? GetEntryForVisibleSlot(excludeBagSlot) : null;

        int copies = 0;
        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry e = bucket[i];
            if (e == null || e == excludedEntry || e.itemSO != targetItem || e.quantity <= 0) continue;
            copies += e.quantity;
        }
        return copies;
    }

    public int PreviewMergeLevelsAvailable(ItemSO targetItem, int currentEnhanceLevel, InventorySlot excludeBagSlot = null)
    {
        if (targetItem == null || !targetItem.IsEquippable) return 0;
        int room = Mathf.Max(0, ItemSO.MaxEnhanceLevel - Mathf.Clamp(currentEnhanceLevel, 0, ItemSO.MaxEnhanceLevel));
        if (room <= 0) return 0;

        EnsureStorageInitialized();
        int tabIdx = (int)ResolveCategory(targetItem);
        BagItemEntry[] bucket = tabStorage[tabIdx];
        BagItemEntry excludedEntry = excludeBagSlot != null ? GetEntryForVisibleSlot(excludeBagSlot) : null;

        int totalGain = 0;
        for (int i = 0; i < SlotsPerTab && totalGain < room; i++)
        {
            BagItemEntry e = bucket[i];
            if (e == null || e == excludedEntry || e.itemSO != targetItem || e.quantity <= 0) continue;
            int valuePerCopy = 1 + Mathf.Max(0, e.enhanceLevel);
            totalGain += valuePerCopy * e.quantity;
        }
        return Mathf.Min(room, totalGain);
    }

    public bool TryMergeCopiesIntoBagSlot(InventorySlot targetSlot, out int copiesConsumed, out int newEnhanceLevel)
    {
        copiesConsumed = 0;
        newEnhanceLevel = 0;
        if (targetSlot == null || targetSlot.itemSO == null || !targetSlot.itemSO.IsEquippable) return false;

        EnsureStorageInitialized();
        BagItemEntry targetEntry = GetEntryForVisibleSlot(targetSlot);
        if (targetEntry == null || targetEntry.itemSO == null || targetEntry.quantity <= 0) return false;

        ItemSO targetItem = targetEntry.itemSO;
        if (targetEntry.enhanceLevel >= ItemSO.MaxEnhanceLevel) return false;

        int gained = ConsumeDuplicateCopiesForMerge(targetItem, targetEntry, targetEntry.enhanceLevel, out copiesConsumed);
        if (gained <= 0 || copiesConsumed <= 0) return false;

        targetEntry.enhanceLevel = Mathf.Clamp(targetEntry.enhanceLevel + gained, 0, ItemSO.MaxEnhanceLevel);
        newEnhanceLevel = targetEntry.enhanceLevel;

        CompactCategoryTab(ResolveCategory(targetItem));
        RefreshActiveTabUI();
        NotifyInventoryChanged();
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    public bool TryMergeCopiesIntoEquippedSlot(EquipmentSlotType slotType, out int copiesConsumed, out int newEnhanceLevel)
    {
        copiesConsumed = 0;
        newEnhanceLevel = 0;
        if (EquipmentManager.Instance == null) return false;

        ItemSO equipped = EquipmentManager.Instance.GetEquipped(slotType);
        if (equipped == null || !equipped.IsEquippable) return false;

        int curLvl = EquipmentManager.Instance.GetEquippedEnhanceLevel(slotType);
        if (curLvl >= ItemSO.MaxEnhanceLevel) return false;

        int gained = ConsumeDuplicateCopiesForMerge(equipped, null, curLvl, out copiesConsumed);
        if (gained <= 0 || copiesConsumed <= 0) return false;

        newEnhanceLevel = Mathf.Clamp(curLvl + gained, 0, ItemSO.MaxEnhanceLevel);
        EquipmentManager.Instance.SetEquippedEnhanceLevel(slotType, newEnhanceLevel, recalculate: true);

        CompactCategoryTab(ResolveCategory(equipped));
        RefreshActiveTabUI();
        NotifyInventoryChanged();
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    private int ConsumeDuplicateCopiesForMerge(ItemSO targetItem, BagItemEntry excludeEntry, int currentEnhanceLevel, out int copiesConsumed)
    {
        copiesConsumed = 0;
        int room = Mathf.Max(0, ItemSO.MaxEnhanceLevel - Mathf.Clamp(currentEnhanceLevel, 0, ItemSO.MaxEnhanceLevel));
        if (room <= 0) return 0;

        EnsureStorageInitialized();
        int tabIdx = (int)ResolveCategory(targetItem);
        BagItemEntry[] bucket = tabStorage[tabIdx];

        // Consume lowest-enhanced (+0) duplicates first
        var candidates = new List<BagItemEntry>();
        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry e = bucket[i];
            if (e == null || e == excludeEntry || e.itemSO != targetItem || e.quantity <= 0) continue;
            candidates.Add(e);
        }
        candidates.Sort((a, b) => a.enhanceLevel.CompareTo(b.enhanceLevel));

        int totalGained = 0;
        for (int i = 0; i < candidates.Count && totalGained < room; i++)
        {
            BagItemEntry e = candidates[i];
            while (e.quantity > 0 && totalGained < room)
            {
                int value = 1 + Mathf.Max(0, e.enhanceLevel);
                e.quantity--;
                copiesConsumed++;
                totalGained = Mathf.Min(room, totalGained + value);
                if (e.quantity <= 0)
                {
                    e.itemSO = null;
                    e.quantity = 0;
                    e.enhanceLevel = 0;
                }
            }
        }
        return totalGained;
    }

    public void ResetScrollToTop()
    {
        if (BagScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            BagScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void RefreshActiveTabUI()
    {
        EnsureStorageInitialized();
        if (inventorySlots == null) return;

        BagItemEntry[] bucket = tabStorage[(int)activeTab];
        int count = Mathf.Min(inventorySlots.Length, SlotsPerTab);

        for (int i = 0; i < count; i++)
        {
            InventorySlot uiSlot = inventorySlots[i];
            if (uiSlot == null) continue;

            uiSlot.tabSlotIndex = i;
            uiSlot.itemSO = bucket[i].itemSO;
            uiSlot.quantity = bucket[i].quantity;
            uiSlot.enhanceLevel = bucket[i].enhanceLevel;
            uiSlot.UpdateUI();
            uiSlot.SyncCooldownVisualFromManager();
        }
    }

    public void NotifyInventoryChanged()
    {
        OnInventoryChanged?.Invoke();
    }

    public void RefreshGoldUI()
    {
        if (goldText != null)
            goldText.text = gold.ToString();
        OnGoldChanged?.Invoke(gold);
    }

    public void AddGold(int delta)
    {
        gold = Mathf.Max(0, gold + delta);
        RefreshGoldUI();
    }

    public bool IsItemCoolingDown(ItemSO itemSO)
    {
        if (itemSO == null) return false;
        return itemCooldownEndTimes.TryGetValue(itemSO, out float endTime) && Time.time < endTime;
    }

    public bool TryGetItemCooldown(ItemSO itemSO, out float remaining, out float totalDuration)
    {
        remaining = 0f;
        totalDuration = 0f;
        if (itemSO == null) return false;
        if (itemCooldownEndTimes.TryGetValue(itemSO, out float endTime) && Time.time < endTime)
        {
            remaining = endTime - Time.time;
            totalDuration = itemCooldownDurations.TryGetValue(itemSO, out float d) && d > 0f ? d : remaining;
            return true;
        }
        return false;
    }

    private void StartItemCooldown(ItemSO itemSO, float duration)
    {
        if (itemSO == null || duration <= 0f) return;
        itemCooldownEndTimes[itemSO] = Time.time + duration;
        itemCooldownDurations[itemSO] = duration;
    }

    public bool HasSpaceForItem(ItemSO itemSO)
    {
        if (itemSO == null) return false;
        if (itemSO.isGold) return true;

        EnsureStorageInitialized();
        BagItemEntry[] bucket = tabStorage[(int)ResolveCategory(itemSO)];

        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry entry = bucket[i];
            if (entry.itemSO == null || entry.quantity <= 0)
                return true;
            if (entry.itemSO == itemSO && entry.quantity < itemSO.stackLimit)
                return true;
        }
        return false;
    }

    private int AddItemToStorageOnly(ItemSO itemSO, int quantity, int enhanceLevel = 0)
    {
        if (itemSO == null || quantity <= 0) return 0;
        EnsureStorageInitialized();

        BagItemEntry[] bucket = tabStorage[(int)ResolveCategory(itemSO)];

        // 1. Stack onto existing slots first
        if (itemSO.stackLimit > 1)
        {
            for (int i = 0; i < SlotsPerTab && quantity > 0; i++)
            {
                BagItemEntry entry = bucket[i];
                if (entry.itemSO == itemSO && entry.quantity > 0 && entry.quantity < itemSO.stackLimit)
                {
                    int add = Mathf.Min(itemSO.stackLimit - entry.quantity, quantity);
                    entry.quantity += add;
                    quantity -= add;
                }
            }
        }

        // 2. Place into empty slots in that category tab
        for (int i = 0; i < SlotsPerTab && quantity > 0; i++)
        {
            BagItemEntry entry = bucket[i];
            if (entry.itemSO == null || entry.quantity <= 0)
            {
                int add = Mathf.Min(Mathf.Max(1, itemSO.stackLimit), quantity);
                entry.itemSO = itemSO;
                entry.quantity = add;
                entry.enhanceLevel = itemSO.IsEquippable ? Mathf.Clamp(enhanceLevel, 0, ItemSO.MaxEnhanceLevel) : 0;
                quantity -= add;
            }
        }

        return quantity;
    }

    public void AddItem(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        if (itemSO == null || quantity <= 0) return;

        if (itemSO.isGold)
        {
            AddGold(quantity);
            return;
        }

        int leftover = AddItemToStorageOnly(itemSO, quantity);
        RefreshActiveTabUI();
        NotifyInventoryChanged();

        if (leftover > 0)
        {
            StartCoroutine(DelayedDrop(itemSO, leftover, lootPosition));
        }
    }

    private IEnumerator DelayedDrop(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        yield return new WaitForSeconds(0.55f);
        DropLoot(itemSO, quantity, lootPosition);
    }

    public void DropItem(InventorySlot slot, Vector3 player)
    {
        if (slot == null || slot.itemSO == null || slot.quantity <= 0) return;

        if (slot.itemSO.isQuestItem)
        {
            GameToastUI.Show("QUEST ITEM", $"{slot.itemSO.itemName} cannot be dropped.");
            return;
        }

        if (slot.itemSO.IsEquippable)
        {
            GameToastUI.Show("CANNOT DROP", $"{slot.itemSO.itemName} cannot be dropped. Sell to a Merchant instead.");
            return;
        }

        EnsureStorageInitialized();
        BagItemEntry entry = GetEntryForVisibleSlot(slot);
        if (entry == null || entry.itemSO == null || entry.quantity <= 0) return;

        DropLoot(entry.itemSO, 1, player);
        entry.quantity--;
        if (entry.quantity <= 0)
        {
            entry.itemSO = null;
            entry.quantity = 0;
            CompactCategoryTab(activeTab);
        }

        RefreshActiveTabUI();
        NotifyInventoryChanged();
    }

    public bool TrySellSlot(InventorySlot slot, out int earnedGold)
    {
        earnedGold = 0;
        if (slot == null || slot.itemSO == null || slot.quantity <= 0) return false;

        EnsureStorageInitialized();
        BagItemEntry entry = GetEntryForVisibleSlot(slot);
        if (entry == null || entry.itemSO == null || entry.quantity <= 0) return false;

        if (entry.itemSO.isQuestItem)
        {
            GameToastUI.Show("QUEST ITEM", $"{entry.itemSO.itemName} cannot be sold.");
            return false;
        }

        ItemCategory sellCat = ResolveCategory(entry.itemSO);
        if (sellCat != ItemCategory.Material && sellCat != ItemCategory.Weapon && sellCat != ItemCategory.Gear)
        {
            GameToastUI.Show("CANNOT SELL", "Only materials, weapons, and gear can be sold to merchants.");
            return false;
        }

        earnedGold = entry.itemSO.EffectiveSellPrice;
        if (earnedGold <= 0) return false;

        AddGold(earnedGold);
        entry.quantity--;
        if (entry.quantity <= 0)
        {
            entry.itemSO = null;
            entry.quantity = 0;
            CompactCategoryTab(activeTab);
        }

        RefreshActiveTabUI();
        NotifyInventoryChanged();
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    public bool TrySellItemQuantity(ItemSO targetItem, int quantityToSell, out int goldEarned)
    {
        goldEarned = 0;
        if (targetItem == null || quantityToSell <= 0) return false;
        if (targetItem.isQuestItem || targetItem.isGold) return false;

        int unitPrice = targetItem.EffectiveSellPrice;
        if (unitPrice <= 0) return false;

        int owned = GetItemQuantity(targetItem);
        if (owned < quantityToSell) return false;

        RemoveItem(targetItem, quantityToSell);
        goldEarned = quantityToSell * unitPrice;
        AddGold(goldEarned);
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    public bool TrySellAllMaterials(out int totalItemsSold, out int totalGoldEarned)
    {
        totalItemsSold = 0;
        totalGoldEarned = 0;
        EnsureStorageInitialized();

        BagItemEntry[] bucket = tabStorage[(int)ItemCategory.Material];
        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry entry = bucket[i];
            if (entry == null || entry.itemSO == null || entry.quantity <= 0) continue;
            if (entry.itemSO.isQuestItem || entry.itemSO.isGold) continue;

            int unitPrice = entry.itemSO.EffectiveSellPrice;
            if (unitPrice <= 0) continue;

            totalItemsSold += entry.quantity;
            totalGoldEarned += entry.quantity * unitPrice;
            entry.itemSO = null;
            entry.quantity = 0;
        }

        if (totalItemsSold <= 0 || totalGoldEarned <= 0)
            return false;

        AddGold(totalGoldEarned);
        RefreshActiveTabUI();
        NotifyInventoryChanged();
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    public void GetSellableMaterialsSummary(out int totalItems, out int totalGold)
    {
        totalItems = 0;
        totalGold = 0;
        EnsureStorageInitialized();

        BagItemEntry[] bucket = tabStorage[(int)ItemCategory.Material];
        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry entry = bucket[i];
            if (entry == null || entry.itemSO == null || entry.quantity <= 0) continue;
            if (entry.itemSO.isQuestItem || entry.itemSO.isGold) continue;

            int unitPrice = entry.itemSO.EffectiveSellPrice;
            if (unitPrice <= 0) continue;

            totalItems += entry.quantity;
            totalGold += entry.quantity * unitPrice;
        }
    }

    public bool EquipFromBagSlot(InventorySlot slot)
    {
        if (slot == null || slot.itemSO == null || !slot.itemSO.IsEquippable) return false;
        if (EquipmentManager.Instance == null) return false;

        EnsureStorageInitialized();
        BagItemEntry entry = GetEntryForVisibleSlot(slot);
        if (entry == null || entry.itemSO == null || entry.quantity <= 0) return false;

        ItemSO toEquip = entry.itemSO;
        int toEquipEnh = entry.enhanceLevel;
        ItemSO previous = EquipmentManager.Instance.Equip(toEquip, toEquipEnh, out int prevEnh);

        entry.quantity--;
        if (entry.quantity <= 0)
        {
            entry.itemSO = null;
            entry.quantity = 0;
            entry.enhanceLevel = 0;
        }

        // Swap previous equipped item cleanly back into this exact slot with its enhancement level!
        if (previous != null)
        {
            if (entry.itemSO == null)
            {
                entry.itemSO = previous;
                entry.quantity = 1;
                entry.enhanceLevel = prevEnh;
            }
            else
            {
                AddItemToStorageOnly(previous, 1, prevEnh);
            }
        }
        else if (entry.itemSO == null)
        {
            CompactCategoryTab(activeTab);
        }

        RefreshActiveTabUI();
        NotifyInventoryChanged();
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        return true;
    }

    public bool UnequipToBag(EquipmentSlotType equipSlot)
    {
        if (EquipmentManager.Instance == null) return false;
        ItemSO current = EquipmentManager.Instance.GetEquipped(equipSlot);
        if (current == null) return false;

        if (!HasSpaceForItem(current))
        {
            GameToastUI.Show("BAG FULL", $"Your {ResolveCategory(current)} tab is full.");
            return false;
        }

        ItemSO removed = EquipmentManager.Instance.Unequip(equipSlot, out int removedEnh);
        if (removed != null)
        {
            AddItemToStorageOnly(removed, 1, removedEnh);
            RefreshActiveTabUI();
            NotifyInventoryChanged();
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
            return true;
        }
        return false;
    }

    private BagItemEntry GetEntryForVisibleSlot(InventorySlot slot)
    {
        if (slot == null) return null;
        int idx = slot.tabSlotIndex;
        if (idx < 0 || idx >= SlotsPerTab)
            idx = System.Array.IndexOf(inventorySlots, slot);
        if (idx < 0 || idx >= SlotsPerTab) return null;
        return tabStorage[(int)activeTab][idx];
    }

    private void DropLoot(ItemSO itemSO, int quantity, Vector3 lootPosition)
    {
        string rootName = "Consumable Items";
        GameObject rootContainer = GameObject.Find(rootName);
        if (rootContainer == null) rootContainer = new GameObject(rootName);

        Transform specificFolder = rootContainer.transform.Find(itemSO.itemName);
        if (specificFolder == null)
        {
            GameObject newFolder = new GameObject(itemSO.itemName);
            newFolder.transform.SetParent(rootContainer.transform);
            specificFolder = newFolder.transform;
        }

        GameObject lootObj = Instantiate(lootPrefab, lootPosition, Quaternion.identity, specificFolder);
        lootObj.name = itemSO.itemName;

        SpriteRenderer lootSR = lootObj.GetComponent<SpriteRenderer>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (lootSR != null && player != null)
        {
            SpriteRenderer playerSR = player.GetComponent<SpriteRenderer>();
            if (playerSR != null)
                lootSR.sortingOrder = playerSR.sortingOrder - 1;
        }

        Loot lootScript = lootObj.GetComponent<Loot>();
        lootScript.Initialize(itemSO, quantity, false);
    }

    public void UseItem(InventorySlot slot)
    {
        if (slot == null || slot.itemSO == null || slot.quantity <= 0) return;

        EnsureStorageInitialized();
        BagItemEntry entry = GetEntryForVisibleSlot(slot);
        if (entry == null || entry.itemSO == null || entry.quantity <= 0) return;

        ItemSO usedItem = entry.itemSO;
        if (!usedItem.isUsable || usedItem.IsEquippable || usedItem.isGold)
        {
            Debug.Log($"{usedItem.itemName} is not a usable consumable!");
            return;
        }

        if (IsItemCoolingDown(usedItem)) return;

        if (useItem != null) useItem.ApplyItemEffect(usedItem);
        entry.quantity--;
        bool emptied = false;
        if (entry.quantity <= 0)
        {
            entry.itemSO = null;
            entry.quantity = 0;
            emptied = true;
            CompactCategoryTab(activeTab);
        }

        float cd = usedItem.EffectiveCooldown;
        if (cd > 0f)
        {
            StartItemCooldown(usedItem, cd);
            if (!emptied) slot.StartBorderCountdown(cd, usedItem.icon);
        }

        RefreshActiveTabUI();
        NotifyInventoryChanged();
    }

    public bool TryUseItemBySO(ItemSO itemSO, out float cooldownDuration)
    {
        cooldownDuration = 0f;
        if (itemSO == null || !itemSO.isUsable || itemSO.IsEquippable || itemSO.isGold) return false;
        if (IsItemCoolingDown(itemSO)) return false;

        EnsureStorageInitialized();
        BagItemEntry[] bucket = tabStorage[(int)ItemCategory.Consumable];
        int foundIndex = -1;
        for (int i = 0; i < SlotsPerTab; i++)
        {
            if (bucket[i].itemSO == itemSO && bucket[i].quantity > 0)
            {
                foundIndex = i;
                break;
            }
        }

        if (foundIndex < 0) return false;

        if (useItem != null) useItem.ApplyItemEffect(itemSO);
        bucket[foundIndex].quantity--;
        if (bucket[foundIndex].quantity <= 0)
        {
            bucket[foundIndex].itemSO = null;
            bucket[foundIndex].quantity = 0;
            CompactCategoryTab(ItemCategory.Consumable);
        }

        cooldownDuration = itemSO.EffectiveCooldown;
        if (cooldownDuration > 0f)
            StartItemCooldown(itemSO, cooldownDuration);

        if (activeTab == ItemCategory.Consumable)
        {
            RefreshActiveTabUI();
            if (cooldownDuration > 0f && inventorySlots != null && foundIndex < inventorySlots.Length && inventorySlots[foundIndex] != null)
                inventorySlots[foundIndex].StartBorderCountdown(cooldownDuration, itemSO.icon);
        }

        NotifyInventoryChanged();
        return true;
    }

    public List<ItemSO> GetDistinctUsableItems()
    {
        EnsureStorageInitialized();
        var result = new List<ItemSO>();
        BagItemEntry[] bucket = tabStorage[(int)ItemCategory.Consumable];

        for (int i = 0; i < SlotsPerTab; i++)
        {
            BagItemEntry entry = bucket[i];
            if (entry.itemSO == null || entry.quantity <= 0) continue;
            if (!entry.itemSO.isUsable || entry.itemSO.IsEquippable || entry.itemSO.isGold) continue;
            if (!result.Contains(entry.itemSO))
                result.Add(entry.itemSO);
        }
        return result;
    }

    public bool HasItem(ItemSO itemSO)
    {
        return GetItemQuantity(itemSO) > 0;
    }

    public void RemoveItem(ItemSO itemSO, int quantity)
    {
        if (itemSO == null || quantity <= 0) return;
        EnsureStorageInitialized();

        bool changed = false;
        var matchingEntries = new List<BagItemEntry>();
        for (int t = 0; t < TabCount; t++)
        {
            BagItemEntry[] bucket = tabStorage[t];
            for (int i = 0; i < SlotsPerTab; i++)
            {
                if (bucket[i].itemSO == itemSO && bucket[i].quantity > 0)
                    matchingEntries.Add(bucket[i]);
            }
        }
        matchingEntries.Sort((a, b) => a.enhanceLevel.CompareTo(b.enhanceLevel));

        for (int i = 0; i < matchingEntries.Count && quantity > 0; i++)
        {
            BagItemEntry entry = matchingEntries[i];
            changed = true;
            if (entry.quantity > quantity)
            {
                entry.quantity -= quantity;
                quantity = 0;
            }
            else
            {
                quantity -= entry.quantity;
                entry.itemSO = null;
                entry.quantity = 0;
                entry.enhanceLevel = 0;
            }
        }

        if (changed)
        {
            for (int t = 0; t < TabCount; t++) CompactCategoryTab((ItemCategory)t);
            RefreshActiveTabUI();
            NotifyInventoryChanged();
        }
    }

    public int GetItemQuantity(ItemSO itemSO)
    {
        if (itemSO == null) return 0;
        EnsureStorageInitialized();

        int total = 0;
        for (int t = 0; t < TabCount; t++)
        {
            BagItemEntry[] bucket = tabStorage[t];
            for (int i = 0; i < SlotsPerTab; i++)
            {
                if (bucket[i].itemSO == itemSO && bucket[i].quantity > 0)
                    total += bucket[i].quantity;
            }
        }
        return total;
    }

    public void ClearAllTabs()
    {
        EnsureStorageInitialized();
        for (int t = 0; t < TabCount; t++)
        {
            for (int i = 0; i < SlotsPerTab; i++)
            {
                tabStorage[t][i].itemSO = null;
                tabStorage[t][i].quantity = 0;
                tabStorage[t][i].enhanceLevel = 0;
            }
        }
        itemCooldownEndTimes.Clear();
        itemCooldownDurations.Clear();
    }

    public void ExportAllTabsToSave(GameSaveData data)
    {
        if (data == null) return;
        EnsureStorageInitialized();

        data.gold = gold;
        data.bagTabs.Clear();
        data.inventorySlots.Clear();

        for (int t = 0; t < TabCount; t++)
        {
            BagItemEntry[] bucket = tabStorage[t];
            for (int i = 0; i < SlotsPerTab; i++)
            {
                if (bucket[i].itemSO == null || bucket[i].quantity <= 0) continue;
                data.bagTabs.Add(new BagTabSlotSaveEntry
                {
                    category = t,
                    slotIndex = i,
                    itemId = SaveAssetRegistry.GetItemKey(bucket[i].itemSO),
                    quantity = bucket[i].quantity,
                    enhanceLevel = bucket[i].enhanceLevel
                });
            }
        }
    }

    public void ImportAllTabsFromSave(GameSaveData data, SaveAssetRegistry registry)
    {
        if (data == null || registry == null) return;
        EnsureStorageInitialized();
        ClearAllTabs();

        gold = Mathf.Max(0, data.gold);

        if (data.bagTabs != null && data.bagTabs.Count > 0)
        {
            for (int i = 0; i < data.bagTabs.Count; i++)
            {
                BagTabSlotSaveEntry entry = data.bagTabs[i];
                if (entry == null || entry.quantity <= 0) continue;
                ItemSO itemSO = registry.FindItem(entry.itemId);
                if (itemSO == null) continue;

                int catIdx = Mathf.Clamp((int)ResolveCategory(itemSO), 0, TabCount - 1);
                if (entry.slotIndex >= 0 && entry.slotIndex < SlotsPerTab && tabStorage[catIdx][entry.slotIndex].itemSO == null)
                {
                    tabStorage[catIdx][entry.slotIndex].itemSO = itemSO;
                    tabStorage[catIdx][entry.slotIndex].quantity = Mathf.Clamp(entry.quantity, 1, Mathf.Max(1, itemSO.stackLimit));
                    tabStorage[catIdx][entry.slotIndex].enhanceLevel = itemSO.IsEquippable ? Mathf.Clamp(entry.enhanceLevel, 0, ItemSO.MaxEnhanceLevel) : 0;
                }
                else
                {
                    AddItemToStorageOnly(itemSO, entry.quantity, entry.enhanceLevel);
                }
            }
        }
        else if (data.inventorySlots != null && data.inventorySlots.Count > 0)
        {
            // Seamless v1 -> v2 save migration: route legacy items into their proper category tab
            for (int i = 0; i < data.inventorySlots.Count; i++)
            {
                InventorySlotSaveEntry legacy = data.inventorySlots[i];
                if (legacy == null || legacy.quantity <= 0) continue;
                ItemSO itemSO = registry.FindItem(legacy.itemId);
                if (itemSO == null) continue;
                AddItemToStorageOnly(itemSO, legacy.quantity);
            }
        }

        RefreshActiveTabUI();
        UpdateTabButtonVisuals();
        RefreshGoldUI();
        NotifyInventoryChanged();
    }
}