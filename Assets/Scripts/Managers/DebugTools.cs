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

        // ---- walking up through the doorway: the camera slides from the front desk to the workshop ----
        p.Teleport(RoomManager.FrontArrive + Vector2.down * 0.5f);
        RoomManager.Instance.ShowRoom(Room.Front);
        PlayerController.ScriptedMove = Vector2.up;
        for (float t = 0f; t < 3f && !RoomManager.Instance.InTransit; t += Time.deltaTime) yield return null;
        yield return new WaitForSecondsRealtime(RoomManager.SlideTime * 0.4f);
        yield return ShotNow("01s_slide_mid.png");
        yield return new WaitForSecondsRealtime(RoomManager.SlideTime);
        PlayerController.ScriptedMove = null;
        yield return ShotNow("01s_slide_end.png");
        p.Teleport(RoomManager.FrontArrive + new Vector2(2f, -1f));
        RoomManager.Instance.ShowRoom(Room.Front);
        yield return ShotNow("01s_front.png");
        // the swing door: pushed open going up, swinging out towards you coming down
        p.Teleport(RoomManager.FrontArrive + Vector2.down * 0.6f);
        PlayerController.ScriptedMove = Vector2.up;
        for (float t = 0f; t < 2f && g.SwingDoor.Angle < 0.6f; t += Time.deltaTime) yield return null;
        PlayerController.ScriptedMove = null;
        yield return ShotNow("01t_door_in.png");
        yield return new WaitForSeconds(0.25f);
        yield return ShotNow("01t_door_in_b.png");
        p.Teleport(RoomManager.BackArrive);
        RoomManager.Instance.ShowRoom(Room.Back);
        PlayerController.ScriptedMove = Vector2.down;
        for (float t = 0f; t < 3f && RoomManager.RoomOf(p.transform.position) != Room.Front; t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.1f);
        PlayerController.ScriptedMove = null;
        RoomManager.Instance.ShowRoom(Room.Front);
        yield return ShotNow("01t_door_out.png");
        p.Teleport(RoomManager.FrontArrive + new Vector2(3f, -1.5f));
        for (int i = 0; i < 3; i++)
        {
            yield return new WaitForSeconds(0.12f);
            yield return ShotNow($"01t_door_spring_{i}.png");
        }

        // ---- front desk: customers walking in ----
        om.SpawnOrder(ClothType.TShirt, true);
        yield return new WaitForSeconds(1.2f);
        yield return ShotNow("02a_carry.png"); // customer walking in, cloth held in both hands
        om.SpawnOrder(ClothType.Shirt, false, null, true);
        yield return new WaitForSeconds(1.2f);
        om.SpawnOrder(ClothType.Suit, false);
        yield return new WaitForSeconds(2.2f);
        yield return ShotNow("02_front_desk.png"); // three customers in line, the first one rang the bell
        om.AcceptNext();
        yield return new WaitForSeconds(0.9f);
        yield return ShotNow("02b_order_taken.png"); // cloth on the counter, the customer leaves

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
        // one bundle per machine, in the colour of the cloth inside, tumbling
        om.SpawnOrder(ClothType.TShirt, false, g.WasherB);
        om.SpawnOrder(ClothType.Shirt, false, g.Dryer);
        yield return new WaitForSeconds(0.25f);
        yield return ShotNow("03d_drums_a.png");
        yield return new WaitForSeconds(0.2f);
        yield return ShotNow("03d_drums_b.png");
        // the long drying rack: three clothes on four hangers; the boss below it frames the one Space would take
        om.SpawnOrder(ClothType.Shirt, true, g.Rack);
        om.SpawnOrder(ClothType.TShirt, false, g.Rack);
        om.SpawnOrder(ClothType.Sweater, false, g.Rack);
        Vector3 bossAt = p.transform.position;
        p.Teleport(g.Rack.transform.position + new Vector3(ThirdPartyArt.RackHang(1).x, -1.35f, 0f));
        p.Face(Vector2.up);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03e_rack.png");
        p.Teleport(bossAt);
        // hand wash: the sweater lies in the water; scrubbing splashes and builds suds
        for (int i = 0; i < 5; i++) { g.HandWash.WorkPress(p); yield return new WaitForSeconds(0.08f); }
        yield return ShotNow("03f_handwash_scrub.png");
        yield return new WaitForSeconds(0.7f);
        yield return ShotNow("03f_handwash_calm.png");
        // ironing: the shirt lies on the board; holding E the iron glides over it
        var ironed = om.SpawnOrder(ClothType.Shirt, false, g.IronBoard);
        ironed.Cloth.AddDefect(Defect.Burnt, "test"); // one star lost: its stars must stay an upright row
        ironed.Cloth.Repair();
        yield return new WaitForSeconds(2.2f); // let the smoke clear
        yield return ShotNow("03g_iron_idle.png");
        g.IronBoard.WorkPress(p);
        for (float t = 0f; t < 0.9f; t += Time.deltaTime) { g.IronBoard.WorkHold(p, Time.deltaTime); yield return null; }
        yield return ShotNow("03g_iron_hold.png");
        g.IronBoard.WorkRelease(p);
        // fold & pack: the folding stages (the T-shirt from the workshop shot is already on the table)
        var foldCloth = new List<ClothBase>(g.FoldTable.ClothesHere());
        if (foldCloth.Count > 0)
            for (int i = 0; i < 6 && foldCloth[0].NextStep.HasValue && foldCloth[0].NextStep.Value != ProcessStep.Fold; i++)
                foldCloth[0].TryProcess(foldCloth[0].NextStep.Value); // ready to fold
        foreach (var (until, name) in new[] { (0.15f, "a"), (0.4f, "b"), (0.58f, "c"), (0.75f, "d_bag"), (0.93f, "e_tie") })
        {
            for (int guard = 0; guard < 400 && g.FoldTable.HasWork && FoldProgress(g) < until; guard++) { g.FoldTable.WorkHold(p, 0.02f); yield return null; }
            yield return new WaitForSeconds(0.25f);
            yield return ShotNow("03h_fold_" + name + ".png");
        }
        for (int guard = 0; guard < 400 && g.FoldTable.HasWork; guard++) { g.FoldTable.WorkHold(p, 0.02f); yield return null; }
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03h_fold_done.png");
        // a ruined cloth is only bagged (red bag), no folding
        foreach (var c in new List<ClothBase>(g.FoldTable.ClothesHere())) { g.FoldTable.NpcTake(c); Destroy(c.gameObject); }
        var ruinedShot = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
        ruinedShot.Cloth.AddDefect(Defect.Faded, "t"); ruinedShot.Cloth.Repair(); ruinedShot.Cloth.AddDefect(Defect.Faded, "t"); ruinedShot.Cloth.Repair(); ruinedShot.Cloth.AddDefect(Defect.Faded, "t");
        yield return new WaitForSeconds(3f); // the smoke and the "RUINED" text clear
        foreach (var (until, name) in new[] { (0.4f, "a"), (0.85f, "b") })
        {
            for (int guard = 0; guard < 400 && g.FoldTable.HasWork && FoldProgress(g) < until; guard++) { g.FoldTable.WorkHold(p, 0.01f); yield return null; }
            yield return ShotNow("03h_return_bag_" + name + ".png");
        }
        for (int guard = 0; guard < 400 && g.FoldTable.HasWork; guard++) { g.FoldTable.WorkHold(p, 0.02f); yield return null; }
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03h_return_bag_done.png");

        // stain remover: the brush scrubs, foam builds up, the stain fades
        foreach (var c in new List<ClothBase>(g.StainStation.ClothesHere())) { g.StainStation.NpcTake(c); Destroy(c.gameObject); }
        var stained = om.SpawnOrder(ClothType.TShirt, true, g.StainStation);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03i_stain_idle.png");
        g.StainStation.WorkPress(p);
        for (int guard = 0; guard < 400 && g.StainStation.HasWork && g.StainStation.WorkProgress < 0.55f; guard++) { g.StainStation.WorkHold(p, 0.01f); yield return null; }
        yield return ShotNow("03i_stain_scrub.png");
        for (int guard = 0; guard < 600 && g.StainStation.HasWork; guard++) { g.StainStation.WorkHold(p, 0.01f); yield return null; }
        yield return new WaitForSeconds(0.8f);
        yield return ShotNow("03i_stain_done.png");

        // repair bench: the needle sews a line of stitches across the shrunk T-shirt
        yield return ShotNow("03j_repair_idle.png");
        for (int guard = 0; guard < 600 && g.RepairBench.HasWork && g.RepairBench.WorkProgress < 0.65f; guard++) { g.RepairBench.WorkHold(p, 0.01f); yield return null; }
        yield return ShotNow("03j_repair_sew.png");
        for (int guard = 0; guard < 600 && g.RepairBench.HasWork; guard++) { g.RepairBench.WorkHold(p, 0.01f); yield return null; }
        yield return new WaitForSeconds(1.2f);
        yield return ShotNow("03j_repair_done.png");
        // same cloth size on a table and in the hands
        var onTable = om.SpawnOrder(ClothType.Shirt, false, g.Tables[0]);
        var inHand = om.SpawnOrder(ClothType.Shirt, false, g.Tables[1]);
        g.Tables[1].NpcTake(inHand.Cloth);
        p.Teleport(g.Tables[0].transform.position + new Vector3(1.3f, 0f, 0f));
        p.Hold(inHand.Cloth);
        p.Face(Vector2.down);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03b_sizes.png");
        p.Face(Vector2.left);
        yield return new WaitForSeconds(0.2f);
        yield return ShotNow("03c_sizes_side.png");
        g.Tables[1].ForcePlace(p.Release());
        // two characters close together: the lower one is drawn in front, and the player can't stand inside the Runner
        Vector3 spot = g.Tables[0].transform.position + new Vector3(2.4f, -1.4f, 0f);
        var runner = Assistant.Hire(Assistant.Role.Runner, g, spot);
        runner.enabled = false; // stands still for the shot
        p.Teleport(spot + new Vector3(0.25f, -0.35f, 0f));
        p.Face(Vector2.left);
        yield return new WaitForSeconds(0.5f);
        yield return ShotNow("03k_crowd_front.png");
        p.Teleport(spot + new Vector3(0.25f, 0.35f, 0f));
        yield return new WaitForSeconds(0.5f);
        yield return ShotNow("03k_crowd_behind.png");
        Destroy(runner.gameObject);
        // next to a table (stays in front, head not cut) and straight behind it (the table hides the legs)
        Vector3 table = g.Tables[2].transform.position;
        p.Teleport(table + new Vector3(-1.0f, 0.15f, 0f));
        p.Face(Vector2.right);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03l_table_side.png");
        p.Teleport(table + new Vector3(0f, 0.9f, 0f));
        p.Face(Vector2.down);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03l_table_behind.png");
        // a kid in the workshop walks around the tables to a cloth instead of over them
        p.Teleport(g.Tables[2].transform.position + new Vector3(1.6f, -1.6f, 0f));
        RoomManager.Instance.ShowRoom(Room.Back);
        var shotKid = RandomEventManager.Instance.SpawnKid();
        shotKid.transform.position = g.Tables[0].transform.position + new Vector3(-1.4f, 0.1f, 0f);
        for (int i = 0; i < 4; i++)
        {
            yield return new WaitForSeconds(0.45f);
            yield return ShotNow($"03m_kid_path_{i}.png");
        }
        if (shotKid != null) Destroy(shotKid.gameObject);

        // the player holds one cloth: its order card gets the green frame
        if (!p.IsHolding)
        {
            foreach (var o in om.ActiveOrders)
            {
                var st = o.Cloth != null ? o.Cloth.CurrentStation : null;
                if (st is TableStation && st.NpcTake(o.Cloth) is ClothBase hc) { p.Hold(hc); break; }
            }
        }
        HUD.Instance.ToggleOrdersPanel();
        yield return new WaitForSeconds(0.4f);
        yield return ShotNow("04_order_panel.png");
        HUD.Instance.ToggleOrdersPanel();
        // the compact pop-up of the held cloth's order, with its corner frame
        foreach (var o in om.ActiveOrders) if (o.Cloth != null && p.Held == (IHoldable)o.Cloth) HUD.NewOrder(o);
        yield return new WaitForSecondsRealtime(0.6f);
        yield return ShotNow("04b_order_popup_held.png");

        ShopManager.Instance.Toggle();
        yield return new WaitForSecondsRealtime(0.4f);
        yield return ShotNow("05_shop.png");
        ShopManager.Instance.Toggle();

        RoomManager.Instance.Transit(p);
        yield return new WaitForSeconds(0.8f);
        // behind the counter, facing it: the cloth Space would take is marked
        p.Teleport(g.Counter.transform.position + new Vector3(0.7f, 1.25f, 0f));
        p.Face(Vector2.down);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("05a_counter_pick.png");
        // behind the rail between the counters, and at the Pickup counter's end (behind the rail, beside the counter)
        Vector3 pick = g.PickupCounter.transform.position;
        p.Teleport(new Vector2(pick.x - 4f, 0.12f));
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("05e_behind_rail.png");
        p.Teleport(new Vector2(pick.x - 2.5f - 0.4f, 0.12f));
        p.Face(Vector2.right);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("05e_counter_end.png");
        p.Teleport(g.Counter.transform.position + new Vector3(0.7f, 1.25f, 0f));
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
        // two customers back before their clothes are ready: they queue at the Pickup counter
        var early1 = om.SpawnOrder(ClothType.Shirt, false, g.Tables[0]);
        var early2 = om.SpawnOrder(ClothType.Sweater, false, g.Tables[1]);
        early1.TimeLeft = 0.01f;
        yield return new WaitForSeconds(0.8f);
        early2.TimeLeft = 0.01f;
        yield return new WaitForSeconds(3.5f);
        yield return ShotNow("05d_pickup_line.png");
        // nothing is thrown away: a ruined suit and an unfinished T-shirt go back in return bags, with what they cost
        var ruinedSuit = om.SpawnOrder(ClothType.Suit, false, g.Tables[2]);
        ruinedSuit.Cloth.Break("test");
        g.Tables[2].NpcTake(ruinedSuit.Cloth);
        om.Deliver(ruinedSuit.Cloth, g.PickupCounter.transform.position);
        var given = om.SpawnOrder(ClothType.TShirt, false, g.Tables[2]);
        given.Cloth.TryProcess(ProcessStep.MachineWash);
        g.Tables[2].NpcTake(given.Cloth);
        om.Deliver(given.Cloth, g.PickupCounter.transform.position);
        yield return new WaitForSeconds(0.5f);
        yield return ShotNow("05f_return_bags.png");
        // a kid crawls under the rail to get at a cloth behind the counters
        foreach (var c in new List<ClothBase>(g.Counter.ClothesHere())) { g.Counter.NpcTake(c); Destroy(c.gameObject); }
        om.SpawnOrder(ClothType.Shirt, false, g.FrontTable);
        var crawlKid = ev.SpawnKid();
        for (float t = 0f; t < 15f && crawlKid != null && !NavPath.UnderRail(crawlKid.transform.position, 0.35f); t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.12f);
        yield return ShotNow("05g_kid_duck.png");
        for (float t = 0f; t < 5f && crawlKid != null && !NavPath.UnderRail(crawlKid.transform.position); t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("05g_kid_crawl.png");
        yield return new WaitForSeconds(0.6f);
        yield return ShotNow("05g_kid_crawl_b.png");
        if (crawlKid != null) Destroy(crawlKid.gameObject);
        // the street entrance's glass door: slides open when someone is near, closes behind them
        Vector2 doorWas = p.transform.position;
        p.Teleport(RoomManager.Entrance + new Vector2(0.9f, 1.4f));
        yield return new WaitForSeconds(0.12f);
        yield return ShotNow("05h_door_half.png");
        yield return new WaitForSeconds(0.5f);
        yield return ShotNow("05h_door_open.png");
        p.Teleport(doorWas);
        yield return new WaitForSeconds(1f);
        yield return ShotNow("05h_door_closed.png");
        // a customer walks in through the entrance (the door opens for them)
        var walkIn = om.SpawnOrder(ClothType.Shirt, false);
        for (float t = 0f; t < 6f && (walkIn.Customer == null || walkIn.Customer.transform.position.y < RoomManager.FrontBounds.yMin - 0.1f); t += Time.deltaTime)
            yield return null;
        yield return ShotNow("05i_customer_door_a.png");
        yield return new WaitForSeconds(0.35f);
        yield return ShotNow("05i_customer_door_b.png");
        // long lines: snakes from the middle of each counter towards the entrance, everyone facing the one ahead
        var lineOrders = new List<Order>();
        for (int i = 0; i < 8; i++) lineOrders.Add(om.SpawnOrder(ClothType.TShirt, false));
        for (int i = 0; i < 7; i++)
        {
            var o = om.SpawnOrder(ClothType.Shirt, false, g.FrontTable);
            Customer.Return(o, g.PickupCounter, null);
            lineOrders.Add(o);
        }
        yield return new WaitForSeconds(7f);
        // ...and while they wait, one leaves through the line, a kid runs in and the boss walks among them
        foreach (var o in lineOrders) if (o.Customer != null && o.Customer.InLine) { o.Customer.Leave(false); break; }
        var lineKid = ev.SpawnKid();
        p.Teleport(RoomManager.Front(-1.2f, -3.3f));
        yield return new WaitForSeconds(1.4f);
        yield return ShotNow("05j_snake_lines.png");
        if (lineKid != null) Destroy(lineKid.gameObject);
        foreach (var o in lineOrders)
        {
            if (o.Customer != null) Destroy(o.Customer.gameObject);
            if (o.Cloth != null) Destroy(o.Cloth.gameObject);
            o.Closed = true;
            om.ActiveOrders.Remove(o);
        }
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

    /// <summary>Count customers / kids that stand below the front room's floor anywhere but in the entrance.</summary>
    private static IEnumerator WatchEntrance(System.Action<int> report)
    {
        var bad = new HashSet<UnityEngine.Object>();
        while (true)
        {
            var r = RoomManager.FrontBounds;
            foreach (var c in FindObjectsOfType<Customer>()) Look(c, c.transform.position);
            foreach (var k in FindObjectsOfType<Kid>()) Look(k, k.transform.position);
            yield return null;
            void Look(UnityEngine.Object who, Vector2 pos)
            {
                if (pos.x < r.xMin || pos.x > r.xMax) return;
                if (pos.y < r.yMin - 0.05f && Mathf.Abs(pos.x - RoomManager.Entrance.x) > 0.6f && bad.Add(who))
                {
                    Debug.Log($"[PLAYTEST] {who.name} outside the room beside the entrance at {pos}");
                    report(1);
                }
            }
        }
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
        // all through the playtest: customers and kids only ever cross the bottom wall through the entrance
        int wallCrossings = 0;
        StartCoroutine(WatchEntrance(n => wallCrossings += n));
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
        g.FoldTable.WorkHold(p, 2f);
        Check("Fold finishes T-shirt", c1.IsFinished);
        g.FoldTable.Interact(p);
        int cashBefore = gm.Cash;
        g.PickupCounter.Interact(p);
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
        g.FoldTable.WorkHold(p, 2f);
        g.FoldTable.Interact(p);
        g.PickupCounter.Interact(p);
        Check("Deliver shirt", gm.ClothesDelivered == 2);

        // ---- the Drop-off counter only holds things: a packed cloth put there is not delivered ----
        var oPark = om.SpawnOrder(ClothType.TShirt, false, g.FrontTable);
        oPark.Cloth.TryProcess(ProcessStep.MachineWash); oPark.Cloth.TryProcess(ProcessStep.MachineDry); oPark.Cloth.TryProcess(ProcessStep.Fold);
        g.FrontTable.Interact(p);
        g.Counter.Interact(p);
        Check("Packed cloth on the Drop-off counter is parked, not delivered", !oPark.Closed && oPark.Cloth.CurrentStation == g.Counter && !p.IsHolding);
        g.Counter.NpcTake(oPark.Cloth);
        p.Hold(oPark.Cloth);
        g.PickupCounter.Interact(p);
        Check("Delivered at the Pickup counter", oPark.Closed && !p.IsHolding);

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

        // ---- Three mistakes ruin a cloth: it still goes back to its customer (1.5x compensation) ----
        var o6 = om.SpawnOrder(ClothType.Suit, false, g.Tables[2]);
        var c6 = o6.Cloth;
        int ruinedBefore = gm.ClothesRuined;
        int cashRuin = gm.Cash;
        c6.AddDefect(Defect.Faded, "t"); c6.Repair(); c6.AddDefect(Defect.Faded, "t"); c6.Repair(); c6.AddDefect(Defect.Faded, "t");
        Check("Third star lost: ruined, nothing paid yet, the order stays open",
            c6.IsBroken && gm.ClothesRuined == ruinedBefore + 1 && om.ActiveOrders.Contains(o6) && gm.Cash == cashRuin);
        int ruinCharge = Mathf.RoundToInt(c6.Compensate * GameData.Balance.ruinedCompensation);
        g.Tables[2].Interact(p);
        g.PickupCounter.Interact(p);
        Check("Pickup refuses a ruined cloth that is not bagged yet", p.Held == (IHoldable)c6 && !o6.Closed);
        g.FoldTable.Interact(p);
        Check("The Pack station takes a ruined cloth", c6.CurrentStation == g.FoldTable && g.FoldTable.ReturnJob);
        g.FoldTable.WorkPress(p);
        g.FoldTable.WorkHold(p, GameData.Balance.returnBagTime * 1.05f);
        Check("Pack: a ruined cloth is only bagged (red bag), quicker than folding",
            c6.ReturnBagged && c6.IsBroken && !c6.IsFinished && GameData.Balance.returnBagTime < GameData.Balance.foldTime && !o6.Closed);
        g.FoldTable.Interact(p);
        g.PickupCounter.Interact(p);
        Check("The ruined suit goes on the Pickup counter in a return bag",
            !p.IsHolding && o6.Closed && c6.AwaitingPickup && c6.CurrentStation == g.PickupCounter && c6.ReturnCharge == ruinCharge);
        int cashBag = gm.Cash;
        yield return WaitUntilDone(() => c6 == null || !c6.AwaitingPickup, 40f);
        Check("Its customer collects it and is paid 1.5x compensation", gm.Cash == cashBag - ruinCharge);

        // ---- Kid stains a cloth on the counter ----
        var o7 = om.SpawnOrder(ClothType.Suit, false, g.Counter);
        var kid7 = RandomEventManager.Instance.SpawnKid();
        int insideFrames = 0;
        bool leftDoor = false; // it walks in through the entrance, which touches the wall
        for (float t = 0f; t < 40f && !o7.Cloth.IsStained; t += Time.deltaTime)
        {
            if (kid7 != null)
            {
                bool free = NavPath.Free(kid7.transform.position, true); // under a rail is allowed (crawling)
                if (free) leftDoor = true;
                else if (leftDoor) insideFrames++;
            }
            yield return null;
        }
        Check("Kid stains the suit on the counter", o7.Cloth.IsStained && o7.Cloth.StepIndex == 0);
        Check($"Kid walks around stations, not over them ({insideFrames} frames inside)", insideFrames <= 3);

        // ---- the kid crawls under the rail to reach a cloth behind the counters (slowly, ducked) ----
        foreach (var c in new List<ClothBase>(g.Counter.ClothesHere())) { g.Counter.NpcTake(c); Destroy(c.gameObject); }
        foreach (var c in new List<ClothBase>(g.FrontTable.ClothesHere())) { g.FrontTable.NpcTake(c); Destroy(c.gameObject); }
        var behind = om.SpawnOrder(ClothType.TShirt, false, g.FrontTable);
        var kidR = RandomEventManager.Instance.SpawnKid();
        bool crawled = false, crossedWall = false;
        float minPost = 99f;
        for (float t = 0f; t < 40f && !behind.Cloth.IsStained; t += Time.deltaTime)
        {
            if (kidR != null)
            {
                Vector2 kp = kidR.transform.position;
                if (NavPath.UnderRail(kp))
                {
                    crawled = true;
                    // ducks under the rope between two posts, not brushing past one
                    foreach (var c in Physics2D.OverlapCircleAll(kp, 1.5f))
                        if (c.name == "QueuePost") minPost = Mathf.Min(minPost, Mathf.Abs(c.bounds.center.x - kp.x));
                    // (the middle of a gap is 0.7 from both posts)
                }
                // its feet inside a counter or another station = walked through it
                foreach (var h in Physics2D.OverlapPointAll(kp + Vector2.down * 0.15f))
                    if (h.GetComponent<Station>() != null && !h.isTrigger) crossedWall = true;
            }
            yield return null;
        }
        Debug.Log($"[PLAYTEST] kid crawl: stained {behind.Cloth.IsStained} crawled {crawled} through a station {crossedWall} closest post {minPost:F2}");
        Check("Kid ducks under the rope between two posts to the cloth behind the counters (not through the counter)",
            behind.Cloth.IsStained && crawled && !crossedWall && minPost >= 0.5f);
        // after the splat it runs off: out through the street entrance, not stuck in the doorway
        for (float t = 0f; t < 20f && kidR != null; t += Time.deltaTime) yield return null;
        Check("Kid leaves through the street entrance after the splat", kidR == null);

        // the glass door at the entrance opens for someone near and closes again
        Vector2 standWas = p.transform.position;
        p.Teleport(RoomManager.Entrance + new Vector2(0.9f, 1.4f));
        yield return new WaitForSeconds(0.6f);
        bool opened = g.StreetDoor.IsOpen;
        p.Teleport(standWas);
        yield return new WaitForSeconds(1.2f);
        Check("Entrance glass door opens for someone near and closes again", opened && !g.StreetDoor.IsOpen);
        if (kidR != null) Destroy(kidR.gameObject);
        g.FrontTable.NpcTake(behind.Cloth);
        Destroy(behind.Cloth.gameObject);

        float clockBefore = gm.GameTime; // these take a while: keep the day's clock where it was for the tests after
        // ---- the kid's round: front desk -> workshop stations nearest first -> front desk -> out; one smear at most ----
        void ClearKidSpots()
        {
            foreach (var st in g.Stations)
                if (st != null && st.KidCanReach)
                    foreach (var c in new List<ClothBase>(st.ClothesHere())) { st.NpcTake(c); Destroy(c.gameObject); }
        }
        var workshopSpots = new List<Station>();
        foreach (var st in g.Stations)
            if (st != null && st.KidCanReach && RoomManager.RoomOf(st.transform.position) == Room.Back) workshopSpots.Add(st);

        // a) nothing to smear anywhere: looks at every workshop spot, nearest first, comes back and leaves
        ClearKidSpots();
        var roundKid = RandomEventManager.Instance.SpawnKid();
        bool backInFront = false;
        var visitedSnapshot = new List<Station>();
        var hangerSeen = new HashSet<int>();
        float rackFloor = g.Rack.Collider.bounds.min.y - 0.25f;
        float kidSpeed = 0f;
        Vector2 kidLast = roundKid.transform.position;
        for (float t = 0f; t < 90f && roundKid != null; t += Time.deltaTime)
        {
            Vector2 kp = roundKid.transform.position;
            for (int h = 0; h < g.Rack.SlotTotal; h++)
                if (Vector2.Distance(kp, new Vector2(g.Rack.SlotWorld(h).x, rackFloor)) < 0.15f) hangerSeen.Add(h);
            if (Time.deltaTime > 0f && !NavPath.UnderRail(kp)) kidSpeed = Mathf.Max(kidSpeed, Vector2.Distance(kp, kidLast) / Time.deltaTime);
            kidLast = kp;
            if (roundKid.Visited.Count == workshopSpots.Count && RoomManager.RoomOf(roundKid.transform.position) == Room.Front) backInFront = true;
            yield return null;
            if (roundKid == null) break;
            visitedSnapshot = new List<Station>(roundKid.Visited);
        }
        bool nearestFirst = visitedSnapshot.Count == workshopSpots.Count;
        Vector2 at = RoomManager.BackArrive;
        var left = new List<Station>(workshopSpots);
        foreach (var st in visitedSnapshot)
        {
            Station best = null; float bd = float.MaxValue;
            foreach (var o in left) { float d = Vector2.Distance(at, o.transform.position); if (d < bd) { bd = d; best = o; } }
            // the kid measures from where it stands next to the station: allow a near tie
            if (best != st && Vector2.Distance(at, st.transform.position) > bd + 1.0f) nearestFirst = false;
            left.Remove(st);
            at = st.transform.position;
        }
        Debug.Log($"[PLAYTEST] kid round: {string.Join(" > ", visitedSnapshot.ConvertAll(s => s.name))}");
        Check($"Kid with nothing to smear looks at all {workshopSpots.Count} workshop spots, nearest first, then back to the front desk and out",
            nearestFirst && backInFront && roundKid == null);
        Check($"At the drying rack the kid stops under every hanger, one by one ({hangerSeen.Count}/{g.Rack.SlotTotal})", hangerSeen.Count == g.Rack.SlotTotal);
        Check($"The kid runs as fast as the boss ({kidSpeed:0.0} vs {GameData.Balance.playerSpeed:0.0})", kidSpeed > GameData.Balance.playerSpeed * 0.9f && kidSpeed < GameData.Balance.playerSpeed * 1.3f);

        // b) nothing at the front desk, a cloth on the drying rack and one on a workshop table: smears only one, then leaves
        ClearKidSpots();
        var onRack = om.SpawnOrder(ClothType.Shirt, false, g.Rack);
        var onTable = om.SpawnOrder(ClothType.TShirt, false, g.Tables[0] == g.FrontTable ? g.Tables[1] : g.Tables[0]);
        var oneKid = RandomEventManager.Instance.SpawnKid();
        for (float t = 0f; t < 90f && oneKid != null; t += Time.deltaTime) yield return null;
        int smeared = (onRack.Cloth.IsStained ? 1 : 0) + (onTable.Cloth.IsStained ? 1 : 0);
        Check($"Kid smears exactly one cloth in the workshop and leaves ({smeared} smeared)", smeared == 1 && oneKid == null);

        // c) a cloth at the front desk: smears it and never goes into the workshop
        ClearKidSpots();
        var atFront = om.SpawnOrder(ClothType.Shirt, false, g.FrontTable);
        var inBack = om.SpawnOrder(ClothType.TShirt, false, g.Rack);
        var frontKid = RandomEventManager.Instance.SpawnKid();
        bool wentBack = false;
        for (float t = 0f; t < 60f && frontKid != null; t += Time.deltaTime)
        {
            if (RoomManager.RoomOf(frontKid.transform.position) == Room.Back) wentBack = true;
            yield return null;
        }
        Check("Kid smears the front desk cloth first and leaves without going into the workshop",
            atFront.Cloth.IsStained && !inBack.Cloth.IsStained && !wentBack && frontKid == null);
        foreach (var o in new[] { onRack, onTable, atFront, inBack })
        {
            if (o.Cloth != null)
            {
                if (o.Cloth.CurrentStation != null) o.Cloth.CurrentStation.NpcTake(o.Cloth);
                Destroy(o.Cloth.gameObject);
            }
            o.Closed = true;
            om.ActiveOrders.Remove(o);
        }
        gm.GameTime = clockBefore;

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
        Check("Patience out: customer is late (not gone) and queues at the Pickup counter",
            o8.Late && om.ActiveOrders.Contains(o8) && o8.Customer != null && Customer.PickupLineCount >= 1);
        g.FrontTable.Interact(p);
        cashBefore = gm.Cash;
        g.PickupCounter.Interact(p);
        Check("Late delivery pays 50%", gm.Cash == cashBefore + 30 && gm.LateDeliveries == 1);

        // ---- Late runs out -> the customer is furious, but still waits (pays a quarter) ----
        var o9 = om.SpawnOrder(ClothType.TShirt, false, g.Rack);
        o9.Late = true;
        o9.TimeLeft = 0.01f;
        yield return null; yield return null;
        Check("Late runs out: furious, but the order stays open (nobody leaves without their clothes)",
            o9.Furious && om.ActiveOrders.Contains(o9) && !o9.Cloth.IsBroken
            && OrderManager.Payout(o9, o9.Cloth, out _) == Mathf.RoundToInt(o9.Cloth.Profit * GameData.Balance.furiousMultiplier));

        // ---- Give one back unfinished: bag it at the Pack station (yellow bag), then Pickup, 0.5x refund ----
        var oR = om.SpawnOrder(ClothType.TShirt, false, g.FrontTable);
        var cR = oR.Cloth;
        g.FrontTable.Interact(p);
        g.PickupCounter.Interact(p);
        g.PickupCounter.Interact(p);
        Check("Unfinished cloth at Pickup is refused until it is bagged", p.Held == (IHoldable)cR && !oR.Closed);
        g.FoldTable.Interact(p);
        g.FoldTable.WorkPress(p);
        g.FoldTable.WorkHold(p, GameData.Balance.returnBagTime * 0.5f);
        Check("Pack: half a hold does not bag it yet (letting go stops)", !cR.ReturnBagged && g.FoldTable.WorkProgress > 0f && cR.StepIndex == 0 && !cR.NeedsRepair);
        g.FoldTable.WorkHold(p, GameData.Balance.returnBagTime * 0.6f);
        Check("Pack: holding on bags it unfinished (yellow bag, not folded, no defect)",
            cR.ReturnBagged && !cR.IsFinished && !cR.NeedsRepair && cR.Stars == 3);
        g.FoldTable.Interact(p);
        g.PickupCounter.Interact(p);
        Check("The bagged return goes on the Pickup counter (0.5x refund when collected)",
            !p.IsHolding && oR.Closed && cR.AwaitingPickup && gm.ClothesReturned == 1
            && cR.ReturnCharge == Mathf.RoundToInt(cR.Compensate * GameData.Balance.returnCompensation));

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

        // ---- Folder bags ruined clothes at the Pack station (the Runner brings them), never unfinished ones ----
        Check("Shop: hire folder", shop.Buy(1) && shop.Staff.Count == 2);
        var oU = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
        yield return new WaitForSeconds(4f);
        Check("Folder does not bag an unfinished cloth (the player's call)", !oU.Cloth.ReturnBagged && !oU.Closed);
        if (p.IsHolding && p.Release() is Component heldBefore) Destroy(heldBefore.gameObject);
        g.FoldTable.WorkHold(p, GameData.Balance.returnBagTime * 1.1f); // the player gives it back instead
        g.FoldTable.Interact(p);
        g.PickupCounter.Interact(p);
        Check("...and the player can bag it and hand it back", oU.Closed && !p.IsHolding);
        Station freeTable = null;
        foreach (var t in g.Tables) if (t != null && t.Room == Room.Back && t.HasFreeSlot()) { freeTable = t; break; }
        var oB = om.SpawnOrder(ClothType.Shirt, false, freeTable);
        oB.Cloth.AddDefect(Defect.Faded, "t"); oB.Cloth.Repair(); oB.Cloth.AddDefect(Defect.Faded, "t"); oB.Cloth.Repair(); oB.Cloth.AddDefect(Defect.Faded, "t");
        bool sawBagged = false;
        for (float t = 0f; t < 60f && !oB.Closed; t += Time.deltaTime)
        {
            if (oB.Cloth != null && oB.Cloth.ReturnBagged && oB.Cloth.CurrentStation == g.FoldTable) sawBagged = true;
            yield return null;
        }
        if (!oB.Closed)
            Debug.Log($"[PLAYTEST] ruined shirt: at {(oB.Cloth != null && oB.Cloth.CurrentStation != null ? oB.Cloth.CurrentStation.name : "-")} " +
                      $"pos {(oB.Cloth != null ? (Vector2)oB.Cloth.transform.position : Vector2.zero)} broken {oB.Cloth?.IsBroken} bagged {oB.Cloth?.ReturnBagged} " +
                      $"packFree {g.FoldTable.HasFreeSlot()} staff {string.Join(",", ShopManager.Instance.Staff.ConvertAll(a => a.Kind + "@" + (Vector2)a.transform.position))}");
        Check("Runner brings a ruined shirt to Pack, the Folder bags it, the Runner hands it back", sawBagged && oB.Closed);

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

        // the player really walks through the opening between the rooms (no teleport) and the camera slides after them
        float swingMin = 0f, swingMax = 0f;
        int doorLayerBad = 0;
        void LogDoorLayer(Transform who)
        {
            var wg = who.GetComponent<UnityEngine.Rendering.SortingGroup>();
            Debug.Log($"[PLAYTEST] {who.name} at the door drawn wrong: at {(Vector2)who.position} feet {who.position.y - 0.5f:0.000} "
                + $"door line {g.SwingDoor.FloorY:0.000} order {wg?.sortingOrder} frame order {g.SwingDoor.FrameOrder} "
                + $"angle {g.SwingDoor.Angle:0.00} wrong pairs {Crowd.WrongPairs(out string wex)} {wex}");
        }
        IEnumerator WalkThrough(Vector2 dir, Room to, System.Action<bool> done)
        {
            float maxStep = 0f;
            bool sliding = false;
            swingMin = 0f; swingMax = 0f;
            Vector2 last = p.transform.position;
            PlayerController.ScriptedMove = dir;
            for (float t = 0f; t < 4f && RoomManager.RoomOf(p.transform.position) != to; t += Time.deltaTime)
            {
                yield return new WaitForEndOfFrame(); // the crowd sorts in LateUpdate
                maxStep = Mathf.Max(maxStep, Vector2.Distance(last, p.transform.position) - Time.deltaTime * 8f);
                last = p.transform.position;
                sliding |= rm.InTransit && rm.Current == to;
                swingMin = Mathf.Min(swingMin, g.SwingDoor.Angle); swingMax = Mathf.Max(swingMax, g.SwingDoor.Angle);
                if (!g.SwingDoor.LayeredRightFor(p.transform)) { doorLayerBad++; LogDoorLayer(p.transform); }
            }
            sliding |= rm.InTransit && rm.Current == to;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                yield return new WaitForEndOfFrame(); // the crowd sorts in LateUpdate
                maxStep = Mathf.Max(maxStep, Vector2.Distance(last, p.transform.position) - Time.deltaTime * 8f);
                last = p.transform.position;
                sliding |= rm.InTransit && rm.Current == to;
                swingMin = Mathf.Min(swingMin, g.SwingDoor.Angle); swingMax = Mathf.Max(swingMax, g.SwingDoor.Angle);
                if (!g.SwingDoor.LayeredRightFor(p.transform)) { doorLayerBad++; LogDoorLayer(p.transform); }
            }
            PlayerController.ScriptedMove = null;
            yield return WaitUntilDone(() => !rm.InTransit, 3f);
            Debug.Log($"[PLAYTEST] walk to {to}: at {(Vector2)p.transform.position} in {RoomManager.RoomOf(p.transform.position)}, camera {rm.Current}, slid {sliding}, biggest jump beyond walking {maxStep:0.00}");
            done(RoomManager.RoomOf(p.transform.position) == to && rm.Current == to && maxStep < 0.5f && sliding);
        }
        // staff keep walking through this doorway: out of the way for this test (they get their own turn above)
        var staff = new List<GameObject>();
        foreach (var a in FindObjectsOfType<Assistant>()) { staff.Add(a.gameObject); a.gameObject.SetActive(false); }
        p.Teleport(RoomManager.FrontArrive);
        rm.ShowRoom(Room.Front);
        bool upOk = false, downOk = false;
        yield return WalkThrough(Vector2.up, Room.Back, ok => upOk = ok);
        Check("Player walks up through the doorway into the workshop, the camera slides up", upOk);
        float upMin = swingMin, upMax = swingMax;
        yield return WalkThrough(Vector2.down, Room.Front, ok => downOk = ok);
        Check("Player walks down through the doorway to the front desk, the camera slides down", downOk);
        Debug.Log($"[PLAYTEST] swing door: going up {upMin:0.00}..{upMax:0.00}, coming down {swingMin:0.00}..{swingMax:0.00}");
        Check("Swing door opens away (into the workshop) going up and towards you coming down", upMax > 0.8f && swingMin < -0.8f);
        p.Teleport(RoomManager.FrontArrive + new Vector2(3f, -1.5f));
        yield return new WaitForSeconds(2f);
        Check("Swing door springs back shut when nobody is in it", Mathf.Abs(g.SwingDoor.Angle) < 0.1f);
        // walking straight up / down from beside the door (not lined up with it): drawn to the middle, never stuck
        // on the corner of the wall or half behind a door post
        string offLog = "";
        bool offOk = true;
        foreach (var (startX, dir, to) in new[] { (-1.1f, 1f, Room.Back), (0.9f, 1f, Room.Back), (-0.9f, -1f, Room.Front), (1.1f, -1f, Room.Front) })
        {
            Vector2 start = (dir > 0f ? RoomManager.FrontArrive : RoomManager.BackArrive) + new Vector2(startX, 0f);
            p.Teleport(start);
            yield return new WaitForFixedUpdate();
            PlayerController.ScriptedMove = new Vector2(0f, dir);
            float xAtLine = 99f, tookT = 99f, lineY = g.SwingDoor.FloorY + 0.5f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                yield return new WaitForEndOfFrame();
                Vector2 now = p.transform.position;
                if (xAtLine > 98f && (dir > 0f ? now.y > lineY : now.y < lineY)) xAtLine = now.x;
                if (!g.SwingDoor.LayeredRightFor(p.transform)) { doorLayerBad++; LogDoorLayer(p.transform); }
                if (dir > 0f ? now.y > RoomManager.BackBounds.yMin + 0.8f : now.y < lineY - 0.3f) { tookT = t; break; }
            }
            PlayerController.ScriptedMove = null;
            offLog += $" from x {startX:0.0} {(dir > 0f ? "up" : "down")}: {tookT:0.00}s, x at the door line {xAtLine:0.00};";
            offOk &= tookT < 3f && Mathf.Abs(xAtLine) < 0.3f;
        }
        Debug.Log("[PLAYTEST] door assist:" + offLog);
        Check("Walking straight up / down from beside the door: pulled to the middle of the opening, never stuck", offOk);
        Check($"Boss walking through the swing door: behind its frame once past the door line, over it in front ({doorLayerBad} bad frames)",
            doorLayerBad == 0);

        // a kid going into the workshop and back out (nothing to smear) passes the door the same way
        foreach (var st in g.Stations)
            if (st != null && st.KidCanReach)
                foreach (var c in new List<ClothBase>(st.ClothesHere())) { st.NpcTake(c); Destroy(c.gameObject); }
        float kidClock = gm.GameTime;
        var doorKid = RandomEventManager.Instance.SpawnKid();
        int kidBad = 0, kidInDoor = 0;
        for (float t = 0f; t < 90f && doorKid != null; t += Time.deltaTime)
        {
            yield return new WaitForEndOfFrame();
            if (doorKid == null) break;
            if (RoomManager.NearDoorway(doorKid.transform.position)) kidInDoor++;
            if (!g.SwingDoor.LayeredRightFor(doorKid.transform))
            {
                kidBad++;
                var kg = doorKid.GetComponent<UnityEngine.Rendering.SortingGroup>();
                Debug.Log($"[PLAYTEST] kid at the door drawn wrong: at {(Vector2)doorKid.transform.position} feet {doorKid.transform.position.y - 0.5f:0.00} "
                    + $"door line {g.SwingDoor.FloorY:0.00} kid order {kg?.sortingOrder} frame order {g.SwingDoor.FrameOrder} wrong pairs {Crowd.WrongPairs(out string wex)} {wex}");
            }
        }
        gm.GameTime = kidClock;
        Check($"Kid walking through the swing door is layered right against its frame ({kidInDoor} frames at the door, {kidBad} bad)",
            kidInDoor > 0 && kidBad == 0);
        foreach (var s in staff) if (s != null) s.SetActive(true);

        // ---- Queue at the counter -> take the order (E) -> the customer comes back for the clothes ----
        foreach (var c in new List<ClothBase>(g.Counter.ClothesHere())) { g.Counter.NpcTake(c); Destroy(c.gameObject); }
        var q = om.SpawnOrder(ClothType.TShirt, false);
        Check("New customer queues at the counter, no order card yet", q.Queued && Customer.LineCount >= 1);
        bool took = false;
        for (int guard = 0; guard < 6 && q.Queued; guard++) // customers from earlier tests (VIP) are in line first
        {
            yield return WaitUntilDone(() => Customer.FirstDropOff() != null, 15f);
            took = om.AcceptNext();
        }
        Check("E at the counter takes the order: cloth on the counter, customer leaves",
            took && !q.Queued && q.Cloth.CurrentStation == g.Counter && q.Customer == null && q.TimeLeft > 0f);
        q.Cloth.TryProcess(ProcessStep.MachineWash); q.Cloth.TryProcess(ProcessStep.MachineDry); q.Cloth.TryProcess(ProcessStep.Fold);
        g.Counter.NpcTake(q.Cloth);
        var qc = q.Cloth;
        cashBefore = gm.Cash;
        om.Deliver(qc, g.Counter.transform.position);
        Check("Delivered before pickup time: paid, waits on the Pickup counter",
            q.Closed && gm.Cash > cashBefore && qc.AwaitingPickup && qc.CurrentStation == g.PickupCounter && om.Pickups.Contains(q));
        yield return WaitUntilDone(() => qc == null || !qc.AwaitingPickup, 40f);
        Check("The customer comes back and takes the ready cloth", qc == null || !qc.AwaitingPickup);
        var lost = om.SpawnOrder(ClothType.TShirt, false);
        int lostBefore = gm.CustomersLost;
        lost.QueueLeft = 0.01f;
        yield return null; yield return null;
        Check("Nobody takes the order in time: the customer gives up (no failed order)", lost.Closed && gm.CustomersLost == lostBefore + 1);

        // ---- Director spawns by itself when idle ----
        foreach (var o in new List<Order>(om.ActiveOrders)) { o.Closed = true; om.ActiveOrders.Remove(o); }
        om.AutoSpawn = true;
        yield return WaitUntilDone(() => om.ActiveOrders.Count > 0, 20f);
        Check("Director sends a customer when the shop is idle", om.ActiveOrders.Count > 0);

        Check($"Customers and kids walk in and out through the entrance, not the wall ({wallCrossings} times beside it)", wallCrossings == 0);

        // ---- a busy front desk: long lines, people coming in and leaving, a kid running through, the boss
        // walking among them: every overlapping pair must be drawn in the right order, every frame ----
        Time.timeScale = 2f;
        var busy = new List<Order>();
        for (int i = 0; i < 9; i++) busy.Add(om.SpawnOrder(ClothType.TShirt, false));
        for (int i = 0; i < 7; i++)
        {
            var o = om.SpawnOrder(ClothType.Shirt, false, g.FrontTable);
            Customer.Return(o, g.PickupCounter, null);
            busy.Add(o);
        }
        var busyKid = RandomEventManager.Instance.SpawnKid();
        Crowd.ResetPeak();
        int wrong = 0, frames = 0;
        string firstWrong = null;
        for (float t = 0f; t < 14f; t += Time.deltaTime)
        {
            // every few seconds someone gives up / is served and walks out through the others
            if (frames % 200 == 100)
                foreach (var o in busy) if (o.Customer != null && o.Customer.InLine) { o.Customer.Leave(false); break; }
            p.Teleport(RoomManager.Front(-2f + Mathf.PingPong(t * 1.5f, 7f), -3.2f)); // the boss walks among them
            yield return new WaitForEndOfFrame();
            int w = Crowd.WrongPairs(out string ex);
            if (w > 0) { wrong += w; if (firstWrong == null) firstWrong = ex; }
            frames++;
        }
        Debug.Log($"[PLAYTEST] busy front desk: {frames} frames, deepest chain {Crowd.PeakLevel} levels, {wrong} wrong pairs{(firstWrong != null ? " e.g. " + firstWrong : "")}");
        Check("Busy front desk: everyone drawn in the right front/back order", wrong == 0);
        if (busyKid != null) Destroy(busyKid.gameObject);
        foreach (var o in busy)
        {
            if (o.Customer != null) Destroy(o.Customer.gameObject);
            if (o.Cloth != null) Destroy(o.Cloth.gameObject);
            o.Closed = true;
            om.ActiveOrders.Remove(o);
        }

        Time.timeScale = 1f;
        Debug.Log($"[PLAYTEST] DONE pass={pass} fail={fail} cash={gm.Cash} score={gm.Score}");
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }

    private static float FoldProgress(GameBootstrap g) => g.FoldTable.WorkProgress;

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
