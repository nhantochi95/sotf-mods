r"""
Build, export (.sotfmesh.gz), and render studio hero previews for SotfDecor v0.2.0 Batch A:
  1. small_tree    (771010) - 6 Stick (392) + 10 Leaf (484)      = 16 parts
  2. large_tree    (771030) - 14 Stick (392) + 25 Leaf (484)     = 39 parts
  3. string_lights (771040) - 2 Wire (418) + 1 LightBulb (635)   =  3 parts
  4. wreath        (771050) - 2 Stick (392) + 8 Leaf (484)       = 10 parts (wall)
  5. stocking      (771060) - 2 Cloth (415)                      =  2 parts (wall)

Usage:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python build_batch_a.py
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python build_batch_a.py -- small_tree wreath
"""
import json
import math
import os
import random
import sys

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import common_export as ce

ITEM_STICK = 392
ITEM_LEAF = 484
ITEM_CLOTH = 415
ITEM_WIRE = 418
ITEM_LIGHTBULB = 635

BULB_MATS = ["glow_red", "glow_gold", "glow_green", "glow_blue"]


# ---------------------------------------------------------------------------
# Specialized sculptural helpers
# ---------------------------------------------------------------------------

def make_bauble(name: str, hang_pt, radius: float, mat_name: str, cap_mat: str = "gold_metal",
                u_segs: int = 8, v_segs: int = 4) -> list[bpy.types.Object]:
    """Glossy Christmas bauble hanging directly beneath hang_pt with brass cap and wire loop."""
    hp = Vector(hang_pt)
    cap_h = radius * 0.34
    cap_r = radius * 0.32
    center = hp - Vector((0.0, 0.0, cap_h * 0.75 + radius * 0.92))
    objs = [
        ce.make_sphere(f"{name}_ball", center, radius, mat_name, u_segs=u_segs, v_segs=v_segs, smooth=True, uv_scale=2.4),
        ce.make_cylinder(
            f"{name}_cap",
            center + Vector((0.0, 0.0, radius * 0.78)),
            hp + Vector((0.0, 0.0, radius * 0.10)),
            cap_r, cap_r * 0.78, cap_mat, segs=6, cap=True, smooth=True, uv_scale=3.0,
        ),
    ]
    return objs


def make_fairy_bulb(name: str, pos, radius: float, mat_name: str) -> bpy.types.Object:
    """Luminous compact fairy light bulb."""
    return ce.make_sphere(name, pos, radius, mat_name, u_segs=6, v_segs=3, smooth=True, uv_scale=3.0)


def make_teardrop_bulb_with_socket(name: str, anchor_pt, down_dir, length: float, bulb_mat: str) -> list[bpy.types.Object]:
    """Miniature forged-iron screw socket + sculpted glowing teardrop Christmas bulb."""
    ap = Vector(anchor_pt)
    d = Vector(down_dir).normalized()
    # Build upright along -Z then rotate to d
    quat = Vector((0.0, 0.0, -1.0)).rotation_difference(d)
    rot_e = quat.to_euler("XYZ")

    sock_r = length * 0.22
    sock_h = length * 0.36
    # Socket goes from z=0 down to z=-sock_h in local coords
    sock_prof = [
        (sock_r * 0.70, 0.0),
        (sock_r * 1.00, -sock_h * 0.20),
        (sock_r * 0.95, -sock_h * 0.85),
        (sock_r * 1.08, -sock_h),
    ]
    bulb_r = length * 0.32
    bulb_prof = [
        (sock_r * 0.78, -sock_h * 0.92),
        (bulb_r * 0.88, -sock_h - length * 0.16),
        (bulb_r * 1.00, -sock_h - length * 0.38),
        (bulb_r * 0.72, -sock_h - length * 0.62),
        (bulb_r * 0.22, -sock_h - length * 0.78),
        (0.0005, -sock_h - length * 0.84),
    ]
    sock = ce.make_lathe(f"{name}_sock", sock_prof, "iron_forged", segs=8, offset=ap, rot_euler=rot_e, cap_bottom=False, cap_top=True, smooth=True)
    bulb = ce.make_lathe(f"{name}_bulb", bulb_prof, bulb_mat, segs=8, offset=ap, rot_euler=rot_e, cap_bottom=True, cap_top=False, smooth=True)
    return [sock, bulb]


def make_spruce_spray(name: str, origin, direction, length: float, width: float, mat_name: str,
                      snow_mat: str | None = None, steps: int = 3, droop_factor: float = 0.14,
                      seed: int = 0) -> list[bpy.types.Object]:
    """Configurable multi-frond drooping spruce bough with realistic feathery needle width & soft drifted snow."""
    objs = []
    d = Vector(direction).normalized()
    up = Vector((0.0, 0.0, 1.0))
    side = d.cross(up)
    if side.length < 1e-4:
        side = Vector((1.0, 0.0, 0.0))
    else:
        side.normalize()
    local_up = side.cross(d).normalized()
    orig = Vector(origin)

    bm_needles = bmesh.new()
    bm_snow = bmesh.new() if snow_mat else None

    sub_angles = [0.0, -0.34, 0.34]
    sub_scales = [1.0, 0.76, 0.76]
    for si, (ang, sc) in enumerate(zip(sub_angles, sub_scales)):
        sub_dir = (d * math.cos(ang) + side * math.sin(ang)).normalized()
        sub_side = sub_dir.cross(local_up).normalized()
        sub_len = length * sc
        sub_w = width * (0.95 if si == 0 else 0.74)
        for k in range(steps):
            t0 = k / steps
            t1 = (k + 1) / steps
            droop0 = -droop_factor * sub_len * (t0 * t0)
            droop1 = -droop_factor * sub_len * (t1 * t1)
            p0 = orig + sub_dir * (sub_len * t0) + Vector((0.0, 0.0, droop0))
            p1 = orig + sub_dir * (sub_len * t1) + Vector((0.0, 0.0, droop1))
            w_here = sub_w * (0.48 + 0.52 * math.sin(math.pi * min(0.95, t0 + 0.22))) * (1.0 - 0.52 * t1)
            thick = w_here * 0.38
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
            # Soft, compact snow dusting resting atop the mid-outer tuft (never sharp oversized spearheads)
            if bm_snow is not None and k == steps - 1 and si == 0:
                lift = Vector((0.0, 0.0, thick * 0.60 + 0.004))
                sw = min(w_here * 0.42, 0.036)
                sp0 = p0.lerp(p1, 0.25) + lift
                sp1 = p0.lerp(p1, 0.76) + lift * 0.72
                sm = sp0.lerp(sp1, 0.50)
                s0 = bm_snow.verts.new(sp0)
                s1 = bm_snow.verts.new(sp1)
                sl = bm_snow.verts.new(sm - sub_side * sw)
                sr = bm_snow.verts.new(sm + sub_side * sw)
                st = bm_snow.verts.new(sm + Vector((0.0, 0.0, min(thick * 0.48, 0.022))))
                for f in ((s0, st, sr), (s0, sl, st), (s1, sr, st), (s1, st, sl), (s0, sr, s1), (s0, s1, sl)):
                    bm_snow.faces.new(f)

    objs.append(ce.make_mesh_obj(name, bm_needles, mat_name, smooth=False, uv_scale=3.0))
    if bm_snow is not None and len(bm_snow.verts) > 0:
        objs.append(ce.make_mesh_obj(name + "_snow", bm_snow, snow_mat, smooth=True, uv_scale=3.0))
    return objs


