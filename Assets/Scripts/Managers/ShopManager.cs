using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shop (B): spend the money you earn (TA feedback "金錢使用方式").
///   Hire a Runner / Folder (one-off fee + wage every 30 s), buy an extra washer,
///   open a coffee corner (customers wait longer).
/// The game is paused while the shop is open.
/// </summary>
public class ShopManager : MonoBehaviour
{
    public static ShopManager Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panel != null && Instance.panel.activeSelf;

    private class Item
    {
        public string Name;
        public string Desc;
        public string Icon, Badge;  // the picture, and a small one in its corner (what the worker does)
        public Text PriceText, Note;
        public Image Card;
        public Func<int> Price;
        public Func<bool> Available;
        public Func<string> State;
        public Action Buy;
        public Button Button;
        public Text Label;
    }

    private GameBootstrap game;
    private GameObject panel;
    private Text cashText;
    private readonly List<Item> items = new List<Item>();
    public readonly List<Assistant> Staff = new List<Assistant>();
    private float wageTimer;
    public bool HasCoffee { get; private set; }
    public bool HasExtraWasher { get; private set; }

    private static BalanceConfig B => GameData.Balance;

    public void Init(GameBootstrap g)
    {
        Instance = this;
        game = g;
        items.Add(new Item
        {
            Name = "Runner",
            Desc = "Unloads machines,\ndelivers bags",
            Icon = "assistant", Badge = "counter_pickup",
            Price = () => B.runnerHire,
            Available = () => !HasStaff(Assistant.Role.Runner),
            State = () => $"-${B.wagePer30s} / 30s",
            Buy = () => Hire(Assistant.Role.Runner),
        });
        items.Add(new Item
        {
            Name = "Folder",
            Desc = "Folds and\nfixes stains",
            Icon = "assistant", Badge = "table",
            Price = () => B.folderHire,
            Available = () => !HasStaff(Assistant.Role.Folder),
            State = () => $"-${B.wagePer30s} / 30s",
            Buy = () => Hire(Assistant.Role.Folder),
        });
        items.Add(new Item
        {
            Name = "Extra Washer",
            Desc = "A third washer",
            Icon = "washer",
            Price = () => B.extraWasherPrice,
            Available = () => !HasExtraWasher,
            State = () => "",
            Buy = () => { HasExtraWasher = true; game.AddExtraWasher(); },
        });
        items.Add(new Item
        {
            Name = "Coffee",
            Desc = $"Customers wait\n+{Mathf.RoundToInt(B.coffeePatienceBonus * 100)}% longer",
            Icon = "coffee",
            Price = () => B.coffeePrice,
            Available = () => !HasCoffee,
            State = () => "",
            Buy = BuyCoffee,
        });
        BuildPanel();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private bool HasStaff(Assistant.Role r) => Staff.Exists(a => a != null && a.Kind == r);

    private void Hire(Assistant.Role role)
    {
        var at = role == Assistant.Role.Runner ? new Vector2(-6.5f, -2.6f) : (Vector2)game.FoldTable.transform.position + new Vector2(-1.2f, 0.9f);
        Staff.Add(Assistant.Hire(role, game, at));
    }

    private void BuyCoffee()
    {
        HasCoffee = true;
        game.AddCoffeeCorner();
        var om = OrderManager.Instance;
        if (om == null) return;
        om.PatienceBonus = B.coffeePatienceBonus;
        foreach (var o in om.ActiveOrders)
        {
            if (o.Late) continue;
            float add = o.TotalTime * B.coffeePatienceBonus;
            o.TotalTime += add;
            o.TimeLeft += add;
        }
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        if (Input.GetKeyDown(KeyCode.B) && gm.IsRunning && !TutorialPanel.IsOpen && (!PauseBlocked() || IsOpen)) Toggle();
        if (IsOpen && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace))) Toggle();
        if (IsOpen) Refresh();

