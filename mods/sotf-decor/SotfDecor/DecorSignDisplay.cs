using System.Runtime.InteropServices;
using RedLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace SotfDecor;

/// <summary>
/// Renders crisp, hand-painted gold Vietnamese UTF-8 greeting text onto a dedicated HDRP/Lit quad
/// flush on the front face of Biển chữ Noel (771100) using native Windows GDI32 (zero external DLLs,
/// full Vietnamese diacritics, automatic word-wrap & sizing, real HDRP sunlight/lantern lighting).
/// </summary>
public static class DecorSignDisplay
{
    public const string PlateObjectName = "SotfDecor_SignPlate";

    private const int TexWidth = 1024;
    private const int TexHeight = 512;

    private static Mesh? _sharedQuadMesh;
    private static readonly Dictionary<int, (Texture2D Tex, Material Mat, string Text)> InstancePlates = new();

    public static void ClearRuntimeCache()
    {
        foreach (var kv in InstancePlates.Values)
        {
            if (kv.Mat != null) UnityEngine.Object.Destroy(kv.Mat);
            if (kv.Tex != null) UnityEngine.Object.Destroy(kv.Tex);
        }
        InstancePlates.Clear();
    }

    public static string? GetDisplayedText(Transform signRoot)
    {
        if (signRoot == null) return null;
        return InstancePlates.TryGetValue(signRoot.gameObject.GetInstanceID(), out var info) ? info.Text : null;
    }

