using System.Collections;
using System.Text;
using Bolt;
using RedLoader;
using RedLoader.Utils;
using SonsSdk;
using SonsSdk.Networking;
using UdpKit;
using UnityEngine;

namespace SotfCore;

/// <summary>Whether the host of the current room can handle a mod's custom content.</summary>
public enum HostSupport { Checking, Ready, Missing, Mismatch }

public sealed class RegisteredModInfo
{
    public string Id { get; }
    public string Version { get; }
    /// <summary>False for mods that only change what the local player sees or hears.</summary>
    public bool NeedsHost { get; }
    /// <summary>Client only: runs once per room when the host confirmed the same version.</summary>
    public Action? OnHostReady { get; }
    public HostSupport Support { get; internal set; } = HostSupport.Checking;
    public string HostVersion { get; internal set; } = "";

    internal RegisteredModInfo(string id, string version, bool needsHost, Action? onHostReady)
    {
        Id = id;
        Version = version;
        NeedsHost = needsHost;
        OnHostReady = onHostReady;
    }

    public bool Blocked => NeedsHost && BoltNetwork.isClient && Support != HostSupport.Ready;

    public string SyncStatus =>
        !BoltNetwork.isRunning ? "Chơi đơn"
        : !NeedsHost ? "Chỉ trên máy bạn, không cần chủ phòng (OK)"
        : !BoltNetwork.isClient ? "Chủ phòng (OK)"
        : Support switch
        {
            HostSupport.Ready => "Khớp bản chủ phòng (OK)",
            HostSupport.Missing => "Chủ phòng chưa cài: đang tạm khóa",
            HostSupport.Mismatch => $"Chủ phòng dùng v{HostVersion}: đang tạm khóa",
            _ => "Đang hỏi chủ phòng..."
        };
}

/// <summary>
/// Shared co-op layer. A joining client asks the host which mods and versions it runs (bounded retry). Until the host
/// confirms a mod, that mod's custom blueprints and actions stay locked on the client, because a host without the mod
/// does not know the recipe ids and items handed over to it would be lost.
/// </summary>
public sealed class CoreNet : Packets.NetEvent
{
    private const byte OpHello = 1; // Client -> Host: which mods do you run?
    private const byte OpMods = 2;  // Host -> Client: full (modId, version) list

    private const int FastRetries = 5;
    private const int MaxRetries = 10;
    private const float FastRetrySec = 2f;
    private const float SlowRetrySec = 15f;

    public static CoreNet Instance { get; } = new();

    private static readonly List<RegisteredModInfo> _mods = new();

    private bool _registered;
    private bool _acked;
    private int _session; // ends the retry routine of a room that was left

    public override string Id => "SotfCore_Ver_v2";

    public static IReadOnlyList<RegisteredModInfo> Mods => _mods;
    public static bool IsAuthority => !BoltNetwork.isClient;
    public static bool IsDedicatedServer => LoaderEnvironment.IsDedicatedServer;

    internal static event Action? StatusChanged;

    public static void RegisterMod(string id, string version, bool needsHost, Action? onHostReady)
    {
        if (string.IsNullOrWhiteSpace(id) || Find(id) != null) return;
        _mods.Add(new RegisteredModInfo(id, version ?? "0.0.0", needsHost, onHostReady));
        StatusChanged?.Invoke();
    }

    public static RegisteredModInfo? Find(string id)
    {
        for (int i = 0; i < _mods.Count; i++)
            if (string.Equals(_mods[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _mods[i];
        return null;
    }

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        try
        {
            Packets.Register(this);
            RLog.Msg($"[SotfCore] Registered NetEvent '{Id}'.");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfCore] Failed to register NetEvent '{Id}': {ex}");
        }
    }

    public void ResetSession()
    {
        _session++;
        _acked = false;
        foreach (var m in _mods)
        {
            m.Support = HostSupport.Checking;
            m.HostVersion = "";
        }
        StatusChanged?.Invoke();
    }

    public void OnWorldStarted()
    {
        ResetSession();
        if (BoltNetwork.isRunning && BoltNetwork.isClient) HelloRoutine(_session).RunCoro();
    }

    private IEnumerator HelloRoutine(int session)
    {
        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            if (session != _session || _acked || !BoltNetwork.isClient) yield break;
            SendHello();
            yield return new WaitForSeconds(attempt < FastRetries ? FastRetrySec : SlowRetrySec);
            if (attempt != FastRetries || session != _session || _acked || !BoltNetwork.isClient) continue;

            // No answer: the host does not run SotfCore. Keep asking slowly in case it was only slow.
            foreach (var m in _mods) m.Support = HostSupport.Missing;
            StatusChanged?.Invoke();
            WarnBlocked();
        }
    }

