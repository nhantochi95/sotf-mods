using RedLoader;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace SotfVietHoa;

/// <summary>
/// Creates a dynamic SDF TextMeshPro fallback font from Windows Segoe UI / Arial (or a custom .ttf)
/// so full Vietnamese diacritics (Ặ, Ễ, Ữ, Ợ...) render cleanly across every game font with zero missing-glyph boxes.
/// </summary>
public static class VietnameseFontPatcher
{
    private const string WarmupChars =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,;:!?()-_/+[]{}<>\"'%" +
        "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúý" +
        "ĂăĐđĨĩŨũƠơƯư" +
        "ẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặ" +
        "ẸẹẺẻẼẽẾếỀềỂểỄễỆệ" +
        "ỈỉỊịỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợ" +
        "ỤụỦủỨứỪừỬửỮữỰự" +
        "ỲỳỴỵỶỷỸỹ";

    private static TMP_FontAsset? _regularFallback;
    private static TMP_FontAsset? _boldFallback;
    private static readonly HashSet<int> PatchedFontIds = new();

    public static bool IsReady => _regularFallback != null;
    public static string ActiveFontSource { get; private set; } = "chưa nạp";

    public static void EnsureFallbackInstalled()
    {
        if (!Config.FontFallback.Value) return;

        if (_regularFallback == null)
        {
            _regularFallback = CreateDynamicFont(PickRegularFontPath(), "SotfVietHoa_Regular_SDF");
            if (_regularFallback != null)
            {
                _regularFallback.hideFlags = HideFlags.HideAndDontSave;
                if (_regularFallback.material != null)
                    _regularFallback.material.hideFlags = HideFlags.HideAndDontSave;
                Prewarm(_regularFallback);
            }
        }

        if (_boldFallback == null)
        {
            string? boldPath = PickBoldFontPath();
            if (!string.IsNullOrEmpty(boldPath))
            {
                _boldFallback = CreateDynamicFont(boldPath, "SotfVietHoa_Bold_SDF");
                if (_boldFallback != null)
                {
                    _boldFallback.hideFlags = HideFlags.HideAndDontSave;
                    if (_boldFallback.material != null)
                        _boldFallback.material.hideFlags = HideFlags.HideAndDontSave;
                    Prewarm(_boldFallback);
                }
            }
        }

        if (_regularFallback == null) return;

        AttachToGlobalSettings();
        AttachToLoadedFontAssets();
    }

    private static string PickRegularFontPath()
    {
        string custom = (Config.CustomFontPath.Value ?? "").Trim();
        if (!string.IsNullOrEmpty(custom) && File.Exists(custom))
        {
            ActiveFontSource = Path.GetFileName(custom);
            return custom;
        }

        string winFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] candidates =
        {
            Path.Combine(winFonts, "segoeui.ttf"),
            Path.Combine(winFonts, "arial.ttf"),
            Path.Combine(winFonts, "tahoma.ttf"),
            Path.Combine(winFonts, "calibri.ttf")
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                ActiveFontSource = Path.GetFileName(path);
                return path;
            }
        }

        ActiveFontSource = "none";
        return "";
    }

    private static string? PickBoldFontPath()
    {
        string winFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] candidates =
        {
            Path.Combine(winFonts, "segoeuib.ttf"),
            Path.Combine(winFonts, "arialbd.ttf"),
            Path.Combine(winFonts, "tahomabd.ttf")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static TMP_FontAsset? CreateDynamicFont(string path, string assetName)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            var asset = TMP_FontAsset.CreateFontAsset(
                path,
                0,
                48,
                5,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);
            if (asset == null) return null;
            asset.name = assetName;
            RLog.Msg($"[SotfVietHoa] Created dynamic Vietnamese TMP font '{assetName}' from {Path.GetFileName(path)}.");
            return asset;
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfVietHoa] CreateFontAsset failed for '{path}': {ex.Message}");
            return null;
        }
    }

    private static void Prewarm(TMP_FontAsset font)
    {
        try
        {
            font.HasCharacters(WarmupChars, out Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<uint> _, searchFallbacks: false, tryAddCharacter: true);
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfVietHoa] Font prewarm warning ({font.name}): {ex.Message}");
        }
    }

    private static void AttachToGlobalSettings()
    {
        try
        {
            var list = TMP_Settings.fallbackFontAssets;
            if (list == null) return;
            EnsureInList(list, _regularFallback!);
            if (_boldFallback != null) EnsureInList(list, _boldFallback);
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfVietHoa] AttachToGlobalSettings failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Attaches Vietnamese fallback to loaded game TMP_FontAssets (one-shot per scene init, never per frame).
    /// </summary>
    public static int AttachToLoadedFontAssets()
    {
        if (_regularFallback == null) return 0;
        int newlyPatched = 0;
        try
        {
            var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            if (allFonts == null) return 0;

            for (int i = 0; i < allFonts.Length; i++)
            {
                var f = allFonts[i];
                if (f == null) continue;
                int id = f.GetInstanceID();
                if (id == _regularFallback.GetInstanceID()) continue;
                if (_boldFallback != null && id == _boldFallback.GetInstanceID()) continue;
                if (PatchedFontIds.Contains(id)) continue;

                bool preferBold = (f.name ?? "").IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0
                    || (f.name ?? "").IndexOf("Black", StringComparison.OrdinalIgnoreCase) >= 0
                    || (f.name ?? "").IndexOf("Heavy", StringComparison.OrdinalIgnoreCase) >= 0;

                var primary = (preferBold && _boldFallback != null) ? _boldFallback : _regularFallback;
                var secondary = (primary == _boldFallback) ? _regularFallback : _boldFallback;

                var table = f.fallbackFontAssetTable;
                if (table == null)
                {
                    table = new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
                    f.fallbackFontAssetTable = table;
                }

                // Insert at the front of the font's fallback table so crisp Vietnamese diacritics win over missing-glyph fallbacks
                EnsureAtFront(table, primary);
                if (secondary != null) EnsureInList(table, secondary);

                PatchedFontIds.Add(id);
                newlyPatched++;
            }

            if (newlyPatched > 0)
                RLog.Msg($"[SotfVietHoa] Attached Vietnamese fallback font to {newlyPatched} TMP_FontAsset(s) (total {PatchedFontIds.Count}).");
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfVietHoa] AttachToLoadedFontAssets error: {ex.Message}");
        }
        return newlyPatched;
    }

    private static void EnsureInList(Il2CppSystem.Collections.Generic.List<TMP_FontAsset> list, TMP_FontAsset target)
    {
        int tid = target.GetInstanceID();
        for (int i = 0; i < list.Count; i++)
        {
            var cur = list[i];
            if (cur != null && cur.GetInstanceID() == tid) return;
        }
        list.Add(target);
    }

    private static void EnsureAtFront(Il2CppSystem.Collections.Generic.List<TMP_FontAsset> list, TMP_FontAsset target)
    {
        int tid = target.GetInstanceID();
        for (int i = 0; i < list.Count; i++)
        {
            var cur = list[i];
            if (cur != null && cur.GetInstanceID() == tid) return;
        }
        list.Insert(0, target);
    }
}
