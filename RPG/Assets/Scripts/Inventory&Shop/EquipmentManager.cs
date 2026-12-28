using System;
using UnityEngine;

public class EquipmentManager : MonoBehaviour
{
    public static EquipmentManager Instance { get; private set; }
    public static event Action OnEquipmentChanged;

    [Header("Active Weapon Loadout (Auto-Swapped via 1 / 2 / 3)")]
    public ItemSO equippedSword;
    public ItemSO equippedBow;
    public ItemSO equippedSpear;

    [Header("5 Stat-Only Gear Slots")]
    public ItemSO equippedCrest;
    public ItemSO equippedBracers;
    public ItemSO equippedBoots;
    public ItemSO equippedArmour;
    public ItemSO equippedCrown;

    [Header("Empty Slot Silhouettes (Uniform Pixel Art)")]
    public Sprite silhouetteSword;
    public Sprite silhouetteBow;
    public Sprite silhouetteSpear;
    public Sprite silhouetteCrest;
    public Sprite silhouetteBracers;
    public Sprite silhouetteBoots;
    public Sprite silhouetteArmour;
    public Sprite silhouetteCrown;

    private Player_ChangeEquipment playerEquip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnEquipmentChanged = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        Player_ChangeEquipment.OnActiveWeaponChanged += HandleActiveWeaponChanged;
    }

    private void OnDisable()
    {
        Player_ChangeEquipment.OnActiveWeaponChanged -= HandleActiveWeaponChanged;
    }

    private void Start()
    {
        ResolvePlayerEquip();
        RecalculateAndApplyStats();
    }

    private void ResolvePlayerEquip()
    {
        if (playerEquip == null)
            playerEquip = FindAnyObjectByType<Player_ChangeEquipment>(FindObjectsInactive.Include);
    }

    private void HandleActiveWeaponChanged(Player_ChangeEquipment.WeaponType _)
    {
        RecalculateAndApplyStats();
        OnEquipmentChanged?.Invoke();
    }

    public ItemSO GetEquipped(EquipmentSlotType slot)
    {
        switch (slot)
        {
            case EquipmentSlotType.Sword: return equippedSword;
            case EquipmentSlotType.Bow: return equippedBow;
            case EquipmentSlotType.Spear: return equippedSpear;
            case EquipmentSlotType.Crest: return equippedCrest;
            case EquipmentSlotType.Bracers: return equippedBracers;
            case EquipmentSlotType.Boots: return equippedBoots;
            case EquipmentSlotType.Armour: return equippedArmour;
            case EquipmentSlotType.Crown: return equippedCrown;
            default: return null;
        }
    }

    public Sprite GetEmptySlotSilhouette(EquipmentSlotType slot)
    {
        switch (slot)
        {
            case EquipmentSlotType.Sword: return silhouetteSword;
            case EquipmentSlotType.Bow: return silhouetteBow;
            case EquipmentSlotType.Spear: return silhouetteSpear;
            case EquipmentSlotType.Crest: return silhouetteCrest;
            case EquipmentSlotType.Bracers: return silhouetteBracers;
            case EquipmentSlotType.Boots: return silhouetteBoots;
            case EquipmentSlotType.Armour: return silhouetteArmour;
            case EquipmentSlotType.Crown: return silhouetteCrown;
            default: return null;
        }
    }

    public ItemSO GetActiveWeaponItem()
    {
        ResolvePlayerEquip();
        Player_ChangeEquipment.WeaponType activeType = playerEquip != null
            ? playerEquip.currentWeapon
            : Player_ChangeEquipment.WeaponType.Sword;

        switch (activeType)
        {
            case Player_ChangeEquipment.WeaponType.Bow: return equippedBow;
            case Player_ChangeEquipment.WeaponType.Spear: return equippedSpear;
            default: return equippedSword;
        }
    }

    public bool IsWeaponSlotCurrentlyActive(EquipmentSlotType slot)
    {
        ResolvePlayerEquip();
        Player_ChangeEquipment.WeaponType activeType = playerEquip != null
            ? playerEquip.currentWeapon
            : Player_ChangeEquipment.WeaponType.Sword;

        return (slot == EquipmentSlotType.Sword && activeType == Player_ChangeEquipment.WeaponType.Sword) ||
               (slot == EquipmentSlotType.Bow && activeType == Player_ChangeEquipment.WeaponType.Bow) ||
               (slot == EquipmentSlotType.Spear && activeType == Player_ChangeEquipment.WeaponType.Spear);
    }

    /// <summary>Equips an item into its designated slot and returns whatever was previously in that slot.</summary>
    public ItemSO Equip(ItemSO newItem)
    {
        if (newItem == null || !newItem.IsEquippable) return null;

        ItemSO previous = GetEquipped(newItem.equipSlot);
        SetSlotDirect(newItem.equipSlot, newItem);
        RecalculateAndApplyStats();
        OnEquipmentChanged?.Invoke();
        return previous;
    }

    /// <summary>Unequips a slot and returns the removed ItemSO.</summary>
    public ItemSO Unequip(EquipmentSlotType slot)
    {
        ItemSO previous = GetEquipped(slot);
        if (previous == null) return null;

        SetSlotDirect(slot, null);
        RecalculateAndApplyStats();
        OnEquipmentChanged?.Invoke();
        return previous;
    }

    /// <summary>Used by SaveSystem during Load so stats recalculate cleanly once after all 8 slots are set.</summary>
    public void SetSlotDirect(EquipmentSlotType slot, ItemSO item)
    {
        switch (slot)
        {
            case EquipmentSlotType.Sword: equippedSword = item; break;
            case EquipmentSlotType.Bow: equippedBow = item; break;
            case EquipmentSlotType.Spear: equippedSpear = item; break;
            case EquipmentSlotType.Crest: equippedCrest = item; break;
            case EquipmentSlotType.Bracers: equippedBracers = item; break;
            case EquipmentSlotType.Boots: equippedBoots = item; break;
            case EquipmentSlotType.Armour: equippedArmour = item; break;
            case EquipmentSlotType.Crown: equippedCrown = item; break;
        }
    }

    public void ClearAllEquipped(bool reapplyStats = true)
    {
        equippedSword = null;
        equippedBow = null;
        equippedSpear = null;
        equippedCrest = null;
        equippedBracers = null;
        equippedBoots = null;
        equippedArmour = null;
        equippedCrown = null;

        if (reapplyStats)
        {
            RecalculateAndApplyStats();
            OnEquipmentChanged?.Invoke();
        }
    }

    public void RecalculateAndApplyStats()
    {
        if (StatsManager.instance == null) return;

        StatsManager.EquipmentStatBlock totals = default;

        // Only the currently wielded weapon (1=Sword, 2=Bow, 3=Spear) contributes weapon stats
        Accumulate(ref totals, GetActiveWeaponItem());

        // All 5 stat-only gear slots contribute continuously
        Accumulate(ref totals, equippedCrest);
        Accumulate(ref totals, equippedBracers);
        Accumulate(ref totals, equippedBoots);
        Accumulate(ref totals, equippedArmour);
        Accumulate(ref totals, equippedCrown);

        StatsManager.instance.SetEquipmentBonuses(totals, notifyUI: true);
    }

    private static void Accumulate(ref StatsManager.EquipmentStatBlock totals, ItemSO item)
    {
        if (item == null) return;
        totals.damage += item.damage;
        totals.maxHealth += item.maxHealth;
        totals.defence += item.defence;
        totals.speedPercent += item.speedBoostPercent;
        totals.critChance += item.critChance;
        totals.critDamage += item.critDamage;
        totals.stunTime += item.stunTime;
        totals.hpRegen += item.hpRegen;
    }
}