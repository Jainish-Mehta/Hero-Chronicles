using System.Collections;
using UnityEngine;

public class NPC_Movement : MonoBehaviour
{
    public Vector2[] patrolPoints;
    public Vector2 target;

    public float speed = 2f;
    public float pauseDuration = 1f;
    public float facingDirection = 1f;
    private int currentPointIndex;

    public bool isPaused;

    private Rigidbody2D rb;
    private Animator animator;
    private Coroutine patrolRoutine;
    private string currentAnim = string.Empty;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        if (rb != null) rb.freezeRotation = true;
    }

    private void OnEnable()
    {
        currentAnim = string.Empty;
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            isPaused = true;
            PlayAnim("NPC_Idle");
            return;
        }

        currentPointIndex = Mathf.Clamp(currentPointIndex, 0, patrolPoints.Length - 1);
        target = patrolPoints[currentPointIndex];

        if (Vector2.Distance(transform.position, target) < 0.15f)
        {
            BeginPatrolPause();
        }
        else
        {
            isPaused = false;
            PlayAnim("NPC_Walk");
        }
    }

    private void OnDisable()
    {
        if (patrolRoutine != null)
        {
            StopCoroutine(patrolRoutine);
            patrolRoutine = null;
        }
        isPaused = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (rb == null || patrolPoints == null || patrolPoints.Length == 0) return;

        if (isPaused)
        {
            rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            return;
        }

        Vector2 direction = target - (Vector2)transform.position;
        if ((direction.x < -0.05f && transform.localScale.x > 0f) ||
            (direction.x > 0.05f && transform.localScale.x < 0f))
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
        }

        rb.linearVelocity = direction.normalized * speed;
        PlayAnim("NPC_Walk");

        if (Vector2.Distance(transform.position, target) < 0.15f)
        {
            BeginPatrolPause();
        }
    }

    private void BeginPatrolPause()
    {
        if (!isActiveAndEnabled) return;
        if (patrolRoutine != null) StopCoroutine(patrolRoutine);
        patrolRoutine = StartCoroutine(SetPatrolIndex());
    }

    private IEnumerator SetPatrolIndex()
    {
        isPaused = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");

        yield return new WaitForSeconds(pauseDuration);

        if (!enabled || patrolPoints == null || patrolPoints.Length == 0)
        {
            patrolRoutine = null;
            yield break;
        }

        currentPointIndex = (currentPointIndex + 1) % patrolPoints.Length;
        target = patrolPoints[currentPointIndex];
        isPaused = false;
        PlayAnim("NPC_Walk");
        patrolRoutine = null;
    }

    private void PlayAnim(string animName)
    {
        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;
        if (currentAnim == animName) return;
        currentAnim = animName;
        animator.Play(animName);
    }
}
