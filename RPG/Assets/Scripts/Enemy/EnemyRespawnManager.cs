using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyRespawnManager : MonoBehaviour
{
    [Header("Spawn Setup")]
    public GameObject enemyPrefab;
    [Tooltip("Parent folder for spawned clones. Auto-resolves 'ENEMY FOLDER/Enemies' if left empty.")]
    public Transform enemiesContainer;
    public float respawnDelay = 15f;
    public Transform[] respawnPoints;

    [Header("Anti-Hoarding Scatter")]
    [Tooltip("Minimum distance from any living enemy for a respawn point to be considered free.")]
    public float minEnemySeparation = 8f;

    [Tooltip("Avoid spawning right on top of the player when a farther point is available.")]
    public float minPlayerDistance = 6f;

    [Tooltip("Number of most-recently-used points to avoid repeating back-to-back.")]
    public int recentPointCooldownCount = 3;

    [Tooltip("If respawnPoints is empty or has a missing Transform, respawn where the enemy died.")]
    public bool fallbackToDeathPosition = true;
    public bool logRespawns = true;

    private readonly Queue<Transform> recentPoints = new Queue<Transform>();

    private void Awake()
    {
        ResolveHierarchyReferences();
    }

    private void Start()
    {
        ResolveHierarchyReferences();

        if (enemyPrefab == null)
            Debug.LogError($"[EnemyRespawnManager] '{name}' has NO enemyPrefab assigned!", this);

        if ((respawnPoints == null || respawnPoints.Length == 0) && !fallbackToDeathPosition)
            Debug.LogWarning($"[EnemyRespawnManager] '{name}' has 0 respawnPoints assigned!", this);
    }

    private void ResolveHierarchyReferences()
    {
        // Auto-find sibling 'Enemies' inside 'ENEMY FOLDER'
        if (enemiesContainer == null && transform.parent != null)
        {
            enemiesContainer = transform.parent.Find("Enemies");
        }

        if (enemiesContainer == null)
        {
            GameObject enemiesObj = GameObject.Find("Enemies");
            if (enemiesObj != null) enemiesContainer = enemiesObj.transform;
        }

        // Auto-populate sibling 'Enemy Respawn Points' only if array is empty
        if ((respawnPoints == null || respawnPoints.Length == 0) && transform.parent != null)
        {
            Transform pointsRoot = transform.parent.Find("Enemy Respawn Points");
            if (pointsRoot != null && pointsRoot.childCount > 0)
            {
                respawnPoints = new Transform[pointsRoot.childCount];
                for (int i = 0; i < pointsRoot.childCount; i++)
                {
                    respawnPoints[i] = pointsRoot.GetChild(i);
                }
            }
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
            Debug.Log($"[EnemyRespawnManager] Respawn scheduled in {respawnDelay:0.#}s.");

        StartCoroutine(RespawnCoroutine(deathPosition));
    }

    private IEnumerator RespawnCoroutine(Vector3 deathPosition)
    {
        yield return new WaitForSeconds(respawnDelay);

        ResolveHierarchyReferences();

        Transform chosenPoint = PickScatteredRespawnPoint();
        Vector3 spawnPos;
        Quaternion spawnRot;

        if (chosenPoint != null)
        {
            spawnPos = chosenPoint.position;
            spawnRot = chosenPoint.rotation;
            RecordRecentPoint(chosenPoint);
        }
        else if (fallbackToDeathPosition)
        {
            spawnPos = deathPosition;
            spawnRot = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning("[EnemyRespawnManager] Skipped respawn: no valid respawnPoints.");
            yield break;
        }

        GameObject clone = enemiesContainer != null
            ? Instantiate(enemyPrefab, spawnPos, spawnRot, enemiesContainer)
            : Instantiate(enemyPrefab, spawnPos, spawnRot);

        clone.SetActive(true);

        if (logRespawns)
        {
            string parentName = enemiesContainer != null ? enemiesContainer.name : "SceneRoot";
            string pointName = chosenPoint != null ? chosenPoint.name : "DeathPos";
            Debug.Log($"[EnemyRespawnManager] Spawned '{clone.name}' under '{parentName}' at {pointName} {spawnPos}.");
        }
    }

    private Transform PickScatteredRespawnPoint()
    {
        if (respawnPoints == null || respawnPoints.Length == 0)
            return null;

        List<Transform> validPoints = new List<Transform>();
        for (int i = 0; i < respawnPoints.Length; i++)
        {
            if (respawnPoints[i] != null) validPoints.Add(respawnPoints[i]);
        }

        if (validPoints.Count == 0) return null;
        if (validPoints.Count == 1) return validPoints[0];

        EnemyHealth[] livingEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Vector2? playerPos = playerObj != null ? (Vector2?)playerObj.transform.position : null;

        // Tier 1: Clear of enemies, clear of player, and not recently used
        List<Transform> idealPoints = new List<Transform>();
        // Tier 2: Clear of enemies and clear of player (ignoring recent cooldown)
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

            // Track best fallback point (prefers points away from player and farthest from existing goblins)
            float score = nearestEnemyDist + (playerClear ? 1000f : 0f) + (isRecent ? -2f : 0f);
            if (score > bestMinEnemyDist)
            {
                bestMinEnemyDist = score;
                furthestFromEnemies = pt;
            }
        }

        if (idealPoints.Count > 0)
            return idealPoints[Random.Range(0, idealPoints.Count)];

        if (clearPoints.Count > 0)
            return clearPoints[Random.Range(0, clearPoints.Count)];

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
        {
            recentPoints.Dequeue();
        }
    }
}