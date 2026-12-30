using UnityEngine.EventSystems;
using TMPro;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Player_ChangeEquipment : MonoBehaviour
{
    public enum WeaponType { Sword, Bow, Spear }
    public WeaponType currentWeapon = WeaponType.Sword;
    public static event Action<WeaponType> OnActiveWeaponChanged;

    [Header("Combat Scripts")]
    public Player_Combat combat;
    public Player_Bow bow;
    public Player_Spear spear;
    public Animator animator;

    [Header("Weapon Unlock State")]
    public bool bowUnlocked = false;
    public bool spearUnlocked = false;

    [Header("Top HUD Switch Buttons (Auto-Wired)")]
    public Button swordSwitchButton;
    public Button bowSwitchButton;
    public Button spearSwitchButton;
    public Color lockedIconTint = new Color(0.58f, 0.62f, 0.70f, 0.85f);

    [Header("Slot Frame Sprites (Auto-Wired from BackingUI)")]
    public Sprite activeSlotSprite;
    public Sprite inactiveSlotSprite;

    [Header("Mobile Attack Button Sprite Swap (Auto-Wired)")]
    public Image mobileAttackButtonImage;
    public Sprite swordAttackSprite;
    public Sprite bowAttackSprite;
    public Sprite spearAttackSprite;

    private bool hasInitializedWeapon;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<Player_Combat>();
        if (bow == null) bow = GetComponent<Player_Bow>();
        if (spear == null) spear = GetComponent<Player_Spear>();
        if (animator == null) animator = GetComponent<Animator>();
    }

    private void Start()
    {
        if (currentWeapon == WeaponType.Bow && bowUnlocked)
            EquipBow();
        else if (currentWeapon == WeaponType.Spear && spearUnlocked)
            EquipSpear();
        else
            EquipSword();
        hasInitializedWeapon = true;
    }

    private void Update()
    {
        if (PauseManager.IsPaused || IsTypingInUiInputField()) return;
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            EquipSword();
        if (Keyboard.current.digit2Key.wasPressedThisFrame && bowUnlocked)
            EquipBow();
        if (Keyboard.current.digit3Key.wasPressedThisFrame && spearUnlocked)
            EquipSpear();
    }

    [ContextMenu("Test: Unlock Bow & Spear")]
    public void DebugUnlockAllWeapons()
    {
        bowUnlocked = true;
        spearUnlocked = true;
        RefreshWeaponSwitchUI();
    }

    [ContextMenu("Test: Lock Bow & Spear")]
    public void DebugLockExtraWeapons()
    {
        bowUnlocked = false;
        spearUnlocked = false;
        EquipSword();
    }

    public void UnlockBow()
    {
        if (bowUnlocked) return;
        bowUnlocked = true;
        RefreshWeaponSwitchUI();
    }

    public void UnlockSpear()
    {
        if (spearUnlocked) return;
        spearUnlocked = true;
        RefreshWeaponSwitchUI();
    }

    public void RefreshWeaponSwitchUI()
    {
        ApplySwitchButtonState(swordSwitchButton, true, currentWeapon == WeaponType.Sword);
        ApplySwitchButtonState(bowSwitchButton, bowUnlocked, currentWeapon == WeaponType.Bow);
        ApplySwitchButtonState(spearSwitchButton, spearUnlocked, currentWeapon == WeaponType.Spear);
    }

    private void ApplySwitchButtonState(Button btn, bool unlocked, bool isEquipped)
    {
        if (btn == null) return;

        // Keep slot frame (BackingUI_0) 100% opaque even while button is disabled
        ColorBlock cb = btn.colors;
        cb.disabledColor = Color.white;
        btn.colors = cb;

        btn.interactable = unlocked;

        if (activeSlotSprite != null && inactiveSlotSprite != null && btn.TryGetComponent(out Image slotBg))
        {
            slotBg.sprite = isEquipped ? activeSlotSprite : inactiveSlotSprite;
            slotBg.type = Image.Type.Simple;
            slotBg.preserveAspect = true;
            slotBg.color = Color.white;
        }

        Transform iconTf = btn.transform.Find("Button Icon");
        if (iconTf != null && iconTf.TryGetComponent(out Image iconImg))
            iconImg.color = unlocked ? Color.white : lockedIconTint;
    }

    public void EquipSword()
    {
        bool changed = hasInitializedWeapon && currentWeapon != WeaponType.Sword;
        currentWeapon = WeaponType.Sword;

        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = false;
        if (combat != null) combat.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 0f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1f;
        UpdateMobileAttackSprite(swordAttackSprite);
        RefreshWeaponSwitchUI();
        OnActiveWeaponChanged?.Invoke(currentWeapon);
        if (changed && SFXManager.Instance != null) SFXManager.Instance.PlayEquipGear();
    }

    public void EquipBow()
    {
        if (!bowUnlocked) return;

        bool changed = hasInitializedWeapon && currentWeapon != WeaponType.Bow;
        currentWeapon = WeaponType.Bow;

        if (combat != null) combat.enabled = false;
        if (spear != null) spear.enabled = false;
        if (bow != null) bow.enabled = true;

        ApplyAnimatorLayers(bowWeight: 1f, spearWeight: 0f);
        UpdateMobileAttackSprite(bowAttackSprite);
        RefreshWeaponSwitchUI();
        OnActiveWeaponChanged?.Invoke(currentWeapon);
        if (changed && SFXManager.Instance != null) SFXManager.Instance.PlayEquipGear();
    }

    public void EquipSpear()
    {
        if (!spearUnlocked) return;

        bool changed = hasInitializedWeapon && currentWeapon != WeaponType.Spear;
        currentWeapon = WeaponType.Spear;

        if (combat != null) combat.enabled = false;
        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 1f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1.5f;
        UpdateMobileAttackSprite(spearAttackSprite);
        RefreshWeaponSwitchUI();
        OnActiveWeaponChanged?.Invoke(currentWeapon);
        if (changed && SFXManager.Instance != null) SFXManager.Instance.PlayEquipGear();
    }

    private void UpdateMobileAttackSprite(Sprite sprite)
    {
        if (mobileAttackButtonImage != null && sprite != null)
            mobileAttackButtonImage.sprite = sprite;
    }

    private void ApplyAnimatorLayers(float bowWeight, float spearWeight)
    {
        if (animator == null) return;
        if (animator.layerCount > 0) animator.SetLayerWeight(0, 1f);
        if (animator.layerCount > 1) animator.SetLayerWeight(1, bowWeight);
        if (animator.layerCount > 2) animator.SetLayerWeight(2, spearWeight);
    }

    private static bool IsTypingInUiInputField()
    {
        if (EventSystem.current == null) return false;
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        if (sel == null) return false;
        return sel.GetComponent<TMP_InputField>() != null ||
               sel.GetComponentInParent<TMP_InputField>() != null;
    }
}