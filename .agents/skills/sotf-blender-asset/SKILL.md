---
name: sotf-blender-asset
description: >-
  Author, export, and QA 3D props and Vietnamese Blueprint Book page artwork for
  SOTF mods using headless Blender 5.3 (.sotfmesh.gz binary meshes + procedural
  PBR textures + studio renders) and Codex sepia sketches composited onto 1024x1024
  book pages. Use when creating or updating 3D models, materials, or book page
  illustrations for SotfDecor, TV blueprints, Tết/Halloween packs, or furniture mods.
---

# SOTF Blender 3D Asset & Blueprint Book Art Pipeline

Verified across all 14 props, 13 PBR textures, and 7 Blueprint Book pages of `SotfDecor` v0.2.0.

## 1. Headless Blender 5.3 -> `.sotfmesh.gz` Export Contract
- **Blender binary:** `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe --background --python <script.py>`.
- **Modeling coordinate convention (Blender RH Z-up):**
  - `Z` = up, `+Y` = front facing viewer, `X` = right.
  - Floor/tabletop props rest flush at `z = 0.0`, centered near `(0, 0)`.
  - Wall-mounted props clamp back geometry to `y >= 0.002` with decorative face pointing `+Y`, centered around `z = 0.0`.
- **Unity LH Y-up export conversion** (see `sotf-decor/tools/blender/common_export.py` & `MeshAssetLoader.cs` `SMF1` gzip format):
  - Vertex transform: `(bx, by, bz) -> (bx, bz, by)`.
  - Triangle winding flip: `(i0, i1, i2) -> (i0, i2, i1)` so front faces remain outward-facing in Unity.
- **Ingredient-to-part mapping:** Each buildable `part` exported in `.sotfmesh.gz` maps 1-to-1 to a `StructureCraftingNodeIngredient` in the recipe; always validate total part counts per `itemId` via `check_ingredients` during export.

## 2. Procedural PBR Textures & Visual Hygiene
- Generate seamless `512×512` PBR PNGs into `Assets\Textures\tex_*.png` and embed explicitly via `<EmbeddedResource>` in `.csproj`.
- Keep triangle counts lightweight (~3,000–12,000 tris per hero prop) and share material instances across props (`DecorMaterials`) so 14+ Blender props add `< 0.5 ms` frame time at 1080p.
- Inspect flat texture outputs via `read_file` before committing (catches procedural symmetry bugs such as crooked snowflake branches early).

## 3. Studio 3D QA Gate (Before Entering Game)
- Render a clean 3/4 studio preview (`render_hero_preview`) for every new or modified model and assemble a contact sheet.
- Visually inspect every render via `read_file` checking: real-world scale & proportions, grounded feet / flush wall backs, zero floating sub-parts, crisp normal orientation, and correct `+Y` front facing.

## 4. Blueprint Book Page Artwork (`1024×1024`)
- Use `tcn:codex-image-agent` to generate survival-guide sepia parchment sketches into a draft folder (`<artifactDir>/drafts/sketches/`). Always present drafts to the user for explicit approval before copying into `Assets\`.
- Composite pairs of approved sketches onto `1024×1024` book pages with `build_book_pages.py` (run with a Python that has Pillow + numpy, e.g. the CAD venv Python if system `py` lacks Pillow):
  - Align sketch frames strictly to SOTF's hover outline (`PageSelectionOutline`): `x: 88..340` (`w = 252`), top `y: 212..490`, bottom `y: 595..873`, corner radius `15`.
  - Render only dark bold sepia `xN` quantity counts (`segoeuib.ttf`, RGB `(56, 42, 30)`) at `x = 468` and leave `x = 418` blank so runtime `ItemTools.GetIcon(itemId)` stamps genuine in-game icons cleanly.
  - After `dotnet build`, verify all embedded `.sotfmesh.gz`, `tex_*.png`, and `decor_book_page_*.png` resources exist inside the compiled DLL via `Mono.Cecil`.
