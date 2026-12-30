using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BagInspectorUI : MonoBehaviour
{
    public static BagInspectorUI Instance { get; private set; }

    [Header("Core References")]
    public InventoryManager inventoryManager;
    public QuickUseSlotUI quickUseSlot;
    public GameObject inspectorRoot;
    public EquipmentSlotUI[] equipmentSlots;

    [Header("Display Fields")]
    public Image previewIconImage;
    public TMP_Text itemNameText;
    public TMP_Text itemCategoryAndStackText;
    public TMP_Text itemStatsText;
    public TMP_Text itemDescriptionText;
    public GameObject emptyPromptObj;
    public GameObject populatedContentObj;

    [Header("Action Buttons")]
    public Button useButton;
    public TMP_Text useButtonLabel;
    public Button pinToNreButton;
    public TMP_Text pinToNreButtonLabel;
    public Button dropButton;
    public TMP_Text dropButtonLabel;

    private InventorySlot selectedSlot;
    private EquipmentSlotUI selectedEquipSlot;
    private Button mergeButton;
    private TMP_Text mergeButtonLabel;

    public bool IsInspectorActive => inspectorRoot != null && inspectorRoot.activeInHierarchy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        ResolveReferences();
        BindButtons();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        InventoryManager.OnInventoryChanged += HandleInventoryOrEquipChanged;
        EquipmentManager.OnEquipmentChanged += HandleInventoryOrEquipChanged;
        RefreshInspector();
    }

    private void OnDisable()
    {
        InventoryManager.OnInventoryChanged -= HandleInventoryOrEquipChanged;
        EquipmentManager.OnEquipmentChanged -= HandleInventoryOrEquipChanged;
    }

    private void ResolveReferences()
    {
        if (inventoryManager == null)
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (quickUseSlot == null)
            quickUseSlot = FindAnyObjectByType<QuickUseSlotUI>(FindObjectsInactive.Include);
        if (equipmentSlots == null || equipmentSlots.Length == 0)
            equipmentSlots = GetComponentsInChildren<EquipmentSlotUI>(true);
        if (dropButton != null && dropButtonLabel == null)
            dropButtonLabel = dropButton.GetComponentInChildren<TMP_Text>(true);
    }

    private void BindButtons()
    {
        if (useButton != null)
        {
            useButton.onClick.RemoveAllListeners();
            useButton.onClick.AddListener(OnPrimaryActionClicked);
        }
        if (pinToNreButton != null)
        {
            pinToNreButton.onClick.RemoveAllListeners();
            pinToNreButton.onClick.AddListener(OnPinToNreClicked);
        }
        if (dropButton != null)
        {
            dropButton.onClick.RemoveAllListeners();
            dropButton.onClick.AddListener(OnDropClicked);
        }
    }

    public void SetInspectorVisible(bool visible)
    {
        if (inspectorRoot != null)
            inspectorRoot.SetActive(visible);

        if (visible)
        {
            RefreshEquipmentSlots();
            EnsureValidSelection();
            RefreshInspector();
        }
        else
        {
            ClearAllSlotHighlights();
        }
    }

    public void ClearSelection()
    {
        selectedSlot = null;
        selectedEquipSlot = null;
    }

    public void SelectSlot(InventorySlot slot)
    {
        selectedEquipSlot = null;
        selectedSlot = (slot != null && slot.itemSO != null && slot.quantity > 0) ? slot : null;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshInspector();
    }

    public void SelectEquippedSlot(EquipmentSlotUI equipSlot)
    {
        selectedSlot = null;
        selectedEquipSlot = (equipSlot != null && equipSlot.GetEquippedItem() != null) ? equipSlot : null;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshInspector();
    }

    private void HandleInventoryOrEquipChanged()
    {
        RefreshEquipmentSlots();
        if (!IsInspectorActive) return;
        EnsureValidSelection();
        RefreshInspector();
    }

    public void RefreshEquipmentSlots()
    {
        ResolveReferences();
        if (equipmentSlots == null) return;
        for (int i = 0; i < equipmentSlots.Length; i++)
        {
            if (equipmentSlots[i] != null)
                equipmentSlots[i].RefreshVisual();
        }
    }

    public void EnsureValidSelection()
    {
        ResolveReferences();

        if (selectedEquipSlot != null && selectedEquipSlot.GetEquippedItem() != null)
            return;
        selectedEquipSlot = null;

        if (selectedSlot != null && selectedSlot.itemSO != null && selectedSlot.quantity > 0)
            return;

        selectedSlot = null;
        if (inventoryManager != null && inventoryManager.inventorySlots != null)
        {
            for (int i = 0; i < inventoryManager.inventorySlots.Length; i++)
            {
                InventorySlot candidate = inventoryManager.inventorySlots[i];
                if (candidate != null && candidate.itemSO != null && candidate.quantity > 0)
                {
                    selectedSlot = candidate;
                    break;
                }
            }
        }
    }

    public void RefreshInspector()
    {
        ResolveReferences();
        UpdateSlotHighlights();

        bool inspectingEquipped = selectedEquipSlot != null && selectedEquipSlot.GetEquippedItem() != null;
        bool inspectingBag = !inspectingEquipped && selectedSlot != null && selectedSlot.itemSO != null && selectedSlot.quantity > 0;
        bool hasItem = inspectingEquipped || inspectingBag;

        if (emptyPromptObj != null) emptyPromptObj.SetActive(!hasItem);
        if (populatedContentObj != null) populatedContentObj.SetActive(hasItem);

        if (!hasItem)
        {
            if (itemNameText != null) { itemNameText.text = "NO ITEM SELECTED"; itemNameText.color = Color.white; }
            if (itemCategoryAndStackText != null) itemCategoryAndStackText.text = "";
            if (itemStatsText != null) itemStatsText.text = "";
            if (itemDescriptionText != null) itemDescriptionText.text = "Select an item in your Bag or Equipped bar to inspect stats, equip gear, consume items, or pin consumables to [V].";
            return;
        }

        ItemSO item = inspectingEquipped ? selectedEquipSlot.GetEquippedItem() : selectedSlot.itemSO;
        int itemEnh = inspectingEquipped
            ? (EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquippedEnhanceLevel(selectedEquipSlot.slotType) : 0)
            : selectedSlot.enhanceLevel;

        if (previewIconImage != null)
        {
            previewIconImage.sprite = item.icon;
            previewIconImage.color = Color.white;
            previewIconImage.preserveAspect = true;
            previewIconImage.gameObject.SetActive(item.icon != null);
        }

        if (itemNameText != null)
        {
            string baseNm = string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName;
            itemNameText.text = (item.IsEquippable && itemEnh > 0) ? $"{baseNm}  +{itemEnh}" : baseNm;
            itemNameText.color = item.GetRarityColor(itemEnh);
        }

        if (itemCategoryAndStackText != null)
        {
            string rarityBadge = $"<color={item.GetRarityColorHex(itemEnh)}>{item.GetRarityDisplayName(itemEnh)}</color>";
            string slotLabel = item.GetSlotDisplayName();
            string enhTag = (item.IsEquippable && itemEnh > 0)
                ? $"  |  <color=#FFD966>+{ItemSO.GetEnhanceBonusPercent(itemEnh)}% STATS</color>"
                : "";
            string origin = !string.IsNullOrWhiteSpace(item.regionTag) ? $"  |  {item.regionTag.ToUpperInvariant()}" : "";
            string rightTag;
            if (inspectingEquipped)
                rightTag = "EQUIPPED";
            else if (item.IsEquippable)
                rightTag = $"SELL AT MERCHANT: {item.EffectiveSellPrice}G (NO CAP)";
            else if (item.isQuestItem)
                rightTag = $"OWNED: {selectedSlot.quantity}";
            else if (InventoryManager.ResolveCategory(item) == ItemCategory.Material && item.EffectiveSellPrice > 0)
                rightTag = $"OWNED: {selectedSlot.quantity}  |  MAT VALUE: {item.EffectiveSellPrice}G";
            else
                rightTag = $"OWNED: {selectedSlot.quantity}";

            itemCategoryAndStackText.text = $"{rarityBadge}  |  {slotLabel}{enhTag}{origin}  |  {rightTag}";
        }

        if (itemStatsText != null)
            itemStatsText.text = BuildInspectorStatsText(item, itemEnh, inspectingEquipped);

        if (itemDescriptionText != null)
        {
            itemDescriptionText.text = string.IsNullOrWhiteSpace(item.itemDescription)
                ? "A useful item gathered during your travels across the islands."
                : item.itemDescription.Trim();
        }

        // Primary action button (USE ITEM / EQUIP / UNEQUIP)
        if (useButton != null)
        {
            if (inspectingEquipped)
            {
                useButton.interactable = true;
                if (useButtonLabel != null) useButtonLabel.text = "UNEQUIP";
            }
            else if (item.IsEquippable)
            {
                useButton.interactable = true;
                if (useButtonLabel != null) useButtonLabel.text = "EQUIP";
            }
            else if (item.isUsable)
            {
                bool coolingDown = selectedSlot.blockUseWhileCoolingDown && selectedSlot.IsCoolingDown;
                useButton.interactable = !coolingDown;
                if (useButtonLabel != null) useButtonLabel.text = coolingDown ? "COOLDOWN" : "USE ITEM";
            }
            else
            {
                useButton.interactable = false;
                if (useButtonLabel != null) useButtonLabel.text = "NOT USABLE";
            }
        }

        // NRE Quick-Use Pin button (Consumables) OR Copy Merge Enhance button (Weapons & Gear)
        EnsureMergeButton();
        if (item.IsEquippable)
        {
            if (pinToNreButton != null) pinToNreButton.gameObject.SetActive(false);
            if (mergeButton != null)
            {
                mergeButton.gameObject.SetActive(true);
                InventorySlot excl = inspectingEquipped ? null : selectedSlot;
                int dupCopies = inventoryManager != null ? inventoryManager.CountMergeableDuplicatesInBag(item, excl) : 0;
                int gainLvls = inventoryManager != null ? inventoryManager.PreviewMergeLevelsAvailable(item, itemEnh, excl) : 0;
                int nextPct = ItemSO.GetEnhanceBonusPercent(itemEnh + gainLvls);

                if (itemEnh >= ItemSO.MaxEnhanceLevel)
                {
                    mergeButton.interactable = false;
                    if (mergeButtonLabel != null) mergeButtonLabel.text = "MAX (+100%)";
                }
                else if (dupCopies > 0 && gainLvls > 0)
                {
                    mergeButton.interactable = true;
                    if (mergeButtonLabel != null) mergeButtonLabel.text = $"MERGE ({dupCopies}) -> +{nextPct}%";
                }
                else
                {
                    mergeButton.interactable = false;
                    if (mergeButtonLabel != null) mergeButtonLabel.text = "MERGE (NEED COPY)";
                }
            }
        }
        else
        {
            if (mergeButton != null) mergeButton.gameObject.SetActive(false);
            if (pinToNreButton != null)
            {
                pinToNreButton.gameObject.SetActive(true);
                bool canPin = !inspectingEquipped && item.isUsable && !item.IsEquippable && !item.isGold;
                pinToNreButton.interactable = canPin;
                bool isPinned = canPin && quickUseSlot != null && quickUseSlot.EquippedItem == item;
                if (pinToNreButtonLabel != null)
                    pinToNreButtonLabel.text = !canPin ? "CONSUMABLES ONLY" : (isPinned ? "PINNED (V)" : "PIN TO QUICK-USE");
            }
        }

        // Drop button (disabled on quest items or currently equipped slots)
        if (dropButton != null)
        {
            bool canDrop = !inspectingEquipped && !item.isQuestItem && !item.IsEquippable;
            dropButton.interactable = canDrop;
            if (dropButtonLabel != null)
                dropButtonLabel.text = item.isQuestItem ? "LOCKED" : (item.IsEquippable ? "NO DROP" : (inspectingEquipped ? "UNEQUIP 1ST" : "DROP 1"));
        }
    }

    private static string BuildInspectorStatsText(ItemSO item, int enhanceLevel, bool inspectingEquipped)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(item.BuildStatsSummary(richColor: true, enhanceLevel: enhanceLevel));

        if (item.IsEquippable)
        {
            int pct = ItemSO.GetEnhanceBonusPercent(enhanceLevel);
            sb.AppendLine();
            sb.Append(enhanceLevel >= ItemSO.MaxEnhanceLevel
                ? "<color=#FFD966>Enhancement: MAX (+19 merges | +100% ALL STATS)</color>"
                : (item.CanAscendRarity() && enhanceLevel < ItemSO.RarityAscendMergeThreshold
                    ? $"<color=#A8D8FF>Merge Copies: +{enhanceLevel}/{ItemSO.MaxEnhanceLevel} (+{pct}%) | Ascends to <color={ItemSO.GetRarityColorHex(item.GetNextAscendedRarity())}>{ItemSO.GetRarityDisplayName(item.GetNextAscendedRarity())}</color> at +{ItemSO.RarityAscendMergeThreshold}</color>"
                    : $"<color=#FFD966>Ascended {item.GetRarityDisplayName(enhanceLevel)}! (+{enhanceLevel}/{ItemSO.MaxEnhanceLevel} | +{pct}% STATS)</color>"));
        }

        if (!inspectingEquipped && item.IsEquippable && EquipmentManager.Instance != null)
        {
            ItemSO currentlyEquipped = EquipmentManager.Instance.GetEquipped(item.equipSlot);
            if (currentlyEquipped != null)
            {
                int eqEnh = EquipmentManager.Instance.GetEquippedEnhanceLevel(item.equipSlot);
                string diff = BuildComparisonLine(item, enhanceLevel, currentlyEquipped, eqEnh);
                if (!string.IsNullOrEmpty(diff))
                {
                    sb.AppendLine();
                    string eqLbl = eqEnh > 0 ? $"{currentlyEquipped.itemName} +{eqEnh}" : currentlyEquipped.itemName;
                    sb.Append($"<color=#C8D6E5>vs {eqLbl}: </color>{diff}");
                }
            }
        }

        return sb.ToString();
    }

    private static string BuildComparisonLine(ItemSO candidate, int candEnh, ItemSO equipped, int eqEnh)
    {
        StringBuilder parts = new StringBuilder();
        AppendDiff(parts, candidate.GetScaledDamage(candEnh) - equipped.GetScaledDamage(eqEnh), "Dmg", "");
        AppendDiff(parts, candidate.GetScaledMaxHealth(candEnh) - equipped.GetScaledMaxHealth(eqEnh), "Max Health", "");
        AppendDiff(parts, candidate.GetScaledDefence(candEnh) - equipped.GetScaledDefence(eqEnh), "Def", "");
        AppendDiffFloat(parts, candidate.GetScaledSpeedPercent(candEnh) - equipped.GetScaledSpeedPercent(eqEnh), "Spd", "%", "0.#");
        AppendDiffFloat(parts, candidate.GetScaledCritChance(candEnh) - equipped.GetScaledCritChance(eqEnh), "Crit", "%", "0.#");
        AppendDiffFloat(parts, candidate.GetScaledCritDamage(candEnh) - equipped.GetScaledCritDamage(eqEnh), "Crit Dmg", "%", "0.#");
        AppendDiffFloat(parts, candidate.GetScaledStunTime(candEnh) - equipped.GetScaledStunTime(eqEnh), "Stun", "s", "0.##");
        AppendDiffFloat(parts, candidate.GetScaledHpRegen(candEnh) - equipped.GetScaledHpRegen(eqEnh), "Regen", "/s", "0.##");
        return parts.Length > 0 ? parts.ToString() : "<color=#C8D6E5>Same stats</color>";
    }

    private void EnsureMergeButton()
    {
        if (mergeButton != null || pinToNreButton == null) return;
        GameObject clone = Instantiate(pinToNreButton.gameObject, pinToNreButton.transform.parent);
        clone.name = "MergeCopiesButton";
        clone.transform.SetSiblingIndex(pinToNreButton.transform.GetSiblingIndex() + 1);
        mergeButton = clone.GetComponent<Button>();
        mergeButtonLabel = clone.GetComponentInChildren<TMP_Text>(true);
        if (mergeButton.targetGraphic is Image mImg)
            mImg.color = new Color(0.72f, 0.96f, 0.78f, 1f);
        mergeButton.onClick.RemoveAllListeners();
        mergeButton.onClick.AddListener(OnMergeCopiesClicked);
        clone.SetActive(false);
    }

    private void OnMergeCopiesClicked()
    {
        ResolveReferences();
        if (inventoryManager == null) return;

        if (selectedEquipSlot != null && selectedEquipSlot.GetEquippedItem() != null)
        {
            ItemSO eqItem = selectedEquipSlot.GetEquippedItem();
            int prevEqLvl = EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquippedEnhanceLevel(selectedEquipSlot.slotType) : 0;
            if (inventoryManager.TryMergeCopiesIntoEquippedSlot(selectedEquipSlot.slotType, out int used, out int newLvl))
            {
                bool eqAscended = prevEqLvl < ItemSO.RarityAscendMergeThreshold && newLvl >= ItemSO.RarityAscendMergeThreshold && eqItem.CanAscendRarity();
                if (SFXManager.Instance != null)
                {
                    if (eqAscended) SFXManager.Instance.PlayRarityAscend();
                    else SFXManager.Instance.PlayMergeEnhance();
                }
                string eqAsc = newLvl >= ItemSO.RarityAscendMergeThreshold && eqItem.CanAscendRarity() ? $"  [{eqItem.GetRarityDisplayName(newLvl)}!]" : "";
                GameToastUI.Show("ITEM ENHANCED!", $"{eqItem.itemName} +{newLvl} (+{ItemSO.GetEnhanceBonusPercent(newLvl)}%){eqAsc}");
                RefreshEquipmentSlots();
                RefreshInspector();
            }
            return;
        }

        if (selectedSlot != null && selectedSlot.itemSO != null && selectedSlot.itemSO.IsEquippable)
        {
            ItemSO bagItem = selectedSlot.itemSO;
            int prevBagLvl = selectedSlot.enhanceLevel;
            if (inventoryManager.TryMergeCopiesIntoBagSlot(selectedSlot, out int used, out int newLvl))
            {
                bool bagAscended = prevBagLvl < ItemSO.RarityAscendMergeThreshold && newLvl >= ItemSO.RarityAscendMergeThreshold && bagItem.CanAscendRarity();
                if (SFXManager.Instance != null)
                {
                    if (bagAscended) SFXManager.Instance.PlayRarityAscend();
                    else SFXManager.Instance.PlayMergeEnhance();
                }
                string bagAsc = newLvl >= ItemSO.RarityAscendMergeThreshold && bagItem.CanAscendRarity() ? $"  [{bagItem.GetRarityDisplayName(newLvl)}!]" : "";
                GameToastUI.Show("ITEM ENHANCED!", $"{bagItem.itemName} +{newLvl} (+{ItemSO.GetEnhanceBonusPercent(newLvl)}%){bagAsc}");
                EnsureValidSelection();
                RefreshInspector();
            }
        }
    }

    private static void AppendDiff(StringBuilder sb, int delta, string label, string suffix)
    {
        if (delta == 0) return;
        if (sb.Length > 0) sb.Append(", ");
        string hex = delta > 0 ? "#6EFF9A" : "#FF7A7A";
        string sign = delta > 0 ? "+" : "";
        sb.Append($"<color={hex}>{sign}{delta}{suffix} {label}</color>");
    }

    private static void AppendDiffFloat(StringBuilder sb, float delta, string label, string suffix, string fmt)
    {
        if (Mathf.Abs(delta) < 0.005f) return;
        if (sb.Length > 0) sb.Append(", ");
        string hex = delta > 0f ? "#6EFF9A" : "#FF7A7A";
        string sign = delta > 0f ? "+" : "";
        sb.Append($"<color={hex}>{sign}{delta.ToString(fmt)}{suffix} {label}</color>");
    }

    private void OnPrimaryActionClicked()
    {
        ResolveReferences();
        if (inventoryManager == null) return;

        if (selectedEquipSlot != null && selectedEquipSlot.GetEquippedItem() != null)
        {
            if (inventoryManager.UnequipToBag(selectedEquipSlot.slotType))
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlayEquipGear();
                ClearSelection();
                EnsureValidSelection();
                RefreshInspector();
            }
            return;
        }

        if (selectedSlot == null || selectedSlot.itemSO == null || selectedSlot.quantity <= 0) return;

        if (selectedSlot.itemSO.IsEquippable)
        {
            if (inventoryManager.EquipFromBagSlot(selectedSlot))
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlayEquipGear();
                EnsureValidSelection();
                RefreshInspector();
            }
            return;
        }

        if (selectedSlot.blockUseWhileCoolingDown && selectedSlot.IsCoolingDown) return;

        inventoryManager.UseItem(selectedSlot);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayHeal();
        EnsureValidSelection();
        RefreshInspector();
    }

    private void OnPinToNreClicked()
    {
        ResolveReferences();
        if (selectedSlot == null || selectedSlot.itemSO == null || !selectedSlot.itemSO.isUsable || selectedSlot.itemSO.IsEquippable) return;
        if (quickUseSlot == null) return;

        quickUseSlot.SelectQuickUseItem(selectedSlot.itemSO);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        GameToastUI.Show("QUICK-USE PINNED", $"{selectedSlot.itemSO.itemName} equipped to [V] Quick-Use.");
        RefreshInspector();
    }

    private void OnDropClicked()
    {
        ResolveReferences();
        if (selectedSlot == null || selectedSlot.itemSO == null || selectedSlot.quantity <= 0) return;
        if (selectedSlot.itemSO.isQuestItem) return;
        if (inventoryManager == null) return;

        Vector3 dropPos = Vector3.zero;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) dropPos = player.transform.position + new Vector3(0.65f, -0.25f, 0f);

        inventoryManager.DropItem(selectedSlot, dropPos);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        EnsureValidSelection();
        RefreshInspector();
    }

    private void UpdateSlotHighlights()
    {
        if (inventoryManager != null && inventoryManager.inventorySlots != null)
        {
            for (int i = 0; i < inventoryManager.inventorySlots.Length; i++)
            {
                InventorySlot s = inventoryManager.inventorySlots[i];
                if (s != null) s.SetSelectedVisual(s == selectedSlot && IsInspectorActive);
            }
        }

        if (equipmentSlots != null)
        {
            for (int i = 0; i < equipmentSlots.Length; i++)
            {
                EquipmentSlotUI es = equipmentSlots[i];
                if (es != null) es.SetSelectedVisual(es == selectedEquipSlot && IsInspectorActive);
            }
        }
    }

    private void ClearAllSlotHighlights()
    {
        if (inventoryManager != null && inventoryManager.inventorySlots != null)
        {
            for (int i = 0; i < inventoryManager.inventorySlots.Length; i++)
            {
                InventorySlot s = inventoryManager.inventorySlots[i];
                if (s != null) s.SetSelectedVisual(false);
            }
        }

        if (equipmentSlots != null)
        {
            for (int i = 0; i < equipmentSlots.Length; i++)
            {
                EquipmentSlotUI es = equipmentSlots[i];
                if (es != null) es.SetSelectedVisual(false);
            }
        }
    }
}