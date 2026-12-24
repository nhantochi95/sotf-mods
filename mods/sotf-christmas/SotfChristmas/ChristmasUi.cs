using SonsSdk;
using SotfCore;
using SUI;
using UnityEngine;
using static SUI.SUI;

namespace SotfChristmas;

/// <summary>Christmas atmosphere tab hosted inside the unified SotfCore F6 panel.</summary>
public static class ChristmasUi
{
    public const string PageId = "christmas";

    private static bool _registered;
    private static bool _built;
    private static SLabelOptions _status;
    private static SBgButtonOptions _all, _cover, _fall, _music;

    public static void Register(ChristmasMod mod)
    {
        if (_registered) return;
        _registered = true;
        Core.AddPage(
            PageId,
            "Giáng Sinh",
            root => Build(root, mod),
            onOpen: Refresh,
            order: 20);
    }

    private static void Build(SContainerOptions root, ChristmasMod mod)
    {
        if (_built) return;
        _built = true;

        root.Add(CoreUi.Label(
            $"<b>Không khí Giáng Sinh</b>  <size=13><color=#8ea0b8>v{ChristmasMod.Version}  ·  tuyết & nhạc</color></size>",
            18, Color.white, 26));

        _status = CoreUi.Label(
            "Tuyết & nhạc chỉ hiện trên máy này (không đổi mùa hay file save).\nĐồ trang trí Noel xây bằng nguyên liệu nằm trong sách blueprint (B) của SotfDecor.",
            13, CoreUi.TextMuted, 38);
        root.Add(CoreUi.Card(54, _status));

        _all = CoreUi.Button("", CoreUi.Green, () => mod.Toggle(Config.Enabled), 42, fontSize: 15);
        root.Add(CoreUi.Row(42, _all));

        _cover = CoreUi.Button("", CoreUi.Neutral, () => mod.Toggle(Config.SnowCover), 38);
        _fall = CoreUi.Button("", CoreUi.Neutral, () => mod.Toggle(Config.Snowfall), 38);
        root.Add(CoreUi.Row(38, _cover, _fall));

        _music = CoreUi.Button("", CoreUi.Neutral, () => mod.Toggle(Config.Music), 38);
        root.Add(CoreUi.Row(38, _music));

        root.Add(CoreUi.Slider("Âm lượng nhạc", 0f, 1f, 0.01f, "0%", mod.SetMusicVolume)
            .Value(Config.MusicVolume.Value));

        root.Add(CoreUi.Label(
            "Mẹo: thả file nhạc .mp3/.ogg vào UserData\\SotfChristmas\\music để phát danh sách nhạc riêng; nếu để trống sẽ tự phát nhạc hộp nhạc Noel.",
            12, CoreUi.TextMuted, 34));

        Refresh();
    }

    public static void SetStatus(string text) => _status?.Text(text);

    public static void Refresh()
    {
        if (_all == null) return;
        Show(_all, "Không khí Giáng Sinh", Config.Enabled.Value);
        Show(_cover, "Tuyết phủ mặt đất", Config.SnowCover.Value);
        Show(_fall, "Tuyết rơi quanh người", Config.Snowfall.Value);
        Show(_music, "Nhạc Giáng Sinh", Config.Music.Value);
    }

    private static void Show(SBgButtonOptions b, string name, bool on)
    {
        b.Text($"{name}: {(on ? "BẬT" : "TẮT")}");
        CoreUi.Paint(b, on ? CoreUi.Green : CoreUi.Neutral);
    }
}