        // wages
        if (!gm.IsRunning) return;
        int staff = Staff.FindAll(a => a != null).Count;
        if (staff == 0) return;
        wageTimer += Time.deltaTime;
        if (wageTimer >= 30f)
        {
            wageTimer -= 30f;
            int wage = staff * B.wagePer30s;
            gm.PayWage(wage);
            HUD.Toast($"Paid staff wages: -${wage}", HUD.Info);
            // a "-$15" over each worker
            foreach (var a in Staff)
                if (a != null) FloatingText.Spawn(a.transform.position + Vector3.up * 1.1f, $"-${B.wagePer30s}", HUD.Bad, 1.3f);
        }
    }

    private static bool PauseBlocked() => Time.timeScale == 0f; // pause menu / result open

    /// <summary>Frame the shop was closed with Esc (so the pause menu does not open in the same frame).</summary>
    public static int ClosedFrame = -1;

    public void Toggle()
    {
        bool open = !panel.activeSelf;
        if (!open) ClosedFrame = Time.frameCount;
        panel.SetActive(open);
        Time.timeScale = open ? 0f : 1f;
        if (open) Refresh();
        AudioManager.Play(AudioManager.Sfx.Click, 0.7f);
    }

    private void Refresh()
    {
        var gm = GameManager.Instance;
        cashText.text = $"Cash: <color=#FFE066>${gm.Cash}</color>";
        foreach (var it in items)
        {
            bool avail = it.Available();
            bool afford = gm.Cash >= it.Price();
            it.Button.interactable = avail && afford;
            it.PriceText.text = avail ? $"<color=#{(afford ? "FFE066" : "FF7A70")}>${it.Price()}</color>" : "<color=#7CF080>✓</color>";
            it.Label.text = avail ? "Buy" : "Owned";
            it.Note.text = avail ? it.State() : "";
            // owned, or too dear right now: the card goes dim
            it.Card.color = !avail ? new Color32(36, 62, 52, 255) : afford ? new Color32(52, 44, 72, 255) : new Color32(40, 36, 52, 255);
        }
    }

    private void TryBuy(Item it)
    {
        var gm = GameManager.Instance;
        if (!it.Available()) return;
        if (!gm.UseCash(it.Price()))
        {
            HUD.Toast("Not enough money.", HUD.Warn);
            return;
        }
        it.Buy();
        AudioManager.Play(AudioManager.Sfx.Kit, 0.8f, 1f);
        HUD.Toast($"Bought: {it.Name}", HUD.Good);
        Refresh();
    }

    /// <summary>Used by the playtest.</summary>
    public bool Buy(int index)
    {
        if (index < 0 || index >= items.Count) return false;
        int before = GameManager.Instance.Cash;
        TryBuy(items[index]);
        return GameManager.Instance.Cash != before;
    }

    private void BuildPanel()
    {
        var canvas = UIFactory.CreateCanvas("Shop Canvas", 40);
        var dim = UIFactory.Stretch(canvas.transform, "ShopPanel", new Color(0f, 0f, 0f, 0.6f), true);
        panel = dim.gameObject;
        var mid = new Vector2(0.5f, 0.5f);
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), Vector2.zero, new Vector2(1320, 700));
        UIFactory.Label(box.transform, "Title", "SHOP", 64, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -20), new Vector2(-80, 80));
        cashText = UIFactory.Label(box.transform, "Cash", "", 40, Color.white, TextAnchor.MiddleRight,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -20), new Vector2(-80, 80));

        // one card per item: picture, name, price, one short line, buy
        const float w = 290f, gap = 26f;
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            float x = (i - (items.Count - 1) * 0.5f) * (w + gap);
            it.Card = UIFactory.Card(box.transform, it.Name, new Color32(52, 44, 72, 255), new Vector2(x, -30), new Vector2(w, 540));
            var t = it.Card.transform;
            var well = UIFactory.Round(UIFactory.Panel(t, "Well", new Color(0f, 0f, 0f, 0.22f), mid, mid, mid, new Vector2(0, 150), new Vector2(200, 180)));
            var pic = UIFactory.Panel(well.transform, "Icon", Color.white, mid, mid, mid, Vector2.zero, new Vector2(150, 150));
            pic.sprite = PixelArt.Icon(it.Icon);
            pic.preserveAspect = true;
            pic.raycastTarget = false;
            if (!string.IsNullOrEmpty(it.Badge))
            {
                var badge = UIFactory.Round(UIFactory.Panel(well.transform, "Badge", new Color32(30, 26, 44, 255), mid, mid, mid, new Vector2(70, -62), new Vector2(76, 60)));
                var bi = UIFactory.Panel(badge.transform, "Icon", Color.white, mid, mid, mid, Vector2.zero, new Vector2(64, 48));
                bi.sprite = PixelArt.Icon(it.Badge);
                bi.preserveAspect = true;
                bi.raycastTarget = false;
            }
            UIFactory.Label(t, "Name", it.Name, 34, Color.white, TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, 30), new Vector2(w - 20, 46)).fontStyle = FontStyle.Bold;
            it.PriceText = UIFactory.Label(t, "Price", "", 40, Color.white, TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, -22), new Vector2(w - 20, 50));
            UIFactory.Label(t, "Desc", it.Desc, 22, new Color(0.78f, 0.8f, 0.9f), TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, -82), new Vector2(w - 20, 60));
            it.Note = UIFactory.Label(t, "Wage", "", 20, new Color(1f, 0.6f, 0.55f), TextAnchor.MiddleCenter, mid, mid, mid, new Vector2(0, -128), new Vector2(w - 20, 30));
            var captured = it;
            it.Button = UIFactory.Button(t, "Buy", new Vector2(0, -205), new Vector2(200, 70), new Color(0.25f, 0.6f, 0.35f), () => TryBuy(captured));
            it.Label = it.Button.GetComponentInChildren<Text>();
        }
        panel.SetActive(false);
    }
}
