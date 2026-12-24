# Water Wells

Dig with the shovel in one spot until muddy water seeps in; the blueprint of a well appears over the hole. Three logs finish it. The well gives clean water to drink and to fill a flask, shows its level and refills from the ground (faster in rain). It is then built up in place: a stone wall (10 stones: more water, faster refill, no winter freeze), and a roofed windlass (logs, sticks, rope). At a windlass the crank brings up a bucketful (three draws) and you drink or fill a flask or pot from the bucket until it is empty. A log well freezes in winter.

**Repo** [ChoqueCastroLD/sotf-water-wells](https://github.com/ChoqueCastroLD/sotf-water-wells) · **Version** 2.1.0 · **Multiplayer** every player needs it; the host decides sites, upgrades and water, clients dig, build, crank and drink. Works in single player and on dedicated servers.

## Contents

[Files](#files) · [Structures](#structures) · [Water](#water) · [Terrain](#terrain) · [Network](#network) · [Save](#save) · [Models](#models) · [UI](#ui) · [World](#world) · [Reusable lessons](#reusable-lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Mod.cs): the `SonsMod` entry point and the world save (`ICustomSaveable`: unfinished sites with their logs, wells with their water).
- [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Core.cs): boot, world enter/leave, the throttled tick, error dedupe, ground height, sounds and particles.
- [`Sites.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Sites.cs): holes being dug: the shovel hook, where a well may go, the dirt heap and the seep, linking each placed blueprint to its site.
- [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs): the structure (model, recipe, blueprint, built prefab), dressing a finished well (heap, mud, water, drink node), water level, refill and drinking.
- [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Net.cs): one `NetEvent` with a kind byte: hello, dig, site, water (well and bucket level, crank flag), draw, upgrade, crank.
- [`Upgrades.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Upgrades.cs): the add-on recipes (wall, windlass; the 2.0 trough recipe stays registered so old saves load, and a built trough is taken down), asking for their blueprint while the player holds the right material, cancelling untouched ones, saving started ones.
- [`Bucket.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Bucket.cs): the windlass bucket: the crank prompt (key only), a bucketful from the well, the water level shown inside the bucket.
- [`Anim.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Anim.cs): stones and logs dropping into place, the windlass lowering and raising the bucket.
- [`Models.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Models.cs): loads the embedded `Assets/wells.bin` meshes and gives them the game's own materials by name.
- [`tools/gen.py`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/tools/gen.py): the Blender script that builds every model and writes `wells.bin`.

## Structures

| Technique | Where | How it works |
|---|---|---|
| **Structures** · A blueprint with no book page | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `Wells.Register`, `Wells.Model`, `Wells.PlaceGhost` | The model is three log meshes borrowed from the shelter recipe (47), each a `StructureCraftingNodeIngredient` for item 78 with `_requiresAllPreviousIngredients`. It is registered with `ScrewStructureRegistration` and the GC pin, but no book page: the host places the blueprint itself with `StructureCraftingSystem.PlaceStructureNode` once the hole is deep enough (saving and restoring the input state around it). |
| **Structures** · Each placed blueprint | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `OnPlaced`, [`Sites.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Sites.cs) `Sites.Linked`, `Sites.Link`, `Sites.Attach` | `OnCraftingNodeCreated` only runs on the prefab, so a postfix on `StructureCraftingNode.Start` catches every placed, replicated or reloaded node. It is queued and matched to a site by position a frame later; on the host the logs already added are put back with `TryAddIngredient`. |
| **Structures** · Dressing the finished well | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `OnBuilt`, `Wells.Track`, `Wells.Dress`, `Wells.Part` | A postfix on `ScrewStructureDestruction.Awake` (filtered by name, a frame later, skipping the node and the SDK's DDOL copy) adds the heap, a two-course ring of stones (rock meshes borrowed from recipe 21, the bone trap, on a weathered copy of their material), the water surface low inside it and a copied drink node. Parts are plain `MeshFilter`/`MeshRenderer` objects sized from mesh bounds, so they go away with the structure. |
| **Structures** · Several recipes in one mod: keep ids two apart | [`Upgrades.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Upgrades.cs) `Ids` | The SDK gives a recipe's built structure the Bolt prefab id N and its blueprint N - 1 (`CreateNewRecipe`, `SetupObjectAsCraftingNode`). Ids 7420500 and 7420501 collided: in multiplayer, finishing the well spawned the wall's blueprint instead, while single player looked fine. The add-ons use 7420502/4/6. |
| **Structures** · A blueprint offered by what you hold | `Upgrades.Ask`, `Upgrades.Request`, `Upgrades.Tick` | Once a second the local player's held item (`HeldOnlyItemController.HeldItem.Data._id`; `Controlling(id)` answered true for any id) and nearest well pick the next add-on. The host places its blueprint and keeps it while pings arrive; untouched for 6 s, it is cancelled with `CancelStructure`. Started blueprints go into the mod's save, since the game keeps only finished custom structures. |

## Water

| Technique | Where | How it works |
|---|---|---|
| **Water** · Drinking and filling | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `Wells.Wire`, `Wells.Use`, `Wells.Take` | The rain catcher's `InteractableWaterNode` is copied, but a copy's `OnTakeEvent`/`OnUseEvent` are null. They are set to call `PlayerDrinkPondAction.DrinkFrom(node)` and `PlayerRefillContainerAction.RefillContainer(node, false)`, with a 2.5 s cooldown set before the action runs (pressing E twice fast drank twice otherwise). Every copied node fires for the well you are looking at, so `Use` picks the well nearest the player within 3 m. Each draw lowers the level by one; a client lowers its copy at once and tells the host. |
| **Water** · Level and refill | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `Wells.Show`, `Wells.Tick`, `Wells.Refill` | 8/16/24 draws by tier. The host adds one every 45/25/20 s (twice as fast while `WeatherSystem.Instance.IsRaining`) and sends the level only when a whole draw is gained. The surface eases toward the level; the drink node is hidden below one draw. |
| **Water** · A clear water look | [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `Wells.Deep` | A copy of the rain catcher's `Streams` water material with a dark fog colour and tint, high smoothness and stronger ripples: it reads as deep water reflecting the sky. The seep keeps the original, muddy one. |
| **Water** · Drinking from a moving container | [`Bucket.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Bucket.cs) `Bucket.WaterAt`, `Wells.Show`, `Wells.Sip` | At a windlass well the copied drink node is moved with `InteractableWaterNode.UpdatePosition` to the water inside the hanging bucket and opened only while the bucket holds a draw and the crank is not turning. Each drink or fill takes from the bucket instead of the well. |
| **Water** · Fills that are refused | `Wells.Use` | `PlayerRefillContainerAction.RefillContainer` sets `_refillInProgress` at once when it accepts. It can refuse (Garden Beds blocks it while the pot carries compost), so water is only taken when that flag is set. |

## Terrain

| Technique | Where | How it works |
|---|---|---|
| **Terrain** · Digging a site | [`Sites.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Sites.cs) `OnHole`, `Sites.Allowed`, `Sites.Dig`, `Sites.Grow` | A postfix on `ShovelAnimController.CreateTerrainDigHole` (local player only) sends the position to the host. Digs within 1.1 m join one site (running mean of positions). Not in water (`WaterUtilities.WorldPositionDepthInWater`), not on slopes (terrain normal `y` < 0.86) not within 2.8 m of another well or site, and not on top of anything: an `OverlapSphere` above the spot ignoring triggers, rigidbodies, the terrain collider (by type name) and the player catches stumps and rocks, which sit on the Default layer. The check runs again before the blueprint goes down. The heap grows over a second after each dig. |

## Network

| Technique | Where | How it works |
|---|---|---|
| **Network** · Host decides | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Net.cs) `Net.Handle` | Clients send dig and draw requests; the host sends site state (digs, ghost, gone) and water levels to everyone, and the full state on a client's hello. The blueprint and the built well are Bolt entities the game replicates by itself. |

## Save

| Technique | Where | How it works |
|---|---|---|
| **Save** · Sites and water | [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Mod.cs) `Store`, [`Wells.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Wells.cs) `Wells.MatchSaved`, [`Sites.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Sites.cs) `Sites.Restore` | Built wells come back with the game's own structures; their saved water is matched by position. Unfinished sites come back as ghosts and the host places the blueprint again a few seconds later if the game did not. |

## Models

| Technique | Where | How it works |
|---|---|---|
| **Models** · Hand-made meshes in the game's own textures | [`tools/gen.py`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/tools/gen.py), [`Models.cs`](https://github.com/ChoqueCastroLD/sotf-water-wells/blob/main/Models.cs) | Blender builds every part with UVs inside clean regions of the game atlases (river rock islands, the bark and split face of `LogHalf`, the plank strip of `LogPlankQuarter`, rope). Exported as gzip, Blender to Unity as `(-x, z, -y)` with the winding flipped. Closed parts are turned outward by signed volume, open ones by an `away` direction, because the build ghost outline (`StructuresGhostPass`) vanishes with inverted normals. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI** · A take prompt without the item picture | `Bucket.NoPicture`, `Bucket.Picture` | `SonsUiTools.CreateLinkUi(null, "screen.take", ...)` shows an item picture beside the key, and `SetApplyTexture(false)` does not remove it. The pooled UI (`LinkUiElement.GetUiGameObject()`) is shared by every prompt, so the enabled `RawImage`s under it are turned off only while ours shows, and exactly those are turned back on when it hides. |

## World

| Technique | Where | How it works |
|---|---|---|
| **World** · Winter | `Wells.Freeze` | `SeasonsManager.ActiveSeason == Winter`: a log well shows the rain catcher's frost mesh and closes its drink node. Test with `DebugConsole._season("winter")`. |

## Reusable lessons

- **A copied interactable is only the prompt.** Vanilla water nodes are driven by a player action listening to one shared scene node; copies need their events wired, or E does nothing (and a null event in an input callback can crash).
- **`OnCraftingNodeCreated` is not per blueprint.** Hook `StructureCraftingNode.Start` to see each one.
- **Check vitals with godmode off.** A dev save with godmode on refills hydration and made a broken drink look like it worked.
- **Check what is under a placement.** Dead stumps and boulders are plain colliders on the Default layer, so a layer mask alone misses them; a small overlap test above the spot does not.
- **Make the result look like what it is.** The borrowed water rendered as brown mud from normal play angles; a few material values made it read as water.
- **Test custom structures in multiplayer.** A Bolt prefab id clash only shows when a client or server spawns the structure; single player looked fine.
- **Upgrades should change how you play.** Each step adds capacity, a faster refill, a winter reason, or a new use (animals, gardens), not just looks.
