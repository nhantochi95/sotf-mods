// Dev only: automated test harness for SotfDecor v0.2.0 (Phase 2b) on throwaway copy save (0999000003).
// Zero compile-time dependency on SotfDecor so the exact same harness runs in both with-mod and -NoDecorMod tests.
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Construction;
using RedLoader;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using Sons.Gameplay.GameSetup;
using Sons.Save;
using Sons.Weapon;
using SonsSdk;
using SonsSdk.Attributes;
using TheForest;
using TheForest.Player.Actions;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace DecorTestHarness;

public class DecorTestHarnessMod : SonsMod, IOnUpdateReceiver
{
    private const int SmallTreeId = 771010;
    private const int GiftBoxId = 771020;
    private const int LargeTreeId = 771030;
    private const int StringLightsId = 771040;
    private const int WreathId = 771050;
    private const int StockingId = 771060;
    private const int SnowmanId = 771070;
    private const int LanternId = 771080;
    private const int WoodenSantaId = 771090;
    private const int GreetingSignId = 771100;
    private const int ChristmasRugId = 771110;
    private const int WoodenReindeerId = 771120;
    private const int SantaSledId = 771130;
    private const int CandleTrioId = 771140;

    private static readonly int[] AllIds =
    {
        SmallTreeId, GiftBoxId, LargeTreeId, StringLightsId,
        WreathId, StockingId, SnowmanId, LanternId,
        WoodenSantaId, GreetingSignId, ChristmasRugId,
        WoodenReindeerId, SantaSledId, CandleTrioId
    };

    private const int SaveSlot = 999000003;
    private const string TestSignText = "Chúc Mừng Giáng Sinh 2026!";
    private const int TestGiftItemId = 419; // DuctTape wrapped inside GiftBox

    private static readonly string Out = Environment.GetEnvironmentVariable("DECOR_OUT") ?? ".";
    private static readonly string Mode = Environment.GetEnvironmentVariable("DECOR_MODE") ?? "cycle1";
    private static readonly StringBuilder LogBuf = new();
    private static readonly List<double> FrameMs = new();
    private static readonly Stopwatch FrameClock = Stopwatch.StartNew();

    private static bool _measuring;
    private static double _lastMs;
    private static int _spawnCount;
    private static bool _reloadSubscribed;

    private static string PosFile => Path.Combine(Path.GetDirectoryName(Out) ?? Out, "decor_spots_v2.txt");

    private static void L(string s)
    {
        LogBuf.AppendLine(s);
        RLog.Msg("[DECOR-TEST] " + (s.Length > 340 ? s[..340] : s));
        Flush();
    }

    private static void Flush()
    {
        try { File.WriteAllText(Path.Combine(Out, Mode + ".txt"), LogBuf.ToString()); }
        catch { }
    }

    private static void Try(string tag, Action act)
    {
        try { act(); }
        catch (Exception ex) { L($"EXC {tag}: {ex}"); }
    }

    protected override void OnInitializeMod()
    {
        SdkEvents.OnAfterSpawn.Subscribe(() => Run().RunCoro());
    }

    public void OnUpdate()
    {
        double now = FrameClock.Elapsed.TotalMilliseconds;
        if (_measuring) FrameMs.Add(now - _lastMs);
        _lastMs = now;
    }

    private static IEnumerator Run()
    {
        _spawnCount++;
        yield return new WaitForSeconds(6f);
        L($"=== MODE={Mode} SPAWN=#{_spawnCount} RES={Screen.width}x{Screen.height} ===");

        if (Mode == "cycle1")
        {
            if (_spawnCount == 1)
            {
                yield return RunCycle1FirstSpawn();
                yield break;
            }
            yield return RunCycle1SecondSpawn();
        }
        else if (Mode == "reload_and_break")
        {
            yield return RunColdReloadAndDestroy();
        }
        else if (Mode == "nomod")
        {
            yield return RunNoModAndSave();
        }
        else if (Mode == "reinstalled")
        {
            yield return RunReinstalledCheck();
        }
        else if (Mode == "prepare_demo")
        {
            yield return RunPrepareDemo();
        }
        else if (Mode == "placement_audit")
        {
            yield return RunPlacementAudit();
        }

        L("DONE");
        Flush();
        yield return new WaitForSeconds(1f);
        Application.Quit();
    }

    // ---------- Mode 1: Full 14-item village + 7 book pages + interactions + save + same-session re-entry ----------

    private static IEnumerator RunCycle1FirstSpawn()
    {
        SetupTestEnv();
        yield return new WaitForSeconds(2f);

        foreach (int id in AllIds)
            LogRecipeInfo(id);

        yield return VerifyAndCaptureAllBookPages("1_book");

        var baseSpot = FindClearFlatSpot();
        L($"BASE_SPOT={Fmt(baseSpot)}");

        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        LookAt(0f, 12f);
        yield return new WaitForSeconds(2f);
        yield return MeasureFps("with_mod_before_place");

        // 1) Test interactive placement on ground for SmallTree + Snowman + SantaSled
        bool intTree = false, intSnowman = false;
        yield return TryInteractivePlace(SmallTreeId, baseSpot + new Vector3(-4.0f, 0f, 2.0f), ok => intTree = ok);
        yield return TryInteractivePlace(SnowmanId, baseSpot + new Vector3(-2.0f, 0f, 0.0f), ok => intSnowman = ok);
        L($"INTERACTIVE_PLACE smallTree={intTree} snowman={intSnowman}");

        // Clean any interactive ghosts before laying out deterministic showcase village
        foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>())
            if (n != null && n._recipe != null && Array.IndexOf(AllIds, n._recipe._id) >= 0)
                Try("cleanTempNode", () => n.CancelStructure());
        yield return new WaitForSeconds(1f);

        // 2) Lay out all 14 items in a clean 2-row Christmas showcase facing -Z (toward camera)
        var layout = BuildVillageLayout(baseSpot);
        SaveLayout(baseSpot, layout);

        // Place & finish all 14 items (plus 1 half-built SmallTree on the far right to test unfinished save!)
        var faceCam = Quaternion.Euler(0f, 180f, 0f);
        foreach (var (id, pos, isWall) in layout)
        {
            DirectPlace(id, pos, faceCam);
        }
        var halfTreePos = Ground(baseSpot.x + 6.5f, baseSpot.z + 1.5f);
        DirectPlace(SmallTreeId, halfTreePos, faceCam);
        yield return new WaitForSeconds(2.0f);

