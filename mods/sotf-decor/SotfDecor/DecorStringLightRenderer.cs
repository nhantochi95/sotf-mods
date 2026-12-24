using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SotfDecor;

/// <summary>
/// Builds and updates a dynamic sagging catenary fairy-light string stretched from a built StringLights post
/// to any user-selected 2nd world endpoint (0.5..25 m), plus toggles default swag vs stretched span.
/// </summary>
public static class DecorStringLightRenderer
{
    public static readonly Vector3 HookLocalPos = new(0f, 1.56f, 0.16f);
    private const string StretchedChildName = "SotfDecor_StretchedString";
    private const string DefaultSwagPartName = "Bulb_01_DefaultSwag";

    public static void Apply(Transform root, bool hasEnd, Vector3 endWorld, bool lightOn)
    {
        if (root == null) return;

        var defaultSwag = root.Find(DefaultSwagPartName);
        if (defaultSwag != null)
            defaultSwag.gameObject.SetActive(!hasEnd);

        var old = root.Find(StretchedChildName);
        if (old != null)
        {
            foreach (var mf in old.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf != null && mf.sharedMesh != null)
                    UnityEngine.Object.Destroy(mf.sharedMesh);
            }
            UnityEngine.Object.Destroy(old.gameObject);
        }

        // Default post light lives on the root when not stretched; hide it if stretched so midpoint light takes over
        var baseLight = root.Find("SotfDecor_DecorLight");
        if (baseLight != null)
            baseLight.gameObject.SetActive(!hasEnd && lightOn);

        if (!hasEnd) return;

        Vector3 localStart = HookLocalPos;
        Vector3 localEnd = root.InverseTransformPoint(endWorld);
        Vector3 delta = localEnd - localStart;
        float length = delta.magnitude;
        if (length < 0.35f || length > 26f) return;

        float sag = Mathf.Clamp(length * 0.085f, 0.08f, 0.85f);
        // Compute down vector in root local space so sag always hangs toward world gravity
        Vector3 localDown = root.InverseTransformDirection(Vector3.down).normalized;
        Vector3 At(float t) => localStart + delta * t + localDown * (sag * 4f * t * (1f - t));

        var holder = new GameObject(StretchedChildName);
        holder.transform.SetParent(root, false);

        DecorMaterials.EnsureInitialized();
        var wireMat = DecorMaterials.Get("wire_dark");
        var ironMat = DecorMaterials.Get("iron_forged");
        var bulbKeys = new[] { "glow_red", "glow_gold", "glow_green", "glow_blue" };

        var builder = new MultiMeshBuilder();
        int segs = Mathf.Clamp(Mathf.CeilToInt(length / 0.35f), 8, 56);
        for (int i = 0; i < segs; i++)
        {
            var p0 = At(i / (float)segs);
            var p1 = At((i + 1f) / segs);
            builder.Tube(wireMat, p0, p1, 0.007f, 0.007f, 5);
        }

        // End anchor knot + brass cleat look at 2nd point
        builder.Sphere(ironMat, localEnd, 0.022f, 8, 6);

        int bulbCount = Mathf.Clamp(Mathf.RoundToInt(length / 0.38f), 3, 48);
        for (int i = 0; i < bulbCount; i++)
        {
            float t = (i + 0.5f) / bulbCount;
            var p = At(t);
            var socketEnd = p + localDown * 0.022f;
            var bulbCenter = p + localDown * 0.044f;
            builder.Tube(ironMat, p, socketEnd, 0.009f, 0.011f, 5);
            var bMat = DecorMaterials.GetLightVariant(bulbKeys[i % bulbKeys.Length], lightOn);
            builder.Sphere(bMat, bulbCenter, 0.023f, 7, 5);
        }

        var (mesh, mats) = builder.ToMesh("StretchedString");
        mesh.hideFlags = HideFlags.None; // destroyed cleanly with this object
        holder.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = holder.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new Il2CppReferenceArray<Material>(mats);
        mr.shadowCastingMode = ShadowCastingMode.Off;

        // Warm midpoint no-shadow HDRP light
        var lightGo = new GameObject("SotfDecor_SpanLight");
        lightGo.transform.SetParent(holder.transform, false);
        lightGo.transform.localPosition = At(0.5f) + localDown * 0.16f;
        lightGo.SetActive(lightOn);

        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.76f, 0.48f);
        light.shadows = LightShadows.None;

        var hd = lightGo.AddComponent<HDAdditionalLightData>();
        hd.SetIntensity(2800f, LightUnit.Lumen);
        hd.range = Mathf.Clamp(5.5f + length * 0.45f, 6f, 14f);
        hd.fadeDistance = 42f;
        hd.affectsVolumetric = false;
    }
}