    private void SendHello()
    {
        try
        {
            var ep = NewPacket(1, GlobalTargets.OnlyServer);
            ep.Packet.WriteByte(OpHello);
            Send(ep);
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfCore] Hello failed: {ex.Message}");
        }
    }

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        try
        {
            byte op = packet.ReadByte();
            if (op == OpHello && BoltNetwork.isServer && from != null)
            {
                var list = EncodePairs(_mods.Select(m => (m.Id, m.Version)).ToList());
                var reply = NewPacket(3 + list.Length, from);
                reply.Packet.WriteByte(OpMods);
                WriteBytes(reply.Packet, list);
                Send(reply);
            }
            else if (op == OpMods && BoltNetwork.isClient && !_acked)
            {
                var hostMods = DecodePairs(ReadBytes(packet, 900));
                if (hostMods.Count == 0) return; // damaged answer, the retry asks again
                _acked = true;
                ApplyHostMods(hostMods);
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfCore] CoreNet.Read error: {ex.Message}");
        }
    }

    private static void ApplyHostMods(List<(string id, string ver)> hostMods)
    {
        foreach (var m in _mods)
        {
            var host = hostMods.FirstOrDefault(h => string.Equals(h.id, m.Id, StringComparison.OrdinalIgnoreCase));
            m.HostVersion = host.ver ?? "";
            m.Support = string.IsNullOrEmpty(host.id) ? HostSupport.Missing
                : string.Equals(host.ver, m.Version, StringComparison.OrdinalIgnoreCase) ? HostSupport.Ready
                : HostSupport.Mismatch;
        }
        StatusChanged?.Invoke();

        foreach (var m in _mods)
        {
            RLog.Msg($"[SotfCore] {m.Id} v{m.Version}: {m.Support} (host v{m.HostVersion})");
            if (m.Support != HostSupport.Ready || m.OnHostReady == null) continue;
            try { m.OnHostReady(); }
            catch (Exception ex) { RLog.Error($"[SotfCore] OnHostReady for {m.Id} failed: {ex}"); }
        }
        WarnBlocked();
    }

    private static void WarnBlocked()
    {
        var blocked = _mods.Where(m => m.Blocked && m.Id != "SotfCore").Select(m => m.Id).ToList();
        if (blocked.Count == 0) return;
        string msg = $"Chủ phòng thiếu hoặc khác bản: {string.Join(", ", blocked)}. Tạm khóa các mod này để không mất đồ.";
        RLog.Warning("[SotfCore] " + msg);
        CoreHud.Toast(msg, 9f);
    }

    private static byte[] EncodePairs(List<(string id, string ver)> pairs)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, Encoding.UTF8);
        bw.Write((byte)System.Math.Min(pairs.Count, 32));
        for (int i = 0; i < System.Math.Min(pairs.Count, 32); i++)
        {
            bw.Write(pairs[i].id ?? "");
            bw.Write(pairs[i].ver ?? "");
        }
        return ms.ToArray();
    }

    private static List<(string id, string ver)> DecodePairs(byte[] raw)
    {
        var res = new List<(string, string)>();
        if (raw.Length == 0) return res;
        using var ms = new MemoryStream(raw);
        using var br = new BinaryReader(ms, Encoding.UTF8);
        byte count = br.ReadByte();
        for (int i = 0; i < count && ms.Position < ms.Length; i++)
        {
            string id = br.ReadString();
            string ver = br.ReadString();
            res.Add((id, ver));
        }
        return res;
    }

    private static void WriteBytes(UdpPacket p, byte[] bytes)
    {
        p.WriteUShort((ushort)bytes.Length);
        for (int i = 0; i < bytes.Length; i++) p.WriteByte(bytes[i]);
    }

    private static byte[] ReadBytes(UdpPacket p, int maxLen)
    {
        int len = p.ReadUShort();
        if (len < 0 || len > maxLen) return Array.Empty<byte>();
        var buf = new byte[len];
        for (int i = 0; i < len; i++) buf[i] = p.ReadByte();
        return buf;
    }
}

/// <summary>
/// Simple delegate-based wrapper over Packets.NetEvent for child mods that want a lightweight custom channel.
/// </summary>
public sealed class CorePacketChannel : Packets.NetEvent
{
    private readonly string _id;
    private readonly Action<UdpPacket, BoltConnection> _onRead;
    private bool _registered;

    public override string Id => _id;

    public CorePacketChannel(string id, Action<UdpPacket, BoltConnection> onRead)
    {
        _id = id;
        _onRead = onRead;
    }

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        Packets.Register(this);
    }

    public void SendToServer(int payloadBytes, Action<UdpPacket> write)
    {
        if (!BoltNetwork.isClient) return;
        var ep = NewPacket(payloadBytes, GlobalTargets.OnlyServer);
        write(ep.Packet);
        Send(ep);
    }

    public void BroadcastOthers(int payloadBytes, Action<UdpPacket> write)
    {
        if (!BoltNetwork.isRunning || BoltNetwork.isClient) return;
        var ep = NewPacket(payloadBytes, GlobalTargets.Others);
        write(ep.Packet);
        Send(ep);
    }

    public void SendTo(BoltConnection target, int payloadBytes, Action<UdpPacket> write)
    {
        if (!BoltNetwork.isRunning || target == null) return;
        var ep = NewPacket(payloadBytes, target);
        write(ep.Packet);
        Send(ep);
    }

    public override void Read(UdpPacket packet, BoltConnection from) => _onRead(packet, from);
}
