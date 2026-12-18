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
    private const float CardHeight = 72f, CardGap = 8f;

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
                if (e.Urgent || HUD.OrdersPanelOpen || now - since[e.Info.Kind] < HUD.PopupSeconds) shown.Add(e); // ones that need the players stay up
        for (int i = 0; i < cards.Length; i++) cards[i].Show(i < shown.Count ? shown[i] : (EventInfo.Live?)null);

        var players = PlayerController.All;
        for (int i = 0; i < baskets.Length; i++)
        {
            var player = i < players.Count ? players[i] : null;
            baskets[i].Refresh(player, visible && player != null && (RandomEventManager.BasketActive || player.CarryCount > 1));
        }
    }

    /// <summary>One event card, icon only (more room): the event's picture in a square in its colour, and for the
    /// timed events a bar under it running down. The name and what to do are on the menu's event chips.</summary>
    private sealed class CardView
    {
        private const float Size = 72f;
        private readonly Image card, icon, edge, progress;
        private readonly GameObject track;
        // the key that deals with it, beside the card: one keycap per player (P1 blue, P2 orange)
        private readonly Image[] caps = new Image[2];
        private readonly Text[] capText = new Text[2];

        internal CardView(Transform parent, float y)
        {
            var topLeft = new Vector2(0f, 1f);
            card = UIFactory.Round(UIFactory.Panel(parent, "Event card", Surface, topLeft, topLeft, topLeft,
                new Vector2(20f, y), new Vector2(Size, Size)));
            var root = card.transform;
            edge = UIFactory.Panel(root, "Event color", Color.white, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f));
            edge.sprite = PixelArt.Get("ui_select_frame");
            edge.type = Image.Type.Sliced;
            edge.pixelsPerUnitMultiplier = 2.6f;
            edge.fillCenter = false;
            var mid = Vector2.one * 0.5f;
            icon = UIFactory.Panel(root, "Event icon", Color.white, mid, mid, mid, new Vector2(0f, 3f), Vector2.one * 46f);
            icon.preserveAspect = true;
            var tr = UIFactory.Panel(root, "Progress track", new Color32(59, 78, 100, 255), Vector2.zero,
                new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tr.rectTransform.offsetMin = new Vector2(9f, 7f);
            tr.rectTransform.offsetMax = new Vector2(-9f, 11f);
            track = tr.gameObject;
            progress = UIFactory.Stretch(tr.transform, "Progress", Color.white, false);
            for (int i = 0; i < caps.Length; i++)
            {
                var left = new Vector2(0f, 0.5f);
                caps[i] = UIFactory.Round(UIFactory.Panel(root, "Key", new Color32(232, 236, 244, 255), left, left, left,
                    new Vector2(Size + 8f + i * 86f, 0f), new Vector2(80f, 40f)));
                capText[i] = UIFactory.Label(caps[i].transform, "Label", "", 20, new Color32(40, 46, 64, 255), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
                capText[i].fontStyle = FontStyle.Bold;
                var sh = capText[i].GetComponent<Shadow>();
                if (sh != null) sh.enabled = false;
                caps[i].gameObject.SetActive(false);
            }
            card.gameObject.SetActive(false);
        }

        internal void Show(EventInfo.Live? ev)
        {
            card.gameObject.SetActive(ev.HasValue);
            if (!ev.HasValue) return;
            var e = ev.Value;
            icon.sprite = PixelArt.Get(e.Info.Icon);
            edge.color = progress.color = e.Info.Color;
            track.SetActive(e.Timed);
            if (e.Timed) progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(e.Left / e.Total), 1f);
            var players = PlayerController.All;
            for (int i = 0; i < caps.Length; i++)
            {
                var p = i < players.Count ? players[i] : null;
                bool on = e.Key != EventInfo.KeyUse.None && p != null;
                caps[i].gameObject.SetActive(on);
                if (!on) continue;
                capText[i].text = EventInfo.KeyLabel(e.Key, p);
                caps[i].color = players.Count < 2 ? new Color32(232, 236, 244, 255) : i == 0 ? new Color32(190, 225, 255, 255) : new Color32(255, 210, 195, 255);
            }
            float pulse = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f);
            icon.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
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
                if (cloth != null) items[i].sprite = PixelArt.Get(cloth.ArtKey);
                slots[i].color = i == 0 && cloth != null
                    ? new Color32(104, 78, 134, 255)
                    : new Color32(40, 53, 75, 255);
            }
        }
    }
}
