using System.Reflection;
using HarmonyLib;
using RedLoader;
using Sons.Crafting;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using Sons.Items.Core;
using Sons.Weapon;
using SonsSdk;
using SonsSdk.Building;
using SotfCore;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace SotfWoodTv;

/// <summary>
/// Registers the 4 buildable TV & speaker blueprints (772010–772040) via CustomBlueprintManager,
/// applies RedLoader 0.8.6 AsPrefab/PrefabComponentEnabler fixes, and creates 2 Vietnamese Blueprint Book
/// pages ("TV & RẠP") with genuine runtime in-game item icons stamped at runtime.
/// </summary>
public static class TvBlueprints
{
    private const string PageTitleKey = "SOTFWOODTV_PAGE_TITLE";
    private const string PageTitleVi = "TV & RẠP";

    private static bool _registered;
    private static readonly Dictionary<int, Texture2D> PageTextureCache = new();

    public static void RegisterAll()
    {
        if (_registered) return;
        _registered = true;

        TvMaterials.EnsureInitialized();
        CustomBlueprintManager.OnCraftingNodeCreated.Subscribe(OnCraftingNodeCreated);

        foreach (var def in TvCatalog.All)
        {
            var prefab = TvMeshLoader.LoadPrefab(def);
            var reg = new ScrewStructureRegistration(prefab, def.RecipeId, def.RecipeName);
            CustomBlueprintManager.TryRegister(reg);
        }

        CoreBlueprintHelper.RegisterNetworkRange(TvCatalog.All.Min(d => d.RecipeId) - 1, TvCatalog.All.Max(d => d.RecipeId));
        RLog.Msg($"[SotfWoodTv] Registered {TvCatalog.All.Length} buildable TV & speaker blueprints.");
    }

    public static void ApplyLocalization()
    {
        try
        {
            SetBookLocEntry(PageTitleKey, PageTitleVi);

            foreach (var def in TvCatalog.All)
            {
                string key = $"SOTFWOODTV_{def.RecipeId}";
                SetBookLocEntry(key, def.DisplayName);
                SetBookLocEntry(def.RecipeName, def.DisplayName);
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] ApplyLocalization warning: {ex.Message}");
        }
    }

    private static void EnsureRecipeLocalization(StructureRecipe recipe, TvBlueprintDef def)
    {
        string key = $"SOTFWOODTV_{def.RecipeId}";
        recipe._displayName = def.DisplayName;
        SetBookLocEntry(key, def.DisplayName);
        recipe._localizationId = key;
    }

    [HarmonyPatch(typeof(LocalizationSettings), nameof(LocalizationSettings.InvokeSelectedLocaleChanged))]
    private static class PatchLocaleChanged
    {
        private static void Postfix()
        {
            ApplyLocalization();
            foreach (var def in TvCatalog.All)
            {
                var r = FindRecipe(def.RecipeId);
                if (r != null) EnsureRecipeLocalization(r, def);
            }
        }
    }

    private static void SetBookLocEntry(string key, string value)
    {
        SetLocEntry(LocalizationTools.ItemsTable, key, value);
        SetLocEntry(LocalizationTools.BlueprintBookTable, key, value);
    }

