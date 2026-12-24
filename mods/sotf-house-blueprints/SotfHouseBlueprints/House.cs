using System.Reflection;
using Construction;
using Endnight.Localization;
using RedLoader;
using Sons.Crafting.Structures;
using SonsSdk;
using SonsSdk.Building;
using SonsSdk.Networking;
using UnityEngine;
using Links = Il2CppSystem.Collections.Generic.List<Sons.Crafting.Structures.StructureCraftingNodeIngredient>;
using Object = UnityEngine.Object;

namespace SotfHouseBlueprints;

/// <summary>
/// One blueprint: a floor, a storey or a whole house. Built the way the game builds its own cabins: a "free form" recipe whose ghost is a set of ordinary
/// logs, floors and walls, so the finished house belongs to the game and not to this mod.
/// </summary>
public class House
{
    // Never change an id: unfinished blueprints in saves and co-op partners refer to it
    // The two ready-made houses are hidden for now (not registered), kept as reference
    public static readonly House[] Samples = { new("GrandLodge", "Nhà gỗ lớn", 770100), new("LogHut", "Chòi gỗ nhỏ", 770110) };

    const int TemplateRecipe = 30; // MediumCabin

    static readonly int[] Items = { 78, 406, 409, 408, 395 };

    public readonly string Name, Title;
    public readonly int RecipeId;
    public string Cost { get; private set; } = "";
    StructureRecipe _recipe;

    readonly string? _design;
    public GameObject Ghost { get; private set; } = null!;

    public House(string name, string title, int recipeId, string? design = null) { Name = name; Title = title; RecipeId = recipeId; _design = design; }

    public void Register()
    {
        if (!_recipe) _recipe = Create();
        CustomBlueprintManager.AddRecipeToDatabase(_recipe);
    }

    StructureRecipe Create()
    {
        var template = ConstructionTools.GetRecipe(TemplateRecipe) ?? throw new Exception("template recipe not found");

        // An inactive parent keeps the prefab asleep while copies of it wake up normally
        var shelf = new GameObject(Name + "Prefab").DontDestroyOnLoad(); shelf.SetActive(false);
        var nodeObject = Object.Instantiate(template._structureNodePrefab, shelf.transform); nodeObject.name = Name + "StructureNode";
        var node = nodeObject.GetComponent<StructureCraftingNode>();
        Object.DestroyImmediate(nodeObject.GetComponentInChildren<FreeFormGhostPrefab>(true).gameObject);

        if (!RuntimeStructureDatabase.TryImportGhostPrefabFromSaveData(Name, ReadDesign(), out var ghost)) throw new Exception("design was not accepted");
        ghost.transform.SetParent(nodeObject.transform, true);

        var ingredients = PrepareGhost(ghost);
        var recipe = Object.Instantiate(template); recipe.name = Name + "Recipe"; recipe.hideFlags = HideFlags.HideAndDontSave;
        recipe._id = RecipeId; recipe._boltPrefabId = RecipeId - 1; recipe._structureNodePrefab = nodeObject;
        recipe._displayName = Title; CustomBlueprintManager.InitRecipeLocalization(recipe);
        recipe._ingredients = new(); node._craftingIngredientLinks.Clear(); node._recipe = recipe;
        // The game accepts materials strictly in link order, so the order below is the order in which the house grows
        foreach (var step in ingredients.GroupBy(i => (stage: Stage(i), i._itemId)).OrderBy(g => g.Key.stage).ThenBy(g => Array.IndexOf(Items, g.Key._itemId)))
        {
            var list = new Links(); foreach (var i in step.OrderBy(i => i.transform.position.y)) list.Add(i);
            node._craftingIngredientLinks.Add(new StructureCraftingNode.CraftingIngredientLink { Ingredient = new() { ItemId = step.Key._itemId, Count = list.Count }, _ingredients = list });
        }
        foreach (var total in ingredients.GroupBy(i => i._itemId).OrderBy(g => Array.IndexOf(Items, g.Key)))
        {
            recipe._ingredients.Add(new() { ItemId = total.Key, Count = total.Count() });
            Cost += (Cost == "" ? "" : ", ") + $"{total.Count()} {ItemName(total.Key)}";
        }

        Ghost = ghost; FitInteractionArea(nodeObject, ghost);
        var anchors = new Il2CppSystem.Collections.Generic.List<Transform>();
        foreach (var foot in ghost.GetComponentsInChildren<FakePilarStructure>(true)) anchors.Add(foot.transform);
        nodeObject.GetComponent<GroundOffsetProvider>().SetGroundAnchors(anchors);

        var entity = nodeObject.GetComponent<BoltEntity>(); entity._prefabId = recipe._boltPrefabId; EntityManager.RegisterPrefab(entity);
        return recipe;
    }

