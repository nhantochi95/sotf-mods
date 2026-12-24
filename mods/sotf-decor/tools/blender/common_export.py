"""
Shared Blender 5.3 modeling utilities, material palette, .sotfmesh.gz exporter,
and studio hero-preview renderer for SotfDecor v0.2.0.
"""
import gzip
import json
import math
import os
import struct
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
MOD_ASSETS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", "SotfDecor", "Assets"))
MESH_OUT_DIR = os.path.join(MOD_ASSETS_DIR, "Meshes")
TEX_DIR = os.path.join(MOD_ASSETS_DIR, "Textures")
PREVIEW_DIR = os.path.expanduser(r"~\.gemini\antigravity\brain\a33b2898-f9c2-4b49-813e-108f618d64ed\drafts\renders_3d")

os.makedirs(MESH_OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)

# Material definitions shared 1-to-1 with SotfDecor/DecorMaterials.cs
# (base_rgb, roughness, metallic, emission_strength, tex_file_or_None)
MATERIAL_SPECS = {
    "wood_bark":       ((0.36, 0.24, 0.14), 0.88, 0.00, 0.0, "tex_wood_bark.png"),
    "wood_carved":     ((0.64, 0.44, 0.25), 0.65, 0.00, 0.0, "tex_wood_carved.png"),
    "wood_plank":      ((0.55, 0.36, 0.20), 0.72, 0.00, 0.0, "tex_wood_plank.png"),
    "wood_dark":       ((0.20, 0.12, 0.07), 0.78, 0.00, 0.0, "tex_wood_bark.png"),
    "skin_wood":       ((0.86, 0.68, 0.52), 0.58, 0.00, 0.0, None),
    "pine_needles":    ((0.14, 0.38, 0.16), 0.82, 0.00, 0.0, "tex_pine_needles.png"),
    "pine_dark":       ((0.08, 0.24, 0.10), 0.85, 0.00, 0.0, "tex_pine_needles.png"),
    "holly_berry":     ((0.76, 0.04, 0.05), 0.20, 0.05, 0.0, None),
    "snow_frost":      ((0.92, 0.95, 0.99), 0.62, 0.00, 0.0, "tex_snow_frost.png"),
    "red_velvet":      ((0.72, 0.06, 0.08), 0.72, 0.00, 0.0, "tex_fabric_red_knit.png"),
    "red_paint":       ((0.68, 0.07, 0.07), 0.38, 0.05, 0.0, None),
    "red_gloss":       ((0.78, 0.04, 0.05), 0.15, 0.30, 0.0, None),
    "green_velvet":    ((0.09, 0.38, 0.16), 0.74, 0.00, 0.0, "tex_fabric_green_knit.png"),
    "cream_knit":      ((0.93, 0.90, 0.82), 0.82, 0.00, 0.0, "tex_fabric_cream_knit.png"),
    "fur_white":       ((0.96, 0.95, 0.93), 0.90, 0.00, 0.0, "tex_fabric_cream_knit.png"),
    "burlap":          ((0.56, 0.44, 0.28), 0.88, 0.00, 0.0, "tex_rope_hemp.png"),
    "nordic_rug":      ((1.00, 1.00, 1.00), 0.86, 0.00, 0.0, "tex_nordic_rug.png"),
    "sign_board":      ((1.00, 1.00, 1.00), 0.72, 0.00, 0.0, "tex_sign_wood.png"),
    "gold_metal":      ((0.96, 0.74, 0.20), 0.22, 0.90, 0.0, "tex_gold_metal.png"),
    "brass_antique":   ((0.82, 0.62, 0.22), 0.34, 0.82, 0.0, "tex_gold_metal.png"),
    "iron_forged":     ((0.15, 0.16, 0.18), 0.46, 0.78, 0.0, "tex_iron_forged.png"),
    "leather_black":   ((0.09, 0.08, 0.08), 0.48, 0.05, 0.0, None),
    "coal_rock":       ((0.10, 0.10, 0.11), 0.76, 0.00, 0.0, None),
    "carrot_orange":   ((0.92, 0.36, 0.05), 0.52, 0.00, 0.0, None),
    "rope_hemp":       ((0.64, 0.50, 0.31), 0.88, 0.00, 0.0, "tex_rope_hemp.png"),
    "wire_dark":       ((0.05, 0.09, 0.06), 0.45, 0.10, 0.0, None),
    "wax_red":         ((0.76, 0.09, 0.10), 0.32, 0.00, 0.0, None),
    "wax_cream":       ((0.95, 0.90, 0.78), 0.32, 0.00, 0.0, None),
    "glass_warm":      ((1.00, 0.84, 0.52), 0.15, 0.05, 1.6, None),
    "glow_star":       ((1.00, 0.84, 0.28), 0.15, 0.20, 4.0, None),
    "glow_flame":      ((1.00, 0.68, 0.18), 0.10, 0.00, 5.0, None),
    "glow_red":        ((1.00, 0.18, 0.10), 0.15, 0.00, 4.0, None),
    "glow_gold":       ((1.00, 0.72, 0.16), 0.15, 0.00, 4.0, None),
    "glow_green":      ((0.18, 1.00, 0.32), 0.15, 0.00, 4.0, None),
    "glow_blue":       ((0.24, 0.56, 1.00), 0.15, 0.00, 4.0, None),
}

