using UnityEngine;

namespace SotfWoodTv;

public enum TvPlacementKind
{
    Floor,
    Tabletop,
    Wall
}

public sealed record TvIngredientSpec(int ItemId, int BuildCount, int RefundCount);

public sealed record TvScreenRect(float CenterX, float CenterY, float CenterZ, float Width, float Height);

public sealed class TvBlueprintDef
{
    public int RecipeId { get; init; }
    public string AssetId { get; init; } = "";
    public string RecipeName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public TvPlacementKind Placement { get; init; }
    public bool IsVideoScreen { get; init; }
    public bool IsSpeaker { get; init; }
    public float StructureHp { get; init; } = 35f;
    public Vector3 BuiltBoxCenter { get; init; }
    public Vector3 BuiltBoxSize { get; init; }
    public Vector3 NodeBoxCenter { get; init; }
    public Vector3 NodeBoxSize { get; init; }
    public float AnchorRadius { get; init; } = 0.25f;
    public float WallFlushOffset { get; init; } = 0.008f;
    public TvScreenRect? ScreenRect { get; init; }
    public TvIngredientSpec[] Ingredients { get; init; } = Array.Empty<TvIngredientSpec>();
}

public sealed record TvBookPageDef(int PageNumber, string ResourceName, int TopRecipeId, int BottomRecipeId);

/// <summary>
/// Authoritative catalog for the 4 Phase 3 buildable TV & audio blueprints across 2 Blueprint Book pages ("TV & RẠP").
/// All recipe IDs (772010–772040) are registered in docs/registry.md.
/// </summary>
public static class TvCatalog
{
    public const int ItemStick = 392;
    public const int ItemLogPlank = 395;
    public const int ItemCircuitBoard = 416;
    public const int ItemWire = 418;

    public const int TvSmallId = 772010;
    public const int TvWallId = 772020;
    public const int TvCinemaId = 772030;
    public const int TvSpeakerId = 772040;

    public static readonly TvBlueprintDef[] All =
    {
        new()
        {
            RecipeId = TvSmallId,
            AssetId = "tv_small",
            RecipeName = "SotfWoodTvSmallRecipe",
            DisplayName = "TV ĐỂ BÀN",
            Placement = TvPlacementKind.Tabletop,
            IsVideoScreen = true,
            StructureHp = 35f,
            BuiltBoxCenter = new Vector3(0f, 0.48f, 0f),
            BuiltBoxSize = new Vector3(1.38f, 0.96f, 0.34f),
            NodeBoxCenter = new Vector3(0f, 0.56f, 0f),
            NodeBoxSize = new Vector3(1.26f, 0.62f, 0.30f),
            AnchorRadius = 0.24f,
            ScreenRect = new TvScreenRect(0f, 0.565f, 0.121f, 1.22f, 0.686f),
            Ingredients = new[]
            {
                new TvIngredientSpec(ItemCircuitBoard, 1, 1),
                new TvIngredientSpec(ItemWire, 2, 1),
                new TvIngredientSpec(ItemStick, 4, 2)
            }
        },
        new()
        {
            RecipeId = TvWallId,
            AssetId = "tv_wall",
            RecipeName = "SotfWoodTvWallRecipe",
            DisplayName = "TV TREO TƯỜNG",
            Placement = TvPlacementKind.Wall,
            IsVideoScreen = true,
            StructureHp = 45f,
            BuiltBoxCenter = new Vector3(0f, 0f, 0.08f),
            BuiltBoxSize = new Vector3(2.34f, 1.38f, 0.16f),
            NodeBoxCenter = new Vector3(0f, 0f, 0.10f),
            NodeBoxSize = new Vector3(2.20f, 1.24f, 0.14f),
            AnchorRadius = 0.18f,
            WallFlushOffset = 0.004f,
            ScreenRect = new TvScreenRect(0f, 0.04f, 0.131f, 2.16f, 1.215f),
            Ingredients = new[]
            {
                new TvIngredientSpec(ItemCircuitBoard, 1, 1),
                new TvIngredientSpec(ItemWire, 3, 2),
                new TvIngredientSpec(ItemLogPlank, 2, 1)
            }
        },
        new()
        {
            RecipeId = TvCinemaId,
            AssetId = "tv_cinema",
            RecipeName = "SotfWoodTvCinemaRecipe",
            DisplayName = "MÀN CHIẾU LỚN",
            Placement = TvPlacementKind.Floor,
            IsVideoScreen = true,
            StructureHp = 80f,
            BuiltBoxCenter = new Vector3(0f, 1.60f, 0f),
            BuiltBoxSize = new Vector3(4.52f, 3.22f, 1.12f),
            NodeBoxCenter = new Vector3(0f, 1.72f, 0f),
            NodeBoxSize = new Vector3(4.20f, 2.86f, 0.96f),
            AnchorRadius = 0.72f,
            ScreenRect = new TvScreenRect(0f, 1.90f, 0.151f, 4.20f, 2.3625f),
            Ingredients = new[]
            {
                new TvIngredientSpec(ItemCircuitBoard, 2, 1),
                new TvIngredientSpec(ItemWire, 4, 2),
                new TvIngredientSpec(ItemLogPlank, 6, 3)
            }
        },
        new()
        {
            RecipeId = TvSpeakerId,
            AssetId = "tv_speaker",
            RecipeName = "SotfWoodTvSpeakerRecipe",
            DisplayName = "LOA NGOÀI TV",
            Placement = TvPlacementKind.Tabletop,
            IsSpeaker = true,
            StructureHp = 28f,
            BuiltBoxCenter = new Vector3(0f, 0.39f, 0f),
            BuiltBoxSize = new Vector3(0.42f, 0.78f, 0.37f),
            NodeBoxCenter = new Vector3(0f, 0.50f, 0f),
            NodeBoxSize = new Vector3(0.38f, 0.48f, 0.33f),
            AnchorRadius = 0.14f,
            Ingredients = new[]
            {
                new TvIngredientSpec(ItemCircuitBoard, 1, 1),
                new TvIngredientSpec(ItemWire, 2, 1),
                new TvIngredientSpec(ItemStick, 2, 1)
            }
        }
    };

    public static readonly TvBookPageDef[] BookPages =
    {
        new(1, "tv_book_page_1.png", TvSmallId, TvWallId),
        new(2, "tv_book_page_2.png", TvCinemaId, TvSpeakerId)
    };

    private static readonly Dictionary<int, TvBlueprintDef> ById = All.ToDictionary(d => d.RecipeId);

    public static bool TryGet(int recipeId, out TvBlueprintDef def) => ById.TryGetValue(recipeId, out def);
    public static TvBlueprintDef Get(int recipeId) => ById[recipeId];
}
