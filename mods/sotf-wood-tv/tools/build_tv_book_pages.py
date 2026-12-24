"""
Composites the 2 SotfWoodTv v2.0.0 Blueprint Book pages (1024x1024, left 692px visible)
with exact PageSelectionOutline hover-frame alignment (x: 88..340, top y: 212..490,
bottom y: 595..873, radius 15), blank icon slots at centerPngX=418 for runtime
ItemTools.GetIcon stamping, and crisp bold dark sepia xN quantity labels at x=468.

Outputs draft pages and a side-by-side contact sheet strictly inside the review drafts
directory for mandatory user approval before copying into SotfWoodTv/Assets/ (--commit).
"""
import argparse
import os
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ASSETS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "SotfWoodTv", "Assets"))
DECOR_BASE_PAGE = os.path.abspath(
    os.path.join(SCRIPT_DIR, "..", "..", "sotf-decor", "SotfDecor", "Assets", "decor_book_page.png")
)

DEFAULT_DRAFT_DIR = os.path.expanduser(r"~\.gemini\antigravity\brain\a33b2898-f9c2-4b49-813e-108f618d64ed\drafts\tv_phase3")

# Exact verified SOTF Blueprint Book coordinates in 1024x1024 PNG space
PAGE_SIZE = 1024
VISIBLE_W = 692
BANNER_BOX = (0, 0, 704, 104)          # x: 0..704, y: 0..104
LEFT_PILL_BOX = (92, 920, 356, 982)    # Prev pill
RIGHT_PILL_BOX = (380, 920, 644, 982)  # Next pill
PILL_RADIUS = 10

CARD_X0, CARD_X1 = 88, 340             # w = 252 (matches PageSelectionOutline)
TOP_Y0, TOP_Y1 = 212, 490              # h = 278
BOT_Y0, BOT_Y1 = 595, 873              # h = 278
CARD_RADIUS = 15

# Theme palette: deep slate-teal/navy matching SotfWoodTv tech-survival theme
BANNER_COLOR = (35, 70, 90)            # #23465A
LEFT_PILL_COLOR = (133, 56, 54)        # Classic SOTF muted crimson-rust prev pill
RIGHT_PILL_COLOR = (35, 70, 90)        # Matching #23465A next pill
CARD_FILL = (244, 234, 210)
CARD_OUTLINE = (210, 196, 170)
COUNT_INK = (56, 42, 30)               # Bold dark sepia

# Pages 1..2 specification matching SotfWoodTv v2.0.0 catalog
PAGES = [
    (
        1,
        ("tv_small", ["x1", "x2", "x4"]),
        ("tv_wall", ["x1", "x3", "x2"]),
    ),
    (
        2,
        ("tv_cinema", ["x2", "x4", "x6"]),
        ("tv_speaker", ["x1", "x2", "x2"]),
    ),
]


