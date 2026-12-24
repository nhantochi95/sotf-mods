"""
Build, export (.sotfmesh.gz), and render studio previews for Batch B hero models
(characters & Santa's sleigh) of SotfDecor v0.2.0:
  1. snowman         (recipe 771070) — {476: 6, 392: 2, 415: 1} (9 parts)
  2. wooden_santa    (recipe 771090) — {78: 1, 415: 3}          (4 parts)
  3. wooden_reindeer (recipe 771120) — {78: 1, 392: 6}          (7 parts)
  4. santa_sled      (recipe 771130) — {395: 3, 403: 1}         (4 parts)

Blender coordinate convention:
  Z = up, +Y = front facing viewer, X = right.
  Floor props rest cleanly at z = 0.0, centered near x = 0, y = 0.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from common_export import (
    export_sotfmesh,
    make_box,
    make_cylinder,
    make_lathe,
    make_mesh_obj,
    make_pine_bough_cluster,
    make_sphere,
    make_star_3d,
    make_tube_path,
    render_hero_preview,
    reset_scene,
)


# ---------------------------------------------------------------------------
# Shared sculptural modeling helpers
# ---------------------------------------------------------------------------

def catmull_rom(points: list[tuple[float, float, float]], samples_per_seg: int = 3) -> list[Vector]:
    """Sample a smooth Catmull-Rom spline through 3D control points."""
    pts = [Vector(p) for p in points]
    if len(pts) < 2:
        return pts
    ext = [pts[0] + (pts[0] - pts[1])] + pts + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        for s in range(samples_per_seg):
            t = s / float(samples_per_seg)
            t2 = t * t
            t3 = t2 * t
            v = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(v)
    out.append(pts[-1].copy())
    return out


def interp_scalars(values: list[float], total_count: int) -> list[float]:
    """Linearly resample a list of control scalars onto total_count evenly spaced points."""
    if total_count <= 1:
        return [float(values[0])]
    n = len(values)
    out = []
    for i in range(total_count):
        u = (i / float(total_count - 1)) * (n - 1)
        idx = min(int(u), n - 2)
        f = u - idx
        out.append(values[idx] * (1.0 - f) + values[idx + 1] * f)
    return out


def make_chamfer_box(
    name: str,
    center,
    size,
    mat_name: str,
    rot_euler=(0, 0, 0),
    bevel: float = 0.005,
    smooth: bool = False,
    uv_scale: float = 1.6,
) -> bpy.types.Object:
    """Lightweight 1-segment chamfered box (crisp edges at ~44 tris instead of ~180)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=min(bevel, min(size) * 0.35),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )
    rot_m = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=bm.verts)
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_loft_sections(
    name: str,
    sections: list[list[Vector]],
    mat_name: str,
    cap_start: bool = True,
    cap_end: bool = True,
    smooth: bool = True,
    uv_scale: float = 1.8,
) -> bpy.types.Object:
    """Loft a closed manifold surface through ordered vertex rings of equal length."""
    bm = bmesh.new()
    rings = [[bm.verts.new(v) for v in sec] for sec in sections]
    segs = len(rings[0])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_ribbon_path(
    name: str,
    points: list[tuple[float, float, float]],
    widths,
    thicknesses,
    mat_name: str,
    up_hint=(0.0, 0.0, 1.0),
    bevel_ratio: float = 0.22,
    cap_ends: bool = True,
    smooth: bool = True,
    uv_scale: float = 2.0,
    chamfer: bool = True,
) -> bpy.types.Object:
    """
    Sweep a rectangular (4-pt) or chamfered (8-pt) strap cleanly along a 3D path.
    `widths` spans along `side = t x up_hint`, `thicknesses` spans along `norm = t x side`.
    """
    pts = [Vector(p) for p in points]
    n = len(pts)
    w_list = [float(widths)] * n if isinstance(widths, (int, float)) else interp_scalars([float(x) for x in widths], n)
    h_list = [float(thicknesses)] * n if isinstance(thicknesses, (int, float)) else interp_scalars([float(x) for x in thicknesses], n)
    hint = Vector(up_hint).normalized()

    if chamfer:
        b = max(0.05, min(0.45, bevel_ratio))
        prof = [
            (1.0 - b, 1.0), (1.0, 1.0 - b),
            (1.0, -1.0 + b), (1.0 - b, -1.0),
            (-1.0 + b, -1.0), (-1.0, -1.0 + b),
            (-1.0, 1.0 - b), (-1.0 + b, 1.0),
        ]
    else:
        prof = [(1.0, 1.0), (1.0, -1.0), (-1.0, -1.0), (-1.0, 1.0)]

    sections = []
    prev_side = None
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        if t.length < 1e-6:
            t = Vector((0, 1, 0))
        if prev_side is None:
            ref = hint if abs(t.dot(hint)) < 0.92 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            side = prev_side - t * prev_side.dot(t)
            if side.length < 1e-5:
                ref = hint if abs(t.dot(hint)) < 0.92 else Vector((1, 0, 0))
                side = t.cross(ref).normalized()
            else:
                side.normalize()
        prev_side = side
        norm = t.cross(side).normalized()
        hw, hh = w_list[i] * 0.5, h_list[i] * 0.5
        sections.append([p + side * (px * hw) + norm * (py * hh) for px, py in prof])

    return make_loft_sections(name, sections, mat_name, cap_start=cap_ends, cap_end=cap_ends, smooth=smooth, uv_scale=uv_scale)


def make_sculpted_snowball(
    name: str,
    center,
    radii,
    mat_name: str = "snow_frost",
    u_segs: int = 18,
    v_segs: int = 12,
    noise_amp: float = 0.04,
    seed: int = 0,
    flatten_min_z: float | None = None,
) -> bpy.types.Object:
    """Create a softly lumpy organic snowball, optionally flattened cleanly at flatten_min_z."""
    cx, cy, cz = center
    rx, ry, rz = radii
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    for v in bm.verts:
        p = v.co
        n1 = math.sin(p.x * 4.3 + seed) * math.cos(p.y * 3.9 - seed * 0.7) * math.sin(p.z * 3.7 + seed * 1.1)
        n2 = 0.45 * math.cos(p.x * 8.1 - seed * 1.4) * math.sin(p.y * 7.5 + seed * 0.5)
        disp = 1.0 + (n1 + n2) * noise_amp
        wx = cx + p.x * rx * disp
        wy = cy + p.y * ry * disp
        wz = cz + p.z * rz * disp
        if flatten_min_z is not None and wz < flatten_min_z:
            wz = flatten_min_z
        v.co = Vector((wx, wy, wz))
    return make_mesh_obj(name, bm, mat_name, smooth=True, uv_scale=1.6)


def make_faceted_coal(
    name: str,
    center,
    radius: float,
    mat_name: str = "coal_rock",
    seed: int = 0,
    scale_xyz=(1.0, 0.78, 1.0),
) -> bpy.types.Object:
    """Chunky faceted coal pebble with irregular crisp stone faces."""
    return make_sphere(
        name,
        center,
        radius,
        mat_name,
        u_segs=7,
        v_segs=5,
        scale_xyz=scale_xyz,
        rot_euler=(seed * 0.7, seed * 1.1, seed * 0.5),
        noise_amp=0.14,
        noise_seed=seed + 3,
        smooth=False,
        uv_scale=3.0,
    )


def make_holly_sprig(
    prefix: str,
    origin,
    forward_dir,
    up_dir=(0, 0, 1),
    scale: float = 1.0,
) -> list[bpy.types.Object]:
    """Create 3 crisp cupped holly leaves + 3 shiny red berries."""
    objs = []
    orig = Vector(origin)
    fwd = Vector(forward_dir).normalized()
    up = Vector(up_dir)
    side = fwd.cross(up)
    if side.length < 1e-4:
        side = fwd.cross(Vector((1, 0, 0)))
    side.normalize()
    loc_up = side.cross(fwd).normalized()

    leaf_specs = [
        (0.0, 0.15, 1.05),
        (-0.68, -0.05, 0.92),
        (0.68, -0.05, 0.92),
    ]
    for li, (yaw, pitch, sc) in enumerate(leaf_specs):
        l_dir = (side * math.sin(yaw) + loc_up * math.cos(yaw) + fwd * pitch).normalized()
        l_side = l_dir.cross(fwd).normalized()
        l_norm = l_side.cross(l_dir).normalized()
        L = 0.072 * scale * sc
        W = 0.027 * scale * sc
        T = 0.005 * scale * sc

        bm = bmesh.new()
        v_base = bm.verts.new(orig)
        v_tip = bm.verts.new(orig + l_dir * L + l_norm * (0.008 * scale))
        v_m1 = bm.verts.new(orig + l_dir * (L * 0.35) + l_norm * (0.004 * scale))
        v_m2 = bm.verts.new(orig + l_dir * (L * 0.68) + l_norm * (0.006 * scale))
        v_l1 = bm.verts.new(orig + l_dir * (L * 0.32) - l_side * W + l_norm * T)
        v_r1 = bm.verts.new(orig + l_dir * (L * 0.32) + l_side * W + l_norm * T)
        v_l2 = bm.verts.new(orig + l_dir * (L * 0.66) - l_side * (W * 0.85) + l_norm * T)
        v_r2 = bm.verts.new(orig + l_dir * (L * 0.66) + l_side * (W * 0.85) + l_norm * T)
        v_b1 = bm.verts.new(orig + l_dir * (L * 0.35) - l_norm * T)
        v_b2 = bm.verts.new(orig + l_dir * (L * 0.68) - l_norm * T)

        for f in (
            (v_base, v_r1, v_m1), (v_base, v_m1, v_l1),
            (v_m1, v_r1, v_r2), (v_m1, v_r2, v_m2),
            (v_m1, v_m2, v_l2), (v_m1, v_l2, v_l1),
            (v_m2, v_r2, v_tip), (v_m2, v_tip, v_l2),
            (v_base, v_b1, v_r1), (v_base, v_l1, v_b1),
            (v_b1, v_r2, v_r1), (v_b1, v_b2, v_r2),
            (v_b1, v_l1, v_l2), (v_b1, v_l2, v_b2),
            (v_b2, v_tip, v_r2), (v_b2, v_l2, v_tip),
        ):
            bm.faces.new(f)
        objs.append(make_mesh_obj(f"{prefix}_leaf_{li}", bm, "pine_needles", smooth=False, uv_scale=4.0))

    for bi, (sx, sy, sf) in enumerate(((0.0, 0.008, 0.015), (-0.015, -0.009, 0.013), (0.015, -0.009, 0.013))):
        bpos = orig + side * (sx * scale) + loc_up * (sy * scale) + fwd * (sf * scale)
        objs.append(make_sphere(f"{prefix}_berry_{bi}", bpos, 0.0125 * scale, "holly_berry", u_segs=8, v_segs=6))
    return objs


