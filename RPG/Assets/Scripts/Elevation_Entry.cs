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
    
    public bool isOuterBoundaryActive = false;
    public bool isMiddleBoundaryActive = false;
    public bool isInnerBoundaryActive = false;
    public bool isOuterMountainActive = true;
    public bool isMiddleMountainActive = true;
    public bool isInnerMountainActive = true;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (mountainLevel == 1)
            {
                isOuterBoundaryActive = !isOuterBoundaryActive;
                foreach (Collider2D col in outerBoundaryColliders)
                    col.enabled = isOuterBoundaryActive;
                foreach (Collider2D mountain in outermountainColliders)
                    mountain.enabled = isOuterMountainActive;
                Debug.Log("Outer Boundary toggled: " + isOuterBoundaryActive);
                mountainLevel++;
            }
            else if (mountainLevel == 2)
            {
                isMiddleBoundaryActive = !isMiddleBoundaryActive;
                foreach (Collider2D col in middleBoundaryColliders)
                    col.enabled = isMiddleBoundaryActive;
                foreach (Collider2D mountain in middlemountainColliders)
                    mountain.enabled = isMiddleMountainActive;
                Debug.Log("Middle Boundary toggled: " + isMiddleBoundaryActive);
                mountainLevel++;
            }
            else if (mountainLevel == 3)
            {
                isInnerBoundaryActive = !isInnerBoundaryActive;
                foreach (Collider2D col in innerBoundaryColliders)
                    col.enabled = isInnerBoundaryActive;
                foreach (Collider2D mountain in innermountainColliders)
                    mountain.enabled = isInnerMountainActive;
                Debug.Log("Inner Boundary toggled: " + isInnerBoundaryActive);
            }
        }
    }

}
