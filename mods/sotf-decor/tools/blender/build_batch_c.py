r"""
Build, export (.sotfmesh.gz), and render studio hero previews for SotfDecor v0.2.0 Batch C:
  1. gift_box       (771020) — {415: 2, 419: 1}
  2. lantern        (771080) — {392: 1, 415: 1}
  3. candle_trio    (771140) — {392: 1, 415: 1}
  4. greeting_sign  (771100) — {395: 1, 392: 2}
  5. christmas_rug  (771110) — {415: 4}

Run with Blender 5.3 headless:
  "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python build_batch_c.py
"""
import math
import os
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from common_export import (
    add_uv_box,
    add_uv_planar_xy,
    add_uv_planar_xz,
    assign_mat,
    export_sotfmesh,
    make_box,
    make_cylinder,
    make_lathe,
    make_mesh_obj,
    make_pine_bough_cluster,
    make_sphere,
    make_tube_path,
    render_hero_preview,
    reset_scene,
    set_smooth,
)


# ---------------------------------------------------------------------------
# Shared sculptural helpers for Batch C
# ---------------------------------------------------------------------------

def make_flat_ribbon_strip(
    name: str,
    points: list[tuple[float, float, float]],
    widths: list[float],
    thick: float,
    binormals: list[tuple[float, float, float]] | None,
    mat_name: str,
    segs_profile: int = 8,
    smooth: bool = True,
    uv_scale: float = 2.5,
    swallowtail_end: bool = False,
) -> bpy.types.Object:
    """
    Sweep an elliptical flat satin ribbon along a 3D curve with deterministic
    ribbon-width axis control (never twists unexpectedly). Optionally adds a crisp
    V-notched swallowtail ribbon cut at the final tip.
    """
    pts = [Vector(p) for p in points]
    n = len(pts)
    bm = bmesh.new()
    rings = []
    prev_side = None
    last_side = Vector((1, 0, 0))
    last_t = Vector((0, 1, 0))
    last_up = Vector((0, 0, 1))
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        if t.length < 1e-6:
            t = Vector((0, 0, 1))

        if binormals is not None:
            b = Vector(binormals[i])
            side = b - t * b.dot(t)
            if side.length < 1e-5:
                side = prev_side if prev_side is not None else Vector((1, 0, 0))
            else:
                side.normalize()
        elif prev_side is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.88 else Vector((1, 0, 0))
            side = t.cross(ref).normalized()
        else:
            side = prev_side - t * prev_side.dot(t)
            if side.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.88 else Vector((1, 0, 0))
                side = t.cross(ref).normalized()
            else:
                side.normalize()
        prev_side = side
        up = t.cross(side).normalized()
        last_side, last_t, last_up = side, t, up

        rx = widths[i] * 0.5
        ry = thick * 0.5
        ring = []
        for s in range(segs_profile):
            a = 2.0 * math.pi * s / segs_profile
            v = p + side * (math.cos(a) * rx) + up * (math.sin(a) * ry)
            ring.append(bm.verts.new(v))
        rings.append(ring)

    for i in range(n - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs_profile):
            ns = (s + 1) % segs_profile
            bm.faces.new((r0[s], r0[ns], r1[ns], r1[s]))
    bm.faces.new(list(reversed(rings[0])))

    if swallowtail_end:
        # Classic clean florist bias-cut angled ribbon tip (100% manifold smooth shading, zero pinch)
        p_end = pts[-1]
        hw = widths[-1] * 0.5
        ht = thick * 0.48
        bias_len = widths[-1] * 0.55
        bias_ring = []
        for s in range(segs_profile):
            a = 2.0 * math.pi * s / segs_profile
            ca = math.cos(a)
            sa = math.sin(a)
            # Extend diagonally along ribbon tangent (longer on outer edge) for crisp florist cut
            ext = bias_len * (0.55 + 0.45 * ca)
            v = p_end + last_t * ext + last_side * (ca * hw * 0.98) + last_up * (sa * ht)
            bias_ring.append(bm.verts.new(v))
        r_prev = rings[-1]
        for s in range(segs_profile):
            ns = (s + 1) % segs_profile
            bm.faces.new((r_prev[s], r_prev[ns], bias_ring[ns], bias_ring[s]))
        bm.faces.new(bias_ring)
    else:
        bm.faces.new(rings[-1])

    return make_mesh_obj(name, bm, mat_name, smooth=smooth, uv_scale=uv_scale)


def make_bow_loop(
    name: str,
    origin: Vector,
    az_rad: float,
    reach: float,
    height: float,
    max_width: float,
    thick: float,
    mat_name: str,
    tilt_rad: float = 0.0,
    steps: int = 24,
) -> bpy.types.Object:
    """
    Sculpt a voluptuous, full-bellied satin ribbon bow loop using make_tube_path
    with an elliptical flat ribbon cross-section. The loop arches smoothly up out
    of the center knot, forms a lush rounded teardrop belly at its outer tip, and
    returns softly underneath back into the knot.
    """
    radial = Vector((math.cos(az_rad), math.sin(az_rad), 0.0))
    side_axis = Vector((-math.sin(az_rad), math.cos(az_rad), 0.0))
    up_axis = (Vector((0.0, 0.0, 1.0)) * math.cos(tilt_rad) + side_axis * math.sin(tilt_rad)).normalized()

    pts = []
    radii = []
    for k in range(steps + 1):
        u = k / steps  # 0 (exit knot top) -> 0.5 (outer round belly) -> 1.0 (return under knot)
        # Smooth teardrop-oval loop in (radial, up) plane:
        # theta sweeps 0 -> 2*pi around a rounded tear centered outward from knot
        theta = u * 2.0 * math.pi
        # Base circle deformed into plush gift-bow loop:
        # r = reach * (0.5 - 0.5*cos(theta)) -> 0 at knot, peaks cleanly at reach at theta=pi
        # Soft shoulder fullness so loop feels wide & folded like real satin ribbon
        r_dist = reach * (0.50 * (1.0 - math.cos(theta)))
        # Upper arc rises gracefully to `height`, outer tip stays rounded at ~0.52*height,
        # bottom return glides smoothly near lid surface (~0.08*height)
        h_arch = height * (
            0.46 * (1.0 - math.cos(theta)) * 0.5
            + 0.54 * math.sin(theta * 0.5) * (0.55 + 0.45 * math.sin(theta * 0.5))
        )
        # Differentiate top half (u < 0.5, arched high) from bottom half (u > 0.5, low return)
        h_val = height * (
            0.48 * math.pow(math.sin(theta * 0.5), 0.72)
            + 0.36 * math.sin(theta) * (0.5 + 0.5 * math.sin(theta * 0.5))
        )
        h_val = max(0.008, h_val)
        # Shift slightly outward from knot center so starting tangent is cleanly angled (< 65 deg)
        p = origin + radial * (0.010 + r_dist) + up_axis * h_val
        pts.append((p.x, p.y, p.z))

        # Ribbon pinches tight inside knot (u=0,1) and flares luxuriously wide across the whole loop belly
        belly = math.sin(u * math.pi)
        w = max_width * (0.28 + 0.72 * math.pow(belly, 0.48))
        radii.append((w * 0.5, thick * 0.5))

    return make_tube_path(name, pts, radii, mat_name, segs=10, closed=False, cap_ends=True, smooth=True, uv_scale=2.6)


def make_rounded_band(
    name: str,
    center_z: float,
    width_xy: float,
    height_z: float,
    corner_bevel: float,
    mat_name: str,
    uv_scale: float = 2.6,
) -> bpy.types.Object:
    """
    Create a crisp horizontal rectangular trim collar whose 4 vertical corners match
    a box's corner bevel radius cleanly without thin triangles poking out.
    """
    bm = bmesh.new()
    hw = width_xy * 0.5
    cr = min(corner_bevel, hw * 0.3)
    hh = height_z * 0.5
    segs = 3
    corners = [
        ( hw - cr,  hw - cr, 0.0, math.pi * 0.5),
        (-hw + cr,  hw - cr, math.pi * 0.5, math.pi),
        (-hw + cr, -hw + cr, math.pi, math.pi * 1.5),
        ( hw - cr, -hw + cr, math.pi * 1.5, math.pi * 2.0),
    ]
    ring_bot = []
    ring_top = []
    for cx, cy, a0, a1 in corners:
        for k in range(segs + 1):
            a = a0 + (a1 - a0) * (k / segs)
            px = cx + math.cos(a) * cr
            py = cy + math.sin(a) * cr
            ring_bot.append(bm.verts.new((px, py, center_z - hh)))
            ring_top.append(bm.verts.new((px, py, center_z + hh)))
    m = len(ring_bot)
    for i in range(m):
        ni = (i + 1) % m
        bm.faces.new((ring_bot[i], ring_bot[ni], ring_top[ni], ring_top[i]))
    bm.faces.new(list(reversed(ring_bot)))
    bm.faces.new(ring_top)
    return make_mesh_obj(name, bm, mat_name, smooth=False, uv_scale=uv_scale)


