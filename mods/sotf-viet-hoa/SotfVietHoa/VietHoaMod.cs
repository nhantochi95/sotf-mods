using System.Collections;
using HarmonyLib;
using RedLoader;
using SonsSdk;
using SUI;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace SotfVietHoa;

/// <summary>
/// Standalone Vietnamese localization mod for Sons Of The Forest (RedLoader 0.8.6).
/// Overrides Unity Localization StringTables at runtime and attaches a dynamic Vietnamese SDF fallback font.
/// Does not depend on SotfCore or modify any original game files.
/// </summary>
public sealed class VietHoaMod : SonsMod
{
    public const string Version = "0.1.0";

    private bool _setupDone;

    public VietHoaMod()
    {
        HarmonyPatchAll = true;
    }

    protected override void OnInitializeMod()
    {
        Config.Init();
        LocalizationApplier.LoadTranslations();
        RLog.Msg($"[SotfVietHoa] v{Version} initialized (enabled={Config.Enabled.Value}, keys={LocalizationApplier.LoadedKeyCount}).");
    }

    protected override void OnSdkInitialized()
    {
        if (!_setupDone)
        {
            _setupDone = true;
            try
            {
                SettingsRegistry.CreateSettings(this, null, typeof(Config), changesNeedRestart: false, OnSettingsClosed);
            }
            catch (Exception ex)
            {
                RLog.Warning($"[SotfVietHoa] SettingsRegistry failed: {ex.Message}");
            }
        }

        TriggerApply();
    }

    protected override void OnSonsSceneInitialized(ESonsScene sonsScene)
    {
        base.OnSonsSceneInitialized(sonsScene);
        if (sonsScene == ESonsScene.Title || sonsScene == ESonsScene.Game)
            TriggerApply();
    }

    protected override void OnGameStart()
    {
        TriggerApply();
    }

    private static void OnSettingsClosed()
    {
        VietnameseFontPatcher.EnsureFallbackInstalled();
        LocalizationApplier.ApplyCurrentMode();
    }

    internal static void TriggerApply() => ApplyAllDeferred().RunCoro();

    private static IEnumerator ApplyAllDeferred()
    {
        yield return null;
        VietnameseFontPatcher.EnsureFallbackInstalled();
        LocalizationApplier.ApplyCurrentMode();

        // Second pass after 1s catches late-loaded Addressable tables and font assets on title/world entry
        yield return new WaitForSeconds(1.0f);
        VietnameseFontPatcher.EnsureFallbackInstalled();
        LocalizationApplier.ApplyCurrentMode();
    }

    [HarmonyPatch(typeof(LocalizationSettings), nameof(LocalizationSettings.InvokeSelectedLocaleChanged))]
    private static class LocaleChangedPatch
    {
        private static void Postfix() => TriggerApply();
    }
}
