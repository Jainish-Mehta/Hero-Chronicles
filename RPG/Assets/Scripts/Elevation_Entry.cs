using UnityEngine;

public class Elevation_Entry : MonoBehaviour
{
    public static int mountainLevel = 0; // shared across all entries/exits

    public Collider2D[] outermountainColliders;
    public Collider2D[] middlemountainColliders;
    public Collider2D[] innermountainColliders;
    public Collider2D[] outerBoundaryColliders;
    public Collider2D[] middleBoundaryColliders;
    public Collider2D[] innerBoundaryColliders;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (mountainLevel < 3)
            {
                mountainLevel++;

                if (mountainLevel == 1)
                {
                    foreach (Collider2D mountain in outermountainColliders)
                        mountain.enabled = false;
                }
                else if (mountainLevel == 2)
                {
                    foreach (Collider2D mountain in middlemountainColliders)
                        mountain.enabled = false;
                }
                else if (mountainLevel == 3)
                {
                    foreach (Collider2D mountain in innermountainColliders)
                        mountain.enabled = false;
                }
                
                // Sorting order changes with depth
                SpriteRenderer sr = collision.GetComponent<SpriteRenderer>() ?? collision.GetComponentInChildren<SpriteRenderer>();
                if (sr != null) sr.sortingOrder = 15 + mountainLevel;

                // Activate boundaries based on level
                if (mountainLevel == 1)
                {
                    foreach (Collider2D col in outerBoundaryColliders)
                        col.enabled = true;
                }
                else if (mountainLevel == 3)
                {
                    foreach (Collider2D col in innerBoundaryColliders)
                        col.enabled = true;
                }
                else if (mountainLevel == 2)
                {
                    foreach (Collider2D col in middleBoundaryColliders)
                        col.enabled = true;
                }

                Debug.Log("Entered mountain level: " + mountainLevel);
            }
        }
    }
}
