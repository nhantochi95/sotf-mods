// Real yt-dlp + ffmpeg, in a throw-away cache folder. Needs internet.
using System.Diagnostics;
using System.Text;
using SotfWoodTv;

Console.OutputEncoding = Encoding.UTF8;
void Assert(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); Console.WriteLine("ok   " + what); }

var cache = Path.Combine(Path.GetTempPath(), "SotfWoodTv_test_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(cache);
var opt = new MediaOptions();
try
{
    using var engine = new MediaEngine(cacheDir: cache);
    string[] Files(string pattern) => Directory.GetFiles(cache, pattern);

    async Task Ffmpeg(params string[] a)
    {
        var (code, _, err) = await ToolProcess.RunAsync(ToolProcess.Resolve("ffmpeg"), a, default);
        if (code != 0) throw new Exception(err);
    }

    // Interrupted audio extraction must not leave a truncated WAV behind
    var longFile = Path.Combine(cache, "long.m4a");
    await Ffmpeg("-v", "error", "-f", "lavfi", "-i", "sine=d=900", "-c:a", "aac", longFile);
    var cut = engine.PrepareAsync(longFile, opt, engine.BeginNewSession());
    for (int i = 0; i < 500 && !Directory.GetFiles(cache, "audio.wav", SearchOption.AllDirectories).Any(f => new FileInfo(f).Length > 1_000_000); i++)
        await Task.Delay(5);
    engine.Stop();
    bool cancelled = false;
    try { await cut; } catch (OperationCanceledException) { cancelled = true; }
    Assert(cancelled, "extraction was interrupted midway");
    Assert(Files("aud_*").Length == 0 && Directory.GetDirectories(cache, "work_*").Length == 0, "interrupted extraction leaves nothing in the cache");
    var full = await engine.PrepareAsync(longFile, opt, engine.BeginNewSession());
    Assert(Math.Abs(full.DurationMs - 900_000) < 200, $"second run has the whole sound ({full.DurationMs / 1000:0.0}s of 900s)");

    // Video without sound
    var mute = Path.Combine(cache, "mute.mp4");
    await Ffmpeg("-v", "error", "-f", "lavfi", "-i", "testsrc=s=320x180:r=24:d=4", "-pix_fmt", "yuv420p", mute);
    Assert((await engine.PrepareAsync(mute, opt, engine.BeginNewSession())).AudioPath == null, "silent video is accepted");

    // Download with a Vietnamese title; replay must come from the cache at once
    const string url = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
    var video = await engine.PrepareAsync(url, opt, engine.BeginNewSession());
    Assert(video.Title == "Me at the zoo" && video.DurationMs is > 18_000 and < 20_000, $"download: '{video.Title}' {video.DurationMs / 1000:0.0}s");
    var sw = Stopwatch.StartNew();
    video = await engine.PrepareAsync(url, opt, engine.BeginNewSession());
    Assert(sw.ElapsedMilliseconds < 500 && video.Title == "Me at the zoo", $"replay from cache in {sw.ElapsedMilliseconds} ms");

    // Decode from a seek position; frames carry the right time and an opaque RGBA picture
    double t = 10_000;
    engine.StartFrameDecoder(video, "ffmpeg", t);
    int got = 0;
    for (sw.Restart(); got < 24 && sw.ElapsedMilliseconds < 8000;)
    {
        if (!engine.Decoder.TryTakeFrame(t, out var frame)) { await Task.Delay(5); continue; }
        if (Math.Abs(frame.TimeMs - t) > 45 || frame.Bytes.Length != 640 * 360 * 4 || frame.Bytes[3] != 255) throw new Exception("bad frame");
        engine.Decoder.Recycle(frame);
        got++;
        t += 1000.0 / 24;
    }
    Assert(got == 24, "24 correct frames after seeking to 10s");

    // Rapid seeking: must not block the caller and must not leave ffmpeg behind
    sw.Restart();
    for (int i = 0; i < 20; i++) engine.StartFrameDecoder(video, "ffmpeg", i * 500);
    engine.Stop();
    Assert(sw.ElapsedMilliseconds < 200, $"20 seeks + stop took {sw.ElapsedMilliseconds} ms on the calling thread");

    // Cache limit keeps only the current video
    await engine.PrepareAsync(url, new MediaOptions { MaxCacheBytes = 1 }, engine.BeginNewSession());
    Assert(Files("aud_*").Length == 1 && Files("vid_*").Length == 2, "cache limit evicts everything but the current video");
    Console.WriteLine("MEDIA_TESTS=PASS");
}
finally
{
    await Task.Delay(500);
    Directory.Delete(cache, recursive: true);
}
