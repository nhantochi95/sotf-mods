using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace SotfWoodTv;

public sealed class DecodedFrame
{
    public double TimeMs { get; init; }
    public byte[] Bytes { get; init; }
}

/// <summary>
/// One ffmpeg run that streams raw RGBA32 frames (vflipped for Unity) from a given start time.
/// Every run owns its process, thread, queue and buffers, so seeking or stopping never waits
/// for an old run and an old run can never leak frames into a new one.
/// </summary>
public sealed class FrameDecoder : IDisposable
{
    public const int BytesPerPixel = 4;
    private const int MaxBufferedFrames = 8;

    private readonly ConcurrentQueue<DecodedFrame> _frames = new();
    private readonly ConcurrentQueue<byte[]> _pool = new();
    private readonly object _gate = new();
    private readonly Action<string> _log;
    private readonly int _frameBytes;
    private readonly int _fps;
    private readonly double _startMs;

    private Process _proc;
    private volatile bool _stopped;
    private volatile bool _finished;

    /// <summary>True when ffmpeg is done and every decoded frame has been taken.</summary>
    public bool Drained => _finished && _frames.IsEmpty;

    public FrameDecoder(PreparedMedia media, string ffmpegPath, double startMs, Action<string> log)
    {
        _log = log;
        _fps = media.Fps;
        _startMs = Math.Max(0.0, startMs);
        _frameBytes = media.Width * media.Height * BytesPerPixel;

        new Thread(() => Run(BuildStartInfo(media, ffmpegPath)))
        {
            IsBackground = true,
            Priority = System.Threading.ThreadPriority.BelowNormal,
            Name = "SotfWoodTv_Decode"
        }.Start();
    }

    private ProcessStartInfo BuildStartInfo(PreparedMedia media, string ffmpegPath)
    {
        var psi = ToolProcess.CreateStartInfo(ffmpegPath);
        var a = psi.ArgumentList;
        a.Add("-hide_banner"); a.Add("-nostdin");
        a.Add("-loglevel"); a.Add("error");
        a.Add("-threads"); a.Add("2");
        if (_startMs > 0)
        {
            a.Add("-ss"); a.Add((_startMs / 1000.0).ToString("0.###", CultureInfo.InvariantCulture));
        }
        a.Add("-i"); a.Add(media.VideoPath);
        a.Add("-an");
        a.Add("-r"); a.Add(_fps.ToString(CultureInfo.InvariantCulture));
        a.Add("-vf");
        a.Add($"scale={media.Width}:{media.Height}:force_original_aspect_ratio=decrease," +
              $"pad={media.Width}:{media.Height}:(ow-iw)/2:(oh-ih)/2:black,vflip");
        a.Add("-f"); a.Add("rawvideo");
        a.Add("-pix_fmt"); a.Add("rgba");
        a.Add("pipe:1");
        return psi;
    }

    private void Run(ProcessStartInfo psi)
    {
        Process proc = null;
        try
        {
            if (_stopped) return;
            proc = new Process { StartInfo = psi };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (!_stopped && !string.IsNullOrEmpty(e.Data)) _log($"[ffmpeg] {e.Data}");
            };
            proc.Start();
            ToolProcess.LowerPriority(proc);
            proc.BeginErrorReadLine(); // keep stderr drained so ffmpeg never blocks on it

            lock (_gate)
            {
                if (_stopped) return;
                _proc = proc;
            }

            var stream = proc.StandardOutput.BaseStream;
            for (long index = 0; !_stopped; index++)
            {
                while (_frames.Count >= MaxBufferedFrames && !_stopped)
                    Thread.Sleep(8);

                if (!_pool.TryDequeue(out var buf)) buf = new byte[_frameBytes];
                int read = 0;
                while (read < _frameBytes)
                {
                    int n = stream.Read(buf, read, _frameBytes - read);
                    if (n <= 0) return;
                    read += n;
                }
                _frames.Enqueue(new DecodedFrame { TimeMs = _startMs + index * 1000.0 / _fps, Bytes = buf });
            }
        }
        catch (Exception ex)
        {
            if (!_stopped) _log($"[MediaEngine] Decoder error: {ex.Message}");
        }
        finally
        {
            lock (_gate) { _proc = null; }
            if (proc != null)
            {
                ToolProcess.TryKill(proc, tree: false);
                proc.Dispose();
            }
            _finished = true;
        }
    }

    /// <summary>
    /// Returns the newest frame due at <paramref name="timeMs"/>; late frames are skipped.
    /// Give the buffer back with <see cref="Recycle"/> after uploading it.
    /// </summary>
    public bool TryTakeFrame(double timeMs, out DecodedFrame chosen)
    {
        chosen = null;
        while (_frames.TryPeek(out var next) && next.TimeMs <= timeMs + 500.0 / _fps)
        {
            if (!_frames.TryDequeue(out var frame)) break;
            if (chosen != null) Recycle(chosen);
            chosen = frame;
        }
        return chosen != null;
    }

    public void Recycle(DecodedFrame frame)
    {
        if (_pool.Count < MaxBufferedFrames) _pool.Enqueue(frame.Bytes);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
            if (_proc != null) ToolProcess.TryKill(_proc, tree: false);
        }
    }
}
