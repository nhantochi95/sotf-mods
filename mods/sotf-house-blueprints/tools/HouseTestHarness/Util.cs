using System.Collections; using System.Linq; using Construction; using RedLoader; using Sons.Crafting.Structures; using SonsSdk; using TheForest; using TheForest.Utils; using UnityEngine; using UnityEngine.Rendering.HighDefinition;
namespace HouseTestHarness;
public partial class HouseTestHarness
{
    static void Cmd(params string[] cmds) { foreach (var c in cmds) Try("cmd " + c, () => DebugConsole.Instance.SendCommand(c)); }

    // Flattest open 16 m square near the player
    static Vector3 FindFlat(float half = 8f, float radius = 220f, Vector3 not = default)
    {
        var t = Terrain.activeTerrain; var p = LocalPlayer.Transform.position; var best = p; var bestScore = 1e9f;
        float H(float x, float z) => t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y;
        for (var dx = -radius; dx <= radius; dx += 6) for (var dz = -radius; dz <= radius; dz += 6)
        {
            if (new Vector2(p.x + dx - not.x, p.z + dz - not.z).magnitude < 28f) continue;
            float lo = 1e9f, hi = -1e9f;
            for (var a = -half; a <= half; a += half / 2) for (var b = -half; b <= half; b += half / 2) { var h = H(p.x + dx + a, p.z + dz + b); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            if (lo < 15f) continue;
            var hits = Physics.OverlapBox(new Vector3(p.x + dx, hi + 4f, p.z + dz), new Vector3(half, 3f, half)).Length;
            var score = (hi - lo) + hits * 0.15f;
            if (score < bestScore) { bestScore = score; best = new Vector3(p.x + dx, hi, p.z + dz); }
        }
        L($"flat {best} score={bestScore}"); return best;
    }

    // Flat low ground without trees: tree colliders only exist near the player, so go and look
    static Vector3 _open;
    static IEnumerator FindOpen(float half = 9f)
    {
        var t = Terrain.activeTerrain; var p = LocalPlayer.Transform.position; var list = new List<(float score, Vector3 pos)>();
        for (var dx = -900f; dx <= 900; dx += 14) for (var dz = -900f; dz <= 900; dz += 14)
        {
            float lo = 1e9f, hi = -1e9f;
            for (var a = -half; a <= half; a += half) for (var b = -half; b <= half; b += half) { var h = t.SampleHeight(new Vector3(p.x + dx + a, 0, p.z + dz + b)) + t.transform.position.y; lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            if (lo > 17f && hi - lo < 1.1f && hi - lo > .02f) list.Add((lo / 40 + (hi - lo) * 2, new Vector3(p.x + dx, hi, p.z + dz)));
        }
        list.Sort((a, b) => a.score.CompareTo(b.score)); L($"open candidates {list.Count}"); var best = 1e9f; var tried = new List<Vector3>();
        foreach (var (score, pos) in list)
        {
            if (tried.Any(q => (q - pos).magnitude < 60)) continue; if (tried.Count >= 9) break; tried.Add(pos);
            Goto(pos + new Vector3(0, 2, 0)); yield return new WaitForSeconds(3.5f);
            var n = 0; foreach (var c in Physics.OverlapBox(pos + Vector3.up * 5f, new Vector3(half + 3, 4.4f, half + 3), Quaternion.identity, -1, QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(LocalPlayer.Transform)) n++;
            L($"  {pos} score={score:0.00} obstacles={n}"); if (n < best) { best = n; _open = pos; } if (n == 0) break;
        }
        L($"open {_open} obstacles={best}");
    }

    static IEnumerator Shot(string name, Vector3 from, Vector3 at, float fov = 55f)
    {
        var go = new GameObject("HTcam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main);
        Try("hd", () => Camera.main.GetComponent<HDAdditionalCameraData>().CopyTo(go.AddComponent<HDAdditionalCameraData>()));
        go.transform.position = from; go.transform.LookAt(at); cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
        for (var i = 0; i < 40; i++) yield return null;
        Try("shot " + name, () =>
        {
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            RenderTexture.active = old; File.WriteAllBytes(Path.Combine(Out, name + ".jpg"), ImageConversion.EncodeToJPG(tex, 85)); UnityEngine.Object.Destroy(tex);
        });
        UnityEngine.Object.Destroy(go); rt.Release();
    }
    static void Floors(Vector3 at)
    {
        var kinds = new SortedDictionary<string, int>(); int posts = 0, held = 0, stairs = 0;
        foreach (var s in StructuresNear(at, 12)) { if (s.GetComponentInParent<StructureCraftingNode>()) continue; var k = s.GetIl2CppType().Name.Replace("Structure", ""); kinds[k] = kinds.GetValueOrDefault(k) + 1; var p = s.TryCast<PilarStructure>(); if (p) { posts++; if (p.IsSupportedByAny()) held++; } var b = s.TryCast<BeamStructure>(); if (b && b._structures[1] == null) stairs++; }
        var torches = 0; foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>()) if (l.transform.root.name.Contains("Torch") && Vector3.Distance(l.transform.position, at) < 14) torches++;
        L($"  standing: {string.Join(" ", kinds.Select(k => k.Key + "=" + k.Value))} posts held={held}/{posts} logs without far support={stairs} torch lights={torches}");
    }
}
