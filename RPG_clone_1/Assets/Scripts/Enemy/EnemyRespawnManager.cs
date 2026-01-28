using UnityEngine;
using System.Collections;

public class EnemyRespawnManager : MonoBehaviour
{
    public GameObject enemyPrefab;
    public float respawnDelay = 120f;
    public Transform[] respawnPoints;

    public void RespawnEnemy()
    {
        StartCoroutine(RespawnCoroutine());
    }

    private IEnumerator RespawnCoroutine()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (respawnPoints.Length == 0) yield break;

        int randomIndex = Random.Range(0, respawnPoints.Length);
        Transform chosenPoint = respawnPoints[randomIndex];

        Instantiate(enemyPrefab, chosenPoint.position, chosenPoint.rotation);
    }
}
