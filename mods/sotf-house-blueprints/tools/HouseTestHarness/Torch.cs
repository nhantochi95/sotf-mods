using System.Collections; using System.Linq; using Construction; using Sons.Crafting.Structures; using SonsSdk; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
// which vanilla recipes and building elements give light?
public partial class HouseTestHarness
{
    static IEnumerator Torch()
    {
        foreach (var r in Resources.FindObjectsOfTypeAll<StructureRecipe>().OrderBy(r => r._id)) Try("r", () =>
        {
            var lights = 0; var structs = 0; foreach (var g in new[] { r._builtPrefab, r._structureNodePrefab }) if (g) { lights += g.GetComponentsInChildren<Light>(true).Length; structs += g.GetComponentsInChildren<Structure>(true).Length; }
            var needs = ""; if (r._ingredients != null) foreach (var i in r._ingredients) needs += $" {i.ItemId}x{i.Count}";
            L($"R {r._id} {r.name} lights={lights} structs={structs} anchor={r._anchor} built={(r._builtPrefab ? r._builtPrefab.name : "-")} needs{needs}");
        });
        foreach (var e in Resources.FindObjectsOfTypeAll<ElementProfile>().OrderBy(e => (int)e._id)) Try("e", () => L($"E {e._id} {e.name} item={(e._item ? e._item._id + " " + e._item._name : "-")}"));
        foreach (var l in Resources.FindObjectsOfTypeAll<Light>()) Try("l", () => { var s = l.GetComponentInParent<Structure>(true); var e = l.GetComponentInParent<StructureElement>(true); if (s || e) L($"L {l.name} root={l.transform.root.name} struct={(s ? s.GetIl2CppType().Name : "-")} element={(e ? e.name : "-")}"); });
        yield return null;
        Try("act", () => { var a = Act; L($"map {a._inputMapping.enabled}"); foreach (var x in a._inputMapping.Get().actions) L($"  action {x.name} enabled={x.enabled} {string.Join(",", x.bindings.ToArray().Select(b => b.effectivePath))}"); });
    }
}
