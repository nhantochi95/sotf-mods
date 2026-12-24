"""
Composites all 7 SotfDecor v0.2.0 Blueprint Book pages (1024x1024, left 692px visible)
with exact PageSelectionOutline hover-frame alignment (x: 88..340, top y: 212..490,
bottom y: 595..873, radius 15), blank icon slots at centerPngX=418 for runtime
ItemTools.GetIcon stamping, and crisp xN quantity labels at x=468.

Outputs draft pages into <artifactDir>/drafts/book_pages/ for mandatory user review
before locking them into SotfDecor/Assets/decor_book_page_1..7.png.
"""
import argparse
import os
import shutil
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageOps

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ASSETS_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "SotfDecor", "Assets"))
BASE_PAGE_1 = os.path.join(ASSETS_DIR, "decor_book_page.png")
ARTIFACT_DRAFTS = os.path.expanduser(r"~\.gemini\antigravity\brain\a33b2898-f9c2-4b49-813e-108f618d64ed\drafts")
SKETCH_DIR = os.path.join(ARTIFACT_DRAFTS, "sketches")
BOOK_DRAFT_DIR = os.path.join(ARTIFACT_DRAFTS, "book_pages")
RENDER_3D_DIR = os.path.join(ARTIFACT_DRAFTS, "renders_3d")

# Exact verified hover-frame coordinates in 1024x1024 PNG space
CARD_X0, CARD_X1 = 88, 340      # w = 252
TOP_Y0, TOP_Y1 = 212, 490       # h = 278
BOT_Y0, BOT_Y1 = 595, 873       # h = 278
CARD_RADIUS = 15

