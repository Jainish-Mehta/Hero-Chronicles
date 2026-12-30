using UnityEngine;

public class VfxAutoDestroy : MonoBehaviour
{
    public bool autoDestroy = true;
    public float lifetime = 0.5f;

    private void Start()
    {
        if (autoDestroy && lifetime > 0f)
            Destroy(gameObject, lifetime);
    }

    public void SyncSorting(SpriteRenderer reference, int orderOffset = 2)
    {
        if (reference == null) return;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
        if (sr == null) return;

        sr.sortingLayerID = reference.sortingLayerID;
        sr.sortingOrder = reference.sortingOrder + orderOffset;
    }
}