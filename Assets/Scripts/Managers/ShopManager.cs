using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shop (B): spend the money you earn (TA feedback "金錢使用方式").
///   Hire a Runner / Folder (one-off fee + wage every 30 s), upgrade a machine, buy an extra washer,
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
            Name = "Hire a Runner",
            Desc = "Empties finished machines onto tables and brings packed clothes to the Pickup counter.",
            Price = () => B.runnerHire,
            Available = () => !HasStaff(Assistant.Role.Runner),
            State = () => HasStaff(Assistant.Role.Runner) ? "HIRED" : $"wage ${B.wagePer30s}/30s",
            Buy = () => Hire(Assistant.Role.Runner),
        });
        items.Add(new Item
        {
            Name = "Hire a Folder",
            Desc = "Helps at the Pack station (folds, bags ruined clothes) and the Fix Bench (half speed).",
            Price = () => B.folderHire,
            Available = () => !HasStaff(Assistant.Role.Folder),
            State = () => HasStaff(Assistant.Role.Folder) ? "HIRED" : $"wage ${B.wagePer30s}/30s",
            Buy = () => Hire(Assistant.Role.Folder),
        });
        items.Add(new Item
        {
            Name = "Machine upgrade",
            Desc = "Next machine runs 2x faster (same as an upgrade kit).",
            Price = () => B.machineUpgradePrice,
            Available = () => NextUpgradable() != null,
            State = () => NextUpgradable() != null ? NextUpgradable().Title : "all upgraded",
            Buy = () => NextUpgradable().Upgrade(),
        });
        items.Add(new Item
        {
            Name = "Extra washer",
            Desc = "A third washing machine in the workshop.",
            Price = () => B.extraWasherPrice,
            Available = () => !HasExtraWasher,
            State = () => HasExtraWasher ? "BOUGHT" : "",
            Buy = () => { HasExtraWasher = true; game.AddExtraWasher(); },
        });
        items.Add(new Item
        {
            Name = "Coffee corner",
            Desc = $"Waiting customers get coffee: +{Mathf.RoundToInt(B.coffeePatienceBonus * 100)}% patience.",
            Price = () => B.coffeePrice,
            Available = () => !HasCoffee,
            State = () => HasCoffee ? "BOUGHT" : "",
            Buy = BuyCoffee,
        });
        BuildPanel();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private bool HasStaff(Assistant.Role r) => Staff.Exists(a => a != null && a.Kind == r);

    private MachineStation NextUpgradable()
    {
        foreach (var s in game.Stations) if (s is MachineStation m && !m.IsUpgraded) return m;
        return null;
    }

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
            gm.ModifyCash(-wage);
            gm.MoneySpent += wage;
            HUD.Toast($"Paid staff wages: -${wage}", HUD.Info);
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
            string price = avail ? $"<color=#{(afford ? "FFE066" : "FF7A70")}>${it.Price()}</color>" : "<color=#7CF080>✓</color>";
            it.Label.text = $"<b>{it.Name}</b>   {price}   <size=22><color=#AFC0D8>{it.State()}</color></size>\n<size=24>{it.Desc}</size>";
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
        var box = UIFactory.Card(dim.transform, "Box", new Color(0.16f, 0.13f, 0.22f, 0.98f), new Vector2(0, 0), new Vector2(1100, 820));
        UIFactory.Label(box.transform, "Title", "SHOP", 64, new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -20), new Vector2(-80, 80));
        cashText = UIFactory.Label(box.transform, "Cash", "", 34, Color.white, TextAnchor.MiddleRight,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(40, -20), new Vector2(-80, 80));

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            float y = 230 - i * 112;
            var row = UIFactory.Card(box.transform, "Row" + i, new Color(1f, 1f, 1f, 0.06f), new Vector2(-110, y), new Vector2(800, 100));
            it.Label = UIFactory.Label(row.transform, "Text", "", 30, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10, 0), new Vector2(-40, -10));
            var captured = it;
            it.Button = UIFactory.Button(box.transform, "Buy", new Vector2(400, y), new Vector2(180, 80), new Color(0.25f, 0.6f, 0.35f), () => TryBuy(captured));
        }
        UIFactory.Label(box.transform, "Hint", "B / Esc: close      (the game is paused)", 26, new Color(0.7f, 0.75f, 0.85f), TextAnchor.MiddleCenter,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(0, 40));
        panel.SetActive(false);
    }
}
