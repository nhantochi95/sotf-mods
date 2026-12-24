---
name: sotf-custom-blueprint
description: >-
  Build and fix Sons Of The Forest custom buildable blueprints (Method B /
  CustomBlueprintManager) in RedLoader 0.8.6 with Vietnamese Blueprint Book pages,
  exact hover-frame alignment, runtime in-game item icons, realistic multi-surface
  placement (tabletop, rug, wall, living tree trunk, ceiling), zero-spike runtime
  sync, GDI32 HDRP Vietnamese world text, persistence/co-op sync, and host-only
  destruction material refunds. Use when creating or editing SotfDecor items, TV
  blueprints, or any buildable ScrewStructure mod in sotf-mod-suite.
---

# SOTF Custom Blueprint Playbook (RedLoader 0.8.6)

Verified in-game on SOTF build 53951 / Unity 2022.2.16f1 IL2CPP / RedLoader 0.8.6 (`SotfDecor` v0.2.0).

## 1. Prefab & Multi-Ingredient Setup
1. Register recipe IDs in `docs/registry.md` first (each recipe uses `id` for built, `id - 1` for Bolt node; space IDs by 10).
2. Keep template prefabs as active children of an inactive `DontDestroyOnLoad` shelf (`shelf.SetActive(false)`).
3. Mark all procedural `Mesh`, `Material`, and `Texture2D` assets with `HideFlags.DontUnloadUnusedAsset` so `Game -> Title -> Game` reloads never unload them.
4. For multi-ingredient recipes, map **1 buildable child `GameObject` = 1 `StructureCraftingNodeIngredient`** (use submeshes / `sharedMaterials` when a single part needs multiple materials). Attach `StructureGhostSwapper` + `StructureCraftingNodeIngredient` (`OnValidate()`, `_itemId`, `_requiresAllPreviousIngredients = false`) before `CustomBlueprintManager.TryRegister(...)` in `OnSdkInitialized()`.
5. Unity procedural quads use left-handed CW front faces: `Tri(i0, i1, i2); Tri(i0, i2, i3);` (reversing turns boxes inside-out).
6. Never attach `Light` components to the shared template prefab (would glow on unfinished ghosts); attach lights only to `recipe._builtPrefab` inside `OnCraftingNodeCreated`.

## 2. Mandatory RedLoader 0.8.6 Fixes (in `OnCraftingNodeCreated`)
1. **Fix `AsPrefab` / `PrefabComponentEnabler` bug (CRITICAL):** RedLoader's `PrefabComponentEnabler` stores `Il2CppReferenceField` which Unity does NOT serialize onto instantiated clones, leaving `StructureCraftingNode` and `ScrewStructure` permanently disabled (`enabled = false`) → invisible ghosts and **nothing saved to `ScrewStructureInstancesSaveData.json` / `ScrewStructureNodeInstancesSaveData.json`**.
   - On both `node.gameObject` and `recipe._builtPrefab`: `DestroyImmediate` all `UnityUtils.PrefabComponentEnabler`, reparent under the inactive `DontDestroyOnLoad` shelf, set `SetActive(true)`, and set `node.enabled = true` / `screwStructure.enabled = true`.
2. **Clean `_builtPrefab`:** `DestroyImmediate` all leftover `StructureGhostSwapper` components; size `BoxCollider` to real visual bounds (`y = 0` to full height); copy `ScrewStructureDestruction` impact/particle/damage defaults from a vanilla wooden ScrewStructure (`PlanterFloorRecipe` or recipe `25`) and set sensible `_structureHp`.
3. **Indoor & terrain placement:** Copy area/layer masks from vanilla `PlanterFloorRecipe`, set `_allowParentingWithFreeFormStructures = true`, `_allowParentingWithScrewStructures = true`, `_allowParentingWithDynamicObjects = true`, `_autoFoundation = false`, `_isDiscovered = true`, `_isDiscoveredInCreative = true`.
4. **Crafting node collider & anchors:** Lift node `BoxCollider` bottom to `>= +0.25 m` above `y = 0` so `TerrainCollider` never rejects flat-ground placement; replace Lean-To's wide `GroundOffsetProvider._groundAnchors` with compact local anchors; update `StructureInteractionObjects/UiLocator` to the item center; call `node.InitColliders()`.

