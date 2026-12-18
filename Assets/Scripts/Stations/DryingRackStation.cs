using UnityEngine;

/// <summary>
/// Drying rack (air dry). A long rack with four hangers, each dries on its own. No overdue: clothes can wait here,
/// but kids can reach them. Like the counter, Space acts on the hanger nearest the player (framed).
/// </summary>
public class DryingRackStation : Station
{
    protected override bool ClothLiesFlat => false; // hanging / in the water / inside the machine

    [SerializeField] private float duration = 10f;

    public override bool KidCanReach => true;
    // the rack stands still; clothes hang from its top bar (team art) instead of the rack swaying
    public override bool Animating => false;

    private SpriteRenderer[] pins;

    public void Init(float dryDuration)
    {
        duration = dryDuration;
        // an open frame on thin legs: only a flat strip of shadow along the bottom bar, not a big blot under it
        bool clippedFrame = ThirdPartyArt.UsesRackFrame;
        if (clippedFrame) SetContactShadow(true, ThirdPartyArt.RackWidth(), 0.15f, -0.55f);
        else if (Shadow != null)
        {
            Shadow.localPosition = new Vector3(0.04f, -0.56f, 0f);
            Shadow.localScale = new Vector3(Collider.size.x * 0.47f, 0.62f, 1f);
        }
        var pinSprites = ThirdPartyArt.RackPins();
        int n = ThirdPartyArt.RackSlots;
        if (pinSprites == null)
        {
            for (int i = 0; i < n; i++)
            {
                float x = (i - (n - 1) * 0.5f) * 0.8f;
                AddSlot(new Vector2(x, 0.05f), new Vector2(x, 0.8f), 0.6f);
            }
            return;
        }
        // hanging: the cloth's top edge at the bar (a cloth is Size units tall, its pivot in the middle),
        // a clothespin drawn over it
        pins = new SpriteRenderer[n];
        for (int i = 0; i < n; i++)
        {
            var hang = ThirdPartyArt.RackHang(i);
            AddSlot(new Vector2(hang.x, hang.y - ClothBase.Size * 0.5f), new Vector2(hang.x, clippedFrame ? 0.77f : 1.15f), 0.6f);
            var pin = new GameObject("Clothespin" + i).AddComponent<SpriteRenderer>();
            pin.transform.SetParent(transform, false);
            pin.transform.localPosition = ThirdPartyArt.RackPinPos(i);
            pin.sprite = pinSprites[i % pinSprites.Length];
            pin.sortingOrder = 9; // over the cloth (5) and its stain / stars (6-8)
            pins[i] = pin;
        }
    }

    // Space acts on the hanger nearest the player (like the counter), shown with a frame
    protected override Slot PreferredTakeSlot() => NearestToPlayer(true);
    protected override Slot PreferredFreeSlot() => NearestToPlayer(false);

    protected override void Update()
    {
        base.Update();
        var p = Highlighter;
        Slot pick = null;
        if (IsHighlighted && p != null)
            pick = !p.IsHolding ? PreferredTakeSlot() : PreferredFreeSlot() ?? PreferredTakeSlot(); // take / hang / swap
        ShowPickMarker(pick);
        foreach (var s in slots)
        {
            if (s.IsEmpty) continue;
            var cloth = s.Cloth;
            if (cloth == null || cloth.IsBroken || cloth.NeedsRepair)
            {
                s.Bar.Show(false);
                continue;
            }
            if (s.Done)
            {
                s.Bar.Show(true);
                s.Bar.SetValue(1f, HUD.Good);
                continue;
            }
            if (!FocusTime.Active) s.Progress += Time.deltaTime / duration;
            s.Bar.Show(true);
            s.Bar.SetValue(s.Progress, new Color(0.55f, 0.85f, 1f));
            if (s.Progress >= 1f)
            {
                s.Done = true;
                int previousStep = cloth.StepIndex;
                cloth.Dry(DryMethod.AirDry, null);
                if (cloth.StepIndex > previousStep && !cloth.IsBroken && !cloth.NeedsRepair) HUD.Toast($"{cloth.DisplayName} is dry on the line.", HUD.Info);
            }
        }
    }

    protected override bool CanSwapOut(Slot s) => !s.IsEmpty;

    protected override void OnPlaced(Slot slot)
    {
        // a stained / dirty cloth placed again restarts drying
        slot.ResetWork();
    }
}
