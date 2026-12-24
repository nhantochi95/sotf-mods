using RedLoader;

namespace SotfWoodTv;

public static class Config
{
    private const string DefaultRelays = "https://ntfy.sh,https://ntfy.envs.net";

    // Shipped as everyone's default up to v1.3.2, so it is not a secret any more
    private const string LegacyRoom = "sotf-tv-felinaa-4f92a7";

    public static ConfigCategory Category { get; private set; }

    public static ConfigEntry<float> DefaultWidth { get; private set; }
    public static ConfigEntry<float> DefaultVolume { get; private set; }
    public static ConfigEntry<float> MaxAudioDistance { get; private set; }
    public static ConfigEntry<float> MinAudioDistance { get; private set; }
    public static ConfigEntry<int> VideoWidth { get; private set; }
    public static ConfigEntry<int> VideoHeight { get; private set; }
    public static ConfigEntry<int> VideoFps { get; private set; }
    public static ConfigEntry<string> YtDlpPath { get; private set; }
    public static ConfigEntry<string> FfmpegPath { get; private set; }
    public static ConfigEntry<float> EmissionStrength { get; private set; }
    public static ConfigEntry<int> MaxDownloadHeight { get; private set; }
    public static ConfigEntry<bool> SyncEnabled { get; private set; }
    public static ConfigEntry<string> SyncRelayUrl { get; private set; }
    public static ConfigEntry<string> SyncRoom { get; private set; }
    public static ConfigEntry<int> MaxCacheGb { get; private set; }
    public static ConfigEntry<bool> LoopEnabled { get; private set; }
    public static ConfigEntry<bool> UseGamePacketSync { get; private set; }
    public static ConfigEntry<bool> RequireSolarPower { get; private set; }

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("SotfWoodTv", "SotfWoodTv", "SotfWoodTv.cfg");

        DefaultWidth = Category.CreateEntry(
            "default_width_m",
            2.2f,
            "Default TV Width (m)",
            "Default screen width in meters (height automatically follows 16:9).");

        DefaultVolume = Category.CreateEntry(
            "default_volume",
            0.75f,
            "Default TV Volume",
            "Volume multiplier from 0.0 to 1.0 (also scales with game Master volume).");

        MinAudioDistance = Category.CreateEntry(
            "min_audio_distance_m",
            4.0f,
            "3D Audio Min Distance (m)",
            "Distance where the TV audio plays at full volume.");

        MaxAudioDistance = Category.CreateEntry(
            "max_audio_distance_m",
            35.0f,
            "3D Audio Max Distance (m)",
            "Maximum audible distance for the 3D TV sound.");

        VideoWidth = Category.CreateEntry(
            "video_width_px",
            640,
            "Decode Width (px)",
            "Decoded frame width sent to GPU texture (default 640 for smooth FPS).");

        VideoHeight = Category.CreateEntry(
            "video_height_px",
            360,
            "Decode Height (px)",
            "Decoded frame height sent to GPU texture (default 360 for smooth FPS).");

        VideoFps = Category.CreateEntry(
            "video_fps",
            24,
            "Decode FPS",
            "Decoded video frames per second (15-30 recommended).");

        MaxDownloadHeight = Category.CreateEntry(
            "max_download_height",
            480,
            "Max YouTube Height",
            "Preferred max video resolution height when downloading from YouTube.");

        EmissionStrength = Category.CreateEntry(
            "emission_strength",
            1.15f,
            "Screen Brightness",
            "Unlit/emissive brightness of the TV screen.");

        YtDlpPath = Category.CreateEntry(
            "yt_dlp_path",
            "yt-dlp",
            "yt-dlp Executable",
            "Command name or full path to yt-dlp.exe.");

        FfmpegPath = Category.CreateEntry(
            "ffmpeg_path",
            "ffmpeg",
            "ffmpeg Executable",
            "Command name or full path to ffmpeg.exe.");

        SyncEnabled = Category.CreateEntry(
            "sync_enabled",
            true,
            "Co-op Sync Enabled",
            "Automatically sync TV state (position, size, link, play/pause/stop/remove) with friends in the same room.");

        SyncRelayUrl = Category.CreateEntry(
            "sync_relay_url",
            DefaultRelays,
            "Sync Relay URLs",
            "ntfy-compatible https relays, comma separated. Messages are encrypted; both players need at least one relay in common.");

        SyncRoom = Category.CreateEntry(
            "sync_room",
            "",
            "Sync Room Code",
            "Secret room code. Everyone with this code shares and controls the same TV - only give it to friends.");

        MaxCacheGb = Category.CreateEntry(
            "max_cache_gb",
            3,
            "Max Video Cache (GB)",
            "Downloaded videos in %TEMP%\\SotfWoodTv are deleted oldest-first above this size.");

        LoopEnabled = Category.CreateEntry(
            "loop_enabled",
            false,
            "Loop Video",
            "Automatically replay the current video when it finishes.");

        UseGamePacketSync = Category.CreateEntry(
            "use_game_packet_sync",
            true,
            "Co-op Game Packet Sync",
            "Sync TVs directly via Sons Of The Forest multiplayer packets (no room code needed). Turn off to use legacy ntfy relay.");

        RequireSolarPower = Category.CreateEntry(
            "require_solar_power",
            false,
            "Require Solar Power (Optional)",
            "Optional survival mode: require an active Solar Panel / PowerGenerator within 16 m to play TV.");

        if (SyncRelayUrl.Value.Trim().TrimEnd('/') == "https://ntfy.sh")
            SyncRelayUrl.Value = DefaultRelays;
        EnsureRoomCode();
    }

    public static void SetRoomCode(string code)
    {
        SyncRoom.Value = code;
        Category.SaveToFile(false);
    }

    /// <summary>First run: take the code the installer put in room.txt, otherwise make a private one.</summary>
    private static void EnsureRoomCode()
    {
        var current = RoomCipher.NormalizeCode(SyncRoom.Value);
        if (current != "" && current != LegacyRoom) return;

        var code = "";
        try
        {
            var file = Path.Combine(Environment.CurrentDirectory, "Mods", "SotfWoodTv", "room.txt");
            if (File.Exists(file)) code = RoomCipher.NormalizeCode(File.ReadAllText(file));
        }
        catch (IOException) { }
        SetRoomCode(code != "" ? code : RoomCipher.NewRoomCode());
    }
}
