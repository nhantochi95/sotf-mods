using SonsSdk;
using SotfCore;
using SUI;
using TMPro;
using UnityEngine;
using static SUI.SUI;

namespace SotfWoodTv;

public sealed class TvUiState
{
    public string ActiveTvLabel;
    public int BuiltTvCount;
    public int NearbySpeakerCount;
    public bool IsBlueprintMode;
    public string Title;
    public double PositionMs;
    public double DurationMs;
    public bool Playing;
    public bool Loop;
    public int QueueCount;
    public int SkipVotes;
    public int SkipVotesNeeded;
    public float Width;
    public float Volume;
    public bool SyncOn;
    public bool UseGamePackets;
    public bool RequireSolar;
    public string SyncText;
}

/// <summary>TV tab hosted inside the unified SotfCore F6 panel (v2.0: multi-TV blueprints + game-packet sync).</summary>
public static class SotfWoodTvUi
{
    public const string PageId = "tv";

    private static bool _registered;
    private static bool _built;
    private static SLabelOptions _tvTargetLbl, _status, _sync, _title, _time;
    private static SSliderOptions _seek, _volume, _size;
    private static STextboxOptions _url;
    private static SBgButtonOptions _pauseBtn, _loopBtn, _syncBtn, _syncModeBtn, _solarBtn, _nextBtn, _voteSkipBtn, _cycleTvBtn;
    private static TvUiState _shown = new();
    private static bool _updating;
    private static float _seekHoldUntil;

    public static bool IsOpen => Core.IsMenuOpen && string.Equals(Core.ActivePageId, PageId, StringComparison.OrdinalIgnoreCase);

    public static void Register(SotfWoodTvMod mod)
    {
        if (_registered) return;
        _registered = true;
        Core.AddPage(
            PageId,
            "TV xem chung",
            root => Build(root, mod),
            onOpen: mod.RefreshUiFromCore,
            onTickOpen: mod.RefreshUiFromCore,
            order: 10);
    }

