using UnityEngine;

/// <summary>Builds small pixel-art sprites from code (used by the aim cursor and lyre notes).</summary>
public static class PixelArt
{
    /// <summary>
    /// rows: top row first, 'X' = filled pixel. A 1-pixel border is added so outlines fit.
    /// </summary>
    public static Sprite FromRows(string[] rows, Color fill, Color outlineColor, bool outline, int pixelsPerUnit, Vector2 pivot)
    {
        int w = rows[0].Length + 2, h = rows.Length + 2;
        var px = new bool[w, h];
        for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < rows[r].Length; x++)
                px[x + 1, h - 2 - r] = rows[r][x] == 'X';
        return FromMask(px, w, h, fill, outlineColor, outline, pixelsPerUnit, pivot);
    }

    public static Sprite FromMask(bool[,] px, int w, int h, Color fill, Color outlineColor, bool outline, int pixelsPerUnit, Vector2 pivot)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var cols = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color c = Color.clear;
            if (px[x, y]) c = fill;
            else if (outline && HasNeighbour(px, x, y, w, h)) c = outlineColor;
            cols[y * w + x] = c;
        }
        tex.SetPixels32(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit);
    }

    private static bool HasNeighbour(bool[,] px, int x, int y, int w, int h)
    {
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            int nx = x + ox, ny = y + oy;
            if (nx >= 0 && ny >= 0 && nx < w && ny < h && px[nx, ny]) return true;
        }
        return false;
    }

    private static Material unlit;
    /// <summary>Unlit sprite material so UI-like effects aren't darkened by 2D lights. Null if unavailable.</summary>
    public static Material UnlitMaterial
    {
        get
        {
            if (unlit == null)
            {
                var s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (s != null) unlit = new Material(s);
            }
            return unlit;
        }
    }
}
