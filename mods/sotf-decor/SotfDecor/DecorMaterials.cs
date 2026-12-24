using System.Reflection;
using RedLoader;
using UnityEngine;

namespace SotfDecor;

/// <summary>
/// Shared HDRP material & procedural PBR texture library matching tools/blender/common_export.py 1-to-1.
/// Supports twinkling bulbs when lit and clean per-object ON/OFF material swapping without per-instance allocations.
/// </summary>
public static class DecorMaterials
{
    private static readonly Dictionary<string, Material> LitMaterials = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Material> OffMaterials = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);

    private static readonly string[] TwinkleKeys = { "glow_red", "glow_gold", "glow_green", "glow_blue" };
    private static readonly Color[] TwinkleBaseColors =
    {
        new(1.00f, 0.18f, 0.10f),
        new(1.00f, 0.72f, 0.16f),
        new(0.18f, 1.00f, 0.32f),
        new(0.24f, 0.56f, 1.00f),
    };

    private const float BulbGlow = 4.4f;
    private const float DimFactor = 0.28f;
    private static int _twinkleStep = -1;
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        // Lit PBR materials (matching MATERIAL_SPECS in common_export.py)
        AddLit("wood_bark",     new(0.92f, 0.88f, 0.84f), 0.14f, 0.00f, "tex_wood_bark.png");
        AddLit("wood_carved",   new(0.98f, 0.94f, 0.88f), 0.32f, 0.00f, "tex_wood_carved.png");
        AddLit("wood_plank",    new(0.96f, 0.92f, 0.88f), 0.26f, 0.00f, "tex_wood_plank.png");
        AddLit("wood_dark",     new(0.55f, 0.44f, 0.36f), 0.22f, 0.00f, "tex_wood_bark.png");
        AddLit("skin_wood",     new(0.86f, 0.68f, 0.52f), 0.40f, 0.00f, null);
        AddLit("pine_needles",  new(0.86f, 0.96f, 0.86f), 0.18f, 0.00f, "tex_pine_needles.png");
        AddLit("pine_dark",     new(0.56f, 0.68f, 0.58f), 0.15f, 0.00f, "tex_pine_needles.png");
        AddLit("holly_berry",   new(0.76f, 0.04f, 0.05f), 0.82f, 0.08f, null);
        AddLit("snow_frost",    new(0.95f, 0.97f, 1.00f), 0.36f, 0.00f, "tex_snow_frost.png");
        AddLit("red_velvet",    new(0.98f, 0.90f, 0.90f), 0.24f, 0.00f, "tex_fabric_red_knit.png");
        AddLit("red_paint",     new(0.68f, 0.07f, 0.07f), 0.62f, 0.06f, null);
        AddLit("red_gloss",     new(0.78f, 0.04f, 0.05f), 0.86f, 0.32f, null);
        AddLit("green_velvet",  new(0.92f, 0.96f, 0.92f), 0.24f, 0.00f, "tex_fabric_green_knit.png");
        AddLit("cream_knit",    new(0.98f, 0.96f, 0.92f), 0.18f, 0.00f, "tex_fabric_cream_knit.png");
        AddLit("fur_white",     new(0.98f, 0.98f, 0.97f), 0.10f, 0.00f, "tex_fabric_cream_knit.png");
        AddLit("burlap",        new(0.88f, 0.78f, 0.64f), 0.12f, 0.00f, "tex_rope_hemp.png");
        AddLit("nordic_rug",    Color.white,              0.14f, 0.00f, "tex_nordic_rug.png");
        AddLit("sign_board",    Color.white,              0.26f, 0.00f, "tex_sign_wood.png");
        AddLit("gold_metal",    new(1.00f, 0.94f, 0.80f), 0.80f, 0.92f, "tex_gold_metal.png");
        AddLit("brass_antique", new(0.88f, 0.80f, 0.64f), 0.68f, 0.82f, "tex_gold_metal.png");
        AddLit("iron_forged",   new(0.88f, 0.90f, 0.94f), 0.54f, 0.78f, "tex_iron_forged.png");
        AddLit("leather_black", new(0.09f, 0.08f, 0.08f), 0.52f, 0.05f, null);
        AddLit("coal_rock",     new(0.10f, 0.10f, 0.11f), 0.24f, 0.00f, null);
        AddLit("carrot_orange", new(0.92f, 0.36f, 0.05f), 0.46f, 0.00f, null);
        AddLit("rope_hemp",     new(0.96f, 0.92f, 0.86f), 0.14f, 0.00f, "tex_rope_hemp.png");
        AddLit("wire_dark",     new(0.05f, 0.09f, 0.06f), 0.48f, 0.12f, null);
        AddLit("wax_red",       new(0.76f, 0.09f, 0.10f), 0.66f, 0.00f, null);
        AddLit("wax_cream",     new(0.95f, 0.90f, 0.78f), 0.66f, 0.00f, null);

        // Emissive / glowing materials (paired with unlit-off glass/metal variants when toggled OFF)
        AddGlow("glass_warm", new(1.00f, 0.80f, 0.44f), 1.9f, new(0.28f, 0.26f, 0.24f), 0.78f, 0.08f);
        AddGlow("glow_star",  new(1.00f, 0.84f, 0.28f), 4.2f, new(0.86f, 0.66f, 0.20f), 0.82f, 0.90f);
        AddGlow("glow_flame", new(1.00f, 0.68f, 0.18f), 5.2f, new(0.16f, 0.14f, 0.13f), 0.15f, 0.00f);
        for (int i = 0; i < TwinkleKeys.Length; i++)
        {
            var c = TwinkleBaseColors[i];
            AddGlow(TwinkleKeys[i], c, BulbGlow, c * 0.26f, 0.82f, 0.15f);
        }

        RLog.Msg($"[SotfDecor] Initialized {LitMaterials.Count} HDRP materials and {Textures.Count} embedded PBR textures.");
    }

    public static Material Get(string name)
    {
        EnsureInitialized();
        if (LitMaterials.TryGetValue(name, out var m) && m != null)
            return m;
        RLog.Warning($"[SotfDecor] Unknown material '{name}', falling back to wood_carved.");
        return LitMaterials["wood_carved"];
    }

    public static bool IsLightMaterial(Material? m, out string key)
    {
        key = "";
        if (m == null) return false;
        foreach (var kv in OffMaterials)
        {
            if (LitMaterials.TryGetValue(kv.Key, out var onMat) && (m == onMat || m == kv.Value))
            {
                key = kv.Key;
                return true;
            }
        }
        return false;
    }

    public static Material GetLightVariant(string key, bool on)
    {
        EnsureInitialized();
        if (on && LitMaterials.TryGetValue(key, out var lit)) return lit;
        if (!on && OffMaterials.TryGetValue(key, out var off)) return off;
        return Get(key);
    }

    /// <summary>Updates 4 shared twinkling bulb materials twice a second across all lit trees/strings.</summary>
    public static void TickTwinkle(float time)
    {
        if (!_initialized) return;
        int step = (int)(time * 2f) % TwinkleKeys.Length;
        if (step == _twinkleStep) return;
        _twinkleStep = step;
        for (int i = 0; i < TwinkleKeys.Length; i++)
        {
            if (!LitMaterials.TryGetValue(TwinkleKeys[i], out var mat) || mat == null) continue;
            var col = TwinkleBaseColors[i] * (i == step ? BulbGlow * DimFactor : BulbGlow);
            col.a = 1f;
            mat.SetColor("_UnlitColor", col);
        }
    }

    public static Material GetTwinkleBulb(int index)
    {
        EnsureInitialized();
        return LitMaterials[TwinkleKeys[Mathf.Abs(index) % TwinkleKeys.Length]];
    }

    private static void AddLit(string name, Color tint, float smoothness, float metallic, string? texFile)
    {
        var mat = CreateRaw("HDRP/Lit", "SotfDecor_Mat_" + name);
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (!string.IsNullOrEmpty(texFile))
        {
            var tex = LoadTexture(texFile);
            if (tex != null)
            {
                mat.SetTexture("_BaseColorMap", tex);
                mat.mainTexture = tex;
            }
        }
        LitMaterials[name] = mat;
    }

    private static void AddGlow(string name, Color glowColor, float intensity, Color offColor, float offSmoothness, float offMetallic)
    {
        var onMat = CreateRaw("HDRP/Unlit", "SotfDecor_Glow_" + name);
        var hdr = glowColor * intensity;
        hdr.a = 1f;
        onMat.SetColor("_UnlitColor", hdr);
        LitMaterials[name] = onMat;

        var offMat = CreateRaw("HDRP/Lit", "SotfDecor_Off_" + name);
        offMat.SetColor("_BaseColor", offColor);
        offMat.SetFloat("_Smoothness", offSmoothness);
        offMat.SetFloat("_Metallic", offMetallic);
        OffMaterials[name] = offMat;
    }

    private static Material CreateRaw(string shaderName, string matName)
    {
        var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException($"Shader not found: {shaderName}");
        return new Material(shader)
        {
            name = matName,
            hideFlags = HideFlags.DontUnloadUnusedAsset,
            enableInstancing = true
        };
    }

    private static Texture2D? LoadTexture(string resourceName)
    {
        if (Textures.TryGetValue(resourceName, out var cached) && cached != null)
            return cached;

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            RLog.Warning($"[SotfDecor] Embedded texture not found: {resourceName}");
            return null;
        }
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true)
        {
            name = "SotfDecor_" + resourceName,
            hideFlags = HideFlags.DontUnloadUnusedAsset,
            wrapMode = resourceName is "tex_nordic_rug.png" or "tex_sign_wood.png" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4
        };
        if (!ImageConversion.LoadImage(tex, ms.ToArray(), false))
        {
            RLog.Warning($"[SotfDecor] Failed decoding embedded texture: {resourceName}");
            return null;
        }
        tex.Apply(true, true);
        Textures[resourceName] = tex;
        return tex;
    }
}
