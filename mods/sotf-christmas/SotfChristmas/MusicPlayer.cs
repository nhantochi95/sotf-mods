using FMODCustom;
using RedLoader;
using SonsSdk;
using UnityEngine;

namespace SotfChristmas;

/// <summary>Quiet background music: the user's own files, or the built-in music box carols.</summary>
public sealed class MusicPlayer
{
    private static readonly string[] Extensions = { ".mp3", ".ogg", ".wav", ".flac" };

    private readonly string _folder;
    private readonly string _carols;
    private Task _rendering;
    private List<string> _playlist = new();
    private int _next;
    private int _failures;
    private Sound _sound;
    private Channel _channel;
    private float _timer;
    private bool _paused;

    public MusicPlayer(string dataFolder)
    {
        _folder = Path.Combine(dataFolder, "music");
        _carols = Path.Combine(dataFolder, "carols_v1.wav");
    }

    public string Folder => _folder;
    public bool IsPlaying => _channel != null;

    public void Update(bool wanted, float dt)
    {
        if (!wanted) { if (_channel != null || _playlist.Count > 0) Stop(); return; }
        _timer -= dt;
        if (_timer > 0f) return;
        _timer = 0.5f;

        if (_channel != null)
        {
            _channel.isPlaying(out var playing);
            if (playing) { ApplyVolume(); return; }
            Release();
        }
        PlayNext();
    }

    public void ApplyVolume()
    {
        if (_channel == null) return;
        bool paused = Time.timeScale == 0f;
        if (paused != _paused) { _paused = paused; _channel.setPaused(paused); }
        _channel.setVolume(Mathf.Clamp01(Config.MusicVolume.Value) * SoundTools.MasterVolume * SoundTools.MusicVolume);
    }

    public void Stop()
    {
        Release();
        _playlist.Clear();
        _next = 0;
        _failures = 0;
        _timer = 0f;
    }

    private void PlayNext()
    {
        if (_next >= _playlist.Count && !FillPlaylist()) return;
        if (_failures > 0 && _failures >= _playlist.Count) return; // nothing here can be played; toggling music tries again

        var file = _playlist[_next++];
        var core = SoundTools.CoreSystem.Value;
        var result = core.createSound(file, MODE._2D | MODE.CREATESTREAM | MODE.LOOP_OFF, out var sound);
        if (result != RESULT.OK)
        {
            _failures++;
            RLog.Warning($"[SotfChristmas] Cannot play {Path.GetFileName(file)}: {result}");
            return;
        }
        core.getMasterChannelGroup(out var group);
        result = core.playSound(sound, group, true, out var channel);
        if (result != RESULT.OK) { sound.release(); _failures++; return; }
        _failures = 0;
        _sound = sound;
        _channel = channel;
        _paused = false;
        ApplyVolume();
        if (!_paused) _channel.setPaused(false);
        RLog.Msg($"[SotfChristmas] Music: {Path.GetFileName(file)}");
    }

    private bool FillPlaylist()
    {
        _next = 0;
        Directory.CreateDirectory(_folder);
        _playlist = Directory.EnumerateFiles(_folder).Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f).ToList();
        if (_playlist.Count > 0) return true;
        if (!File.Exists(_carols))
        {
            _rendering ??= Task.Run(() =>
            {
                try { CarolSynth.Render(_carols); }
                catch (Exception ex) { RLog.Error($"[SotfChristmas] Cannot make the carols: {ex.Message}"); }
            });
            return false; // ready in a moment
        }
        _playlist.Add(_carols);
        return true;
    }

    private void Release()
    {
        if (_channel != null) { try { _channel.stop(); } catch { } _channel = null; }
        if (_sound != null) { try { _sound.release(); } catch { } _sound = null; }
    }
}
