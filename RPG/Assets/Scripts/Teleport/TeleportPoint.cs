using UnityEngine;
using System.Collections;

public class TeleportPoint : MonoBehaviour
{
    [Header("Teleport Settings")]
    public Transform[] teleportTargets;
    public float teleportDelay = 2f;
    public Vector3 teleportOffset = new Vector3(0, 2, 0);

    public FadeInOut fadeInOut;

    private bool isTeleporting = false;
    private float teleportTimer = 0f;
    private Collider2D pendingPlayer = null;

    private void Update()
    {
        if (isTeleporting && pendingPlayer != null)
        {
            teleportTimer += Time.deltaTime;

            if (teleportTimer >= teleportDelay)
            {
                StartCoroutine(FadeAndTeleport(pendingPlayer));
                ResetTeleportState();
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isTeleporting && other.CompareTag("Player") && teleportTargets.Length > 0)
        {
            isTeleporting = true;
            teleportTimer = 0f;
            pendingPlayer = other;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") && other == pendingPlayer)
        {
            ResetTeleportState();
        }
    }

    private IEnumerator FadeAndTeleport(Collider2D player)
    {
        if (player != null && teleportTargets.Length > 0)
        {
            int index = Random.Range(0, teleportTargets.Length);
            Transform target = teleportTargets[index];

            if (target != null && fadeInOut != null)
            {
                yield return StartCoroutine(fadeInOut.FadeIn());
                player.transform.position = target.position + teleportOffset;
                Vector2 originalVelocity= player.GetComponent<Rigidbody2D>().linearVelocity;
                player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
                yield return StartCoroutine(fadeInOut.FadeOut());
                player.GetComponent<Rigidbody2D>().linearVelocity=  originalVelocity;
            }
        }
    }

    private void ResetTeleportState()
    {
        isTeleporting = false;
        teleportTimer = 0f;
        pendingPlayer = null;
    }
}