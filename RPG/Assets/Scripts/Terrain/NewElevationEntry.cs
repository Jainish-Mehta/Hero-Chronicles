using UnityEngine;

public class NewElevationEntry : MonoBehaviour
{
    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    [Header("Settings")]
    public int elevatedSortingOrder = 20;
    [Tooltip("Initializes ground state on Start: mountain solid, upper boundary wall enabled but ghosted for player.")]
    public bool initializeGroundStateOnStart = true;
    public bool logTransitions = true;

    private void Start()
    {
        if (!initializeGroundStateOnStart) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        ApplyCollisions(player, ignoreMountain: false, ignoreGround: true);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.isTrigger || !collision.gameObject.CompareTag("Player")) return;

        GameObject playerRoot = ResolvePlayerRoot(collision);
        int solidGroundCount = ApplyCollisions(playerRoot, ignoreMountain: true, ignoreGround: false);

        Player_SortingSync syncScript = playerRoot.GetComponentInChildren<Player_SortingSync>();
        if (syncScript != null)
        {
            syncScript.SetSortingOrder(elevatedSortingOrder);
        }
        else
        {
            SpriteRenderer sr = playerRoot.GetComponent<SpriteRenderer>()
                ?? playerRoot.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = elevatedSortingOrder;
        }

        if (logTransitions)
            Debug.Log($"[Elevation] ENTER '{name}' -> Order {elevatedSortingOrder} | Mountain=Ghost | BoundaryWalls Solid={solidGroundCount}");
    }

    private static GameObject ResolvePlayerRoot(Collider2D collision)
    {
        var move = collision.GetComponentInParent<Player_Movement>();
        if (move != null) return move.gameObject;

        var sync = collision.GetComponentInParent<Player_SortingSync>();
        if (sync != null) return sync.gameObject;

        return collision.gameObject;
    }

    private int ApplyCollisions(GameObject playerRoot, bool ignoreMountain, bool ignoreGround)
    {
        Collider2D[] playerColliders = playerRoot.GetComponentsInChildren<Collider2D>();

        ToggleGroup(playerColliders, mountainColliders, ignoreMountain, "mountainColliders");
        int activeGroundWalls = ToggleGroup(playerColliders, groundColliders, ignoreGround, "groundColliders");

        if (!ignoreGround && activeGroundWalls == 0)
        {
            Debug.LogWarning($"[Elevation] '{name}' has 0 active non-trigger colliders in groundColliders! Assign the mountain boundary wall and ensure its GameObject is active.");
        }

        return activeGroundWalls;
    }

    private int ToggleGroup(Collider2D[] playerColliders, Collider2D[] targetRefs, bool ignore, string groupName)
    {
        if (targetRefs == null || targetRefs.Length == 0) return 0;

        int validTargetCount = 0;

        foreach (Collider2D targetRef in targetRefs)
        {
            if (targetRef == null) continue;

            if (!targetRef.gameObject.activeInHierarchy)
            {
                Debug.LogWarning($"[Elevation] '{name}' -> {groupName} target '{targetRef.name}' GameObject is INACTIVE! Enable it in the Hierarchy.");
                continue;
            }

            // Toggle ALL Collider2D components on the wall (handles TilemapCollider2D + CompositeCollider2D together)
            Collider2D[] wallColliders = targetRef.GetComponents<Collider2D>();
            foreach (Collider2D wallCol in wallColliders)
            {
                if (wallCol == null) continue;

                if (wallCol.isTrigger)
                {
                    Debug.LogWarning($"[Elevation] '{name}' -> {groupName} collider on '{wallCol.name}' ({wallCol.GetType().Name}) has Is Trigger checked, so it cannot block the player!");
                    continue;
                }

                if (!wallCol.enabled) wallCol.enabled = true;
                validTargetCount++;

                foreach (Collider2D playerCol in playerColliders)
                {
                    if (playerCol == null || playerCol.isTrigger) continue;
                    Physics2D.IgnoreCollision(playerCol, wallCol, ignore);
                }
            }
        }

        return validTargetCount;
    }
}
