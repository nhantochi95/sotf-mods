using HarmonyLib;
using RedLoader;
using Sons.Crafting.Structures;
using Sons.Electricity;
using SonsSdk;
using SotfCore;
using TheForest.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace SotfWoodTv;

public sealed class TvWorldInstance
{
    public string Key { get; }
    public int RecipeId { get; }
    public TvBlueprintDef Def { get; }
    public ScrewStructure Structure { get; }
    public GameObject ScreenQuad { get; }
    public Renderer ScreenRenderer { get; }
    public Material IdleMaterial { get; }
    public Vector3 Position => Structure != null ? Structure.transform.position : Vector3.zero;
    public bool IsAlive => Structure != null && Structure.gameObject != null;

    public TvWorldInstance(string key, TvBlueprintDef def, ScrewStructure structure, GameObject quad, Renderer rend, Material idleMat)
    {
        Key = key;
        RecipeId = def.RecipeId;
        Def = def;
        Structure = structure;
        ScreenQuad = quad;
        ScreenRenderer = rend;
        IdleMaterial = idleMat;
    }
}

/// <summary>
/// Tracks built TV blueprints and External Speakers in the world (event-driven, zero FindObjectsOfType in OnUpdate),
/// handles throttled [E] look-to-control interaction, computes External Speaker 3D audio boosts,
/// and optionally checks nearby solar PowerGenerators when RequireSolarPower is enabled.
/// </summary>
public static class TvWorldManager
{
    private const string HudOwner = "tv";
    private const float LookRayDistance = 4.6f;
    private const float LookRayInterval = 0.12f;
    private const float SpeakerBoostRadius = 18f;
    private const float SolarCheckRadius = 16f;

    private static readonly Dictionary<int, TvWorldInstance> TvsByInstanceId = new();
    private static readonly Dictionary<int, ScrewStructure> SpeakersByInstanceId = new();
    private static readonly Dictionary<int, Mesh> ScreenMeshCache = new();

    private static float _rayTimer;
    private static TvWorldInstance? _lookedTv;
    private static ScrewStructure? _lookedSpeaker;
    private static bool _needsWorldSync;


    public static TvWorldInstance? SelectedTv { get; private set; }
    public static int BuiltTvCount => TvsByInstanceId.Count;
    public static int BuiltSpeakerCount => SpeakersByInstanceId.Count;

    public static void ResetOnTitle()
    {
        TvsByInstanceId.Clear();
        SpeakersByInstanceId.Clear();
        SelectedTv = null;
        _lookedTv = null;
        _lookedSpeaker = null;
        _needsWorldSync = false;
        HideHud();
    }

    public static void MarkNeedsWorldSync() => _needsWorldSync = true;

    public static void OnStructureRegistered(ScrewStructure ss)
    {
        if (ss == null || ss._recipe == null) return;
        if (!TvCatalog.TryGet(ss._recipe._id, out var def)) return;

        int id = ss.gameObject.GetInstanceID();
        if (def.IsSpeaker)
        {
            SpeakersByInstanceId[id] = ss;
            SotfWoodTvMod.Instance?.OnSpeakerTopologyChanged();
            return;
        }

        if (!def.IsVideoScreen || def.ScreenRect == null) return;
        if (TvsByInstanceId.ContainsKey(id)) return;

        var inst = AttachScreenSurface(ss, def);
        TvsByInstanceId[id] = inst;
        if (SelectedTv == null || !SelectedTv.IsAlive)
            SelectedTv = inst;

        RLog.Msg($"[SotfWoodTv] Registered built TV: {def.DisplayName} ({inst.Key}), total TVs={TvsByInstanceId.Count}");
        SotfWoodTvMod.Instance?.OnBuiltTvAppeared(inst);
    }

    public static void OnStructureDestroyed(ScrewStructure ss)
    {
        if (ss == null) return;
        int id = ss.gameObject.GetInstanceID();
        if (SpeakersByInstanceId.Remove(id))
        {
            SotfWoodTvMod.Instance?.OnSpeakerTopologyChanged();
            return;
        }

        if (TvsByInstanceId.Remove(id, out var removed))
        {
            if (SelectedTv == removed)
            {
                SotfWoodTvMod.Instance?.OnBuiltTvRemoved(removed);
                SelectedTv = TvsByInstanceId.Values.FirstOrDefault(t => t.IsAlive);
            }
        }
    }

    public static void SyncFromWorld()
    {
        _needsWorldSync = false;
        PruneDead();

        try
        {
            var mgr = ScrewStructureManager._instance;
            if (mgr == null || mgr._structures == null) return;
            var list = mgr._structures;
            for (int i = 0; i < list.Count; i++)
            {
                var ss = list[i]?.TryCast<ScrewStructure>();
                if (ss != null && ss._recipe != null && TvCatalog.TryGet(ss._recipe._id, out _))
                    OnStructureRegistered(ss);
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] SyncFromWorld warning: {ex.Message}");
        }
    }