def make_wax_pillar_candle(
    prefix: str,
    center_xy: tuple[float, float],
    z_base: float,
    height: float,
    radius: float,
    wax_mat: str,
    seed: int = 0,
    num_drips: int = 6,
) -> list[bpy.types.Object]:
    """
    Build a thick sculpted beeswax pillar candle with scooped melted top pool,
    organic wax drip rivulets & beads, charred dark wick, and glowing teardrop flame.
    """
    objs = []
    cx, cy = center_xy

    profile = [
        (radius * 0.94, 0.0),
        (radius * 1.00, height * 0.03),
        (radius * 1.01, height * 0.25),
        (radius * 0.99, height * 0.58),
        (radius * 0.97, height * 0.88),
        (radius * 1.01, height * 0.96),
        (radius * 0.96, height * 1.00),
        (radius * 0.82, height * 0.995),
        (radius * 0.62, height * 0.965),
        (radius * 0.30, height * 0.945),
        (radius * 0.05, height * 0.942),
    ]
    body = make_lathe(
        f"{prefix}_WaxBody",
        profile,
        wax_mat,
        segs=18,
        offset=(cx, cy, z_base),
        cap_bottom=True,
        cap_top=True,
        smooth=True,
        uv_scale=2.4,
    )
    # Subtle organic rim waviness on upper candle vertices so top rim looks hand-melted
    mesh = body.data
    top_thresh = z_base + height * 0.75
    for v in mesh.vertices:
        if v.co.z > top_thresh:
            dx = v.co.x - cx
            dy = v.co.y - cy
            ang = math.atan2(dy, dx)
            t = (v.co.z - top_thresh) / max(height * 0.25, 1e-4)
            wave = (
                0.0038 * math.sin(ang * 2.0 + seed * 1.3)
                + 0.0022 * math.cos(ang * 3.0 - seed * 0.9)
            ) * t
            v.co.z += wave
    mesh.update()
    objs.append(body)

    # Melted wax drip rivulets & rounded tear beads down the outer sides
    for i in range(num_drips):
        ang = (2.0 * math.pi * i / num_drips) + 0.35 * math.sin(seed * 2.7 + i * 1.9)
        drip_len = height * (0.16 + 0.24 * ((math.sin(seed * 3.1 + i * 2.3) + 1.0) * 0.5))
        drip_len = min(drip_len, height * 0.52)
        z_top_rim = z_base + height * 0.97 + 0.003 * math.sin(ang * 2.0 + seed * 1.3)
        r_edge = radius * 0.995
        pts = []
        rads = []
        steps = 5
        for k in range(steps + 1):
            u = k / steps
            wob = 0.04 * math.sin(u * 4.5 + i + seed)
            a_u = ang + wob
            r_out = r_edge + 0.0018 + 0.0020 * math.sin(u * math.pi)
            if u < 0.15:
                r_out = radius * (0.88 + 0.8 * u)
            z_u = z_top_rim - drip_len * u
            pts.append((cx + math.cos(a_u) * r_out, cy + math.sin(a_u) * r_out, z_u))
            rad = radius * (0.068 + 0.045 * (u * u)) * (0.85 if u == 0 else 1.0)
            rads.append((rad, rad * 0.72))
        objs.append(make_tube_path(f"{prefix}_Drip_{i}", pts, rads, wax_mat, segs=6, smooth=True))
        bx, by, bz = pts[-1]
        objs.append(
            make_sphere(
                f"{prefix}_Bead_{i}",
                (bx, by, bz - 0.001),
                radius * 0.105,
                wax_mat,
                u_segs=8,
                v_segs=6,
                scale_xyz=(0.95, 0.95, 1.25),
            )
        )

    # Charred curved dark wick
    z_pool = z_base + height * 0.942
    wick_h = 0.015 + radius * 0.12
    wick_pts = [
        (cx, cy, z_pool - 0.002),
        (cx + 0.0012, cy + 0.0008, z_pool + wick_h * 0.55),
        (cx + 0.0028, cy + 0.0015, z_pool + wick_h),
    ]
    objs.append(make_tube_path(f"{prefix}_Wick", wick_pts, 0.0020, "coal_rock", segs=6, smooth=True))

    # Sculpted glowing teardrop candle flame
    flame_h = 0.040 + radius * 0.24
    flame_r = 0.0090 + radius * 0.080
    flame_profile = [
        (flame_r * 0.18, 0.000),
        (flame_r * 0.74, flame_h * 0.12),
        (flame_r * 1.00, flame_h * 0.30),
        (flame_r * 0.92, flame_h * 0.50),
        (flame_r * 0.62, flame_h * 0.72),
        (flame_r * 0.25, flame_h * 0.90),
        (flame_r * 0.04, flame_h * 1.00),
    ]
    flame = make_lathe(
        f"{prefix}_Flame",
        flame_profile,
        "glow_flame",
        segs=12,
        offset=(cx + 0.0025, cy + 0.0012, z_pool + wick_h * 0.78),
        rot_euler=(0.05, -0.04, seed * 0.7),
        cap_bottom=True,
        cap_top=True,
        smooth=True,
    )
    objs.append(flame)
    return objs


def make_mini_pine_sprig(
    prefix: str,
    origin: tuple[float, float, float],
    direction: tuple[float, float, float],
    length: float,
    width: float,
    mat_name: str = "pine_needles",
    snow_mat: str | None = None,
    seed: int = 0,
) -> list[bpy.types.Object]:
    """Delicate spruce sprig using common_export.make_pine_bough_cluster."""
    return make_pine_bough_cluster(
        prefix,
        origin=origin,
        direction=direction,
        length=length,
        width=width,
        mat_name=mat_name,
        snow_mat=snow_mat,
        seed=seed,
    )


def make_mini_pinecone(
    name: str,
    center: tuple[float, float, float],
    scale: float = 1.0,
    rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
    snow_tip: bool = False,
) -> list[bpy.types.Object]:
    """Sculpted tiered evergreen pinecone with dark woody scales and optional subtle frosted tip."""
    objs = []
    s = scale
    profile = [
        (0.003 * s, 0.000 * s),
        (0.015 * s, 0.006 * s),
        (0.012 * s, 0.011 * s),
        (0.018 * s, 0.017 * s),
        (0.014 * s, 0.022 * s),
        (0.017 * s, 0.029 * s),
        (0.012 * s, 0.034 * s),
        (0.013 * s, 0.040 * s),
        (0.008 * s, 0.046 * s),
        (0.002 * s, 0.052 * s),
    ]
    cone = make_lathe(
        name,
        profile,
        "wood_dark",
        segs=9,
        offset=center,
        rot_euler=rot_euler,
        cap_bottom=True,
        cap_top=True,
        smooth=False,
        uv_scale=4.0,
    )
    objs.append(cone)
    if snow_tip:
        # Subtle frost dusting clinging to upper crown of pinecone
        rot_m = Euler(rot_euler, "XYZ").to_matrix()
        tip_pos = Vector(center) + rot_m @ Vector((0.0, 0.0, 0.036 * s))
        objs.append(
            make_sphere(
                name + "_Frost",
                (tip_pos.x, tip_pos.y, tip_pos.z),
                0.0095 * s,
                "snow_frost",
                u_segs=8,
                v_segs=6,
                scale_xyz=(1.1, 1.1, 0.65),
                rot_euler=rot_euler,
                noise_amp=0.22,
                noise_seed=17,
            )
        )
    return objs


def make_small_bow(
    prefix: str,
    center: tuple[float, float, float],
    forward_dir: tuple[float, float, float],
    scale: float,
    mat_name: str,
    tail_scale: float = 1.0,
) -> list[bpy.types.Object]:
    """Compact 2-loop festive ribbon bow with center knot and 2 fluttering tails."""
    objs = []
    c = Vector(center)
    fwd = Vector(forward_dir).normalized()
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up)
    if right.length < 1e-4:
        right = Vector((1.0, 0.0, 0.0))
    else:
        right.normalize()
    loc_up = right.cross(fwd).normalized()

    objs.append(
        make_sphere(
            f"{prefix}_Knot",
            c + fwd * (0.004 * scale),
            0.011 * scale,
            mat_name,
            u_segs=9,
            v_segs=7,
            scale_xyz=(1.1, 0.75, 0.95),
        )
    )

    for side_sign, sname in ((-1.0, "L"), (1.0, "R")):
        pts = []
        rads = []
        steps = 12
        for k in range(steps + 1):
            u = k / steps
            theta = u * 2.0 * math.pi
            out_r = side_sign * (0.044 * scale) * (0.50 * (1.0 - math.cos(theta)))
            lift = (0.018 * scale) * math.sin(theta) + (0.008 * scale) * math.sin(theta * 0.5)
            fwd_b = (0.010 * scale) * math.sin(theta * 0.5)
            p = c + right * out_r + loc_up * lift + fwd * fwd_b
            pts.append((p.x, p.y, p.z))
            w = (0.018 * scale) * (0.35 + 0.65 * math.sin(u * math.pi))
            rads.append((w * 0.5, 0.0022 * scale))
        objs.append(make_tube_path(f"{prefix}_Loop_{sname}", pts, rads, mat_name, segs=7, smooth=True))

        t_pts = []
        t_rads = []
        for k in range(7):
            u = k / 6.0
            p = (
                c
                + right * (side_sign * (0.006 + 0.024 * u) * scale)
                - loc_up * ((0.006 + 0.052 * u) * scale * tail_scale)
                + fwd * ((0.008 + 0.008 * math.sin(u * math.pi)) * scale)
            )
            t_pts.append((p.x, p.y, p.z))
            t_rads.append(((0.011 + 0.004 * u) * scale * 0.5, 0.0020 * scale))
        objs.append(make_tube_path(f"{prefix}_Tail_{sname}", t_pts, t_rads, mat_name, segs=6, smooth=True))

    return objs


# ---------------------------------------------------------------------------
# 1. GIFT BOX (recipe 771020) — {415: 2, 419: 1}
# ---------------------------------------------------------------------------

