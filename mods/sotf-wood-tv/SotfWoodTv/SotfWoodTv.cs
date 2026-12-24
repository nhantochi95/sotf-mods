using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Bolt;
using HarmonyLib;
using RedLoader;
using SonsSdk;
using SonsSdk.Attributes;
using SotfCore;
using TheForest;
using TheForest.Utils;
using UnityEngine;
using SysMath = System.Math;

namespace SotfWoodTv;

/// <summary>
/// Entry point for SotfWoodTv v2.1.1: 4 buildable TV & speaker blueprints (Book pages TV & RẠP),
/// multi-TV support with 1 active ffmpeg decoder, per-TV [E] control, shared playlist & vote-skip,
/// host-authoritative game-packet co-op sync (with ntfy fallback), and legacy quick-spawn support.
/// </summary>
public class SotfWoodTvMod : SonsMod, IOnUpdateReceiver
{
    public const string Version = "2.1.1";

    private const double SyncToleranceMs = 1500.0;
    private const int MaxQueue = 50;
    private const float LoopBroadcastInterval = 300f;

    public static SotfWoodTvMod Instance { get; private set; }

    private readonly TvScreenObject _tv = new();
    private readonly ConcurrentQueue<Action> _mainThreadQueue = new();
    private readonly Queue<string> _playlist = new();
    private readonly MediaEngine _media = new(s => RLog.Msg($"[SotfWoodTv] {s}"));
    private TvSyncClient _sync;
    internal CoreHotkeyHandle PastePlayHotkey;
    internal CoreHotkeyHandle RemoveTvHotkey;

    // Active built TV currently bound to the single video decoder (null = floating legacy TV or idle)
    private TvWorldInstance _activeBuiltTv;

    // Playback state (main thread only)
    private int _session;
    private bool _isPlaying;
    private bool _isLoading;
    private bool _isOwner;
    private string _currentUrl = "";
    private PreparedMedia _loaded;
    private float _playbackStartedAt;
    private bool _needFrameWhilePaused;
    private bool _uploadedFirstFrame;
    private int _remoteQueueCount;
    private bool? _roomLoop; // what the host or the room plays with; never written into this player's own settings
    private (int recipeId, Vector3 pos, string url, bool paused, bool loop, long seekMs, int queue, long ticks)? _waitingState;

    private bool LoopOn => _roomLoop ?? Config.LoopEnabled.Value;

    // Position another player reported, advanced by our own monotonic clock
    private bool _hasAnchor;
    private bool _anchorPaused;
    private double _anchorMs;
    private long _anchorTicks;

    // Rate limiting
    private float _audioPosTimer;
    private float _statusTimer;
    private float _transformTimer = -1f;
    private float _seekTimer = -1f;
    private double? _pendingSeekMs;
    private float _lastLoopBroadcast;
    private bool _syncRequestPending;

    public SotfWoodTvMod()
    {
        Instance = this;
        HarmonyPatchAll = true;
    }

    // ---------- Lifecycle ----------

    protected override void OnInitializeMod()
    {
        Config.Init();
        Core.RegisterMod("SotfWoodTv", Version, onHostReady: TvNetSync.Instance.AskHostState);
        PastePlayHotkey = Core.Hotkey("tv.paste_play", "TV: Dán link & phát", KeyCode.F7, () => Play(GUIUtility.systemCopyBuffer, moveToView: true));
        RemoveTvHotkey = Core.Hotkey("tv.remove", "TV: Xóa TV đặt nhanh", KeyCode.F10, RemoveFromUi);
        SotfWoodTvUi.Register(this);
        _sync = new TvSyncClient(
            onMessage: msg => _mainThreadQueue.Enqueue(() => HandleRemoteSync(msg)),
            log: s => RLog.Msg($"[SotfWoodTv] {s}"),
            onConnected: () => _mainThreadQueue.Enqueue(() => _syncRequestPending = true));
        RLog.Msg($"[SotfWoodTv] v{Version} initialized (sync={Config.SyncEnabled.Value}, gamePackets={Config.UseGamePacketSync.Value}).");
    }

    protected override void OnSdkInitialized()
    {
        SotfWoodTvUi.Register(this);
        TvStateStore.Instance.Register();
        TvNetSync.Instance.Register();

        try
        {
            TvBlueprints.RegisterAll();
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] RegisterAll blueprints failed: {ex}");
        }

