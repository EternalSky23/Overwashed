using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Overwashed > Custom Art Report: lists joy's redrawn objects (Resources/Art/Overwashed/custom) next to the
/// generated picture they replace - pixel sizes, scale and shape - and which ones do not fit (kept generated).
/// Written to Temp/custom_art_report.txt (also after every script reload, so it is always current).
/// </summary>
[InitializeOnLoad]
public static class CustomArtReport
{
    static CustomArtReport() => EditorApplication.delayCall += () => Write(false);

    [MenuItem("Overwashed/Custom Art Report")]
    public static void Menu() => Write(true);

    private static void Write(bool open)
    {
        var dir = Path.Combine(Application.dataPath, "Resources/Art/Overwashed/custom");
        if (!Directory.Exists(dir)) return;
        var sb = new StringBuilder();
        sb.AppendLine("key\tgenerated px\tppu\tjoy px\tscale w\tscale h\tfits");
        foreach (var file in Directory.GetFiles(dir, "*.png"))
        {
            string key = Path.GetFileNameWithoutExtension(file);
            Sprite gen = null;
            try { gen = PixelArt.Generated(key); } catch { }
            var tex = Resources.Load<Texture2D>("Art/Overwashed/custom/" + key);
            if (gen == null || tex == null) { sb.AppendLine($"{key}\t-\t-\t{(tex != null ? tex.width + "x" + tex.height : "-")}\t-\t-\tNO GENERATED KEY"); continue; }
            var r = gen.rect;
            float sw = tex.width / r.width, sh = tex.height / r.height;
            bool fits = Mathf.Abs((tex.width / (float)tex.height) / (r.width / r.height) - 1f) <= 0.2f;
            sb.AppendLine($"{key}\t{r.width}x{r.height}\t{gen.pixelsPerUnit}\t{tex.width}x{tex.height}\t{sw:0.00}\t{sh:0.00}\t{(fits ? "ok" : "SHAPE DIFFERS")}");
        }
        var path = Path.Combine(Application.dataPath, "../Temp/custom_art_report.txt");
        File.WriteAllText(path, sb.ToString());
        WriteCompare(dir);
        if (open) EditorUtility.RevealInFinder(path);
    }

    /// <summary>Temp/custom_art_compare.png: per key the generated picture (left) and joy's (right), both drawn at
    /// the size they have in the world, so a misfit shows.</summary>
    private static void WriteCompare(string dir)
    {
        var files = Directory.GetFiles(dir, "*.png");
        const int cell = 120, cols = 6;
        int rows = (files.Length + cols - 1) / cols;
        var outTex = new Texture2D(cols * cell * 2, rows * cell, TextureFormat.RGBA32, false);
        var bg = new Color[outTex.width * outTex.height];
        for (int i = 0; i < bg.Length; i++) bg[i] = ((i / outTex.width) / cell + (i % outTex.width) / (cell * 2)) % 2 == 0 ? new Color(0.16f, 0.17f, 0.2f) : new Color(0.21f, 0.22f, 0.26f);
        outTex.SetPixels(bg);
        for (int i = 0; i < files.Length; i++)
        {
            string key = Path.GetFileNameWithoutExtension(files[i]);
            Sprite gen = null;
            try { gen = PixelArt.Generated(key); } catch { }
            var joy = Resources.Load<Texture2D>("Art/Overwashed/custom/" + key);
            if (gen == null || joy == null) continue;
            int cx = (i % cols) * cell * 2, cy = (rows - 1 - i / cols) * cell;
            float worldW = gen.rect.width / gen.pixelsPerUnit, worldH = gen.rect.height / gen.pixelsPerUnit;
            float s = (cell - 8) / Mathf.Max(worldW, worldH); // px per unit in this cell
            Blit(outTex, Copy(gen.texture), gen.textureRect, cx + 4, cy + 4, worldW * s, worldH * s);
            Blit(outTex, Copy(joy), new Rect(0, 0, joy.width, joy.height), cx + cell + 4, cy + 4, worldW * s, worldH * s);
        }
        outTex.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../Temp/custom_art_compare.png"), outTex.EncodeToPNG());
    }

    private static Texture2D Copy(Texture2D src)
    {
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        return t;
    }

    // nearest-neighbour copy of a rect of src into dst at (x, y) with size w x h, alpha-blended
    private static void Blit(Texture2D dst, Texture2D src, Rect r, int x, int y, float w, float h)
    {
        int iw = Mathf.Max(1, Mathf.RoundToInt(w)), ih = Mathf.Max(1, Mathf.RoundToInt(h));
        for (int py = 0; py < ih; py++)
            for (int px = 0; px < iw; px++)
            {
                int dx = x + px, dy = y + py;
                if (dx < 0 || dy < 0 || dx >= dst.width || dy >= dst.height) continue;
                var c = src.GetPixel((int)(r.x + px * r.width / iw), (int)(r.y + py * r.height / ih));
                if (c.a <= 0.01f) continue;
                dst.SetPixel(dx, dy, Color.Lerp(dst.GetPixel(dx, dy), new Color(c.r, c.g, c.b, 1f), c.a));
            }
    }
}
