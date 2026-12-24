using RedLoader;
using TheForest;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SotfCore;

public sealed class CoreHotkeyHandle
{
    public string Id { get; }
    public string Label { get; }
    public KeyCode DefaultKey { get; }
    public bool AllowWhenMenuOpen { get; }
    internal ConfigEntry<string> Entry { get; }
    internal Action Callback { get; }
    internal Func<bool>? CanFire { get; }

    public KeyCode Key { get; internal set; }
    public string? ConflictWith { get; internal set; }

    internal CoreHotkeyHandle(
        string id,
        string label,
        KeyCode defaultKey,
        ConfigEntry<string> entry,
        Action callback,
        bool allowWhenMenuOpen,
        Func<bool>? canFire)
    {
        Id = id;
        Label = label;
        DefaultKey = defaultKey;
        Entry = entry;
        Callback = callback;
        AllowWhenMenuOpen = allowWhenMenuOpen;
        CanFire = canFire;
        Key = CoreHotkeys.ParseKey(entry.Value, defaultKey);
    }

    public void SetKey(KeyCode key) => CoreHotkeys.SetKey(this, key);

    public void Reset() => CoreHotkeys.SetKey(this, DefaultKey);

    public string KeyLabel => CoreHotkeys.FormatKey(Key);
}

/// <summary>
/// Central hotkey registry stored in UserData/SotfCore.cfg with conflict detection,
/// live in-menu rebinding, and automatic suppression while typing or in the debug console.
/// </summary>
public static class CoreHotkeys
{
    private static readonly List<CoreHotkeyHandle> _handles = new();
    private static readonly KeyCode[] RebindableKeys = BuildRebindableKeys();

    private static ConfigCategory? _category;
    private static CoreHotkeyHandle? _rebinding;
    private static float _rebindIgnoreUntil;

    public static IReadOnlyList<CoreHotkeyHandle> All => _handles;
    public static bool IsRebinding => _rebinding != null;
    public static CoreHotkeyHandle? RebindingHandle => _rebinding;

    internal static event Action? Changed;

    internal static void InitConfig()
    {
        if (_category != null) return;
        _category = ConfigSystem.CreateFileCategory("SotfCore", "SotfCore", "SotfCore.cfg");
    }

