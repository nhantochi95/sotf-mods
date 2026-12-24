using System.Collections; using System.Linq; using Construction; using Sons.Crafting.Structures; using SonsSdk; using SotfHouseBlueprints; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
// The drawing tool as a player uses it: aim, click a corner, stretch, click; then two storeys on top
public partial class HouseTestHarness
{
    static void LookTo(Vector3 p) { for (var i = 0; i < 3; i++) { var d = p - LocalPlayer.MainCamTr.position; LookAt(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); } }
    static bool Mouse => Sons.Input.InputSystem.InputMapping.@default.PrimaryAction.enabled;
    static readonly List<Part> Built = new();
    static string State() => $"active={Designer.Active} storeyMode={Designer.StoreyMode} part={Designer.Current?.House.Name ?? "-"} problem={Designer.Problem ?? "-"} pos={Designer.Position} yaw={Designer.Rotation.eulerAngles.y:0}";
    static StructureCraftingNode Node(Func<StructureCraftingNode, bool> f) { foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>()) if (n._recipe && f(n)) return n; return null; }
    static void Fill(StructureCraftingNode node, float share = 1) { var links = new List<(int, int)>(); foreach (var l in node._craftingIngredientLinks) links.Add((l.Ingredient.ItemId, l.RemainingCount)); foreach (var (item, n) in links) { if (!node) break; Give(node, item, (int)(n * share)); if (share < 1) break; } }
    static IEnumerator Design()
    {
        Cmd("godmode on", "settimeofday 11", "enemies off"); var at = Ground(1560, 1011);
        Goto(at + new Vector3(-1, .5f, -9)); yield return new WaitForSeconds(5f);
        var f0 = Time.frameCount; var t0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2f); L($"fps idle={(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0} cursor={Cursor.visible}");
        LookTo(Ground(at.x - 4.5f, at.z - 3.4f)); yield return null; LookAt(0, 14); Designer.Start(); yield return new WaitForSeconds(.5f); LookTo(Ground(at.x - 4.5f, at.z - 3.4f)); yield return new WaitForSeconds(.3f); L("corner: " + State()); L($"mouse action while drawing={Sons.Input.InputSystem.InputMapping.@default.PrimaryAction.enabled}"); Screen("1_corner"); yield return new WaitForSeconds(.3f);
        Designer.Click();
        foreach (var (x, z) in new[] { (-1f, -1f), (1f, 1f), (4.6f, 3.4f) }) { LookTo(Ground(at.x + x, at.z + z)); yield return new WaitForSeconds(.3f); L($"stretch to {x},{z}: " + State()); }
        Screen("2_stretch"); yield return new WaitForSeconds(.3f);
        f0 = Time.frameCount; t0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2f); L($"fps while drawing={(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0}");
        var where = Designer.Position; var turn = Designer.Rotation; Designer.Click(); yield return new WaitForSeconds(1f);
        for (var level = 0; level < 3; level++)
        {
            var up = Vector3.up * 2.7f; var here = level == 0 ? where : where + up * (level - 1);
            if (level > 0)
            {
                // from outside for the first storey, standing on the new floor for the second
                Goto(level == 1 ? at + new Vector3(-1, .5f, -9) : where + turn * new Vector3(-3.6f, 0, -2.6f) + up + Vector3.up * .8f); yield return new WaitForSeconds(1.5f);
                LookTo(here + turn * new Vector3(3, .4f, level == 1 ? -2.5f : 2)); yield return new WaitForSeconds(.3f); L($"  mouse action before={Mouse}"); Designer.Start(); yield return new WaitForSeconds(.5f); L($"level {level}: " + State()); Screen($"3_storey{level}"); yield return new WaitForSeconds(.3f);
                if (Designer.Current == null || Designer.Problem != null) yield break;
                Built.Add(Designer.Current); Designer.Click(); L($"  mouse action after={Mouse}"); yield return new WaitForSeconds(1f);
            }
            var node = Node(n => Part.Find(n._recipe._id) != null); L($"  mouse action={Sons.Input.InputSystem.InputMapping.@default.PrimaryAction.enabled} node {(node ? node._recipe.name + " " + node.transform.position : "NONE")} active={Designer.Active}"); if (!node) yield break;
            if (level == 1) { Fill(node, .5f); Designer.Start(); yield return new WaitForSeconds(.4f); L("  again over an unfinished one: " + State()); Designer.Stop(); yield return Shot("4_half", here + new Vector3(-10, 5, -9), here + Vector3.up * 2); }
            if (level == 0) yield return Stuck(node, at);
            if (node) Fill(node); yield return new WaitForSeconds(3f); L($"  finished, node left={(bool)node}"); Floors(where);
            foreach (var torch in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>()) if (torch._recipe && torch._recipe._id == 53) { L($"  torch {torch.transform.position - here}"); Fill(torch); }
            yield return new WaitForSeconds(2.5f); L($"  torch blueprints left={(bool)Node(n => n._recipe._id == 53)} mouse action={Mouse}");
        }
        File.WriteAllText(PosFile("design"), FormattableString.Invariant($"{where.x} {where.y} {where.z}"));
        Climb(where, turn); yield return Shot("5_done", where + new Vector3(-15, 8, -13), where + Vector3.up * 3); yield return Shot("6_inside", where + turn * new Vector3(-4.6f, 2f, -.9f), where + turn * new Vector3(0, 1.7f, -1.4f), 85); yield return Shot("7_upstairs", where + turn * new Vector3(3.8f, 4.6f, 2.7f), where + turn * new Vector3(-2, 4, -1), 85);
        Cmd("settimeofday 23"); yield return new WaitForSeconds(2f); yield return Shot("8_night", where + turn * new Vector3(-4.6f, 2f, -.9f), where + turn * new Vector3(0, 1.7f, -1.4f), 85); Cmd("settimeofday 11");
        // a floor left half built has to survive the save as well
        var open = Ground(at.x, at.z - 14); Goto(open + new Vector3(-6, .5f, 0)); yield return new WaitForSeconds(2f); Try("open", () => StructureCraftingSystem._instance.PlaceStructureNode(ConstructionTools.GetRecipe(Part.Find(Part.Kinds.Floor, 2, 2).House.RecipeId), open, Quaternion.identity, false, default, false, false, null)); yield return new WaitForSeconds(1f);
        var half = Node(n => Part.Find(n._recipe._id) != null); Fill(half, .5f); yield return new WaitForSeconds(1f); L("half floor before saving:"); Counts(half);
        Save(); yield return new WaitForSeconds(4f);
    }
    // a half-built floor, then one that has everything but stays open, then the storey from odd places and with a weapon in hand
    static IEnumerator Stuck(StructureCraftingNode node, Vector3 at)
    {
        var mid = node.transform.position + Vector3.up * .5f; Fill(node, .5f); yield return new WaitForSeconds(1f);
        LookTo(mid); yield return null; Designer.Start(); yield return new WaitForSeconds(.4f); L("  half floor: " + State()); Screen("s1_half"); yield return new WaitForSeconds(.3f);
        Designer.Click(); Designer.SwitchMode(); yield return new WaitForSeconds(.3f); L("  half floor, other mode: " + State()); Designer.Click(); LookTo(mid + Vector3.right * 3); yield return new WaitForSeconds(.3f); L("  red click must not keep a corner: " + State()); Designer.SwitchMode();
        var total = 0; foreach (var l in node._craftingIngredientLinks) total += l.TotalCount;
        Try("full", () => node.SetAddedIngredients(total, true)); Counts(node); LookTo(mid); yield return new WaitForSeconds(.6f); L($"  full but open: node={(bool)node} " + State()); Screen("s2_stuck");
        var t0 = Time.time; while (node && Time.time < t0 + 15) yield return null; L($"  stuck floor finished={!node} after {Time.time - t0:0.0}s"); yield return new WaitForSeconds(1.5f);
        L("  same aim: " + State()); Designer.Stop();
        Try("katana", () => LocalPlayer.Inventory.AddItem(367, 1)); Try("equip", () => LocalPlayer.Inventory.TryEquip(367, false)); yield return new WaitForSeconds(3f);
        LookTo(mid); yield return null; Designer.Start(); yield return new WaitForSeconds(.7f); L("  weapon in hand: " + State()); Screen("s3_weapon"); yield return new WaitForSeconds(.3f); Designer.Stop();
        Goto(mid + Vector3.up * .5f); yield return new WaitForSeconds(1.5f); LookAt(30, 0); yield return null; Designer.Start(); yield return new WaitForSeconds(.7f); L("  standing on it, looking level: " + State()); Screen("s4_standing"); yield return new WaitForSeconds(.3f);
        Designer.SwitchMode(); yield return new WaitForSeconds(.3f); L("  switched: " + State()); Designer.SwitchMode(); LookAt(30, -40); Goto(at + new Vector3(-1, .5f, -12)); yield return new WaitForSeconds(1f); L("  looking at the sky: " + State()); Designer.Stop();
    }
    static IEnumerator Design2()
    {
        Cmd("settimeofday 11", "enemies off"); var where = LoadPos("design"); Goto(where + new Vector3(-9, 2, 0)); yield return new WaitForSeconds(5f); Floors(where); yield return Shot("reload", where + new Vector3(-15, 8, -13), where + Vector3.up * 3);
        var f0 = Time.frameCount; var t0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(3f); L($"fps near house={(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):0}");
        foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>()) if (l.transform.root.name.Contains("Torch") && Vector3.Distance(l.transform.position, where) < 14)
        {
            var root = l.transform.root; var b = new Bounds(); var first = true; foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) { if (first) b = r.bounds; else b.Encapsulate(r.bounds); first = false; }
            L($"torch {root.name} pos={root.position - where} forward={root.forward} model middle, own axes={root.InverseTransformPoint(b.center)} light={root.InverseTransformPoint(l.transform.position)} size={b.size}"); var way = root.forward; yield return Shot("torch", root.position + way * 1.4f + Vector3.Cross(way, Vector3.up) * 1.2f + Vector3.up * .3f, root.position, 60); break;
        }
        var half = Node(n => Part.Find(n._recipe._id) != null); L($"half floor after loading: {(half ? half._recipe.name + " " + half.transform.position : "LOST")}"); if (half) { Counts(half); Fill(half); yield return new WaitForSeconds(2f); L($"  filled up after loading, finished={!half}"); }
        Goto(where + new Vector3(0, 1, 0)); yield return new WaitForSeconds(1f); yield return Walk(where, Part.Kinds.Storey, 0); yield return Walk(where, Part.Kinds.StoreyTurned, 2.7f);
    }
    // the player's own body walks up, then stands in the storey above
    static IEnumerator Walk(Vector3 where, Part.Kinds kind, float up)
    {
        var part = Part.Find(kind, 5, 4); if (part == null) yield break; var (x, z) = part.Stairs; var way = kind == Part.Kinds.Storey ? 1 : -1; var me = LocalPlayer.FpCharacter;
        Goto(where + part.Corner(way > 0 ? x - .5f : x + 1.5f, z + .5f, up + .4f)); LookAt(way * 90, 0); yield return new WaitForSeconds(1.5f);
        var line = $"walk {kind}: capsule={me._primaryCollider.height:0.00}/{me._primaryCollider.radius:0.00} from height {LocalPlayer.Transform.position.y - where.y - up:0.00} |";
        for (var i = 0; i < 12; i++) { for (var t0 = Time.time; Time.time < t0 + .25f;) { me.SetOverrideMovement(new Vector2(0, 1)); yield return null; } var p = LocalPlayer.Transform.position - where; line += $" {p.x:0.0},{p.y - up:0.0}"; }
        L(line); line = "  down:"; Goto(where + part.Corner(way > 0 ? x + 1.6f : x - .6f, z + .5f, up + 2.7f + .4f)); LookAt(way * -90, 0); yield return new WaitForSeconds(1.2f);
        for (var i = 0; i < 12; i++) { for (var t0 = Time.time; Time.time < t0 + .25f;) { me.SetOverrideMovement(new Vector2(0, 1)); yield return null; } var p = LocalPlayer.Transform.position - where; line += $" {p.x:0.0},{p.y - up:0.0}"; }
        L(line); Screen("walk_" + kind); yield return new WaitForSeconds(.4f);
    }
    // room for a standing player on every step, in front of the stairs and at the top
    static void Climb(Vector3 at, Quaternion turn)
    {
        for (var level = 0; level < Built.Count; level++)
        {
            var part = Built[level]; var (x, z) = part.Stairs; var way = part.Kind == Part.Kinds.Storey ? 1 : -1; var bad = "";
            for (var t = -.8f; t <= 1.8f; t += .1f)
            {
                var c = way > 0 ? x + t : x + 1 - t; var p = at + turn * part.Corner(c, z + .5f) + Vector3.up * (level * 2.7f + 3.6f);
                var h = Physics.SphereCast(p, .15f, Vector3.down, out var hit, 5f, ~LayerMask.GetMask("Player")) ? hit.point : p; var foot = h + Vector3.up * .5f;
                var block = Physics.OverlapCapsule(foot, h + Vector3.up * 1.6f, .3f, -1, QueryTriggerInteraction.Ignore).FirstOrDefault(k => !k.transform.IsChildOf(LocalPlayer.Transform) && k.GetComponentInParent<Structure>()); if (block) bad += $" {t:0.0}:{block.name}@{block.transform.position.y - h.y:0.0}"; if (t is > -.05f and < .05f or > .95f and < 1.05f) L($"  climb {level} t={t:0.0} height={h.y - at.y:0.00}");
            }
            L($"  climb {level} blocked:{(bad == "" ? " none" : bad)}");
        }
    }
}
