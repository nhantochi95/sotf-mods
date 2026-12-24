"""
Generate 5 seamless 512x512 procedural PBR albedo textures for SotfWoodTv v2.0.0:
  - tex_tv_wood.png    : warm weathered cedar/walnut cabinet planks
  - tex_tv_chassis.png : brushed dark gunmetal / anodized metal TV housing
  - tex_tv_grille.png  : dark woven speaker cloth / perforated acoustic mesh
  - tex_tv_pcb.png     : dark forest green circuit board with copper traces & solder pads
  - tex_tv_iron.png    : forged dark iron wall brackets & bolts

Run with:
  ~\\.gemini\\antigravity\\plugin_data\\cad\\venv\\Scripts\\python.exe generate_tv_textures.py
"""
import math
import os
import numpy as np
from PIL import Image, ImageDraw

OUT_DIR = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "SotfWoodTv", "Assets", "Textures")
)
os.makedirs(OUT_DIR, exist_ok=True)


def tileable_noise(size: int, freqs: list[tuple[int, float]], seed: int = 0) -> np.ndarray:
    """Deterministic multi-octave periodic value noise in [0, 1]."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    weight_sum = 0.0
    for f, w in freqs:
        grid = rng.random((f, f), dtype=np.float32)
        y = np.linspace(0, f, size, endpoint=False, dtype=np.float32)
        x = np.linspace(0, f, size, endpoint=False, dtype=np.float32)
        yi = np.floor(y).astype(np.int32)
        xi = np.floor(x).astype(np.int32)
        yf = y - yi
        xf = x - xi
        ys = yf * yf * (3.0 - 2.0 * yf)
        xs = xf * xf * (3.0 - 2.0 * xf)
        y0 = yi % f
        y1 = (yi + 1) % f
        x0 = xi % f
        x1 = (xi + 1) % f
        v00 = grid[np.ix_(y0, x0)]
        v10 = grid[np.ix_(y0, x1)]
        v01 = grid[np.ix_(y1, x0)]
        v11 = grid[np.ix_(y1, x1)]
        top = v00 * (1.0 - xs)[None, :] + v10 * xs[None, :]
        bot = v01 * (1.0 - xs)[None, :] + v11 * xs[None, :]
        acc += (top * (1.0 - ys)[:, None] + bot * ys[:, None]) * w
        weight_sum += w
    return np.clip(acc / max(weight_sum, 1e-6), 0.0, 1.0)


def tileable_aniso_noise(size: int, freqs_xy: list[tuple[int, int, float]], seed: int = 0) -> np.ndarray:
    """Periodic anisotropic value noise with independent X and Y frequencies."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    weight_sum = 0.0
    for fx, fy, w in freqs_xy:
        grid = rng.random((fy, fx), dtype=np.float32)
        y = np.linspace(0, fy, size, endpoint=False, dtype=np.float32)
        x = np.linspace(0, fx, size, endpoint=False, dtype=np.float32)
        yi = np.floor(y).astype(np.int32)
        xi = np.floor(x).astype(np.int32)
        yf = y - yi
        xf = x - xi
        ys = yf * yf * (3.0 - 2.0 * yf)
        xs = xf * xf * (3.0 - 2.0 * xf)
        y0 = yi % fy
        y1 = (yi + 1) % fy
        x0 = xi % fx
        x1 = (xi + 1) % fx
        v00 = grid[np.ix_(y0, x0)]
        v10 = grid[np.ix_(y0, x1)]
        v01 = grid[np.ix_(y1, x0)]
        v11 = grid[np.ix_(y1, x1)]
        top = v00 * (1.0 - xs)[None, :] + v10 * xs[None, :]
        bot = v01 * (1.0 - xs)[None, :] + v11 * xs[None, :]
        acc += (top * (1.0 - ys)[:, None] + bot * ys[:, None]) * w
        weight_sum += w
    return np.clip(acc / max(weight_sum, 1e-6), 0.0, 1.0)


def save_rgb(arr: np.ndarray, name: str) -> str:
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    path = os.path.join(OUT_DIR, name)
    img.save(path, optimize=True)
    print(f"Wrote {name} -> {path} ({os.path.getsize(path) // 1024} KB)")
    return path


