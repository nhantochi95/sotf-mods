using System.Reflection;
using RedLoader;
using UnityEngine;

namespace SotfWoodTv;

/// <summary>
/// Shared HDRP/Lit material palette and embedded procedural PBR textures for the 4 buildable TV & speaker models.
/// All textures and materials are marked HideFlags.DontUnloadUnusedAsset so world reloads never lose them.
/// </summary>
public static class TvMaterials
{
    private static readonly Dictionary<string, Material> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.OrdinalIgnoreCase);
    private static Shader? _litShader;
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _litShader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");

        LoadEmbeddedTexture("tex_tv_wood.png");
        LoadEmbeddedTexture("tex_tv_chassis.png");
        LoadEmbeddedTexture("tex_tv_grille.png");
        LoadEmbeddedTexture("tex_tv_pcb.png");
        LoadEmbeddedTexture("tex_tv_iron.png");

        Register("wood_cabinet",   new Color(0.55f, 0.37f, 0.22f, 1f), 0.32f, 0.04f, "tex_tv_wood.png");
        Register("wood_dark",      new Color(0.36f, 0.24f, 0.15f, 1f), 0.35f, 0.04f, "tex_tv_wood.png");
        Register("metal_chassis",  new Color(0.18f, 0.19f, 0.22f, 1f), 0.48f, 0.65f, "tex_tv_chassis.png");
        Register("speaker_grille", new Color(0.16f, 0.17f, 0.19f, 1f), 0.20f, 0.15f, "tex_tv_grille.png");
        Register("pcb_green",      new Color(0.16f, 0.44f, 0.24f, 1f), 0.42f, 0.25f, "tex_tv_pcb.png");
        Register("copper_wire",    new Color(0.76f, 0.44f, 0.24f, 1f), 0.62f, 0.85f, null);
        Register("forged_iron",    new Color(0.22f, 0.23f, 0.25f, 1f), 0.36f, 0.78f, "tex_tv_iron.png");
        Register("screen_dark",    new Color(0.03f, 0.035f, 0.045f, 1f), 0.72f, 0.12f, null);
        Register("brass_dial",     new Color(0.82f, 0.66f, 0.28f, 1f), 0.68f, 0.88f, null);

        RLog.Msg($"[SotfWoodTv] Initialized {Cache.Count} TV HDRP materials and {Textures.Count} embedded textures.");
    }

    public static Material Get(string name)
    {
        EnsureInitialized();
        if (!string.IsNullOrEmpty(name) && Cache.TryGetValue(name, out var m) && m != null)
            return m;
        return Cache["wood_cabinet"];
    }

    private static void LoadEmbeddedTexture(string resourceName)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream == null) return;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            {
                name = resourceName,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            if (ImageConversion.LoadImage(tex, ms.ToArray(), false))
                Textures[resourceName] = tex;
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] Texture load failed ({resourceName}): {ex.Message}");
        }
    }

    private static void Register(string name, Color tint, float smoothness, float metallic, string? textureKey)
    {
        var mat = new Material(_litShader)
        {
            name = "SotfWoodTv_" + name,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };

        Texture2D? tex = (textureKey != null && Textures.TryGetValue(textureKey, out var t)) ? t : null;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tex != null ? Color.Lerp(Color.white, tint, 0.35f) : tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tex != null ? Color.Lerp(Color.white, tint, 0.35f) : tint);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseColorMap")) mat.SetTexture("_BaseColorMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        Cache[name] = mat;
    }
}
