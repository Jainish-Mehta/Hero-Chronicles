using System.Collections.Generic;
using UnityEngine;

public class NewElevationEntry : MonoBehaviour
{
    private static readonly List<NewElevationEntry> ActiveEntries = new List<NewElevationEntry>();

    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    [Header("Settings")]
    public int elevatedSortingOrder = 20;

    [Tooltip("Initializes ground state on Start: mountain solid, upper boundary wall enabled but ghosted for ground actors.")]
    public bool initializeGroundStateOnStart = true;

    public bool logTransitions = false;

    private void OnEnable()
    {
        if (!ActiveEntries.Contains(this))
            ActiveEntries.Add(this);
    }

    private void OnDisable()
    {
        ActiveEntries.Remove(this);
    }

    private void Start()
    {
        if (!initializeGroundStateOnStart) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            ApplyCollisions(player, ignoreMountain: false, ignoreGround: true);
        }

        // Prevent enabled MountainBoundry walls from trapping ground-level enemies & NPCs
        foreach (Enemy_Movement enemy in FindObjectsByType<Enemy_Movement>(FindObjectsInactive.Include))
        {
            if (enemy != null) IgnoreGroundCollidersForActor(enemy.gameObject);
        }

        foreach (NPC npc in FindObjectsByType<NPC>(FindObjectsInactive.Include))
        {
            if (npc != null) IgnoreGroundCollidersForActor(npc.gameObject);
        }
    }

    // Called by newly spawned enemies (e.g., EnemyRespawnManager clones) on Start
    public static void IgnoreGroundBoundariesFor(GameObject actor)
    {
        if (actor == null) return;
        foreach (NewElevationEntry entry in ActiveEntries)
        {
            if (entry != null) entry.IgnoreGroundCollidersForActor(actor);
        }
    }

    private void IgnoreGroundCollidersForActor(GameObject actor)
    {
        if (actor == null || groundColliders == null || groundColliders.Length == 0) return;

        // Leave actors that intentionally start elevated (Order 15+) constrained by the plateau wall
        SpriteRenderer sr = actor.GetComponent<SpriteRenderer>() ?? actor.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sortingOrder >= 15) return;

        Collider2D[] actorColliders = actor.GetComponentsInChildren<Collider2D>(true);
        ToggleGroup(actorColliders, groundColliders, ignore: true, "groundColliders");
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
            SpriteRenderer sr = playerRoot.GetComponent<SpriteRenderer>() ?? playerRoot.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = elevatedSortingOrder;
        }

        if (logTransitions)
            Debug.Log($"[Elevation] ENTER '{name}' -> Order {elevatedSortingOrder} | Mountain=Ghost | BoundaryWallsSolid={solidGroundCount}");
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
            Debug.LogWarning($"[Elevation] '{name}' has 0 active non-trigger colliders in groundColliders!");
        }

        return activeGroundWalls;
    }

    private int ToggleGroup(Collider2D[] actorColliders, Collider2D[] targetRefs, bool ignore, string groupName)
    {
        if (targetRefs == null || targetRefs.Length == 0) return 0;

        int validTargetCount = 0;
        foreach (Collider2D targetRef in targetRefs)
        {
            if (targetRef == null || !targetRef.gameObject.activeInHierarchy) continue;

            Collider2D[] wallColliders = targetRef.GetComponents<Collider2D>();
            foreach (Collider2D wallCol in wallColliders)
            {
                if (wallCol == null || wallCol.isTrigger) continue;
                if (!wallCol.enabled) wallCol.enabled = true;
                validTargetCount++;

                foreach (Collider2D actorCol in actorColliders)
                {
                    if (actorCol == null || actorCol.isTrigger) continue;
                    Physics2D.IgnoreCollision(actorCol, wallCol, ignore);
                }
            }
        }

        return validTargetCount;
    }
}