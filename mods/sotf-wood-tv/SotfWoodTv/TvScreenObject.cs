using System.Runtime.InteropServices;
using FMODCustom;
using RedLoader;
using SonsSdk;
using UnityEngine;

namespace SotfWoodTv;

/// <summary>
/// Manages the physical in-world TV GameObject (bezel + screen Quad + RGBA32 Texture2D)
/// and its 3D spatial FMOD audio channel. All methods must run on Unity main thread.
/// Uses pinned IntPtr UploadFrame -> ZERO per-frame IL2CPP heap allocations.
/// </summary>
public sealed class TvScreenObject
{
    public GameObject Root { get; private set; }
    public GameObject ScreenQuad { get; private set; }
    public GameObject BezelCube { get; private set; }
    public Texture2D VideoTexture { get; private set; }
    public Material ScreenMaterial { get; private set; }
    private Material _bezelMaterial;
    private Renderer _screenRenderer;
    private Renderer _externalRenderer;
    private Material _externalIdleMaterial;
    private Transform _audioAnchor;

    public bool IsAttachedToBlueprint => _externalRenderer != null;
    public float WidthMeters { get; private set; } = 2.2f;
    public float Volume { get; private set; } = 0.75f;
    public float MinAudioDist { get; private set; } = 4.0f;
    public float MaxAudioDist { get; private set; } = 35.0f;
    public bool IsPaused { get; private set; }

    private Sound _fmodSound;
    private Channel _fmodChannel;
    private bool _hasAudio;
    private int _texW;
    private int _texH;
    private double _fallbackStartTime;
    private double _fallbackPausedElapsed;

    public bool Exists => Root != null || _externalRenderer != null;

    /// <summary>False when no camera sees the screen, so uploading frames would be wasted work.</summary>
    public bool IsVisible => (_externalRenderer ?? _screenRenderer) is { } r && r.isVisible;

    /// <summary>Binds this single video decoder/audio player onto a built blueprint TV's screen quad.</summary>
    public void AttachToBlueprintScreen(GameObject screenQuad, Renderer screenRenderer, Material idleMaterial, Transform audioAnchor, float widthMeters)
    {
        if (screenQuad == null || screenRenderer == null) return;
        if (_externalRenderer != null && _externalRenderer.Pointer == screenRenderer.Pointer)
        {
            if (ScreenMaterial != null) _externalRenderer.sharedMaterial = ScreenMaterial;
            return;
        }

        DetachBlueprintScreen();
        if (Root != null)
        {
            UnityEngine.Object.Destroy(Root);
            Root = null;
            ScreenQuad = null;
            BezelCube = null;
            _screenRenderer = null;
        }

        _externalRenderer = screenRenderer;
        _externalIdleMaterial = idleMaterial;
        _audioAnchor = audioAnchor != null ? audioAnchor : screenQuad.transform;
        WidthMeters = widthMeters;

        if (ScreenMaterial == null) ScreenMaterial = CreateScreenMaterial();
        if (ScreenMaterial != null)
        {
            ScreenMaterial.hideFlags = HideFlags.DontUnloadUnusedAsset;
            SetIdleScreenBlack();
            _externalRenderer.sharedMaterial = ScreenMaterial;
        }
        UpdateAudioPosition();
    }

    public void DetachBlueprintScreen()
    {
        if (_externalRenderer != null && _externalIdleMaterial != null)
        {
            try { _externalRenderer.sharedMaterial = _externalIdleMaterial; } catch { }
        }
        _externalRenderer = null;
        _externalIdleMaterial = null;
        _audioAnchor = null;
    }