_MAT_CACHE = {}


def reset_scene():
    """Start from a completely empty Blender scene."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MAT_CACHE.clear()


def get_mat(name: str) -> bpy.types.Material:
    if name in _MAT_CACHE:
        return _MAT_CACHE[name]
    if name not in MATERIAL_SPECS:
        raise KeyError(f"Unknown SotfDecor material '{name}'")
    rgb, rough, metal, emit, tex_file = MATERIAL_SPECS[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit > 0.0:
        bsdf.inputs["Emission Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit
    if tex_file:
        tex_path = os.path.join(TEX_DIR, tex_file)
        if os.path.exists(tex_path):
            tex_node = nt.nodes.new("ShaderNodeTexImage")
            tex_node.image = bpy.data.images.load(tex_path, check_existing=True)
            if name in ("nordic_rug", "sign_board"):
                nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
            else:
                # Subtle tint multiply for consistent palette
                mix = nt.nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs["Factor"].default_value = 0.25
                mix.inputs["B"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
                nt.links.new(tex_node.outputs["Color"], mix.inputs["A"])
                nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    _MAT_CACHE[name] = mat
    return mat


def set_smooth(obj: bpy.types.Object, smooth: bool = True):
    mesh = obj.data
    if hasattr(mesh, "polygons") and len(mesh.polygons) > 0:
        mesh.polygons.foreach_set("use_smooth", [smooth] * len(mesh.polygons))
    mesh.update()


def assign_mat(obj: bpy.types.Object, mat_name: str):
    mat = get_mat(mat_name)
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def add_uv_box(obj: bpy.types.Object, scale: float = 1.0):
    """Fast deterministic triplanar/box UV projection in object space."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            v = verts[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_layer[li].uv = (v.x * scale, v.y * scale)
            elif ax >= ay and ax >= az:
                uv_layer[li].uv = (v.y * scale, v.z * scale)
            else:
                uv_layer[li].uv = (v.x * scale, v.z * scale)


def add_uv_planar_xy(obj: bpy.types.Object, min_x: float, max_x: float, min_y: float, max_y: float):
    """Map object XY coordinates cleanly into UV [0, 1] x [0, 1] (for rugs)."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    dx = max(max_x - min_x, 1e-5)
    dy = max(max_y - min_y, 1e-5)
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = verts[mesh.loops[li].vertex_index].co
            uv_layer[li].uv = ((v.x - min_x) / dx, (v.y - min_y) / dy)


def add_uv_planar_xz(obj: bpy.types.Object, min_x: float, max_x: float, min_z: float, max_z: float):
    """Map object XZ coordinates cleanly into UV [0, 1] x [0, 1] (for signboards)."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    dx = max(max_x - min_x, 1e-5)
    dz = max(max_z - min_z, 1e-5)
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = verts[mesh.loops[li].vertex_index].co
            uv_layer[li].uv = ((v.x - min_x) / dx, (v.z - min_z) / dz)


def make_mesh_obj(name: str, bm: bmesh.types.BMesh, mat_name: str, smooth: bool = True, uv_scale: float = 1.6) -> bpy.types.Object:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    assign_mat(obj, mat_name)
    set_smooth(obj, smooth)
    add_uv_box(obj, uv_scale)
    return obj


def apply_bevel(obj: bpy.types.Object, width: float = 0.008, segments: int = 2):
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(32)


def apply_subsurf(obj: bpy.types.Object, levels: int = 1):
    mod = obj.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = levels
    mod.render_levels = levels


