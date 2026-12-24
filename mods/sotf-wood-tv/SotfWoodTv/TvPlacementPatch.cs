using HarmonyLib;
using RedLoader;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using TheForest.Player.Actions;
using TheForest.Utils;
using UnityEngine;

namespace SotfWoodTv;

/// <summary>
/// Realistic multi-surface SinglePlaceOperation patch for SotfWoodTv blueprints:
/// - Tabletop (TV Để Bàn, Loa Ngoài TV): places flush on wooden tables, shelves, rugs, floors, and terrain.
/// - Wall (TV Treo Tường): mounts flush facing outward on cabin walls, stone walls, posts, and tree trunks; rejects flat ground.
/// </summary>
public static class TvPlacementPatch
{
    private const float MinRayDist = 0.45f;
    private const float MaxRayDist = 6.0f;

    private static IntPtr _activeOpPtr;
    private static int _activeFrame = -1;
    private static bool _activeValid;
    private static Vector3 _activePos;
    private static Quaternion _activeRot;
    private static string _activeSurfaceKind = "";

    private static int _ignoredLayerMask;
    private static bool _layersInit;

    public static string LastSurfaceKind => _activeSurfaceKind;

    private static int GetIgnoredLayerMask()
    {
        if (_layersInit) return _ignoredLayerMask;
        _layersInit = true;
        int mask = 0;
        foreach (var name in new[] { "Player", "Water", "Ignore Raycast", "FirstPerson", "ViewModel", "Ragdoll", "UI", "Actor", "Enemy", "Character", "AI" })
        {
            int l = LayerMask.NameToLayer(name);
            if (l >= 0 && l < 32) mask |= (1 << l);
        }
        _ignoredLayerMask = mask;
        return _ignoredLayerMask;
    }

    private static bool IsCustomPlacement(int recipeId, out TvBlueprintDef def)
    {
        if (!TvCatalog.TryGet(recipeId, out def)) return false;
        return def.Placement is TvPlacementKind.Tabletop or TvPlacementKind.Wall;
    }

    private static bool HasFreshOverride(PlayerStructurePlaceAction.SinglePlaceOperation? op)
    {
        if (op == null) return false;
        return op.Pointer == _activeOpPtr && Math.Abs(Time.frameCount - _activeFrame) <= 2;
    }

    [HarmonyPatch(typeof(PlayerStructurePlaceAction), nameof(PlayerStructurePlaceAction.LateUpdate))]
    private static class PatchPlaceActionLateUpdate
    {
        private static void Postfix(PlayerStructurePlaceAction __instance)
        {
            if (__instance == null || !__instance.InPlacementMode) return;
            var op = __instance._defaultPlaceOperation;
            if (op == null || op._recipe == null) return;
            if (!IsCustomPlacement(op._recipe._id, out var def)) return;

            ApplyPlacement(op, def);
        }
    }

    [HarmonyPatch(typeof(PlayerStructurePlaceAction.SinglePlaceOperation), nameof(PlayerStructurePlaceAction.SinglePlaceOperation.ShowGhostAsValid), MethodType.Getter)]
    private static class PatchShowGhostAsValid
    {
        private static void Postfix(PlayerStructurePlaceAction.SinglePlaceOperation __instance, ref bool __result)
        {
            if (HasFreshOverride(__instance))
                __result = _activeValid;
        }
    }

    [HarmonyPatch(typeof(PlayerStructurePlaceAction.SinglePlaceOperation), nameof(PlayerStructurePlaceAction.SinglePlaceOperation.CheckIfPlacementSpaceIsValid))]
    private static class PatchCheckSpaceValid
    {
        private static void Postfix(PlayerStructurePlaceAction.SinglePlaceOperation __instance, ref bool __result)
        {
            if (HasFreshOverride(__instance))
                __result = _activeValid;
        }
    }