    public bool IsPlayingAudio
    {
        get
        {
            if (!_hasAudio || _fmodChannel == null) return false;
            try
            {
                _fmodChannel.isPlaying(out var playing);
                return playing;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryGetPlacement(out Vector3 position, out Vector3 faceForward)
    {
        if (_audioAnchor != null)
        {
            position = _audioAnchor.position;
            faceForward = _audioAnchor.forward;
            return true;
        }
        if (Root == null)
        {
            position = Vector3.zero;
            faceForward = Vector3.forward;
            return false;
        }

        position = Root.transform.position;
        faceForward = -Root.transform.forward;
        return true;
    }

    public void EnsureCreated(Vector3 centerPos, Vector3 faceForward, float widthMeters)
    {
        DetachBlueprintScreen();
        WidthMeters = Mathf.Clamp(widthMeters, 0.4f, 12.0f);

        if (Root == null)
        {
            Root = new GameObject("SotfWoodTv_Root");
            UnityEngine.Object.DontDestroyOnLoad(Root);

            // Sleek matte dark bezel behind the screen
            BezelCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            BezelCube.name = "SotfWoodTv_Bezel";
            RemoveCollider(BezelCube);
            BezelCube.transform.SetParent(Root.transform, false);
            var bezelRend = BezelCube.GetComponent<Renderer>();
            if (bezelRend != null)
            {
                _bezelMaterial = CreateSolidMaterial(new Color(0.06f, 0.06f, 0.07f, 1f));
                if (_bezelMaterial != null) bezelRend.material = _bezelMaterial;
            }

            // Screen Quad: in Unity, Quad's visible front face points along local -Z
            ScreenQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ScreenQuad.name = "SotfWoodTv_Screen";
            RemoveCollider(ScreenQuad);
            ScreenQuad.transform.SetParent(Root.transform, false);
            var screenRend = ScreenQuad.GetComponent<Renderer>();
            _screenRenderer = screenRend;
            if (screenRend != null)
            {
                ScreenMaterial = CreateScreenMaterial();
                if (ScreenMaterial != null)
                {
                    SetIdleScreenBlack();
                    screenRend.material = ScreenMaterial;
                }
            }
        }

        // Align TV so its visible face (-Z of Quad) points directly toward faceForward (toward the viewer)
        var horiz = faceForward.normalized;
        if (horiz.sqrMagnitude < 0.0001f)
            horiz = Vector3.forward;

        Root.transform.position = centerPos;
        Root.transform.rotation = Quaternion.LookRotation(-horiz, Vector3.up);
        ApplySize(WidthMeters);
    }

    public void ApplySize(float widthMeters)
    {
        WidthMeters = Mathf.Clamp(widthMeters, 0.4f, 12.0f);
        if (Root == null) return;

        float h = WidthMeters * 9f / 16f;
        float bezelPad = Mathf.Clamp(WidthMeters * 0.032f, 0.035f, 0.14f);
        float bezelDepth = 0.045f;

        if (ScreenQuad != null)
        {
            ScreenQuad.transform.localPosition = new Vector3(0f, 0f, -0.026f);
            ScreenQuad.transform.localRotation = Quaternion.identity;
            ScreenQuad.transform.localScale = new Vector3(WidthMeters, h, 1f);
        }

        if (BezelCube != null)
        {
            BezelCube.transform.localPosition = Vector3.zero;
            BezelCube.transform.localRotation = Quaternion.identity;
            BezelCube.transform.localScale = new Vector3(WidthMeters + bezelPad * 2f, h + bezelPad * 2f, bezelDepth);
        }
    }

    public void Nudge(Vector3 worldOffset)
    {
        if (Root == null) return;
        Root.transform.position += worldOffset;
        UpdateAudioPosition();
    }

    public void RotateYaw(float degrees)
    {
        if (Root == null) return;
        Root.transform.Rotate(Vector3.up, degrees, Space.World);
    }

    public void PrepareTexture(int width, int height)
    {
        if (VideoTexture == null || _texW != width || _texH != height)
        {
            if (VideoTexture != null)
            {
                UnityEngine.Object.Destroy(VideoTexture);
                VideoTexture = null;
            }

            _texW = width;
            _texH = height;
            VideoTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            VideoTexture.filterMode = FilterMode.Bilinear;
            VideoTexture.wrapMode = TextureWrapMode.Clamp;
            VideoTexture.hideFlags = HideFlags.DontUnloadUnusedAsset;

        }

        // Never show the last frame of the previous video
        var black = new byte[width * height * FrameDecoder.BytesPerPixel];
        for (int i = 3; i < black.Length; i += 4) black[i] = 255;
        UploadBytesPinned(VideoTexture, black);

        // Always re-bind texture, renderer material & brightness (SetIdleScreenBlack clears them while loading/stopped)
        if (ScreenMaterial == null) ScreenMaterial = CreateScreenMaterial();
        if (ScreenMaterial != null)
        {
            ScreenMaterial.hideFlags = HideFlags.DontUnloadUnusedAsset;
            BindTextureToMaterial(ScreenMaterial, VideoTexture, Config.EmissionStrength.Value);
            if (_externalRenderer != null) _externalRenderer.sharedMaterial = ScreenMaterial;
            else if (_screenRenderer != null) _screenRenderer.sharedMaterial = ScreenMaterial;
        }
    }

    public void UploadFrame(byte[] bytes)
    {
        if (VideoTexture == null || bytes == null)
            return;

        if (bytes.Length != _texW * _texH * FrameDecoder.BytesPerPixel)
            return;

        UploadBytesPinned(VideoTexture, bytes);
    }

    private static void UploadBytesPinned(Texture2D tex, byte[] bytes)
    {
        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            tex.LoadRawTextureData(handle.AddrOfPinnedObject(), bytes.Length);
            tex.Apply(false, false);
        }
        finally
        {
            handle.Free();
        }
    }

    public void SetIdleScreenBlack()
    {
        if (ScreenMaterial == null) return;
        var dark = new Color(0.03f, 0.03f, 0.04f, 1f);
        if (ScreenMaterial.HasProperty("_UnlitColorMap")) ScreenMaterial.SetTexture("_UnlitColorMap", null);
        if (ScreenMaterial.HasProperty("_UnlitColor")) ScreenMaterial.SetColor("_UnlitColor", dark);
        if (ScreenMaterial.HasProperty("_BaseColorMap")) ScreenMaterial.SetTexture("_BaseColorMap", null);
        if (ScreenMaterial.HasProperty("_BaseColor")) ScreenMaterial.SetColor("_BaseColor", dark);
        if (ScreenMaterial.HasProperty("_MainTex")) ScreenMaterial.SetTexture("_MainTex", null);
        if (ScreenMaterial.HasProperty("_Color")) ScreenMaterial.SetColor("_Color", dark);
        if (ScreenMaterial.HasProperty("_EmissiveColorMap")) ScreenMaterial.SetTexture("_EmissiveColorMap", null);
        if (ScreenMaterial.HasProperty("_EmissiveColor")) ScreenMaterial.SetColor("_EmissiveColor", Color.black);
    }

    public void SeekAudioMs(double ms)
    {
        if (ms < 0) ms = 0;
        if (_hasAudio && _fmodChannel != null)
        {
            try { _fmodChannel.setPosition((uint)ms, TIMEUNIT.MS); } catch { }
        }
        _fallbackStartTime = Time.realtimeSinceStartupAsDouble - (ms / 1000.0);
        _fallbackPausedElapsed = ms;
    }

    public void StartAudio3D(string audioPath, float volume, float minDist, float maxDist, double initialOffsetMs = 0.0, bool startPaused = false)
    {
        // IMPORTANT: darkenScreen=false so we NEVER wipe VideoTexture bound by PrepareTexture!
        StopAudio(darkenScreen: false);

        Volume = Mathf.Clamp01(volume);
        MinAudioDist = Mathf.Max(0.5f, minDist);
        MaxAudioDist = Mathf.Max(MinAudioDist + 1f, maxDist);
        IsPaused = startPaused;
        _fallbackStartTime = Time.realtimeSinceStartupAsDouble - (Math.Max(0.0, initialOffsetMs) / 1000.0);
        _fallbackPausedElapsed = Math.Max(0.0, initialOffsetMs);

        if (string.IsNullOrWhiteSpace(audioPath) || !File.Exists(audioPath))
        {
            _hasAudio = false;
            return;
        }

        try
        {
            var core = SoundTools.CoreSystem.Value;
            var res = core.createSound(audioPath, MODE._3D | MODE._3D_WORLDRELATIVE | MODE.CREATESTREAM, out var sound);
            if (res != FMODCustom.RESULT.OK || sound == null)
            {
                RLog.Warning($"[SotfWoodTv] FMOD createSound failed: {res}");
                _hasAudio = false;
                return;
            }

            core.getMasterChannelGroup(out var masterGroup);
            // Start paused first so we configure 3D position, distance, volume, and seek BEFORE unpausing (zero audio blip!)
            res = core.playSound(sound, masterGroup, true, out var channel);
            if (res != FMODCustom.RESULT.OK || channel == null)
            {
                RLog.Warning($"[SotfWoodTv] FMOD playSound failed: {res}");
                try { sound.release(); } catch { }
                _hasAudio = false;
                return;
            }

            _fmodSound = sound;
            _fmodChannel = channel;
            _hasAudio = true;

            if (initialOffsetMs >= 200.0)
            {
                try { _fmodChannel.setPosition((uint)initialOffsetMs, TIMEUNIT.MS); } catch { }
            }

            UpdateAudioPosition();
            _fmodChannel.set3DMinMaxDistance(MinAudioDist, MaxAudioDist);
            ApplyEffectiveVolume();

            if (!startPaused)
                _fmodChannel.setPaused(false);
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] Audio init error: {ex.Message}");
            _hasAudio = false;
        }
    }

    public double GetPlaybackTimeMs()
    {
        if (_hasAudio && _fmodChannel != null)
        {
            try
            {
                _fmodChannel.isPlaying(out var playing);
                if (playing)
                {
                    _fmodChannel.getPosition(out var ms, TIMEUNIT.MS);
                    return ms;
                }
            }
            catch { }
        }

        if (IsPaused)
            return _fallbackPausedElapsed;

        return (Time.realtimeSinceStartupAsDouble - _fallbackStartTime) * 1000.0;
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused) return;
        IsPaused = paused;

        if (paused)
        {
            _fallbackPausedElapsed = (Time.realtimeSinceStartupAsDouble - _fallbackStartTime) * 1000.0;
        }
        else
        {
            _fallbackStartTime = Time.realtimeSinceStartupAsDouble - (_fallbackPausedElapsed / 1000.0);
        }

        if (_hasAudio && _fmodChannel != null)
        {
            try { _fmodChannel.setPaused(paused); } catch { }
        }
    }

