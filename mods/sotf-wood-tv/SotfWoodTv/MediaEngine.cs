using System.Security.Cryptography;
using System.Text;

namespace SotfWoodTv;

public sealed class PreparedMedia
{
    public string Source { get; init; }
    public string Title { get; init; }
    public string VideoPath { get; init; }
    /// <summary>Null when the video has no sound.</summary>
    public string AudioPath { get; init; }
    /// <summary>0 when unknown (video without sound).</summary>
    public double DurationMs { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int Fps { get; init; }
}

public sealed class MediaOptions
{
    public int Width { get; init; } = 640;
    public int Height { get; init; } = 360;
    public int Fps { get; init; } = 24;
    public int MaxDownloadHeight { get; init; } = 480;
    public string YtDlp { get; init; } = "yt-dlp";
    public string Ffmpeg { get; init; } = "ffmpeg";
    public long MaxCacheBytes { get; init; } = 3L << 30;
}

/// <summary>
/// Pure .NET media pipeline (no Unity): downloads with yt-dlp, extracts a WAV with ffmpeg, streams frames.
/// Files are produced in a private work folder and only moved into the cache once complete,
/// so an interrupted download or extraction can never be replayed as if it were whole.
/// </summary>
public sealed class MediaEngine : IDisposable
{
    private const int WavBytesPerSecond = 44100 * 2 * 2;
    private const int MaxDurationSeconds = 4 * 3600;

    private readonly string _cacheDir;
    private readonly Action<string> _log;
    private CancellationTokenSource _cts;

    public FrameDecoder Decoder { get; private set; }

    public MediaEngine(Action<string> log = null, string cacheDir = null)
    {
        _log = log ?? (_ => { });
        _cacheDir = cacheDir ?? Path.Combine(Path.GetTempPath(), "SotfWoodTv");
    }

