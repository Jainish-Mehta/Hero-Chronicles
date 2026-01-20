using UnityEngine;
using UnityEngine.InputSystem;

public class Player_ChangeEquipment : MonoBehaviour
{
    public enum WeaponType { Sword, Bow, Spear }
    public WeaponType currentWeapon;

    public Player_Combat combat;
    public Player_Bow bow;
    public Player_Spear spear;
    public Animator animator;

    void Update()
    {
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            EquipSword();
        if (Keyboard.current.digit2Key.wasPressedThisFrame)
            EquipBow();
        if (Keyboard.current.digit3Key.wasPressedThisFrame)
            EquipSpear();
    }

    public void EquipBow()
    {
        currentWeapon = WeaponType.Bow;

        combat.enabled = false;
        bow.enabled = true;
        spear.enabled = false;

        animator.SetLayerWeight(0, 1); // Base locomotion ON
        animator.SetLayerWeight(1, 1); // Bow layer ON
        animator.SetLayerWeight(2, 0); // Spear layer OFF
    }

    public void EquipSpear()
    {
        currentWeapon = WeaponType.Spear;

        combat.enabled = false;
        bow.enabled = false;
        spear.enabled = true;

        animator.SetLayerWeight(0, 1);
        animator.SetLayerWeight(1, 0);
        animator.SetLayerWeight(2, 1);
        StatsManager.instance.weaponRange = 1.5f;
    }

    public void EquipSword()
    {
        currentWeapon = WeaponType.Sword;

        combat.enabled = true;
        bow.enabled = false;
        spear.enabled = false;

        animator.SetLayerWeight(0, 1);
        animator.SetLayerWeight(1, 0);
        animator.SetLayerWeight(2, 0);
        StatsManager.instance.weaponRange = 1f;
    }
}
