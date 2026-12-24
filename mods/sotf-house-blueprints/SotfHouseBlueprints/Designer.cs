using Construction;
using Sons.Crafting.Structures;
using SonsSdk;
using SotfCore;
using TheForest.Player.Actions;
using TheForest.Utils;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace SotfHouseBlueprints;

/// <summary>
/// The drawing tool, with two modes that the middle mouse button switches. Floor: click one corner on the ground, look at
/// the opposite one, click again. Storey: takes the size of the finished floor the player looks at or stands on.
/// It only places blueprints, the player brings the wood.
/// </summary>
public static class Designer
{
    const float Range = 30f, MaxSlope = 1f, C = Part.Cell;

    public static bool Active { get; private set; }
    public static bool StoreyMode { get; private set; }
    /// <summary>What a click would place now, or null. Problem says why it would be refused.</summary>
    public static Part? Current { get; private set; }
    public static string? Problem { get; private set; }
    public static Vector3 Position { get; private set; }
    public static Quaternion Rotation { get; private set; }

    static float _yaw;
    static Vector3? _corner;
    static GameObject? _preview;
    static Part? _previewPart;
    static StructureGhostSwapper[] _swappers = Array.Empty<StructureGhostSwapper>();
    static bool _shownValid;
    static InputAction[] _muted = Array.Empty<InputAction>();
    static readonly List<(Vector3 pos, Vector3 forward)> _floors = new();
    static float _scanAt;
    static int _overlapMask;

    public static void Start()
    {
        Active = true; _corner = null; _fitted = null; _yaw = LocalPlayer.Transform.eulerAngles.y;
        _overlapMask = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>()._defaultPlaceOperation._invalidOverlapsLayerMask;
        // the mouse buttons must not swing the axe meanwhile
        var map = Sons.Input.InputSystem.InputMapping.@default; _muted = new[] { map.PrimaryAction, map.SecondaryAction, map.TertiaryAction }.Where(a => a.enabled).ToArray();
        foreach (var action in _muted) action.Disable();
        ScanFloors(); var eye = LocalPlayer.MainCamTr; StoreyMode = FloorAt(eye) != null || UnfinishedAt(eye) != null;
        CoreHud.Toast("<b>Chuột giữa</b> đổi Kéo sàn / Lên tầng. Chuột trái đặt, <b>[Q]</b>/<b>[R]</b> xoay sàn, chuột phải bỏ.", 8f);
    }

    public static void Stop()
    {
        if (!Active) return;
        Active = false; Current = null; ShowPreview(null); CoreHud.SetPrompt("house", null);
        foreach (var action in _muted) action.Enable();
    }

    public static void SwitchMode() { StoreyMode = !StoreyMode; _corner = null; _scanAt = 0; }

    public static void Update()
    {
        if (!Active) return;
        if (Cursor.visible) { Stop(); return; } // a menu or the inventory was opened
        if (_corner == null) _yaw += ((Input.GetKey(KeyCode.R) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0)) * 60f * Time.deltaTime;
        if (Input.GetMouseButtonDown(2)) SwitchMode();
        Aim();
        if (Input.GetMouseButtonDown(0)) Click();
        else if (Input.GetMouseButtonDown(1)) { if (_corner != null) _corner = null; else Stop(); }
    }

    public static void Aim()
    {
        var eye = LocalPlayer.MainCamTr; Current = null; Problem = null;
        if (StoreyMode) AimStorey(eye); else AimFloor(eye);
        ShowPreview(Current);
        if (_preview) { _preview!.transform.SetPositionAndRotation(Position, Rotation); Colour(Problem == null); }
        var text = Current == null ? Problem ?? "" : $"{Current.House.Title}{(Problem == null ? $" — cần {Current.House.Cost}" : $": {Problem}")}";
        CoreHud.SetPrompt("house", $"{(StoreyMode ? "LÊN TẦNG" : "KÉO SÀN")} · {text} · <b>[Chuột giữa]</b> {(StoreyMode ? "Kéo sàn" : "Lên tầng")}");
    }

    /// <summary>First click fixes a corner of the floor, the next one places it. A storey needs one click.</summary>
    public static void Click()
    {
        if (Current == null || Problem != null) return;
        if (!Current.IsStorey && _corner == null) { _corner = Position + Rotation * new Vector3(-C / 2, 0, -C / 2); return; }
        var part = Current;
        bool prevCrafting = Sons.Input.InputSystem.GetState(TheForest.Utils.InputState.StructureCrafting);
        StructureCraftingSystem._instance.PlaceStructureNode(ConstructionTools.GetRecipe(part.House.RecipeId), Position, Rotation, false, default, false, false, null);
        Sons.Input.InputSystem.SetState(TheForest.Utils.InputState.StructureCrafting, prevCrafting);
        Stop(); CoreHud.Toast($"Đã đặt {part.House.Title} — cần {part.House.Cost}{(part.IsStorey ? ". Xây xong sẽ hiện thêm bản vẽ đuốc" : "")}", 8f);
    }

    // ---- floor on the ground