    /// <summary>Cancels whatever is loading/playing and returns the token of the new session.</summary>
    public CancellationToken BeginNewSession()
    {
        Stop();
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    public void StartFrameDecoder(PreparedMedia media, string ffmpeg, double startMs = 0.0)
    {
        Decoder?.Dispose();
        Decoder = new FrameDecoder(media, ToolProcess.Resolve(ffmpeg), startMs, _log);
    }

    public void Stop()
    {
        Decoder?.Dispose();
        Decoder = null;

        // Cancelling kills a process tree, which is too slow for the game's main thread
        var cts = _cts;
        _cts = null;
        if (cts != null)
            Task.Run(() => { cts.Cancel(); cts.Dispose(); });
    }

    public void Dispose() => Stop();

    public static string ComputeKey(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    public async Task<PreparedMedia> PrepareAsync(string source, MediaOptions opt, CancellationToken ct)
    {
        var ffmpeg = ToolProcess.Resolve(opt.Ffmpeg);
        Directory.CreateDirectory(_cacheDir);
        var workDir = Path.Combine(_cacheDir, "work_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);

        try
        {
            string key, videoPath, title;
            if (MediaSource.IsUrl(source))
            {
                key = ComputeKey(source);
                (videoPath, title) = await GetOrDownloadAsync(source, key, workDir, ffmpeg, opt, ct).ConfigureAwait(false);
            }
            else
            {
                var file = new FileInfo(source);
                if (!file.Exists) throw new FileNotFoundException($"Không tìm thấy file: {source}");
                key = ComputeKey($"{file.FullName}|{file.LastWriteTimeUtc.Ticks}|{file.Length}");
                videoPath = file.FullName;
                title = Path.GetFileNameWithoutExtension(source);
            }

            var audioPath = await GetOrExtractAudioAsync(videoPath, key, workDir, ffmpeg, ct).ConfigureAwait(false);
            TrimCache(opt.MaxCacheBytes, key);

            return new PreparedMedia
            {
                Source = source,
                Title = title,
                VideoPath = videoPath,
                AudioPath = audioPath,
                DurationMs = audioPath == null ? 0 : new FileInfo(audioPath).Length * 1000.0 / WavBytesPerSecond,
                Width = Math.Clamp(opt.Width, 160, 1280) & ~1,
                Height = Math.Clamp(opt.Height, 90, 720) & ~1,
                Fps = Math.Clamp(opt.Fps, 5, 60)
            };
        }
        finally
        {
            await DeleteDirAsync(workDir).ConfigureAwait(false);
        }
    }

    private async Task<(string path, string title)> GetOrDownloadAsync(
        string url, string key, string workDir, string ffmpeg, MediaOptions opt, CancellationToken ct)
    {
        var titlePath = Path.Combine(_cacheDir, $"vid_{key}.title");
        var cached = Directory.GetFiles(_cacheDir, $"vid_{key}.*").FirstOrDefault(f => !f.EndsWith(".title"));
        if (cached != null)
        {
            Touch(cached);
            _log($"[MediaEngine] Using cached video: {cached}");
            return (cached, File.Exists(titlePath) ? File.ReadAllText(titlePath) : url);
        }

        _log($"[MediaEngine] Downloading: {url}");
        int h = opt.MaxDownloadHeight;
        var args = new List<string>
        {
            "--ignore-config", "--no-playlist", "--playlist-items", "1", "--no-warnings",
            "--encoding", "utf-8", "--socket-timeout", "15",
            "--match-filter", $"!is_live & duration <=? {MaxDurationSeconds}",
            "-f", $"bv*[height<={h}][ext=mp4]+ba[ext=m4a]/bv*[height<={h}]+ba/b[height<={h}]/bv*+ba/b/ba",
            "--merge-output-format", "mkv",
            "--print", "after_move:%(title)s",
            "-o", Path.Combine(workDir, "video.%(ext)s")
        };
        if (Path.IsPathRooted(ffmpeg))
        {
            args.Add("--ffmpeg-location");
            args.Add(ffmpeg);
        }
        args.Add("--"); // everything after this is a link, never an option
        args.Add(url);

        var (code, stdout, stderr) = await ToolProcess.RunAsync(ToolProcess.Resolve(opt.YtDlp), args, ct).ConfigureAwait(false);
        if (code != 0)
            throw new InvalidOperationException($"Không tải được video: {Tail(stderr, 200)}");

        var done = Directory.GetFiles(workDir, "video.*").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
        if (done == null)
            throw new InvalidOperationException("Chưa hỗ trợ livestream hoặc video dài hơn 4 giờ.");

        var title = stdout.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? url;
        var path = Path.Combine(_cacheDir, $"vid_{key}{Path.GetExtension(done)}");
        File.WriteAllText(titlePath, title);
        File.Move(done, path, overwrite: true);
        Touch(path);
        return (path, title);
    }

    private async Task<string> GetOrExtractAudioAsync(
        string videoPath, string key, string workDir, string ffmpeg, CancellationToken ct)
    {
        var path = Path.Combine(_cacheDir, $"aud_{key}.wav");
        if (File.Exists(path))
        {
            Touch(path);
            return path;
        }

        // Uncompressed WAV: FMOD can stream and seek it exactly with almost no CPU
        var temp = Path.Combine(workDir, "audio.wav");
        var (code, _, stderr) = await ToolProcess.RunAsync(ffmpeg, new[]
        {
            "-y", "-hide_banner", "-nostdin", "-loglevel", "error", "-i", videoPath,
            "-vn", "-ac", "2", "-ar", "44100", "-c:a", "pcm_s16le", "-f", "wav", temp
        }, ct).ConfigureAwait(false);

        if (code == 0)
        {
            File.Move(temp, path, overwrite: true);
            return path;
        }
        if (stderr.Contains("does not contain any stream", StringComparison.OrdinalIgnoreCase))
        {
            _log("[MediaEngine] Video has no sound track.");
            return null;
        }
        throw new InvalidOperationException($"Không tách được âm thanh: {Tail(stderr, 160)}");
    }

    /// <summary>Deletes the least recently used files until the cache fits, always keeping the current video.</summary>
    private void TrimCache(long maxBytes, string keepKey)
    {
        try
        {
            // Work folders left behind by a crash
            foreach (var d in new DirectoryInfo(_cacheDir).GetDirectories("work_*"))
            {
                if (d.LastWriteTimeUtc >= DateTime.UtcNow.AddDays(-1)) continue;
                try { d.Delete(recursive: true); } catch { }
            }

            long total = 0;
            foreach (var f in new DirectoryInfo(_cacheDir).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc))
            {
                if (f.Name.Contains(keepKey)) { total += f.Length; continue; }
                // yt_* and 12-digit aud_* files were written by v1.3.2 and earlier and are never read again
                bool legacy = f.Name.StartsWith("yt_") || (f.Name.StartsWith("aud_") && f.Name.Length < 24);
                bool ours = legacy || f.Name.StartsWith("aud_") || f.Name.StartsWith("vid_");
                if (!ours) continue;
                if (!legacy && total + f.Length <= maxBytes) { total += f.Length; continue; }
                try { f.Delete(); } catch { }
            }
        }
        catch { }
    }

    private static void Touch(string path)
    {
        try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch { }
    }

    private static async Task DeleteDirAsync(string dir)
    {
        // A process that was just killed may hold its files for a moment
        for (int i = 0; i < 10; i++)
        {
            try { Directory.Delete(dir, recursive: true); return; }
            catch (DirectoryNotFoundException) { return; }
            catch { await Task.Delay(200).ConfigureAwait(false); }
        }
    }

    private static string Tail(string s, int max)
    {
        s = (s ?? "").Trim();
        return s.Length <= max ? s : s[^max..];
    }
}