def make_box(name: str, center, size, mat_name: str, rot_euler=(0, 0, 0), bevel=0.006, smooth=False, uv_scale=1.6) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.35), segments=2, affect="EDGES", clamp_overlap=True)
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_cylinder(name: str, p0, p1, r0: float, r1: float, mat_name: str, segs: int = 12, cap=True, smooth=True, uv_scale=1.6) -> bpy.types.Object:
    v0, v1 = Vector(p0), Vector(p1)
    d = v1 - v0
    length = d.length
    if length < 1e-6:
        length = 1e-4
        d = Vector((0, 0, length))
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=length)
    quat = Vector((0, 0, 1)).rotation_difference(d.normalized())
    mid = (v0 + v1) * 0.5
    bmesh.ops.transform(bm, matrix=Matrix.Translation(mid) @ quat.to_matrix().to_4x4(), verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_sphere(name: str, center, radius, mat_name: str, u_segs=16, v_segs=10, scale_xyz=(1, 1, 1), rot_euler=(0, 0, 0), noise_amp=0.0, noise_seed=0, smooth=True, uv_scale=1.8) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=radius)
    if noise_amp > 0.0:
        for v in bm.verts:
            p = v.co
            h = math.sin(p.x * 13.7 + noise_seed) * math.cos(p.y * 11.3 - noise_seed * 0.7) * math.sin(p.z * 9.1 + noise_seed * 1.3)
            v.co = p * (1.0 + h * noise_amp)
    bmesh.ops.scale(bm, vec=Vector(scale_xyz), verts=bm.verts)
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_lathe(name: str, profile_rz: list[tuple[float, float]], mat_name: str, segs: int = 18, offset=(0, 0, 0), rot_euler=(0, 0, 0), cap_bottom=True, cap_top=True, smooth=True, uv_scale=1.8) -> bpy.types.Object:
    """Revolve a list of (radius, z) points around the Z axis."""
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        ring = []
        r_safe = max(r, 1e-4)
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((math.cos(a) * r_safe, math.sin(a) * r_safe, z)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    if cap_bottom and profile_rz[0][0] > 1e-3:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top and profile_rz[-1][0] > 1e-3:
        bm.faces.new(rings[-1])
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(offset)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_tube_path(name: str, points: list[tuple[float, float, float]], radii, mat_name: str, segs: int = 10, closed=False, cap_ends=True, smooth=True, uv_scale=2.0) -> bpy.types.Object:
    """Sweep a circular or elliptical tube smoothly along a 3D polyline."""
    pts = [Vector(p) for p in points]
    if isinstance(radii, (int, float)):
        r_list = [(float(radii), float(radii))] * len(pts)
    else:
        r_list = [(r, r) if isinstance(r, (int, float)) else (float(r[0]), float(r[1])) for r in radii]
    bm = bmesh.new()
    rings = []
    n = len(pts)
    prev_side = None
    for i, p in enumerate(pts):
        if closed:
            t = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
        elif i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        if t.length < 1e-6:
            t = Vector((0, 0, 1))
        if prev_side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            side = prev_side - t * prev_side.dot(t)
            if side.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
                side = t.cross(ref).normalized()
            else:
                side.normalize()
        prev_side = side
        up = t.cross(side).normalized()
        rx, ry = r_list[i]
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            v = p + side * (math.cos(a) * rx) + up * (math.sin(a) * ry)
            ring.append(bm.verts.new(v))
        rings.append(ring)

    ring_count = n if closed else n - 1
    for i in range(ring_count):
        r0 = rings[i]
        r1 = rings[(i + 1) % n]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))
    if not closed and cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_star_3d(name: str, center, outer_r: float, inner_r: float, depth: float, mat_name: str, rot_euler=(0, 0, 0)) -> bpy.types.Object:
    """Crisp beveled 5-pointed 3D star upright in XZ plane (facing +/-Y in Blender -> +/-Z in Unity)."""
    bm = bmesh.new()
    v_front = bm.verts.new((0, -depth, 0))
    v_back = bm.verts.new((0, depth, 0))
    rim = []
    for i in range(10):
        a = math.pi * 0.5 + i * math.pi / 5.0
        r = outer_r if (i % 2 == 0) else inner_r
        rim.append(bm.verts.new((math.cos(a) * r, 0.0, math.sin(a) * r)))
    for i in range(10):
        ni = (i + 1) % 10
        bm.faces.new((v_front, rim[i], rim[ni]))
        bm.faces.new((v_back, rim[ni], rim[i]))
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=False, uv_scale=3.0)


