using UnityEngine;

namespace SotfDecor;

public enum DecorPlacementKind
{
    Floor,              // Standard ground / indoor wooden floor / deck placement
    Tabletop,           // Small props snapping cleanly onto tables, shelves, mantels, rugs, floors, and ground
    MultiSurfaceLight,  // Lantern: stands on tables/floors/ground, hangs on walls/posts/tree trunks, or hangs from ceilings
    Wall,               // Wall / door / fireplace / tree-trunk back-anchored placement
    Rug,                // Thin floor / carpet placement (minimal collision height)
}

public enum DecorInteractionKind
{
    None,
    ToggleLight,    // Press E to toggle point light + glowing bulbs/flames
    StringLight,    // Press E to stretch 2nd endpoint (0.5..25 m), R to toggle light
    GiftBox,        // Press E holding item to wrap/store, or empty hand to open/take
    GreetingSign,   // Press E to edit Vietnamese greeting text
    SledSeat,       // Sittable via cloned SeatTrigger from vanilla chair
}

public readonly record struct IngredientSpec(int ItemId, int Count, int RefundCount);

public sealed record DecorItemDef(
    int RecipeId,
    string AssetId,
    string InternalRecipeName,
    string LocKey,
    string DisplayName,
    DecorPlacementKind Placement,
    DecorInteractionKind Interaction,
    int StructureHp,
    float MinPlaceDistance,
    Vector3 BuiltBoxCenter,
    Vector3 BuiltBoxSize,
    Vector3 NodeBoxCenter,
    Vector3 NodeBoxSize,
    float GroundAnchorRadius,
    Vector3 UiLocatorOffset,
    IngredientSpec[] Ingredients,
    Vector3? LightLocalPos = null,
    float LightLumens = 0f,
    float LightRange = 0f,
    Color? LightColor = null
);

public sealed record DecorBookPageDef(
    int PageNumber,
    string PageLocKey,
    string PageTitle,
    string ResourceName,
    int TopRecipeId,
    int BottomRecipeId
);

/// <summary>
/// Single source of truth for all 14 SotfDecor Phase 2b Christmas items and 7 Blueprint Book pages.
/// Every recipe ID is registered in sotf-mod-suite/docs/registry.md (771010–771140).
/// </summary>
public static class DecorCatalog
{
    public const int ItemLog = 78;
    public const int ItemStick = 392;
    public const int ItemLogPlank = 395;
    public const int ItemRope = 403;
    public const int ItemCloth = 415;
    public const int ItemWire = 418;
    public const int ItemDuctTape = 419;
    public const int ItemSmallRock = 476;
    public const int ItemLeaf = 484;
    public const int ItemLightBulb = 635;

    public const int SmallTreeId = 771010;
    public const int GiftBoxId = 771020;
    public const int LargeTreeId = 771030;
    public const int StringLightsId = 771040;
    public const int WreathId = 771050;
    public const int StockingId = 771060;
    public const int SnowmanId = 771070;
    public const int LanternId = 771080;
    public const int WoodenSantaId = 771090;
    public const int GreetingSignId = 771100;
    public const int ChristmasRugId = 771110;
    public const int WoodenReindeerId = 771120;
    public const int SantaSledId = 771130;
    public const int CandleTrioId = 771140;

    private static readonly Color WarmTreeLight = new(1.00f, 0.74f, 0.44f);
    private static readonly Color WarmCandleLight = new(1.00f, 0.66f, 0.30f);