    public static CoreHotkeyHandle Register(
        string id,
        string label,
        KeyCode defaultKey,
        Action callback,
        bool allowWhenMenuOpen = false,
        Func<bool>? canFire = null)
    {
        InitConfig();
        var existing = _handles.FirstOrDefault(h => string.Equals(h.Id, id, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing;

        string keyName = "hotkey_" + SanitizeId(id);
        var entry = _category!.CreateEntry(keyName, defaultKey.ToString(), label, $"KeyCode for {label} (default {defaultKey}).");
        var handle = new CoreHotkeyHandle(id, label, defaultKey, entry, callback, allowWhenMenuOpen, canFire);
        _handles.Add(handle);
        RecomputeConflicts();
        Changed?.Invoke();
        return handle;
    }

    public static void BeginRebind(CoreHotkeyHandle handle)
    {
        _rebinding = handle;
        _rebindIgnoreUntil = Time.unscaledTime + 0.15f;
        Changed?.Invoke();
    }

    public static void CancelRebind()
    {
        if (_rebinding == null) return;
        _rebinding = null;
        Changed?.Invoke();
    }

    public static void SetKey(CoreHotkeyHandle handle, KeyCode key)
    {
        handle.Key = key;
        handle.Entry.Value = key.ToString();
        try { ConfigSystem.Save(); } catch { }
        RecomputeConflicts();
        Changed?.Invoke();
    }

    internal static void Update()
    {
        if (_rebinding != null)
        {
            PollRebind();
            return;
        }

        if (IsConsoleOpen()) return;
        if (Core.HasModalOpen) return;

        bool typing = IsTypingInInputField();
        bool menuOpen = CoreMenu.IsOpen;

        if (menuOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            if (typing)
            {
                try { EventSystem.current?.SetSelectedGameObject(null); } catch { }
            }
            else
            {
                CoreMenu.Close();
            }
            return;
        }

        if (typing) return;
        if (!LocalPlayer.IsInWorld && !menuOpen) return;

        for (int i = 0; i < _handles.Count; i++)
        {
            var h = _handles[i];
            if (h.Key == KeyCode.None) continue;
            if (menuOpen && !h.AllowWhenMenuOpen) continue;
            if (!Input.GetKeyDown(h.Key)) continue;
            if (h.CanFire != null && !h.CanFire()) continue;

            try { h.Callback(); }
            catch (Exception ex) { RLog.Error($"[SotfCore] Hotkey '{h.Id}' ({h.Key}) failed: {ex}"); }
            return;
        }
    }

    private static void PollRebind()
    {
        if (Time.unscaledTime < _rebindIgnoreUntil) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelRebind();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
        {
            var target = _rebinding!;
            _rebinding = null;
            SetKey(target, KeyCode.None);
            return;
        }

        for (int i = 0; i < RebindableKeys.Length; i++)
        {
            var k = RebindableKeys[i];
            if (!Input.GetKeyDown(k)) continue;
            var target = _rebinding!;
            _rebinding = null;
            SetKey(target, k);
            return;
        }
    }

    private static void RecomputeConflicts()
    {
        for (int i = 0; i < _handles.Count; i++) _handles[i].ConflictWith = null;

        for (int i = 0; i < _handles.Count; i++)
        {
            var a = _handles[i];
            if (a.Key == KeyCode.None) continue;
            for (int j = i + 1; j < _handles.Count; j++)
            {
                var b = _handles[j];
                if (b.Key != a.Key) continue;
                a.ConflictWith = b.Label;
                b.ConflictWith = a.Label;
                RLog.Warning($"[SotfCore] Hotkey conflict on {a.Key}: '{a.Label}' and '{b.Label}'.");
            }
        }
    }

    public static bool IsConsoleOpen()
    {
        try { return DebugConsole.Instance != null && DebugConsole.Instance._showConsole; }
        catch { return false; }
    }

    public static bool IsTypingInInputField()
    {
        try
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var go = es.currentSelectedGameObject;
            if (go == null) return false;
            var tmp = go.GetComponent<TMP_InputField>();
            return tmp != null && tmp.isFocused;
        }
        catch { return false; }
    }

    internal static KeyCode ParseKey(string? raw, KeyCode fallback)
        => !string.IsNullOrWhiteSpace(raw) && Enum.TryParse(raw.Trim(), ignoreCase: true, out KeyCode parsed) ? parsed : fallback;

    public static string FormatKey(KeyCode key)
    {
        if (key == KeyCode.None) return "Tắt";
        var s = key.ToString();
        if (s.StartsWith("Alpha", StringComparison.Ordinal) && s.Length == 6) return s[5..];
        return s;
    }

    private static string SanitizeId(string id)
    {
        var chars = id.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_').ToArray();
        return new string(chars);
    }

    private static KeyCode[] BuildRebindableKeys()
    {
        var list = new List<KeyCode>();
        for (var k = KeyCode.F2; k <= KeyCode.F12; k++) list.Add(k);
        for (var k = KeyCode.A; k <= KeyCode.Z; k++) list.Add(k);
        for (var k = KeyCode.Alpha0; k <= KeyCode.Alpha9; k++) list.Add(k);
        for (var k = KeyCode.Keypad0; k <= KeyCode.Keypad9; k++) list.Add(k);
        list.AddRange(new[]
        {
            KeyCode.Insert, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
            KeyCode.Minus, KeyCode.Equals, KeyCode.LeftBracket, KeyCode.RightBracket,
            KeyCode.Semicolon, KeyCode.Quote, KeyCode.Comma, KeyCode.Period, KeyCode.Slash, KeyCode.BackQuote
        });
        return list.ToArray();
    }
}
