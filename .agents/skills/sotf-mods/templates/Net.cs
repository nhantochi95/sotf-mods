using System.Collections;
using Bolt;
using HarmonyLib;
using RedLoader;
using SonsSdk;
using SonsSdk.Networking;
using TheForest.Utils;
using UdpKit;
using UnityEngine;

namespace MyMod;

// Host-authoritative networking with SonsSdk packets: clients ask, the host decides and shares its state.
//
// What a SonsSdk packet is (measured on RedLoader 0.8.6, see references/07-multiplayer.md#packet-size-loss-and-bursts):
// - ONE raw UDP datagram, outside Bolt's reliability. A lost packet is never sent again.
// - At most 2400 bytes in total (Bolt's packetSize 1200 x 2). A bigger one vanishes with no error on either side.
//   Keep each packet under about 1000 bytes; split anything that grows (lists, per-object state) into parts.
// - Hundreds of packets in one frame lose some. Send many parts over several frames.
// So: state goes out in numbered parts, one per frame, tagged with a version; a client that misses a part (or the
// whole reply) asks again, a few times, only right after it expected something. No timers that run forever.
public class Net : Packets.NetEvent
{
    public enum Kind : byte { Hello, State, Request }

    // 200 values x 4 bytes = 800 bytes per part, plus a 10-byte header and the SDK's 7.
    const int PerPart = 200;
    const int Retries = 5;
    const float RetryAfter = 2f;

    public static readonly Net Event = new();
    public override string Id => "MyMod_Net";

    public static ulong Me => LocalPlayer.Transform && LocalPlayer.Transform.GetComponent<BoltEntity>() is { } e && e.isAttached ? e.networkId.PackedValue : 0;

    // ---- host ----

    static int _version;

    // Call after every change to the state: every client gets the new version.
    public void ShareState() => ShareState(null);

    void ShareState(BoltConnection to)
    {
        if (!BoltNetwork.isServer) return;
        if (to == null) _version++;
        SendParts(MyMod.State.Values.ToArray(), _version, to).RunCoro();
    }

    IEnumerator SendParts(float[] values, int version, BoltConnection to)
    {
        var parts = Mathf.Max(1, (values.Length + PerPart - 1) / PerPart);
        for (var part = 0; part < parts; part++)
        {
            var from = part * PerPart;
            var n = Mathf.Min(PerPart, values.Length - from);
            var size = 11 + n * 4;
            var p = to != null ? NewPacket(size, to) : NewPacket(size, GlobalTargets.Others);
            p.Packet.WriteByte((byte)Kind.State);
            p.Packet.WriteInt(version);
            p.Packet.WriteUShort((ushort)part);
            p.Packet.WriteUShort((ushort)parts);
            p.Packet.WriteUShort((ushort)n);
            for (var i = 0; i < n; i++) p.Packet.WriteFloat(values[from + i]);
            Send(p);
            if (part + 1 < parts) yield return null;
        }
    }

    static void Handle(Vector3 at, int value, ulong player)
    {
        MyMod.State.Values.Add(value);
        Event.ShareState();
    }

    // ---- client ----

    static int _have = -1, _building = -1, _asks;
    static float[][] _parts;
    static bool _checking;

    // On joining: ask for the state, and ask again if it doesn't arrive.
    public void AskState()
    {
        if (!BoltNetwork.isClient) return;
        _have = _building = -1;
        _asks = 0;
        Hello();
        if (!_checking) Recheck().RunCoro();
    }

    void Hello()
    {
        _asks++;
        var p = NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte((byte)Kind.Hello);
        Send(p);
    }

    // Runs only while a state is expected (after a hello, or after a part of a new version arrived).
    IEnumerator Recheck()
    {
        _checking = true;
        while (BoltNetwork.isClient && _asks <= Retries)
        {
            yield return new WaitForSeconds(RetryAfter);
            if (_have >= 0 && _building <= _have) break;
            Hello();
        }
        _checking = false;
    }

    // Any action of a client goes to the host. A lost request does nothing, so the player can simply try again;
    // if losing one would lose something (an item taken from the inventory), wait for the host's new state as the
    // answer and send the request again when it doesn't come.
    public void Request(Vector3 at, int value)
    {
        if (!BoltNetwork.isClient)
        {
            Handle(at, value, 0);
            return;
        }
        var p = NewPacket(17, GlobalTargets.OnlyServer);
        p.Packet.WriteByte((byte)Kind.Request);
        p.Packet.WriteFloat(at.x);
        p.Packet.WriteFloat(at.y);
        p.Packet.WriteFloat(at.z);
        p.Packet.WriteInt(value);
        Send(p);
    }

    void ReadPart(UdpPacket packet)
    {
        var version = packet.ReadInt();
        var part = packet.ReadUShort();
        var parts = packet.ReadUShort();
        var n = packet.ReadUShort();
        if (version <= _have || version < _building || part >= parts) return;
        if (version > _building)
        {
            _building = version;
            _parts = new float[parts][];
            _asks = 0;
            if (!_checking) Recheck().RunCoro();
        }
        var values = new float[n];
        for (var i = 0; i < n; i++) values[i] = packet.ReadFloat();
        _parts[part] = values;
        if (_parts.Any(x => x == null)) return;
        var data = new MyMod.Data();
        foreach (var x in _parts) data.Values.AddRange(x);
        _have = version;
        _parts = null;
        MyMod.Apply(data);
    }

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        var kind = (Kind)packet.ReadByte();
        switch (kind)
        {
            case Kind.Hello when BoltNetwork.isServer:
                ShareState(from);
                break;
            case Kind.Request when BoltNetwork.isServer:
            {
                var at = new Vector3(packet.ReadFloat(), packet.ReadFloat(), packet.ReadFloat());
                var value = packet.ReadInt();
                Handle(at, value, PlayerOf(from));
                break;
            }
            case Kind.State when BoltNetwork.isClient:
                ReadPart(packet);
                break;
        }
    }

    // The player entity a connection controls. Il2Cpp wrappers aren't unique, so compare connection ids.
    static ulong PlayerOf(BoltConnection c)
    {
        if (c == null) return 0;
        foreach (var p in PlayerTracker.Instance.AllPlayers)
            if (p && p.GetComponent<BoltEntity>() is { } e && e.isAttached && (e.source?.ConnectionId == c.ConnectionId || e.controller?.ConnectionId == c.ConnectionId))
                return e.networkId.PackedValue;
        return 0;
    }
}

// Bolt reports some SonsSdk packets as lost (they are raw, so Bolt never gets its own record of them) and then throws a
// NullReferenceException in EventChannel.Lost for each, with a stack trace in the log. The lost "packet" Bolt gets
// for them is null; skip those. Bolt's own packets go through unchanged. Several mods patching this is harmless.
[HarmonyPatch(typeof(BoltConnection), "PacketLost")]
static class SdkPacketLostFix
{
    static bool Prefix(Bolt.Packet packet) => packet != null;
}
