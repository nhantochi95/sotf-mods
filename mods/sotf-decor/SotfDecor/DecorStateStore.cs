using Bolt;
using RedLoader;
using SonsSdk;
using UnityEngine;

namespace SotfDecor;

[Serializable]
public class DecorEntry
{
    public string Key { get; set; } = "";
    public int RecipeId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public bool LightOn { get; set; } = true;
    public bool HasEnd { get; set; }
    public float EndX { get; set; }
    public float EndY { get; set; }
    public float EndZ { get; set; }
    public int GiftItemId { get; set; }
    public string SignText { get; set; } = DecorStateStore.DefaultSignText;

    public Vector3 Position => new(X, Y, Z);
    public Vector3 EndPosition => new(EndX, EndY, EndZ);
}

[Serializable]
public class DecorSaveBlob
{
    public int Version { get; set; } = 2;
    public List<DecorEntry> Entries { get; set; } = new();
}

/// <summary>
/// Persists per-instance interactive decor state (light ON/OFF, 2-point string light endpoints,
/// Gift Box stored item IDs, and Vietnamese Greeting Sign text) inside the world save via SonsSaveTools.
/// Matches built ScrewStructures by recipeId + world position (tolerance 0.25 m).
/// </summary>
public sealed class DecorStateStore : ICustomSaveable<DecorSaveBlob>
{
    public const string DefaultSignText = "Chúc Mừng Giáng Sinh!";

    public static DecorStateStore Instance { get; } = new();

    private readonly List<DecorEntry> _entries = new();
    private bool _registered;

    public string Name => "SotfDecorState";
    public bool IncludeInPlayerSave => false;

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        try
        {
            SonsSaveTools.Register(this);
            RLog.Msg("[SotfDecor] Registered world save serializer 'SotfDecorState'.");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] Failed registering SonsSaveTools serializer: {ex}");
        }
    }

    public DecorSaveBlob Save()
    {
        var blob = new DecorSaveBlob { Version = 2 };
        // Coop clients also serialize ICustomSaveable into their own player save; never leak host world decor there.
        if (BoltNetwork.isClient) return blob;
        foreach (var e in _entries)
            blob.Entries.Add(Clone(e));
        RLog.Msg($"[SotfDecor] Saved {blob.Entries.Count} custom decor state entries.");
        return blob;
    }

    public void Load(DecorSaveBlob? obj)
    {
        if (BoltNetwork.isClient) return;
        _entries.Clear();
        if (obj?.Entries != null)
        {
            foreach (var e in obj.Entries)
            {
                if (e == null || e.RecipeId <= 0) continue;
                if (string.IsNullOrEmpty(e.Key))
                    e.Key = MakeKey(e.RecipeId, e.Position);
                if (string.IsNullOrEmpty(e.SignText))
                    e.SignText = DefaultSignText;
                _entries.Add(Clone(e));
            }
        }
        RLog.Msg($"[SotfDecor] Loaded {_entries.Count} custom decor state entries.");
        DecorInteractions.MarkNeedsVisualSync();
    }

    public void ClearRuntime()
    {
        _entries.Clear();
    }

    public IReadOnlyList<DecorEntry> AllEntries => _entries;

    public static string MakeKey(int recipeId, Vector3 pos) =>
        $"{recipeId}:{Mathf.RoundToInt(pos.x * 20f)}_{Mathf.RoundToInt(pos.y * 20f)}_{Mathf.RoundToInt(pos.z * 20f)}";

    public DecorEntry? Find(int recipeId, Vector3 pos, float tolerance = 0.28f)
    {
        float tolSq = tolerance * tolerance;
        DecorEntry? best = null;
        float bestDistSq = tolSq;
        for (int i = 0; i < _entries.Count; i++)
        {
            var e = _entries[i];
            if (e.RecipeId != recipeId) continue;
            float dSq = (e.Position - pos).sqrMagnitude;
            if (dSq <= bestDistSq)
            {
                bestDistSq = dSq;
                best = e;
            }
        }
        return best;
    }

    public DecorEntry GetOrCreate(int recipeId, Vector3 pos)
    {
        var existing = Find(recipeId, pos);
        if (existing != null) return existing;
        var entry = new DecorEntry
        {
            Key = MakeKey(recipeId, pos),
            RecipeId = recipeId,
            X = pos.x,
            Y = pos.y,
            Z = pos.z,
            LightOn = true,
            SignText = DefaultSignText
        };
        _entries.Add(entry);
        return entry;
    }

    public bool GetLightOn(int recipeId, Vector3 pos) => Find(recipeId, pos)?.LightOn ?? true;

    public void SetLightOn(int recipeId, Vector3 pos, bool on)
    {
        var e = GetOrCreate(recipeId, pos);
        e.LightOn = on;
    }

    public bool TryGetStringEnd(int recipeId, Vector3 pos, out Vector3 endWorld)
    {
        var e = Find(recipeId, pos);
        if (e != null && e.HasEnd)
        {
            endWorld = e.EndPosition;
            return true;
        }
        endWorld = Vector3.zero;
        return false;
    }

    public void SetStringEnd(int recipeId, Vector3 pos, bool hasEnd, Vector3 endWorld)
    {
        var e = GetOrCreate(recipeId, pos);
        e.HasEnd = hasEnd;
        e.EndX = endWorld.x;
        e.EndY = endWorld.y;
        e.EndZ = endWorld.z;
    }

    public int GetGiftItemId(int recipeId, Vector3 pos) => Find(recipeId, pos)?.GiftItemId ?? 0;

    public void SetGiftItemId(int recipeId, Vector3 pos, int itemId)
    {
        var e = GetOrCreate(recipeId, pos);
        e.GiftItemId = itemId;
    }

    public string GetSignText(int recipeId, Vector3 pos)
    {
        var t = Find(recipeId, pos)?.SignText;
        return string.IsNullOrWhiteSpace(t) ? DefaultSignText : t;
    }

    public void SetSignText(int recipeId, Vector3 pos, string text)
    {
        var e = GetOrCreate(recipeId, pos);
        e.SignText = SanitizeSignText(text);
    }

    public int RemoveAndGetGiftItem(int recipeId, Vector3 pos)
    {
        var e = Find(recipeId, pos, 0.45f);
        if (e == null) return 0;
        int item = e.GiftItemId;
        _entries.Remove(e);
        return item;
    }

    public static string SanitizeSignText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DefaultSignText;
        var clean = raw.Replace("\r", "").Trim();
        // Strip TMP rich-text angle brackets from untrusted network/user input
        clean = clean.Replace("<", "").Replace(">", "");
        if (clean.Length > 120) clean = clean[..120];
        return string.IsNullOrWhiteSpace(clean) ? DefaultSignText : clean;
    }

    private static DecorEntry Clone(DecorEntry s) => new()
    {
        Key = s.Key,
        RecipeId = s.RecipeId,
        X = s.X, Y = s.Y, Z = s.Z,
        LightOn = s.LightOn,
        HasEnd = s.HasEnd,
        EndX = s.EndX, EndY = s.EndY, EndZ = s.EndZ,
        GiftItemId = s.GiftItemId,
        SignText = s.SignText
    };
}