def make_tv_wood(size: int = 512):
    """Warm weathered cedar/walnut cabinet planks with crisp fiber grain, pores, knots, and seams."""
    y = np.linspace(0, 2 * math.pi, size, endpoint=False, dtype=np.float32)[:, None]
    x = np.linspace(0, 2 * math.pi, size, endpoint=False, dtype=np.float32)[None, :]

    # Anisotropic grain stretched along X (planks run horizontally) with crisp fine fibers
    warp_macro = tileable_aniso_noise(size, [(2, 6, 0.65), (4, 12, 0.35)], seed=1101)
    warp_mid = tileable_aniso_noise(size, [(6, 20, 0.55), (12, 40, 0.45)], seed=1102)
    fibers_fine = tileable_aniso_noise(size, [(8, 128, 0.45), (16, 256, 0.55)], seed=1105)
    pores = tileable_aniso_noise(size, [(16, 128, 0.5), (32, 256, 0.5)], seed=1103)
    weather = tileable_noise(size, [(4, 0.45), (12, 0.35), (32, 0.20)], seed=1104)

    # Offset each of 4 planks horizontally so grain does not line up across seams
    n_planks = 4
    plank_h = size // n_planks
    plank_idx = np.arange(size) // plank_h
    plank_phase = np.array([0.0, 1.85, 3.70, 5.15], dtype=np.float32)[plank_idx][:, None]

    # Periodic growth-ring pattern with finer secondary ring detail
    ring_arg = y * 18.0 + warp_macro * 6.8 + warp_mid * 1.9 + np.sin(x * 1.0 + plank_phase) * 1.25
    rings_main = 0.5 + 0.5 * np.sin(ring_arg)
    rings_sub = 0.5 + 0.5 * np.sin(ring_arg * 2.5 + fibers_fine * 1.6)
    rings = 0.52 * rings_main + 0.28 * np.power(rings_main, 2.6) + 0.20 * rings_sub

    # Subtle weathered wood pores (dark micro-streaks)
    pore_dip = np.where(pores < 0.26, (0.26 - pores) / 0.26, 0.0) * 0.30

    # Add 3 small organic knots wrapped periodically
    yy_px, xx_px = np.mgrid[0:size, 0:size].astype(np.float32)
    knot_mask = np.zeros((size, size), dtype=np.float32)
    knots = [(140, 66, 20, 8), (385, 196, 16, 7), (240, 442, 22, 9)]
    for kx, ky, rx, ry in knots:
        dx = np.minimum(np.abs(xx_px - kx), size - np.abs(xx_px - kx))
        dy = np.minimum(np.abs(yy_px - ky), size - np.abs(yy_px - ky))
        d = np.sqrt((dx / rx) ** 2 + (dy / ry) ** 2)
        knot_ring = np.exp(-d * d * 2.4) * (0.65 + 0.35 * np.cos(d * 10.0))
        knot_mask = np.maximum(knot_mask, knot_ring)

    val = np.clip(
        0.48 * rings + 0.24 * fibers_fine + 0.16 * weather + 0.12 * warp_mid - pore_dip - knot_mask * 0.45,
        0.0, 1.0,
    )

    # Rich warm cedar-walnut palette (shadow -> warm walnut -> golden cedar highlight)
    c_dark = np.array([0.19, 0.10, 0.052], dtype=np.float32)
    c_mid = np.array([0.41, 0.235, 0.120], dtype=np.float32)
    c_hi = np.array([0.62, 0.395, 0.215], dtype=np.float32)
    rgb = np.where(
        val[..., None] < 0.50,
        c_dark + (c_mid - c_dark) * (val[..., None] / 0.50),
        c_mid + (c_hi - c_mid) * ((val[..., None] - 0.50) / 0.50),
    )

    # Plank-to-plank warm tonal variation + subtle edge chamfer seams
    board_tones = np.array([
        [0.95, 0.93, 0.91],
        [1.06, 1.03, 0.99],
        [0.90, 0.88, 0.87],
        [1.02, 0.99, 0.96],
    ], dtype=np.float32)[plank_idx][:, None, :]
    rgb *= board_tones

    # Subtle weathered patina darkening near seams
    local_y = (np.arange(size) % plank_h).astype(np.float32) / plank_h
    edge_dist = np.minimum(local_y, 1.0 - local_y)
    edge_shade = 0.86 + 0.14 * np.clip(edge_dist / 0.10, 0.0, 1.0)
    rgb *= edge_shade[:, None, None]

    for b in range(n_planks):
        row = b * plank_h
        rgb[row:row + 2, :, :] *= 0.28
        rgb[(row + 2) % size:(row + 4) % size, :, :] *= 1.14
        rgb[(row - 1) % size, :, :] *= 0.65

    save_rgb(rgb, "tex_tv_wood.png")


