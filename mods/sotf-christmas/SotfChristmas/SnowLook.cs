using HarmonyLib;
using RedLoader;
using Sons.Atmosphere;
using UnityEngine;

namespace SotfChristmas;

/// <summary>
/// Makes the world look snowy without touching the season.
/// The game draws ground snow from shader values set in SnowHeightManager.ApplyProfile, while gameplay (cold, footprints,
/// the height a host sends to clients) reads SnowHeightManager._currentProfile. Only the first one is replaced here.
/// </summary>
public static class SnowLook
{
    private static bool _on;
    private static bool _applied; // false in a fresh world, whose shader values may still be from the last one
    private static SnowProfile _winter;
    private static SeasonsManager.Season _realSeason;

    public static bool IsOn => _on;

    public static void Set(bool on)
    {
        var snow = SnowHeightManager.Instance;
        var seasons = SeasonsManager.Instance;
        if (snow == null || seasons == null || snow._currentProfile == null) { _on = false; _winter = null; return; }
        if (on == _on && _applied) return;
        _applied = true;

        _realSeason = SeasonsManager.ActiveSeason;
        _winter = snow._winterSnowProfile;
        _on = on && _winter != null;
        snow.ApplyProfile(snow._currentProfile); // the patch below swaps the argument while on
        RefreshSwappers();
        RLog.Msg($"[SotfChristmas] Snow cover {(_on ? "on" : "off")} (season stays {_realSeason}, drawn height {(_on ? _winter : snow._currentProfile)._snowHeight:0.0}, gameplay height {snow.CurrentSnowHeight:0.0})");
    }

    /// <summary>Call now and then: when the real season moves on, let the game apply it fully before dressing it up again.</summary>
    public static void FollowRealSeason()
    {
        if (!_on || SeasonsManager.Instance == null || SeasonsManager.ActiveSeason == _realSeason) return;
        Set(false);
        Set(true);
    }

    public static void Forget()
    {
        _on = false;
        _applied = false;
        _winter = null;
    }

    private static void RefreshSwappers()
    {
        var target = _on ? SeasonsManager.Season.Winter : _realSeason;
        foreach (var swapper in UnityEngine.Object.FindObjectsOfType<SeasonalAssetSwapper>(true))
        {
            // Inactive ones ask the season again by themselves when they wake up, unless they already wear winter
            if (_on ? swapper._appliedSeason == target || !swapper.isActiveAndEnabled
                    : swapper._appliedSeason == target && target != SeasonsManager.Season.Winter) continue;
            try { swapper.ApplySeason(_realSeason); }
            catch (Exception ex) { RLog.Warning($"[SotfChristmas] {swapper.name}: {ex.Message}"); }
        }
    }

    [HarmonyPatch(typeof(SnowHeightManager), nameof(SnowHeightManager.ApplyProfile))]
    private static class ApplyProfilePatch
    {
        private static void Prefix(ref SnowProfile snowProfile)
        {
            if (_on && _winter != null) snowProfile = _winter;
        }
    }

    [HarmonyPatch(typeof(SeasonalAssetSwapper), nameof(SeasonalAssetSwapper.ApplySeason))]
    private static class ApplySeasonPatch
    {
        // Below the gameplay snow line the game would refuse winter, so that comparison is skipped for this one call
        private static void Prefix(SeasonalAssetSwapper __instance, ref SeasonsManager.Season applySeason, out bool __state)
        {
            __state = _on && __instance._forceWinterAtSnowHeight;
            if (_on) applySeason = SeasonsManager.Season.Winter;
            if (__state) __instance._forceWinterAtSnowHeight = false;
        }

        private static void Postfix(SeasonalAssetSwapper __instance, bool __state)
        {
            if (__state) __instance._forceWinterAtSnowHeight = true;
        }
    }

    // Component swaps switch whole objects on and off, which can include colliders. Meshes and materials are enough for the look.
    [HarmonyPatch(typeof(SeasonalAssetSwapper), nameof(SeasonalAssetSwapper.SwapComponent))]
    private static class SwapComponentPatch
    {
        private static bool Prefix() => !_on || _realSeason == SeasonsManager.Season.Winter;
    }
}