    public void SetVolume(float vol)
    {
        Volume = Mathf.Clamp01(vol);
        ApplyEffectiveVolume();
    }

    public void SetAudioDistance(float minDist, float maxDist)
    {
        MinAudioDist = Mathf.Max(0.5f, minDist);
        MaxAudioDist = Mathf.Max(MinAudioDist + 1f, maxDist);
        if (_hasAudio && _fmodChannel != null)
        {
            try { _fmodChannel.set3DMinMaxDistance(MinAudioDist, MaxAudioDist); } catch { }
        }
    }

    public void UpdateAudioPosition()
    {
        var anchor = _audioAnchor != null ? _audioAnchor : (Root != null ? Root.transform : null);
        if (!_hasAudio || _fmodChannel == null || anchor == null) return;
        try
        {
            var ch = _fmodChannel;
            // Zero velocity to prevent Doppler pitch shifting
            SoundTools.SetPosition(ref ch, Audio3dAttributes.FromPosition(anchor.position));
            ApplyEffectiveVolume();
        }
        catch { }
    }

    public void StopAudio(bool darkenScreen = true)
    {
        IsPaused = false;
        _hasAudio = false;

        if (_fmodChannel != null)
        {
            try { _fmodChannel.stop(); } catch { }
            _fmodChannel = null;
        }

        if (_fmodSound != null)
        {
            try { _fmodSound.release(); } catch { }
            _fmodSound = null;
        }

        if (darkenScreen)
            SetIdleScreenBlack();
    }

