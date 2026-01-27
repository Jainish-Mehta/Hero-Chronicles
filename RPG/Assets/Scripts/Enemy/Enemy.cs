using UnityEngine;

public class Enemy : MonoBehaviour
{
    public int damage = 1;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerHealth health = collision.gameObject.GetComponent<PlayerHealth>();

            if (health != null)
            {
                // CHANGE: Use 'ChangeHealth' (Capital C) to match the new script
                health.ChangeHealth(-damage);
            }
        }
    }
}