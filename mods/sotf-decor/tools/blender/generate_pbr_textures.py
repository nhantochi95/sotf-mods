"""Generate seamless 512x512 procedural PBR albedo textures for SotfDecor v0.2.0."""
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "SotfDecor", "Assets", "Textures"))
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
        # Smoothstep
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


def save_rgb(arr: np.ndarray, name: str):
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    path = os.path.join(OUT_DIR, name)
    img.save(path, optimize=True)
    print(f"Wrote {name} ({os.path.getsize(path) // 1024} KB)")


def make_wood_bark(size=512):
    n1 = tileable_noise(size, [(6, 0.5), (14, 0.3), (32, 0.2)], seed=101)
    # Stretch vertically for bark fissures
    y = np.linspace(0, 2 * math.pi, size, endpoint=False)[:, None]
    x = np.linspace(0, 2 * math.pi, size, endpoint=False)[None, :]
    warp = tileable_noise(size, [(4, 0.6), (12, 0.4)], seed=102)
    ridges = 0.5 + 0.5 * np.sin(x * 16.0 + warp * 8.0 + np.sin(y * 3.0) * 1.4)
    ridges = np.power(ridges, 0.65)
    fine = tileable_noise(size, [(24, 0.5), (64, 0.5)], seed=103)
    v = 0.55 * ridges + 0.25 * n1 + 0.20 * fine
    c_dark = np.array([0.14, 0.09, 0.055], dtype=np.float32)
    c_mid = np.array([0.27, 0.18, 0.11], dtype=np.float32)
    c_hi = np.array([0.39, 0.28, 0.18], dtype=np.float32)
    rgb = np.where(v[..., None] < 0.55,
                   c_dark + (c_mid - c_dark) * (v[..., None] / 0.55),
                   c_mid + (c_hi - c_mid) * ((v[..., None] - 0.55) / 0.45))
    save_rgb(rgb, "tex_wood_bark.png")


def make_wood_carved(size=512):
    """Warm carved honey/cedar timber with organic grain rings."""
    y = np.linspace(0, 2 * math.pi, size, endpoint=False)[:, None]
    x = np.linspace(0, 2 * math.pi, size, endpoint=False)[None, :]
    warp = tileable_noise(size, [(3, 0.6), (8, 0.4)], seed=201)
    fine = tileable_noise(size, [(16, 0.4), (48, 0.6)], seed=202)
    rings = 0.5 + 0.5 * np.sin(x * 10.0 + warp * 10.0 + np.sin(y * 2.0) * 1.1)
    rings = 0.7 * rings + 0.3 * np.power(rings, 3.0)
    v = np.clip(0.65 * rings + 0.20 * fine + 0.15 * warp, 0.0, 1.0)
    c0 = np.array([0.34, 0.20, 0.10], dtype=np.float32)
    c1 = np.array([0.62, 0.42, 0.24], dtype=np.float32)
    rgb = c0 + (c1 - c0) * v[..., None]
    save_rgb(rgb, "tex_wood_carved.png")


