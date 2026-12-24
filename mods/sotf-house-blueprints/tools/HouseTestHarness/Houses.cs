using System.Collections; using Construction; using RedLoader; using Sons.Crafting.Structures; using Sons.Gameplay.GameSetup; using Sons.Save; using SonsSdk; using TheForest.Player.Actions; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
public partial class HouseTestHarness
{
    static readonly (string name, int id)[] Kinds = { ("hut", 770110), ("lodge", 770100) };
    static string PosFile(string n) => Path.Combine(Path.GetDirectoryName(Out)!, n + ".pos");
    static Vector3 LoadPos(string n) { var v = File.ReadAllText(PosFile(n)).Split(' ').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(v[0], v[1], v[2]); }
    static StructureCraftingNode NodeNear(Vector3 p) { foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>()) if (Vector3.Distance(n.transform.position, p) < 3f) return n; return null; }
    static void Counts(StructureCraftingNode n) { foreach (var l in n._craftingIngredientLinks) L($"   {l.Ingredient.ItemId}: {l.AppliedCount}/{l.TotalCount}"); L($"   added int={n.CountAddedIngredients()}"); }
    static void Give(StructureCraftingNode node, int item, int n) => Try("add", () => { for (var k = 0; k < n; k++) node.TryAddIngredient(item, 1, false); });
    static void Save() { Try("save", () => SaveGameManager.Save(SaveGameType.SinglePlayer, "HouseTest", 999000001)); }
    static void Goto(Vector3 p) => Try("tp", () => { LocalPlayer.Transform.position = p; });
    static string Elements(Vector3 p, float r) { int s = 0, e = 0; foreach (var x in StructuresNear(p, r)) { s++; e += x.GetComponentsInChildren<StructureElement>().Length; } return $"structures={s} elements={e}"; }

    // place both houses, hand in part of the materials, save
    static IEnumerator Poc1()
    {
        Cmd("godmode on", "settimeofday 11", "enemies off");
        Try("template", () =>
        {
            var n = ConstructionTools.GetRecipe(30)._structureNodePrefab; var b = n.GetComponent<BoxCollider>(); L($"vanilla30 box {b.center} {b.size} trig={b.isTrigger}");
            var g = n.GetComponent<GroundOffsetProvider>(); foreach (var a in g._groundAnchors) L("  anchor " + a.name + " " + a.position);
            Tree(n.GetComponentInChildren<FreeFormGhostPrefab>(true).transform.GetChild(20), 0, 4);
        });
        var at = new Vector3[2];
        Try("flat", () => { at[1] = FindFlat(7f); at[0] = FindFlat(5f, 220f, at[1]); });
        // how does the game's own cabin take materials?
        var hi = at[0] + new Vector3(0, 60, 0); Try("v30", () => StructureCraftingSystem._instance.PlaceStructureNode(ConstructionTools.GetRecipe(30), hi, Quaternion.identity, false, default, false, false, null));
        yield return new WaitForSeconds(1f);
        Try("v30b", () => { var v = NodeNear(hi); Counts(v); foreach (var item in new[] { 395, 78, 406, 78, 395 }) L($"  vanilla add {item}: {v.TryAddIngredient(item, 1, false)} int={v.CountAddedIngredients()}"); v.CancelStructure(); });
        for (var i = 0; i < 2; i++)
        {
            var (name, id) = Kinds[i]; var r = ConstructionTools.GetRecipe(id); L($"== {name} recipe {(r ? r.name : "MISSING")}"); if (!r) continue;
            Try("mine", () => { var n = r._structureNodePrefab; var b = n.GetComponent<BoxCollider>(); L($"box {b.center} {b.size}"); foreach (var a in n.GetComponent<GroundOffsetProvider>()._groundAnchors) L("  anchor " + (a ? a.name + " " + a.position : "null")); Tree(n.GetComponentInChildren<FreeFormGhostPrefab>(true).transform.GetChild(30), 0, 4); });
            Goto(at[i] + new Vector3(11, 2, 0));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Try("place", () => StructureCraftingSystem._instance.PlaceStructureNode(r, at[i], Quaternion.identity, false, default, false, false, null)); L($"place ms={sw.ElapsedMilliseconds}");
            yield return new WaitForSeconds(2f);
            var node = NodeNear(at[i]); L("node " + (node ? node.name + " " + node.transform.position : "NONE")); if (!node) continue;
            File.WriteAllText(PosFile(name), FormattableString.Invariant($"{at[i].x} {at[i].y} {at[i].z}"));
            Try("ghost", () => { node.ShowGhost(true); });
            yield return new WaitForSeconds(1f);
            yield return Shot(name + "_ghost", at[i] + new Vector3(-11, 6, 9), at[i] + Vector3.up * 2f);
            foreach (var (item, n) in i == 0 ? new[] { (78, 10), (395, 20), (78, 12) } : new[] { (78, 28), (395, 80), (78, 60), (406, 12) })
            { Give(node, item, n); L($"  gave {item} x{n}, int={node.CountAddedIngredients()}"); }
            yield return new WaitForSeconds(1f); Counts(node);
            yield return Shot(name + "_part", at[i] + new Vector3(-11, 6, 9), at[i] + Vector3.up * 2f);
        }
        Save(); yield return new WaitForSeconds(4f);
    }
    // after a reload: is the progress still there? finish both, look at them, save
    static IEnumerator Poc2()
    {
        Cmd("godmode on", "settimeofday 11", "enemies off");
        foreach (var (name, id) in Kinds)
        {
            var p = LoadPos(name); Goto(p + new Vector3(-9, 3, 0)); yield return new WaitForSeconds(3f);
            var node = NodeNear(p); L($"== {name} node {(node ? node.name : "NONE")}"); if (!node) continue; Counts(node);
            var links = new List<(int, int)>(); foreach (var l in node._craftingIngredientLinks) links.Add((l.Ingredient.ItemId, l.RemainingCount));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var (item, n) in links) Give(node, item, n);
            L($"finish ms={sw.ElapsedMilliseconds}"); yield return new WaitForSeconds(5f);
            L($"node left={(bool)NodeNear(p)} {Elements(p, 12)}");
            Try("json", () => File.WriteAllText(Path.Combine(Out, name + "_built.json"), RuntimeStructureDatabase.ExportToSaveData(StructuresNear(p, 9))));
            yield return Look(name, p);
        }
        Save(); yield return new WaitForSeconds(4f);
    }
    // after another reload (with or without the mod): is everything still standing?
    static IEnumerator Poc3()
    {
        Cmd("settimeofday 11", "enemies off");
        foreach (var (name, id) in Kinds)
        {
            var p = LoadPos(name); Goto(p + new Vector3(-9, 3, 0)); yield return new WaitForSeconds(4f);
            var r = ConstructionTools.GetRecipe(id); L($"== {name} recipe {(r ? r.name : "not registered")} {Elements(p, 12)}"); yield return Look(name, p);
        }
    }
    // an unfinished blueprint in a world loaded with or without the mod, then saved again
    static IEnumerator Poc4()
    {
        foreach (var (name, id) in Kinds)
        {
            var p = LoadPos(name); Goto(p + new Vector3(-9, 3, 0)); yield return new WaitForSeconds(3f);
            var node = NodeNear(p); L($"== {name} node {(node ? node.name + " int=" + node.CountAddedIngredients() : "NONE")} {Elements(p, 9)}");
        }
        Save(); yield return new WaitForSeconds(4f);
    }
    static int _spawns;
    // leave to the title screen, load the same world again in the same session, place and finish a hut
    static IEnumerator Again()
    {
        if (++_spawns == 1)
        {
            SdkEvents.OnSonsSceneInitialized.Subscribe(s => { if (s == ESonsScene.Title) Reload().RunCoro(); });
            L("leaving"); Try("quit", () => Sons.Gui.PauseMenu.QuitToTitleSkipConfirm()); yield break;
        }
        yield return Poc3();
        var at = LoadPos("hut") + new Vector3(0, 0, 14); Try("place", () => StructureCraftingSystem._instance.PlaceStructureNode(ConstructionTools.GetRecipe(770110), at, Quaternion.identity, false, default, false, false, null));
        yield return new WaitForSeconds(2f); var node = NodeNear(at); L("second session node " + (node ? node.name : "NONE")); if (!node) yield break;
        var links = new List<(int, int)>(); foreach (var l in node._craftingIngredientLinks) links.Add((l.Ingredient.ItemId, l.RemainingCount));
        foreach (var (item, n) in links) Give(node, item, n);
        yield return new WaitForSeconds(4f); L($"second session: node left={(bool)NodeNear(at)} {Elements(at, 6)}"); yield return Shot("second_session", at + new Vector3(-9, 4, 6), at + Vector3.up * 1.5f);
    }
    static IEnumerator Reload()
    {
        yield return new WaitForSeconds(6f);
        Try("load", () => Resources.FindObjectsOfTypeAll<Sons.Gui.LoadMenu>().First(x => x.name == "SinglePlayerLoadPanel").LoadSlotActivated(999000001, SaveGameManager.GetData<GameStateData>(SaveGameType.SinglePlayer, 999000001)));
    }
    static IEnumerator Look(string name, Vector3 p)
    {
        var big = name == "lodge";
        Try("rays", () => { foreach (var (n, o, d) in new[] { ("roof", new Vector3(.4f, 12, .9f), Vector3.down), ("wall", new Vector3(3f, 1.2f, 9), Vector3.back), ("floor", new Vector3(-1.4f, 2, -.9f), Vector3.down), ("floor2", new Vector3(3f, 4.2f, -1f), Vector3.down) })
            if (Physics.Raycast(p + o, d, out var h, 14f)) L($"  ray {n}: {h.collider.name} at {h.point - p}"); else L($"  ray {n}: nothing"); });
        Try("grid", () =>
        {
            foreach (var (n, y, x0, x1, z0, z1) in big ? new[] { ("ground floor", 1.6f, -4.3f, 4.3f, -4.2f, 4.2f), ("loft", 4.3f, 2.5f, 4.2f, -2f, 2f) } : new[] { ("ground floor", 1.6f, -2f, 2f, -2f, 2f) })
            {
                int hit = 0, all = 0; for (var x = x0; x <= x1; x += .11f) for (var z = z0; z <= z1; z += .11f) { all++; if (Physics.SphereCast(p + new Vector3(x, y, z), .1f, Vector3.down, out var h, 5f) && h.collider.GetComponentInParent<Structure>()) hit++; }
                L($"  solid under foot, {n}: {hit}/{all}");
            }
        });
        var s = big ? 1.5f : 1f; var c = p + Vector3.up * (big ? 2.6f : 1.8f);
        yield return Shot(name + "_front", p + new Vector3(-9.5f * s, 3.2f, 5.5f * s), c); yield return Shot(name + "_back", p + new Vector3(9 * s, 5f, -7 * s), c);
        yield return Shot(name + "_gable", p + new Vector3(-9f * s, 2f, 0), c);
        yield return Shot(name + "_inside", p + (big ? new Vector3(-1.9f, 2f, -3.8f) : new Vector3(-1.9f, 1.8f, -1.8f)), p + (big ? new Vector3(2.5f, 2.2f, 1.5f) : new Vector3(1, 1.2f, 1)), 80f);
        if (big) yield return Shot(name + "_loft", p + new Vector3(4.2f, 4.7f, -.3f), p + new Vector3(-1f, 3.2f, .6f), 80f);
        var f0 = Time.frameCount; var t0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(3f); L($"  fps={(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0}");
    }
}