        int builtNodes = 0;
        foreach (var (id, pos, _) in layout)
        {
            var node = FindNodeNear(id, pos, 2.2f);
            if (node != null)
            {
                FinishNode(node);
                builtNodes++;
            }
            else
            {
                L($"MISSING_NODE id={id} at {Fmt(pos)}");
            }
        }
        var halfNode = FindNodeNear(SmallTreeId, halfTreePos, 2.2f);
        if (halfNode != null)
        {
            Give(halfNode, 392, 6);
            Give(halfNode, 484, 4);
            L($"HALF_TREE_ADDED={halfNode.CountAddedIngredients()}");
        }
        yield return new WaitForSeconds(3.0f);

        L($"FINISHED_NODES={builtNodes}/{layout.Count}");
        LogAllBuiltNear(baseSpot, 18f);

        // 3) Verify interactive features via SotfDecor runtime API (reflection - zero compile dependency)
        var smallTreeSpot = layout.First(x => x.Id == SmallTreeId).Pos;
        var stringSpot = layout.First(x => x.Id == StringLightsId).Pos;
        var largeTreeSpot = layout.First(x => x.Id == LargeTreeId).Pos;
        var giftSpot = layout.First(x => x.Id == GiftBoxId).Pos;
        var signSpot = layout.First(x => x.Id == GreetingSignId).Pos;
        var sledSpot = layout.First(x => x.Id == SantaSledId).Pos;

        // Stretch StringLights from its post to LargeTree upper trunk!
        InvokeDecorNet("RequestSetStringEnd", new object[] { StringLightsId, stringSpot, true, largeTreeSpot + Vector3.up * 2.1f });
        // Wrap DuctTape (419) into GiftBox
        InvokeDecorNet("RequestGiftPut", new object[] { GiftBoxId, giftSpot, TestGiftItemId });
        // Set Vietnamese greeting on Sign
        InvokeDecorNet("RequestSetSignText", new object[] { GreetingSignId, signSpot, TestSignText });
        // Toggle SmallTree light OFF to verify light toggle + persistence (LargeTree stays ON!)
        InvokeDecorNet("RequestToggleLight", new object[] { SmallTreeId, smallTreeSpot, false });
        yield return new WaitForSeconds(1.2f);

        // Verify Sign TMP text, Sled SeatTrigger, StringLights stretched mesh, SmallTree light OFF
        VerifyInteractiveObjects("BEFORE_SAVE", layout);

        // Showcase screenshots: Day overview, Close-ups (characters+sled, sign+gifts+candles+rug), Night glow!
        yield return Shot("2_village_day", baseSpot + new Vector3(0f, 3.2f, -9.2f), baseSpot + new Vector3(0f, 1.0f, 0.5f), 58f);
        yield return Shot("3_closeup_characters", baseSpot + new Vector3(0.5f, 1.55f, -4.4f), baseSpot + new Vector3(0.5f, 0.85f, -0.4f), 50f);
        yield return Shot("4_closeup_sign_rug", signSpot + new Vector3(0f, 1.12f, -1.65f), signSpot + new Vector3(0f, 1.04f, 0f), 42f);

        Cmd("locktimeofday 23:00");
        yield return new WaitForSeconds(2.5f);
        yield return Shot("5_village_night", baseSpot + new Vector3(0f, 3.2f, -9.2f), baseSpot + new Vector3(0f, 1.0f, 0.5f), 58f);
        Cmd("locktimeofday 12:00");
        yield return new WaitForSeconds(1.5f);

        // FPS measurement with all 14 items in view
        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        LookAt(0f, 12f);
        yield return new WaitForSeconds(2f);
        yield return MeasureFps("with_mod_14_items");

        SaveWorld();
        yield return new WaitForSeconds(4.5f);

