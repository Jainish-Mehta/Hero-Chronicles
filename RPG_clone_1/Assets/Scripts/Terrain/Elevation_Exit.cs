using UnityEngine;

public class Elevation_Exit : MonoBehaviour
{
    public static int mountainLevel; // shared across all entries/exits

    public Collider2D[] outermountainColliders;
    public Collider2D[] middlemountainColliders;
    public Collider2D[] innermountainColliders;
    public Collider2D[] outerBoundaryColliders;
    public Collider2D[] middleBoundaryColliders;
    public Collider2D[] innerBoundaryColliders;

    public bool isOuterBoundaryActive = true;
    public bool isMiddleBoundaryActive = true;
    public bool isInnerBoundaryActive = true;
    public bool isOuterMountainActive = false;
    public bool isMiddleMountainActive = false;
    public bool isInnerMountainActive = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            if (mountainLevel > 0)
            {
                if (mountainLevel == 1)
                {
                    isOuterBoundaryActive = !isOuterBoundaryActive;
                    foreach (Collider2D col in outerBoundaryColliders)
                        col.enabled = isOuterBoundaryActive;
                    foreach (Collider2D mountain in outermountainColliders)
                        mountain.enabled = isOuterMountainActive;
                    Debug.Log("Outer Boundary toggled: " + isOuterBoundaryActive);
                    mountainLevel--;
                }
                else if (mountainLevel == 2)
                {
                    isMiddleBoundaryActive = !isMiddleBoundaryActive;
                    foreach (Collider2D col in middleBoundaryColliders)
                        col.enabled = isMiddleBoundaryActive;
                    foreach (Collider2D mountain in middlemountainColliders)
                        mountain.enabled = isMiddleMountainActive;
                    Debug.Log("Middle Boundary toggled: " + isMiddleBoundaryActive);
                    mountainLevel--;
                }
                else if (mountainLevel == 3)
                {
                    isInnerBoundaryActive = !isInnerBoundaryActive;
                    foreach (Collider2D col in innerBoundaryColliders)
                        col.enabled = isInnerBoundaryActive;
                    foreach (Collider2D mountain in innermountainColliders)
                        mountain.enabled = isInnerMountainActive;
                    Debug.Log("Inner Boundary toggled: " + isInnerBoundaryActive);
                    mountainLevel--;
                }
            }
            else
            {
                Debug.Log("You are at the lowest elevation already.");
            }
        }
    }

}
