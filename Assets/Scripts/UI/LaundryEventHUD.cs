using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The event cards in the top-left corner: one per random event going on right now (power cut, foam, kid, the timed
/// ones with their seconds left...), the most urgent first, at most <see cref="MaxCards"/> at once - and each
/// player's basket during the double-deck basket. Within the existing HUD canvas (card design by tonyxax).
/// </summary>
internal sealed class LaundryEventHUD
{
    private static readonly Color Surface = new Color32(20, 31, 48, 247);
    private static readonly Color Muted = new Color32(190, 208, 225, 255);
    private static readonly Color Lilac = new Color32(219, 184, 255, 255);

    private const int MaxCards = 3;
    private const float CardHeight = 100f, CardGap = 8f;

    private readonly CardView[] cards = new CardView[MaxCards];
    private readonly List<EventInfo.Live> live = new List<EventInfo.Live>();
    private readonly List<EventInfo.Live> shown = new List<EventInfo.Live>();
    private readonly HashSet<RandomEventManager.EventKind> going = new HashSet<RandomEventManager.EventKind>();
    private readonly List<RandomEventManager.EventKind> ended = new List<RandomEventManager.EventKind>();
    // when each event's card first showed: like the order tickets, a new one pops up for HUD.PopupSeconds, then it
    // folds away until the order list is opened (Tab), which shows every event going on
    private readonly Dictionary<RandomEventManager.EventKind, float> since = new Dictionary<RandomEventManager.EventKind, float>();
    private readonly BasketView[] baskets;

    internal LaundryEventHUD(Transform parent)
    {
        for (int i = 0; i < MaxCards; i++) cards[i] = new CardView(parent, -111f - i * (CardHeight + CardGap));
        baskets = new BasketView[GameData.Players > 1 ? 2 : 1];
        for (int i = 0; i < baskets.Length; i++) baskets[i] = new BasketView(parent, i);
    }

    internal void Refresh(bool visible)
    {
        EventInfo.Collect(live);
        float now = Time.unscaledTime;
        going.Clear();
        foreach (var e in live)
        {
            going.Add(e.Info.Kind);
            if (!since.ContainsKey(e.Info.Kind)) since[e.Info.Kind] = now;
        }
        ended.Clear();
        foreach (var k in since.Keys) if (!going.Contains(k)) ended.Add(k);
        foreach (var k in ended) since.Remove(k);
        shown.Clear();
        if (visible)
            foreach (var e in live)
                if (HUD.OrdersPanelOpen || now - since[e.Info.Kind] < HUD.PopupSeconds) shown.Add(e);
        for (int i = 0; i < cards.Length; i++) cards[i].Show(i < shown.Count ? shown[i] : (EventInfo.Live?)null);

        var players = PlayerController.All;
        for (int i = 0; i < baskets.Length; i++)
        {
            var player = i < players.Count ? players[i] : null;
            baskets[i].Refresh(player, visible && player != null && (RandomEventManager.BasketActive || player.CarryCount > 1));
        }
    }

    /// <summary>One event card: icon, name, what to do, and the seconds left with a bar (timed events only).</summary>
    private sealed class CardView
    {
        private readonly Image card, icon, accent, progress;
        private readonly GameObject timerBadge, track;
        private readonly Text title, instruction, clock;

        internal CardView(Transform parent, float y)
        {
            var topLeft = new Vector2(0f, 1f);
            card = UIFactory.Round(UIFactory.Panel(parent, "Event card", Surface, topLeft, topLeft, topLeft,
                new Vector2(20f, y), new Vector2(458f, CardHeight)));
            var root = card.transform;
            var centerLeft = new Vector2(0f, 0.5f);
            var badge = UIFactory.Round(UIFactory.Panel(root, "Icon background", new Color32(39, 58, 76, 255),
                centerLeft, centerLeft, centerLeft, new Vector2(14f, 4f), new Vector2(56f, 56f)));
            icon = UIFactory.Panel(badge.transform, "Event icon", Color.white, Vector2.one * 0.5f, Vector2.one * 0.5f,
                Vector2.one * 0.5f, Vector2.zero, Vector2.one * 34f);
            icon.preserveAspect = true;
            title = Label(root, "Event title", 28, Color.white, new Vector2(84f, -13f), new Vector2(280f, 34f));
            title.fontStyle = FontStyle.Bold;
            instruction = Label(root, "What to do", 19, Muted, new Vector2(84f, -49f), new Vector2(359f, 28f));

            var tb = UIFactory.Round(UIFactory.Panel(root, "Timer badge", new Color32(39, 58, 76, 255),
                Vector2.one, Vector2.one, Vector2.one, new Vector2(-15f, -16f), new Vector2(63f, 33f)));
            timerBadge = tb.gameObject;
            clock = Label(tb.transform, "Seconds left", 21, Color.white, Vector2.zero, new Vector2(63f, 33f));
            clock.alignment = TextAnchor.MiddleCenter;
            clock.fontStyle = FontStyle.Bold;

            accent = UIFactory.Panel(root, "Event color", Color.white, Vector2.zero, Vector2.zero,
                new Vector2(0f, 0.5f), new Vector2(17f, 12f), new Vector2(53f, 3f));
            var tr = UIFactory.Panel(root, "Progress track", new Color32(59, 78, 100, 255), Vector2.zero,
                new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tr.rectTransform.offsetMin = new Vector2(84f, 10f);
            tr.rectTransform.offsetMax = new Vector2(-17f, 13f);
            track = tr.gameObject;
            progress = UIFactory.Stretch(tr.transform, "Progress", Color.white, false);
            card.gameObject.SetActive(false);
        }

        internal void Show(EventInfo.Live? ev)
        {
            card.gameObject.SetActive(ev.HasValue);
            if (!ev.HasValue) return;
            var e = ev.Value;
            icon.sprite = PixelArt.Get(e.Info.Icon);
            title.text = e.Info.Name;
            instruction.text = e.Instruction;
            title.color = clock.color = accent.color = progress.color = e.Info.Color;
            timerBadge.SetActive(e.Timed);
            track.SetActive(e.Timed);
            if (e.Timed)
            {
                clock.text = $"{Mathf.CeilToInt(e.Left)}s";
                progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(e.Left / e.Total), 1f);
            }
        }
    }

    private static Text Label(Transform parent, string name, int size, Color color, Vector2 position, Vector2 dimensions)
    {
        var topLeft = new Vector2(0f, 1f);
        var label = UIFactory.Label(parent, name, "", size, color, TextAnchor.MiddleLeft,
            topLeft, topLeft, topLeft, position, dimensions);
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.GetComponent<Shadow>().enabled = false;
        return label;
    }

    private sealed class BasketView
    {
        private readonly Image panel;
        private readonly Text label;
        private readonly Text hint;
        private readonly Image[] slots = new Image[PlayerController.BasketCapacity];
        private readonly Image[] items = new Image[PlayerController.BasketCapacity];

        internal BasketView(Transform root, int index)
        {
            panel = UIFactory.Round(UIFactory.Panel(root, $"Basket {index + 1}", Surface, Vector2.zero, Vector2.zero,
                Vector2.zero, new Vector2(20f + index * 354f, 63f), new Vector2(342f, 81f)));
            label = Label(panel.transform, "Basket load", 20, Lilac, new Vector2(16f, -9f), new Vector2(190f, 24f));
            label.fontStyle = FontStyle.Bold;
            hint = Label(panel.transform, "Basket controls", 17, Muted, new Vector2(16f, -37f), new Vector2(177f, 26f));

            for (int i = 0; i < slots.Length; i++)
            {
                var right = new Vector2(1f, 0.5f);
                slots[i] = UIFactory.Round(UIFactory.Panel(panel.transform, $"Slot {i + 1}", Surface, right, right, right,
                    new Vector2(-110f + 46f * i, 0f), new Vector2(42f, 44f)));
                var center = Vector2.one * 0.5f;
                items[i] = UIFactory.Panel(slots[i].transform, "Garment", Color.white, center, center, center,
                    Vector2.zero, new Vector2(29f, 29f));
                items[i].preserveAspect = true;
            }
            panel.gameObject.SetActive(false);
        }

        internal void Refresh(PlayerController player, bool visible)
        {
            panel.gameObject.SetActive(visible);
            if (!visible) return;
            int count = player.Held is ClothBase ? player.CarryCount : 0;
            label.text = PlayerController.TwoPlayers ? $"{player.Label}  {count} / 3" : $"Basket  {count} / 3";
            hint.text = RandomEventManager.BasketActive ? $"{player.BasketKey} collect   {player.InteractKey} use" : $"{player.InteractKey} unload";
            for (int i = 0; i < items.Length; i++)
            {
                var cloth = player.BasketItemAt(i);
                items[i].enabled = cloth != null;
                if (cloth != null) items[i].sprite = PixelArt.Get(PixelArt.ClothKey(cloth.Type));
                slots[i].color = i == 0 && cloth != null
                    ? new Color32(104, 78, 134, 255)
                    : new Color32(40, 53, 75, 255);
            }
        }
    }
}
