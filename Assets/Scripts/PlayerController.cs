using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Top-down / isometric player controller for Orpheus.
/// - WASD (or arrows / gamepad left stick) moves the player via Rigidbody2D.
/// - The player faces wherever the mouse is on screen.
/// - Drives the Animator: IsMoving, IsAttacking (bools), AimX, AimY (floats).
///   AimX/AimY are snapped to 8 directions. Only the S, SE, E, NE and N sprites are drawn;
///   SW, W and NW use the eastern ones, mirrored here with flipX.
/// Attach to the "Orpheus" object (the one with the Rigidbody2D).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Drag Player/Move from InputSystem_Actions here. If left empty, a WASD + arrows action is created automatically.")]
    [SerializeField] private InputActionReference moveAction;
    [Tooltip("Drag Player/Attack from InputSystem_Actions here. If left empty, left mouse button / gamepad X is used.")]
    [SerializeField] private InputActionReference attackAction;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [Tooltip("Higher = snappier starts/stops. Set very high for instant movement.")]
    [SerializeField] private float acceleration = 50f;
    [Tooltip("Scale vertical movement. 1 = same speed in all directions; 0.5 = classic 2:1 isometric feel.")]
    [Range(0.25f, 1f)]
    [SerializeField] private float verticalSpeedScale = 1f;

    [Header("Facing")]
    [Tooltip("Mirror the sprite for the western directions (SW, W, NW). Untick if those ever get their own sprites.")]
    [SerializeField] private bool flipSpriteTowardMouse = true;
    [Tooltip("Centre of Orpheus's body relative to the pivot (his feet). Facing is measured from here.")]
    [SerializeField] private Vector2 bodyCenter = new Vector2(0f, 0.47f);
    [Tooltip("Sprite to flip left/right toward the mouse. Auto-found if empty.")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Set true if the Orpheus sprite is drawn facing LEFT by default.")]
    [SerializeField] private bool spriteFacesLeft = false;
    [Tooltip("Optional child that rotates to point at the mouse (e.g. lyre, weapon, aim indicator).")]
    [SerializeField] private Transform aimPivot;

    [Header("Animation")]
    [Tooltip("Animator with IsMoving, IsAttacking (Bool) and AimX, AimY (Float) parameters. Auto-found if empty.")]
    [SerializeField] private Animator animator;

    /// <summary>Normalized direction from the player to the mouse, in world space.</summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;
    /// <summary>Aim angle in degrees (0 = right, 90 = up).</summary>
    public float AimAngle { get; private set; }
    /// <summary>8-way facing: 0=E,1=NE,2=N,3=NW,4=W,5=SW,6=S,7=SE. Handy for directional animations later.</summary>
    public int FacingIndex8 { get; private set; }
    /// <summary>Current movement input (after normalization).</summary>
    public Vector2 MoveInput { get; private set; }
    public bool IsMoving => MoveInput.sqrMagnitude > 0.01f;
    /// <summary>Where the mouse is, in world space.</summary>
    public Vector2 MouseWorldPosition { get; private set; }
    /// <summary>True while the attack button is held.</summary>
    public bool IsAttacking { get; private set; }

    private static readonly int IsMovingHash    = Animator.StringToHash("IsMoving");
    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");
    private static readonly int AimXHash        = Animator.StringToHash("AimX");
    private static readonly int AimYHash        = Animator.StringToHash("AimY");
    private static readonly int AttackStateHash     = Animator.StringToHash("Attacking");
    private static readonly int AttackWalkStateHash = Animator.StringToHash("Attacking/Walking");
    private bool hasIsMoving, hasIsAttacking, hasAimX, hasAimY;
    private bool attackAnimating;
    private int attackStartFrame;

    private Rigidbody2D rb;
    private Camera cam;
    private InputAction move;
    private InputAction attack;
    private bool ownsMoveAction;
    private bool ownsAttackAction;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        cam = Camera.main;

        if (moveAction != null && moveAction.action != null)
        {
            move = moveAction.action;
        }
        else
        {
            // Fallback so the script works with zero setup.
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");
            ownsMoveAction = true;
        }

        if (attackAction != null && attackAction.action != null)
        {
            attack = attackAction.action;
        }
        else
        {
            attack = new InputAction("Attack", InputActionType.Button);
            attack.AddBinding("<Mouse>/leftButton");
            attack.AddBinding("<Gamepad>/buttonWest");
            ownsAttackAction = true;
        }

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        CacheAnimatorParameters();
    }

    // Only set parameters that exist, so a missing one doesn't spam warnings every frame.
    private void CacheAnimatorParameters()
    {
        hasIsMoving = hasIsAttacking = hasAimX = hasAimY = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.nameHash == IsMovingHash    && p.type == AnimatorControllerParameterType.Bool)  hasIsMoving = true;
            if (p.nameHash == IsAttackingHash && p.type == AnimatorControllerParameterType.Bool)  hasIsAttacking = true;
            if (p.nameHash == AimXHash        && p.type == AnimatorControllerParameterType.Float) hasAimX = true;
            if (p.nameHash == AimYHash        && p.type == AnimatorControllerParameterType.Float) hasAimY = true;
        }
    }

    private void OnEnable()
    {
        move?.Enable();
        attack?.Enable();
    }

    private void OnDisable()
    {
        if (ownsMoveAction) move?.Disable();
        if (ownsAttackAction) attack?.Disable();
        attackAnimating = false;
        if (hasIsAttacking && animator != null && animator.isActiveAndEnabled) animator.SetBool(IsAttackingHash, false);
    }

    private void OnDestroy()
    {
        if (ownsMoveAction) move?.Dispose();
        if (ownsAttackAction) attack?.Dispose();
    }

    private void Update()
    {
        Vector2 input = move.ReadValue<Vector2>();
        MoveInput = Vector2.ClampMagnitude(input, 1f); // no faster diagonals
        IsAttacking = attack.IsPressed();

        UpdateAim();
        UpdateAnimator();
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;
        if (hasIsMoving)    animator.SetBool(IsMovingHash, IsMoving);
        UpdateAttackAnimation();
        if (hasIsAttacking) animator.SetBool(IsAttackingHash, attackAnimating);
        float facing = FacingIndex8 * 45f * Mathf.Deg2Rad;
        if (hasAimX)        animator.SetFloat(AimXHash, Mathf.Cos(facing));
        if (hasAimY)        animator.SetFloat(AimYHash, Mathf.Sin(facing));
    }

    /// <summary>Plays the attack animation once, from start to end. Called when notes are fired.</summary>
    public void PlayAttackAnimation()
    {
        if (animator == null || !hasIsAttacking) return;
        attackAnimating = true;
        attackStartFrame = Time.frameCount;
        animator.SetBool(IsAttackingHash, true);
        animator.Play(IsMoving ? AttackWalkStateHash : AttackStateHash, 0, 0f);
    }

    /// <summary>
    /// Keeps the attack animation going until its last frame. Starting or stopping walking
    /// partway switches between the standing and walking version without restarting it.
    /// </summary>
    private void UpdateAttackAnimation()
    {
        if (!attackAnimating || Time.frameCount <= attackStartFrame + 1) return; // let the animator enter the state first

        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool walkingVersion = state.shortNameHash == AttackWalkStateHash;
        bool inAttack = walkingVersion || state.shortNameHash == AttackStateHash;
        bool lastFrame = state.normalizedTime + Time.deltaTime / Mathf.Max(0.01f, state.length) >= 1f;

        if (!inAttack || lastFrame) attackAnimating = false;
        else if (walkingVersion != IsMoving)
            animator.Play(IsMoving ? AttackWalkStateHash : AttackStateHash, 0, state.normalizedTime);
    }

    private void FixedUpdate()
    {
        Vector2 target = new Vector2(MoveInput.x, MoveInput.y * verticalSpeedScale) * moveSpeed;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, target, acceleration * Time.fixedDeltaTime);
    }

    private void UpdateAim()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || Mouse.current == null) return;

        Vector3 mouseScreen = Mouse.current.position.ReadValue();
        mouseScreen.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector2 mouseWorld = cam.ScreenToWorldPoint(mouseScreen);
        MouseWorldPosition = mouseWorld;

        Vector2 toMouse = mouseWorld - ((Vector2)transform.position + bodyCenter);
        if (toMouse.sqrMagnitude < 0.0001f) return; // mouse on top of player: keep last facing

        AimDirection = toMouse.normalized;
        AimAngle = Mathf.Atan2(AimDirection.y, AimDirection.x) * Mathf.Rad2Deg;
        FacingIndex8 = Mathf.RoundToInt(Mathf.Repeat(AimAngle, 360f) / 45f) % 8;

        // Mirror the eastern sprites for NW, W and SW (don't rotate pixel-art body).
        if (flipSpriteTowardMouse && spriteRenderer != null)
        {
            bool facingWest = FacingIndex8 >= 3 && FacingIndex8 <= 5;
            spriteRenderer.flipX = spriteFacesLeft ? !facingWest : facingWest;
        }

        // Rotate an optional aim child (weapon/indicator) to point at the mouse.
        if (aimPivot != null)
            aimPivot.rotation = Quaternion.Euler(0f, 0f, AimAngle);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, transform.position + (Vector3)AimDirection);
    }
#endif
}
