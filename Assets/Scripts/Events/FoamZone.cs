using UnityEngine;

/// <summary>A washer spills an explicitly marked patch. The art and speed test share the same footprint.</summary>
internal sealed class FoamZone : MonoBehaviour
{
    private static readonly Vector2 Radius = new Vector2(1.5f, 0.75f);
    private const int BubbleCount = 24;
    private readonly SpriteRenderer[] bubbles = new SpriteRenderer[BubbleCount];
    private SpriteRenderer floor;
    private Vector2 nozzle;
    private float warning;
    private float duration;
    private float age;

    internal bool IsWarning => age < warning;

    internal void Init(Bounds washer, float warningSeconds, float spillSeconds)
    {
        warning = warningSeconds;
        duration = spillSeconds;
        transform.position = new Vector2(washer.center.x, washer.min.y - Radius.y - 0.1f);
        nozzle = new Vector2(washer.center.x, washer.min.y + 0.24f) - (Vector2)transform.position;
        floor = MakeSprite("Foam footprint", "foam_patch", -88);
        for (int i = 0; i < bubbles.Length; i++)
            bubbles[i] = MakeSprite("Bubble", i % 3 == 0 ? "foam_s" : "foam_l", i < 8 ? 35 : -87);
        ShowAt(0f);
    }

    internal bool Contains(Vector2 point)
    {
        if (IsWarning) return false;
        Vector2 offset = point - (Vector2)transform.position;
        return (offset.x / Radius.x) * (offset.x / Radius.x) +
               (offset.y / Radius.y) * (offset.y / Radius.y) <= 1f;
    }

    internal void ShowAt(float elapsed)
    {
        age = elapsed;
        float activeAge = age - warning;
        float fade = Mathf.Clamp01((duration - activeAge) / 0.9f);
        floor.color = IsWarning
            ? new Color(0.65f, 0.9f, 1f, 0.32f + 0.15f * Mathf.Sin(age * 8f))
            : new Color(1f, 1f, 1f, 0.55f + 0.45f * fade);

        for (int i = 0; i < bubbles.Length; i++)
        {
            var bubble = bubbles[i];
            float cycle = Mathf.Repeat(age * (1.25f + i % 4 * 0.18f) + i * 0.29f, 1f);
            float angle = i * 2.39996f;
            if (i < 8)
            {
                // Follow a short arc down from the washer door, then leave the droplets in the patch.
                bubble.enabled = activeAge < 2.2f;
                float spread = IsWarning ? 0.55f : 2.1f;
                var end = new Vector2(Mathf.Cos(angle) * spread * 0.55f, IsWarning ? 0.35f : -0.45f);
                bubble.transform.localPosition = Vector2.Lerp(nozzle, end, cycle) + Vector2.up * (0.4f * Mathf.Sin(cycle * Mathf.PI));
                bubble.transform.localScale = Vector3.one * (0.65f + cycle * 0.65f);
                bubble.color = new Color(1f, 1f, 1f, 1f - 0.8f * cycle);
            }
            else
            {
                bubble.enabled = !IsWarning;
                float ring = 0.21f + (i - 8) * 0.045f;
                bubble.transform.localPosition = new Vector2(Mathf.Cos(angle) * Radius.x, Mathf.Sin(angle) * Radius.y) * ring;
                bubble.transform.localScale = Vector3.one * (1.05f + 0.6f * cycle);
                bubble.color = new Color(0.93f, 0.98f, 1f, (0.55f + 0.35f * Mathf.Sin(cycle * Mathf.PI)) * fade);
            }
        }
    }

    private SpriteRenderer MakeSprite(string name, string sprite, int order)
    {
        var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.sprite = PixelArt.Get(sprite);
        renderer.sortingOrder = order;
        return renderer;
    }
}
