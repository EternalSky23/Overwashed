using System.Collections.Generic;
using UnityEngine;
using EventKind = RandomEventManager.EventKind;

/// <summary>
/// One place for how each random event looks to the player: its name, icon and colour (main menu chips, the event
/// card in the top-left corner), and - while it is going on - what to do and how long it still lasts.
/// </summary>
public sealed class EventInfo
{
    public readonly EventKind Kind;
    public readonly string Name;
    public readonly string Icon;
    public readonly Color Color;

    private EventInfo(EventKind kind, string name, string icon, Color32 color)
    {
        Kind = kind; Name = name; Icon = icon; Color = color;
    }

    /// <summary>Every random event, in the order the days bring them in.</summary>
    public static readonly EventInfo[] All =
    {
        new EventInfo(EventKind.Kit, "Upgrade Kit", "event_kit", new Color32(255, 160, 120, 255)),
        new EventInfo(EventKind.Kid, "Naughty Kid", "event_kid", new Color32(255, 150, 140, 255)),
        new EventInfo(EventKind.Focus, "Focus Time", "event_focus", new Color32(200, 214, 240, 255)),
        new EventInfo(EventKind.Overclock, "Overclock", "event_overclock", new Color32(255, 170, 70, 255)),
        new EventInfo(EventKind.Nano, "Nano Detergent", "event_nano", new Color32(120, 243, 202, 255)),
        new EventInfo(EventKind.Vip, "VIP Customer", "event_vip", new Color32(255, 209, 110, 255)),
        new EventInfo(EventKind.Foam, "Foam Apocalypse", "event_foam", new Color32(141, 224, 255, 255)),
        new EventInfo(EventKind.Lavender, "Lavender Haze", "event_lavender", new Color32(205, 160, 255, 255)),
        new EventInfo(EventKind.Power, "Power Cut", "event_blackout", new Color32(255, 209, 138, 255)),
        new EventInfo(EventKind.Steam, "Blind Steam", "event_steam", new Color32(220, 232, 245, 255)),
        new EventInfo(EventKind.Basket, "Double-Deck Basket", "event_basket", new Color32(219, 184, 255, 255)),
        new EventInfo(EventKind.Static, "Static Cling", "event_static", new Color32(150, 200, 255, 255)),
    };

    public static EventInfo Of(EventKind kind)
    {
        foreach (var e in All) if (e.Kind == kind) return e;
        return All[0];
    }

    /// <summary>An event going on right now, as the corner card shows it.</summary>
    public struct Live
    {
        public EventInfo Info;
        public string Instruction;
        public float Left;   // seconds left (0 when it has no clock)
        public float Total;  // its full length (0 when it has no clock)
        public bool Timed => Total > 0f;
    }

    /// <summary>The events going on right now: the ones that need the players first (power, foam, kid...).</summary>
    public static void Collect(List<Live> into)
    {
        into.Clear();
        var B = GameData.Balance;
        var events = RandomEventManager.Instance;

        if (PowerCut.Out)
            Add(into, EventKind.Power, "Machines stopped! Hold E at the breaker box.");
        if (FoamBurst.AnyActive)
            Add(into, EventKind.Foam, FoamBurst.AnyWarning ? "A washer is bubbling. Step away!" : "Slippery foam! Don't slide into things.");
        if (Kid.AnyMischief)
            Add(into, EventKind.Kid, "Press Space near the kid to shoo them.");
        var oc = events != null ? events.OverclockedMachine : null;
        if (oc != null)
            Add(into, EventKind.Overclock, $"Catch the clothes at the {oc.Title} door!", oc.OverclockLeft, B.overclockTime);
        if (LavenderHaze.Active)
            Add(into, EventKind.Lavender, "Your controls are reversed!", LavenderHaze.Instance.SecondsLeft, B.lavenderTime);
        if (BlindSteam.Active)
            Add(into, EventKind.Steam, "Clothes are hidden. Remember them!", BlindSteam.Instance.SecondsLeft, B.steamTime);
        if (StaticCling.Active)
            Add(into, EventKind.Static, "Clothes stick to you. Space feeds one in.", StaticCling.Instance.SecondsLeft, B.staticTime);
        if (FocusTime.Active)
            Add(into, EventKind.Focus, "Time stands still. Set things straight!", FocusTime.Instance.SecondsLeft, B.focusTime);
        if (events != null && events.ActiveEffect == EventKind.Nano)
            Add(into, EventKind.Nano, "Wrong steps cost no star.", events.EffectRemaining, events.EffectDuration);
        if (events != null && events.ActiveEffect == EventKind.Basket)
            Add(into, EventKind.Basket, "Carry 3 pieces. Each extra slows you.", events.EffectRemaining, events.EffectDuration);
        if (UpgradeKit.AnyWaiting)
            Add(into, EventKind.Kit, "Take it to a machine: 2x speed for good.");
        if (ShowVip())
            Add(into, EventKind.Vip, "Pays double, but comes back sooner.");
    }

    /// <summary>The VIP card shows for a few seconds when a VIP comes in, then goes away like the others; while the
    /// order list is open (Tab) it shows again for as long as a VIP order is still waiting.</summary>
    public const float VipCardSeconds = 6f;
    private static readonly Dictionary<int, float> vipSeen = new Dictionary<int, float>();

    private static bool ShowVip()
    {
        var om = OrderManager.Instance;
        if (om == null) { vipSeen.Clear(); return false; }
        bool any = false, fresh = false;
        foreach (var o in om.ActiveOrders)
        {
            if (!o.Vip) continue;
            any = true;
            if (!vipSeen.TryGetValue(o.Id, out float since)) vipSeen[o.Id] = since = Time.time;
            if (Time.time - since < VipCardSeconds) fresh = true;
        }
        if (!any) vipSeen.Clear();
        return fresh || (any && HUD.OrdersPanelOpen);
    }

    private static void Add(List<Live> into, EventKind kind, string instruction, float left = 0f, float total = 0f)
    {
        into.Add(new Live { Info = Of(kind), Instruction = instruction, Left = Mathf.Max(0f, left), Total = total });
    }

}
