r"""
Build, export (.sotfmesh.gz), validate, write screen_rects.json, and render studio
3/4 previews for all 4 survival-crafted SotfWoodTv v2.0.0 models:
  1. tv_small   : 4 Stick (392) + 2 Wire (418) + 1 CircuitBoard (416) =  7 parts (floor/tabletop, z=0)
  2. tv_wall    : 2 LogPlank (395) + 3 Wire (418) + 1 CircuitBoard (416) = 6 parts (wall, y>=0.002)
  3. tv_cinema  : 6 LogPlank (395) + 4 Wire (418) + 2 CircuitBoard (416) = 12 parts (floor, z=0)
  4. tv_speaker : 2 Stick (392) + 2 Wire (418) + 1 CircuitBoard (416) =  5 parts (floor/tabletop, z=0)

Run with:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python build_tv_models.py
"""
import gzip
import json
import math
import os
import struct
import sys

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
MOD_ASSETS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", "SotfWoodTv", "Assets"))
MESH_OUT_DIR = os.path.join(MOD_ASSETS_DIR, "Meshes")
TEX_DIR = os.path.join(MOD_ASSETS_DIR, "Textures")
SCREEN_RECTS_PATH = os.path.join(SCRIPT_DIR, "screen_rects.json")
PREVIEW_DIR = os.path.expanduser(r"~\.gemini\antigravity\brain\a33b2898-f9c2-4b49-813e-108f618d64ed\drafts\tv_phase3\renders")

os.makedirs(MESH_OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)

ITEM_STICK = 392
ITEM_LOG_PLANK = 395
ITEM_CIRCUIT_BOARD = 416
ITEM_WIRE = 418

# Exact 8 material slot names for SotfWoodTv v2.0.0:
# (base_rgb, roughness, metallic, tex_file_or_None, tint_factor, bump_strength)
MATERIAL_SPECS = {
    "wood_cabinet":   ((0.68, 0.48, 0.32), 0.62, 0.00, "tex_tv_wood.png",    0.00, 0.14),
    "metal_chassis":  ((0.18, 0.19, 0.21), 0.36, 0.74, "tex_tv_chassis.png", 0.00, 0.06),
    "speaker_grille": ((0.14, 0.14, 0.14), 0.84, 0.06, "tex_tv_grille.png",  0.00, 0.22),
    "pcb_green":      ((0.08, 0.28, 0.12), 0.38, 0.24, "tex_tv_pcb.png",     0.00, 0.10),
    "copper_wire":    ((0.80, 0.40, 0.17), 0.28, 0.88, None,                 0.00, 0.00),
    "forged_iron":    ((0.16, 0.17, 0.19), 0.46, 0.80, "tex_tv_iron.png",    0.00, 0.16),
    "screen_dark":    ((0.022, 0.025, 0.032), 0.11, 0.06, None,              0.00, 0.00),
    "brass_dial":     ((0.86, 0.65, 0.23), 0.24, 0.90, None,                 0.00, 0.00),
    # Studio-only backdrop material (never exported into .sotfmesh.gz)
    "_studio_backdrop": ((0.30, 0.26, 0.22), 0.82, 0.00, None,               0.00, 0.00),
}

_MAT_CACHE: dict[str, bpy.types.Material] = {}


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _MAT_CACHE.clear()


def get_mat(name: str) -> bpy.types.Material:
    if name in _MAT_CACHE:
        return _MAT_CACHE[name]
    if name not in MATERIAL_SPECS:
        raise KeyError(f"Unknown SotfWoodTv material '{name}'")
    rgb, rough, metal, tex_file, tint_factor, bump_str = MATERIAL_SPECS[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal

    if tex_file:
        tex_path = os.path.join(TEX_DIR, tex_file)
        if os.path.exists(tex_path):
            tex_node = nt.nodes.new("ShaderNodeTexImage")
            tex_node.image = bpy.data.images.load(tex_path, check_existing=True)
            if tint_factor > 0.0:
                mix = nt.nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs["Factor"].default_value = tint_factor
                mix.inputs["B"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
                nt.links.new(tex_node.outputs["Color"], mix.inputs["A"])
                nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
            else:
                nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
            if bump_str > 0.0:
                bump = nt.nodes.new("ShaderNodeBump")
                bump.inputs["Strength"].default_value = bump_str
                bump.inputs["Distance"].default_value = 0.004
                nt.links.new(tex_node.outputs["Color"], bump.inputs["Height"])
                nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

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


def add_uv_box(obj: bpy.types.Object, scale: float = 1.6):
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


def add_uv_planar_xz(obj: bpy.types.Object, min_x: float, max_x: float, min_z: float, max_z: float):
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


def make_box(name: str, center, size, mat_name: str, rot_euler=(0, 0, 0), bevel: float = 0.005,
             bevel_segs: int = 2, smooth: bool = False, uv_scale: float = 1.6) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=min(bevel, min(size) * 0.35),
            segments=bevel_segs,
            affect="EDGES",
            clamp_overlap=True,
        )
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_beam(name: str, p0, p1, width: float, depth: float, mat_name: str,
              bevel: float = 0.004, smooth: bool = False, uv_scale: float = 1.4) -> bpy.types.Object:
    """Create a beveled rectangular timber/iron beam running cleanly from p0 to p1."""
    v0, v1 = Vector(p0), Vector(p1)
    d = v1 - v0
    length = max(d.length, 1e-4)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((width, depth, length)), verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=min(bevel, min(width, depth, length) * 0.30),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )
    quat = Vector((0, 0, 1)).rotation_difference(d.normalized())
    mid = (v0 + v1) * 0.5
    bmesh.ops.transform(bm, matrix=Matrix.Translation(mid) @ quat.to_matrix().to_4x4(), verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_cylinder(name: str, p0, p1, r0: float, r1: float, mat_name: str,
                  segs: int = 12, cap: bool = True, smooth: bool = True, uv_scale: float = 1.8) -> bpy.types.Object:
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


def make_sphere(name: str, center, radius: float, mat_name: str,
                u_segs: int = 12, v_segs: int = 8, scale_xyz=(1, 1, 1),
                smooth: bool = True, uv_scale: float = 2.0) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=radius)
    bmesh.ops.scale(bm, vec=Vector(scale_xyz), verts=bm.verts)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)), verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_lathe_y(name: str, profile_ry: list[tuple[float, float]], center, mat_name: str,
                 segs: int = 20, cap_back: bool = False, cap_front: bool = False,
                 smooth: bool = True, uv_scale: float = 2.5) -> bpy.types.Object:
    """Revolve a list of (radius, local_y) points around the +Y axis (facing front)."""
    bm = bmesh.new()
    rings = []
    for r, ly in profile_ry:
        ring = []
        r_safe = max(r, 1e-4)
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((math.cos(a) * r_safe, ly, math.sin(a) * r_safe)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    if cap_back and profile_ry[0][0] > 1e-3:
        bm.faces.new(rings[0])
    if cap_front and profile_ry[-1][0] > 1e-3:
        bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)), verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_tube_path(name: str, points: list[tuple[float, float, float]], radius: float, mat_name: str,
                   segs: int = 8, closed: bool = False, cap_ends: bool = True,
                   smooth: bool = True, uv_scale: float = 2.5) -> bpy.types.Object:
    pts = [Vector(p) for p in points]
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
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            v = p + side * (math.cos(a) * radius) + up * (math.sin(a) * radius)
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


def make_coiled_wire(name: str, p0, p1, coil_radius: float, wire_radius: float, turns: float,
                     sag: float = 0.0, mat_name: str = "copper_wire", steps_per_turn: int = 6) -> bpy.types.Object:
    """Create a realistic coiled copper cable between p0 and p1 with optional sag."""
    v0, v1 = Vector(p0), Vector(p1)
    axis = v1 - v0
    length = max(axis.length, 1e-4)
    t_dir = axis / length
    ref = Vector((0, 1, 0)) if abs(t_dir.y) < 0.85 else Vector((1, 0, 0))
    u_dir = t_dir.cross(ref).normalized()
    w_dir = t_dir.cross(u_dir).normalized()
    total_steps = max(int(turns * steps_per_turn), 12)
    pts = []
    for i in range(total_steps + 1):
        f = i / total_steps
        env = math.sin(f * math.pi)  # taper coil radius smoothly at terminals
        ang = f * turns * 2.0 * math.pi
        r_here = coil_radius * (0.25 + 0.75 * env)
        p = v0.lerp(v1, f) + (u_dir * math.cos(ang) + w_dir * math.sin(ang)) * r_here
        p.z -= sag * env
        pts.append((p.x, p.y, p.z))
    return make_tube_path(name, pts, wire_radius, mat_name, segs=6, smooth=True)


def make_screen_panel(name: str, cx: float, front_y: float, cz: float, width: float, height: float,
                      thickness: float = 0.012) -> bpy.types.Object:
    """Create the dark recessed 16:9 screen backing slab with its +Y face strictly at front_y."""
    obj = make_box(
        name,
        (cx, front_y - thickness * 0.5, cz),
        (width, thickness, height),
        "screen_dark",
        bevel=0.0,
        smooth=False,
        uv_scale=1.0,
    )
    add_uv_planar_xz(obj, cx - width * 0.5, cx + width * 0.5, cz - height * 0.5, cz + height * 0.5)
    return obj


