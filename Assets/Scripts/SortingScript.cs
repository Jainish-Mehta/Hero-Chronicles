using UnityEngine;

public class YSort : MonoBehaviour
{
    // RECOMMENDED OFFSETS: 
    // Items = 0
    // Player = 10 
    // (This gives a 10-point buffer for the Player to always be 'on top')
    public int typeOffset = 0;

    private SpriteRenderer sr;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void LateUpdate()
    {
        if (sr == null) return;

        // Base calculation: Higher Y position = Lower Sorting Order
        int baseOrder = Mathf.RoundToInt(-transform.position.y * 100);

        // Final result: Y-position math + the priority boost
        sr.sortingOrder = baseOrder + typeOffset;
    }
}