    static void AimFloor(Transform eye)
    {
        if (!TryLookAtGround(eye, out var look)) { Problem = "nhìn xuống đất gần hơn"; return; }
        var turn = Quaternion.Euler(0, _yaw, 0); int nx = 1, nz = 1; var middle = look;
        if (_corner is { } corner)
        {
            var d = Quaternion.Inverse(turn) * (look - corner);
            nx = Cells(d.x); nz = Cells(d.z); middle = corner + turn * new Vector3(nx * Mathf.Sign(d.x) * C / 2, 0, nz * Mathf.Sign(d.z) * C / 2);
        }
        if (nz > nx) { (nx, nz) = (nz, nx); turn *= Quaternion.Euler(0, 90, 0); }
        // level with the highest ground below it
        float low = float.MaxValue, high = float.MinValue; var terrain = Terrain.activeTerrain;
        for (var x = 0; x <= nx * 2; x++) for (var z = 0; z <= nz * 2; z++)
        {
            var h = terrain.SampleHeight(middle + turn * new Vector3((x - nx) * C / 2, 0, (z - nz) * C / 2)) + terrain.transform.position.y; low = Mathf.Min(low, h); high = Mathf.Max(high, h);
        }
        Current = Part.Find(Part.Kinds.Floor, nx, nz); Rotation = turn; Position = new Vector3(middle.x, high - Part.BeamLevel, middle.z);
        if (high - low > MaxSlope) Problem = "đất dốc quá";
        else if (Blocked(nx, nz, 0.45f, 2.5f)) Problem = "vướng cây, đá, đồ vật hoặc bản vẽ khác";
    }

