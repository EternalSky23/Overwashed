using UnityEngine;

/// <summary>
/// Drying rack (air dry). Two slots, each dries on its own. No overdue: clothes can wait here,
/// but kids can reach them.
/// </summary>
public class DryingRackStation : Station
{
    [SerializeField] private float duration = 10f;

    public override bool KidCanReach => true;
    // the rack stands still; clothes hang from its top bar (team art) instead of the rack swaying
    public override bool Animating => false;

    private SpriteRenderer[] pins;

    public void Init(float dryDuration)
    {
        duration = dryDuration;
        var pinSprites = ThirdPartyArt.RackPins();
        if (pinSprites == null)
        {
            AddSlot(new Vector2(-0.6f, 0.05f), new Vector2(-0.6f, 0.8f), 0.9f);
            AddSlot(new Vector2(0.6f, 0.05f), new Vector2(0.6f, 0.8f), 0.9f);
            return;
        }
        // hanging: the cloth's top edge at the bar (a cloth is Size units tall, its pivot in the middle),
        // a clothespin drawn over it
        pins = new SpriteRenderer[pinSprites.Length];
        for (int i = 0; i < pinSprites.Length; i++)
        {
            var hang = ThirdPartyArt.RackHang(i);
            AddSlot(new Vector2(hang.x, hang.y - ClothBase.Size * 0.5f), new Vector2(hang.x, 1.15f), 0.8f);
            var pin = new GameObject("Clothespin" + i).AddComponent<SpriteRenderer>();
            pin.transform.SetParent(transform, false);
            pin.transform.localPosition = ThirdPartyArt.RackPinPos(i);
            pin.sprite = pinSprites[i];
            pin.sortingOrder = 9; // over the cloth (5) and its stain / stars (6-8)
            pins[i] = pin;
        }
    }

    protected override Slot PreferredTakeSlot()
    {
        // prefer taking a dried cloth first
        foreach (var s in slots) if (!s.IsEmpty && s.Done) return s;
        return FirstFilledSlot();
    }

    protected override void Update()
    {
        base.Update();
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
            s.Progress += Time.deltaTime / duration;
            s.Bar.Show(true);
            s.Bar.SetValue(s.Progress, new Color(0.55f, 0.85f, 1f));
            if (s.Progress >= 1f)
            {
                s.Done = true;
                cloth.Dry(DryMethod.AirDry, null);
                if (!cloth.IsBroken && !cloth.NeedsRepair) HUD.Toast($"{cloth.DisplayName} is dry on the rack.", HUD.Info);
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
