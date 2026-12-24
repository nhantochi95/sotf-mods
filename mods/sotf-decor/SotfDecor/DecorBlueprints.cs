using System.Reflection;
using HarmonyLib;
using RedLoader;
using Sons.Crafting;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using Sons.Weapon;
using SonsSdk;
using SonsSdk.Building;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering.HighDefinition;

namespace SotfDecor;

/// <summary>
/// Registers all 14 Phase 2b custom buildable Christmas decorations via RedLoader's CustomBlueprintManager,
/// tunes indoor/wall/rug colliders & placement, clones vanilla SeatTrigger for Santa's Sled,
/// and adds 7 deduplicated Vietnamese Blueprint Book pages with runtime in-game item icons.
/// </summary>
public static class DecorBlueprints
{
    private static bool _registered;
    private static readonly Dictionary<int, Texture2D> BookPageTextures = new();

    /// <summary>Called once during OnSdkInitialized.</summary>
    public static void RegisterAll()
    {
        if (_registered) return;
        _registered = true;

        CustomBlueprintManager.OnCraftingNodeCreated.Subscribe(OnCraftingNodeCreated);

        foreach (var def in DecorCatalog.Items)
        {
            try
            {
                var prefab = MeshAssetLoader.LoadPrefab(def);
                CustomBlueprintManager.TryRegister(new ScrewStructureRegistration(prefab, def.RecipeId, def.InternalRecipeName));
            }
            catch (Exception ex)
            {
                RLog.Error($"[SotfDecor] Failed registering {def.AssetId} ({def.RecipeId}): {ex}");
            }
        }

        SotfCore.CoreBlueprintHelper.RegisterNetworkRange(
            DecorCatalog.Items.Min(d => d.RecipeId) - 1, DecorCatalog.Items.Max(d => d.RecipeId));
        RLog.Msg($"[SotfDecor] Registered {DecorCatalog.Items.Length} custom Christmas blueprints.");
    }

    /// <summary>
    /// Called on ESonsScene.Game after CustomBlueprintManager has processed all registrations.
    /// Safe across repeated world entries: never duplicates any of the 7 pages.
    /// </summary>
    public static void EnsureBookPages()
    {
        var heldBook = ItemTools.GetHeldPrefab(ItemTools.Identifiers.BlueprintBook);
        var controller = heldBook != null ? heldBook.GetComponent<BlueprintBookController>() : null;
        if (controller == null || controller._pages == null || controller._pages._pages == null)
        {
            RLog.Error("[SotfDecor] BlueprintBookController or _pages not found.");
            return;
        }

        var pages = controller._pages._pages;
        int added = 0;
        int updated = 0;

        foreach (var pageDef in DecorCatalog.BookPages)
        {
            var topRecipe = FindRecipe(pageDef.TopRecipeId);
            var botRecipe = FindRecipe(pageDef.BottomRecipeId);
            if (topRecipe == null || botRecipe == null)
            {
                RLog.Warning($"[SotfDecor] Book page {pageDef.PageNumber} skipped: top={topRecipe != null}, bot={botRecipe != null}");
                continue;
            }

            var topDef = DecorCatalog.Get(pageDef.TopRecipeId);
            var botDef = DecorCatalog.Get(pageDef.BottomRecipeId);
            EnsureLocalization(topRecipe, topDef);
            EnsureLocalization(botRecipe, botDef);
            AddBookLocEntry(pageDef.PageLocKey, pageDef.PageTitle);

            var pageTex = LoadOrCreateBookPageTexture(pageDef, topDef, botDef);

            // Check if this page already exists in BlueprintBookPages
            BlueprintBookPageData? existing = null;
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                if (p == null) continue;
                bool matchTop = p._topRecipe != null && p._topRecipe._id == pageDef.TopRecipeId;
                bool matchBot = p._bottomRecipe != null && p._bottomRecipe._id == pageDef.BottomRecipeId;
                if (matchTop || matchBot)
                {
                    existing = p;
                    break;
                }
            }

            if (existing != null)
            {
                existing._topRecipe = topRecipe;
                existing._bottomRecipe = botRecipe;
                existing._pageTitleLocalizationId = pageDef.PageLocKey;
                existing._pageImage = pageTex;
                updated++;
                continue;
            }

            string prevLoc = CustomBlueprintManager.NextLocalizationString;
            try
            {
                CustomBlueprintManager.NextLocalizationString = pageDef.PageLocKey;
                CustomBlueprintManager.CreateBookPage(topRecipe, botRecipe, pageTex);
                // Re-apply Vietnamese strings because CreateBookPage calls InitRecipeLocalization
                EnsureLocalization(topRecipe, topDef);
                EnsureLocalization(botRecipe, botDef);
                AddBookLocEntry(pageDef.PageLocKey, pageDef.PageTitle);
                added++;
            }
            finally
            {
                CustomBlueprintManager.NextLocalizationString = prevLoc;
            }
        }