    // foundation, ground floor, walls, ceiling logs, loft and stairs, roof frame, roof, doors
    static int Stage(StructureCraftingNodeIngredient piece)
    {
        var part = piece.GetComponentInParent<Structure>(true); var y = part.transform.position.y; var ground = y < 1.5f;
        return part.GetIl2CppType().Name switch
        {
            nameof(BeamStructure) => ground ? 0 : y < 3f ? 3 : 5,
            nameof(FloorStructure) or nameof(StairsStructure) => ground && part.TryCast<FloorStructure>() != null ? 1 : 4,
            nameof(RampStructure) => 6,
            nameof(DoorStructure) => 7,
            _ => ground ? 2 : 5
        };
    }

    internal static string ItemName(int id) => id switch { 78 => "khúc gỗ", 395 => "tấm ván", 406 => "khúc 1/4", 408 => "khúc 1/2", 409 => "khúc 3/4", _ => "món " + id };

    static List<StructureCraftingNodeIngredient> PrepareGhost(GameObject ghost)
    {
        var result = new List<StructureCraftingNodeIngredient>();
        foreach (var element in ghost.GetComponentsInChildren<StructureElement>(true))
        {
            foreach (var renderer in element.GetComponentsInChildren<Renderer>(true))
                if (renderer.name is not ("TerrainBumpProjector" or "GrassPusher") && !renderer.GetComponent<StructureGhostSwapper>()) renderer.gameObject.AddComponent<StructureGhostSwapper>();
            var item = element._profile && element._profile._item ? element._profile._item._id : 0;
            if (item < 1) continue;
            var ingredient = element.GetComponent<StructureCraftingNodeIngredient>() ?? element.gameObject.AddComponent<StructureCraftingNodeIngredient>();
            ingredient.OnValidate(); ingredient._itemId = item; ingredient._requiresAllPreviousIngredients = false;
            result.Add(ingredient);
        }
        return result;
    }

    // The box in which the player can hand in materials, and which must be free when placing
    const float FloorLevel = 0.45f;

    static void FitInteractionArea(GameObject node, GameObject ghost)
    {
        var first = true; Bounds bounds = default;
        foreach (var structure in ghost.GetComponentsInChildren<Structure>(true))
        {
            if (first) bounds = new Bounds(structure.transform.position, Vector3.zero); else bounds.Encapsulate(structure.transform.position);
            first = false;
        }
        // The game refuses the spot when this box touches the terrain, and it sets the foundation logs half into the ground.
        // Starting at floor level lets the house stand on flat ground; trees, rocks and ground above the floor still block it.
        bounds.SetMinMax(new Vector3(bounds.min.x, FloorLevel, bounds.min.z), Vector3.Max(bounds.max, new Vector3(bounds.max.x, FloorLevel + 1f, bounds.max.z)));
        var box = node.GetComponent<BoxCollider>(); box.center = bounds.center; box.size = bounds.size;
    }

    string ReadDesign()
    {
        if (_design != null) return _design;
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Name + ".json") ?? throw new Exception("design is missing from the mod");
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    }
}
