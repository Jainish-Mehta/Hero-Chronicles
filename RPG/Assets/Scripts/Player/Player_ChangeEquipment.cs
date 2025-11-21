using UnityEngine;

public class Player_ChangeEquipment : MonoBehaviour
{
    public Player_Combat combat;
    public Player_Bow bow;
    public Player_Spear spear;
    public Animator animator;



    void Update()
    {
        if (Input.GetButtonDown("Change Equipment To Bow"))
        {
            EquipBow();
        }
        if (Input.GetButtonDown("Change Equipment To Spear"))
        {
            EquipSpear();
        }
        if (Input.GetButtonDown("Change Equipment To Sword"))
        {
            EquipSword();
        }
    }

    private void EquipBow()
    {
        combat.enabled = false;
        bow.enabled = true;
        spear.enabled = false;

        animator.SetLayerWeight(0, 1); // Base locomotion ON
        animator.SetLayerWeight(1, 1); // Bow layer ON
        animator.SetLayerWeight(2, 0); // Spear layer OFF
    }

    private void EquipSpear()
    {
        combat.enabled = false;
        bow.enabled = false;
        spear.enabled = true;

        animator.SetLayerWeight(0, 1); // Base locomotion ON
        animator.SetLayerWeight(1, 0); // Bow layer OFF
        animator.SetLayerWeight(2, 1); // Spear layer ON
        StatsManager.instance.weaponRange = 1.5f;
    }

    private void EquipSword()
    {
        combat.enabled = true;
        bow.enabled = false;
        spear.enabled = false;

        animator.SetLayerWeight(0, 1); // Base locomotion ON
        animator.SetLayerWeight(1, 0); // Bow layer OFF
        animator.SetLayerWeight(2, 0); // Spear layer OFF
        StatsManager.instance.weaponRange = 1f;
    }
}
