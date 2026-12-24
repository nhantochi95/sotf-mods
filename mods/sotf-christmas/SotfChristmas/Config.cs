using RedLoader;

namespace SotfChristmas;

public static class Config
{
    public static ConfigEntry<bool> Enabled { get; private set; }
    public static ConfigEntry<bool> SnowCover { get; private set; }
    public static ConfigEntry<bool> Snowfall { get; private set; }
    public static ConfigEntry<bool> Music { get; private set; }
    public static ConfigEntry<float> MusicVolume { get; private set; }

    public static void Init()
    {
        var c = ConfigSystem.CreateFileCategory("SotfChristmas", "SotfChristmas", "SotfChristmas.cfg");
        Enabled = c.CreateEntry("enabled", true, "Christmas on", "Master switch (same as the button in the F4 panel).");
        SnowCover = c.CreateEntry("snow_cover", true, "Snow on the ground", "Visual only: season, temperature, food and water stay as they are.");
        Snowfall = c.CreateEntry("snowfall", true, "Falling snow", "Light snowfall around the player, stops under a roof.");
        Music = c.CreateEntry("music", false, "Music", "Plays files in UserData/SotfChristmas/music, or built-in music box carols if it is empty.");
        MusicVolume = c.CreateEntry("music_volume", 0.2f, "Music volume", "0.0 to 1.0, also follows the game's master and music volume.");
    }
}
