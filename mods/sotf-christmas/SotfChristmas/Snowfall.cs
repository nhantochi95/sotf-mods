using RedLoader;
using TheForest.Utils;
using TheForest.World;
using UnityEngine;

namespace SotfChristmas;

/// <summary>Snowfall that follows the camera: a stripped copy of the game's own snow particles.</summary>
public sealed class Snowfall
{
    private const float CheckInterval = 0.5f;

    private GameObject _root;
    private readonly List<ParticleSystem> _systems = new();
    private float _timer;
    private bool _emitting;
    private bool _failed;

    public int ParticleCount => _root == null ? 0 : _systems.Sum(p => p.particleCount);
    public bool Emitting => _emitting;

    public void Update(bool wanted, float dt)
    {
        if (!wanted) { if (_root != null) Destroy(); return; }
        var cam = LocalPlayer.MainCamTr;
        if (cam == null || _failed) return;
        if (_root == null && !Create()) return;

        _root.transform.position = cam.position;
        _timer -= dt;
        if (_timer > 0f) return;
        _timer = CheckInterval;
        SetEmitting(!LocalPlayer.IsInCaves && !GameIsRaining() && !HasRoof(cam.position));
    }

    public void Destroy()
    {
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null;
        _systems.Clear();
        _emitting = false;
        _failed = false;
        _timer = 0f;
    }

    /// <summary>The game's own rain or snow takes over, so the two never add up.</summary>
    private static bool GameIsRaining() => WeatherSystem.Instance != null && WeatherSystem.Instance.IsRaining;

    private static bool HasRoof(Vector3 eye) =>
        Physics.Raycast(eye + Vector3.up * 0.5f, Vector3.up, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    private void SetEmitting(bool on)
    {
        if (on == _emitting) return;
        _emitting = on;
        foreach (var p in _systems)
        {
            if (on) p.Play(false);
            else p.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private bool Create()
    {
        var types = WeatherSystem.GetRainTypes();
        var source = types == null || types.SnowMedium == null ? null : types.SnowMedium.gameObject;
        if (source == null) return false; // not spawned yet, try again

        // Copied under an inactive parent so none of the copied scripts ever start
        var root = new GameObject("SotfChristmas_Snowfall");
        root.SetActive(false);
        var copy = UnityEngine.Object.Instantiate(source, root.transform);
        copy.transform.localPosition = source.transform.localPosition;
        foreach (var c in copy.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var p in copy.GetComponentsInChildren<ParticleSystem>(true))
        {
            p.gameObject.SetActive(true);
            _systems.Add(p);
        }
        copy.SetActive(true);
        _root = root;
        if (_systems.Count == 0)
        {
            RLog.Warning("[SotfChristmas] The game's snow has no particle system; no falling snow.");
            Destroy();
            _failed = true;
            return false;
        }
        root.SetActive(true);
        foreach (var p in _systems) p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        RLog.Msg($"[SotfChristmas] Snowfall ready ({_systems.Count} particle systems).");
        return true;
    }
}