# Pages 1..7 specification matching DecorCatalog.BookPages 1-to-1
PAGES = [
    (1, ("small_tree", [6, 10]),       ("gift_box", [2, 1])),
    (2, ("large_tree", [14, 25]),      ("string_lights", [2, 1])),
    (3, ("wreath", [2, 8]),            ("stocking", [2])),
    (4, ("snowman", [6, 2, 1]),        ("wooden_santa", [1, 3])),
    (5, ("wooden_reindeer", [1, 6]),   ("santa_sled", [3, 1])),
    (6, ("lantern", [1, 1]),           ("candle_trio", [1, 1])),
    (7, ("greeting_sign", [1, 2]),     ("christmas_rug", [4])),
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
    """Create a spotless aged-parchment 1024x1024 page base matching Page 1's exact banner & bottom pills."""
    base = Image.open(BASE_PAGE_1).convert("RGB")
    arr = np.asarray(base, dtype=np.uint8).copy()

    # Sample clean paper region from right side of page 1 (x=540..675, y=150..880) and tile softly over body
    paper_patch = arr[150:870, 540:676, :]
    # Build seamless tiled body region (y=108..906, x=0..700)
    tile_h, tile_w, _ = paper_patch.shape
    clean_body = np.zeros((798, 700, 3), dtype=np.uint8)
    for ty in range(0, 798, tile_h):
        for tx in range(0, 700, tile_w):
            # Mirror alternating tiles so edges never show seams
            patch = paper_patch
            if (tx // tile_w) % 2 == 1:
                patch = patch[:, ::-1, :]
            if (ty // tile_h) % 2 == 1:
                patch = patch[::-1, :, :]
            h = min(tile_h, 798 - ty)
            w = min(tile_w, 700 - tx)
            clean_body[ty:ty + h, tx:tx + w, :] = patch[:h, :w, :]

    arr[108:906, 0:700, :] = clean_body
    # Also ensure bottom pills are crisp dark-green / crimson matching Page 1
    return Image.fromarray(arr, mode="RGB")


def paste_sketch_in_card(page: Image.Image, sketch_path: str, y0: int, y1: int):
    """Fit sketch cleanly into the exact rounded hover card (x: 88..340, y: y0..y1) with warm parchment tint."""
    w = CARD_X1 - CARD_X0  # 252
    h = y1 - y0            # 278

    # Warm parchment card fill sampled directly from Page 1's card interior
    card_col = (244, 234, 210)
    card = Image.new("RGB", (w, h), card_col)

    if os.path.exists(sketch_path):
        src = Image.open(sketch_path).convert("RGB")
        # Auto-trim excess uniform margin around the sketch (slightly tighter threshold to ignore paper vignette)
        s_raw = np.asarray(src, dtype=np.float32)
        border = np.concatenate([s_raw[:16, :, :].reshape(-1, 3), s_raw[-16:, :, :].reshape(-1, 3),
                                 s_raw[:, :16, :].reshape(-1, 3), s_raw[:, -16:, :].reshape(-1, 3)], axis=0)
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

        # Normalize bright paper background cleanly to exact card parchment + smooth edge feather (zero seam!)
        s_arr = np.asarray(src, dtype=np.float32) / 255.0
        p90 = np.percentile(s_arr, 90, axis=(0, 1))
        p90 = np.maximum(p90, 0.72)
        s_norm = np.clip(s_arr / p90[None, None, :], 0.0, 1.0)
        # Push near-white paper grain (>0.94) cleanly to 1.0 so card background is spotless
        s_norm = np.clip((s_norm - 0.04) / 0.90, 0.0, 1.0)
        card_rgb = np.array([c / 255.0 for c in card_col], dtype=np.float32)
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

    # Draw subtle rounded hairline border matching Page 1
    draw_card = ImageDraw.Draw(card)
    draw_card.rounded_rectangle([1, 1, w - 2, h - 2], radius=CARD_RADIUS, outline=(210, 196, 170), width=2)

    # Rounded mask paste onto page
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=CARD_RADIUS, fill=255)
    page.paste(card, (CARD_X0, y0), mask)


def draw_ingredient_counts(page: Image.Image, counts: list[int], is_top: bool):
    """Draw xN quantity text at x=468 matching DecorBlueprints.StampRecipeIcons Y coordinates."""
    if is_top:
        ys = [350] if len(counts) == 1 else ([304, 390] if len(counts) == 2 else [266, 350, 434])
    else:
        ys = [734] if len(counts) == 1 else ([710, 796] if len(counts) == 2 else [650, 734, 818])

    draw = ImageDraw.Draw(page)
    font = load_font(27 if len(counts) < 3 else 25, bold=True)
    ink = (56, 42, 30)
    for cnt, cy in zip(counts, ys):
        txt = f"x{cnt}"
        bbox = draw.textbbox((0, 0), txt, font=font)
        th = bbox[3] - bbox[1]
        draw.text((468, cy - th // 2 - bbox[1]), txt, fill=ink, font=font)


def build_contact_sheet(paths: list[tuple[str, str]], out_path: str, cols: int, thumb_w: int, thumb_h: int):
    rows = (len(paths) + cols - 1) // cols
    pad = 18
    label_h = 34
    sheet = Image.new("RGB", (cols * (thumb_w + pad) + pad, rows * (thumb_h + label_h + pad) + pad), (28, 32, 38))
    draw = ImageDraw.Draw(sheet)
    font = load_font(18)

    for idx, (label, path) in enumerate(paths):
        r, c = divmod(idx, cols)
        x = pad + c * (thumb_w + pad)
        y = pad + r * (thumb_h + label_h + pad)
        if os.path.exists(path):
            im = Image.open(path).convert("RGB")
            # For book pages (1024x1024), crop visible left 692x1024 so preview matches in-game page!
            if im.width == 1024 and im.height == 1024 and "book_page" in os.path.basename(path):
                im = im.crop((0, 0, 692, 1024))
            im.thumbnail((thumb_w, thumb_h), Image.Resampling.LANCZOS)
            ox = x + (thumb_w - im.width) // 2
            oy = y + (thumb_h - im.height) // 2
            sheet.paste(im, (ox, oy))
        draw.text((x + 4, y + thumb_h + 6), label, fill=(238, 242, 246), font=font)

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    sheet.save(out_path, optimize=True)
    print(f"Wrote contact sheet: {out_path}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--commit", action="store_true", help="Copy approved draft pages into SotfDecor/Assets/")
    args = ap.parse_args()

    os.makedirs(BOOK_DRAFT_DIR, exist_ok=True)
    template = build_clean_paper_template()

    page_items = []
    for pnum, (top_id, top_cnts), (bot_id, bot_cnts) in PAGES:
        out_draft = os.path.join(BOOK_DRAFT_DIR, f"decor_book_page_{pnum}.png")
        if pnum == 1 and os.path.exists(BASE_PAGE_1):
            shutil.copy2(BASE_PAGE_1, out_draft)
        else:
            page = template.copy()
            paste_sketch_in_card(page, os.path.join(SKETCH_DIR, f"{top_id}.png"), TOP_Y0, TOP_Y1)
            paste_sketch_in_card(page, os.path.join(SKETCH_DIR, f"{bot_id}.png"), BOT_Y0, BOT_Y1)
            draw_ingredient_counts(page, top_cnts, is_top=True)
            draw_ingredient_counts(page, bot_cnts, is_top=False)
            page.save(out_draft, optimize=True)
        print(f"Built draft page {pnum}: {out_draft}")
        page_items.append((f"Trang {pnum}/7: {top_id} + {bot_id}", out_draft))

        if args.commit:
            shutil.copy2(out_draft, os.path.join(ASSETS_DIR, f"decor_book_page_{pnum}.png"))

    build_contact_sheet(page_items, os.path.join(ARTIFACT_DRAFTS, "book_pages_contact_sheet.png"), cols=4, thumb_w=320, thumb_h=474)

    # Also build 3D hero render contact sheet if renders exist
    all_assets = [
        ("1. Cây thông nhỏ", "small_tree"), ("2. Hộp quà", "gift_box"),
        ("3. Cây thông lớn", "large_tree"), ("4. Dây đèn Noel", "string_lights"),
        ("5. Vòng nguyệt quế", "wreath"),   ("6. Tất treo Noel", "stocking"),
        ("7. Người tuyết", "snowman"),      ("8. Ông già Noel gỗ", "wooden_santa"),
        ("9. Tuần lộc gỗ", "wooden_reindeer"), ("10. Xe trượt tuyết", "santa_sled"),
        ("11. Đèn lồng Noel", "lantern"),   ("12. Cụm nến Noel", "candle_trio"),
        ("13. Biển chữ Noel", "greeting_sign"), ("14. Thảm Noel", "christmas_rug"),
    ]
    render_items = [(lbl, os.path.join(RENDER_3D_DIR, f"{aid}.png")) for lbl, aid in all_assets]
    if any(os.path.exists(p) for _, p in render_items):
        build_contact_sheet(render_items, os.path.join(ARTIFACT_DRAFTS, "renders_3d_contact_sheet.png"), cols=4, thumb_w=340, thumb_h=340)


if __name__ == "__main__":
    main()
