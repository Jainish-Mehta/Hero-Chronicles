using System;
using UnityEngine;

public class NewElevationExit : MonoBehaviour
{
    public static event Action OnElevationChanged;

    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    [Header("Settings")]
    public int groundSortingOrder = 9;
    public bool logTransitions = true;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.isTrigger || !collision.gameObject.CompareTag("Player")) return;

        GameObject playerRoot = ResolvePlayerRoot(collision);
        Collider2D[] playerColliders = playerRoot.GetComponentsInChildren<Collider2D>();

        ToggleGroup(playerColliders, mountainColliders, ignore: false);
        ToggleGroup(playerColliders, groundColliders, ignore: true);

        Player_SortingSync syncScript = playerRoot.GetComponentInChildren<Player_SortingSync>();
        if (syncScript != null)
        {
            syncScript.SetSortingOrder(groundSortingOrder);
        }
        else
        {
            SpriteRenderer sr = playerRoot.GetComponent<SpriteRenderer>();
            if (sr == null) sr = playerRoot.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = groundSortingOrder;
        }

        OnElevationChanged?.Invoke();

        if (logTransitions)
            Debug.Log($"[Elevation] EXIT '{name}' -> Order {groundSortingOrder} | Mountain=Solid | BoundaryWalls=Ghost");
    }

    private static GameObject ResolvePlayerRoot(Collider2D collision)
    {
        var move = collision.GetComponentInParent<Player_Movement>();
        if (move != null) return move.gameObject;

        var sync = collision.GetComponentInParent<Player_SortingSync>();
        if (sync != null) return sync.gameObject;

        return collision.gameObject;
    }

    private void ToggleGroup(Collider2D[] playerColliders, Collider2D[] targetRefs, bool ignore)
    {
        if (targetRefs == null) return;

        foreach (Collider2D targetRef in targetRefs)
        {
            if (targetRef == null || !targetRef.gameObject.activeInHierarchy) continue;

            Collider2D[] wallColliders = targetRef.GetComponents<Collider2D>();
            foreach (Collider2D wallCol in wallColliders)
            {
                if (wallCol == null || wallCol.isTrigger) continue;
                if (!wallCol.enabled) wallCol.enabled = true;

                foreach (Collider2D playerCol in playerColliders)
                {
                    if (playerCol == null || playerCol.isTrigger) continue;
                    Physics2D.IgnoreCollision(playerCol, wallCol, ignore);
                }
            }
        }
    }
}