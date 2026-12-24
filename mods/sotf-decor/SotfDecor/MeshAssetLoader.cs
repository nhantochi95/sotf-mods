using System.IO.Compression;
using System.Reflection;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RedLoader;
using Sons.Crafting.Structures;
using UnityEngine;
using UnityEngine.Rendering;

namespace SotfDecor;

/// <summary>
/// Loads Blender-authored .sotfmesh.gz binary assets embedded in SotfDecor.dll into Unity Mesh + multi-material prefabs.
/// Each mesh part maps 1-to-1 to a StructureCraftingNodeIngredient for step-by-step building.
/// </summary>
public static class MeshAssetLoader
{
    private static GameObject? _shelf;

    internal static GameObject EnsureShelf()
    {
        if (_shelf != null) return _shelf;
        _shelf = new GameObject("SotfDecor_PrefabShelf");
        UnityEngine.Object.DontDestroyOnLoad(_shelf);
        _shelf.SetActive(false);
        return _shelf;
    }

    public static GameObject LoadPrefab(DecorItemDef def)
    {
        DecorMaterials.EnsureInitialized();
        string resName = def.AssetId + ".sotfmesh.gz";

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName)
            ?? throw new FileNotFoundException($"Embedded mesh asset missing: {resName}");
        using var gz = new GZipStream(stream, CompressionMode.Decompress);
        using var br = new BinaryReader(gz, Encoding.UTF8);

        var magic = br.ReadBytes(4);
        if (magic.Length != 4 || magic[0] != 'S' || magic[1] != 'M' || magic[2] != 'F' || magic[3] != '1')
            throw new InvalidDataException($"Invalid SMF1 magic in {resName}");

        ushort version = br.ReadUInt16();
        if (version != 1)
            throw new InvalidDataException($"Unsupported SMF version {version} in {resName}");

        ushort partCount = br.ReadUInt16();

        var root = new GameObject("SotfDecor_" + def.AssetId);
        root.transform.SetParent(EnsureShelf().transform, false);

        int totalTris = 0;
        for (int p = 0; p < partCount; p++)
        {
            ushort nameLen = br.ReadUInt16();
            string partName = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
            int itemId = br.ReadInt32();
            bool castShadows = br.ReadByte() != 0;

            uint vertCount = br.ReadUInt32();
            var verts = new Vector3[vertCount];
            for (uint i = 0; i < vertCount; i++)
                verts[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

            var norms = new Vector3[vertCount];
            for (uint i = 0; i < vertCount; i++)
                norms[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

            var uvs = new Vector2[vertCount];
            for (uint i = 0; i < vertCount; i++)
                uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());

            ushort subCount = br.ReadUInt16();
            var mats = new Material[subCount];
            var subTris = new int[subCount][];

            for (int s = 0; s < subCount; s++)
            {
                ushort matLen = br.ReadUInt16();
                string matName = Encoding.UTF8.GetString(br.ReadBytes(matLen));
                mats[s] = DecorMaterials.Get(matName);

                uint idxCount = br.ReadUInt32();
                var tris = new int[idxCount];
                for (uint k = 0; k < idxCount; k++)
                    tris[k] = (int)br.ReadUInt32();
                subTris[s] = tris;
                totalTris += (int)(idxCount / 3);
            }

            var mesh = new Mesh
            {
                name = $"SotfDecor_{def.AssetId}_{partName}",
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            if (vertCount > 65000)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++)
                mesh.SetTriangles(subTris[s], s);
            mesh.RecalculateBounds();

            var child = new GameObject(partName);
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new Il2CppReferenceArray<Material>(mats);
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            child.AddComponent<StructureGhostSwapper>();
            var ingredient = child.AddComponent<StructureCraftingNodeIngredient>();
            ingredient.OnValidate();
            ingredient._itemId = itemId;
            ingredient._requiresAllPreviousIngredients = false;
        }

        RLog.Msg($"[SotfDecor] Loaded mesh '{def.AssetId}': {partCount} parts, {totalTris} tris.");
        return root;
    }
}
