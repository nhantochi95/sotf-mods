using Bolt;
using HarmonyLib;
using RedLoader;
using Sons.Crafting.Structures;
using SonsSdk;
using UnityEngine;

namespace SotfWoodTv;

/// <summary>
/// Event-driven tracking of newly built TV / Speaker ScrewStructures (zero FindObjectsOfType polling)
/// plus host-only material refund when a built TV or External Speaker is destroyed.
/// </summary>
internal static class TvDestructionRefundPatch
{
    private static readonly HashSet<int> RefundedIds = new();

    [HarmonyPatch(typeof(ScrewStructureManager), nameof(ScrewStructureManager.Register), new[] { typeof(IScrewStructure) })]
    private static class PatchManagerRegister
    {
        private static void Postfix(IScrewStructure structure)
        {
            if (structure == null) return;
            var ss = structure.TryCast<ScrewStructure>();
            if (ss != null)
                TvWorldManager.OnStructureRegistered(ss);
        }
    }

    [HarmonyPatch(typeof(ScrewStructureDestruction), nameof(ScrewStructureDestruction.DestroyStructure))]
    private static class PatchDestroyStructure
    {
        private static void Prefix(ScrewStructureDestruction __instance)
        {
            if (__instance == null) return;
            HandleDestroyed(__instance.GetComponent<ScrewStructure>(), __instance.transform.position, __instance.transform.rotation);
        }
    }

    [HarmonyPatch(typeof(ScrewStructureManager), nameof(ScrewStructureManager.RegisterDestroyed))]
    private static class PatchManagerRegisterDestroyed
    {
        private static void Prefix(IScrewStructure screwStructureBase)
        {
            if (screwStructureBase == null) return;
            var ss = screwStructureBase.TryCast<ScrewStructure>();
            if (ss == null) return;
            HandleDestroyed(ss, ss.transform.position, ss.transform.rotation);
        }
    }

    private static void HandleDestroyed(ScrewStructure? screw, Vector3 position, Quaternion rotation)
    {
        if (screw == null || screw._recipe == null) return;
        int recipeId = screw._recipe._id;
        if (!TvCatalog.TryGet(recipeId, out var def)) return;

        TvWorldManager.OnStructureDestroyed(screw);

        if (!BoltNetwork.isServerOrNotRunning) return;

        int id = screw.gameObject.GetInstanceID();
        if (!RefundedIds.Add(id)) return;
        if (RefundedIds.Count > 512) RefundedIds.Clear();

        TvStateStore.Instance.Remove(recipeId, position);

        var items = new Il2CppSystem.Collections.Generic.List<int>();
        foreach (var ing in def.Ingredients)
        {
            if (ing.RefundCount <= 0 || !HasPickupPrefab(ing.ItemId)) continue;
            for (int k = 0; k < ing.RefundCount; k++) items.Add(ing.ItemId);
        }

        if (items.Count == 0) return;

        try
        {
            var runner = (MonoBehaviour?)StructureCraftingSystem._instance ?? ScrewStructureManager._instance;
            if (runner == null) return;
            runner.StartCoroutine(ScrewStructureDestruction.SpawnItemsWorker(
                items.Cast<Il2CppSystem.Collections.Generic.IEnumerable<int>>(),
                position + Vector3.up * 0.45f,
                rotation));
            RLog.Msg($"[SotfWoodTv] Refunded {items.Count} items for destroyed {def.DisplayName} ({recipeId}).");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] Destruction refund failed for {recipeId}: {ex}");
        }
    }

    private static bool HasPickupPrefab(int itemId)
    {
        try { return ItemTools.GetPickupPrefab(itemId) != null; }
        catch { return false; }
    }
}