        RLog.Msg($"[SotfDecor] Blueprint book pages ready: added={added}, updated={updated}, totalBookPages={pages.Count}.");
    }

    private static void OnCraftingNodeCreated(StructureCraftingNode node)
    {
        if (node == null || node._recipe == null) return;
        int id = node._recipe._id;
        if (!DecorCatalog.TryGet(id, out var def)) return;

        var recipe = node._recipe;
        ConfigureRecipe(recipe, def);
        ConfigureCraftingNode(node, def);
        ConfigureBuiltPrefab(recipe._builtPrefab, def);

        // Mandatory RedLoader 0.8.6 AsPrefab/PrefabComponentEnabler fix:
        // keep both templates active under our inactive DontDestroyOnLoad shelf so clones wake up enabled & saveable.
        var shelf = MeshAssetLoader.EnsureShelf();
        FixPrefabActivation(node.gameObject, node, shelf);
        if (recipe._builtPrefab != null)
            FixPrefabActivation(recipe._builtPrefab, recipe._builtPrefab.GetComponent<ScrewStructure>(), shelf);

        RLog.Msg($"[SotfDecor] Configured blueprint {id} ({def.DisplayName}): placement={def.Placement}, links={node._craftingIngredientLinks?.Count ?? 0}, nodeEnabled={node.enabled}");
    }

    private static void FixPrefabActivation(GameObject prefab, MonoBehaviour? mainComp, GameObject shelf)
    {
        foreach (var enabler in prefab.GetComponents<UnityUtils.PrefabComponentEnabler>())
            UnityEngine.Object.DestroyImmediate(enabler);
        prefab.transform.SetParent(shelf.transform, false);
        prefab.SetActive(true);
        if (mainComp != null)
            mainComp.enabled = true;
    }

    private static void ConfigureRecipe(StructureRecipe recipe, DecorItemDef def)
    {
        var vanillaRef = def.Placement == DecorPlacementKind.Wall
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
        recipe._minPlaceDistance = def.MinPlaceDistance;
        recipe._maxDistanceMultiplier = 1f;

        if (def.Placement == DecorPlacementKind.Wall)
        {
            recipe._anchor = StructureRecipe.AnchorType.Back;
            recipe._alignToSurface = true;
            recipe._forceUp = true;
        }
        else
        {
            recipe._anchor = StructureRecipe.AnchorType.Bottom;
            recipe._alignToSurface = false;
            recipe._forceUp = true;
        }

        EnsureLocalization(recipe, def);
    }

    private static void ConfigureCraftingNode(StructureCraftingNode node, DecorItemDef def)
    {
        var box = node.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.center = def.NodeBoxCenter;
            box.size = def.NodeBoxSize;
        }

        var gop = node.GetComponent<GroundOffsetProvider>();
        if (gop != null)
        {
            // NEVER destroy GroundOffsetProvider: SinglePlaceOperation dereferences it natively for Bottom recipes!
            // Wall, MultiSurfaceLight, Tabletop, and Rug use a single compact Center anchor while DecorPlacementPatch
            // controls exact raycast snapping & validity.
            var anchorRoot = new GameObject("SotfDecor_GroundAnchors");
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
            if (def.GroundAnchorRadius >= 0.14f)
            {
                float r = def.GroundAnchorRadius;
                AddAnchor("FootFL", new Vector3(-r, 0f, r));
                AddAnchor("FootFR", new Vector3(r, 0f, r));
                AddAnchor("FootBL", new Vector3(-r, 0f, -r));
                AddAnchor("FootBR", new Vector3(r, 0f, -r));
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

        var uiLocator = node.transform.Find("StructureInteractionObjects/UiLocator");
        if (uiLocator != null)
            uiLocator.localPosition = def.UiLocatorOffset;

        node.InitColliders();
    }

    private static void ConfigureBuiltPrefab(GameObject? built, DecorItemDef def)
    {
        if (built == null) return;

        foreach (var swapper in built.GetComponentsInChildren<StructureGhostSwapper>(true))
            UnityEngine.Object.DestroyImmediate(swapper);

        var box = built.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.center = def.BuiltBoxCenter;
            box.size = def.BuiltBoxSize;
        }

        var dest = built.GetComponent<ScrewStructureDestruction>();
        if (dest != null)
        {
            var vanillaDest = FindVanillaDestructionReference();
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
            dest._structureHp = def.StructureHp;
            dest._autoRepairHp = false;
        }

        if (def.LightLocalPos.HasValue && def.LightLumens > 0f)
            AttachDecorLight(built, def.LightLocalPos.Value, def.LightColor ?? new Color(1f, 0.74f, 0.44f), def.LightLumens, def.LightRange);

        if (def.RecipeId == DecorCatalog.GreetingSignId)
        {
            try { DecorSignDisplay.AttachOrUpdate(built.transform, DecorStateStore.DefaultSignText); }
            catch (Exception ex) { RLog.Error($"[SotfDecor] Sign display init failed: {ex}"); }
        }

        if (def.Interaction == DecorInteractionKind.SledSeat)
            TryAttachClonedSeatTrigger(built);
    }

    private static void AttachDecorLight(GameObject built, Vector3 localPos, Color color, float lumens, float range)
    {
        if (built.transform.Find("SotfDecor_DecorLight") != null) return;
        var go = new GameObject("SotfDecor_DecorLight");
        go.transform.SetParent(built.transform, false);
        go.transform.localPosition = localPos;

        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.shadows = LightShadows.None;

        var hd = go.AddComponent<HDAdditionalLightData>();
        hd.SetIntensity(lumens, LightUnit.Lumen);
        hd.range = range;
        hd.fadeDistance = 40f;
        hd.affectsVolumetric = false;
    }

    private static void TryAttachClonedSeatTrigger(GameObject builtSled)
    {
        try
        {
            if (builtSled.GetComponentInChildren<SeatTrigger>(true) != null) return;
            var chairRecipe = FindVanillaChairReference();
            var refSeat = chairRecipe?._builtPrefab?.GetComponentInChildren<SeatTrigger>(true);
            if (refSeat == null)
            {
                RLog.Warning("[SotfDecor] Vanilla chair SeatTrigger not found; Sled will remain decorative.");
                return;
            }

            var clone = UnityEngine.Object.Instantiate(refSeat.gameObject, builtSled.transform, false);
            clone.name = "SotfDecor_SledSeatTrigger";
            clone.transform.localPosition = new Vector3(0f, 0.44f, -0.18f);
            clone.transform.localRotation = Quaternion.identity;

            var st = clone.GetComponent<SeatTrigger>();
            if (st != null)
            {
                st._canFlipFacingBasedOnPlayerFacing = false;
                if (st._sitLocation != null)
                {
                    st._sitLocation.position = clone.transform.position;
                    st._sitLocation.rotation = clone.transform.rotation;
                }
            }
            RLog.Msg($"[SotfDecor] Attached cloned SeatTrigger from {chairRecipe!.name} onto Santa Sled.");
        }
        catch (Exception ex)
        {
            RLog.Warning($"[SotfDecor] Could not attach SeatTrigger to Santa Sled: {ex.Message}");
        }
    }

    private static StructureRecipe? FindRecipe(int recipeId)
    {
        foreach (var r in CustomBlueprintManager.GetProcessedRecipes())
            if (r != null && r._id == recipeId) return r;
        return ConstructionTools.GetRecipe(recipeId);
    }

    private static StructureRecipe? FindVanillaIndoorReference()
    {
        if (!StructureCraftingSystem.TryGetInstance(out var sys) || sys?._recipeDatabase?._recipes == null)
            return null;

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
        return fallback;
    }

    private static StructureRecipe? FindVanillaWallReference()
    {
        if (!StructureCraftingSystem.TryGetInstance(out var sys) || sys?._recipeDatabase?._recipes == null)
            return null;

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
        return fallback;
    }

    private static StructureRecipe? FindVanillaChairReference()
    {
        if (!StructureCraftingSystem.TryGetInstance(out var sys) || sys?._recipeDatabase?._recipes == null)
            return null;

        foreach (var r in sys._recipeDatabase._recipes)
        {
            if (r == null || r._id >= 700000 || r._builtPrefab == null) continue;
            string n = r.name ?? "";
            if (n.Contains("Chair", StringComparison.OrdinalIgnoreCase) || n.Contains("Bench", StringComparison.OrdinalIgnoreCase))
            {
                if (r._builtPrefab.GetComponentInChildren<SeatTrigger>(true) != null)
                    return r;
            }
        }
        return null;
    }

    private static ScrewStructureDestruction? FindVanillaDestructionReference()
    {
        var indoor = FindVanillaIndoorReference();
        var d = indoor?._builtPrefab?.GetComponent<ScrewStructureDestruction>();
        if (d != null) return d;
        return ConstructionTools.GetRecipe(25)?._builtPrefab?.GetComponent<ScrewStructureDestruction>();
    }

    private static void EnsureLocalization(StructureRecipe recipe, DecorItemDef def)
    {
        recipe._displayName = def.DisplayName;
        AddBookLocEntry(def.LocKey, def.DisplayName);
        recipe._localizationId = def.LocKey;
    }

    public static void ReapplyAllBookLocalizations()
    {
        foreach (var pageDef in DecorCatalog.BookPages)
            AddBookLocEntry(pageDef.PageLocKey, pageDef.PageTitle);
        foreach (var def in DecorCatalog.Items)
        {
            AddBookLocEntry(def.LocKey, def.DisplayName);
            var r = FindRecipe(def.RecipeId);
            if (r != null) r._localizationId = def.LocKey;
        }
    }

    [HarmonyPatch(typeof(LocalizationSettings), nameof(LocalizationSettings.InvokeSelectedLocaleChanged))]
    private static class PatchLocaleChanged
    {
        private static void Postfix() => ReapplyAllBookLocalizations();
    }

    private static void AddBookLocEntry(string key, string value)
    {
        AddLocEntry(LocalizationTools.ItemsTable, key, value);
        AddLocEntry(LocalizationTools.BlueprintBookTable, key, value);
    }

    private static void AddLocEntry(UnityEngine.Localization.Tables.StringTable? table, string key, string value)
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
            RLog.Warning($"[SotfDecor] Localization entry '{key}' in '{table.name}' warning: {ex.Message}");
        }
    }

    private static Texture2D LoadOrCreateBookPageTexture(DecorBookPageDef pageDef, DecorItemDef topDef, DecorItemDef botDef)
    {
        if (BookPageTextures.TryGetValue(pageDef.PageNumber, out var cached) && cached != null)
            return cached;

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            name = $"SotfDecor_BookPage_{pageDef.PageNumber}",
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(pageDef.ResourceName);
        if (stream != null)
        {
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            if (ImageConversion.LoadImage(tex, ms.ToArray(), false))
            {
                StampRecipeIcons(tex, topDef.Ingredients, isTop: true);
                StampRecipeIcons(tex, botDef.Ingredients, isTop: false);
                tex.Apply(false, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                BookPageTextures[pageDef.PageNumber] = tex;
                RLog.Msg($"[SotfDecor] Loaded book page {pageDef.PageNumber} ({tex.width}x{tex.height}) with live game icons.");
                return tex;
            }
        }

        // Clean parchment fallback if PNG missing
        tex = new Texture2D(1024, 1024, TextureFormat.RGBA32, false)
        {
            name = $"SotfDecor_BookPageFallback_{pageDef.PageNumber}",
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        var pixels = new Color[1024 * 1024];
        Array.Fill(pixels, new Color(0.91f, 0.88f, 0.80f, 1f));
        tex.SetPixels(pixels);
        StampRecipeIcons(tex, topDef.Ingredients, isTop: true);
        StampRecipeIcons(tex, botDef.Ingredients, isTop: false);
        tex.Apply(false, false);
        BookPageTextures[pageDef.PageNumber] = tex;
        RLog.Warning($"[SotfDecor] Missing embedded page PNG '{pageDef.ResourceName}', used parchment fallback.");
        return tex;
    }

    private static void StampRecipeIcons(Texture2D page, IngredientSpec[] ingredients, bool isTop)
    {
        int[] ys = (isTop, ingredients.Length) switch
        {
            (true, 1)  => new[] { 350 },
            (true, 2)  => new[] { 304, 390 },
            (true, _)  => new[] { 266, 350, 434 },
            (false, 1) => new[] { 734 },
            (false, 2) => new[] { 710, 796 },
            (false, _) => new[] { 650, 734, 818 },
        };
        int size = ingredients.Length >= 3 ? 64 : 72;
        for (int i = 0; i < Math.Min(ingredients.Length, ys.Length); i++)
            StampItemIcon(page, ingredients[i].ItemId, 418, ys[i], size);
    }

    private static void StampItemIcon(Texture2D page, int itemId, int centerPngX, int centerPngY, int size)
    {
        try
        {
            var (iconTex, outlineTex) = ItemTools.GetIcon(itemId);
            var src = iconTex ?? outlineTex;
            if (src == null)
            {
                RLog.Warning($"[SotfDecor] No in-game icon texture for item {itemId}.");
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
            RLog.Warning($"[SotfDecor] Failed stamping icon for item {itemId}: {ex.Message}");
        }
    }
}
