using UnityEngine;

public enum StationKind
{
    DropOff, Sort, Stain, Washer, Dryer, DryClean, HandWash, AirDry,
    Iron, Pack, Pickup, Basket
}

[RequireComponent(typeof(SpriteRenderer))]
public sealed class LaundryStation : MonoBehaviour
{
    public StationKind Kind;
    public string DisplayName;
    public Sprite[] WorkingFrames;
    public SpriteRenderer Indicator;
    public bool IsWorking { get; private set; }
    public float Progress { get; private set; }

    private SpriteRenderer rendererComponent;
    private Sprite restingSprite;

    public void Begin()
    {
        rendererComponent = GetComponent<SpriteRenderer>();
        restingSprite = rendererComponent.sprite;
        IsWorking = true;
        UpdateProgress(0f);
    }

    public void UpdateProgress(float progress)
    {
        Progress = Mathf.Clamp01(progress);
        if (WorkingFrames != null && WorkingFrames.Length > 0)
        {
            rendererComponent.sprite =
                WorkingFrames[Mathf.FloorToInt(Progress * 12f) % WorkingFrames.Length];
        }
    }

    public void Finish()
    {
        IsWorking = false;
        if (rendererComponent != null)
            rendererComponent.sprite = restingSprite;
    }

    public void ShowReady(bool ready)
    {
        if (Indicator != null)
            Indicator.enabled = ready;
    }
}

