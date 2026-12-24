// Link guard, encryption and relay behaviour against two local fake relays. No internet needed.
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using SotfWoodTv;

Console.OutputEncoding = Encoding.UTF8;
void Assert(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); Console.WriteLine("ok   " + what); }
async Task<bool> Until(Func<bool> done, int ms = 6000)
{
    for (var sw = Stopwatch.StartNew(); sw.ElapsedMilliseconds < ms; await Task.Delay(20)) if (done()) return true;
    return done();
}

// ---- Links ----
const string id = "Ub9q-lvoZHs", watch = "https://www.youtube.com/watch?v=" + id;
foreach (var link in new[] { watch + "&list=RD123&start_radio=1", $"https://youtu.be/{id}?si=x", $"https://m.youtube.com/shorts/{id}", $"  \"{watch}\"  \r\nrest" })
    Assert(MediaSource.TryNormalize(link, out var n, out _) && n == watch, "normalizes " + link.Trim().Split('\r')[0]);
foreach (var bad in new[]
{
    "https://discord.com/channels/1/2", "hello world", "", "https://www.youtube.com/", "file:///C:/x.mp4",
    "https://www.youtube.com/watch?v=abc%22%20--exec%20calc", "https://youtu.be/abc\" --exec \"calc",
    "https://user:pw@youtu.be/" + id
})
    Assert(!MediaSource.TryNormalize(bad, out _, out _), "rejects '" + bad + "'");

var local = Path.GetTempFileName() + ".mp4";
File.WriteAllText(local, "x");
Assert(MediaSource.TryNormalize(local, out _, out _), "own file is allowed locally");
foreach (var bad in new[] { local, @"\\evil\share\a.mp4", "http://example.com/a.mp4", "https://127.0.0.1/a.mp4", "https://192.168.1.1/a.mp4", "https://[::1]/a.mp4", "https://nas.local/a.mp4", "https://router/a.mp4", "https://example.com:8443/a.mp4" })
    Assert(!MediaSource.TryNormalizeRemote(bad, out _), "remote may not send " + bad);
Assert(MediaSource.TryNormalizeRemote(watch, out _) && MediaSource.TryNormalizeRemote("https://example.com/a.mp4", out _), "remote may send public links");
File.Delete(local);

// ---- Encryption ----
var room = RoomCipher.NewRoomCode();
var cipher = new RoomCipher(room);
var secret = cipher.Encrypt("xin chào");
Assert(cipher.TryDecrypt(secret, out var plain) && plain == "xin chào", "decrypts with the same code");
Assert(!new RoomCipher(RoomCipher.NewRoomCode()).TryDecrypt(secret, out _), "another code cannot decrypt");
var raw = Convert.FromBase64String(secret[5..]); raw[^1] ^= 1;
Assert(!cipher.TryDecrypt(secret[..5] + Convert.ToBase64String(raw), out _), "modified message is rejected");
Assert(!cipher.Topic.Contains(room) && RoomCipher.NormalizeCode(room) == room && RoomCipher.NormalizeCode("short") == "", "topic hides the code; code format");
Assert(!new TvSyncMessage { Pos = new[] { 0f, 1e9f, 0f }, Fwd = new[] { 0f, 0f, 1f }, Size = 1 }.HasValidPlacement(), "absurd position is rejected");

// ---- Relays ----
using var r1 = new FakeRelay(18765);
using var r2 = new FakeRelay(18766);
var both = $"{r1.Url},{r2.Url}";
List<TvSyncMessage> gotA = new(), gotB = new();
int opensB = 0;
using var a = new TvSyncClient(m => { lock (gotA) gotA.Add(m); });
using var b = new TvSyncClient(m => { lock (gotB) gotB.Add(m); }, onConnected: () => Interlocked.Increment(ref opensB));
a.Start(both, room);
b.Start(both, room);
Assert(await Until(() => r1.Streams == 2 && r2.Streams == 2 && a.Connected && b.Connected), "both players connect to both relays");

