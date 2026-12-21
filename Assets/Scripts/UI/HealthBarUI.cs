using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Player health bar in the top-left corner of the screen.
/// Add this to any GameObject in the scene (e.g. an empty "HUD" object).
/// It builds its own Canvas and finds the player's Health automatically.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [Tooltip("Leave empty to use the Health on the player (the object with PlayerController).")]
    [SerializeField] private Health target;

    [Header("Layout (pixels at 1920x1080)")]
    [SerializeField] private Vector2 margin = new Vector2(30f, 30f);
    [SerializeField] private Vector2 size = new Vector2(360f, 32f);
    [SerializeField] private float border = 4f;

    [Header("Colours")]
    [SerializeField] private Color borderColor = new Color(0.08f, 0.05f, 0.03f, 1f);
    [SerializeField] private Color backgroundColor = new Color(0.25f, 0.08f, 0.08f, 1f);
    [SerializeField] private Color fillColor = new Color(0.85f, 0.15f, 0.15f, 1f);
    [SerializeField] private Color damageTrailColor = new Color(1f, 0.85f, 0.4f, 1f);

    [Header("Animation")]
    [Tooltip("How fast the yellow 'damage taken' trail shrinks to the new value.")]
    [SerializeField] private float trailSpeed = 0.8f;
    [SerializeField] private float trailDelay = 0.3f;

    [SerializeField] private bool showNumbers = true;

    private RectTransform fill, trail;
    private Text label;
    private float shown = 1f, trailValue = 1f, trailWaitUntil;

    private void Start()
    {
        if (target == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                target = player.GetComponentInParent<Health>();
                if (target == null) target = player.GetComponentInChildren<Health>();
            }
        }
        if (target == null)
        {
            Debug.LogWarning("HealthBarUI: no Health found on the player. Add a Health component to Orpheus.", this);
            enabled = false;
            return;
        }

        BuildUI();
        target.OnHealthChanged += HandleHealthChanged;
        shown = trailValue = Fraction();
        Apply();
    }

    private void OnDestroy()
    {
        if (target != null) target.OnHealthChanged -= HandleHealthChanged;
    }

    private float Fraction() => target.MaxHealth > 0 ? (float)target.CurrentHealth / target.MaxHealth : 0f;

    private void HandleHealthChanged(int current, int max)
    {
        float f = Fraction();
        if (f < shown) trailWaitUntil = Time.time + trailDelay; // took damage: hold the trail briefly
        else trailValue = f;                                   // healed: trail jumps up too
        shown = f;
        Apply();
    }

    private void Update()
    {
        if (trailValue > shown && Time.time >= trailWaitUntil)
        {
            trailValue = Mathf.MoveTowards(trailValue, shown, trailSpeed * Time.deltaTime);
            SetWidth(trail, trailValue);
        }
    }

    private void Apply()
    {
        SetWidth(fill, shown);
        SetWidth(trail, trailValue);
        if (label != null) label.text = $"{target.CurrentHealth} / {target.MaxHealth}";
    }

    private static void SetWidth(RectTransform rt, float f)
    {
        if (rt != null) rt.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
    }

    // ---------- UI construction ----------

    private void BuildUI()
    {
        var canvasGO = new GameObject("HealthBarCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Outer border, anchored to the top-left corner
        var frame = MakeImage("HealthBar", canvasGO.transform, borderColor);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
        frame.anchoredPosition = new Vector2(margin.x, -margin.y);
        frame.sizeDelta = size + Vector2.one * border * 2f;

        var back = MakeImage("Background", frame, backgroundColor);
        Stretch(back, border);

        trail = MakeImage("DamageTrail", back, damageTrailColor);
        Stretch(trail, 0f);
        fill = MakeImage("Fill", back, fillColor);
        Stretch(fill, 0f);

        // Thin highlight along the top of the fill for a bit of depth
        var shine = MakeImage("Shine", fill, new Color(1f, 1f, 1f, 0.25f));
        shine.anchorMin = new Vector2(0f, 0.65f); shine.anchorMax = new Vector2(1f, 0.85f);
        shine.offsetMin = shine.offsetMax = Vector2.zero;

        if (showNumbers)
        {
            var textGO = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            textGO.transform.SetParent(frame, false);
            var rt = (RectTransform)textGO.transform;
            Stretch(rt, 0f);
            label = textGO.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = Mathf.RoundToInt(size.y * 0.7f);
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            textGO.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }
    }

    private static RectTransform MakeImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