def make_tv_chassis(size: int = 512):
    """Brushed dark gunmetal / anodized metal TV housing."""
    # Fine horizontal brushed streaks (high Y freq, low X freq)
    brush_fine = tileable_aniso_noise(size, [(4, 256, 0.55), (8, 128, 0.30), (16, 64, 0.15)], seed=1201)
    brush_long = tileable_aniso_noise(size, [(2, 128, 0.6), (4, 64, 0.4)], seed=1202)
    anodize_mottle = tileable_noise(size, [(4, 0.45), (12, 0.35), (32, 0.20)], seed=1203)
    micro_grit = tileable_noise(size, [(64, 0.5), (128, 0.5)], seed=1204)

    # Combine brushed metal sheen
    v = np.clip(0.42 * brush_fine + 0.28 * brush_long + 0.20 * anodize_mottle + 0.10 * micro_grit, 0.0, 1.0)
    # Subtle contrast curve so brushed lines stay crisp
    v = np.clip((v - 0.15) / 0.72, 0.0, 1.0)

    # Dark anodized gunmetal cool charcoal palette
    c0 = np.array([0.085, 0.092, 0.105], dtype=np.float32)
    c1 = np.array([0.175, 0.188, 0.212], dtype=np.float32)
    c2 = np.array([0.245, 0.260, 0.288], dtype=np.float32)
    rgb = np.where(
        v[..., None] < 0.65,
        c0 + (c1 - c0) * (v[..., None] / 0.65),
        c1 + (c2 - c1) * ((v[..., None] - 0.65) / 0.35),
    )

    # Very subtle hairline brushed highlights (periodic)
    rng = np.random.default_rng(1205)
    for _ in range(180):
        ry = int(rng.integers(0, size))
        boost = float(rng.uniform(0.92, 1.12))
        rgb[ry, :, :] *= boost

    save_rgb(rgb, "tex_tv_chassis.png")


