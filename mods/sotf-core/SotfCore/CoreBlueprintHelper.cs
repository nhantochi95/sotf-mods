using Bolt;
using HarmonyLib;
using RedLoader;
using SonsSdk;
using SonsSdk.Building;
using UnityEngine;

namespace SotfCore;

/// <summary>
/// Shared Method B blueprint prefab activation helper (RedLoader 0.8.6 PrefabComponentEnabler workaround).
/// Used by SotfDecor and future custom buildable mods (such as Phase 3 TV blueprints).
/// </summary>
public static class CoreBlueprintHelper
{
    private static GameObject? _shelf;

    public static GameObject EnsurePrefabShelf()
    {
        if (_shelf != null) return _shelf;
        _shelf = new GameObject("SotfCore_PrefabShelf");
        _shelf.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(_shelf);
        return _shelf;
    }

    public static void FixPrefabActivation(GameObject prefab, MonoBehaviour? mainComponent)
    {
        if (prefab == null) return;
        foreach (var enabler in prefab.GetComponents<UnityUtils.PrefabComponentEnabler>())
            UnityEngine.Object.DestroyImmediate(enabler);
        var shelf = EnsurePrefabShelf();
        prefab.transform.SetParent(shelf.transform, false);
        prefab.SetActive(true);
        if (mainComponent != null)
            mainComponent.enabled = true;
    }

    // ---------- Network prefabs for joining clients ----------

    private static readonly List<(int first, int last, Action register)> _networkRanges = new();
    private static bool _registering;

    /// <summary>
    /// Bolt disconnects a joining client that receives an entity with an unknown prefab id, and the host's entities can
    /// arrive while the client is still loading. Ids in this range are registered the moment Bolt first asks for one.
    /// Leave register out for blueprints that went through CustomBlueprintManager.TryRegister.
    /// </summary>
    public static void RegisterNetworkRange(int firstId, int lastId, Action? register = null)
        => _networkRanges.Add((firstId, lastId, register ?? RegisterSdkBlueprints));

    private static void RegisterSdkBlueprints()
    {
        if (ConstructionTools.GetRecipe(25) == null) throw new Exception("the game's recipe database is not loaded yet");
        AccessTools.Method(typeof(CustomBlueprintManager), "OnGameActivated").Invoke(null, null);
    }

    private static void EnsureNetworkPrefab(PrefabId id)
    {
        if (_registering) return;
        int value = id.Value;
        foreach (var (first, last, register) in _networkRanges)
        {
            if (value < first || value > last) continue;
            if (!BoltNetwork.isClient || PrefabDatabase._lookup.ContainsKey(id)) return;
            _registering = true;
            try
            {
                register();
                RLog.Msg($"[SotfCore] Prefab {value} was needed before the world was ready; registered now: {PrefabDatabase._lookup.ContainsKey(id)}.");
            }
            catch (Exception ex) { RLog.Error($"[SotfCore] Early registration for prefab {value} failed: {ex}"); }
            finally { _registering = false; }
            return;
        }
    }

    [HarmonyPatch(typeof(PrefabDatabase), nameof(PrefabDatabase.Find))]
    private static class PrefabFindPatch
    {
        // Runs before Bolt has started too: touch nothing of Bolt until the id is known to be ours
        private static void Prefix(PrefabId id) => EnsureNetworkPrefab(id);
    }
}