def build_gift_box():
    reset_scene()

    # --- Part 1: Cloth (415) — Beveled crimson wrapped body, cream trim molding, gold corner piping ---
    p1 = []
    # Main softly beveled crimson wrapped lower box (0.42 x 0.42 x 0.34 m, resting cleanly at z=0)
    p1.append(make_box("Gift_BodyCore", (0, 0, 0.172), (0.420, 0.420, 0.340), "red_velvet", bevel=0.014, smooth=False, uv_scale=2.2))
    # Tailored base plinth skirt grounded flush at z=0.000
    p1.append(make_rounded_band("Gift_BasePlinth", 0.010, 0.426, 0.020, 0.015, "red_velvet", uv_scale=2.2))

    # Crisp cream knitted trim molding bands with matching rounded corners (zero poking corner triangles!)
    p1.append(make_rounded_band("Gift_TrimBottom", 0.032, 0.428, 0.022, 0.015, "cream_knit", uv_scale=3.0))
    p1.append(make_rounded_band("Gift_TrimUpper",  0.312, 0.426, 0.018, 0.015, "cream_knit", uv_scale=3.0))

    # Recessed decorative cream panel strips framing each side of the box
    for sx in (-1, 1):
        p1.append(make_box(f"Gift_SideFrameX_{sx}", (sx * 0.210, 0, 0.172), (0.008, 0.336, 0.218), "cream_knit", bevel=0.002, smooth=False, uv_scale=3.0))
        p1.append(make_box(f"Gift_SideInsetX_{sx}", (sx * 0.212, 0, 0.172), (0.008, 0.312, 0.194), "red_velvet", bevel=0.003, smooth=False, uv_scale=2.2))
    for sy in (-1, 1):
        p1.append(make_box(f"Gift_SideFrameY_{sy}", (0, sy * 0.210, 0.172), (0.336, 0.008, 0.218), "cream_knit", bevel=0.002, smooth=False, uv_scale=3.0))
        p1.append(make_box(f"Gift_SideInsetY_{sy}", (0, sy * 0.212, 0.172), (0.312, 0.008, 0.194), "red_velvet", bevel=0.003, smooth=False, uv_scale=2.2))

    # Delicate antique gold corner piping & matching rounded gold waist beads
    for sx in (-1, 1):
        for sy in (-1, 1):
            p1.append(
                make_cylinder(
                    f"Gift_CornerPipe_{sx}_{sy}",
                    (sx * 0.206, sy * 0.206, 0.008),
                    (sx * 0.206, sy * 0.206, 0.336),
                    0.0072,
                    0.0072,
                    "gold_metal",
                    segs=10,
                )
            )
            p1.append(
                make_sphere(
                    f"Gift_CornerFoot_{sx}_{sy}",
                    (sx * 0.206, sy * 0.206, 0.006),
                    0.0085,
                    "gold_metal",
                    u_segs=9,
                    v_segs=7,
                    scale_xyz=(1.0, 1.0, 0.72),
                )
            )
    p1.append(make_rounded_band("Gift_GoldPipeLow", 0.020, 0.431, 0.006, 0.015, "gold_metal", uv_scale=3.0))
    p1.append(make_rounded_band("Gift_GoldPipeMid", 0.044, 0.430, 0.005, 0.015, "gold_metal", uv_scale=3.0))
    p1.append(make_rounded_band("Gift_GoldPipeTop", 0.322, 0.429, 0.005, 0.015, "gold_metal", uv_scale=3.0))

    # --- Part 2: Cloth (415) — Fitted overhanging beveled lid (0.46 x 0.46 x 0.105 m, z=0.335..0.440) ---
    p2 = []
    p2.append(make_box("Gift_LidMain", (0, 0, 0.3875), (0.460, 0.460, 0.105), "red_paint", bevel=0.014, smooth=False, uv_scale=2.0))
    # Subtle inset velvet top panel cleanly flush inside the lid's beveled edge
    p2.append(make_rounded_band("Gift_LidCrown", 0.4405, 0.428, 0.005, 0.012, "red_velvet", uv_scale=2.4))
    # Crisp flush-wrapped lid skirt accent trim (matching corner radius -> zero poking corners!)
    p2.append(make_rounded_band("Gift_LidGoldLip",     0.340, 0.463, 0.009, 0.016, "gold_metal", uv_scale=3.0))
    p2.append(make_rounded_band("Gift_LidCreamStripe", 0.354, 0.462, 0.010, 0.016, "cream_knit", uv_scale=3.0))

    # --- Part 3: DuctTape (419) — Wide gleaming gold cross ribbons, lush 6-loop bow, curled tails, pine & holly ---
    p3 = []
    rw = 0.068
    # Cross ribbon bands wrapping body & stepping smoothly over overhanging lid
    p3.append(make_box("Gift_RibbonBodyX", (0, 0, 0.172), (0.434, rw, 0.336), "gold_metal", bevel=0.003, uv_scale=2.5))
    p3.append(make_box("Gift_RibbonBodyY", (0, 0, 0.172), (rw, 0.434, 0.336), "gold_metal", bevel=0.003, uv_scale=2.5))
    p3.append(make_box("Gift_RibbonLidX",  (0, 0, 0.391), (0.468, rw, 0.111), "gold_metal", bevel=0.004, uv_scale=2.5))
    p3.append(make_box("Gift_RibbonLidY",  (0, 0, 0.391), (rw, 0.468, 0.111), "gold_metal", bevel=0.004, uv_scale=2.5))

    # Stitched antique-brass raised trim edging along ribbon margins
    for sign in (-1, 1):
        off = sign * (rw * 0.5 - 0.004)
        p3.append(make_box(f"Gift_RibEdgeLidX_{sign}",  (0, off, 0.391), (0.470, 0.005, 0.113), "brass_antique", bevel=0.0015))
        p3.append(make_box(f"Gift_RibEdgeLidY_{sign}",  (off, 0, 0.391), (0.005, 0.470, 0.113), "brass_antique", bevel=0.0015))
        p3.append(make_box(f"Gift_RibEdgeBodyX_{sign}", (0, off, 0.172), (0.436, 0.005, 0.336), "brass_antique", bevel=0.0015))
        p3.append(make_box(f"Gift_RibEdgeBodyY_{sign}", (off, 0, 0.172), (0.005, 0.436, 0.336), "brass_antique", bevel=0.0015))

    # Lush 6-loop sculpted curved gift bow centered on top of lid (z = 0.445..0.552 m)
    bow_base = Vector((0.0, 0.0, 0.445))
    # 4 voluptuous wide primary outer loops
    outer_specs = [
        ( 34.0, 0.148, 0.102, 0.072,  0.08),
        (146.0, 0.148, 0.102, 0.072, -0.08),
        (214.0, 0.148, 0.102, 0.072,  0.08),
        (326.0, 0.148, 0.102, 0.072, -0.08),
    ]
    for idx, (az_deg, reach, h, w, tilt) in enumerate(outer_specs):
        p3.append(
            make_bow_loop(
                f"Gift_BowOuter_{idx}",
                bow_base,
                math.radians(az_deg),
                reach,
                h,
                w,
                0.0075,
                "gold_metal",
                tilt_rad=tilt,
                steps=24,
            )
        )
    # 2 plush elevated inner crown loops filling left/right bouquet while leaving front holly jewel clear!
    inner_specs = [
        (  0.0, 0.112, 0.106, 0.058,  0.06),
        (180.0, 0.112, 0.106, 0.058, -0.06),
    ]
    for idx, (az_deg, reach, h, w, tilt) in enumerate(inner_specs):
        p3.append(
            make_bow_loop(
                f"Gift_BowInner_{idx}",
                bow_base + Vector((0, 0, 0.005)),
                math.radians(az_deg),
                reach,
                h,
                w,
                0.0070,
                "gold_metal",
                tilt_rad=tilt,
                steps=22,
            )
        )

    # Plush sculpted ribbon knot cushion + pinched wrap strap
    p3.append(
        make_sphere(
            "Gift_BowKnot",
            (0.0, 0.0, 0.465),
            0.033,
            "gold_metal",
            u_segs=14,
            v_segs=10,
            scale_xyz=(1.15, 0.96, 0.76),
        )
    )
    p3.append(
        make_tube_path(
            "Gift_BowKnotWrap",
            [
                (-0.026, -0.016, 0.448),
                (-0.028,  0.000, 0.480),
                ( 0.000,  0.016, 0.490),
                ( 0.028,  0.000, 0.480),
                ( 0.026, -0.016, 0.448),
            ],
            [(0.015, 0.004)] * 5,
            "brass_antique",
            segs=8,
            smooth=True,
        )
    )

    # 2 gracefully curled fluttering satin ribbon tails with classic V-notched swallowtail cuts!
    for tname, sx in (("Gift_TailLeft", -1.0), ("Gift_TailRight", 1.0)):
        t_pts = [
            (sx * 0.018, 0.024, 0.452),
            (sx * 0.056, 0.072, 0.453),
            (sx * 0.092, 0.132, 0.450),
            (sx * 0.118, 0.194, 0.450),
            (sx * 0.130, 0.232, 0.442),
            (sx * 0.135, 0.240, 0.408),
            (sx * 0.132, 0.238, 0.364),
            (sx * 0.142, 0.243, 0.324),
            (sx * 0.154, 0.252, 0.296),
        ]
        t_widths = [0.024, 0.036, 0.044, 0.048, 0.050, 0.050, 0.052, 0.054, 0.054]
        t_bins = [
            (sx * 0.85, -0.52, 0.0),
            (sx * 0.85, -0.52, 0.0),
            (sx * 0.90, -0.44, 0.0),
            (sx * 0.95, -0.30, 0.0),
            (sx * 0.98, -0.18, 0.0),
            (sx * 1.00,  0.00, 0.0),
            (sx * 0.99,  0.08, 0.0),
            (sx * 0.96,  0.16, 0.0),
            (sx * 0.93,  0.24, 0.0),
        ]
        p3.append(
            make_flat_ribbon_strip(
                tname,
                t_pts,
                t_widths,
                0.0062,
                t_bins,
                "gold_metal",
                segs_profile=8,
                smooth=True,
                swallowtail_end=True,
            )
        )

    # Fresh pine sprigs + 3 bright glossy crimson holly berries tucked snugly at the front of the bow knot
    p3.extend(
        make_mini_pine_sprig(
            "Gift_PineTwigA",
            origin=(0.012, 0.036, 0.456),
            direction=(0.64, 0.74, 0.25),
            length=0.140,
            width=0.030,
            mat_name="pine_needles",
            seed=11,
        )
    )
    p3.extend(
        make_mini_pine_sprig(
            "Gift_PineTwigB",
            origin=(-0.010, 0.034, 0.456),
            direction=(-0.70, 0.68, 0.25),
            length=0.128,
            width=0.028,
            mat_name="pine_dark",
            seed=19,
        )
    )
    p3.extend(
        make_mini_pine_sprig(
            "Gift_PineTwigC",
            origin=(0.000, 0.040, 0.458),
            direction=(0.14, 0.96, 0.20),
            length=0.098,
            width=0.024,
            mat_name="pine_needles",
            seed=23,
        )
    )
    for idx, (bx, by, bz, br) in enumerate([
        ( 0.002, 0.048, 0.470, 0.0150),
        (-0.016, 0.046, 0.460, 0.0135),
        ( 0.018, 0.044, 0.461, 0.0130),
    ]):
        p3.append(make_sphere(f"Gift_HollyBerry_{idx}", (bx, by, bz), br, "holly_berry", u_segs=10, v_segs=8))

    stats = export_sotfmesh(
        "gift_box",
        [
            ("GiftBox_Body", 415, True, p1),
            ("GiftBox_Lid", 415, True, p2),
            ("GiftBox_RibbonBow", 419, True, p3),
        ],
        check_ingredients={415: 2, 419: 1},
    )
    render_hero_preview("gift_box", is_wall=False, azimuth_deg=-30.0, elev_deg=24.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 2. LANTERN (recipe 771080) — {392: 1, 415: 1}
# ---------------------------------------------------------------------------

def build_lantern():
    reset_scene()

    post_bot = 0.078
    post_top = 0.084
    z_deck = 0.070
    z_eave = 0.312

    # Hinged front door on right-front post (+0.081, +0.081), swung gracefully open 114 deg
    door_hinge_x = 0.081
    door_hinge_y = 0.081
    door_w = 0.140
    door_open_rad = math.radians(114.0)
    door_dir = Vector((-math.cos(door_open_rad), math.sin(door_open_rad), 0.0)).normalized()
    door_norm = Vector((-door_dir.y, door_dir.x, 0.0)).normalized()

    def door_pt(u: float, z: float, offset_n: float = 0.0) -> Vector:
        return Vector((door_hinge_x, door_hinge_y, z)) + door_dir * (u * door_w) + door_norm * offset_n

    # --- Part 1: Stick (392) — Cedar & forged-iron base, 4 tapered posts, mullions, open door frame, reflector, roof, chimney, bail, sprig ---
    p1 = []

    # Tiered beveled cedar & forged-iron square base (z = 0.000..0.072)
    for sx in (-1, 1):
        for sy in (-1, 1):
            p1.append(make_box(f"Lantern_Foot_{sx}_{sy}", (sx * 0.098, sy * 0.098, 0.008), (0.040, 0.040, 0.016), "iron_forged", bevel=0.004))
    p1.append(make_box("Lantern_BaseIronLower", (0, 0, 0.016), (0.228, 0.228, 0.016), "iron_forged", bevel=0.004, uv_scale=2.4))
    p1.append(make_box("Lantern_BaseWoodTier",  (0, 0, 0.039), (0.210, 0.210, 0.032), "wood_dark", bevel=0.006, uv_scale=2.2))
    p1.append(make_box("Lantern_BaseIronDeck",  (0, 0, 0.062), (0.194, 0.194, 0.018), "iron_forged", bevel=0.004, uv_scale=2.4))

    for sx in (-1, 1):
        for sy in (-1, 1):
            p1.append(make_sphere(f"Lantern_BaseStudX_{sx}_{sy}", (sx * 0.106, sy * 0.076, 0.039), 0.0055, "brass_antique", u_segs=8, v_segs=6))
            p1.append(make_sphere(f"Lantern_BaseStudY_{sx}_{sy}", (sx * 0.076, sy * 0.106, 0.039), 0.0055, "brass_antique", u_segs=8, v_segs=6))

    # Antique brass interior candle saucer resting on the deck
    saucer_prof = [
        (0.036, 0.000),
        (0.044, 0.003),
        (0.056, 0.011),
        (0.058, 0.014),
        (0.053, 0.015),
        (0.045, 0.008),
        (0.034, 0.006),
        (0.005, 0.006),
    ]
    p1.append(make_lathe("Lantern_CandleSaucer", saucer_prof, "brass_antique", segs=20, offset=(0, 0, 0.070)))

    # 4 sleek tapered corner iron posts + decorative brass collar rings
    for sx in (-1, 1):
        for sy in (-1, 1):
            p0 = (sx * post_bot, sy * post_bot, z_deck)
            p1_pt = (sx * post_top, sy * post_top, z_eave)
            p1.append(make_cylinder(f"Lantern_Post_{sx}_{sy}", p0, p1_pt, 0.0095, 0.0085, "iron_forged", segs=8))
            for frac, cname in ((0.06, "Bot"), (0.94, "Top")):
                cx_p = sx * (post_bot + (post_top - post_bot) * frac)
                cy_p = sy * (post_bot + (post_top - post_bot) * frac)
                cz_p = z_deck + (z_eave - z_deck) * frac
                p1.append(make_cylinder(f"Lantern_PostRing_{cname}_{sx}_{sy}", (cx_p, cy_p, cz_p - 0.006), (cx_p, cy_p, cz_p + 0.006), 0.012, 0.012, "brass_antique", segs=10))

    # Horizontal upper & lower window sill rails
    for z_rail, r_xy, tag in ((z_deck + 0.005, post_bot, "Low"), (z_eave - 0.005, post_top, "Top")):
        for sy in (-1, 1):
            p1.append(make_cylinder(f"Lantern_RailX_{tag}_{sy}", (-r_xy, sy * r_xy, z_rail), (r_xy, sy * r_xy, z_rail), 0.0065, 0.0065, "iron_forged", segs=8))
        for sx in (-1, 1):
            p1.append(make_cylinder(f"Lantern_RailY_{tag}_{sx}", (sx * r_xy, -r_xy, z_rail), (sx * r_xy, r_xy, z_rail), 0.0065, 0.0065, "iron_forged", segs=8))

    # Decorative cross-mullions on BOTH exterior & interior of Left, Right, and Back panes
    # so the gothic wrought-iron lattice reads richly inside the lantern chamber too!
    z_m0 = z_deck + 0.010
    z_m1 = z_eave - 0.010
    z_mid = (z_m0 + z_m1) * 0.5
    xy_out0, xy_out1 = post_bot + 0.002, post_top + 0.002
    xy_out_m = (xy_out0 + xy_out1) * 0.5
    xy_in = 0.069  # neatly just inside the glass panes (glass sits at 0.074)

    for sx in (-1, 1):
        # Exterior X-mullions
        p1.append(make_cylinder(f"Lantern_MulX_A_{sx}", (sx * xy_out0, -xy_out0 * 0.92, z_m0), (sx * xy_out1,  xy_out1 * 0.92, z_m1), 0.0040, 0.0040, "iron_forged", segs=8))
        p1.append(make_cylinder(f"Lantern_MulX_B_{sx}", (sx * xy_out0,  xy_out0 * 0.92, z_m0), (sx * xy_out1, -xy_out1 * 0.92, z_m1), 0.0040, 0.0040, "iron_forged", segs=8))
        p1.append(make_cylinder(f"Lantern_MulX_H_{sx}", (sx * xy_out_m, -xy_out_m * 0.94, z_mid), (sx * xy_out_m, xy_out_m * 0.94, z_mid), 0.0035, 0.0035, "iron_forged", segs=8))
        p1.append(make_sphere(f"Lantern_RosetteX_{sx}", (sx * (xy_out_m + 0.002), 0.0, z_mid), 0.0075, "brass_antique", u_segs=9, v_segs=7))
        # Interior slender X-mullions
        p1.append(make_cylinder(f"Lantern_InMulX_A_{sx}", (sx * xy_in, -0.066, z_m0), (sx * xy_in,  0.066, z_m1), 0.0030, 0.0030, "iron_forged", segs=6))
        p1.append(make_cylinder(f"Lantern_InMulX_B_{sx}", (sx * xy_in,  0.066, z_m0), (sx * xy_in, -0.066, z_m1), 0.0030, 0.0030, "iron_forged", segs=6))

    # Back (-Y) exterior + interior cross mullions
    p1.append(make_cylinder("Lantern_MulBack_A", (-xy_out0 * 0.92, -xy_out0, z_m0), ( xy_out1 * 0.92, -xy_out1, z_m1), 0.0040, 0.0040, "iron_forged", segs=8))
    p1.append(make_cylinder("Lantern_MulBack_B", ( xy_out0 * 0.92, -xy_out0, z_m0), (-xy_out1 * 0.92, -xy_out1, z_m1), 0.0040, 0.0040, "iron_forged", segs=8))
    p1.append(make_cylinder("Lantern_MulBack_H", (-xy_out_m * 0.94, -xy_out_m, z_mid), (xy_out_m * 0.94, -xy_out_m, z_mid), 0.0035, 0.0035, "iron_forged", segs=8))
    p1.append(make_sphere("Lantern_RosetteBack", (0.0, -(xy_out_m + 0.002), z_mid), 0.0075, "brass_antique", u_segs=9, v_segs=7))
    p1.append(make_cylinder("Lantern_InMulBack_A", (-0.066, -xy_in, z_m0), ( 0.066, -xy_in, z_m1), 0.0032, 0.0032, "iron_forged", segs=6))
    p1.append(make_cylinder("Lantern_InMulBack_B", ( 0.066, -xy_in, z_m0), (-0.066, -xy_in, z_m1), 0.0032, 0.0032, "iron_forged", segs=6))

    # Authentic vintage hammered-iron & antique-brass flame sconce reflector plate mounted inside the
    # back wall spanning behind the upper candle & flame so the golden teardrop flame pops with crisp contrast
    # from front AND 3/4 angles!
    p1.append(
        make_cylinder(
            "Lantern_ReflectorRim",
            (0.0, -0.070, 0.236),
            (0.0, -0.064, 0.236),
            0.056,
            0.054,
            "iron_forged",
            segs=20,
        )
    )
    p1.append(
        make_cylinder(
            "Lantern_ReflectorBrassRing",
            (0.0, -0.066, 0.236),
            (0.0, -0.0615, 0.236),
            0.048,
            0.046,
            "brass_antique",
            segs=20,
        )
    )
    p1.append(
        make_cylinder(
            "Lantern_ReflectorCore",
            (0.0, -0.063, 0.236),
            (0.0, -0.0595, 0.236),
            0.041,
            0.039,
            "iron_forged",
            segs=20,
        )
    )

    # Hinged wrought-iron front door frame swung gracefully open on right front post
    zd0, zd1 = z_deck + 0.012, z_eave - 0.012
    zd_mid = (zd0 + zd1) * 0.5
    p1.append(make_cylinder("Lantern_DoorStileHinge", door_pt(0.0, zd0), door_pt(0.0, zd1), 0.0055, 0.0055, "iron_forged", segs=8))
    p1.append(make_cylinder("Lantern_DoorStileLatch", door_pt(1.0, zd0), door_pt(1.0, zd1), 0.0055, 0.0055, "iron_forged", segs=8))
    p1.append(make_cylinder("Lantern_DoorRailBot",    door_pt(0.0, zd0), door_pt(1.0, zd0), 0.0055, 0.0055, "iron_forged", segs=8))
    p1.append(make_cylinder("Lantern_DoorRailTop",    door_pt(0.0, zd1), door_pt(1.0, zd1), 0.0055, 0.0055, "iron_forged", segs=8))
    # Cross mullions on both sides of open door
    for off_n, tag in ((0.004, "Out"), (-0.005, "In")):
        p1.append(make_cylinder(f"Lantern_DoorMulA_{tag}", door_pt(0.04, zd0 + 0.004, off_n), door_pt(0.96, zd1 - 0.004, off_n), 0.0032, 0.0032, "iron_forged", segs=6))
        p1.append(make_cylinder(f"Lantern_DoorMulB_{tag}", door_pt(0.96, zd0 + 0.004, off_n), door_pt(0.04, zd1 - 0.004, off_n), 0.0032, 0.0032, "iron_forged", segs=6))
    p1.append(make_sphere("Lantern_DoorRosette", door_pt(0.50, zd_mid, 0.005), 0.0065, "brass_antique", u_segs=9, v_segs=7))
    for hz in (zd0 + 0.036, zd1 - 0.036):
        p1.append(make_cylinder(f"Lantern_Hinge_{hz:.2f}", door_pt(0.0, hz - 0.010, 0.003), door_pt(0.0, hz + 0.010, 0.003), 0.006, 0.006, "brass_antique", segs=8))
    p1.append(make_sphere("Lantern_LatchKnob", door_pt(1.03, zd_mid, 0.006), 0.007, "brass_antique", u_segs=9, v_segs=7))

    # Overhanging tiered forged-iron roof cap (smooth single-slope hipped pyramid with crisp hip ribs!)
    p1.append(make_box("Lantern_RoofEaveLower", (0, 0, 0.318), (0.246, 0.246, 0.016), "iron_forged", bevel=0.004, uv_scale=2.4))
    p1.append(make_box("Lantern_RoofEaveStep",  (0, 0, 0.330), (0.226, 0.226, 0.012), "iron_forged", bevel=0.004, uv_scale=2.4))

    # Clean single-plane 4-sided hipped iron lantern roof (zero horizontal faceting bands!)
    bm_roof = bmesh.new()
    hw0, z0 = 0.114, 0.334
    hw1, z1 = 0.050, 0.408
    r_bot = [
        bm_roof.verts.new((-hw0, -hw0, z0)),
        bm_roof.verts.new(( hw0, -hw0, z0)),
        bm_roof.verts.new(( hw0,  hw0, z0)),
        bm_roof.verts.new((-hw0,  hw0, z0)),
    ]
    r_top = [
        bm_roof.verts.new((-hw1, -hw1, z1)),
        bm_roof.verts.new(( hw1, -hw1, z1)),
        bm_roof.verts.new(( hw1,  hw1, z1)),
        bm_roof.verts.new((-hw1,  hw1, z1)),
    ]
    for i in range(4):
        ni = (i + 1) % 4
        bm_roof.faces.new((r_bot[i], r_bot[ni], r_top[ni], r_top[i]))
    bm_roof.faces.new(list(reversed(r_bot)))
    bm_roof.faces.new(r_top)
    p1.append(make_mesh_obj("Lantern_RoofPyramid", bm_roof, "iron_forged", smooth=False, uv_scale=2.6))

    # 4 crisp forged-iron corner hip ribs + brass mid-roof decorative flange collar
    for sx in (-1, 1):
        for sy in (-1, 1):
            p1.append(make_cylinder(f"Lantern_RoofRib_{sx}_{sy}", (sx * hw0, sy * hw0, z0 + 0.002), (sx * hw1, sy * hw1, z1 + 0.002), 0.0062, 0.0052, "iron_forged", segs=8))
    p1.append(make_box("Lantern_RoofCrown", (0, 0, 0.412), (0.108, 0.108, 0.014), "iron_forged", bevel=0.003))

    # Vented antique-brass finial chimney (z = 0.418..0.484)
    p1.append(make_lathe("Lantern_ChimneyBase", [(0.046, 0.0), (0.042, 0.008), (0.036, 0.014)], "brass_antique", segs=18, offset=(0, 0, 0.418)))
    p1.append(make_cylinder("Lantern_ChimneyCore", (0, 0, 0.428), (0, 0, 0.456), 0.025, 0.025, "iron_forged", segs=14))
    for i in range(8):
        a = 2.0 * math.pi * i / 8.0
        vx, vy = math.cos(a) * 0.033, math.sin(a) * 0.033
        p1.append(make_cylinder(f"Lantern_VentStrut_{i}", (vx, vy, 0.428), (vx, vy, 0.456), 0.0038, 0.0038, "brass_antique", segs=6))
    cap_prof = [
        (0.044, 0.000),
        (0.046, 0.005),
        (0.038, 0.012),
        (0.020, 0.018),
        (0.008, 0.022),
        (0.012, 0.027),
        (0.003, 0.033),
    ]
    p1.append(make_lathe("Lantern_ChimneyCap", cap_prof, "brass_antique", segs=18, offset=(0, 0, 0.454)))

    # Graceful arched hanging bail handle on top (peaks cleanly at z = 0.520 m)
    for sx in (-1, 1):
        p1.append(make_sphere(f"Lantern_HandleLug_{sx}", (sx * 0.056, 0.0, 0.414), 0.009, "brass_antique", u_segs=9, v_segs=7))
    bail_pts = []
    steps_b = 20
    for k in range(steps_b + 1):
        u = k / steps_b
        ang = math.pi * (1.0 - u)
        bx = math.cos(ang) * 0.068 * (0.84 + 0.16 * math.sin(ang))
        bz = 0.414 + 0.104 * math.pow(math.sin(ang), 0.78)
        if abs(u - 0.5) < 0.12:
            bz += 0.005 * math.cos((u - 0.5) / 0.12 * math.pi * 0.5)
        bail_pts.append((bx, 0.0, bz))
    p1.append(make_tube_path("Lantern_BailHandle", bail_pts, 0.0046, "iron_forged", segs=8, smooth=True))

    # Festive sprig of pine needles + holly berries + small red bow perched neatly on front-left roof corner eave
    corner_orig = (-0.106, 0.106, 0.340)
    p1.extend(
        make_mini_pine_sprig(
            "Lantern_PineA",
            origin=corner_orig,
            direction=(-0.22, 0.92, -0.18),
            length=0.095,
            width=0.022,
            mat_name="pine_needles",
            seed=21,
        )
    )
    p1.extend(
        make_mini_pine_sprig(
            "Lantern_PineB",
            origin=corner_orig,
            direction=(-0.92, 0.25, -0.16),
            length=0.090,
            width=0.021,
            mat_name="pine_dark",
            seed=27,
        )
    )
    p1.extend(
        make_mini_pine_sprig(
            "Lantern_PineC",
            origin=corner_orig,
            direction=(-0.45, 0.45, 0.72),
            length=0.072,
            width=0.018,
            mat_name="pine_needles",
            seed=33,
        )
    )
    for idx, (ox, oy, oz, br) in enumerate([
        (-0.114, 0.116, 0.346, 0.0095),
        (-0.102, 0.120, 0.339, 0.0088),
        (-0.120, 0.106, 0.338, 0.0085),
        (-0.108, 0.110, 0.353, 0.0078),
    ]):
        p1.append(make_sphere(f"Lantern_Holly_{idx}", (ox, oy, oz), br, "holly_berry", u_segs=9, v_segs=7))
    p1.extend(make_small_bow("Lantern_CornerBow", (-0.110, 0.114, 0.343), (-0.70, 0.70, 0.18), scale=0.82, mat_name="red_paint", tail_scale=0.82))

    # --- Part 2: Cloth (415) — Softly glowing warm amber glass chamber + sculpted beeswax candle, drips, wick, flame ---
    p2 = []
    glass_h = (z_eave - z_deck) - 0.020
    glass_z = (z_deck + z_eave) * 0.5
    glass_w = 0.144
    glass_inset = 0.074
    p2.append(make_box("Lantern_GlassLeft",  (-glass_inset, 0.0, glass_z), (0.005, glass_w, glass_h), "glass_warm", bevel=0.001))
    p2.append(make_box("Lantern_GlassRight", ( glass_inset, 0.0, glass_z), (0.005, glass_w, glass_h), "glass_warm", bevel=0.001))
    p2.append(make_box("Lantern_GlassBack",  (0.0, -glass_inset, glass_z), (glass_w, 0.005, glass_h), "glass_warm", bevel=0.001))

    door_center = door_pt(0.5, zd_mid, -0.0005)
    door_yaw = math.atan2(door_dir.y, door_dir.x)
    p2.append(
        make_box(
            "Lantern_GlassDoor",
            (door_center.x, door_center.y, door_center.z),
            (door_w - 0.012, 0.0040, (zd1 - zd0) - 0.012),
            "glass_warm",
            rot_euler=(0.0, 0.0, door_yaw),
            bevel=0.001,
        )
    )

    # Thick sculpted cream beeswax pillar candle inside + melted wax drips + dark wick + radiant teardrop flame
    p2.extend(
        make_wax_pillar_candle(
            "Lantern_Candle",
            center_xy=(0.0, 0.0),
            z_base=0.076,
            height=0.148,
            radius=0.036,
            wax_mat="wax_cream",
            seed=7,
            num_drips=7,
        )
    )

    stats = export_sotfmesh(
        "lantern",
        [
            ("Lantern_Frame", 392, True, p1),
            ("Lantern_GlassAndCandle", 415, True, p2),
        ],
        check_ingredients={392: 1, 415: 1},
    )
    render_hero_preview("lantern", is_wall=False, azimuth_deg=-28.0, elev_deg=17.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 3. CANDLE TRIO (recipe 771140) — {392: 1, 415: 1}
# ---------------------------------------------------------------------------

def build_candle_trio():
    reset_scene()

    # --- Part 1: Stick (392) — Hand-carved circular wooden platter, brass rim, lush pine garland, pinecones, frost, holly ---
    p1 = []

    platter_prof = [
        (0.158, 0.000),
        (0.172, 0.004),
        (0.194, 0.015),
        (0.205, 0.026),
        (0.204, 0.034),
        (0.194, 0.036),
        (0.180, 0.030),
        (0.160, 0.025),
        (0.006, 0.025),
    ]
    p1.append(make_lathe("Trio_PlatterWood", platter_prof, "wood_carved", segs=32, offset=(0, 0, 0.0), uv_scale=2.2))

    rim_prof = [
        (0.202, 0.024),
        (0.210, 0.028),
        (0.211, 0.033),
        (0.206, 0.038),
        (0.198, 0.037),
        (0.196, 0.033),
        (0.202, 0.031),
    ]
    p1.append(make_lathe("Trio_BrassRim", rim_prof, "brass_antique", segs=32, offset=(0, 0, 0.0), cap_bottom=False, cap_top=False))

    candle_layout = [
        ("Tall",   (-0.044, -0.028), 0.280, 0.042, "wax_red",   13),
        ("Medium", ( 0.054,  0.014), 0.210, 0.039, "wax_cream", 29),
        ("Short",  (-0.022,  0.064), 0.150, 0.036, "wax_red",   43),
    ]
    for cname, (cx, cy), _, crad, _, _ in candle_layout:
        coaster_prof = [
            (crad + 0.007, 0.000),
            (crad + 0.010, 0.005),
            (crad + 0.008, 0.007),
            (crad + 0.002, 0.004),
            (0.004,        0.004),
        ]
        p1.append(make_lathe(f"Trio_Coaster_{cname}", coaster_prof, "brass_antique", segs=18, offset=(cx, cy, 0.024)))

    # Subtle evergreen garland base ring nestled inside platter rim to give zero bald spots
    ring_pts = [
        (math.cos(2.0 * math.pi * k / 24.0) * 0.156, math.sin(2.0 * math.pi * k / 24.0) * 0.156, 0.038)
        for k in range(24)
    ]
    p1.append(make_tube_path("Trio_GarlandCore", ring_pts, [(0.015, 0.011)] * len(ring_pts), "pine_dark", segs=7, closed=True, smooth=True, uv_scale=4.0))

    # 22 lush overlapping feathery evergreen pine sprigs ringing the platter with delicate frosted snow tips!
    num_sprigs = 22
    for i in range(num_sprigs):
        ang = 2.0 * math.pi * i / num_sprigs
        r_ring = 0.140 + 0.014 * (i % 2)
        ox = math.cos(ang) * r_ring
        oy = math.sin(ang) * r_ring
        oz = 0.034 + 0.006 * (i % 2)
        tang = Vector((-math.sin(ang), math.cos(ang), 0.0))
        rad = Vector((math.cos(ang), math.sin(ang), 0.0))
        dir_v = (tang * (0.76 if i % 2 == 0 else 0.56) + rad * (0.42 if i % 2 == 0 else 0.65) + Vector((0, 0, 0.30 if i % 2 == 0 else 0.18))).normalized()
        mat = "pine_needles" if (i % 2 == 0) else "pine_dark"
        snow = "snow_frost" if (i % 3 == 0) else None
        p1.extend(
            make_mini_pine_sprig(
                f"Trio_Garland_{i}",
                origin=(ox, oy, oz),
                direction=(dir_v.x, dir_v.y, dir_v.z),
                length=0.104 if i % 2 == 0 else 0.090,
                width=0.030,
                mat_name=mat,
                snow_mat=snow,
                seed=50 + i * 7,
            )
        )

    # 5 miniature sculpted frosted pinecones tucked organically into the pine ring
    for i in range(5):
        ang = 2.0 * math.pi * i / 5.0 + 0.32
        r_pc = 0.160
        px, py, pz = math.cos(ang) * r_pc, math.sin(ang) * r_pc, 0.044
        p1.extend(
            make_mini_pinecone(
                f"Trio_Pinecone_{i}",
                center=(px, py, pz),
                scale=0.95 + 0.12 * (i % 2),
                rot_euler=(0.78 * math.sin(ang), -0.78 * math.cos(ang), ang),
                snow_tip=(i % 2 == 0),
            )
        )

    # 6 vibrant clusters of glossy crimson holly berries around the garland
    for i in range(6):
        ang = 2.0 * math.pi * i / 6.0 + 0.08
        r_b = 0.158
        bx, by, bz = math.cos(ang) * r_b, math.sin(ang) * r_b, 0.056
        for j, (dx, dy, dz, br) in enumerate([
            ( 0.000,  0.000,  0.006, 0.0102),
            ( 0.012,  0.006,  0.000, 0.0092),
            (-0.010,  0.009,  0.001, 0.0088),
            ( 0.002, -0.011,  0.002, 0.0082),
        ]):
            p1.append(make_sphere(f"Trio_Berry_{i}_{j}", (bx + dx, by + dy, bz + dz), br, "holly_berry", u_segs=8, v_segs=6))

    # --- Part 2: Cloth (415) — 3 staggered sculpted beeswax pillar candles + dainty gold ribbon tie + wicks + flames ---
    p2 = []
    for cname, (cx, cy), ch, crad, wmat, seed in candle_layout:
        p2.extend(
            make_wax_pillar_candle(
                f"Trio_Candle_{cname}",
                center_xy=(cx, cy),
                z_base=0.028,
                height=ch,
                radius=crad,
                wax_mat=wmat,
                seed=seed,
                num_drips=6,
            )
        )

    # Dainty satin-gold ribbon tie wrapped around tall crimson candle with petite bow
    tx, ty = candle_layout[0][1]
    tr = candle_layout[0][3] + 0.002
    z_tie = 0.028 + 0.125
    band_prof = [
        (tr - 0.001, -0.011),
        (tr + 0.002, -0.009),
        (tr + 0.0025, 0.000),
        (tr + 0.002,  0.009),
        (tr - 0.001,  0.011),
    ]
    p2.append(make_lathe("Trio_GoldRibbonBand", band_prof, "gold_metal", segs=22, offset=(tx, ty, z_tie), cap_bottom=False, cap_top=False))
    bow_ang = math.radians(125.0)
    bow_dir = (math.cos(bow_ang), math.sin(bow_ang), 0.0)
    bow_pos = (tx + math.cos(bow_ang) * (tr + 0.004), ty + math.sin(bow_ang) * (tr + 0.004), z_tie)
    p2.extend(make_small_bow("Trio_TallCandleBow", bow_pos, bow_dir, scale=0.78, mat_name="gold_metal"))

    stats = export_sotfmesh(
        "candle_trio",
        [
            ("CandleTrio_PlatterGarland", 392, True, p1),
            ("CandleTrio_Candles", 415, True, p2),
        ],
        check_ingredients={392: 1, 415: 1},
    )
    render_hero_preview("candle_trio", is_wall=False, azimuth_deg=-26.0, elev_deg=26.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 4. GREETING SIGN (recipe 771100) — {395: 1, 392: 2}
# ---------------------------------------------------------------------------

def _make_sign_post_with_braces(side_label: str, x_pos: float) -> list[bpy.types.Object]:
    """Build one stout notched bark timber post with crossed angled ground-brace feet & iron bolts."""
    objs = []
    post_prof = [
        (0.052, 0.000),
        (0.050, 0.060),
        (0.048, 0.450),
        (0.047, 0.800),
        (0.045, 1.260),
        (0.039, 1.320),
        (0.045, 1.375),
        (0.044, 1.425),
        (0.034, 1.445),
    ]
    objs.append(make_lathe(f"Sign_Post_{side_label}", post_prof, "wood_bark", segs=14, offset=(x_pos, 0.0, 0.0), uv_scale=1.6))

    objs.append(make_box(f"Sign_FootY_{side_label}", (x_pos, 0.0, 0.028), (0.105, 0.480, 0.056), "wood_dark", bevel=0.008, uv_scale=1.8))
    objs.append(make_box(f"Sign_FootX_{side_label}", (x_pos, 0.0, 0.024), (0.240, 0.115, 0.048), "wood_dark", bevel=0.008, uv_scale=1.8))

    for sy, btag in ((-1, "Back"), (1, "Front")):
        objs.append(
            make_cylinder(
                f"Sign_KneeY_{side_label}_{btag}",
                (x_pos, sy * 0.200, 0.046),
                (x_pos, sy * 0.036, 0.295),
                0.026,
                0.024,
                "wood_dark",
                segs=8,
            )
        )
        objs.append(make_cylinder(f"Sign_BoltBase_{side_label}_{btag}", (x_pos - 0.032, sy * 0.185, 0.058), (x_pos + 0.032, sy * 0.185, 0.058), 0.009, 0.009, "iron_forged", segs=6))
        objs.append(make_cylinder(f"Sign_BoltTop_{side_label}_{btag}",  (x_pos - 0.048, sy * 0.026, 0.270), (x_pos + 0.048, sy * 0.026, 0.270), 0.009, 0.009, "iron_forged", segs=6))

    sign_dir = 1.0 if x_pos < 0 else -1.0
    for bz in (0.87, 1.21):
        objs.append(
            make_box(
                f"Sign_MountStrap_{side_label}_{bz:.2f}",
                (x_pos + sign_dir * 0.026, 0.0, bz),
                (0.095, 0.096, 0.032),
                "iron_forged",
                bevel=0.003,
            )
        )
        for sy in (-1, 1):
            objs.append(make_sphere(f"Sign_StrapBolt_{side_label}_{bz:.2f}_{sy}",   (x_pos, sy * 0.050, bz), 0.0085, "iron_forged", u_segs=8, v_segs=6))
            objs.append(make_sphere(f"Sign_StrapBoltIn_{side_label}_{bz:.2f}_{sy}", (x_pos + sign_dir * 0.055, sy * 0.036, bz), 0.0075, "iron_forged", u_segs=8, v_segs=6))

    objs.append(make_cylinder(f"Sign_BaseCollar_{side_label}", (x_pos, 0.0, 0.056), (x_pos, 0.0, 0.084), 0.054, 0.054, "iron_forged", segs=12))
    return objs


def _make_sculpted_roof_snow_cap(name: str, half_x: float, half_y: float, z_ridge: float, z_eave: float) -> bpy.types.Object:
    """
    Create ONE continuous, organic sculpted winter snow blanket draped naturally over
    the pitched signboard gable roof with wavy pillowy drifts & soft rounded eave overhangs
    (replaces repetitive separate snow spheres!).
    """
    bm = bmesh.new()
    nx = 24  # along X (-half_x .. +half_x)
    ny = 12  # across roof from back eave (-half_y) over ridge (0) to front eave (+half_y)

    def roof_z(y_abs: float) -> float:
        t = min(1.0, y_abs / max(half_y, 1e-4))
        return z_ridge * (1.0 - t) + z_eave * t

    def snow_thickness(x: float, y: float) -> float:
        # Thicker pillowy snow over ridge & mid-slopes, soft organic wave along eaves,
        # tapering gently at left/right gable edges so cedar roof planks peek underneath!
        ux = abs(x) / max(half_x, 1e-4)
        uy = abs(y) / max(half_y, 1e-4)
        edge_taper = max(0.28, 1.0 - 0.65 * math.pow(max(0.0, (ux - 0.78) / 0.22), 2.0))
        drift = (
            0.034
            + 0.011 * math.sin(x * 5.2 + 0.6) * math.cos(y * 4.5)
            + 0.007 * math.cos(x * 9.3 - 1.1)
            + 0.009 * (1.0 - uy)  # slightly deeper pillow near peak
        )
        # Rolled snow-lip overhang bulge right near the eaves (uy ~ 0.92..1.0)
        if uy > 0.80:
            eave_wave = 0.010 * (0.55 + 0.45 * math.sin(x * 7.8 + (0.4 if y > 0 else 2.1)))
            drift += eave_wave * ((uy - 0.80) / 0.20)
        return drift * edge_taper

    top_grid = [[None] * (ny + 1) for _ in range(nx + 1)]
    bot_grid = [[None] * (ny + 1) for _ in range(nx + 1)]

    for i in range(nx + 1):
        tx = -1.0 + 2.0 * (i / nx)
        x = tx * half_x
        for j in range(ny + 1):
            ty = -1.0 + 2.0 * (j / ny)  # -1 (back eave) .. 0 (ridge) .. +1 (front eave)
            # Subtle organic wavy eave drip overhang along Y at the front/back edges
            eave_ext = 0.0
            if abs(ty) > 0.85:
                w = (abs(ty) - 0.85) / 0.15
                eave_ext = (0.016 + 0.014 * math.sin(x * 7.2 + (0.5 if ty > 0 else 2.4)) + 0.008 * math.cos(x * 13.0)) * w
            y = ty * (half_y + eave_ext)
            rz = roof_z(abs(ty) * half_y)
            th = snow_thickness(x, y)
            # Soft rounded droop at very front/back eave tip
            droop = -0.005 * math.pow(max(0.0, (abs(ty) - 0.88) / 0.12), 1.6)
            # Top snow surface + underside sitting cleanly on roof planks
            top_grid[i][j] = bm.verts.new((x, y, rz + th + droop))
            bot_grid[i][j] = bm.verts.new((x, y, rz - 0.002 + droop * 0.7))

    # Top snow blanket faces
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((top_grid[i][j], top_grid[i + 1][j], top_grid[i + 1][j + 1], top_grid[i][j + 1]))
    # Bottom faces
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((bot_grid[i][j], bot_grid[i][j + 1], bot_grid[i + 1][j + 1], bot_grid[i + 1][j]))
    # Rounded perimeter side walls (4 edges)
    for i in range(nx):
        bm.faces.new((bot_grid[i][0], bot_grid[i + 1][0], top_grid[i + 1][0], top_grid[i][0]))
        bm.faces.new((bot_grid[i + 1][ny], bot_grid[i][ny], top_grid[i][ny], top_grid[i + 1][ny]))
    for j in range(ny):
        bm.faces.new((bot_grid[0][j + 1], bot_grid[0][j], top_grid[0][j], top_grid[0][j + 1]))
        bm.faces.new((bot_grid[nx][j], bot_grid[nx][j + 1], top_grid[nx][j + 1], top_grid[nx][j]))

    return make_mesh_obj(name, bm, "snow_frost", smooth=True, uv_scale=1.8)


def build_greeting_sign():
    reset_scene()

    # --- Part 1: Stick (392) — Left stout notched bark timber post + ground-brace feet + iron bolts ---
    p1 = _make_sign_post_with_braces("Left", -0.500)

    # --- Part 2: Stick (392) — Right post + ground-brace feet + pitched gable roof rafters ---
    p2 = _make_sign_post_with_braces("Right", +0.500)

    p2.append(make_box("Sign_HeaderBeam", (0.0, 0.0, 1.400), (1.140, 0.078, 0.062), "wood_dark", bevel=0.006, uv_scale=1.6))
    p2.append(make_box("Sign_RidgeBeam",  (0.0, 0.0, 1.560), (1.160, 0.058, 0.054), "wood_dark", bevel=0.005, uv_scale=1.6))

    for rx, rtag in ((-0.495, "L"), (0.0, "C"), (0.495, "R")):
        p2.append(make_cylinder(f"Sign_RafterF_{rtag}", (rx, 0.0, 1.568), (rx,  0.235, 1.366), 0.024, 0.022, "wood_dark", segs=8))
        p2.append(make_cylinder(f"Sign_RafterB_{rtag}", (rx, 0.0, 1.568), (rx, -0.235, 1.366), 0.024, 0.022, "wood_dark", segs=8))
        p2.append(make_box(f"Sign_KingPost_{rtag}", (rx, 0.0, 1.485), (0.044, 0.048, 0.120), "wood_dark", bevel=0.004))

    for sx in (-1, 1):
        for sy in (-1, 1):
            p2.append(make_sphere(f"Sign_HeaderBolt_{sx}_{sy}", (sx * 0.500, sy * 0.046, 1.400), 0.009, "iron_forged", u_segs=8, v_segs=6))
    for sx in (-1, 1):
        p2.append(make_cylinder(f"Sign_TopKnee_{sx}", (sx * 0.480, 0.0, 1.280), (sx * 0.360, 0.0, 1.395), 0.018, 0.018, "wood_dark", segs=8))

    # --- Part 3: LogPlank (395) — Framed cedar signboard (clean flat +Y face at y=0.030), sculpted snow roof, lush garland, 2 bulbs ---
    p3 = []

    p3.append(make_box("Sign_BackPlank", (0.0, -0.005, 1.040), (0.910, 0.042, 0.450), "wood_plank", bevel=0.004, uv_scale=1.6))

    # CRITICAL: Exact clean flat front face panel (`width=0.88, height=0.42`, centered at x=0, z=1.04,
    # front face at EXACT Blender y = +0.030 m -> Unity z = +0.030 m, bevel=0.0!)
    front_panel = make_box(
        "Sign_FrontFacePanel",
        (0.0, 0.022, 1.040),
        (0.880, 0.016, 0.420),
        "sign_board",
        bevel=0.0,
        smooth=False,
    )
    add_uv_planar_xz(front_panel, -0.44, 0.44, 0.83, 1.25)
    p3.append(front_panel)

    # Outer beveled dark cedar frame molding (0.98 wide x 0.50 tall x 0.060 deep)
    p3.append(make_box("Sign_FrameTop",    ( 0.000, 0.009, 1.270), (0.980, 0.060, 0.052), "wood_dark", bevel=0.007, uv_scale=1.8))
    p3.append(make_box("Sign_FrameBottom", ( 0.000, 0.009, 0.810), (0.980, 0.060, 0.052), "wood_dark", bevel=0.007, uv_scale=1.8))
    p3.append(make_box("Sign_FrameLeft",   (-0.464, 0.009, 1.040), (0.052, 0.060, 0.436), "wood_dark", bevel=0.007, uv_scale=1.8))
    p3.append(make_box("Sign_FrameRight",  ( 0.464, 0.009, 1.040), (0.052, 0.060, 0.436), "wood_dark", bevel=0.007, uv_scale=1.8))

    # 4 decorative forged-iron L-corner brackets strictly outside inner panel
    for sx in (-1, 1):
        for sz, zc in ((-1, 0.810), (1, 1.270)):
            p3.append(make_box(f"Sign_CornerPlateH_{sx}_{sz}", (sx * 0.452, 0.039, zc), (0.082, 0.008, 0.026), "iron_forged", bevel=0.002))
            p3.append(make_box(f"Sign_CornerPlateV_{sx}_{sz}", (sx * 0.466, 0.039, zc - sz * 0.026), (0.026, 0.008, 0.072), "iron_forged", bevel=0.002))
            p3.append(make_sphere(f"Sign_CornerRivet_{sx}_{sz}", (sx * 0.466, 0.044, zc), 0.006, "brass_antique", u_segs=8, v_segs=6))

    # Charming pitched wood-plank roof overhang spanning width 1.18 m (x: -0.59..+0.59)
    slope_angle = math.atan2(1.578 - 1.372, 0.245)
    slope_len = math.hypot(0.245, 1.578 - 1.372) + 0.032
    mid_y = 0.124
    mid_z = (1.578 + 1.372) * 0.5 + 0.012
    for sy, tag in ((1.0, "Front"), (-1.0, "Back")):
        rot_x = -sy * slope_angle
        p3.append(
            make_box(
                f"Sign_RoofDeck_{tag}",
                (0.0, sy * mid_y, mid_z),
                (1.180, slope_len, 0.026),
                "wood_plank",
                rot_euler=(rot_x, 0.0, 0.0),
                bevel=0.004,
                uv_scale=1.5,
            )
        )
        for k in range(3):
            u = (k - 1) * 0.30
            dy = sy * (mid_y + u * 0.25)
            dz = mid_z - u * 0.21 + 0.016
            p3.append(
                make_box(
                    f"Sign_RoofLap_{tag}_{k}",
                    (0.0, dy, dz),
                    (1.175, 0.115, 0.012),
                    "wood_plank",
                    rot_euler=(rot_x + sy * 0.04, 0.0, 0.0),
                    bevel=0.003,
                    uv_scale=1.6,
                )
            )
    p3.append(make_box("Sign_RoofRidgeCap", (0.0, 0.0, 1.592), (1.190, 0.088, 0.024), "wood_dark", bevel=0.006, uv_scale=1.6))

    # Continuous organically sculpted fluffy winter snow blanket sitting cleanly ABOVE the shingled wood planks!
    # Leaves ~3 cm of rustic cedar roof plank exposed at left/right gable edges for handcrafted contrast
    p3.append(_make_sculpted_roof_snow_cap("Sign_SnowCap", half_x=0.558, half_y=0.246, z_ridge=1.608, z_eave=1.414))

    # Lush festive pine & holly berry swag draped cleanly under the front roof eave (strictly above z=1.296!)
    swag_pts = []
    for k in range(13):
        t = -1.0 + 2.0 * (k / 12.0)
        swag_pts.append((t * 0.46, 0.170, 1.368 - 0.026 * (1.0 - t * t)))
    p3.append(make_tube_path("Sign_GarlandCore", swag_pts, [(0.016, 0.014)] * len(swag_pts), "pine_dark", segs=7, smooth=True, uv_scale=4.0))

    swag_n = 15
    for i in range(swag_n):
        t = -1.0 + 2.0 * (i / (swag_n - 1))
        gx = t * 0.45
        gz = 1.368 - 0.026 * (1.0 - t * t)
        gy = 0.168
        mat = "pine_needles" if (i % 2 == 0) else "pine_dark"
        dir_x = -0.78 if t < -0.05 else (0.78 if t > 0.05 else 0.0)
        dir_v = Vector((dir_x, 0.62, -0.14)).normalized()
        p3.extend(
            make_mini_pine_sprig(
                f"Sign_Garland_{i}",
                origin=(gx, gy, gz),
                direction=(dir_v.x, dir_v.y, dir_v.z),
                length=0.118,
                width=0.030,
                mat_name=mat,
                snow_mat="snow_frost" if (i % 4 == 1) else None,
                seed=200 + i * 5,
            )
        )
    for idx, bx in enumerate((-0.36, -0.18, 0.18, 0.36)):
        t = bx / 0.45
        bz = 1.362 - 0.024 * (1.0 - t * t)
        for j, (dx, dy, dz) in enumerate([(0, 0.018, 0.005), (0.013, 0.015, -0.004), (-0.012, 0.016, -0.003)]):
            p3.append(make_sphere(f"Sign_Berry_{idx}_{j}", (bx + dx, 0.184 + dy, bz + dz), 0.010, "holly_berry", u_segs=8, v_segs=6))

    # Petite festive crimson bow centered on the swag dip with compact tails staying above z=1.28 (zero text overlap!)
    p3.extend(make_small_bow("Sign_CenterBow", (0.0, 0.194, 1.346), (0.0, 1.0, -0.05), scale=1.08, mat_name="red_velvet", tail_scale=0.68))

    # 2 warm glowing gold corner fairy bulbs hanging neatly from front-left & front-right eaves
    for sx, btag in ((-1.0, "L"), (1.0, "R")):
        bx = sx * 0.488
        by = 0.198
        p3.append(make_cylinder(f"Sign_BulbWire_{btag}", (bx, by, 1.372), (bx, by, 1.342), 0.003, 0.003, "wire_dark", segs=6))
        p3.append(make_cylinder(f"Sign_BulbSock_{btag}", (bx, by, 1.344), (bx, by, 1.326), 0.010, 0.012, "brass_antique", segs=10))
        p3.append(
            make_sphere(
                f"Sign_BulbGlow_{btag}",
                (bx, by, 1.304),
                0.022,
                "glow_gold",
                u_segs=12,
                v_segs=9,
                scale_xyz=(0.95, 0.95, 1.22),
            )
        )

    stats = export_sotfmesh(
        "greeting_sign",
        [
            ("GreetingSign_LeftPost", 392, True, p1),
            ("GreetingSign_RightPostAndRafters", 392, True, p2),
            ("GreetingSign_BoardAndRoof", 395, True, p3),
        ],
        check_ingredients={395: 1, 392: 2},
    )
    render_hero_preview("greeting_sign", is_wall=False, azimuth_deg=-22.0, elev_deg=12.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# 5. CHRISTMAS RUG (recipe 771110) — {415: 4}
# ---------------------------------------------------------------------------

def _make_seamless_rug_half(
    name: str,
    x_min: float,
    x_max: float,
    y_min: float,
    y_max: float,
    z_bot: float,
    z_top: float,
    is_left: bool,
) -> bpy.types.Object:
    """
    Build one half of the plush woven Nordic rug with rounded outer perimeter bevels
    and a strictly flat, seam-free center join at x = 0.0 (split skirt vertices so
    top surface normals at x = 0 point strictly (0, 0, +1) -> invisible seam!).
    """
    bm = bmesh.new()
    bev = 0.024
    if is_left:
        xs = [x_min, x_min + bev * 0.35, x_min + bev, x_min + 0.25, x_min + 0.55, x_min + 0.80, x_max]
    else:
        xs = [x_min, x_min + 0.25, x_min + 0.50, x_min + 0.80, x_max - bev, x_max - bev * 0.35, x_max]

    ys = [y_min, y_min + bev * 0.35, y_min + bev, y_min + 0.35, 0.0, y_max - 0.35, y_max - bev, y_max - bev * 0.35, y_max]

    def edge_height(x: float, y: float) -> float:
        dx_out = (x - x_min) if is_left else (x_max - x)
        dy_out = min(y - y_min, y_max - y)
        d = min(dx_out, dy_out)
        if d >= bev:
            return z_top
        t = max(0.0, min(1.0, d / bev))
        return z_bot + (z_top - z_bot) * (0.28 + 0.72 * math.sin(t * math.pi * 0.5))

    nx, ny = len(xs), len(ys)
    top_grid = [[bm.verts.new((x, y, edge_height(x, y))) for y in ys] for x in xs]

    for i in range(nx - 1):
        for j in range(ny - 1):
            bm.faces.new((top_grid[i][j], top_grid[i + 1][j], top_grid[i + 1][j + 1], top_grid[i][j + 1]))

    perim_top = []
    for i in range(nx):
        perim_top.append((xs[i], ys[0], edge_height(xs[i], ys[0])))
    for j in range(1, ny):
        perim_top.append((xs[-1], ys[j], edge_height(xs[-1], ys[j])))
    for i in range(nx - 2, -1, -1):
        perim_top.append((xs[i], ys[-1], edge_height(xs[i], ys[-1])))
    for j in range(ny - 2, 0, -1):
        perim_top.append((xs[0], ys[j], edge_height(xs[0], ys[j])))

    s_top = [bm.verts.new(p) for p in perim_top]
    s_bot = [bm.verts.new((p[0], p[1], z_bot)) for p in perim_top]
    m = len(perim_top)
    for k in range(m):
        nk = (k + 1) % m
        bm.faces.new((s_bot[k], s_bot[nk], s_top[nk], s_top[k]))
    bm.faces.new(list(reversed(s_bot)))

    obj = make_mesh_obj(name, bm, "nordic_rug", smooth=True, uv_scale=1.0)
    add_uv_planar_xy(obj, -1.05, 1.05, -0.69, 0.69)
    return obj


def build_christmas_rug():
    reset_scene()

    # --- Part 1: Cloth (415) — Left half of plush beveled woven rug (x: -1.05..0.0) ---
    p1 = [_make_seamless_rug_half("Rug_LeftHalf", -1.05, 0.0, -0.69, 0.69, 0.002, 0.018, is_left=True)]

    # --- Part 2: Cloth (415) — Right half of plush beveled woven rug (x: 0.0..+1.05) ---
    p2 = [_make_seamless_rug_half("Rug_RightHalf", 0.0, 1.05, -0.69, 0.69, 0.002, 0.018, is_left=False)]

    # --- Part 3: Cloth (415) — Raised stitched evergreen & gold border piping + woven burlap backing ---
    p3 = []
    # Subtle woven backing pad tucked cleanly under the perimeter piping (resting at z=0.000..0.004)
    p3.append(make_box("Rug_BurlapBacking", (0.0, 0.0, 0.002), (2.088, 1.368, 0.004), "burlap", bevel=0.001, uv_scale=2.4))

    def make_rect_piping(name: str, hx: float, hy: float, z_c: float, rx: float, rz: float, mat_name: str, corner_r: float = 0.018):
        pts = []
        corners = [
            ( hx - corner_r,  hy - corner_r, 0.0, math.pi * 0.5),
            (-hx + corner_r,  hy - corner_r, math.pi * 0.5, math.pi),
            (-hx + corner_r, -hy + corner_r, math.pi, math.pi * 1.5),
            ( hx - corner_r, -hy + corner_r, math.pi * 1.5, math.pi * 2.0),
        ]
        for cx, cy, a0, a1 in corners:
            for k in range(4):
                a = a0 + (a1 - a0) * (k / 3.0)
                pts.append((cx + math.cos(a) * corner_r, cy + math.sin(a) * corner_r, z_c))
        return make_tube_path(name, pts, [(rx, rz)] * len(pts), mat_name, segs=10, closed=True, smooth=True, uv_scale=3.0)

    # Raised stitched evergreen border piping (reaches exact z = 0.020 m)
    p3.append(make_rect_piping("Rug_GreenPiping",   1.046, 0.686, 0.012,  0.011,  0.0080, "green_velvet", corner_r=0.022))
    # Inset gold metallic stitched border cord (top at exact z = 0.020 m)
    p3.append(make_rect_piping("Rug_GoldCordInner", 1.018, 0.658, 0.0172, 0.0055, 0.0028, "gold_metal",   corner_r=0.016))

    # Crisp gold corner whip-stitch accents at the 4 rug corners
    for sx in (-1, 1):
        for sy in (-1, 1):
            p3.append(
                make_sphere(
                    f"Rug_CornerKnot_{sx}_{sy}",
                    (sx * 1.040, sy * 0.680, 0.0145),
                    0.012,
                    "gold_metal",
                    u_segs=9,
                    v_segs=7,
                    scale_xyz=(1.1, 1.1, 0.45),
                )
            )

    # --- Part 4: Cloth (415) — 22 sculpted cream braided fringe tassels along BOTH short ends ---
    p4 = []
    num_tassels = 22
    y_span = 1.28
    for sx, stag in ((-1.0, "L"), (1.0, "R")):
        for i in range(num_tassels):
            ty = -y_span * 0.5 + y_span * (i / (num_tassels - 1))
            phase = i * 1.87 + (1.1 if sx > 0 else 0.0)
            tlen = 0.094 + 0.014 * ((math.sin(phase * 2.1) + 1.0) * 0.5)
            sway_dir = 0.014 * math.sin(phase)
            pts = []
            rads = []
            steps = 6
            for k in range(steps + 1):
                u = k / steps
                px = sx * (1.044 + tlen * u)
                py = ty + sway_dir * math.sin(u * math.pi * 0.85) + 0.005 * math.sin(u * math.pi * 2.1 + phase)
                pz = 0.0102 * (1.0 - min(1.0, u * 2.4)) + 0.0056 * min(1.0, u * 2.4)
                pts.append((px, py, pz))
                # Braided profile: pinched at hem knot, plump yarn braid, soft tapered tip
                r_braid = 0.0054 if u < 0.15 else (0.0068 + 0.0018 * math.sin(u * math.pi))
                if u > 0.85:
                    r_braid = 0.0040
                rads.append((r_braid, r_braid * 0.70))
            p4.append(make_tube_path(f"Rug_Tassel_{stag}_{i}", pts, rads, "cream_knit", segs=6, smooth=True, uv_scale=4.0))
            # Knotted yarn collar where each tassel anchors into the hem
            p4.append(
                make_sphere(
                    f"Rug_TasselKnot_{stag}_{i}",
                    (sx * 1.053, ty, 0.0095),
                    0.0074,
                    "cream_knit",
                    u_segs=8,
                    v_segs=6,
                    scale_xyz=(0.95, 1.18, 0.72),
                )
            )

    stats = export_sotfmesh(
        "christmas_rug",
        [
            ("ChristmasRug_LeftHalf", 415, True, p1),
            ("ChristmasRug_RightHalf", 415, True, p2),
            ("ChristmasRug_BorderAndBacking", 415, True, p3),
            ("ChristmasRug_FringeTassels", 415, True, p4),
        ],
        check_ingredients={415: 4},
    )
    render_hero_preview("christmas_rug", is_wall=False, azimuth_deg=-18.0, elev_deg=44.0, res=640)
    return stats


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

def main():
    builders = [
        build_gift_box,
        build_lantern,
        build_candle_trio,
        build_greeting_sign,
        build_christmas_rug,
    ]
    all_stats = []
    for fn in builders:
        print(f"\n=== Building {fn.__name__} ===")
        all_stats.append(fn())
    print("\n=== BATCH C SUMMARY ===")
    for s in all_stats:
        print(
            f"  {s['asset_id']:16s} | parts={s['parts']} | ing={s['ingredients']} | "
            f"verts={s['verts']:5d} | tris={s['tris']:5d} | gz={s['gz_kb']:5.1f} KB | "
            f"unity_min={s['unity_bounds_min']} | unity_size={s['unity_size']}"
        )


if __name__ == "__main__":
    main()
