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
/// Also: F1 order, F2 kid, F3 upgrade kit, F4 end round, F7 VIP, F8 +$500 (editor / development builds).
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

    private static string ShotDir => ArgValue("-autoshot") ?? ArgValue("-shotdir") ?? Application.persistentDataPath;

    /// <summary>-dayshot N (0-based): screenshot that day's workshop and quit; -1 when not asked.</summary>
    public static int DayShotIndex => int.TryParse(ArgValue("-dayshot"), out int d) ? d : -1;

    public void StartDayShot(int day)
    {
        Application.runInBackground = true;
        StartCoroutine(DayShot(day));
    }

    private IEnumerator DayShot(int day)
    {
        yield return new WaitForSeconds(0.5f);
        RoomManager.Instance.Transit(PlayerController.Instance);
        yield return new WaitForSeconds(2.5f);
        yield return ShotNow($"day{day + 1}_workshop.png");
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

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
        // day select: day 1 with 3 stars, day 2 with 2, day 3 open, days 4 - 5 locked
        DayProgress.ResetAll(GameData.DayCount);
        DayProgress.Record(0, 3);
        DayProgress.Record(1, 2);
        DayProgress.RecordBest(0, 520);
        DayProgress.RecordBest(1, 430);
        var ds = MenuBootstrap.Instance.OpenDays();
        ds.Select(2);
        yield return new WaitForSeconds(0.5f);
        Shot("01_day_select.png");
        yield return new WaitForSeconds(0.3f); // the shot is taken at the end of the frame
        ds.TogglePlayers(); // 2 players: higher star goals, the keys of both
        yield return new WaitForSeconds(0.4f);
        Shot("01_day_select_2p.png");
        yield return new WaitForSeconds(0.3f);
        GameData.Players = 1;
        if (DaySelectPanel.IsOpen) foreach (var panel in FindObjectsOfType<DaySelectPanel>()) panel.Close();
        yield return new WaitForSeconds(0.3f);
        // every day with a star: the endless mode is open, with a best run
        for (int i = 0; i < GameData.DayCount; i++) DayProgress.Record(i, i == 4 ? 1 : 2);
        DayProgress.RecordBest(GameData.DayCount, 640, 372f);
        ds = MenuBootstrap.Instance.OpenDays();
        ds.Select(GameData.DayCount);
        yield return new WaitForSeconds(0.5f);
        Shot("01_day_select_endless.png");
        yield return new WaitForSeconds(0.3f);
        ds.Close();
        ds = null;
        DayProgress.ResetAll(GameData.DayCount);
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
        HoldWorkStation.DebugInfiniteBags = true;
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
        var dmg = om.SpawnOrder(ClothType.TShirt, false, g.FixBench);
        dmg.Cloth.AddDefect(Defect.Shrunk, "test");
        ev.SpawnKit();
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
        // the washer about to go moldy: flashing orange, the bar counting down in red, "TAKE IT OUT!"
        g.WasherB.DebugSkip(GameData.Balance.machineOverdue - 2.5f);
        yield return new WaitForSeconds(0.3f);
        for (int i = 0; i < 20 && !g.WasherB.FlashOn; i++) yield return null;
        yield return ShotNow("03d_overdue_warn.png");
        // ... and the same seen from the front room: the HUD line warns about it
        RoomManager.Instance.Transit(p);
        yield return new WaitForSeconds(0.9f);
        g.WasherB.DebugSkip(GameData.Balance.machineOverdue - 3f);
        yield return new WaitForSeconds(0.1f);
        yield return ShotNow("03d_overdue_warn_front.png");
        RoomManager.Instance.Transit(p);
        yield return new WaitForSeconds(0.9f);
        g.WasherB.DebugSkip(0f);
        // the dryer left far too long: it catches fire; the boss sprays it with the extinguisher
        g.Dryer.DebugSkip(GameData.Balance.overdueSecondHit - 0.05f);
        yield return new WaitForSeconds(0.8f);
        yield return ShotNow("03j_fire.png");
        if (!p.IsHolding)
        {
            Vector3 was = p.transform.position;
            g.ExtStand.Interact(p);
            p.Teleport(g.Dryer.transform.position + new Vector3(0f, -1.45f, 0f));
            p.Face(Vector2.up);
            yield return new WaitForSeconds(0.2f);
            var grp = p.GetComponent<UnityEngine.Rendering.SortingGroup>();
            for (int i = 0; i < 25 && g.Dryer.IsBurning; i++) { g.Dryer.Fire.Spray(0.02f, (Vector2)p.transform.position + new Vector2(0f, 0.3f), grp != null ? grp.sortingOrder - 1 : 45); yield return null; }
            yield return ShotNow("03j_extinguish.png");
            // ... and from the side: the spray starts behind the head too
            p.Teleport(g.Dryer.transform.position + new Vector3(-1.35f, -0.35f, 0f));
            p.Face(Vector2.right);
            yield return new WaitForSeconds(0.15f);
            for (int i = 0; i < 12 && g.Dryer.IsBurning; i++) { g.Dryer.Fire.Spray(0.01f, (Vector2)p.transform.position + new Vector2(0f, 0.3f), grp != null ? grp.sortingOrder - 1 : 45); yield return null; }
            yield return ShotNow("03j_extinguish_side.png");
            while (g.Dryer.IsBurning) { g.Dryer.Fire.Spray(0.05f, p.transform.position); yield return null; }
            yield return new WaitForSeconds(2.5f); // the cooling bar half full
            yield return ShotNow("03j_cooling.png");
            g.ExtStand.Interact(p);
            p.Teleport(was);
        }
        while (g.Dryer.IsBlocked) yield return null;
        // overclock: sparks flying, a cloth shooting out across the room
        {
            var w = g.WasherA;
            if (!w.IsBlocked && RandomEventManager.Instance.StartOverclock(true, w) != null)
            {
                foreach (var c in new List<ClothBase>(w.ClothesHere())) { w.NpcTake(c); Destroy(c.gameObject); }
                om.SpawnOrder(ClothType.Shirt, false, w);
                Vector3 was = p.transform.position;
                yield return new WaitForSeconds(GameData.Balance.overclockWarn + 0.1f);
                p.Teleport((Vector2)w.transform.position + new Vector2(5f, -3.5f));
                float t0 = Time.time;
                while (w.ClothesHere().GetEnumerator().MoveNext() && Time.time - t0 < 6f) yield return null;
                yield return new WaitForSeconds(0.25f);
                yield return ShotNow("03q_overclock.png");
                yield return new WaitForSeconds(1.2f);
                yield return ShotNow("03r_overclock_landed.png");
                p.Teleport(was);
            }
        }
        // new-player help: arrows over the washers while the boss carries a fresh shirt; at the doorway from the front
        {
            var kept = p.IsHolding ? p.Release() : null;
            Vector3 was = p.transform.position;
            var go = om.SpawnOrder(ClothType.Shirt, false, null);
            if (go != null && go.Cloth != null)
            {
                go.Cloth.CurrentStation?.NpcTake(go.Cloth);
                p.Hold(go.Cloth);
                p.Teleport(new Vector2(-3f, -1.8f));
                yield return new WaitForSeconds(0.4f);
                yield return ShotNow("03v_guide_workshop.png");
                p.Teleport(RoomManager.Front(1.5f, 0f));
                yield return new WaitForSeconds(1.4f);
                yield return ShotNow("03v_guide_front.png");
                var h = p.Release();
                if (h != null) Destroy(h.gameObject);
                p.Teleport(was);
                yield return new WaitForSeconds(1.4f);
            }
            if (kept != null) p.Hold(kept);
        }
        // static cling: a tail of clothes behind the boss, blue crackles
        if (RandomEventManager.Instance.StartStatic(true))
        {
            Vector3 was = p.transform.position;
            for (int i = 0; i < 3; i++) { var oo = om.SpawnOrder(i == 1 ? ClothType.Shirt : ClothType.TShirt, false, null); if (oo != null && oo.Cloth != null) { oo.Cloth.CurrentStation?.NpcTake(oo.Cloth); StaticCling.Instance.DebugStick(p, oo.Cloth); } }
            p.Teleport(new Vector2(-1f, -2f));
            for (int k = 0; k < 40; k++) { p.Teleport((Vector2)p.transform.position + new Vector2(0.06f, 0.01f)); yield return null; }
            yield return new WaitForSeconds(0.2f);
            yield return ShotNow("03u_static.png");
            StaticCling.Instance.End();
            p.Teleport(was);
            yield return new WaitForSeconds(1.5f);
        }
        // blind steam: clouds of steam, every cloth wrapped in a puff, fogged order cards
        if (RandomEventManager.Instance.StartSteam(true))
        {
            yield return new WaitForSeconds(1.5f);
            yield return ShotNow("03t_blind_steam.png");
            BlindSteam.Instance.End();
            yield return new WaitForSeconds(1.5f);
        }
        // lavender haze: purple, swaying, "???" over the boss
        if (RandomEventManager.Instance.StartLavender(true))
        {
            yield return new WaitForSeconds(1.2f);
            yield return ShotNow("03s_lavender.png");
            LavenderHaze.Instance.End();
            yield return new WaitForSeconds(1.5f);
        }
        // foam: a washer foaming over, the boss sliding through the bubbles
        {
            FoamBurst.DebugClearAll();
            var foam = RandomEventManager.Instance.SpawnFoam(true);
            if (foam != null)
            {
                Vector3 was = p.transform.position;
                yield return new WaitForSeconds(0.6f);
                yield return ShotNow("03o_foam_warning.png");
                yield return new WaitForSeconds(GameData.Balance.foamWarning + 0.6f);
                p.Teleport((Vector2)foam.transform.position + new Vector2(-0.6f, -0.2f));
                p.DebugPush(new Vector2(4f, 0f));
                yield return new WaitForSeconds(0.25f);
                yield return ShotNow("03o_foam.png");
                p.DebugPush(Vector2.zero);
                yield return new WaitForSeconds(7f);
                yield return ShotNow("03p_foam_drain.png");
                p.Teleport(was);
                FoamBurst.DebugClearAll();
            }
        }
        // focus time: the world in black and white, the boss with the seconds left over the head
        {
            RandomEventManager.Instance.StartFocus(true);
            yield return new WaitForSeconds(0.8f);
            yield return ShotNow("03n_focus_time.png");
            FocusTime.Instance.End();
            yield return new WaitForSeconds(0.8f);
        }
        // power cut: the workshop goes dark, the breaker box lit up on the right wall, the boss on the way to it
        {
            RandomEventManager.Instance.CutPower(true);
            Vector3 was = p.transform.position;
            p.Teleport(g.Breaker.transform.position + new Vector3(-1.1f, -0.3f, 0f));
            p.Face(Vector2.right);
            yield return new WaitForSeconds(1.2f);
            g.Breaker.WorkHold(p, 0.5f);
            yield return null;
            yield return ShotNow("03m_power_cut.png");
            PowerCut.Instance.Restore();
            p.Teleport(was);
            yield return new WaitForSeconds(0.3f);
        }
        // orders of several clothes: tagged clothes on a table, an open bag (1/3) and a complete one on the Bag Hooks
        {
            var free = g.Tables.Find(t => t != null && t.Room == Room.Back && t.FreeSlotCount() > 0);
            var m1 = om.SpawnOrder(ClothType.Shirt, false, free != null ? (Station)free : g.FoldTable, false, 3);
            var m2 = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable, false, 2);
            // pack m1's first cloth and both of m2's straight onto the rack
            foreach (var c in new[] { m1.Items[0], m2.Items[0], m2.Items[1] })
            {
                if (c.CurrentStation != null) c.CurrentStation.NpcTake(c);
                if (c.IsStained) c.TryProcess(ProcessStep.StainRemoval);
                var proc = c.GetProcedure();
                for (int i = c.StepIndex; i < proc.Length; i++) c.TryProcess(proc[i]);
                g.BagRack.Collect(c);
            }
            yield return new WaitForSeconds(3.8f); // the toasts are gone: the hook labels in view
            yield return ShotNow("03k_bag_rack.png");
            // their cards first in the list
            om.ActiveOrders.Remove(m1); om.ActiveOrders.Insert(0, m1);
            if (om.ActiveOrders.Remove(m2)) om.ActiveOrders.Insert(1, m2);
            HUD.Instance.ToggleOrdersPanel();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return ShotNow("03k_multi_cards.png");
            HUD.Instance.ToggleOrdersPanel();
        }
        // bags: the Pack station out of bags (counter blinking red, "Out of bags!"), the boss with a roll from the crate
        {
            var pb = PlayerController.Instance;
            if (pb.IsHolding) { var junk = pb.Release(); Destroy(((MonoBehaviour)junk).gameObject); }
            HoldWorkStation.DebugInfiniteBags = false;
            g.FoldTable.DebugSetBags(0);
            foreach (var c in new List<ClothBase>(g.FoldTable.ClothesHere()))
            {
                g.FoldTable.NpcTake(c);
                var tb = g.Tables.Find(t => t != null && t.Room == Room.Back && t.FreeSlotCount() > 0);
                if (tb == null || !tb.ForcePlace(c)) Destroy(c.gameObject);
            }
            var bo = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
            pb.transform.position = g.FoldTable.transform.position + new Vector3(0.2f, 1.2f, 0f);
            yield return new WaitForSeconds(4f); // the toasts of the shots before fade out
            float until = Time.time + 2f;
            while (Time.time < until && Mathf.Repeat(Time.time, 0.6f) >= 0.3f) yield return null;
            yield return ShotNow("03l_out_of_bags.png");
            // hold E: opening a new pack, half way
            for (float t = 0f; t < GameData.Balance.bagRefillTime * 0.55f; t += Time.deltaTime) { g.FoldTable.WorkHold(pb, Time.deltaTime); yield return null; }
            yield return ShotNow("03l_bags_opening.png");
            for (int i = 0; i < 200 && g.FoldTable.BagStock == 0; i++) { g.FoldTable.WorkHold(pb, Time.deltaTime); yield return null; }
            yield return new WaitForSeconds(0.3f);
            yield return ShotNow("03l_bags_refilled.png");
            if (bo.Cloth != null && bo.Cloth.CurrentStation != null) bo.Cloth.CurrentStation.NpcTake(bo.Cloth);
            if (bo.Cloth != null) Destroy(bo.Cloth.gameObject);
            bo.Closed = true; om.ActiveOrders.Remove(bo);
            HoldWorkStation.DebugInfiniteBags = true;
        }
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

        // Fix Bench, a stain: the brush scrubs, foam builds up, the stain fades
        foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
        var stained = om.SpawnOrder(ClothType.TShirt, true, g.FixBench);
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03i_stain_idle.png");
        g.FixBench.WorkPress(p);
        for (int guard = 0; guard < 400 && g.FixBench.HasWork && g.FixBench.WorkProgress < 0.17f; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
        yield return ShotNow("03i_stain_spray.png");
        for (int guard = 0; guard < 400 && g.FixBench.HasWork && g.FixBench.WorkProgress < 0.55f; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
        yield return ShotNow("03i_stain_scrub.png");
        for (int guard = 0; guard < 600 && g.FixBench.HasWork; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
        yield return new WaitForSeconds(0.8f);
        yield return ShotNow("03i_stain_done.png");

        // Fix Bench, an iron scorch: the needle sews a line of stitches across it
        foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
        var mend = om.SpawnOrder(ClothType.TShirt, false, g.FixBench);
        mend.Cloth.AddDefect(Defect.Burnt, "test");
        yield return new WaitForSeconds(0.3f);
        yield return ShotNow("03j_repair_idle.png");
        for (int guard = 0; guard < 600 && g.FixBench.HasWork && g.FixBench.WorkProgress < 0.65f; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
        yield return ShotNow("03j_repair_sew.png");
        for (int guard = 0; guard < 600 && g.FixBench.HasWork; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
        yield return new WaitForSeconds(1.2f);
        yield return ShotNow("03j_repair_done.png");

        // the other Fix Bench tools, half way: sponge on mold, steamer on a shrunk shirt, dye on a faded sweater
        IEnumerator FixShot(ClothType type, Defect d, string file)
        {
            foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
            var o = om.SpawnOrder(type, false, g.FixBench);
            o.Cloth.AddDefect(d, "test");
            yield return new WaitForSeconds(1.8f); // the damage smoke clears
            g.FixBench.WorkPress(p);
            for (int guard = 0; guard < 600 && g.FixBench.HasWork && g.FixBench.WorkProgress < 0.3f; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
            yield return ShotNow(file);
            for (int guard = 0; guard < 600 && g.FixBench.HasWork; guard++) { g.FixBench.WorkHold(p, 0.01f); yield return null; }
            yield return new WaitForSeconds(0.3f);
        }
        yield return FixShot(ClothType.TShirt, Defect.Moldy, "03j_fix_mold.png");
        yield return FixShot(ClothType.Shirt, Defect.Shrunk, "03j_fix_steam.png");
        yield return FixShot(ClothType.Sweater, Defect.Faded, "03j_fix_dye.png");
        // stacked: a shrunk and moldy sweater the kid smeared too
        {
            foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
            var o = om.SpawnOrder(ClothType.Sweater, false, g.FixBench);
            o.Cloth.AddDefect(Defect.Shrunk, "test");
            o.Cloth.AddDefect(Defect.Moldy, "test");
            o.Cloth.MakeDirty();
            yield return new WaitForSeconds(1.8f);
            yield return ShotNow("03j_fix_stacked.png");
            foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
        }
        // every defect looks different on the cloth: mold, scorch, singe on the tables, a shrunk shirt on the bench
        {
            var marks = new List<ClothBase>();
            foreach (var c in new List<ClothBase>(g.FixBench.ClothesHere())) { g.FixBench.NpcTake(c); Destroy(c.gameObject); }
            var spots = new Station[] { g.Tables[0], g.Tables[1], g.Tables[2], g.FixBench };
            var kinds = new[] { Defect.Moldy, Defect.Burnt, Defect.Faded, Defect.Shrunk };
            for (int i = 0; i < spots.Length; i++)
            {
                foreach (var c in new List<ClothBase>(spots[i].ClothesHere())) { spots[i].NpcTake(c); Destroy(c.gameObject); }
                var o = om.SpawnOrder(i == 2 ? ClothType.Sweater : ClothType.Shirt, false, spots[i]);
                o.Cloth.AddDefect(kinds[i], "test");
                marks.Add(o.Cloth);
            }
            yield return new WaitForSeconds(1.8f);
            yield return ShotNow("03j_defect_marks.png");
            foreach (var c in marks) { if (c.CurrentStation != null) c.CurrentStation.NpcTake(c); Destroy(c.gameObject); }
        }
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
        // the on-time streak under the cash, and how it looks when it is lost
        om.DebugSetStreak(3);
        yield return new WaitForSecondsRealtime(0.5f);
        yield return ShotNow("04c_streak.png");
        om.DebugBreakStreak();
        yield return new WaitForSecondsRealtime(0.15f);
        yield return ShotNow("04d_streak_lost.png");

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

        // two players: P2 joins; side by side in the front room (name tags), then apart (the camera shows both rooms)
        {
            var p1 = PlayerController.Instance;
            var p2 = PlayerController.Spawn(1, (Vector2)p1.transform.position + new Vector2(-1.2f, 0f));
            p1.Teleport(RoomManager.Front(1.5f, 0.6f));
            p2.Teleport(RoomManager.Front(-0.5f, 0.6f));
            p2.Face(Vector2.right); p1.Face(Vector2.left);
            yield return new WaitForSeconds(0.8f);
            yield return ShotNow("08_two_players.png");
            p2.Teleport(new Vector2(-2.0f, -0.9f)); // in the workshop, by the middle tables
            p2.Face(Vector2.up);
            yield return new WaitForSeconds(0.8f);
            yield return ShotNow("08_two_players_apart.png");
            Destroy(p2.gameObject);
            yield return new WaitForSeconds(0.5f);
        }

        // a day: Day 2, $450 earned (2 stars), the HUD shows it, then the day's result
        GameData.FreePlay = false;
        GameData.DayIndex = 1;
        DayProgress.ResetAll(GameData.DayCount);
        var gmd = GameManager.Instance;
        gmd.Cash = GameData.Balance.startingCash + 450;
        yield return new WaitForSeconds(0.5f);
        yield return ShotNow("07a_day_hud.png");
        gmd.GameTime = 0.1f;
        yield return new WaitForSeconds(3f);
        yield return ShotNow("07_result.png");

        // the endless mode: 5:12 in, 3 strikes, then 2 more and the shop closes (a new best time)
        DayProgress.ResetAll(GameData.DayCount);
        DayProgress.RecordBest(GameData.DayCount, 900, 250f);
        GameData.Endless = true;
        gmd.ResetGame();
        HUD.Instance.DebugHideResult();
        gmd.GameTime = gmd.RoundLength - 312f;
        gmd.Cash = GameData.Balance.startingCash + 610;
        gmd.ClothesRuined = 2; gmd.CustomersLost = 1;
        yield return new WaitForSeconds(1.2f);
        yield return ShotNow("09_endless_hud.png");
        Debug.Log($"[AUTOSHOT] endless: open with 3 strikes = {gmd.IsRunning && !gmd.ShopClosed}");
        gmd.ClothesRuined = 4;
        yield return new WaitForSeconds(3f);
        Debug.Log($"[AUTOSHOT] endless: closed with 5 strikes = {gmd.ShopClosed && !gmd.IsRunning}, best time {DayProgress.BestTime(GameData.DayCount):0}");
        yield return ShotNow("09_endless_result.png");
        GameData.Endless = false;
        DayProgress.ResetAll(GameData.DayCount);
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

        HoldWorkStation.DebugInfiniteBags = true;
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
        {
            // orders of several: machines queue when there are more clothes than machines of a kind
            var B3 = GameData.Balance;
            var tees = new List<ClothType> { ClothType.TShirt, ClothType.TShirt, ClothType.TShirt };
            var clean = new List<bool> { false, false, false };
            float one = PacingModel.For(ClothType.TShirt, false).Passive;
            float three = PacingModel.SharedPassive(tees, clean);
            float washRounds = (Mathf.CeilToInt(3f / PacingModel.Lanes(ProcessStep.MachineWash)) - 1) * B3.washerTime;
            float expect = one + Mathf.Max(washRounds, 2f * B3.dryerTime);
            Check($"3 T-shirts, 1 dryer: the dryer runs 3 times in a row ({three:0}s machine time vs {one:0}s for one)", Mathf.Abs(three - expect) < 0.01f);
            var mix = new List<ClothType> { ClothType.TShirt, ClothType.Shirt };
            float mixT = PacingModel.SharedPassive(mix, new List<bool> { false, false });
            float longest = Mathf.Max(one, PacingModel.For(ClothType.Shirt, false).Passive);
            Check($"T-shirt + shirt: no queue past the 2 washers, the longer one counts ({mixT:0}s)", Mathf.Abs(mixT - longest) < 0.01f);
            var e3 = PacingModel.For(ClothType.TShirt, false);
            Check("Each cloth after the first gives the customer more patience",
                Mathf.Abs(PacingModel.Patience(e3, false, 0f, 3) - PacingModel.Patience(e3, false, 0f) * (1f + 2f * B3.multiClothPatience)) < 0.01f);
        }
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
        Check("Deliver T-shirt pays $60 (3 stars, on time) + the first streak tip ($6)", gm.ClothesDelivered == 1 && gm.Cash == cashBefore + 60 + 6 && om.Streak == 1 && !p.IsHolding && o1.Closed);

        // ---- Order 2: stained shirt : stain -> washer -> rack -> iron -> fold ----
        var o2 = om.SpawnOrder(ClothType.Shirt, true, g.Counter);
        var c2 = o2.Cloth;
        g.Counter.Interact(p);
        g.FixBench.Interact(p);
        g.FixBench.WorkPress(p);
        g.FixBench.WorkHold(p, 3f);
        Check("Stain removed", !c2.IsStained && !c2.IsBroken);
        g.FixBench.Interact(p);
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
        g.FixBench.Interact(p);
        g.FixBench.WorkPress(p);
        g.FixBench.WorkHold(p, GameData.Balance.repairTime + 0.2f);
        Check("Fix Bench fixes the defect", !c3.NeedsRepair && gm.Repairs == 1);
        g.FixBench.Interact(p);
        g.HandWash.Interact(p);
        for (int i = 0; i < 10; i++) g.HandWash.WorkPress(p);
        Check("Repaired sweater continues (hand wash)", c3.State == ClothState.Washed && c3.Stars == 2);
        g.HandWash.Interact(p);

        // ---- Fix Bench: a cloth with a defect AND a stain is mended first, then scrubbed, without picking it up ----
        {
            var oBoth = om.SpawnOrder(ClothType.TShirt, true, g.FixBench);
            var cBoth = oBoth.Cloth;
            cBoth.AddDefect(Defect.Faded, "t");
            int repairsBefore = gm.Repairs;
            Check("Fix Bench takes a cloth with a defect and a stain", cBoth.CurrentStation == g.FixBench && g.FixBench.HasWork);
            Check("Faded + stained: the stain comes first (clean before dyeing)", g.FixBench.Tool == HoldWorkStation.FixTool.Stain);
            g.FixBench.WorkPress(p);
            g.FixBench.WorkHold(p, GameData.Balance.stainRemoveTime + 0.05f);
            Check("Fix Bench scrubs the stain off first (still faded)", !cBoth.IsStained && cBoth.NeedsRepair && g.FixBench.Tool == HoldWorkStation.FixTool.Dye);
            g.FixBench.WorkHold(p, GameData.Balance.repairTime + 0.05f);
            Check("Fix Bench then re-dyes it", !cBoth.NeedsRepair && !g.FixBench.HasWork && cBoth.Stars == 2 && gm.Repairs == repairsBefore + 1);
            g.FixBench.NpcTake(cBoth);
            Destroy(cBoth.gameObject);
            oBoth.Closed = true; om.ActiveOrders.Remove(oBoth);
        }

        // ---- Fix Bench: stacked problems (shrunk + moldy + a stain) are fixed one after another, holding E ----
        {
            var oMany = om.SpawnOrder(ClothType.Sweater, false, g.FixBench);
            var cMany = oMany.Cloth;
            cMany.AddDefect(Defect.Shrunk, "t");
            cMany.AddDefect(Defect.Moldy, "t");
            cMany.MakeDirty();
            var B = GameData.Balance;
            Check("Stacked: shrunk and moldy and stained, the mold comes first (sponge)",
                cMany.DefectCount == 2 && cMany.IsStained && g.FixBench.Tool == HoldWorkStation.FixTool.Mold && cMany.BodySize < 0.9f);
            g.FixBench.WorkPress(p);
            g.FixBench.WorkHold(p, B.repairTime + 0.05f);
            Check("Stacked: mold off, now the stain (before the steam: heat would set it)",
                cMany.DefectCount == 1 && cMany.CurrentDefect == Defect.Shrunk && cMany.IsStained && g.FixBench.Tool == HoldWorkStation.FixTool.Stain);
            g.FixBench.WorkHold(p, B.stainRemoveTime + 0.05f);
            Check("Stacked: stain off, the steamer last", !cMany.IsStained && cMany.NeedsRepair && g.FixBench.Tool == HoldWorkStation.FixTool.Steam && cMany.BodySize < 0.9f);
            g.FixBench.WorkHold(p, B.repairTime + 0.05f);
            Check("Stacked: all fixed (full size again), one star left", !cMany.NeedsRepair && !cMany.IsStained && !g.FixBench.HasWork && cMany.Stars == 1 && Mathf.Approximately(cMany.BodySize, 1f));
            g.FixBench.NpcTake(cMany);
            Destroy(cMany.gameObject);
            oMany.Closed = true; om.ActiveOrders.Remove(oMany);

            // shrunk + singed in the dryer: a shirt is sewn first, then steamed; a knitted sweater is steamed back to
            // size first, then sewn (a patch on the shrunk knit would pull crooked)
            HoldWorkStation.FixTool FirstTool(ClothType type)
            {
                var o = om.SpawnOrder(type, false, g.FixBench);
                o.Cloth.AddDefect(Defect.Shrunk, "t");
                o.Cloth.AddDefect(Defect.Overheated, "t");
                var first = g.FixBench.Tool;
                g.FixBench.NpcTake(o.Cloth);
                Destroy(o.Cloth.gameObject);
                o.Closed = true; om.ActiveOrders.Remove(o);
                return first;
            }
            Check("Shrunk + singed shirt: sewn first", FirstTool(ClothType.Shirt) == HoldWorkStation.FixTool.Sew);
            Check("Shrunk + singed sweater: steamed back to size first", FirstTool(ClothType.Sweater) == HoldWorkStation.FixTool.Steam);
            Check("Shrunk + singed suit: sewn first", FirstTool(ClothType.Suit) == HoldWorkStation.FixTool.Sew);
        }

        // ---- a smoking dryer goes on smoking after its cloth is taken out, then cools down by itself ----
        {
            var boot = FindObjectOfType<GameBootstrap>();
            var dryer = boot != null ? boot.Dryer : null;
            if (dryer != null && dryer.FreeSlotCount() > 0 && !dryer.IsBlocked)
            {
                OrderManager.Instance.SpawnOrder(ClothType.Shirt, false, dryer);
                yield return null;
                dryer.DebugSkip(GameData.Balance.machineOverdue + 0.5f);
                yield return null; yield return null;
                var got = dryer.NpcTakeFinished();
                Check("Took the cloth out of a smoking dryer: it keeps smoking", got != null && dryer.Smoking);
                Check("Nothing can go into it while it smokes", got != null && !dryer.ForcePlace(got));
                for (float t = 0f; t < GameData.Balance.smokeCoolTime + 1f && dryer.Smoking; t += Time.deltaTime) yield return null;
                Check($"It stops smoking by itself after {GameData.Balance.smokeCoolTime:0}s, without catching fire, and can be used again",
                    !dryer.Smoking && !dryer.IsBurning && got != null && dryer.ForcePlace(got));
                if (got != null) { dryer.NpcTake(got); Destroy(got.gameObject); }
            }
            else Check("Smoking dryer test: the dryer is free", false);
        }

        // ---- overclock: a machine runs 4x faster and shoots its finished clothes out of the door ----
        {
            var w = g.WasherB;
            foreach (var c in new List<ClothBase>(w.ClothesHere())) { w.NpcTake(c); Destroy(c.gameObject); }
            var kept = p.IsHolding ? p.Release() : null;
            Vector3 was = p.transform.position;
            var ocCloth = om.SpawnOrder(ClothType.TShirt, false, g.Tables[0]);
            g.Tables[0].NpcTake(ocCloth.Cloth);
            p.Hold(ocCloth.Cloth);
            w.Interact(p);
            var oc = RandomEventManager.Instance.StartOverclock(true, w);
            Check("Overclock: a warning first (winding up, not fast yet)", oc == w && w.OverclockCharging && !w.Overclocked);
            yield return new WaitForSeconds(GameData.Balance.overclockWarn + 0.1f);
            Check("After the warning the machine is overclocked", w.Overclocked);
            Check("Only one overclocked machine at a time", RandomEventManager.Instance.StartOverclock(true) == null);
            // nobody at the door: the cloth flies off and lands on the floor
            p.Teleport((Vector2)w.transform.position + new Vector2(6f, -4f));
            float t0 = Time.time;
            while (w.ClothesHere().GetEnumerator().MoveNext() && Time.time - t0 < GameData.Balance.washerTime) yield return null;
            float ocTook = Time.time - t0;
            Check($"Overclocked: the washer is done in {ocTook:0.0}s (normally {GameData.Balance.washerTime:0}s)", ocTook < GameData.Balance.washerTime / 3f);
            yield return new WaitForSeconds(1f);
            Check("Nobody at the door: the cloth shoots out and lands on the floor", FloorCloth.Count == 1 && ocCloth.Cloth.transform.parent == null);
            var lie = ocCloth.Cloth.transform.position;
            p.Teleport(lie + new Vector3(0.4f, 0f, 0f));
            yield return new WaitForFixedUpdate();
            p.DebugInteract();
            Check("Space next to it picks the cloth up from the floor", p.Held == (IHoldable)ocCloth.Cloth && FloorCloth.Count == 0);
            // someone with free hands at the door catches the next one
            w.Interact(p);
            p.Teleport((Vector2)w.transform.position + new Vector2(0f, -1.1f));
            t0 = Time.time;
            while (w.ClothesHere().GetEnumerator().MoveNext() && Time.time - t0 < GameData.Balance.washerTime) yield return null;
            yield return null;
            Check("Standing at the door with free hands: CATCH! straight into the hands", p.Held == (IHoldable)ocCloth.Cloth && FloorCloth.Count == 0);
            for (float t = 0f; t < GameData.Balance.overclockTime + 1f && w.Overclocked; t += Time.deltaTime) yield return null;
            Check("The overclock wears off", !w.Overclocked);
            var dd = DayConfig.Defaults();
            Check("Days: overclock from Day 2 (and Endless)", !dd[0].overclock && dd[1].overclock && DayConfig.EndlessDefault().overclock);
            var held = p.Release();
            if (held != null) Destroy(held.gameObject);
            if (kept != null) p.Hold(kept);
            p.Teleport(was);
        }

        // ---- new-player help: where a carried cloth goes next ----
        {
            var go = om.SpawnOrder(ClothType.Shirt, false, g.Tables[0]);
            var gc = go.Cloth;
            Check("Guide: a fresh shirt goes to a washer (not the dryer)", GuideArrows.IsTarget(g.WasherA, gc) && !GuideArrows.IsTarget(g.Dryer, gc));
            gc.TryProcess(ProcessStep.MachineWash);
            Check("Guide: a washed shirt goes to the drying rack", g.Rack == null || GuideArrows.IsTarget(g.Rack, gc));
            gc.SetStained(true);
            Check("Guide: a stained cloth goes to the Fix Bench first", GuideArrows.IsTarget(g.FixBench, gc) && !GuideArrows.IsTarget(g.WasherA, gc));
            g.Tables[0].NpcTake(gc);
            Destroy(gc.gameObject);
        }

        // ---- static cling: loose clothes stick to the boss in a chain ----
        {
            var kept = p.IsHolding ? p.Release() : null;
            Vector3 was = p.transform.position;
            var t0 = g.Tables[0];
            foreach (var c in new List<ClothBase>(t0.ClothesHere())) { t0.NpcTake(c); Destroy(c.gameObject); }
            var a1 = om.SpawnOrder(ClothType.TShirt, false, t0);
            var a2 = om.SpawnOrder(ClothType.Shirt, false, t0);
            Check("Static cling starts", RandomEventManager.Instance.StartStatic(true) && StaticCling.Active);
            p.Teleport((Vector2)t0.transform.position + new Vector2(0f, -0.9f));
            for (float t = 0f; t < 1.5f && StaticCling.ChainOf(p).Count < 1; t += Time.deltaTime) yield return null;
            Check($"Walking past a table: its cloth sticks to the boss ({StaticCling.ChainOf(p).Count})", StaticCling.ChainOf(p).Count == 1 && StaticCling.StuckTo(a1.Cloth) == p && !p.IsHolding);
            if (a2.Cloth.CurrentStation != null) a2.Cloth.CurrentStation.NpcTake(a2.Cloth);
            StaticCling.Instance.DebugStick(p, a2.Cloth);
            Check("The order card says where it is: stuck to you", StaticCling.StuckTo(a1.Cloth) == p);
            p.Teleport((Vector2)g.Tables[1].transform.position + new Vector2(0f, -0.9f));
            foreach (var c in new List<ClothBase>(g.Tables[1].ClothesHere())) { g.Tables[1].NpcTake(c); Destroy(c.gameObject); }
            yield return null;
            var first = StaticCling.ChainOf(p)[0];
            p.DebugInteractAt(g.Tables[1]);
            Check("Space at a station feeds the first one in", first.CurrentStation == g.Tables[1] && StaticCling.ChainOf(p).Count == 1 && !p.IsHolding);
            yield return new WaitForSeconds(0.5f);
            Check("The cloth just put down does not snap back at once", StaticCling.ChainOf(p).Count == 1);
            StaticCling.Instance.End();
            yield return new WaitForSeconds(1.2f);
            Check("When it wears off, what still clings drops to the floor", FloorCloth.Count >= 1 && !StaticCling.Active);
            var dd = DayConfig.Defaults();
            Check("Days: static cling on Day 5 (and Endless)", !dd[3].clingy && dd[4].clingy && DayConfig.EndlessDefault().clingy);
            foreach (var o in new[] { a1, a2 }) if (o.Cloth != null) { if (o.Cloth.CurrentStation != null) o.Cloth.CurrentStation.NpcTake(o.Cloth); FloorCloth.PickedUp(o.Cloth); Destroy(o.Cloth.gameObject); }
            if (kept != null) p.Hold(kept);
            p.Teleport(was);
            yield return null;
        }

        // ---- blind steam: every cloth looks like a "?" box for a while ----
        {
            var so = om.SpawnOrder(ClothType.Shirt, false, g.Tables[0]);
            var sc = so.Cloth;
            var body = sc.GetComponent<SpriteRenderer>();
            string normal = body.sprite.name;
            Check("Blind steam starts", RandomEventManager.Instance.StartSteam(true) && BlindSteam.Active);
            yield return null;
            Check("In the steam a cloth is wrapped in a steam puff", body.sprite == PixelArt.Get("steam_puff") || body.sprite == PixelArt.Get("steam_puff_b"));
            Check("Only one steam at a time", !RandomEventManager.Instance.StartSteam(true));
            for (float t = 0f; t < GameData.Balance.steamTime + 1f && BlindSteam.Active; t += Time.deltaTime) yield return null;
            yield return null;
            Check("The steam clears: the cloth looks like itself again", !BlindSteam.Active && body.sprite != PixelArt.Get("steam_puff") && body.sprite != PixelArt.Get("steam_puff_b"));
            var dd = DayConfig.Defaults();
            Check("Days: blind steam from Day 4 (and Endless)", !dd[2].steam && dd[3].steam && DayConfig.EndlessDefault().steam);
            var tn = g.Tables[0].NpcTake(sc);
            if (tn != null) Destroy(sc.gameObject);
        }

        // ---- lavender haze: the controls are reversed for a few seconds ----
        {
            Check("Lavender haze starts", RandomEventManager.Instance.StartLavender(true) && LavenderHaze.Active);
            Check("Only one haze at a time", !RandomEventManager.Instance.StartLavender(true));
            Check("Mirror mode: W walks down, A walks right", LavenderHaze.Apply(Vector2.up) == Vector2.down && LavenderHaze.Apply(Vector2.left) == Vector2.right);
            for (float t = 0f; t < GameData.Balance.lavenderTime + 1f && LavenderHaze.Active; t += Time.deltaTime) yield return null;
            Check("The haze wears off: the controls are normal again", !LavenderHaze.Active && LavenderHaze.Apply(Vector2.up) == Vector2.up);
            yield return new WaitForSeconds(1f);
            Check("The room stops swaying", Camera.main == null || Quaternion.Angle(Camera.main.transform.rotation, Quaternion.identity) < 0.1f);
            var dd = DayConfig.Defaults();
            Check("Days: lavender haze from Day 3 (and Endless)", !dd[1].lavender && dd[2].lavender && DayConfig.EndlessDefault().lavender);
        }

        // ---- foam: a running washer foams over, the floor in front of it is slippery for a while ----
        {
            FoamBurst.DebugClearAll();
            var foam = RandomEventManager.Instance.SpawnFoam(true);
            Check("A washer foams over", foam != null && FoamBurst.AnyActive);
            Check("Only one foam patch at a time", RandomEventManager.Instance.SpawnFoam(true) == null);
            Vector2 mid = foam.transform.position;
            yield return null;
            Check("Warning first: the washer bubbles, the floor is not slippery yet", foam.Warning && FoamBurst.SlipAt(mid) == 0f);
            yield return new WaitForSeconds(GameData.Balance.foamWarning + 1.1f); // the warning, then it spreads
            Check("After the warning the foam is out", !foam.Warning);
            Check("The floor in front of the washer is slippery, far away it is not",
                FoamBurst.SlipAt(mid) > 0f && FoamBurst.SlipAt(mid + new Vector2(0f, -6f)) == 0f);
            Vector3 was = p.transform.position;
            // off the foam the boss stops at once; on it they keep sliding
            p.Teleport(mid + new Vector2(0f, -6f));
            yield return new WaitForFixedUpdate();
            p.DebugPush(Vector2.right * 5f);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            float dry = p.DebugSpeed;
            p.Teleport(mid + new Vector2(-1f, 0f));
            yield return new WaitForFixedUpdate();
            p.DebugPush(Vector2.right * 5f);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            float wet = p.DebugSpeed;
            Check($"On the foam the boss keeps sliding with no key held ({wet:0.0} vs {dry:0.0} on a dry floor)", p.Slipping && wet > 3f && dry < 0.1f);
            Check("A slide that hits nothing is just a slide (not dizzy)", !p.Stunned);
            // sliding fast into the washer behind the foam: knocked dizzy, stars round the head, then back to normal
            p.Teleport(mid);
            yield return new WaitForFixedUpdate();
            bool dizzy = false;
            for (float t = 0f; t < 1.5f && !dizzy; t += Time.fixedDeltaTime)
            {
                if (!p.Stunned) p.DebugPush(Vector2.up * 8f);
                yield return new WaitForFixedUpdate();
                dizzy = p.Stunned;
            }
            Check("Sliding on the foam into the washer knocks the boss dizzy", dizzy);
            if (dizzy) yield return ShotNow("foam_dizzy.png");
            for (float t = 0f; t < GameData.Balance.foamStunTime + 1f && p.Stunned; t += Time.deltaTime) yield return null;
            Check("The dizziness wears off", !p.Stunned);
            p.DebugPush(Vector2.zero);
            p.Teleport(was);
            float startDist = foam.MeanDrainDistance;
            int startBlobs = foam.BlobsLeft;
            yield return new WaitForSeconds(6f);
            Check($"The foam creeps to the floor drain ({startDist:0.0} -> {(foam != null ? foam.MeanDrainDistance : 0f):0.0} away)",
                foam == null || foam.MeanDrainDistance < startDist - 0.5f);
            float tt = 0f;
            for (; tt < GameData.Balance.foamTime + 2f && FoamBurst.AnyActive; tt += Time.deltaTime) yield return null;
            Check($"All {startBlobs} clumps run down the drain and the foam is gone ({tt + 7.1f:0}s in all)",
                !FoamBurst.AnyActive && FoamBurst.SlipAt(mid) == 0f && tt < GameData.Balance.foamTime);
            var dd = DayConfig.Defaults();
            Check("Days: foam from Day 3 (and Endless)", !dd[1].foam && dd[2].foam && DayConfig.EndlessDefault().foam);
        }

        // ---- focus time: everything stands still for a few seconds, only the players move (slowly) ----
        {
            var w = g.WasherB;
            foreach (var c in new List<ClothBase>(w.ClothesHere())) { w.NpcTake(c); Destroy(c.gameObject); }
            var fo = om.SpawnOrder(ClothType.TShirt, false, g.Tables[0]);
            g.Tables[0].NpcTake(fo.Cloth);
            var kept = p.IsHolding ? p.Release() : null;
            p.Hold(fo.Cloth);
            w.Interact(p);
            yield return new WaitForSeconds(0.3f);
            var waiting = om.SpawnOrder(ClothType.Shirt, false);
            Check("Focus time starts (time stands still)", RandomEventManager.Instance.StartFocus(true) && FocusTime.Active);
            Check("Focus time can't stack", !RandomEventManager.Instance.StartFocus(true));
            float wash = w.RunProgress, clock = gm.GameTime, orderLeft = fo.TimeLeft, queue = waiting.QueueLeft;
            yield return new WaitForSeconds(1f);
            Check("Focus time: the washer, the shop clock, the order and the queue all wait",
                Mathf.Abs(w.RunProgress - wash) < 0.001f && Mathf.Abs(gm.GameTime - clock) < 0.001f
                && Mathf.Abs(fo.TimeLeft - orderLeft) < 0.001f && Mathf.Abs(waiting.QueueLeft - queue) < 0.001f && !w.Animating);
            Check("Focus time: the boss moves slowly", Mathf.Approximately(p.SpeedMultiplier, GameData.Balance.focusPlayerSpeed));
            for (float t = 0f; t < GameData.Balance.focusTime + 1f && FocusTime.Active; t += Time.deltaTime) yield return null;
            Check("Focus time ends by itself, the boss walks normally again", !FocusTime.Active && Mathf.Approximately(p.SpeedMultiplier, 1f));
            wash = w.RunProgress; clock = gm.GameTime;
            yield return new WaitForSeconds(0.4f);
            Check("Afterwards everything runs again", w.RunProgress > wash && gm.GameTime < clock);
            w.NpcTake(fo.Cloth); Destroy(fo.Cloth.gameObject); fo.Closed = true; om.ActiveOrders.Remove(fo);
            waiting.QueueLeft = 0.01f; // the waiting customer leaves (as one who gave up)
            yield return null; yield return null;
            if (kept != null) p.Hold(kept);
            var dd = DayConfig.Defaults();
            Check("Days: focus time from Day 2 (and Endless), not on Day 1",
                !dd[0].focus && dd[1].focus && dd[4].focus && DayConfig.EndlessDefault().focus);
        }

        // ---- a stain scrubbed off, then a new one: it is drawn whole again (not the last speck of the old one) ----
        {
            var so = om.SpawnOrder(ClothType.TShirt, true, g.Tables[0]);
            var sc = so.Cloth;
            sc.SetStainFade(1f);                       // scrubbed down to the last speck
            sc.TryProcess(ProcessStep.StainRemoval);   // clean
            sc.MakeDirty();                            // the kid smears it again
            Check("A new stain on a cloth that was scrubbed before is drawn whole", sc.IsStained && sc.StainFrameIndex == 0);
            sc.SetStainFade(0.8f);
            g.Tables[0].NpcTake(sc);
            var other = g.Tables.Find(t => t != null && t != g.Tables[0] && t.FreeSlotCount() > 0);
            bool placed = other != null && other.ForcePlace(sc);
            Check("A half-scrubbed stain taken off the bench is drawn whole again", placed && sc.StainFrameIndex == 0);
            if (sc.CurrentStation != null) sc.CurrentStation.NpcTake(sc);
            Destroy(sc.gameObject); so.Closed = true; om.ActiveOrders.Remove(so);
        }

        // ---- power cut: the workshop machines stop until the breaker is switched back on ----
        {
            var w = g.WasherB;
            foreach (var c in new List<ClothBase>(w.ClothesHere())) { w.NpcTake(c); Destroy(c.gameObject); }
            var po = om.SpawnOrder(ClothType.TShirt, false, g.Tables[0]);
            g.Tables[0].NpcTake(po.Cloth);
            var kept = p.IsHolding ? p.Release() : null; // the player's own item, given back after
            p.Hold(po.Cloth);
            w.Interact(p);
            yield return new WaitForSeconds(0.3f);
            Check("The breaker trips: power out in the workshop", w.IsRunning && RandomEventManager.Instance.CutPower(true) && PowerCut.Out);
            float before = w.RunProgress;
            yield return new WaitForSeconds(1f);
            Check($"Power out: the running washer stops where it is ({before:0.00} -> {w.RunProgress:0.00})", Mathf.Abs(w.RunProgress - before) < 0.001f && w.NoPower && !w.Animating);
            Check("Power out: another cut can't stack on it", !RandomEventManager.Instance.CutPower(true));
            float held = 0f;
            g.Breaker.WorkHold(p, 0.3f); held += 0.3f;
            for (int i = 0; i < 60 && PowerCut.Out; i++) yield return null; // let go for a moment: it springs back
            Check("Letting go of the breaker halfway: still no power", PowerCut.Out);
            held = 0f;
            for (int i = 0; i < 200 && PowerCut.Out; i++) { g.Breaker.WorkHold(p, 0.05f); held += 0.05f; yield return null; }
            Check($"Holding E at the breaker box switches the power back on ({held:0.00}s)", !PowerCut.Out && held <= GameData.Balance.breakerTime * 1.5f);
            before = w.RunProgress;
            yield return new WaitForSeconds(0.5f);
            Check("Power back: the washer carries on", w.RunProgress > before && w.Animating);
            w.NpcTake(po.Cloth); Destroy(po.Cloth.gameObject); po.Closed = true; om.ActiveOrders.Remove(po);
            if (kept != null) p.Hold(kept);
            var dd = DayConfig.Defaults();
            Check("Days: power cuts from Day 4 (and Endless), the breaker box only on those days",
                !dd[2].power && dd[3].power && dd[4].power && DayConfig.EndlessDefault().power
                && !GameBootstrap.StationsFor(dd[2]).Breaker && GameBootstrap.StationsFor(dd[3]).Breaker);
        }

        {
            var cases = new (Defect d, HoldWorkStation.FixTool tool)[]
            {
                (Defect.SetStain, HoldWorkStation.FixTool.Stain), (Defect.Moldy, HoldWorkStation.FixTool.Mold),
                (Defect.Burnt, HoldWorkStation.FixTool.Sew), (Defect.Overheated, HoldWorkStation.FixTool.Sew),
                (Defect.Wrinkled, HoldWorkStation.FixTool.Steam), (Defect.Shrunk, HoldWorkStation.FixTool.Steam),
                (Defect.Faded, HoldWorkStation.FixTool.Dye),
            };
            bool toolsOk = true, fixedOk = true, shrunkOk = true;
            foreach (var k in cases)
            {
                var o = om.SpawnOrder(ClothType.TShirt, k.d == Defect.SetStain, g.FixBench);
                var c = o.Cloth;
                c.AddDefect(k.d, "t");
                if (g.FixBench.Tool != k.tool) { toolsOk = false; Debug.Log($"[PLAYTEST] tool for {k.d}: {g.FixBench.Tool}"); }
                if (k.d == Defect.Shrunk && !(c.BodySize < 0.9f)) shrunkOk = false;
                g.FixBench.WorkPress(p);
                g.FixBench.WorkHold(p, GameData.Balance.repairTime + 0.05f);
                if (c.NeedsRepair || c.IsStained || g.FixBench.HasWork) fixedOk = false;
                if (k.d == Defect.Shrunk && !Mathf.Approximately(c.BodySize, 1f)) shrunkOk = false;
                g.FixBench.NpcTake(c);
                Destroy(c.gameObject);
                o.Closed = true; om.ActiveOrders.Remove(o);
            }
            Check("Fix Bench picks the right tool for each problem (spray, sponge, needle, steamer, dye)", toolsOk);
            Check("Fix Bench fixes every kind of defect", fixedOk);
            Check("A shrunk cloth is drawn smaller until it is steamed back", shrunkOk);
        }

        // ---- Swap: hands <-> table ----
        var o4 = om.SpawnOrder(ClothType.TShirt, false, g.Tables[1]);
        g.Tables[1].Interact(p);
        Check("Swap held cloth with the one on a full table", p.Held == (IHoldable)o4.Cloth && c3.CurrentStation == g.Tables[1]);
        g.Tables[0].Interact(p); // park the T-shirt

        // ---- Overdue: leave a T-shirt in the washer -> defect, not ruined ----
        var o5 = om.SpawnOrder(ClothType.TShirt, false, g.WasherA);
        var c5 = o5.Cloth;
        yield return WaitUntilDone(() => g.WasherA.HasFinishedCloth, 30f);
        Check("Finished machine: no warning yet", !g.WasherA.IsWarning);
        g.WasherA.DebugSkip(GameData.Balance.machineOverdue - GameData.Balance.machineWarnTime + 1f);
        yield return null; yield return null;
        Check("Finished machine warns before the overdue hit", g.WasherA.IsWarning && !c5.NeedsRepair);
        yield return WaitUntilDone(() => c5.NeedsRepair || c5.IsBroken, 60f);
        Check("Warning ends with the overdue hit", !g.WasherA.IsWarning);
        Check("Cloth left in washer gets moldy (defect)", c5.CurrentDefect == Defect.Moldy && !c5.IsBroken);
        g.WasherA.Interact(p);
        g.FixBench.Interact(p);
        Check("A washer never catches fire (it only goes moldy)", !g.WasherA.IsBurning && !g.WasherA.NextHitIsFire);

        // ---- Left longer it gets worse: a second mold hit in a washer; the dryer smokes, then catches fire ----
        {
            var B = GameData.Balance;
            var oMold = om.SpawnOrder(ClothType.TShirt, false, g.WasherB);
            var cMold = oMold.Cloth;
            g.WasherB.DebugSkip(B.machineOverdue - 0.05f);
            yield return new WaitForSeconds(0.3f);
            Check("Overdue washer: moldy, -1 star", cMold.CurrentDefect == Defect.Moldy && cMold.Stars == ClothBase.MaxStars - 1);
            g.WasherB.DebugSkip(B.overdueSecondHit - 0.05f);
            yield return new WaitForSeconds(0.3f);
            Check("Second hit in the washer: another star, still no fire", cMold.Stars == ClothBase.MaxStars - 2 && !g.WasherB.IsBurning);
            g.WasherB.Interact(p);
            if (p.Held == (IHoldable)cMold) { p.Release(); Destroy(cMold.gameObject); }

            // a sweater in the washer: shrunk (wrong step); left in there it also goes moldy - both stay on it
            var oStack = om.SpawnOrder(ClothType.Sweater, false, g.WasherB);
            var cStack = oStack.Cloth;
            g.WasherB.DebugSkip(0f);
            yield return null; yield return null;
            Check("Sweater in the washer: shrunk", cStack.CurrentDefect == Defect.Shrunk && cStack.Stars == ClothBase.MaxStars - 1);
            g.WasherB.DebugSkip(B.machineOverdue - 0.05f);
            yield return new WaitForSeconds(0.3f);
            Check("Left in the washer it also goes moldy: the defects stack (shrunk is kept)",
                cStack.DefectCount == 2 && cStack.HasDefect(Defect.Shrunk) && cStack.LastDefect == Defect.Moldy && cStack.CurrentDefect == Defect.Moldy && cStack.Stars == 1 && !cStack.IsBroken);
            g.WasherB.Interact(p);
            if (p.Held == (IHoldable)cStack) { p.Release(); Destroy(cStack.gameObject); }
            oStack.Closed = true; om.ActiveOrders.Remove(oStack);

            var oFire = om.SpawnOrder(ClothType.TShirt, false, g.Dryer);
            var cFire = oFire.Cloth;
            cFire.Wash(WashMethod.MachineWash, null); // washed: the dryer is its right next step
            g.Dryer.DebugSkip(0f);
            yield return null; yield return null;
            g.Dryer.DebugSkip(B.machineOverdue - 0.05f);
            yield return new WaitForSeconds(0.3f);
            Check("Overdue dryer: overheated, smoking, not burning yet", cFire.CurrentDefect == Defect.Overheated && !g.Dryer.IsBurning && g.Dryer.NextHitIsFire);
            g.Dryer.DebugSkip(B.overdueSecondHit - 0.05f);
            yield return new WaitForSeconds(0.3f);
            Check("Dryer left far too long catches fire and ruins the cloth", g.Dryer.IsBurning && cFire.IsBroken);
            Check("Nobody can take from a burning machine", g.Dryer.NpcTake(cFire) == null);
            Check("The fire spreads to the nearest machine", g.Dryer.Fire.DebugSpreadNow() && StationFire.BurningCount == 2 && (g.WasherB.IsBurning || g.DryCleaner.IsBurning));
            var second = g.WasherB.IsBurning ? g.WasherB : g.DryCleaner;
            g.ExtStand.Interact(p);
            Check("Extinguisher taken from its stand", p.Held is FireExtinguisher && !g.ExtStand.HasExtinguisher);
            g.Tables[0].Interact(p);
            Check("The extinguisher can't be put on a table", p.Held is FireExtinguisher);
            float sprayed = 0f;
            while (g.Dryer.IsBurning && sprayed < 5f) { g.Dryer.Fire.Spray(Time.deltaTime, p.transform.position); sprayed += Time.deltaTime; yield return null; }
            Check($"Spraying puts the fire out (took {sprayed:0.0}s), then it cools down", !g.Dryer.IsBurning && g.Dryer.IsCooling && sprayed >= B.extinguishTime - 0.1f);
            Check($"Cooling: it counts down from {B.fireCoolTime}s ({g.Dryer.CoolLeft:0.0}s left)", g.Dryer.CoolLeft > 0f && g.Dryer.CoolLeft <= B.fireCoolTime);
            while (second.IsBurning) { second.Fire.Spray(0.05f, p.transform.position); yield return null; }
            yield return WaitUntilDone(() => !g.Dryer.IsBlocked && !second.IsBlocked, B.fireCoolTime + 3f);
            Check("Cooled down: usable again", !g.Dryer.IsBlocked && !second.IsBlocked);
            g.ExtStand.Interact(p);
            Check("Extinguisher hung back", g.ExtStand.HasExtinguisher && !p.IsHolding);
            g.Dryer.Interact(p);
            if (p.Held == (IHoldable)cFire) { p.Release(); Destroy(cFire.gameObject); }
        }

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
        // a customer walking in or out right then holds it open a little longer
        for (float t = 0f; t < 4f && g.StreetDoor.IsOpen; t += Time.deltaTime) yield return null;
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


        // ---- VIP ----
        var vip = om.SpawnOrder(null, null, null, true);
        Check("VIP order pays double", vip != null && vip.Vip && OrderManager.Payout(vip, vip.Cloth, out _) == vip.Cloth.Profit * 2);

        // ---- Shop ----
        gm.Cash += 2000;
        var shop = ShopManager.Instance;
        Check("Shop: hire runner", shop.Buy(0) && shop.Staff.Count == 1);
        Check("Shop: extra washer", shop.Buy(2) && g.WasherC != null);
        Check("Shop: coffee corner adds patience", shop.Buy(3) && om.PatienceBonus > 0f);
        Check("Shop: can't buy the same washer twice", !shop.Buy(2));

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

        // ---- On-time streak: each on-time delivery in a row tips +10% more (max +50%); late / ruined resets it ----
        {
            var B = GameData.Balance;
            ClothBase FinishedTShirt(out Order ord)
            {
                Station free = null;
                foreach (var t in g.Tables) if (t != null && t.HasFreeSlot()) { free = t; break; }
                ord = om.SpawnOrder(ClothType.TShirt, false, free ?? (Station)g.FoldTable);
                var c = ord.Cloth;
                c.TryProcess(ProcessStep.MachineWash); c.TryProcess(ProcessStep.MachineDry); c.TryProcess(ProcessStep.Fold);
                return c;
            }
            om.DebugSetStreak(0);
            bool tipsRight = true;
            string log = "";
            for (int k = 1; k <= 6; k++)
            {
                var c = FinishedTShirt(out var ord);
                if (c.CurrentStation != null) c.CurrentStation.NpcTake(c);
                int pay = OrderManager.Payout(ord, c, out _);
                int expectTip = Mathf.RoundToInt(pay * Mathf.Min(k, B.tipStreakMax) * B.tipPerStreak);
                int before = gm.Cash;
                om.Deliver(c, g.PickupCounter.transform.position);
                int got = gm.Cash - before;
                log += $" {k}:{got - pay}";
                if (got != pay + expectTip || om.Streak != k) tipsRight = false;
                yield return null;
            }
            Check($"Streak tips +10% per on-time delivery, max +50% (tips{log})", tipsRight && om.Streak == 6);
            var late = FinishedTShirt(out var lateOrd);
            if (late.CurrentStation != null) late.CurrentStation.NpcTake(late);
            lateOrd.Late = true;
            int latePay = OrderManager.Payout(lateOrd, late, out _);
            int beforeLate = gm.Cash;
            om.Deliver(late, g.PickupCounter.transform.position);
            Check("A late delivery: no tip, the streak is lost", gm.Cash - beforeLate == latePay && om.Streak == 0);
            om.DebugSetStreak(2);
            var burn = om.SpawnOrder(ClothType.TShirt, false, g.Tables[2] == g.FrontTable ? g.Tables[1] : g.Tables[2]);
            burn.Cloth.Break("test");
            Check("A ruined cloth breaks the streak", om.Streak == 0 && gm.BestStreak >= 6 && gm.TipsEarned > 0);
            if (burn.Cloth != null && burn.Cloth.CurrentStation != null) { burn.Cloth.CurrentStation.NpcTake(burn.Cloth); Destroy(burn.Cloth.gameObject); }
            om.DebugSetStreak(0);
        }

        // ---- Bags: the Pack station uses one per order, holding E there opens a new pack ----
        {
            if (p.IsHolding) { var junk = p.Release(); Destroy(((MonoBehaviour)junk).gameObject); }
            HoldWorkStation.DebugInfiniteBags = false;
            var pack = g.FoldTable;
            pack.DebugSetBags(2);
            IEnumerator PackIt(ClothBase c)
            {
                if (c.CurrentStation != null) c.CurrentStation.NpcTake(c);
                pack.ForcePlace(c);
                for (int i = 0; i < 300 && c.CurrentStation == pack; i++) { pack.WorkHold(p, 0.05f); yield return null; }
            }
            void ReadyBag(ClothBase c)
            {
                if (c.IsStained) c.TryProcess(ProcessStep.StainRemoval);
                var proc = c.GetProcedure();
                for (int i = c.StepIndex; i < proc.Length && proc[i] != ProcessStep.Fold; i++) c.TryProcess(proc[i]);
            }
            var b1 = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
            ReadyBag(b1.Cloth);
            for (int i = 0; i < 300 && !b1.Cloth.IsFinished; i++) { pack.WorkHold(p, 0.05f); yield return null; }
            Check($"Packing a finished cloth uses a bag (2 -> {pack.BagStock})", b1.Cloth.IsFinished && pack.BagStock == 1);
            pack.NpcTake(b1.Cloth);
            var b2 = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
            b2.Cloth.Break("test");
            for (int i = 0; i < 300 && !b2.Cloth.ReturnBagged; i++) { pack.WorkHold(p, 0.05f); yield return null; }
            Check($"Bagging a ruined cloth to go back uses a bag too (-> {pack.BagStock})", b2.Cloth.ReturnBagged && pack.BagStock == 0 && pack.OutOfBags);
            pack.NpcTake(b2.Cloth);
            var b3 = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable);
            ReadyBag(b3.Cloth);
            Check("Out of bags: the cloth isn't packed (the Folder stops too, it never pays for bags)", !pack.HasWork && b3.Cloth.CurrentStation == pack && !b3.Cloth.IsFinished);

            // out of bags: holding E opens a new pack, for its price
            Check("Out of bags: the player can open a new pack here", pack.WantsWork(p));
            int cash0 = gm.Cash;
            for (int i = 0; i < 300 && pack.BagStock == 0; i++) { pack.WorkHold(p, 0.05f); yield return null; }
            Check($"Holding E opens a new pack: {pack.BagStock}/{GameData.Balance.bagMax} bags, ${cash0 - gm.Cash} paid",
                pack.BagStock == GameData.Balance.bagMax && cash0 - gm.Cash == GameData.Balance.bagPackCost);
            Check("...and packing goes on", pack.WantsWork(p) && pack.HasWork);
            pack.NpcTake(b3.Cloth);
            Check("Plenty of bags left: holding E at an empty Pack does nothing", !pack.WantsWork(p));
            pack.DebugSetBags(GameData.Balance.bagLowWarn);
            Check("Low on bags: a new pack can be opened early (nothing on the table)", pack.WantsWork(p));
            pack.DebugSetBags(GameData.Balance.bagMax);
            pack.ForcePlace(b3.Cloth);

            // an order of 2: only its first cloth takes a bag, the second goes into the same bag on the rack
            pack.NpcTake(b3.Cloth);
            var m = om.SpawnOrder(ClothType.TShirt, false, g.FoldTable, false, 2);
            int before = pack.BagStock;
            foreach (var c in m.Items) { ReadyBag(c); yield return PackIt(c); }
            Check($"An order of 2 clothes uses one bag ({before} -> {pack.BagStock})", pack.BagStock == before - 1 && m.Items[1].BagCarrier == m.Items[0]);

            foreach (var o in new[] { b1, b2, b3, m })
            {
                foreach (var c in o.Items) if (c != null) { if (c.CurrentStation != null) c.CurrentStation.NpcTake(c); Destroy(c.gameObject); }
                o.Closed = true;
                om.ActiveOrders.Remove(o);
            }
            HoldWorkStation.DebugInfiniteBags = true;
        }

        // ---- Orders of several clothes: each is packed at Pack into one bag on the Bag Hooks, delivered together ----
        {
            if (p.IsHolding) { var junk = p.Release(); Destroy(junk.gameObject); }
            Station FreeTable() { foreach (var t in g.Tables) if (t != null && t.Room == Room.Back && t.FreeSlotCount() >= 1) return t; return g.FrontTable; }
            void ReadyToPack(ClothBase c)
            {
                if (c.IsStained) c.TryProcess(ProcessStep.StainRemoval);
                var proc = c.GetProcedure();
                for (int i = c.StepIndex; i < proc.Length && proc[i] != ProcessStep.Fold; i++) c.TryProcess(proc[i]);
            }
            IEnumerator Pack(ClothBase c)
            {
                if (c.CurrentStation != null) c.CurrentStation.NpcTake(c);
                g.FoldTable.ForcePlace(c);
                for (int i = 0; i < 300 && c.CurrentStation == g.FoldTable; i++) { g.FoldTable.WorkHold(p, 0.05f); yield return null; }
            }
            void ClearPickup()
            {
                foreach (var c in new List<ClothBase>(g.PickupCounter.ClothesHere())) { g.PickupCounter.NpcTake(c); if (c.Order != null) om.Pickups.Remove(c.Order); Destroy(c.gameObject); }
            }
            var rack = g.BagRack;
            var mo = om.SpawnOrder(ClothType.TShirt, false, FreeTable(), false, 3);
            Check("An order of 3 clothes: 3 items, all tagged with the order", mo.Items.Count == 3 && mo.Items.TrueForAll(c => c.MultiOrder && c.Order == mo));
            ReadyToPack(mo.Items[0]);
            yield return Pack(mo.Items[0]);
            Check("First packed cloth hangs on the Bag Hooks in an open bag (1/3)", rack.PackedOf(mo) == 1 && mo.Items[0].CurrentStation == rack);
            rack.Interact(p);
            Check("An incomplete bag can't be taken from the rack", !p.IsHolding);
            mo.Items[1].Break("test");
            yield return Pack(mo.Items[1]);
            Check("A ruined cloth of the order is bagged into the same bag (2/3)", rack.PackedOf(mo) == 2 && mo.Items[1].BagCarrier == mo.Items[0]);
            ReadyToPack(mo.Items[2]);
            yield return Pack(mo.Items[2]);
            var bag = mo.Items[0];
            Check("Last cloth in: the bag is complete", bag.BundleComplete && bag.BundleCount == 3);
            rack.Interact(p);
            Check("The complete bag can be taken", p.Held == (IHoldable)bag);
            int expectPay = OrderManager.Payout(mo, mo.Items[0], out _) + OrderManager.Payout(mo, mo.Items[2], out _);
            int expectCharge = OrderManager.ReturnCharge(mo.Items[1]);
            int before = gm.Cash;
            om.DebugSetStreak(2);
            ClearPickup();
            g.PickupCounter.Interact(p);
            Check($"Mixed bag: the 2 done clothes paid now (${gm.Cash - before} vs ${expectPay}), no bonus, the customer gets ${expectCharge} back on collection, streak lost",
                gm.Cash - before == expectPay && bag.ReturnCharge == expectCharge && mo.Closed && bag.AwaitingPickup && om.Streak == 0);

            var mo2 = om.SpawnOrder(ClothType.TShirt, false, FreeTable(), false, 2);
            foreach (var c in mo2.Items) { ReadyToPack(c); yield return Pack(c); }
            rack.Interact(p);
            var bag2 = p.Held as ClothBase;
            int sum2 = 0;
            foreach (var c in mo2.Items) sum2 += OrderManager.Payout(mo2, c, out _);
            int pay2 = Mathf.RoundToInt(sum2 * (1f + GameData.Balance.twoClothBonus));
            int tip2 = Mathf.RoundToInt(pay2 * OrderManager.TipRate(1));
            before = gm.Cash;
            ClearPickup();
            g.PickupCounter.Interact(p);
            Check($"All done: +10% for 2 clothes and the streak tip (${gm.Cash - before} vs ${pay2 + tip2})", bag2 != null && gm.Cash - before == pay2 + tip2 && om.Streak == 1);

            // an order of one never goes to the rack
            var single = om.SpawnOrder(ClothType.TShirt, false, FreeTable(), false, 1);
            ReadyToPack(single.Items[0]);
            if (single.Items[0].CurrentStation != null) single.Items[0].CurrentStation.NpcTake(single.Items[0]);
            g.FoldTable.ForcePlace(single.Items[0]);
            for (int i = 0; i < 300 && !single.Items[0].IsFinished; i++) { g.FoldTable.WorkHold(p, 0.05f); yield return null; }
            Check("An order of one: packed, it stays on Pack for the Pickup counter (not the Bag Hooks)",
                single.Items[0].IsFinished && single.Items[0].CurrentStation == g.FoldTable && rack.PackedOf(single) == 0);
            g.FoldTable.NpcTake(single.Items[0]); Destroy(single.Items[0].gameObject);
            single.Closed = true; om.ActiveOrders.Remove(single);

            // three orders open on the rack: a fourth is still packed, its bag waits on Pack to be hung by hand
            var open = new List<Order>();
            for (int k = 0; k < 3; k++)
            {
                var ok = om.SpawnOrder(ClothType.TShirt, false, FreeTable(), false, 2);
                open.Add(ok);
                ReadyToPack(ok.Items[0]);
                yield return Pack(ok.Items[0]);
            }
            var fourth = om.SpawnOrder(ClothType.TShirt, false, FreeTable(), false, 2);
            ReadyToPack(fourth.Items[0]);
            if (fourth.Items[0].CurrentStation != null) fourth.Items[0].CurrentStation.NpcTake(fourth.Items[0]);
            g.FoldTable.ForcePlace(fourth.Items[0]);
            Check("Bag Hooks full (3 open bags): Pack still packs a cloth of a 4th order", g.FoldTable.WantsWork(p) && !rack.CanTake(fourth.Items[0]));
            for (int i = 0; i < 300 && !fourth.Items[0].IsFinished; i++) { g.FoldTable.WorkHold(p, 0.05f); yield return null; }
            Check("Rack full: the packed bag waits on Pack", fourth.Items[0].IsFinished && fourth.Items[0].CurrentStation == g.FoldTable);
            g.FoldTable.Interact(p);
            Check("The waiting bag can be picked up", p.Held == (IHoldable)fourth.Items[0]);
            rack.Interact(p);
            Check("Rack still full: hanging it is refused", p.Held == (IHoldable)fourth.Items[0]);
            // a hook frees up (an order's bag leaves the rack)
            var gone = open[0].Items[0];
            rack.NpcTake(gone); Destroy(gone.gameObject);
            open[0].Closed = true; om.ActiveOrders.Remove(open[0]); open.RemoveAt(0);
            rack.Interact(p);
            Check("A hook is free: the bag is hung on the rack by hand (1/2)", !p.IsHolding && rack.PackedOf(fourth) == 1);
            // clean up
            open.Add(fourth);
            foreach (var oo in open)
            {
                foreach (var c in oo.Items) if (c != null && c.CurrentStation != null) c.CurrentStation.NpcTake(c);
                foreach (var c in oo.Items) if (c != null) Destroy(c.gameObject);
                oo.Closed = true;
                om.ActiveOrders.Remove(oo);
            }
            om.DebugSetStreak(0);
        }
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

        // ---- Two players on one keyboard ----
        {
            if (p.IsHolding) { var junk = p.Release(); Destroy(((MonoBehaviour)junk).gameObject); }
            if (RoomManager.RoomOf(p.transform.position) != Room.Back) RoomManager.Instance.Transit(p);
            var p2 = PlayerController.Spawn(1, (Vector2)p.transform.position + new Vector2(1.2f, 0f));
            yield return null;
            Check("P2 joins: two players, P1 stays PlayerController.Instance", PlayerController.TwoPlayers && PlayerController.Instance == p && p2.Index == 1 && p2.Label == "P2");

            // each has their own hands
            var t1 = g.Tables.Find(t => t != null && t.Room == Room.Back && t.FreeSlotCount() > 0);
            var two1 = om.SpawnOrder(ClothType.TShirt, false, t1);
            var t2 = g.Tables.Find(t => t != null && t.Room == Room.Back && t.FreeSlotCount() > 0);
            var two2 = om.SpawnOrder(ClothType.Shirt, false, t2);
            p.Use(t1);
            p2.Use(t2);
            Check("Both players pick up a cloth of their own", p.Held is ClothBase ca && p2.Held is ClothBase cb && ca != cb);
            Check("The HUD knows who holds what", PlayerController.HolderOf(p2.Held) == p2 && PlayerController.HolderOf(p.Held) == p);

            // P2 walks with its own input; P1 stays
            Vector2 p1At = p.transform.position, p2At = p2.transform.position;
            p2.ScriptedInput = Vector2.down;
            yield return new WaitForSeconds(0.3f);
            p2.ScriptedInput = Vector2.zero;
            yield return null;
            Check("P2 moves on its own input, P1 does not move", Vector2.Distance(p2.transform.position, p2At) > 0.5f && Vector2.Distance(p.transform.position, p1At) < 0.05f);

            // camera: one room for both, both rooms when apart
            p2.Teleport(RoomManager.BackArrive + new Vector2(3f, 1f));
            p.Teleport(RoomManager.BackArrive + new Vector2(-3f, 1f));
            yield return null; yield return null;
            Check("Two players, both in the workshop: the camera still shows both rooms", RoomManager.Instance.BothRooms);
            p2.Teleport(RoomManager.FrontArrive + new Vector2(3f, -1f));
            yield return null; yield return null;
            Check("Apart (P1 workshop, P2 front desk): both rooms", RoomManager.Instance.BothRooms);

            // star goals x1.8 with two players
            GameData.FreePlay = false; GameData.DayIndex = 0;
            int one1 = GameData.Day.OneStar;
            GameData.Players = 2;
            int one2 = GameData.Day.OneStar;
            GameData.Players = 1; GameData.FreePlay = true;
            Check($"Two players: star goals x1.8 (${one1} -> ${one2})", one2 == Mathf.FloorToInt(one1 * 1.8f / 10f + 0.5f) * 10 && one2 > one1);

            foreach (var o in new[] { two1, two2 })
            {
                foreach (var c in o.Items) if (c != null) Destroy(c.gameObject);
                o.Closed = true; om.ActiveOrders.Remove(o);
            }
            p.Release(); p2.Release();
            Destroy(p2.gameObject);
            yield return null;
            yield return null;
            Check("P2 leaves: one player again, the camera back on P1's room", !PlayerController.TwoPlayers && PlayerController.Instance == p && !RoomManager.Instance.BothRooms);
        }

        // ---- Days: 1 - 3 stars on what the shop earned, the next day opens with a star ----
        {
            GameData.FreePlay = false;
            var days = GameData.Balance.days;
            Check($"{days.Count} days, longer star goals each day", days.Count == 5 && days[4].oneStar > days[0].oneStar);
            GameData.DayIndex = 0;
            Check("Day 1: T-shirts (and shirts later), no sweaters or suits",
                om.IsUnlocked(ClothType.TShirt) && !om.IsUnlocked(ClothType.Sweater) && !om.IsUnlocked(ClothType.Suit));
            Check("Day 1: no kids, no VIPs, no orders of several clothes",
                !GameData.Day.Allows(RandomEventManager.EventKind.Kid) && !GameData.Day.Allows(RandomEventManager.EventKind.Vip) && GameData.Day.twoClothFrom < 0f);
            GameData.DayIndex = 2;
            Check("Day 3: suits come (dry cleaner), VIPs too",
                om.IsUnlocked(ClothType.Suit) && GameData.Day.Allows(RandomEventManager.EventKind.Vip));
            // each day builds only the stations it needs
            var s1 = GameBootstrap.StationsFor(days[0]);
            var s2 = GameBootstrap.StationsFor(days[1]);
            var s3 = GameBootstrap.StationsFor(days[2]);
            var s4 = GameBootstrap.StationsFor(days[3]);
            var sAll = GameBootstrap.StationsFor(null);
            Check("Day 1 (T-shirts, shirts): no hand wash, no dry cleaner, no bag rack; rack and iron for the shirts",
                !s1.HandWash && !s1.DryCleaner && !s1.BagRack && s1.Rack && s1.Iron);
            Check("Day 2 (sweaters, 2 clothes): the hand wash and the bag rack come, still no dry cleaner",
                s2.HandWash && s2.BagRack && !s2.DryCleaner);
            Check("Day 3 (suits): the dry cleaner comes", s3.DryCleaner && s3.HandWash);
            Check("Day 4, free play and the endless mode: every station",
                s4.HandWash && s4.DryCleaner && s4.BagRack && sAll.HandWash && sAll.DryCleaner && sAll.BagRack && sAll.Rack && sAll.Iron
                && GameBootstrap.StationsFor(DayConfig.EndlessDefault()).DryCleaner);
            var d2 = days[1];
            GameData.DayIndex = 1;
            Check($"Stars: ${d2.oneStar - 1} = 0, ${d2.oneStar} = 1, ${d2.twoStars} = 2, ${d2.threeStars + 50} = 3",
                d2.StarsFor(d2.oneStar - 1) == 0 && d2.StarsFor(d2.oneStar) == 1 && d2.StarsFor(d2.twoStars) == 2 && d2.StarsFor(d2.threeStars + 50) == 3);
            int keepCash = gm.Cash;
            gm.Cash = GameData.Balance.startingCash + d2.twoStars + 10;
            Check($"Earned today ${gm.EarnedToday}: 2 stars so far", gm.StarsNow == 2);
            gm.Cash = keepCash;
            // a 4-minute day runs through the whole load curve: the last phase comes near closing time
            var lastPhase = GameData.Balance.loadCurve[GameData.Balance.loadCurve.Count - 1];
            Check($"The day's load curve is squeezed into {d2.length:0}s (closing phase near the end)",
                PacingModel.PhaseAt(d2.length - 5f) == lastPhase && PacingModel.PhaseAt(d2.length * 0.5f) != lastPhase);

            DayProgress.ResetAll(days.Count);
            bool allOpen = true;
            for (int i = 0; i < days.Count; i++) allOpen &= DayProgress.IsUnlocked(i);
            Check("New game: every day can be picked (any order)", allOpen && DayProgress.EndlessUnlocked(days.Count));
            DayProgress.Record(0, 0);
            bool first = DayProgress.Record(0, 2);
            bool worse = DayProgress.Record(0, 1);
            Check("The best stars of a day are kept", first && !worse && DayProgress.Stars(0) == 2);
            Check("Start suggests the first day without 3 stars", DayProgress.Suggested(days.Count) == 0);
            DayProgress.Record(0, 3);
            Check("...then the next open day", DayProgress.Suggested(days.Count) == 1);

            // best money per day, kept apart for 1 and 2 players
            bool firstBest = DayProgress.RecordBest(0, 300);
            bool better = DayProgress.RecordBest(0, 420);
            bool lower = DayProgress.RecordBest(0, 380);
            Check("Best money: the first result is no 'new best', a higher one is, a lower one is not kept",
                !firstBest && better && !lower && DayProgress.BestMoney(0) == 420);
            GameData.Players = 2;
            bool twoFirst = DayProgress.HasBest(0);
            GameData.Players = 1;
            Check("Two players keep their own best", !twoFirst);

            // the endless mode
            Check("Endless is open from the start too", DayProgress.EndlessUnlocked(days.Count));
            GameData.Endless = true;
            var en = GameData.Day;
            Check("Endless: no closing time, every cloth from the start, every event",
                en != null && en.endless && gm.Endless && om.IsUnlocked(ClothType.Suit) && om.IsUnlocked(ClothType.Sweater) &&
                en.Allows(RandomEventManager.EventKind.Kid) && en.Allows(RandomEventManager.EventKind.Vip));
            var w1 = PacingModel.PhaseAt(5f);
            var w5 = PacingModel.PhaseAt(en.waveLength * 4 + 5f);
            var wLate = PacingModel.PhaseAt(60000f);
            Check($"Endless waves get busier: {w1.name} {w1.load:0.00} -> {w5.name} {w5.load:0.00} -> {wLate.name} {wLate.load:0.00} (at most {en.maxLoad})",
                w1.name == "Wave 1" && w5.load > w1.load && wLate.load <= en.maxLoad + 0.001f && PacingModel.PhaseAt(6f) == w1);
            int keepR = gm.ClothesRuined, keepL = gm.CustomersLost;
            gm.ClothesRuined = 2; gm.CustomersLost = 1;
            Check($"Endless strikes = ruined + gave up in line (3 of {gm.StrikeLimit}), no stars", gm.Strikes == 3 && gm.StarsNow == 0);
            gm.ClothesRuined = keepR; gm.CustomersLost = keepL;
            DayProgress.RecordBest(days.Count, 500, 200f);
            DayProgress.RecordBest(days.Count, 450, 260f);
            Check("Endless keeps the most money and the longest run apart", DayProgress.BestMoney(days.Count) == 500 && Mathf.Approximately(DayProgress.BestTime(days.Count), 260f));
            GameData.Endless = false;

            DayProgress.ResetAll(days.Count);
            Check("Reset clears the bests too", !DayProgress.HasBest(0) && !DayProgress.HasBest(days.Count));
            GameData.FreePlay = true;
        }

        Time.timeScale = 1f;
        Debug.Log($"[PLAYTEST] DONE pass={pass} fail={fail} cash={gm.Cash} score={gm.Score}");
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }

    internal static IEnumerator LaundryEventTest(GameBootstrap game)
    {
        yield return null;
        var events = RandomEventManager.Instance;
        var player = PlayerController.Instance;
        events.AutoEvents = false;
        OrderManager.Instance.AutoSpawn = false;
        int failures = 0;

        void Check(string name, bool passed)
        {
            if (!passed) failures++;
            Debug.Log($"[EVENTTEST] {(passed ? "PASS" : "FAIL")} {name}");
        }

        var sample = new GameObject("Test T-shirt").AddComponent<TShirt>();
        Check("Nano starts", events.Fire(RandomEventManager.EventKind.Nano));
        Check("Laundry events are exclusive", !events.Fire(RandomEventManager.EventKind.Basket));
        Check("Wrong step protects stars and leaves the recipe in place",
            !sample.TryProcess(ProcessStep.MachineDry) && sample.Stars == ClothBase.MaxStars && sample.StepIndex == 0 && !sample.NeedsRepair);
        sample.Break("test");
        Check("Nano prevents immediate breakage and allows correct processing",
            !sample.IsBroken && sample.TryProcess(ProcessStep.MachineWash));
        events.AdvanceEffect(events.EffectDuration);
        Check("Normal quality rules return at expiry",
            !sample.TryProcess(ProcessStep.MachineWash) && sample.Stars == ClothBase.MaxStars - 1 && sample.NeedsRepair);
        Destroy(sample.gameObject);

        var first = new GameObject("Basket first").AddComponent<TShirt>();
        var second = new GameObject("Basket second").AddComponent<TShirt>();
        var third = new GameObject("Basket third").AddComponent<TShirt>();
        var fourth = new GameObject("Basket fourth").AddComponent<TShirt>();
        game.Tables[0].ForcePlace(first);
        game.Tables[1].ForcePlace(second);
        game.Tables[2].ForcePlace(third);
        game.Counter.ForcePlace(fourth);
        Check("Basket starts and can collect three garments", events.Fire(RandomEventManager.EventKind.Basket)
            && player.TryBasketPickup(game.Tables[0]) && player.TryBasketPickup(game.Tables[1]) && player.TryBasketPickup(game.Tables[2]));
        Check("Capacity, next garment, both other garments registered, and speed",
            player.CarryCount == 3 && player.Held == (IHoldable)third && PlayerController.HolderOf(first) == player
            && PlayerController.HolderOf(second) == player && Mathf.Approximately(player.SpeedMultiplier, 0.6f)
            && !player.TryBasketPickup(game.Counter) && fourth.CurrentStation == game.Counter);
        game.Counter.Interact(player);
        // The counter has free slots. Standard interact deposits the top and leaves two in the basket.
        Check("Ordinary interaction unloads the top", third.CurrentStation == game.Counter && player.Held == (IHoldable)second);
        events.AdvanceEffect(events.EffectDuration);
        Check("Expiry leaves cargo intact and disables collection",
            player.CarryCount == 2 && !player.TryBasketPickup(game.Counter) && Mathf.Approximately(player.SpeedMultiplier, 0.8f));
        var swap = new GameObject("Swap target").AddComponent<TShirt>();
        game.Tables[1].ForcePlace(swap);
        game.Tables[1].Interact(player);
        Check("A full table exchanges only the top of the basket",
            second.CurrentStation == game.Tables[1] && player.Held == (IHoldable)swap && player.CarryCount == 2);
        game.WasherA.Interact(player);
        Check("Washer accepts the top and keeps the remaining cargo", swap.CurrentStation == game.WasherA && player.Held == (IHoldable)first);

        // foam (our FoamBurst, with tonyxax's warning): bubbling first, then the slippery foam
        FoamBurst.DebugClearAll();
        var foam = events.SpawnFoam(true);
        Check("Foam warns first: the washer bubbles, the floor is not slippery yet",
            foam != null && foam.Warning && FoamBurst.SlipAt(foam.Origin) == 0f);
        if (foam != null)
        {
            yield return new WaitForSeconds(GameData.Balance.foamWarning + 1.1f);
            Check("After the warning the floor in front of the washer is slippery", !foam.Warning && FoamBurst.SlipAt(foam.Origin) > 0f);
            FoamBurst.DebugClearAll();
        }

        // power cut (ours + tonyxax's blackout): machines stop, the workshop goes black with a light around each player
        var cut = PowerCut.Instance;
        Check("Power cut starts", events.CutPower(true) && PowerCut.Out);
        yield return new WaitForSeconds(0.8f); // past the flicker
        var spots = cut != null ? cut.Spots : null;
        Check("The workshop machines stand still", game.WasherA.Halted);
        Check("The workshop goes black with the spotlight shader", spots != null && spots.Working);
        if (spots != null)
        {
            Vector2 lit = spots.Spot(0);
            Vector2 feet = player.transform.position + Vector3.up * 0.12f;
            Check("One light, around the player", spots.Spot(0).z > 0f && Vector2.Distance(lit, feet) < 0.01f && spots.Spot(1).z == 0f);
            player.Teleport((Vector2)player.transform.position + Vector2.right);
            yield return null;
            Check("The light follows the player", ((Vector2)spots.Spot(0)).x > lit.x + 0.9f);
            var secondPlayer = PlayerController.Spawn(1, (Vector2)player.transform.position + Vector2.left * 3f);
            yield return null;
            Check("The second player gets a light of their own", spots.Spot(1).z > 0f && spots.Spot(1).x < spots.Spot(0).x);
            Destroy(secondPlayer.gameObject);
        }
        cut?.Restore();
        yield return null;
        Check("The breaker switched back on: power and machines are back", !PowerCut.Out && !game.WasherA.Halted);



        // joy's garments in four colours: every colour has its own picture and its own folded stack
        {
            bool allDiffer = true;
            foreach (ClothType t in Enum.GetValues(typeof(ClothType)))
                for (int c = 1; c < PixelArt.ClothColors; c++)
                    if (PixelArt.Get(PixelArt.ClothKey(t, c)) == PixelArt.Get(PixelArt.ClothKey(t, 0)) ||
                        PixelArt.Get(PixelArt.ClothKey(t, c) + "_folded") == PixelArt.Get(PixelArt.ClothKey(t, 0) + "_folded"))
                        allDiffer = false;
            Check("Each cloth type comes in 4 colours (flat and folded)", allDiffer);
        }
        // the event director: chances change with what has (not) happened yet, more events towards closing
        {
            var b = GameData.Balance;
            EventWeight pw = null;
            foreach (var w in EventWeight.Defaults()) if (w.kind == RandomEventManager.EventKind.Power) pw = w;
            float unseen = RandomEventManager.Weight(pw, 0, 0f, b);
            float justSeen = RandomEventManager.Weight(pw, 1, 1f, b);
            float twice = RandomEventManager.Weight(pw, 2, 2f, b);
            float forgotten = RandomEventManager.Weight(pw, 2, 0f, b);
            Check($"Director: an event that hasn't happened today is likelier ({unseen:0.00} > {justSeen:0.00} > {twice:0.00})",
                unseen > justSeen && justSeen > twice);
            Check($"Director: the repeat penalty wears off ({forgotten:0.00} = base {pw.weight:0.00})",
                Mathf.Abs(forgotten - pw.weight) < 0.001f);
            Check("Director: more events towards closing time",
                EventWeight.Curve3(b.eventIntensity.x, b.eventIntensity.y, b.eventIntensity.z, 0f) <
                EventWeight.Curve3(b.eventIntensity.x, b.eventIntensity.y, b.eventIntensity.z, 1f));
            int before = RandomEventManager.Instance.TimesFired(RandomEventManager.EventKind.Kit);
            RandomEventManager.Instance.ForceFire(RandomEventManager.EventKind.Kit);
            Check("Director: an event started by its number key is counted too",
                RandomEventManager.Instance.TimesFired(RandomEventManager.EventKind.Kit) == before + 1);
        }

        Debug.Log($"[EVENTTEST] DONE fail={failures}");
        Application.Quit(failures == 0 ? 0 : 1);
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
        if (Input.GetKeyDown(KeyCode.F7)) RandomEventManager.Instance.SpawnVip();
        if (Input.GetKeyDown(KeyCode.F9)) RandomEventManager.Instance.CutPower(true);
        if (Input.GetKeyDown(KeyCode.F10)) RandomEventManager.Instance.StartFocus(true);
        if (Input.GetKeyDown(KeyCode.F11)) RandomEventManager.Instance.SpawnFoam(true);
        if (Input.GetKeyDown(KeyCode.F12)) RandomEventManager.Instance.StartOverclock(true);
        if (Input.GetKeyDown(KeyCode.F5)) RandomEventManager.Instance.StartLavender(true);
        if (Input.GetKeyDown(KeyCode.F6)) RandomEventManager.Instance.StartSteam(true);
        if (Input.GetKeyDown(KeyCode.F8)) GameManager.Instance.Cash += 500;
        if (Input.GetKeyDown(KeyCode.F4)) GameManager.Instance.GameTime = 0.1f;
    }
}
