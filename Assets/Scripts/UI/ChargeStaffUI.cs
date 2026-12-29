using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a circular music staff around Orpheus and shows each charged element as a note on it,
/// going clockwise from the bar line. Notes leave the staff one by one when the charge is fired.
/// Used-up notes are grey, notes that form a combo pulse together, and notes that would hurt Orpheus flicker.
/// Put this on the Player together with ElementCaster.
/// </summary>
[RequireComponent(typeof(ElementCaster))]
public class ChargeStaffUI : MonoBehaviour
{
    [Header("Staff")]
    [Tooltip("Centre of the circle relative to the Player's pivot (his feet).")]
    [SerializeField] private Vector2 centerOffset = new Vector2(-0.02f, 0.47f);
    [Tooltip("Radius of the middle staff line, in world units.")]
    [SerializeField] private float radius = 0.62f;
    [Tooltip("Pixels between the 5 staff lines.")]
    [SerializeField] private int lineSpacing = 3;
    [SerializeField] private Color staffColor = new Color(0.1f, 0.08f, 0.12f, 0.75f);
    [SerializeField] private Color barColor = new Color(0.1f, 0.08f, 0.12f, 1f);
    [Tooltip("Angle of the bar line where the staff starts (90 = top, 180 = left). Notes go clockwise from here.")]
    [SerializeField] private float startAngle = 135f;
    [Tooltip("Show the empty staff even when nothing is charged.")]
    [SerializeField] private bool alwaysShowStaff = false;

    [Header("Notes")]
    [Tooltip("Degrees between notes. Leave 0 to spread a full wheel evenly around the whole circle.")]
    [SerializeField] private float noteSpacingDegrees = 0f;
    [SerializeField] private float noteScale = 0.85f;
    [SerializeField] private float popTime = 0.12f;
    [SerializeField] private float leaveTime = 0.15f;

    [Header("Rendering")]
    [SerializeField] private float fadeSpeed = 8f;
    [SerializeField] private int pixelsPerUnit = 100;
    [SerializeField] private int sortingOrder = 450;