        // Quit to Title & re-enter in same session to verify 0 duplicate book pages + state persistence
        if (!_reloadSubscribed)
        {
            _reloadSubscribed = true;
            SdkEvents.OnSonsSceneInitialized.Subscribe(scene =>
            {
                if (scene == ESonsScene.Title) ReloadFromTitle().RunCoro();
            });
        }
        L("QUITTING_TO_TITLE_FOR_SECOND_ENTRY");
        Try("quitToTitle", () => Sons.Gui.PauseMenu.QuitToTitleSkipConfirm());
    }

    private static IEnumerator ReloadFromTitle()
    {
        yield return new WaitForSeconds(6f);
        Try("loadSlot", () =>
        {
            var panel = Resources.FindObjectsOfTypeAll<Sons.Gui.LoadMenu>().First(x => x.name == "SinglePlayerLoadPanel");
            panel.LoadSlotActivated(SaveSlot, SaveGameManager.GetData<GameStateData>(SaveGameType.SinglePlayer, SaveSlot));
        });
    }

    private static IEnumerator RunCycle1SecondSpawn()
    {
        SetupTestEnv();
        yield return new WaitForSeconds(2.5f);

        // Verify exact 7 decor pages (0 duplicates!)
        VerifyBookPageCountOnly("SECOND_ENTRY");

        var (baseSpot, layout) = LoadLayout();
        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        yield return new WaitForSeconds(3.5f);

        LogVillagePersistence("SAME_SESSION_RELOAD", baseSpot, layout);
        VerifyInteractiveObjects("SAME_SESSION_RELOAD", layout);
    }

    // ---------- Mode 2: Cold reload + GiftBox destruction refund (including wrapped gift!) ----------

    private static IEnumerator RunColdReloadAndDestroy()
    {
        SetupTestEnv();
        var (baseSpot, layout) = LoadLayout();
        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        yield return new WaitForSeconds(4f);

        LogVillagePersistence("COLD_RELOAD", baseSpot, layout);
        VerifyInteractiveObjects("COLD_RELOAD", layout);
        yield return Shot("6_cold_reload", baseSpot + new Vector3(0f, 3.2f, -9.2f), baseSpot + new Vector3(0f, 1.0f, 0.5f), 58f);

        LookAt(0f, 12f);
        yield return new WaitForSeconds(2f);
        yield return MeasureFps("with_mod_cold_reload");

        // Destroy GiftBox (which has TestGiftItemId=419 inside -> should drop 1 Cloth + 2 DuctTape: 1 refund + 1 stored!)
        var giftSpot = layout.First(x => x.Id == GiftBoxId).Pos;
        var treeSpot = layout.First(x => x.Id == SmallTreeId).Pos;
        yield return DestroyAndAudit("GIFT_WITH_ITEM", GiftBoxId, giftSpot);
        yield return DestroyAndAudit("SMALL_TREE", SmallTreeId, treeSpot);
        // Do NOT save so nomod stage sees full save!
    }

    private static IEnumerator RunNoModAndSave()
    {
        SetupTestEnv();
        var (baseSpot, layout) = LoadLayout();
        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        yield return new WaitForSeconds(4f);

        LogVillagePersistence("WITHOUT_MOD", baseSpot, layout);
        LookAt(0f, 12f);
        yield return new WaitForSeconds(2f);
        yield return MeasureFps("without_mod_baseline");
        SaveWorld();
        yield return new WaitForSeconds(4f);
    }

    private static IEnumerator RunReinstalledCheck()
    {
        SetupTestEnv();
        var (baseSpot, layout) = LoadLayout();
        Goto(baseSpot + new Vector3(0f, 1.8f, -8.5f));
        yield return new WaitForSeconds(4f);
        LogVillagePersistence("REINSTALLED_AFTER_NOMOD_SAVE", baseSpot, layout);
    }

    private static IEnumerator RunPrepareDemo()
    {
        int demoSlot = 999000010;
        Cmd("settimeofday 16:30");
        yield return new WaitForSeconds(1f);

        var baseSpot = FindClearFlatSpot();
        var layout = BuildVillageLayout(baseSpot);
        var faceCam = Quaternion.Euler(0f, 180f, 0f);

        Goto(Ground(baseSpot.x, baseSpot.z - 8.2f) + Vector3.up * 0.6f);
        LookTo(baseSpot + Vector3.up * 1.1f);
        yield return new WaitForSeconds(2f);

        // Also place a wooden table & stone fireplace nearby so user can test tabletop & wall/fireplace placement right away
        var tableSpot = Ground(baseSpot.x - 4.4f, baseSpot.z - 2.2f);
        PlaceVanillaByName("Table", "Glider", tableSpot, Quaternion.identity);
        var fireplaceSpot = Ground(baseSpot.x + 5.2f, baseSpot.z + 1.0f);
        PlaceVanillaByName("StoneFireplace", "Glider", fireplaceSpot, faceCam);
        yield return new WaitForSeconds(1.2f);

        foreach (var (id, pos, _) in layout)
            DirectPlace(id, pos, faceCam);
        yield return new WaitForSeconds(2f);

        foreach (var (id, pos, _) in layout)
        {
            var node = FindNodeNear(id, pos, 2.2f);
            if (node != null) FinishNode(node);
        }
        yield return new WaitForSeconds(3f);

        var stringSpot = layout.First(x => x.Id == StringLightsId).Pos;
        var largeTreeSpot = layout.First(x => x.Id == LargeTreeId).Pos;
        var signSpot = layout.First(x => x.Id == GreetingSignId).Pos;
        InvokeDecorNet("RequestSetStringEnd", new object[] { StringLightsId, stringSpot, true, largeTreeSpot + Vector3.up * 2.1f });
        InvokeDecorNet("RequestSetSignText", new object[] { GreetingSignId, signSpot, "Chúc Mừng Giáng Sinh!" });

        // Stock player inventory with materials for building all Phase 2b items
        Cmd("additem 392 20", "additem 484 40", "additem 415 15", "additem 419 8",
            "additem 418 8", "additem 635 5", "additem 476 12", "additem 403 5");
        yield return new WaitForSeconds(1.2f);

        Goto(Ground(baseSpot.x, baseSpot.z - 7.8f) + Vector3.up * 0.5f);
        LookAt(0f, 8f);
        foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true)) r.enabled = true;
        yield return new WaitForSeconds(0.5f);

        Try("saveDemo", () => SaveGameManager.Save(SaveGameType.SinglePlayer, "DemoSotfDecor", demoSlot));
        L($"DEMO_V2_READY at {Fmt(baseSpot)} saved to slot {demoSlot}");
        yield return new WaitForSeconds(4f);
    }

    // ---------- Comprehensive Interactive Placement Audit (All 14 Items x Realistic Surfaces) ----------

    private static IEnumerator RunPlacementAudit()
    {
        SetupTestEnv();
        yield return new WaitForSeconds(2f);

        var act = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>();
        var spot = FindClearFlatSpot();
        L($"AUDIT_SPOT={Fmt(spot)}");

        // 1) Test ALL 12 ground-placeable items interactively on flat meadow terrain
        // (cancel each node right after verifying spawn so all 12 test on verified flat meadow without walking onto the north cliff)
        int[] groundIds =
        {
            SmallTreeId, GiftBoxId, LargeTreeId, StringLightsId,
            SnowmanId, LanternId, WoodenSantaId, GreetingSignId,
            ChristmasRugId, WoodenReindeerId, SantaSledId, CandleTrioId
        };
        int groundPass = 0;
        for (int i = 0; i < groundIds.Length; i++)
        {
            int id = groundIds[i];
            float dx = ((i % 4) - 1.5f) * 2.4f;
            var target = Ground(spot.x + dx, spot.z - 0.5f);
            bool ok = false;
            yield return TryInteractivePlace(id, target, r => ok = r);
            var spawned = FindNodeNear(id, target, 3.5f);
            bool placedOk = ok && spawned != null;
            if (placedOk) groundPass++;
            L($"AUDIT_GROUND id={id} valid={ok} spawned={(spawned != null)} inModeAfter={act.InPlacementMode} target={Fmt(target)}");
            if (spawned != null) Try("cancelAudit", () => spawned.CancelStructure());
            yield return new WaitForSeconds(0.25f);
        }
        L($"AUDIT_GROUND_SUMMARY={groundPass}/{groundIds.Length}");

        // 2) Verify wall items (Wreath, Stocking) REJECT flat ground
        foreach (int wid in new[] { WreathId, StockingId })
        {
            bool ok = false;
            yield return TryInteractivePlace(wid, spot, r => ok = r);
            L($"AUDIT_WALL_REJECTS_GROUND id={wid} rejected={!ok}");
        }

        // 3) Test Tabletop placement on a real vanilla wooden Table (Lantern, CandleTrio, GiftBox)
        var tableSpot = Ground(spot.x - 5.0f, spot.z - 2.0f);
        var tableRef = PlaceVanillaByName("Table", "Glider", tableSpot, Quaternion.identity);
        yield return new WaitForSeconds(1.8f);
        L($"AUDIT_TABLE_SPAWNED={(tableRef != null ? tableRef.name : "NULL")} at {Fmt(tableSpot)}");

        int tablePass = 0;
        var tableItems = new (int Id, float OffX)[] { (LanternId, -0.38f), (CandleTrioId, 0.0f), (GiftBoxId, 0.38f) };
        foreach (var (id, ox) in tableItems)
        {
            var aimPt = tableSpot + new Vector3(ox, 0.92f, 0f);
            bool ok = false;
            Vector3 placedPos = Vector3.zero;
            yield return TryInteractiveAimAndPlace(id, tableSpot + new Vector3(ox, 0.4f, -1.7f), aimPt, (v, p) => { ok = v; placedPos = p; });
            var node = FindNodeNear(id, aimPt, 1.5f);
            bool nodeSpawned = node != null;
            float dy = nodeSpawned ? (node.transform.position.y - tableSpot.y) : -1f;
            bool pass = ok && nodeSpawned && dy > 0.55f;
            if (pass) { tablePass++; FinishNode(node); }
            L($"AUDIT_TABLE id={id} valid={ok} spawned={nodeSpawned} dy={dy:0.00}m pass={pass}");
            yield return new WaitForSeconds(0.4f);
        }
        L($"AUDIT_TABLE_SUMMARY={tablePass}/{tableItems.Length}");
        Goto(tableSpot + new Vector3(-3.5f, 0.2f, -3.5f));
        yield return new WaitForSeconds(1.0f);
        yield return Shot("audit_table", tableSpot + new Vector3(0.15f, 1.48f, -1.75f), tableSpot + new Vector3(0f, 1.08f, 0f), 46f);

        // 4) Test Rug stacking (place ChristmasRug, build it, then place GiftBox + CandleTrio + Lantern ON TOP of the rug!)
        var rugSpot = Ground(spot.x - 1.5f, spot.z - 2.2f);
        DirectPlace(ChristmasRugId, rugSpot, Quaternion.identity);
        yield return new WaitForSeconds(0.5f);
        var rugNode = FindNodeNear(ChristmasRugId, rugSpot, 2.0f);
        if (rugNode != null) FinishNode(rugNode);
        yield return new WaitForSeconds(1.2f);
        int rugStackPass = 0;
        var rugItems = new (int Id, float OffX)[] { (GiftBoxId, -0.45f), (LanternId, 0.0f), (CandleTrioId, 0.45f) };
        foreach (var (id, ox) in rugItems)
        {
            var aimPt = rugSpot + new Vector3(ox, 0.02f, 0f);
            bool ok = false;
            Vector3 pPos = Vector3.zero;
            yield return TryInteractiveAimAndPlace(id, rugSpot + new Vector3(ox, 0.2f, -2.0f), aimPt, (v, p) => { ok = v; pPos = p; });
            var node = FindNodeNear(id, aimPt, 1.5f);
            bool nodeSpawned = node != null;
            float dy = nodeSpawned ? (node.transform.position.y - rugSpot.y) : -1f;
            bool pass = ok && nodeSpawned && dy >= -0.05f && dy <= 0.15f;
            if (pass) { rugStackPass++; FinishNode(node); }
            L($"AUDIT_RUG_STACK id={id} valid={ok} spawned={nodeSpawned} dy={dy:0.00}m pass={pass}");
            yield return new WaitForSeconds(0.35f);
        }
        L($"AUDIT_RUG_STACK_SUMMARY={rugStackPass}/{rugItems.Length}");
        Goto(rugSpot + new Vector3(-3.5f, 0.2f, -3.5f));
        yield return new WaitForSeconds(1.0f);
        yield return Shot("audit_rug_stack", rugSpot + new Vector3(0.2f, 1.05f, -2.0f), rugSpot + new Vector3(0f, 0.25f, 0f), 46f);

        // 5) Find a REAL living forest tree trunk nearby & hang Lantern + Wreath on it!
        if (TryFindNearbyTreeTrunk(spot, out var treeHitPt, out var treeNormal))
        {
            L($"AUDIT_TREE_FOUND hit={Fmt(treeHitPt)} normal={Fmt(treeNormal)}");
            var flatN = new Vector3(treeNormal.x, 0f, treeNormal.z).normalized;
            var right = Vector3.Cross(Vector3.up, flatN).normalized;
            int treePass = 0;
            var treeTests = new (int Id, float YOff)[] { (LanternId, -0.05f), (WreathId, 0.65f) };
            foreach (var (id, yOff) in treeTests)
            {
                var aimPt = treeHitPt + Vector3.up * yOff;
                var standPos = Ground(aimPt.x + flatN.x * 2.1f, aimPt.z + flatN.z * 2.1f);
                bool ok = false;
                Vector3 pPos = Vector3.zero;
                yield return TryInteractiveAimAndPlace(id, standPos, aimPt, (v, p) => { ok = v; pPos = p; });
                var node = FindNodeNear(id, aimPt, 1.5f);
                bool nodeSpawned = node != null;
                bool pass = ok && nodeSpawned;
                if (pass) { treePass++; FinishNode(node); }
                L($"AUDIT_TREE_HANG id={id} valid={ok} spawned={nodeSpawned} pos={Fmt(pPos)}");
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(0.8f);
            var treeLantern = FindBuiltNear(LanternId, treeHitPt, 1.8f);
            bool hasWallBracket = treeLantern != null && treeLantern.transform.Find("SotfDecor_WallBracket") != null
                && treeLantern.transform.Find("SotfDecor_WallBracket").gameObject.activeSelf;
            L($"AUDIT_TREE_SUMMARY={treePass}/{treeTests.Length} lanternWallBracket={hasWallBracket}");
            Goto(treeHitPt + flatN * 4.0f - right * 3.0f);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("audit_tree_hang", treeHitPt + flatN * 2.0f + right * 0.65f + Vector3.up * 0.30f, treeHitPt + Vector3.up * 0.22f, 48f);
        }
        else
        {
            L("AUDIT_TREE_NOT_FOUND");
        }

        // 6) Test Stone Fireplace (Stocking + Wreath vertical wall hang)
        var fpSpot = Ground(spot.x + 5.0f, spot.z - 2.0f);
        var fpRef = PlaceVanillaByName("StoneFireplace", "Glider", fpSpot, Quaternion.Euler(0f, 180f, 0f));
        yield return new WaitForSeconds(1.8f);
        L($"AUDIT_FIREPLACE_SPAWNED={(fpRef != null ? fpRef.name : "NULL")} at {Fmt(fpSpot)}");
        if (fpRef != null)
        {
            int fpPass = 0;
            var fpTests = new (int Id, float Ox, float Oy)[] { (StockingId, -0.30f, 1.20f), (WreathId, 0.30f, 1.55f) };
            foreach (var (id, ox, oy) in fpTests)
            {
                var aimFp = fpSpot + new Vector3(ox, oy, 0f);
                bool ok = false;
                Vector3 pPos = Vector3.zero;
                yield return TryInteractiveAimAndPlace(id, fpSpot + new Vector3(ox, 0.1f, -2.2f), aimFp, (v, p) => { ok = v; pPos = p; });
                var node = FindNodeNear(id, aimFp, 1.8f);
                bool nodeSpawned = node != null;
                if (ok && nodeSpawned) { fpPass++; FinishNode(node); }
                L($"AUDIT_FIREPLACE id={id} valid={ok} spawned={nodeSpawned} pos={Fmt(pPos)}");
                yield return new WaitForSeconds(0.45f);
            }
            L($"AUDIT_FIREPLACE_SUMMARY={fpPass}/{fpTests.Length}");
            Goto(fpSpot + new Vector3(-3.5f, 0.2f, -3.5f));
            yield return new WaitForSeconds(0.9f);
            yield return Shot("audit_fireplace_stocking", fpSpot + new Vector3(0.25f, 1.45f, -2.4f), fpSpot + new Vector3(0f, 1.32f, 0f), 48f);
        }

        // 7) Ceiling hang test: place a vanilla elevated Table overhead and aim UP at its underside!
        var ceilSpot = Ground(spot.x + 1.5f, spot.z - 5.2f);
        var ceilRef = PlaceVanillaByName("Table", "Glider", ceilSpot + Vector3.up * 1.45f, Quaternion.identity);
        yield return new WaitForSeconds(1.5f);
        if (ceilRef != null)
        {
            var underPt = ceilSpot + new Vector3(0f, 2.30f, 0f);
            bool ok = false;
            Vector3 pPos = Vector3.zero;
            yield return TryInteractiveAimAndPlace(LanternId, ceilSpot + new Vector3(0f, 0f, -1.0f), underPt, (v, p) => { ok = v; pPos = p; });
            var node = FindNodeNear(LanternId, underPt, 1.8f);
            bool nodeSpawned = node != null;
            if (ok && nodeSpawned) FinishNode(node);
            yield return new WaitForSeconds(0.8f);
            var ceilLantern = FindBuiltNear(LanternId, underPt, 1.8f);
            bool hasCeilHook = ceilLantern != null && ceilLantern.transform.Find("SotfDecor_CeilingHook") != null
                && ceilLantern.transform.Find("SotfDecor_CeilingHook").gameObject.activeSelf;
            L($"AUDIT_CEILING_LANTERN valid={ok} spawned={nodeSpawned} built={(ceilLantern != null)} pos={Fmt(pPos)} ceilHook={hasCeilHook}");
            Goto(ceilSpot + new Vector3(-3.8f, 0.2f, -3.5f));
            yield return new WaitForSeconds(0.8f);
            yield return Shot("audit_ceiling_lantern", ceilSpot + new Vector3(0.0f, 1.82f, -2.15f), ceilSpot + new Vector3(0f, 1.98f, 0f), 46f);
        }
    }

    private static StructureRecipe PlaceVanillaByName(string include, string exclude, Vector3 pos, Quaternion rot)
    {
        if (!StructureCraftingSystem.TryGetInstance(out var sys) || sys?._recipeDatabase?._recipes == null)
            return null;
        foreach (var r in sys._recipeDatabase._recipes)
        {
            if (r == null || r._id >= 700000 || r.name == null) continue;
            if (r.name.Contains(include, StringComparison.OrdinalIgnoreCase) && !r.name.Contains(exclude, StringComparison.OrdinalIgnoreCase))
            {
                Try("placeVanilla:" + r.name, () =>
                    StructureCraftingSystem._instance.PlaceStructureNode(r, pos, rot, false, default, true, false, null));
                return r;
            }
        }
        return null;
    }

    private static bool TryFindNearbyTreeTrunk(Vector3 center, out Vector3 hitPoint, out Vector3 hitNormal)
    {
        hitPoint = Vector3.zero;
        hitNormal = Vector3.forward;
        // Sweep 36 radial rays at chest height (1.6 m) around meadow center to hit nearest living tree trunk
        float bestDist = float.MaxValue;
        bool found = false;
        Vector3 origin = center + Vector3.up * 1.6f;
        for (int i = 0; i < 36; i++)
        {
            float ang = i * 10f * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            if (Physics.Raycast(origin, dir, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.normal.y) < 0.35f && hit.distance > 2.5f && hit.distance < bestDist)
                {
                    string n = hit.collider.gameObject.name ?? "";
                    if (hit.collider.GetComponentInParent<ScrewStructure>() == null)
                    {
                        bestDist = hit.distance;
                        hitPoint = hit.point;
                        hitNormal = hit.normal;
                        found = true;
                    }
                }
            }
        }
        return found;
    }

    private static IEnumerator TryInteractiveAimAndPlace(int recipeId, Vector3 standPos, Vector3 aimTarget, Action<bool, Vector3> onResult)
    {
        var act = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>();
        if (act == null) { onResult(false, Vector3.zero); yield break; }

        Goto(standPos);
        yield return new WaitForSeconds(0.35f);
        LookTo(aimTarget);
        yield return new WaitForSeconds(0.25f);

        ConstructionTools.PlaceStructureInteractive(recipeId);
        yield return new WaitForSeconds(0.45f);
        LookTo(aimTarget);
        yield return new WaitForSeconds(0.35f);

        var op = act._defaultPlaceOperation;
        bool ok = op != null && op.PreviewStructureNode != null && op.ShowGhostAsValid;
        Vector3 pos = op?.PreviewStructureNode != null ? op.PreviewStructureNode.transform.position : Vector3.zero;

        if (ok)
        {
            Try("placeConfirmAim", () => act.OnPlaceStructureNode());
            yield return new WaitForSeconds(0.8f);
        }
        if (act.InPlacementMode) Try("exitPlaceAim", () => act.ExitPlacementMode());
        yield return new WaitForSeconds(0.25f);
        onResult(ok, pos);
    }

    // ---------- Helpers ----------

    private record struct SpotItem(int Id, Vector3 Pos, bool IsWall);

    private static List<SpotItem> BuildVillageLayout(Vector3 b)
    {
        Vector3 G(float dx, float dz, float dy = 0f) => Ground(b.x + dx, b.z + dz) + Vector3.up * dy;
        return new List<SpotItem>
        {
            // Back row (trees, string lights, sign, wall items elevated slightly for showcase visibility)
            new(LargeTreeId,      G(-4.2f,  2.8f), false),
            new(StringLightsId,   G(-1.2f,  2.6f), false),
            new(SmallTreeId,      G( 1.8f,  2.6f), false),
            new(GreetingSignId,   G( 3.6f, -1.6f), false),
            new(WreathId,         G(-2.6f,  2.4f, 1.45f), true),
            new(StockingId,       G( 0.4f,  2.4f, 1.35f), true),

            // Mid & Front row (characters, sleigh, rug, cozy lights & gift)
            new(SnowmanId,        G(-3.6f, -0.4f), false),
            new(WoodenSantaId,    G(-1.8f, -0.5f), false),
            new(WoodenReindeerId, G( 0.2f, -0.4f), false),
            new(SantaSledId,      G( 2.4f, -0.4f), false),
            new(ChristmasRugId,   G(-0.6f, -2.6f), false),
            new(GiftBoxId,        G(-1.5f, -2.3f), false),
            new(LanternId,        G( 0.5f, -2.3f), false),
            new(CandleTrioId,     G( 1.4f, -2.3f), false),
        };
    }

    private static void VerifyInteractiveObjects(string stage, List<SpotItem> layout)
    {
        var smallTree = FindBuiltNear(SmallTreeId, layout.First(x => x.Id == SmallTreeId).Pos, 2.5f);
        var lightTr = smallTree?.transform.Find("SotfDecor_DecorLight");
        L($"INTERACT[{stage}] SmallTreeLightOn={(lightTr != null && lightTr.gameObject.activeSelf)} (expected False)");

        var str = FindBuiltNear(StringLightsId, layout.First(x => x.Id == StringLightsId).Pos, 2.5f);
        var spanTr = str?.transform.Find("SotfDecor_StretchedString");
        L($"INTERACT[{stage}] StringStretched={(spanTr != null && spanTr.gameObject.activeSelf)} (expected True)");

        var gift = FindBuiltNear(GiftBoxId, layout.First(x => x.Id == GiftBoxId).Pos, 2.5f);
        var sparkle = gift?.transform.Find("SotfDecor_GiftSparkle");
        L($"INTERACT[{stage}] GiftHasSparkle={(sparkle != null && sparkle.gameObject.activeSelf)} (expected True)");

        var sign = FindBuiltNear(GreetingSignId, layout.First(x => x.Id == GreetingSignId).Pos, 2.5f);
        var valHolder = sign?.transform.Find("SotfDecor_SignPlate/TextValue");
        string signTxt = valHolder != null && valHolder.childCount > 0 ? valHolder.GetChild(0).name : "NULL";
        L($"INTERACT[{stage}] SignText='{signTxt}' (expected '{TestSignText}')");

        var sled = FindBuiltNear(SantaSledId, layout.First(x => x.Id == SantaSledId).Pos, 2.5f);
        var seat = sled?.GetComponentInChildren<SeatTrigger>(true);
        L($"INTERACT[{stage}] SledSeatTrigger={(seat != null)}");
    }

    private static void InvokeDecorNet(string methodName, object[] args)
    {
        Try("reflect:" + methodName, () =>
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SotfDecor");
            var t = asm?.GetType("SotfDecor.DecorNetSync");
            var inst = t?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            var m = t?.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
            m?.Invoke(inst, args);
        });
    }

    private static void SetupTestEnv()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Cmd("godmode on", "locktimeofday 12:00", "enemies off");
    }

    private static void Cmd(params string[] cmds)
    {
        foreach (var c in cmds)
            Try("cmd:" + c, () => DebugConsole.Instance.SendCommand(c));
    }

    private static void Goto(Vector3 p) => Try("tp", () => { LocalPlayer.Transform.position = p; });

    private static void LookAt(float yaw, float pitch)
    {
        foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true)) r.enabled = false;
        LocalPlayer.Transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        LocalPlayer.CamRotator.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private static void LookTo(Vector3 target)
    {
        for (int i = 0; i < 3; i++)
        {
            var d = target - LocalPlayer.MainCamTr.position;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            LookAt(yaw, pitch);
        }
    }

    private static Vector3 Ground(float x, float z)
    {
        var t = Terrain.activeTerrain;
        float y = t != null ? t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y : LocalPlayer.Transform.position.y;
        return new Vector3(x, y, z);
    }

    private static Vector3 FindClearFlatSpot()
    {
        foreach (var c in new[] { new Vector2(1560f, 1020f), new Vector2(1560f, 1011f), new Vector2(LocalPlayer.Transform.position.x, LocalPlayer.Transform.position.z) })
        {
            var g = Ground(c.x, c.y);
            if (g.y > 15f) return g;
        }
        return Ground(LocalPlayer.Transform.position.x, LocalPlayer.Transform.position.z);
    }

    private static void LogRecipeInfo(int id)
    {
        var r = ConstructionTools.GetRecipe(id);
        if (r == null) { L($"RECIPE {id}: MISSING"); return; }
        var ings = new List<string>();
        if (r._ingredients != null)
            foreach (var i in r._ingredients) ings.Add($"{i.ItemId}x{i.Count}");
        L($"RECIPE {id}: '{r._displayName}' anchor={r._anchor} ings=[{string.Join(",", ings)}] built={(bool)r._builtPrefab}");
    }

    private static List<int> VerifyBookPageCountOnly(string tag)
    {
        var idxs = new List<int>();
        Try("bookCount:" + tag, () =>
        {
            var held = ItemTools.GetHeldPrefab(ItemTools.Identifiers.BlueprintBook);
            var ctrl = held?.GetComponent<BlueprintBookController>();
            if (ctrl?._pages?._pages == null) return;
            var pages = ctrl._pages._pages;
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                if (p == null) continue;
                int topId = p._topRecipe != null ? p._topRecipe._id : -1;
                if (Array.IndexOf(AllIds, topId) >= 0) idxs.Add(i);
            }
            L($"BOOK_COUNT[{tag}] totalPages={pages.Count} decorPages={idxs.Count} indices=[{string.Join(",", idxs)}]");
        });
        return idxs;
    }

    private static IEnumerator VerifyAndCaptureAllBookPages(string prefix)
    {
        var idxs = VerifyBookPageCountOnly("FIRST_ENTRY");
        if (idxs.Count == 0) yield break;

        Try("equipBook", () => LocalPlayer.Inventory.TryEquip(ItemTools.Identifiers.BlueprintBook, false, false, false));
        yield return new WaitForSeconds(2.4f);

        BlueprintBookController activeBook = null;
        foreach (var b in UnityEngine.Object.FindObjectsOfType<BlueprintBookController>())
            if (b.gameObject.activeInHierarchy) { activeBook = b; break; }

        if (activeBook != null)
        {
            for (int k = 0; k < idxs.Count; k++)
            {
                int pageIdx = idxs[k];
                Try("flip:" + pageIdx, () => activeBook.StartCoroutine(activeBook.FlipPageForward(pageIdx)));
                yield return new WaitForSeconds(1.1f);
                Try("refresh:" + pageIdx, () =>
                {
                    activeBook._currentPageIndex = pageIdx;
                    activeBook.SwapPageTexture();
                    if (activeBook._padMaterial != null) activeBook.UpdateBaseColorMapTexture(activeBook._padMaterial);
                    if (activeBook._pageMaterial != null) activeBook.UpdateBaseColorMapTexture(activeBook._pageMaterial);
                    activeBook.UpdatePageLocalization();
                    activeBook.UpdatePageObjects();
                    L($"BOOK_PAGE_{k + 1} idx={pageIdx} title='{activeBook._title?.text}' top='{activeBook._topBlueprintName?.text}' bot='{activeBook._bottomBlueprintName?.text}' prev='{activeBook._previousPageText?.text}' next='{activeBook._nextPageText?.text}'");
                });
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(Out, $"{prefix}_p{k + 1}.png"));
                yield return new WaitForSeconds(0.45f);
            }
        }

        Try("stashBook", () => LocalPlayer.Inventory.StashHeldItems(false, true));
        yield return new WaitForSeconds(0.9f);
    }

    private static IEnumerator TryInteractivePlace(int recipeId, Vector3 targetPos, Action<bool> onResult)
    {
        var act = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>();
        if (act == null) { onResult(false); yield break; }

        Goto(targetPos + new Vector3(0f, 0.3f, -2.6f));
        LookTo(targetPos);
        yield return new WaitForSeconds(0.5f);
        ConstructionTools.PlaceStructureInteractive(recipeId);
        yield return new WaitForSeconds(0.5f);

        bool ok = false;
        foreach (float pitch in new[] { 22f, 16f, 28f, 12f })
        {
            LookAt(0f, pitch);
            yield return new WaitForSeconds(0.22f);
            var op = act._defaultPlaceOperation;
            if (op?.PreviewStructureNode != null && op.ShowGhostAsValid) { ok = true; break; }
        }
        if (ok)
        {
            Try("placeConfirm", () => act.OnPlaceStructureNode());
            yield return new WaitForSeconds(0.9f);
        }
        if (act.InPlacementMode) Try("exitPlace", () => act.ExitPlacementMode());
        yield return new WaitForSeconds(0.3f);
        onResult(ok);
    }

    private static void DirectPlace(int recipeId, Vector3 pos, Quaternion rot)
    {
        var r = ConstructionTools.GetRecipe(recipeId);
        if (r == null) return;
        Try("directPlace:" + recipeId, () =>
            StructureCraftingSystem._instance.PlaceStructureNode(r, pos, rot, false, default, false, false, null));
    }

    private static void Give(StructureCraftingNode node, int itemId, int count)
    {
        Try($"give:{itemId}x{count}", () =>
        {
            for (int i = 0; i < count; i++)
                if (node) node.TryAddIngredient(itemId, 1, false);
        });
    }

    private static void FinishNode(StructureCraftingNode node)
    {
        var links = new List<(int id, int rem)>();
        foreach (var l in node._craftingIngredientLinks)
            links.Add((l.Ingredient.ItemId, l.RemainingCount));
        foreach (var (id, rem) in links)
            if (node) Give(node, id, rem);
    }

    private static StructureCraftingNode FindNodeNear(int recipeId, Vector3 pos, float radius)
    {
        foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>())
            if (n._recipe && n._recipe._id == recipeId && Vector3.Distance(n.transform.position, pos) < radius)
                return n;
        return null;
    }

    private static ScrewStructure FindBuiltNear(int recipeId, Vector3 pos, float radius)
    {
        foreach (var s in UnityEngine.Object.FindObjectsOfType<ScrewStructure>())
            if (s._recipe && s._recipe._id == recipeId && Vector3.Distance(s.transform.position, pos) < radius)
                return s;
        return null;
    }

    private static void LogAllBuiltNear(Vector3 center, float radius)
    {
        int count = 0;
        foreach (var s in UnityEngine.Object.FindObjectsOfType<ScrewStructure>())
        {
            if (Vector3.Distance(s.transform.position, center) > radius) continue;
            int id = s._recipe != null ? s._recipe._id : -1;
            if (Array.IndexOf(AllIds, id) < 0) continue;
            count++;
        }
        L($"BUILT_DECOR_COUNT_NEAR={count}/{AllIds.Length}");
    }

    private static void LogVillagePersistence(string tag, Vector3 baseSpot, List<SpotItem> layout)
    {
        int found = 0;
        var missing = new List<int>();
        float maxDist = 0f;
        foreach (var item in layout)
        {
            var s = FindBuiltNear(item.Id, item.Pos, 3f);
            if (s != null)
            {
                found++;
                maxDist = Math.Max(maxDist, Vector3.Distance(s.transform.position, item.Pos));
            }
            else
            {
                missing.Add(item.Id);
            }
        }
        var halfPos = Ground(baseSpot.x + 6.5f, baseSpot.z + 1.5f);
        var half = FindNodeNear(SmallTreeId, halfPos, 3f);
        L($"PERSIST[{tag}] built={found}/{layout.Count} maxDist={maxDist:0.00}m missing=[{string.Join(",", missing)}] halfNode={(half ? $"OK({half.CountAddedIngredients()})" : "MISSING")}");
    }

    private static IEnumerator DestroyAndAudit(string label, int recipeId, Vector3 pos)
    {
        var built = FindBuiltNear(recipeId, pos, 3f);
        if (built == null) { L($"DESTROY[{label}]: NOT_FOUND"); yield break; }
        var dest = built.GetComponent<ScrewStructureDestruction>();
        var before = CountPickupsNear(pos, 6f);
        if (dest != null) Try("destroy:" + label, () => dest.DestroyStructure());
        yield return new WaitForSeconds(2.5f);
        var still = FindBuiltNear(recipeId, pos, 3f);
        var delta = DiffCounts(before, CountPickupsNear(pos, 6f));
        L($"DESTROY[{label}]: gone={still == null} pickupsDelta={FmtCounts(delta)}");
    }

    private static Dictionary<int, int> CountPickupsNear(Vector3 center, float radius)
    {
        var map = new Dictionary<int, int>();
        foreach (var p in UnityEngine.Object.FindObjectsOfType<PickUp>())
        {
            if (Vector3.Distance(p.transform.position, center) > radius) continue;
            map[p._itemId] = map.GetValueOrDefault(p._itemId) + 1;
        }
        return map;
    }

    private static Dictionary<int, int> DiffCounts(Dictionary<int, int> before, Dictionary<int, int> after)
    {
        var d = new Dictionary<int, int>();
        foreach (var kv in after)
        {
            int diff = kv.Value - before.GetValueOrDefault(kv.Key);
            if (diff > 0) d[kv.Key] = diff;
        }
        return d;
    }

    private static string FmtCounts(Dictionary<int, int> map) =>
        map.Count == 0 ? "none" : string.Join(", ", map.OrderBy(k => k.Key).Select(k => $"{k.Key}x{k.Value}"));

    private static IEnumerator MeasureFps(string label)
    {
        FrameMs.Clear();
        _lastMs = FrameClock.Elapsed.TotalMilliseconds;
        _measuring = true;
        yield return new WaitForSeconds(5f);
        _measuring = false;
        if (FrameMs.Count == 0) { L($"FPS[{label}]: no frames"); yield break; }
        var sorted = FrameMs.OrderBy(x => x).ToList();
        double mean = sorted.Average();
        double med = sorted[sorted.Count / 2];
        double p99 = sorted[(int)(sorted.Count * 0.99)];
        L($"FPS[{label}]: n={sorted.Count} mean={mean:0.00}ms ({1000.0 / mean:0.0}fps) median={med:0.00}ms p99={p99:0.00}ms");
    }

    private static void SaveWorld() => Try("save", () => SaveGameManager.Save(SaveGameType.SinglePlayer, "DecorTest", SaveSlot));

    private static IEnumerator Shot(string name, Vector3 from, Vector3 at, float fov = 55f)
    {
        var go = new GameObject("DecorTestCam");
        var cam = go.AddComponent<Camera>();
        cam.CopyFrom(Camera.main);
        Try("hdCam", () => Camera.main.GetComponent<HDAdditionalCameraData>().CopyTo(go.AddComponent<HDAdditionalCameraData>()));
        go.transform.position = from;
        go.transform.LookAt(at);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        for (int i = 0; i < 35; i++) yield return null;
        Try("shot:" + name, () =>
        {
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(Out, name + ".jpg"), ImageConversion.EncodeToJPG(tex, 88));
            UnityEngine.Object.Destroy(tex);
        });
        UnityEngine.Object.Destroy(go);
        rt.Release();
    }

    private static void SaveLayout(Vector3 baseSpot, List<SpotItem> layout)
    {
        var lines = new List<string> { FormattableString.Invariant($"BASE {baseSpot.x} {baseSpot.y} {baseSpot.z}") };
        foreach (var it in layout)
            lines.Add(FormattableString.Invariant($"{it.Id} {it.Pos.x} {it.Pos.y} {it.Pos.z} {(it.IsWall ? 1 : 0)}"));
        File.WriteAllLines(PosFile, lines);
    }

    private static (Vector3 Base, List<SpotItem> Layout) LoadLayout()
    {
        var lines = File.ReadAllLines(PosFile);
        var bParts = lines[0].Split(' ');
        var baseSpot = new Vector3(
            float.Parse(bParts[1], CultureInfo.InvariantCulture),
            float.Parse(bParts[2], CultureInfo.InvariantCulture),
            float.Parse(bParts[3], CultureInfo.InvariantCulture));
        var list = new List<SpotItem>();
        for (int i = 1; i < lines.Length; i++)
        {
            var a = lines[i].Split(' ');
            list.Add(new SpotItem(
                int.Parse(a[0], CultureInfo.InvariantCulture),
                new Vector3(float.Parse(a[1], CultureInfo.InvariantCulture), float.Parse(a[2], CultureInfo.InvariantCulture), float.Parse(a[3], CultureInfo.InvariantCulture)),
                a[4] == "1"));
        }
        return (baseSpot, list);
    }

    private static string Fmt(Vector3 v) => FormattableString.Invariant($"({v.x:0.00},{v.y:0.00},{v.z:0.00})");
}