def load_font(size: int, bold: bool = False):
    candidates = (
        (r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf", r"C:\Windows\Fonts\segoeui.ttf")
        if bold else
        (r"C:\Windows\Fonts\segoeui.ttf", r"C:\Windows\Fonts\arialbd.ttf", r"C:\Windows\Fonts\calibri.ttf")
    )
    for p in candidates:
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def build_clean_paper_template() -> Image.Image:
    """Create a spotless 1024x1024 aged-parchment page base with deep slate-teal banner & bottom pills."""
    if os.path.exists(DECOR_BASE_PAGE):
        base = Image.open(DECOR_BASE_PAGE).convert("RGB")
        src = np.asarray(base, dtype=np.uint8)
        # Sample wide organic spotless SOTF parchment region (500x785) to avoid narrow tiling artifacts
        patch = src[125:910, 524:1024, :].astype(np.float32)  # (785, 500, 3)
        ph, pw, _ = patch.shape

        # Build organic 1024px-wide strip by soft-crossfading flipped/shifted wide patches (no visible symmetry)
        strip_w = np.zeros((ph, PAGE_SIZE, 3), dtype=np.float32)
        p_left = patch[:, ::-1, :]                # 500px wide
        p_mid = patch[::-1, :, :]                 # 500px wide, vertically flipped to break symmetry
        p_right = patch[::-1, ::-1, :]            # 500px wide rotated 180 deg (full height)
        blend = 64

        strip_w[:, :pw, :] = p_left
        # Crossfade p_mid starting at x = pw - blend (436..936)
        x_mid = pw - blend
        alpha = np.linspace(0.0, 1.0, blend, dtype=np.float32)[None, :, None]
        strip_w[:, x_mid:pw, :] = strip_w[:, x_mid:pw, :] * (1.0 - alpha) + p_mid[:, :blend, :] * alpha
        strip_w[:, pw:x_mid + pw, :] = p_mid[:, blend:, :]
        # Crossfade p_right into remaining tail (x = x_mid + pw - blend .. 1024)
        x_r = x_mid + pw - blend  # 872
        tail_w = PAGE_SIZE - x_r  # 152
        strip_w[:, x_r:x_r + blend, :] = (
            strip_w[:, x_r:x_r + blend, :] * (1.0 - alpha) + p_right[:, :blend, :] * alpha
        )
        strip_w[:, x_r + blend:PAGE_SIZE, :] = p_right[:, blend:tail_w, :]

        # Extend vertically from 785px to 1024px with a soft 64px vertical crossfade
        canvas = np.zeros((PAGE_SIZE, PAGE_SIZE, 3), dtype=np.float32)
        canvas[:ph, :, :] = strip_w
        y_bot = ph - blend  # 721
        rem_h = PAGE_SIZE - y_bot  # 303
        bot_patch = strip_w[::-1, ::-1, :][:rem_h, :, :]
        v_alpha = np.linspace(0.0, 1.0, blend, dtype=np.float32)[:, None, None]
        canvas[y_bot:ph, :, :] = canvas[y_bot:ph, :, :] * (1.0 - v_alpha) + bot_patch[:blend, :, :] * v_alpha
        canvas[ph:PAGE_SIZE, :, :] = bot_patch[blend:rem_h, :, :]
        arr = np.clip(canvas, 0, 255).astype(np.uint8)
    else:
        # Deterministic warm aged-parchment fallback if sibling decor asset is unavailable
        rng = np.random.default_rng(2026)
        noise = rng.normal(0.0, 3.2, size=(PAGE_SIZE, PAGE_SIZE, 1))
        base_col = np.array([[[240.0, 227.0, 200.0]]], dtype=np.float32)
        arr = np.clip(base_col + noise, 0, 255).astype(np.uint8)

    # Subtle paper-grain modulation helper so painted banner/pills sit naturally on parchment
    parch_lum = arr.mean(axis=2, keepdims=True).astype(np.float32)
    parch_grain = np.clip(parch_lum / max(float(parch_lum.mean()), 1.0), 0.94, 1.06)
    grain_mix = 0.65 + 0.35 * parch_grain

    # Top banner (x: 0..704, y: 0..104) in deep slate-teal/navy #23465A
    bx0, by0, bx1, by1 = BANNER_BOX
    banner_rgb = np.array(BANNER_COLOR, dtype=np.float32)[None, None, :]
    arr[by0:by1, bx0:bx1, :] = np.clip(
        banner_rgb * grain_mix[by0:by1, bx0:bx1, :], 0, 255
    ).astype(np.uint8)

    page = Image.fromarray(arr, mode="RGB")

    # Bottom Prev / Next pills (y: 920..982, x: 92..356 & x: 380..644)
    def paint_pill(box: tuple[int, int, int, int], color: tuple[int, int, int]):
        x0, y0, x1, y1 = box
        pw, ph = x1 - x0, y1 - y0
        pill_arr = np.clip(
            np.array(color, dtype=np.float32)[None, None, :] * grain_mix[y0:y1, x0:x1, :],
            0, 255,
        ).astype(np.uint8)
        pill_img = Image.fromarray(pill_arr, mode="RGB")
        mask = Image.new("L", (pw, ph), 0)
        ImageDraw.Draw(mask).rounded_rectangle([0, 0, pw - 1, ph - 1], radius=PILL_RADIUS, fill=255)
        page.paste(pill_img, (x0, y0), mask)

    paint_pill(LEFT_PILL_BOX, LEFT_PILL_COLOR)
    paint_pill(RIGHT_PILL_BOX, RIGHT_PILL_COLOR)

    return page


def paste_sketch_in_card(page: Image.Image, sketch_path: str, y0: int, y1: int):
    """Fit sepia sketch cleanly into the exact rounded hover card (x: 88..340, y: y0..y1)."""
    w = CARD_X1 - CARD_X0  # 252
    h = y1 - y0            # 278
    card = Image.new("RGB", (w, h), CARD_FILL)

    if not os.path.exists(sketch_path):
        raise FileNotFoundError(f"Missing sketch file: {sketch_path}")

    src = Image.open(sketch_path).convert("RGB")
    # Auto-trim excess uniform margin around the sketch
    s_raw = np.asarray(src, dtype=np.float32)
    border = np.concatenate([
        s_raw[:16, :, :].reshape(-1, 3),
        s_raw[-16:, :, :].reshape(-1, 3),
        s_raw[:, :16, :].reshape(-1, 3),
        s_raw[:, -16:, :].reshape(-1, 3),
    ], axis=0)
    bg_med = np.median(border, axis=0)
    dist = np.linalg.norm(s_raw - bg_med[None, None, :], axis=2)
    mask_arr = dist > 26.0
    ys, xs = np.where(mask_arr)
    if len(xs) > 40 and len(ys) > 40:
        pad_px = max(14, int(min(src.size) * 0.04))
        bx0 = max(0, int(xs.min()) - pad_px)
        by0 = max(0, int(ys.min()) - pad_px)
        bx1 = min(src.width, int(xs.max()) + pad_px)
        by1 = min(src.height, int(ys.max()) + pad_px)
        src = src.crop((bx0, by0, bx1, by1))

    # Fit inside card with clean breathing margin
    inner_w, inner_h = w - 24, h - 24
    src.thumbnail((inner_w, inner_h), Image.Resampling.LANCZOS)

    # Normalize bright paper background cleanly to exact card parchment + smooth edge feather
    s_arr = np.asarray(src, dtype=np.float32) / 255.0
    p90 = np.percentile(s_arr, 90, axis=(0, 1))
    p90 = np.maximum(p90, 0.72)
    s_norm = np.clip(s_arr / p90[None, None, :], 0.0, 1.0)
    # Push near-white paper grain (>0.94) cleanly to 1.0 so card interior stays spotless
    s_norm = np.clip((s_norm - 0.04) / 0.90, 0.0, 1.0)
    card_rgb = np.array([c / 255.0 for c in CARD_FILL], dtype=np.float32)
    blended = np.clip(s_norm * card_rgb[None, None, :], 0.0, 1.0)
    blended_img = Image.fromarray((blended * 255.0).astype(np.uint8), mode="RGB")

    # 10px edge feather mask so sketch edges dissolve invisibly into the card parchment
    bw, bh = blended_img.size
    fx = np.minimum(np.arange(bw), np.arange(bw)[::-1])
    fy = np.minimum(np.arange(bh), np.arange(bh)[::-1])
    f_alpha = np.clip(np.minimum(fx[None, :], fy[:, None]) / 10.0, 0.0, 1.0)
    feather = Image.fromarray((f_alpha * 255.0).astype(np.uint8), mode="L")

    ox = (w - bw) // 2
    oy = (h - bh) // 2
    card.paste(blended_img, (ox, oy), feather)

    # Subtle rounded hairline border matching SOTF PageSelectionOutline
    draw_card = ImageDraw.Draw(card)
    draw_card.rounded_rectangle([1, 1, w - 2, h - 2], radius=CARD_RADIUS, outline=CARD_OUTLINE, width=2)

    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=CARD_RADIUS, fill=255)
    page.paste(card, (CARD_X0, y0), mask)