    private class Note
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public float frameRate;
        public float phase;
        public Vector3 centerOffset;
        public float bornAt;
        public float leavingAt = -1f;
        public bool spent, inCombo, dangerous;
    }

    private ElementCaster caster;
    private Transform root;
    private SpriteRenderer staff;
    private readonly List<Note> charging = new();
    private List<Note> firing = new();
    private readonly List<Note> dying = new();
    private float alpha;
    private float spacing;

    private void Awake() => caster = GetComponent<ElementCaster>();

    private void OnEnable()
    {
        caster.OnChargeAdded += HandleChargeAdded;
        caster.OnPlanChanged += HandlePlanChanged;
        caster.OnChargesCancelled += HandleCancelled;
        caster.OnReleaseStarted += HandleRelease;
        caster.OnNoteFired += HandleNoteFired;
        caster.FiringOriginProvider = FiringOrigin;
        if (root != null) root.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        caster.OnChargeAdded -= HandleChargeAdded;
        caster.OnPlanChanged -= HandlePlanChanged;
        caster.OnChargesCancelled -= HandleCancelled;
        caster.OnReleaseStarted -= HandleRelease;
        caster.OnNoteFired -= HandleNoteFired;
        if (caster.FiringOriginProvider == FiringOrigin) caster.FiringOriginProvider = null;
        if (root != null) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }

    private void Start()
    {
        root = new GameObject("ChargeStaff").transform;
        spacing = noteSpacingDegrees > 0f ? noteSpacingDegrees : 360f / Mathf.Max(1, caster.MaxCharges);

        var go = new GameObject("Staff");
        go.transform.SetParent(root, false);
        staff = go.AddComponent<SpriteRenderer>();
        staff.sprite = BuildStaff();
        staff.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) staff.sharedMaterial = PixelArt.UnlitMaterial;
        root.position = (Vector2)transform.position + centerOffset;
    }

    // ---------- events from the caster ----------

    private void HandleChargeAdded(int index, ElementType type)
    {
        var data = caster.Library.Get(type);
        if (data == null) return;

        var go = new GameObject($"{type}Note");
        go.transform.SetParent(root, false);
        var visual = new GameObject("Visual");
        visual.transform.SetParent(go.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder + 1;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;

        var frames = ElementLibrary.FramesOrFallback(data);
        sr.sprite = frames[0];
        var note = new Note
        {
            transform = go.transform,
            renderer = sr,
            frames = frames,
            frameRate = data.frameRate,
            phase = Random.value * 10f,
            centerOffset = -frames[0].bounds.center,
            bornAt = Time.time,
        };
        visual.transform.localPosition = note.centerOffset;

        float angle = (startAngle - spacing * 0.5f - index * spacing) * Mathf.Deg2Rad;
        float r = radius + data.staffPitch / (float)pixelsPerUnit;
        go.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * r;
        charging.Add(note);
    }

    private void HandlePlanChanged(WheelPlan plan)
    {
        if (plan == null) return;
        for (int i = 0; i < charging.Count && i < plan.spent.Length; i++)
        {
            int a = plan.attackOfNote[i];
            var attack = a >= 0 ? plan.attacks[a] : null;
            charging[i].spent = plan.spent[i];
            charging[i].dangerous = attack != null && attack.HurtsPlayer;
            charging[i].inCombo = attack != null && attack.kind != AttackKind.Element && !attack.HurtsPlayer;
        }
    }

    private void HandleCancelled()
    {
        foreach (var n in charging) Leave(n);
        charging.Clear();
    }

    private void HandleRelease(IReadOnlyList<ElementType> sequence)
    {
        foreach (var n in firing) if (n != null) Leave(n); // anything left from a previous release
        firing = new List<Note>(charging);
        charging.Clear();
    }

    private void HandleNoteFired(int index)
    {
        if (index < 0 || index >= firing.Count || firing[index] == null) return;
        Leave(firing[index]);
        firing[index] = null;
    }

    private Vector2? FiringOrigin(int index)
    {
        if (index < 0 || index >= firing.Count || firing[index] == null) return null;
        return firing[index].transform.position; // note's centre on the staff
    }

    private void Leave(Note n)
    {
        if (n.leavingAt < 0f) n.leavingAt = Time.time;
        dying.Add(n);
    }

    // ---------- per frame ----------

    private void LateUpdate()
    {
        if (root == null) return;
        root.position = (Vector2)transform.position + centerOffset;

        bool anything = charging.Count > 0 || dying.Count > 0 || firing.Exists(n => n != null);
        float target = alwaysShowStaff || anything ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, fadeSpeed * Time.deltaTime);
        staff.color = new Color(1f, 1f, 1f, alpha);

        foreach (var n in charging) Animate(n);
        foreach (var n in firing) if (n != null && n.leavingAt < 0f) Animate(n);

        for (int i = dying.Count - 1; i >= 0; i--)
        {
            var n = dying[i];
            float k = (Time.time - n.leavingAt) / leaveTime;
            if (k >= 1f || n.transform == null)
            {
                if (n.transform != null) Destroy(n.transform.gameObject);
                dying.RemoveAt(i);
                continue;
            }
            Animate(n);
            n.transform.localScale = Vector3.one * noteScale * (1f + 0.6f * k);
            var c = n.renderer.color; c.a = alpha * (1f - k); n.renderer.color = c;
        }
    }

    private void Animate(Note n)
    {
        if (n.transform == null) return;
        int f = n.frames.Length > 1 ? (int)((Time.time + n.phase) * n.frameRate) % n.frames.Length : 0;
        n.renderer.sprite = n.frames[f];

        if (n.leavingAt < 0f)
        {
            float k = Mathf.Clamp01((Time.time - n.bornAt) / popTime);
            float pop = Mathf.Lerp(1.6f, 1f, k * k);
            if (n.inCombo) pop *= 1f + 0.12f * Mathf.Sin(Time.time * 9f);
            n.transform.localScale = Vector3.one * noteScale * pop;

            Color c = Color.white;
            if (n.spent) c = new Color(0.35f, 0.35f, 0.35f, 0.6f);
            else if (n.dangerous && (int)(Time.time * 10f) % 2 == 0) c = new Color(1f, 0.3f, 0.3f);
            c.a *= alpha;
            n.renderer.color = c;
        }
    }

    // ---------- staff texture ----------

    private Sprite BuildStaff()
    {
        int R = Mathf.RoundToInt(radius * pixelsPerUnit);
        int half = R + lineSpacing * 2 + 6;
        int size = half * 2 + 1;
        var cols = new Color32[size * size];
        Color32 line = staffColor, bar = barColor;

        // five concentric staff lines
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
            for (int k = -2; k <= 2; k++)
                if (Mathf.Abs(d - (R + k * lineSpacing)) < 0.5f) { cols[y * size + x] = line; break; }
        }

        // repeat-sign style bar line at the start: thick bar, thin bar, two dots
        float a = startAngle * Mathf.Deg2Rad;
        Vector2 radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 tangent = new Vector2(radial.y, -radial.x); // clockwise
        float inner = R - 2 * lineSpacing, outer = R + 2 * lineSpacing;

        void Plot(Vector2 p)
        {
            int px = Mathf.RoundToInt(p.x) + half, py = Mathf.RoundToInt(p.y) + half;
            if (px >= 0 && py >= 0 && px < size && py < size) cols[py * size + px] = bar;
        }
        for (float s = inner; s <= outer; s += 0.25f)
        {
            for (float w = -1f; w <= 1f; w += 0.5f) Plot(radial * s + tangent * w);  // thick
            Plot(radial * s + tangent * 3f);                                      // thin
        }
        foreach (float s in new[] { R - lineSpacing * 0.5f, R + lineSpacing * 0.5f })
            for (float dx = 0; dx <= 1f; dx += 0.5f)
            for (float dy = -0.5f; dy <= 0.5f; dy += 0.5f)
                Plot(radial * (s + dy) + tangent * (5.5f + dx));                     // dots

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), pixelsPerUnit);
    }
}