def make_jingle_bell(name: str, center, radius: float, mat_name: str = "gold_metal") -> list[bpy.types.Object]:
    """Classic festive jingle bell with top hanging loop and equator ridge."""
    cx, cy, cz = center
    prof = []
    segs_v = 8
    for i in range(segs_v + 1):
        t = i / float(segs_v)
        ang = -math.pi * 0.5 + t * math.pi
        r = math.cos(ang) * radius
        z = math.sin(ang) * radius
        if abs(t - 0.5) < 0.09:
            r *= 1.10
        prof.append((max(r, 0.002), z))
    bell = make_lathe(f"{name}_body", prof, mat_name, segs=14, offset=(cx, cy, cz))
    loop = make_tube_path(
        f"{name}_loop",
        [
            (cx - radius * 0.28, cy, cz + radius * 0.90),
            (cx - radius * 0.30, cy, cz + radius * 1.28),
            (cx, cy, cz + radius * 1.44),
            (cx + radius * 0.30, cy, cz + radius * 1.28),
            (cx + radius * 0.28, cy, cz + radius * 0.90),
        ],
        radius * 0.15,
        mat_name,
        segs=6,
    )
    return [bell, loop]


def make_christmas_bell(name: str, top_center, scale: float = 1.0, rot_euler=(0, 0, 0), mat_name: str = "gold_metal") -> list[bpy.types.Object]:
    """Flared traditional hanging Christmas bell with clapper."""
    prof = [
        (0.056 * scale, -0.095 * scale),
        (0.052 * scale, -0.084 * scale),
        (0.041 * scale, -0.062 * scale),
        (0.033 * scale, -0.032 * scale),
        (0.025 * scale, -0.008 * scale),
        (0.011 * scale, 0.004 * scale),
        (0.003 * scale, 0.008 * scale),
    ]
    body = make_lathe(f"{name}_bell", prof, mat_name, segs=12, offset=top_center, rot_euler=rot_euler, cap_bottom=True, cap_top=True)
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    clap_pos = Vector(top_center) + rot_m @ Vector((0.0, 0.0, -0.094 * scale))
    clapper = make_sphere(f"{name}_clapper", clap_pos, 0.013 * scale, "brass_antique", u_segs=7, v_segs=5)
    return [body, clapper]


def ellipsoid_front_y(cz: float, rx: float, ry: float, rz: float, x: float, z: float) -> float:
    """Exact +Y surface coordinate on an axis-aligned ellipsoid centered at (0, 0, cz)."""
    val = 1.0 - (x / rx) ** 2 - ((z - cz) / rz) ** 2
    return ry * math.sqrt(max(val, 0.02))


# ---------------------------------------------------------------------------
# 1. SNOWMAN (recipe 771070) — {476: 6, 392: 2, 415: 1} (9 parts)
# ---------------------------------------------------------------------------

