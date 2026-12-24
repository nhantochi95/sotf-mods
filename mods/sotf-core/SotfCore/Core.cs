using Bolt;
using HarmonyLib;
using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SUI;
using UnityEngine;

namespace SotfCore;

/// <summary>
/// Public facade used by child mods in sotf-mod-suite.
/// Child mods only talk to SotfCore — never directly to each other.
/// </summary>
public static class Core
{
    public const string Version = "0.2.0";

    public static CoreHotkeyHandle? MenuHotkey { get; internal set; }

    private static int _modalCount;
    public static bool HasModalOpen => _modalCount > 0;
    public static bool IsMenuOpen => CoreMenu.IsOpen;
    public static string? ActivePageId => CoreMenu.ActivePageId;

    public static void SetModalOpen(bool open)
    {
        _modalCount = System.Math.Max(0, _modalCount + (open ? 1 : -1));
    }

    public static void RegisterMod(string id, string version, bool needsHost = true, Action? onHostReady = null)
        => CoreNet.RegisterMod(id, version, needsHost, onHostReady);

    /// <summary>
    /// Why the mod's blueprints and shared actions may not be used in this room, or null when they may.
    /// Always null in single player and on the host.
    /// </summary>
    public static string? BlockReason(string modId)
    {
        if (!BoltNetwork.isClient) return null;
        var m = CoreNet.Find(modId);
        if (m == null || !m.Blocked) return null;
        return m.Support switch
        {
            HostSupport.Missing => $"Chủ phòng chưa cài {m.Id} nên món này tạm khóa.",
            HostSupport.Mismatch => $"Chủ phòng dùng {m.Id} v{m.HostVersion}, bạn dùng v{m.Version}. Cần cùng bản mới dùng được.",
            _ => "Đang hỏi chủ phòng về mod, chờ vài giây rồi thử lại."
        };
    }

    /// <summary>True when the action may go on; otherwise tells the player why not.</summary>
    public static bool AllowOrTell(string modId)
    {
        var reason = BlockReason(modId);
        if (reason == null) return true;
        CoreHud.Toast(reason, 5f);
        return false;
    }

    public static void AddPage(
        string id,
        string title,
        Action<SContainerOptions> build,
        Action? onOpen = null,
        Action? onTickOpen = null,
        int order = 100)
        => CoreMenu.AddPage(id, title, build, onOpen, onTickOpen, order);

    public static CoreHotkeyHandle Hotkey(
        string id,
        string label,
        KeyCode defaultKey,
        Action callback,
        bool allowWhenMenuOpen = false,
        Func<bool>? canFire = null)
        => CoreHotkeys.Register(id, label, defaultKey, callback, allowWhenMenuOpen, canFire);

    public static void OpenMenu(string? pageId = null) => CoreMenu.Open(pageId);
    public static void CloseMenu() => CoreMenu.Close();
    public static void ToggleMenu(string? pageId = null) => CoreMenu.Toggle(pageId);
    public static void SetStatus(string text) => CoreMenu.SetStatus(text);
    public static bool IsTyping() => CoreHotkeys.IsTypingInInputField() || CoreHotkeys.IsConsoleOpen();
}

/// <summary>
/// SotfCore mod entry point (priority -100): initializes shared menu, hotkeys, co-op version handshake,
/// and the BoltConnection.PacketLost NRE fix for all Packets.NetEvent users.
/// </summary>
public sealed class SotfCoreMod : SonsMod, IOnUpdateReceiver
{
    public const string Version = Core.Version;

    public static SotfCoreMod? Instance { get; private set; }

    private bool _setupDone;

    public SotfCoreMod()
    {
        Instance = this;
        HarmonyPatchAll = true;
    }

    protected override void OnInitializeMod()
    {
        CoreHotkeys.InitConfig();
        Core.RegisterMod("SotfCore", Version);
        Core.MenuHotkey = Core.Hotkey(
            "core.menu",
            "Mở bảng chung (SotfCore)",
            KeyCode.F6,
            () => CoreMenu.Toggle(),
            allowWhenMenuOpen: true);
        CoreMenu.RegisterBuiltinSettingsPage();
        RLog.Msg($"[SotfCore] v{Version} initialized (menu hotkey={Core.MenuHotkey.KeyLabel}).");
    }

    protected override void OnSdkInitialized() => EnsureSetup();

    protected override void OnGameStart()
    {
        EnsureSetup();
        CoreMenu.EnsureCreated();
        CoreNet.Instance.OnWorldStarted();
    }

    protected override void OnSonsSceneInitialized(ESonsScene sonsScene)
    {
        base.OnSonsSceneInitialized(sonsScene);
        if (sonsScene == ESonsScene.Title)
        {
            CoreMenu.Close();
            CoreHud.Clear();
            CoreNet.Instance.ResetSession();
        }
    }

    private void EnsureSetup()
    {
        if (!_setupDone)
        {
            _setupDone = true;
            CoreNet.Instance.Register();
        }
        CoreMenu.EnsureCreated();
    }

    public void OnUpdate()
    {
        if (CoreNet.IsDedicatedServer) return;
        CoreHotkeys.Update();
        CoreMenu.Tick();
        CoreHud.Tick();
    }
}

/// <summary>
/// RedLoader 0.8.6 SDK fix: Bolt reports some raw SonsSdk NetEvent packets as lost with a null packet
/// and throws a NullReferenceException in Bolt.EventChannel.Lost. Skipping null packets eliminates log spam
/// while leaving Bolt's own packets untouched.
/// </summary>
[HarmonyPatch(typeof(BoltConnection), "PacketLost")]
internal static class SdkPacketLostFix
{
    private static bool Prefix(Bolt.Packet packet) => packet != null;
}