    public static TvWorldInstance? FindByRecipeAndPos(int recipeId, Vector3 pos, float maxDist = 2.0f)
    {
        PruneDead();
        TvWorldInstance? best = null;
        float bestDist = maxDist;
        foreach (var tv in TvsByInstanceId.Values)
        {
            if (tv.RecipeId != recipeId) continue;
            float d = Vector3.Distance(tv.Position, pos);
            if (d <= bestDist)
            {
                bestDist = d;
                best = tv;
            }
        }
        return best;
    }

    public static TvWorldInstance? FindNearestToPlayer(float maxDist = 18f)
    {
        PruneDead();
        var playerTr = LocalPlayer.Transform;
        if (playerTr == null) return TvsByInstanceId.Values.FirstOrDefault();
        Vector3 p = playerTr.position;
        TvWorldInstance? best = null;
        float bestDist = maxDist;
        foreach (var tv in TvsByInstanceId.Values)
        {
            float d = Vector3.Distance(tv.Position, p);
            if (d <= bestDist)
            {
                bestDist = d;
                best = tv;
            }
        }
        return best ?? TvsByInstanceId.Values.FirstOrDefault();
    }

    public static TvWorldInstance? CycleSelectedTv()
    {
        PruneDead();
        var list = TvsByInstanceId.Values.OrderBy(t => t.Key, StringComparer.Ordinal).ToList();
        if (list.Count == 0) { SelectedTv = null; return null; }
        if (SelectedTv == null) { SelectedTv = list[0]; return SelectedTv; }
        int idx = list.IndexOf(SelectedTv);
        SelectedTv = list[(idx + 1) % list.Count];
        return SelectedTv;
    }

    public static void SelectTv(TvWorldInstance tv)
    {
        if (tv != null && tv.IsAlive) SelectedTv = tv;
    }

    public static int CountNearbySpeakers(Vector3 tvPos)
    {
        int count = 0;
        foreach (var sp in SpeakersByInstanceId.Values)
        {
            if (sp != null && Vector3.Distance(sp.transform.position, tvPos) <= SpeakerBoostRadius)
                count++;
        }
        return count;
    }

    public static (float minDist, float maxDist, int speakerCount) ComputeAudioDistances(Vector3 tvPos)
    {
        int speakers = CountNearbySpeakers(tvPos);
        float minD = Mathf.Min(14f, Config.MinAudioDistance.Value + speakers * 2.5f);
        float maxD = Mathf.Min(95f, Config.MaxAudioDistance.Value + speakers * 18f);
        return (minD, maxD, speakers);
    }

    public static bool IsTvPowered(Vector3 tvPos)
    {
        if (!Config.RequireSolarPower.Value) return true;
        return CheckNearbyPower(tvPos);
    }

    public static void Update()
    {
        if (!LocalPlayer.IsInWorld)
        {
            HideHud();
            return;
        }

        if (_needsWorldSync)
            SyncFromWorld();

        if (Core.IsMenuOpen || Core.HasModalOpen || Core.IsTyping() || Cursor.visible || LocalPlayer.IsInInventory)
        {
            HideHud();
            return;
        }

        _rayTimer -= Time.unscaledDeltaTime;
        if (_rayTimer <= 0f)
        {
            _rayTimer = LookRayInterval;
            UpdateLookTarget();
        }

        if (_lookedTv != null && _lookedTv.IsAlive && Input.GetKeyDown(KeyCode.E))
        {
            SelectedTv = _lookedTv;
            SotfWoodTvMod.Instance?.OnSelectBuiltTvFromWorld(_lookedTv);
            Core.OpenMenu(SotfWoodTvUi.PageId);
            HideHud();
        }
    }

    private static void UpdateLookTarget()
    {
        _lookedTv = null;
        _lookedSpeaker = null;

        if (TvsByInstanceId.Count == 0 && SpeakersByInstanceId.Count == 0)
        {
            HideHud();
            return;
        }

        var cam = LocalPlayer.MainCam;
        if (cam == null) { HideHud(); return; }

        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, LookRayDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            var ss = hit.collider != null ? hit.collider.GetComponentInParent<ScrewStructure>() : null;
            if (ss != null)
            {
                int id = ss.gameObject.GetInstanceID();
                if (TvsByInstanceId.TryGetValue(id, out var tv) && tv.IsAlive)
                {
                    _lookedTv = tv;
                    bool isActive = SotfWoodTvMod.Instance?.IsTvCurrentlyPlaying(tv.Key) == true;
                    string state = !isActive ? "Sẵn sàng" : SotfWoodTvMod.Instance.IsLoadingMedia ? "Đang tải" : "Đang phát";
                    int spk = CountNearbySpeakers(tv.Position);
                    string spkNote = spk > 0 ? $" · +{spk} loa ngoài" : "";
                    ShowHud($"<b>[E]</b> Điều khiển <b>{tv.Def.DisplayName}</b> ({state}{spkNote})");
                    return;
                }
                if (SpeakersByInstanceId.TryGetValue(id, out var sp) && sp != null)
                {
                    _lookedSpeaker = sp;
                    ShowHud("<b>Loa ngoài TV</b>   |   Tăng tầm nghe +18 m cho TV trong bán kính 18 m");
                    return;
                }
            }
        }

