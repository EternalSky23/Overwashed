using UnityEngine;

/// <summary>
/// joy's service bell (Art/Overwashed/front/service_bell_idle|ring) standing on the drop-off counter, over the
/// small bell drawn on the counter. Ring(): the ringing frame and a little hop for a moment.
/// </summary>
public class ServiceBell : MonoBehaviour
{
    private const float Width = 0.56f;      // units: a bit wider than the bell drawn on the counter, so it covers it
    private const float RingTime = 0.45f;

    private SpriteRenderer sr;
    private Sprite idle, ring;
    private float ringLeft;

    /// <summary>Put a bell on 'parent' standing at local 'foot'; null when the art is not there.</summary>
    public static ServiceBell Create(Transform parent, Vector2 foot, int sorting)
    {
        var idleTex = Resources.Load<Texture2D>("Art/Overwashed/front/service_bell_idle");
        var ringTex = Resources.Load<Texture2D>("Art/Overwashed/front/service_bell_ring");
        if (idleTex == null || !ThirdPartyArt.Enabled) return null;
        var b = new GameObject("ServiceBell").AddComponent<ServiceBell>();
        b.transform.SetParent(parent, false);
        b.transform.localPosition = foot;
        b.sr = b.gameObject.AddComponent<SpriteRenderer>();
        b.sr.sortingOrder = sorting;
        b.idle = Make(idleTex);
        b.ring = ringTex != null ? Make(ringTex) : b.idle;
        b.sr.sprite = b.idle;
        return b;
    }

    private static Sprite Make(Texture2D t)
    {
        t.filterMode = FilterMode.Point;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0f), t.width / Width, 0, SpriteMeshType.FullRect);
    }

    public void Ring() => ringLeft = RingTime;

    private void Update()
    {
        if (ringLeft <= 0f) return;
        ringLeft -= Time.deltaTime;
        bool on = ringLeft > 0f;
        sr.sprite = on ? ring : idle;
        float k = on ? Mathf.Sin((1f - ringLeft / RingTime) * Mathf.PI) : 0f; // hop up and back
        transform.localScale = new Vector3(1f + 0.08f * k, 1f - 0.05f * k + 0.1f * k, 1f);
    }
}
