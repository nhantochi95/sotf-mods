using Bolt;
using HarmonyLib;
using RedLoader;
using Sons.Crafting.Structures;
using SonsSdk;
using UnityEngine;

namespace SotfDecor;

/// <summary>
/// Data-driven host-only material refund when any of the 14 SotfDecor structures is destroyed.
/// Also drops any wrapped gift item stored inside a destroyed Gift Box and prunes custom world state.
/// </summary>
internal static class DecorDestructionRefundPatch
{
    private static readonly HashSet<int> RefundedIds = new();

    [HarmonyPatch(typeof(ScrewStructureDestruction), nameof(ScrewStructureDestruction.DestroyStructure))]
    private static class PatchDestroyStructure
    {
        private static void Prefix(ScrewStructureDestruction __instance)
        {
            if (__instance == null) return;
            TryRefund(__instance.GetComponent<ScrewStructure>(), __instance.transform.position, __instance.transform.rotation);
        }
    }

    [HarmonyPatch(typeof(ScrewStructureManager), nameof(ScrewStructureManager.Register), new[] { typeof(IScrewStructure) })]
    private static class PatchManagerRegister
    {
        private static void Postfix(IScrewStructure structure)
        {
            if (structure == null) return;
            var ss = structure.TryCast<ScrewStructure>();
            if (ss != null)
                DecorInteractions.OnStructureRegistered(ss);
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
            TryRefund(ss, ss.transform.position, ss.transform.rotation);
        }
    }

    private static void TryRefund(ScrewStructure? screw, Vector3 position, Quaternion rotation)
    {
        if (screw == null || !BoltNetwork.isServerOrNotRunning) return;

        int recipeId = screw._recipe != null ? screw._recipe._id : -1;
        if (!DecorCatalog.TryGet(recipeId, out var def)) return;

        int id = screw.gameObject.GetInstanceID();
        if (!RefundedIds.Add(id)) return;
        if (RefundedIds.Count > 512) RefundedIds.Clear();

        var items = new Il2CppSystem.Collections.Generic.List<int>();
        foreach (var ing in def.Ingredients)
        {
            if (ing.RefundCount <= 0) continue;
            if (!HasPickupPrefab(ing.ItemId)) continue;
            for (int k = 0; k < ing.RefundCount; k++)
                items.Add(ing.ItemId);
        }

        // Remove saved state entry and also drop any wrapped gift item so players never lose items!
        int storedGift = DecorStateStore.Instance.RemoveAndGetGiftItem(recipeId, position);
        if (storedGift > 0 && HasPickupPrefab(storedGift))
            items.Add(storedGift);

        if (items.Count == 0) return;

        try
        {
            var runner = (MonoBehaviour?)StructureCraftingSystem._instance ?? ScrewStructureManager._instance;
            if (runner == null) return;
            runner.StartCoroutine(ScrewStructureDestruction.SpawnItemsWorker(
                items.Cast<Il2CppSystem.Collections.Generic.IEnumerable<int>>(),
                position + Vector3.up * 0.45f,
                rotation));
            RLog.Msg($"[SotfDecor] Refunded {items.Count} items for destroyed {def.DisplayName} ({recipeId}, gift={storedGift}).");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] Destruction refund failed for {recipeId}: {ex}");
        }
    }

    private static bool HasPickupPrefab(int itemId)
    {
        try { return ItemTools.GetPickupPrefab(itemId) != null; }
        catch { return false; }
    }
}
