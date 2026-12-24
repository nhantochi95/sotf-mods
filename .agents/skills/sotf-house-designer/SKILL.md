---
name: sotf-house-designer
description: >-
  Change, test or debug SotfHouseBlueprints: the F11 floor/storey drawing tool, free-form
  log blueprints (recipes 770200-770711), stairs, structure links, stuck or unfinished
  blueprints, and co-op building. Use for reports such as "no storey appears", "red ghost",
  "floor disappeared", "cannot place furniture inside the house", or when adding walls,
  doors or roofs.
---

# SOTF House Designer Playbook

SOTF 53951, RedLoader 0.8.6, `SotfHouseBlueprints` 0.4.1. "Tested" = in the game on a save copy, single player, unless said otherwise.

## 1. Never change
- The recipe id formula in `Part.cs` and the released designs in `Parts.txt.gz`. A save holds only the recipe id and the total count of added pieces, so another piece order corrupts half-built houses.
- New part kinds get new ids: register them in `docs/registry.md` first.

## 2. How it works
| File | Job |
|---|---|
| `Part.cs` | 90 parts (floor, storey, turned storey), registered on every world load before the save is read |
| `Designer.cs` | The tool: two modes, preview, checks, placing |
| `Finisher.cs` | Host only, once a second: links a finished storey to the logs below, places torches, finishes stuck blueprints |
| `House.cs` | Clones the Medium Cabin recipe (id 30) and swaps its ghost |

- Cell 2.26 m, storey 2.7 m. The origin is the middle of the footprint; planks are at `+0.38`.
- An unfinished building is a `StructureCraftingNode` (`StructureCraftingSystem._instance._activeStructureNodes`). A finished one is loose `Structure`s in `RuntimeStructureDatabase._instance._structureLists` (1 ground post, 2 pillar, 3 beam, 4 floor). Planks lying everywhere does not mean finished.
- A storey needs a finished rectangular floor of at least 3x2 cells with free space above it.

## 3. Rules learned from real play (0.4.0 -> 0.4.1)
1. **Explicit modes, no guessing.** The old tool chose floor or storey from what the ray hit and silently fell back to a 1x1 floor. Keep the modes (middle mouse) and show the current one in the prompt.
2. **Find floors by position, not colliders.** Intersect the view with each floor's plane, else take the floor under the player. This works with a weapon in hand and with colliders missing.
3. **Always name the real reason.** `Finisher.Missing(node)` lists the missing material. Never report "blocked by a tree" for an unfinished floor.
4. **A red click does nothing.** It must not remember a corner.
5. **Refit when the tool starts** (`_fitted = null`) and every 0.5 s. A cached result let a storey be placed on top of an unfinished one.
6. **Refresh lists at an interval**, never `FindObjectsOfType` per frame.
7. Compare IL2CPP objects by `GetInstanceID()`, and restore `InputState.StructureCrafting` around `PlaceStructureNode`.

## 4. Reading a player's screenshot
| What is seen | Meaning |
|---|---|
| Trash can + X over the building | Still a blueprint. Holding X cancels it: warn the player |
| "Gather planks 0/44" at the left | Material is missing |
| Trash can but nothing missing | Stuck: the host finishes it after about 3 s from 0.4.1 on |
| Furniture ghost is red inside the house | Most likely the unfinished storey: its box fills the room up to the ceiling. The player confirmed that furniture fits once the blueprint is out of the way |
| F11 is refused | Host lacks the mod or has another version |

Building order to recommend: floor -> all storeys -> walls -> furniture. Host saves afterwards.

## 5. Co-op
- The host owns buildings: finishing, links, torches and saving happen there. Test `BoltNetwork.isClient` before doing world work.
- **Everyone needs the same version**, or `SotfCore` locks the tool for the client. Never install a new build on one PC only: publish, then update both.
- Seen on two PCs (24/12/2026): a floor with all its material stayed a blueprint (cause unknown); after updating both PCs to 0.4.1 a storey could be placed on a floor. Not observed directly: the automatic finishing itself in co-op.
- Open: the client was sent to the menu ("server closed") while using the sled, and a floor was missing after rejoining. The client log shows no mod error, so the **host's** `Player.log` and `Player-prev.log` are needed.

## 6. Testing
Load `sotf-game-test-harness` first. Then:
```powershell
pwsh tools/run-game-test.ps1 -Target house -Mode design -Out <dir>\a -SourceSave <copy 0999000010> -KeepSave
pwsh tools/run-game-test.ps1 -Target house -Mode design2 -Out <dir>\b
```
- `design` (about 2 min): draw a floor, half-built and stuck floor, weapon in hand, standing on the floor, two storeys, half floor before saving. `design2` reloads that save. Both `-Out` folders need the same parent, because `design.pos` is written there.
- Expected result: `Beam=104 FakePilar=30 Floor=56 Pilar=60 Stairs=2`, and "again over an unfinished one" must show a problem.
- A stuck blueprint is simulated with `node.SetAddedIngredients(total, true)`. That only imitates the co-op case.
- The harness calls the tool's methods; real key presses and hand-carried logs are not covered.
