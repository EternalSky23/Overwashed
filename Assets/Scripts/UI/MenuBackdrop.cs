using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The moving background of the main menu and the tutorial: soap bubbles rising and wobbling, and clothes in all
/// their colours tumbling slowly across, behind everything. Unscaled time (works while the game is paused).
/// </summary>
public class MenuBackdrop : MonoBehaviour
{
    private const int Bubbles = 26, Clothes = 9;

    private RectTransform area;
    private RectTransform[] bubble;
    private float[] bubbleSpeed, bubblePhase, bubbleSize;
    private RectTransform[] cloth;
    private Vector2[] clothVel;
    private float[] clothSpin;
    private static Sprite bubbleSprite;

    /// <summary>Fill 'parent' (stretched) with the moving background; put it right after the background colour.</summary>
    public static MenuBackdrop Create(Transform parent, float alpha = 1f)
    {
        var rt = UIFactory.Rect(parent, "Backdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var b = rt.gameObject.AddComponent<MenuBackdrop>();
        b.area = rt;
        b.Build(alpha);
        return b;
    }

    private Vector2 Size => area.rect.size.x > 10f ? area.rect.size : new Vector2(1920f, 1080f);

    private void Build(float alpha)
    {
        var mid = new Vector2(0.5f, 0.5f);
        var size = Size;
        cloth = new RectTransform[Clothes];
        clothVel = new Vector2[Clothes];
        clothSpin = new float[Clothes];
        for (int i = 0; i < Clothes; i++)
        {
            var type = (ClothType)(i % 4);
            var img = UIDemo.Pic(area, PixelArt.ClothKey(type, Random.Range(0, PixelArt.ClothColors)), Vector2.zero, Random.Range(70f, 120f), "Cloth");
            img.color = new Color(1f, 1f, 1f, 0.16f * alpha);
            img.raycastTarget = false;
            cloth[i] = img.rectTransform;
            cloth[i].anchoredPosition = new Vector2(Random.Range(-size.x, size.x) * 0.5f, Random.Range(-size.y, size.y) * 0.5f);
            clothVel[i] = new Vector2(Random.Range(18f, 40f) * (i % 2 == 0 ? 1f : -1f), Random.Range(-10f, 10f));
            clothSpin[i] = Random.Range(-25f, 25f);
        }

        if (bubbleSprite == null) bubbleSprite = MakeBubble();
        bubble = new RectTransform[Bubbles];
        bubbleSpeed = new float[Bubbles];
        bubblePhase = new float[Bubbles];
        bubbleSize = new float[Bubbles];
        for (int i = 0; i < Bubbles; i++)
        {
            bubbleSize[i] = Random.Range(14f, 46f);
            var img = UIFactory.Panel(area, "Bubble", new Color(0.75f, 0.92f, 1f, Random.Range(0.25f, 0.55f) * alpha), mid, mid, mid,
                Vector2.zero, Vector2.one * bubbleSize[i]);
            img.sprite = bubbleSprite;
            img.raycastTarget = false;
            bubble[i] = img.rectTransform;
            bubble[i].anchoredPosition = new Vector2(Random.Range(-size.x, size.x) * 0.5f, Random.Range(-size.y, size.y) * 0.5f);
            bubbleSpeed[i] = Random.Range(30f, 80f) * (60f / (bubbleSize[i] + 30f)); // small ones rise faster
            bubblePhase[i] = Random.Range(0f, 10f);
        }
    }

    private void Update()
    {
        if (bubble == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), t = Time.unscaledTime;
        var size = Size;
        float hx = size.x * 0.5f + 80f, hy = size.y * 0.5f + 80f;
        for (int i = 0; i < Bubbles; i++)
        {
            var p = bubble[i].anchoredPosition;
            p.y += bubbleSpeed[i] * dt;
            p.x += Mathf.Sin(t * 1.3f + bubblePhase[i]) * 18f * dt;
            if (p.y > hy) p = new Vector2(Random.Range(-hx, hx), -hy);
            bubble[i].anchoredPosition = p;
            float wob = 1f + 0.08f * Mathf.Sin(t * 4f + bubblePhase[i]);
            bubble[i].localScale = new Vector3(wob, 2f - wob, 1f);
        }
        for (int i = 0; i < Clothes; i++)
        {
            var p = cloth[i].anchoredPosition + clothVel[i] * dt;
            p.y += Mathf.Sin(t * 0.7f + i) * 12f * dt;
            if (p.x > hx) p.x = -hx; else if (p.x < -hx) p.x = hx;
            if (p.y > hy) p.y = -hy; else if (p.y < -hy) p.y = hy;
            cloth[i].anchoredPosition = p;
            cloth[i].localRotation = Quaternion.Euler(0f, 0f, cloth[i].localEulerAngles.z + clothSpin[i] * dt);
        }
    }

    /// <summary>A soap bubble: a thin ring with a shine in the top left, white (tinted by the Image).</summary>
    private static Sprite MakeBubble()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (n - 1) * 0.5f, r = n * 0.5f - 1f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = 0f;
                if (d <= r) a = d > r - 2.2f ? 0.95f : 0.12f;                    // ring, and a faint inside
                var shine = Vector2.Distance(new Vector2(x, y), new Vector2(c - r * 0.42f, c + r * 0.42f));
                if (shine < r * 0.2f) a = 1f;                                    // the shine
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
