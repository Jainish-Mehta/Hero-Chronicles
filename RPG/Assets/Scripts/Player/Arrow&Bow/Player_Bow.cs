using UnityEngine;

public class Player_Bow : MonoBehaviour
{
    public Transform launchPoint;
    public GameObject arrowPrefab;
    private Vector2 aimDirection = Vector2.right;

    public Animator animator;
    public Player_Movement playerMovement;
    public SimpleJoystick joystick;

    private bool hasShot = false; // ensures one arrow per animation

    private void Update()
    {
        float horizontal = joystick != null ? joystick.Horizontal : Input.GetAxisRaw("Horizontal");
        float vertical = joystick != null ? joystick.Vertical : Input.GetAxisRaw("Vertical");

        if (horizontal != 0 || vertical != 0)
        {
            aimDirection = new Vector2(horizontal, vertical).normalized;
            animator.SetFloat("aimX", aimDirection.x);
            animator.SetFloat("aimY", aimDirection.y);
        }
    }

    private void OnEnable()
    {
        animator.SetLayerWeight(0, 0);
        animator.SetLayerWeight(1, 1);
        hasShot = false;
    }

    private void OnDisable()
    {
        animator.SetLayerWeight(0, 1);
        animator.SetLayerWeight(1, 0);
    }

    // Called from Player_Movement.AttackButton
    public void StartShoot()
    {
        if (!animator.GetBool("isShooting"))
        {
            animator.SetBool("isShooting", true);
            playerMovement.isShooting = true;
            hasShot = false; // reset so animation event can fire once
        }
    }

    // Animation Event: fire this once at the frame where arrow should spawn
    public void Shoot()
    {
        if (hasShot) return;

        Instantiate(arrowPrefab, launchPoint.position, Quaternion.identity).GetComponent<Arrow>().direction = aimDirection;
        hasShot = true; // prevent multiple arrows in the same animation
    }

    // Animation Event: call this at the end of the animation
    public void FinishShooting()
    {
        animator.SetBool("isShooting", false);
        playerMovement.isShooting = false;
        hasShot = false; // ready for next shot
    }
}
