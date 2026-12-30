using UnityEngine;

public class CombatAnimationBridge : MonoBehaviour
{
    private Player_Combat combatScript;

    private void Awake()
    {
        // Look for Player_Combat on the parent (Root) object
        combatScript = GetComponentInParent<Player_Combat>();
    }

    // This matches the name of your Animation Event
    public void DealDamage()
    {
        if (combatScript != null)
        {
            combatScript.DealDamage();
        }
    }

    // This matches the name of your end-of-animation event
    public void FinishAttack()
    {
        if (combatScript != null)
        {
            combatScript.FinishAttack();
        }
    }
}