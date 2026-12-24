using System.Collections;
using System.Text;
using Bolt;
using RedLoader;
using SonsSdk;
using SonsSdk.Networking;
using SotfCore;
using UdpKit;
using UnityEngine;
using SysMath = System.Math;

namespace SotfWoodTv;

public enum TvControlAction : byte
{
    Pause = 1,
    Resume = 2,
    Seek = 3,
    Stop = 4,
    ToggleLoop = 5,
    Enqueue = 6,
    PlayNext = 7,
    VoteSkip = 8
}

/// Host-authoritative in-game co-op sync over SonsSdk.Networking.Packets ("SotfWoodTv_Net_v1").
/// Runs alongside legacy ntfy sync until 2-PC testing confirms parity; requires zero room codes.
/// Supports multiple built TVs (1 active decoder), shared playlist queue, and vote-skip.
/// </summary>
public sealed class TvNetSync : Packets.NetEvent
{
    private const byte OpHello = 1;       // Client -> Host: ask active TV state (bounded retry)
    private const byte OpReqPlay = 2;     // Client -> Host: play URL on target TV
    private const byte OpReqAction = 3;   // Client -> Host: pause/resume/seek/stop/loop/enqueue/next/vote_skip
    private const byte OpTvState = 4;     // Host -> Client(s): authoritative active TV state

    private const int MaxRetries = 5;
    private const float RetryIntervalSec = 2.0f;
    private const float MinRequestIntervalSec = 0.15f;
    private const int MaxUrlBytes = 420;

    public static TvNetSync Instance { get; } = new();

    private readonly Dictionary<uint, float> _lastSenderTime = new();
    private readonly HashSet<uint> _skipVoters = new();
    private bool _registered;
    private bool _gotState;
    private int _session; // ends the retry routine of a room that was left

    public override string Id => "SotfWoodTv_Net_v1";

