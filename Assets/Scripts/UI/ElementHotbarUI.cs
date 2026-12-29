using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Bottom-left panel listing every element you can cast with its key.
/// Each element set is a row; the active set (the one Q/E/R currently cast) is highlighted,
/// and the mouse wheel switches sets. Builds its own Canvas at runtime.
/// </summary>
public class ElementHotbarUI : MonoBehaviour
{
    [Tooltip("Leave empty to find the ElementCaster on the player automatically.")]
    [SerializeField] private ElementCaster caster;

    [Header("Layout (pixels at 1920x1080)")]
    [SerializeField] private Vector2 margin = new Vector2(30f, 30f);
    [SerializeField] private float slotSize = 72f;
    [SerializeField] private float slotGap = 8f;
    [SerializeField] private float rowGap = 12f;
    [SerializeField] private float iconSize = 46f;
    [SerializeField] private bool showElementNames = true;
    [SerializeField] private bool showHint = true;
    [Tooltip("Show what the notes on the wheel will do when fired.")]
    [SerializeField] private bool showNextAttack = true;

    [Header("Colours")]
    [SerializeField] private Color activeBorder = new Color(1f, 0.81f, 0f, 1f);
    [SerializeField] private Color inactiveBorder = new Color(0.25f, 0.22f, 0.3f, 1f);
    [SerializeField] private Color slotBackground = new Color(0.08f, 0.06f, 0.1f, 0.85f);
    [SerializeField] private Color flashColor = new Color(1f, 0.95f, 0.7f, 1f);
    [Range(0f, 1f)] [SerializeField] private float inactiveAlpha = 0.4f;

    [Header("Animation")]
    [Tooltip("Animate the element icons. Off = show one still frame per element.")]
    [SerializeField] private bool animateIcons = false;
    [SerializeField] private float inactiveScale = 0.85f;
    [SerializeField] private float switchSpeed = 12f;

    private class Slot
    {
        public RectTransform rect;
        public Image border, background, icon;
        public Sprite[] frames;
        public float frameRate, phase, flash;
    }

    private class Row
    {
        public RectTransform rect;
        public CanvasGroup group;
        public Text marker;
        public readonly List<Slot> slots = new();
        public float scale = 1f;
    }

    private readonly List<Row> rows = new();
    private Font font;
    private Text nextAttack;

    private void Start()
    {
        if (caster == null) caster = FindFirstObjectByType<ElementCaster>();
        if (caster == null)
        {
            Debug.LogWarning("ElementHotbarUI: no ElementCaster found on the player.", this);
            enabled = false;
            return;
        }
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Build();
        caster.OnSlotPressed += HandleSlotPressed;
        caster.OnChargeRejected += HandleRejected;
        caster.OnPlanChanged += HandlePlanChanged;
        foreach (var r in rows) r.scale = 1f;
        Apply(instant: true);
    }

    private void OnDestroy()
    {
        if (caster == null) return;
        caster.OnSlotPressed -= HandleSlotPressed;
        caster.OnChargeRejected -= HandleRejected;
        caster.OnPlanChanged -= HandlePlanChanged;
    }

    private void HandleSlotPressed(int set, int slot)
    {
        if (set < rows.Count && slot < rows[set].slots.Count) rows[set].slots[slot].flash = 1f;
    }

    private void HandlePlanChanged(WheelPlan plan)
    {
        if (nextAttack == null) return;
        if (plan == null) { nextAttack.text = ""; return; }
        nextAttack.text = plan.attacks.Count == 0
            ? "Nothing (the notes cancelled out)"
            : string.Join("  >  ", plan.attacks.ConvertAll(WheelResolver.Describe));
    }

    private void HandleRejected()
    {
        // staff is full: shake the active row a little
        if (caster.ActiveSet < rows.Count) rows[caster.ActiveSet].slots.ForEach(s => s.flash = -1f);
    }

    private void Update() => Apply(instant: false);

