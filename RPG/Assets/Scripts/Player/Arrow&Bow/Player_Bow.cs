using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Bow : MonoBehaviour
{
    public Transform launchPoint;
    public GameObject arrowPrefab;
    private Vector2 aimDirection = Vector2.right;

    public Animator animator;
    public Player_Movement playerMovement;
    public SimpleJoystick joystick;

    private bool hasShot;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (playerMovement == null) playerMovement = GetComponent<Player_Movement>();
        if (joystick == null) joystick = FindAnyObjectByType<SimpleJoystick>();
    }

    private void Update()
    {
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
            if (animator != null)
            {
                animator.SetFloat("aimX", aimDirection.x);
                animator.SetFloat("aimY", aimDirection.y);
            }
        }
        else if (playerMovement != null && aimDirection == Vector2.zero)
        {
            aimDirection = Vector2.right * playerMovement.facingDirection;
        }
    }

    private void OnEnable()
    {
        hasShot = false;
        if (playerMovement != null)
            aimDirection = Vector2.right * playerMovement.facingDirection;

        if (animator != null)
        {
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 1f);
            animator.SetFloat("aimX", aimDirection.x);
            animator.SetFloat("aimY", aimDirection.y);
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
            animator.SetBool("isShooting", true);
            if (playerMovement != null) playerMovement.isShooting = true;
            hasShot = false;
        }
    }

    // Animation Event: spawns the arrow once per shot
    public void Shoot()
    {
        if (hasShot || arrowPrefab == null || launchPoint == null) return;

        GameObject arrowObj = Instantiate(arrowPrefab, launchPoint.position, Quaternion.identity);
        Arrow arrow = arrowObj.GetComponent<Arrow>();
        if (arrow != null)
        {
            arrow.direction = aimDirection.sqrMagnitude > 0.001f
                ? aimDirection.normalized
                : (playerMovement != null ? Vector2.right * playerMovement.facingDirection : Vector2.right);
        }
        hasShot = true;
    }

    // Animation Event: called at end of shoot clip
    public void FinishShooting()
    {
        if (animator != null) animator.SetBool("isShooting", false);
        if (playerMovement != null) playerMovement.isShooting = false;
        hasShot = false;
    }
}