def make_pine_bough_cluster(name: str, origin, direction, length: float, width: float, mat_name: str, snow_mat: str | None = None, seed: int = 0) -> list[bpy.types.Object]:
    """Build a realistic multi-frond drooping spruce bough instead of a plain flat cone."""
    objs = []
    d = Vector(direction).normalized()
    up = Vector((0, 0, 1))
    side = d.cross(up)
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    else:
        side.normalize()
    local_up = side.cross(d).normalized()
    orig = Vector(origin)

    bm_needles = bmesh.new()
    bm_snow = bmesh.new() if snow_mat else None

    # Create central + 2 fanned sub-fronds with drooping tip and layered diamond needle tufts
    sub_angles = [0.0, -0.34, 0.34]
    sub_scales = [1.0, 0.72, 0.72]
    for si, (ang, sc) in enumerate(zip(sub_angles, sub_scales)):
        sub_dir = (d * math.cos(ang) + side * math.sin(ang)).normalized()
        sub_side = sub_dir.cross(local_up).normalized()
        sub_len = length * sc
        sub_w = width * (0.95 if si == 0 else 0.72)
        steps = 4
        for k in range(steps):
            t0 = k / steps
            t1 = (k + 1) / steps
            droop0 = -0.14 * sub_len * (t0 * t0)
            droop1 = -0.14 * sub_len * (t1 * t1)
            p0 = orig + sub_dir * (sub_len * t0) + Vector((0, 0, droop0))
            p1 = orig + sub_dir * (sub_len * t1) + Vector((0, 0, droop1))
            w_here = sub_w * (0.45 + 0.55 * math.sin(math.pi * min(0.95, t0 + 0.2))) * (1.0 - 0.55 * t1)
            thick = w_here * 0.34
            # 3D diamond frond tuft (6 verts, 8 tris)
            v_root = bm_needles.verts.new(p0)
            v_tip = bm_needles.verts.new(p1)
            mid = p0.lerp(p1, 0.52)
            v_l = bm_needles.verts.new(mid - sub_side * w_here)
            v_r = bm_needles.verts.new(mid + sub_side * w_here)
            v_t = bm_needles.verts.new(mid + local_up * thick)
            v_b = bm_needles.verts.new(mid - local_up * (thick * 0.6))
            for f in (
                (v_root, v_t, v_r), (v_root, v_l, v_t),
                (v_tip, v_r, v_t), (v_tip, v_t, v_l),
                (v_root, v_r, v_b), (v_root, v_b, v_l),
                (v_tip, v_b, v_r), (v_tip, v_l, v_b),
            ):
                bm_needles.faces.new(f)
            if bm_snow is not None and k >= steps - 2 and ((seed + si + k) % 2 == 0):
                lift = Vector((0, 0, thick * 0.85 + 0.005))
                s0 = bm_snow.verts.new(p0.lerp(p1, 0.15) + lift)
                s1 = bm_snow.verts.new(p1 + lift * 0.65)
                sl = bm_snow.verts.new(mid - sub_side * (w_here * 0.65) + lift * 0.8)
                sr = bm_snow.verts.new(mid + sub_side * (w_here * 0.65) + lift * 0.8)
                st = bm_snow.verts.new(mid + lift * 1.45)
                for f in ((s0, st, sr), (s0, sl, st), (s1, sr, st), (s1, st, sl), (s0, sr, s1), (s0, s1, sl)):
                    bm_snow.faces.new(f)

    objs.append(make_mesh_obj(name, bm_needles, mat_name, smooth=False, uv_scale=3.0))
    if bm_snow is not None and len(bm_snow.verts) > 0:
        objs.append(make_mesh_obj(name + "_snow", bm_snow, snow_mat, smooth=True, uv_scale=3.0))
    return objs


