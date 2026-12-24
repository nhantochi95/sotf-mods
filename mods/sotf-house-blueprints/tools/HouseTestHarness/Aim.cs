using System.Collections; using System.Linq; using Construction; using Sons.Crafting.Structures; using SonsSdk; using TheForest.Player.Actions; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
public partial class HouseTestHarness
{
    static PlayerStructurePlaceAction Act => LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>();
    // hold the player's own view still so the game's aiming code sees it
    static void LookAt(float yaw, float pitch)
    {
        foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true)) r.enabled = false;
        LocalPlayer.Transform.rotation = Quaternion.Euler(0, yaw, 0);
        LocalPlayer.CamRotator.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }
    static string Verdict(PlayerStructurePlaceAction act, bool blockers)
    {
        var op = act._defaultPlaceOperation; var node = op.PreviewStructureNode; if (!node) return "no preview";
        var s = $"dist={Vector3.Distance(node.transform.position, LocalPlayer.Transform.position):0.0} target={op.HasValidPlacementTarget} ok={op.ShowGhostAsValid}";
        var ray = LocalPlayer.MainCamTr; s += $" cam={ray.eulerAngles.x:0}"; if (!blockers) return s;
        try { s += $" groundAnchors={node.GetComponent<GroundOffsetProvider>().CheckGroundAtAnchors()}"; } catch (Exception e) { s += " anchors:" + e.Message.Split('\n')[0]; }
        var box = node.GetComponent<BoxCollider>(); var t = box.transform; var mask = (int)op._invalidOverlapsLayerMask;
        s += $" box={box.center}/{box.size} mask={mask:X}";
        foreach (var c in Physics.OverlapBox(t.TransformPoint(box.center), box.size / 2, t.rotation, mask, QueryTriggerInteraction.Collide).Take(12)) if (!c.transform.IsChildOf(t)) s += $"\n      hit {c.name} layer={LayerMask.LayerToName(c.gameObject.layer)} trigger={c.isTrigger} in {c.transform.root.name}";
        return s;
    }
    static IEnumerator Aim()
    {
        Cmd("godmode on", "settimeofday 11", "enemies off");
        foreach (var id in new[] { 30, 770110, 770100 }) Try("recipe", () => { var r = ConstructionTools.GetRecipe(id); L($"{id}: min={r._minPlaceDistance} mult={r._maxDistanceMultiplier} mode={r._placeMode} radius={r._castRadiusFormula} override={r._useOverridePlacementSize}/{r._overridePlacementSize} depth={r._placementDepthSizeRatio} ownMask={r._useOverrideOverlapsLayerMask}/{(int)r._overrideOverlapsLayerMask:X} anchor={r._anchor} autoFoundation={r._autoFoundation}"); });
        var act = Act; L($"ray={act._defaultPlaceOperation._rayTransform?.name} range={act._defaultPlaceOperation._maxPlacementRange} angle={act._defaultPlaceOperation._placementRayAngleOffset}");
        var clear = new List<(float bump, Vector3 pos)>(); var ids = new[] { (770100, 9.5f), (770110, 7f), (30, 7f) }.Where(x => ConstructionTools.GetRecipe(x.Item1)).ToArray(); var solid = (int)act._defaultPlaceOperation._invalidOverlapsLayerMask & ~LayerMask.GetMask("Terrain");
        foreach (var region in Meadows(9))
        {
            Goto(region + new Vector3(0, 1.5f, 0)); yield return new WaitForSeconds(3f); var found = 0;
            for (var dx = -36f; dx <= 36; dx += 4) for (var dz = -36f; dz <= 36; dz += 4)
            {
                var c = Ground(region.x + dx, region.z + dz); float lo = 1e9f, hi = -1e9f;
                for (var i = -5f; i <= 5; i += 2.5f) for (var j = -5f; j <= 5; j += 2.5f) { var h = Ground(c.x + i, c.z + j).y; lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
                if (hi - lo > 1f || Physics.CheckBox(c + Vector3.up * 3.6f, new Vector3(5.6f, 3.3f, 5.6f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                found++; clear.Add((hi - lo, c));
            }
            L($"region {region} clear={found}"); if (clear.Count > 12) break;
        }
        clear.Sort((x, y) => x.bump.CompareTo(y.bump)); clear.RemoveAll(x => x.bump < .05f && x.pos != clear[0].pos); var tried = new List<Vector3>(); var done = new HashSet<int>(); var won = 0;
        foreach (var (bump, c) in clear)
        {
            if (tried.Count >= 4 || won >= 2) break; if (tried.Any(q => (q - c).magnitude < 9)) continue; tried.Add(c);
            foreach (var (id, away) in ids)
            {
                if (done.Contains(id)) continue;
                Goto(Ground(c.x, c.z - away) + Vector3.up * .3f); LookAt(0, 14); yield return new WaitForSeconds(tried.Count == 1 ? 3f : 1.2f);
                ConstructionTools.PlaceStructureInteractive(id); yield return new WaitForSeconds(.8f); var ok = false;
                foreach (var pitch in new[] { 20f, 16f, 13f, 11f, 9f, 7f })
                {
                    LookAt(0, pitch); yield return new WaitForSeconds(.3f); var op = act._defaultPlaceOperation; ok = op.ShowGhostAsValid; var space = "";
                    try { space = op.CheckIfPlacementSpaceIsValid(op.PreviewStructureNode, 0).ToString(); } catch (Exception e) { space = e.Message.Split('\n')[0]; }
                    L($"  {id} bump={bump:0.00} pitch={pitch} space={space} {Verdict(act, pitch == 13f && !ok)}"); if (ok) break;
                }
                if (!ok) { LookAt(0, 13); yield return new WaitForSeconds(.4f); Try("why", () => Why(act)); }
                yield return new WaitForSeconds(.2f); Screen($"aim{tried.Count}_{id}"); yield return new WaitForSeconds(.4f);
                if (ok) { won++; done.Add(id); act.OnPlaceStructureNode(); yield return new WaitForSeconds(1.5f); var n = UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>().FirstOrDefault(x => x._recipe && x._recipe._id == id && Vector3.Distance(x.transform.position, LocalPlayer.Transform.position) < 15); L($"  PLACED {id}: {(n ? n.name + " " + n.transform.position + " int=" + n.CountAddedIngredients() : "NONE")} mode={act.InPlacementMode}"); Screen($"placed_{id}"); yield return new WaitForSeconds(.4f); if (n) yield return Shot("handplaced_" + id, n.transform.position + new Vector3(-12, 6, -11), n.transform.position + Vector3.up * 2);
                    if (n && id != 30)
                    {
                        var at = n.transform.position; var stage = 0; var links = new List<(int, int)>(); foreach (var l in n._craftingIngredientLinks) links.Add((l.Ingredient.ItemId, l.TotalCount));
                        foreach (var (item, count) in links) { Give(n, item, count); if (id == 770100) { yield return new WaitForSeconds(.3f); yield return Shot("grow_" + ++stage, at + new Vector3(-12, 6, -11), at + Vector3.up * 2); } if (!n) break; }
                        yield return new WaitForSeconds(3f); L($"  FINISHED {id}: node left={(bool)n} {Elements(at, 8)}"); yield return Shot("done_" + id, at + new Vector3(-12, 6, -11), at + Vector3.up * 2);
                        Goto(at + new Vector3(0, 0, -30)); 
                    }
                    else if (n) Try("cancel", () => n.CancelStructure()); break; }
                if (act.InPlacementMode) Try("exit", () => act.ExitPlacementMode()); yield return new WaitForSeconds(.4f);
            }
            if (won >= 2) yield break;
        }
    }
    // which colliders does the game itself count, and which group has to go before it says yes
    static void Why(PlayerStructurePlaceAction act)
    {
        var op = act._defaultPlaceOperation; var node = op.PreviewStructureNode; if (!node) { L("   no node"); return; }
        L($"   game mask={(int)op.GetOverlapsLayerMask():X} threshold={op._placementBoundsThreshold} colliders={node._colliders?.Count} nodePos={node.transform.position} terrain={Ground(node.transform.position.x, node.transform.position.z).y:0.00} areaMask={op.PassesAreaMask(op._recipe)} water={op._recipe._blockPlacementUnderwater}");
        L("   space by foundation height: " + string.Join(" ", new[] { 0f, .1f, .2f, .3f, .4f }.Select(h => h + "=" + op.CheckIfPlacementSpaceIsValid(node, h))));
        var land = LayerMask.GetMask("Terrain"); var g0 = node.GetComponent<GroundOffsetProvider>(); var y0 = node.transform.position.y;
        float Hit(Vector3 at) => Physics.Raycast(at + Vector3.up * 5, Vector3.down, out var h, 20, land) ? h.point.y - y0 : float.NaN;
        var line = "   anchors (local y | land above node): "; if (g0._groundAnchors != null) foreach (var a in g0._groundAnchors) line += a ? $"{a.position.y - y0:0.00}|{Hit(a.position):0.00} " : "null "; L(line);
        var got = g0.TryCalculateHeight(out var height); L($"   TryCalculateHeight={got} {height - y0:0.00} layers={(int)g0._groundLayers:X} alsoRecipeAnchors={g0._alsoCheckRecipeAnchors}");
        var bx = node.GetComponent<BoxCollider>(); var top = -9f; for (var i = -.5f; i <= .5f; i += .1f) for (var j = -.5f; j <= .5f; j += .1f) top = Math.Max(top, Hit(node.transform.TransformPoint(bx.center + new Vector3(bx.size.x * i, 0, bx.size.z * j)))); L($"   highest land under box={top:0.00}, box bottom={bx.center.y - bx.size.y / 2:0.00}");
        var seen = new List<Collider>(); foreach (var c in op._overlapCastResults) if (c && !c.transform.IsChildOf(node.transform)) seen.Add(c);
        L($"   game overlap list ({op._overlapCastResults.Length} slots): " + string.Join(", ", seen.GroupBy(c => LayerMask.LayerToName(c.gameObject.layer) + "/" + c.name.Split('(')[0]).Select(g => g.Key + "x" + g.Count())));
        var off = new List<Collider>();
        foreach (var g in seen.GroupBy(c => LayerMask.LayerToName(c.gameObject.layer) + (c.isTrigger ? " trigger" : "")).ToArray())
        {
            foreach (var c in g) { c.enabled = false; off.Add(c); }
            Physics.SyncTransforms(); L($"   without {g.Key}: space={op.CheckIfPlacementSpaceIsValid(node, 0)}");
        }
        foreach (var c in off) if (c) c.enabled = true;
    }
    static Vector3 Ground(float x, float z) { var t = Terrain.activeTerrain; return new Vector3(x, t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y, z); }
    // flat dry ground, far apart, flattest first
    static List<Vector3> Meadows(int count)
    {
        var t = Terrain.activeTerrain; var p = LocalPlayer.Transform.position; var all = new List<(float d, Vector3 pos)>();
        for (var dx = -900f; dx <= 900; dx += 14) for (var dz = -900f; dz <= 900; dz += 14)
        {
            float lo = 1e9f, hi = -1e9f; for (var a = -12; a <= 12; a += 6) for (var b = -12; b <= 12; b += 6) { var h = t.SampleHeight(new Vector3(p.x + dx + a, 0, p.z + dz + b)) + t.transform.position.y; lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            if (lo > 17 && hi - lo > .02f) all.Add((hi - lo, new Vector3(p.x + dx, hi, p.z + dz)));
        }
        all.Sort((a, b) => a.d.CompareTo(b.d)); var r = new List<Vector3>(); foreach (var (x, z) in new[] { (1560f, 1030f), (1570f, 1045f), (1550f, 1040f) }) r.Add(new Vector3(x, t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y, z)); // the open meadow seen in an earlier run
        foreach (var (_, pos) in all) { if (r.Count >= count) break; if (r.All(q => (q - pos).magnitude > 60)) r.Add(pos); }
        return r;
    }
}
