using UnityEngine;
using UnityEngine.UI;
using EventKind = RandomEventManager.EventKind;

/// <summary>Short event instructions and each player's basket, within the existing HUD canvas.</summary>
internal sealed class LaundryEventHUD
{
    private static readonly Color Surface = new Color32(20, 31, 48, 247);
    private static readonly Color Muted = new Color32(190, 208, 225, 255);
    private static readonly Color Mint = new Color32(120, 243, 202, 255);
    private static readonly Color Lilac = new Color32(219, 184, 255, 255);
    private static readonly Color Cyan = new Color32(141, 224, 255, 255);
    private static readonly Color Gold = new Color32(255, 209, 138, 255);

    private readonly Image blackoutShade;
    private readonly Image card;
    private readonly Image icon;
    private readonly Image accent;
    private readonly Image progress;
    private readonly Text title;
    private readonly Text instruction;
    private readonly Text clock;
    private readonly BasketView[] baskets;

    internal LaundryEventHUD(Transform parent)
    {
        // Dim the scene beneath the HUD, including sprites with unlit materials.
        blackoutShade = UIFactory.Stretch(parent, "Blackout lighting", new Color(0.025f, 0.045f, 0.10f, 0.60f), false);
        blackoutShade.transform.SetAsFirstSibling();
        blackoutShade.enabled = false;

        var topLeft = new Vector2(0f, 1f);
        card = UIFactory.Round(UIFactory.Panel(parent, "Laundry Event", Surface, topLeft, topLeft, topLeft,
            new Vector2(20f, -111f), new Vector2(458f, 100f)));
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

        var timerBadge = UIFactory.Round(UIFactory.Panel(root, "Timer badge", new Color32(39, 58, 76, 255),
            Vector2.one, Vector2.one, Vector2.one, new Vector2(-15f, -16f), new Vector2(63f, 33f)));
        clock = Label(timerBadge.transform, "Seconds left", 21, Color.white, Vector2.zero, new Vector2(63f, 33f));
        clock.alignment = TextAnchor.MiddleCenter;
        clock.fontStyle = FontStyle.Bold;

        accent = UIFactory.Panel(root, "Event color", Color.white, Vector2.zero, Vector2.zero,
            new Vector2(0f, 0.5f), new Vector2(17f, 12f), new Vector2(53f, 3f));
        var track = UIFactory.Panel(root, "Progress track", new Color32(59, 78, 100, 255), Vector2.zero,
            new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        track.rectTransform.offsetMin = new Vector2(84f, 10f);
        track.rectTransform.offsetMax = new Vector2(-17f, 13f);
        progress = UIFactory.Stretch(track.transform, "Progress", Color.white, false);
        card.gameObject.SetActive(false);

        baskets = new BasketView[GameData.Players > 1 ? 2 : 1];
        for (int i = 0; i < baskets.Length; i++) baskets[i] = new BasketView(parent, i);
    }

    internal void Refresh(bool visible)
    {
        var events = RandomEventManager.Instance;
        var effect = events != null ? events.ActiveEffect : null;
        blackoutShade.enabled = effect == EventKind.Blackout;
        bool showing = visible && effect.HasValue;
        card.gameObject.SetActive(showing);
        if (showing)
        {
            Color color;
            string iconKey;
            switch (effect.Value)
            {
                case EventKind.Nano:
                    title.text = "Nano Detergent";
                    instruction.text = "Protects garment quality.";
                    color = Mint;
                    iconKey = "event_nano";
                    break;
                case EventKind.Basket:
                    title.text = "Double-Deck Basket";
                    instruction.text = "Carry 3 pieces. Each extra slows you.";
                    color = Lilac;
                    iconKey = "event_basket";
                    break;
                case EventKind.Blackout:
                    title.text = "Blackout";
                    instruction.text = "The shop lights are out.";
                    color = Gold;
                    iconKey = "event_blackout";
                    break;
                default:
                    title.text = "Foam Apocalypse";
                    instruction.text = events.Foam != null && events.Foam.IsWarning
                        ? "Washer bubbling. Give it space."
                        : "Foam slows movement. Go around it.";
                    color = Cyan;
                    iconKey = "event_foam";
                    break;
            }
            icon.sprite = PixelArt.Get(iconKey);
            title.color = clock.color = accent.color = progress.color = color;
            clock.text = $"{Mathf.CeilToInt(events.EffectRemaining)}s";
            progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(events.EffectRemaining / events.EffectDuration), 1f);
        }

        var players = PlayerController.All;
        for (int i = 0; i < baskets.Length; i++)
        {
            var player = i < players.Count ? players[i] : null;
            baskets[i].Refresh(player, visible && player != null && (RandomEventManager.BasketActive || player.CarryCount > 1));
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
