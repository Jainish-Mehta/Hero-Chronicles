using UnityEngine;

public class NewElevationExit : MonoBehaviour
{
    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            Collider2D[] allPlayerColliders = collision.gameObject.GetComponents<Collider2D>();

            // 1. Handle Physics
            foreach (Collider2D playerCol in allPlayerColliders)
            {
                if (playerCol.isTrigger) continue;

                foreach (Collider2D mountain in mountainColliders)
                {
                    Physics2D.IgnoreCollision(playerCol, mountain, false); // Make Cliff Solid
                }

                foreach (Collider2D ground in groundColliders)
                {
                    Physics2D.IgnoreCollision(playerCol, ground, true); // Make Boundary Ghost
                }
            }

            // ---------------------------------------------------------
            // 2. NETWORKED Visual Layer Update (THE FIX)
            // ---------------------------------------------------------
            Player_SortingSync syncScript = collision.gameObject.GetComponentInParent<Player_SortingSync>();

            if (syncScript != null)
            {
                // Tell the Server we are back on the ground (Order 9)
                syncScript.SetSortingOrder(9);
            }
            else
            {
                Debug.LogError("Player_SortingSync not found on player!");
            }

            // DELETE THIS LINE:
            // SpriteRenderer sr = collision.gameObject.GetComponent<SpriteRenderer>();
            // if (sr != null) sr.sortingOrder = 9;
        }
    }
}