def make_pcb_module(prefix: str, center, width: float, height: float, facing_sign: float = -1.0,
                    thickness: float = 0.006, add_cage: bool = True) -> list[bpy.types.Object]:
    """
    Build a detailed survival circuit board assembly (green PCB + brass standoffs + finned heatsink
    + capacitors + copper coil + optional forged-iron protective guard rails).
    facing_sign = -1.0 means component side faces -Y (back of TV); +1.0 faces +Y.
    """
    cx, cy, cz = center
    s = facing_sign
    objs = []

    # Main FR-4 green PCB slab with 1:1 UV mapping so traces & IC silkscreen look crisp
    pcb = make_box(f"{prefix}_board", (cx, cy, cz), (width, thickness, height), "pcb_green", bevel=0.001, bevel_segs=1)
    add_uv_planar_xz(pcb, cx - width * 0.5, cx + width * 0.5, cz - height * 0.5, cz + height * 0.5)
    objs.append(pcb)

    # 4 corner brass standoffs behind the board
    sx = width * 0.43
    sz = height * 0.43
    for ix in (-1, 1):
        for iz in (-1, 1):
            objs.append(make_cylinder(
                f"{prefix}_standoff_{ix}_{iz}",
                (cx + ix * sx, cy - s * 0.014, cz + iz * sz),
                (cx + ix * sx, cy + s * (thickness * 0.5 + 0.003), cz + iz * sz),
                0.006, 0.006, "brass_dial", segs=6, smooth=False,
            ))

    # Finned aluminum/gunmetal heatsink block on upper-left quadrant
    hs_w = width * 0.30
    hs_h = height * 0.32
    hs_x = cx - width * 0.22
    hs_z = cz + height * 0.16
    objs.append(make_box(
        f"{prefix}_hs_base",
        (hs_x, cy + s * (thickness * 0.5 + 0.004), hs_z),
        (hs_w, 0.008, hs_h),
        "metal_chassis", bevel=0.001, bevel_segs=1,
    ))
    n_fins = 5
    for k in range(n_fins):
        fx = hs_x - hs_w * 0.42 + k * (hs_w * 0.84 / (n_fins - 1))
        objs.append(make_box(
            f"{prefix}_hs_fin_{k}",
            (fx, cy + s * (thickness * 0.5 + 0.013), hs_z),
            (0.0035, 0.014, hs_h * 0.94),
            "metal_chassis", bevel=0.0,
        ))

    # 3 electrolytic cylindrical capacitors on lower-right
    cap_r = min(width, height) * 0.065
    for k in range(3):
        cap_x = cx + width * (0.14 + k * 0.11)
        cap_z = cz - height * 0.20
        objs.append(make_cylinder(
            f"{prefix}_cap_{k}",
            (cap_x, cy + s * (thickness * 0.5), cap_z),
            (cap_x, cy + s * (thickness * 0.5 + 0.020), cap_z),
            cap_r, cap_r, "metal_chassis", segs=10, smooth=True,
        ))
        objs.append(make_cylinder(
            f"{prefix}_captop_{k}",
            (cap_x, cy + s * (thickness * 0.5 + 0.019), cap_z),
            (cap_x, cy + s * (thickness * 0.5 + 0.022), cap_z),
            cap_r * 0.82, cap_r * 0.82, "brass_dial", segs=10, smooth=True,
        ))

    # Toroidal copper choke inductor on upper-right
    choke_r = min(width, height) * 0.095
    choke_x = cx + width * 0.24
    choke_z = cz + height * 0.18
    coil_pts = []
    for i in range(13):
        a = 2.0 * math.pi * i / 12
        coil_pts.append((
            choke_x + math.cos(a) * choke_r,
            cy + s * (thickness * 0.5 + 0.010),
            choke_z + math.sin(a) * choke_r,
        ))
    objs.append(make_tube_path(f"{prefix}_choke", coil_pts, choke_r * 0.36, "copper_wire", segs=6, closed=True))

    # Brass screw terminal strip along lower-left edge
    objs.append(make_box(
        f"{prefix}_term_blk",
        (cx - width * 0.22, cy + s * (thickness * 0.5 + 0.008), cz - height * 0.28),
        (width * 0.32, 0.014, height * 0.12),
        "forged_iron", bevel=0.001, bevel_segs=1,
    ))
    for k in range(4):
        tx = cx - width * 0.34 + k * (width * 0.08)
        objs.append(make_cylinder(
            f"{prefix}_term_{k}",
            (tx, cy + s * (thickness * 0.5 + 0.013), cz - height * 0.28),
            (tx, cy + s * (thickness * 0.5 + 0.018), cz - height * 0.28),
            0.0045, 0.0045, "brass_dial", segs=6, smooth=False,
        ))

    if add_cage:
        # Twin forged-iron protective guard rails arching slightly over the PCB
        for iz, z_off in ((-1, -height * 0.34), (1, height * 0.34)):
            guard_pts = [
                (cx - width * 0.52, cy - s * 0.012, cz + z_off),
                (cx - width * 0.48, cy + s * 0.026, cz + z_off),
                (cx + width * 0.48, cy + s * 0.026, cz + z_off),
                (cx + width * 0.52, cy - s * 0.012, cz + z_off),
            ]
            objs.append(make_tube_path(f"{prefix}_guard_{iz}", guard_pts, 0.0045, "forged_iron", segs=6, smooth=False))

    return objs


def make_speaker_driver(prefix: str, center, outer_r: float, num_bolts: int = 6, segs: int = 20) -> list[bpy.types.Object]:
    """
    Build a high-craft recessed acoustic speaker driver facing +Y:
    brushed gunmetal flange ring, brass mounting bolts, curved surround + woven cone,
    copper voice-coil trim ring, and gleaming sculpted brass bullet phase plug.
    """
    cx, cy, cz = center
    objs = []

    # Brushed gunmetal outer bezel ring (lathe profile around +Y)
    inner_r = outer_r * 0.80
    flange_prof = [
        (inner_r, -0.006),
        (outer_r, -0.006),
        (outer_r, 0.006),
        (outer_r * 0.94, 0.010),
        (inner_r * 1.04, 0.010),
        (inner_r, 0.005),
    ]
    objs.append(make_lathe_y(f"{prefix}_flange", flange_prof, (cx, cy, cz), "metal_chassis", segs=segs, smooth=True))

    # Recessed rubber surround + concave woven speaker cone
    plug_r = outer_r * 0.23
    cone_prof = [
        (inner_r * 1.02, 0.004),
        (inner_r * 0.94, 0.011),
        (inner_r * 0.84, 0.003),
        (inner_r * 0.55, -0.014),
        (plug_r * 1.05, -0.024),
        (plug_r * 0.85, -0.024),
    ]
    objs.append(make_lathe_y(f"{prefix}_cone", cone_prof, (cx, cy, cz), "speaker_grille", segs=segs, smooth=True))

    # Copper voice-coil trim collar deep in cone throat
    coil_prof = [
        (plug_r * 1.24, -0.021),
        (plug_r * 1.00, -0.023),
        (plug_r * 1.00, -0.015),
        (plug_r * 1.18, -0.016),
    ]
    objs.append(make_lathe_y(f"{prefix}_vcoil", coil_prof, (cx, cy, cz), "copper_wire", segs=max(12, segs - 4), smooth=True))

    # Gleaming sculpted brass bullet phase plug protruding gently from center
    plug_prof = [
        (plug_r * 0.96, -0.024),
        (plug_r * 0.98, -0.010),
        (plug_r * 0.82, 0.002),
        (plug_r * 0.45, 0.010),
        (0.0008, 0.013),
    ]
    objs.append(make_lathe_y(f"{prefix}_plug", plug_prof, (cx, cy, cz), "brass_dial", segs=max(12, segs - 4), cap_back=True, smooth=True))

    # Brass mounting hex bolts around flange perimeter
    bolt_r = outer_r * 0.90
    bolt_rad = max(outer_r * 0.042, 0.0032)
    for k in range(num_bolts):
        a = 2.0 * math.pi * k / num_bolts + math.pi / num_bolts
        bx = cx + math.cos(a) * bolt_r
        bz = cz + math.sin(a) * bolt_r
        objs.append(make_cylinder(
            f"{prefix}_bolt_{k}",
            (bx, cy + 0.005, bz),
            (bx, cy + 0.0125, bz),
            bolt_rad, bolt_rad * 0.88, "brass_dial", segs=6, smooth=False,
        ))

    return objs


def make_rotary_knob(prefix: str, center, radius: float, depth: float, facing_sign: float = 1.0) -> list[bpy.types.Object]:
    """Sculpted vintage brushed brass rotary dial with dark collar and pointer ridge."""
    cx, cy, cz = center
    s = facing_sign
    objs = [
        # Gunmetal mounting collar
        make_cylinder(
            f"{prefix}_collar",
            (cx, cy, cz),
            (cx, cy + s * (depth * 0.35), cz),
            radius * 1.16, radius * 1.08, "metal_chassis", segs=16, smooth=True,
        ),
        # Tapered brass knob drum
        make_cylinder(
            f"{prefix}_drum",
            (cx, cy + s * (depth * 0.25), cz),
            (cx, cy + s * depth, cz),
            radius, radius * 0.86, "brass_dial", segs=16, smooth=True,
        ),
        # Indicator pointer rib on front face
        make_box(
            f"{prefix}_ptr",
            (cx, cy + s * (depth + 0.0018), cz + radius * 0.32),
            (radius * 0.22, 0.004, radius * 0.55),
            "forged_iron", bevel=0.0005, bevel_segs=1,
        ),
    ]
    return objs


def make_iron_corner_bracket(prefix: str, corner_xyz, sx: float, sz: float, y_min: float, y_max: float,
                             arm_len: float = 0.09, thick: float = 0.008) -> list[bpy.types.Object]:
    """Forged-iron L-shaped corner strap with bolt heads wrapping a timber frame corner."""
    cx, _, cz = corner_xyz
    y_mid = (y_min + y_max) * 0.5
    y_span = y_max - y_min
    objs = [
        # Horizontal arm along X inward (sx = -1 means corner is on +X, arm goes -X)
        make_box(
            f"{prefix}_arm_x",
            (cx + sx * arm_len * 0.5, y_mid, cz + sz * thick * 0.5),
            (arm_len, y_span, thick),
            "forged_iron", bevel=0.0015, bevel_segs=1,
        ),
        # Vertical arm along Z inward
        make_box(
            f"{prefix}_arm_z",
            (cx + sx * thick * 0.5, y_mid, cz + sz * arm_len * 0.5),
            (thick, y_span, arm_len),
            "forged_iron", bevel=0.0015, bevel_segs=1,
        ),
        # Front faceplate L-gusset
        make_box(
            f"{prefix}_front_x",
            (cx + sx * arm_len * 0.5, y_max + thick * 0.35, cz + sz * (arm_len * 0.24)),
            (arm_len, thick * 0.85, arm_len * 0.44),
            "forged_iron", bevel=0.0012, bevel_segs=1,
        ),
        make_box(
            f"{prefix}_front_z",
            (cx + sx * (arm_len * 0.24), y_max + thick * 0.35, cz + sz * arm_len * 0.5),
            (arm_len * 0.44, thick * 0.85, arm_len),
            "forged_iron", bevel=0.0012, bevel_segs=1,
        ),
    ]
    # 3 tiny bolt heads on front face
    bolt_r = max(arm_len * 0.065, 0.0045)
    for bx, bz in (
        (cx + sx * arm_len * 0.24, cz + sz * arm_len * 0.24),
        (cx + sx * arm_len * 0.74, cz + sz * arm_len * 0.24),
        (cx + sx * arm_len * 0.24, cz + sz * arm_len * 0.74),
    ):
        objs.append(make_cylinder(
            f"{prefix}_b_{round(bx*100)}_{round(bz*100)}",
            (bx, y_max + thick * 0.65, bz),
            (bx, y_max + thick * 1.25, bz),
            bolt_r, bolt_r * 0.85, "forged_iron", segs=6, smooth=False,
        ))
    return objs


def join_objects(objs: list[bpy.types.Object], name: str) -> bpy.types.Object:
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


