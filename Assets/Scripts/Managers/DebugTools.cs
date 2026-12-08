using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer tools, only active with command line arguments:
///   -selftest            : run cloth state-machine checks and log [SELFTEST] lines
///   -autoshot &lt;dir&gt;     : take screenshots of the menu / game / result screen and quit
/// Also: F1 order, F2 kid, F3 upgrade kit, F4 end round, F5 jam, F6 spill, F7 VIP, F8 +$500 (editor / development builds).
/// </summary>
public class DebugTools : MonoBehaviour
{
    public static bool HasArg(string name)
    {
        foreach (var a in Environment.GetCommandLineArgs()) if (a == name) return true;
        return false;
    }

    private static string ArgValue(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    private static string ShotDir => ArgValue("-autoshot") ?? Application.persistentDataPath;

    // ---------------- Self test ----------------

    public static void RunSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok)
        {
            if (ok) pass++; else fail++;
            Debug.Log($"[SELFTEST] {(ok ? "PASS" : "FAIL")} {name}");
        }

        ClothBase Make<T>() where T : ClothBase => new GameObject("Test").AddComponent<T>();

        var t = Make<TShirt>();
        t.Wash(WashMethod.MachineWash, null);
        t.Dry(DryMethod.MachineDry, null);
        t.TryProcess(ProcessStep.Fold);
        Check("T-shirt correct flow finishes", t.IsFinished && t.Stars == 3);

        var t2 = Make<TShirt>();
        t2.SetStained(true);
        t2.Wash(WashMethod.MachineWash, null);
        Check("Stained T-shirt washed: -1 star + set-in stain (not ruined)", !t2.IsBroken && t2.Stars == 2 && t2.CurrentDefect == Defect.SetStain && t2.StepIndex == 0);
        Check("Damaged cloth refuses the next step", !t2.TryProcess(ProcessStep.MachineWash) && t2.Stars == 2);
        Check("Repair clears the set-in stain", t2.Repair() && !t2.NeedsRepair && !t2.IsStained);
        t2.Wash(WashMethod.MachineWash, null);
        Check("After repair the cloth continues", t2.State == ClothState.Washed && t2.StepIndex == 1);

        var t3 = Make<TShirt>();
        t3.SetStained(true);
        Check("Stain removal works", t3.TryProcess(ProcessStep.StainRemoval) && !t3.IsStained);
        t3.Wash(WashMethod.MachineWash, null);
        Check("After stain removal, wash OK", !t3.IsBroken && t3.State == ClothState.Washed);

        var s = Make<Sweater>();
        s.Wash(WashMethod.HandWash, null);
        s.Dry(DryMethod.MachineDry, null);
        Check("Sweater in dryer shrinks (-1 star, defect)", !s.IsBroken && s.CurrentDefect == Defect.Shrunk && s.Stars == 2 && s.StepIndex == 1);
        s.Repair();
        s.Dry(DryMethod.AirDry, null);
        s.TryProcess(ProcessStep.Fold);
        Check("Repaired sweater can still be finished", s.IsFinished && s.Stars == 2);

        var sh = Make<Shirt>();
        sh.Wash(WashMethod.MachineWash, null);
        sh.Dry(DryMethod.AirDry, null);
        sh.TryProcess(ProcessStep.Iron);
        sh.TryProcess(ProcessStep.Fold);
        Check("Shirt correct flow finishes", sh.IsFinished);

        var su = Make<Suit>();
        su.Wash(WashMethod.MachineWash, null);
        Check("Suit in washer: defect", su.NeedsRepair && su.Stars == 2);
        su.Repair();
        su.Wash(WashMethod.MachineWash, null);
        su.Repair();
        su.Wash(WashMethod.MachineWash, null);
        Check("Third mistake ruins the suit", su.IsBroken && su.Stars == 0);

        var su2 = Make<Suit>();
        su2.Wash(WashMethod.DryClean, null);
        su2.TryProcess(ProcessStep.Iron);
        su2.MakeDirty();
        Check("Dirty suit restarts procedure", su2.IsStained && su2.StepIndex == 0 && !su2.IsBroken);

