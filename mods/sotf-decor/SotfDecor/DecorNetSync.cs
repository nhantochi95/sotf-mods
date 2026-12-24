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

namespace SotfDecor;

/// <summary>
/// Host-authoritative multiplayer sync for SotfDecor interactive state (lights, 2-point string lights,
/// Gift Box contents, and Vietnamese Greeting Sign text) using SonsSdk.Networking.Packets.
/// </summary>
public sealed class DecorNetSync : Packets.NetEvent
{
    private const byte OpSetLight = 1;
    private const byte OpSetStringEnd = 2;
    private const byte OpGiftState = 3;      // Host->Client: authoritative itemId
    private const byte OpGiftRequest = 4;    // Client->Host: put or take, repeated until answered
    private const byte OpGiftReply = 5;      // Host->that client: result of one request
    private const byte OpSetSignText = 6;
    private const byte OpRequestSync = 7;    // Client->Host: late-join state request
    private const byte OpSyncDone = 9;       // Host->Client: state replay finished, with the number of packets sent

    private const int MaxPayloadBytes = 320;
    private const float MinRequestIntervalSec = 0.12f;
    private const int MaxSyncRetries = 5;
    private const float SyncRetryIntervalSec = 2.0f;

    public static DecorNetSync Instance { get; } = new();

    private readonly Dictionary<uint, float> _lastSenderTime = new();
    private bool _registered;
    private readonly GiftHostLedger _giftLedger = new();
    private readonly GiftClientRequest _gift = new();
    private int _giftRecipeId;
    private Vector3 _giftPos;
    private bool _gotSync;
    private int _syncReceived;
    private int _session; // ends the retry routine of a room that was left

    public override string Id => "SotfDecor_State_v3";