    public void DestroyAll()
    {
        DetachBlueprintScreen();
        StopAudio(darkenScreen: false);

        if (VideoTexture != null)
        {
            try { UnityEngine.Object.Destroy(VideoTexture); } catch { }
            VideoTexture = null;
        }

        if (ScreenMaterial != null)
        {
            try { UnityEngine.Object.Destroy(ScreenMaterial); } catch { }
            ScreenMaterial = null;
        }

        if (_bezelMaterial != null)
        {
            try { UnityEngine.Object.Destroy(_bezelMaterial); } catch { }
            _bezelMaterial = null;
        }

        if (Root != null)
        {
            try { UnityEngine.Object.Destroy(Root); } catch { }
            Root = null;
            ScreenQuad = null;
            BezelCube = null;
            _screenRenderer = null;
        }
    }

    private void ApplyEffectiveVolume()
    {
        if (!_hasAudio || _fmodChannel == null) return;
        try
        {
            float master = SoundTools.MasterVolume > 0f ? SoundTools.MasterVolume : 1f;
            _fmodChannel.setVolume(Mathf.Clamp01(Volume * master));
        }
        catch { }
    }

    private static void RemoveCollider(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col != null)
            UnityEngine.Object.Destroy(col);
    }

    private static Material CreateScreenMaterial()
    {
        string[] candidates =
        {
            "HDRP/Unlit",
            "Unlit/Texture",
            "HDRP/Lit",
            "Standard"
        };

        foreach (var name in candidates)
        {
            var shader = Shader.Find(name);
            if (shader != null)
            {
                RLog.Msg($"[SotfWoodTv] Using screen shader: {name}");
                return new Material(shader);
            }
        }

        return null;
    }

    private static Material CreateSolidMaterial(Color color)
    {
        string[] candidates = { "HDRP/Lit", "HDRP/Unlit", "Unlit/Color", "Standard" };
        foreach (var name in candidates)
        {
            var shader = Shader.Find(name);
            if (shader == null) continue;
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }
        return null;
    }

    private static void BindTextureToMaterial(Material mat, Texture2D tex, float emission)
    {
        if (mat == null || tex == null) return;

        if (mat.HasProperty("_UnlitColorMap")) mat.SetTexture("_UnlitColorMap", tex);
        if (mat.HasProperty("_UnlitColor")) mat.SetColor("_UnlitColor", Color.white * emission);
        if (mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        mat.mainTexture = tex;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_EmissiveColorMap"))
        {
            mat.SetTexture("_EmissiveColorMap", tex);
            if (mat.HasProperty("_EmissiveColor"))
                mat.SetColor("_EmissiveColor", Color.white * emission);
        }
    }
}
