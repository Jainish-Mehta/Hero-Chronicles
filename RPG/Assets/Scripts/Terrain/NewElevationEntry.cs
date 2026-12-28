using System;
using System.Collections.Generic;
using UnityEngine;

public class NewElevationEntry : MonoBehaviour
{
    public static event Action OnElevationChanged;

    private static readonly List<NewElevationEntry> ActiveEntries = new List<NewElevationEntry>();

    public Collider2D[] mountainColliders;
    public Collider2D[] groundColliders;

    [Header("Settings")]
    public int elevatedSortingOrder = 20;

    [Tooltip("Initializes ground state on Start: mountain solid, upper boundary wall enabled but ghosted for ground actors.")]
    public bool initializeGroundStateOnStart = true;

    public bool logTransitions = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveEntries.Clear();
    }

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
            ApplyCollisions(player, ignoreMountain: false, ignoreGround: true);

        foreach (Enemy_Movement enemy in FindObjectsByType<Enemy_Movement>(FindObjectsInactive.Include))
        {
            if (enemy != null) IgnoreGroundCollidersForActor(enemy.gameObject);
        }

        foreach (NPC npc in FindObjectsByType<NPC>(FindObjectsInactive.Include))
        {
            if (npc != null) IgnoreGroundCollidersForActor(npc.gameObject);
        }
    }

    // Collects all mountain & upper-boundary colliders across active elevation entries for Dual-Elevation A* baking
    public static void CollectElevationColliderSets(HashSet<Collider2D> mountainSet, HashSet<Collider2D> upperBoundarySet)
    {
        NewElevationEntry[] allEntries = FindObjectsByType<NewElevationEntry>(FindObjectsInactive.Include);
        for (int i = 0; i < allEntries.Length; i++)
        {
            NewElevationEntry entry = allEntries[i];
            if (entry == null) continue;
            AddSolidCollidersToSet(entry.mountainColliders, mountainSet);
            AddSolidCollidersToSet(entry.groundColliders, upperBoundarySet);
        }
    }

    private static void AddSolidCollidersToSet(Collider2D[] refs, HashSet<Collider2D> targetSet)
    {
        if (refs == null || targetSet == null) return;
        for (int i = 0; i < refs.Length; i++)
        {
            Collider2D c = refs[i];
            if (c == null) continue;
            Collider2D[] attached = c.GetComponents<Collider2D>();
            for (int j = 0; j < attached.Length; j++)
            {
                if (attached[j] != null && !attached[j].isTrigger)
                    targetSet.Add(attached[j]);
            }
        }
    }

    // Restores exact ground or plateau collision & sorting state for Player (SaveSystem / Respawn)
    public static void RestorePlayerElevation(GameObject playerRoot, bool isElevated, int sortingOrder)
    {
        SyncActorElevation(playerRoot, isElevated, sortingOrder);
    }

    // Syncs any actor (Player, Escort Companion, NPC) to Ground or Elevated collision + sorting rules
    public static void SyncActorElevation(GameObject actorRoot, bool isElevated, int sortingOrder = -1)
    {
        if (actorRoot == null) return;

        NewElevationEntry[] allEntries = FindObjectsByType<NewElevationEntry>(FindObjectsInactive.Include);
        for (int i = 0; i < allEntries.Length; i++)
        {
            if (allEntries[i] != null)
                allEntries[i].ApplyCollisions(actorRoot, ignoreMountain: isElevated, ignoreGround: !isElevated);
        }

        int finalOrder = sortingOrder > 0 ? sortingOrder : (isElevated ? 20 : 9);
        Player_SortingSync syncScript = actorRoot.GetComponentInChildren<Player_SortingSync>();
        if (syncScript != null)
        {
            syncScript.SetSortingOrder(finalOrder);
        }
        else
        {
            SpriteRenderer sr = actorRoot.GetComponent<SpriteRenderer>();
            if (sr == null) sr = actorRoot.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = finalOrder;
        }
    }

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

        SpriteRenderer sr = actor.GetComponent<SpriteRenderer>();
        if (sr == null) sr = actor.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sortingOrder >= 15) return;

        Collider2D[] actorColliders = actor.GetComponentsInChildren<Collider2D>(true);
        ToggleGroup(actorColliders, groundColliders, ignore: true);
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
            SpriteRenderer sr = playerRoot.GetComponent<SpriteRenderer>();
            if (sr == null) sr = playerRoot.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = elevatedSortingOrder;
        }

        OnElevationChanged?.Invoke();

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

    private int ApplyCollisions(GameObject actorRoot, bool ignoreMountain, bool ignoreGround)
    {
        Collider2D[] actorColliders = actorRoot.GetComponentsInChildren<Collider2D>();
        ToggleGroup(actorColliders, mountainColliders, ignoreMountain);
        int activeGroundWalls = ToggleGroup(actorColliders, groundColliders, ignoreGround);

        if (!ignoreGround && activeGroundWalls == 0)
            Debug.LogWarning($"[Elevation] '{name}' has 0 active non-trigger colliders in groundColliders!");

        return activeGroundWalls;
    }

    private int ToggleGroup(Collider2D[] actorColliders, Collider2D[] targetRefs, bool ignore)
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