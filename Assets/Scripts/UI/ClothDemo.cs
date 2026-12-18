using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UIDemo;

/// <summary>
/// Tutorial page for one kind of cloth: the cloth itself (in one colour; the four it comes in are shown below it), its price, its steps as
/// the stations' pictures with the cloth hopping from one to the next and a line about what to do there, and the
/// stations it must never go to (with what they would do to it). Built from the real cloth (procedure, price,
/// damage texts), so it never goes out of date.
/// </summary>
public class ClothDemo : MonoBehaviour
{
    private const float StepTime = 1.15f;   // seconds the cloth stays at each station
    private const float HopTime = 0.35f;

    private Image bigCloth, token;
    private readonly List<Image> tiles = new List<Image>();
    private readonly List<Vector2> tilePos = new List<Vector2>();
    private readonly List<string> lines = new List<string>();
    private Text stepLine, dangerLine;
    private readonly List<Image> dangerTiles = new List<Image>();
    private readonly List<string> dangers = new List<string>();
    private ClothType type;
    private float started;

    private static readonly Color TileColor = new Color32(38, 55, 77, 255);
    private static readonly Color TileNow = new Color32(70, 120, 150, 255);
    private static readonly Color TileDone = new Color32(34, 62, 58, 255);
    private static readonly Color DangerColor = new Color32(74, 40, 48, 255);

    public static string StepHint(ProcessStep step)
    {
        switch (step)
        {
            case ProcessStep.StainRemoval: return "<b>Fix Bench</b>: scrub the stain off first";
            case ProcessStep.MachineWash: return "<b>Washer</b>: put it in and let it run";
            case ProcessStep.HandWash: return "<b>Hand Wash</b>: hold E to scrub it clean";
            case ProcessStep.DryClean: return "<b>Dry Cleaner</b>: the only safe wash for it";
            case ProcessStep.MachineDry: return "<b>Dryer</b>: put it in and let it run";
            case ProcessStep.AirDry: return "<b>Clothesline</b>: hang it on a free hook";
            case ProcessStep.Iron: return "<b>Ironing Board</b>: hold E to press it";
            case ProcessStep.Fold: return "<b>Pack</b>: fold it and bag it";
        }
        return step.ToString();
    }