        // Subscribe after SDK init so CustomBlueprintManager.OnSceneInit runs first on ESonsScene.Game
        SdkEvents.OnSonsSceneInitialized.Subscribe(scene =>
        {
            if (scene == ESonsScene.Title)
            {
                LeaveWorld();
                TvWorldManager.ResetOnTitle();
                TvStateStore.Instance.ClearRuntime();
                TvNetSync.Instance.ResetSession();
                return;
            }
            if (scene != ESonsScene.Game) return;

            try
            {
                TvBlueprints.EnsureBookPages();
                TvWorldManager.MarkNeedsWorldSync();
            }
            catch (Exception ex)
            {
                RLog.Error($"[SotfWoodTv] OnSonsSceneInitialized(Game) failed: {ex}");
            }
        });
    }

    protected override void OnGameStart()
    {
        SotfWoodTvUi.Register(this);
        TvBlueprints.EnsureBookPages();
        TvWorldManager.SyncFromWorld();
        if (Config.SyncEnabled.Value && !Config.UseGamePacketSync.Value) StartSync();
        RefreshUi();
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        base.OnSceneWasLoaded(buildIndex, sceneName);
        if (sceneName?.Contains("Title", StringComparison.OrdinalIgnoreCase) == true) LeaveWorld();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        base.OnSceneWasUnloaded(buildIndex, sceneName);
        if (sceneName?.Contains("SonsMain", StringComparison.OrdinalIgnoreCase) == true) LeaveWorld();
    }

    protected override void OnApplicationQuit()
    {
        _sync?.Dispose();
        RemoveTv();
        base.OnApplicationQuit();
    }

    private void LeaveWorld()
    {
        _sync?.Stop();
        _playlist.Clear();
        _activeBuiltTv = null;
        _roomLoop = null;
        _waitingState = null;
        RemoveTv();
    }

    // ---------- Built TV Integration ----------

    public bool IsTvCurrentlyPlaying(string tvKey)
        => (_isPlaying || _isLoading) && _activeBuiltTv != null && string.Equals(_activeBuiltTv.Key, tvKey, StringComparison.Ordinal);

    internal bool IsLoadingMedia => _isLoading;

    internal void OnSelectBuiltTvFromWorld(TvWorldInstance tv)
    {
        if (tv == null || !tv.IsAlive) return;
        TvWorldManager.SelectTv(tv);
        RefreshUi();
    }

    internal void OnBuiltTvRemoved(TvWorldInstance tv)
    {
        if (_activeBuiltTv == tv)
        {
            StopMedia();
            _tv.DetachBlueprintScreen();
            _activeBuiltTv = null;
        }
    }

    internal void OnSpeakerTopologyChanged()
    {
        if (_activeBuiltTv != null && _activeBuiltTv.IsAlive)
            ApplyActiveAudioDistances(_activeBuiltTv.Position);
    }

    private void ApplyActiveAudioDistances(Vector3 tvPos)
    {
        var (minD, maxD, _) = TvWorldManager.ComputeAudioDistances(tvPos);
        _tv.SetAudioDistance(minD, maxD);
    }

    private bool BindActiveBuiltTv(TvWorldInstance target)
    {
        if (target == null || !target.IsAlive) return false;
        if (_activeBuiltTv != null && _activeBuiltTv != target)
            StopMedia();
        _activeBuiltTv = target;
        TvWorldManager.SelectTv(target);
        _tv.AttachToBlueprintScreen(
            target.ScreenQuad,
            target.ScreenRenderer,
            target.IdleMaterial,
            target.Structure.transform,
            target.Def.ScreenRect?.Width ?? 2.2f);
        ApplyActiveAudioDistances(target.Position);
        return true;
    }

    private TvWorldInstance ResolveTargetBuiltTv()
    {
        if (TvWorldManager.SelectedTv != null && TvWorldManager.SelectedTv.IsAlive)
            return TvWorldManager.SelectedTv;
        var near = TvWorldManager.FindNearestToPlayer();
        if (near != null) TvWorldManager.SelectTv(near);
        return near;
    }

    // ---------- Per frame ----------

    public void OnUpdate()
    {
        while (_mainThreadQueue.TryDequeue(out var action))
        {
            try { action(); }
            catch (Exception ex) { RLog.Error($"[SotfWoodTv] {ex}"); }
        }

        TvWorldManager.Update();

        float dt = Time.unscaledDeltaTime;
        if (Tick(ref _transformTimer, dt)) BroadcastTransform();
        if (Tick(ref _seekTimer, dt)) ApplyPendingSeek();

        _statusTimer += dt;
        if (_statusTimer >= 1f)
        {
            _statusTimer = 0f;
            SendPendingSyncRequest();
        }

        if (_isPlaying && _tv.Exists) UpdatePlayback(dt);
    }

    internal void RefreshUiFromCore() => RefreshUi();

    private static bool Tick(ref float timer, float dt)
    {
        if (timer < 0f) return false;
        timer -= dt;
        if (timer > 0f) return false;
        timer = -1f;
        return true;
    }

    private void UpdatePlayback(float dt)
    {
        if (_activeBuiltTv != null && !_activeBuiltTv.IsAlive)
        {
            StopMedia();
            _tv.DetachBlueprintScreen();
            _activeBuiltTv = null;
            return;
        }

        var decoder = _media.Decoder;
        if (decoder == null) return;

        if (_tv.IsPaused)
        {
            if (_needFrameWhilePaused && ShowFrame(decoder, force: true)) _needFrameWhilePaused = false;
            return;
        }

        _audioPosTimer += dt;
        if (_audioPosTimer >= 0.2f)
        {
            _audioPosTimer = 0f;
            _tv.UpdateAudioPosition();
        }

        if (!ShowFrame(decoder, force: false) && decoder.Drained && !_tv.IsPlayingAudio)
            OnVideoEnded();
    }

    private bool ShowFrame(FrameDecoder decoder, bool force)
    {
        if (!decoder.TryTakeFrame(_tv.GetPlaybackTimeMs(), out var frame)) return false;
        if (force || !_uploadedFirstFrame || _tv.IsVisible)
        {
            _tv.UploadFrame(frame.Bytes);
            if (!_uploadedFirstFrame)
            {
                _uploadedFirstFrame = true;
                RLog.Msg($"[SotfWoodTv] First video frame uploaded ({_loaded?.Width}x{_loaded?.Height}, blueprint={_tv.IsAttachedToBlueprint}, visible={_tv.IsVisible}).");
            }
        }
        decoder.Recycle(frame);
        return true;
    }

    private void OnVideoEnded()
    {
        bool playedSomething = Time.realtimeSinceStartup - _playbackStartedAt > 1f;
        if (LoopOn && playedSomething)
        {
            BeginPlayback(0.0, paused: false);
            if (_isOwner && Time.realtimeSinceStartup - _lastLoopBroadcast > LoopBroadcastInterval)
            {
                _lastLoopBroadcast = Time.realtimeSinceStartup;
                BroadcastState("started");
            }
            return;
        }

        _isPlaying = false;
        TvNetSync.Instance.ClearSkipVotes();
        if ((!BoltNetwork.isClient || !TvNetSync.Instance.IsGamePacketActive) && _isOwner && _playlist.Count > 0)
            PlayNextInternal();
        else
            Notify($"Đã phát xong: {_loaded?.Title}");
    }

    // ---------- Console (F1) ----------

    [HarmonyPatch(typeof(DebugConsole), nameof(DebugConsole.HandleConsoleInput))]
    private static class DebugConsoleInputPatch
    {
        private static bool Prefix(DebugConsole __instance, string consoleInput)
        {
            var text = (consoleInput ?? "").Trim();
            var split = text.IndexOf(' ');
            var cmd = (split < 0 ? text : text[..split]).ToLowerInvariant();
            if (Instance == null || (cmd != "tv" && !cmd.StartsWith("tv_"))) return true;

            if (!Instance.RunCommand(cmd, split < 0 ? "" : text[(split + 1)..].Trim())) return true;
            try
            {
                __instance.ResetConsoleInput();
                __instance.ShowConsole(false);
            }
            catch { }
            return false;
        }
    }

    private bool RunCommand(string cmd, string args)
    {
        var numbers = args.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v) ? v : (float?)null)
            .ToArray();
        float? first = numbers.Length > 0 ? numbers[0] : null;

        switch (cmd)
        {
            case "tv":
                if (args != "")
                {
                    var (source, width) = SplitWidth(args);
                    Play(source, moveToView: true, width);
                }
                else if (_isPlaying) TogglePauseFromUi();
                else Notify($"Sách B (TV & RẠP) xây TV | E trên TV | {Core.MenuHotkey?.KeyLabel ?? "F6"} bảng chung | {PastePlayHotkey?.KeyLabel ?? "F7"} dán & phát", 5f);
                return true;
            case "tv_size":
                if (first is { } w) SetSizeFromUi(w); else Notify("Cách dùng: tv_size <rộng_m>");
                return true;
            case "tv_vol":
                if (first is { } vol) SetVolumeFromUi(vol / 100f); else Notify("Cách dùng: tv_vol <0-100>");
                return true;
            case "tv_dist":
                if (first is { } dist)
                {
                    Config.MaxAudioDistance.Value = Mathf.Clamp(dist, 5f, 150f);
                    if (_activeBuiltTv != null) ApplyActiveAudioDistances(_activeBuiltTv.Position);
                    else _tv.SetAudioDistance(Config.MinAudioDistance.Value, Config.MaxAudioDistance.Value);
                    Notify($"Nghe được trong {Config.MaxAudioDistance.Value:0} m");
                }
                else Notify("Cách dùng: tv_dist <mét>");
                return true;
            case "tv_nudge":
                if (numbers.Length >= 2 && numbers.All(n => n.HasValue))
                    NudgeFromUi(numbers[0].Value, numbers[1].Value, numbers.Length > 2 ? numbers[2].Value : 0f);
                else Notify("Cách dùng: tv_nudge <phải> <lên> [tới]");
                return true;
            case "tv_rot":
                if (first is { } deg) RotateFromUi(deg); else Notify("Cách dùng: tv_rot <độ>");
                return true;
            case "tv_seek":
                if (first is { } sec) SeekByFromUi(sec); else Notify("Cách dùng: tv_seek <giây>");
                return true;
            case "tv_pause": TogglePauseFromUi(); return true;
            case "tv_next": PlayNextFromUi(); return true;
            case "tv_stop": StopFromUi(); return true;
            case "tv_remove": RemoveFromUi(); return true;
            case "tv_sync":
                if (args != "") JoinRoom(args); else ToggleSyncFromUi();
                return true;
            default:
                return false;
        }
    }

    private static (string source, float? width) SplitWidth(string args)
    {
        var lastSpace = args.LastIndexOf(' ');
        if (lastSpace > 0 && float.TryParse(args[(lastSpace + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && float.IsFinite(w))
            return (args[..lastSpace].Trim(), w);
        return (args, null);
    }

    // ---------- Public Actions (UI / Hotkeys / Console) ----------

    public bool Play(string rawSource, bool moveToView, float? width = null)
    {
        if (!MediaSource.TryNormalize(rawSource, out var source, out var error))
        {
            Notify(error, 4.5f);
            return false;
        }

        var builtTv = ResolveTargetBuiltTv();
        if (builtTv != null)
        {
            if (Config.RequireSolarPower.Value && !TvWorldManager.IsTvPowered(builtTv.Position))
            {
                Notify("TV đang bật chế độ cần điện mặt trời — hãy đặt tấm pin mặt trời / nguồn điện hoạt động trong 16 m!", 5f);
                return false;
            }

            if (TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient && MediaSource.IsUrl(source))
            {
                TvNetSync.Instance.RequestPlay(builtTv.RecipeId, builtTv.Position, source);
                Notify($"Đã gửi yêu cầu phát video tới chủ phòng ({builtTv.Def.DisplayName})...");
                return true;
            }

            BindActiveBuiltTv(builtTv);
            PersistActiveTvState(source);
            TvNetSync.Instance.ClearSkipVotes();
            StartMedia(source, isOwner: true);
            if (!MediaSource.IsUrl(source)) Notify("File trong máy: chỉ mình bạn thấy, bạn cùng phòng không xem được.", 4f);
            else if (TvNetSync.BlockReason is { } reason) Notify($"{reason} Video này chỉ phát trên máy bạn.", 5f);
            else BroadcastState("play");
            return true;
        }

        // Legacy fallback: no built blueprint TV in world yet -> spawn quick floating TV
        if (moveToView || !_tv.Exists)
        {
            if (!TryComputePlacement(out var pos, out var facing))
            {
                Notify("Vào world trước rồi mới bật TV được.");
                return false;
            }
            _tv.EnsureCreated(pos, facing, width ?? (_tv.Exists ? _tv.WidthMeters : Config.DefaultWidth.Value));
        }

        TvNetSync.Instance.ClearSkipVotes();
        StartMedia(source, isOwner: true);
        if (MediaSource.IsUrl(source)) BroadcastState("play");
        else Notify("File trong máy: chỉ mình bạn thấy, bạn cùng phòng không xem được.", 4f);
        return true;
    }

    public void EnqueueFromUi(string raw)
    {
        if (!MediaSource.TryNormalize(raw, out var source, out var error))
        {
            Notify(error, 4f);
            return;
        }

        var builtTv = ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient && MediaSource.IsUrl(source))
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.Enqueue, 0, source);
            Notify("Đã gửi thêm vào danh sách phát chung của phòng.");
            return;
        }

        if (!_isPlaying && !_isLoading)
        {
            Play(source, moveToView: false);
            return;
        }
        _playlist.Enqueue(source);
        PersistActiveTvState(_currentUrl);
        BroadcastState("queue");
        Notify($"Đã thêm vào hàng chờ chung ({_playlist.Count} video)");
        RefreshUi();
    }

    public void PlayNextFromUi()
    {
        var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.PlayNext);
            return;
        }
        PlayNextInternal();
    }

    private void PlayNextInternal()
    {
        if (_playlist.TryDequeue(out var next))
        {
            TvNetSync.Instance.ClearSkipVotes();
            Play(next, moveToView: false);
        }
        else Notify("Hàng chờ đang trống.");
    }

    public void VoteSkipFromUi()
    {
        if (!_isPlaying && !_isLoading) { Notify("TV đang không phát."); return; }

        var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.VoteSkip);
            Notify("Đã gửi phiếu bỏ qua bài hiện tại.");
            return;
        }

        ApplyVoteSkipOnHost(voterId: 0u);
    }

    private void ApplyVoteSkipOnHost(uint voterId)
    {
        bool reached = TvNetSync.Instance.RegisterSkipVoteOnHost(voterId);
        if (reached)
        {
            Notify($"Đủ phiếu qua bài ({TvNetSync.Instance.SkipVoteCount}/{TvNetSync.Instance.SkipVotesNeeded}) — chuyển bài!");
            if (_playlist.Count > 0) PlayNextInternal();
            else StopFromUi();
        }
        else
        {
            Notify($"Bỏ phiếu qua bài: {TvNetSync.Instance.SkipVoteCount}/{TvNetSync.Instance.SkipVotesNeeded}");
            BroadcastState("vote");
            RefreshUi();
        }
    }

    public void CycleSelectedTvFromUi()
    {
        var tv = TvWorldManager.CycleSelectedTv();
        if (tv == null)
        {
            Notify("Chưa có TV blueprint nào trong thế giới. Mở sách (B) → trang TV & RẠP để xây!");
        }
        else
        {
            Notify($"Đã chọn điều khiển: {tv.Def.DisplayName} ({tv.Key})");
        }
        RefreshUi();
    }

    public void TogglePauseFromUi()
    {
        if (_isLoading) { Notify("TV đang tải video..."); return; }
        var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, _tv.IsPaused ? TvControlAction.Resume : TvControlAction.Pause);
            return;
        }

        if (!_isPlaying)
        {
            if (_loaded != null && _tv.Exists) ReplayFromUi();
            else Notify("TV đang không phát.");
            return;
        }
        _tv.SetPaused(!_tv.IsPaused);
        BroadcastState(_tv.IsPaused ? "pause" : "resume");
        Notify(_tv.IsPaused ? "TV đã tạm dừng" : "TV tiếp tục phát", 2f);
    }

    public void ReplayFromUi()
    {
        if (_loaded == null || !_tv.Exists) { Notify("Chưa có video nào."); return; }
        if (_activeBuiltTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            if (_isPlaying) TvNetSync.Instance.RequestAction(_activeBuiltTv.RecipeId, _activeBuiltTv.Position, TvControlAction.Seek, 0);
            else TvNetSync.Instance.RequestPlay(_activeBuiltTv.RecipeId, _activeBuiltTv.Position, _currentUrl);
            return;
        }
        BeginPlayback(0.0, paused: false);
        BroadcastState("started");
    }

    public void SeekByFromUi(float seconds)
        => SeekFromUi((_pendingSeekMs ?? _tv.GetPlaybackTimeMs()) + seconds * 1000.0);

    public void SeekToFractionFromUi(float fraction)
    {
        if (_loaded?.DurationMs > 0) SeekFromUi(_loaded.DurationMs * fraction);
    }

    private void SeekFromUi(double ms)
    {
        if (!_isPlaying) return;
        _pendingSeekMs = ClampPosition(ms);
        _seekTimer = 0.25f;
    }

    private void ApplyPendingSeek()
    {
        if (_isPlaying && _pendingSeekMs is { } ms)
        {
            var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
            if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
            {
                TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.Seek, (long)ms);
            }
            else
            {
                SeekTo(ms);
                BroadcastState("seek");
            }
        }
        _pendingSeekMs = null;
    }

    public void ToggleLoopFromUi()
    {
        var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.ToggleLoop);
            return;
        }
        Config.LoopEnabled.Value = !LoopOn;
        _roomLoop = null;
        BroadcastState("loop");
        RefreshUi();
    }

    public void ToggleSolarPowerFromUi()
    {
        Config.RequireSolarPower.Value = !Config.RequireSolarPower.Value;
        Notify(Config.RequireSolarPower.Value
            ? "Đã BẬT chế độ TV cần điện mặt trời trong 16 m (tùy chọn)."
            : "Đã TẮT yêu cầu điện mặt trời.", 3f);
        RefreshUi();
    }

    public void ToggleSyncModeFromUi()
    {
        Config.UseGamePacketSync.Value = !Config.UseGamePacketSync.Value;
        if (Config.UseGamePacketSync.Value)
        {
            _sync.Stop();
            TvNetSync.Instance.AskHostState();
            Notify("Đồng bộ TV: dùng Gói tin game (không cần mã phòng).", 3f);
        }
        else if (Config.SyncEnabled.Value)
        {
            StartSync();
            Notify("Đồng bộ TV: dùng ntfy dự phòng (cần cùng mã phòng).", 3f);
        }
        RefreshUi();
    }

    public void StopFromUi()
    {
        var builtTv = _activeBuiltTv ?? ResolveTargetBuiltTv();
        if (builtTv != null && TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient)
        {
            TvNetSync.Instance.RequestAction(builtTv.RecipeId, builtTv.Position, TvControlAction.Stop);
            return;
        }
        _playlist.Clear();
        TvNetSync.Instance.ClearSkipVotes();
        StopMedia();
        BroadcastState("stop");
        Notify("TV đã dừng phát", 2f);
    }

    public void RemoveFromUi()
    {
        if (_tv.IsAttachedToBlueprint)
        {
            StopFromUi();
            Notify("TV blueprint được tháo bằng cách phá trực tiếp (trả lại nguyên liệu). Đã dừng phát video.", 4f);
            return;
        }
        if (!_tv.Exists) return;
        _playlist.Clear();
        RemoveTv();
        if (!Config.UseGamePacketSync.Value)
            _sync.Publish(new TvSyncMessage { Op = "remove" });
        Notify("Đã xóa TV đặt nhanh", 2f);
    }

    public void SetSizeFromUi(float meters)
    {
        if (_tv.IsAttachedToBlueprint) { Notify("TV blueprint có cỡ cố định theo bản vẽ (Nhỏ / Treo tường / Màn chiếu lớn)."); return; }
        if (!RequireTv()) return;
        _tv.ApplySize(meters);
        MarkMoved();
    }

    public void SetVolumeFromUi(float volume)
    {
        Config.DefaultVolume.Value = Mathf.Clamp01(volume);
        _tv.SetVolume(Config.DefaultVolume.Value);
    }

    public void NudgeFromUi(float right, float up, float forward)
    {
        if (_tv.IsAttachedToBlueprint) { Notify("TV blueprint nằm cố định tại vị trí đã xây."); return; }
        if (!RequireTv()) return;
        var cam = Camera.main;
        _tv.Nudge(cam != null
            ? cam.transform.right * right + Vector3.up * up + cam.transform.forward * forward
            : new Vector3(right, up, forward));
        MarkMoved();
    }

    public void RotateFromUi(float degrees)
    {
        if (_tv.IsAttachedToBlueprint) { Notify("TV blueprint xoay lúc đặt bản vẽ (phím Q/R)."); return; }
        if (!RequireTv()) return;
        _tv.RotateYaw(degrees);
        MarkMoved();
    }

    public void MoveHereFromUi()
    {
        if (_tv.IsAttachedToBlueprint) { Notify("TV blueprint nằm cố định tại vị trí đã xây."); return; }
        if (!RequireTv() || !TryComputePlacement(out var pos, out var facing)) return;
        _tv.EnsureCreated(pos, facing, _tv.WidthMeters);
        _tv.UpdateAudioPosition();
        MarkMoved();
    }

    private bool RequireTv()
    {
        if (_tv.Exists) return true;
        Notify("Chưa có TV nào.", 2f);
        return false;
    }

    private void MarkMoved()
    {
        if (_transformTimer < 0f) _transformTimer = 0.4f;
    }

    private void PersistActiveTvState(string url)
    {
        if (_activeBuiltTv == null || !_activeBuiltTv.IsAlive || BoltNetwork.isClient) return;
        var e = TvStateStore.Instance.GetOrCreate(_activeBuiltTv.RecipeId, _activeBuiltTv.Position);
        e.Url = MediaSource.IsUrl(url) ? url : "";
        e.Title = _loaded?.Title ?? "";
        e.Loop = Config.LoopEnabled.Value;
        e.Paused = _tv.IsPaused;
        e.PositionMs = _isPlaying ? _tv.GetPlaybackTimeMs() : 0;
        e.Playlist = _playlist.ToList();
    }

    // ---------- Game-Packet Co-op Callbacks (Host & Client) ----------

    internal void OnGamePacketHelloFromClient(BoltConnection from)
    {
        if (_activeBuiltTv == null || !_activeBuiltTv.IsAlive) return;
        TvNetSync.Instance.BroadcastActiveState(
            _activeBuiltTv.RecipeId,
            _activeBuiltTv.Position,
            _currentUrl,
            _isPlaying || _isLoading,
            _tv.IsPaused,
            Config.LoopEnabled.Value,
            _isPlaying ? (long)SysMath.Max(0.0, _tv.GetPlaybackTimeMs()) : 0L,
            _playlist.Count,
            onlyTo: from);
    }

    internal void OnGamePacketPlayRequest(int recipeId, Vector3 tvPos, string safeUrl)
    {
        var tv = TvWorldManager.FindByRecipeAndPos(recipeId, tvPos);
        if (tv == null) return;
        BindActiveBuiltTv(tv);
        TvNetSync.Instance.ClearSkipVotes();
        PersistActiveTvState(safeUrl);
        StartMedia(safeUrl, isOwner: true);
        BroadcastState("play");
        Notify($"Bạn cùng phòng vừa mở video trên {tv.Def.DisplayName}...");
    }

    internal void OnGamePacketActionRequest(int recipeId, Vector3 tvPos, TvControlAction action, long argMs, string textArg, uint voterId)
    {
        var tv = TvWorldManager.FindByRecipeAndPos(recipeId, tvPos);
        if (tv == null) return;
        if (_activeBuiltTv == null) BindActiveBuiltTv(tv);

        switch (action)
        {
            case TvControlAction.Pause when _isPlaying:
                _tv.SetPaused(true);
                BroadcastState("pause");
                break;
            case TvControlAction.Resume when _isPlaying:
                _tv.SetPaused(false);
                BroadcastState("resume");
                break;
            case TvControlAction.Seek when _isPlaying && _loaded != null:
                SeekTo(argMs);
                BroadcastState("seek");
                break;
            case TvControlAction.Stop:
                _playlist.Clear();
                TvNetSync.Instance.ClearSkipVotes();
                StopMedia();
                BroadcastState("stop");
                break;
            case TvControlAction.ToggleLoop:
                Config.LoopEnabled.Value = !LoopOn;
                _roomLoop = null;
                BroadcastState("loop");
                break;
            case TvControlAction.Enqueue:
                if (MediaSource.TryNormalizeRemote(textArg, out var qUrl))
                {
                    if (!_isPlaying && !_isLoading) OnGamePacketPlayRequest(recipeId, tvPos, qUrl);
                    else if (_playlist.Count < MaxQueue) { _playlist.Enqueue(qUrl); PersistActiveTvState(_currentUrl); BroadcastState("queue"); }
                }
                break;
            case TvControlAction.PlayNext:
                PlayNextInternal();
                break;
            case TvControlAction.VoteSkip:
                ApplyVoteSkipOnHost(voterId);
                break;
        }
        RefreshUi();
    }

    internal void OnGamePacketStateFromHost(int recipeId, Vector3 tvPos, string url, bool isPlaying, bool paused, bool loop, long seekMs, int queueCount)
    {
        _remoteQueueCount = queueCount;
        ApplyLoop(loop);
        _waitingState = null;

        var tv = TvWorldManager.FindByRecipeAndPos(recipeId, tvPos);
        if (tv == null && isPlaying)
        {
            // Still loading, or too far away for Bolt to send it: play once the TV appears
            if (_isPlaying || _isLoading) StopMedia();
            _waitingState = (recipeId, tvPos, url, paused, loop, seekMs, queueCount, Stopwatch.GetTimestamp());
            return;
        }
        if (tv != null && _activeBuiltTv != tv)
            BindActiveBuiltTv(tv);

        if (!isPlaying || string.IsNullOrEmpty(url))
        {
            if (_isPlaying || _isLoading) StopMedia();
            RefreshUi();
            return;
        }

        if (!MediaSource.TryNormalizeRemote(url, out var safeUrl)) return;
        bool same = safeUrl == _currentUrl && _activeBuiltTv == tv;
        if (!same || (!_isLoading && _loaded == null))
            StartMedia(safeUrl, isOwner: false);
        AlignTo(seekMs, paused);
        RefreshUi();
    }

    internal void OnBuiltTvAppeared(TvWorldInstance tv)
    {
        if (_waitingState is not { } w || tv.RecipeId != w.recipeId || (tv.Position - w.pos).sqrMagnitude > 1f) return;
        long ms = w.paused ? w.seekMs : w.seekMs + (Stopwatch.GetTimestamp() - w.ticks) * 1000 / Stopwatch.Frequency;
        OnGamePacketStateFromHost(w.recipeId, w.pos, w.url, true, w.paused, w.loop, ms, w.queue);
    }

    // ---------- Legacy ntfy Room Sync (Parallel Fallback) ----------

    private void StartSync() => _sync.Start(Config.SyncRelayUrl.Value, Config.SyncRoom.Value);

    public void ToggleSyncFromUi()
    {
        Config.SyncEnabled.Value = !Config.SyncEnabled.Value;
        if (!Config.SyncEnabled.Value) _sync.Stop();
        else if (!Config.UseGamePacketSync.Value) StartSync();
        else TvNetSync.Instance.AskHostState();
        Notify(Config.SyncEnabled.Value ? "Đã BẬT xem chung" : "Đã TẮT xem chung", 2.5f);
        RefreshUi();
    }

    public void RequestSyncFromUi()
    {
        if (Config.UseGamePacketSync.Value && BoltNetwork.isRunning)
        {
            TvNetSync.Instance.AskHostState();
            Notify("Đang hỏi trạng thái TV từ chủ phòng qua gói tin game...");
            return;
        }
        if (!_sync.Connected) { Notify("Chưa kết nối phòng ntfy."); return; }
        _syncRequestPending = true;
        Notify("Đang hỏi TV đang phát từ phòng...");
    }

    public void NewRoomFromUi()
    {
        var code = RoomCipher.NewRoomCode();
        GUIUtility.systemCopyBuffer = code;
        JoinRoom(code);
        Notify("Đã tạo mã phòng ntfy mới và chép mã.", 5f);
    }

    public void CopyRoomFromUi()
    {
        GUIUtility.systemCopyBuffer = Config.SyncRoom.Value;
        Notify("Đã chép mã phòng ntfy.", 4f);
    }

    public void PasteRoomFromUi() => JoinRoom(GUIUtility.systemCopyBuffer);

    private void JoinRoom(string raw)
    {
        var code = RoomCipher.NormalizeCode(raw);
        if (code == "")
        {
            Notify($"Mã phòng phải dài {RoomCipher.MinCodeLength}-{RoomCipher.MaxCodeLength} ký tự, chỉ gồm a-z, 0-9, - và _.", 4f);
            return;
        }
        Config.SetRoomCode(code);
        Config.SyncEnabled.Value = true;
        if (!Config.UseGamePacketSync.Value) StartSync();
        Notify("Đã lưu mã phòng ntfy.", 3f);
        RefreshUi();
    }

    private void SendPendingSyncRequest()
    {
        if (!_syncRequestPending || !LocalPlayer.IsInWorld || !_sync.Connected) return;
        _syncRequestPending = false;
        _sync.Publish(new TvSyncMessage { Op = "sync_req" });
    }

    private void BroadcastTransform()
    {
        if (Config.UseGamePacketSync.Value || !_tv.TryGetPlacement(out var pos, out var fwd)) return;
        _sync.Publish(new TvSyncMessage { Op = "transform", Pos = ToArray(pos), Fwd = ToArray(fwd), Size = _tv.WidthMeters });
    }

    private void BroadcastState(string op, string to = null)
    {
        // Primary: in-game host-authoritative packet sync for built blueprint TVs
        if (TvNetSync.Instance.IsGamePacketActive && !BoltNetwork.isClient && _activeBuiltTv != null && _activeBuiltTv.IsAlive)
        {
            TvNetSync.Instance.BroadcastActiveState(
                _activeBuiltTv.RecipeId,
                _activeBuiltTv.Position,
                op == "stop" ? "" : _currentUrl,
                op != "stop" && (_isPlaying || _isLoading),
                _tv.IsPaused,
                Config.LoopEnabled.Value,
                _isPlaying ? (long)SysMath.Max(0.0, _tv.GetPlaybackTimeMs()) : 0L,
                _playlist.Count);
            return;
        }

        // Legacy parallel fallback: ntfy encrypted relay
        if (Config.UseGamePacketSync.Value) return;
        if (!MediaSource.IsUrl(_currentUrl) || !_tv.TryGetPlacement(out var pos, out var fwd)) return;
        _sync.Publish(new TvSyncMessage
        {
            Op = op,
            To = to,
            Url = _currentUrl,
            Pos = ToArray(pos),
            Fwd = ToArray(fwd),
            Size = _tv.WidthMeters,
            Paused = _tv.IsPaused,
            Loop = Config.LoopEnabled.Value,
            SeekMs = _isPlaying ? (long)SysMath.Max(0.0, _tv.GetPlaybackTimeMs()) : 0
        });
    }

    private static float[] ToArray(Vector3 v) => new[] { v.x, v.y, v.z };

    private void HandleRemoteSync(TvSyncMessage msg)
    {
        if (!Config.SyncEnabled.Value || Config.UseGamePacketSync.Value || !LocalPlayer.IsInWorld) return;

        switch (msg.Op)
        {
            case "sync_req":
                if (_isPlaying) BroadcastState("started", msg.Sender);
                else if (_isLoading) BroadcastState("play", msg.Sender);
                return;
            case "remove":
                if (!_tv.Exists || _tv.IsAttachedToBlueprint) return;
                RemoveTv();
                Notify("Bạn cùng phòng đã xóa TV", 2f);
                return;
            case "transform":
                if (_tv.Exists && !_tv.IsAttachedToBlueprint) ApplyPlacement(msg);
                return;
        }

        if (!MediaSource.TryNormalizeRemote(msg.Url, out var url)) return;
        bool same = url == _currentUrl;
        msg.SeekMs = SysMath.Max(0, msg.SeekMs);

        switch (msg.Op)
        {
            case "play":
                if (!_tv.IsAttachedToBlueprint && !ApplyPlacement(msg)) return;
                ApplyLoop(msg.Loop);
                if (same && _isLoading) return;
                _playlist.Clear();
                StartMedia(url, isOwner: false);
                Notify("Bạn cùng phòng vừa bật TV, đang tải...");
                break;

            case "started":
                if (!_tv.IsAttachedToBlueprint && !ApplyPlacement(msg)) return;
                ApplyLoop(msg.Loop);
                if (!same || (!_isLoading && _loaded == null))
                {
                    _playlist.Clear();
                    StartMedia(url, isOwner: false);
                }
                AlignTo(msg.SeekMs, msg.Paused);
                break;

            case "seek" when same:
                AlignTo(msg.SeekMs, msg.Paused, toleranceMs: 250);
                break;

            case "pause" when same:
                AlignTo(msg.SeekMs, paused: true, toleranceMs: 250);
                Notify("TV đã tạm dừng (bạn cùng phòng)", 2f);
                break;

            case "resume" when same:
                AlignTo(msg.SeekMs, paused: false);
                Notify("TV tiếp tục phát (bạn cùng phòng)", 2f);
                break;

            case "loop" when same:
                ApplyLoop(msg.Loop);
                break;

            case "stop" when same:
                StopMedia();
                Notify("TV đã dừng (bạn cùng phòng)", 2f);
                break;
        }
    }

    private bool ApplyPlacement(TvSyncMessage msg)
    {
        if (!msg.HasValidPlacement()) return false;
        _tv.EnsureCreated(
            new Vector3(msg.Pos[0], msg.Pos[1], msg.Pos[2]),
            new Vector3(msg.Fwd[0], msg.Fwd[1], msg.Fwd[2]), msg.Size);
        _tv.UpdateAudioPosition();
        return true;
    }

    private void ApplyLoop(bool loop) => _roomLoop = loop;

    private void AlignTo(double ms, bool paused, double toleranceMs = SyncToleranceMs)
    {
        if (_isLoading)
        {
            _hasAnchor = true;
            _anchorMs = ms;
            _anchorPaused = paused;
            _anchorTicks = Stopwatch.GetTimestamp();
            return;
        }
        if (_loaded == null) return;
        if (!_isPlaying)
        {
            BeginPlayback(ms, paused);
            return;
        }
        if (paused) _tv.SetPaused(true);
        if (SysMath.Abs(ms - _tv.GetPlaybackTimeMs()) > toleranceMs) SeekTo(ms);
        if (!paused) _tv.SetPaused(false);
    }

    // ---------- Playback ----------

    private void StartMedia(string source, bool isOwner)
    {
        StopMedia();
        int session = _session;
        _currentUrl = source;
        _isOwner = isOwner;
        _isLoading = true;

        var options = new MediaOptions
        {
            Width = Config.VideoWidth.Value,
            Height = Config.VideoHeight.Value,
            Fps = Config.VideoFps.Value,
            MaxDownloadHeight = Config.MaxDownloadHeight.Value,
            YtDlp = Config.YtDlpPath.Value,
            Ffmpeg = Config.FfmpegPath.Value,
            MaxCacheBytes = SysMath.Max(1L, Config.MaxCacheGb.Value) << 30
        };
        var ct = _media.BeginNewSession();
        Notify("Đang tải video cho TV...");

        Task.Run(async () =>
        {
            try
            {
                var media = await _media.PrepareAsync(source, options, ct);
                _mainThreadQueue.Enqueue(() => { if (session == _session) OnMediaReady(media); });
            }
            catch (Exception ex)
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    if (session != _session) return;
                    _isLoading = false;
                    RLog.Error($"[SotfWoodTv] Failed to play '{source}': {ex}");
                    Notify($"Lỗi TV: {Truncate(ex.Message, 110)}", 6f);
                });
            }
        });
    }

    private void OnMediaReady(PreparedMedia media)
    {
        _isLoading = false;
        if (!_tv.Exists) return;
        _loaded = media;

        double start = 0.0;
        bool paused = false;
        if (_hasAnchor)
        {
            paused = _anchorPaused;
            start = _anchorMs;
            if (!paused) start += (Stopwatch.GetTimestamp() - _anchorTicks) * 1000.0 / Stopwatch.Frequency;
            _hasAnchor = false;

            if (media.DurationMs > 0 && start >= media.DurationMs)
            {
                if (!LoopOn)
                {
                    Notify("Video này vừa phát xong ở máy bạn cùng phòng.");
                    return;
                }
                start %= media.DurationMs;
            }
        }

        BeginPlayback(start, paused);
        PersistActiveTvState(_currentUrl);
        if (_isOwner) BroadcastState("started");
        Notify($"Đang phát: {media.Title}", 4f);
    }

    private void BeginPlayback(double startMs, bool paused)
    {
        startMs = ClampPosition(startMs);
        _media.StartFrameDecoder(_loaded, Config.FfmpegPath.Value, startMs);

        float minD = Config.MinAudioDistance.Value;
        float maxD = Config.MaxAudioDistance.Value;
        if (_activeBuiltTv != null && _activeBuiltTv.IsAlive)
            (minD, maxD, _) = TvWorldManager.ComputeAudioDistances(_activeBuiltTv.Position);

        _tv.StartAudio3D(_loaded.AudioPath, Config.DefaultVolume.Value, minD, maxD, startMs, paused);
        _tv.PrepareTexture(_loaded.Width, _loaded.Height);
        _isPlaying = true;
        _uploadedFirstFrame = false;
        _needFrameWhilePaused = paused;
        _playbackStartedAt = Time.realtimeSinceStartup;
    }

    private void SeekTo(double ms)
    {
        if (_loaded.AudioPath != null && !_tv.IsPlayingAudio)
        {
            BeginPlayback(ms, _tv.IsPaused);
            return;
        }
        ms = ClampPosition(ms);
        _media.StartFrameDecoder(_loaded, Config.FfmpegPath.Value, ms);
        _tv.SeekAudioMs(ms);
        _needFrameWhilePaused = true;
    }

    private double ClampPosition(double ms)
        => SysMath.Max(0.0, _loaded.DurationMs > 0 ? SysMath.Min(ms, _loaded.DurationMs - 500.0) : ms);

    private void StopMedia()
    {
        _session++;
        _isPlaying = false;
        _isLoading = false;
        _hasAnchor = false;
        _seekTimer = -1f;
        _pendingSeekMs = null;
        _loaded = null;
        _media.Stop();
        _tv.StopAudio(darkenScreen: true);
    }

    private void RemoveTv()
    {
        StopMedia();
        _currentUrl = "";
        _transformTimer = -1f;
        _tv.DestroyAll();
    }

    private static bool TryComputePlacement(out Vector3 position, out Vector3 faceForward)
    {
        position = Vector3.zero;
        faceForward = Vector3.forward;
        if (!LocalPlayer.IsInWorld) return false;

        var cam = Camera.main;
        var eye = cam != null ? cam.transform : LocalPlayer.Transform;
        if (eye == null) return false;
        var origin = cam != null ? eye.position : eye.position + Vector3.up * 1.6f;
        var dir = eye.forward;

        var toViewer = new Vector3(-dir.x, 0f, -dir.z);
        faceForward = toViewer.sqrMagnitude > 0.001f ? toViewer.normalized : Vector3.forward;

        if (!Physics.Raycast(origin, dir, out var hit, 12f))
        {
            position = origin + dir * 2.8f;
            return true;
        }

        var normal = hit.normal;
        if (Mathf.Abs(normal.y) < 0.65f)
            faceForward = new Vector3(normal.x, 0f, normal.z).normalized;
        position = hit.point + faceForward * 0.08f;
        return true;
    }

    // ---------- UI ----------

    private void RefreshUi()
    {
        var sel = TvWorldManager.SelectedTv;
        string targetLabel = sel != null && sel.IsAlive
            ? $"TV đang chọn: {sel.Def.DisplayName}"
            : _tv.Exists ? "TV đặt nhanh (chưa xây TV blueprint)" : "Chưa có TV (mở sách B → TV & RẠP)";
        int spkCount = sel != null && sel.IsAlive ? TvWorldManager.CountNearbySpeakers(sel.Position) : 0;

        string sync;
        if (!Config.SyncEnabled.Value) sync = "Xem chung: TẮT (chỉ mình bạn thấy)";
        else if (Config.UseGamePacketSync.Value)
        {
            sync = TvNetSync.Instance.IsSyncDisabled
                ? $"Gói tin game: <color=#facc15>{TvNetSync.BlockReason}</color>"
                : BoltNetwork.isRunning
                    ? "Gói tin game: <color=#66ff88>Đang hoạt động (không cần mã phòng)</color>"
                    : "Gói tin game: Sẵn sàng (tự bật khi vào phòng co-op)";
        }
        else if (_sync.Connected) sync = "ntfy dự phòng: <color=#66ff88>Đã kết nối</color> (mã hóa đầu cuối)";
        else if (_sync.LastError != "") sync = $"ntfy dự phòng: <color=#ffaa55>{Truncate(_sync.LastError, 38)}, đang thử lại...</color>";
        else sync = _sync.IsRunning ? "ntfy dự phòng: Đang kết nối..." : "ntfy dự phòng: tự kết nối khi vào world";

        int qCount = (TvNetSync.Instance.IsGamePacketActive && BoltNetwork.isClient) ? _remoteQueueCount : _playlist.Count;

        SotfWoodTvUi.Refresh(new TvUiState
        {
            ActiveTvLabel = targetLabel,
            BuiltTvCount = TvWorldManager.BuiltTvCount,
            NearbySpeakerCount = spkCount,
            IsBlueprintMode = sel != null && sel.IsAlive,
            Title = _isLoading ? "Đang tải video..." : _loaded?.Title ?? "Chưa phát video nào",
            PositionMs = _isPlaying ? _pendingSeekMs ?? _tv.GetPlaybackTimeMs() : 0,
            DurationMs = _loaded?.DurationMs ?? 0,
            Playing = _isPlaying && !_tv.IsPaused,
            Loop = LoopOn,
            QueueCount = qCount,
            SkipVotes = TvNetSync.Instance.SkipVoteCount,
            SkipVotesNeeded = TvNetSync.Instance.SkipVotesNeeded,
            Width = _tv.Exists ? _tv.WidthMeters : Config.DefaultWidth.Value,
            Volume = Config.DefaultVolume.Value,
            SyncOn = Config.SyncEnabled.Value,
            UseGamePackets = Config.UseGamePacketSync.Value,
            RequireSolar = Config.RequireSolarPower.Value,
            SyncText = sync
        });
    }

    private static void Notify(string message, float duration = 3f)
    {
        RLog.Msg($"[SotfWoodTv] {message}");
        SotfWoodTvUi.SetStatus(message);
        try { SonsTools.ShowMessage(message, duration); }
        catch { }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "...";
}