def build_snowman():
    reset_scene()

    base_c, base_r = (0.0, 0.0, 0.305), (0.365, 0.355, 0.310)
    torso_c, torso_r = (0.0, 0.0, 0.765), (0.270, 0.260, 0.245)
    head_c, head_r = (0.0, 0.0, 1.135), (0.185, 0.180, 0.175)

    # Part 1 (476): Gently domed organic snow mound + large bottom snowball resting cleanly at z=0
    mound_bm = bmesh.new()
    mound_rings = 6
    mound_segs = 20
    ring_verts = []
    for k in range(mound_rings):
        t = k / float(mound_rings - 1)
        # Soft pillowy snowdrift dome curving smoothly into the ground
        r_base = 0.455 * math.cos(t * math.pi * 0.36)
        z_h = 0.145 * math.sin(t * math.pi * 0.5)
        ring = []
        for s in range(mound_segs):
            a = 2.0 * math.pi * s / mound_segs
            wobble = 1.0 + 0.055 * math.sin(a * 3.0 + 0.5) + 0.032 * math.cos(a * 5.0 - 0.8)
            r = r_base * wobble
            z = 0.0 if k == 0 else z_h * (1.0 + 0.07 * math.sin(a * 4.0 + k))
            ring.append(mound_bm.verts.new((math.cos(a) * r, math.sin(a) * r, max(0.0, z))))
        ring_verts.append(ring)
    for k in range(mound_rings - 1):
        for s in range(mound_segs):
            ns = (s + 1) % mound_segs
            mound_bm.faces.new((ring_verts[k][s], ring_verts[k][ns], ring_verts[k + 1][ns], ring_verts[k + 1][s]))
    mound_bm.faces.new(list(reversed(ring_verts[0])))
    mound_bm.faces.new(ring_verts[-1])
    snow_mound = make_mesh_obj("SnowMound", mound_bm, "snow_frost", smooth=True, uv_scale=1.5)
    base_ball = make_sculpted_snowball(
        "BaseSnowball", base_c, base_r, "snow_frost",
        u_segs=18, v_segs=12, noise_amp=0.04, seed=11, flatten_min_z=0.0,
    )
    part_base = [snow_mound, base_ball]

    # Part 2 (476): Sculpted middle torso snowball
    part_torso = [make_sculpted_snowball("TorsoSnowball", torso_c, torso_r, "snow_frost", u_segs=18, v_segs=11, noise_amp=0.04, seed=23)]

    # Part 3 (476): Sculpted head snowball
    part_head = [make_sculpted_snowball("HeadSnowball", head_c, head_r, "snow_frost", u_segs=16, v_segs=10, noise_amp=0.03, seed=37)]

    # Part 4 (476): 3 chunky faceted coal belly buttons on +Y torso front
    part_buttons = []
    for bi, (bx, bz, br) in enumerate(((0.0, 0.875, 0.029), (0.0, 0.765, 0.032), (0.0, 0.650, 0.031))):
        by = ellipsoid_front_y(torso_c[2], torso_r[0], torso_r[1], torso_r[2], bx, bz) + br * 0.35
        part_buttons.append(make_faceted_coal(f"CoalButton_{bi}", (bx, by, bz), br, seed=10 + bi * 5))

    # Part 5 (476): Coal pebble eyes + curved 5-pebble happy smile
    part_face_coal = []
    for ei, ex in enumerate((-0.064, 0.064)):
        ez = 1.182
        ey = ellipsoid_front_y(head_c[2], head_r[0], head_r[1], head_r[2], ex, ez) + 0.008
        part_face_coal.append(make_faceted_coal(f"CoalEye_{ei}", (ex, ey, ez), 0.0235, seed=40 + ei * 7, scale_xyz=(1.0, 0.72, 1.05)))

    for si, (sx, sz) in enumerate(((-0.070, 1.095), (-0.038, 1.074), (0.0, 1.066), (0.038, 1.074), (0.070, 1.095))):
        sy = ellipsoid_front_y(head_c[2], head_r[0], head_r[1], head_r[2], sx, sz) + 0.006
        part_face_coal.append(make_faceted_coal(f"CoalSmile_{si}", (sx, sy, sz), 0.0155, seed=60 + si * 3, scale_xyz=(1.0, 0.75, 0.95)))

    # Part 6 (476): Ribbed tapered orange carrot nose pointing forward +Y with cheerful upward tilt
    carrot_prof = []
    carrot_len = 0.185
    for k in range(11):
        t = k / 10.0
        z_local = t * carrot_len
        r_base = 0.030 * ((1.0 - t) ** 0.76) + 0.0035
        rib = 1.0 + 0.075 * math.sin(t * math.pi * 9.0) * (1.0 - 0.45 * t)
        carrot_prof.append((r_base * rib, z_local))
    part_carrot = [make_lathe(
        "CarrotNose",
        carrot_prof,
        "carrot_orange",
        segs=12,
        offset=(0.0, 0.152, 1.132),
        rot_euler=(-math.radians(82.0), 0.0, math.radians(3.0)),
        cap_bottom=True,
        cap_top=True,
        smooth=True,
        uv_scale=4.0,
    )]

    # Part 7 & 8 (392): Sturdy gnarled wooden branch arms with 3 twig fingers + elbow sprout
    def build_branch_arm(side_sign: float, prefix: str, wave_lift: float) -> list[bpy.types.Object]:
        s = side_sign
        main_ctrl = [
            (s * 0.20, 0.00, 0.85),
            (s * 0.34, 0.03, 0.87 + wave_lift * 0.25),
            (s * 0.46, 0.07, 0.95 + wave_lift * 0.60),
            (s * 0.56, 0.11, 1.01 + wave_lift * 1.00),
        ]
        main_pts = catmull_rom(main_ctrl, samples_per_seg=2)
        main_r = interp_scalars([0.028, 0.022, 0.017, 0.013], len(main_pts))
        objs = [make_tube_path(f"{prefix}_main", main_pts, main_r, "wood_bark", segs=7, uv_scale=3.0)]

        wrist = main_pts[-1]
        elbow = main_pts[len(main_pts) // 2]
        twig_ends = [
            wrist + Vector((s * 0.098, 0.025, 0.072 + wave_lift * 0.15)),
            wrist + Vector((s * 0.112, 0.045, 0.008)),
            wrist + Vector((s * 0.072, 0.055, -0.048)),
        ]
        for ti, tend in enumerate(twig_ends):
            mid = wrist.lerp(tend, 0.5) + Vector((0.0, 0.012, 0.014 * (1 - ti)))
            objs.append(make_tube_path(f"{prefix}_twig_{ti}", [wrist, mid, tend], [0.0115, 0.0078, 0.004], "wood_bark", segs=6, uv_scale=3.5))

        bud_end = elbow + Vector((s * 0.058, -0.02, 0.070))
        objs.append(make_tube_path(f"{prefix}_bud", [elbow, elbow.lerp(bud_end, 0.55) + Vector((0, 0, 0.012)), bud_end], [0.0115, 0.007, 0.0035], "wood_bark", segs=6))
        return objs

    part_arm_left = build_branch_arm(1.0, "ArmLeft", wave_lift=0.02)
    part_arm_right = build_branch_arm(-1.0, "ArmRight", wave_lift=0.11)

    # Part 9 (415): Cozy wrapped crimson knit scarf with visible cream stripes + tassels + tilted top hat + holly
    part_cloth = []

    neck_pts = []
    neck_r = []
    n_neck = 22
    for i in range(n_neck):
        a = 2.0 * math.pi * i / n_neck
        rx_n = 0.178 + 0.009 * math.sin(a * 2.0 + 0.4)
        ry_n = 0.174 + 0.007 * math.cos(a * 3.0)
        z_n = 0.982 + 0.011 * math.sin(a + 0.6)
        neck_pts.append((math.cos(a) * rx_n, math.sin(a) * ry_n, z_n))
        neck_r.append((0.044 + 0.004 * math.sin(a * 3.0), 0.040))
    part_cloth.append(make_tube_path("ScarfCollar", neck_pts, neck_r, "red_velvet", segs=10, closed=True, uv_scale=3.2))

    # Crisp visible cream-knit accent stripe wrapping prominently along the outside of the scarf collar
    stripe_pts = [(p[0] * 1.24, p[1] * 1.24, p[2] - 0.002) for p in neck_pts]
    part_cloth.append(make_tube_path("ScarfCollarCreamStripe", stripe_pts, [(0.013, 0.016)] * len(stripe_pts), "cream_knit", segs=7, closed=True, uv_scale=4.0))

    # Plump scarf front knot shifted slightly to +X so coal buttons stay super clear
    knot_pos = Vector((0.105, 0.192, 0.952))
    part_cloth.append(make_sphere("ScarfKnot", knot_pos, 0.047, "red_velvet", u_segs=10, v_segs=8, scale_xyz=(1.15, 0.85, 0.95), noise_amp=0.05, noise_seed=4))

    # Flowing draped scarf tail 1 (longer, with cream knit band & 4 tassels)
    t1_pts = catmull_rom([
        (0.105, 0.195, 0.940),
        (0.148, 0.252, 0.840),
        (0.170, 0.258, 0.725),
        (0.188, 0.242, 0.615),
    ], samples_per_seg=3)
    part_cloth.append(make_ribbon_path("ScarfTailLong", t1_pts, [0.068, 0.084, 0.094, 0.100], [0.024, 0.022, 0.020, 0.018], "red_velvet", up_hint=(0, 1, 0), chamfer=False, uv_scale=3.2))
    part_cloth.append(make_ribbon_path("ScarfTailLongStripe", t1_pts[-3:], [0.102, 0.104, 0.106], [0.025, 0.025, 0.025], "cream_knit", up_hint=(0, 1, 0), chamfer=False, uv_scale=4.0))
    end1 = t1_pts[-1]
    for fi in range(4):
        fx = -0.034 + fi * 0.0225
        p0 = end1 + Vector((fx, 0.0, 0.002))
        part_cloth.append(make_cylinder(f"Tassel1_{fi}", p0, p0 + Vector((fx * 0.15, 0.006, -0.044)), 0.0055, 0.004, "cream_knit", segs=5))

    # Flowing draped scarf tail 2 (shorter, with cream knit band & 4 tassels)
    t2_pts = catmull_rom([
        (0.118, 0.182, 0.945),
        (0.192, 0.228, 0.875),
        (0.248, 0.232, 0.790),
        (0.288, 0.215, 0.715),
    ], samples_per_seg=2)
    part_cloth.append(make_ribbon_path("ScarfTailShort", t2_pts, [0.060, 0.072, 0.082, 0.088], [0.022, 0.020, 0.018, 0.016], "red_velvet", up_hint=(0.3, 1, 0), chamfer=False, uv_scale=3.2))
    part_cloth.append(make_ribbon_path("ScarfTailShortStripe", t2_pts[-2:], [0.088, 0.092], [0.023, 0.023], "cream_knit", up_hint=(0.3, 1, 0), chamfer=False, uv_scale=4.0))
    end2 = t2_pts[-1]
    for fi in range(4):
        fx = -0.030 + fi * 0.020
        p0 = end2 + Vector((fx * 0.85, -fx * 0.35, 0.002))
        part_cloth.append(make_cylinder(f"Tassel2_{fi}", p0, p0 + Vector((0.008, 0.004, -0.040)), 0.005, 0.0038, "cream_knit", segs=5))

    # Dapper slightly tilted black top hat with crimson hatband & holly sprig
    hat_offset = Vector((-0.018, -0.012, 1.268))
    hat_rot = (-math.radians(8.0), -math.radians(10.0), math.radians(6.0))
    hat_m = Matrix.Translation(hat_offset) @ Euler(hat_rot, "XYZ").to_matrix().to_4x4()

    brim_prof = [
        (0.115, 0.000), (0.165, -0.004), (0.212, 0.004), (0.232, 0.020),
        (0.228, 0.030), (0.205, 0.020), (0.145, 0.016), (0.128, 0.022),
    ]
    part_cloth.append(make_lathe("TopHatBrim", brim_prof, "leather_black", segs=20, offset=hat_offset, rot_euler=hat_rot))

    crown_prof = [
        (0.130, 0.015), (0.126, 0.070), (0.130, 0.145),
        (0.140, 0.225), (0.146, 0.280), (0.140, 0.296), (0.004, 0.296),
    ]
    part_cloth.append(make_lathe("TopHatCrown", crown_prof, "leather_black", segs=20, offset=hat_offset, rot_euler=hat_rot))
    part_cloth.append(make_lathe("TopHatBand", [(0.134, 0.018), (0.132, 0.072)], "red_velvet", segs=20, offset=hat_offset, rot_euler=hat_rot))

    holly_world = hat_m @ Vector((-0.078, 0.112, 0.048))
    holly_fwd = (hat_m.to_3x3() @ Vector((-0.55, 0.85, 0.10))).normalized()
    holly_up = (hat_m.to_3x3() @ Vector((0.0, 0.0, 1.0))).normalized()
    part_cloth.extend(make_holly_sprig("HatHolly", holly_world, holly_fwd, holly_up, scale=1.22))

    parts = [
        ("SnowBaseMound", 476, True, part_base),
        ("SnowTorso", 476, True, part_torso),
        ("SnowHead", 476, True, part_head),
        ("CoalButtons", 476, True, part_buttons),
        ("CoalFace", 476, True, part_face_coal),
        ("CarrotNose", 476, True, part_carrot),
        ("BranchArmLeft", 392, True, part_arm_left),
        ("BranchArmRight", 392, True, part_arm_right),
        ("ScarfAndTopHat", 415, True, part_cloth),
    ]
    stats = export_sotfmesh("snowman", parts, check_ingredients={476: 6, 392: 2, 415: 1})
    render_hero_preview("snowman", is_wall=False, azimuth_deg=-26.0, elev_deg=15.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 2. WOODEN SANTA (recipe 771090) — {78: 1, 415: 3} (4 parts)
# ---------------------------------------------------------------------------

def build_wooden_santa():
    reset_scene()

    # ---------------- PART 1 (78 - Log): Pedestal, Sturdy Boots, Core, Warm Carved Face, Hands ----------------
    part_log = []

    # Beveled cedar stump pedestal (bark outer ring + carved wood top, grounded at z=0.000)
    bm_stump = bmesh.new()
    s_segs = 18
    s_rings = []
    for zi, (z, r_base) in enumerate(((0.000, 0.325), (0.028, 0.332), (0.076, 0.322), (0.096, 0.304))):
        ring = []
        for i in range(s_segs):
            a = 2.0 * math.pi * i / s_segs
            r = r_base * (1.0 + 0.026 * math.sin(a * 7.0 + 0.3) + 0.016 * math.cos(a * 11.0 - zi * 0.4))
            ring.append(bm_stump.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
        s_rings.append(ring)
    for k in range(len(s_rings) - 1):
        for i in range(s_segs):
            ni = (i + 1) % s_segs
            bm_stump.faces.new((s_rings[k][i], s_rings[k][ni], s_rings[k + 1][ni], s_rings[k + 1][i]))
    bm_stump.faces.new(list(reversed(s_rings[0])))
    bm_stump.faces.new(s_rings[-1])
    part_log.append(make_mesh_obj("PedestalBark", bm_stump, "wood_bark", smooth=False, uv_scale=2.0))
    part_log.append(make_cylinder("PedestalTop", (0, 0, 0.090), (0, 0, 0.102), 0.292, 0.286, "wood_carved", segs=18, smooth=True, uv_scale=1.8))

    # Sturdy carved dark boots clearly protruding out from beneath the raised fur coat hem!
    for bi, sx in enumerate((-1.0, 1.0)):
        bx = sx * 0.115
        yaw = sx * math.radians(-14.0)
        part_log.append(make_cylinder(f"BootShaft_{bi}", (bx, 0.00, 0.12), (bx, 0.00, 0.31), 0.072, 0.068, "leather_black", segs=10))
        part_log.append(make_sphere(f"BootFoot_{bi}", (bx, 0.088, 0.150), 0.076, "leather_black", u_segs=10, v_segs=7, scale_xyz=(0.98, 1.65, 0.72), rot_euler=(0, 0, yaw)))
        # Rounded sculpted boot sole hugging the toe curve cleanly
        part_log.append(make_sphere(f"BootSole_{bi}", (bx, 0.085, 0.110), 0.078, "wood_dark", u_segs=12, v_segs=5, scale_xyz=(1.02, 1.72, 0.22), rot_euler=(0, 0, yaw), smooth=False))

    # Solid carved wooden inner core connecting legs -> torso -> head
    part_log.append(make_cylinder("InnerWoodCore", (0, 0, 0.25), (0, 0, 1.02), 0.172, 0.105, "wood_carved", segs=12))

    # Sculpted warm wooden head & jolly friendly face (z ~ 1.08)
    part_log.append(make_sphere("SantaHead", (0.0, 0.015, 1.078), 0.128, "skin_wood", u_segs=14, v_segs=10, scale_xyz=(0.96, 1.02, 1.06), noise_amp=0.015, noise_seed=5))
    for ci, sx in enumerate((-1.0, 1.0)):
        part_log.append(make_sphere(f"SantaCheek_{ci}", (sx * 0.064, 0.114, 1.066), 0.036, "skin_wood", u_segs=8, v_segs=6, scale_xyz=(1.1, 0.85, 0.9)))
    # Rosy round nose tucked cleanly above mustache
    part_log.append(make_sphere("SantaNose", (0.0, 0.148, 1.074), 0.0265, "red_paint", u_segs=10, v_segs=7, scale_xyz=(1.08, 1.0, 0.92)))
    # Cheerful dark twinkling eyes
    for ei, sx in enumerate((-1.0, 1.0)):
        part_log.append(make_sphere(f"SantaEye_{ei}", (sx * 0.046, 0.130, 1.112), 0.015, "coal_rock", u_segs=7, v_segs=5, scale_xyz=(1.0, 0.72, 1.08)))
    # Warm jolly arched white eyebrows (lifted cheerfully in center/middle — NOT angry!)
    for bi, sx in enumerate((-1.0, 1.0)):
        eb_pts = [
            (sx * 0.018, 0.135, 1.142),
            (sx * 0.048, 0.132, 1.149),
            (sx * 0.080, 0.112, 1.132),
        ]
        part_log.append(make_tube_path(f"SantaEyebrow_{bi}", eb_pts, [0.011, 0.015, 0.009], "fur_white", segs=6))

    # Gloved wooden hands (leather_black)
    rhand_c = Vector((0.205, 0.142, 0.910))
    part_log.append(make_sphere("HandRightMitten", rhand_c, 0.052, "leather_black", u_segs=9, v_segs=7, scale_xyz=(0.95, 1.15, 0.92), rot_euler=(0.3, -0.2, 0.2)))
    part_log.append(make_sphere("HandRightThumb", rhand_c + Vector((-0.035, 0.015, 0.022)), 0.024, "leather_black", u_segs=6, v_segs=5, scale_xyz=(0.8, 1.2, 0.9)))

    lhand_c = Vector((-0.185, 0.215, 0.655))
    part_log.append(make_sphere("HandLeftMitten", lhand_c, 0.052, "leather_black", u_segs=9, v_segs=7, scale_xyz=(1.05, 1.12, 0.88), rot_euler=(-0.2, 0.2, -0.5)))
    part_log.append(make_sphere("HandLeftThumb", lhand_c + Vector((0.035, 0.012, 0.024)), 0.023, "leather_black", u_segs=6, v_segs=5, scale_xyz=(0.8, 1.15, 0.9)))

    # ---------------- PART 2 (415 - Cloth 1): Flared Red Coat, Fur Trim, Belt & Brass Buckle ----------------
    part_coat = []

    # Sculpted flared winter coat (hem lifted subtly to z=0.270 so sturdy carved boots read cleanly underneath!)
    coat_levels = [
        (0.270, 0.302, 0.270, 0.005, 0.013),
        (0.355, 0.282, 0.258, 0.010, 0.010),
        (0.465, 0.262, 0.248, 0.018, 0.007),
        (0.555, 0.254, 0.244, 0.022, 0.004),
        (0.605, 0.240, 0.236, 0.022, 0.003),  # belt cinch
        (0.675, 0.256, 0.244, 0.020, 0.004),
        (0.790, 0.258, 0.220, 0.012, 0.004),
        (0.895, 0.236, 0.186, 0.005, 0.003),
        (0.960, 0.165, 0.150, 0.005, 0.000),
        (0.995, 0.125, 0.120, 0.008, 0.000),
    ]
    c_segs = 18
    coat_sections = []
    for z, rx, ry, y_sh, f_amp in coat_levels:
        ring = []
        for i in range(c_segs):
            a = 2.0 * math.pi * i / c_segs
            fold = 1.0 + f_amp * math.cos(a * 8.0) / max(rx, 0.1)
            ring.append(Vector((math.cos(a) * rx * fold, y_sh + math.sin(a) * ry * fold, z)))
        coat_sections.append(ring)
    part_coat.append(make_loft_sections("SantaCoatBody", coat_sections, "red_velvet", smooth=True, uv_scale=2.2))

    # Seamlessly integrated curved coat sleeves (starting cleanly inside the sloped shoulder contour!)
    r_sleeve_pts = catmull_rom([
        (0.160, -0.01, 0.875),
        (0.265, 0.02, 0.840),
        (0.282, 0.08, 0.805),
        (0.228, 0.13, 0.882),
    ], samples_per_seg=2)
    part_coat.append(make_tube_path("SleeveRight", r_sleeve_pts, interp_scalars([0.082, 0.072, 0.066, 0.060], len(r_sleeve_pts)), "red_velvet", segs=9, uv_scale=2.6))

    l_sleeve_pts = catmull_rom([
        (-0.160, -0.01, 0.875),
        (-0.272, 0.02, 0.815),
        (-0.282, 0.11, 0.708),
        (-0.215, 0.18, 0.665),
    ], samples_per_seg=2)
    part_coat.append(make_tube_path("SleeveLeft", l_sleeve_pts, interp_scalars([0.082, 0.072, 0.066, 0.060], len(l_sleeve_pts)), "red_velvet", segs=9, uv_scale=2.6))

    # Smooth rounded shoulder caps so sleeves transition organically into the torso
    for si, sx in enumerate((-1.0, 1.0)):
        part_coat.append(make_sphere(f"ShoulderCap_{si}", (sx * 0.195, 0.0, 0.865), 0.086, "red_velvet", u_segs=9, v_segs=6, scale_xyz=(1.05, 0.95, 0.92)))

    # Fluffy white fur hem around bottom of coat (z ~ 0.27)
    hem_pts, hem_r = [], []
    for i in range(18):
        a = 2.0 * math.pi * i / 18
        hem_pts.append((math.cos(a) * 0.305, 0.005 + math.sin(a) * 0.273, 0.272 + 0.005 * math.sin(a * 6.0)))
        hem_r.append((0.036 + 0.004 * math.cos(a * 9.0), 0.038))
    part_coat.append(make_tube_path("CoatFurHem", hem_pts, hem_r, "fur_white", segs=7, closed=True, uv_scale=3.0))

    # Vertical front center fur placket (recesses slightly at z=0.605 so leather belt & gold buckle sit crisply ON TOP!)
    placket_pts = [
        (0.0, 0.278, 0.275),
        (0.0, 0.268, 0.375),
        (0.0, 0.264, 0.480),
        (0.0, 0.250, 0.605),
        (0.0, 0.260, 0.700),
        (0.0, 0.228, 0.820),
        (0.0, 0.184, 0.920),
    ]
    part_coat.append(make_tube_path("CoatFurPlacket", placket_pts, [(0.040, 0.022)] * len(placket_pts), "fur_white", segs=7, uv_scale=3.0))

    # Fluffy fur sleeve cuffs
    for ci, (p_end, p_prev) in enumerate([(r_sleeve_pts[-1], r_sleeve_pts[-2]), (l_sleeve_pts[-1], l_sleeve_pts[-2])]):
        axis = (p_end - p_prev).normalized()
        ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
        u_v = axis.cross(ref).normalized()
        v_v = axis.cross(u_v).normalized()
        cuff_pts = [p_end + (u_v * math.cos(2 * math.pi * k / 10) + v_v * math.sin(2 * math.pi * k / 10)) * 0.060 for k in range(10)]
        part_coat.append(make_tube_path(f"FurCuff_{ci}", cuff_pts, 0.025, "fur_white", segs=6, closed=True, uv_scale=3.2))

    # Wide cinched black leather belt wrapping crisply OVER the fur placket
    belt_pts = [(math.cos(2 * math.pi * i / 18) * 0.256, 0.022 + math.sin(2 * math.pi * i / 18) * 0.254, 0.605) for i in range(18)]
    part_coat.append(make_tube_path("SantaBelt", belt_pts, [(0.019, 0.047)] * len(belt_pts), "leather_black", segs=6, closed=True, uv_scale=2.5))

    # Chunky gleaming beveled brass/gold open-frame belt buckle centered on front (+Y)
    by, bz = 0.288, 0.605
    bw, bh, bt, bd = 0.116, 0.104, 0.020, 0.024
    part_coat.append(make_chamfer_box("BuckleTop", (0.0, by, bz + bh * 0.5 - bt * 0.5), (bw, bd, bt), "gold_metal", bevel=0.004, smooth=True))
    part_coat.append(make_chamfer_box("BuckleBot", (0.0, by, bz - bh * 0.5 + bt * 0.5), (bw, bd, bt), "gold_metal", bevel=0.004, smooth=True))
    part_coat.append(make_chamfer_box("BuckleL", (-bw * 0.5 + bt * 0.5, by, bz), (bt, bd, bh), "gold_metal", bevel=0.004, smooth=True))
    part_coat.append(make_chamfer_box("BuckleR", (bw * 0.5 - bt * 0.5, by, bz), (bt, bd, bh), "gold_metal", bevel=0.004, smooth=True))
    part_coat.append(make_cylinder("BuckleProng", (-bw * 0.42, by + 0.005, bz), (0.026, by + 0.005, bz), 0.006, 0.005, "gold_metal", segs=6))
    part_coat.append(make_chamfer_box("BeltKeeper", (-0.095, by - 0.016, bz), (0.020, 0.028, 0.096), "gold_metal", rot_euler=(0, 0, -0.36), bevel=0.003, smooth=True))

    # ---------------- PART 3 (415 - Cloth 2): Sculpted Layered Beard, Mustache & Drooping Santa Hat ----------------
    part_beard_hat = []

    # Soft full beard core volume
    beard_core_pts = [
        (0.0, 0.105, 1.035), (0.0, 0.175, 0.955),
        (0.0, 0.228, 0.850), (0.0, 0.242, 0.745), (0.0, 0.225, 0.678),
    ]
    beard_core_r = [(0.125, 0.068), (0.145, 0.075), (0.128, 0.068), (0.088, 0.052), (0.036, 0.028)]
    part_beard_hat.append(make_tube_path("BeardCore", beard_core_pts, beard_core_r, "fur_white", segs=10, uv_scale=2.8))

    # 7 lush sculpted overlapping curved beard locks (bold artisan woodcarving flow!)
    lock_specs = [
        (0.000,  0.006, 0.282, 0.650, 0.048, -0.012),
        (-0.055, -0.058, 0.274, 0.688, 0.044, -0.014),
        (0.055,  0.058, 0.274, 0.688, 0.044,  0.014),
        (-0.104, -0.118, 0.242, 0.748, 0.040, -0.010),
        (0.104,  0.118, 0.242, 0.748, 0.040,  0.010),
        (-0.132, -0.144, 0.155, 0.845, 0.035, -0.004),
        (0.132,  0.144, 0.155, 0.845, 0.035,  0.004),
    ]
    for li, (xs, xe, ym, ze, rt, wx) in enumerate(lock_specs):
        l_pts = catmull_rom([
            (xs, 0.125 if abs(xs) < 0.11 else 0.08, 1.030),
            (xs + wx, ym * 0.92, 0.920),
            (xe - wx * 0.6, ym, (0.920 + ze) * 0.5),
            (xe, ym - 0.025, ze),
        ], samples_per_seg=2)
        part_beard_hat.append(make_tube_path(f"BeardLock_{li}", l_pts, interp_scalars([rt, rt * 0.95, rt * 0.68, 0.010], len(l_pts)), "fur_white", segs=6, uv_scale=3.2))

    # Back-of-head hair curls tucking under hat brim
    hair_pts = [
        (math.cos(math.radians(155 + i * 28.0)) * 0.128, 0.01 + math.sin(math.radians(155 + i * 28.0)) * 0.128, 1.038 + 0.010 * math.sin(i * 1.4))
        for i in range(9)
    ]
    part_beard_hat.append(make_tube_path("BackHair", hair_pts, 0.042, "fur_white", segs=6, uv_scale=3.0))

    # Big curving twin mustache wings right beneath rosy nose
    for mi, sx in enumerate((-1.0, 1.0)):
        m_pts = catmull_rom([
            (sx * 0.006, 0.155, 1.046),
            (sx * 0.045, 0.168, 1.042),
            (sx * 0.088, 0.158, 1.026),
            (sx * 0.118, 0.136, 1.044),
        ], samples_per_seg=2)
        part_beard_hat.append(make_tube_path(f"Mustache_{mi}", m_pts, interp_scalars([0.023, 0.030, 0.022, 0.008], len(m_pts)), "fur_white", segs=6, uv_scale=3.2))

    # Iconic bent/drooping red Santa hat (peaks gracefully at ~1.50m!)
    hat_pts = catmull_rom([
        (0.000, 0.008, 1.135),
        (-0.005, -0.010, 1.255),
        (-0.028, -0.030, 1.385),
        (-0.105, -0.042, 1.448),
        (-0.205, -0.028, 1.375),
        (-0.258, -0.008, 1.245),
    ], samples_per_seg=2)
    part_beard_hat.append(make_tube_path("SantaHatTube", hat_pts, interp_scalars([0.138, 0.126, 0.102, 0.072, 0.042, 0.018], len(hat_pts)), "red_velvet", segs=12, uv_scale=2.5))

    # Fluffy white fur hat brim
    brim_pts, brim_r = [], []
    for i in range(18):
        a = 2.0 * math.pi * i / 18
        brim_pts.append((math.cos(a) * 0.136, 0.010 + math.sin(a) * 0.142, 1.160 + 0.022 * math.sin(a)))
        brim_r.append(0.036 + 0.004 * math.sin(a * 7.0))
    part_beard_hat.append(make_tube_path("HatFurBrim", brim_pts, brim_r, "fur_white", segs=7, closed=True, uv_scale=3.0))

    # Bouncing round fluffy white pom-pom
    part_beard_hat.append(make_sphere("HatPomPom", hat_pts[-1] + Vector((-0.010, 0.005, -0.032)), 0.052, "fur_white", u_segs=10, v_segs=7, noise_amp=0.10, noise_seed=9))

    # ---------------- PART 4 (415 - Cloth 3): Plump Burlap Gift Sack, Hemp Rope & Peeking Wrapped Gift ----------------
    part_sack = []

    # Positioned slightly prouder over right shoulder (+X) so sack & peeking green/gold gift read unmistakably in 3/4 view!
    sack_origin = Vector((0.300, -0.095, 0.785))
    sack_rot = Euler((math.radians(-18.0), math.radians(-24.0), math.radians(18.0)), "XYZ").to_matrix().to_4x4()
    sack_m = Matrix.Translation(sack_origin) @ sack_rot

    sack_levels = [
        (-0.215, 0.052, 0.00),
        (-0.180, 0.152, 0.04),
        (-0.095, 0.205, 0.05),
        (0.015,  0.212, 0.06),
        (0.115,  0.178, 0.07),
        (0.200,  0.114, 0.08),
        (0.252,  0.068, 0.07),  # cinched rope neck
        (0.312,  0.116, 0.11),  # ruffled open burlap collar
        (0.345,  0.130, 0.12),
    ]
    sk_segs = 14
    sack_sections = []
    for zl, rl, camp in sack_levels:
        ring = [
            sack_m @ Vector((math.cos(2 * math.pi * i / sk_segs) * rl * (1.0 + camp * math.sin(2 * math.pi * i / sk_segs * 6.0 + zl * 5.0)),
                             math.sin(2 * math.pi * i / sk_segs) * rl * (1.0 + camp * math.sin(2 * math.pi * i / sk_segs * 6.0 + zl * 5.0)),
                             zl))
            for i in range(sk_segs)
        ]
        sack_sections.append(ring)
    part_sack.append(make_loft_sections("BurlapSack", sack_sections, "burlap", smooth=True, uv_scale=2.4))

    # Hemp rope cinch coils + shoulder strap right into Santa's gloved right hand
    for ri, z_off in enumerate((0.240, 0.260)):
        rc_pts = [sack_m @ Vector((math.cos(2 * math.pi * i / 10) * 0.078, math.sin(2 * math.pi * i / 10) * 0.078, z_off)) for i in range(10)]
        part_sack.append(make_tube_path(f"SackRopeCinch_{ri}", rc_pts, 0.012, "rope_hemp", segs=5, closed=True, uv_scale=4.0))

    strap_pts = catmull_rom([
        sack_m @ Vector((0.0, 0.06, 0.248)),
        Vector((0.255, 0.04, 0.99)),
        rhand_c + Vector((0.0, 0.01, 0.01)),
        Vector((0.185, 0.14, 0.84)),
    ], samples_per_seg=2)
    part_sack.append(make_tube_path("SackShoulderStrap", strap_pts, 0.014, "rope_hemp", segs=6, uv_scale=4.0))

    # Peeking wrapped green velvet & gleaming gold ribbon gift box popping proudly out of the ruffled sack!
    gift_center = sack_m @ Vector((0.025, 0.015, 0.412))
    gift_rot_e = Euler((math.radians(-12.0), math.radians(-28.0), math.radians(26.0)), "XYZ")
    gift_rot_m = gift_rot_e.to_matrix()
    part_sack.append(make_chamfer_box("PeekingGiftBox", gift_center, (0.136, 0.136, 0.130), "green_velvet", rot_euler=gift_rot_e, bevel=0.006, uv_scale=3.0))
    part_sack.append(make_chamfer_box("GiftRibbonX", gift_center, (0.142, 0.026, 0.136), "gold_metal", rot_euler=gift_rot_e, bevel=0.002, smooth=True))
    part_sack.append(make_chamfer_box("GiftRibbonY", gift_center, (0.026, 0.142, 0.136), "gold_metal", rot_euler=gift_rot_e, bevel=0.002, smooth=True))
    bow_top = gift_center + gift_rot_m @ Vector((0, 0, 0.072))
    part_sack.append(make_sphere("GiftBowKnot", bow_top, 0.019, "gold_metal", u_segs=6, v_segs=4))
    for bi, (dx, dy) in enumerate(((-0.034, 0.0), (0.034, 0.0), (0.0, -0.034), (0.0, 0.034))):
        lp = bow_top + gift_rot_m @ Vector((dx, dy, 0.011))
        part_sack.append(make_sphere(f"GiftBowLoop_{bi}", lp, 0.025, "gold_metal", u_segs=6, v_segs=4, scale_xyz=(1.25 if dx else 0.72, 1.25 if dy else 0.72, 0.65), rot_euler=gift_rot_e))

    parts = [
        ("SantaCarvedBaseAndFace", 78, True, part_log),
        ("SantaCoatAndBelt", 415, True, part_coat),
        ("SantaBeardAndHat", 415, True, part_beard_hat),
        ("SantaBurlapSack", 415, True, part_sack),
    ]
    stats = export_sotfmesh("wooden_santa", parts, check_ingredients={78: 1, 415: 3})
    render_hero_preview("wooden_santa", is_wall=False, azimuth_deg=-26.0, elev_deg=15.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 3. WOODEN REINDEER (recipe 771120) — {78: 1, 392: 6} (7 parts)
# ---------------------------------------------------------------------------

def build_wooden_reindeer():
    reset_scene()

    # ---------------- PART 1 (78 - Log): Sculpted Body, Neck, Head, Ears, Rudolph Nose, Collar & Bell ----------------
    part_body = []

    # Anatomically lofted Nordic timber reindeer torso (deep warm chest +Y, gently curved back, rounded rump -Y)
    body_stations = [
        (-0.445, 0.655, 0.035, 0.038),
        (-0.410, 0.655, 0.100, 0.096),
        (-0.335, 0.642, 0.138, 0.130),
        (-0.215, 0.625, 0.142, 0.128),
        (-0.065, 0.620, 0.132, 0.122),
        (0.100,  0.628, 0.142, 0.134),
        (0.240,  0.638, 0.152, 0.146),  # deep broad chest
        (0.330,  0.648, 0.128, 0.124),
        (0.380,  0.658, 0.072, 0.072),
        (0.400,  0.664, 0.024, 0.024),
    ]
    b_segs = 18
    body_sections = []
    for y, zc, rx, rz in body_stations:
        ring = []
        for i in range(b_segs):
            a = 2.0 * math.pi * i / b_segs
            z_mod = math.sin(a) * rz * (0.94 if math.sin(a) > 0 else 1.04)
            ring.append(Vector((math.cos(a) * rx, y, zc + z_mod)))
        body_sections.append(ring)
    part_body.append(make_loft_sections("ReindeerBody", body_sections, "wood_carved", smooth=True, uv_scale=1.15))

    # Sculpted subtle shoulder & haunch muscle bulges so the 4 legs blend organically into the body!
    for hi, (hx, hy, hz, sc) in enumerate((
        (0.098,  0.220, 0.595, (0.82, 1.15, 1.32)),
        (-0.098, 0.215, 0.595, (0.82, 1.15, 1.32)),
        (0.098, -0.285, 0.610, (0.84, 1.25, 1.36)),
        (-0.098,-0.295, 0.610, (0.84, 1.25, 1.36)),
    )):
        part_body.append(make_sphere(f"HaunchShoulder_{hi}", (hx, hy, hz), 0.068, "wood_carved", u_segs=10, v_segs=7, scale_xyz=sc, uv_scale=1.15))

    # Subtle carved dark-bark belly accent strip
    bark_belly = catmull_rom([(0.0, -0.27, 0.510), (0.0, -0.05, 0.502), (0.0, 0.19, 0.495)], samples_per_seg=2)
    part_body.append(make_tube_path("BarkBellyAccent", bark_belly, [(0.090, 0.026)] * len(bark_belly), "wood_bark", segs=8, uv_scale=2.2))

    # Cute upright stubby deer tail with fluffy cream underside
    tail_pts = [(0.0, -0.410, 0.692), (0.0, -0.472, 0.730), (0.0, -0.506, 0.778)]
    part_body.append(make_tube_path("TailTop", tail_pts, [(0.034, 0.025), (0.030, 0.021), (0.013, 0.010)], "wood_carved", segs=8, uv_scale=1.2))
    tail_under = [(0.0, -0.418, 0.674), (0.0, -0.470, 0.712), (0.0, -0.498, 0.758)]
    part_body.append(make_tube_path("TailCream", tail_under, [(0.028, 0.020), (0.025, 0.018), (0.011, 0.008)], "fur_white", segs=8))

    # Proud gracefully arched wooden neck blending cleanly from deep chest up into the cranium/jaw!
    neck_pts = catmull_rom([
        (0.0, 0.250, 0.650),
        (0.0, 0.330, 0.775),
        (0.0, 0.376, 0.925),
        (0.0, 0.392, 1.062),
    ], samples_per_seg=3)
    neck_rx = interp_scalars([0.114, 0.088, 0.072, 0.068], len(neck_pts))
    neck_ry = interp_scalars([0.132, 0.098, 0.080, 0.076], len(neck_pts))
    part_body.append(make_tube_path("ReindeerNeck", neck_pts, list(zip(neck_rx, neck_ry)), "wood_carved", segs=14, uv_scale=1.15))

    # Sculpted gentle caribou/reindeer head (fuller cranium, soft cheek/jaw, friendly slightly blunter muzzle!)
    head_stations = [
        (0.320, 1.078, 0.038, 0.042),
        (0.358, 1.080, 0.078, 0.084),  # full cranium
        (0.415, 1.076, 0.084, 0.088),  # brow + warm cheek/jaw depth
        (0.468, 1.056, 0.066, 0.068),  # gentle eye-socket bridge dip
        (0.525, 1.036, 0.055, 0.056),  # caribou nasal bridge
        (0.578, 1.022, 0.054, 0.055),  # soft wide velvety reindeer muzzle
        (0.612, 1.018, 0.042, 0.042),  # rounded snout front
    ]
    h_segs = 16
    head_sections = []
    for y, zc, rx, rz in head_stations:
        ring = []
        for i in range(h_segs):
            a = 2.0 * math.pi * i / h_segs
            ring.append(Vector((math.cos(a) * rx, y, zc + math.sin(a) * rz)))
        head_sections.append(ring)
    part_body.append(make_loft_sections("ReindeerHead", head_sections, "wood_carved", smooth=True, uv_scale=1.25))

    # Two angled cupped leaf-shaped wooden ears
    for ei, sx in enumerate((-1.0, 1.0)):
        e_origin = Vector((sx * 0.060, 0.362, 1.122))
        e_dir = Vector((sx * 0.80, -0.22, 0.56)).normalized()
        e_side = e_dir.cross(Vector((0.0, 1.0, 0.0))).normalized()
        e_norm = e_side.cross(e_dir).normalized()
        ear_secs = []
        for dist, w, th, cup in (
            (0.000, 0.020, 0.013, 0.000),
            (0.034, 0.036, 0.013, 0.008),
            (0.076, 0.038, 0.011, 0.010),
            (0.116, 0.023, 0.008, 0.006),
            (0.144, 0.005, 0.004, 0.002),
        ):
            p = e_origin + e_dir * dist
            ear_secs.append([
                p + e_side * w + e_norm * cup,
                p + e_norm * th,
                p - e_side * w + e_norm * cup,
                p - e_side * (w * 0.85) - e_norm * (th * 0.5),
                p - e_norm * (th * 0.8),
                p + e_side * (w * 0.85) - e_norm * (th * 0.5),
            ])
        part_body.append(make_loft_sections(f"ReindeerEar_{ei}", ear_secs, "wood_carved", smooth=True, uv_scale=1.5))

    # Dark expressive eyes set neatly on the sides of the brow
    for ei, sx in enumerate((-1.0, 1.0)):
        part_body.append(make_sphere(
            f"ReindeerEye_{ei}",
            (sx * 0.068, 0.452, 1.084),
            0.017,
            "coal_rock",
            u_segs=9,
            v_segs=7,
            scale_xyz=(0.72, 1.12, 1.02),
            rot_euler=(0, 0, sx * math.radians(-18.0)),
        ))

    # Iconic shiny red Rudolph nose right on the soft snout tip!
    part_body.append(make_sphere("RudolphNose", (0.0, 0.625, 1.024), 0.034, "red_gloss", u_segs=14, v_segs=10, scale_xyz=(1.05, 0.96, 0.98)))

    # Festive red knit scarf/collar tilted NATURALLY perpendicular to the arched neck (NEGATIVE X rot = lower in front, higher in back!)
    collar_center = Vector((0.0, 0.342, 0.785))
    collar_tilt = Euler((math.radians(-22.0), 0.0, 0.0), "XYZ").to_matrix()
    col_pts = [
        collar_center + collar_tilt @ Vector((math.cos(2 * math.pi * i / 20) * 0.095, math.sin(2 * math.pi * i / 20) * 0.106, 0.0))
        for i in range(20)
    ]
    part_body.append(make_tube_path("ReindeerCollar", col_pts, [(0.028, 0.032)] * len(col_pts), "red_velvet", segs=9, closed=True, uv_scale=3.5))

    # Visible cream knit accent stripe running prominently along the outside of the collar
    col_stripe = [
        collar_center + collar_tilt @ Vector((math.cos(2 * math.pi * i / 20) * 0.120, math.sin(2 * math.pi * i / 20) * 0.131, -0.002))
        for i in range(20)
    ]
    part_body.append(make_tube_path("ReindeerCollarStripe", col_stripe, 0.010, "cream_knit", segs=6, closed=True, uv_scale=4.0))

    # Knot & short cozy scarf tail rooted directly inside the front collar (no floating!)
    front_collar_pt = collar_center + collar_tilt @ Vector((0.0, 0.106, 0.0))
    part_body.append(make_sphere("ReindeerCollarKnot", front_collar_pt + Vector((0.032, 0.010, -0.006)), 0.028, "red_velvet", u_segs=8, v_segs=6))
    r_tail_pts = catmull_rom([
        front_collar_pt + Vector((0.032, 0.014, -0.010)),
        front_collar_pt + Vector((0.068, 0.028, -0.075)),
        front_collar_pt + Vector((0.088, 0.022, -0.145)),
    ], samples_per_seg=2)
    part_body.append(make_ribbon_path("ReindeerScarfTab", r_tail_pts, [0.040, 0.050, 0.056], [0.014, 0.013, 0.012], "red_velvet", up_hint=(0, 1, 0), chamfer=False, uv_scale=3.5))

    # Gleaming gold jingle bell hanging cleanly right from the front bottom of the collar!
    bell_center = front_collar_pt + Vector((0.0, 0.018, -0.060))
    part_body.extend(make_jingle_bell("ReindeerBell", bell_center, 0.037, "gold_metal"))

    # ---------------- PARTS 2-5 (392 - Stick x4): 4 Graceful Tapered Wooden Legs + Carved Dark Hooves ----------------
    def build_leg(prefix: str, hip_pos, knee_pos, ankle_pos, foot_pos) -> list[bpy.types.Object]:
        pts = catmull_rom([hip_pos, knee_pos, ankle_pos, foot_pos], samples_per_seg=2)
        radii = interp_scalars([0.056, 0.034, 0.024, 0.025], len(pts))
        leg_mesh = make_tube_path(f"{prefix}_shaft", pts, radii, "wood_carved", segs=10, uv_scale=1.35)
        fx, fy, _ = foot_pos
        hoof = make_lathe(
            f"{prefix}_hoof",
            [(0.034, 0.000), (0.032, 0.018), (0.028, 0.048), (0.025, 0.065)],
            "wood_dark",
            segs=10,
            offset=(fx, fy + 0.006, 0.0),
        )
        return [leg_mesh, hoof]

    part_leg_fl = build_leg("LegFrontLeft",  (0.088,  0.220, 0.610), (0.118,  0.250, 0.345), (0.132,  0.240, 0.140), (0.140,  0.266, 0.052))
    part_leg_fr = build_leg("LegFrontRight", (-0.088, 0.212, 0.610), (-0.118, 0.216, 0.345), (-0.132, 0.198, 0.140), (-0.140, 0.214, 0.052))
    part_leg_rl = build_leg("LegRearLeft",   (0.088, -0.285, 0.615), (0.118, -0.372, 0.365), (0.132, -0.358, 0.145), (0.140, -0.324, 0.052))
    part_leg_rr = build_leg("LegRearRight",  (-0.088,-0.295, 0.615), (-0.118,-0.402, 0.365), (-0.132,-0.395, 0.145), (-0.140,-0.368, 0.052))

    # ---------------- PARTS 6-7 (392 - Stick x2): Left & Right Majestic Sweeping 3-Tine Branching Antlers ----------------
    def build_antler(side_sign: float, prefix: str) -> list[bpy.types.Object]:
        s = side_sign
        objs = []
        base_pt = Vector((s * 0.042, 0.395, 1.132))
        objs.append(make_sphere(f"{prefix}_burr", base_pt + Vector((s * 0.004, 0.0, 0.012)), 0.024, "wood_bark", u_segs=8, v_segs=6, scale_xyz=(1.0, 1.0, 0.65)))

        # Sweeping majestic caribou antler main beam (height reaches ~1.43 m!)
        m_pts = catmull_rom([
            (s * 0.042, 0.395, 1.132),
            (s * 0.100, 0.355, 1.215),
            (s * 0.192, 0.342, 1.300),
            (s * 0.252, 0.392, 1.380),
            (s * 0.240, 0.470, 1.428),
        ], samples_per_seg=3)
        objs.append(make_tube_path(f"{prefix}_beam", m_pts, interp_scalars([0.0185, 0.0155, 0.013, 0.010, 0.005], len(m_pts)), "wood_bark", segs=8, uv_scale=3.2))

        # Forward brow tine
        brow_root = m_pts[2]
        b_pts = catmull_rom([brow_root, brow_root + Vector((s * 0.020, 0.068, 0.028)), brow_root + Vector((s * 0.024, 0.138, 0.072))], samples_per_seg=2)
        objs.append(make_tube_path(f"{prefix}_brow", b_pts, interp_scalars([0.0135, 0.0095, 0.0045], len(b_pts)), "wood_bark", segs=7, uv_scale=3.5))

        # Mid upward-forward bez tine
        mid_root = m_pts[5]
        md_pts = catmull_rom([mid_root, mid_root + Vector((s * 0.042, 0.048, 0.060)), mid_root + Vector((s * 0.062, 0.095, 0.122))], samples_per_seg=2)
        objs.append(make_tube_path(f"{prefix}_mid", md_pts, interp_scalars([0.0125, 0.0085, 0.0042], len(md_pts)), "wood_bark", segs=7, uv_scale=3.5))

        # Upper crown fork tine
        top_root = m_pts[8]
        tp_pts = catmull_rom([top_root, top_root + Vector((s * 0.050, -0.018, 0.048)), top_root + Vector((s * 0.075, -0.022, 0.100))], samples_per_seg=2)
        objs.append(make_tube_path(f"{prefix}_top", tp_pts, interp_scalars([0.0115, 0.008, 0.004], len(tp_pts)), "wood_bark", segs=7, uv_scale=3.5))

        return objs

    part_antler_l = build_antler(1.0, "AntlerLeft")
    part_antler_r = build_antler(-1.0, "AntlerRight")

    parts = [
        ("ReindeerBodyAndHead", 78, True, part_body),
        ("ReindeerLegFrontLeft", 392, True, part_leg_fl),
        ("ReindeerLegFrontRight", 392, True, part_leg_fr),
        ("ReindeerLegRearLeft", 392, True, part_leg_rl),
        ("ReindeerLegRearRight", 392, True, part_leg_rr),
        ("ReindeerAntlerLeft", 392, True, part_antler_l),
        ("ReindeerAntlerRight", 392, True, part_antler_r),
    ]
    stats = export_sotfmesh("wooden_reindeer", parts, check_ingredients={78: 1, 392: 6})
    render_hero_preview("wooden_reindeer", is_wall=False, azimuth_deg=-48.0, elev_deg=15.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 4. SANTA SLED (recipe 771130) — {395: 3, 403: 1} (4 parts)
# ---------------------------------------------------------------------------

def build_santa_sled():
    reset_scene()

    # ---------------- PART 1 (395 - Plank 1): S-Curved Runners, Forged Iron Shoes (z=0.000!), 4 Stanchions & 3 Cross-Beams ----------------
    part_runners = []

    # Classic Christmas sleigh runner spline in YZ plane (total length ~ 1.88 m, front facing +Y)
    # Runner wood center along flat glide sits at z = 0.039 (height = 0.046 -> bottom at 0.016).
    # Forged-iron shoe center sits at z = 0.008 (height = 0.016 -> bottom cleanly at z = 0.000!).
    runner_yz = [
        (-0.90, 0.112),
        (-0.84, 0.054),
        (-0.73, 0.039),
        (-0.38, 0.039),
        (0.05,  0.039),
        (0.44,  0.043),
        (0.64,  0.092),
        (0.79,  0.200),
        (0.88,  0.345),
        (0.88,  0.470),
        (0.80,  0.540),
        (0.70,  0.518),
        (0.65,  0.432),
        (0.70,  0.358),
        (0.77,  0.370),
        (0.78,  0.425),
    ]
    runner_smooth_2d = catmull_rom([(0.0, y, z) for y, z in runner_yz], samples_per_seg=2)
    shoe_smooth_2d = catmull_rom([(0.0, y, z) for y, z in runner_yz[:11]], samples_per_seg=2)

    for si, sx in enumerate((-1.0, 1.0)):
        rx = sx * 0.398
        # With up_hint=(1,0,0), side is in YZ-plane (vertical height!) and norm is X (lateral width!)
        r_pts = [(rx, p.y, p.z) for p in runner_smooth_2d]
        part_runners.append(make_ribbon_path(f"RunnerWood_{si}", r_pts, 0.046, 0.042, "wood_dark", up_hint=(1, 0, 0), chamfer=False, smooth=False, uv_scale=2.0))

        # Forged-iron shoe hugging exact outer-bottom face of runner, resting cleanly at z = 0.000!
        shoe_pts = []
        n_sh = len(shoe_smooth_2d)
        for k, p in enumerate(shoe_smooth_2d):
            if k == 0:
                t = (shoe_smooth_2d[1] - shoe_smooth_2d[0]).normalized()
            elif k == n_sh - 1:
                t = (shoe_smooth_2d[-1] - shoe_smooth_2d[-2]).normalized()
            else:
                t = (shoe_smooth_2d[k + 1] - shoe_smooth_2d[k - 1]).normalized()
            n_out = Vector((0.0, t.z, -t.y)).normalized()
            sp = Vector((rx, p.y, p.z)) + n_out * 0.031
            if sp.z < 0.008:
                sp.z = 0.008
            shoe_pts.append(sp)
        # vertical height (widths) = 0.016 so sp.z=0.008 puts bottom at exact 0.000; lateral X (thicknesses) = 0.048!
        part_runners.append(make_ribbon_path(f"RunnerIronShoe_{si}", shoe_pts, 0.016, 0.048, "iron_forged", up_hint=(1, 0, 0), chamfer=False, smooth=False, uv_scale=2.8))

    # 4 vertical stanchion struts + iron collar brackets supporting carriage
    for idx, (sx, sy) in enumerate(((-0.398, -0.54), (0.398, -0.54), (-0.398, 0.28), (0.398, 0.28))):
        st_pts = [(sx, sy, 0.045), (sx * 0.96, sy, 0.145), (sx * 0.92, sy, 0.258)]
        part_runners.append(make_ribbon_path(f"Stanchion_{idx}", st_pts, 0.044, 0.046, "wood_dark", up_hint=(0, 1, 0), chamfer=False, smooth=False, uv_scale=2.2))
        part_runners.append(make_chamfer_box(f"StanchionBracket_{idx}", (sx, sy, 0.068), (0.056, 0.060, 0.022), "iron_forged", bevel=0.003))

    # 3 heavy timber cross-beams + front iron braces & scroll tie-bar
    for bi, by in enumerate((-0.54, -0.13, 0.28)):
        part_runners.append(make_chamfer_box(f"CrossBeam_{bi}", (0.0, by, 0.228), (0.82, 0.064, 0.050), "wood_dark", bevel=0.005, uv_scale=1.8))
    for bi, sx in enumerate((-0.398, 0.398)):
        part_runners.append(make_cylinder(f"FrontRunnerBrace_{bi}", (sx, 0.56, 0.080), (sx * 0.93, 0.42, 0.250), 0.016, 0.016, "iron_forged", segs=7))
    part_runners.append(make_cylinder("FrontScrollTieRod", (-0.41, 0.76, 0.43), (0.41, 0.76, 0.43), 0.013, 0.013, "iron_forged", segs=8))

    # ---------------- PART 2 (395 - Plank 2): Crimson Swept Side Walls, High Backrest, Dashboard & Gold Trim ----------------
    part_body = []

    # Flared sweeping sleigh side-wall silhouette (width reaches ~0.92-0.94 m cleanly at upper gold rails!)
    wall_profile = [
        (-0.79, 0.280, 0.905, 0.360, 0.455),
        (-0.68, 0.252, 0.855, 0.366, 0.458),
        (-0.54, 0.248, 0.745, 0.370, 0.454),
        (-0.38, 0.248, 0.655, 0.370, 0.448),
        (-0.18, 0.248, 0.595, 0.370, 0.442),
        (0.02,  0.248, 0.495, 0.370, 0.436),  # graceful step-in dip
        (0.20,  0.248, 0.478, 0.370, 0.436),
        (0.38,  0.250, 0.528, 0.370, 0.440),
        (0.54,  0.278, 0.635, 0.365, 0.444),
        (0.66,  0.355, 0.722, 0.358, 0.438),  # sweeping front dashboard peak
        (0.73,  0.445, 0.682, 0.352, 0.424),  # front lip curl
    ]

    wall_t = 0.036
    for si, sx in enumerate((-1.0, 1.0)):
        secs = []
        top_edge_pts = []
        filigree_pts = []
        for y, zb, zt, xb, xt in wall_profile:
            zm = (zb + zt) * 0.5
            xm = (xb + xt) * 0.5 + 0.008
            sec = [
                Vector((sx * (xb - wall_t), y, zb)),
                Vector((sx * xb, y, zb)),
                Vector((sx * xm, y, zm)),
                Vector((sx * xt, y, zt)),
                Vector((sx * (xt - wall_t), y, zt)),
                Vector((sx * (xm - wall_t), y, zm)),
            ]
            if sx < 0:
                sec = list(reversed(sec))
            secs.append(sec)
            top_edge_pts.append(Vector((sx * (xt - wall_t * 0.5), y, zt + 0.006)))
            filigree_pts.append(Vector((sx * (xm + 0.007), y, zm + 0.018)))

        part_body.append(make_loft_sections(f"SleighSideWall_{si}", secs, "red_paint", smooth=True, uv_scale=1.6))
        part_body.append(make_tube_path(f"GoldTopRail_{si}", catmull_rom(top_edge_pts, samples_per_seg=2), 0.019, "gold_metal", segs=7, uv_scale=3.0))
        part_body.append(make_tube_path(f"GoldSideTrim_{si}", catmull_rom(filigree_pts[1:-1], samples_per_seg=1), 0.009, "gold_metal", segs=5, uv_scale=3.5))

    # Scrolled high-back curved rear backrest panel (arching up to z ~ 0.96 m!)
    back_secs, back_top_rail = [], []
    n_bx = 11
    for i in range(n_bx):
        u = -1.0 + 2.0 * i / float(n_bx - 1)
        xb, xt = u * 0.360, u * 0.452
        y_bow = -0.042 * (1.0 - u * u)
        z_arch = 0.905 + 0.050 * (1.0 - u * u) ** 1.2
        yb, yt = -0.76 + y_bow * 0.4, -0.822 + y_bow
        ym, zm, xm = (yb + yt) * 0.5 - 0.01, (0.28 + z_arch) * 0.5, (xb + xt) * 0.5
        back_secs.append([
            Vector((xb, yb + 0.036, 0.275)),
            Vector((xb, yb, 0.275)),
            Vector((xm, ym, zm)),
            Vector((xt, yt, z_arch)),
            Vector((xt, yt + 0.036, z_arch)),
            Vector((xm, ym + 0.036, zm)),
        ])
        back_top_rail.append(Vector((xt, yt + 0.018, z_arch + 0.008)))
    part_body.append(make_loft_sections("SleighBackrest", back_secs, "red_paint", smooth=True, uv_scale=1.6))
    part_body.append(make_tube_path("GoldBackrestRail", back_top_rail, 0.021, "gold_metal", segs=7, uv_scale=3.0))
    part_body.append(make_star_3d("BackrestGoldCrest", (0.0, -0.855, 0.892), 0.058, 0.025, 0.014, "gold_metal", rot_euler=(math.radians(-10.0), 0.0, 0.0)))

    # Sweeping curved crimson front dashboard bridging seamlessly into both side walls
    dash_secs, dash_top_rail = [], []
    n_dx = 11
    for i in range(n_dx):
        u = -1.0 + 2.0 * i / float(n_dx - 1)
        xb, xt = u * 0.362, u * 0.422
        y_bow = 0.038 * (1.0 - u * u)
        z_arch = 0.682 + 0.038 * (1.0 - u * u)
        yb, yt = 0.525 + y_bow * 0.4, 0.728 + y_bow
        ym, zm, xm = (yb + yt) * 0.5 + 0.012, (0.255 + z_arch) * 0.5, (xb + xt) * 0.5
        dash_secs.append([
            Vector((xb, yb, 0.252)),
            Vector((xb, yb + 0.036, 0.252)),
            Vector((xm, ym + 0.036, zm)),
            Vector((xt, yt + 0.032, z_arch)),
            Vector((xt, yt, z_arch)),
            Vector((xm, ym, zm)),
        ])
        dash_top_rail.append(Vector((xt, yt + 0.016, z_arch + 0.006)))
    part_body.append(make_loft_sections("SleighFrontDash", dash_secs, "red_paint", smooth=True, uv_scale=1.6))
    part_body.append(make_tube_path("GoldDashRail", dash_top_rail, 0.019, "gold_metal", segs=7, uv_scale=3.0))

    # ---------------- PART 3 (395 - Plank 3): Pine Floorboard Deck, Bench Seat (y=-0.18, z=0.44), Tufted Velvet Cushions & Gift Rack ----------------
    part_interior = []

    # 6 rustic pine floorboards across carriage deck (z = 0.24..0.274)
    for fi in range(6):
        fx = -0.305 + fi * 0.122
        part_interior.append(make_chamfer_box(f"FloorPlank_{fi}", (fx, -0.09, 0.258), (0.116, 1.32, 0.034), "wood_plank", bevel=0.004, uv_scale=1.8))

    # Angled pine footrest toe-board
    part_interior.append(make_chamfer_box("FootrestDeck", (0.0, 0.578, 0.332), (0.71, 0.22, 0.030), "wood_plank", rot_euler=(math.radians(34.0), 0.0, 0.0), bevel=0.004, uv_scale=1.8))

    # Carved wooden bench seat base at y ~ -0.18 m, top of plush velvet cushion cleanly at z = 0.440 m!
    part_interior.append(make_chamfer_box("BenchBaseBox", (0.0, -0.20, 0.322), (0.72, 0.45, 0.105), "wood_plank", bevel=0.005, uv_scale=1.8))
    part_interior.append(make_chamfer_box("BenchFrontLip", (0.0, 0.035, 0.366), (0.74, 0.038, 0.034), "wood_dark", bevel=0.005, uv_scale=2.2))

    # Plush tufted red velvet seat cushion (centered y = -0.18 m, top surface at z = 0.440 m!)
    seat_c_bm = bmesh.new()
    bmesh.ops.create_cube(seat_c_bm, size=1.0)
    bmesh.ops.subdivide_edges(seat_c_bm, edges=list(seat_c_bm.edges), cuts=2, use_grid_fill=True)
    for v in seat_c_bm.verts:
        nx, ny, nz = v.co.x * 2.0, v.co.y * 2.0, v.co.z * 2.0
        pillow = 1.0 - 0.18 * (nx * nx + ny * ny) * 0.5
        if nz > 0:
            dimple = 0.0
            for bx in (-0.42, 0.42):
                for by in (-0.32, 0.32):
                    dimple += 0.18 * math.exp(-((nx - bx) ** 2 + (ny - by) ** 2) * 16.0)
            z_out = 0.374 + 0.066 * (0.78 + 0.22 * pillow - dimple)
        else:
            z_out = 0.374
        v.co = Vector((nx * 0.356 * (1.0 - 0.03 * (1.0 - abs(nz))), -0.180 + ny * 0.222, z_out))
    part_interior.append(make_mesh_obj("SeatVelvetCushion", seat_c_bm, "red_velvet", smooth=True, uv_scale=2.6))

    for ti, (bx, by) in enumerate(((-0.148, -0.251), (0.148, -0.251), (-0.148, -0.109), (0.148, -0.109))):
        part_interior.append(make_sphere(f"SeatTuftBtn_{ti}", (bx, by, 0.432), 0.011, "gold_metal", u_segs=6, v_segs=4, scale_xyz=(1.0, 1.0, 0.55)))

    # Smooth rounded-corner gold piping hugging the seat cushion top edge
    seat_pipe_pts = [
        (-0.335,  0.038, 0.432), (0.335,   0.038, 0.432),
        (0.352,   0.018, 0.432), (0.352,  -0.378, 0.432),
        (0.335,  -0.398, 0.432), (-0.335, -0.398, 0.432),
        (-0.352, -0.378, 0.432), (-0.352,  0.018, 0.432),
    ]
    part_interior.append(make_tube_path("SeatGoldPiping", seat_pipe_pts, 0.008, "gold_metal", segs=5, closed=True))

    # Angled wooden seat backrest divider + snugly seated tufted backrest velvet pillow + wall-anchored brass gift-rack rail!
    part_interior.append(make_chamfer_box("SeatBackBoard", (0.0, -0.452, 0.565), (0.73, 0.032, 0.34), "wood_plank", rot_euler=(math.radians(-14.0), 0.0, 0.0), bevel=0.005))

    back_c_bm = bmesh.new()
    bmesh.ops.create_cube(back_c_bm, size=1.0)
    bmesh.ops.subdivide_edges(back_c_bm, edges=list(back_c_bm.edges), cuts=2, use_grid_fill=True)
    back_rot = Euler((math.radians(-14.0), 0.0, 0.0), "XYZ").to_matrix()
    for v in back_c_bm.verts:
        nx, ny, nz = v.co.x * 2.0, v.co.y * 2.0, v.co.z * 2.0
        pillow = 1.0 - 0.16 * (nx * nx + nz * nz) * 0.5
        v.co = Vector((0.0, -0.415, 0.580)) + back_rot @ Vector((nx * 0.352, 0.034 * ny * (0.85 + 0.15 * pillow), nz * 0.155))
    part_interior.append(make_mesh_obj("BackrestVelvetPillow", back_c_bm, "red_velvet", smooth=True, uv_scale=2.6))
    for ti, (bx, bz) in enumerate(((-0.15, 0.62), (0.15, 0.62), (-0.15, 0.54), (0.15, 0.54))):
        bp = Vector((0.0, -0.415, 0.580)) + back_rot @ Vector((bx, 0.034, bz - 0.580))
        part_interior.append(make_sphere(f"BackTuftBtn_{ti}", bp, 0.010, "gold_metal", u_segs=6, v_segs=4, scale_xyz=(1.0, 0.55, 1.0)))

    # Carved wooden rear gift-rack shelf + brass guardrail anchored cleanly into both side walls + 3 vertical brass posts!
    part_interior.append(make_chamfer_box("GiftRackDeck", (0.0, -0.615, 0.445), (0.72, 0.27, 0.028), "wood_plank", bevel=0.004, uv_scale=1.8))
    rail_y, rail_z = -0.494, 0.770
    part_interior.append(make_cylinder("GiftRackRail", (-0.438, rail_y, rail_z), (0.438, rail_y, rail_z), 0.011, 0.011, "gold_metal", segs=7))
    for pi, px in enumerate((-0.28, 0.0, 0.28)):
        part_interior.append(make_cylinder(f"GiftRackPost_{pi}", (px, -0.486, 0.715), (px, rail_y, rail_z), 0.0085, 0.0085, "gold_metal", segs=6))

    # ---------------- PART 4 (403 - Rope 1): Braided Pull-Rope & Front Dashboard Evergreen Garland + 2 Gold Bells ----------------
    part_rope = []

    # Neat chunky hemp rope wraps coiled around both front runner scrolls
    for si, sx in enumerate((-1.0, 1.0)):
        rx = sx * 0.398
        for ci, dz in enumerate((-0.018, 0.018)):
            coil_pts = [
                (rx + math.cos(2 * math.pi * k / 9) * 0.036, 0.875 + math.sin(2 * math.pi * k / 9) * 0.038, 0.375 + dz)
                for k in range(9)
            ]
            part_rope.append(make_tube_path(f"ScrollRopeCoil_{si}_{ci}", coil_pts, 0.015, "rope_hemp", segs=5, closed=True, uv_scale=4.0))

    # Thick braided-profile hemp pull-rope curving gracefully out front (y_max ~ +0.96 -> total sled length ~ 1.88m!)
    pull_pts = catmull_rom([
        (-0.398, 0.885, 0.370),
        (-0.315, 0.932, 0.250),
        (-0.150, 0.952, 0.175),
        (0.000,  0.958, 0.155),
        (0.150,  0.952, 0.175),
        (0.315,  0.932, 0.250),
        (0.398,  0.885, 0.370),
    ], samples_per_seg=2)
    pull_r = [0.018 + 0.003 * math.sin(k * 2.2) for k in range(len(pull_pts))]
    part_rope.append(make_tube_path("PullRopeMain", pull_pts, pull_r, "rope_hemp", segs=7, uv_scale=4.5))

    # Festive evergreen pine & berry garland swag draped gracefully across the front crimson dashboard!
    swag_pts = catmull_rom([
        (-0.405, 0.752, 0.672),
        (-0.215, 0.788, 0.592),
        (0.000,  0.800, 0.558),
        (0.215,  0.788, 0.592),
        (0.405,  0.752, 0.672),
    ], samples_per_seg=2)
    part_rope.append(make_tube_path("GarlandSpine", swag_pts, 0.026, "pine_dark", segs=6, uv_scale=3.5))

    # 5 lush fuller evergreen pine sprigs + glossy red berry clusters along the garland swag
    for gi in (1, 2, 4, 6, 7):
        gp = swag_pts[gi]
        tangent = (swag_pts[gi + 1] - swag_pts[gi - 1]).normalized()
        out_dir = (Vector((0.0, 1.0, -0.24)) + tangent * (0.45 if gi % 2 == 0 else -0.45)).normalized()
        mat_p = "pine_needles" if (gi % 2 == 1) else "pine_dark"
        part_rope.extend(make_pine_bough_cluster(f"SwagPine_{gi}", gp, out_dir, length=0.140, width=0.056, mat_name=mat_p, snow_mat=None, seed=gi))
    for gi in (1, 3, 5, 7):
        gp = swag_pts[gi]
        for bi, boff in enumerate(((-0.016, 0.030, 0.012), (0.016, 0.032, -0.008), (0.0, 0.036, 0.018))):
            part_rope.append(make_sphere(f"SwagBerry_{gi}_{bi}", gp + Vector(boff), 0.0125, "holly_berry", u_segs=6, v_segs=4))

    # Cheerful crimson velvet bow centered on the garland swag
    bow_c = Vector((0.0, 0.828, 0.562))
    part_rope.append(make_sphere("SwagBowKnot", bow_c, 0.026, "red_velvet", u_segs=7, v_segs=5))
    for bi, sx in enumerate((-1.0, 1.0)):
        part_rope.append(make_sphere(f"SwagBowLoop_{bi}", bow_c + Vector((sx * 0.056, 0.004, 0.008)), 0.038, "red_velvet", u_segs=7, v_segs=5, scale_xyz=(1.35, 0.55, 0.88), rot_euler=(0, sx * -0.18, sx * 0.15)))
        tail_p = [bow_c + Vector((sx * 0.018, 0.002, -0.012)), bow_c + Vector((sx * 0.042, 0.008, -0.068)), bow_c + Vector((sx * 0.058, 0.005, -0.118))]
        part_rope.append(make_ribbon_path(f"SwagBowTail_{bi}", tail_p, [0.022, 0.026, 0.030], [0.008, 0.008, 0.007], "red_velvet", up_hint=(0, 1, 0), chamfer=False))

    # 2 gleaming gold bells hanging cleanly from the left & right dips of the front garland!
    part_rope.extend(make_christmas_bell("GarlandBellLeft", (-0.215, 0.816, 0.582), scale=1.08, rot_euler=(0.08, 0.14, 0.0)))
    part_rope.extend(make_christmas_bell("GarlandBellRight", (0.215, 0.816, 0.582), scale=1.08, rot_euler=(0.08, -0.14, 0.0)))

    parts = [
        ("SledRunnersAndFrame", 395, True, part_runners),
        ("SledBodyAndGoldTrim", 395, True, part_body),
        ("SledDeckSeatAndCushions", 395, True, part_interior),
        ("SledPullRopeAndGarland", 403, True, part_rope),
    ]
    stats = export_sotfmesh("santa_sled", parts, check_ingredients={395: 3, 403: 1})
    render_hero_preview("santa_sled", is_wall=False, azimuth_deg=-44.0, elev_deg=22.0, res=640)
    return stats


def main():
    builders = [
        build_snowman,
        build_wooden_santa,
        build_wooden_reindeer,
        build_santa_sled,
    ]
    results = []
    for fn in builders:
        results.append(fn())
    print("\n=== BATCH B SUMMARY ===")
    for r in results:
        print(
            f"  {r['asset_id']:16s} | parts={r['parts']} | tris={r['tris']:5d} | "
            f"gz={r['gz_kb']:5.1f} KB | size(X,Y_up,Z_fwd)={r['unity_size']} | "
            f"min_y(ground)={r['unity_bounds_min'][1]}"
        )


if __name__ == "__main__":
    main()
