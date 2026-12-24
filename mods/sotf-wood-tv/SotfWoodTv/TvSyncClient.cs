using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SotfWoodTv;

public sealed class TvSyncMessage
{
    [JsonPropertyName("sender")] public string Sender { get; set; }
    [JsonPropertyName("seq")] public long Seq { get; set; }
    /// <summary>When set, only this peer should handle the message.</summary>
    [JsonPropertyName("to")] public string To { get; set; }
    [JsonPropertyName("op")] public string Op { get; set; }
    [JsonPropertyName("url")] public string Url { get; set; }
    [JsonPropertyName("pos")] public float[] Pos { get; set; }
    [JsonPropertyName("fwd")] public float[] Fwd { get; set; }
    [JsonPropertyName("size")] public float Size { get; set; }
    [JsonPropertyName("paused")] public bool Paused { get; set; }
    [JsonPropertyName("loop")] public bool Loop { get; set; }
    [JsonPropertyName("seekMs")] public long SeekMs { get; set; }

    /// <summary>Rejects malformed placements before they reach Unity.</summary>
    public bool HasValidPlacement()
        => IsVector(Pos, 100_000f) && IsVector(Fwd, 2f) && Fwd.Sum(v => v * v) > 0.01f &&
           float.IsFinite(Size) && Size > 0f;

    private static bool IsVector(float[] v, float limit)
        => v is { Length: 3 } && v.All(x => float.IsFinite(x) && Math.Abs(x) <= limit);
}