def make_wood_plank(size=512):
    """Rustic milled pine planks with subtle seam lines & wood grain."""
    y = np.linspace(0, 2 * math.pi, size, endpoint=False)[:, None]
    x = np.linspace(0, 2 * math.pi, size, endpoint=False)[None, :]
    warp = tileable_noise(size, [(4, 0.7), (10, 0.3)], seed=301)
    fine = tileable_noise(size, [(20, 0.5), (64, 0.5)], seed=302)
    grain = 0.5 + 0.5 * np.sin(y * 14.0 + warp * 9.0 + np.sin(x * 2.0) * 0.8)
    v = np.clip(0.6 * grain + 0.25 * fine + 0.15 * warp, 0.0, 1.0)
    c0 = np.array([0.28, 0.17, 0.09], dtype=np.float32)
    c1 = np.array([0.55, 0.37, 0.21], dtype=np.float32)
    rgb = c0 + (c1 - c0) * v[..., None]
    # 4 horizontal plank seams with slight board-to-board tone variation
    board_idx = (np.arange(size) // (size // 4))
    tones = np.array([0.96, 1.04, 0.92, 1.02], dtype=np.float32)[board_idx][:, None, None]
    rgb *= tones
    for b in range(4):
        row = b * (size // 4)
        rgb[row:row + 3, :, :] *= 0.38
        if row + 3 < size:
            rgb[row + 3:row + 5, :, :] *= 1.08
    save_rgb(rgb, "tex_wood_plank.png")


def make_pine_needles(size=512):
    """Dense multi-tone evergreen spruce foliage texture."""
    n_macro = tileable_noise(size, [(6, 0.5), (16, 0.5)], seed=401)
    n_micro = tileable_noise(size, [(32, 0.4), (64, 0.6)], seed=402)
    # Directional diagonal needle strokes
    img = Image.new("RGB", (size, size), (24, 62, 28))
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(403)
    for _ in range(3800):
        cx = int(rng.integers(0, size))
        cy = int(rng.integers(0, size))
        ang = rng.uniform(-0.85, 0.85) + (math.pi * 0.5 if rng.random() < 0.3 else 0.0)
        length = rng.uniform(10, 26)
        dx = int(math.cos(ang) * length)
        dy = int(math.sin(ang) * length)
        tone = rng.uniform(0.0, 1.0)
        r = int(16 + tone * 34)
        g = int(48 + tone * 68)
        b = int(20 + tone * 28)
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                if -30 <= cx + ox <= size + 30 and -30 <= cy + oy <= size + 30:
                    draw.line((cx + ox, cy + oy, cx + ox + dx, cy + oy + dy), fill=(r, g, b), width=2)
    arr = np.asarray(img, dtype=np.float32) / 255.0
    arr *= (0.78 + 0.35 * n_macro[..., None]) * (0.88 + 0.20 * n_micro[..., None])
    save_rgb(arr, "tex_pine_needles.png")


def make_snow_frost(size=512):
    n1 = tileable_noise(size, [(6, 0.5), (18, 0.35), (48, 0.15)], seed=501)
    sparkle = tileable_noise(size, [(64, 1.0)], seed=502)
    c0 = np.array([0.80, 0.86, 0.94], dtype=np.float32)
    c1 = np.array([0.96, 0.98, 1.00], dtype=np.float32)
    rgb = c0 + (c1 - c0) * n1[..., None]
    rgb += np.where(sparkle[..., None] > 0.88, 0.06, 0.0)
    save_rgb(rgb, "tex_snow_frost.png")


def make_fabric_knit(size=512, base_rgb=(0.68, 0.08, 0.09), hi_rgb=(0.84, 0.16, 0.15), name="tex_fabric_red_knit.png", seed=601):
    """Cozy woven wool / knit texture with subtle herringbone stitch & fabric slub."""
    y = np.arange(size)[:, None]
    x = np.arange(size)[None, :]
    stitch = 0.5 + 0.5 * np.sin((x + (y // 8) * 4) * (2 * math.pi / 16.0)) * np.sin(y * (2 * math.pi / 8.0))
    warp = 0.5 + 0.5 * np.sin(x * (2 * math.pi / 6.0)) * 0.5 + 0.25 * np.sin(y * (2 * math.pi / 6.0))
    n = tileable_noise(size, [(8, 0.5), (24, 0.3), (64, 0.2)], seed=seed)
    v = np.clip(0.45 * stitch + 0.25 * warp + 0.30 * n, 0.0, 1.0)
    c0 = np.array(base_rgb, dtype=np.float32)
    c1 = np.array(hi_rgb, dtype=np.float32)
    rgb = c0 + (c1 - c0) * v[..., None]
    save_rgb(rgb, name)


def make_nordic_rug(size=512):
    """Hand-woven Scandinavian Christmas rug (UV 0..1 maps across full rug)."""
    img = Image.new("RGB", (size, size), (146, 22, 26))
    draw = ImageDraw.Draw(img)

    # Outer evergreen border
    m1 = 22
    draw.rectangle([0, 0, size - 1, size - 1], fill=(24, 68, 36))
    # Cream stitched framing stripe
    draw.rectangle([m1, m1, size - 1 - m1, size - 1 - m1], fill=(230, 218, 194))
    m2 = 34
    draw.rectangle([m2, m2, size - 1 - m2, size - 1 - m2], fill=(142, 20, 24))
    # Gold inner pinstripe
    m3 = 52
    draw.rectangle([m3, m3, size - 1 - m3, size - 1 - m3], outline=(208, 160, 56), width=5)
    # Dark crimson inner field with subtle plaid grid
    m4 = 96
    draw.rectangle([m4, m4, size - 1 - m4, size - 1 - m4], fill=(122, 18, 22))
    for k in range(m4 + 16, size - m4, 32):
        draw.line([(k, m4), (k, size - m4)], fill=(96, 14, 18), width=4)
        draw.line([(m4, k), (size - m4, k)], fill=(96, 14, 18), width=4)
        draw.line([(k + 6, m4), (k + 6, size - m4)], fill=(30, 74, 40), width=2)
        draw.line([(m4, k + 6), (size - m4, k + 6)], fill=(30, 74, 40), width=2)

    # Geometric Nordic snowflakes along border bands
    def draw_snowflake(cx, cy, r, col, w=3):
        for ang_deg in range(0, 360, 45):
            a = math.radians(ang_deg)
            ux, uy = math.cos(a), math.sin(a)
            px, py = -uy, ux
            ex, ey = int(round(cx + ux * r)), int(round(cy + uy * r))
            draw.line([(cx, cy), (ex, ey)], fill=col, width=w)
            if ang_deg % 90 == 0:
                bx = cx + ux * r * 0.56
                by = cy + uy * r * 0.56
                tip = r * 0.28
                for s in (-1, 1):
                    tx = int(round(bx + (ux * 0.65 + px * s * 0.76) * tip))
                    ty = int(round(by + (uy * 0.65 + py * s * 0.76) * tip))
                    draw.line([(int(round(bx)), int(round(by))), (tx, ty)], fill=col, width=max(1, w - 1))

    # Border diamond & snowflake band
    for pos in range(74, size - 70, 52):
        draw_snowflake(pos, 74, 13, (238, 228, 204), 2)
        draw_snowflake(pos, size - 74, 13, (238, 228, 204), 2)
        draw_snowflake(74, pos, 13, (238, 228, 204), 2)
        draw_snowflake(size - 74, pos, 13, (238, 228, 204), 2)

    # Large centerpiece Nordic medallion snowflake
    cx, cy = size // 2, size // 2
    draw.polygon([(cx, cy - 92), (cx + 92, cy), (cx, cy + 92), (cx - 92, cy)],
                 fill=(24, 66, 36), outline=(224, 182, 72))
    draw.polygon([(cx, cy - 76), (cx + 76, cy), (cx, cy + 76), (cx - 76, cy)],
                 fill=(136, 22, 26), outline=(238, 228, 204))
    draw_snowflake(cx, cy, 52, (242, 234, 212), 5)
    # Corner stars inside center panel
    for ox in (-104, 104):
        for oy in (-104, 104):
            draw_snowflake(cx + ox, cy + oy, 22, (226, 188, 92), 3)

    # Overlay woven tapestry yarn grain
    arr = np.asarray(img, dtype=np.float32) / 255.0
    y = np.arange(size)[:, None]
    x = np.arange(size)[None, :]
    weave = 0.90 + 0.14 * np.sin(x * (2 * math.pi / 4.0)) * np.sin(y * (2 * math.pi / 4.0))
    n = tileable_noise(size, [(10, 0.5), (32, 0.5)], seed=701)
    arr = np.clip(arr * weave[..., None] * (0.90 + 0.18 * n[..., None]), 0.0, 1.0)
    save_rgb(arr, "tex_nordic_rug.png")


def make_metal_and_rope(size=512):
    # Brushed antique gold
    n = tileable_noise(size, [(8, 0.4), (32, 0.6)], seed=801)
    y = np.arange(size)[:, None]
    streak = tileable_noise(size, [(4, 0.3), (48, 0.7)], seed=802)
    streak = streak[:, ::4]
    streak = np.repeat(streak, 4, axis=1)
    v = np.clip(0.55 * n + 0.45 * streak, 0.0, 1.0)
    c0 = np.array([0.74, 0.52, 0.14], dtype=np.float32)
    c1 = np.array([0.98, 0.80, 0.30], dtype=np.float32)
    save_rgb(c0 + (c1 - c0) * v[..., None], "tex_gold_metal.png")

    # Hammered wrought iron
    n2 = tileable_noise(size, [(12, 0.5), (28, 0.35), (64, 0.15)], seed=803)
    c0 = np.array([0.08, 0.085, 0.095], dtype=np.float32)
    c1 = np.array([0.22, 0.23, 0.25], dtype=np.float32)
    save_rgb(c0 + (c1 - c0) * n2[..., None], "tex_iron_forged.png")

    # Braided hemp rope
    x = np.linspace(0, 2 * math.pi, size, endpoint=False)[None, :]
    y = np.linspace(0, 2 * math.pi, size, endpoint=False)[:, None]
    braid = 0.5 + 0.5 * np.sin((x * 8.0 + y * 16.0))
    fibers = tileable_noise(size, [(24, 0.5), (64, 0.5)], seed=804)
    v3 = np.clip(0.65 * braid + 0.35 * fibers, 0.0, 1.0)
    c0 = np.array([0.36, 0.27, 0.16], dtype=np.float32)
    c1 = np.array([0.66, 0.54, 0.36], dtype=np.float32)
    save_rgb(c0 + (c1 - c0) * v3[..., None], "tex_rope_hemp.png")


def make_sign_wood(size=512):
    """Warm framed cedar signboard face so crisp white/gold/dark Vietnamese text pops."""
    y = np.linspace(0, 2 * math.pi, size, endpoint=False)[:, None]
    x = np.linspace(0, 2 * math.pi, size, endpoint=False)[None, :]
    warp = tileable_noise(size, [(4, 0.6), (12, 0.4)], seed=901)
    grain = 0.5 + 0.5 * np.sin(y * 12.0 + warp * 8.0)
    fine = tileable_noise(size, [(24, 0.5), (64, 0.5)], seed=902)
    v = np.clip(0.55 * grain + 0.25 * fine + 0.20 * warp, 0.0, 1.0)
    c0 = np.array([0.16, 0.095, 0.055], dtype=np.float32)
    c1 = np.array([0.30, 0.19, 0.11], dtype=np.float32)
    arr = c0 + (c1 - c0) * v[..., None]
    img = Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)
    # Decorative burned timber inner frame
    draw.rectangle([14, 14, size - 15, size - 15], outline=(215, 168, 72), width=6)
    draw.rectangle([26, 26, size - 27, size - 27], outline=(58, 32, 16), width=3)
    path = os.path.join(OUT_DIR, "tex_sign_wood.png")
    img.save(path, optimize=True)
    print(f"Wrote tex_sign_wood.png ({os.path.getsize(path) // 1024} KB)")


if __name__ == "__main__":
    make_wood_bark()
    make_wood_carved()
    make_wood_plank()
    make_pine_needles()
    make_snow_frost()
    make_fabric_knit(512, (0.58, 0.05, 0.07), (0.82, 0.14, 0.14), "tex_fabric_red_knit.png", seed=601)
    make_fabric_knit(512, (0.82, 0.78, 0.70), (0.97, 0.94, 0.88), "tex_fabric_cream_knit.png", seed=602)
    make_fabric_knit(512, (0.06, 0.30, 0.12), (0.14, 0.48, 0.20), "tex_fabric_green_knit.png", seed=603)
    make_nordic_rug()
    make_metal_and_rope()
    make_sign_wood()
    print("All PBR textures generated cleanly.")
