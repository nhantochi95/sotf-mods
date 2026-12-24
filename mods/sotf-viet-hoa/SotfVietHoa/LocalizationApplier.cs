using System.Reflection;
using System.Text;
using System.Text.Json;
using RedLoader;
using RedLoader.Utils;
using SonsSdk;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace SotfVietHoa;

/// <summary>
/// Loads embedded vi.json (plus optional UserData/SotfVietHoa/vi_override.json) and overrides
/// SOTF's runtime Unity Localization StringTables cleanly without modifying any game files.
/// Preserves original English strings in memory so toggling Vietnamese off restores English live.
/// </summary>
public static class LocalizationApplier
{
    private static Dictionary<string, Dictionary<string, string>>? _viTables;
    private static readonly Dictionary<string, Dictionary<string, string>> _enBackup = new(StringComparer.OrdinalIgnoreCase);

    public static int LoadedKeyCount { get; private set; }
    public static int LastAppliedCount { get; private set; }

    public static void LoadTranslations()
    {
        if (_viTables != null) return;
        _viTables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("vi.json");
            if (stream != null)
            {
                using var reader = new StreamReader(stream, Encoding.UTF8);
                MergeJson(reader.ReadToEnd(), "embedded vi.json");
            }
            else
            {
                RLog.Warning("[SotfVietHoa] Embedded resource 'vi.json' not found.");
            }
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfVietHoa] Failed loading embedded vi.json: {ex}");
        }

        // Optional user override file: UserData/SotfVietHoa/vi_override.json
        try
        {
            string overridePath = Path.Combine(LoaderEnvironment.UserDataDirectory, "SotfVietHoa", "vi_override.json");
            if (File.Exists(overridePath))
            {
                MergeJson(File.ReadAllText(overridePath, Encoding.UTF8), overridePath);
                RLog.Msg($"[SotfVietHoa] Applied user translation overrides from {overridePath}");
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfVietHoa] Failed reading vi_override.json: {ex.Message}");
        }

        LoadedKeyCount = _viTables.Values.Sum(d => d.Count);
        RLog.Msg($"[SotfVietHoa] Loaded {LoadedKeyCount} Vietnamese strings across {_viTables.Count} table(s).");
    }

    private static void MergeJson(string json, string sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(json) || _viTables == null) return;
        var parsed = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json);
        if (parsed == null) return;

        foreach (var (tableName, entries) in parsed)
        {
            if (entries == null) continue;
            if (!_viTables.TryGetValue(tableName, out var dest))
            {
                dest = new Dictionary<string, string>(StringComparer.Ordinal);
                _viTables[tableName] = dest;
            }
            foreach (var (k, v) in entries)
            {
                if (!string.IsNullOrEmpty(k) && v != null)
                    dest[k] = v;
            }
        }
    }

    public static int ApplyCurrentMode()
    {
        LoadTranslations();
        if (_viTables == null || _viTables.Count == 0) return 0;

        bool enableVi = Config.Enabled.Value;
        int totalApplied = 0;

        foreach (var (tableName, viEntries) in _viTables)
        {
            var table = ResolveTable(tableName);
            if (table == null) continue;

            if (!_enBackup.TryGetValue(tableName, out var origMap))
            {
                origMap = new Dictionary<string, string>(StringComparer.Ordinal);
                _enBackup[tableName] = origMap;
            }

            foreach (var (key, viValue) in viEntries)
            {
                try
                {
                    var existing = table.GetEntry(key);
                    if (existing != null)
                    {
                        if (!origMap.ContainsKey(key))
                            origMap[key] = existing.Value ?? "";

                        string target = enableVi ? viValue : (origMap.TryGetValue(key, out var en) ? en : (existing.Value ?? ""));
                        if (existing.Value != target)
                        {
                            existing.Value = target;
                            totalApplied++;
                        }
                    }
                    else if (enableVi)
                    {
                        table.AddEntry(key, viValue);
                        totalApplied++;
                    }
                }
                catch { }
            }
        }

        LastAppliedCount = totalApplied;
        if (totalApplied > 0)
        {
            RLog.Msg($"[SotfVietHoa] {(enableVi ? "Applied Vietnamese" : "Restored original")} to {totalApplied} entries.");
            RefreshActiveTexts();
        }
        return totalApplied;
    }

    private static StringTable? ResolveTable(string name)
    {
        try
        {
            return name switch
            {
                "Bindings" => LocalizationTools.BindingsTable,
                "BlueprintBook" => LocalizationTools.BlueprintBookTable,
                "Cooking" => LocalizationTools.CookingTable,
                "Hints" => LocalizationTools.HintsTable,
                "Items" => LocalizationTools.ItemsTable,
                "Menus" => LocalizationTools.MenusTable,
                "MenuTooltips" => LocalizationTools.MenuTooltipsTable,
                "Robby" => LocalizationTools.RobbyTable,
                "ScreenPrompts" => LocalizationTools.ScreenPromptsTable,
                "SettingsTooltips" => LocalizationTools.SettingsTooltipsTable,
                "Subtitles" => LocalizationTools.SubtitlesTable,
                "Tutorials" => LocalizationTools.TutorialsTable,
                _ => LocalizationSettings.StringDatabase?.GetTable(name)
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Refreshes visible localized UI labels once after applying a batch of translations (never called per frame).
    /// </summary>
    private static void RefreshActiveTexts()
    {
        try
        {
            var events = UnityEngine.Object.FindObjectsOfType<UnityEngine.Localization.Components.LocalizeStringEvent>();
            if (events != null)
            {
                for (int i = 0; i < events.Length; i++)
                {
                    var ev = events[i];
                    if (ev != null && ev.isActiveAndEnabled)
                        ev.RefreshString();
                }
            }
        }
        catch { }

        try
        {
            var texts = UnityEngine.Object.FindObjectsOfType<TMP_Text>();
            if (texts == null) return;
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t != null && t.isActiveAndEnabled)
                    t.ForceMeshUpdate(false, true);
            }
        }
        catch { }
    }
}
