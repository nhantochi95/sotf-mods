using System.Collections; using System.Text;
using Construction; using RedLoader; using Sons.Crafting.Structures; using SonsSdk; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
public partial class HouseTestHarness : SonsMod
{
    static readonly StringBuilder B = new();
    public static string Out => Environment.GetEnvironmentVariable("HOUSE_OUT")!;
    public static string Mode => Environment.GetEnvironmentVariable("HOUSE_MODE") ?? "";
    static void L(string s) { B.AppendLine(s); RLog.Msg("[HT] " + (s.Length > 300 ? s[..300] : s)); }
    static void Try(string name, Action a) { try { a(); } catch (Exception e) { L($"EXC {name}: {e}"); } }
    static void Flush() => File.WriteAllText(Path.Combine(Out, Mode + ".txt"), B.ToString());
    protected override void OnInitializeMod() { SdkEvents.OnAfterSpawn.Subscribe(() => Run().RunCoro()); }
    static IEnumerator Run()
    {
        yield return new WaitForSeconds(6f);
        if (Mode == "vanilla") yield return Vanilla();
        if (Mode == "samples") yield return Samples();
        if (Mode == "poc4") yield return Poc4();
        if (Mode == "again") { yield return Again(); if (_spawns < 2) yield break; }
        if (Mode == "design") yield return Design();
        if (Mode == "design2") yield return Design2();
        if (Mode == "torch") yield return Torch();
        if (Mode == "aim") yield return Aim();
        if (Mode == "place") yield return Place();
        if (Mode == "poc1") yield return Poc1();
        if (Mode == "poc2") yield return Poc2();
        if (Mode == "poc3") yield return Poc3();
        Flush(); Application.Quit();
    }
    static string Tag(Transform t)
    {
        var cs = ""; foreach (var c in t.GetComponents<Component>()) if (c) cs += c.GetIl2CppType().Name + ",";
        return $"{t.name} act={t.gameObject.activeSelf} layer={LayerMask.LayerToName(t.gameObject.layer)} pos={t.localPosition} rot={t.localEulerAngles} [{cs}]";
    }
    static void Tree(Transform t, int d, int max)
    {
        L(new string(' ', d * 2) + Tag(t));
        if (d < max) for (int i = 0; i < t.childCount; i++) Tree(t.GetChild(i), d + 1, max);
    }
    static Il2CppSystem.Collections.Generic.List<Structure> StructuresIn(GameObject go)
    {
        var l = new Il2CppSystem.Collections.Generic.List<Structure>();
        foreach (var s in go.GetComponentsInChildren<Structure>(true)) l.Add(s);
        return l;
    }
    static IEnumerator Vanilla()
    {
        foreach (var id in new[] { 99, 26, 34, 30, 38, 102 })
        {
            var r = ConstructionTools.GetRecipe(id); L($"#### {id} {r.name}");
            Try("tree", () => { L("NODE"); Tree(r._structureNodePrefab.transform, 0, id == 99 ? 6 : 2); L("BUILT"); if (r._builtPrefab) Tree(r._builtPrefab.transform, 0, id == 99 ? 5 : 1); });
            Try("export", () =>
            {
                if (!r._builtPrefab) return;
                var l = StructuresIn(r._builtPrefab); L($"structures built={l.Count} node={StructuresIn(r._structureNodePrefab).Count}");
                File.WriteAllText(Path.Combine(Out, $"export_{id}_{r.name}.json"), RuntimeStructureDatabase.ExportToSaveData(l));
            });
        }
        var p = LocalPlayer.Transform.position; L("player " + p);
        // place one vanilla cabin prebuilt, then export what the game really created
        var cabin = ConstructionTools.GetRecipe(34); var before = UnityEngine.Object.FindObjectsOfType<Structure>().Length;
        Try("place", () => StructureCraftingSystem._instance.PlaceStructureNode(cabin, p + new Vector3(0, 40, 0), Quaternion.identity, false, default, true, false, null));
        yield return new WaitForSeconds(4f);
        Try("after", () =>
        {
            var l = new Il2CppSystem.Collections.Generic.List<Structure>(); var all = UnityEngine.Object.FindObjectsOfType<Structure>();
            foreach (var s in all) if (Vector3.Distance(s.transform.position, p + new Vector3(0, 40, 0)) < 15f) l.Add(s);
            L($"structures before={before} after={all.Length} near={l.Count}");
            var json = RuntimeStructureDatabase.ExportToSaveData(l); File.WriteAllText(Path.Combine(Out, "export_world34.json"), json);
            L($"ghost import={RuntimeStructureDatabase.TryImportGhostPrefabFromSaveData("T1", json, out var g)}"); if (g) { Tree(g.transform, 0, 3); L("ghost structs " + StructuresIn(g).Count); }
            L($"prefab import={RuntimeStructureDatabase.TryImportPrefabFromSaveData("T2", json, out var g2)}"); if (g2) { Tree(g2.transform, 0, 2); L("built structs " + StructuresIn(g2).Count); }
        });
        Try("bolt", () =>
        {
            var e = ConstructionTools.GetRecipe(99)._structureNodePrefab.GetComponent<BoltEntity>(); L($"serializer={e._serializerGuid} prefab={e._prefabId}");
            var st = new StructureCraftingNodeState(); foreach (var pr in st.Meta.Properties)
            { L("BOLT " + pr.Property.PropertyName); var i = pr.Property.TryCast<Bolt.NetworkProperty_Integer>(); if (i != null) L($"  bits={i.Compression._bits} shift={i.Compression._shift}"); }
        });
    }
}
