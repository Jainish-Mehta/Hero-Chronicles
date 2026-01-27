using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using Unity.Cinemachine; // If error, try: Unity.Cinemachine

public class Player_Movement : NetworkBehaviour
{
    private Camera _mainCamera;

    public Rigidbody2D rb;
    public int facingDirection = 1;
    public Animator animator;

    private bool isKnockback;
    public bool isShooting;

    public Transform AttackPoint;

    // We only focus on Combat (Sword) now
    public Player_Combat playerCombat;
    public Player_Spear playerSpear;
    public SimpleJoystick joystick;
    public Player_ChangeEquipment equipment;

    private Vector2 moveInput;
    private float moveSpeed = 5f;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        _mainCamera = UnityEngine.Camera.main;
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            var virtualCam = FindFirstObjectByType<CinemachineCamera>(); // Or CinemachineCamera for Unity 6
            if (virtualCam != null)
            {
                virtualCam.Follow = this.transform;
            }
        }
    }

    private void Update()
    {
        if (!IsOwner) return;
        if (!gameObject.activeInHierarchy) return;

        // --- ATTACK INPUTS (Keyboard) ---
        if (Keyboard.current != null)
        {
            // Just Sword Attack
            if (Keyboard.current.spaceKey.wasPressedThisFrame && playerCombat.enabled)
            {
                playerCombat.Attack();
            }

            // --- COMMENTED OUT SPEAR/OTHER INPUTS ---
            /*
            if (Keyboard.current.kKey.wasPressedThisFrame && playerSpear.enabled)
            {
                playerSpear.Spearing();
            }
            */
        }

        // --- MOVEMENT INPUTS ---
        float x = 0;
        float y = 0;

        if (joystick != null && (joystick.Horizontal != 0 || joystick.Vertical != 0))
        {
            x = joystick.Horizontal;
            y = joystick.Vertical;
        }
        else if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1;
        }

        moveInput = new Vector2(x, y).normalized;
    }

    void FixedUpdate()
    {
        if (!IsOwner) return;
        if (!gameObject.activeInHierarchy) return;

        if (isShooting)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else if (!isKnockback)
        {
            float horizontal = moveInput.x;
            float vertical = moveInput.y;

            if ((horizontal > 0 && transform.localScale.x < 0) || (horizontal < 0 && transform.localScale.x > 0))
            {
                Flip();
            }

            if (animator != null)
            {
                animator.SetFloat("horizontal", Mathf.Abs(horizontal));
                animator.SetFloat("vertical", Mathf.Abs(vertical));
            }

            rb.linearVelocity = new Vector2(horizontal * moveSpeed, vertical * moveSpeed);
        }
    }

    void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    // --- MOBILE BUTTON LOGIC (FORCED TO SWORD) ---
    public void AttackButton()
    {
        if (!IsOwner) return;

        // Directly call Sword Attack
        if (playerCombat != null && playerCombat.enabled)
        {
            playerCombat.Attack();
        }

        /* --- COMMENTED OUT EQUIPMENT SWITCHING ---
        switch (equipment.currentWeapon)
        {
            case Player_ChangeEquipment.WeaponType.Sword: equipment.combat.Attack(); break;
            case Player_ChangeEquipment.WeaponType.Bow: equipment.bow.StartShoot(); break;
            case Player_ChangeEquipment.WeaponType.Spear: equipment.spear.Attack(); break;
        }
        */
    }

    // --- NETWORKED KNOCKBACK ---
    public void KnockbackFromNetwork(Vector3 attackerPos, float force, float stunTime)
    {
        if (!IsOwner) return;
        isKnockback = true;
        Vector2 direction = (transform.position - attackerPos).normalized;
        rb.linearVelocity = direction * force;
        StartCoroutine(KnockbackCounter(stunTime));
    }

    IEnumerator KnockbackCounter(float duration)
    {
        if (!gameObject.activeInHierarchy) yield break;
        yield return new WaitForSeconds(duration);
        rb.linearVelocity = Vector2.zero;
        isKnockback = false;
    }

    // Modified Knockback to handle Server-to-Client push
    public void Knockback(Transform enemyTransform, float force, float stunTime)
    {
        // 1. Calculate the push direction
        Vector2 direction = (transform.position - enemyTransform.position).normalized;

        // 2. If we are the Server (Enemy hit us), tell the Client to move!
        if (IsServer && !IsOwner)
        {
            KnockbackClientRpc(direction, force, stunTime);
            return;
        }

        // 3. If we are the Client (Local Player), apply physics immediately
        ApplyKnockbackPhysics(direction, force, stunTime);
    }

    [ClientRpc]
    private void KnockbackClientRpc(Vector2 direction, float force, float stunTime)
    {
        // Only run this on the owner of this player
        if (IsOwner)
        {
            ApplyKnockbackPhysics(direction, force, stunTime);
        }
    }

    private void ApplyKnockbackPhysics(Vector2 direction, float force, float stunTime)
    {
        if (!gameObject.activeInHierarchy) return;
        isKnockback = true;
        rb.linearVelocity = direction * force; // Use 'velocity' if on older Unity
        StartCoroutine(KnockbackCounter(stunTime));
    }
}