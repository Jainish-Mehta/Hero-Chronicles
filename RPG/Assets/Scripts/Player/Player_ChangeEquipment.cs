using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Player_ChangeEquipment : MonoBehaviour
{
    public enum WeaponType { Sword, Bow, Spear }
    public WeaponType currentWeapon = WeaponType.Sword;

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
    public Color lockedIconTint = new Color(0.35f, 0.35f, 0.35f, 0.65f);

    [Header("Mobile Attack Button Sprite Swap (Auto-Wired)")]
    public Image mobileAttackButtonImage;
    public Sprite swordAttackSprite;
    public Sprite bowAttackSprite;
    public Sprite spearAttackSprite;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<Player_Combat>();
        if (bow == null) bow = GetComponent<Player_Bow>();
        if (spear == null) spear = GetComponent<Player_Spear>();
        if (animator == null) animator = GetComponent<Animator>();
    }

    private void Start()
    {
        RefreshWeaponSwitchUI();

        if (currentWeapon == WeaponType.Bow && bowUnlocked)
            EquipBow();
        else if (currentWeapon == WeaponType.Spear && spearUnlocked)
            EquipSpear();
        else
            EquipSword();
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            EquipSword();
        if (Keyboard.current.digit2Key.wasPressedThisFrame && bowUnlocked)
            EquipBow();
        if (Keyboard.current.digit3Key.wasPressedThisFrame && spearUnlocked)
            EquipSpear();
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
        ApplySwitchButtonState(swordSwitchButton, true);
        ApplySwitchButtonState(bowSwitchButton, bowUnlocked);
        ApplySwitchButtonState(spearSwitchButton, spearUnlocked);
    }

    private void ApplySwitchButtonState(Button btn, bool unlocked)
    {
        if (btn == null) return;
        btn.interactable = unlocked;

        Transform iconTf = btn.transform.Find("Button Icon");
        if (iconTf != null && iconTf.TryGetComponent(out Image iconImg))
            iconImg.color = unlocked ? Color.white : lockedIconTint;
    }

    public void EquipSword()
    {
        currentWeapon = WeaponType.Sword;

        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = false;
        if (combat != null) combat.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 0f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1f;
        UpdateMobileAttackSprite(swordAttackSprite);
    }

    public void EquipBow()
    {
        if (!bowUnlocked) return;

        currentWeapon = WeaponType.Bow;

        if (combat != null) combat.enabled = false;
        if (spear != null) spear.enabled = false;
        if (bow != null) bow.enabled = true;

        ApplyAnimatorLayers(bowWeight: 1f, spearWeight: 0f);
        UpdateMobileAttackSprite(bowAttackSprite);
    }

    public void EquipSpear()
    {
        if (!spearUnlocked) return;

        currentWeapon = WeaponType.Spear;

        if (combat != null) combat.enabled = false;
        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 1f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1.5f;
        UpdateMobileAttackSprite(spearAttackSprite);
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
}