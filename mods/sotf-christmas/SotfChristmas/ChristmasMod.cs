using RedLoader;
using RedLoader.Utils;
using SonsSdk;
using SonsSdk.Attributes;
using SotfCore;
using UnityEngine;

namespace SotfChristmas;

/// <summary>
/// Entry point for SotfChristmas v0.3.0: visual-only snow cover, falling snow, and Christmas carol music.
/// Controlled inside the shared SotfCore hub menu (F6 -> Giáng Sinh).
/// </summary>
public class ChristmasMod : SonsMod, IOnUpdateReceiver
{
    public const string Version = "0.3.1";

    public static ChristmasMod Instance { get; private set; }

    private readonly Snowfall _snowfall = new();
    private MusicPlayer _music;
    private string _data;
    private bool _inWorld;
    private float _slowTimer;

    public ChristmasMod()
    {
        Instance = this;
        HarmonyPatchAll = true;
    }

    // ---------- Lifecycle ----------

    protected override void OnInitializeMod()
    {
        Config.Init();
        Core.RegisterMod("SotfChristmas", Version, needsHost: false);
        ChristmasUi.Register(this);
        _data = Path.Combine(LoaderEnvironment.UserDataDirectory, "SotfChristmas");
        _music = new MusicPlayer(_data);
        RLog.Msg($"[SotfChristmas] v{Version} initialized (atmosphere: snow + music).");
    }

    protected override void OnSdkInitialized() => ChristmasUi.Register(this);

    protected override void OnGameStart()
    {
        ChristmasUi.Register(this);
        LeaveWorld();
        _inWorld = true;
        Apply();
        string key = Core.MenuHotkey?.KeyLabel ?? "F6";
        RLog.Msg($"[SotfChristmas] v{Version} active ({key} -> Giáng Sinh).");
    }

    protected override void OnSonsSceneInitialized(ESonsScene sonsScene)
    {
        base.OnSonsSceneInitialized(sonsScene);
        if (sonsScene == ESonsScene.Title) LeaveWorld();
    }

    protected override void OnApplicationQuit()
    {
        _music?.Stop();
        base.OnApplicationQuit();
    }

    private void LeaveWorld()
    {
        if (!_inWorld) return;
        _inWorld = false;
        _music.Stop();
        _snowfall.Destroy();
        SnowLook.Set(false);
        SnowLook.Forget();
    }

    // ---------- Per frame ----------

    public void OnUpdate()
    {
        if (!_inWorld) return;

        bool on = Config.Enabled.Value;
        float dt = Time.unscaledDeltaTime;
        _snowfall.Update(on && Config.Snowfall.Value, dt);
        _music.Update(on && Config.Music.Value, dt);

        _slowTimer -= dt;
        if (_slowTimer > 0f) return;
        _slowTimer = 2f;
        SnowLook.FollowRealSeason();
    }

    // ---------- Switches ----------

    public void Toggle(ConfigEntry<bool> entry)
    {
        entry.Value = !entry.Value;
        Apply();
    }

    public void SetMusicVolume(float volume)
    {
        Config.MusicVolume.Value = volume;
        _music.ApplyVolume();
    }

    private void Apply()
    {
        ChristmasUi.Refresh();
        if (!_inWorld) return;
        Guard("snow", () => SnowLook.Set(Config.Enabled.Value && Config.SnowCover.Value));
    }

    private static void Guard(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { RLog.Error($"[SotfChristmas] {what}: {ex}"); }
    }
}