def draw_ingredient_counts(page: Image.Image, labels: list[str], is_top: bool):
    """Draw 3-row bold dark sepia xN labels at x=468, leaving x=418 blank for runtime ItemTools.GetIcon."""
    if is_top:
        ys = [350] if len(labels) == 1 else ([304, 390] if len(labels) == 2 else [266, 350, 434])
    else:
        ys = [734] if len(labels) == 1 else ([710, 796] if len(labels) == 2 else [650, 734, 818])

    draw = ImageDraw.Draw(page)
    font = load_font(27 if len(labels) < 3 else 25, bold=True)
    for txt, cy in zip(labels, ys):
        bbox = draw.textbbox((0, 0), txt, font=font)
        th = bbox[3] - bbox[1]
        draw.text((468, cy - th // 2 - bbox[1]), txt, fill=COUNT_INK, font=font)


def build_contact_sheet(paths: list[tuple[str, str]], out_path: str, cols: int = 2, thumb_w: int = 480, thumb_h: int = 710):
    rows = (len(paths) + cols - 1) // cols
    pad = 24
    label_h = 40
    sheet = Image.new(
        "RGB",
        (cols * (thumb_w + pad) + pad, rows * (thumb_h + label_h + pad) + pad),
        (28, 32, 38),
    )
    draw = ImageDraw.Draw(sheet)
    font = load_font(20, bold=True)

    for idx, (label, path) in enumerate(paths):
        r, c = divmod(idx, cols)
        x = pad + c * (thumb_w + pad)
        y = pad + r * (thumb_h + label_h + pad)
        if os.path.exists(path):
            im = Image.open(path).convert("RGB")
            # Crop visible left 692x1024 so preview matches in-game book page UV (u in [0..0.676])
            if im.width == PAGE_SIZE and im.height == PAGE_SIZE:
                im = im.crop((0, 0, VISIBLE_W, PAGE_SIZE))
            im.thumbnail((thumb_w, thumb_h), Image.Resampling.LANCZOS)
            ox = x + (thumb_w - im.width) // 2
            oy = y + (thumb_h - im.height) // 2
            sheet.paste(im, (ox, oy))
        draw.text((x + 4, y + thumb_h + 8), label, fill=(238, 242, 246), font=font)

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    sheet.save(out_path, optimize=True)
    print(f"Wrote contact sheet: {out_path}")


def main():
    ap = argparse.ArgumentParser(description="Build SotfWoodTv v2.0.0 1024x1024 Blueprint Book pages.")
    ap.add_argument("--draft-dir", default=DEFAULT_DRAFT_DIR, help="Output folder for draft pages and contact sheet")
    ap.add_argument("--sketch-dir", default=None, help="Input folder containing tv_*.png sepia sketches")
    ap.add_argument("--commit", action="store_true", help="Copy approved draft pages into SotfWoodTv/Assets/")
    args = ap.parse_args()

    draft_dir = os.path.abspath(args.draft_dir)
    sketch_dir = os.path.abspath(args.sketch_dir) if args.sketch_dir else os.path.join(draft_dir, "sketches")
    os.makedirs(draft_dir, exist_ok=True)

    template = build_clean_paper_template()
    page_items = []

    for pnum, (top_id, top_labels), (bot_id, bot_labels) in PAGES:
        out_draft = os.path.join(draft_dir, f"tv_book_page_{pnum}.png")
        page = template.copy()
        paste_sketch_in_card(page, os.path.join(sketch_dir, f"{top_id}.png"), TOP_Y0, TOP_Y1)
        paste_sketch_in_card(page, os.path.join(sketch_dir, f"{bot_id}.png"), BOT_Y0, BOT_Y1)
        draw_ingredient_counts(page, top_labels, is_top=True)
        draw_ingredient_counts(page, bot_labels, is_top=False)
        page.save(out_draft, optimize=True)
        print(f"Built draft page {pnum}: {out_draft}")
        page_items.append((f"Trang {pnum}/2: {top_id} + {bot_id}", out_draft))

        if args.commit:
            os.makedirs(ASSETS_DIR, exist_ok=True)
            dst = os.path.join(ASSETS_DIR, f"tv_book_page_{pnum}.png")
            shutil.copy2(out_draft, dst)
            print(f"Committed page {pnum}: {dst}")

    contact_sheet_path = os.path.join(draft_dir, "tv_book_pages_contact_sheet.png")
    build_contact_sheet(page_items, contact_sheet_path, cols=2, thumb_w=480, thumb_h=710)


if __name__ == "__main__":
    main()
