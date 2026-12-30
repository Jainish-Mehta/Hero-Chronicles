using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[DisallowMultipleComponent]
public class PlayerFootstepSFX : MonoBehaviour
{
    [Header("Cadence & Detection")]
    public float stepInterval = 0.30f;
    public float minMoveSpeed = 0.35f;
    public Vector2 feetOffset = new Vector2(0f, -0.35f);

    [Header("Tilemap Surface Keywords (Calibrated to SinglePlayerScene)")]
    public string[] woodKeywords  = { "bridge", "wood", "plank", "dock", "pier" };
    public string[] stoneKeywords = { "path", "noncollisionhigh", "stone", "cobble", "plateau", "stair", "ruin", "fort" };
    public string[] sandKeywords  = { "beachground", "beach", "sand", "desert", "shore", "dune" };
    public string[] grassKeywords = { "noncollisionlow", "grass", "turf", "meadow", "field" };

    private Rigidbody2D rb;
    private PlayerHealth playerHealth;
    private float stepTimer;
    private readonly List<TilemapEntry> cachedTilemaps = new List<TilemapEntry>();
    private float tilemapRefreshTimer;

    private struct TilemapEntry
    {
        public Tilemap tilemap;
        public FootstepSurface surface;
        public int sortPriority;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    private void Start()
    {
        RefreshTilemapCache();
        stepTimer = 0.10f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0.01f) return;
        if (playerHealth != null && playerHealth.CurrentHealth <= 0) return;

        if (cachedTilemaps.Count == 0)
        {
            tilemapRefreshTimer -= Time.deltaTime;
            if (tilemapRefreshTimer <= 0f)
            {
                tilemapRefreshTimer = 2f;
                RefreshTilemapCache();
            }
        }

        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb == null) return;

        float speed = rb.linearVelocity.magnitude;
        if (speed < minMoveSpeed)
        {
            stepTimer = Mathf.Min(stepTimer, 0.08f);
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            FootstepSurface surface = DetectSurfaceAtFeet();
            if (SFXManager.Instance != null)
                SFXManager.Instance.PlayFootstep(surface);

            float speedFactor = Mathf.Clamp(speed / 4.5f, 0.85f, 1.35f);
            stepTimer = stepInterval / speedFactor;
        }
    }

    public void RefreshTilemapCache()
    {
        cachedTilemaps.Clear();
        Tilemap[] all = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);
        for (int i = 0; i < all.Length; i++)
        {
            Tilemap tm = all[i];
            if (tm == null) continue;

            string lower = tm.name.ToLowerInvariant().Replace(" ", "");
            if (IsIgnoredNonFloorTilemap(lower))
                continue;

            if (!TryClassifySurface(lower, out FootstepSurface surf, out int layerBonus))
                continue;

            TilemapRenderer tr = tm.GetComponent<TilemapRenderer>();
            int sortOrder = tr != null ? tr.sortingOrder : 0;

            cachedTilemaps.Add(new TilemapEntry
            {
                tilemap = tm,
                surface = surf,
                sortPriority = sortOrder + layerBonus
            });
        }

        cachedTilemaps.Sort((a, b) => b.sortPriority.CompareTo(a.sortPriority));
    }

    private static bool IsIgnoredNonFloorTilemap(string lowerNoSpaces)
    {
        if (lowerNoSpaces.Contains("water") || lowerNoSpaces.Contains("ocean") ||
            lowerNoSpaces.Contains("sea") || lowerNoSpaces.Contains("foam") ||
            lowerNoSpaces.Contains("boundry") || lowerNoSpaces.Contains("boundary") ||
            lowerNoSpaces.Contains("tree") || lowerNoSpaces.Contains("permanentcollision"))
            return true;

        // Skip CollisionHigh / CollisionLow cliff & obstacle layers, while keeping NonCollisionHigh / NonCollisionLow
        if (lowerNoSpaces.Contains("collision") && !lowerNoSpaces.Contains("noncollision"))
            return true;

        return false;
    }

    private bool TryClassifySurface(string lowerNoSpaces, out FootstepSurface surface, out int bonus)
    {
        if (MatchesAny(lowerNoSpaces, woodKeywords))
        {
            surface = FootstepSurface.Wood;
            bonus = 500; // Bridges always win over underlying terrain
            return true;
        }
        if (lowerNoSpaces.Contains("path"))
        {
            surface = FootstepSurface.Stone;
            bonus = 300; // Cobblestone paths win over base ground
            return true;
        }
        if (MatchesAny(lowerNoSpaces, stoneKeywords))
        {
            surface = FootstepSurface.Stone;
            bonus = 200; // Elevated NonCollisionHigh plateaus win over base ground
            return true;
        }
        if (MatchesAny(lowerNoSpaces, sandKeywords))
        {
            surface = FootstepSurface.Sand;
            bonus = 0; // BeachGround uses actual sortingOrder vs NonCollisionLow
            return true;
        }
        if (MatchesAny(lowerNoSpaces, grassKeywords))
        {
            surface = FootstepSurface.Grass;
            bonus = 0; // NonCollisionLow uses actual sortingOrder vs BeachGround
            return true;
        }

        surface = FootstepSurface.Grass;
        bonus = 0;
        return false;
    }

    private static bool MatchesAny(string text, string[] keywords)
    {
        if (keywords == null) return false;
        for (int i = 0; i < keywords.Length; i++)
        {
            if (!string.IsNullOrEmpty(keywords[i]) && text.Contains(keywords[i]))
                return true;
        }
        return false;
    }

    private FootstepSurface DetectSurfaceAtFeet()
    {
        Vector3 probeWorld = transform.position + new Vector3(feetOffset.x, feetOffset.y, 0f);
        for (int i = 0; i < cachedTilemaps.Count; i++)
        {
            TilemapEntry entry = cachedTilemaps[i];
            if (entry.tilemap == null || !entry.tilemap.gameObject.activeInHierarchy) continue;

            Vector3Int cell = entry.tilemap.WorldToCell(probeWorld);
            if (entry.tilemap.HasTile(cell))
                return entry.surface;
        }
        return FootstepSurface.Grass;
    }
}