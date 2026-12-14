using UnityEngine;

/// <summary>
/// The workshop's fire extinguisher: it hangs on its stand on the left wall. Take it (Space), hold E at a fire to put it
/// out, and hang it back on the stand (it can't be put down anywhere else, so your hands are full until you do).
/// </summary>
public class FireExtinguisher : MonoBehaviour, IHoldable
{
    public Station CurrentStation { get; set; }

    private SpriteRenderer sr;

    public static FireExtinguisher Create()
    {
        return new GameObject("FireExtinguisher").AddComponent<FireExtinguisher>();
    }

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = PixelArt.Get("extinguisher");
        sr.sortingOrder = 5;
    }

    public void AttachTo(Transform anchor, int sortingOrder)
    {
        transform.SetParent(anchor, false);
        transform.localPosition = Vector3.zero;
        transform.localScale = Vector3.one;
        sr.sortingOrder = sortingOrder;
    }

    public void Detach()
    {
        CurrentStation = null;
    }
}