    public static void AttachOrUpdate(Transform signRoot, string text)
    {
        if (signRoot == null) return;
        string clean = DecorStateStore.SanitizeSignText(text);
        int rootId = signRoot.gameObject.GetInstanceID();

        if (InstancePlates.TryGetValue(rootId, out var existing) && existing.Tex != null && existing.Mat != null)
        {
            if (existing.Text == clean && signRoot.Find(PlateObjectName) != null)
                return;
        }

        // Render Vietnamese text onto a fresh 1024x512 RGBA32 buffer via native Windows GDI32
        byte[] rgba = RenderSignBoardRgba(clean, TexWidth, TexHeight);

        Texture2D tex;
        Material mat;
        if (existing.Tex != null && existing.Mat != null)
        {
            tex = existing.Tex;
            mat = existing.Mat;
        }
        else
        {
            tex = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false)
            {
                name = $"SotfDecor_SignTex_{rootId}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            var shader = Shader.Find("HDRP/Lit") ?? throw new InvalidOperationException("HDRP/Lit shader not found");
            mat = new Material(shader)
            {
                name = $"SotfDecor_SignMat_{rootId}",
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.28f);
            mat.SetFloat("_Metallic", 0.02f);
            mat.SetTexture("_BaseColorMap", tex);
            mat.mainTexture = tex;
        }

        tex.LoadRawTextureData(rgba);
        tex.Apply(false, false);
        InstancePlates[rootId] = (tex, mat, clean);

        var plateTr = signRoot.Find(PlateObjectName);
        GameObject plateGo;
        if (plateTr == null)
        {
            plateGo = new GameObject(PlateObjectName);
            plateGo.transform.SetParent(signRoot, false);
            // Front wood panel face is at local z = +0.030; place plate 2 mm proud at +0.032
            plateGo.transform.localPosition = new Vector3(0f, 1.04f, 0.032f);
            plateGo.transform.localRotation = Quaternion.identity;
            plateGo.transform.localScale = Vector3.one;

            plateGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateQuadMesh();
            var mr = plateGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        else
        {
            plateGo = plateTr.gameObject;
            var mr = plateGo.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        // Also store text in a harmless child tag name for zero-dependency inspection
        var tagTr = plateGo.transform.Find("TextValue");
        if (tagTr == null)
        {
            var tagGo = new GameObject("TextValue");
            tagGo.transform.SetParent(plateGo.transform, false);
            tagTr = tagGo.transform;
        }
        // Keep exact string accessible via tag child sibling or GetDisplayedText
        var oldVal = tagTr.childCount > 0 ? tagTr.GetChild(0).gameObject : null;
        if (oldVal != null) oldVal.name = clean;
        else
        {
            var vGo = new GameObject(clean);
            vGo.transform.SetParent(tagTr, false);
        }
    }

    private static Mesh GetOrCreateQuadMesh()
    {
        if (_sharedQuadMesh != null) return _sharedQuadMesh;

        // Board inner panel is 0.88 x 0.42 m; plate spans 0.855 x 0.395 m facing local +Z
        // Looking from +Z toward -Z: viewer's left is +X, viewer's right is -X, up is +Y.
        const float hw = 0.4275f;
        const float hh = 0.1975f;

        var mesh = new Mesh
        {
            name = "SotfDecor_SignPlateQuad",
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        mesh.vertices = new[]
        {
            new Vector3( hw,  hh, 0f), // 0: viewer top-left
            new Vector3(-hw,  hh, 0f), // 1: viewer top-right
            new Vector3(-hw, -hh, 0f), // 2: viewer bottom-right
            new Vector3( hw, -hh, 0f), // 3: viewer bottom-left
        };
        mesh.normals = new[]
        {
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
        };
        // Bottom-up DIB matches Unity Texture2D UV: (0,1)=top-left, (1,1)=top-right, (1,0)=bottom-right, (0,0)=bottom-left
        mesh.uv = new[]
        {
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0f, 0f),
        };
        // Unity left-handed CW front face when viewed from +Z: (0,1,2), (0,2,3) -> normal +Z
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        _sharedQuadMesh = mesh;
        return _sharedQuadMesh;
    }

    private static byte[] RenderSignBoardRgba(string text, int width, int height)
    {
        var rgba = new byte[width * height * 4];
        IntPtr hdc = CreateCompatibleDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero) return rgba;

        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldBmp = IntPtr.Zero;
        IntPtr hFont = IntPtr.Zero;
        IntPtr oldFont = IntPtr.Zero;
        try
        {
            // Positive biHeight = standard bottom-up DIB matching Unity Texture2D row order 1-to-1!
            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };

            hBitmap = CreateDIBSection(hdc, ref bmi, 0, out IntPtr bitsPtr, IntPtr.Zero, 0);
            if (hBitmap == IntPtr.Zero || bitsPtr == IntPtr.Zero) return rgba;
            oldBmp = SelectObject(hdc, hBitmap);

            // Paint warm carved cedar wood grain + subtle gold border directly into DIB buffer (BGRA order)
            FillWoodBackgroundBgra(bitsPtr, width, height);

            // Auto-fit font size so 1..120 character Vietnamese strings fill the board gracefully
            int fontPx = text.Length <= 18 ? 96
                       : text.Length <= 32 ? 78
                       : text.Length <= 56 ? 62
                       : text.Length <= 88 ? 50
                       : 42;

            const int padX = 56;
            const int padY = 44;
            int boxW = width - padX * 2;
            int boxH = height - padY * 2;

            int measuredH = boxH + 1;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (hFont != IntPtr.Zero)
                {
                    SelectObject(hdc, oldFont);
                    DeleteObject(hFont);
                }
                hFont = CreateFontW(
                    -fontPx, 0, 0, 0, 700, 0, 0, 0,
                    1, // DEFAULT_CHARSET (supports full Unicode Vietnamese)
                    0, 0, 4, // ANTIALIASED_QUALITY
                    0, "Segoe UI");
                oldFont = SelectObject(hdc, hFont);

                var calc = new RECT { Left = padX, Top = padY, Right = width - padX, Bottom = height - padY };
                measuredH = DrawTextW(hdc, text, -1, ref calc, DT_CENTER | DT_WORDBREAK | DT_CALCRECT | DT_NOPREFIX);
                if (measuredH <= boxH || fontPx <= 28) break;
                fontPx = Math.Max(28, (int)(fontPx * 0.84f));
            }

            SetBkMode(hdc, TRANSPARENT);
            int topOffset = padY + Math.Max(0, (boxH - measuredH) / 2);

            // Pass 1: dark charred-wood drop shadow for crisp outdoor & night contrast
            SetTextColor(hdc, 0x0008101C); // BGR dark espresso
            var shadowRect = new RECT { Left = padX + 4, Top = topOffset + 4, Right = width - padX + 4, Bottom = height - padY + 4 };
            DrawTextW(hdc, text, -1, ref shadowRect, DT_CENTER | DT_WORDBREAK | DT_NOPREFIX);

            // Pass 2: warm creamy-gold hand-painted lettering (#FFF4CC -> BGR 0x00CCF4FF)
            SetTextColor(hdc, 0x00CCF4FF);
            var mainRect = new RECT { Left = padX, Top = topOffset, Right = width - padX, Bottom = height - padY };
            DrawTextW(hdc, text, -1, ref mainRect, DT_CENTER | DT_WORDBREAK | DT_NOPREFIX);

            GdiFlush();

            // Convert BGRA DIB -> RGBA32 with alpha = 255 for Unity Texture2D
            Marshal.Copy(bitsPtr, rgba, 0, rgba.Length);
            for (int i = 0; i < rgba.Length; i += 4)
            {
                byte b = rgba[i];
                byte r = rgba[i + 2];
                rgba[i] = r;
                rgba[i + 2] = b;
                rgba[i + 3] = 255;
            }
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfDecor] GDI32 sign render error: {ex}");
        }
        finally
        {
            if (oldFont != IntPtr.Zero) SelectObject(hdc, oldFont);
            if (hFont != IntPtr.Zero) DeleteObject(hFont);
            if (oldBmp != IntPtr.Zero) SelectObject(hdc, oldBmp);
            if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
            DeleteDC(hdc);
        }

        return rgba;
    }

    private static void FillWoodBackgroundBgra(IntPtr bitsPtr, int w, int h)
    {
        var buf = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            float fy = y / (float)h;
            bool isGoldBorder = (y >= 16 && y < 24) || (y >= h - 24 && y < h - 16);
            bool isInnerLine = (y >= 30 && y < 34) || (y >= h - 34 && y < h - 30);

            for (int x = 0; x < w; x++)
            {
                float fx = x / (float)w;
                bool borderX = (x >= 16 && x < 24) || (x >= w - 24 && x < w - 16);
                bool innerX = (x >= 30 && x < 34) || (x >= w - 34 && x < w - 30);
                bool insideOuter = x >= 16 && x < w - 16 && y >= 16 && y < h - 16;
                bool insideInner = x >= 30 && x < w - 30 && y >= 30 && y < h - 30;

                byte r, g, b;
                if ((isGoldBorder || borderX) && insideOuter)
                {
                    r = 216; g = 170; b = 76;
                }
                else if ((isInnerLine || innerX) && insideInner)
                {
                    r = 46; g = 26; b = 14;
                }
                else
                {
                    float wave = Mathf.Sin(fy * 46f + Mathf.Sin(fx * 9f + fy * 4f) * 1.4f) * 0.5f + 0.5f;
                    float fine = Mathf.Sin(fy * 160f + fx * 12f) * 0.5f + 0.5f;
                    float v = wave * 0.72f + fine * 0.28f;
                    // Subtle warm vignette around edges
                    float dx = (fx - 0.5f) * 2f;
                    float dy = (fy - 0.5f) * 2f;
                    float vig = Mathf.Clamp01(1f - (dx * dx + dy * dy) * 0.18f);
                    r = (byte)Mathf.Clamp((42f + v * 34f) * vig, 0f, 255f);
                    g = (byte)Mathf.Clamp((25f + v * 22f) * vig, 0f, 255f);
                    b = (byte)Mathf.Clamp((15f + v * 13f) * vig, 0f, 255f);
                }

                int idx = (y * w + x) * 4;
                buf[idx] = b;
                buf[idx + 1] = g;
                buf[idx + 2] = r;
                buf[idx + 3] = 255;
            }
        }
        Marshal.Copy(buf, 0, bitsPtr, buf.Length);
    }

    // ---- Native Windows GDI32 / User32 P/Invoke ----

    private const int TRANSPARENT = 1;
    private const uint DT_CENTER = 0x00000001;
    private const uint DT_WORDBREAK = 0x00000010;
    private const uint DT_CALCRECT = 0x00000400;
    private const uint DT_NOPREFIX = 0x00000800;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage;
        public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int cHeight, int cWidth, int cEscapement, int cOrientation, int cWeight, uint bItalic, uint bUnderline, uint bStrikeOut, uint iCharSet, uint iOutPrecision, uint iClipPrecision, uint iQuality, uint iPitchAndFamily, string pszFaceName);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr hdc, uint color);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref RECT lprc, uint format);
}