    [HarmonyPatch(typeof(PlayerStructurePlaceAction.SinglePlaceOperation), nameof(PlayerStructurePlaceAction.SinglePlaceOperation.TheForest_Player_Actions_PlayerStructurePlaceAction_IPlaceOperation_OnPlace))]
    private static class PatchOnPlace
    {
        private static bool Prefix(PlayerStructurePlaceAction.SinglePlaceOperation __instance, StructureCraftingSystem structureCraftingSystem)
        {
            if (__instance == null || __instance._recipe == null) return true;
            if (TvCatalog.TryGet(__instance._recipe._id, out _) && !SotfCore.Core.AllowOrTell("SotfWoodTv")) return false;
            if (!IsCustomPlacement(__instance._recipe._id, out var def)) return true;

            ApplyPlacement(__instance, def);
            if (!_activeValid || structureCraftingSystem == null) return false;

            try
            {
                // Never invoke __instance._onPlaced here (causes infinite recursion / 0xc00000fd stack overflow).
                structureCraftingSystem.PlaceStructureNode(
                    __instance._recipe,
                    _activePos,
                    _activeRot,
                    false,
                    default,
                    __instance._placeBuilt,
                    false,
                    null);
                RLog.Msg($"[SotfWoodTv] Placed {def.DisplayName} ({def.RecipeId}) on {_activeSurfaceKind} at {_activePos}.");
            }
            catch (Exception ex)
            {
                RLog.Error($"[SotfWoodTv] Custom OnPlace failed for {def.RecipeId}: {ex}");
            }
            return false;
        }
    }

    private static void ApplyPlacement(PlayerStructurePlaceAction.SinglePlaceOperation op, TvBlueprintDef def)
    {
        var cam = LocalPlayer.MainCam;
        var preview = op.PreviewStructureNode;
        if (cam == null || preview == null) return;

        var ray = new Ray(cam.transform.position, cam.transform.forward);
        bool hitFound = TryFindBestHit(ray, preview.transform, MaxRayDist, out var bestHit);

        bool valid = false;
        Vector3 pos = cam.transform.position + cam.transform.forward * 2.5f;
        float baseYaw = cam.transform.eulerAngles.y + 180f + op._rotationAnglesDegrees;
        Quaternion rot = Quaternion.Euler(0f, baseYaw, 0f);
        string kind = "none";

        if (hitFound)
        {
            Vector3 n = bestHit.normal.normalized;
            if (def.Placement == TvPlacementKind.Tabletop)
            {
                if (n.y >= 0.62f)
                {
                    pos = bestHit.point;
                    rot = Quaternion.Euler(0f, baseYaw, 0f);
                    valid = true;
                    kind = "horizontal";
                }
            }
            else if (def.Placement == TvPlacementKind.Wall)
            {
                if (Mathf.Abs(n.y) <= 0.42f)
                {
                    var flatN = new Vector3(n.x, 0f, n.z);
                    if (flatN.sqrMagnitude > 0.001f)
                    {
                        flatN.Normalize();
                        pos = bestHit.point + flatN * def.WallFlushOffset;
                        rot = Quaternion.LookRotation(flatN, Vector3.up);
                        valid = true;
                        kind = "wall";
                    }
                }
            }
        }

        _activeOpPtr = op.Pointer;
        _activeFrame = Time.frameCount;
        _activeValid = valid;
        _activePos = pos;
        _activeRot = rot;
        _activeSurfaceKind = kind;

        op._dynamicParent = null;
        op._screwParent = null;
        op._freeFormParent = null;
        op.TargetTree = null;
        if (op._placementTargetRoot != null)
            op._placementTargetRoot.position = pos;
        if (op._placementTargetRotation != null)
            op._placementTargetRotation.rotation = rot;
        op.HasValidPlacementTarget = valid;

        preview.transform.SetPositionAndRotation(pos, rot);
        var swappers = op.GhostSwappers;
        if (swappers != null)
        {
            for (int i = 0; i < swappers.Count; i++)
                swappers[i]?.SetValid(valid);
        }
        try { op.TogglePlaceIcon(valid); } catch { }
    }

    private static bool TryFindBestHit(Ray ray, Transform previewRoot, float maxDist, out RaycastHit bestHit)
    {
        bestHit = default;
        int ignoreMask = GetIgnoredLayerMask();
        var playerRoot = LocalPlayer.Transform;

        var hits = Physics.RaycastAll(ray, maxDist, ~ignoreMask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h.distance < MinRayDist || h.distance >= bestDist) continue;
            var col = h.collider;
            if (col == null) continue;
            var tr = col.transform;
            if (tr == null) continue;
            if (previewRoot != null && (tr == previewRoot || tr.IsChildOf(previewRoot))) continue;
            if (playerRoot != null && (tr == playerRoot || tr.IsChildOf(playerRoot))) continue;
            if (col.GetComponentInParent<StructureCraftingNode>() != null) continue;
            if (col.GetComponentInParent<PickUp>() != null) continue;
            var rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic) continue;

            bestDist = h.distance;
            bestHit = h;
            found = true;
        }
        return found;
    }
}
