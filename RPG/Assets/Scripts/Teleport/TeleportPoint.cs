using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

public class TeleportPoint : MonoBehaviour
{
    public static event Action<TeleportPoint> OnWaypointUnlocked;
    public static event Action<TeleportPoint> OnPlayerStandingOnWaypointChanged;

    [Header("Waypoint Identity")]
    public string waypointId;
    public string waypointName = "Teleport Waypoint";
    public string regionName = "";
    public bool startsUnlocked = false;

    [Header("Teleport Settings")]
    public Transform[] teleportTargets;
    public float teleportDelay = 2f;
    public Vector3 teleportOffset = new Vector3(0f, -1.6f, 0f);
    public FadeInOut fadeInOut;

    [Header("3D Split Tower Renderers (Bottom = Below Player, Top = Above Player)")]
    public SpriteRenderer baseRenderer;
    public SpriteRenderer topRenderer;
    public Sprite unlockedBottomSprite;
    public Sprite unlockedTopSprite;
    public Sprite lockedBottomSprite;
    public Sprite lockedTopSprite;
    public int baseSortingOffset = -1;
    public int topSortingOffset = 2;

    [Header("Legacy Fallback Sprites")]
    public Sprite unlockedWorldSprite;
    public Sprite lockedWorldSprite;

    private static bool isGlobalTeleporting;
    private SpriteRenderer rootSr;
    private bool playerStandingHere;

    public string WaypointKey =>
        "Dungeon_WP_" + (string.IsNullOrWhiteSpace(waypointId) ? gameObject.name : waypointId.Trim());

    public bool IsUnlocked => startsUnlocked || PlayerPrefs.GetInt(WaypointKey, 0) == 1;

    private void Awake()
    {
        rootSr = GetComponent<SpriteRenderer>();
        ResolveSplitRenderers();

        if (string.IsNullOrWhiteSpace(waypointId))
            waypointId = gameObject.name;

        RefreshWorldVisual();
    }

    private void OnDisable()
    {
        if (playerStandingHere)
        {
            playerStandingHere = false;
            OnPlayerStandingOnWaypointChanged?.Invoke(null);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerStandingHere = true;
        SyncSortingRelativeToPlayer(other);

        if (!IsUnlocked)
            UnlockWaypoint();

        OnPlayerStandingOnWaypointChanged?.Invoke(this);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        SyncSortingRelativeToPlayer(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        if (playerStandingHere)
        {
            playerStandingHere = false;
            OnPlayerStandingOnWaypointChanged?.Invoke(null);
        }
    }

    public void UnlockWaypoint()
    {
        if (IsUnlocked) return;

        PlayerPrefs.SetInt(WaypointKey, 1);
        PlayerPrefs.Save();
        RefreshWorldVisual();

        Debug.Log($"[TeleportPoint] Discovered waypoint: {waypointName}");
        if (SFXManager.Instance != null) SFXManager.Instance.PlayWaypointUnlock();
        OnWaypointUnlocked?.Invoke(this);
    }

    public void RefreshWorldVisual()
    {
        ResolveSplitRenderers();

        if (baseRenderer != null && topRenderer != null)
        {
            if (rootSr != null) rootSr.enabled = false;

            Sprite bot = IsUnlocked ? unlockedBottomSprite : lockedBottomSprite;
            Sprite top = IsUnlocked ? unlockedTopSprite : lockedTopSprite;

            if (bot != null) { baseRenderer.sprite = bot; baseRenderer.color = Color.white; }
            if (top != null) { topRenderer.sprite = top; topRenderer.color = Color.white; }
            return;
        }

        if (rootSr == null) rootSr = GetComponent<SpriteRenderer>();
        if (rootSr == null) return;

        Sprite fallback = IsUnlocked ? unlockedWorldSprite : lockedWorldSprite;
        if (fallback != null)
        {
            rootSr.enabled = true;
            rootSr.sprite = fallback;
            rootSr.color = Color.white;
        }
    }

    private void ResolveSplitRenderers()
    {
        if (baseRenderer == null)
        {
            Transform b = transform.Find("TowerBottom");
            if (b != null) baseRenderer = b.GetComponent<SpriteRenderer>();
        }
        if (topRenderer == null)
        {
            Transform t = transform.Find("TowerTop");
            if (t != null) topRenderer = t.GetComponent<SpriteRenderer>();
        }
    }

    private void SyncSortingRelativeToPlayer(Collider2D playerCol)
    {
        if (baseRenderer == null || topRenderer == null || playerCol == null) return;

        SpriteRenderer playerSr = playerCol.GetComponent<SpriteRenderer>();
        if (playerSr == null) playerSr = playerCol.GetComponentInChildren<SpriteRenderer>();
        if (playerSr == null) return;

        baseRenderer.sortingLayerID = playerSr.sortingLayerID;
        baseRenderer.sortingOrder = playerSr.sortingOrder + baseSortingOffset;

        topRenderer.sortingLayerID = playerSr.sortingLayerID;
        topRenderer.sortingOrder = playerSr.sortingOrder + topSortingOffset;
    }

    public void TeleportPlayerHere(Transform player)
    {
        if (player == null || isGlobalTeleporting || !IsUnlocked) return;

        if (fadeInOut == null)
            fadeInOut = FindAnyObjectByType<FadeInOut>();

        StartCoroutine(FadeAndTeleportToThis(player));
    }

    private IEnumerator FadeAndTeleportToThis(Transform player)
    {
        isGlobalTeleporting = true;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayWaypointTeleport();

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        ZeroVelocity(rb);

        string title = string.IsNullOrWhiteSpace(regionName) ? waypointName : regionName;

        if (fadeInOut != null)
        {
            yield return StartCoroutine(fadeInOut.FadeTeleportSequence(title, () =>
            {
                MovePlayerAndSnapCamera(player, rb);
            }));
        }
        else
        {
            MovePlayerAndSnapCamera(player, rb);
        }

        isGlobalTeleporting = false;
    }

    private void MovePlayerAndSnapCamera(Transform player, Rigidbody2D rb)
    {
        Vector3 oldPos = player.position;
        Vector3 newPos = transform.position + teleportOffset;
        Vector3 delta = newPos - oldPos;

        ZeroVelocity(rb);
        player.position = newPos;
        if (rb != null) rb.position = newPos;
        ZeroVelocity(rb);

        // Snap Cinemachine virtual cameras immediately (prevents pan/shake across the map)
        bool notifiedCinemachine = false;
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null) continue;
            MethodInfo warpMethod = mb.GetType().GetMethod(
                "OnTargetObjectWarped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(Transform), typeof(Vector3) },
                null);

            if (warpMethod != null)
            {
                warpMethod.Invoke(mb, new object[] { player, delta });
                notifiedCinemachine = true;
            }
        }

        // Also snap Main Camera directly in case it uses a simple follow script
        if (!notifiedCinemachine && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Camera.main.transform.position = new Vector3(newPos.x, newPos.y, camPos.z);
        }
    }

    private static void ZeroVelocity(Rigidbody2D rb)
    {
        if (rb == null) return;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
    }
}