        HideHud();
    }

    private static TvWorldInstance AttachScreenSurface(ScrewStructure ss, TvBlueprintDef def)
    {
        var rect = def.ScreenRect!;
        var existingTr = ss.transform.Find("SotfWoodTv_BuiltScreen");
        GameObject quad;
        MeshRenderer rend;
        if (existingTr != null)
        {
            quad = existingTr.gameObject;
            rend = quad.GetComponent<MeshRenderer>() ?? quad.AddComponent<MeshRenderer>();
        }
        else
        {
            quad = new GameObject("SotfWoodTv_BuiltScreen");
            quad.transform.SetParent(ss.transform, false);
            quad.AddComponent<MeshFilter>().sharedMesh = GetOrCreateScreenMesh(def.RecipeId, rect.Width, rect.Height);
            rend = quad.AddComponent<MeshRenderer>();
            rend.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Explicit +Z-facing mesh (same verified winding as DecorSignDisplay): sits 6 mm proud of screen_dark
        quad.transform.localPosition = new Vector3(rect.CenterX, rect.CenterY, rect.CenterZ);
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = Vector3.one;

        var idleMat = TvMaterials.Get("screen_dark");
        if (rend != null && idleMat != null)
            rend.sharedMaterial = idleMat;

        string key = TvStateStore.MakeKey(def.RecipeId, ss.transform.position);
        return new TvWorldInstance(key, def, ss, quad, rend!, idleMat!);
    }

    private static Mesh GetOrCreateScreenMesh(int recipeId, float width, float height)
    {
        if (ScreenMeshCache.TryGetValue(recipeId, out var cached) && cached != null)
            return cached;

        float hw = width * 0.5f;
        float hh = height * 0.5f;
        var mesh = new Mesh
        {
            name = $"SotfWoodTv_ScreenMesh_{recipeId}",
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        // Looking from +Z toward -Z: viewer left is +X, viewer right is -X, up is +Y
        mesh.vertices = new[]
        {
            new Vector3( hw,  hh, 0f), // 0: viewer top-left
            new Vector3(-hw,  hh, 0f), // 1: viewer top-right
            new Vector3(-hw, -hh, 0f), // 2: viewer bottom-right
            new Vector3( hw, -hh, 0f), // 3: viewer bottom-left
        };
        mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
        // FrameDecoder outputs vflip RGBA matching Unity Texture2D bottom-up UV: (0,1)=top-left .. (1,0)=bottom-right
        mesh.uv = new[]
        {
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0f, 0f),
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        ScreenMeshCache[recipeId] = mesh;
        return mesh;
    }

    // Do not Harmony-patch PowerGenerator to track these: its short methods crash the game at startup when hooked.
    // This only runs when the player presses play with the solar option on, so one scan is fine.
    private static bool CheckNearbyPower(Vector3 tvPos)
    {
        foreach (var g in UnityEngine.Object.FindObjectsOfType<PowerGenerator>())
            if (g._currentPowerOutput > 0.05f && (g.transform.position - tvPos).sqrMagnitude <= SolarCheckRadius * SolarCheckRadius)
                return true;
        return false;
    }

    private static void PruneDead()
    {
        var deadTvs = TvsByInstanceId.Where(kv => !kv.Value.IsAlive).Select(kv => kv.Key).ToList();
        foreach (var k in deadTvs) TvsByInstanceId.Remove(k);

        var deadSpk = SpeakersByInstanceId.Where(kv => kv.Value == null || kv.Value.gameObject == null).Select(kv => kv.Key).ToList();
        foreach (var k in deadSpk) SpeakersByInstanceId.Remove(k);

        if (SelectedTv != null && !SelectedTv.IsAlive)
            SelectedTv = TvsByInstanceId.Values.FirstOrDefault();
    }

    private static void ShowHud(string text) => CoreHud.SetPrompt(HudOwner, text);

    private static void HideHud() => CoreHud.SetPrompt(HudOwner, null);
}
