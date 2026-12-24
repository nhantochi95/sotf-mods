using System.Text.RegularExpressions;

namespace SotfWoodTv;

/// <summary>Validates and normalizes user/remote supplied video links and file paths.</summary>
public static class MediaSource
{
    private static readonly string[] AllowedHosts =
    {
        "youtube.com", "youtu.be", "youtube-nocookie.com",
        "tiktok.com", "vimeo.com", "twitch.tv",
        "soundcloud.com", "dailymotion.com", "dai.ly",
        "bilibili.com", "b23.tv", "fb.watch", "facebook.com",
        "instagram.com", "x.com", "twitter.com", "reddit.com", "v.redd.it"
    };

    private static readonly string[] DirectExtensions =
    {
        ".mp4", ".mkv", ".webm", ".mov", ".m4v", ".avi", ".mp3", ".wav", ".ogg", ".m4a"
    };

    private static readonly Regex YouTubeId = new(@"\A[A-Za-z0-9_-]{11}\z", RegexOptions.CultureInvariant);

    public static bool IsUrl(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return false;
        var s = input.Trim();
        return s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
               || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Stricter check for links received from the sync room: https only, never a local/UNC path,
    /// and never an address inside the player's own network.
    /// </summary>
    public static bool TryNormalizeRemote(string input, out string normalized)
    {
        normalized = "";
        if (!IsUrl(input) || input.Length > 2048) return false;
        if (!TryNormalize(input, out var clean, out _)) return false;

        var uri = new Uri(clean);
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort) return false;
        if (!IsAllowedHost(uri.Host))
        {
            var host = uri.Host.ToLowerInvariant().TrimEnd('.');
            if (uri.HostNameType != UriHostNameType.Dns || !host.Contains('.')) return false;
            if (host.EndsWith(".local") || host.EndsWith(".lan") || host.EndsWith(".internal") ||
                host.EndsWith(".localhost") || host.EndsWith(".home.arpa")) return false;
        }

        normalized = clean;
        return true;
    }

    public static bool TryNormalize(string input, out string normalized, out string error)
    {
        normalized = "";
        error = "";

        var cleaned = (input ?? "").Split('\r', '\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        cleaned = cleaned.Trim('"').Trim();
        if (cleaned.Length == 0)
        {
            error = "Chưa có link video hoặc đường dẫn file.";
            return false;
        }

        return IsUrl(cleaned)
            ? TryNormalizeUrl(cleaned, out normalized, out error)
            : TryNormalizeFile(cleaned, out normalized, out error);
    }

    private static bool TryNormalizeUrl(string text, out string normalized, out string error)
    {
        normalized = "";
        error = "Link không hợp lệ.";

        // Quotes, spaces and control characters never belong in a real link
        if (text.Any(c => c == '"' || char.IsWhiteSpace(c) || char.IsControl(c))) return false;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;

        var host = uri.Host.ToLowerInvariant();
        if (HostIs(host, "youtube.com") || HostIs(host, "youtu.be") || HostIs(host, "youtube-nocookie.com"))
        {
            var id = ExtractYouTubeId(uri, host);
            if (id == null)
            {
                error = "Đây là trang YouTube nhưng không phải link một video.";
                return false;
            }
            normalized = $"https://www.youtube.com/watch?v={id}";
            error = "";
            return true;
        }

        bool direct = DirectExtensions.Any(e => uri.AbsolutePath.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        if (!direct && !IsAllowedHost(host))
        {
            error = $"Link không phải video ({host})! Hãy copy link YouTube trước.";
            return false;
        }

        normalized = uri.AbsoluteUri;
        error = "";
        return true;
    }

    private static bool TryNormalizeFile(string path, out string normalized, out string error)
    {
        normalized = "";
        if (!File.Exists(path))
        {
            error = "Không phải link YouTube hay file video có thật!";
            return false;
        }
        if (!DirectExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
        {
            error = "File không phải định dạng video/nhạc hỗ trợ (.mp4, .mkv, .webm, .mp3, .wav).";
            return false;
        }
        normalized = Path.GetFullPath(path);
        error = "";
        return true;
    }

    private static string ExtractYouTubeId(Uri uri, string host)
    {
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string id = null;

        if (HostIs(host, "youtu.be"))
            id = parts.FirstOrDefault();
        else if (parts.Length == 1 && parts[0].Equals("watch", StringComparison.OrdinalIgnoreCase))
            id = uri.Query.TrimStart('?').Split('&').FirstOrDefault(p => p.StartsWith("v=", StringComparison.Ordinal))?[2..];
        else if (parts.Length >= 2 && parts[0].ToLowerInvariant() is "shorts" or "live" or "embed")
            id = parts.Length >= 2 ? parts[1] : null;

        return id != null && YouTubeId.IsMatch(id) ? id : null;
    }

    private static bool IsAllowedHost(string host) => AllowedHosts.Any(h => HostIs(host, h));

    private static bool HostIs(string host, string domain)
        => host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
           host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
}