    private static void Build(SContainerOptions root, SotfWoodTvMod mod)
    {
        if (_built) return;
        _built = true;

        string pasteKey = mod.PastePlayHotkey?.KeyLabel ?? "F7";

        _tvTargetLbl = CoreUi.Label("TV đang chọn: Chưa xây TV (mở sách B → TV & RẠP hoặc bấm F7 đặt nhanh)", 13, Color.white, 26).MWidth(0).PWidth(0).FlexWidth(1);
        _cycleTvBtn = CoreUi.Button("Đổi TV (0)", CoreUi.Blue, mod.CycleSelectedTvFromUi, 26, fixedWidth: 112, fontSize: 12);
        root.Add(CoreUi.Row(26, _tvTargetLbl, _cycleTvBtn));

        _status = CoreUi.Label($"Mở sách B → TV & RẠP để xây TV, nhìn vào TV bấm E điều khiển, hoặc copy link rồi bấm {pasteKey}.", 12, new Color(0.82f, 0.91f, 1f), 18);
        _sync = CoreUi.Label("", 12, new Color(0.75f, 0.85f, 0.80f), 16);
        root.Add(CoreUi.Card(46, _status, _sync));

        // Now playing
        _title = CoreUi.Label("Chưa phát video nào", 14, Color.white, 19).MWidth(0).PWidth(0).FlexWidth(1);
        if (_title.TextObject != null) _title.TextObject.overflowMode = TextOverflowModes.Ellipsis;
        _title.Wrap(false);
        _time = CoreUi.Label("--:-- / --:--", 12, CoreUi.TextMuted, 19).MWidth(116).PWidth(116).FlexWidth(0);
        if (_time.TextObject != null) _time.TextObject.alignment = TextAlignmentOptions.MidlineRight;
        _seek = SSlider.Options(SSliderOptions.VisibilityMask.None).Range(0f, 1f).Value(0f).Size(height: 24)
            .Notify((Action<float>)(v =>
            {
                if (_updating) return;
                _seekHoldUntil = Time.unscaledTime + 0.5f;
                mod.SeekToFractionFromUi(v);
            }));
        root.Add(CoreUi.Card(58, CoreUi.Row(19, _title, _time), _seek));

        _pauseBtn = CoreUi.Button("Phát / Tạm dừng", CoreUi.Green, mod.TogglePauseFromUi, 30, flex: 1.5f, fontSize: 13);
        root.Add(CoreUi.Row(30,
            CoreUi.Button("-60s", CoreUi.Neutral, () => mod.SeekByFromUi(-60f), 30, fontSize: 12),
            CoreUi.Button("-10s", CoreUi.Neutral, () => mod.SeekByFromUi(-10f), 30, fontSize: 12),
            _pauseBtn,
            CoreUi.Button("+10s", CoreUi.Neutral, () => mod.SeekByFromUi(10f), 30, fontSize: 12),
            CoreUi.Button("+60s", CoreUi.Neutral, () => mod.SeekByFromUi(60f), 30, fontSize: 12),
            CoreUi.Button("Từ đầu", CoreUi.Neutral, mod.ReplayFromUi, 30, fontSize: 12)));

        // Link & shared playlist
        _url = STextbox.HideLabel(true).Placeholder("Dán link YouTube (Ctrl+V) hoặc đường dẫn file .mp4...").Value("").Size(height: 30);
        if (_url.InputTextObject != null) _url.InputTextObject.fontSize = 14;
        if (_url.PlaceholderObject != null) _url.PlaceholderObject.fontSize = 13;
        root.Add(_url);

        _nextBtn = CoreUi.Button("Bài kế (0)", CoreUi.Neutral, mod.PlayNextFromUi, 32, flex: 0.9f, fontSize: 12);
        _voteSkipBtn = CoreUi.Button("Bỏ phiếu qua (0/1)", CoreUi.Neutral, mod.VoteSkipFromUi, 32, flex: 1.1f, fontSize: 12);
        root.Add(CoreUi.Row(32,
            CoreUi.Button("Dán & Phát", CoreUi.Green, () => { if (mod.Play(PasteLink(), moveToView: false)) Close(); }, 32, flex: 1.15f, fontSize: 13),
            CoreUi.Button("Phát ô trên", CoreUi.Blue, () => { if (mod.Play(TypedLink(), moveToView: false)) Close(); }, 32, flex: 1.05f, fontSize: 13),
            CoreUi.Button("+ Hàng chờ", CoreUi.Blue, () => mod.EnqueueFromUi(TypedLink() != "" ? TypedLink() : PasteLink()), 32, flex: 0.95f, fontSize: 12),
            _nextBtn,
            _voteSkipBtn));

        // Sound and size (size applies to floating fallback TV)
        _volume = CoreUi.Slider("Âm lượng", 0f, 1f, 0.01f, "0%", mod.SetVolumeFromUi, () => _updating);
        _size = CoreUi.Slider("Bề rộng TV nhanh (m)", 0.4f, 12f, 0.1f, "0.0", mod.SetSizeFromUi, () => _updating);
        root.Add(_volume);
        root.Add(_size);

        // Placement (for legacy floating TV; built blueprint TVs stay fixed where built)
        root.Add(CoreUi.Section("CĂN CHỈNH TV ĐẶT NHANH (TV BLUEPRINT CỐ ĐỊNH TẠI CHỖ XÂY)"));
        root.Add(CoreUi.Row(28,
            CoreUi.Button("← Trái", CoreUi.Neutral, () => mod.NudgeFromUi(-0.1f, 0f, 0f), 28, fontSize: 12),
            CoreUi.Button("→ Phải", CoreUi.Neutral, () => mod.NudgeFromUi(0.1f, 0f, 0f), 28, fontSize: 12),
            CoreUi.Button("↑ Lên", CoreUi.Neutral, () => mod.NudgeFromUi(0f, 0.1f, 0f), 28, fontSize: 12),
            CoreUi.Button("↓ Xuống", CoreUi.Neutral, () => mod.NudgeFromUi(0f, -0.1f, 0f), 28, fontSize: 12),
            CoreUi.Button("Dời tới đây", CoreUi.Blue, mod.MoveHereFromUi, 28, flex: 1.4f, fontSize: 12),
            CoreUi.Button("Xoay -5°", CoreUi.Neutral, () => mod.RotateFromUi(-5f), 28, fontSize: 12),
            CoreUi.Button("Xoay +5°", CoreUi.Neutral, () => mod.RotateFromUi(5f), 28, fontSize: 12)));

        // Co-op sync & options
        root.Add(CoreUi.Section("ĐỒNG BỘ CO-OP (GÓI TIN GAME HOẶC NTFY DỰ PHÒNG)"));
        _syncBtn = CoreUi.Button("Xem chung", CoreUi.Neutral, mod.ToggleSyncFromUi, 28, flex: 1.1f, fontSize: 12);
        _syncModeBtn = CoreUi.Button("Kênh: Gói tin game", CoreUi.Blue, mod.ToggleSyncModeFromUi, 28, flex: 1.4f, fontSize: 12);
        root.Add(CoreUi.Row(28,
            _syncBtn,
            _syncModeBtn,
            CoreUi.Button("Lấy TV", CoreUi.Neutral, mod.RequestSyncFromUi, 28, flex: 0.75f, fontSize: 12),
            CoreUi.Button("Chép mã", CoreUi.Neutral, mod.CopyRoomFromUi, 28, flex: 0.75f, fontSize: 12),
            CoreUi.Button("Dán mã", CoreUi.Neutral, mod.PasteRoomFromUi, 28, flex: 0.75f, fontSize: 12)));

        _loopBtn = CoreUi.Button("Lặp", CoreUi.Neutral, mod.ToggleLoopFromUi, 28, fontSize: 12);
        _solarBtn = CoreUi.Button("Điện mặt trời: TẮT", CoreUi.Neutral, mod.ToggleSolarPowerFromUi, 28, flex: 1.3f, fontSize: 12);
        root.Add(CoreUi.Row(28,
            _loopBtn,
            _solarBtn,
            CoreUi.Button("Dừng phát", CoreUi.Orange, mod.StopFromUi, 28, fontSize: 12),
            CoreUi.Button("Xóa TV nhanh", CoreUi.Red, mod.RemoveFromUi, 28, fontSize: 12),
            CoreUi.Button("Đóng", CoreUi.Neutral, Close, 28, flex: 0.7f, fontSize: 12)));
    }