def make_chamfer_beam(name: str, center, size, mat_name: str, rot_euler=(0, 0, 0), bevel: float = 0.006) -> bpy.types.Object:
    """Rugged hand-hewn 1-segment chamfered timber beam (clean silhouette at ~1/6th the tris of a 2-seg bevel)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.30), segments=1, affect="EDGES", clamp_overlap=True)
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return ce.make_mesh_obj(name, bm, mat_name, smooth=False, uv_scale=1.6)


def eval_bough_point(origin, direction, length: float, t: float, droop_factor: float = 0.14) -> Vector:
    """Exact point along a spruce bough centerline at fraction t in [0, 1], so ornaments attach with zero floating."""
    d = Vector(direction).normalized()
    return Vector(origin) + d * (length * t) + Vector((0.0, 0.0, -droop_factor * length * (t * t)))


def make_dark_skirt_cone(name: str, z_base: float, z_top: float, r_outer: float, r_inner: float,
                         spokes: int = 8, twist: float = 0.0, mat_name: str = "pine_dark") -> bpy.types.Object:
    """Lightweight jagged dark inner foliage core to give trees rich deep evergreen volume with zero hollow gaps."""
    bm = bmesh.new()
    top_v = bm.verts.new((0.0, 0.0, z_top))
    bot_v = bm.verts.new((0.0, 0.0, z_base + (z_top - z_base) * 0.22))
    ring = []
    n = spokes * 2
    for i in range(n):
        a = twist + 2.0 * math.pi * i / n
        r = r_outer if (i % 2 == 0) else r_inner
        z = z_base if (i % 2 == 0) else z_base + (z_top - z_base) * 0.16
        ring.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((top_v, ring[i], ring[ni]))
        bm.faces.new((bot_v, ring[ni], ring[i]))
    return ce.make_mesh_obj(name, bm, mat_name, smooth=False, uv_scale=3.0)


def make_rope_coil(name: str, center, radius: float, height: float, turns: int, cord_r: float,
                   mat_name: str = "rope_hemp", axis: str = "Z", min_z: float = 0.002,
                   pts_per_turn: int = 8, segs: int = 5) -> bpy.types.Object:
    """Helical hemp rope lashing around a trunk, beam, or post (clamped >= min_z so floor props stay flat at z=0)."""
    c = Vector(center)
    pts = []
    steps = max(turns * pts_per_turn, 12)
    for i in range(steps + 1):
        t = i / steps
        ang = 2.0 * math.pi * turns * t
        h = (t - 0.5) * height
        if axis == "Z":
            p = c + Vector((math.cos(ang) * radius, math.sin(ang) * radius, h))
        elif axis == "X":
            p = c + Vector((h, math.cos(ang) * radius, math.sin(ang) * radius))
        else:
            p = c + Vector((math.cos(ang) * radius, h, math.sin(ang) * radius))
        if p.z < min_z + cord_r:
            p.z = min_z + cord_r
        pts.append(p)
    return ce.make_tube_path(name, pts, cord_r, mat_name, segs=segs, closed=False, cap_ends=True, smooth=True, uv_scale=4.0)


def make_garland_ring(name: str, z_hi: float, sag: float, r_hi: float, swags: int,
                      twist: float, cord_r: float, mat_name: str = "gold_metal",
                      pts_per_swag: int = 6) -> bpy.types.Object:
    """Smooth draped catenary garland hugging the spruce boughs (no angular kinks or floating arcs)."""
    pts = []
    total = swags * pts_per_swag
    for i in range(total):
        u = i / total
        a = twist + 2.0 * math.pi * u
        local_t = (i % pts_per_swag) / pts_per_swag
        # Smooth sinusoidal catenary droop hugging the bough circumference
        droop = math.sin(math.pi * local_t) ** 1.25
        r = r_hi * (1.0 - 0.04 * droop)
        z = z_hi - sag * droop
        pts.append((math.cos(a) * r, math.sin(a) * r, z))
    return ce.make_tube_path(name, pts, cord_r, mat_name, segs=4, closed=True, cap_ends=False, smooth=True, uv_scale=3.0)


def make_v_ribbon_tail(name: str, spine_pts: list[tuple[float, float, float]], width0: float, width1: float,
                       thickness: float, mat_name: str, normal_hint=(0.0, 1.0, 0.0)) -> bpy.types.Object:
    """Sculpted curved fabric ribbon tail with realistic thickness and crisp V-notched swallowtail end."""
    pts = [Vector(p) for p in spine_pts]
    n_hint = Vector(normal_hint).normalized()
    bm = bmesh.new()
    n = len(pts)
    top_l, top_c, top_r = [], [], []
    bot_l, bot_c, bot_r = [], [], []

    for i, p in enumerate(pts):
        t_frac = i / max(n - 1, 1)
        if i == 0:
            tang = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            tang = (pts[-1] - pts[-2]).normalized()
        else:
            tang = (pts[i + 1] - pts[i - 1]).normalized()
        side = tang.cross(n_hint)
        if side.length < 1e-4:
            side = Vector((1.0, 0.0, 0.0))
        else:
            side.normalize()
        norm = side.cross(tang).normalized()
        if norm.dot(n_hint) < 0:
            norm = -norm
        w = (width0 * (1.0 - t_frac) + width1 * t_frac) * 0.5
        ht = thickness * 0.5
        # Last point gets V-notch recessed center!
        c_pos = p - tang * (width1 * 0.55) if i == n - 1 else p
        top_l.append(bm.verts.new(p - side * w + norm * ht))
        top_c.append(bm.verts.new(c_pos + norm * ht))
        top_r.append(bm.verts.new(p + side * w + norm * ht))
        bot_l.append(bm.verts.new(p - side * w - norm * ht))
        bot_c.append(bm.verts.new(c_pos - norm * ht))
        bot_r.append(bm.verts.new(p + side * w - norm * ht))

    for i in range(n - 1):
        # Front face (two strips for V-notch)
        bm.faces.new((top_l[i], top_l[i + 1], top_c[i + 1], top_c[i]))
        bm.faces.new((top_c[i], top_c[i + 1], top_r[i + 1], top_r[i]))
        # Back face
        bm.faces.new((bot_l[i], bot_c[i], bot_c[i + 1], bot_l[i + 1]))
        bm.faces.new((bot_c[i], bot_r[i], bot_r[i + 1], bot_c[i + 1]))
        # Left & right edges
        bm.faces.new((top_l[i], bot_l[i], bot_l[i + 1], top_l[i + 1]))
        bm.faces.new((top_r[i], top_r[i + 1], bot_r[i + 1], bot_r[i]))
    # Cap start and V-notch end
    bm.faces.new((top_l[0], top_c[0], bot_c[0], bot_l[0]))
    bm.faces.new((top_c[0], top_r[0], bot_r[0], bot_c[0]))
    bm.faces.new((top_l[-1], bot_l[-1], bot_c[-1], top_c[-1]))
    bm.faces.new((top_c[-1], bot_c[-1], bot_r[-1], top_r[-1]))

    return ce.make_mesh_obj(name, bm, mat_name, smooth=True, uv_scale=2.5)


def make_velvet_bow(name: str, center, scale: float = 1.0, mat_name: str = "red_velvet",
                    four_loops: bool = True, with_tails: bool = True, tail_len: float = 0.18) -> list[bpy.types.Object]:
    """Plump sculpted Christmas velvet bow facing +Y (wall/hook front), with optional 4 loops and V-notched tails."""
    c = Vector(center)
    objs = []
    # Plump central gathered knot
    objs.append(ce.make_sphere(
        f"{name}_knot", c + Vector((0.0, 0.012 * scale, 0.0)), 0.026 * scale, mat_name,
        u_segs=10, v_segs=6, scale_xyz=(1.15, 0.85, 1.0), smooth=True,
    ))

    # Loop generator in XZ plane puffing gently into +Y
    loop_configs = [
        (-1.0,  0.22, 1.00, 0.024),   # upper-right (screen right = -X)
        ( 1.0,  0.22, 1.00, 0.024),   # upper-left
    ]
    if four_loops:
        loop_configs += [
            (-1.0, -0.30, 0.86, 0.020),
            ( 1.0, -0.30, 0.86, 0.020),
        ]

    for li, (sx, z_tilt, lscale, r_w) in enumerate(loop_configs):
        pts = []
        radii = []
        steps = 12
        loop_len = 0.115 * scale * lscale
        loop_h = 0.052 * scale * lscale
        for i in range(steps + 1):
            th = 2.0 * math.pi * i / steps
            # Teardrop loop starting and returning to knot
            u = 0.5 * (1.0 - math.cos(th))  # 0 at knot, 1 at outer tip
            lx = sx * (u * loop_len)
            lz = (math.sin(th) * loop_h * (0.45 + 0.55 * u)) + z_tilt * u * loop_len
            ly = 0.010 * scale + 0.024 * scale * math.sin(math.pi * u) + (0.008 * scale if li < 2 else -0.004 * scale)
            pts.append(c + Vector((lx, ly, lz)))
            w_rib = r_w * scale * (0.50 + 0.68 * u)
            t_rib = r_w * scale * 0.34
            radii.append((t_rib, w_rib))
        objs.append(ce.make_tube_path(f"{name}_loop_{li}", pts, radii, mat_name, segs=8, closed=False, cap_ends=True, smooth=True))

    if with_tails:
        for ti, sx in enumerate((-1.0, 1.0)):
            tail_pts = []
            for k in range(7):
                t = k / 6.0
                tx = c.x + sx * (0.016 * scale + t * 0.068 * scale + 0.014 * scale * math.sin(t * math.pi))
                ty = c.y + 0.006 * scale + 0.018 * scale * math.sin(t * math.pi * 1.15) - 0.008 * scale * t
                tz = c.z - 0.010 * scale - t * tail_len * scale
                tail_pts.append((tx, ty, tz))
            objs.append(make_v_ribbon_tail(
                f"{name}_tail_{ti}", tail_pts,
                width0=0.028 * scale, width1=0.044 * scale, thickness=0.006 * scale,
                mat_name=mat_name, normal_hint=(0.0, 1.0, 0.0),
            ))
    return objs


def make_pinecone(name: str, pos, rot_euler, scale: float = 1.0, mat_name: str = "wood_dark") -> bpy.types.Object:
    """Sculpted layered scale pinecone via ridged lathe profile."""
    h = 0.058 * scale
    r = 0.020 * scale
    prof = [
        (0.002 * scale, 0.0),
        (r * 0.78, h * 0.12),
        (r * 0.62, h * 0.18),
        (r * 1.00, h * 0.32),
        (r * 0.74, h * 0.40),
        (r * 0.96, h * 0.56),
        (r * 0.66, h * 0.64),
        (r * 0.76, h * 0.78),
        (r * 0.46, h * 0.86),
        (r * 0.36, h * 0.94),
        (0.001 * scale, h),
    ]
    return ce.make_lathe(name, prof, mat_name, segs=7, offset=pos, rot_euler=rot_euler, cap_bottom=True, cap_top=True, smooth=False, uv_scale=4.0)


def make_bell(name: str, top_pos, rot_euler, scale: float = 1.0, mat_name: str = "gold_metal") -> list[bpy.types.Object]:
    """Classic flared antique Christmas bell hanging downward from top_pos with rim lip and clapper."""
    h = 0.072 * scale
    r = 0.032 * scale
    # Profile built from top (z=0) downward (z=-h)
    prof = [
        (r * 0.18, 0.0),
        (r * 0.38, -h * 0.06),
        (r * 0.52, -h * 0.22),
        (r * 0.62, -h * 0.52),
        (r * 0.82, -h * 0.78),
        (r * 1.05, -h * 0.92),
        (r * 0.96, -h * 1.00),
        (r * 0.76, -h * 0.94),
        (r * 0.50, -h * 0.60),
    ]
    bell = ce.make_lathe(f"{name}_body", prof, mat_name, segs=12, offset=top_pos, rot_euler=rot_euler, cap_bottom=False, cap_top=True, smooth=True, uv_scale=3.0)
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    clapper_pos = Vector(top_pos) + rot_m @ Vector((0.0, 0.0, -h * 0.96))
    clapper = ce.make_sphere(f"{name}_clapper", clapper_pos, r * 0.28, "brass_antique", u_segs=8, v_segs=5, smooth=True)
    ring_pos = Vector(top_pos) + rot_m @ Vector((0.0, 0.0, 0.008 * scale))
    ring = ce.make_sphere(f"{name}_ring", ring_pos, r * 0.24, "brass_antique", u_segs=6, v_segs=4, scale_xyz=(1.0, 0.6, 1.15), smooth=True)
    return [bell, clapper, ring]


def make_holly_leaf(name: str, base_pos, rot_euler, length: float = 0.075, width: float = 0.042,
                    mat_name: str = "green_velvet") -> bpy.types.Object:
    """Sculpted 3D scalloped jagged holly leaf with central midrib crease and pointed lobes."""
    bm = bmesh.new()
    # Build leaf extending along +X, width along Z, normal facing +Y
    # Profile of (u_along_length, half_width, y_cup_curl)
    spine = [
        (0.00, 0.003, 0.000),
        (0.18, 0.44,  0.004),  # lobe 1
        (0.30, 0.28,  0.006),  # notch 1
        (0.50, 0.52,  0.007),  # lobe 2 (widest)
        (0.66, 0.30,  0.006),  # notch 2
        (0.82, 0.36,  0.003),  # lobe 3
        (1.00, 0.001, -0.004), # sharp tip curling back slightly
    ]
    mid_top, l_top, r_top = [], [], []
    mid_bot, l_bot, r_bot = [], [], []
    thick = 0.0028
    for u, wf, cy in spine:
        x = u * length
        z = wf * width
        # Center spine slightly recessed for natural V-crease
        mid_top.append(bm.verts.new((x, cy - 0.002 + thick * 0.5, 0.0)))
        mid_bot.append(bm.verts.new((x, cy - 0.002 - thick * 0.5, 0.0)))
        l_top.append(bm.verts.new((x, cy + 0.003 + thick * 0.35,  z)))
        l_bot.append(bm.verts.new((x, cy + 0.003 - thick * 0.35,  z)))
        r_top.append(bm.verts.new((x, cy + 0.003 + thick * 0.35, -z)))
        r_bot.append(bm.verts.new((x, cy + 0.003 - thick * 0.35, -z)))

    for i in range(len(spine) - 1):
        bm.faces.new((mid_top[i], mid_top[i + 1], l_top[i + 1], l_top[i]))
        bm.faces.new((mid_top[i], r_top[i], r_top[i + 1], mid_top[i + 1]))
        bm.faces.new((mid_bot[i], l_bot[i], l_bot[i + 1], mid_bot[i + 1]))
        bm.faces.new((mid_bot[i], mid_bot[i + 1], r_bot[i + 1], r_bot[i]))
        bm.faces.new((l_top[i], l_top[i + 1], l_bot[i + 1], l_bot[i]))
        bm.faces.new((r_top[i], r_bot[i], r_bot[i + 1], r_top[i + 1]))

    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(base_pos)) @ rot_m, verts=bm.verts)
    return ce.make_mesh_obj(name, bm, mat_name, smooth=False, uv_scale=4.0)


# ---------------------------------------------------------------------------
# 1. small_tree (recipe 771010) — {392: 6, 484: 10} (16 parts)
# ---------------------------------------------------------------------------

def build_small_tree() -> dict:
    ce.reset_scene()
    rng = random.Random(771010)
    parts: list[tuple[str, int, bool, list[bpy.types.Object]]] = []

    # --- 6 Stick (392) parts ---
    # Part 1: Notched crossed timber base stand + corner gussets + hemp lashings + lower bark trunk
    stand_objs = [
        make_chamfer_beam("StandBeamX", (0.0, 0.0, 0.034), (0.64, 0.088, 0.068), "wood_plank", bevel=0.006),
        make_chamfer_beam("StandBeamY", (0.0, 0.0, 0.034), (0.088, 0.64, 0.068), "wood_plank", bevel=0.006),
        make_chamfer_beam("StandCenterBlock", (0.0, 0.0, 0.062), (0.145, 0.145, 0.072), "wood_dark", bevel=0.006),
        ce.make_cylinder("TrunkLower", (0.0, 0.0, 0.02), (0.0, 0.0, 0.56), 0.064, 0.048, "wood_bark", segs=7),
        make_rope_coil("StandLashCollar", (0.0, 0.0, 0.24), 0.062, 0.045, turns=2, cord_r=0.0085, mat_name="rope_hemp", pts_per_turn=5, segs=4),
    ]
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        p0 = (ca * 0.23, sa * 0.23, 0.058)
        p1 = (ca * 0.046, sa * 0.046, 0.255)
        stand_objs.append(ce.make_cylinder(f"StandStrut_{i}", p0, p1, 0.020, 0.017, "wood_bark", segs=5))
        stand_objs.append(make_rope_coil(
            f"StandArmLash_{i}", (ca * 0.23, sa * 0.23, 0.044), 0.044, 0.022, turns=1, cord_r=0.0068,
            mat_name="rope_hemp", axis="X" if abs(ca) > 0.5 else "Y", min_z=0.002, pts_per_turn=6, segs=4,
        ))
    parts.append(("Stick_01_StandTrunkLower", ITEM_STICK, True, stand_objs))

    # Part 2: Mid bark trunk
    parts.append(("Stick_02_TrunkMid", ITEM_STICK, True, [
        ce.make_cylinder("TrunkMid", (0.0, 0.0, 0.54), (0.0, 0.0, 1.12), 0.049, 0.034, "wood_bark", segs=7),
    ]))

    # Part 3: Upper tapered bark trunk
    parts.append(("Stick_03_TrunkUpper", ITEM_STICK, True, [
        ce.make_cylinder("TrunkUpper", (0.0, 0.0, 1.10), (0.0, 0.0, 1.66), 0.035, 0.014, "wood_bark", segs=6),
    ]))

    # Parts 4-6: 3 radial inner wooden branch frames (tucked neatly inside foliage volume!)
    frame_specs = [
        ("Stick_04_BranchFrameLow",  0.50, 0.42, 0.30, 5, 0.12),
        ("Stick_05_BranchFrameMid",  0.92, 0.85, 0.21, 4, 0.62),
        ("Stick_06_BranchFrameHigh", 1.30, 1.25, 0.12, 4, 1.15),
    ]
    for fname, z_in, z_out, reach, spokes, twist in frame_specs:
        f_objs = []
        for s in range(spokes):
            a = twist + 2.0 * math.pi * s / spokes
            f_objs.append(ce.make_cylinder(
                f"{fname}_spoke_{s}",
                (0.0, 0.0, z_in),
                (math.cos(a) * reach, math.sin(a) * reach, z_out),
                0.014, 0.007, "wood_bark", segs=4,
            ))
        parts.append((fname, ITEM_STICK, True, f_objs))

    # --- 10 Leaf (484) parts: 9 lush tiered rings + 1 top crown with golden star ---
    # Target squarely 4,400-5,300 tris total with full classic spruce silhouette & zero floating ornaments!
    primary_counts = [3, 2, 2, 2, 2, 2, 2, 1, 1]  # 17 common_export.make_pine_bough_cluster calls
    dark_counts    = [3, 3, 2, 2, 2, 2, 1, 2, 1]  # 18 interleaved dark spruce sprays (steps=2)

    for ti in range(9):
        k = ti / 8.0
        z_tier = 0.40 + k * 1.09  # 0.40 .. 1.49 m
        r_tier = 0.58 * (1.0 - 0.66 * (k ** 1.05))  # 0.58 .. 0.197 m
        twist = ti * 0.88 + 0.18
        t_objs: list[bpy.types.Object] = []

        # Inner dark spruce core collar for deep shadow-rich volume
        t_objs.append(make_dark_skirt_cone(
            f"Tier{ti}_DarkCore",
            z_base=z_tier - 0.06,
            z_top=z_tier + 0.23 - 0.06 * k,
            r_outer=r_tier * 0.70,
            r_inner=r_tier * 0.48,
            spokes=5,
            twist=twist + 0.28,
            mat_name="pine_dark",
        ))

        bough_anchors: list[tuple[Vector, Vector, float, float]] = []

        # Primary outer drooping spruce boughs via common_export.make_pine_bough_cluster (tiers 0-5) + spruce_spray (narrow upper tiers 6-8)
        nb = primary_counts[ti]
        for bi in range(nb):
            ang = twist + 2.0 * math.pi * bi / nb + rng.uniform(-0.07, 0.07)
            dz = -0.18 + 0.07 * k
            b_len = r_tier * rng.uniform(0.96, 1.05)
            b_w = min(0.148, max(0.068, r_tier * 0.29))
            orig = Vector((math.cos(ang) * 0.025, math.sin(ang) * 0.025, z_tier + rng.uniform(-0.012, 0.012)))
            direc = Vector((math.cos(ang), math.sin(ang), dz)).normalized()
            if ti < 6:
                t_objs.extend(ce.make_pine_bough_cluster(
                    f"Tier{ti}_Bough_{bi}",
                    orig, direc, b_len, b_w,
                    mat_name="pine_needles",
                    snow_mat="snow_frost" if ((ti + bi) % 3 == 0) else None,
                    seed=ti * 17 + bi * 5,
                ))
            else:
                t_objs.extend(make_spruce_spray(
                    f"Tier{ti}_Bough_{bi}",
                    orig, direc, b_len, b_w,
                    mat_name="pine_needles",
                    snow_mat="snow_frost" if (bi == 0 and ti % 2 == 0) else None,
                    steps=2, droop_factor=0.12, seed=ti * 17 + bi * 5,
                ))
            bough_anchors.append((orig, direc, b_len, 0.14 if ti < 6 else 0.12))

        # Interleaved pine_dark depth boughs tucked in the gaps between primary boughs
        nd = dark_counts[ti]
        for di in range(nd):
            ang = twist + math.pi / max(nb, 1) + 2.0 * math.pi * di / nd + rng.uniform(-0.07, 0.07)
            dz = -0.15 + 0.06 * k
            b_len = r_tier * rng.uniform(0.88, 0.97)
            b_w = min(0.142, max(0.062, r_tier * 0.28))
            orig = Vector((math.cos(ang) * 0.025, math.sin(ang) * 0.025, z_tier + 0.030))
            direc = Vector((math.cos(ang), math.sin(ang), dz)).normalized()
            t_objs.extend(make_spruce_spray(
                f"Tier{ti}_DarkBough_{di}",
                orig, direc, b_len, b_w,
                mat_name="pine_dark",
                snow_mat="snow_frost" if (di == 0 and ti % 2 == 1) else None,
                steps=2, droop_factor=0.12, seed=ti * 23 + di,
            ))
            bough_anchors.append((orig, direc, b_len, 0.12))

        # Smooth draped gold garland tucked snugly onto boughs on tiers 1, 4, 6
        if ti in (1, 4, 6):
            dz_g = -0.18 + 0.07 * k
            r_g = r_tier * 0.62
            z_g = z_tier + dz_g * r_g - 0.04 * r_g + 0.015
            t_objs.append(make_garland_ring(
                f"Tier{ti}_Garland",
                z_hi=z_g,
                sag=0.045 - 0.015 * k,
                r_hi=r_g,
                swags=5 if ti < 5 else 4,
                twist=twist + 0.15,
                cord_r=0.0068,
                mat_name="gold_metal",
                pts_per_swag=4,
            ))

        # Glossy red & metallic gold baubles anchored DIRECTLY underneath actual boughs! (15 baubles total)
        max_baubs = 3 if ti < 2 else (2 if ti < 6 else (1 if ti == 6 else 0))
        for j in range(min(max_baubs, len(bough_anchors))):
            orig, direc, blen, df = bough_anchors[j]
            hp = eval_bough_point(orig, direc, blen, t=0.78, droop_factor=df)
            b_mat = "red_gloss" if ((ti + j) % 2 == 0) else "gold_metal"
            b_rad = 0.031 - 0.006 * k
            t_objs.extend(make_bauble(f"Tier{ti}_Bauble_{j}", hp, b_rad, b_mat, u_segs=6, v_segs=4))

        # Glowing multicolored fairy bulbs nestled directly ON bough mid-outer spines! (16 bulbs total)
        max_bulbs = 2 if ti < 7 else 1
        for j in range(min(max_bulbs, len(bough_anchors))):
            orig, direc, blen, df = bough_anchors[(j + 1) % len(bough_anchors)]
            bp = eval_bough_point(orig, direc, blen, t=0.66, droop_factor=df) + Vector((0.0, 0.0, 0.018))
            t_objs.append(make_fairy_bulb(
                f"Tier{ti}_Bulb_{j}", bp, 0.015, BULB_MATS[(ti * 3 + j) % len(BULB_MATS)],
            ))

        parts.append((f"Leaf_{ti + 1:02d}_Tier", ITEM_LEAF, True, t_objs))

    # Part 10 of Leaf: tapered lush pine top crown + gold spire collar + crisp glowing 3D golden star at z ≈ 1.80 m
    crown_objs: list[bpy.types.Object] = [
        make_dark_skirt_cone("Crown_InnerCore", z_base=1.50, z_top=1.74, r_outer=0.148, r_inner=0.098, spokes=5, twist=0.4, mat_name="pine_dark"),
    ]
    for ci in range(3):
        ang = 0.35 + ci * 2.0 * math.pi / 3.0
        crown_objs.extend(make_spruce_spray(
            f"Crown_Bough_{ci}",
            (0.0, 0.0, 1.54), (math.cos(ang), math.sin(ang), 0.14),
            0.168, 0.062, "pine_needles", snow_mat="snow_frost" if ci == 0 else None, steps=2, droop_factor=0.07, seed=90 + ci,
        ))
    for ci in range(2):
        ang = 0.85 + ci * math.pi
        crown_objs.extend(make_spruce_spray(
            f"Crown_Tip_{ci}",
            (0.0, 0.0, 1.60), (math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.90),
            0.132, 0.044, "pine_needles", snow_mat=None, steps=2, droop_factor=0.03, seed=110 + ci,
        ))
    crown_objs.append(ce.make_cylinder("StarMountSpire", (0.0, 0.0, 1.65), (0.0, 0.0, 1.75), 0.013, 0.008, "gold_metal", segs=6))
    crown_objs.append(ce.make_star_3d("TopStar", (0.0, 0.0, 1.80), outer_r=0.092, inner_r=0.038, depth=0.025, mat_name="glow_star"))
    parts.append(("Leaf_10_CrownStar", ITEM_LEAF, True, crown_objs))

    stats = ce.export_sotfmesh("small_tree", parts, check_ingredients={ITEM_STICK: 6, ITEM_LEAF: 10})
    ce.render_hero_preview("small_tree", is_wall=False, azimuth_deg=-30.0, elev_deg=12.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 2. large_tree (recipe 771030) — {392: 14, 484: 25} (39 parts)
# ---------------------------------------------------------------------------

def build_large_tree() -> dict:
    ce.reset_scene()
    rng = random.Random(771030)
    parts: list[tuple[str, int, bool, list[bpy.types.Object]]] = []

    # --- 14 Stick (392) parts ---
    # Part 1: Heavy timber cross pedestal + central timber hub + rope lashings (clearly visible beneath lower skirt!)
    ped_objs = [
        make_chamfer_beam("PedestalBeamX", (0.0, 0.0, 0.056), (1.22, 0.148, 0.112), "wood_plank", bevel=0.009),
        make_chamfer_beam("PedestalBeamY", (0.0, 0.0, 0.056), (0.148, 1.22, 0.112), "wood_plank", bevel=0.009),
        make_chamfer_beam("PedestalHub", (0.0, 0.0, 0.100), (0.26, 0.26, 0.125), "wood_dark", bevel=0.009),
        make_rope_coil("PedestalHubLash", (0.0, 0.0, 0.44), 0.126, 0.082, turns=2, cord_r=0.013, mat_name="rope_hemp", pts_per_turn=6, segs=4),
    ]
    parts.append(("Stick_01_PedestalCross", ITEM_STICK, True, ped_objs))

    # Parts 2-5: 4 diagonal corner struts resting solidly on the 4 cross arms up to trunk collar + rope bindings
    strut_names = ["Stick_02_StrutE", "Stick_03_StrutN", "Stick_04_StrutW", "Stick_05_StrutS"]
    for i, sname in enumerate(strut_names):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        s_objs = [
            ce.make_cylinder(f"{sname}_beam", (ca * 0.46, sa * 0.46, 0.100), (ca * 0.10, sa * 0.10, 0.48), 0.036, 0.030, "wood_bark", segs=6),
            make_rope_coil(
                f"{sname}_lash", (ca * 0.46, sa * 0.46, 0.072), 0.078, 0.044, turns=2, cord_r=0.010,
                mat_name="rope_hemp", axis="X" if abs(ca) > 0.5 else "Y", min_z=0.002, pts_per_turn=5, segs=4,
            ),
        ]
        parts.append((sname, ITEM_STICK, True, s_objs))

    # Parts 6-9: 4 stacked tapered bark trunk segments (z = 0.06 .. 3.18)
    trunk_segs = [
        ("Stick_06_TrunkBase", 0.06, 0.88, 0.122, 0.098),
        ("Stick_07_TrunkLow",  0.85, 1.66, 0.100, 0.076),
        ("Stick_08_TrunkMid",  1.63, 2.42, 0.078, 0.052),
        ("Stick_09_TrunkTop",  2.39, 3.18, 0.054, 0.022),
    ]
    for tname, z0, z1, r0, r1 in trunk_segs:
        parts.append((tname, ITEM_STICK, True, [
            ce.make_cylinder(tname, (0.0, 0.0, z0), (0.0, 0.0, z1), r0, r1, "wood_bark", segs=8),
        ]))

    # Parts 10-14: 5 tiered wooden branch skeletons (neatly tucked inside foliage!)
    skel_specs = [
        ("Stick_10_BranchSkel1", 0.78, 0.65, 0.66, 5, 0.08),
        ("Stick_11_BranchSkel2", 1.26, 1.15, 0.52, 5, 0.52),
        ("Stick_12_BranchSkel3", 1.74, 1.64, 0.40, 4, 0.96),
        ("Stick_13_BranchSkel4", 2.20, 2.12, 0.28, 4, 1.40),
        ("Stick_14_BranchSkel5", 2.66, 2.60, 0.18, 4, 1.85),
    ]
    for bname, zi, zo, reach, spokes, twist in skel_specs:
        b_objs = []
        for s in range(spokes):
            a = twist + 2.0 * math.pi * s / spokes
            b_objs.append(ce.make_cylinder(
                f"{bname}_limb_{s}",
                (0.0, 0.0, zi),
                (math.cos(a) * reach, math.sin(a) * reach, zo),
                0.024, 0.010, "wood_bark", segs=5,
            ))
        parts.append((bname, ITEM_STICK, True, b_objs))

    # --- 25 Leaf (484) parts: 24 dense spiraling pine-bough tiers + 1 spire/grand star ---
    # Target ~6,800-7,900 tris, plump majestic silhouette, soft drifted snow & hugging garlands!
    for ti in range(24):
        k = ti / 23.0
        z_tier = 0.58 + k * 2.58  # 0.58 .. 3.16 m
        # Fuller classic silhouette through mid-section (no skinny pinch)
        r_tier = 1.18 * (1.0 - 0.78 * (k ** 1.04))  # 1.18 .. 0.26 m
        twist = ti * 0.85 + (ti // 2) * 0.27
        t_objs: list[bpy.types.Object] = []

        # Inner dark spruce core cone every 3rd part for rich dense interior fullness
        if ti % 3 == 0:
            t_objs.append(make_dark_skirt_cone(
                f"LargeTier{ti}_DarkCore",
                z_base=z_tier - 0.16,
                z_top=z_tier + 0.44 - 0.12 * k,
                r_outer=r_tier * 0.70,
                r_inner=r_tier * 0.50,
                spokes=7,
                twist=twist + 0.2,
                mat_name="pine_dark",
            ))

        bough_anchors: list[tuple[Vector, Vector, float, float]] = []

        # 3 feathery boughs on tiers 0..15, 2 on narrow upper tiers 16..23 -> 64 lush boughs total!
        nb = 3 if ti < 16 else 2
        for bi in range(nb):
            ang = twist + 2.0 * math.pi * bi / nb + rng.uniform(-0.08, 0.08)
            is_dark = (bi == 2) or (nb == 2 and bi == 1 and ti % 2 == 1)
            mat = "pine_dark" if is_dark else "pine_needles"
            b_len = r_tier * (rng.uniform(0.86, 0.95) if is_dark else rng.uniform(0.96, 1.05))
            b_w = min(0.22, max(0.088, r_tier * (0.24 if not is_dark else 0.22)))
            dz = -0.20 + 0.08 * k
            orig = Vector((math.cos(ang) * 0.045, math.sin(ang) * 0.045, z_tier + (0.042 if is_dark else 0.0)))
            direc = Vector((math.cos(ang), math.sin(ang), dz)).normalized()
            t_objs.extend(make_spruce_spray(
                f"LargeTier{ti}_Bough_{bi}",
                orig, direc, b_len, b_w,
                mat_name=mat,
                snow_mat="snow_frost" if (not is_dark and (ti + bi) % 2 == 0) else None,
                steps=2, droop_factor=0.12, seed=ti * 13 + bi * 7,
            ))
            if not is_dark:
                bough_anchors.append((orig, direc, b_len, 0.12))

        # Smooth draped gold garland loops hugging the branches snugly at 5 heights
        if ti in (2, 7, 12, 17, 21):
            dz_g = -0.20 + 0.08 * k
            r_g = r_tier * 0.64
            z_g = z_tier + dz_g * r_g - 0.04 * r_g + 0.03
            t_objs.append(make_garland_ring(
                f"LargeTier{ti}_Garland",
                z_hi=z_g,
                sag=0.085 - 0.032 * k,
                r_hi=r_g,
                swags=6 if ti < 12 else 5,
                twist=twist + 0.18,
                cord_r=0.011,
                mat_name="gold_metal",
                pts_per_swag=4,
            ))

        # Varied glossy red & metallic gold baubles anchored DIRECTLY to real boughs!
        n_baub = 2 if (ti < 10 and ti % 2 == 0) else (1 if ti < 20 else 0)
        for j in range(min(n_baub, len(bough_anchors))):
            orig, direc, blen, df = bough_anchors[j]
            hp = eval_bough_point(orig, direc, blen, t=0.78, droop_factor=df)
            b_mat = "red_gloss" if ((ti + j) % 2 == 0) else "gold_metal"
            b_rad = 0.053 - 0.015 * k
            t_objs.extend(make_bauble(f"LargeTier{ti}_Bauble_{j}", hp, b_rad, b_mat, u_segs=6, v_segs=4))

        # Glowing multicolored fairy bulbs nestled directly ON bough mid-spines!
        n_bulb = 2 if ti < 10 else 1
        for j in range(min(n_bulb, len(bough_anchors))):
            orig, direc, blen, df = bough_anchors[(j + 1) % len(bough_anchors)]
            bp = eval_bough_point(orig, direc, blen, t=0.65, droop_factor=df) + Vector((0.0, 0.0, 0.028))
            t_objs.append(make_fairy_bulb(
                f"LargeTier{ti}_Bulb_{j}", bp, 0.023 - 0.005 * k, BULB_MATS[(ti * 3 + j) % len(BULB_MATS)],
            ))

        parts.append((f"Leaf_{ti + 1:02d}_Tier", ITEM_LEAF, True, t_objs))

    # Part 25 of Leaf: spire tip + grand glowing 3D golden star at z ≈ 3.40 m
    spire_objs: list[bpy.types.Object] = [
        make_dark_skirt_cone("LargeSpire_Core", z_base=3.02, z_top=3.33, r_outer=0.22, r_inner=0.14, spokes=6, twist=0.3, mat_name="pine_dark"),
    ]
    for si in range(4):
        ang = 0.25 + si * math.pi * 0.5
        spire_objs.extend(make_spruce_spray(
            f"LargeSpire_Bough_{si}",
            (0.0, 0.0, 3.08), (math.cos(ang), math.sin(ang), 0.16),
            0.24, 0.080, "pine_needles", snow_mat="snow_frost" if si % 2 == 0 else None, steps=2, droop_factor=0.06, seed=200 + si,
        ))
    for si in range(3):
        ang = 0.70 + si * 2.0 * math.pi / 3.0
        spire_objs.extend(make_spruce_spray(
            f"LargeSpire_Tip_{si}",
            (0.0, 0.0, 3.18), (math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.92),
            0.17, 0.054, "pine_needles", snow_mat=None, steps=2, droop_factor=0.03, seed=220 + si,
        ))
    spire_objs.append(ce.make_cylinder("LargeStarSpire", (0.0, 0.0, 3.16), (0.0, 0.0, 3.31), 0.021, 0.012, "gold_metal", segs=8))
    spire_objs.append(ce.make_star_3d("GrandTopStar", (0.0, 0.0, 3.38), outer_r=0.148, inner_r=0.062, depth=0.040, mat_name="glow_star"))
    parts.append(("Leaf_25_SpireStar", ITEM_LEAF, True, spire_objs))

    stats = ce.export_sotfmesh("large_tree", parts, check_ingredients={ITEM_STICK: 14, ITEM_LEAF: 25})
    ce.render_hero_preview("large_tree", is_wall=False, azimuth_deg=-30.0, elev_deg=11.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 3. string_lights (recipe 771040) — {418: 2, 635: 1} (3 parts)
# ---------------------------------------------------------------------------

def build_string_lights() -> dict:
    ce.reset_scene()
    parts: list[tuple[str, int, bool, list[bpy.types.Object]]] = []

    # --- Wire Part 1 (418): Beveled timber base foot + rustic bark anchor post + forged iron collars/bands ---
    post_objs: list[bpy.types.Object] = [
        # Stepped beveled timber base foot resting flat at z = 0.0
        ce.make_box("BasePlinthLow", (0.0, 0.0, 0.028), (0.36, 0.36, 0.056), "wood_plank", bevel=0.008, smooth=False),
        ce.make_box("BasePlinthUpper", (0.0, 0.0, 0.074), (0.23, 0.23, 0.044), "wood_dark", bevel=0.007, smooth=False),
        # Rustic vertical bark anchor post (z = 0.06 .. 1.58)
        ce.make_cylinder("AnchorPost", (0.0, 0.0, 0.06), (0.0, 0.0, 1.58), 0.054, 0.044, "wood_bark", segs=12),
        # Carved wooden finial cap topping the post cleanly at z = 1.65 m
        ce.make_lathe("PostCap", [
            (0.050, 1.575),
            (0.058, 1.592),
            (0.042, 1.612),
            (0.026, 1.632),
            (0.002, 1.652),
        ], "wood_carved", segs=12, smooth=True),
        # Forged iron base collar + 4 corner gusset straps with bolt heads
        ce.make_cylinder("IronBaseCollar", (0.0, 0.0, 0.092), (0.0, 0.0, 0.175), 0.061, 0.058, "iron_forged", segs=12),
        # Forged iron mid-post mounting band & upper bracket straps
        ce.make_cylinder("IronBandMid", (0.0, 0.0, 0.89), (0.0, 0.0, 0.935), 0.053, 0.053, "iron_forged", segs=12),
        ce.make_cylinder("IronBandUpperLow", (0.0, 0.0, 1.25), (0.0, 0.0, 1.29), 0.051, 0.051, "iron_forged", segs=12),
        ce.make_cylinder("IronBandUpperHigh", (0.0, 0.0, 1.44), (0.0, 0.0, 1.485), 0.049, 0.049, "iron_forged", segs=12),
    ]
    # 4 forged iron base bracket feet bolting the collar to the plinth
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        post_objs.append(ce.make_box(
            f"BaseBracket_{i}",
            (ca * 0.095, sa * 0.095, 0.102), (0.095, 0.024, 0.016),
            "iron_forged", rot_euler=(0.0, 0.0, ang), bevel=0.002, smooth=False,
        ))
        post_objs.append(ce.make_sphere(
            f"BaseRivet_{i}", (ca * 0.125, sa * 0.125, 0.114), 0.008, "iron_forged", u_segs=6, v_segs=4,
        ))
    # Rivet studs on upper iron bands
    for z_r, r_r in ((0.912, 0.054), (1.27, 0.052), (1.462, 0.050)):
        for i in range(4):
            ang = i * math.pi * 0.5 + math.pi * 0.25
            post_objs.append(ce.make_sphere(
                f"BandRivet_{z_r:.2f}_{i}",
                (math.cos(ang) * r_r, math.sin(ang) * r_r, z_r),
                0.0065, "iron_forged", u_segs=6, v_segs=3,
            ))
    parts.append(("Wire_01_AnchorPost", ITEM_WIRE, True, post_objs))

    # --- Wire Part 2 (418): Forged-iron shepherd's-hook bracket to (0, 0.16, 1.56) + wire spool + brass cleat ---
    hook_objs: list[bpy.types.Object] = []

    # Vertical forged-iron mounting spine on +Y front of upper post
    hook_objs.append(ce.make_box("HookBackplate", (0.0, 0.048, 1.37), (0.028, 0.012, 0.25), "iron_forged", bevel=0.002))

    # Main graceful shepherd's-hook arm arching from post (0, 0.048, 1.46) up and forward so the hook cradle sits right at (0, 0.16, 1.56)
    hook_pts = [
        (0.0, 0.048, 1.460),
        (0.0, 0.072, 1.545),
        (0.0, 0.105, 1.608),
        (0.0, 0.145, 1.630),
        (0.0, 0.180, 1.614),
        (0.0, 0.194, 1.582),
        (0.0, 0.180, 1.558),
        (0.0, 0.160, 1.552),  # exact inner cradle saddle under (0, 0.16, 1.56)
        (0.0, 0.145, 1.564),
        (0.0, 0.156, 1.580),  # neat upward safety curl tip
    ]
    hook_objs.append(ce.make_tube_path("ShepherdHookArm", hook_pts, 0.0085, "iron_forged", segs=8, closed=False, cap_ends=True, smooth=True))
    # Small decorative wrought-iron ball finial at hook tip
    hook_objs.append(ce.make_sphere("HookTipFinial", (0.0, 0.156, 1.582), 0.0115, "iron_forged", u_segs=8, v_segs=5))

    # Graceful S-scroll wrought-iron support strut bracing underside of hook arm
    brace_pts = [
        (0.0, 0.050, 1.270),
        (0.0, 0.095, 1.325),
        (0.0, 0.120, 1.390),
        (0.0, 0.102, 1.455),
        (0.0, 0.088, 1.515),
        (0.0, 0.115, 1.588),
    ]
    hook_objs.append(ce.make_tube_path("HookScrollBrace", brace_pts, 0.0065, "iron_forged", segs=7, closed=False, cap_ends=True, smooth=True))
    # Inner decorative scroll curl
    scroll_pts = [
        (0.0, 0.102, 1.455),
        (0.0, 0.132, 1.448),
        (0.0, 0.146, 1.472),
        (0.0, 0.132, 1.494),
        (0.0, 0.112, 1.486),
    ]
    hook_objs.append(ce.make_tube_path("HookScrollCurl", scroll_pts, 0.0052, "iron_forged", segs=6, closed=False, cap_ends=True, smooth=True))

    # Neatly coiled dark wire spool wrapped around mid-post (z = 0.60 .. 0.82)
    hook_objs.append(ce.make_cylinder("SpoolFlangeBot", (0.0, 0.0, 0.592), (0.0, 0.0, 0.608), 0.086, 0.086, "iron_forged", segs=14))
    hook_objs.append(ce.make_cylinder("SpoolFlangeTop", (0.0, 0.0, 0.812), (0.0, 0.0, 0.828), 0.086, 0.086, "iron_forged", segs=14))
    # Two layered helical coils of dark insulated wire (compact clean segments)
    hook_objs.append(make_rope_coil("WireSpoolInner", (0.0, 0.0, 0.710), 0.059, 0.190, turns=8, cord_r=0.0068, mat_name="wire_dark", pts_per_turn=7, segs=4))
    hook_objs.append(make_rope_coil("WireSpoolOuter", (0.0, 0.0, 0.710), 0.070, 0.180, turns=7, cord_r=0.0066, mat_name="wire_dark", pts_per_turn=7, segs=4))

    # Feed wire rising cleanly from spool up through the brass cleat to the shepherd's hook
    feed_pts = [
        (0.032, 0.064, 0.80),
        (0.022, 0.060, 0.94),
        (0.008, 0.064, 1.06),
        (0.005, 0.058, 1.24),
        (0.005, 0.064, 1.44),
        (0.004, 0.100, 1.59),
        (0.000, 0.160, 1.562),
    ]
    hook_objs.append(ce.make_tube_path("FeedWireLead", feed_pts, 0.0052, "wire_dark", segs=6, closed=False, cap_ends=True, smooth=True))

    # Small antique brass cleat mounted on front of post at z = 1.06
    hook_objs.append(ce.make_box("BrassCleatPlate", (0.0, 0.052, 1.06), (0.028, 0.010, 0.078), "brass_antique", bevel=0.002))
    hook_objs.append(ce.make_cylinder("BrassCleatStem", (0.0, 0.054, 1.06), (0.0, 0.082, 1.06), 0.009, 0.008, "brass_antique", segs=8))
    cleat_horn_pts = [
        (0.0, 0.080, 1.005),
        (0.0, 0.086, 1.032),
        (0.0, 0.082, 1.060),
        (0.0, 0.086, 1.088),
        (0.0, 0.080, 1.115),
    ]
    hook_objs.append(ce.make_tube_path("BrassCleatHorns", cleat_horn_pts, [(0.007, 0.006)] * len(cleat_horn_pts), "brass_antique", segs=7, closed=False, cap_ends=True, smooth=True))
    parts.append(("Wire_02_HookAndSpool", ITEM_WIRE, True, hook_objs))

    # --- LightBulb Part 1 (635): MUST BE NAMED "Bulb_01_DefaultSwag" ---
    # Decorative hanging catenary garland festoon + pine & red-bow top accent + 8 sockets & glowing teardrop bulbs
    swag_objs: list[bpy.types.Object] = []
    hook_anchor = Vector((0.0, 0.160, 1.560))

    # Top pine sprig + red velvet bow accent nestled just under the hook cradle so the forged shepherd's-hook arch shows proudly above!
    for si, (sx, sz) in enumerate(((-0.82, -0.36), (0.82, -0.36), (0.0, -0.88))):
        swag_objs.extend(make_spruce_spray(
            f"SwagPine_{si}",
            hook_anchor + Vector((0.0, 0.008, -0.022)),
            (sx, 0.22, sz),
            0.135 if si < 2 else 0.105, 0.044,
            "pine_needles", snow_mat=None, steps=2, droop_factor=0.08, seed=300 + si,
        ))
    swag_objs.extend(make_velvet_bow(
        "SwagTopBow",
        hook_anchor + Vector((0.0, 0.024, -0.032)),
        scale=0.58, mat_name="red_velvet", four_loops=False, with_tails=True, tail_len=0.13,
    ))

    # Graceful double-tier sagging catenary festoon loop hanging naturally from hook_anchor (0, 0.16, 1.56)
    # Outer loop: sweeps cleanly from hook down to z=0.92 and back up to hook (teardrop festoon)
    outer_pts = []
    n_out = 26
    for i in range(n_out + 1):
        t = i / n_out  # 0 .. 1
        th = 2.0 * math.pi * t
        # Smooth pear/festoon hanging silhouette under gravity
        x = math.sin(th) * (0.21 * math.sin(math.pi * t) ** 0.75)
        z = hook_anchor.z - 0.62 * (0.5 * (1.0 - math.cos(th))) ** 0.85
        y = hook_anchor.y + 0.055 * math.sin(math.pi * t)
        outer_pts.append((x, y, z))
    swag_objs.append(ce.make_tube_path("SwagCableOuter", outer_pts, 0.0052, "wire_dark", segs=6, closed=False, cap_ends=True, smooth=True))

    # Secondary shorter inner catenary swag draped cleanly across the upper festoon
    inner_pts = []
    n_in = 16
    for i in range(n_in + 1):
        t = i / n_in
        th = 2.0 * math.pi * t
        x = math.sin(th) * (0.125 * math.sin(math.pi * t) ** 0.8)
        z = hook_anchor.z - 0.34 * (0.5 * (1.0 - math.cos(th))) ** 0.85
        y = hook_anchor.y + 0.032 * math.sin(math.pi * t)
        inner_pts.append((x, y, z))
    swag_objs.append(ce.make_tube_path("SwagCableInner", inner_pts, 0.0045, "wire_dark", segs=6, closed=False, cap_ends=True, smooth=True))

    # 8 miniature forged-iron bulb sockets + glowing teardrop bulbs (2 of each festive color)
    # 6 spaced gracefully along outer festoon + 2 along inner swag
    bulb_placements = [
        (outer_pts, 4,  ( 0.25, 0.18, -0.92)),
        (outer_pts, 8,  ( 0.22, 0.22, -0.94)),
        (outer_pts, 11, ( 0.08, 0.20, -0.97)),
        (outer_pts, 15, (-0.08, 0.20, -0.97)),
        (outer_pts, 18, (-0.22, 0.22, -0.94)),
        (outer_pts, 22, (-0.25, 0.18, -0.92)),
        (inner_pts, 6,  ( 0.12, 0.22, -0.96)),
        (inner_pts, 10, (-0.12, 0.22, -0.96)),
    ]
    for bi, (curve, idx, bdir) in enumerate(bulb_placements):
        pt = curve[idx]
        bmat = BULB_MATS[bi % len(BULB_MATS)]
        swag_objs.extend(make_teardrop_bulb_with_socket(
            f"SwagBulb_{bi}", pt, bdir, length=0.072, bulb_mat=bmat,
        ))

    parts.append(("Bulb_01_DefaultSwag", ITEM_LIGHTBULB, True, swag_objs))

    stats = ce.export_sotfmesh("string_lights", parts, check_ingredients={ITEM_WIRE: 2, ITEM_LIGHTBULB: 1})
    ce.render_hero_preview("string_lights", is_wall=False, azimuth_deg=-34.0, elev_deg=12.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 4. wreath (recipe 771050) — {392: 2, 484: 8} (10 parts, is_wall=True)
# ---------------------------------------------------------------------------

def make_wreath_pine_cluster(name: str, angle_center: float, ring_r: float, y_base: float,
                             seed: int = 0) -> list[bpy.types.Object]:
    """
    Build a lush wall-mounted florist evergreen cluster sweeping clockwise along the wreath ring.
    Keeps a crisp circular outer contour (~0.36m radius, no stray spiky tips) and back strictly >= y=0.002.
    """
    bm_dark = bmesh.new()
    bm_bright = bmesh.new()
    bm_snow = bmesh.new()

    # 2 cohesive overlapping rings of fanned spruce fronds: dark back layer + bright lush front layer
    layers = [
        # (bm, n_fronds, y_off, radial_bias, out_y_tilt, length, width, is_bright)
        (bm_dark,   5, y_base + 0.018,  0.000, 0.10, 0.165, 0.056, False),
        (bm_bright, 6, y_base + 0.044,  0.012, 0.22, 0.155, 0.052, True),
    ]
    for li, (bm, nf, y0, r_bias, y_tilt, flen, fw, is_bright) in enumerate(layers):
        for fi in range(nf):
            u = (fi / max(nf - 1, 1)) - 0.5
            ang = angle_center + u * (math.pi / 4.0)
            radial = Vector((math.cos(ang), 0.0, math.sin(ang)))
            tang = Vector((math.sin(ang), 0.0, -math.cos(ang)))
            front = Vector((0.0, 1.0, 0.0))

            # Balanced radial fullness: lush outer skirt to ~0.36m, crisp inner hole ~0.18m, zero spiky antennae
            fan = ((fi % 3) - 1) * 0.30 + (0.08 if is_bright else -0.05)
            f_dir = (tang * math.cos(fan) + radial * math.sin(fan) + front * (y_tilt + 0.05 * (fi % 2))).normalized()
            f_side = f_dir.cross(front)
            if f_side.length < 1e-4:
                f_side = radial
            else:
                f_side.normalize()
            f_up = f_side.cross(f_dir).normalized()
            if f_up.y < 0:
                f_up = -f_up

            orig = radial * (ring_r + r_bias + ((fi % 2) - 0.5) * 0.026) + Vector((0.0, y0, 0.0))

            # 2 lush overlapping diamond tufts along each frond
            steps = 2
            for k in range(steps):
                t0 = k / steps
                t1 = (k + 1) / steps
                p0 = orig + f_dir * (flen * t0)
                p1 = orig + f_dir * (flen * t1)
                w_here = fw * (0.64 + 0.36 * math.sin(math.pi * (t0 + 0.18))) * (1.0 - 0.34 * t1)
                thick = w_here * 0.40
                mid = p0.lerp(p1, 0.50)

                def clamp_y(v: Vector) -> Vector:
                    return Vector((v.x, max(v.y, 0.003), v.z))

                v_root = bm.verts.new(clamp_y(p0))
                v_tip = bm.verts.new(clamp_y(p1))
                v_l = bm.verts.new(clamp_y(mid - f_side * w_here))
                v_r = bm.verts.new(clamp_y(mid + f_side * w_here))
                v_t = bm.verts.new(clamp_y(mid + f_up * thick))
                v_b = bm.verts.new(clamp_y(mid - f_up * (thick * 0.55)))
                for face in (
                    (v_root, v_t, v_r), (v_root, v_l, v_t),
                    (v_tip, v_r, v_t), (v_tip, v_t, v_l),
                    (v_root, v_r, v_b), (v_root, v_b, v_l),
                    (v_tip, v_b, v_r), (v_tip, v_l, v_b),
                ):
                    bm.faces.new(face)

                # Subtle delicate frosted snow highlight nestled inside front foliage
                if is_bright and k == 0 and ((seed + fi) % 3 == 0):
                    lift = Vector((0.0, thick * 0.48 + 0.003, 0.002))
                    sp0 = p0.lerp(p1, 0.28) + lift
                    sp1 = p0.lerp(p1, 0.80) + lift * 0.8
                    sm = sp0.lerp(sp1, 0.5)
                    sw = w_here * 0.34
                    s0 = bm_snow.verts.new(clamp_y(sp0))
                    s1 = bm_snow.verts.new(clamp_y(sp1))
                    sl = bm_snow.verts.new(clamp_y(sm - f_side * sw))
                    sr = bm_snow.verts.new(clamp_y(sm + f_side * sw))
                    st = bm_snow.verts.new(clamp_y(sm + Vector((0.0, 0.009, 0.003))))
                    for face in ((s0, st, sr), (s0, sl, st), (s1, sr, st), (s1, st, sl), (s0, sr, s1), (s0, s1, sl)):
                        bm_snow.faces.new(face)

    objs = [
        ce.make_mesh_obj(f"{name}_dark", bm_dark, "pine_dark", smooth=False, uv_scale=3.2),
        ce.make_mesh_obj(f"{name}_bright", bm_bright, "pine_needles", smooth=False, uv_scale=3.2),
    ]
    if len(bm_snow.verts) > 0:
        objs.append(ce.make_mesh_obj(f"{name}_snow", bm_snow, "snow_frost", smooth=True, uv_scale=3.2))
    else:
        bm_snow.free()
    return objs


def make_braided_twig_ring(name: str, ring_r: float, y_center: float, amp_r: float, amp_y: float,
                           waves: int, phase: float, tube_r: float, mat_name: str, steps: int = 32) -> bpy.types.Object:
    """Organic sinusoidal braided vine/twig torus loop in XZ plane, kept strictly >= y=0.002."""
    pts = []
    for i in range(steps):
        a = 2.0 * math.pi * i / steps
        r = ring_r + amp_r * math.sin(waves * a + phase)
        y = max(tube_r + 0.001, y_center + amp_y * math.cos(waves * a + phase))
        pts.append((math.cos(a) * r, y, math.sin(a) * r))
    return ce.make_tube_path(name, pts, tube_r, mat_name, segs=6, closed=True, cap_ends=False, smooth=True, uv_scale=3.0)


def build_wreath() -> dict:
    ce.reset_scene()
    parts: list[tuple[str, int, bool, list[bpy.types.Object]]] = []
    ring_r = 0.278  # outer pine radius ~0.36 m (diameter ~0.72 m), inner hole ~0.18 m

    # --- 2 Stick (392) parts: Woven braided rustic twig rings (back flush at y=0) ---
    stick1_objs = [
        make_braided_twig_ring("TwigA1", ring_r, 0.022, 0.018, 0.010, waves=6, phase=0.0, tube_r=0.014, mat_name="wood_bark"),
        make_braided_twig_ring("TwigA2", ring_r + 0.014, 0.026, 0.015, 0.011, waves=7, phase=1.8, tube_r=0.012, mat_name="wood_bark"),
    ]
    parts.append(("Stick_01_BraidedTwigsOuter", ITEM_STICK, True, stick1_objs))

    stick2_objs = [
        make_braided_twig_ring("TwigB1", ring_r - 0.012, 0.024, 0.016, 0.010, waves=6, phase=math.pi, tube_r=0.013, mat_name="wood_dark"),
        make_braided_twig_ring("TwigB2", ring_r + 0.004, 0.032, 0.014, 0.009, waves=8, phase=0.9, tube_r=0.010, mat_name="wood_dark"),
    ]
    # 4 subtle hemp rope binds tying the braided twig frame
    for bi in range(4):
        a = bi * math.pi * 0.5 + math.pi * 0.25
        cx, cz = math.cos(a) * ring_r, math.sin(a) * ring_r
        bind_pts = []
        for k in range(10):
            th = 2.0 * math.pi * k / 10
            rad_v = Vector((math.cos(a), 0.0, math.sin(a)))
            p = Vector((cx, 0.026, cz)) + rad_v * (math.cos(th) * 0.034) + Vector((0.0, math.sin(th) * 0.022, 0.0))
            p.y = max(p.y, 0.003)
            bind_pts.append(p)
        stick2_objs.append(ce.make_tube_path(f"TwigBind_{bi}", bind_pts, 0.0055, "rope_hemp", segs=5, closed=True, smooth=True))
    parts.append(("Stick_02_BraidedTwigsInner", ITEM_STICK, True, stick2_objs))

    # --- 8 Leaf (484) parts: 8 overlapping evergreen clusters around circle ---
    # Octant order: Parts 1-6 = sides, Part 7 = bottom (270 deg) with red velvet bow, Part 8 = top (90 deg) with ribbon & bells
    octants = [
        ("Leaf_01_SideUR",  math.radians(45.0),  True,  True),
        ("Leaf_02_SideR",   math.radians(0.0),   True,  False),
        ("Leaf_03_SideLR",  math.radians(315.0), True,  True),
        ("Leaf_04_SideUL",  math.radians(135.0), True,  True),
        ("Leaf_05_SideL",   math.radians(180.0), True,  False),
        ("Leaf_06_SideLL",  math.radians(225.0), True,  True),
        ("Leaf_07_BottomBow", math.radians(270.0), True, False),
        ("Leaf_08_TopBells",  math.radians(90.0),  True, False),
    ]

    for idx, (pname, ang, has_berries, has_cone) in enumerate(octants):
        c_objs = make_wreath_pine_cluster(pname, ang, ring_r, y_base=0.014, seed=400 + idx * 11)
        rad_v = Vector((math.cos(ang), 0.0, math.sin(ang)))
        tang_v = Vector((math.sin(ang), 0.0, -math.cos(ang)))

        # Glossy holly berry triplet nestled into the needles
        if has_berries and idx not in (6,):  # Skip directly under bottom bow knot, place berries flanking bow instead
            b_center = rad_v * (ring_r + 0.008) + Vector((0.0, 0.098, 0.0))
            offsets = [
                tang_v * 0.015 + rad_v * 0.006,
                -tang_v * 0.013 + rad_v * 0.012,
                -rad_v * 0.012 + Vector((0.0, 0.008, 0.0)),
            ]
            for bi, off in enumerate(offsets):
                c_objs.append(ce.make_sphere(
                    f"{pname}_berry_{bi}", b_center + off, 0.0115, "holly_berry", u_segs=7, v_segs=5,
                ))

        # Sculpted mini pinecone tucked naturally into alternating clusters
        if has_cone:
            cone_pos = rad_v * (ring_r - 0.012) - tang_v * 0.042 + Vector((0.0, 0.088, 0.0))
            cone_rot = (math.radians(65.0), 0.0, ang + math.radians(35.0))
            c_objs.append(make_pinecone(f"{pname}_cone", cone_pos, cone_rot, scale=1.05, mat_name="wood_dark"))

        # Part 7 (bottom): Plump 4-loop red velvet bow with curved draped V-notched tails + flanking berries
        if idx == 6:
            bow_center = Vector((0.0, 0.098, -ring_r + 0.005))
            c_objs.extend(make_velvet_bow(
                "WreathBottomBow", bow_center, scale=0.92, mat_name="red_velvet",
                four_loops=True, with_tails=True, tail_len=0.145,
            ))
            # Flanking holly berries left & right of bow
            for sgn in (-1.0, 1.0):
                bc = Vector((sgn * 0.115, 0.095, -ring_r + 0.025))
                for bi, dxz in enumerate(((0.0, 0.0), (0.014, 0.010), (-0.010, 0.014))):
                    c_objs.append(ce.make_sphere(
                        f"BowSideBerry_{sgn:.0f}_{bi}", bc + Vector((dxz[0], 0.0, dxz[1])), 0.011, "holly_berry", u_segs=7, v_segs=4,
                    ))

        # Part 8 (top): Red hanging ribbon loop + pair of hanging antique gold bells
        if idx == 7:
            # Flat-backed hanging ribbon loop rising cleanly above top foliage arch
            loop_pts = [
                (-0.024, 0.026, ring_r + 0.048),
                (-0.028, 0.022, ring_r + 0.108),
                (-0.013, 0.020, ring_r + 0.140),
                ( 0.013, 0.020, ring_r + 0.140),
                ( 0.028, 0.022, ring_r + 0.108),
                ( 0.024, 0.026, ring_r + 0.048),
            ]
            c_objs.append(ce.make_tube_path(
                "WreathHangRibbon", loop_pts, [(0.005, 0.013)] * len(loop_pts), "red_velvet", segs=6, closed=False, cap_ends=True, smooth=True,
            ))
            # Small red ribbon tie knot holding the two bells beneath top arch
            bell_anchor = Vector((0.0, 0.082, ring_r - 0.038))
            c_objs.append(ce.make_sphere("BellTieKnot", bell_anchor, 0.016, "red_velvet", u_segs=8, v_segs=5))
            # Hanging cords & pair of tilted golden bells swinging gracefully inside the upper opening
            for bi, (bx, tilt_y) in enumerate(((-0.040, 0.28), (0.040, -0.28))):
                bell_top = Vector((bx, 0.085, ring_r - 0.088))
                c_objs.append(ce.make_tube_path(
                    f"BellCord_{bi}", [bell_anchor, bell_anchor.lerp(bell_top, 0.5) + Vector((0, 0.006, 0)), bell_top],
                    0.0042, "gold_metal", segs=5,
                ))
                c_objs.extend(make_bell(
                    f"WreathBell_{bi}", bell_top, (math.radians(8.0), tilt_y, 0.0), scale=1.05, mat_name="gold_metal",
                ))

        parts.append((pname, ITEM_LEAF, True, c_objs))

    stats = ce.export_sotfmesh("wreath", parts, check_ingredients={ITEM_STICK: 2, ITEM_LEAF: 8})
    ce.render_hero_preview("wreath", is_wall=True, azimuth_deg=-24.0, elev_deg=8.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 5. stocking (recipe 771060) — {415: 2} (2 parts, is_wall=True)
# ---------------------------------------------------------------------------

def _eval_stocking_spine(t: float) -> tuple[Vector, float, float]:
    """
    Smooth plush Christmas stocking centerline from top leg opening (t=0) down into curved foot & toe (t=1).
    Coordinate frame (wall prop, back flush at y=0, front -> +Y):
      Viewer looks from +Y: screen-LEFT = +X, screen-RIGHT = -X.
      Leg hangs vertically near x = +0.055, curves forward-right (-X, +Y) into plump toe at x = -0.155.
    Returns: (center_pos, rx_width_in_XZ_plane, ry_half_depth)
    """
    # Piecewise cubic / Hermite blended spine
    # Control knots: (t, x, y, z, rw, ry)
    knots = [
        (0.00,  0.058, 0.046,  0.175, 0.068, 0.043),  # top under cuff
        (0.22,  0.058, 0.047,  0.065, 0.066, 0.044),  # mid shaft
        (0.45,  0.056, 0.049, -0.055, 0.066, 0.046),  # lower ankle
        (0.62,  0.044, 0.052, -0.145, 0.074, 0.049),  # heel bend (plump)
        (0.76, -0.012, 0.055, -0.205, 0.069, 0.048),  # arch / instep
        (0.90, -0.088, 0.056, -0.218, 0.066, 0.046),  # forefoot
        (1.00, -0.142, 0.054, -0.212, 0.052, 0.038),  # start of toe dome
    ]
    # Catmull-Rom interpolation across knots
    def interp_catmull(vals, u):
        n = len(vals)
        # Find segment
        seg = 0
        for i in range(n - 1):
            if u <= knots[i + 1][0] or i == n - 2:
                seg = i
                break
        t0 = knots[seg][0]
        t1 = knots[seg + 1][0]
        s = max(0.0, min(1.0, (u - t0) / max(t1 - t0, 1e-6)))
        p0 = vals[max(seg - 1, 0)]
        p1 = vals[seg]
        p2 = vals[min(seg + 1, n - 1)]
        p3 = vals[min(seg + 2, n - 1)]
        s2 = s * s
        s3 = s2 * s
        return 0.5 * (
            (2.0 * p1)
            + (-p0 + p2) * s
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * s2
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * s3
        )

    xs = [k[1] for k in knots]
    ys = [k[2] for k in knots]
    zs = [k[3] for k in knots]
    rws = [k[4] for k in knots]
    rys = [k[5] for k in knots]
    return (
        Vector((interp_catmull(xs, t), interp_catmull(ys, t), interp_catmull(zs, t))),
        interp_catmull(rws, t),
        interp_catmull(rys, t),
    )


def make_stocking_loft_mesh(name: str, t_start: float, t_end: float, samples: int, segs: int,
                            radial_offset: float, mat_name: str, close_toe: bool = False,
                            cap_start: bool = False, cap_end: bool = False,
                            y_clamp_min: float = 0.002) -> bpy.types.Object:
    """Loft a smooth wall-hugging plush stocking surface along the spine."""
    bm = bmesh.new()
    rings = []
    ts = [t_start + (t_end - t_start) * (i / max(samples - 1, 1)) for i in range(samples)]

    for idx, t in enumerate(ts):
        p, rw, ry = _eval_stocking_spine(t)
        eps = 0.005
        p_prev, _, _ = _eval_stocking_spine(max(0.0, t - eps))
        p_next, _, _ = _eval_stocking_spine(min(1.0, t + eps))
        tang = (p_next - p_prev).normalized()
        # Keep depth axis aligned with world +Y so back stays cleanly flat against wall!
        front = Vector((0.0, 1.0, 0.0))
        side = front.cross(tang)
        if side.length < 1e-4:
            side = Vector((1.0, 0.0, 0.0))
        else:
            side.normalize()
        depth_ax = tang.cross(side).normalized()
        if depth_ax.y < 0:
            depth_ax = -depth_ax

        ring = []
        w_eff = rw + radial_offset
        d_eff = ry + radial_offset
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            ca = math.cos(a)
            sa = math.sin(a)
            # Softly flatten the back wall side (-depth_ax) while keeping front (+depth_ax) plump
            d_scale = d_eff * (0.86 if sa < 0 else 1.08)
            v = p + side * (ca * w_eff) + depth_ax * (sa * d_scale)
            if v.y < y_clamp_min:
                v.y = y_clamp_min
            ring.append(bm.verts.new(v))
        rings.append(ring)

    # Rounded hemispherical toe dome when close_toe=True
    if close_toe:
        p_end, rw_end, ry_end = _eval_stocking_spine(t_end)
        p_prev, _, _ = _eval_stocking_spine(max(0.0, t_end - 0.01))
        tang = (p_end - p_prev).normalized()
        front = Vector((0.0, 1.0, 0.0))
        side = front.cross(tang).normalized()
        depth_ax = tang.cross(side).normalized()
        if depth_ax.y < 0:
            depth_ax = -depth_ax
        dome_len = 0.044 + radial_offset
        dome_rings = 6
        for di in range(1, dome_rings + 1):
            phi = (math.pi * 0.5) * (di / dome_rings)
            cphi = math.cos(phi)
            sphi = math.sin(phi)
            center_d = p_end + tang * (sphi * dome_len)
            w_eff = (rw_end + radial_offset) * cphi
            d_eff = (ry_end + radial_offset) * cphi
            if di == dome_rings:
                tip_v = bm.verts.new(Vector((center_d.x, max(center_d.y, y_clamp_min), center_d.z)))
                last_ring = rings[-1]
                for s in range(segs):
                    ns = (s + 1) % segs
                    bm.faces.new((last_ring[s], last_ring[ns], tip_v))
            else:
                ring = []
                for s in range(segs):
                    a = 2.0 * math.pi * s / segs
                    ca, sa = math.cos(a), math.sin(a)
                    d_scale = d_eff * (0.86 if sa < 0 else 1.08)
                    v = center_d + side * (ca * w_eff) + depth_ax * (sa * d_scale)
                    if v.y < y_clamp_min:
                        v.y = y_clamp_min
                    ring.append(bm.verts.new(v))
                rings.append(ring)

    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))

    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end and not close_toe:
        bm.faces.new(rings[-1])

    return ce.make_mesh_obj(name, bm, mat_name, smooth=True, uv_scale=3.2)


def make_fur_cuff(name: str, center_x: float, y_center: float, z_bot: float, z_top: float,
                  rx: float, ry: float, mat_name: str = "fur_white") -> bpy.types.Object:
    """Thick plush scalloped white fleece fur cuff folded generously over top opening with hollow rolled rim."""
    bm = bmesh.new()
    segs = 28
    # Vertical rings from outer bottom scalloped edge -> plump mid cuff -> rolled top lip -> inner recessed pocket rim
    profile = [
        # (z_frac, r_scale_x, r_scale_y, scallop_amp)
        (0.00, 1.02, 1.04, 0.015),  # scalloped overhang bottom lip
        (0.18, 1.12, 1.18, 0.010),  # plush lower bulge
        (0.50, 1.16, 1.22, 0.005),  # thickest fluffy middle
        (0.82, 1.11, 1.16, 0.002),  # upper shoulder
        (1.00, 1.00, 1.02, 0.000),  # rolled top rim crest
        (0.95, 0.84, 0.80, 0.000),  # inner rim roll
        (0.76, 0.78, 0.72, 0.000),  # inner lining tuck
    ]
    rings = []
    for pi, (zf, sx, sy, sc_amp) in enumerate(profile):
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            ca, sa = math.cos(a), math.sin(a)
            # Soft plush scalloping around the bottom edge (8 soft fur puffs)
            scallop_z = -sc_amp * abs(math.sin(4.0 * a))
            puff_r = 1.0 + 0.045 * math.cos(8.0 * a) * (1.0 - zf * 0.6)
            x = center_x + ca * rx * sx * puff_r
            # Keep back gently flattened near wall (y >= 0.002) and front extra plush
            y_scale = sy * (0.76 if sa < 0 else 1.15)
            y = max(0.002, y_center + sa * ry * y_scale * puff_r)
            z = z_bot + zf * (z_top - z_bot) + scallop_z
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)

    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for s in range(segs):
            ns = (s + 1) % segs
            bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))

    # Close underside lip cleanly inward to shaft so no gap when viewed from below
    inner_bot = []
    for s in range(segs):
        a = 2.0 * math.pi * s / segs
        x = center_x + math.cos(a) * rx * 0.78
        y = max(0.004, y_center + math.sin(a) * ry * 0.72)
        inner_bot.append(bm.verts.new((x, y, z_bot + 0.014)))
    for s in range(segs):
        ns = (s + 1) % segs
        bm.faces.new((rings[0][s], inner_bot[s], inner_bot[ns], rings[0][ns]))

    return ce.make_mesh_obj(name, bm, mat_name, smooth=True, uv_scale=3.5)


def build_stocking() -> dict:
    ce.reset_scene()
    parts: list[tuple[str, int, bool, list[bpy.types.Object]]] = []

    # --- Cloth Part 1 (415): Sculpted red velvet stocking body + cream knit heel & toe + gold trim + crimson hanging loop ---
    body_objs: list[bpy.types.Object] = []

    # Main plush red velvet body lofted from top opening down to rounded closed toe
    body_objs.append(make_stocking_loft_mesh(
        "StockingRedBody", t_start=0.0, t_end=1.0, samples=24, segs=22,
        radial_offset=0.0, mat_name="red_velvet", close_toe=True, cap_start=False,
    ))
    # Dark interior pocket floor tucked safely inside cuff (y >= 0.012, zero back poke-through!)
    body_objs.append(ce.make_cylinder(
        "StockingInnerRecess", (0.058, 0.048, 0.168), (0.058, 0.048, 0.184),
        0.036, 0.036, "wood_dark", segs=14, cap=True, smooth=True,
    ))

    # Distinct cream knit toe cap wrapping the plump forefoot/toe dome cleanly (buttery smooth dome)
    body_objs.append(make_stocking_loft_mesh(
        "StockingToeCap", t_start=0.87, t_end=1.0, samples=8, segs=22,
        radial_offset=0.0038, mat_name="cream_knit", close_toe=True, cap_start=False,
    ))
    # Metallic gold knit stripe trim ringing the toe cap seam
    body_objs.append(make_stocking_loft_mesh(
        "StockingToeGoldTrim", t_start=0.845, t_end=0.878, samples=4, segs=22,
        radial_offset=0.0046, mat_name="gold_metal", close_toe=False,
    ))
    # Metallic gold knit decorative band tucked cleanly beneath the scalloped fur cuff edge (zero sliver!)
    body_objs.append(make_stocking_loft_mesh(
        "StockingLegGoldBand", t_start=0.085, t_end=0.175, samples=4, segs=22,
        radial_offset=0.0035, mat_name="gold_metal", close_toe=False,
    ))

    # Distinct sculpted cream knit heel patch hugging the outer back-left heel bulge (+X / -Z corner of heel)
    heel_patch = ce.make_sphere(
        "StockingHeelPatch", (0.068, 0.048, -0.180), 0.064, "cream_knit",
        u_segs=14, v_segs=10, scale_xyz=(0.94, 0.80, 1.05), rot_euler=(0.0, math.radians(-22.0), 0.0), smooth=True,
    )
    # Clamp back wall flush y >= 0.002 on heel patch
    for v in heel_patch.data.vertices:
        if v.co.y < 0.002:
            v.co.y = 0.002
    heel_patch.data.update()
    body_objs.append(heel_patch)

    # Curved crimson hanging loop attached at top-left (+X side, viewer's left!) rising to z ≈ +0.290
    loop_pts = [
        (0.118, 0.022, 0.210),
        (0.148, 0.018, 0.242),
        (0.158, 0.015, 0.274),
        (0.142, 0.014, 0.292),
        (0.118, 0.016, 0.282),
        (0.104, 0.020, 0.252),
        (0.106, 0.024, 0.215),
    ]
    body_objs.append(ce.make_tube_path(
        "StockingHangLoop", loop_pts, [(0.006, 0.010)] * len(loop_pts), "red_velvet", segs=7, closed=False, cap_ends=True, smooth=True,
    ))

    parts.append(("Cloth_01_StockingBody", ITEM_CLOTH, True, body_objs))

    # --- Cloth Part 2 (415): Plush scalloped white fleece fur cuff + pinned holly leaves, berries & gold jingle bell ---
    cuff_objs: list[bpy.types.Object] = [
        make_fur_cuff(
            "StockingFurCuff",
            center_x=0.058, y_center=0.048, z_bot=0.115, z_top=0.252,
            rx=0.074, ry=0.047, mat_name="fur_white",
        ),
    ]

    # Pinned festive holly accent sitting proudly on the curved front of the white fur cuff (centered at x=0.052)
    pin_pos = Vector((0.052, 0.114, 0.180))
    # 2 sculpted jagged green velvet holly leaves fanned crisply outward left & right tangentially to the cuff!
    # Left leaf extends toward +X (screen-left), angled slightly upward-left and curving slightly backward along cuff
    cuff_objs.append(make_holly_leaf(
        "CuffHollyLeafL", pin_pos + Vector((0.004, 0.001, 0.000)),
        (math.radians(-6.0), math.radians(-22.0), math.radians(-16.0)),
        length=0.066, width=0.036, mat_name="green_velvet",
    ))
    # Right leaf extends toward -X (screen-right), angled gently downward-right along front cuff
    cuff_objs.append(make_holly_leaf(
        "CuffHollyLeafR", pin_pos + Vector((-0.004, 0.001, -0.002)),
        (math.radians(8.0), math.radians(156.0), math.radians(16.0)),
        length=0.066, width=0.036, mat_name="green_velvet",
    ))
    # 3 glossy crimson berries right at the leaf junction
    for bi, off in enumerate((
        Vector((0.000, 0.009, 0.007)),
        Vector((-0.011, 0.007, -0.004)),
        Vector((0.011, 0.007, -0.003)),
    )):
        cuff_objs.append(ce.make_sphere(
            f"CuffHollyBerry_{bi}", pin_pos + off, 0.0098, "holly_berry", u_segs=8, v_segs=5,
        ))
    # Tiny shiny gold jingle bell dangling cleanly right below the berries
    bell_pos = pin_pos + Vector((0.000, 0.007, -0.028))
    cuff_objs.append(ce.make_cylinder("JingleCord", pin_pos + Vector((0.0, 0.005, -0.005)), bell_pos + Vector((0.0, 0.0, 0.012)), 0.0025, 0.0025, "gold_metal", segs=5))
    cuff_objs.append(ce.make_sphere("JingleBellBody", bell_pos, 0.0148, "gold_metal", u_segs=10, v_segs=6))
    cuff_objs.append(ce.make_cylinder("JingleBellBand", bell_pos + Vector((0.0, 0.0, -0.002)), bell_pos + Vector((0.0, 0.0, 0.002)), 0.0160, 0.0160, "brass_antique", segs=10))
    cuff_objs.append(ce.make_sphere("JingleBellSlot", bell_pos + Vector((0.0, 0.012, -0.007)), 0.0045, "iron_forged", u_segs=6, v_segs=4))

    parts.append(("Cloth_02_FurCuffAndHolly", ITEM_CLOTH, True, cuff_objs))

    stats = ce.export_sotfmesh("stocking", parts, check_ingredients={ITEM_CLOTH: 2})
    ce.render_hero_preview("stocking", is_wall=True, azimuth_deg=-24.0, elev_deg=6.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# Entrypoint
# ---------------------------------------------------------------------------

BUILDERS = {
    "small_tree": build_small_tree,
    "large_tree": build_large_tree,
    "string_lights": build_string_lights,
    "wreath": build_wreath,
    "stocking": build_stocking,
}


def main():
    args = []
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
    targets = [a for a in args if a in BUILDERS] if args else list(BUILDERS.keys())

    all_stats = {}
    for name in targets:
        print(f"=== Building {name} ===")
        all_stats[name] = BUILDERS[name]()
    print("BATCH_A_SUMMARY=" + json.dumps(all_stats))


if __name__ == "__main__":
    main()
