using System.IO.Compression;
using System.Reflection;
using UnityEngine;

namespace SotfHouseBlueprints;

/// <summary>A floor or a storey of nx by nz cells (nx is the long side), with the middle of its footprint as origin.</summary>
public class Part
{
    public const float Cell = 2.26f, StoreyHeight = 2.7f, BeamLevel = 0.22f, PlankLevel = 0.38f;
    public const int MaxCells = 8;
    public enum Kinds { Floor, Storey, StoreyTurned }

    static readonly Dictionary<(Kinds, int, int), Part> Parts = new();
    static readonly Dictionary<int, Part> ByRecipe = new();

    public readonly Kinds Kind;
    public readonly int Nx, Nz;
    public readonly House House;

    // Never change this formula: unfinished blueprints in saves and co-op partners refer to the ids
    Part(Kinds kind, int nx, int nz, string design)
    {
        Kind = kind; Nx = nx; Nz = nz;
        House = new House($"{kind}{nx}x{nz}", $"{(kind == Kinds.Floor ? "Sàn" : "Tầng")} {nx}×{nz} ô", 770200 + ((nz - 1) * MaxCells + nx - 1) * 8 + (int)kind * 2, design);
    }

    public bool IsStorey => Kind != Kinds.Floor;
    /// <summary>The cell that holds the stairs. It is open in the floor above, and so is the cell in front of it.</summary>
    public (int x, int z) Stairs => StairsCell(Kind, Nx, Nz);
    public static (int x, int z) StairsCell(Kinds kind, int nx, int nz) => ((nx - 1) / 2, nz / 2 - (kind == Kinds.StoreyTurned ? 0 : 1));
    /// <summary>Position of a grid corner, relative to the origin.</summary>
    public Vector3 Corner(float x, float z, float height = 0) => new((x - Nx / 2f) * Cell, BeamLevel + height, (z - Nz / 2f) * Cell);

    public static Part? Find(Kinds kind, int nx, int nz) => Parts.GetValueOrDefault((kind, nx, nz));
    public static Part? Find(int recipeId) => ByRecipe.GetValueOrDefault(recipeId);

    /// <summary>All sizes have to exist before the save is read, and on every co-op machine.</summary>
    public static void RegisterAll()
    {
        if (Parts.Count == 0)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Parts.txt.gz") ?? throw new Exception("designs are missing from the mod");
            using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
            while (reader.ReadLine() is { } line)
            {
                var tab = line.IndexOf('\t'); var name = line[..tab]; var digits = name.IndexOfAny("12345678".ToCharArray());
                var part = new Part(Enum.Parse<Kinds>(name[..digits]), name[digits] - '0', name[digits + 2] - '0', line[(tab + 1)..]);
                Parts[(part.Kind, part.Nx, part.Nz)] = part; ByRecipe[part.House.RecipeId] = part;
            }
        }
        foreach (var part in Parts.Values) part.House.Register();
    }
}
