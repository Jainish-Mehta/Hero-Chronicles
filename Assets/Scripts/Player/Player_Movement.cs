using System.Collections;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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

    private Coroutine knockbackRoutine;
    private Vector2 lastFixedPos;
    private Vector2 actualDisplacementVel;
    private float blockedWallTimer;

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
    private bool HasLocalControl => IsOffline || IsOwner;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        _mainCamera = Camera.main;
        lastFixedPos = transform.position;
    }

    private void Start()
    {
        lastFixedPos = transform.position;
        if (IsOffline) InitLocalPlayer();
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner) InitLocalPlayer();
    }

    public void ApplySavedFacing(int dir)
    {
        ApplyFlip(dir < 0 ? -1 : 1);
    }

    private void InitLocalPlayer()
    {
        var virtualCam = FindAnyObjectByType<CinemachineCamera>();
        if (virtualCam != null) virtualCam.Follow = transform;
        SetupMobileControls();
    }

    private void SetupMobileControls()
    {
        if (joystick == null) joystick = FindAnyObjectByType<SimpleJoystick>();

        GameObject attackBtnObj = GameObject.Find("MobileAttackButton");
        if (attackBtnObj != null)
        {
            Button btn = attackBtnObj.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(AttackButton);
            }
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
        if (!HasLocalControl || !gameObject.activeInHierarchy) return;

        if (PauseManager.IsPaused)
        {
            moveInput = Vector2.zero;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            SetRunAnim(0f, 0f);
            return;
        }

        HandleInput();
        ApplyNetworkedAnimations();
    }

    private void FixedUpdate()
    {
        if (!HasLocalControl || !gameObject.activeInHierarchy) return;

        Vector2 currentPos = transform.position;
        float dt = Mathf.Max(0.0001f, Time.fixedDeltaTime);
        actualDisplacementVel = (currentPos - lastFixedPos) / dt;
        lastFixedPos = currentPos;

        if (PauseManager.IsPaused)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            blockedWallTimer = 0f;
            return;
        }

        ApplyMovementPhysics();

        if (moveInput.sqrMagnitude > 0.01f && !isShooting && !isKnockback)
        {
            if (actualDisplacementVel.sqrMagnitude < 0.06f)
                blockedWallTimer += dt;
            else
                blockedWallTimer = 0f;
        }
        else
        {
            blockedWallTimer = 0f;
        }
    }

    private void HandleInput()
    {
        float x = 0f;
        float y = 0f;

        if (joystick != null && (Mathf.Abs(joystick.Horizontal) > 0.1f || Mathf.Abs(joystick.Vertical) > 0.1f))
        {
            x = joystick.Horizontal;
            y = joystick.Vertical;
        }
        else if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
        }

        Vector2 rawInput = new Vector2(x, y);
        moveInput = rawInput.sqrMagnitude > 1f ? rawInput.normalized : rawInput;

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            AttackButton();
        }
    }

    private void ApplyMovementPhysics()
    {
        if (rb == null) return;

        if (isShooting)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (!isKnockback)
        {
            if (moveInput.x > 0.1f && facingDirection == -1) RequestFlip(1);
            else if (moveInput.x < -0.1f && facingDirection == 1) RequestFlip(-1);

            float currentSpeed = StatsManager.instance != null ? StatsManager.instance.speed : moveSpeed;
            rb.linearVelocity = moveInput.sqrMagnitude > 0.002f ? moveInput * currentSpeed : Vector2.zero;
        }
    }

    private void ApplyNetworkedAnimations()
    {
        if (animator == null || rb == null) return;

        // Prevent stand-running when idle, shooting, paused, or blocked against a solid obstacle
        if (isShooting || moveInput.sqrMagnitude < 0.01f || blockedWallTimer > 0.12f)
        {
            SetRunAnim(0f, 0f);
            return;
        }

        Vector2 vel = actualDisplacementVel.sqrMagnitude > 0.04f ? actualDisplacementVel : rb.linearVelocity;
        float horizontalView = Mathf.Abs(vel.x) > 0.12f ? Mathf.Abs(vel.x) : 0f;
        float verticalView = Mathf.Abs(vel.y) > 0.12f ? Mathf.Abs(vel.y) : 0f;
        SetRunAnim(horizontalView, verticalView);
    }

    private void SetRunAnim(float horizontalView, float verticalView)
    {
        if (animator == null) return;
        animator.SetFloat("horizontal", horizontalView);
        animator.SetFloat("vertical", verticalView);
    }

    private void RequestFlip(int newDirection)
    {
        if (IsOffline) ApplyFlip(newDirection);
        else
        {
            facingDirection = newDirection;
            FlipServerRpc(newDirection);
        }
    }

    [ServerRpc]
    private void FlipServerRpc(int newDirection) => FlipClientRpc(newDirection);

    [ClientRpc]
    private void FlipClientRpc(int newDirection) => ApplyFlip(newDirection);

    private void ApplyFlip(int newDirection)
    {
        facingDirection = newDirection;

        if (visualsChild != null)
        {
            float baseScaleX = Mathf.Abs(visualsChild.localScale.x);
            visualsChild.localScale = new Vector3(baseScaleX * newDirection, visualsChild.localScale.y, visualsChild.localScale.z);
            transform.localScale = Vector3.one;
        }
        else
        {
            float baseScaleX = Mathf.Abs(transform.localScale.x);
            transform.localScale = new Vector3(baseScaleX * newDirection, transform.localScale.y, transform.localScale.z);
        }
    }

    public void AttackButton()
    {
        if (!HasLocalControl || PauseManager.IsPaused) return;

        if (equipment != null)
        {
            switch (equipment.currentWeapon)
            {
                case Player_ChangeEquipment.WeaponType.Sword:
                    if (playerCombat != null && playerCombat.enabled) playerCombat.Attack();
                    break;
                case Player_ChangeEquipment.WeaponType.Bow:
                    if (equipment.bow != null && equipment.bow.enabled) equipment.bow.StartShoot();
                    break;
                case Player_ChangeEquipment.WeaponType.Spear:
                    if (playerSpear != null && playerSpear.enabled) playerSpear.Attack();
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
        if (enemyTransform == null) return;
        Vector2 direction = (transform.position - enemyTransform.position).normalized;

        if (!IsOffline && IsServer && !IsOwner)
            KnockbackClientRpc(direction, force, stunTime);
        else
            ApplyKnockbackPhysics(direction, force, stunTime);
    }

    [ClientRpc]
    private void KnockbackClientRpc(Vector2 direction, float force, float stunTime)
    {
        if (IsOwner) ApplyKnockbackPhysics(direction, force, stunTime);
    }

    private void ApplyKnockbackPhysics(Vector2 direction, float force, float stunTime)
    {
        if (!gameObject.activeInHierarchy || rb == null) return;
        isKnockback = true;
        rb.linearVelocity = direction * force;

        if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
        knockbackRoutine = StartCoroutine(KnockbackCounter(stunTime));
    }

    private IEnumerator KnockbackCounter(float duration)
    {
        yield return new WaitForSeconds(duration);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        isKnockback = false;
        knockbackRoutine = null;
    }
}