    /// <summary>Build the page into 'root' (1300 x 476, anchored at its top).</summary>
    public static ClothDemo Build(RectTransform root, ClothBase cloth)
    {
        var d = root.gameObject.AddComponent<ClothDemo>();
        d.type = cloth.Type;
        var mid = new Vector2(0.5f, 0.5f);
        var area = UIFactory.Rect(root, "Cloth page", mid, mid, mid, new Vector2(0f, 0f), new Vector2(1300f, 476f));

        // ---- left: the cloth, its name and price ----
        var card = UIFactory.Round(UIFactory.Panel(area, "Cloth card", new Color32(30, 46, 66, 255), mid, mid, mid, new Vector2(-480f, 0f), new Vector2(300f, 440f)));
        var glow = UIFactory.Panel(card.transform, "Glow", new Color(1f, 1f, 1f, 0.06f), mid, mid, mid, new Vector2(0f, 70f), new Vector2(230f, 230f));
        UIFactory.Round(glow);
        d.bigCloth = Pic((RectTransform)card.transform, cloth.ArtKey, new Vector2(0f, 70f), 200f, "Cloth");
        Words((RectTransform)card.transform, $"<b>{cloth.DisplayName}</b>", new Vector2(0f, -88f), 44, Color.white, 290f);
        Words((RectTransform)card.transform, $"<b>${cloth.Profit}</b>", new Vector2(0f, -142f), 36, new Color(1f, 0.85f, 0.35f), 290f);
        var dots = UIFactory.Rect(card.transform, "Colours", mid, mid, mid, new Vector2(0f, -188f), new Vector2(200f, 20f));
        for (int c = 0; c < PixelArt.ClothColors; c++)
        {
            Pic(dots, PixelArt.ClothKey(cloth.Type, c), new Vector2((c - 1.5f) * 36f, 0f), 28f, "Colour");
        }

        // ---- right: its steps ----
        var right = UIFactory.Rect(area, "Steps", mid, mid, mid, new Vector2(170f, 0f), new Vector2(940f, 476f));
        Words(right, "<b>Its steps</b>", new Vector2(0f, 222f), 28, new Color(0.6f, 0.85f, 1f), 600f);
        var steps = new List<ProcessStep>(cloth.GetProcedure());
        int n = steps.Count + 1; // + the Pickup counter at the end
        float tile = Mathf.Min(128f, (900f - (n - 1) * 34f) / n), gap = 34f;
        float x0 = -((n * tile) + (n - 1) * gap) * 0.5f + tile * 0.5f;
        for (int i = 0; i < n; i++)
        {
            var p = new Vector2(x0 + i * (tile + gap), 50f);
            var t = UIFactory.Round(UIFactory.Panel(right, "Step tile", TileColor, mid, mid, mid, p, new Vector2(tile, tile)));
            string key = i < steps.Count ? ProcessStepUtil.StationArt(steps[i]) : "counter_pickup";
            Pic((RectTransform)t.transform, key, Vector2.zero, tile * 0.74f);
            d.tiles.Add(t);
            d.tilePos.Add(p);
            d.lines.Add(i < steps.Count ? StepHint(steps[i]) : "<b>Pickup</b>: hand it back and get paid!");
            if (i > 0)
            {
                var arrow = Box(right, new Color(0.7f, 0.75f, 0.85f), p - new Vector2((tile + gap) * 0.5f, 0f), new Vector2(16f, 16f), "Arrow");
                arrow.sprite = ArrowSprite();
            }
        }
        d.token = Pic(right, cloth.ArtKey, d.tilePos[0] + new Vector2(0f, tile * 0.5f + 30f), 52f, "Token");
        d.stepLine = Words(right, "", new Vector2(0f, -48f), 30, Color.white, 900f);
        Words(right, "<color=#E0A060>Stained?</color> Clean it at the <b>Fix Bench</b> before step 1.", new Vector2(0f, -90f), 22, new Color(0.75f, 0.8f, 0.88f), 900f);

        // ---- stations to stay away from ----
        var temp = new List<ProcessStep>();
        foreach (ProcessStep s in System.Enum.GetValues(typeof(ProcessStep)))
            if (!steps.Contains(s) && cloth.DangerReason(s) != null) temp.Add(s);
        if (temp.Count > 0)
        {
            Words(right, "<b>Never take it to</b>", new Vector2(0f, -130f), 26, new Color(1f, 0.6f, 0.55f), 600f);
            float dw = 86f, dgap = 24f;
            float dx0 = -((temp.Count * dw) + (temp.Count - 1) * dgap) * 0.5f + dw * 0.5f;
            for (int i = 0; i < temp.Count; i++)
            {
                var p = new Vector2(dx0 + i * (dw + dgap), -190f);
                var t = UIFactory.Round(UIFactory.Panel(right, "Danger tile", DangerColor, mid, mid, mid, p, new Vector2(dw, dw)));
                var icon = Pic((RectTransform)t.transform, ProcessStepUtil.StationArt(temp[i]), Vector2.zero, dw * 0.7f);
                icon.color = new Color(1f, 1f, 1f, 0.55f);
                Words((RectTransform)t.transform, "<b>✕</b>", new Vector2(dw * 0.28f, -dw * 0.26f), 34, new Color(1f, 0.35f, 0.3f), 40f);
                d.dangerTiles.Add(t);
                d.dangers.Add(cloth.DangerReason(temp[i]));
            }
            d.dangerLine = Words(right, "", new Vector2(0f, -250f), 22, new Color(1f, 0.78f, 0.72f), 900f);
        }
        return d;
    }

    private void OnEnable()
    {
        started = Time.unscaledTime;
    }

    private void Update()
    {
        if (tiles.Count == 0) return;
        float t = Time.unscaledTime - started;

        // the cloth hops along its stations (and waits a moment at the end before starting again)
        float loop = tiles.Count * StepTime + 0.8f;
        float lt = Mathf.Repeat(t, loop);
        int at = Mathf.Min(tiles.Count - 1, Mathf.FloorToInt(lt / StepTime));
        float into = lt - at * StepTime;
        Vector2 above = new Vector2(0f, tiles[0].rectTransform.sizeDelta.y * 0.5f + 30f);
        Vector2 pos = tilePos[at] + above;
        if (at > 0 && into < HopTime)
        {
            float h = into / HopTime;
            pos = Vector2.Lerp(tilePos[at - 1], tilePos[at], Smooth(h)) + above + new Vector2(0f, Hop(h) * 24f);
        }
        At(token, pos);
        for (int i = 0; i < tiles.Count; i++)
        {
            tiles[i].color = i == at ? TileNow : i < at ? TileDone : TileColor;
            float k = i == at ? 1.08f : 1f;
            tiles[i].rectTransform.localScale = new Vector3(k, k, 1f);
        }
        stepLine.text = lines[at];

        // the stations to stay away from: one after another, with what they do to it
        if (dangerTiles.Count > 0)
        {
            int d = Mathf.FloorToInt(t / 2.2f) % dangerTiles.Count;
            for (int i = 0; i < dangerTiles.Count; i++)
            {
                float k = i == d ? 1.06f : 1f;
                dangerTiles[i].rectTransform.localScale = new Vector3(k, k, 1f);
                dangerTiles[i].color = i == d ? new Color32(110, 48, 56, 255) : DangerColor;
            }
            dangerLine.text = dangers[d];
        }
    }
}