/// <summary>
/// Encrypted pub/sub client for ntfy-compatible relays: one long-lived push stream per relay, no polling.
/// Every message goes through all configured relays and duplicates are dropped, so sync keeps working
/// when one relay is down or has blocked one player's IP. After a dropped connection each stream
/// resumes from its last received message, so nothing sent meanwhile is lost.
/// </summary>
public sealed class TvSyncClient : IDisposable
{
    // Relays send a keepalive every 45s; longer silence means the connection is dead
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(110);
    private const int MaxRelays = 3;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
    };

    private sealed class Session
    {
        public readonly CancellationTokenSource Cts = new();
        public readonly Dictionary<string, long> LastSeq = new();
        public Link[] Links;
        public RoomCipher Cipher;
    }

    private sealed class Link
    {
        public readonly ConcurrentQueue<TvSyncMessage> Outbox = new();
        public readonly SemaphoreSlim OutboxSignal = new(0);
        public string Relay;
        public string LastId;
        public volatile bool Connected;
    }

    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly Action<TvSyncMessage> _onMessage;
    private readonly Action _onConnected;
    private readonly Action<string> _log;

    private volatile Session _session;
    private volatile string _lastError = "";
    private long _seq;

    public string SenderId { get; } = Guid.NewGuid().ToString("N")[..12];
    public bool IsRunning => _session != null;
    public bool Connected => _session?.Links.Any(l => l.Connected) == true;
    public string LastError => _lastError;

    /// <summary>
    /// Callbacks run on background threads. <paramref name="onConnected"/> fires when the first relay
    /// comes up, i.e. whenever messages may have been missed.
    /// </summary>
    public TvSyncClient(Action<TvSyncMessage> onMessage, Action<string> log = null, Action onConnected = null)
    {
        _onMessage = onMessage;
        _log = log ?? (_ => { });
        _onConnected = onConnected ?? (() => { });
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("SotfWoodTv/1.4");
    }

    /// <param name="relayUrls">One or more relay addresses separated by commas.</param>
    public void Start(string relayUrls, string roomCode)
    {
        Stop();

        var code = RoomCipher.NormalizeCode(roomCode);
        if (code == "")
        {
            _lastError = "Mã phòng không hợp lệ";
            return;
        }

        var links = (relayUrls ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) ? uri : null)
            .Where(u => u != null && (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback)))
            .Select(u => u.AbsoluteUri.TrimEnd('/'))
            .Distinct().Take(MaxRelays)
            .Select(u => new Link { Relay = u }).ToArray();
        if (links.Length == 0)
        {
            _lastError = "Địa chỉ relay phải là https";
            return;
        }

        var session = new Session { Links = links };
        _session = session;
        Task.Run(async () =>
        {
            session.Cipher = new RoomCipher(code); // deliberately slow, keep off the main thread
            await Task.WhenAll(links.SelectMany(l => new[] { ReceiveLoopAsync(session, l), SendLoopAsync(session, l) }))
                .ConfigureAwait(false);
        });
    }

    public void Stop()
    {
        var old = _session;
        _session = null;
        _lastError = "";
        if (old != null) Task.Run(() => old.Cts.Cancel());
    }

    public void Publish(TvSyncMessage msg)
    {
        var session = _session;
        if (session == null) return;
        msg.Sender = SenderId;
        msg.Seq = Interlocked.Increment(ref _seq);
        foreach (var link in session.Links)
        {
            link.Outbox.Enqueue(msg);
            link.OutboxSignal.Release();
        }
    }

    public void Dispose()
    {
        Stop();
        _http.Dispose();
    }

    private void SetError(Session session, string error)
    {
        if (session == _session) _lastError = error; // a replaced session must not touch the current status
    }

    private async Task SendLoopAsync(Session s, Link link)
    {
        const int maxAttempts = 4;
        var ct = s.Cts.Token;
        try
        {
            while (true)
            {
                await link.OutboxSignal.WaitAsync(ct).ConfigureAwait(false);
                if (!link.Outbox.TryDequeue(out var msg)) continue;
                var body = s.Cipher.Encrypt(JsonSerializer.Serialize(msg, JsonOptions));

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    string error;
                    bool canRetry = true;
                    try
                    {
                        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        limit.CancelAfter(TimeSpan.FromSeconds(10));
                        using var content = new StringContent(body, Encoding.UTF8, "text/plain");
                        using var resp = await _http.PostAsync($"{link.Relay}/{s.Cipher.Topic}", content, limit.Token)
                            .ConfigureAwait(false);
                        if (resp.IsSuccessStatusCode) break;
                        error = Describe(resp.StatusCode);
                        canRetry = resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500;
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        error = Describe(ex);
                    }

                    SetError(s, error);
                    if (!canRetry || attempt == maxAttempts)
                    {
                        _log($"[Sync] Could not send '{msg.Op}' via {link.Relay}: {error}");
                        break;
                    }
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 3), ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
    }

    private async Task ReceiveLoopAsync(Session s, Link link)
    {
        var ct = s.Cts.Token;
        int backoff = 2;
        try
        {
            while (true)
            {
                string error;
                try
                {
                    using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    watchdog.CancelAfter(TimeSpan.FromSeconds(20));

                    var url = $"{link.Relay}/{s.Cipher.Topic}/json";
                    if (link.LastId != null) url += "?since=" + Uri.EscapeDataString(link.LastId);
                    using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, watchdog.Token)
                        .ConfigureAwait(false);
                    if (resp.IsSuccessStatusCode)
                    {
                        using var stream = await resp.Content.ReadAsStreamAsync(watchdog.Token).ConfigureAwait(false);
                        using var abort = watchdog.Token.Register(() => stream.Dispose());
                        using var reader = new StreamReader(stream, Encoding.UTF8);
                        while (true)
                        {
                            watchdog.CancelAfter(SilenceLimit);
                            var line = await reader.ReadLineAsync().ConfigureAwait(false);
                            if (line == null) break;
                            backoff = 2;
                            HandleLine(s, link, line);
                        }
                        error = "Mất kết nối";
                    }
                    else
                    {
                        error = Describe(resp.StatusCode);
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    error = Describe(ex);
                }

                link.Connected = false;
                ct.ThrowIfCancellationRequested();
                SetError(s, error);
                _log($"[Sync] {link.Relay}: {error}, retrying in {backoff}s");
                await Task.Delay(TimeSpan.FromSeconds(backoff), ct).ConfigureAwait(false);
                backoff = Math.Min(backoff * 2, 120);
            }
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
    }

    private void HandleLine(Session s, Link link, string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            var ev = root.TryGetProperty("event", out var e) ? e.GetString() : null;
            if (ev == "open")
            {
                bool first;
                lock (s)
                {
                    first = !s.Links.Any(l => l.Connected);
                    link.Connected = true;
                }
                _log($"[Sync] Connected to {link.Relay}");
                if (first && s == _session) _onConnected();
                return;
            }
            if (ev != "message") return;

            if (root.TryGetProperty("id", out var id)) link.LastId = id.GetString();
            if (!root.TryGetProperty("message", out var body)) return;
            if (!s.Cipher.TryDecrypt(body.GetString(), out var json)) return; // not from someone with our code

            var msg = JsonSerializer.Deserialize<TvSyncMessage>(json);
            if (msg?.Op == null || string.IsNullOrEmpty(msg.Sender) || msg.Sender == SenderId) return;

            // Every sender counts upwards: copies from another relay and replays are always <= the last one
            lock (s)
            {
                if (s.LastSeq.TryGetValue(msg.Sender, out var last) && msg.Seq <= last) return;
                s.LastSeq[msg.Sender] = msg.Seq;
                if (s != _session || (msg.To != null && msg.To != SenderId)) return;
                _onMessage(msg); // inside the lock so two relays cannot reorder messages
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            _log($"[Sync] Ignored bad message: {ex.Message}");
        }
    }

    private static string Describe(HttpStatusCode code)
        => code == HttpStatusCode.TooManyRequests ? "Relay quá tải (429)" : $"HTTP {(int)code}";

    private static string Describe(Exception ex)
        => ex is HttpRequestException or OperationCanceledException or IOException or ObjectDisposedException
            ? "Không vào được relay" : ex.Message;
}
