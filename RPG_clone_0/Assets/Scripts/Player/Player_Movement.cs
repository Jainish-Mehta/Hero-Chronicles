using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Unity.Netcode;
using Unity.Cinemachine;

public class Player_Movement : NetworkBehaviour
{
    private Camera _mainCamera;

    [Header("Core Components")]
    public Rigidbody2D rb;
    public Animator animator;
    public SimpleJoystick joystick;
    public Player_ChangeEquipment equipment;

    [Header("Hierarchy References")]
    [Tooltip("Drag the child object containing your Sprite and Animator here.")]
    public Transform visualsChild;

    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public int facingDirection = 1;
    private Vector2 moveInput;

    [Header("Combat States")]
    private bool isKnockback;
    public bool isShooting;
    public Transform AttackPoint;

    [Header("Weapon References")]
    public Player_Combat playerCombat;
    public Player_Spear playerSpear;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        _mainCamera = Camera.main;
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            var virtualCam = FindFirstObjectByType<CinemachineCamera>();
            if (virtualCam != null) virtualCam.Follow = this.transform;
            SetupMobileControls();
        }
    }

    private void SetupMobileControls()
    {
        if (joystick == null) joystick = FindFirstObjectByType<SimpleJoystick>();

        GameObject attackBtnObj = GameObject.Find("MobileAttackButton");
        if (attackBtnObj != null)
        {
            Button btn = attackBtnObj.GetComponent<Button>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(AttackButton);
        }

        GameObject hud = GameObject.Find("MobileHUD");
        if (hud != null)
        {
            bool showHUD = Application.isMobilePlatform || Application.isEditor;
            hud.SetActive(showHUD);
        }
    }

    private void Update()
    {
        if (!IsOwner || !gameObject.activeInHierarchy) return;

        HandleInput();
        MovUpdate();
    }

    private void HandleInput()
    {
        float x = 0;
        float y = 0;

        if (joystick != null && (Mathf.Abs(joystick.Horizontal) > 0.1f || Mathf.Abs(joystick.Vertical) > 0.1f))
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

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            AttackButton();
        }
    }

    void MovUpdate()
    {
        if (IsOwner) ApplyMovementPhysics();
        ApplyNetworkedAnimations();
    }

    private void ApplyMovementPhysics()
    {
        if (isShooting)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (!isKnockback)
        {
            // Flipping Logic
            if (moveInput.x > 0.1f && facingDirection == -1)
            {
                FlipServerRpc(1);
            }
            else if (moveInput.x < -0.1f && facingDirection == 1)
            {
                FlipServerRpc(-1);
            }

            rb.linearVelocity = moveInput * moveSpeed;
        }
    }

    private void ApplyNetworkedAnimations()
    {
        if (animator != null)
        {
            Vector2 velocity = rb.linearVelocity;
            float horizontalView = Mathf.Abs(velocity.x) > 0.1f ? Mathf.Abs(velocity.x) : 0f;
            float verticalView = Mathf.Abs(velocity.y) > 0.1f ? Mathf.Abs(velocity.y) : 0f;

            animator.SetFloat("horizontal", horizontalView);
            animator.SetFloat("vertical", verticalView);
        }
    }

    [ServerRpc]
    void FlipServerRpc(int newDirection)
    {
        FlipClientRpc(newDirection);
    }

    [ClientRpc]
    void FlipClientRpc(int newDirection)
    {
        facingDirection = newDirection;

        if (visualsChild != null)
        {
            // We flip the CHILD visuals. 
            // The Root (with ClientNetworkTransform) stays at Scale 1.
            float baseScaleX = Mathf.Abs(visualsChild.localScale.x);
            visualsChild.localScale = new Vector3(baseScaleX * newDirection, visualsChild.localScale.y, visualsChild.localScale.z);
        }

        // Force Root to stay at 1,1,1 to prevent the Host from broadcasting 'Lerp' data
        transform.localScale = Vector3.one;
    }

    public void AttackButton()
    {
        if (!IsOwner) return;

        if (equipment != null)
        {
            switch (equipment.currentWeapon)
            {
                case Player_ChangeEquipment.WeaponType.Sword:
                    if (playerCombat != null) playerCombat.Attack();
                    break;
                case Player_ChangeEquipment.WeaponType.Spear:
                    if (playerSpear != null) playerSpear.Attack();
                    break;
            }
        }
        else if (playerCombat != null && playerCombat.enabled)
        {
            playerCombat.Attack();
        }
    }

    public void Knockback(Transform enemyTransform, float force, float stunTime)
    {
        Vector2 direction = (transform.position - enemyTransform.position).normalized;

        if (IsServer && !IsOwner) KnockbackClientRpc(direction, force, stunTime);
        else ApplyKnockbackPhysics(direction, force, stunTime);
    }

    [ClientRpc]
    private void KnockbackClientRpc(Vector2 direction, float force, float stunTime)
    {
        if (IsOwner) ApplyKnockbackPhysics(direction, force, stunTime);
    }

    private void ApplyKnockbackPhysics(Vector2 direction, float force, float stunTime)
    {
        if (!gameObject.activeInHierarchy) return;
        isKnockback = true;
        rb.linearVelocity = direction * force;
        StartCoroutine(KnockbackCounter(stunTime));
    }

    IEnumerator KnockbackCounter(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        isKnockback = false;
    }
}