        var clean = Make<Sweater>();
        Check("Stain removal on clean cloth does nothing", !clean.TryProcess(ProcessStep.StainRemoval) && !clean.IsBroken && clean.Stars == 3);

        // ---- data + pacing model ----
        Check("ClothData procedure loaded", GameData.Cloth(ClothType.Shirt).procedure.Count == 4);
        var eT = PacingModel.For(ClothType.TShirt, false);
        var eTs = PacingModel.For(ClothType.TShirt, true);
        var eSuit = PacingModel.For(ClothType.Suit, false);
        Check($"Pacing: T-shirt busy {eT.Busy:0.0}s lead {eT.Lead:0.0}s", eT.Busy > 5f && eT.Lead > eT.Busy + 15f && eT.Lead < 90f);
        Check("Pacing: stain adds time", eTs.Busy > eT.Busy + GameData.Balance.stainRemoveTime);
        Check("Pacing: patience > lead time", PacingModel.Patience(eSuit, false, 0f) > eSuit.Lead * 1.5f);
        Check("Pacing: VIP is less patient", PacingModel.Patience(eSuit, true, 0f) < PacingModel.Patience(eSuit, false, 0f));
        Check("Pacing: rush phase is busier", PacingModel.TargetLoad(200f) > PacingModel.TargetLoad(10f));

