using UnityEngine;

/// <summary>
/// Random event item: dropped on the floor. Carry it to a machine (washer / dryer / dry cleaner)
/// and press Space to make that machine 2x faster for the rest of the day.
/// </summary>
public class UpgradeKit : MonoBehaviour, IHoldable
{
    private static readonly System.Collections.Generic.List<UpgradeKit> All = new System.Collections.Generic.List<UpgradeKit>();
    /// <summary>An upgrade kit somewhere in the shop that has not been used yet (the event card shows it).</summary>
    public static bool AnyWaiting { get { All.RemoveAll(k => k == null); return All.Count > 0; } }
    /// <summary>Unused kits anywhere: on the floor, carried or parked on a table.</summary>
    public static int Unused { get { All.RemoveAll(k => k == null); return All.Count; } }

    public Station CurrentStation { get; set; }
    public bool OnFloor { get; private set; } = true;

    private SpriteRenderer sr;
    private float bobTime;

    private void Awake()
    {
        All.Add(this);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("kit");
        sr.sortingOrder = -45; // lies on the floor: under everyone standing (Crowd uses -40 and up)
        var col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.45f;
    }

    private void OnDestroy() => All.Remove(this);

    private void Update()
    {
        if (!OnFloor) return;
        // little bobbing so the player notices it
        bobTime += Time.deltaTime;
        sr.transform.localScale = Vector3.one * (1f + Mathf.Sin(bobTime * 6f) * 0.08f);
    }

    public void AttachTo(Transform anchor, int sortingOrder)
    {
        OnFloor = false;
        transform.SetParent(anchor, false);
        transform.localPosition = Vector3.zero;
        transform.localScale = Vector3.one;
        sr.sortingOrder = sortingOrder;
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }

    public void Detach()
    {
        CurrentStation = null;
    }
}
