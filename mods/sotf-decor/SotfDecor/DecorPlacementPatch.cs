using HarmonyLib;
using RedLoader;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using TheForest.Player.Actions;
using TheForest.Utils;
using UnityEngine;

namespace SotfDecor;

/// <summary>
/// Provides realistic, surface-aware interactive placement for SotfDecor items:
/// - MultiSurfaceLight (Đèn lồng Noel): stands flat on tables/shelves/rugs/floors/ground,
///   hangs outward on cabin walls/posts/stone fireplaces/living tree trunks,
///   and suspends by its top bail ring from ceilings/overhangs.
/// - Tabletop (Hộp quà, Cụm nến Noel): snaps cleanly onto tables, shelves, fireplace mantels, rugs, floors, and ground.
/// - Wall (Vòng nguyệt quế, Tất treo Noel): mounts flush facing outward on walls, doors, fireplaces, posts, and tree trunks.
/// </summary>
internal static class DecorPlacementPatch
{
    private const float MinRayDist = 0.40f;
    private const float MaxRayDist = 5.5f;
    private const float LanternBackOffset = 0.132f;
    private const float LanternWallDropY = 0.40f;
    private const float LanternCeilingHeight = 0.520f;
    private const float WreathFlushOffset = 0.015f;
    private const float StockingFlushOffset = 0.008f;

    private static IntPtr _activeOpPtr;
    private static int _activeFrame = -1;
    private static bool _activeValid;
    private static Vector3 _activePos;
    private static Quaternion _activeRot;
    private static string _activeSurfaceKind = "";

    private static int _ignoredLayerMask;
    private static bool _layersInit;

    public static string LastSurfaceKind => _activeSurfaceKind;

    internal static int GetIgnoredLayerMask()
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

