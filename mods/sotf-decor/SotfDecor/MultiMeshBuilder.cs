using UnityEngine;

namespace SotfDecor;

/// <summary>Builds a multi-material Unity Mesh from simple procedural primitives.</summary>
public sealed class MultiMeshBuilder
{
    private readonly List<Vector3> _verts = new();
    private readonly List<Material> _materials = new();
    private readonly List<List<int>> _subTris = new();
    private readonly Dictionary<Material, int> _matIndex = new();

    private List<int> Sub(Material mat)
    {
        if (!_matIndex.TryGetValue(mat, out int idx))
        {
            idx = _materials.Count;
            _matIndex[mat] = idx;
            _materials.Add(mat);
            _subTris.Add(new List<int>());
        }
        return _subTris[idx];
    }

    private int Add(Vector3 p)
    {
        _verts.Add(p);
        return _verts.Count - 1;
    }

    private static void Tri(List<int> tris, int a, int b, int c)
    {
        tris.Add(a);
        tris.Add(b);
        tris.Add(c);
    }

    public (Mesh Mesh, Material[] Materials) ToMesh(string name)
    {
        var mesh = new Mesh
        {
            name = "SotfDecor_" + name,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        mesh.vertices = _verts.ToArray();
        mesh.subMeshCount = _subTris.Count;
        for (int i = 0; i < _subTris.Count; i++)
            mesh.SetTriangles(_subTris[i].ToArray(), i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return (mesh, _materials.ToArray());
    }

    /// <summary>Flat-shaded axis-aligned box with outward-facing normals.</summary>
    public void Box(Material mat, Vector3 center, Vector3 size)
    {
        var tris = Sub(mat);
        var h = size * 0.5f;
        float x0 = center.x - h.x, x1 = center.x + h.x;
        float y0 = center.y - h.y, y1 = center.y + h.y;
        float z0 = center.z - h.z, z1 = center.z + h.z;

        Quad(tris, new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1)); // +Z
        Quad(tris, new(x1, y0, z0), new(x0, y0, z0), new(x0, y1, z0), new(x1, y1, z0)); // -Z
        Quad(tris, new(x1, y0, z1), new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1)); // +X
        Quad(tris, new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1), new(x0, y1, z0)); // -X
        Quad(tris, new(x0, y1, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y1, z0)); // +Y
        Quad(tris, new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1)); // -Y
    }

    private void Quad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i0 = Add(a), i1 = Add(b), i2 = Add(c), i3 = Add(d);
        Tri(tris, i0, i1, i2);
        Tri(tris, i0, i2, i3);
    }

    /// <summary>Capped tapered cylinder between two points.</summary>
    public void Tube(Material mat, Vector3 a, Vector3 b, float radiusA, float radiusB, int sides)
    {
        var tris = Sub(mat);
        var dir = b - a;
        if (dir.sqrMagnitude < 1e-8f) return;
        var axis = dir.normalized;
        var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        var other = Vector3.Cross(axis, side);

        int first = _verts.Count;
        for (int i = 0; i < sides; i++)
        {
            float ang = i * Mathf.PI * 2f / sides;
            var radial = side * Mathf.Cos(ang) + other * Mathf.Sin(ang);
            Add(a + radial * radiusA);
            Add(b + radial * radiusB);
        }
        for (int i = 0; i < sides; i++)
        {
            int p = first + i * 2;
            int q = first + (i + 1) % sides * 2;
            Tri(tris, p, q, p + 1);
            Tri(tris, q, q + 1, p + 1);
        }

        // End caps so pieces look solid while building
        int capA = Add(a);
        int capB = Add(b);
        for (int i = 0; i < sides; i++)
        {
            int p = first + i * 2;
            int q = first + (i + 1) % sides * 2;
            Tri(tris, capA, q, p);
            Tri(tris, capB, p + 1, q + 1);
        }
    }

    public void Tube(Material mat, Vector3 a, Vector3 b, float radius, int sides) =>
        Tube(mat, a, b, radius, radius, sides);

    /// <summary>One tier of a spruce: cone whose rim alternates drooping tips and short gaps, closed below.</summary>
    public void Branches(Material mat, float baseY, float topY, float radius, int tips, float twist)
    {
        var tris = Sub(mat);
        int n = tips * 2;
        int apex = Add(new Vector3(0f, topY, 0f));
        int under = Add(new Vector3(0f, Mathf.Lerp(baseY, topY, 0.35f), 0f));
        int first = _verts.Count;
        for (int i = 0; i < n; i++)
        {
            float a = twist + i * Mathf.PI * 2f / n;
            bool tip = (i & 1) == 0;
            var p = Rim(baseY, topY, radius, a, tip);
            Add(p);
            Add(p);
        }
        for (int i = 0; i < n; i++)
        {
            int a = first + i * 2;
            int b = first + (i + 1) % n * 2;
            Tri(tris, apex, b, a);
            Tri(tris, under, a + 1, b + 1);
        }
    }

    private static Vector3 Rim(float baseY, float topY, float radius, float angle, bool tip)
    {
        float r = tip ? radius : radius * 0.72f;
        return new Vector3(Mathf.Cos(angle) * r, tip ? baseY : baseY + (topY - baseY) * 0.16f, Mathf.Sin(angle) * r);
    }

    /// <summary>Snow patches floating slightly above spruce branch tips.</summary>
    public void SnowOnTips(Material mat, float baseY, float topY, float radius, int tips, float twist)
    {
        var tris = Sub(mat);
        var apex = new Vector3(0f, topY, 0f);
        var lift = Vector3.up * 0.008f;
        float step = Mathf.PI / tips;
        for (int i = 0; i < tips; i++)
        {
            float angle = twist + i * 2f * step;
            float size = 0.25f + 0.18f * Mathf.Abs(Mathf.Sin(i * 2.4f + twist * 9f));
            var tip = Rim(baseY, topY, radius, angle, true);
            var middle = Vector3.Lerp(apex, tip, 0.78f);
            int inner = Add(Vector3.Lerp(apex, tip, 0.97f - size) + lift);
            int outer = Add(Vector3.Lerp(apex, tip, 0.97f) + lift);
            int next = Add(Vector3.Lerp(middle, Vector3.Lerp(apex, Rim(baseY, topY, radius, angle + step, false), 0.78f), 0.55f) + lift);
            int prev = Add(Vector3.Lerp(middle, Vector3.Lerp(apex, Rim(baseY, topY, radius, angle - step, false), 0.78f), 0.55f) + lift);
            Tri(tris, inner, next, outer);
            Tri(tris, inner, outer, prev);
        }
    }

    public void Sphere(Material mat, Vector3 c, float radius, int around, int rows)
    {
        var tris = Sub(mat);
        int first = _verts.Count;
        for (int y = 0; y <= rows; y++)
            for (int x = 0; x < around; x++)
            {
                float v = y / (float)rows * Mathf.PI;
                float u = x * Mathf.PI * 2f / around;
                Add(c + new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * radius);
            }
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < around; x++)
            {
                int a = first + y * around + x;
                int b = first + y * around + (x + 1) % around;
                Tri(tris, a, b, a + around);
                Tri(tris, b, b + around, a + around);
            }
    }

    /// <summary>Five-pointed upright star visible from both sides.</summary>
    public void Star(Material mat, Vector3 c, float outer, float inner, float depth)
    {
        var tris = Sub(mat);
        int front = Add(c + Vector3.back * depth);
        int back = Add(c + Vector3.forward * depth);
        int first = _verts.Count;
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = (i & 1) == 0 ? outer : inner;
            Add(c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
        for (int i = 0; i < 10; i++)
        {
            int a = first + i;
            int b = first + (i + 1) % 10;
            Tri(tris, front, b, a);
            Tri(tris, back, a, b);
        }
    }

    /// <summary>Curved bow loop starting and ending near a knot center.</summary>
    public void BowLoop(Material mat, Vector3 knot, float yawRad, float reach, float height, float tubeRadius, int segments = 10)
    {
        var dir = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
        var side = new Vector3(-dir.z, 0f, dir.x);
        Vector3 prev = knot;
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float theta = t * Mathf.PI;
            float rOut = Mathf.Sin(theta) * reach;
            float yUp = Mathf.Sin(theta) * height + (1f - Mathf.Cos(theta * 2f)) * 0.012f;
            float spread = Mathf.Sin(theta * 2f) * reach * 0.16f;
            var cur = knot + dir * rOut + Vector3.up * yUp + side * spread;
            Tube(mat, prev, cur, tubeRadius, tubeRadius, 6);
            prev = cur;
        }
    }
}