    static int Cells(float length) => Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(length) / C), 1, Part.MaxCells);

    static bool TryLookAtGround(Transform eye, out Vector3 point)
    {
        var found = Physics.Raycast(eye.position, eye.forward, out var hit, Range, LayerMask.GetMask("Terrain"), QueryTriggerInteraction.Ignore); point = hit.point; return found;
    }

    static bool Blocked(int nx, int nz, float from, float to)
    {
        var middle = Position + Vector3.up * (from + to) / 2; var half = new Vector3(nx * C / 2 - .1f, (to - from) / 2, nz * C / 2 - .1f);
        if (Physics.CheckBox(middle, half, Rotation, _overlapMask, QueryTriggerInteraction.Ignore)) return true;
        // blueprints that are not finished yet
        var nodes = StructureCraftingSystem._instance._activeStructureNodes; if (nodes.Count == 0) return false;
        return Physics.OverlapBox(middle, half, Rotation, ~0, QueryTriggerInteraction.Collide).Any(c => c.GetComponent<StructureCraftingNode>());
    }

    // ---- storey on a finished floor

    // Planes instead of physics: held items, furniture and missing colliders do not get in the way
    static float? HitsFloor(Transform eye, Vector3 middle, Quaternion turn, float halfX, float halfZ)
    {
        bool Inside(Vector3 p) { var d = Quaternion.Inverse(turn) * (p - middle); return Mathf.Abs(d.x) <= halfX && Mathf.Abs(d.z) <= halfZ; }
        var way = eye.forward; var t = way.y < -.02f ? (middle.y - eye.position.y) / way.y : -1;
        if (t > 0 && t < Range && Inside(eye.position + way * t)) return t;
        var up = eye.position.y - middle.y; return up > 0 && up < Part.StoreyHeight && Inside(eye.position) ? Range + up : null; // standing on it
    }

    static (Vector3 pos, Vector3 forward)? FloorAt(Transform eye)
    {
        (Vector3, Vector3)? best = null; var nearest = float.MaxValue;
        foreach (var f in _floors) if (HitsFloor(eye, f.pos, Quaternion.LookRotation(f.forward), C / 2, C / 2) is { } t && t < nearest) { nearest = t; best = f; }
        return best;
    }

    static StructureCraftingNode? UnfinishedAt(Transform eye)
    {
        foreach (var node in StructureCraftingSystem._instance._activeStructureNodes)
            if (node && node._recipe && Part.Find(node._recipe._id) is { } part && HitsFloor(eye, node.transform.position + Vector3.up * (Part.PlankLevel + (part.IsStorey ? Part.StoreyHeight : 0)), node.transform.rotation, part.Nx * C / 2, part.Nz * C / 2) != null) return node;
        return null;
    }

    static void ScanFloors()
    {
        _scanAt = Time.time + .5f; _floors.Clear(); var here = LocalPlayer.Transform.position; const float reach = Range + Part.MaxCells * C;
        foreach (var floor in Structures<FloorStructure>(4))
        {
            var t = floor.transform; var pos = t.position;
            if ((pos - here).sqrMagnitude < reach * reach && !floor.GetComponentInParent<StructureCraftingNode>()) _floors.Add((pos, t.forward));
        }
    }

    static (Vector3 pos, Vector3 forward)? _fitted;
    static (Part? part, string? problem, Vector3 pos, Quaternion rot) _storey;

    static void AimStorey(Transform eye)
    {
        var rescan = Time.time >= _scanAt; if (rescan) ScanFloors();
        var floor = FloorAt(eye);
        if (floor == null)
        {
            _fitted = null;
            Problem = UnfinishedAt(eye) is { } node ? Finisher.Missing(node) is { Length: > 0 } rest ? $"bản vẽ này chưa xây xong, còn thiếu {rest}" : (BoltNetwork.isClient ? "đã đủ vật liệu, đang chờ máy chủ phòng hoàn tất" : "đã đủ vật liệu, đang hoàn tất") : "nhìn vào, hoặc đứng lên, một sàn đã xây xong";
            return;
        }
        if (rescan || _fitted != floor) { _fitted = floor; _storey = FitStorey(floor.Value.pos, floor.Value.forward); }
        (Current, Problem, Position, Rotation) = _storey;
    }

    static (Part?, string?, Vector3, Quaternion) FitStorey(Vector3 origin, Vector3 forward)
    {
        // the planks run along the long side of a part, so the floor itself tells how it was turned
        var turn = Quaternion.LookRotation(Vector3.Cross(forward, Vector3.up)); var back = Quaternion.Inverse(turn);
        var there = new HashSet<(int x, int z)>(); var above = new HashSet<(int x, int z)>();
        foreach (var (at, _) in _floors)
        {
            var d = back * (at - origin); int x = Mathf.RoundToInt(d.x / C), z = Mathf.RoundToInt(d.z / C);
            if (Mathf.Abs(d.x - x * C) > .15f || Mathf.Abs(d.z - z * C) > .15f) continue;
            if (Mathf.Abs(d.y) < .1f) there.Add((x, z)); else if (Mathf.Abs(d.y - Part.StoreyHeight) < .3f) above.Add((x, z));
        }
        var cells = new HashSet<(int x, int z)> { (0, 0) }; var next = new Queue<(int x, int z)>(cells);
        while (next.Count > 0) { var (x, z) = next.Dequeue(); foreach (var n in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) }) if (there.Contains(n) && cells.Add(n)) next.Enqueue(n); }
        int x0 = cells.Min(c => c.x), z0 = cells.Min(c => c.z), nx = cells.Max(c => c.x) - x0 + 1, nz = cells.Max(c => c.z) - z0 + 1;
        var holes = new List<(int x, int z)>(); for (var x = 0; x < nx; x++) for (var z = 0; z < nz; z++) if (!cells.Contains((x0 + x, z0 + z))) holes.Add((x, z));
        var pos = origin + turn * new Vector3((x0 + (nx - 1) / 2f) * C, 0, (z0 + (nz - 1) / 2f) * C) - Vector3.up * Part.PlankLevel;
        if (nz > nx) { holes = holes.Select(h => (nz - 1 - h.z, h.x)).ToList(); (nx, nz) = (nz, nx); turn *= Quaternion.Euler(0, 90, 0); }

        if (nx < 3 || nz < 2) return (null, "sàn cần ít nhất 3×2 ô mới đủ chỗ cầu thang", pos, turn);
        if (nx > Part.MaxCells) return (null, "sàn rộng quá 8 ô", pos, turn);
        if (holes.Count > 2) return (null, "sàn phải là hình chữ nhật và lát đủ ô", pos, turn);
        // stairs may not start in the hole of the stairs below, and need solid floor in front
        var part = new[] { Part.Kinds.Storey, Part.Kinds.StoreyTurned }.Select(k => Part.Find(k, nx, nz)!).FirstOrDefault(p => { var (x, z) = p.Stairs; return !holes.Contains((x, z)) && !holes.Contains((x + (p.Kind == Part.Kinds.Storey ? -1 : 1), z)); });
        if (part == null) return (null, "ô trống trên sàn đang chắn chỗ cầu thang", pos, turn);
        (Position, Rotation) = (pos, turn);
        var problem = cells.Any(above.Contains) ? "chỗ này đã có tầng trên" : Blocked(nx, nz, .8f, 3f) ? "vướng cây, tường, cột, đồ vật hoặc bản vẽ khác trên sàn" : null;
        return (part, problem, pos, turn);
    }

    public static IEnumerable<T> Structures<T>(int type) where T : Structure
    {
        var list = RuntimeStructureDatabase._instance._structureLists[type]; if (list == null) yield break;
        for (var i = 0; i < list.Count; i++) if (list[i] && list[i].TryCast<T>() is { } s) yield return s;
    }

    // ---- white or red ghost

    static void ShowPreview(Part? part)
    {
        if (_previewPart == part && (part == null || _preview)) return;
        if (_preview) Object.Destroy(_preview);
        _preview = null; _previewPart = part; if (part == null) return;
        _preview = Object.Instantiate(part.House.Ghost); _preview.SetActive(true);
        foreach (var collider in _preview.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        _swappers = _preview.GetComponentsInChildren<StructureGhostSwapper>(true).ToArray();
        foreach (var swapper in _swappers) swapper.Enable(true);
        _shownValid = true;
    }

    static void Colour(bool valid)
    {
        if (valid == _shownValid) return;
        _shownValid = valid; foreach (var swapper in _swappers) swapper.SetValid(valid);
    }
}
