# Minimap

Listed as **Modern Minimap**. A low-poly 3D minimap in the bottom-left corner that turns with the view and shows up when it helps (20 m travelled within 5 s, gliding or driving, a waypoint set, new ground found, a key tap). The pause menu becomes a full-screen map: a list of everything on it down the left (hide, highlight or target per item or per group), team markers with a name, colour and GPS icon, buttons for what the minimap shows, and a MAP button that hands it to a gamepad. A fog of war lifts as players explore; it is saved with the world and shared in multiplayer. Terrain, sea, lakes, every standing tree and what players built are drawn as simple meshes, with the game's own GPS icons on top.

**Repo** [ChoqueCastroLD/sotf-minimap](https://github.com/ChoqueCastroLD/sotf-minimap) · **Version** 1.4.2 · **Multiplayer** every player needs it; explored ground and waypoints are shared. Also works in single player.

## Contents

[Files](#files) · [Rendering](#rendering) · [World](#world) · [Fog](#fog) · [UI](#ui) · [Network](#network) · [Reusable lessons](#reusable-lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Mod.cs): the entry point, `ICustomSaveable` for the fog and waypoint, settings, debug commands (`minimap_reveal`, `minimap_fog_reset`, `minimap_waypoint`, `minimap_stats`, `minimap_tune`).
- [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Core.cs): boot, enter/leave the world a moment after it is ready, the tick, pause menu events, error dedupe.
- [`Bars.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Bars.cs): replaces the vanilla vitals gauge (`PlayerVitalUiRenderTextureGroup` under `ToggleableHUD`) and the GPS tracker map canvases (`PlayerUI/PlayerMiniMap`) with bars and ring badges, built once under the game's HUD so they hide with it. Reads `LocalPlayer.Vitals` (`GetHealthFactor`, `GetStaminaFactor`, `GetVitalityFactor` caps stamina, `GetFullnessFactor`/`GetHydrationFactor`/`GetRestFactor`, `_currentStrengthLevel`) and `PlayerArmourSystem._armourSlotData` (`RemainingArmourpoints / ArmourPiece.ArmourRating`); reuses the vanilla `HydrationIcon`/`FullnessIcon`/`RestedIcon` sprites.
- [`Render.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Render.cs): one `CommandBuffer` that draws the meshes into a `RenderTexture`, the time-of-day tint.
- [`World.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/World.cs): terrain height, the palette, lighting and fog colours, all in plain float maths.
- [`Island.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Island.cs): the coarse whole-island mesh in tiles, lakes found on a 16 m grid.
- [`Chunks.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Chunks.cs): the detailed 128 m pieces near the player: ground and low-poly trees.
- [`Trees.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Trees.cs): every tree from `WorldObjectLocator` data, by chunk, kept current by two patches.
- [`Builds.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Builds.cs): built structures and placed items as boxes, from the game's created / registered events.
- [`Fog.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Fog.cs): explored cells as bits in 32 × 32 blocks, stamping, merging, saving.
- [`Hud.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Hud.cs), [`FullMap.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/FullMap.cs): the corner minimap and the pause-menu map, markers, labels, input.
- [`Waypoints.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Waypoints.cs), [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Net.cs): waypoints and the route ribbon; fog blocks and waypoints over one `NetEvent`.
- [`Shift.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Shift.cs): moves the game's pickup messages above the minimap and back.
- [`BlueprintList.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/BlueprintList.cs): the optional hiding of the game's blueprint "Gather X n/m" list (`HudGui.DisplayRequiredCollectionCountForItems`).
- [`Gfx.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Gfx.cs), [`Lang.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Lang.cs): procedural sprites (rounded panels, arrow, pin, SDF icons) and the hint in 16 languages.
- [`Marks.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Marks.cs): the game's GPS marks (caves, vehicles, companions, places) as icons with stable keys.
- [`Ui.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Ui.cs): a tiny pointer and gamepad layer for the pause map: hit tests, a focus frame moved by direction, tooltips, shaded text.
- [`Legend.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Legend.cs), [`Places.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Places.cs), [`Editor.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Editor.cs): the list on the full map, team markers (host-kept, saved, synced) and the marker card with typed names.

## Rendering

| Technique | Where | How it works |
|---|---|---|
| **Rendering** · A 3D view without a camera | [`Render.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Render.cs) `Render.Draw` | A `CommandBuffer` sets the render target, clears it, calls `SetViewProjectionMatrices(view, proj)` and `DrawMesh` for each piece, and runs with `Graphics.ExecuteCommandBuffer` only when the view moved or something changed, at most 30 times a second. No camera, no HDRP volume, no cost when hidden. |
| **Rendering** · Meshes coloured per vertex | [`Chunks.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Chunks.cs) `Chunks.BuildGround`, `Chunks.BuildTrees`, [`World.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/World.cs) `World.Lit` | Flat-shaded triangles with the colour baked in (light from a fixed sun direction, slope, rock and sand by height and steepness). Fog of war repaints only the colour array of a mesh, never its shape. |

## World

| Technique | Where | How it works |
|---|---|---|
| **World** · Trees from the locator data | [`Trees.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Trees.cs) `Trees.Build`, `Trees.Fill`, `Trees.Changed` | All ~167,000 trees read once at load a few thousand per frame into arrays by 128 m chunk, with their kind (conifer or broadleaf, size). Postfixes on `WorldObjectLocatorManager.RecordStateInternal` and `ApplyState` mark the chunk of a felled or regrown tree dirty. |
| **World** · Structures as they change | [`Builds.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Builds.cs) `Builds.Init`, `Registered`, `Unregistered` | A scan at load, then `RuntimeStructureDatabase.RegisterStructureCreatedAction` and postfixes on `ScrewStructureManager.Register` / `Unregister`; at most two changed structures are rebuilt per frame. |

## Fog

| Technique | Where | How it works |
|---|---|---|
| **Fog** · Bits, blocks, OR merge | [`Fog.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Fog.cs) `Fog.Stamp`, `Fog.Merge`, `Fog.Save` | 16 m cells, 1 bit each, in 128-byte blocks. Saved deflated and base64 in the world save. Merging is a bitwise OR, so order and repeats don't matter in multiplayer. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI** · Inside the pause menu | [`FullMap.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/FullMap.cs) `FullMap.Open`, `FullMap.Input` | `SdkEvents.OnPauseMenuOpened` / `Closed` show a canvas panel beside the menu buttons; the Input System mouse gives click, right click, drag and wheel, and the ground under the cursor comes from a ray marched over the terrain. |
| **UI** · When to show | [`Hud.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Hud.cs) `Hud.State` | Five times a second: hidden in the inventory, caves, when the HUD is off; up while fast, gliding or driving, with a waypoint, after finding new ground, or for a few seconds after a key tap (double tap pins it). Fades in and out. |
| **UI** · Gamepad on a custom panel | [`FullMap.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/FullMap.cs) `FullMap.PauseButton`, `FullMap.Pad`; [`Ui.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Ui.cs) `Ui.Step`, `Ui.NavStep` | A MAP button cloned from the pause menu's own (localisation components destroyed, new `onClick`) hands the pad to the map: `EventSystem.sendNavigationEvents = false` while it has it, and a Harmony prefix on `PauseMenu.OnBack` swallows B so it steps back inside the map instead of closing the menu. Focus moves to the nearest target in the pushed direction (distance along plus 2.5 × sideways), with key-repeat timing. |
| **UI** · Typing into your own field | [`Editor.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Editor.cs) `Editor.Hook`, `Editor.Tick` | `Keyboard.current.add_onTextInput((Il2CppSystem.Action<char>)…)` queues characters while the field is active; the map's own keys are skipped meanwhile. |

## Network

| Technique | Where | How it works |
|---|---|---|
| **Network** · Blocks until acknowledged | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-minimap/blob/master/Net.cs) `Net.Tick`, `Net.Handle`, `Net.Hello` | A client resends the fog blocks it changed until the host's copy covers them; the host merges and passes them on. On join the host sends every non-empty block and every waypoint. |

## Reusable lessons

- **Give `CommandBuffer.SetViewProjectionMatrices` the raw projection.** It converts to the GPU matrix itself; passing `GL.GetGPUProjectionMatrix` flipped the image and reversed the depth test.
- **Measure colours on screen.** The `ClearRenderTarget` colour had to be the same linear value as the vertex colours, not `.gamma`; a pixel sample of a screenshot settled it.
- **Each Unity struct method is a native call under Il2CppInterop.** `Vector3.Cross`, `normalized`, `Color.linear`, even `Mathf.Clamp01` cost 0.1–0.6 µs each. Plain float maths cut a chunk build from about 3 ms to 0.3 ms ([08](../08-performance.md)).
- **Wait for the game to tell you.** Trees and buildings are read once; after that only the game's own events change the map, so there is no polling.
- **UI colours blend in linear space.** Low-alpha white on a dark panel looks far brighter than its number; hover and field fills ended up at alpha 0.02–0.07. A TMP material with `UNDERLAY_ON` makes text readable over any ground without plates.
- **Load and draw in pieces.** Ground chunks are built nearest first, within 2 ms a frame, and freed far away; the map repaints only when the view moved or something changed.
