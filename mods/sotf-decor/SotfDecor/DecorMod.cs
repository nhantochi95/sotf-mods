using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SotfCore;

namespace SotfDecor;

/// <summary>
/// Entry point for SotfDecor v0.3.0: 14 buildable Blender-crafted Christmas decorations across
/// 7 Vietnamese Blueprint Book pages with interactive lights, 2-point string lights, gift storage,
/// editable Vietnamese greeting signs, sittable Santa sleigh, save persistence, and co-op sync.
/// </summary>
public class DecorMod : SonsMod, IOnUpdateReceiver
{
    public const string Version = "0.3.0";

    public static DecorMod? Instance { get; private set; }

    public DecorMod()
    {
        Instance = this;
        HarmonyPatchAll = true;
    }

    protected override void OnInitializeMod()
    {
        Core.RegisterMod("SotfDecor", Version, onHostReady: DecorNetSync.Instance.RequestFullSyncFromHost);
        DecorUi.Register();
        RLog.Msg($"[SotfDecor] v{Version} initialized.");
    }

    protected override void OnSdkInitialized()
    {
        DecorUi.Register();
        DecorStateStore.Instance.Register();
        DecorNetSync.Instance.Register();

        try
        {
            DecorBlueprints.RegisterAll();
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] RegisterAll failed: {ex}");
        }

        // Subscribe after SDK init so CustomBlueprintManager.OnSceneInit runs first on ESonsScene.Game
        SdkEvents.OnSonsSceneInitialized.Subscribe(scene =>
        {
            if (scene == ESonsScene.Title)
            {
                DecorInteractions.ResetOnTitle();
                DecorStateStore.Instance.ClearRuntime();
                DecorNetSync.Instance.ResetSession();
                DecorSignDisplay.ClearRuntimeCache();
                return;
            }

            if (scene != ESonsScene.Game) return;

            try
            {
                DecorBlueprints.EnsureBookPages();
                DecorInteractions.MarkNeedsVisualSync();
            }
            catch (Exception ex)
            {
                RLog.Error($"[SotfDecor] OnSonsSceneInitialized(Game) failed: {ex}");
            }
        });
    }

    protected override void OnGameStart()
    {
        try
        {
            DecorBlueprints.EnsureBookPages();
            DecorInteractions.MarkNeedsVisualSync();
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] OnGameStart failed: {ex}");
        }
    }

    public void OnUpdate()
    {
        DecorInteractions.OnUpdate();
    }
}
