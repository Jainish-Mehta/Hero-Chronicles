using UnityEngine;

public class NewElevationEntry : MonoBehaviour
{
    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            Collider2D[] allPlayerColliders = collision.gameObject.GetComponents<Collider2D>();

            // 1. Handle Physics (Colliders)
            foreach (Collider2D playerCol in allPlayerColliders)
            {
                if (playerCol.isTrigger) continue;

                foreach (Collider2D mountain in mountainColliders)
                {
                    Physics2D.IgnoreCollision(playerCol, mountain, true);
                }

                foreach (Collider2D ground in groundColliders)
                {
                    Physics2D.IgnoreCollision(playerCol, ground, false);
                }
            }

            // ---------------------------------------------------------
            // 2. NETWORKED Visual Layer Update (THE FIX)
            // ---------------------------------------------------------

            // We use GetComponentInParent to be safe (in case a child object hit the trigger)
            Player_SortingSync syncScript = collision.gameObject.GetComponentInParent<Player_SortingSync>();

            if (syncScript != null)
            {
                // This sends the message to the Server -> Then to all Clients
                syncScript.SetSortingOrder(20);
            }
            else
            {
                Debug.LogError("Player_SortingSync not found on player!");
            }

            // DELETE THIS LINE:
            // SpriteRenderer sr = collision.gameObject.GetComponent<SpriteRenderer>();
            // if (sr != null) sr.sortingOrder = 20;
        }
    }
}