    private static bool IsCustomPlacement(int recipeId, out DecorItemDef def)
    {
        if (!DecorCatalog.TryGet(recipeId, out def)) return false;
        return def.Placement is DecorPlacementKind.MultiSurfaceLight
            or DecorPlacementKind.Tabletop
            or DecorPlacementKind.Wall;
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

            ApplyRealisticPlacement(op, def);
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
            if (DecorCatalog.TryGet(__instance._recipe._id, out _) && !SotfCore.Core.AllowOrTell("SotfDecor")) return false;
            if (!IsCustomPlacement(__instance._recipe._id, out var def)) return true;

            // Recompute at exact placement click to guarantee fresh position/rotation
            ApplyRealisticPlacement(__instance, def);
            if (!_activeValid) return false;

            if (structureCraftingSystem == null) return false;
            try
            {
                // NOTE: Never invoke __instance._onPlaced here — _onPlaced IS PlayerStructurePlaceAction.OnPlaceStructureNode,
                // which called us! Invoking it causes infinite recursion (0xc00000fd stack overflow).
                // OnPlaceStructureNode exits placement mode cleanly as soon as OnPlace returns.
                structureCraftingSystem.PlaceStructureNode(
                    __instance._recipe,
                    _activePos,
                    _activeRot,
                    false,
                    default,
                    __instance._placeBuilt,
                    false,
                    null);
                RLog.Msg($"[SotfDecor] Placed {def.DisplayName} ({def.RecipeId}) on {_activeSurfaceKind} at {_activePos}.");
            }
            catch (Exception ex)
            {
                RLog.Error($"[SotfDecor] Custom OnPlace failed for {def.RecipeId}: {ex}");
            }
            return false;
        }
    }

    private static void ApplyRealisticPlacement(PlayerStructurePlaceAction.SinglePlaceOperation op, DecorItemDef def)
    {
        var cam = LocalPlayer.MainCam;
        var preview = op.PreviewStructureNode;
        if (cam == null || preview == null) return;

        var ray = new Ray(cam.transform.position, cam.transform.forward);
        bool hitFound = TryFindBestSurfaceHit(ray, preview.transform, MaxRayDist, out var bestHit);

        bool valid = false;
        Vector3 pos = cam.transform.position + cam.transform.forward * 2.2f;
        Quaternion rot = Quaternion.Euler(0f, cam.transform.eulerAngles.y + 180f + op._rotationAnglesDegrees, 0f);
        string kind = "none";

        if (hitFound)
        {
            Vector3 n = bestHit.normal.normalized;
            float baseYaw = cam.transform.eulerAngles.y + 180f + op._rotationAnglesDegrees;

            switch (def.Placement)
            {
                case DecorPlacementKind.MultiSurfaceLight:
                    if (n.y >= 0.58f)
                    {
                        // Stand flat upright on tables, shelves, fireplace mantels, rugs, floors, or ground
                        pos = bestHit.point;
                        rot = Quaternion.Euler(0f, baseYaw, 0f);
                        valid = true;
                        kind = "horizontal";
                    }
                    else if (n.y <= -0.58f)
                    {
                        // Suspend from ceiling / roof beam / overhang by top forged-iron bail ring
                        pos = bestHit.point - Vector3.up * LanternCeilingHeight;
                        rot = Quaternion.Euler(0f, baseYaw, 0f);
                        valid = true;
                        kind = "ceiling";
                    }
                    else
                    {
                        // Hang upright on living tree trunk, cabin log wall, post, door, or stone fireplace
                        // Crosshair aims at the mounting bracket / top hook; lantern hangs naturally downward
                        var flatN = new Vector3(n.x, 0f, n.z);
                        if (flatN.sqrMagnitude > 0.001f)
                        {
                            flatN.Normalize();
                            pos = bestHit.point + flatN * LanternBackOffset - Vector3.up * LanternWallDropY;
                            rot = Quaternion.LookRotation(flatN, Vector3.up);
                            valid = true;
                            kind = "wall_or_tree";
                        }
                    }
                    break;

                case DecorPlacementKind.Tabletop:
                    if (n.y >= 0.62f)
                    {
                        pos = bestHit.point;
                        rot = Quaternion.Euler(0f, baseYaw, 0f);
                        valid = true;
                        kind = "horizontal";
                    }
                    else
                    {
                        pos = bestHit.point;
                        rot = Quaternion.Euler(0f, baseYaw, 0f);
                        valid = false;
                        kind = "too_steep";
                    }
                    break;

                case DecorPlacementKind.Wall:
                    if (Mathf.Abs(n.y) <= 0.52f)
                    {
                        var flatN = new Vector3(n.x, 0f, n.z);
                        if (flatN.sqrMagnitude > 0.001f)
                        {
                            flatN.Normalize();
                            float flush = def.RecipeId == DecorCatalog.WreathId ? WreathFlushOffset : StockingFlushOffset;
                            pos = bestHit.point + flatN * flush;
                            rot = Quaternion.LookRotation(flatN, Vector3.up);
                            valid = true;
                            kind = "wall_or_tree";
                        }
                    }
                    else
                    {
                        pos = bestHit.point + Vector3.up * 0.35f;
                        rot = Quaternion.Euler(0f, baseYaw, 0f);
                        valid = false;
                        kind = "needs_vertical";
                    }
                    break;
            }
        }

        // Prevent underwater placement just like vanilla recipes
        if (valid && pos.y < -0.5f)
            valid = false;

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

        preview.transform.SetPositionAndRotation(pos, rot);
        op.HasValidPlacementTarget = valid;
        if (op._placeIcon != null)
            op.TogglePlaceIcon(valid);

        if (op.GhostSwappers != null)
        {
            for (int i = 0; i < op.GhostSwappers.Count; i++)
            {
                var sw = op.GhostSwappers[i];
                if (sw != null) sw.SetValid(valid);
            }
        }
    }

    internal static bool TryFindBestSurfaceHit(Ray ray, Transform? ignoreRoot, float maxDist, out RaycastHit bestHit, float minDist = MinRayDist)
    {
        bestHit = default;
        int layerMask = ~GetIgnoredLayerMask();
        var hits = Physics.RaycastAll(ray, maxDist, layerMask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Count == 0) return false;

        var playerRoot = LocalPlayer.Transform;
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hits.Count; i++)
        {
            var h = hits[i];
            if (h.distance < minDist || h.distance >= bestDist) continue;
            var col = h.collider;
            if (col == null) continue;

            var tr = col.transform;
            if (ignoreRoot != null && (tr == ignoreRoot || tr.IsChildOf(ignoreRoot))) continue;
            if (playerRoot != null && (tr == playerRoot || tr.IsChildOf(playerRoot))) continue;

            // Ignore ghost crafting nodes, loose world item pickups, and moving physics actors/animals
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