    public static void Close() => Core.CloseMenu();

    public static void SetStatus(string text) => _status?.Text(text);

    public static void Refresh(TvUiState s)
    {
        if (!_built) return;
        var old = _shown;
        _shown = s;

        if (s.ActiveTvLabel != old.ActiveTvLabel || s.NearbySpeakerCount != old.NearbySpeakerCount)
        {
            string spk = s.NearbySpeakerCount > 0 ? $"  <color=#75dc94>(+{s.NearbySpeakerCount} loa ngoài)</color>" : "";
            _tvTargetLbl.Text($"<b>{s.ActiveTvLabel}</b>{spk}");
        }
        if (s.BuiltTvCount != old.BuiltTvCount || old.Title == null)
            _cycleTvBtn.Text($"Đổi TV ({s.BuiltTvCount})");

        if (s.Title != old.Title) _title.Text($"<noparse>{s.Title}</noparse>");
        if (s.SyncText != old.SyncText) _sync.Text(s.SyncText);

        var time = $"{FormatTime(s.PositionMs)} / {(s.DurationMs > 0 ? FormatTime(s.DurationMs) : "--:--")}";
        if (time != $"{FormatTime(old.PositionMs)} / {(old.DurationMs > 0 ? FormatTime(old.DurationMs) : "--:--")}") _time.Text(time);

        if (s.Playing != old.Playing || old.Title == null)
        {
            _pauseBtn.Text(s.Playing ? "Tạm dừng" : "Phát tiếp");
            CoreUi.Paint(_pauseBtn, s.Playing ? CoreUi.Neutral : CoreUi.Green);
        }
        if (s.Loop != old.Loop || old.Title == null)
        {
            _loopBtn.Text(s.Loop ? "Lặp: BẬT" : "Lặp: TẮT");
            CoreUi.Paint(_loopBtn, s.Loop ? CoreUi.Green : CoreUi.Neutral);
        }
        if (s.SyncOn != old.SyncOn || old.Title == null)
        {
            _syncBtn.Text(s.SyncOn ? "Xem chung: BẬT" : "Xem chung: TẮT");
            CoreUi.Paint(_syncBtn, s.SyncOn ? CoreUi.Green : CoreUi.Neutral);
        }
        if (s.UseGamePackets != old.UseGamePackets || old.Title == null)
        {
            _syncModeBtn.Text(s.UseGamePackets ? "Kênh: Gói tin game" : "Kênh: ntfy (mã phòng)");
            CoreUi.Paint(_syncModeBtn, s.UseGamePackets ? CoreUi.Blue : CoreUi.Orange);
        }
        if (s.RequireSolar != old.RequireSolar || old.Title == null)
        {
            _solarBtn.Text(s.RequireSolar ? "Điện mặt trời: BẬT" : "Điện mặt trời: TẮT");
            CoreUi.Paint(_solarBtn, s.RequireSolar ? CoreUi.Green : CoreUi.Neutral);
        }
        if (s.QueueCount != old.QueueCount || old.Title == null) _nextBtn.Text($"Bài kế ({s.QueueCount})");
        if (s.SkipVotes != old.SkipVotes || s.SkipVotesNeeded != old.SkipVotesNeeded || old.Title == null)
            _voteSkipBtn.Text($"Bỏ phiếu ({s.SkipVotes}/{s.SkipVotesNeeded})");

        _updating = true;
        try
        {
            if (s.Volume != old.Volume) _volume.Value(s.Volume);
            if (s.Width != old.Width) _size.Value(s.Width);
            if (Time.unscaledTime > _seekHoldUntil && _seek.SliderObject != null)
                _seek.SliderObject.SetValueWithoutNotify(s.DurationMs > 0 ? (float)(s.PositionMs / s.DurationMs) : 0f);
        }
        finally
        {
            _updating = false;
        }
    }

    private static string FormatTime(double ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0.0, ms));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    private static string TypedLink() => (_url?.InputFieldObject != null ? _url.InputFieldObject.text : "") ?? "";

    private static string PasteLink()
    {
        var clip = GUIUtility.systemCopyBuffer ?? "";
        if (_url?.InputFieldObject != null && MediaSource.TryNormalize(clip, out var link, out _))
            _url.InputFieldObject.text = link;
        return clip;
    }
}