def export_sotfmesh(asset_id: str, parts: list[tuple[str, int, bool, list[bpy.types.Object]]],
                    check_ingredients: dict[int, int],
                    screen_spec: tuple[float, float, float, float, float] | None = None) -> dict:
    """
    Export multi-part Blender model to Unity-ready compressed .sotfmesh.gz (SMF1 format).
    Blender RH Z-up -> Unity LH Y-up: (bx, by, bz) -> (bx, bz, by), winding flipped (0, 2, 1).
    If screen_spec = (cx, front_y, cz, width, height) is given, strictly validates screen aperture clearance.
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()
    part_blobs = []
    total_tris = 0
    total_verts = 0
    ing_counts: dict[int, int] = {}
    min_u = [1e9, 1e9, 1e9]
    max_u = [-1e9, -1e9, -1e9]
    min_b = [1e9, 1e9, 1e9]
    max_b = [-1e9, -1e9, -1e9]
    used_mats: set[str] = set()
    scr_min = [1e9, 1e9, 1e9]
    scr_max = [-1e9, -1e9, -1e9]
    occluding_verts = 0

    for pname, item_id, cast_shadows, objs in parts:
        ing_counts[item_id] = ing_counts.get(item_id, 0) + 1
        obj = join_objects(objs, pname)

        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        mesh.calc_loop_triangles()

        world_m = eval_obj.matrix_world
        normal_m = world_m.to_3x3().inverted_safe().transposed()
        uv_layer = mesh.uv_layers.active.data if mesh.uv_layers.active else None

        mat_names = [m.name if m else "wood_cabinet" for m in mesh.materials]
        if not mat_names:
            mat_names = ["wood_cabinet"]

        verts_u = []
        norms_u = []
        uvs_u = []
        vert_dedup = {}
        sub_indices: dict[str, list[int]] = {}

        for tri in mesh.loop_triangles:
            m_idx = tri.material_index if 0 <= tri.material_index < len(mat_names) else 0
            m_name = mat_names[m_idx]
            used_mats.add(m_name)
            idx_list = sub_indices.setdefault(m_name, [])

            tri_u_idx = []
            for li in tri.loops:
                loop = mesh.loops[li]
                v_world = world_m @ mesh.vertices[loop.vertex_index].co
                if tri.use_smooth:
                    n_local = loop.normal if loop.normal.length > 1e-6 else mesh.vertices[loop.vertex_index].normal
                else:
                    n_local = tri.normal
                n_world = (normal_m @ n_local).normalized()
                uv = uv_layer[li].uv if uv_layer else (0.0, 0.0)

                bx, by, bz = float(v_world.x), float(v_world.y), float(v_world.z)
                min_b[0] = min(min_b[0], bx); max_b[0] = max(max_b[0], bx)
                min_b[1] = min(min_b[1], by); max_b[1] = max(max_b[1], by)
                min_b[2] = min(min_b[2], bz); max_b[2] = max(max_b[2], bz)
                if screen_spec is not None:
                    scx, sfy, scz, sw, sh = screen_spec
                    if m_name == "screen_dark" and abs(bz - scz) <= sh * 0.52 and abs(bx - scx) <= sw * 0.52 and by >= sfy - 0.03:
                        scr_min[0] = min(scr_min[0], bx); scr_max[0] = max(scr_max[0], bx)
                        scr_min[1] = min(scr_min[1], by); scr_max[1] = max(scr_max[1], by)
                        scr_min[2] = min(scr_min[2], bz); scr_max[2] = max(scr_max[2], bz)
                    elif m_name != "screen_dark":
                        if (abs(bx - scx) < sw * 0.5 - 0.002 and
                                abs(bz - scz) < sh * 0.5 - 0.002 and
                                by > sfy + 0.0005):
                            occluding_verts += 1

                # Blender (bx, by, bz) -> Unity (ux=bx, uy=bz, uz=by)
                ux, uy, uz = bx, bz, by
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

            # Flip winding (0, 2, 1) for RH -> LH
            idx_list.append(tri_u_idx[0])
            idx_list.append(tri_u_idx[2])
            idx_list.append(tri_u_idx[1])
            total_tris += 1

        total_verts += len(verts_u)
        eval_obj.to_mesh_clear()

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

    if ing_counts != check_ingredients:
        raise ValueError(f"[{asset_id}] Ingredient mismatch: got {ing_counts}, expected {check_ingredients}")

    allowed_mats = {
        "wood_cabinet", "metal_chassis", "speaker_grille", "pcb_green",
        "copper_wire", "forged_iron", "screen_dark", "brass_dial",
    }
    bad_mats = used_mats - allowed_mats
    if bad_mats:
        raise ValueError(f"[{asset_id}] Unexpected material slots exported: {bad_mats}")

    if screen_spec is not None:
        scx, sfy, scz, sw, sh = screen_spec
        assert occluding_verts == 0, f"[{asset_id}] {occluding_verts} vertices intrude in front of screen aperture!"
        assert abs((scr_max[0] - scr_min[0]) - sw) < 0.002, f"[{asset_id}] screen width mismatch: {scr_max[0]-scr_min[0]} vs {sw}"
        assert abs((scr_max[2] - scr_min[2]) - sh) < 0.002, f"[{asset_id}] screen height mismatch: {scr_max[2]-scr_min[2]} vs {sh}"
        assert abs(scr_max[1] - sfy) < 0.001, f"[{asset_id}] screen front_y mismatch: {scr_max[1]} vs {sfy}"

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
        "mesh_path": out_path,
        "parts": len(part_blobs),
        "ingredients": ing_counts,
        "materials": sorted(used_mats),
        "verts": total_verts,
        "tris": total_tris,
        "raw_kb": round(len(raw) / 1024.0, 1),
        "gz_kb": round(os.path.getsize(out_path) / 1024.0, 1),
        "blender_bounds_min": [round(x, 4) for x in min_b],
        "blender_bounds_max": [round(x, 4) for x in max_b],
        "blender_size": [round(max_b[i] - min_b[i], 4) for i in range(3)],
        "unity_bounds_min": [round(x, 4) for x in min_u],
        "unity_bounds_max": [round(x, 4) for x in max_u],
        "unity_size": [round(max_u[i] - min_u[i], 4) for i in range(3)],
    }
    print(f"EXPORT {asset_id}: {json.dumps(stats)}")
    return stats


def render_studio_preview(asset_id: str, suffix: str = "", is_wall: bool = False,
                          azimuth_deg: float = 28.0, elev_deg: float = 16.0,
                          res: int = 720, dist_mult: float = 2.40, lens: float = 46.0) -> str:
    """Render a crisp 3/4 studio preview PNG AFTER export_sotfmesh."""
    scene = bpy.context.scene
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
    if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]:
        scene.view_settings.view_transform = "AgX"
    scene.view_settings.exposure = 0.35

    # Compute bounds of exported model objects (ignore temporary _Studio* objects)
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in scene.objects:
        if obj.type != "MESH" or obj.name.startswith("_Studio"):
            continue
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x); max_v.x = max(max_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y); max_v.y = max(max_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z); max_v.z = max(max_v.z, wc.z)
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.length * 0.5, 0.25)

    # Clean up any previous temporary studio objects before adding fresh ones
    for obj in list(scene.objects):
        if obj.name.startswith("_Studio"):
            bpy.data.objects.remove(obj, do_unlink=True)

    # Grounded studio floor at z=0.0 or flush wall at y=0.0 (only when viewing from front)
    viewing_back = abs(azimuth_deg) > 95.0
    if is_wall and not viewing_back:
        bg = make_box("_StudioWall", (center.x, -0.06, center.z), (radius * 7, 0.12, radius * 7),
                      "_studio_backdrop", bevel=0.0, uv_scale=0.5)
        bg.hide_render = False
    elif not is_wall:
        bg = make_box("_StudioFloor", (center.x, center.y, -0.04), (radius * 9, radius * 9, 0.08),
                      "_studio_backdrop", bevel=0.0, uv_scale=0.5)
        bg.hide_render = False

    world = bpy.data.worlds.new("_StudioWorld")
    scene.world = world
    world.use_nodes = True
    w_bg = world.node_tree.nodes.get("Background")
    if w_bg:
        w_bg.inputs[0].default_value = (0.16, 0.19, 0.23, 1.0)
        w_bg.inputs[1].default_value = 0.95

    az = math.radians(azimuth_deg)
    el = math.radians(elev_deg)
    dist = radius * dist_mult
    cam_pos = center + Vector((
        math.sin(az) * math.cos(el) * dist,
        math.cos(az) * math.cos(el) * dist,
        math.sin(el) * dist,
    ))
    cam_data = bpy.data.cameras.new("_StudioCam")
    cam_data.lens = lens
    cam_obj = bpy.data.objects.new("_StudioCam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (center - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    def add_area(lname, loc, energy, color, lsize):
        ld = bpy.data.lights.new(lname, type="AREA")
        ld.energy = energy * (radius * radius)
        ld.color = color
        ld.size = lsize * radius
        lo = bpy.data.objects.new(lname, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (center - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()

    sign_y = -1.0 if viewing_back else 1.0
    add_area("_StudioKey", center + Vector((radius * 1.9, sign_y * radius * 2.2, radius * 2.1)), 110.0, (1.0, 0.95, 0.88), 1.8)
    add_area("_StudioFill", center + Vector((-radius * 2.2, sign_y * radius * 1.5, radius * 1.1)), 48.0, (0.78, 0.88, 1.0), 2.4)
    add_area("_StudioRim", center + Vector((-radius * 0.8, -sign_y * radius * 2.0, radius * 1.9)), 65.0, (1.0, 0.84, 0.62), 1.6)

    fname = f"{asset_id}{suffix}.png"
    out_png = os.path.join(PREVIEW_DIR, fname)
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED {out_png}")
    return out_png


# ===========================================================================
# MODEL 1: tv_small (Small Tabletop / Floor Survival TV)
#   Flush at z=0.0, front +Y, width ~1.38m, height ~0.96m (cabinet), depth ~0.34m
#   Screen: 1.22 x 0.686 centered at Blender (0, +0.115, 0.565)
#   Exact 7 parts: 4 Stick (392), 2 Wire (418), 1 CircuitBoard (416)
# ===========================================================================
def build_tv_small() -> tuple[dict, dict]:
    reset_scene()

    # Exact screen spec
    scr_w, scr_h = 1.22, 0.686
    scr_cx, scr_cy, scr_cz = 0.0, 0.115, 0.565
    # Screen spans: x in [-0.610, +0.610], z in [0.222, 0.908], front face y=+0.115

    # --- PART 1 (392 Stick #1): Angled survival stand legs, iron foot shoes & lower cabinet deck ---
    p1 = []
    # 4 splayed wooden legs seated cleanly inside forged-iron foot shoes (flush at z=0.000) up into bottom deck (z=0.116)
    leg_specs = [
        ((-0.56,  0.125, 0.022), (-0.49,  0.075, 0.116)),  # front-left
        ((-0.56, -0.125, 0.022), (-0.49, -0.075, 0.116)),  # rear-left
        (( 0.56,  0.125, 0.022), ( 0.49,  0.075, 0.116)),  # front-right
        (( 0.56, -0.125, 0.022), ( 0.49, -0.075, 0.116)),  # rear-right
    ]
    for idx, (bot, top) in enumerate(leg_specs):
        p1.append(make_beam(f"leg_{idx}", bot, top, 0.042, 0.042, "wood_cabinet", bevel=0.004))
        # Forged-iron flat foot shoe resting strictly at z = 0.000 .. 0.022
        p1.append(make_box(f"foot_pad_{idx}", (bot[0], bot[1], 0.011), (0.058, 0.058, 0.022),
                           "forged_iron", bevel=0.002, bevel_segs=1))
        # Upper iron collar bracket where leg joins bottom deck
        p1.append(make_box(f"leg_collar_{idx}", (top[0], top[1], 0.104), (0.056, 0.056, 0.016),
                           "forged_iron", bevel=0.0015, bevel_segs=1))
    # Side leg stretchers (connect front & back legs) + long central horizontal stretcher
    for sx_sign, sx in ((-1, -0.532), (1, 0.532)):
        p1.append(make_beam(f"side_stretch_{sx_sign}", (sx, -0.106, 0.052), (sx, 0.106, 0.052),
                            0.028, 0.030, "wood_cabinet", bevel=0.003))
    p1.append(make_beam("center_stretch", (-0.532, 0.0, 0.052), (0.532, 0.0, 0.052),
                        0.032, 0.032, "wood_cabinet", bevel=0.003))
    # Main cedar bottom deck slab (z = 0.108 .. 0.144, width 1.38m, y = -0.162 .. +0.156)
    p1.append(make_box("cab_bottom_deck", (0.0, -0.003, 0.126), (1.380, 0.318, 0.036),
                       "wood_cabinet", bevel=0.006, uv_scale=1.2))

    # --- PART 2 (392 Stick #2): Left cedar cabinet cheek & top crown roof + left iron brackets ---
    p2 = []
    # Left cheek wall (x = -0.690 .. -0.636, z = 0.140 .. 0.928)
    p2.append(make_box("cab_left_cheek", (-0.663, -0.003, 0.534), (0.054, 0.318, 0.788),
                       "wood_cabinet", bevel=0.006, uv_scale=1.2))
    # Top cedar roof plank (z = 0.924 .. 0.960, width 1.380m)
    p2.append(make_box("cab_top_roof", (0.0, -0.003, 0.942), (1.380, 0.318, 0.036),
                       "wood_cabinet", bevel=0.006, uv_scale=1.2))
    # Subtle top-edge chamfered overhang trim rail
    p2.append(make_box("cab_top_lip", (0.0, 0.148, 0.944), (1.364, 0.020, 0.024),
                       "wood_cabinet", bevel=0.004, uv_scale=1.4))
    # Forged-iron corner straps on left top & left bottom corners
    p2.extend(make_iron_corner_bracket("iron_tl", (-0.691, 0.0, 0.961),  1.0, -1.0, -0.150, 0.156, arm_len=0.088, thick=0.006))
    p2.extend(make_iron_corner_bracket("iron_bl", (-0.691, 0.0, 0.107),  1.0,  1.0, -0.150, 0.156, arm_len=0.088, thick=0.006))

    # --- PART 3 (392 Stick #3): Right cedar cabinet cheek, rear vented wooden enclosure & right iron brackets ---
    p3 = []
    # Right cheek wall (x = +0.636 .. +0.690)
    p3.append(make_box("cab_right_cheek", (0.663, -0.003, 0.534), (0.054, 0.318, 0.788),
                       "wood_cabinet", bevel=0.006, uv_scale=1.2))
    # Rear solid wooden enclosure panels flanking the open central PCB bay (x in [-0.26, +0.26], z in [0.34, 0.76])
    p3.append(make_box("rear_left_panel", (-0.455, -0.132, 0.534), (0.380, 0.044, 0.786),
                       "wood_cabinet", bevel=0.004, uv_scale=1.3))
    p3.append(make_box("rear_right_panel", (0.455, -0.132, 0.534), (0.380, 0.044, 0.786),
                       "wood_cabinet", bevel=0.004, uv_scale=1.3))
    p3.append(make_box("rear_upper_band", (0.0, -0.132, 0.842), (0.550, 0.044, 0.172),
                       "wood_cabinet", bevel=0.004, uv_scale=1.3))
    p3.append(make_box("rear_lower_band", (0.0, -0.132, 0.242), (0.550, 0.044, 0.204),
                       "wood_cabinet", bevel=0.004, uv_scale=1.3))
    # Inner dark backing wall behind PCB bay (y = -0.118 .. -0.095)
    p3.append(make_box("rear_pcb_backwall", (0.0, -0.108, 0.545), (0.540, 0.022, 0.440),
                       "metal_chassis", bevel=0.002, bevel_segs=1))
    # Rear slatted ventilation louvres on left & right wooden back panels
    for side_x in (-0.455, 0.455):
        for k in range(5):
            vz = 0.36 + k * 0.088
            p3.append(make_box(f"vent_{round(side_x*10)}_{k}", (side_x, -0.154, vz), (0.26, 0.012, 0.020),
                               "forged_iron", rot_euler=(math.radians(20), 0, 0), bevel=0.001, bevel_segs=1))
    # Forged-iron corner straps on right top & right bottom corners
    p3.extend(make_iron_corner_bracket("iron_tr", (0.691, 0.0, 0.961), -1.0, -1.0, -0.150, 0.156, arm_len=0.088, thick=0.006))
    p3.extend(make_iron_corner_bracket("iron_br", (0.691, 0.0, 0.107), -1.0,  1.0, -0.150, 0.156, arm_len=0.088, thick=0.006))

    # --- PART 4 (392 Stick #4): Matte dark bezel, lower acoustic speaker strip & twin brass rotary knobs ---
    p4 = []
    # Matte dark gunmetal inner bezel framing aperture [-0.612, +0.612] x [0.220, 0.910]
    # Projects cleanly to y = +0.138 (recessing screen backing at +0.115 and Unity quad at +0.121)
    p4.append(make_box("bezel_left",  (-0.625, 0.114, 0.565), (0.026, 0.048, 0.722), "metal_chassis", bevel=0.003, bevel_segs=1))
    p4.append(make_box("bezel_right", ( 0.625, 0.114, 0.565), (0.026, 0.048, 0.722), "metal_chassis", bevel=0.003, bevel_segs=1))
    p4.append(make_box("bezel_top",   ( 0.000, 0.114, 0.918), (1.276, 0.048, 0.016), "metal_chassis", bevel=0.003, bevel_segs=1))
    p4.append(make_box("bezel_bot",   ( 0.000, 0.114, 0.212), (1.276, 0.048, 0.016), "metal_chassis", bevel=0.003, bevel_segs=1))

    # Lower front chin divider shelf between speaker strip and screen
    p4.append(make_box("chin_divider", (0.0, 0.132, 0.204), (1.276, 0.048, 0.012), "wood_cabinet", bevel=0.002, bevel_segs=1))
    # Lower recessed acoustic speaker strip (x in [-0.626, +0.340], z in [0.144, 0.198])
    p4.append(make_box("spk_strip_frame", (-0.143, 0.132, 0.171), (0.976, 0.036, 0.056), "metal_chassis", bevel=0.002, bevel_segs=1))
    p4.append(make_box("spk_strip_grille", (-0.143, 0.142, 0.171), (0.952, 0.022, 0.046), "speaker_grille", bevel=0.001, bevel_segs=1, uv_scale=3.2))
    # 2 slender vertical wooden speaker bar dividers for vintage hi-fi character
    for dx in (-0.30, 0.02):
        p4.append(make_box(f"spk_div_{round(dx*10)}", (dx, 0.151, 0.171), (0.012, 0.008, 0.048), "wood_cabinet", bevel=0.001, bevel_segs=1))
    # Right-side brass control plate (x in [+0.365, +0.626], z in [0.144, 0.198])
    p4.append(make_box("ctrl_plate", (0.495, 0.138, 0.171), (0.262, 0.024, 0.054), "metal_chassis", bevel=0.002, bevel_segs=1))
    # Twin rotary brass dials (Channel + Volume) protruding cleanly to y = +0.168
    p4.extend(make_rotary_knob("dial_ch",  (0.432, 0.148, 0.171), radius=0.0185, depth=0.020, facing_sign=1.0))
    p4.extend(make_rotary_knob("dial_vol", (0.514, 0.148, 0.171), radius=0.0185, depth=0.020, facing_sign=1.0))
    # Vintage toggle switch & brass indicator stud on far right
    p4.append(make_cylinder("pwr_collar", (0.584, 0.146, 0.171), (0.584, 0.156, 0.171), 0.008, 0.006, "brass_dial", segs=10))
    p4.append(make_cylinder("pwr_toggle", (0.584, 0.154, 0.171), (0.584, 0.166, 0.179), 0.0032, 0.0024, "forged_iron", segs=8))

    # --- PART 5 (418 Wire #1): Left coiled copper harness + antenna turret & left rabbit-ear rod ---
    p5 = []
    # Coiled copper power/ground harness curving from left side of rear PCB into brass grommet on rear wood panel
    p5.append(make_coiled_wire(
        "coil_left_main",
        (-0.18, -0.145, 0.44), (-0.42, -0.148, 0.28),
        coil_radius=0.014, wire_radius=0.0045, turns=7.0, sag=0.018,
    ))
    p5.append(make_cylinder("grommet_left", (-0.42, -0.140, 0.28), (-0.42, -0.160, 0.28), 0.014, 0.011, "brass_dial", segs=10))
    # Copper antenna feed wire running up rear center into antenna turret
    p5.append(make_tube_path(
        "ant_feed_left",
        [(-0.08, -0.142, 0.68), (-0.12, -0.162, 0.78), (-0.09, -0.162, 0.94), (-0.04, -0.09, 0.968)],
        0.0045, "copper_wire", segs=6,
    ))
    # Antenna turret base mounted flush on top-rear of cabinet roof (z=0.960)
    p5.append(make_cylinder("ant_base_plate", (0.0, -0.075, 0.956), (0.0, -0.075, 0.976), 0.056, 0.046, "metal_chassis", segs=16))
    p5.append(make_cylinder("ant_base_ring",  (0.0, -0.075, 0.974), (0.0, -0.075, 0.986), 0.036, 0.028, "brass_dial", segs=14))
    # Left swivel pivot ball + telescoping rabbit-ear metal rod (V-shape rising to z~1.16)
    p5.append(make_sphere("ant_pivot_l", (-0.024, -0.075, 0.988), 0.012, "brass_dial", u_segs=10, v_segs=6))
    p5.append(make_cylinder("ant_rod_l1", (-0.024, -0.075, 0.988), (-0.155, -0.100, 1.095), 0.0055, 0.0042, "metal_chassis", segs=8))
    p5.append(make_cylinder("ant_rod_l2", (-0.155, -0.100, 1.095), (-0.255, -0.120, 1.175), 0.0038, 0.0026, "metal_chassis", segs=8))
    p5.append(make_sphere("ant_tip_l", (-0.255, -0.120, 1.175), 0.0075, "brass_dial", u_segs=8, v_segs=6))

    # --- PART 6 (418 Wire #2): Right coiled copper harness + right rabbit-ear rod & tuning coil ---
    p6 = []
    # Coiled copper speaker jumper cable from right side of rear PCB into brass grommet on rear wood panel
    p6.append(make_coiled_wire(
        "coil_right_spk",
        (0.18, -0.145, 0.44), (0.42, -0.148, 0.24),
        coil_radius=0.014, wire_radius=0.0045, turns=7.0, sag=0.020,
    ))
    p6.append(make_cylinder("grommet_right", (0.42, -0.140, 0.24), (0.42, -0.160, 0.24), 0.014, 0.011, "brass_dial", segs=10))
    p6.append(make_tube_path(
        "ant_feed_right",
        [(0.08, -0.142, 0.68), (0.12, -0.162, 0.78), (0.09, -0.162, 0.94), (0.04, -0.09, 0.968)],
        0.0045, "copper_wire", segs=6,
    ))
    # Copper dipole loop ring at antenna turret
    loop_pts = []
    for i in range(13):
        a = 2.0 * math.pi * i / 12
        loop_pts.append((math.cos(a) * 0.055, -0.075 - 0.015, 1.030 + math.sin(a) * 0.042))
    p6.append(make_tube_path("ant_dipole_loop", loop_pts, 0.0036, "copper_wire", segs=6, closed=True))
    # Right swivel pivot ball + telescoping rabbit-ear metal rod
    p6.append(make_sphere("ant_pivot_r", (0.024, -0.075, 0.988), 0.012, "brass_dial", u_segs=10, v_segs=6))
    p6.append(make_cylinder("ant_rod_r1", (0.024, -0.075, 0.988), (0.155, -0.100, 1.095), 0.0055, 0.0042, "metal_chassis", segs=8))
    p6.append(make_cylinder("ant_rod_r2", (0.155, -0.100, 1.095), (0.255, -0.120, 1.175), 0.0038, 0.0026, "metal_chassis", segs=8))
    p6.append(make_sphere("ant_tip_r", (0.255, -0.120, 1.175), 0.0075, "brass_dial", u_segs=8, v_segs=6))

    # --- PART 7 (416 CircuitBoard #1): Recessed 16:9 dark screen backing + visible rear circuit board ---
    p7 = []
    p7.append(make_screen_panel("tv_small_screen", scr_cx, scr_cy, scr_cz, scr_w, scr_h, thickness=0.012))
    # Internal metal chassis housing box directly behind the screen backing
    p7.append(make_box("inner_screen_chassis", (0.0, 0.005, 0.565), (1.230, 0.195, 0.695), "metal_chassis", bevel=0.004, bevel_segs=1))
    # Exposed rear PCB module sitting cleanly in the rear central bay (facing -Y)
    p7.extend(make_pcb_module("small_pcb", (0.0, -0.136, 0.545), width=0.44, height=0.34, facing_sign=-1.0, add_cage=True))

    parts = [
        ("stand_legs_and_base",           ITEM_STICK,         True, p1),
        ("cabinet_left_and_top",          ITEM_STICK,         True, p2),
        ("cabinet_right_and_rear",        ITEM_STICK,         True, p3),
        ("front_bezel_speaker_and_knobs", ITEM_STICK,         True, p4),
        ("wire_left_and_antenna_left",    ITEM_WIRE,          True, p5),
        ("wire_right_and_antenna_right",  ITEM_WIRE,          True, p6),
        ("screen_panel_and_rear_pcb",     ITEM_CIRCUIT_BOARD, True, p7),
    ]
    stats = export_sotfmesh(
        "tv_small", parts,
        check_ingredients={ITEM_STICK: 4, ITEM_WIRE: 2, ITEM_CIRCUIT_BOARD: 1},
        screen_spec=(scr_cx, scr_cy, scr_cz, scr_w, scr_h),
    )
    assert abs(stats["blender_bounds_min"][2] - 0.0) < 0.002, f"tv_small not flush at z=0: {stats['blender_bounds_min']}"

    render_studio_preview("tv_small", suffix="", is_wall=False, azimuth_deg=26.0, elev_deg=15.0, dist_mult=2.48)
    render_studio_preview("tv_small", suffix="_back", is_wall=False, azimuth_deg=150.0, elev_deg=16.0, res=512, dist_mult=2.45)

    rect = {
        "cx": round(scr_cx, 4),
        "cy": round(scr_cz, 4),
        "cz": round(scr_cy + 0.006, 4),
        "width": scr_w,
        "height": scr_h,
    }
    return stats, rect


# ===========================================================================
# MODEL 2: tv_wall (Wall-Mounted Survival TV)
#   Back clamped at y >= 0.002, front +Y, centered around z=0.0
#   width ~2.34m, height ~1.38m, depth ~0.16m
#   Screen: 2.16 x 1.215 centered at Blender (0, +0.125, 0.04)
#   Exact 6 parts: 2 LogPlank (395), 3 Wire (418), 1 CircuitBoard (416)
# ===========================================================================
def build_tv_wall() -> tuple[dict, dict]:
    reset_scene()

    scr_w, scr_h = 2.16, 1.215
    scr_cx, scr_cy, scr_cz = 0.0, 0.125, 0.04
    # Screen spans: x in [-1.080, +1.080], z in [-0.5675, +0.6475], front face y=+0.125
    # Overall frame spans: x in [-1.170, +1.170] (2.34m), z in [-0.675, +0.705] (1.38m), y in [0.002, 0.160] (0.158m)

    # --- PART 1 (395 LogPlank #1): Forged-iron wall mounting bracket/arms + upper & left walnut frame ---
    p1 = []
    # Forged-iron heavy H-frame wall mount plate strictly clamped at y = 0.002 .. 0.016
    for bz in (-0.17, 0.23):
        p1.append(make_box(f"wall_bar_{round(bz*10)}", (0.0, 0.009, bz), (1.36, 0.014, 0.115),
                           "forged_iron", bevel=0.002, bevel_segs=1))
    for bx in (-0.58, 0.0, 0.58):
        p1.append(make_box(f"wall_strut_{round(bx*10)}", (bx, 0.009, 0.030), (0.095, 0.014, 0.52),
                           "forged_iron", bevel=0.002, bevel_segs=1))
        for bz in (-0.17, 0.23):
            # Heavy hex lag-bolt heads seated on the mounting bars (front y=0.014..0.027)
            p1.append(make_cylinder(f"wall_bolt_{round(bx*10)}_{round(bz*10)}",
                                    (bx, 0.014, bz), (bx, 0.027, bz), 0.018, 0.016, "brass_dial", segs=6, smooth=False))
    # Twin vertical VESA mounting rails & 4 heavy standoff arms (y = 0.014 .. 0.068)
    for sx in (-0.48, 0.48):
        p1.append(make_box(f"vesa_rail_{round(sx*10)}", (sx, 0.056, 0.030), (0.065, 0.022, 0.86),
                           "forged_iron", bevel=0.002, bevel_segs=1))
        for az in (-0.17, 0.23):
            p1.append(make_box(f"mount_arm_{round(sx*10)}_{round(az*10)}", (sx, 0.033, az), (0.050, 0.042, 0.075),
                               "forged_iron", bevel=0.002, bevel_segs=1))
            # Brass pivot hinge pin through standoff arm
            p1.append(make_cylinder(f"hinge_pin_{round(sx*10)}_{round(az*10)}",
                                    (sx - 0.034, 0.036, az), (sx + 0.034, 0.036, az), 0.009, 0.009, "brass_dial", segs=10))

    # Top chamfered walnut surround beam (z = 0.650 .. 0.705, y = 0.068 .. 0.158)
    p1.append(make_box("frame_top", (0.0, 0.113, 0.6775), (2.340, 0.090, 0.055), "wood_cabinet", bevel=0.007, uv_scale=1.1))
    # Left chamfered walnut surround cheek (x = -1.170 .. -1.102, z = -0.675 .. +0.705)
    p1.append(make_box("frame_left", (-1.136, 0.113, 0.015), (0.068, 0.090, 1.380), "wood_cabinet", bevel=0.007, uv_scale=1.1))
    # Top-left & bottom-left forged-iron corner straps
    p1.extend(make_iron_corner_bracket("w_iron_tl", (-1.171, 0.0,  0.706),  1.0, -1.0, 0.068, 0.156, arm_len=0.11, thick=0.006))
    p1.extend(make_iron_corner_bracket("w_iron_bl", (-1.171, 0.0, -0.676),  1.0,  1.0, 0.068, 0.156, arm_len=0.11, thick=0.006))

    # --- PART 2 (395 LogPlank #2): Right & bottom walnut frame + integrated slim bottom soundbar grille ---
    p2 = []
    # Right chamfered walnut cheek (x = +1.102 .. +1.170)
    p2.append(make_box("frame_right", (1.136, 0.113, 0.015), (0.068, 0.090, 1.380), "wood_cabinet", bevel=0.007, uv_scale=1.1))
    # Bottom walnut chin rail (z = -0.675 .. -0.645)
    p2.append(make_box("frame_bot", (0.0, 0.113, -0.660), (2.340, 0.090, 0.030), "wood_cabinet", bevel=0.005, uv_scale=1.1))
    # Integrated slim bottom soundbar bay (z = -0.646 .. -0.570, y = 0.088 .. 0.152)
    p2.append(make_box("sb_housing", (0.0, 0.118, -0.608), (2.208, 0.064, 0.074), "metal_chassis", bevel=0.003, bevel_segs=1))
    p2.append(make_box("sb_grille", (-0.095, 0.140, -0.608), (1.920, 0.024, 0.056), "speaker_grille", bevel=0.001, bevel_segs=1, uv_scale=3.4))
    # 3 subtle acoustic soundbar vertical ribs
    for rx in (-0.64, -0.095, 0.45):
        p2.append(make_box(f"sb_rib_{round(rx*10)}", (rx, 0.152, -0.608), (0.012, 0.006, 0.056), "metal_chassis", bevel=0.001, bevel_segs=1))
    # Right soundbar brass rotary control knob + indicator studs (y reaches +0.160)
    p2.extend(make_rotary_knob("wall_dial", (0.985, 0.144, -0.608), radius=0.016, depth=0.016, facing_sign=1.0))
    for k, sx in enumerate((0.915, 1.045)):
        p2.append(make_cylinder(f"wall_stud_{k}", (sx, 0.146, -0.608), (sx, 0.155, -0.608), 0.006, 0.005, "brass_dial", segs=10))
    # Top-right & bottom-right forged-iron corner straps
    p2.extend(make_iron_corner_bracket("w_iron_tr", (1.171, 0.0,  0.706), -1.0, -1.0, 0.068, 0.156, arm_len=0.11, thick=0.006))
    p2.extend(make_iron_corner_bracket("w_iron_br", (1.171, 0.0, -0.676), -1.0,  1.0, 0.068, 0.156, arm_len=0.11, thick=0.006))

    # --- PART 3 (418 Wire #1): Slim matte metal inner bezel, rear metal chassis pan & power copper cable ---
    p3 = []
    # Slim matte metal bezel framing aperture [-1.082, +1.082] x [-0.5695, +0.6495], front at y=+0.141
    p3.append(make_box("w_bez_l", (-1.093, 0.118,  0.040), (0.022, 0.046, 1.242), "metal_chassis", bevel=0.002, bevel_segs=1))
    p3.append(make_box("w_bez_r", ( 1.093, 0.118,  0.040), (0.022, 0.046, 1.242), "metal_chassis", bevel=0.002, bevel_segs=1))
    p3.append(make_box("w_bez_t", ( 0.000, 0.118,  0.659), (2.208, 0.046, 0.018), "metal_chassis", bevel=0.002, bevel_segs=1))
    p3.append(make_box("w_bez_b", ( 0.000, 0.118, -0.579), (2.208, 0.046, 0.018), "metal_chassis", bevel=0.002, bevel_segs=1))
    # Rear brushed gunmetal chassis pan behind screen (y = 0.064 .. 0.114)
    p3.append(make_box("w_rear_pan", (0.0, 0.089, 0.040), (2.190, 0.050, 1.225), "metal_chassis", bevel=0.006, bevel_segs=1))
    # Main braided copper power feed routed cleanly from left VESA rail into PCB box terminal strip (y >= 0.026)
    p3.append(make_coiled_wire(
        "wall_power_coil",
        (-0.48, 0.042, -0.34), (0.68, 0.044, -0.22),
        coil_radius=0.012, wire_radius=0.005, turns=13.0, sag=0.024,
    ))
    p3.append(make_cylinder("pwr_lug_l", (-0.48, 0.036, -0.34), (-0.48, 0.064, -0.34), 0.010, 0.010, "brass_dial", segs=8))
    # Cable clamp clips on rear chassis
    for cx_c in (-0.20, 0.20):
        p3.append(make_box(f"pwr_clip_{round(cx_c*10)}", (cx_c, 0.052, -0.31), (0.026, 0.024, 0.038),
                           "forged_iron", bevel=0.002, bevel_segs=1))

    # --- PART 4 (418 Wire #2): Twin copper audio harnesses from side/rear PCB bay into bottom soundbar ---
    p4 = []
    p4.append(make_tube_path(
        "sb_audio_wire_1",
        [(0.84, 0.045, -0.26), (0.84, 0.042, -0.54), (0.72, 0.068, -0.60), (0.45, 0.082, -0.608)],
        0.006, "copper_wire", segs=6,
    ))
    p4.append(make_tube_path(
        "sb_audio_wire_2",
        [(0.76, 0.045, -0.26), (0.76, 0.042, -0.56), (0.10, 0.052, -0.59), (-0.45, 0.082, -0.608)],
        0.006, "copper_wire", segs=6,
    ))
    for cx_c in (-0.25, 0.35, 0.78):
        p4.append(make_box(f"aud_clip_{round(cx_c*10)}", (cx_c, 0.058, -0.56), (0.024, 0.022, 0.024),
                           "forged_iron", bevel=0.001, bevel_segs=1))

    # --- PART 5 (418 Wire #3): Upper rear shielded copper signal bus & brass terminal lugs ---
    p5 = []
    p5.append(make_tube_path(
        "sig_bus_upper",
        [(0.82, 0.046, 0.16), (0.82, 0.046, 0.44), (0.50, 0.042, 0.46), (-0.50, 0.042, 0.46), (-0.84, 0.056, 0.36)],
        0.0055, "copper_wire", segs=6,
    ))
    p5.append(make_coiled_wire(
        "sig_bus_coil",
        (-0.84, 0.052, 0.36), (-0.84, 0.052, -0.20),
        coil_radius=0.012, wire_radius=0.0045, turns=10.0, sag=0.0,
    ))
    for lx, lz in ((-0.84, 0.36), (-0.84, -0.20), (0.82, 0.44)):
        p5.append(make_cylinder(f"lug_{round(lx*10)}_{round(lz*10)}",
                                (lx, 0.044, lz), (lx, 0.068, lz), 0.010, 0.010, "brass_dial", segs=8))

    # --- PART 6 (416 CircuitBoard #1): Recessed 16:9 dark screen backing + side/rear green PCB box ---
    p6 = []
    p6.append(make_screen_panel("tv_wall_screen", scr_cx, scr_cy, scr_cz, scr_w, scr_h, thickness=0.012))
    # Rear-right protective electronics box housing green circuit board (y = 0.022 .. 0.068, x = +0.62 .. +1.06)
    p6.append(make_box("pcb_box_frame", (0.84, 0.054, -0.04), (0.44, 0.032, 0.50), "metal_chassis", bevel=0.003, bevel_segs=1))
    # Exposed green PCB on rear face of box (facing -Y; y = 0.035, components reach y >= 0.012, safely >= 0.002!)
    p6.extend(make_pcb_module("wall_pcb_rear", (0.84, 0.036, -0.04), width=0.38, height=0.44, facing_sign=-1.0, add_cage=True))
    # Small side-edge green PCB diagnostic tab peeking cleanly inside right rear edge (x = +1.172)
    side_pcb = make_box("wall_pcb_side_tab", (1.171, 0.095, -0.18), (0.008, 0.044, 0.24), "pcb_green", bevel=0.001, bevel_segs=1)
    p6.append(side_pcb)
    p6.append(make_box("wall_pcb_side_bezel", (1.169, 0.095, -0.18), (0.010, 0.056, 0.265), "forged_iron", bevel=0.001, bevel_segs=1))

    parts = [
        ("wall_mount_and_upper_frame",       ITEM_LOG_PLANK,     True, p1),
        ("lower_frame_and_soundbar",         ITEM_LOG_PLANK,     True, p2),
        ("chassis_bezel_and_power_wire",     ITEM_WIRE,          True, p3),
        ("soundbar_audio_wires",             ITEM_WIRE,          True, p4),
        ("rear_signal_bus_wires",            ITEM_WIRE,          True, p5),
        ("screen_panel_and_side_rear_pcb",   ITEM_CIRCUIT_BOARD, True, p6),
    ]
    stats = export_sotfmesh(
        "tv_wall", parts,
        check_ingredients={ITEM_LOG_PLANK: 2, ITEM_WIRE: 3, ITEM_CIRCUIT_BOARD: 1},
        screen_spec=(scr_cx, scr_cy, scr_cz, scr_w, scr_h),
    )
    assert stats["blender_bounds_min"][1] >= 0.0019, f"tv_wall back protrudes behind y=0.002: {stats['blender_bounds_min']}"

    render_studio_preview("tv_wall", suffix="", is_wall=True, azimuth_deg=24.0, elev_deg=10.0, dist_mult=2.68)
    render_studio_preview("tv_wall", suffix="_back", is_wall=True, azimuth_deg=152.0, elev_deg=12.0, res=512, dist_mult=2.65)

    rect = {
        "cx": round(scr_cx, 4),
        "cy": round(scr_cz, 4),
        "cz": round(scr_cy + 0.006, 4),
        "width": scr_w,
        "height": scr_h,
    }
    return stats, rect


# ===========================================================================
# MODEL 3: tv_cinema (Large Survival Lodge Cinema Screen)
#   Flush at z=0.0, front +Y, width ~4.52m, height ~3.22m, depth ~1.12m
#   Screen: 4.20 x 2.3625 centered at Blender (0, +0.145, 1.90)
#   Exact 12 parts: 6 LogPlank (395), 4 Wire (418), 2 CircuitBoard (416)
# ===========================================================================
def build_tv_cinema() -> tuple[dict, dict]:
    reset_scene()

    scr_w, scr_h = 4.20, 2.3625
    scr_cx, scr_cy, scr_cz = 0.0, 0.145, 1.90
    # Screen spans: x in [-2.100, +2.100], z in [0.71875, 3.08125], front face y=+0.145
    # Frame spans:  x in [-2.260, +2.260] (4.52m), z in [0.000, 3.220] (3.22m), y in [-0.560, +0.560] (1.12m)

    def make_trestle_side(side_tag: str, sx: float) -> list[bpy.types.Object]:
        """Build one complete lodge timber A-frame trestle leg assembly at x = sx."""
        t = []
        # Heavy bottom timber foot skid resting strictly flush at z = 0.000 .. 0.096, y = -0.555 .. +0.555
        t.append(make_box(f"{side_tag}_skid", (sx, 0.0, 0.048), (0.145, 1.100, 0.096), "wood_cabinet", bevel=0.008, uv_scale=0.9))
        # Forged-iron foot cap shoes at front & rear skid tips (flush at z = 0.000)
        for end_s in (-1, 1):
            t.append(make_box(f"{side_tag}_shoe_{end_s}", (sx, end_s * 0.515, 0.050), (0.158, 0.090, 0.100),
                              "forged_iron", bevel=0.003, bevel_segs=1))
        # Front A-frame angled trestle leg rising from front skid up into lower sill & post base
        t.append(make_beam(f"{side_tag}_leg_front", (sx, 0.45, 0.085), (sx, 0.11, 0.65),
                           0.115, 0.115, "wood_cabinet", bevel=0.007, uv_scale=0.9))
        # Mid vertical pedestal stub directly beneath main upright post (loads vertical screen weight straight into skid)
        t.append(make_box(f"{side_tag}_post_base", (sx, 0.04, 0.34), (0.135, 0.18, 0.52),
                          "wood_cabinet", bevel=0.007, uv_scale=0.9))
        # Heavy rear angled timber buttress raker rising from rear skid high up into the screen post (z=2.50)
        t.append(make_beam(f"{side_tag}_raker_rear", (sx, -0.46, 0.085), (sx, -0.06, 2.48),
                           0.115, 0.125, "wood_cabinet", bevel=0.007, uv_scale=0.9))
        # Secondary rear cross-strut tying rear raker into main post at z=1.18
        t.append(make_beam(f"{side_tag}_raker_tie", (sx, -0.32, 0.90), (sx, 0.02, 0.62),
                           0.088, 0.088, "wood_cabinet", bevel=0.005, uv_scale=1.0))
        # Inward diagonal knee brace supporting the lower sill beam
        inward = -1.0 if sx > 0 else 1.0
        t.append(make_beam(f"{side_tag}_knee_brace", (sx + inward * 0.05, 0.04, 0.18), (sx + inward * 0.46, 0.04, 0.58),
                           0.085, 0.105, "wood_cabinet", bevel=0.005, uv_scale=1.0))
        # Forged-iron structural gusset plates & bolts at skid and raker-post junctions
        t.append(make_box(f"{side_tag}_gusset_low", (sx, 0.04, 0.105), (0.160, 0.23, 0.045), "forged_iron", bevel=0.002, bevel_segs=1))
        t.append(make_box(f"{side_tag}_gusset_high", (sx, -0.05, 2.46), (0.160, 0.14, 0.18), "forged_iron", bevel=0.002, bevel_segs=1))
        return t

    # --- PART 1 (395 LogPlank #1): Left lodge timber A-frame trestle ---
    p1 = make_trestle_side("tr_l", -2.06)

    # --- PART 2 (395 LogPlank #2): Right lodge timber A-frame trestle ---
    p2 = make_trestle_side("tr_r",  2.06)

    # --- PART 3 (395 LogPlank #3): Thick lower sill beam, lower speaker deck shelf & center pedestal ---
    p3 = []
    # Main thick lodge lower sill beam spanning full width (x in [-2.26, +2.26], z in [0.560, 0.704], y in [-0.11, +0.23])
    p3.append(make_box("lower_sill_beam", (0.0, 0.060, 0.632), (4.520, 0.340, 0.144), "wood_cabinet", bevel=0.010, uv_scale=0.8))
    # Lower timber speaker shelf deck spanning between left and right skids (z in [0.068, 0.132])
    p3.append(make_box("speaker_deck_plank", (0.0, 0.045, 0.100), (4.060, 0.420, 0.064), "wood_cabinet", bevel=0.006, uv_scale=0.85))
    # Center timber pedestal block supporting the long 4m shelf strictly flush at z = 0.000
    p3.append(make_box("center_pedestal", (0.0, 0.045, 0.036), (0.480, 0.440, 0.072), "wood_cabinet", bevel=0.005, uv_scale=1.0))
    p3.append(make_box("center_pedestal_shoe", (0.0, 0.045, 0.010), (0.505, 0.460, 0.020), "forged_iron", bevel=0.002, bevel_segs=1))
    # Twin intermediate vertical speaker divider posts between center amp bay and left/right speaker cabinets
    for dx in (-0.60, 0.60):
        p3.append(make_box(f"shelf_post_{round(dx*10)}", (dx, 0.050, 0.346), (0.085, 0.340, 0.436), "wood_cabinet", bevel=0.006, uv_scale=1.0))

    # --- PART 4 (395 LogPlank #4): Upper timber header, left/right main posts, rear X-bracing & corner brackets ---
    p4 = []
    # Heavy lodge top header beam (z = 3.092 .. 3.220, width 4.52m, y = -0.10 .. +0.22)
    p4.append(make_box("upper_header_beam", (0.0, 0.060, 3.156), (4.520, 0.320, 0.128), "wood_cabinet", bevel=0.010, uv_scale=0.8))
    # Left & right vertical main cinema posts (x = ±2.195, width 0.130, z = 0.695 .. 3.100)
    p4.append(make_box("main_post_left",  (-2.195, 0.055, 1.898), (0.130, 0.290, 2.406), "wood_cabinet", bevel=0.009, uv_scale=0.85))
    p4.append(make_box("main_post_right", ( 2.195, 0.055, 1.898), (0.130, 0.290, 2.406), "wood_cabinet", bevel=0.009, uv_scale=0.85))
    # Rear structural horizontal battens & diagonal timber X-braces behind screen pan (y = -0.055 .. +0.045)
    for bz in (1.30, 2.50):
        p4.append(make_box(f"rear_batten_{round(bz*10)}", (0.0, -0.010, bz), (4.26, 0.095, 0.110), "wood_cabinet", bevel=0.006, uv_scale=0.9))
    p4.append(make_beam("rear_xbrace_1", (-2.12, -0.035, 0.72), (0.0, -0.035, 3.08), 0.095, 0.075, "wood_cabinet", bevel=0.005, uv_scale=0.9))
    p4.append(make_beam("rear_xbrace_2", ( 2.12, -0.035, 0.72), (0.0, -0.035, 3.08), 0.095, 0.075, "wood_cabinet", bevel=0.005, uv_scale=0.9))
    p4.append(make_beam("rear_xbrace_3", (-2.12, -0.035, 3.08), (0.0, -0.035, 0.72), 0.095, 0.075, "wood_cabinet", bevel=0.005, uv_scale=0.9))
    p4.append(make_beam("rear_xbrace_4", ( 2.12, -0.035, 3.08), (0.0, -0.035, 0.72), 0.095, 0.075, "wood_cabinet", bevel=0.005, uv_scale=0.9))
    # Heavy forged-iron corner brackets on all 4 outer corners of the timber cinema frame
    p4.extend(make_iron_corner_bracket("c_iron_tl", (-2.262, 0.0, 3.222),  1.0, -1.0, -0.095, 0.215, arm_len=0.22, thick=0.012))
    p4.extend(make_iron_corner_bracket("c_iron_tr", ( 2.262, 0.0, 3.222), -1.0, -1.0, -0.095, 0.215, arm_len=0.22, thick=0.012))
    p4.extend(make_iron_corner_bracket("c_iron_bl", (-2.262, 0.0, 0.558),  1.0,  1.0, -0.095, 0.225, arm_len=0.22, thick=0.012))
    p4.extend(make_iron_corner_bracket("c_iron_br", ( 2.262, 0.0, 0.558), -1.0,  1.0, -0.095, 0.225, arm_len=0.22, thick=0.012))

    def make_cinema_sub_cabinet(tag: str, cx: float) -> list[bpy.types.Object]:
        """Built-in wooden bottom speaker cabinet tucked cleanly between shelf (z=0.132) and sill (z=0.560)."""
        s = []
        # Wooden speaker cabinet shell (width 1.06m, height 0.422m, y = -0.14 .. +0.23)
        s.append(make_box(f"{tag}_box", (cx, 0.045, 0.346), (1.060, 0.370, 0.422), "wood_cabinet", bevel=0.008, uv_scale=1.1))
        # Dark recessed speaker baffle & acoustic mesh
        s.append(make_box(f"{tag}_baffle_rim", (cx, 0.222, 0.346), (0.980, 0.032, 0.345), "metal_chassis", bevel=0.004, bevel_segs=1))
        s.append(make_box(f"{tag}_grille", (cx, 0.228, 0.346), (0.945, 0.022, 0.312), "speaker_grille", bevel=0.001, bevel_segs=1, uv_scale=2.8))
        # Twin sculpted woofer + mid-tweeter drivers facing +Y (16 segs for crisp silhouette & lean tri budget)
        s.extend(make_speaker_driver(f"{tag}_woof_outer", (cx - 0.235, 0.238, 0.346), outer_r=0.135, num_bolts=6, segs=16))
        s.extend(make_speaker_driver(f"{tag}_woof_inner", (cx + 0.145, 0.238, 0.346), outer_r=0.110, num_bolts=6, segs=16))
        # Flared bass reflex port on right side of cabinet front
        s.append(make_lathe_y(
            f"{tag}_port",
            [(0.036, -0.012), (0.048, -0.002), (0.052, 0.006), (0.040, 0.006), (0.034, -0.012)],
            (cx + 0.370, 0.238, 0.346), "metal_chassis", segs=16, smooth=True,
        ))
        s.append(make_cylinder(f"{tag}_port_hole", (cx + 0.370, 0.220, 0.346), (cx + 0.370, 0.234, 0.346),
                               0.034, 0.034, "screen_dark", segs=16))
        return s

    # --- PART 5 (395 LogPlank #5): Left built-in wooden bottom speaker cabinet ---
    p5 = make_cinema_sub_cabinet("cin_spk_l", -1.24)

    # --- PART 6 (395 LogPlank #6): Right built-in wooden bottom speaker cabinet + center amp console ---
    p6 = make_cinema_sub_cabinet("cin_spk_r",  1.24)
    # Center wooden & gunmetal amplifier console (x in [-0.54, +0.54], z in [0.132, 0.560])
    p6.append(make_box("amp_box", (0.0, 0.050, 0.346), (1.080, 0.320, 0.422), "wood_cabinet", bevel=0.007, uv_scale=1.1))
    p6.append(make_box("amp_face", (0.0, 0.205, 0.346), (0.960, 0.026, 0.330), "metal_chassis", bevel=0.004, bevel_segs=1))
    p6.append(make_box("amp_vent", (0.0, 0.214, 0.420), (0.860, 0.014, 0.115), "speaker_grille", bevel=0.001, bevel_segs=1, uv_scale=3.0))
    # 3 large brass rotary dials (Master Volume, Bass, Treble) on lower console faceplate
    for k, kx in enumerate((-0.26, 0.0, 0.26)):
        p6.extend(make_rotary_knob(f"amp_dial_{k}", (kx, 0.218, 0.265), radius=0.036, depth=0.032, facing_sign=1.0))

    # --- PART 7 (418 Wire #1): Sleek matte cinema surround bezel + upper-rear copper signal bus ---
    p7 = []
    # Matte dark gunmetal cinema bezel framing aperture [-2.103, +2.103] x [0.716, 3.084], front at y=+0.195
    p7.append(make_box("c_bez_l", (-2.126, 0.148, 1.900), (0.046, 0.094, 2.416), "metal_chassis", bevel=0.004, bevel_segs=1))
    p7.append(make_box("c_bez_r", ( 2.126, 0.148, 1.900), (0.046, 0.094, 2.416), "metal_chassis", bevel=0.004, bevel_segs=1))
    p7.append(make_box("c_bez_t", ( 0.000, 0.148, 3.106), (4.298, 0.094, 0.044), "metal_chassis", bevel=0.004, bevel_segs=1))
    p7.append(make_box("c_bez_b", ( 0.000, 0.148, 0.694), (4.298, 0.094, 0.044), "metal_chassis", bevel=0.004, bevel_segs=1))
    # Upper-rear braided copper signal bus trunking
    p7.append(make_tube_path(
        "cin_upper_bus_a",
        [(-1.05, -0.055, 1.90), (-1.05, -0.068, 2.66), (1.05, -0.068, 2.66), (1.05, -0.055, 1.90)],
        0.011, "copper_wire", segs=8,
    ))
    p7.append(make_tube_path(
        "cin_upper_bus_b",
        [(-0.98, -0.055, 1.90), (-0.98, -0.072, 2.60), (0.98, -0.072, 2.60), (0.98, -0.055, 1.90)],
        0.009, "copper_wire", segs=8,
    ))

    # --- PART 8 (418 Wire #2): Braided copper speaker cable run into left speaker cabinet ---
    p8 = []
    p8.append(make_tube_path(
        "cin_cable_l1",
        [(-1.02, -0.065, 1.48), (-1.45, -0.080, 1.28), (-1.65, -0.095, 0.65), (-1.42, -0.145, 0.36), (-1.42, -0.120, 0.36)],
        0.012, "copper_wire", segs=6,
    ))
    p8.append(make_coiled_wire(
        "cin_cable_l2",
        (-1.02, -0.068, 1.38), (-1.24, -0.125, 0.38),
        coil_radius=0.020, wire_radius=0.007, turns=10.0, sag=0.035,
    ))
    p8.append(make_cylinder("cin_gland_l1", (-1.42, -0.152, 0.36), (-1.42, -0.134, 0.36), 0.022, 0.018, "brass_dial", segs=8))
    p8.append(make_cylinder("cin_gland_l2", (-1.24, -0.152, 0.38), (-1.24, -0.134, 0.38), 0.022, 0.018, "brass_dial", segs=8))

    # --- PART 9 (418 Wire #3): Braided copper speaker cable run into right speaker cabinet ---
    p9 = []
    p9.append(make_tube_path(
        "cin_cable_r1",
        [(1.02, -0.065, 1.48), (1.45, -0.080, 1.28), (1.65, -0.095, 0.65), (1.42, -0.145, 0.36), (1.42, -0.120, 0.36)],
        0.012, "copper_wire", segs=6,
    ))
    p9.append(make_coiled_wire(
        "cin_cable_r2",
        (1.02, -0.068, 1.38), (1.24, -0.125, 0.38),
        coil_radius=0.020, wire_radius=0.007, turns=10.0, sag=0.035,
    ))
    p9.append(make_cylinder("cin_gland_r1", (1.42, -0.152, 0.36), (1.42, -0.134, 0.36), 0.022, 0.018, "brass_dial", segs=8))
    p9.append(make_cylinder("cin_gland_r2", (1.24, -0.152, 0.38), (1.24, -0.134, 0.38), 0.022, 0.018, "brass_dial", segs=8))

    # --- PART 10 (418 Wire #4): Horizontal copper cross-link between rear PCB boxes & center amp ---
    p10 = []
    p10.append(make_coiled_wire(
        "cin_cross_link_1",
        (-0.74, -0.072, 1.64), (0.74, -0.072, 1.64),
        coil_radius=0.022, wire_radius=0.008, turns=14.0, sag=0.055,
    ))
    p10.append(make_tube_path(
        "cin_amp_feed_l",
        [(-0.74, -0.065, 1.46), (-0.34, -0.080, 0.96), (-0.28, -0.118, 0.36), (-0.28, -0.095, 0.36)],
        0.011, "copper_wire", segs=6,
    ))
    p10.append(make_tube_path(
        "cin_amp_feed_r",
        [(0.74, -0.065, 1.46), (0.34, -0.080, 0.96), (0.28, -0.118, 0.36), (0.28, -0.095, 0.36)],
        0.011, "copper_wire", segs=6,
    ))
    p10.append(make_cylinder("cin_amp_gland_l", (-0.28, -0.122, 0.36), (-0.28, -0.104, 0.36), 0.020, 0.016, "brass_dial", segs=8))
    p10.append(make_cylinder("cin_amp_gland_r", ( 0.28, -0.122, 0.36), ( 0.28, -0.104, 0.36), 0.020, 0.016, "brass_dial", segs=8))

    # --- PART 11 (416 CircuitBoard #1): Recessed 16:9 dark cinema screen + rear backing pan + left PCB junction box ---
    p11 = []
    p11.append(make_screen_panel("tv_cinema_screen", scr_cx, scr_cy, scr_cz, scr_w, scr_h, thickness=0.020))
    # Rear dark metal backing pan behind screen (y = 0.045 .. 0.125)
    p11.append(make_box("cin_rear_pan", (0.0, 0.085, 1.900), (4.24, 0.080, 2.39), "metal_chassis", bevel=0.005, bevel_segs=1))
    # Left rear junction box & exposed green PCB (centered at x = -1.02, z = 1.64)
    p11.append(make_box("jbox_l_shell", (-1.02, -0.032, 1.64), (0.62, 0.085, 0.54), "metal_chassis", bevel=0.005, bevel_segs=1))
    p11.extend(make_pcb_module("cin_pcb_l", (-1.02, -0.080, 1.64), width=0.52, height=0.44, facing_sign=-1.0, add_cage=True))

    # --- PART 12 (416 CircuitBoard #2): Right rear PCB amplifier/driver junction box ---
    p12 = []
    p12.append(make_box("jbox_r_shell", (1.02, -0.032, 1.64), (0.62, 0.085, 0.54), "metal_chassis", bevel=0.005, bevel_segs=1))
    p12.extend(make_pcb_module("cin_pcb_r", (1.02, -0.080, 1.64), width=0.52, height=0.44, facing_sign=-1.0, add_cage=True))

    parts = [
        ("trestle_left",                   ITEM_LOG_PLANK,     True, p1),
        ("trestle_right",                  ITEM_LOG_PLANK,     True, p2),
        ("lower_sill_and_shelf",           ITEM_LOG_PLANK,     True, p3),
        ("upper_header_posts_and_bracing", ITEM_LOG_PLANK,     True, p4),
        ("speaker_cabinet_left",           ITEM_LOG_PLANK,     True, p5),
        ("speaker_cabinet_right_and_amp",  ITEM_LOG_PLANK,     True, p6),
        ("cinema_bezel_and_upper_bus",     ITEM_WIRE,          True, p7),
        ("cable_run_left_speaker",         ITEM_WIRE,          True, p8),
        ("cable_run_right_speaker",        ITEM_WIRE,          True, p9),
        ("cable_run_cross_link",           ITEM_WIRE,          True, p10),
        ("screen_panel_and_pcb_left",      ITEM_CIRCUIT_BOARD, True, p11),
        ("rear_pcb_junction_right",        ITEM_CIRCUIT_BOARD, True, p12),
    ]
    stats = export_sotfmesh(
        "tv_cinema", parts,
        check_ingredients={ITEM_LOG_PLANK: 6, ITEM_WIRE: 4, ITEM_CIRCUIT_BOARD: 2},
        screen_spec=(scr_cx, scr_cy, scr_cz, scr_w, scr_h),
    )
    assert abs(stats["blender_bounds_min"][2] - 0.0) < 0.002, f"tv_cinema not flush at z=0: {stats['blender_bounds_min']}"

    render_studio_preview("tv_cinema", suffix="", is_wall=False, azimuth_deg=26.0, elev_deg=14.0, dist_mult=2.55, lens=44.0)
    render_studio_preview("tv_cinema", suffix="_back", is_wall=False, azimuth_deg=150.0, elev_deg=15.0, res=512, dist_mult=2.55, lens=44.0)

    rect = {
        "cx": round(scr_cx, 4),
        "cy": round(scr_cz, 4),
        "cz": round(scr_cy + 0.006, 4),
        "width": scr_w,
        "height": scr_h,
    }
    return stats, rect


# ===========================================================================
# MODEL 4: tv_speaker (External Hi-Fi Wooden Speaker)
#   Flush at z=0.0, front +Y, width ~0.42m, height ~0.78m, depth ~0.34m
#   Exact 5 parts: 2 Stick (392), 2 Wire (418), 1 CircuitBoard (416)
# ===========================================================================
def build_tv_speaker() -> dict:
    reset_scene()

    # Overall envelope: x in [-0.210, +0.210] (0.42m), y in [-0.170, +0.170] (0.34m), z in [0.000, 0.780] (0.78m)

    # --- PART 1 (392 Stick #1): Warm timber hi-fi cabinet body + 4 forged-iron isolation feet ---
    p1 = []
    # 4 tapered forged-iron feet resting strictly flush at z = 0.000 .. 0.048
    for ix in (-1, 1):
        for iy in (-1, 1):
            fx, fy = ix * 0.158, iy * 0.118
            # Flat iron foot pad at z = 0.000 .. 0.012
            p1.append(make_cylinder(f"spk_foot_pad_{ix}_{iy}", (fx, fy, 0.000), (fx, fy, 0.012),
                                    0.028, 0.025, "forged_iron", segs=12))
            # Tapered iron isolation cone post
            p1.append(make_cylinder(f"spk_foot_post_{ix}_{iy}", (fx, fy, 0.010), (fx, fy, 0.044),
                                    0.018, 0.024, "forged_iron", segs=12))
            # Thin brass isolation collar meeting cabinet bottom
            p1.append(make_cylinder(f"spk_foot_brass_{ix}_{iy}", (fx, fy, 0.041), (fx, fy, 0.050),
                                    0.026, 0.026, "brass_dial", segs=12))
    # Main warm cedar/walnut hi-fi cabinet shell (z = 0.048 .. 0.780, y = -0.155 .. +0.145)
    p1.append(make_box("spk_main_body", (0.0, -0.005, 0.414), (0.420, 0.300, 0.732),
                       "wood_cabinet", bevel=0.008, uv_scale=1.6))
    # Forged-iron protective corner plates on the 4 bottom corners & 4 top corners
    for ix in (-1, 1):
        p1.extend(make_iron_corner_bracket(f"s_iron_b_{ix}", (ix * 0.211, 0.0, 0.047), -ix * 1.0,  1.0, -0.150, 0.145, arm_len=0.062, thick=0.005))
        p1.extend(make_iron_corner_bracket(f"s_iron_t_{ix}", (ix * 0.211, 0.0, 0.781), -ix * 1.0, -1.0, -0.150, 0.145, arm_len=0.062, thick=0.005))

    # --- PART 2 (392 Stick #2): Chamfered timber front bezel, recessed woven acoustic grille & bass reflex port ---
    p2 = []
    # Front chamfered timber surround bezel rails projecting from y = +0.135 to +0.170
    p2.append(make_box("spk_bez_l", (-0.195, 0.152, 0.414), (0.030, 0.036, 0.730), "wood_cabinet", bevel=0.005, uv_scale=1.6))
    p2.append(make_box("spk_bez_r", ( 0.195, 0.152, 0.414), (0.030, 0.036, 0.730), "wood_cabinet", bevel=0.005, uv_scale=1.6))
    p2.append(make_box("spk_bez_t", ( 0.000, 0.152, 0.765), (0.420, 0.036, 0.030), "wood_cabinet", bevel=0.005, uv_scale=1.6))
    p2.append(make_box("spk_bez_b", ( 0.000, 0.152, 0.068), (0.420, 0.036, 0.042), "wood_cabinet", bevel=0.005, uv_scale=1.6))
    # Dark woven acoustic grille recessed cleanly inside bezel (y = +0.136 .. +0.150)
    p2.append(make_box("spk_front_grille", (0.0, 0.143, 0.418), (0.364, 0.016, 0.666),
                       "speaker_grille", bevel=0.002, bevel_segs=1, uv_scale=3.4))
    # Thin brushed gunmetal inner trim pinstripe around the grille recess
    p2.append(make_box("spk_trim_l", (-0.178, 0.152, 0.418), (0.008, 0.016, 0.664), "metal_chassis", bevel=0.001, bevel_segs=1))
    p2.append(make_box("spk_trim_r", ( 0.178, 0.152, 0.418), (0.008, 0.016, 0.664), "metal_chassis", bevel=0.001, bevel_segs=1))
    p2.append(make_box("spk_trim_t", ( 0.000, 0.152, 0.748), (0.364, 0.016, 0.008), "metal_chassis", bevel=0.001, bevel_segs=1))
    p2.append(make_box("spk_trim_b", ( 0.000, 0.152, 0.088), (0.364, 0.016, 0.008), "metal_chassis", bevel=0.001, bevel_segs=1))
    # Lower flared bass reflex port (z = 0.168)
    p2.append(make_lathe_y(
        "spk_bass_port",
        [(0.034, -0.018), (0.045, -0.002), (0.050, 0.007), (0.038, 0.007), (0.032, -0.018)],
        (0.0, 0.150, 0.168), "metal_chassis", segs=20, smooth=True,
    ))
    p2.append(make_cylinder("spk_port_throat", (0.0, 0.125, 0.168), (0.0, 0.146, 0.168), 0.032, 0.032, "screen_dark", segs=18))
    # Small vintage brass nameplate badge on bottom timber bezel chin
    p2.append(make_box("spk_brass_badge", (0.0, 0.170, 0.068), (0.082, 0.005, 0.018), "brass_dial", bevel=0.001, bevel_segs=1))

    # --- PART 3 (418 Wire #1): Sculpted upper tweeter + main woofer cone rings & brass phase plugs ---
    p3 = []
    # Upper Tweeter (z = 0.635, outer_r = 0.072)
    p3.extend(make_speaker_driver("spk_tweeter", (0.0, 0.150, 0.635), outer_r=0.072, num_bolts=4))
    # Main Woofer (z = 0.395, outer_r = 0.140)
    p3.extend(make_speaker_driver("spk_woofer",  (0.0, 0.150, 0.395), outer_r=0.140, num_bolts=6))

    # --- PART 4 (418 Wire #2): Rear brass binding posts & twin coiled copper speaker cables ---
    p4 = []
    # Dual brass binding posts at lower rear terminal plate (z = 0.215, x = ±0.048)
    for sx_s, bx in ((-1, -0.048), (1, 0.048)):
        p4.append(make_cylinder(f"bind_post_{sx_s}", (bx, -0.154, 0.215), (bx, -0.174, 0.215), 0.011, 0.009, "brass_dial", segs=10))
        p4.append(make_cylinder(f"bind_nut_{sx_s}",  (bx, -0.169, 0.215), (bx, -0.180, 0.215), 0.014, 0.014, "brass_dial", segs=6, smooth=False))
    # Twin copper speaker cables curving cleanly from binding posts down to rear strain relief clamp
    p4.append(make_coiled_wire(
        "spk_rear_wire_l",
        (-0.048, -0.172, 0.215), (-0.115, -0.163, 0.095),
        coil_radius=0.010, wire_radius=0.0042, turns=5.0, sag=0.010,
    ))
    p4.append(make_coiled_wire(
        "spk_rear_wire_r",
        (0.048, -0.172, 0.215), (0.115, -0.163, 0.095),
        coil_radius=0.010, wire_radius=0.0042, turns=5.0, sag=0.010,
    ))
    # Horizontal jumper cable loop neatly clamped across lower back
    p4.append(make_tube_path(
        "spk_rear_loop",
        [(-0.115, -0.163, 0.095), (-0.06, -0.163, 0.072), (0.06, -0.163, 0.072), (0.115, -0.163, 0.095)],
        0.0045, "copper_wire", segs=6,
    ))
    p4.append(make_box("spk_cable_clamp", (0.0, -0.159, 0.074), (0.056, 0.016, 0.020), "forged_iron", bevel=0.001, bevel_segs=1))

    # --- PART 5 (416 CircuitBoard #1): Rear recessed terminal plate & exposed green crossover circuit board ---
    p5 = []
    # Brushed gunmetal rear crossover mounting plate
    p5.append(make_box("spk_rear_plate", (0.0, -0.156, 0.365), (0.270, 0.014, 0.375), "metal_chassis", bevel=0.002, bevel_segs=1))
    # Exposed green crossover PCB mounted on upper half of rear plate (facing -Y)
    p5.extend(make_pcb_module("spk_xover_pcb", (0.0, -0.166, 0.405), width=0.215, height=0.225, facing_sign=-1.0, add_cage=True))

    parts = [
        ("cabinet_body_and_iron_feet",   ITEM_STICK,         True, p1),
        ("front_bezel_grille_and_port",  ITEM_STICK,         True, p2),
        ("woofer_and_tweeter_drivers",   ITEM_WIRE,          True, p3),
        ("rear_binding_posts_and_cable", ITEM_WIRE,          True, p4),
        ("rear_crossover_pcb",           ITEM_CIRCUIT_BOARD, True, p5),
    ]
    stats = export_sotfmesh("tv_speaker", parts, check_ingredients={ITEM_STICK: 2, ITEM_WIRE: 2, ITEM_CIRCUIT_BOARD: 1})
    assert abs(stats["blender_bounds_min"][2] - 0.0) < 0.002, f"tv_speaker not flush at z=0: {stats['blender_bounds_min']}"

    render_studio_preview("tv_speaker", suffix="", is_wall=False, azimuth_deg=30.0, elev_deg=15.0, dist_mult=2.45)
    render_studio_preview("tv_speaker", suffix="_back", is_wall=False, azimuth_deg=150.0, elev_deg=16.0, res=512, dist_mult=2.45)
    return stats


def main():
    all_stats = {}
    screen_rects = {}

    s_small, r_small = build_tv_small()
    all_stats["tv_small"] = s_small
    screen_rects["tv_small"] = r_small

    s_wall, r_wall = build_tv_wall()
    all_stats["tv_wall"] = s_wall
    screen_rects["tv_wall"] = r_wall

    s_cinema, r_cinema = build_tv_cinema()
    all_stats["tv_cinema"] = s_cinema
    screen_rects["tv_cinema"] = r_cinema

    s_speaker = build_tv_speaker()
    all_stats["tv_speaker"] = s_speaker

    with open(SCREEN_RECTS_PATH, "w", encoding="utf-8") as f:
        json.dump(screen_rects, f, indent=2)
    print(f"WROTE {SCREEN_RECTS_PATH}")
    print("SUMMARY:", json.dumps(all_stats, indent=2))


if __name__ == "__main__":
    main()
