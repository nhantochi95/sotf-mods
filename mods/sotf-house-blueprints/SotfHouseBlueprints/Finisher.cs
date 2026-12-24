using Construction;
using RedLoader;
using Sons.Crafting.Structures;
using SonsSdk;
using UnityEngine;

namespace SotfHouseBlueprints;

/// <summary>
/// Runs when a storey is finished: links its posts and stairs to the logs they stand on, which the game does for logs
/// placed by hand, and puts up blueprints of the game's own wall torches. Also finishes blueprints that have all their
/// material but stay open, which was seen in co-op.
/// </summary>
public static class Finisher
{
    const int WallTorch = 53, PillarOnBeam = 5, BeamEndStands = 12, BeamEnd = 1, StuckAfter = 4;
    const float TorchHeight = 1.7f, TorchReach = .48f;

    static readonly Dictionary<int, (StructureCraftingNode node, Part part, Vector3 pos, Quaternion rot)> Open = new();
    static readonly Dictionary<int, int> Full = new(); // seconds a blueprint has had all its material
    static float _next;

    public static void Clear() { Open.Clear(); Full.Clear(); }

    public static void Update()
    {
        if (Time.time < _next || BoltNetwork.isClient) return; // the host owns the buildings
        _next = Time.time + 1f;
        foreach (var (id, item) in Open.ToArray())
        {
            if (item.node) continue;
            Open.Remove(id);
            try { Finish(item.part, item.pos, item.rot); } catch (Exception e) { RLog.Error($"[SotfHouseBlueprints] {item.part.House.Name}: {e}"); }
        }
        var stuck = new List<StructureCraftingNode>();
        foreach (var node in StructureCraftingSystem._instance._activeStructureNodes)
        {
            if (!node || !node._recipe || Part.Find(node._recipe._id) is not { } part) continue;
            var id = node.GetInstanceID();
            if (part.IsStorey) Open[id] = (node, part, node.transform.position, node.transform.rotation);
            if (Missing(node) != "") Full.Remove(id);
            else if ((Full[id] = Full.GetValueOrDefault(id) + 1) == StuckAfter) stuck.Add(node); // tried once, outside the loop: it changes the list
        }
        foreach (var node in stuck)
        {
            RLog.Msg($"[SotfHouseBlueprints] {node._recipe.name} has all its material but stayed open, finishing it");
            try { node.StructureCompleted(false); } catch (Exception e) { RLog.Error($"[SotfHouseBlueprints] {e}"); }
        }
    }

    /// <summary>The material a blueprint still needs, empty when it has everything.</summary>
    public static string Missing(StructureCraftingNode node)
    {
        var rest = new List<string>();
        foreach (var link in node._craftingIngredientLinks) if (link.RemainingCount > 0) rest.Add($"{link.RemainingCount} {House.ItemName(link.Ingredient.ItemId)}");
        return string.Join(", ", rest);
    }

    static void Finish(Part part, Vector3 pos, Quaternion rot)
    {
        var reach = Part.Cell * Part.MaxCells; bool Near(Structure s) => (s.transform.position - pos).sqrMagnitude < reach * reach;
        var pillars = Designer.Structures<PilarStructure>(2).Where(Near).ToList(); var beams = Designer.Structures<BeamStructure>(3).Where(Near).ToList(); var ground = Designer.Structures<FakePilarStructure>(1).Where(Near).ToList();
        var changed = new Dictionary<int, Structure>(); int links = 0, feet = 0;
        void Link(Structure from, int slot, Structure to) { if (from._structures[slot]) return; from.SetStructureAtDir(slot, to.Cast<IStructure>()); changed[from.GetInstanceID()] = from; links++; }
        bool At(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < .01f;
        Vector3 World(float x, float z, float h = 0) => pos + rot * part.Corner(x, z, h);
        bool Sloped(BeamStructure b) { var e = b.GetFirstElement(); return e && Mathf.Abs(e.transform.forward.y) > .2f; }

        for (var x = 0; x <= part.Nx; x++) for (var z = 0; z <= part.Nz; z++)
        {
            var p = World(x, z); var foot = pillars.Find(s => At(s.transform.position, p)); if (!foot) continue;
            feet++;
            foreach (var beam in beams)
            {
                var start = At(beam.transform.position, p); if (!start && !At(beam.transform.position + beam.transform.forward * Part.Cell, p) || Sloped(beam)) continue;
                Link(foot, PillarOnBeam, beam); Link(beam, BeamEndStands + (start ? 0 : 1), foot);
            }
        }
        if (feet == 0) return; // cancelled, not finished

        var (sx, sz) = part.Stairs; var way = part.Kind == Part.Kinds.Storey ? 1 : -1; int top = way > 0 ? sx + 1 : sx, low = way > 0 ? sx : sx + 1;
        foreach (var z in new[] { sz, sz + 1 })
        {
            var log = beams.Find(b => At(b.transform.position, World(top, z, Part.StoreyHeight)) && Sloped(b)); var p = World(low, z);
            var post = (Structure?)ground.Find(s => At(s.transform.position, p)) ?? pillars.Find(s => At(s.transform.position + Vector3.up * Part.StoreyHeight, p));
            if (!log || !post) continue;
            Link(log!, BeamEnd, post!);
            var d = Quaternion.Inverse(post!.transform.rotation) * (World(top, z) - p); Link(post, Mathf.Abs(d.z) > Mathf.Abs(d.x) ? d.z < 0 ? 0 : 1 : d.x < 0 ? 2 : 3, log!);
        }
        foreach (var structure in changed.Values) RuntimeStructureDatabase.EditedStructureLinks(structure);
        Torches(part, pos, rot, (low, sz + (way > 0 ? 0 : 1), -way));
        RLog.Msg($"[SotfHouseBlueprints] {part.House.Name} finished: {feet} posts, {links} links");
    }

    /// <summary>One at the foot of the stairs, the others in the corners: two in a small storey, four in a big one.</summary>
    static void Torches(Part part, Vector3 pos, Quaternion rot, (int x, int z, int side) stairs)
    {
        var recipe = ConstructionTools.GetRecipe(WallTorch); if (!recipe) return;
        int nx = part.Nx, nz = part.Nz; var spots = new List<(int x, int z, Vector3 to)> { (stairs.x, stairs.z, new Vector3(stairs.side, 0, 0)), (0, 0, new Vector3(1, 0, 1)), (nx, nz, new Vector3(-1, 0, -1)) };
        if (nx * nz > 12) { spots.Add((nx, 0, new Vector3(-1, 0, 1))); spots.Add((0, nz, new Vector3(1, 0, -1))); }
        bool prevCrafting = Sons.Input.InputSystem.GetState(TheForest.Utils.InputState.StructureCrafting);
        foreach (var (x, z, to) in spots)
        {
            var way = rot * to.normalized; var at = pos + rot * part.Corner(x, z, TorchHeight) + way * TorchReach;
            StructureCraftingSystem._instance.PlaceStructureNode(recipe, at, Quaternion.LookRotation(way), false, default, false, false, null);
        }
        Sons.Input.InputSystem.SetState(TheForest.Utils.InputState.StructureCrafting, prevCrafting);
    }
}