    private static void SetLocEntry(UnityEngine.Localization.Tables.StringTable? table, string key, string value)
    {
        if (table == null) return;
        try
        {
            var existing = table.GetEntry(key);
            if (existing != null) existing.Value = value;
            else table.AddEntry(key, value);
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] Localization entry '{key}' warning: {ex.Message}");
        }
    }

    private static void OnCraftingNodeCreated(StructureCraftingNode node)
    {
        if (node == null || node._recipe == null) return;
        if (!TvCatalog.TryGet(node._recipe._id, out var def)) return;

        var recipe = node._recipe;
        ConfigureRecipe(recipe, def);
        ConfigureCraftingNode(node, def);
        ConfigureBuiltPrefab(recipe._builtPrefab, def);

        CoreBlueprintHelper.FixPrefabActivation(node.gameObject, node);
        if (recipe._builtPrefab != null)
            CoreBlueprintHelper.FixPrefabActivation(recipe._builtPrefab, recipe._builtPrefab.GetComponent<ScrewStructure>());

        RLog.Msg($"[SotfWoodTv] Configured blueprint {def.RecipeId} ({def.DisplayName}): placement={def.Placement}, links={node._craftingIngredientLinks?.Count ?? 0}");
    }

    private static void ConfigureRecipe(StructureRecipe recipe, TvBlueprintDef def)
    {
        var vanillaRef = def.Placement == TvPlacementKind.Wall
            ? FindVanillaWallReference() ?? FindVanillaIndoorReference()
            : FindVanillaIndoorReference();

        if (vanillaRef != null)
        {
            recipe._areaMask = vanillaRef._areaMask;
            recipe._useAreaMask = vanillaRef._useAreaMask;
            recipe._useOverrideOverlapsLayerMask = vanillaRef._useOverrideOverlapsLayerMask;
            recipe._overrideOverlapsLayerMask = vanillaRef._overrideOverlapsLayerMask;
            recipe._multiPlaceGroundLayerMasks = vanillaRef._multiPlaceGroundLayerMasks;
            recipe._multiPlaceLookLookHitLayerMasks = vanillaRef._multiPlaceLookLookHitLayerMasks;
            recipe._craftCompleteAudioEvent = vanillaRef._craftCompleteAudioEvent;
        }

        recipe._displayName = def.DisplayName;
        recipe._localizationId = $"SOTFWOODTV_{def.RecipeId}";
        recipe._category = StructureRecipe.CategoryType.Decoration;
        recipe._isDiscovered = true;
        recipe._isDiscoveredInCreative = true;
        recipe._placeMode = StructureRecipe.PlaceModeType.Single;
        recipe._canBeRotated = true;
        recipe._autoFoundation = false;
        recipe._isTreeStructure = false;
        recipe._allowsNonTreePlacement = true;
        recipe._allowsTreePlacement = false;
        recipe._allowParentingWithFreeFormStructures = true;
        recipe._allowParentingWithScrewStructures = true;
        recipe._allowParentingWithDynamicObjects = true;
        recipe._blockPlacementUnderwater = true;
        recipe._useOverridePlacementSize = false;
        recipe._forceUp = true;

        if (def.Placement == TvPlacementKind.Wall)
        {
            recipe._anchor = StructureRecipe.AnchorType.Back;
            recipe._alignToSurface = true;
        }
        else
        {
            recipe._anchor = StructureRecipe.AnchorType.Bottom;
            recipe._alignToSurface = false;
        }
    }

    private static void ConfigureCraftingNode(StructureCraftingNode node, TvBlueprintDef def)
    {
        var col = node.GetComponent<BoxCollider>();
        if (col != null)
        {
            col.center = def.NodeBoxCenter;
            col.size = def.NodeBoxSize;
        }

        var gop = node.GetComponent<GroundOffsetProvider>();
        if (gop != null)
        {
            var anchorRoot = new GameObject("SotfWoodTv_GroundAnchors");
            anchorRoot.transform.SetParent(node.transform, false);
            var anchors = new Il2CppSystem.Collections.Generic.List<Transform>();

            void AddAnchor(string n, Vector3 localPos)
            {
                var a = new GameObject(n);
                a.transform.SetParent(anchorRoot.transform, false);
                a.transform.localPosition = localPos;
                anchors.Add(a.transform);
            }

            AddAnchor("Center", Vector3.zero);
            if (def.Placement == TvPlacementKind.Floor && def.AnchorRadius >= 0.14f)
            {
                float r = def.AnchorRadius;
                AddAnchor("FootFL", new Vector3(-r, 0f,  r));
                AddAnchor("FootFR", new Vector3( r, 0f,  r));
                AddAnchor("FootBL", new Vector3(-r, 0f, -r));
                AddAnchor("FootBR", new Vector3( r, 0f, -r));
            }
            gop.SetGroundAnchors(anchors);

            var indoorRef = FindVanillaIndoorReference();
            var refGop = indoorRef?._structureNodePrefab?.GetComponent<GroundOffsetProvider>();
            if (refGop != null)
            {
                gop._groundLayers = refGop._groundLayers;
                gop._alsoCheckRecipeAnchors = refGop._alsoCheckRecipeAnchors;
            }
        }

        var uiLoc = node.transform.Find("StructureInteractionObjects/UiLocator");
        if (uiLoc != null)
            uiLoc.localPosition = def.BuiltBoxCenter;

        node.InitColliders();
    }

    private static void ConfigureBuiltPrefab(GameObject? builtPrefab, TvBlueprintDef def)
    {
        if (builtPrefab == null) return;

        foreach (var swapper in builtPrefab.GetComponentsInChildren<StructureGhostSwapper>(true))
            UnityEngine.Object.DestroyImmediate(swapper);

        var col = builtPrefab.GetComponent<BoxCollider>() ?? builtPrefab.AddComponent<BoxCollider>();
        col.center = def.BuiltBoxCenter;
        col.size = def.BuiltBoxSize;

        var dest = builtPrefab.GetComponent<ScrewStructureDestruction>();
        var vanillaBuilt = FindVanillaIndoorReference()?._builtPrefab;
        var vanillaDest = vanillaBuilt != null ? vanillaBuilt.GetComponent<ScrewStructureDestruction>() : null;
        if (dest != null)
        {
            if (vanillaDest != null)
            {
                dest._impactMaterialType = vanillaDest._impactMaterialType;
                dest._impactParticleType = vanillaDest._impactParticleType;
                dest._basicHitDamage = vanillaDest._basicHitDamage > 0 ? vanillaDest._basicHitDamage : 20;
                dest._explosionsDamage = vanillaDest._explosionsDamage > 0 ? vanillaDest._explosionsDamage : 100;
            }
            else
            {
                dest._basicHitDamage = 20;
                dest._explosionsDamage = 100;
            }
            dest._structureHp = (int)def.StructureHp;
            dest._autoRepairHp = false;
        }
    }

    public static void EnsureBookPages()
    {
        ApplyLocalization();

        var heldBook = ItemTools.GetHeldPrefab(ItemTools.Identifiers.BlueprintBook);
        var ctrl = heldBook != null ? heldBook.GetComponent<BlueprintBookController>() : null;
        if (ctrl == null || ctrl._pages == null || ctrl._pages._pages == null) return;

        int added = 0, updated = 0;
        var pages = ctrl._pages._pages;

        foreach (var pageDef in TvCatalog.BookPages)
        {
            var topRecipe = FindRecipe(pageDef.TopRecipeId);
            var bottomRecipe = FindRecipe(pageDef.BottomRecipeId);
            if (topRecipe == null || bottomRecipe == null) continue;

            var topDef = TvCatalog.Get(pageDef.TopRecipeId);
            var botDef = TvCatalog.Get(pageDef.BottomRecipeId);
            EnsureRecipeLocalization(topRecipe, topDef);
            EnsureRecipeLocalization(bottomRecipe, botDef);
            SetBookLocEntry(PageTitleKey, PageTitleVi);

            var pageTex = LoadOrBuildPageTexture(pageDef);
            if (pageTex == null) continue;

            BlueprintBookPageData? existing = null;
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                if (p != null && p._topRecipe != null && p._topRecipe._id == pageDef.TopRecipeId)
                {
                    existing = p;
                    break;
                }
            }

            if (existing != null)
            {
                existing._topRecipe = topRecipe;
                existing._bottomRecipe = bottomRecipe;
                existing._pageImage = pageTex;
                existing._pageTitleLocalizationId = PageTitleKey;
                updated++;
                continue;
            }

            string prevLoc = CustomBlueprintManager.NextLocalizationString;
            try
            {
                CustomBlueprintManager.NextLocalizationString = PageTitleKey;
                CustomBlueprintManager.CreateBookPage(topRecipe, bottomRecipe, pageTex);
                // Re-apply Vietnamese localization because CreateBookPage calls InitRecipeLocalization
                EnsureRecipeLocalization(topRecipe, topDef);
                EnsureRecipeLocalization(bottomRecipe, botDef);
                SetBookLocEntry(PageTitleKey, PageTitleVi);
                added++;
            }
            finally
            {
                CustomBlueprintManager.NextLocalizationString = prevLoc;
            }
        }

        RLog.Msg($"[SotfWoodTv] Blueprint book pages ready: added={added}, updated={updated}, totalBookPages={pages.Count}.");
    }

    private static StructureRecipe? FindRecipe(int recipeId)
    {
        var r = ConstructionTools.GetRecipe(recipeId);
        if (r != null) return r;
        var processed = CustomBlueprintManager.GetProcessedRecipes();
        if (processed != null)
        {
            foreach (var p in processed)
                if (p != null && p._id == recipeId) return p;
        }
        return null;
    }

    private static Texture2D? LoadOrBuildPageTexture(TvBookPageDef pageDef)
    {
        if (PageTextureCache.TryGetValue(pageDef.PageNumber, out var cached) && cached != null)
            return cached;

        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(pageDef.ResourceName);
            if (stream == null)
            {
                RLog.Warning($"[SotfWoodTv] Missing embedded book page texture: {pageDef.ResourceName}");
                return null;
            }
            using var ms = new MemoryStream();
            stream.CopyTo(ms);

            var tex = new Texture2D(1024, 1024, TextureFormat.RGBA32, false)
            {
                name = $"SotfWoodTv_BookPage_{pageDef.PageNumber}",
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            if (!ImageConversion.LoadImage(tex, ms.ToArray(), false))
                return null;

            StampIngredientIcons(tex, TvCatalog.Get(pageDef.TopRecipeId), isTop: true);
            StampIngredientIcons(tex, TvCatalog.Get(pageDef.BottomRecipeId), isTop: false);
            tex.Apply(false, false);

            PageTextureCache[pageDef.PageNumber] = tex;
            RLog.Msg($"[SotfWoodTv] Loaded TV book page {pageDef.PageNumber} ({tex.width}x{tex.height}) with live game icons.");
            return tex;
        }
        catch (Exception ex)
        {
            RLog.Error($"[SotfWoodTv] LoadOrBuildPageTexture({pageDef.PageNumber}) failed: {ex}");
            return null;
        }
    }

    private static void StampIngredientIcons(Texture2D page, TvBlueprintDef def, bool isTop)
    {
        int count = def.Ingredients.Length;
        int[] rowY = count switch
        {
            1 => isTop ? new[] { 350 } : new[] { 734 },
            2 => isTop ? new[] { 304, 390 } : new[] { 710, 796 },
            _ => isTop ? new[] { 266, 350, 434 } : new[] { 650, 734, 818 }
        };
        int iconSize = count >= 3 ? 64 : 72;
        const int centerPngX = 418;

        for (int i = 0; i < Math.Min(count, rowY.Length); i++)
            StampItemIcon(page, def.Ingredients[i].ItemId, centerPngX, rowY[i], iconSize);
    }

    private static void StampItemIcon(Texture2D page, int itemId, int centerPngX, int centerPngY, int size)
    {
        try
        {
            var (iconTex, outlineTex) = ItemTools.GetIcon(itemId);
            var src = iconTex ?? outlineTex;
            if (src == null)
            {
                RLog.Warning($"[SotfWoodTv] No in-game icon texture for item {itemId}.");
                return;
            }

            float aspect = src.height > 0 ? (float)src.width / src.height : 1f;
            int drawW = aspect >= 1f ? size : Mathf.Max(8, Mathf.RoundToInt(size * aspect));
            int drawH = aspect >= 1f ? Mathf.Max(8, Mathf.RoundToInt(size / aspect)) : size;

            var rt = RenderTexture.GetTemporary(drawW, drawH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prevRt = RenderTexture.active;
            Texture2D? readable = null;
            try
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
                Graphics.Blit(src, rt);

                readable = new Texture2D(drawW, drawH, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, drawW, drawH), 0, 0);
                readable.Apply(false, false);

                int destX0 = centerPngX - drawW / 2;
                int destY0 = (page.height - centerPngY) - drawH / 2;

                bool tintDark = iconTex == null;
                if (!tintDark)
                {
                    float sumLum = 0f, maxChroma = 0f;
                    int vis = 0;
                    for (int y = 0; y < drawH; y += 2)
                    {
                        for (int x = 0; x < drawW; x += 2)
                        {
                            var p = readable.GetPixel(x, y);
                            if (p.a < 0.25f) continue;
                            vis++;
                            sumLum += 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
                            float hi = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                            float lo = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                            if (hi - lo > maxChroma) maxChroma = hi - lo;
                        }
                    }
                    if (vis > 0 && (sumLum / vis) > 0.85f && maxChroma < 0.08f)
                        tintDark = true;
                }

                var inkTint = new Color(0.28f, 0.22f, 0.17f, 1f);
                for (int y = 0; y < drawH; y++)
                {
                    int py = destY0 + y;
                    if (py < 0 || py >= page.height) continue;
                    for (int x = 0; x < drawW; x++)
                    {
                        int px = destX0 + x;
                        if (px < 0 || px >= page.width) continue;
                        var s = readable.GetPixel(x, y);
                        if (s.a < 0.02f) continue;
                        if (tintDark)
                            s = new Color(s.r * inkTint.r, s.g * inkTint.g, s.b * inkTint.b, s.a);
                        var d = page.GetPixel(px, py);
                        float a = s.a;
                        page.SetPixel(px, py, new Color(
                            s.r * a + d.r * (1f - a),
                            s.g * a + d.g * (1f - a),
                            s.b * a + d.b * (1f - a),
                            1f));
                    }
                }
            }
            finally
            {
                RenderTexture.active = prevRt;
                RenderTexture.ReleaseTemporary(rt);
                if (readable != null) UnityEngine.Object.Destroy(readable);
            }
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfWoodTv] Failed stamping icon for item {itemId}: {ex.Message}");
        }
    }

    private static StructureRecipe? FindVanillaIndoorReference()
    {
        if (StructureCraftingSystem.TryGetInstance(out var sys) && sys?._recipeDatabase?._recipes != null)
        {
            StructureRecipe? fallback = null;
            foreach (var r in sys._recipeDatabase._recipes)
            {
                if (r == null || r._id >= 700000) continue;
                string n = r.name ?? "";
                if (n.Contains("StickChair", StringComparison.OrdinalIgnoreCase)
                    || n.Contains("Table", StringComparison.OrdinalIgnoreCase)
                    || n.Contains("Planter", StringComparison.OrdinalIgnoreCase))
                {
                    if (r._allowParentingWithFreeFormStructures && !r._useFreeFormStructures)
                        return r;
                    fallback ??= r;
                }
            }
            if (fallback != null) return fallback;
        }
        return ConstructionTools.GetRecipe(40) ?? ConstructionTools.GetRecipe(25);
    }

    private static StructureRecipe? FindVanillaWallReference()
    {
        if (StructureCraftingSystem.TryGetInstance(out var sys) && sys?._recipeDatabase?._recipes != null)
        {
            StructureRecipe? fallback = null;
            foreach (var r in sys._recipeDatabase._recipes)
            {
                if (r == null || r._id >= 700000) continue;
                string n = r.name ?? "";
                if (n.Contains("WallTorch", StringComparison.OrdinalIgnoreCase)
                    || n.Contains("Trophy", StringComparison.OrdinalIgnoreCase)
                    || n.Contains("WallShelf", StringComparison.OrdinalIgnoreCase))
                {
                    if (r._anchor == StructureRecipe.AnchorType.Back)
                        return r;
                    fallback ??= r;
                }
            }
            if (fallback != null) return fallback;
        }
        return FindVanillaIndoorReference();
    }
}
