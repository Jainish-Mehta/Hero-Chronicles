using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyRespawnManager : MonoBehaviour
{
    [Header("Spawn Setup")]
    public GameObject enemyPrefab;
    [Tooltip("Root folder for enemies. Auto-resolves 'ENEMY FOLDER/Enemies' if left empty.")]
    public Transform enemiesContainer;
    public float respawnDelay = 15f;
    public Transform[] respawnPoints;

    [Header("Per-Tier Hierarchy Folders (Inside Enemies)")]
    public Transform normalEnemiesFolder;
    public Transform eliteEnemiesFolder;
    public Transform bossEnemiesFolder;

    [Header("Elite & Boss Variants (Strict Tier-Matched Respawn)")]
    public GameObject eliteEnemyPrefab;
    [Tooltip("Respawn delay for dedicated Solo Elites (respawns at their own home arena).")]
    public float eliteRespawnDelay = 35f;
    [Tooltip("Legacy random Elite mutation chance. Keep OFF so Normal kills never convert the world into extra Elites.")]
    public bool allowRandomEliteMutation = false;
    [Range(0f, 1f)] public float eliteSpawnChance = 0.0f;
    public int minPlayerLevelForElites = 1;

    public GameObject bossEnemyPrefab;
    public float bossRespawnDelay = 60f;

    [Header("Anti-Hoarding Scatter")]
    [Tooltip("Minimum distance from any living enemy for a respawn point to be considered free.")]
    public float minEnemySeparation = 8f;

    [Header("Boss Arena Isolation")]
    [Tooltip("Normal & Elite goblins will NEVER respawn within this radius of any Boss Arena.")]
    public float minBossArenaClearance = 16.0f;
    public Vector2 fallbackBossArenaCenter = new Vector2(25.5f, 11.5f);

    [Tooltip("Avoid spawning right on top of the player when a farther point is available.")]
    public float minPlayerDistance = 6f;

    [Tooltip("Number of most-recently-used points to avoid repeating back-to-back.")]
    public int recentPointCooldownCount = 3;

    [Tooltip("If respawnPoints is empty or has a missing Transform, respawn where the enemy died.")]
    public bool fallbackToDeathPosition = true;
    public bool logRespawns = true;

    private readonly Queue<Transform> recentPoints = new Queue<Transform>();

    // Strict scene population caps captured at Start() so enemies can NEVER over-spawn when none are dead
    private int initialNormalCap = -1;
    private int initialEliteCap = -1;
    private int initialBossCap = -1;

    private void Awake()
    {
        ResolveHierarchyReferences();
    }

    private void Start()
    {
        ResolveHierarchyReferences();
        CaptureInitialPopulationCaps();

        if (enemyPrefab == null)
            Debug.LogError($"[EnemyRespawnManager] '{name}' has NO enemyPrefab assigned!", this);

        if ((respawnPoints == null || respawnPoints.Length == 0) && !fallbackToDeathPosition)
            Debug.LogWarning($"[EnemyRespawnManager] '{name}' has 0 respawnPoints assigned!", this);
    }

    private void CaptureInitialPopulationCaps()
    {
        initialNormalCap = Mathf.Max(1, CountLivingPersistentByTier(EnemyTier.Normal));
        initialEliteCap  = Mathf.Max(1, CountLivingPersistentByTier(EnemyTier.Elite));
        initialBossCap   = Mathf.Max(1, CountLivingPersistentByTier(EnemyTier.Boss));
    }

    private static int CountLivingPersistentByTier(EnemyTier targetTier)
    {
        EnemyHealth[] all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth eh = all[i];
            if (eh == null || eh.IsDead || !eh.gameObject.activeInHierarchy) continue;
            if (eh.gameObject.name.StartsWith("EscortAmbush_", StringComparison.OrdinalIgnoreCase)) continue;

            EnemyTierController tc = eh.GetComponent<EnemyTierController>();
            EnemyTier tier = tc != null ? tc.tier : EnemyTier.Normal;
            if (tier == targetTier)
                count++;
        }
        return count;
    }

    private void ResolveHierarchyReferences()
    {
        if (enemiesContainer == null && transform.parent != null)
            enemiesContainer = transform.parent.Find("Enemies");

        if (enemiesContainer == null)
        {
            GameObject enemiesObj = GameObject.Find("Enemies");
            if (enemiesObj != null) enemiesContainer = enemiesObj.transform;
        }

        if (enemiesContainer != null)
        {
            if (normalEnemiesFolder == null) normalEnemiesFolder = enemiesContainer.Find("Normal_Goblins");
            if (eliteEnemiesFolder == null)  eliteEnemiesFolder  = enemiesContainer.Find("Elite_Goblins");
            if (bossEnemiesFolder == null)   bossEnemiesFolder   = enemiesContainer.Find("Boss_Goblins");
        }

        if ((respawnPoints == null || respawnPoints.Length == 0) && transform.parent != null)
        {
            Transform pointsRoot = transform.parent.Find("Enemy Respawn Points");
            if (pointsRoot != null && pointsRoot.childCount > 0)
            {
                respawnPoints = new Transform[pointsRoot.childCount];
                for (int i = 0; i < pointsRoot.childCount; i++)
                    respawnPoints[i] = pointsRoot.GetChild(i);
            }
        }
    }

    private Transform ResolveTargetParent(EnemyTier tier)
    {
        switch (tier)
        {
            case EnemyTier.Boss:  return bossEnemiesFolder  != null ? bossEnemiesFolder  : enemiesContainer;
            case EnemyTier.Elite: return eliteEnemiesFolder != null ? eliteEnemiesFolder : enemiesContainer;
            default:              return normalEnemiesFolder != null ? normalEnemiesFolder : enemiesContainer;
        }
    }

    public void RespawnEnemy()
    {
        RespawnEnemy(transform.position);
    }

    public void RespawnEnemy(Vector3 deathPosition)
    {
        if (enemyPrefab == null)
        {
            Debug.LogError($"[EnemyRespawnManager] Cannot respawn: enemyPrefab is null on '{name}'.", this);
            return;
        }

        if (logRespawns)
            Debug.Log($"[EnemyRespawnManager] Normal respawn scheduled in {respawnDelay:0.#}s.");

        StartCoroutine(RespawnNormalCoroutine(deathPosition));
    }

    public void RespawnElite(Vector3 eliteHomePosition)
    {
        if (eliteEnemyPrefab == null) return;
        if (logRespawns)
            Debug.Log($"[EnemyRespawnManager] Solo Elite respawn scheduled in {eliteRespawnDelay:0.#}s at {eliteHomePosition}.");

        StartCoroutine(RespawnEliteCoroutine(eliteHomePosition));
    }

    public void RespawnBoss(Vector3 bossHomePosition)
    {
        if (bossEnemyPrefab == null) return;
        if (logRespawns)
            Debug.Log($"[EnemyRespawnManager] Boss respawn scheduled in {bossRespawnDelay:0.#}s at {bossHomePosition}.");

        StartCoroutine(RespawnBossCoroutine(bossHomePosition));
    }

    private IEnumerator RespawnEliteCoroutine(Vector3 eliteHomePosition)
    {
        yield return new WaitForSeconds(eliteRespawnDelay);
        ResolveHierarchyReferences();

        if (initialEliteCap > 0 && CountLivingPersistentByTier(EnemyTier.Elite) >= initialEliteCap)
            yield break;

        Transform targetParent = ResolveTargetParent(EnemyTier.Elite);
        GameObject clone = targetParent != null
            ? Instantiate(eliteEnemyPrefab, eliteHomePosition, Quaternion.identity, targetParent)
            : Instantiate(eliteEnemyPrefab, eliteHomePosition, Quaternion.identity);

        clone.name = eliteEnemyPrefab.name;
        clone.SetActive(true);

        if (logRespawns)
            Debug.Log($"[EnemyRespawnManager] Respawned Solo ELITE '{clone.name}' under '{(targetParent ? targetParent.name : "SceneRoot")}' at {eliteHomePosition} (Player Lv.{ExpManager.CurrentPlayerLevel}).");
    }

    private IEnumerator RespawnBossCoroutine(Vector3 bossHomePosition)
    {
        yield return new WaitForSeconds(bossRespawnDelay);
        ResolveHierarchyReferences();

        if (initialBossCap > 0 && CountLivingPersistentByTier(EnemyTier.Boss) >= initialBossCap)
            yield break;

        Transform targetParent = ResolveTargetParent(EnemyTier.Boss);
        GameObject clone = targetParent != null
            ? Instantiate(bossEnemyPrefab, bossHomePosition, Quaternion.identity, targetParent)
            : Instantiate(bossEnemyPrefab, bossHomePosition, Quaternion.identity);

        clone.name = bossEnemyPrefab.name;
        clone.SetActive(true);

        if (logRespawns)
            Debug.Log($"[EnemyRespawnManager] Respawned Boss '{clone.name}' under '{(targetParent ? targetParent.name : "SceneRoot")}' at {bossHomePosition} (Player Lv.{ExpManager.CurrentPlayerLevel}).");
    }

    private IEnumerator RespawnNormalCoroutine(Vector3 deathPosition)
    {
        yield return new WaitForSeconds(respawnDelay);

        ResolveHierarchyReferences();

        // Strict population cap guard: never spawn if Normal pool is already full
        if (initialNormalCap > 0 && CountLivingPersistentByTier(EnemyTier.Normal) >= initialNormalCap)
            yield break;

        Transform chosenPoint = PickScatteredRespawnPoint();
        Vector3 spawnPos;
        Quaternion spawnRot;

        if (chosenPoint != null)
        {
            spawnPos = chosenPoint.position;
            spawnRot = chosenPoint.rotation;
            RecordRecentPoint(chosenPoint);
        }
        else if (fallbackToDeathPosition && !IsInsideBossArena(deathPosition))
        {
            spawnPos = deathPosition;
            spawnRot = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning("[EnemyRespawnManager] Skipped respawn: no valid respawnPoints.");
            yield break;
        }

        // Strict tier lock: Normal deaths ONLY respawn as Normal unless explicitly opted in AND under Elite cap
        bool spawnElite = allowRandomEliteMutation
            && eliteEnemyPrefab != null
            && ExpManager.CurrentPlayerLevel >= minPlayerLevelForElites
            && (initialEliteCap <= 0 || CountLivingPersistentByTier(EnemyTier.Elite) < initialEliteCap)
            && UnityEngine.Random.value < eliteSpawnChance;

        GameObject prefabToSpawn = spawnElite ? eliteEnemyPrefab : enemyPrefab;
        Transform targetParent = ResolveTargetParent(spawnElite ? EnemyTier.Elite : EnemyTier.Normal);

        GameObject clone = targetParent != null
            ? Instantiate(prefabToSpawn, spawnPos, spawnRot, targetParent)
            : Instantiate(prefabToSpawn, spawnPos, spawnRot);

        clone.SetActive(true);

        if (logRespawns)
        {
            string parentName = targetParent != null ? targetParent.name : "SceneRoot";
            string pointName = chosenPoint != null ? chosenPoint.name : "DeathPos";
            string tierTag = spawnElite ? "ELITE" : "Normal";
            Debug.Log($"[EnemyRespawnManager] Spawned {tierTag} '{clone.name}' (Lv.{ExpManager.CurrentPlayerLevel}) under '{parentName}' at {pointName} {spawnPos}.");
        }
    }

    private Transform PickScatteredRespawnPoint()
    {
        if (respawnPoints == null || respawnPoints.Length == 0)
            return null;

        List<Transform> validPoints = new List<Transform>();
        for (int i = 0; i < respawnPoints.Length; i++)
        {
            if (respawnPoints[i] != null && !IsInsideBossArena(respawnPoints[i].position))
                validPoints.Add(respawnPoints[i]);
        }

        if (validPoints.Count == 0) return null;
        if (validPoints.Count == 1) return validPoints[0];

        EnemyHealth[] livingEnemies = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Vector2? playerPos = playerObj != null ? (Vector2?)playerObj.transform.position : null;

        List<Transform> idealPoints = new List<Transform>();
        List<Transform> clearPoints = new List<Transform>();

        Transform furthestFromEnemies = validPoints[0];
        float bestMinEnemyDist = -1f;

        foreach (Transform pt in validPoints)
        {
            float nearestEnemyDist = GetNearestEnemyDistance(pt.position, livingEnemies);
            float playerDist = playerPos.HasValue ? Vector2.Distance(pt.position, playerPos.Value) : float.MaxValue;

            bool enemyClear = nearestEnemyDist >= minEnemySeparation;
            bool playerClear = playerDist >= minPlayerDistance;
            bool isRecent = recentPoints.Contains(pt);

            if (enemyClear && playerClear)
            {
                clearPoints.Add(pt);
                if (!isRecent) idealPoints.Add(pt);
            }

            float score = nearestEnemyDist + (playerClear ? 1000f : 0f) + (isRecent ? -2f : 0f);
            if (score > bestMinEnemyDist)
            {
                bestMinEnemyDist = score;
                furthestFromEnemies = pt;
            }
        }

        if (idealPoints.Count > 0)
            return idealPoints[UnityEngine.Random.Range(0, idealPoints.Count)];

        if (clearPoints.Count > 0)
            return clearPoints[UnityEngine.Random.Range(0, clearPoints.Count)];

        return furthestFromEnemies;
    }

    private static float GetNearestEnemyDistance(Vector2 point, EnemyHealth[] enemies)
    {
        if (enemies == null || enemies.Length == 0)
            return float.MaxValue;

        float minDist = float.MaxValue;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyHealth e = enemies[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;

            float d = Vector2.Distance(point, e.transform.position);
            if (d < minDist) minDist = d;
        }
        return minDist;
    }

    private void RecordRecentPoint(Transform pt)
    {
        if (recentPointCooldownCount <= 0 || pt == null) return;
        recentPoints.Enqueue(pt);
        while (recentPoints.Count > recentPointCooldownCount)
            recentPoints.Dequeue();
    }

    private bool IsInsideBossArena(Vector2 pos)
    {
        if (minBossArenaClearance <= 0.1f) return false;

        bool foundAnyBoss = false;
        EnemyTierController[] tiers = FindObjectsByType<EnemyTierController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tiers.Length; i++)
        {
            EnemyTierController t = tiers[i];
            if (t == null || t.tier != EnemyTier.Boss) continue;
            foundAnyBoss = true;
            if (Vector2.Distance(pos, t.transform.position) < minBossArenaClearance) return true;
            if (Vector2.Distance(pos, t.HomeSpawnPosition) < minBossArenaClearance) return true;
        }

        if (!foundAnyBoss && Vector2.Distance(pos, fallbackBossArenaCenter) < minBossArenaClearance)
            return true;

        return false;
    }
}