def join_objects(objs: list[bpy.types.Object], name: str) -> bpy.types.Object:
    """Join a list of mesh objects into a single multi-material mesh object, preserving UVs and materials."""
    valid = [o for o in objs if o is not None and o.type == "MESH"]
    if not valid:
        raise RuntimeError(f"No mesh objects to join for {name}")
    if len(valid) == 1:
        valid[0].name = name
        return valid[0]
    bpy.ops.object.select_all(action="DESELECT")
    for o in valid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = valid[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = name
    return joined


def export_sotfmesh(asset_id: str, parts: list[tuple[str, int, bool, list[bpy.types.Object]]], check_ingredients: dict[int, int] | None = None) -> dict:
    """
    Export multi-part Blender model to Unity-ready compressed .sotfmesh.gz.
    Each part tuple: (part_name, item_id, cast_shadows, [mesh_objects]).
    Converts Blender RH Z-up -> Unity LH Y-up: (bx, by, bz) -> (bx, bz, by), winding reversed.
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()
    part_blobs = []
    total_tris = 0
    total_verts = 0
    ing_counts: dict[int, int] = {}
    min_u = [1e9, 1e9, 1e9]
    max_u = [-1e9, -1e9, -1e9]

    joined_parts = []
    for pname, item_id, cast_shadows, objs in parts:
        ing_counts[item_id] = ing_counts.get(item_id, 0) + 1
        obj = join_objects(objs, pname)
        joined_parts.append(obj)

        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        mesh.calc_loop_triangles()

        world_m = eval_obj.matrix_world
        normal_m = world_m.to_3x3().inverted_safe().transposed()
        uv_layer = mesh.uv_layers.active.data if mesh.uv_layers.active else None

        # Group loop triangles by material slot, emitting split loop vertices so sharp/smooth normals & UVs are exact
        mat_names = [m.name if m else "wood_carved" for m in mesh.materials]
        if not mat_names:
            mat_names = ["wood_carved"]

        verts_u = []
        norms_u = []
        uvs_u = []
        vert_dedup = {}
        sub_indices: dict[str, list[int]] = {}

        for tri in mesh.loop_triangles:
            m_idx = tri.material_index if 0 <= tri.material_index < len(mat_names) else 0
            m_name = mat_names[m_idx]
            idx_list = sub_indices.setdefault(m_name, [])

            tri_u_idx = []
            for li in tri.loops:
                loop = mesh.loops[li]
                v_world = world_m @ mesh.vertices[loop.vertex_index].co
                # Use polygon normal for flat faces, vertex/loop normal for smooth faces
                if tri.use_smooth:
                    n_local = loop.normal if loop.normal.length > 1e-6 else mesh.vertices[loop.vertex_index].normal
                else:
                    n_local = tri.normal
                n_world = (normal_m @ n_local).normalized()
                uv = uv_layer[li].uv if uv_layer else (0.0, 0.0)

                # Blender (bx, by, bz) -> Unity (ux=bx, uy=bz, uz=by)
                ux, uy, uz = float(v_world.x), float(v_world.z), float(v_world.y)
                nx, ny, nz = float(n_world.x), float(n_world.z), float(n_world.y)
                u, v = float(uv[0]), float(uv[1])

                key = (
                    round(ux, 4), round(uy, 4), round(uz, 4),
                    round(nx, 3), round(ny, 3), round(nz, 3),
                    round(u, 4), round(v, 4),
                )
                vi = vert_dedup.get(key)
                if vi is None:
                    vi = len(verts_u)
                    vert_dedup[key] = vi
                    verts_u.append((ux, uy, uz))
                    norms_u.append((nx, ny, nz))
                    uvs_u.append((u, v))
                    min_u[0] = min(min_u[0], ux); max_u[0] = max(max_u[0], ux)
                    min_u[1] = min(min_u[1], uy); max_u[1] = max(max_u[1], uy)
                    min_u[2] = min(min_u[2], uz); max_u[2] = max(max_u[2], uz)
                tri_u_idx.append(vi)

            # Flip winding (0, 2, 1) to compensate for RH->LH determinant -1
            idx_list.append(tri_u_idx[0])
            idx_list.append(tri_u_idx[2])
            idx_list.append(tri_u_idx[1])
            total_tris += 1

        total_verts += len(verts_u)
        eval_obj.to_mesh_clear()

        # Pack part binary chunk
        buf = bytearray()
        name_b = pname.encode("utf-8")
        buf += struct.pack("<H", len(name_b)) + name_b
        buf += struct.pack("<iB", int(item_id), 1 if cast_shadows else 0)
        buf += struct.pack("<I", len(verts_u))
        for x, y, z in verts_u:
            buf += struct.pack("<fff", x, y, z)
        for x, y, z in norms_u:
            buf += struct.pack("<fff", x, y, z)
        for u, v in uvs_u:
            buf += struct.pack("<ff", u, v)
        buf += struct.pack("<H", len(sub_indices))
        for m_name, indices in sub_indices.items():
            mb = m_name.encode("utf-8")
            buf += struct.pack("<H", len(mb)) + mb
            buf += struct.pack("<I", len(indices))
            buf += struct.pack(f"<{len(indices)}I", *indices)
        part_blobs.append(bytes(buf))

    if check_ingredients is not None and ing_counts != check_ingredients:
        raise ValueError(f"[{asset_id}] Ingredient mismatch: got {ing_counts}, expected {check_ingredients}")

    raw = bytearray()
    raw += b"SMF1"
    raw += struct.pack("<HH", 1, len(part_blobs))
    for pb in part_blobs:
        raw += pb

    out_path = os.path.join(MESH_OUT_DIR, f"{asset_id}.sotfmesh.gz")
    with gzip.open(out_path, "wb", compresslevel=9) as f:
        f.write(raw)

    stats = {
        "asset_id": asset_id,
        "parts": len(part_blobs),
        "ingredients": ing_counts,
        "verts": total_verts,
        "tris": total_tris,
        "raw_kb": round(len(raw) / 1024.0, 1),
        "gz_kb": round(os.path.getsize(out_path) / 1024.0, 1),
        "unity_bounds_min": [round(x, 3) for x in min_u],
        "unity_bounds_max": [round(x, 3) for x in max_u],
        "unity_size": [round(max_u[i] - min_u[i], 3) for i in range(3)],
    }
    print(f"EXPORT {asset_id}: {json.dumps(stats)}")
    return stats


def render_hero_preview(asset_id: str, is_wall: bool = False, azimuth_deg: float = -32.0, elev_deg: float = 20.0, res: int = 640):
    """Render a crisp studio 3/4 preview PNG of the current scene objects."""
    scene = bpy.context.scene
    # Use EEVEE Next / EEVEE in Blender 5.3 for fast clean studio renders
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            pass
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Standard"
    scene.view_settings.exposure = 0.2

    # Compute overall bounds of all mesh objects in scene
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in scene.objects:
        if obj.type != "MESH":
            continue
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x); max_v.x = max(max_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y); max_v.y = max(max_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z); max_v.z = max(max_v.z, wc.z)
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.length * 0.5, 0.25)

    # Studio backdrop floor or wall (added only AFTER export_sotfmesh!)
    if is_wall:
        bg = make_box("_PreviewWall", (center.x, min_v.y - 0.08, center.z), (radius * 7, 0.12, radius * 7), "wood_plank", bevel=0.0, uv_scale=0.6)
    else:
        bg = make_box("_PreviewFloor", (center.x, center.y, min_v.z - 0.04), (radius * 8, radius * 8, 0.08), "wood_plank", bevel=0.0, uv_scale=0.5)
    bg.hide_render = False

    # Warm dusk world lighting
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    w_bg = world.node_tree.nodes.get("Background")
    if w_bg:
        w_bg.inputs[0].default_value = (0.14, 0.16, 0.20, 1.0)
        w_bg.inputs[1].default_value = 0.85

    # Camera looking at object front (+Y in Blender = +Z in Unity; camera placed on +Y side looking toward -Y, or -Y side if front is -Y)
    # Convention: Front of every model faces +Y in Blender (-> +Z in Unity).
    az = math.radians(azimuth_deg)
    el = math.radians(elev_deg)
    dist = radius * 2.55
    cam_pos = center + Vector((
        math.sin(az) * math.cos(el) * dist,
        math.cos(az) * math.cos(el) * dist,
        math.sin(el) * dist,
    ))
    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 48.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = cam_pos
    direction = (center - cam_pos).normalized()
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    # 3-point warm festive studio lighting
    def add_area(lname, loc, energy, color, lsize):
        ld = bpy.data.lights.new(lname, type="AREA")
        ld.energy = energy * (radius * radius)
        ld.color = color
        ld.size = lsize * radius
        lo = bpy.data.objects.new(lname, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (center - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()

    add_area("KeyLight", center + Vector((radius * 1.8, radius * 2.2, radius * 2.2)), 90.0, (1.0, 0.94, 0.86), 1.8)
    add_area("FillLight", center + Vector((-radius * 2.2, radius * 1.4, radius * 1.0)), 38.0, (0.76, 0.86, 1.0), 2.5)
    add_area("RimLight", center + Vector((-radius * 0.6, -radius * 2.2, radius * 1.8)), 55.0, (1.0, 0.82, 0.58), 1.6)

    out_png = os.path.join(PREVIEW_DIR, f"{asset_id}.png")
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED {out_png}")
    return out_png