## 3. Blueprint Book Page (`1024×1024`) & Vietnamese Localization
1. **Localization table trap:** `BlueprintBookController.GetTranslation` reads **`LocalizationTools.ItemsTable` (`"Items"`)**, NOT `BlueprintBookTable` (`"BlueprintBook"`). Always write page titles and recipe display names to **both** `ItemsTable` and `BlueprintBookTable`. Book fonts (`Roboto-BookWhite`, `Roboto-Regular SDF`) render full Vietnamese diacritics cleanly.
2. **Deduplication on world re-entry:** Subscribe `SdkEvents.OnSonsSceneInitialized` inside `OnSdkInitialized()` (runs after `CustomBlueprintManager.OnSceneInit`) plus `OnGameStart()` fallback. Scan `BlueprintBookController._pages._pages` by recipe ID and update in place if found; never call `CreateBookPage` twice.
3. **Exact `1024×1024` UV & hover-frame coordinates** (visible page covers left `692×1024`, `u ∈ [0..0.676]`):
   - Top header banner behind white `_title`: `x: 0..704, y: 0..104`
   - Top recipe card (matches `PageSelectionOutline`): **`x: 88..340` (`w = 252`), `y: 212..490` (`h = 278`), radius `15`**
   - Bottom recipe card (matches `PageSelectionOutline`): **`x: 88..340` (`w = 252`), `y: 595..873` (`h = 278`), radius `15`**
   - Bottom prev/next pills behind white labels: `y: 920..982`, left `x: 92..356`, right `x: 380..644`
   - No horizontal divider between slots (matches vanilla pages).
4. **Runtime in-game item icons (mandatory):** Put only `xN` quantity text on the PNG in bold dark sepia (`segoeuib.ttf`, RGB `(56, 42, 30)`, `x = 468`, supporting 1 / 2 / 3 vertical ingredient rows). At runtime, fetch `ItemTools.GetIcon(itemId)`, blit via `RenderTexture.GetTemporary(..., RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)` into a readable `Texture2D`, auto-tint pure-white monochrome icons to sepia `(0.28, 0.22, 0.17)`, and alpha-blend at `centerPngX = 418` (2-row: top `y = 304 / 390`, bottom `y = 710 / 796`, size `72`; 1-row: `350 / 734`; 3-row: `266, 350, 434` / `650, 734, 818`, size `64`).
5. **Multi-page numbering trap:** `BlueprintBookController` automatically appends page indices (`" 2"`, `" 3"`...) across consecutive custom pages. Give all consecutive pages the **same** base localized title (e.g. `"ĐỒ NOEL"`), never embed `"1/7"`, `"2/7"` into the localized title string (which causes doubled pills like `ĐỒ NOEL 2/7 2`).
6. **Embedded resource rule:** Declare explicit `<EmbeddedResource Include="Assets\file.png"><LogicalName>file.png</LogicalName></EmbeddedResource>` in `.csproj` and verify presence in the built DLL via `Mono.Cecil`.

## 4. Host-Only Destruction Refund
- `ScrewStructureDestruction` does not auto-refund ingredients, and `FinalizeDestroy` is inlined by IL2CPP (Harmony patches on it silently never fire).
- Patch **both** `ScrewStructureDestruction.DestroyStructure` and `ScrewStructureManager.RegisterDestroyed` (deduplicated by `gameObject.GetInstanceID()`), guard with `if (!BoltNetwork.isServerOrNotRunning) return;`, and start `ScrewStructureDestruction.SpawnItemsWorker(...)` on `StructureCraftingSystem._instance` (persistent singleton so the coroutine survives object destruction).

