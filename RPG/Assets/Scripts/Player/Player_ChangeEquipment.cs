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
        if (Keyboard.current == null) return;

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

        if (combat != null) combat.enabled = false;
        if (bow != null) bow.enabled = true;
        if (spear != null) spear.enabled = false;

        if (animator != null)
        {
            animator.SetLayerWeight(0, 1);
            animator.SetLayerWeight(1, 1);
            animator.SetLayerWeight(2, 0);
        }
    }

    public void EquipSpear()
    {
        currentWeapon = WeaponType.Spear;

        if (combat != null) combat.enabled = false;
        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = true;

        if (animator != null)
        {
            animator.SetLayerWeight(0, 1);
            animator.SetLayerWeight(1, 0);
            animator.SetLayerWeight(2, 1);
        }
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1.5f;
    }

    public void EquipSword()
    {
        currentWeapon = WeaponType.Sword;

        if (combat != null) combat.enabled = true;
        if (bow != null) bow.enabled = false;
        if (spear != null) spear.enabled = false;

        if (animator != null)
        {
            animator.SetLayerWeight(0, 1);
            animator.SetLayerWeight(1, 0);
            animator.SetLayerWeight(2, 0);
        }
        if (StatsManager.instance != null) StatsManager.instance.weaponRange = 1f;
    }
}