def make_tv_grille(size: int = 512):
    """Dark woven vintage speaker cloth / perforated acoustic mesh (exact periodic 8px/16px weave)."""
    y = np.arange(size, dtype=np.float32)[:, None]
    x = np.arange(size, dtype=np.float32)[None, :]

    # Periodic 8px acoustic twill / woven speaker cloth
    period = 8.0
    u = (x % period) / period
    v = (y % period) / period

    # Staggered acoustic dark perforations (hex/diamond lattice on 8px cell)
    dx1 = np.minimum(np.abs(u - 0.25), 1.0 - np.abs(u - 0.25))
    dy1 = np.minimum(np.abs(v - 0.25), 1.0 - np.abs(v - 0.25))
    d1 = np.sqrt(dx1 * dx1 + dy1 * dy1)

    dx2 = np.minimum(np.abs(u - 0.75), 1.0 - np.abs(u - 0.75))
    dy2 = np.minimum(np.abs(v - 0.75), 1.0 - np.abs(v - 0.75))
    d2 = np.sqrt(dx2 * dx2 + dy2 * dy2)

    hole_d = np.minimum(d1, d2)
    # Deep acoustic pore in center of each cell, raised woven fiber bridge around it
    pore = np.clip((hole_d - 0.14) / 0.14, 0.0, 1.0)

    # Interlaced warp & weft yarn ridges
    warp = 0.5 + 0.5 * np.cos((x / period) * 2.0 * math.pi * 2.0)
    weft = 0.5 + 0.5 * np.cos((y / period) * 2.0 * math.pi * 2.0)
    # Checkerboard over/under weave modulation
    cell_x = (np.arange(size) // 4)[None, :]
    cell_y = (np.arange(size) // 4)[:, None]
    over = ((cell_x + cell_y) % 2).astype(np.float32)
    yarn = over * (0.65 * warp + 0.35 * weft) + (1.0 - over) * (0.35 * warp + 0.65 * weft)

    # Subtle fabric slub & warm vintage tweed fleck
    slub = tileable_noise(size, [(8, 0.45), (24, 0.35), (64, 0.20)], seed=1301)
    fleck = tileable_noise(size, [(32, 0.4), (128, 0.6)], seed=1302)

    shade = pore * (0.52 + 0.48 * yarn)
    shade = np.clip(shade * (0.84 + 0.28 * slub), 0.0, 1.0)

    # Deep acoustic void -> dark charcoal yarn -> warm gunmetal-bronze thread highlight
    c_pore = np.array([0.025, 0.025, 0.028], dtype=np.float32)
    c_mid = np.array([0.115, 0.112, 0.108], dtype=np.float32)
    c_hi = np.array([0.245, 0.228, 0.202], dtype=np.float32)
    rgb = np.where(
        shade[..., None] < 0.50,
        c_pore + (c_mid - c_pore) * (shade[..., None] / 0.50),
        c_mid + (c_hi - c_mid) * ((shade[..., None] - 0.50) / 0.50),
    )

    # Subtle warm gold-tan tweed fleck on high threads (vintage radio/speaker cloth character)
    warm_fleck = np.clip((fleck - 0.72) / 0.28, 0.0, 1.0) * pore * 0.11
    rgb[..., 0] += warm_fleck * 1.10
    rgb[..., 1] += warm_fleck * 0.90
    rgb[..., 2] += warm_fleck * 0.55

    save_rgb(rgb, "tex_tv_grille.png")


def make_tv_pcb(size: int = 512):
    """Dark forest green FR-4 circuit board with routed copper traces, solder pads, and silkscreen."""
    # FR-4 fiberglass weave under dark green soldermask
    y = np.arange(size, dtype=np.float32)[:, None]
    x = np.arange(size, dtype=np.float32)[None, :]
    fr4_weave = 0.5 + 0.5 * np.sin(x * (2 * math.pi / 6.0)) * np.sin(y * (2 * math.pi / 6.0))
    mottle = tileable_noise(size, [(6, 0.5), (18, 0.3), (48, 0.2)], seed=1401)
    bg_val = 0.55 * mottle + 0.45 * fr4_weave

    c_mask0 = np.array([0.032, 0.165, 0.072], dtype=np.float32)
    c_mask1 = np.array([0.058, 0.245, 0.108], dtype=np.float32)
    arr = c_mask0 + (c_mask1 - c_mask0) * bg_val[..., None]
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    # Helper for seamless wrapped drawing on 512x512 canvas
    def draw_line_wrap(pts, fill, width):
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                shifted = [(px + ox, py + oy) for (px, py) in pts]
                draw.line(shifted, fill=fill, width=width, joint="curve")

    def draw_rect_wrap(x0, y0, x1, y1, fill=None, outline=None, width=1):
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                if x1 + ox < -4 or x0 + ox > size + 4 or y1 + oy < -4 or y0 + oy > size + 4:
                    continue
                draw.rectangle([x0 + ox, y0 + oy, x1 + ox, y1 + oy], fill=fill, outline=outline, width=width)

    def draw_pad_wrap(cx, cy, r_outer, r_hole=None, ring_col=(214, 174, 86), hole_col=(18, 22, 18)):
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                px, py = cx + ox, cy + oy
                if -r_outer - 2 <= px <= size + r_outer + 2 and -r_outer - 2 <= py <= size + r_outer + 2:
                    draw.ellipse([px - r_outer, py - r_outer, px + r_outer, py + r_outer], fill=ring_col)
                    if r_hole and r_hole > 0:
                        draw.ellipse([px - r_hole, py - r_hole, px + r_hole, py + r_hole], fill=hole_col)

    # Ground plane copper pour zones (slightly brighter emerald under soldermask)
    pour_col = (20, 82, 39)
    draw_rect_wrap(18, 18, 210, 180, fill=pour_col)
    draw_rect_wrap(270, 290, 492, 488, fill=pour_col)

    # Solder-masked raised copper traces (brighter green tracks)
    mask_trace = (32, 118, 56)
    mask_routes = [
        [(0, 48), (112, 48), (144, 80), (260, 80), (292, 48), (512, 48)],
        [(0, 62), (104, 62), (136, 94), (252, 94), (284, 62), (512, 62)],
        [(0, 76), (96, 76), (128, 108), (244, 108), (276, 76), (512, 76)],
        [(64, 0), (64, 150), (96, 182), (96, 360), (64, 392), (64, 512)],
        [(80, 0), (80, 142), (112, 174), (112, 352), (80, 384), (80, 512)],
        [(360, 0), (360, 120), (392, 152), (392, 310), (360, 342), (360, 512)],
        [(376, 0), (376, 112), (408, 144), (408, 302), (376, 334), (376, 512)],
        [(0, 260), (150, 260), (182, 228), (310, 228), (342, 260), (512, 260)],
        [(0, 276), (142, 276), (174, 244), (302, 244), (334, 276), (512, 276)],
        [(0, 424), (188, 424), (220, 392), (340, 392), (372, 424), (512, 424)],
        [(0, 440), (180, 440), (212, 408), (332, 408), (364, 440), (512, 440)],
    ]
    for route in mask_routes:
        draw_line_wrap(route, fill=mask_trace, width=4)

    # Exposed metallic copper & gold-tinned signal/power traces
    copper_hi = (196, 134, 62)
    gold_trace = (212, 168, 76)
    copper_routes = [
        [(0, 196), (132, 196), (164, 164), (316, 164), (348, 196), (512, 196)],
        [(0, 210), (124, 210), (156, 178), (308, 178), (340, 210), (512, 210)],
        [(224, 0), (224, 116), (256, 148), (256, 356), (224, 388), (224, 512)],
        [(240, 0), (240, 108), (272, 140), (272, 348), (240, 380), (240, 512)],
        [(136, 304), (176, 344), (324, 344), (356, 312), (464, 312)],
        [(36, 336), (120, 336), (152, 368), (288, 368)],
        [(430, 64), (470, 104), (470, 240), (438, 272)],
    ]
    for idx, route in enumerate(copper_routes):
        col = gold_trace if idx % 2 == 0 else copper_hi
        draw_line_wrap(route, fill=col, width=3)

    # Through-hole solder pads & vias (drawn BEFORE ICs so components sit cleanly on top of PCB traces)
    rng = np.random.default_rng(1409)
    # Regular header pin strip
    for k in range(7):
        draw_pad_wrap(28 + k * 18, 286, 5, 2, ring_col=(218, 176, 82))
        draw_pad_wrap(290 + k * 20, 34, 6, 3, ring_col=(218, 176, 82))
    # Scattered vias along trace junctions (outside IC package boxes)
    vias = [
        (112, 48), (144, 80), (260, 80), (292, 48),
        (64, 150), (96, 182), (96, 360), (392, 168),
        (392, 310), (146, 260), (182, 228), (310, 228),
        (342, 260), (124, 196), (348, 196), (224, 108),
        (256, 148), (256, 356), (224, 388), (188, 424),
        (220, 392), (340, 424), (372, 424), (470, 104),
        (470, 240), (36, 336), (120, 336), (288, 368),
    ]
    for vx, vy in vias:
        r_out = int(rng.choice([4, 5, 6]))
        draw_pad_wrap(vx, vy, r_out, max(1, r_out // 2), ring_col=(222, 178, 84))

    # Corner mounting hole copper rings
    for mx, my in [(22, 22), (256, 268), (484, 484)]:
        draw_pad_wrap(mx, my, 10, 5, ring_col=(206, 156, 72))

    # IC packages (dark epoxy chips) + silver-gold pins + crisp white silkscreen frames ON TOP
    silk = (218, 224, 212)
    chip_body = (22, 24, 27)
    chip_hi = (48, 52, 58)
    pin_col = (206, 198, 176)

    chips = [
        (132, 112, 208, 168),   # Main controller IC
        (308, 104, 366, 154),   # Audio decoder IC
        (140, 302, 214, 354),   # Video sync IC
        (332, 342, 412, 404),   # Power driver IC
    ]
    for x0, y0, x1, y1 in chips:
        # Silkscreen border slightly outside
        draw_rect_wrap(x0 - 8, y0 - 8, x1 + 8, y1 + 8, outline=silk, width=2)
        # Pins along top & bottom
        for px in range(x0 + 6, x1 - 4, 10):
            draw_rect_wrap(px - 2, y0 - 6, px + 2, y0, fill=pin_col)
            draw_rect_wrap(px - 2, y1, px + 2, y1 + 6, fill=pin_col)
        # Dark chip package + bevel highlight + pin-1 dot
        draw_rect_wrap(x0, y0, x1, y1, fill=chip_body, outline=chip_hi, width=2)
        draw_pad_wrap(x0 + 10, y0 + 10, 3, 0, ring_col=(136, 142, 134))

    # SMD resistors / capacitor footprints along rows
    smd_positions = [
        (46, 118), (46, 140), (46, 162),
        (286, 200), (286, 222), (286, 244),
        (444, 148), (444, 172), (444, 196),
        (96, 456), (124, 456), (152, 456),
        (430, 444), (458, 444),
    ]
    for sx, sy in smd_positions:
        draw_rect_wrap(sx - 10, sy - 4, sx - 5, sy + 4, fill=(214, 184, 102))
        draw_rect_wrap(sx + 5, sy - 4, sx + 10, sy + 4, fill=(214, 184, 102))
        draw_rect_wrap(sx - 5, sy - 4, sx + 5, sy + 4, fill=(32, 34, 38), outline=(74, 78, 82), width=1)

    # Subtle glossy conformal sheen noise over whole PCB
    out_arr = np.asarray(img, dtype=np.float32) / 255.0
    sheen = tileable_noise(size, [(6, 0.5), (24, 0.5)], seed=1412)
    out_arr = np.clip(out_arr * (0.90 + 0.18 * sheen[..., None]), 0.0, 1.0)
    save_rgb(out_arr, "tex_tv_pcb.png")


def make_tv_iron(size: int = 512):
    """Hammered dark forged iron for wall brackets, corner gussets, and bolts."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)

    # Periodic cellular hammer dimples (Worley-style distance field on periodic grid)
    rng = np.random.default_rng(1501)
    cell_n = 12
    pts_x = (np.arange(cell_n)[None, :] + rng.uniform(0.15, 0.85, (cell_n, cell_n))) * (size / cell_n)
    pts_y = (np.arange(cell_n)[:, None] + rng.uniform(0.15, 0.85, (cell_n, cell_n))) * (size / cell_n)
    px_flat = pts_x.ravel().astype(np.float32)
    py_flat = pts_y.ravel().astype(np.float32)

    min_d2 = np.full((size, size), 1e9, dtype=np.float32)
    sec_d2 = np.full((size, size), 1e9, dtype=np.float32)
    for cx, cy in zip(px_flat, py_flat):
        dx = np.minimum(np.abs(xx - cx), size - np.abs(xx - cx))
        dy = np.minimum(np.abs(yy - cy), size - np.abs(yy - cy))
        d2 = dx * dx + dy * dy
        closer = d2 < min_d2
        sec_d2 = np.where(closer, min_d2, np.minimum(sec_d2, d2))
        min_d2 = np.where(closer, d2, min_d2)

    cell_scale = size / cell_n
    d1 = np.sqrt(min_d2) / cell_scale
    d2 = np.sqrt(sec_d2) / cell_scale
    # Dimple ridge highlights around hammered pits
    ridge = np.clip((d2 - d1) * 1.4, 0.0, 1.0)
    dimple = np.clip(1.0 - d1 * 1.15, 0.0, 1.0)

    forge_scale = tileable_noise(size, [(10, 0.40), (28, 0.35), (72, 0.25)], seed=1502)
    fine_grain = tileable_noise(size, [(64, 0.5), (128, 0.5)], seed=1503)

    v = np.clip(0.38 * (1.0 - ridge * 0.55) + 0.16 * dimple + 0.30 * forge_scale + 0.16 * fine_grain, 0.0, 1.0)

    c_dark = np.array([0.072, 0.075, 0.084], dtype=np.float32)
    c_mid = np.array([0.155, 0.162, 0.176], dtype=np.float32)
    c_hi = np.array([0.260, 0.270, 0.290], dtype=np.float32)
    rgb = np.where(
        v[..., None] < 0.55,
        c_dark + (c_mid - c_dark) * (v[..., None] / 0.55),
        c_mid + (c_hi - c_mid) * ((v[..., None] - 0.55) / 0.45),
    )

    # Subtle warm dark forge-oxide patina inside deeper scale pockets
    rust_noise = tileable_noise(size, [(8, 0.5), (24, 0.5)], seed=1504)
    oxide = np.clip((0.38 - v) / 0.38, 0.0, 1.0) * np.clip((rust_noise - 0.45) / 0.55, 0.0, 1.0) * 0.35
    rgb[..., 0] += oxide * 0.16
    rgb[..., 1] += oxide * 0.06
    rgb[..., 2] += oxide * 0.02

    save_rgb(rgb, "tex_tv_iron.png")


if __name__ == "__main__":
    make_tv_wood()
    make_tv_chassis()
    make_tv_grille()
    make_tv_pcb()
    make_tv_iron()
    print("All 5 SotfWoodTv PBR textures generated successfully.")
