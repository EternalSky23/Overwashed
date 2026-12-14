using UnityEngine;

/// <summary>
/// Tiny code-only effects: particle bursts, smoke puffs, "pop" scaling and drop shadows (fake depth).
/// </summary>
public class Fx : MonoBehaviour
{
    private Vector3 velocity;
    private float life, maxLife;
    private SpriteRenderer sr;
    private Color baseColor;
    private float grow;

    /// <summary>Little squares flying out of a point (success, delivery, upgrade...).</summary>
    public static void Burst(Vector3 pos, Color color, int count = 12, float speed = 2.6f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Spawn("spark", pos, dir * speed * Random.Range(0.6f, 1.1f), color, Random.Range(0.4f, 0.7f), 0f, 1.2f);
        }
    }

    /// <summary>Grey puffs going up (burnt, jammed machine).</summary>
    public static void Smoke(Vector3 pos, int count = 5)
    {
        for (int i = 0; i < count; i++)
        {
            var v = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.6f, 1.2f), 0f);
            Spawn("smoke", pos + (Vector3)Random.insideUnitCircle * 0.2f, v, Color.white, Random.Range(0.7f, 1.1f), 0.9f, 1.6f);
        }
    }

    /// <summary>White puffs (steam from the iron).</summary>
    public static void Steam(Vector3 pos, int count = 4)
    {
        for (int i = 0; i < count; i++)
        {
            var v = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.7f, 1.1f), 0f);
            Spawn("smoke", pos + (Vector3)Random.insideUnitCircle * 0.15f, v, new Color(1f, 1f, 1f, 0.8f), Random.Range(0.5f, 0.8f), 0.8f, 1.2f);
        }
    }

    /// <summary>White foam puffs shooting from 'from' towards 'to' (the fire extinguisher).</summary>
    public static void Spray(Vector2 from, Vector2 to, int sortingOrder = 45)
    {
        var dir = (to - from);
        float dist = Mathf.Max(0.3f, dir.magnitude);
        dir /= dist;
        for (int i = 0; i < 3; i++)
        {
            var d = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f)) * dir;
            Spawn("spark", from, d * dist * Random.Range(2.6f, 3.4f), new Color(1f, 1f, 1f, 1f), Random.Range(0.35f, 0.5f), 1.2f, 1.8f)
                .sortingOrder = sortingOrder;
        }
    }

    private static SpriteRenderer Spawn(string key, Vector3 pos, Vector3 vel, Color color, float lifeTime, float growth, float scale)
    {
        var go = new GameObject("Fx");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        var fx = go.AddComponent<Fx>();
        fx.sr = go.AddComponent<SpriteRenderer>();
        fx.sr.sprite = PixelArt.Get(key);
        fx.sr.sortingOrder = 45;
        fx.sr.color = color;
        fx.baseColor = color;
        fx.velocity = vel;
        fx.maxLife = lifeTime;
        fx.grow = growth;
        return fx.sr;
    }

    private void Update()
    {
        life += Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        velocity *= 1f - Time.deltaTime * 2.5f;
        transform.localScale += Vector3.one * grow * Time.deltaTime;
        var c = baseColor;
        c.a *= 1f - life / maxLife;
        sr.color = c;
        if (life >= maxLife) Destroy(gameObject);
    }

    /// <summary>Soft dark ellipse under an object: cheap "3D" grounding.</summary>
    public static SpriteRenderer AddShadow(Transform parent, Vector2 offset, float width, int sortingOrder = 0)
    {
        var go = new GameObject("Shadow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        go.transform.localScale = new Vector3(width / 2f, width / 2f * 0.9f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("shadow");
        sr.sortingOrder = sortingOrder;
        return sr;
    }
}

/// <summary>Scale punch animation ("pop") on any transform.</summary>
public class Pop : MonoBehaviour
{
    private float t;
    private Vector3 baseScale;
    private float strength;

    public static void On(Transform target, float amount = 0.35f)
    {
        if (target == null) return;
        var p = target.GetComponent<Pop>();
        if (p == null)
        {
            p = target.gameObject.AddComponent<Pop>();
            p.baseScale = target.localScale;
        }
        p.t = 0f;
        p.strength = amount;
    }

    private void Update()
    {
        t += Time.deltaTime / 0.35f;
        float k = t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI) * strength * (1f - t);
        transform.localScale = baseScale * (1f + k);
        if (t >= 1f)
        {
            transform.localScale = baseScale;
            Destroy(this);
        }
    }
}
