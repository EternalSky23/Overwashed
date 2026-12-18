using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// New-player help: while a player carries a cloth, a small bobbing arrow (in the player's colour) points at the
/// station(s) its next step happens at - or at the doorway, when that station is in the other room. Nothing is
/// shown with empty hands, and nothing in the blind steam (that event is about remembering).
/// </summary>
public class GuideArrows : MonoBehaviour
{
    private PlayerController player;
    private readonly List<SpriteRenderer> arrows = new List<SpriteRenderer>();
    private readonly List<Vector3> targets = new List<Vector3>();
    private static Station[] stations;
    private static float stationsAt = -1f;

    public static void Attach(PlayerController p)
    {
        var g = p.gameObject.AddComponent<GuideArrows>();
        g.player = p;
    }

    private void OnDestroy()
    {
        foreach (var a in arrows) if (a != null) Destroy(a.gameObject);
    }

    private SpriteRenderer Arrow(int i)
    {
        while (arrows.Count <= i)
        {
            var r = new GameObject("GuideArrow").AddComponent<SpriteRenderer>();
            r.sprite = PixelArt.Get("guide_arrow");
            r.sortingOrder = 56;
            arrows.Add(r);
        }
        return arrows[i];
    }

    /// <summary>Which stations take this cloth next.</summary>
    public static bool IsTarget(Station st, ClothBase c)
    {
        if (st == null || c == null) return false;
        string t = st.Title;
        if (c.ReturnBagged) return st is CounterStation rc && rc.ForPickup;
        if (c.IsBroken) return t == "Pack";
        if (c.NeedsRepair || c.IsStained) return t == "Fix Bench";
        if (c.IsFinished || c.BagCarrier != null)
        {
            // a bag of an order of several: to the Bag Hooks until every cloth is in it, then to the Pickup counter
            var bag = c.BagCarrier != null ? c.BagCarrier : c;
            bool waitForRest = bag.MultiOrder && !bag.BundleComplete && BagRackStation.Instance != null;
            return waitForRest ? st is BagRackStation : st is CounterStation pc && pc.ForPickup;
        }
        var proc = c.GetProcedure();
        if (c.StepIndex >= proc.Length) return t == "Pack";
        switch (proc[c.StepIndex])
        {
            case ProcessStep.MachineWash: return st is MachineStation m1 && m1.Kind == MachineKind.Washer;
            case ProcessStep.DryClean: return st is MachineStation m2 && m2.Kind == MachineKind.DryCleaner;
            case ProcessStep.MachineDry: return st is MachineStation m3 && m3.Kind == MachineKind.Dryer;
            case ProcessStep.HandWash: return st is HandWashStation;
            case ProcessStep.AirDry: return st is DryingRackStation;
            case ProcessStep.Iron: return st is IronStation;
            case ProcessStep.Fold: return t == "Pack";
            case ProcessStep.StainRemoval: return t == "Fix Bench";
        }
        return false;
    }

    private void LateUpdate()
    {
        targets.Clear();
        var c = player != null ? player.Held as ClothBase : null;
        if (c != null && GameData.Balance.guideArrows && !BlindSteam.Active && GameManager.Instance != null && GameManager.Instance.IsRunning)
        {
            if (stations == null || Time.time - stationsAt > 2f) { stations = FindObjectsOfType<Station>(); stationsAt = Time.time; }
            var here = RoomManager.RoomOf(player.transform.position);
            bool elsewhere = false;
            foreach (var st in stations)
            {
                if (st == null || !IsTarget(st, c)) continue;
                if (st.Room != here) { elsewhere = true; continue; }
                var b = st.Collider != null ? st.Collider.bounds : new Bounds(st.transform.position, Vector3.one);
                targets.Add(new Vector3(b.center.x, b.max.y + 0.55f, 0f));
            }
            // the right station is in the other room: point at the doorway
            if (targets.Count == 0 && elsewhere)
            {
                // front: the door is in the top wall, so the arrow stands below it pointing up (z = 1 marks "up")
                var d = RoomManager.DoorOf(here);
                targets.Add(here == Room.Front ? new Vector3(d.x, d.y + 0.55f, 1f) : new Vector3(d.x, d.y + 1.0f, 0f));
            }
        }
        float bob = Mathf.Sin(Time.time * 6f) * 0.08f;
        Color col = PlayerController.TwoPlayers ? player.TagColor : new Color(1f, 0.85f, 0.25f);
        for (int i = 0; i < Mathf.Max(targets.Count, arrows.Count); i++)
        {
            bool on = i < targets.Count;
            var a = Arrow(i);
            a.enabled = on;
            if (!on) continue;
            bool up = targets[i].z > 0.5f;
            a.transform.position = new Vector3(targets[i].x + (PlayerController.TwoPlayers ? (player.Index == 0 ? -0.18f : 0.18f) : 0f), targets[i].y + (up ? -bob : bob), 0f);
            a.transform.rotation = up ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
            a.color = col;
        }
    }
}
