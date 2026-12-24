using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SotfCore;
using TheForest.Utils;
using UnityEngine;

namespace SotfHouseBlueprints;

/// <summary>Entry point: registers blueprints on every world load, integrates F11 & house tab into SotfCore.</summary>
public class SotfHouseBlueprintsMod : SonsMod, IOnUpdateReceiver
{
    public const string Version = "0.4.0";

    internal static CoreHotkeyHandle? DesignerHotkey { get; private set; }

    protected override void OnInitializeMod()
    {
        Core.RegisterMod("SotfHouseBlueprints", Version);
        DesignerHotkey = Core.Hotkey(
            "house.designer",
            "Nhà gỗ: Bật/tắt kéo sàn & tầng",
            KeyCode.F11,
            ToggleDesigner);
        HouseUi.Register();
        CoreBlueprintHelper.RegisterNetworkRange(770199, 770711, Part.RegisterAll);

        // The save is read right after this event, so the recipes must exist by then
        SdkEvents.OnSonsSceneInitialized.Subscribe(scene =>
        {
            Finisher.Clear();
            if (scene != ESonsScene.Game) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { Part.RegisterAll(); RLog.Msg($"[SotfHouseBlueprints] blueprints ready in {watch.ElapsedMilliseconds} ms"); }
            catch (Exception e) { RLog.Error($"[SotfHouseBlueprints] {e}"); }
        });
    }

    protected override void OnSdkInitialized() => HouseUi.Register();

    private static void ToggleDesigner()
    {
        if (!LocalPlayer.IsInWorld) return;
        if (Designer.Active) Designer.Stop();
        else if (Core.AllowOrTell("SotfHouseBlueprints")) Designer.Start();
    }

    public void OnUpdate()
    {
        if (!LocalPlayer.IsInWorld) { if (Designer.Active) Designer.Stop(); Finisher.Clear(); return; }
        Finisher.Update();
        Designer.Update();
    }
}
