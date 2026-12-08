using System.Collections;
using UnityEngine;

public sealed class LaundryGame : MonoBehaviour
{
    private sealed class Order
    {
        public readonly string Name;
        public readonly StationKind[] Steps;

        public Order(string name, params StationKind[] steps)
        {
            Name = name;
            Steps = steps;
        }
    }

    private static readonly Order[] Orders =
    {
        new Order("Stained striped shirt", StationKind.Sort, StationKind.Stain, StationKind.Washer,
            StationKind.AirDry, StationKind.Iron, StationKind.Pack),
        new Order("Red T-shirt", StationKind.Sort, StationKind.Washer, StationKind.Dryer, StationKind.Pack),
        new Order("Green sweater", StationKind.Sort, StationKind.HandWash, StationKind.AirDry, StationKind.Pack),
        new Order("Suit", StationKind.Sort, StationKind.DryClean, StationKind.Iron, StationKind.Pack)
    };

    public Camera SceneCamera;
    public LaundryStation[] Stations;
    public TextMesh OrderText;
    public TextMesh StatusText;
    public TextMesh DeliveredText;
    public SpriteRenderer HeldBasket;

    public int Delivered { get; private set; }
    public StationKind NextStation => activeOrder == null ? StationKind.DropOff :
        step == activeOrder.Steps.Length ? StationKind.Pickup : activeOrder.Steps[step];

    private Order activeOrder;
    private LaundryStation workingStation;
    private int step;
    private bool carryingBasket;
    private Rect fullViewport = new Rect(0, 0, 1, 1);

    private void Start()
    {
        FitCamera();
        SetStatus("Click DROP OFF to receive a garment.");
        RefreshDisplay();
    }

    private void Update() => FitCamera();

    private void FitCamera()
    {
        const float mapAspect = 16f / 9f;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        if (aspect > mapAspect)
        {
            float width = mapAspect / aspect;
            SceneCamera.rect = new Rect((1f - width) / 2f, 0, width, 1);
        }
        else if (aspect < mapAspect)
        {
            float height = aspect / mapAspect;
            SceneCamera.rect = new Rect(0, (1f - height) / 2f, 1, height);
        }
        else
        {
            SceneCamera.rect = fullViewport;
        }
    }

    private void OnGUI()
    {
        Event input = Event.current;
        if (input.type == EventType.MouseDown && input.button == 0)
        {
            var point = new Vector3(input.mousePosition.x,
                Screen.height - input.mousePosition.y, -SceneCamera.transform.position.z);
            if (SceneCamera.pixelRect.Contains(point))
            {
                Collider2D hit = Physics2D.OverlapPoint(SceneCamera.ScreenToWorldPoint(point));
                if (hit != null && hit.TryGetComponent(out LaundryStation station))
                {
                    Click(station);
                    input.Use();
                }
            }
        }

        if (workingStation != null)
        {
            Rect viewport = SceneCamera.pixelRect;
            float width = Mathf.Min(240, viewport.width * 0.38f);
            var bar = new Rect(viewport.center.x - width / 2,
                Screen.height - viewport.yMax + viewport.height * 0.105f, width, 5);
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0,
                new Color32(47, 74, 96, 255), 0, 0);
            bar.width *= workingStation.Progress;
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0,
                new Color32(101, 216, 166, 255), 0, 0);
        }
    }

    public void Click(LaundryStation station)
    {
        if (workingStation != null)
        {
            SetStatus(workingStation.DisplayName + " is working.");
            return;
        }
        if (station.Kind == StationKind.Basket)
        {
            carryingBasket = !carryingBasket;
            HeldBasket.enabled = carryingBasket;
            SetStatus(carryingBasket ? "Empty basket picked up." : "Empty basket returned.");
            return;
        }
        if (station.Kind != NextStation)
        {
            SetStatus("Next: " + Label(NextStation) + ".");
            return;
        }

        switch (station.Kind)
        {
            case StationKind.DropOff:
                activeOrder = Orders[Delivered % Orders.Length];
                step = 0;
                SetStatus("Order received. Sort the garment.");
                break;
            case StationKind.Pickup:
                Delivered++;
                activeOrder = null;
                SetStatus("Order delivered. Click DROP OFF for another.");
                break;
            default:
                StartCoroutine(ProcessStation(station));
                break;
        }
        RefreshDisplay();
    }

    private IEnumerator ProcessStation(LaundryStation station)
    {
        workingStation = station;
        station.Begin();
        SetStatus(station.DisplayName + " in progress...");
        float duration = station.Kind == StationKind.Sort || station.Kind == StationKind.Pack ? 0.75f : 2f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
        {
            station.UpdateProgress(elapsed / duration);
            yield return null;
        }
        station.Finish();
        workingStation = null;
        step++;
        SetStatus("Ready for " + Label(NextStation) + ".");
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        OrderText.text = activeOrder == null ? "NEXT ORDER: DROP OFF" :
            activeOrder.Name.ToUpperInvariant() + "  /  " + Label(NextStation).ToUpperInvariant();
        DeliveredText.text = "DELIVERED " + Delivered;
        HeldBasket.enabled = carryingBasket;
        foreach (LaundryStation station in Stations)
            station.ShowReady(workingStation == null && station.Kind == NextStation);
    }

    private void SetStatus(string value) => StatusText.text = value;

    private static string Label(StationKind kind) => kind switch
    {
        StationKind.DropOff => "Drop off",
        StationKind.Stain => "Stain treatment",
        StationKind.DryClean => "Dry clean",
        StationKind.HandWash => "Hand wash",
        StationKind.AirDry => "Outdoor rack",
        StationKind.Pack => "Fold & pack",
        _ => kind.ToString()
    };
}

