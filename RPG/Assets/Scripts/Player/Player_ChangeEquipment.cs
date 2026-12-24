using UnityEngine;
using UnityEngine.InputSystem;

public class Player_ChangeEquipment : MonoBehaviour
{
    public enum WeaponType { Sword, Bow, Spear }
    public WeaponType currentWeapon = WeaponType.Sword;

    public Player_Combat combat;
    public Player_Bow bow;
    public Player_Spear spear;
    public Animator animator;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<Player_Combat>();
        if (bow == null) bow = GetComponent<Player_Bow>();
        if (spear == null) spear = GetComponent<Player_Spear>();
        if (animator == null) animator = GetComponent<Animator>();
    }

    private void Start()
    {
        switch (currentWeapon)
        {
            case WeaponType.Bow:
                EquipBow();
                break;
            case WeaponType.Spear:
                EquipSpear();
                break;
            default:
                EquipSword();
                break;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            EquipSword();
        if (Keyboard.current.digit2Key.wasPressedThisFrame)
            EquipBow();
        if (Keyboard.current.digit3Key.wasPressedThisFrame)
            EquipSpear();
    }

    public void EquipSword()
    {
        currentWeapon = WeaponType.Sword;

        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = false;
        if (combat != null) combat.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 0f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1f;
    }

    public void EquipBow()
    {
        currentWeapon = WeaponType.Bow;

        if (combat != null) combat.enabled = false;
        if (spear != null) spear.enabled = false;
        if (bow != null) bow.enabled = true;

        ApplyAnimatorLayers(bowWeight: 1f, spearWeight: 0f);
    }

    public void EquipSpear()
    {
        currentWeapon = WeaponType.Spear;

        if (combat != null) combat.enabled = false;
        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = true;

        ApplyAnimatorLayers(bowWeight: 0f, spearWeight: 1f);
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1.5f;
    }

    private void ApplyAnimatorLayers(float bowWeight, float spearWeight)
    {
        if (animator == null) return;
        if (animator.layerCount > 0) animator.SetLayerWeight(0, 1f);
        if (animator.layerCount > 1) animator.SetLayerWeight(1, bowWeight);
        if (animator.layerCount > 2) animator.SetLayerWeight(2, spearWeight);
    }
}
