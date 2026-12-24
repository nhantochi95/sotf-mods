using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace SotfWoodTv;

/// <summary>Finds and runs yt-dlp / ffmpeg without a shell and at below-normal CPU priority.</summary>
public static class ToolProcess
{
    private static readonly ConcurrentDictionary<string, string> Resolved = new(StringComparer.OrdinalIgnoreCase);

    public static string Resolve(string configured)
    {
        if (string.IsNullOrWhiteSpace(configured)) return configured;
        if (Path.IsPathRooted(configured) && File.Exists(configured)) return configured;
        if (Resolved.TryGetValue(configured, out var known) && File.Exists(known)) return known;

        var exe = configured.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? configured : configured + ".exe";
        var found = Search(exe);
        if (found == null) return configured;
        Resolved[configured] = found;
        return found;
    }

    private static string Search(string exe)
    {
        var localBin = GetLocalBinDir();
        if (localBin != null && File.Exists(Path.Combine(localBin, exe)))
            return Path.Combine(localBin, exe);

        var winget = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet");
        var link = Path.Combine(winget, "Links", exe);
        if (File.Exists(link)) return link;

        try
        {
            var packages = Path.Combine(winget, "Packages");
            if (Directory.Exists(packages))
                return Directory.EnumerateFiles(packages, exe, SearchOption.AllDirectories).FirstOrDefault();
        }
        catch { }
        return null;
    }

    private static string GetLocalBinDir()
    {
        var roots = new List<string>();
        try { roots.Add(Path.GetDirectoryName(typeof(ToolProcess).Assembly.Location)); } catch { }
        roots.Add(Path.Combine(Environment.CurrentDirectory, "Mods"));

        return roots.Where(r => !string.IsNullOrEmpty(r))
            .Select(r => Path.Combine(r, "SotfWoodTv", "bin"))
            .FirstOrDefault(Directory.Exists);
    }

    public static ProcessStartInfo CreateStartInfo(string fileName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        // Let yt-dlp find the bundled ffmpeg.exe / deno.exe
        var dirs = new List<string>();
        var localBin = GetLocalBinDir();
        if (localBin != null) dirs.Add(localBin);
        dirs.Add(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links"));
        dirs.Add(Environment.GetEnvironmentVariable("PATH") ?? "");
        psi.Environment["PATH"] = string.Join(";", dirs);
        return psi;
    }

    /// <summary>Runs a tool to completion. Cancelling kills the whole process tree, then throws.</summary>
    public static async Task<(int code, string stdout, string stderr)> RunAsync(
        string fileName, IEnumerable<string> args, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var psi = CreateStartInfo(fileName);
        psi.StandardOutputEncoding = Encoding.UTF8;
        psi.StandardErrorEncoding = Encoding.UTF8;
        foreach (var arg in args) psi.ArgumentList.Add(arg);

        using var proc = new Process { StartInfo = psi };
        try
        {
            proc.Start();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode is 2 or 3)
        {
            throw new InvalidOperationException(
                $"Thiếu {Path.GetFileNameWithoutExtension(fileName)}! Tắt game rồi chạy FIX_TOOLS.bat để cài.");
        }
        LowerPriority(proc);

        using var reg = ct.Register(() => TryKill(proc, tree: true));
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync().ConfigureAwait(false);
        var result = (proc.ExitCode, await stdout.ConfigureAwait(false), await stderr.ConfigureAwait(false));
        ct.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Children inherit this, so the game always wins the CPU.</summary>
    public static void LowerPriority(Process proc)
    {
        try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
    }

    public static void TryKill(Process proc, bool tree)
    {
        try { if (!proc.HasExited) proc.Kill(tree); } catch { }
    }
}
