using UnityEngine;

public class Enemy_Combat : MonoBehaviour
{
    public float damage = 10f;
    public float knockbackForce = 5f;
    public float stunTime = 0.2f;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // 1. Check if we hit the Player
        if (collision.gameObject.CompareTag("Player"))
        {
            // 2. Get the NEW script name (Player_Movement)
            Player_Movement playerMove = collision.gameObject.GetComponent<Player_Movement>();

            // 3. Get the Health script
            PlayerHealth health = collision.gameObject.GetComponent<PlayerHealth>();

            // --- DEAL DAMAGE ---
            if (health != null)
            {
                // Convert float damage to int for the Health script
                health.ChangeHealth(-(int)damage);
            }

            // --- APPLY KNOCKBACK ---
            if (playerMove != null)
            {
                // Fix: Pass 'transform' (the enemy's position), not the gameObject
                playerMove.Knockback(transform, knockbackForce, stunTime);
            }
        }
    }
}