    public static readonly DecorItemDef[] Items =
    {
        // Page 1: Small Tree + Gift Box (Phase 2a IDs preserved!)
        new(
            RecipeId: SmallTreeId, AssetId: "small_tree", InternalRecipeName: "SotfDecorSmallTreeRecipe",
            LocKey: "SOTFDECOR_SMALL_TREE", DisplayName: "Cây thông nhỏ",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.ToggleLight,
            StructureHp: 40, MinPlaceDistance: 1.4f,
            BuiltBoxCenter: new(0f, 0.92f, 0f), BuiltBoxSize: new(0.92f, 1.84f, 0.92f),
            NodeBoxCenter: new(0f, 1.05f, 0f), NodeBoxSize: new(0.62f, 1.36f, 0.62f),
            GroundAnchorRadius: 0.14f, UiLocatorOffset: new(0f, 0.95f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemStick, 6, 3), new IngredientSpec(ItemLeaf, 10, 5) },
            LightLocalPos: new(0f, 1.32f, 0f), LightLumens: 3000f, LightRange: 6.5f, LightColor: WarmTreeLight
        ),
        new(
            RecipeId: GiftBoxId, AssetId: "gift_box", InternalRecipeName: "SotfDecorGiftBoxRecipe",
            LocKey: "SOTFDECOR_GIFT_BOX", DisplayName: "Hộp quà",
            Placement: DecorPlacementKind.Tabletop, Interaction: DecorInteractionKind.GiftBox,
            StructureHp: 20, MinPlaceDistance: 0.9f,
            BuiltBoxCenter: new(0f, 0.26f, 0f), BuiltBoxSize: new(0.48f, 0.52f, 0.48f),
            NodeBoxCenter: new(0f, 0.30f, 0f), NodeBoxSize: new(0.30f, 0.18f, 0.30f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0.34f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemCloth, 2, 1), new IngredientSpec(ItemDuctTape, 1, 1) }
        ),

        // Page 2: Large Tree + String Lights
        new(
            RecipeId: LargeTreeId, AssetId: "large_tree", InternalRecipeName: "SotfDecorLargeTreeRecipe",
            LocKey: "SOTFDECOR_LARGE_TREE", DisplayName: "Cây thông lớn",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.ToggleLight,
            StructureHp: 80, MinPlaceDistance: 2.2f,
            BuiltBoxCenter: new(0f, 1.72f, 0f), BuiltBoxSize: new(1.80f, 3.44f, 1.80f),
            NodeBoxCenter: new(0f, 1.88f, 0f), NodeBoxSize: new(1.05f, 2.80f, 1.05f),
            GroundAnchorRadius: 0.22f, UiLocatorOffset: new(0f, 1.45f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemStick, 14, 7), new IngredientSpec(ItemLeaf, 25, 12) },
            LightLocalPos: new(0f, 2.25f, 0f), LightLumens: 5200f, LightRange: 10.5f, LightColor: WarmTreeLight
        ),
        new(
            RecipeId: StringLightsId, AssetId: "string_lights", InternalRecipeName: "SotfDecorStringLightsRecipe",
            LocKey: "SOTFDECOR_STRING_LIGHTS", DisplayName: "Dây đèn Noel",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.StringLight,
            StructureHp: 25, MinPlaceDistance: 1.2f,
            BuiltBoxCenter: new(0f, 0.84f, 0.08f), BuiltBoxSize: new(0.44f, 1.66f, 0.48f),
            NodeBoxCenter: new(0f, 0.96f, 0f), NodeBoxSize: new(0.28f, 1.24f, 0.28f),
            GroundAnchorRadius: 0.08f, UiLocatorOffset: new(0f, 1.05f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemWire, 2, 1), new IngredientSpec(ItemLightBulb, 1, 1) },
            LightLocalPos: new(0f, 1.42f, 0.18f), LightLumens: 2600f, LightRange: 7.5f, LightColor: WarmTreeLight
        ),

        // Page 3: Wreath + Stocking (wall / door / fireplace hangings)
        new(
            RecipeId: WreathId, AssetId: "wreath", InternalRecipeName: "SotfDecorWreathRecipe",
            LocKey: "SOTFDECOR_WREATH", DisplayName: "Vòng nguyệt quế",
            Placement: DecorPlacementKind.Wall, Interaction: DecorInteractionKind.None,
            StructureHp: 20, MinPlaceDistance: 1.0f,
            BuiltBoxCenter: new(0f, 0f, 0.07f), BuiltBoxSize: new(0.74f, 0.74f, 0.16f),
            NodeBoxCenter: new(0f, 0f, 0.12f), NodeBoxSize: new(0.56f, 0.56f, 0.14f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0f, 0.12f),
            Ingredients: new[] { new IngredientSpec(ItemStick, 2, 1), new IngredientSpec(ItemLeaf, 8, 4) }
        ),
        new(
            RecipeId: StockingId, AssetId: "stocking", InternalRecipeName: "SotfDecorStockingRecipe",
            LocKey: "SOTFDECOR_STOCKING", DisplayName: "Tất treo Noel",
            Placement: DecorPlacementKind.Wall, Interaction: DecorInteractionKind.None,
            StructureHp: 15, MinPlaceDistance: 1.0f,
            BuiltBoxCenter: new(0.03f, 0f, 0.07f), BuiltBoxSize: new(0.38f, 0.58f, 0.15f),
            NodeBoxCenter: new(0.03f, 0f, 0.12f), NodeBoxSize: new(0.30f, 0.46f, 0.12f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0f, 0.12f),
            Ingredients: new[] { new IngredientSpec(ItemCloth, 2, 1) }
        ),

        // Page 4: Snowman + Wooden Santa
        new(
            RecipeId: SnowmanId, AssetId: "snowman", InternalRecipeName: "SotfDecorSnowmanRecipe",
            LocKey: "SOTFDECOR_SNOWMAN", DisplayName: "Người tuyết",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.None,
            StructureHp: 35, MinPlaceDistance: 1.4f,
            BuiltBoxCenter: new(0f, 0.80f, 0f), BuiltBoxSize: new(0.86f, 1.60f, 0.82f),
            NodeBoxCenter: new(0f, 0.96f, 0f), NodeBoxSize: new(0.58f, 1.24f, 0.58f),
            GroundAnchorRadius: 0.16f, UiLocatorOffset: new(0f, 0.92f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemSmallRock, 6, 3), new IngredientSpec(ItemStick, 2, 1), new IngredientSpec(ItemCloth, 1, 1) }
        ),
        new(
            RecipeId: WoodenSantaId, AssetId: "wooden_santa", InternalRecipeName: "SotfDecorWoodenSantaRecipe",
            LocKey: "SOTFDECOR_WOODEN_SANTA", DisplayName: "Ông già Noel gỗ",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.None,
            StructureHp: 55, MinPlaceDistance: 1.4f,
            BuiltBoxCenter: new(0f, 0.76f, 0f), BuiltBoxSize: new(0.76f, 1.52f, 0.76f),
            NodeBoxCenter: new(0f, 0.92f, 0f), NodeBoxSize: new(0.54f, 1.18f, 0.54f),
            GroundAnchorRadius: 0.16f, UiLocatorOffset: new(0f, 0.90f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemLog, 1, 1), new IngredientSpec(ItemCloth, 3, 2) }
        ),

        // Page 5: Wooden Reindeer + Santa Sled
        new(
            RecipeId: WoodenReindeerId, AssetId: "wooden_reindeer", InternalRecipeName: "SotfDecorWoodenReindeerRecipe",
            LocKey: "SOTFDECOR_WOODEN_REINDEER", DisplayName: "Tuần lộc gỗ",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.None,
            StructureHp: 50, MinPlaceDistance: 1.5f,
            BuiltBoxCenter: new(0f, 0.72f, 0.04f), BuiltBoxSize: new(0.68f, 1.44f, 1.18f),
            NodeBoxCenter: new(0f, 0.88f, 0.04f), NodeBoxSize: new(0.48f, 1.10f, 0.84f),
            GroundAnchorRadius: 0.18f, UiLocatorOffset: new(0f, 0.86f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemLog, 1, 1), new IngredientSpec(ItemStick, 6, 3) }
        ),
        new(
            RecipeId: SantaSledId, AssetId: "santa_sled", InternalRecipeName: "SotfDecorSantaSledRecipe",
            LocKey: "SOTFDECOR_SANTA_SLED", DisplayName: "Xe trượt tuyết",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.SledSeat,
            StructureHp: 70, MinPlaceDistance: 1.9f,
            BuiltBoxCenter: new(0f, 0.48f, 0f), BuiltBoxSize: new(0.96f, 0.96f, 1.90f),
            NodeBoxCenter: new(0f, 0.64f, 0f), NodeBoxSize: new(0.72f, 0.62f, 1.36f),
            GroundAnchorRadius: 0.22f, UiLocatorOffset: new(0f, 0.62f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemLogPlank, 3, 2), new IngredientSpec(ItemRope, 1, 1) }
        ),

        // Page 6: Lantern + Candle Trio
        new(
            RecipeId: LanternId, AssetId: "lantern", InternalRecipeName: "SotfDecorLanternRecipe",
            LocKey: "SOTFDECOR_LANTERN", DisplayName: "Đèn lồng Noel",
            Placement: DecorPlacementKind.MultiSurfaceLight, Interaction: DecorInteractionKind.ToggleLight,
            StructureHp: 20, MinPlaceDistance: 0.8f,
            BuiltBoxCenter: new(0f, 0.26f, 0f), BuiltBoxSize: new(0.28f, 0.52f, 0.28f),
            NodeBoxCenter: new(0f, 0.28f, 0f), NodeBoxSize: new(0.18f, 0.18f, 0.18f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0.34f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemStick, 1, 1), new IngredientSpec(ItemCloth, 1, 1) },
            LightLocalPos: new(0f, 0.24f, 0f), LightLumens: 2400f, LightRange: 6.5f, LightColor: WarmCandleLight
        ),
        new(
            RecipeId: CandleTrioId, AssetId: "candle_trio", InternalRecipeName: "SotfDecorCandleTrioRecipe",
            LocKey: "SOTFDECOR_CANDLE_TRIO", DisplayName: "Cụm nến Noel",
            Placement: DecorPlacementKind.Tabletop, Interaction: DecorInteractionKind.ToggleLight,
            StructureHp: 18, MinPlaceDistance: 0.8f,
            BuiltBoxCenter: new(0f, 0.18f, 0f), BuiltBoxSize: new(0.42f, 0.36f, 0.42f),
            NodeBoxCenter: new(0f, 0.26f, 0f), NodeBoxSize: new(0.28f, 0.16f, 0.28f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0.28f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemStick, 1, 1), new IngredientSpec(ItemCloth, 1, 1) },
            LightLocalPos: new(0f, 0.32f, 0f), LightLumens: 1800f, LightRange: 5.5f, LightColor: WarmCandleLight
        ),

        // Page 7: Greeting Sign + Christmas Rug
        new(
            RecipeId: GreetingSignId, AssetId: "greeting_sign", InternalRecipeName: "SotfDecorGreetingSignRecipe",
            LocKey: "SOTFDECOR_GREETING_SIGN", DisplayName: "Biển chữ Noel",
            Placement: DecorPlacementKind.Floor, Interaction: DecorInteractionKind.GreetingSign,
            StructureHp: 45, MinPlaceDistance: 1.5f,
            BuiltBoxCenter: new(0f, 0.82f, 0f), BuiltBoxSize: new(1.18f, 1.64f, 0.44f),
            NodeBoxCenter: new(0f, 0.98f, 0f), NodeBoxSize: new(0.84f, 1.24f, 0.28f),
            GroundAnchorRadius: 0.18f, UiLocatorOffset: new(0f, 1.04f, 0.10f),
            Ingredients: new[] { new IngredientSpec(ItemLogPlank, 1, 1), new IngredientSpec(ItemStick, 2, 1) },
            LightLocalPos: new(0f, 1.32f, 0.24f), LightLumens: 1100f, LightRange: 4.0f, LightColor: WarmCandleLight
        ),
        new(
            RecipeId: ChristmasRugId, AssetId: "christmas_rug", InternalRecipeName: "SotfDecorChristmasRugRecipe",
            LocKey: "SOTFDECOR_CHRISTMAS_RUG", DisplayName: "Thảm Noel",
            Placement: DecorPlacementKind.Rug, Interaction: DecorInteractionKind.None,
            StructureHp: 25, MinPlaceDistance: 1.6f,
            BuiltBoxCenter: new(0f, 0.010f, 0f), BuiltBoxSize: new(2.14f, 0.020f, 1.40f),
            NodeBoxCenter: new(0f, 0.34f, 0f), NodeBoxSize: new(1.20f, 0.14f, 0.80f),
            GroundAnchorRadius: 0f, UiLocatorOffset: new(0f, 0.25f, 0f),
            Ingredients: new[] { new IngredientSpec(ItemCloth, 4, 2) }
        ),
    };

    public static readonly DecorBookPageDef[] BookPages =
    {
        new(1, "SOTFDECOR_PAGE_NOEL_1", "ĐỒ NOEL", "decor_book_page_1.png", SmallTreeId,      GiftBoxId),
        new(2, "SOTFDECOR_PAGE_NOEL_2", "ĐỒ NOEL", "decor_book_page_2.png", LargeTreeId,      StringLightsId),
        new(3, "SOTFDECOR_PAGE_NOEL_3", "ĐỒ NOEL", "decor_book_page_3.png", WreathId,         StockingId),
        new(4, "SOTFDECOR_PAGE_NOEL_4", "ĐỒ NOEL", "decor_book_page_4.png", SnowmanId,        WoodenSantaId),
        new(5, "SOTFDECOR_PAGE_NOEL_5", "ĐỒ NOEL", "decor_book_page_5.png", WoodenReindeerId, SantaSledId),
        new(6, "SOTFDECOR_PAGE_NOEL_6", "ĐỒ NOEL", "decor_book_page_6.png", LanternId,        CandleTrioId),
        new(7, "SOTFDECOR_PAGE_NOEL_7", "ĐỒ NOEL", "decor_book_page_7.png", GreetingSignId,   ChristmasRugId),
    };

    private static readonly Dictionary<int, DecorItemDef> ById = Items.ToDictionary(i => i.RecipeId);

    public static bool TryGet(int recipeId, out DecorItemDef def) => ById.TryGetValue(recipeId, out def!);
    public static DecorItemDef Get(int recipeId) => ById[recipeId];
}