    private void Apply(bool instant)
    {
        float t = instant ? 1f : 1f - Mathf.Exp(-switchSpeed * Time.deltaTime);
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            bool active = r == caster.ActiveSet;

            row.scale = Mathf.Lerp(row.scale, active ? 1f : inactiveScale, t);
            row.rect.localScale = Vector3.one * row.scale;
            row.group.alpha = Mathf.Lerp(row.group.alpha, active ? 1f : inactiveAlpha, t);
            row.marker.enabled = active;

            foreach (var s in row.slots)
            {
                if (animateIcons && s.frames.Length > 1)
                    s.icon.sprite = s.frames[(int)((Time.time + s.phase) * s.frameRate) % s.frames.Length];

                Color border = active ? activeBorder : inactiveBorder;
                if (s.flash > 0f) border = Color.Lerp(border, flashColor, s.flash);
                if (s.flash < 0f) border = Color.Lerp(border, new Color(0.9f, 0.2f, 0.2f), -s.flash);
                s.border.color = border;
                float pop = 1f + 0.12f * Mathf.Max(0f, s.flash);
                s.rect.localScale = Vector3.one * pop;
                s.flash = Mathf.MoveTowards(s.flash, 0f, Time.deltaTime * 4f);
            }
        }
    }

    // ---------- building ----------

    private void Build()
    {
        var canvasGO = new GameObject("ElementHotbarCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var sets = caster.Sets;
        var keys = caster.SlotKeys;
        float rowHeight = slotSize + (showElementNames ? 18f : 0f);
        float markerWidth = 16f;

        for (int r = 0; r < sets.Count; r++)
        {
            var row = new Row();
            var rowGO = new GameObject($"Row_{sets[r].name}", typeof(RectTransform), typeof(CanvasGroup));
            rowGO.transform.SetParent(canvasGO.transform, false);
            row.rect = (RectTransform)rowGO.transform;
            row.group = rowGO.GetComponent<CanvasGroup>();
            row.group.alpha = 1f;
            row.rect.anchorMin = row.rect.anchorMax = row.rect.pivot = Vector2.zero;
            // first set on top, so the list reads top-to-bottom
            float y = margin.y + (sets.Count - 1 - r) * (rowHeight + rowGap);
            row.rect.anchoredPosition = new Vector2(margin.x, y);
            int count = sets[r].elements != null ? sets[r].elements.Length : 0;
            row.rect.sizeDelta = new Vector2(markerWidth + count * (slotSize + slotGap), rowHeight);

            // little gold arrow showing the active row
            row.marker = MakeText(row.rect, ">", 26, activeBorder, TextAnchor.MiddleLeft);
            var mrt = row.marker.rectTransform;
            mrt.anchorMin = new Vector2(0f, 0f); mrt.anchorMax = new Vector2(0f, 1f);
            mrt.pivot = new Vector2(0f, 0.5f);
            mrt.sizeDelta = new Vector2(markerWidth, 0f);
            mrt.anchoredPosition = new Vector2(0f, showElementNames ? 9f : 0f);

            for (int i = 0; i < count; i++)
            {
                var type = sets[r].elements[i];
                var data = caster.Library.Get(type);
                string key = i < keys.Count ? KeyLabel(keys[i]) : "";
                row.slots.Add(MakeSlot(row.rect, new Vector2(markerWidth + i * (slotSize + slotGap), 0f), data, type, key));
            }
            rows.Add(row);
        }

        if (showNextAttack)
        {
            nextAttack = MakeText((RectTransform)canvasGO.transform, "", 22, activeBorder, TextAnchor.LowerLeft);
            var nrt = nextAttack.rectTransform;
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = Vector2.zero;
            nrt.sizeDelta = new Vector2(900f, 28f);
            nrt.anchoredPosition = new Vector2(margin.x + markerWidth, margin.y + sets.Count * (rowHeight + rowGap) + 26f);
        }

        if (showHint && sets.Count > 1)
        {
            var hint = MakeText((RectTransform)canvasGO.transform, "Mouse wheel: switch set", 16,
                new Color(1f, 1f, 1f, 0.6f), TextAnchor.LowerLeft);
            var hrt = hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = Vector2.zero;
            hrt.sizeDelta = new Vector2(400f, 22f);
            hrt.anchoredPosition = new Vector2(margin.x + markerWidth, margin.y + sets.Count * (rowHeight + rowGap));
        }
    }

    private Slot MakeSlot(RectTransform parent, Vector2 pos, ElementLibrary.Element data, ElementType type, string key)
    {
        var s = new Slot();
        var go = new GameObject($"Slot_{type}", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        s.rect = (RectTransform)go.transform;
        s.rect.anchorMin = s.rect.anchorMax = Vector2.zero;
        s.rect.pivot = new Vector2(0.5f, 0.5f);
        s.rect.sizeDelta = new Vector2(slotSize, slotSize);
        float nameSpace = showElementNames ? 18f : 0f;
        s.rect.anchoredPosition = pos + new Vector2(slotSize * 0.5f, nameSpace + slotSize * 0.5f);

        s.border = MakeImage(s.rect, inactiveBorder);
        Stretch(s.border.rectTransform, 0f);
        s.background = MakeImage(s.rect, slotBackground);
        Stretch(s.background.rectTransform, 3f);

        s.frames = data != null ? ElementLibrary.FramesOrFallback(data) : new Sprite[0];
        s.frameRate = data != null ? data.frameRate : 10f;
        s.phase = Random.value * 5f;
        s.icon = MakeImage(s.rect, Color.white);
        s.icon.sprite = StillFrame(s.frames, type);
        s.icon.preserveAspect = true;
        var irt = s.icon.rectTransform;
        irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
        irt.sizeDelta = new Vector2(iconSize, iconSize);
        irt.anchoredPosition = new Vector2(4f, -2f);

        // key badge in the top-left corner
        var badge = MakeImage(s.rect, new Color(0f, 0f, 0f, 0.7f));
        var brt = badge.rectTransform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
        brt.sizeDelta = new Vector2(24f, 24f);
        brt.anchoredPosition = new Vector2(4f, -4f);
        var keyText = MakeText(brt, key, 18, Color.white, TextAnchor.MiddleCenter);
        Stretch(keyText.rectTransform, 0f);

        if (showElementNames)
        {
            var label = MakeText(s.rect, type.ToString(), 15, Color.white, TextAnchor.UpperCenter);
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.sizeDelta = new Vector2(20f, 18f);
            lrt.anchoredPosition = new Vector2(0f, -1f);
        }
        return s;
    }

    /// <summary>Icon shown when not animating: the first frame, except Electric uses its last frame.</summary>
    private static Sprite StillFrame(Sprite[] frames, ElementType type)
    {
        if (frames == null || frames.Length == 0) return null;
        return type == ElementType.Electric ? frames[frames.Length - 1] : frames[0];
    }

    private static string KeyLabel(Key key)
    {
        string s = key.ToString();
        if (s.StartsWith("Digit")) return s.Substring(5);
        return s.Length > 3 ? s.Substring(0, 3) : s;
    }

    private static Image MakeImage(Transform parent, Color color)
    {
        var go = new GameObject("Image", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text MakeText(Transform parent, string text, int size, Color color, TextAnchor anchor)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        return t;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
