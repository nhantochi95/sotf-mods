namespace SotfDecor;

// Raw SonsSdk packets can be lost, doubled or late, and these ones carry a player's item. Every request therefore has an
// id: the client repeats it until it is answered, and the host runs each id once and repeats its answer.
// No game types here, so tools/GiftSyncTest can run it without the game.

public enum GiftKind : byte { Put = 1, Take = 2 }

public readonly record struct GiftReply(int RequestId, GiftKind Kind, bool Ok, int ItemId);

/// <summary>Host side: the last answer given to each client.</summary>
public sealed class GiftHostLedger
{
    private readonly Dictionary<uint, GiftReply> _last = new();

    /// <summary>Runs a new request once. A repeat gets the old answer; a late older one gets none.</summary>
    public GiftReply? Handle(uint client, int requestId, GiftKind kind, Func<(bool ok, int itemId)> execute)
    {
        if (_last.TryGetValue(client, out var last))
        {
            if (requestId == last.RequestId) return last;
            if (requestId < last.RequestId) return null;
        }
        var (ok, itemId) = execute();
        var reply = new GiftReply(requestId, kind, ok, itemId);
        _last[client] = reply;
        return reply;
    }

    public void Clear() => _last.Clear();
}

/// <summary>Client side: at most one request at a time.</summary>
public sealed class GiftClientRequest
{
    public const int MaxTries = 12;
    public const float RetrySec = 0.8f;

    private int _tries;
    private float _nextSend;

    public bool Pending { get; private set; }
    public int Id { get; private set; }
    public GiftKind Kind { get; private set; }
    public int ItemId { get; private set; }

    /// <param name="clockSeconds">Real time in seconds, so ids keep growing when the player leaves and joins again.</param>
    public void Begin(GiftKind kind, int itemId, int clockSeconds)
    {
        Id = Math.Max(Id + 1, clockSeconds);
        Kind = kind;
        ItemId = itemId;
        Pending = true;
        _tries = 0;
        _nextSend = 0f;
    }

    /// <summary>True when the request has to be sent now.</summary>
    public bool ShouldSend(float now)
    {
        if (!Pending || now < _nextSend || _tries >= MaxTries) return false;
        _tries++;
        _nextSend = now + RetrySec;
        return true;
    }

    /// <summary>True when the last try had its time and nothing came back.</summary>
    public bool GaveUp(float now) => Pending && _tries >= MaxTries && now >= _nextSend;

    /// <summary>True for the first answer to the open request, false for repeats and strangers.</summary>
    public bool TryComplete(GiftReply reply)
    {
        if (!Pending || reply.RequestId != Id || reply.Kind != Kind) return false;
        Pending = false;
        return true;
    }

    public void Cancel() => Pending = false;
}
