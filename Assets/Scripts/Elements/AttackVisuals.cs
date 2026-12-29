using UnityEngine;

/// <summary>Simple code-made effects (puffs, bursts, lightning) until there is real art for the attacks.</summary>
public class AttackVisuals : MonoBehaviour
{
    private static Sprite puff;
    private static Material lineMaterial;

    /// <summary>White pixel-art blob, 0.32 units wide. Tint it with the renderer's colour.</summary>
    public static Sprite Puff
    {
        get
        {
            if (puff == null)
            {
                const int size = 32;
                var px = new bool[size, size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - 15.5f, dy = y - 15.5f;
                    float edge = 14f + Mathf.Sin(Mathf.Atan2(dy, dx) * 5f) * 1.5f;
                    px[x, y] = dx * dx + dy * dy < edge * edge;
                }
                puff = PixelArt.FromMask(px, size, size, Color.white, Color.clear, false, 100, new Vector2(0.5f, 0.5f));
            }
            return puff;
        }
    }

    public static SpriteRenderer MakePuff(Transform parent, Color color, int sortingOrder)
    {
        var go = new GameObject("Puff");
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Puff;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        if (PixelArt.UnlitMaterial != null) sr.sharedMaterial = PixelArt.UnlitMaterial;
        return sr;
    }

    // ---------- expanding burst ----------

    private SpriteRenderer sr;
    private Color color;
    private float radius, bornAt;
    private const float BurstTime = 0.25f;

    public static void Burst(Vector2 position, float radius, Color color)
    {
        var go = new GameObject("Burst");
        go.transform.position = position;
        var v = go.AddComponent<AttackVisuals>();
        v.sr = MakePuff(go.transform, color, 440);
        v.color = color;
        v.radius = radius;
        v.bornAt = Time.time;
        v.Update();
    }

    private void Update()
    {
        float k = (Time.time - bornAt) / BurstTime;
        if (k >= 1f) { Destroy(gameObject); return; }
        sr.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, k) * radius / 0.16f;
        sr.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
    }

    // ---------- lightning ----------

    public static void Bolt(Vector2 a, Vector2 b, Color color)
    {
        var go = new GameObject("Bolt");
        var lr = go.AddComponent<LineRenderer>();
        if (lineMaterial == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) lineMaterial = new Material(shader);
        }
        lr.sharedMaterial = lineMaterial;
        lr.startWidth = lr.endWidth = 0.03f;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = 450;
        // jagged line
        const int segments = 6;
        lr.positionCount = segments + 1;
        Vector2 perp = Vector2.Perpendicular(b - a).normalized;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float jitter = (i == 0 || i == segments) ? 0f : Random.Range(-0.06f, 0.06f);
            lr.SetPosition(i, Vector2.Lerp(a, b, t) + perp * jitter);
        }
        Destroy(go, 0.12f);
    }
}
