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
/// The drawing tool. On the ground: click one corner, look at the opposite one, click again. On a finished floor: the
/// next storey takes the size of that floor. It only places blueprints, the player brings the wood.
/// </summary>
public static class Designer
{
    const float Range = 30f, MaxSlope = 1f, C = Part.Cell;

    public static bool Active { get; private set; }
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
    static int _floorId;
    static int _overlapMask;

    public static void Start()
    {
        Active = true; _corner = null; _floorId = 0; _yaw = LocalPlayer.Transform.eulerAngles.y;
        _overlapMask = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>()._defaultPlaceOperation._invalidOverlapsLayerMask;
        // the mouse buttons must not swing the axe meanwhile
        var map = Sons.Input.InputSystem.InputMapping.@default; _muted = new[] { map.PrimaryAction, map.SecondaryAction }.Where(a => a.enabled).ToArray();
        foreach (var action in _muted) action.Disable();
        CoreHud.Toast("Chuột trái chọn góc sàn, hoặc nhìn vào sàn đã xây để lên tầng. <b>[Q]</b>/<b>[R]</b> xoay, chuột phải bỏ.", 8f);
    }

    public static void Stop()
    {
        if (!Active) return;
        Active = false; Current = null; ShowPreview(null); CoreHud.SetPrompt("house", null);
        foreach (var action in _muted) action.Enable();
    }

    public static void Update()
    {
        if (!Active) return;
        if (Cursor.visible) { Stop(); return; } // a menu or the inventory was opened
        if (_corner == null) _yaw += ((Input.GetKey(KeyCode.R) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0)) * 60f * Time.deltaTime;
        Aim();
        if (Input.GetMouseButtonDown(0)) Click();
        else if (Input.GetMouseButtonDown(1)) { if (_corner != null) _corner = null; else Stop(); }
    }

    public static void Aim()
    {
        var eye = LocalPlayer.MainCamTr; Current = null; Problem = null;
        if (_corner == null && FloorUnder(eye) is { } floor) AimStorey(floor);
        else { _floorId = 0; AimFloor(eye); }
        ShowPreview(Current);
        if (_preview) { _preview!.transform.SetPositionAndRotation(Position, Rotation); Colour(Problem == null); }
        var text = Current == null ? Problem ?? "" : $"{Current.House.Title}{(Problem == null ? $" — cần {Current.House.Cost}" : $": {Problem}")}";
        CoreHud.SetPrompt("house", text);
    }

    /// <summary>First click fixes a corner of the floor, the next one places it. A storey needs one click.</summary>
    public static void Click()
    {
        if (Current == null) return;
        if (!Current.IsStorey && _corner == null) { _corner = Position + Rotation * new Vector3(-C / 2, 0, -C / 2); return; }
        if (Problem != null) return;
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

    static FloorStructure? FloorUnder(Transform eye)
    {
        if (!Physics.Raycast(eye.position + eye.forward * .5f, eye.forward, out var hit, Range, _overlapMask, QueryTriggerInteraction.Ignore)) return null;
        var floor = hit.collider.GetComponentInParent<FloorStructure>();
        return floor && hit.normal.y > .7f && !floor.GetComponentInParent<StructureCraftingNode>() ? floor : null;
    }

    static (Part? part, string? problem, Vector3 pos, Quaternion rot) _storey;

    static void AimStorey(FloorStructure floor)
    {
        int id = floor.GetInstanceID();
        if (_floorId != id) { _floorId = id; _storey = FitStorey(floor); }
        (Current, Problem, Position, Rotation) = _storey;
    }

    static (Part?, string?, Vector3, Quaternion) FitStorey(FloorStructure start)
    {
        // the planks run along the long side of a part, so the floor itself tells how it was turned
        var turn = Quaternion.LookRotation(Vector3.Cross(start.transform.forward, Vector3.up)); var back = Quaternion.Inverse(turn); var origin = start.transform.position;
        var there = new HashSet<(int x, int z)>(); var above = new HashSet<(int x, int z)>();
        foreach (var floor in Structures<FloorStructure>(4))
        {
            var d = back * (floor.transform.position - origin); int x = Mathf.RoundToInt(d.x / C), z = Mathf.RoundToInt(d.z / C);
            if (Mathf.Abs(d.x - x * C) > .15f || Mathf.Abs(d.z - z * C) > .15f) continue;
            if (Mathf.Abs(d.y) < .1f) there.Add((x, z)); else if (Mathf.Abs(d.y - Part.StoreyHeight) < .3f) above.Add((x, z));
        }
        var cells = new HashSet<(int x, int z)> { (0, 0) }; var next = new Queue<(int x, int z)>(cells);
        while (next.Count > 0) { var (x, z) = next.Dequeue(); foreach (var n in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) }) if (there.Contains(n) && cells.Add(n)) next.Enqueue(n); }
        int x0 = cells.Min(c => c.x), z0 = cells.Min(c => c.z), nx = cells.Max(c => c.x) - x0 + 1, nz = cells.Max(c => c.z) - z0 + 1;
        var holes = new List<(int x, int z)>(); for (var x = 0; x < nx; x++) for (var z = 0; z < nz; z++) if (!cells.Contains((x0 + x, z0 + z))) holes.Add((x, z));
        var pos = origin + turn * new Vector3((x0 + (nx - 1) / 2f) * C, 0, (z0 + (nz - 1) / 2f) * C) - Vector3.up * Part.PlankLevel;
        if (nz > nx) { holes = holes.Select(h => (nz - 1 - h.z, h.x)).ToList(); (nx, nz) = (nz, nx); turn *= Quaternion.Euler(0, 90, 0); }

        if (nx < 3 || nz < 2) return (null, "Sàn cần ít nhất 3×2 ô mới đủ chỗ cầu thang", pos, turn);
        if (nx > Part.MaxCells) return (null, "Sàn rộng quá 8 ô", pos, turn);
        if (holes.Count > 2) return (null, "Sàn phải là hình chữ nhật và lát đủ ô", pos, turn);
        // stairs may not start in the hole of the stairs below, and need solid floor in front
        var part = new[] { Part.Kinds.Storey, Part.Kinds.StoreyTurned }.Select(k => Part.Find(k, nx, nz)!).FirstOrDefault(p => { var (x, z) = p.Stairs; return !holes.Contains((x, z)) && !holes.Contains((x + (p.Kind == Part.Kinds.Storey ? -1 : 1), z)); });
        if (part == null) return (null, "Ô trống trên sàn đang chắn chỗ cầu thang", pos, turn);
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
