using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Bow : MonoBehaviour
{
    public Transform launchPoint;
    public GameObject arrowPrefab;
    private Vector2 aimDirection = Vector2.right;
    private Vector2 lockedShotDirection = Vector2.right;

    public Animator animator;
    public Player_Movement playerMovement;
    public SimpleJoystick joystick;

    [Header("Dynamic Spawn Alignment")]
    [Tooltip("Spawns arrows from bow center + aimDirection * arrowSpawnDistance so Up/Down shots stay centered.")]
    public bool useDynamicSpawn = true;
    public Vector2 bowCenterOffset = new Vector2(0f, -0.05f);
    public float arrowSpawnDistance = 0.55f;

    private bool hasShot;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (playerMovement == null) playerMovement = GetComponent<Player_Movement>();
        if (joystick == null) joystick = FindAnyObjectByType<SimpleJoystick>();
    }

    private void Update()
    {
        // Freeze aim direction while a shot animation is actively drawing/firing
        if (playerMovement != null && playerMovement.isShooting) return;

        float horizontal = 0f;
        float vertical = 0f;

        if (joystick != null && (Mathf.Abs(joystick.Horizontal) > 0.1f || Mathf.Abs(joystick.Vertical) > 0.1f))
        {
            horizontal = joystick.Horizontal;
            vertical = joystick.Vertical;
        }
        else if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vertical -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vertical += 1f;
        }

        if (horizontal != 0f || vertical != 0f)
        {
            aimDirection = new Vector2(horizontal, vertical).normalized;
            SyncAnimatorAim(aimDirection);
        }
        else if (playerMovement != null)
        {
            if (aimDirection == Vector2.zero)
            {
                aimDirection = Vector2.right * playerMovement.facingDirection;
                SyncAnimatorAim(aimDirection);
            }
            else if (Mathf.Abs(aimDirection.x) > 0.1f && Mathf.Sign(aimDirection.x) != Mathf.Sign(playerMovement.facingDirection))
            {
                // Keep horizontal aim synced with actual sprite facing when idle
                aimDirection = new Vector2(Mathf.Abs(aimDirection.x) * Mathf.Sign(playerMovement.facingDirection), aimDirection.y).normalized;
                SyncAnimatorAim(aimDirection);
            }
        }
    }

    private void OnEnable()
    {
        hasShot = false;
        aimDirection = playerMovement != null ? Vector2.right * playerMovement.facingDirection : Vector2.right;
        lockedShotDirection = aimDirection;

        if (animator != null)
        {
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 1f);
            SyncAnimatorAim(aimDirection);
        }
    }

    private void OnDisable()
    {
        hasShot = false;
        if (playerMovement != null) playerMovement.isShooting = false;

        if (animator != null)
        {
            animator.SetBool("isShooting", false);
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 0f);
        }
    }

    // Called from Player_Movement.AttackButton
    public void StartShoot()
    {
        if (animator == null) return;

        if (!animator.GetBool("isShooting"))
        {
            lockedShotDirection = ResolveCurrentAim();
            SyncAnimatorAim(lockedShotDirection);

            animator.SetBool("isShooting", true);
            if (playerMovement != null) playerMovement.isShooting = true;
            hasShot = false;
        }
    }

    // Animation Event: spawns the arrow once per shot using the locked direction
    public void Shoot()
    {
        if (hasShot || arrowPrefab == null) return;

        Vector2 dir = lockedShotDirection.sqrMagnitude > 0.001f
            ? lockedShotDirection.normalized
            : ResolveCurrentAim();

        Vector3 spawnPos;
        if (useDynamicSpawn)
        {
            Vector2 center = (Vector2)transform.position + bowCenterOffset;
            spawnPos = new Vector3(
                center.x + dir.x * arrowSpawnDistance,
                center.y + dir.y * arrowSpawnDistance,
                transform.position.z
            );
            if (launchPoint != null) launchPoint.position = spawnPos;
        }
        else
        {
            spawnPos = launchPoint != null ? launchPoint.position : transform.position;
        }

        GameObject arrowObj = Instantiate(arrowPrefab, spawnPos, Quaternion.identity);
        Arrow arrow = arrowObj.GetComponent<Arrow>();
        if (arrow != null)
        {
            arrow.Initialize(dir, gameObject);
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayWeaponSwing();
        hasShot = true;
    }

    // Animation Event: called at end of shoot clip
    public void FinishShooting()
    {
        if (animator != null) animator.SetBool("isShooting", false);
        if (playerMovement != null) playerMovement.isShooting = false;
        hasShot = false;
    }

    private Vector2 ResolveCurrentAim()
    {
        if (aimDirection.sqrMagnitude > 0.001f)
            return aimDirection.normalized;

        return playerMovement != null ? Vector2.right * playerMovement.facingDirection : Vector2.right;
    }

    private void SyncAnimatorAim(Vector2 dir)
    {
        if (animator == null) return;
        animator.SetFloat("aimX", dir.x);
        animator.SetFloat("aimY", dir.y);
    }
}