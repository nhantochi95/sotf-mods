using System.Collections; using Construction; using Sons.Crafting.Structures; using SonsSdk; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
public partial class HouseTestHarness
{
    static IEnumerator Samples()
    {
        Cmd("godmode on", "settimeofday 11", "locktimeofday 11", "enemies off");
        foreach (var id in new[] { 99, 26, 34, 30, 38, 28, 44, 60 })
            Try("export " + id, () =>
            {
                var r = ConstructionTools.GetRecipe(id); var l = StructuresIn(r._structureNodePrefab);
                File.WriteAllText(Path.Combine(Out, $"node_{id}.json"), RuntimeStructureDatabase.ExportToSaveData(l)); L($"{id} {r.name} n={l.Count}");
            });
        Try("bolt", () =>
        {
            foreach (var pr in new StructureCraftingNodeState().Meta.Properties)
            {
                var o = pr.Property; L($"BOLT {o.PropertyName} {o.GetIl2CppType().FullName}");
                if (o.PropertyName != "AddedIngredients") continue;
                var i = new Bolt.NetworkProperty_Integer(o.Pointer); L($"  bits={i.Compression._bits} shift={i.Compression._shift}");
            }
        });
        Vector3 at = default; Try("flat", () => at = FindFlat());
        var rec = ConstructionTools.GetRecipe(30);
        Try("place", () => StructureCraftingSystem._instance.PlaceStructureNode(rec, at, Quaternion.identity, false, default, true, false, null));
        yield return new WaitForSeconds(3f);
        yield return Shot("medium_a", at + new Vector3(9, 6, 10), at + Vector3.up * 2.5f);
        yield return Shot("medium_b", at + new Vector3(-9, 5, -10), at + Vector3.up * 2.5f);
        L($"n near={StructuresNear(at, 14).Count}");
        Try("exp", () => File.WriteAllText(Path.Combine(Out, "world30.json"), RuntimeStructureDatabase.ExportToSaveData(StructuresNear(at, 14))));
    }
    static Il2CppSystem.Collections.Generic.List<Structure> StructuresNear(Vector3 p, float r)
    {
        var l = new Il2CppSystem.Collections.Generic.List<Structure>();
        foreach (var s in UnityEngine.Object.FindObjectsOfType<Structure>()) if (Vector3.Distance(s.transform.position, p) < r) l.Add(s);
        return l;
    }
}
