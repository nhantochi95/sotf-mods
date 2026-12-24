using Bolt;
using RedLoader;
using SonsSdk;
using UnityEngine;
using SysMath = System.Math;

namespace SotfWoodTv;

[Serializable]
public sealed class TvSavedEntry
{
    public string Key = "";
    public int RecipeId;
    public float X, Y, Z;
    public string Url = "";
    public string Title = "";
    public bool Loop;
    public bool Paused;
    public double PositionMs;
    public List<string> Playlist = new();
}

[Serializable]
public sealed class TvSaveBlob
{
    public int Version = 1;
    public List<TvSavedEntry> Entries = new();
}

/// <summary>
/// Persists per-TV state (last video URL, loop, shared playlist) in the host world save via SonsSaveTools.
/// Skips Load on co-op clients so host remains authoritative.
/// </summary>
public sealed class TvStateStore : ICustomSaveable<TvSaveBlob>
{
    public static TvStateStore Instance { get; } = new();

    private readonly Dictionary<string, TvSavedEntry> _entries = new(StringComparer.Ordinal);
    private bool _registered;

    public string Name => "SotfWoodTvState";
    public bool IncludeInPlayerSave => false;

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        try
        {
            SonsSaveTools.Register(this);
            RLog.Msg($"[SotfWoodTv] Registered world save serializer '{Name}'.");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] Failed registering save serializer: {ex}");
        }
    }

    public static string MakeKey(int recipeId, Vector3 pos)
    {
        int qx = (int)SysMath.Round(pos.x * 2f);
        int qy = (int)SysMath.Round(pos.y * 2f);
        int qz = (int)SysMath.Round(pos.z * 2f);
        return $"{recipeId}:{qx}:{qy}:{qz}";
    }

    public TvSavedEntry GetOrCreate(int recipeId, Vector3 pos)
    {
        if (TryFindNear(recipeId, pos, out var found)) return found;
        string key = MakeKey(recipeId, pos);
        var entry = new TvSavedEntry { Key = key, RecipeId = recipeId, X = pos.x, Y = pos.y, Z = pos.z };
        _entries[key] = entry;
        return entry;
    }

    public bool TryFindNear(int recipeId, Vector3 pos, out TvSavedEntry entry)
    {
        string exact = MakeKey(recipeId, pos);
        if (_entries.TryGetValue(exact, out entry!)) return true;

        foreach (var e in _entries.Values)
        {
            if (e.RecipeId != recipeId) continue;
            if (Vector3.Distance(new Vector3(e.X, e.Y, e.Z), pos) <= 1.25f)
            {
                entry = e;
                return true;
            }
        }
        entry = null!;
        return false;
    }

    public void Remove(int recipeId, Vector3 pos)
    {
        if (TryFindNear(recipeId, pos, out var entry))
            _entries.Remove(entry.Key);
    }

    public void ClearRuntime() => _entries.Clear();

    public TvSaveBlob Save()
    {
        var blob = new TvSaveBlob { Version = 1 };
        // Coop clients also serialize ICustomSaveable into their player save; never write host TV state there.
        if (BoltNetwork.isClient) return blob;
        foreach (var e in _entries.Values)
            blob.Entries.Add(e);
        return blob;
    }

    public void Load(TvSaveBlob data)
    {
        if (BoltNetwork.isClient) return;
        _entries.Clear();
        if (data?.Entries == null) return;
        foreach (var e in data.Entries)
        {
            if (e == null || string.IsNullOrEmpty(e.Key)) continue;
            e.Playlist ??= new List<string>();
            _entries[e.Key] = e;
        }
        RLog.Msg($"[SotfWoodTv] Loaded {_entries.Count} saved TV state(s).");
    }
}