        foreach (var c in FindObjectsOfType<ClothBase>()) Destroy(c.gameObject);
        Debug.Log($"[SELFTEST] DONE pass={pass} fail={fail}");
    }

    // ---------------- Screenshots ----------------

    public void StartMenuShots()
    {
        Application.runInBackground = true;
        StartCoroutine(MenuShots());
    }

    private IEnumerator MenuShots()
    {
        yield return new WaitForSeconds(1.5f);
        Shot("01_menu.png");
        yield return new WaitForSeconds(0.3f);
        var tut = TutorialPanel.Open(false);
        yield return new WaitForSeconds(0.3f);
        for (int i = 1; i <= tut.PageCount; i++)
        {
            Shot($"01_tutorial_p{i}.png");
            yield return new WaitForSeconds(0.25f);
            if (i < tut.PageCount) tut.NextPage();
            yield return new WaitForSeconds(0.25f);
        }
        tut.Close();
        yield return new WaitForSeconds(0.3f);
        SceneManager.LoadScene("MainGame");
    }

    public void StartGameShots(GameBootstrap game)
    {
        Application.runInBackground = true;
        StartCoroutine(GameShots(game));
    }

    private IEnumerator GameShots(GameBootstrap g)
    {
        yield return new WaitForSeconds(0.5f);
        var om = OrderManager.Instance;
        var ev = RandomEventManager.Instance;
        om.AutoSpawn = false;
        ev.AutoEvents = false;
        var p = PlayerController.Instance;

        // ---- front desk: customers walking in ----
        om.SpawnOrder(ClothType.TShirt, true);
        yield return new WaitForSeconds(1.2f);
        yield return ShotNow("02a_carry.png"); // customer walking in, cloth held in both hands
        om.SpawnOrder(ClothType.Shirt, false, null, true);
        yield return new WaitForSeconds(1.2f);
        om.SpawnOrder(ClothType.Suit, false);
        yield return new WaitForSeconds(2.2f);
        HUD.Banner("LUNCH RUSH!", HUD.Warn);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("02_front_desk.png");

        // ---- workshop ----
        RoomManager.Instance.Transit(p);
        yield return new WaitForSeconds(0.8f);
        om.SpawnOrder(ClothType.Shirt, false, g.FoldTable);
        om.SpawnOrder(ClothType.Shirt, false, g.WasherA);
        om.SpawnOrder(ClothType.Sweater, false, g.HandWash);
        var dmg = om.SpawnOrder(ClothType.TShirt, false, g.RepairBench);
        dmg.Cloth.AddDefect(Defect.Shrunk, "test");
        ev.SpawnKit();
        ev.SpawnSpill();
        ev.JamMachine();
        GameManager.Instance.Cash += 400;
        ShopManager.Instance.Buy(0); // runner
        yield return new WaitForSeconds(2.5f);
        yield return ShotNow("03_workshop.png");

        HUD.Instance.ToggleOrdersPanel();
        yield return new WaitForSeconds(0.4f);
        yield return ShotNow("04_order_panel.png");
        HUD.Instance.ToggleOrdersPanel();

        ShopManager.Instance.Toggle();
        yield return new WaitForSecondsRealtime(0.4f);
        yield return ShotNow("05_shop.png");
        ShopManager.Instance.Toggle();

        RoomManager.Instance.Transit(p);
        yield return new WaitForSeconds(0.8f);
        // behind the counter, facing it: the cloth Space would take is marked
        p.Teleport(g.Counter.transform.position + new Vector3(0.7f, 1.05f, 0f));
        p.Face(Vector2.down);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("05a_counter_pick.png");
        // the player picks the marked cloth up (both hands)
        p.Face(Vector2.down);
        var picked = g.Counter.NpcTake(new List<ClothBase>(g.Counter.ClothesHere())[0]);
        if (picked != null) p.Hold(picked);
        p.Face(Vector2.right);
        yield return new WaitForSeconds(0.2f);
        yield return ShotNow("05b_player_holding.png");
        foreach (var (d, n) in new[] { (Vector2.down, "down"), (Vector2.left, "left"), (Vector2.up, "up") })
        {
            p.Face(d);
            yield return new WaitForSeconds(0.2f);
            yield return ShotNow("05b_hold_" + n + ".png");
        }
        p.Face(Vector2.right);
        if (p.IsHolding) g.Counter.ForcePlace(p.Release());
        // a finished suit is delivered: it waits on the counter until its customer comes for it
        var done = om.SpawnOrder(ClothType.Suit, false, g.Counter);
        done.Cloth.TryProcess(ProcessStep.DryClean); done.Cloth.TryProcess(ProcessStep.Iron); done.Cloth.TryProcess(ProcessStep.Fold);
        g.Counter.NpcTake(done.Cloth);
        om.Deliver(done.Cloth, g.Counter.transform.position);
        yield return new WaitForSeconds(0.6f);
        yield return ShotNow("05c_waiting_pickup.png");
        ev.SpawnKid();
        yield return new WaitForSeconds(3f);
        yield return ShotNow("06_front_later.png");

        GameManager.Instance.GameTime = 0.1f;
        yield return new WaitForSeconds(1.5f);
        yield return ShotNow("07_result.png");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    /// <summary>CaptureScreenshot grabs the end of the frame, so wait for it before changing the scene.</summary>
    private static IEnumerator ShotNow(string file)
    {
        Shot(file);
        yield return new WaitForEndOfFrame();
        yield return null;
    }

    private static void Shot(string file)
    {
        Directory.CreateDirectory(ShotDir);
        var path = Path.Combine(ShotDir, file);
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log("[AUTOSHOT] " + path);
    }

    // ---------------- Scripted play-through (-playtest) ----------------

    public void StartPlaytest(GameBootstrap game)
    {
        Application.runInBackground = true;
        StartCoroutine(Playtest(game));
    }

    private IEnumerator Playtest(GameBootstrap g)
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok)
        {
            if (ok) pass++; else fail++;
            Debug.Log($"[PLAYTEST] {(ok ? "PASS" : "FAIL")} {name}");
        }

        yield return null;
        Time.timeScale = 5f;
        var gm = GameManager.Instance;
        var om = OrderManager.Instance;
        var p = PlayerController.Instance;
        om.AutoSpawn = false;
        RandomEventManager.Instance.AutoEvents = false;

        IEnumerator WaitUntilDone(Func<bool> cond, float timeout = 30f)
        {
            float t = 0f;
            while (!cond() && t < timeout) { t += Time.deltaTime; yield return null; }
        }

        // ---- Order 1: T-shirt (clean) : counter -> washer -> dryer -> fold -> deliver ----
        var o1 = om.SpawnOrder(ClothType.TShirt, false, g.Counter);
        var c1 = o1.Cloth;
        Check("Order patience comes from the pacing model", Mathf.Abs(o1.TotalTime - PacingModel.Patience(o1.Estimate, false, 0f)) < 0.01f);
        g.Counter.Interact(p);
        Check("Pick up T-shirt from counter", p.Held == (IHoldable)c1);
        g.WasherA.Interact(p);
        yield return WaitUntilDone(() => c1.State == ClothState.Washed);
        Check("Washer washes T-shirt", c1.State == ClothState.Washed);
        g.WasherA.Interact(p);
        g.Dryer.Interact(p);
        yield return WaitUntilDone(() => c1.State == ClothState.Dried);
        g.Dryer.Interact(p);
        Check("Dryer dries T-shirt", c1.State == ClothState.Dried && p.Held == (IHoldable)c1);
        g.FoldTable.Interact(p);
        g.FoldTable.WorkPress(p);
        g.FoldTable.WorkHold(p, 1f);
        Check("Fold finishes T-shirt", c1.IsFinished);
        g.FoldTable.Interact(p);
        int cashBefore = gm.Cash;
        g.Counter.Interact(p);
        Check("Deliver T-shirt pays $60 (3 stars, on time)", gm.ClothesDelivered == 1 && gm.Cash == cashBefore + 60 && !p.IsHolding && o1.Closed);

        // ---- Order 2: stained shirt : stain -> washer -> rack -> iron -> fold ----
        var o2 = om.SpawnOrder(ClothType.Shirt, true, g.Counter);
        var c2 = o2.Cloth;
        g.Counter.Interact(p);
        g.StainStation.Interact(p);
        g.StainStation.WorkPress(p);
        g.StainStation.WorkHold(p, 3f);
        Check("Stain removed", !c2.IsStained && !c2.IsBroken);
        g.StainStation.Interact(p);
        g.WasherB.Interact(p);
        yield return WaitUntilDone(() => c2.State == ClothState.Washed);
        g.WasherB.Interact(p);
        g.Rack.Interact(p);
        yield return WaitUntilDone(() => c2.State == ClothState.Dried);
        g.Rack.Interact(p);
        Check("Rack air-dries shirt", c2.State == ClothState.Dried && p.Held == (IHoldable)c2);
        g.IronBoard.Interact(p);
        g.IronBoard.WorkPress(p);
        g.IronBoard.WorkHold(p, 0.5f);
        g.IronBoard.WorkRelease(p);
        Check("Iron released too early does nothing", c2.StepIndex == 2 && !c2.NeedsRepair);
        g.IronBoard.WorkPress(p);
        g.IronBoard.WorkHold(p, 1.6f);
        g.IronBoard.WorkRelease(p);
        Check("Iron released in green zone works", c2.StepIndex == 3 && !c2.NeedsRepair);
        g.IronBoard.Interact(p);
        g.FoldTable.Interact(p);
        g.FoldTable.WorkHold(p, 1f);
        g.FoldTable.Interact(p);
        g.Counter.Interact(p);
        Check("Deliver shirt", gm.ClothesDelivered == 2);

        // ---- Order 3: sweater into the dryer -> defect -> repair bench -> continue ----
        var o3 = om.SpawnOrder(ClothType.Sweater, false, g.Counter);
        var c3 = o3.Cloth;
        g.Counter.Interact(p);
        g.Dryer.Interact(p);
        yield return WaitUntilDone(() => c3.NeedsRepair || c3.IsBroken);
        Check("Sweater in dryer: shrunk, -1 star, NOT thrown away", c3.NeedsRepair && !c3.IsBroken && c3.Stars == 2 && om.ActiveOrders.Contains(o3));
        g.Dryer.Interact(p);
        g.HandWash.Interact(p);
        Check("Damaged cloth is refused by other stations", p.Held == (IHoldable)c3);
        g.RepairBench.Interact(p);
        g.RepairBench.WorkPress(p);
        g.RepairBench.WorkHold(p, GameData.Balance.repairTime + 0.2f);
        Check("Repair Bench fixes the defect", !c3.NeedsRepair && gm.Repairs == 1);
        g.RepairBench.Interact(p);
        g.HandWash.Interact(p);
        for (int i = 0; i < 10; i++) g.HandWash.WorkPress(p);
        Check("Repaired sweater continues (hand wash)", c3.State == ClothState.Washed && c3.Stars == 2);
        g.HandWash.Interact(p);

        // ---- Swap: hands <-> table ----
        var o4 = om.SpawnOrder(ClothType.TShirt, false, g.Tables[1]);
        g.Tables[1].Interact(p);
        Check("Swap held cloth with the one on a full table", p.Held == (IHoldable)o4.Cloth && c3.CurrentStation == g.Tables[1]);
        g.Tables[0].Interact(p); // park the T-shirt

        // ---- Overdue: leave a T-shirt in the washer -> defect, not ruined ----
        var o5 = om.SpawnOrder(ClothType.TShirt, false, g.WasherA);
        var c5 = o5.Cloth;
        yield return WaitUntilDone(() => c5.NeedsRepair || c5.IsBroken, 60f);
        Check("Cloth left in washer gets moldy (defect)", c5.CurrentDefect == Defect.Moldy && !c5.IsBroken);
        g.WasherA.Interact(p);
        g.RepairBench.Interact(p);

        // ---- Three mistakes ruin a cloth -> trash ----
        var o6 = om.SpawnOrder(ClothType.Suit, false, g.Tables[2]);
        var c6 = o6.Cloth;
        int ruinedBefore = gm.ClothesRuined;
        c6.AddDefect(Defect.Faded, "t"); c6.Repair(); c6.AddDefect(Defect.Faded, "t"); c6.Repair(); c6.AddDefect(Defect.Faded, "t");
        Check("Third star lost: ruined, order closed", c6.IsBroken && gm.ClothesRuined == ruinedBefore + 1 && !om.ActiveOrders.Contains(o6));
        g.Tables[2].Interact(p);
        g.Trash.Interact(p);
        yield return null;
        Check("Trash removes ruined suit", c6 == null && !p.IsHolding);

        // ---- Kid stains a cloth on the counter ----
        var o7 = om.SpawnOrder(ClothType.Suit, false, g.Counter);
        RandomEventManager.Instance.SpawnKid();
        yield return WaitUntilDone(() => o7.Cloth.IsStained, 40f);
        Check("Kid stains the suit on the counter", o7.Cloth.IsStained && o7.Cloth.StepIndex == 0);

        // ---- Upgrade kit ----
        var kit = RandomEventManager.Instance.SpawnKit();
        RandomEventManager.Instance.PickUpKit(kit);
        p.Hold(kit);
        g.WasherB.Interact(p);
        Check("Upgrade kit makes washer 2x", g.WasherB.IsUpgraded && !p.IsHolding);

        // ---- Late delivery pays half ----
        var o8 = om.SpawnOrder(ClothType.TShirt, false, g.FrontTable);
        o8.Cloth.TryProcess(ProcessStep.MachineWash); o8.Cloth.TryProcess(ProcessStep.MachineDry); o8.Cloth.TryProcess(ProcessStep.Fold);
        o8.TimeLeft = 0.01f;
        yield return null; yield return null;
        Check("Patience out: customer is late (not gone)", o8.Late && om.ActiveOrders.Contains(o8));
        g.FrontTable.Interact(p);
        cashBefore = gm.Cash;
        g.Counter.Interact(p);
        Check("Late delivery pays 50%", gm.Cash == cashBefore + 30 && gm.LateDeliveries == 1);

        // ---- Late runs out -> customer leaves ----
        var o9 = om.SpawnOrder(ClothType.TShirt, false, g.Rack);
        o9.Late = true;
        o9.TimeLeft = 0.01f;
        yield return null; yield return null;
        Check("Customer leaves after the grace time", gm.OrdersExpired >= 1 && o9.Cloth.IsBroken && o9.Expired);

        // ---- Machine jam ----
        var jammed = RandomEventManager.Instance.JamMachine();
        Check("Machine jam event", jammed != null && jammed.IsJammed);
        if (jammed != null) jammed.WorkHold(p, 3f);
        Check("Hold E fixes the jam", jammed != null && !jammed.IsJammed);

        // ---- Soap spill ----
        var spill = RandomEventManager.Instance.SpawnSpill();
        Check("Spill slows the player", PuddleStation.SpeedAt(spill.transform.position) < 1f);
        spill.WorkHold(p, 2f);
        yield return null;
        Check("Mopping removes the spill", PuddleStation.Count == 0);

        // ---- VIP ----
        var vip = om.SpawnOrder(null, null, null, true);
        Check("VIP order pays double", vip != null && vip.Vip && OrderManager.Payout(vip, vip.Cloth, out _) == vip.Cloth.Profit * 2);

        // ---- Shop ----
        gm.Cash += 2000;
        var shop = ShopManager.Instance;
        Check("Shop: hire runner", shop.Buy(0) && shop.Staff.Count == 1);
        Check("Shop: extra washer", shop.Buy(3) && g.WasherC != null);
        Check("Shop: coffee corner adds patience", shop.Buy(4) && om.PatienceBonus > 0f);
        Check("Shop: can't buy the same washer twice", !shop.Buy(3));

        // ---- Runner unloads a finished machine and delivers packed clothes ----
        var o10 = om.SpawnOrder(ClothType.TShirt, false, g.Dryer);
        o10.Cloth.TryProcess(ProcessStep.MachineWash);
        yield return WaitUntilDone(() => o10.Cloth != null && o10.Cloth.CurrentStation is TableStation, 40f);
        Check("Runner moves finished cloth from the dryer to a table", o10.Cloth != null && o10.Cloth.CurrentStation is TableStation);
        int delivered = gm.ClothesDelivered;
        var o11 = om.SpawnOrder(ClothType.Suit, false, g.FoldTable);
        o11.Cloth.TryProcess(ProcessStep.DryClean); o11.Cloth.TryProcess(ProcessStep.Iron); o11.Cloth.TryProcess(ProcessStep.Fold);
        yield return WaitUntilDone(() => o11.Closed, 60f);
        Check("Runner delivers a packed suit at the front counter", o11.Closed && gm.ClothesDelivered == delivered + 1);

        // ---- Rooms ----
        var rm = RoomManager.Instance;
        rm.ShowRoom(RoomManager.RoomOf(p.transform.position)); // tests above teleport the player directly
        var startRoom = rm.Current;
        rm.Transit(p);
        yield return WaitUntilDone(() => !rm.InTransit, 5f);
        Check("Door changes room", rm.Current != startRoom && RoomManager.RoomOf(p.transform.position) == rm.Current);
        rm.Transit(p);
        yield return WaitUntilDone(() => !rm.InTransit, 5f);
        Check("Door back", rm.Current == startRoom);

        // ---- Director spawns by itself when idle ----
        foreach (var o in new List<Order>(om.ActiveOrders)) { o.Closed = true; om.ActiveOrders.Remove(o); }
        om.AutoSpawn = true;
        yield return WaitUntilDone(() => om.ActiveOrders.Count > 0, 20f);
        Check("Director sends a customer when the shop is idle", om.ActiveOrders.Count > 0);

        Time.timeScale = 1f;
        Debug.Log($"[PLAYTEST] DONE pass={pass} fail={fail} cash={gm.Cash} score={gm.Score}");
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }

    // ---------------- Cheat keys ----------------

    private void Update()
    {
        if (!Debug.isDebugBuild) return;
        if (OrderManager.Instance == null) return;
        if (Input.GetKeyDown(KeyCode.F1)) OrderManager.Instance.SpawnOrder();
        if (Input.GetKeyDown(KeyCode.F2)) RandomEventManager.Instance.SpawnKid();
        if (Input.GetKeyDown(KeyCode.F3)) RandomEventManager.Instance.SpawnKit();
        if (Input.GetKeyDown(KeyCode.F5)) RandomEventManager.Instance.JamMachine();
        if (Input.GetKeyDown(KeyCode.F6)) RandomEventManager.Instance.SpawnSpill();
        if (Input.GetKeyDown(KeyCode.F7)) RandomEventManager.Instance.SpawnVip();
        if (Input.GetKeyDown(KeyCode.F8)) GameManager.Instance.Cash += 500;
        if (Input.GetKeyDown(KeyCode.F4)) GameManager.Instance.GameTime = 0.1f;
    }
}