    public void Register()
    {
        if (_registered) return;
        _registered = true;
        try
        {
            Packets.Register(this);
            RLog.Msg($"[SotfDecor] Registered NetEvent '{Id}'.");
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] Failed registering NetEvent: {ex}");
        }
    }

    /// <summary>Why shared actions are locked in this room, or null.</summary>
    public static string? BlockReason => Core.BlockReason("SotfDecor");

    public void ResetSession()
    {
        _session++;
        _gotSync = false;
        _gift.Cancel();
        _giftLedger.Clear();
        _lastSenderTime.Clear();
    }

    /// <summary>Runs on a client once the host confirmed the same version.</summary>
    public void RequestFullSyncFromHost()
    {
        _session++;
        _gotSync = false;
        SyncRoutine(_session).RunCoro();
    }

    private IEnumerator SyncRoutine(int session)
    {
        for (int attempt = 0; attempt < MaxSyncRetries; attempt++)
        {
            if (session != _session || _gotSync || !BoltNetwork.isClient) yield break;
            _syncReceived = 0;
            try
            {
                var ep = NewPacket(1, GlobalTargets.OnlyServer);
                ep.Packet.WriteByte(OpRequestSync);
                Send(ep);
            }
            catch (Exception ex)
            {
                RLog.Warning($"[SotfDecor] Sync request failed: {ex.Message}");
            }
            yield return new WaitForSeconds(SyncRetryIntervalSec * (attempt + 1));
        }
        if (session == _session && !_gotSync)
            RLog.Warning("[SotfDecor] The host's decor state did not arrive completely.");
    }

    public void RequestToggleLight(int recipeId, Vector3 pos, bool newOn)
    {
        if (BoltNetwork.isServerOrNotRunning)
        {
            DecorStateStore.Instance.SetLightOn(recipeId, pos, newOn);
            DecorInteractions.ApplyStateToNearby(recipeId, pos);
            if (NetUtils.IsMultiplayer)
                BroadcastLight(recipeId, pos, newOn, GlobalTargets.Others);
            return;
        }
        if (BlockReason != null) return;
        var ep = NewPacket(48, GlobalTargets.OnlyServer);
        ep.Packet.WriteByte(OpSetLight);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteBool(newOn);
        Send(ep);
    }

    public void RequestSetStringEnd(int recipeId, Vector3 pos, bool hasEnd, Vector3 endWorld)
    {
        if (hasEnd && Vector3.Distance(pos, endWorld) > 26f) return;
        if (BoltNetwork.isServerOrNotRunning)
        {
            DecorStateStore.Instance.SetStringEnd(recipeId, pos, hasEnd, endWorld);
            DecorInteractions.ApplyStateToNearby(recipeId, pos);
            if (NetUtils.IsMultiplayer)
                BroadcastStringEnd(recipeId, pos, hasEnd, endWorld, GlobalTargets.Others);
            return;
        }
        if (BlockReason != null) return;
        var ep = NewPacket(64, GlobalTargets.OnlyServer);
        ep.Packet.WriteByte(OpSetStringEnd);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteBool(hasEnd);
        WriteVec3(ep.Packet, endWorld);
        Send(ep);
    }

    public bool IsGiftPending => _gift.Pending;

    /// <summary>
    /// Host: stores the item and returns whether it fitted. Client: the caller already took the item out of the
    /// inventory; it comes back through GiveGrantedGiftItem when the host refuses or never answers.
    /// </summary>
    public bool RequestGiftPut(int recipeId, Vector3 pos, int itemId)
    {
        if (itemId <= 0) return false;
        if (BoltNetwork.isServerOrNotRunning)
        {
            if (DecorStateStore.Instance.GetGiftItemId(recipeId, pos) > 0) return false;
            SetGift(recipeId, pos, itemId);
            return true;
        }
        return BeginGiftRequest(GiftKind.Put, recipeId, pos, itemId);
    }

    /// <summary>The item, 0 when there is none, or -1 when the host still has to answer.</summary>
    public int RequestGiftTakeLocalOrNet(int recipeId, Vector3 pos)
    {
        if (BoltNetwork.isServerOrNotRunning)
        {
            int stored = DecorStateStore.Instance.GetGiftItemId(recipeId, pos);
            if (stored > 0) SetGift(recipeId, pos, 0);
            return stored;
        }
        return BeginGiftRequest(GiftKind.Take, recipeId, pos, 0) ? -1 : 0;
    }

    private bool BeginGiftRequest(GiftKind kind, int recipeId, Vector3 pos, int itemId)
    {
        if (_gift.Pending || BlockReason != null) return false;
        _giftRecipeId = recipeId;
        _giftPos = pos;
        _gift.Begin(kind, itemId, (int)(DateTime.UtcNow - new DateTime(2025, 1, 1)).TotalSeconds);
        TickGift(Time.unscaledTime);
        return true;
    }

    /// <summary>Per frame on clients: repeats the open gift request until the host answers.</summary>
    public void TickGift(float now)
    {
        if (!_gift.Pending) return;
        if (_gift.ShouldSend(now))
        {
            var ep = NewPacket(32, GlobalTargets.OnlyServer);
            ep.Packet.WriteByte(OpGiftRequest);
            ep.Packet.WriteInt(_gift.Id);
            ep.Packet.WriteByte((byte)_gift.Kind);
            ep.Packet.WriteInt(_giftRecipeId);
            WriteVec3(ep.Packet, _giftPos);
            ep.Packet.WriteInt(_gift.ItemId);
            Send(ep);
            return;
        }
        if (!_gift.GaveUp(now)) return;
        _gift.Cancel();
        RLog.Warning($"[SotfDecor] Host never answered gift request {_gift.Id} ({_gift.Kind}, item {_gift.ItemId}).");
        if (_gift.Kind == GiftKind.Put) DecorInteractions.ReturnGiftItem(_gift.ItemId, "Chủ phòng không trả lời");
        else CoreHud.Toast("Chủ phòng không trả lời, thử mở lại hộp quà.");
    }

    private void SetGift(int recipeId, Vector3 pos, int itemId)
    {
        DecorStateStore.Instance.SetGiftItemId(recipeId, pos, itemId);
        DecorInteractions.ApplyStateToNearby(recipeId, pos);
        if (NetUtils.IsMultiplayer) BroadcastGiftState(recipeId, pos, itemId, GlobalTargets.Others);
    }

    private (bool, int) RunGiftRequest(GiftKind kind, int rid, Vector3 pos, int itemId)
    {
        if (rid != DecorCatalog.GiftBoxId || !DecorInteractions.IsBuiltAt(rid, pos)) return (false, itemId);
        int stored = DecorStateStore.Instance.GetGiftItemId(rid, pos);
        if (kind == GiftKind.Take)
        {
            if (stored <= 0) return (false, 0);
            SetGift(rid, pos, 0);
            return (true, stored);
        }
        if (itemId <= 0 || stored > 0) return (false, itemId);
        SetGift(rid, pos, itemId);
        return (true, itemId);
    }

    public void RequestSetSignText(int recipeId, Vector3 pos, string text)
    {
        string clean = DecorStateStore.SanitizeSignText(text);
        if (BoltNetwork.isServerOrNotRunning)
        {
            DecorStateStore.Instance.SetSignText(recipeId, pos, clean);
            DecorInteractions.ApplyStateToNearby(recipeId, pos);
            if (NetUtils.IsMultiplayer)
                BroadcastSignText(recipeId, pos, clean, GlobalTargets.Others);
            return;
        }
        if (BlockReason != null) return;
        var bytes = Encoding.UTF8.GetBytes(clean);
        if (bytes.Length > 240) bytes = bytes[..240];
        var ep = NewPacket(SysMath.Min(MaxPayloadBytes, 48 + bytes.Length), GlobalTargets.OnlyServer);
        ep.Packet.WriteByte(OpSetSignText);
        ep.Packet.WriteInt(recipeId);
        WriteVec3(ep.Packet, pos);
        WriteBytes(ep.Packet, bytes);
        Send(ep);
    }

    public override void Read(UdpPacket packet, BoltConnection fromConnection)
    {
        try
        {
            byte op = packet.ReadByte();
            bool isHost = BoltNetwork.isServerOrNotRunning;

            if (isHost && fromConnection != null && op != OpRequestSync && op != OpGiftRequest)
            {
                uint cid = fromConnection.ConnectionId;
                float now = Time.unscaledTime;
                if (_lastSenderTime.TryGetValue(cid, out float prev) && now - prev < MinRequestIntervalSec)
                    return;
                _lastSenderTime[cid] = now;
            }

            switch (op)
            {
                case OpSetLight:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    bool on = packet.ReadBool();
                    if (!DecorCatalog.TryGet(rid, out _) || isHost && !DecorInteractions.IsBuiltAt(rid, pos)) return;
                    _syncReceived++;
                    DecorStateStore.Instance.SetLightOn(rid, pos, on);
                    DecorInteractions.ApplyStateToNearby(rid, pos);
                    if (isHost) BroadcastLight(rid, pos, on, GlobalTargets.Others);
                    break;
                }
                case OpSetStringEnd:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    bool hasEnd = packet.ReadBool();
                    var end = ReadVec3(packet);
                    if (rid != DecorCatalog.StringLightsId) return;
                    if (hasEnd && !(Vector3.Distance(pos, end) <= 26f)) return; // also refuses NaN
                    if (isHost && !DecorInteractions.IsBuiltAt(rid, pos)) return;
                    _syncReceived++;
                    DecorStateStore.Instance.SetStringEnd(rid, pos, hasEnd, end);
                    DecorInteractions.ApplyStateToNearby(rid, pos);
                    if (isHost) BroadcastStringEnd(rid, pos, hasEnd, end, GlobalTargets.Others);
                    break;
                }
                case OpGiftState when !isHost:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    int itemId = packet.ReadInt();
                    if (rid != DecorCatalog.GiftBoxId) return;
                    _syncReceived++;
                    DecorStateStore.Instance.SetGiftItemId(rid, pos, SysMath.Max(0, itemId));
                    DecorInteractions.ApplyStateToNearby(rid, pos);
                    break;
                }
                case OpGiftRequest when isHost && fromConnection != null:
                {
                    int requestId = packet.ReadInt();
                    var kind = (GiftKind)packet.ReadByte();
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    int itemId = packet.ReadInt();
                    if (kind is not (GiftKind.Put or GiftKind.Take)) return;
                    var reply = _giftLedger.Handle(fromConnection.ConnectionId, requestId, kind, () => RunGiftRequest(kind, rid, pos, itemId));
                    if (reply is not { } r) return;
                    var ep = NewPacket(16, fromConnection);
                    ep.Packet.WriteByte(OpGiftReply);
                    ep.Packet.WriteInt(r.RequestId);
                    ep.Packet.WriteByte((byte)r.Kind);
                    ep.Packet.WriteBool(r.Ok);
                    ep.Packet.WriteInt(r.ItemId);
                    Send(ep);
                    break;
                }
                case OpGiftReply when !isHost:
                {
                    var reply = new GiftReply(packet.ReadInt(), (GiftKind)packet.ReadByte(), packet.ReadBool(), packet.ReadInt());
                    if (!_gift.TryComplete(reply)) return;
                    if (reply.Kind == GiftKind.Take)
                    {
                        if (reply.Ok) DecorInteractions.GiveGrantedGiftItem(reply.ItemId);
                        else CoreHud.Toast("Hộp quà đã được mở trước rồi.");
                    }
                    else if (reply.Ok) DecorInteractions.TellGiftWrapped(_gift.ItemId);
                    else DecorInteractions.ReturnGiftItem(_gift.ItemId, "Hộp quà đã có đồ bên trong");
                    break;
                }
                case OpSetSignText:
                {
                    int rid = packet.ReadInt();
                    var pos = ReadVec3(packet);
                    string txt = DecorStateStore.SanitizeSignText(ReadUtf8(packet, 240));
                    if (rid != DecorCatalog.GreetingSignId || isHost && !DecorInteractions.IsBuiltAt(rid, pos)) return;
                    _syncReceived++;
                    DecorStateStore.Instance.SetSignText(rid, pos, txt);
                    DecorInteractions.ApplyStateToNearby(rid, pos);
                    if (isHost) BroadcastSignText(rid, pos, txt, GlobalTargets.Others);
                    break;
                }
                case OpSyncDone when !isHost:
                {
                    // Lost packets leave the count short, then the routine asks again
                    if (_syncReceived >= packet.ReadUShort()) _gotSync = true;
                    break;
                }
                case OpRequestSync when isHost && fromConnection != null:
                    SendAllEntriesRoutine(fromConnection).RunCoro();
                    break;
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfDecor] Net packet parse error: {ex.Message}");
        }
    }

    private IEnumerator SendAllEntriesRoutine(BoltConnection conn)
    {
        var snapshot = DecorStateStore.Instance.AllEntries.ToList();
        int sentInFrame = 0, sent = 0;
        foreach (var e in snapshot)
        {
            if (conn == null || !BoltNetwork.isRunning) yield break;
            if (!e.LightOn)
            {
                var p = NewPacket(48, conn);
                p.Packet.WriteByte(OpSetLight);
                p.Packet.WriteInt(e.RecipeId);
                WriteVec3(p.Packet, e.Position);
                p.Packet.WriteBool(false);
                Send(p);
                sentInFrame++; sent++;
            }
            if (e.HasEnd && e.RecipeId == DecorCatalog.StringLightsId)
            {
                var p = NewPacket(64, conn);
                p.Packet.WriteByte(OpSetStringEnd);
                p.Packet.WriteInt(e.RecipeId);
                WriteVec3(p.Packet, e.Position);
                p.Packet.WriteBool(true);
                WriteVec3(p.Packet, e.EndPosition);
                Send(p);
                sentInFrame++; sent++;
            }
            if (e.GiftItemId > 0 && e.RecipeId == DecorCatalog.GiftBoxId)
            {
                SendGiftStateTo(e.RecipeId, e.Position, e.GiftItemId, conn);
                sentInFrame++; sent++;
            }
            if (e.RecipeId == DecorCatalog.GreetingSignId && !string.IsNullOrEmpty(e.SignText))
            {
                var bytes = Encoding.UTF8.GetBytes(e.SignText);
                if (bytes.Length > 240) bytes = bytes[..240];
                var p = NewPacket(SysMath.Min(MaxPayloadBytes, 48 + bytes.Length), conn);
                p.Packet.WriteByte(OpSetSignText);
                p.Packet.WriteInt(e.RecipeId);
                WriteVec3(p.Packet, e.Position);
                WriteBytes(p.Packet, bytes);
                Send(p);
                sentInFrame++; sent++;
            }
            // Pace bursts across frames (SonsSdk raw UDP drops ~30% under single-frame bursts)
            if (sentInFrame >= 4)
            {
                sentInFrame = 0;
                yield return null;
            }
        }
        if (conn != null && BoltNetwork.isRunning)
        {
            var done = NewPacket(4, conn);
            done.Packet.WriteByte(OpSyncDone);
            done.Packet.WriteUShort((ushort)sent);
            Send(done);
        }
    }

    private void BroadcastLight(int rid, Vector3 pos, bool on, GlobalTargets targets)
    {
        var ep = NewPacket(48, targets);
        ep.Packet.WriteByte(OpSetLight);
        ep.Packet.WriteInt(rid);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteBool(on);
        Send(ep);
    }

    private void BroadcastStringEnd(int rid, Vector3 pos, bool hasEnd, Vector3 end, GlobalTargets targets)
    {
        var ep = NewPacket(64, targets);
        ep.Packet.WriteByte(OpSetStringEnd);
        ep.Packet.WriteInt(rid);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteBool(hasEnd);
        WriteVec3(ep.Packet, end);
        Send(ep);
    }

    private void BroadcastGiftState(int rid, Vector3 pos, int itemId, GlobalTargets targets)
    {
        var ep = NewPacket(48, targets);
        ep.Packet.WriteByte(OpGiftState);
        ep.Packet.WriteInt(rid);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteInt(itemId);
        Send(ep);
    }

    private void SendGiftStateTo(int rid, Vector3 pos, int itemId, BoltConnection conn)
    {
        var ep = NewPacket(48, conn);
        ep.Packet.WriteByte(OpGiftState);
        ep.Packet.WriteInt(rid);
        WriteVec3(ep.Packet, pos);
        ep.Packet.WriteInt(itemId);
        Send(ep);
    }

    private void BroadcastSignText(int rid, Vector3 pos, string text, GlobalTargets targets)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > 240) bytes = bytes[..240];
        var ep = NewPacket(SysMath.Min(MaxPayloadBytes, 48 + bytes.Length), targets);
        ep.Packet.WriteByte(OpSetSignText);
        ep.Packet.WriteInt(rid);
        WriteVec3(ep.Packet, pos);
        WriteBytes(ep.Packet, bytes);
        Send(ep);
    }

    private static void WriteVec3(UdpPacket p, Vector3 v)
    {
        p.WriteFloat(v.x);
        p.WriteFloat(v.y);
        p.WriteFloat(v.z);
    }

    private static Vector3 ReadVec3(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat());

    private static void WriteBytes(UdpPacket p, byte[] data)
    {
        int len = SysMath.Min(data.Length, 240);
        p.WriteUShort((ushort)len);
        for (int i = 0; i < len; i++)
            p.WriteByte(data[i]);
    }

    private static string ReadUtf8(UdpPacket p, int maxLen)
    {
        int len = p.ReadUShort();
        if (len <= 0 || len > maxLen) return "";
        var buf = new byte[len];
        for (int i = 0; i < len; i++)
            buf[i] = p.ReadByte();
        return Encoding.UTF8.GetString(buf);
    }
}