## 5. Realistic Multi-Surface Placement (`SinglePlaceOperation` Patch) & IL2CPP Traps
Use when props must stand on tables/rugs/floors/ground, mount flush on walls/fireplaces/living tree trunks, or suspend from ceilings (reference: `SotfDecor/DecorPlacementPatch.cs`).
1. **NEVER call `__instance._onPlaced?.Invoke()` in `OnPlace` Prefix (CRITICAL):** `_onPlaced` IS `PlayerStructurePlaceAction.OnPlaceStructureNode`, which called `OnPlace`. Invoking it causes infinite recursion and a native **`0xc00000fd` (`STATUS_STACK_OVERFLOW`)** crash in `GameAssembly.dll`. Call `structureCraftingSystem.PlaceStructureNode(__instance._recipe, pos, rot, false, default, __instance._placeBuilt, false, null)` and `return false;` — `OnPlaceStructureNode` exits placement mode automatically on return.
2. **Keep `GroundOffsetProvider` intact & stay on `SinglePlaceOperation`:** Never `DestroyImmediate(GroundOffsetProvider)` (dereferenced natively on `Bottom` recipes); use a compact `Center` anchor. Keep `_isTreeStructure = false` and `_allowsTreePlacement = false` so SOTF never switches to `TreeStructurePlaceOperation` (treehouse platforms); custom raycasting handles living tree trunks cleanly inside `SinglePlaceOperation`.
3. **Avoid IL2CPP-inlined private targets:** Private methods like `SinglePlaceOperation.PhysicsPlacementLookup` (like `FinalizeDestroy`) may be inlined into callers. Patch public/interface entry points instead:
   - `PlayerStructurePlaceAction.LateUpdate` (Postfix)
   - `SinglePlaceOperation.ShowGhostAsValid` (Getter Postfix)
   - `SinglePlaceOperation.CheckIfPlacementSpaceIsValid` (Postfix)
   - `SinglePlaceOperation.TheForest_Player_Actions_PlayerStructurePlaceAction_IPlaceOperation_OnPlace` (Prefix)
   Clear stale `_dynamicParent`, `_screwParent`, `_freeFormParent`, and `TargetTree`, update `_placementTargetRoot`, `_placementTargetRotation`, `PreviewStructureNode.transform`, `HasValidPlacementTarget`, `TogglePlaceIcon(valid)`, and `GhostSwappers[i].SetValid(valid)`.
4. **Surface raycast filtering:** In `Physics.RaycastAll(..., QueryTriggerInteraction.Ignore)`, ignore layers `Player`, `Water`, `Ignore Raycast`, `FirstPerson`, `ViewModel`, `Ragdoll`, `UI`, `Actor`, `Enemy`, `Character`, `AI`, plus `previewRoot`, `playerRoot`, `StructureCraftingNode`, `PickUp`, and non-kinematic `attachedRigidbody` (prevents snapping onto passing NPCs/animals).
5. **Flush stacking & contextual hardware:** Size `BuiltBoxSize.y` to true visual mesh thickness (e.g. `0.02 m` for thin rugs) so tabletop props stack flush with zero hover gap. Attach contextual mounts (wall bracket / ceiling hook) once in `OnStructureRegistered` and re-check in `SyncWorldStructures` after world load so load ordering never drops brackets.

## 6. Zero-Spike Runtime, HDRP Vietnamese World Text, Persistence & Co-op
1. **Zero `FindObjectsOfType` polling in `OnUpdate()`:** Polling `FindObjectsOfType<ScrewStructure>()` caused `74.55 ms` `p99` frame spikes. Hook `ScrewStructureManager.Register(IScrewStructure)` (Harmony Postfix) for new builds, iterate `ScrewStructureManager._instance._structures` only during one-shot world sync (`OnGameStart`), and use a single throttled (`0.12 s`) `Physics.Raycast` for `[E]` prompts (`p99` stays `12–14 ms`).
2. **World-space Vietnamese text in HDRP:** Raw 3D `TextMeshPro` and `WorldSpace Canvas + TextMeshProUGUI` render invisible under SOTF's HDRP setup. Render UTF-8 Vietnamese offscreen via Windows **GDI32** (`CreateDIBSection` with positive `biHeight` bottom-up matching Unity `Texture2D`, `CreateFontW("Segoe UI")`, `DrawTextW`) into `new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)` on an `HDRP/Lit` quad (**`mipChain: false` is mandatory** to avoid `LoadRawTextureData: not enough data provided`).
3. **Custom state persistence & co-op sync:** Persist per-structure state via `ICustomSaveable<T>` (`SonsSaveTools`) keyed by `(recipeId, quantizedPos)`. Sync via `Packets.NetEvent` with host authority and an anti-duplication lock on item-granting interactions (e.g. opening Gift Boxes).
4. **Sittable props & identifier pitfalls:** Clone a vanilla chair/bench's `SeatTrigger` child onto `_builtPrefab` inside `OnCraftingNodeCreated`. Alias `using SysMath = System.Math;` alongside `Bolt` to avoid `Bolt.Math` ambiguity; a cloned seat is only checked for presence: **sitting on the sled is untested**, and one co-op player was sent to the menu while using it (cause unknown). Exact `ItemTools.Identifiers` names are `GPSTracker`, `PlasmaLighter`, and `TutorialBook`.

## 7. Red Ghost Inside a House
Check for an unfinished blueprint around the spot first: a house storey's node box fills the room up to the ceiling. Finish or cancel it before suspecting the item (see `sotf-house-designer`).