    public bool IsSyncDisabled => BlockReason != null;
    /// <summary>Why the host cannot sync TVs with this client, or null.</summary>
    public static string BlockReason => Core.BlockReason("SotfWoodTv");
    public bool IsGamePacketActive => Config.SyncEnabled.Value && Config.UseGamePacketSync.Value && BoltNetwork.isRunning && BlockReason == null;
    public int SkipVoteCount { get; private set; }
    public int SkipVotesNeeded { get; private set; } = 1;

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        try
        {
            Packets.Register(this);
            RLog.Msg($"[SotfWoodTv] Registered NetEvent '{Id}'.");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] Failed registering NetEvent '{Id}': {ex}");
        }
    }

    public void ResetSession()
    {
        _session++;
        _gotState = false;
        _lastSenderTime.Clear();
        ClearSkipVotes();
    }

    public void ClearSkipVotes()
    {
        _skipVoters.Clear();
        SkipVoteCount = 0;
        SkipVotesNeeded = ComputeVotesNeeded();
    }

    /// <summary>Runs on a client once the host confirmed the same version, or when the player asks again.</summary>
    public void AskHostState()
    {
        _session++;
        _gotState = false;
        ClearSkipVotes();
        if (IsGamePacketActive && BoltNetwork.isClient) HelloRoutine(_session).RunCoro();
    }

    private IEnumerator HelloRoutine(int session)
    {
        for (int i = 0; i < MaxRetries; i++)
        {
            if (session != _session || _gotState || !IsGamePacketActive || !BoltNetwork.isClient) yield break;
            try
            {
                var ep = NewPacket(1, GlobalTargets.OnlyServer);
                ep.Packet.WriteByte(OpHello);
                Send(ep);
            }
            catch (Exception ex)
            {
                RLog.Warning($"[SotfWoodTv] Asking the host failed: {ex.Message}");
            }
            yield return new WaitForSeconds(RetryIntervalSec);
        }
    }

    // ---------- Client -> Host Requests ----------

    public void RequestPlay(int recipeId, Vector3 tvPos, string url)
    {
        if (!IsGamePacketActive || !BoltNetwork.isClient) return;
        if (!MediaSource.IsUrl(url)) return;
        var bytes = Encoding.UTF8.GetBytes(url);
        if (bytes.Length > MaxUrlBytes) return;

        var ep = NewPacket(24 + bytes.Length, GlobalTargets.OnlyServer);
        ep.Packet.WriteByte(OpReqPlay);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, tvPos);
        WriteBytes(ep.Packet, bytes);
        Send(ep);
    }

    public void RequestAction(int recipeId, Vector3 tvPos, TvControlAction action, long argMs = 0, string textArg = "")
    {
        if (!IsGamePacketActive || !BoltNetwork.isClient) return;
        var bytes = string.IsNullOrEmpty(textArg) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(textArg);
        if (bytes.Length > MaxUrlBytes) return;

        var ep = NewPacket(32 + bytes.Length, GlobalTargets.OnlyServer);
        ep.Packet.WriteByte(OpReqAction);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, tvPos);
        ep.Packet.WriteByte((byte)action);
        ep.Packet.WriteLong(argMs);
        WriteBytes(ep.Packet, bytes);
        Send(ep);
    }

    // ---------- Host -> Client(s) Authoritative Broadcast ----------

    public void BroadcastActiveState(
        int recipeId,
        Vector3 tvPos,
        string url,
        bool isPlaying,
        bool paused,
        bool loop,
        long seekMs,
        int queueCount,
        BoltConnection? onlyTo = null)
    {
        if (!IsGamePacketActive || BoltNetwork.isClient) return;
        var urlBytes = (!string.IsNullOrEmpty(url) && MediaSource.IsUrl(url)) ? Encoding.UTF8.GetBytes(url) : Array.Empty<byte>();
        if (urlBytes.Length > MaxUrlBytes) urlBytes = Array.Empty<byte>();

        SkipVotesNeeded = ComputeVotesNeeded();
        int size = 44 + urlBytes.Length;
        var ep = onlyTo != null ? NewPacket(size, onlyTo) : NewPacket(size, GlobalTargets.Others);
        ep.Packet.WriteByte(OpTvState);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, tvPos);
        ep.Packet.WriteBool(isPlaying);
        ep.Packet.WriteBool(paused);
        ep.Packet.WriteBool(loop);
        ep.Packet.WriteLong(SysMath.Max(0L, seekMs));
        ep.Packet.WriteUShort((ushort)SysMath.Clamp(queueCount, 0, 200));
        ep.Packet.WriteByte((byte)SysMath.Clamp(SkipVoteCount, 0, 32));
        ep.Packet.WriteByte((byte)SysMath.Clamp(SkipVotesNeeded, 1, 32));
        WriteBytes(ep.Packet, urlBytes);
        Send(ep);
    }

    /// <summary>Records a vote-skip on the host; returns true if threshold reached and track should skip.</summary>
    public bool RegisterSkipVoteOnHost(uint voterId)
    {
        _skipVoters.Add(voterId);
        SkipVoteCount = _skipVoters.Count;
        SkipVotesNeeded = ComputeVotesNeeded();
        return SkipVoteCount >= SkipVotesNeeded;
    }

    private static int ComputeVotesNeeded()
    {
        if (!BoltNetwork.isRunning) return 1;
        try
        {
            int count = PlayerTracker.Instance?.AllPlayers?.Count ?? 1;
            if (count <= 1) return 1;
            return (count / 2) + 1;
        }
        catch { return 1; }
    }

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        if (!Config.SyncEnabled.Value || !Config.UseGamePacketSync.Value) return;
        try
        {
            byte op = packet.ReadByte();
            bool isHost = !BoltNetwork.isClient;

            if (isHost && from != null && op != OpHello)
            {
                uint cid = from.ConnectionId;
                float now = Time.unscaledTime;
                if (_lastSenderTime.TryGetValue(cid, out float prev) && now - prev < MinRequestIntervalSec)
                    return;
                _lastSenderTime[cid] = now;
            }

            switch (op)
            {
                case OpHello when isHost && from != null:
                    SotfWoodTvMod.Instance?.OnGamePacketHelloFromClient(from);
                    break;

                case OpReqPlay when isHost:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    string url = ReadUtf8(packet, MaxUrlBytes);
                    if (!MediaSource.TryNormalizeRemote(url, out var safeUrl)) return;
                    SotfWoodTvMod.Instance?.OnGamePacketPlayRequest(rid, pos, safeUrl);
                    break;
                }

                case OpReqAction when isHost:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    var action = (TvControlAction)packet.ReadByte();
                    long argMs = packet.ReadLong();
                    string textArg = ReadUtf8(packet, MaxUrlBytes);
                    uint voterId = from != null ? from.ConnectionId : 0u;
                    SotfWoodTvMod.Instance?.OnGamePacketActionRequest(rid, pos, action, argMs, textArg, voterId);
                    break;
                }

                case OpTvState when BoltNetwork.isClient:
                {
                    _gotState = true;
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    bool isPlaying = packet.ReadBool();
                    bool paused = packet.ReadBool();
                    bool loop = packet.ReadBool();
                    long seekMs = packet.ReadLong();
                    int queueCount = packet.ReadUShort();
                    SkipVoteCount = packet.ReadByte();
                    SkipVotesNeeded = SysMath.Max(1, (int)packet.ReadByte());
                    string url = ReadUtf8(packet, MaxUrlBytes);
                    SotfWoodTvMod.Instance?.OnGamePacketStateFromHost(rid, pos, url, isPlaying, paused, loop, seekMs, queueCount);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] TvNetSync.Read error: {ex.Message}");
        }
    }

    private static void WriteVec3(UdpPacket p, Vector3 v)
    {
        p.WriteFloat(v.x);
        p.WriteFloat(v.y);
        p.WriteFloat(v.z);
    }

    private static Vector3 ReadVec3(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat());

    private static void WriteBytes(UdpPacket p, byte[] bytes)
    {
        p.WriteUShort((ushort)bytes.Length);
        for (int i = 0; i < bytes.Length; i++) p.WriteByte(bytes[i]);
    }

    private static string ReadUtf8(UdpPacket p, int maxLen)
    {
        int len = p.ReadUShort();
        if (len <= 0 || len > maxLen) return "";
        var buf = new byte[len];
        for (int i = 0; i < len; i++) buf[i] = p.ReadByte();
        return Encoding.UTF8.GetString(buf);
    }
}
