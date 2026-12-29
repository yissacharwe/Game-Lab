using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pixel-art aim cursor. Replaces the system mouse pointer with a crosshair,
/// and draws an arrow around the player pointing where they aim.
/// Put this on the Player (same object as PlayerController). All graphics are
/// generated at runtime, so no sprites need to be assigned.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class AimCursor : MonoBehaviour
{
    [Header("What to show")]
    [SerializeField] private bool hideSystemCursor = true;
    [SerializeField] private bool showReticle = true;
    [SerializeField] private bool showDirectionArrow = true;

    [Header("Look")]
    [SerializeField] private Color mainColor = new Color(1f, 0.81f, 0f, 1f);        // lyre gold
    [SerializeField] private Color outlineColor = new Color(0.25f, 0.15f, 0f, 1f);
    [Tooltip("Pixels per unit for the generated graphics. Match your sprites (Orpheus uses 100).")]
    [SerializeField] private int pixelsPerUnit = 100;
    [SerializeField] private int sortingOrder = 500;

    [Header("Arrow")]
    [Tooltip("How far from the player the arrow orbits.")]
    [SerializeField] private float arrowDistance = 0.5f;
    [Tooltip("Centre of Orpheus's body relative to the Player's pivot (his feet).")]
    [SerializeField] private Vector2 bodyOffset = new Vector2(0f, 0.47f);

    [Header("Feedback")]
    [Tooltip("Crosshair grows to this size for a moment on each attack.")]
    [SerializeField] private float pulseScale = 1.4f;
    [Tooltip("Arrow jumps this much further out on each attack.")]
    [SerializeField] private float arrowKick = 0.12f;
    [SerializeField] private float pulseTime = 0.15f;

    private PlayerController controller;
    private PlayerAttack attack;
    private ElementCaster caster;
    private Camera cam;

    private Transform root;
    private SpriteRenderer reticle, arrow;
    private float pulseTimer;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        attack = GetComponent<PlayerAttack>();
        caster = GetComponent<ElementCaster>();
    }

    private void OnEnable()
    {
        if (attack != null) attack.OnAttack += HandleAttack;
        if (caster != null) caster.OnNoteFired += HandleNoteFired;
        ApplyCursorVisibility(true);
        if (root != null) root.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (attack != null) attack.OnAttack -= HandleAttack;
        if (caster != null) caster.OnNoteFired -= HandleNoteFired;
        Cursor.visible = true;
        if (root != null) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && enabled) ApplyCursorVisibility(true);
    }

    private void ApplyCursorVisibility(bool active)
    {
        if (hideSystemCursor) Cursor.visible = !active;
    }

    private void Start()
    {
        cam = Camera.main;
        root = new GameObject("AimCursor").transform; // not parented, so it never rotates/flips with the player

        if (showReticle) reticle = MakeRenderer("Reticle", BuildReticle());
        if (showDirectionArrow) arrow = MakeRenderer("Arrow", BuildArrow());
    }

    private void HandleAttack() => pulseTimer = pulseTime;
    private void HandleNoteFired(int _) => pulseTimer = pulseTime;

    private void LateUpdate()
    {
        if (root == null) return;
        if (cam == null) cam = Camera.main;

        // aim from the middle of the body, so the arrow points straight at the crosshair
        Vector2 center = (Vector2)transform.position + bodyOffset;
        Vector2 aim = controller.MouseWorldPosition - center;
        aim = aim.sqrMagnitude < 0.0001f ? controller.AimDirection : aim.normalized;
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;

        float pulse = 0f;
        if (pulseTimer > 0f)
        {
            pulseTimer -= Time.deltaTime;
            pulse = Mathf.Clamp01(pulseTimer / pulseTime);
        }

        // Crosshair on the mouse
        if (reticle != null && cam != null && Mouse.current != null)
        {
            Vector3 screen = Mouse.current.position.ReadValue();
            screen.z = Mathf.Abs(cam.transform.position.z);
            Vector3 world = cam.ScreenToWorldPoint(screen);
            reticle.transform.position = new Vector3(world.x, world.y, 0f);
            reticle.transform.localScale = Vector3.one * Mathf.Lerp(1f, pulseScale, pulse);
        }

        // Arrow orbiting Orpheus, pointing at the aim
        if (arrow != null)
        {
            arrow.transform.position = center + aim * (arrowDistance + arrowKick * pulse);
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

    }

    // ---------- helpers ----------

    private SpriteRenderer MakeRenderer(string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;
        return sr;
    }

    /// <summary>Gold ring broken into four arcs, with a centre dot.</summary>
    private Sprite BuildReticle()
    {
        const int size = 19; const int c = 9;
        var px = new bool[size, size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            bool ring = d >= 5.5f && d <= 7f && Mathf.Abs(dx) > 1 && Mathf.Abs(dy) > 1; // gaps on the axes
            bool tick = (dx == 0 && Mathf.Abs(dy) >= 3 && Mathf.Abs(dy) <= 4) ||
                        (dy == 0 && Mathf.Abs(dx) >= 3 && Mathf.Abs(dx) <= 4);              // little inward ticks
            bool dot = dx == 0 && dy == 0;
            px[x, y] = ring || tick || dot;
        }
        return ToSprite(px, size, size, outline: true);
    }

    /// <summary>Chevron pointing right (rotated in code toward the aim).</summary>
    private Sprite BuildArrow()
    {
        string[] rows =
        {
            "XX.....",
            ".XXX...",
            "..XXXX.",
            "...XXXX",
            "..XXXX.",
            ".XXX...",
            "XX.....",
        };
        int w = rows[0].Length + 2, h = rows.Length + 2;
        var px = new bool[w, h];
        for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < rows[r].Length; x++)
                px[x + 1, h - 2 - r] = rows[r][x] == 'X';
        return ToSprite(px, w, h, outline: true);
    }

    private Sprite ToSprite(bool[,] px, int w, int h, bool outline) =>
        PixelArt.FromMask(px, w, h, mainColor, outlineColor, outline, pixelsPerUnit, new Vector2(0.5f, 0.5f));
}