a.Publish(new TvSyncMessage { Op = "play", Url = watch });
Assert(await Until(() => gotB.Count == 1) && gotB[0].Url == watch, "message arrives");
await Task.Delay(400);
Assert(gotB.Count == 1 && gotA.Count == 0, "no duplicate from the second relay, no echo");
Assert(r1.Bodies.Concat(r2.Bodies).All(x => !x.Contains("youtube") && !x.Contains("play")), "relay only sees encrypted text");

await r1.Push(r1.Bodies[0]);
await r1.Push("{\"op\":\"remove\",\"sender\":\"x\",\"seq\":99}");
await Task.Delay(300);
Assert(gotB.Count == 1, "replayed and forged messages are ignored");

a.Publish(new TvSyncMessage { Op = "started", To = "someone-else" });
a.Publish(new TvSyncMessage { Op = "pause", To = b.SenderId, SeekMs = 5 });
Assert(await Until(() => gotB.Count == 2) && gotB[1].Op == "pause", "targeted messages reach only their target");

r2.Dispose();
a.Publish(new TvSyncMessage { Op = "resume" });
Assert(await Until(() => gotB.Count == 3) && b.Connected, "one relay down: sync still works");

int before = opensB;
r1.DropStreams();
Assert(await Until(() => !b.Connected, 1000), "lost connection is noticed");
a.Publish(new TvSyncMessage { Op = "stop" });
Assert(await Until(() => gotB.Count == 4) && gotB[3].Op == "stop", "message sent while disconnected arrives after reconnecting");
Assert(opensB == before + 1, "state is requested again after reconnecting");

using var plainHttp = new TvSyncClient(_ => { });
plainHttp.Start("http://example.com", room);
Assert(!plainHttp.IsRunning, "unencrypted relay address is refused");
Console.WriteLine("SYNC_TESTS=PASS");

/// <summary>Minimal ntfy: POST /topic, GET /topic/json?since=id.</summary>
sealed class FakeRelay : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly List<(HttpListenerContext ctx, StreamWriter w)> _streams = new();
    private readonly SemaphoreSlim _lock = new(1);
    public readonly List<string> Bodies = new();
    public string Url { get; }
    public int Streams => _streams.Count;

    public FakeRelay(int port)
    {
        Url = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add(Url + "/");
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = await _listener.GetContextAsync(); } catch { return; }
                _ = Task.Run(() => Handle(c));
            }
        });
    }

    private async Task Handle(HttpListenerContext c)
    {
        if (c.Request.HttpMethod == "POST")
        {
            await Push(await new StreamReader(c.Request.InputStream).ReadToEndAsync());
            c.Response.Close();
            return;
        }
        c.Response.SendChunked = true;
        var w = new StreamWriter(c.Response.OutputStream, new UTF8Encoding(false)) { AutoFlush = true };
        await _lock.WaitAsync();
        try
        {
            await w.WriteLineAsync("{\"event\":\"open\"}");
            if (int.TryParse(c.Request.QueryString["since"], out var since))
                for (int i = since; i < Bodies.Count; i++) await w.WriteLineAsync(Line(i));
            _streams.Add((c, w));
        }
        finally { _lock.Release(); }
    }

    private string Line(int i) => JsonSerializer.Serialize(new { id = (i + 1).ToString(), @event = "message", message = Bodies[i] });

    public async Task Push(string body)
    {
        await _lock.WaitAsync();
        try
        {
            Bodies.Add(body);
            foreach (var (_, w) in _streams)
                try { await w.WriteLineAsync(Line(Bodies.Count - 1)); } catch { }
        }
        finally { _lock.Release(); }
    }

    public void DropStreams()
    {
        foreach (var (c, _) in _streams) try { c.Response.Abort(); } catch { }
        _streams.Clear();
    }

    public void Dispose() { DropStreams(); try { _listener.Close(); } catch { } }
}
