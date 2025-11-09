using UnityEngine;

public class YSort : MonoBehaviour
{
    public int typeOffset = 0; // Decoration = 0, Player = 100, Obstacle = 200
    private SpriteRenderer sr;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void LateUpdate()
    {
        sr.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100) + typeOffset;
    }
}