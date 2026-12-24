# 04. Game API cookbook

Recipes verified in the running game (RedLoader 0.8.6) unless marked otherwise. Field names starting with `_` are private fields of game classes: the interop exposes them as public properties.

The recipes live in topic files under `cookbook/`. Open only the file for your task; each starts with a `Read when:` line and its section list.

| Topic file | What's in it |
|---|---|
| [player-inventory-items.md](cookbook/player-inventory-items.md) | [Player](cookbook/player-inventory-items.md#player) · [Inventory](cookbook/player-inventory-items.md#inventory) · [Items](cookbook/player-inventory-items.md#items) ([Register a new item](cookbook/player-inventory-items.md#register-a-new-item), [Inventory model (the 3D mat)](cookbook/player-inventory-items.md#inventory-model-the-3d-mat), [Held item](cookbook/player-inventory-items.md#held-item), [Pickup](cookbook/player-inventory-items.md#pickup)) |
| [crafting-structures.md](cookbook/crafting-structures.md) | [Crafting](cookbook/crafting-structures.md#crafting) · [Custom blueprint structures](cookbook/crafting-structures.md#custom-blueprint-structures) · [Structures, damage and power](cookbook/crafting-structures.md#structures-damage-and-power) · [Building, copying and relocating from code](cookbook/crafting-structures.md#building-copying-and-relocating-from-code) |
| [sound-vfx.md](cookbook/sound-vfx.md) | [Sound](cookbook/sound-vfx.md#sound) · [Particles and impacts](cookbook/sound-vfx.md#particles-and-impacts) · [Ballistic throws](cookbook/sound-vfx.md#ballistic-throws) · [Rendering and materials](cookbook/sound-vfx.md#rendering-and-materials) · [Post-processing and atmosphere](cookbook/sound-vfx.md#post-processing-and-atmosphere) |
| [world-input.md](cookbook/world-input.md) | [World queries](cookbook/world-input.md#world-queries) · [Input](cookbook/world-input.md#input) |
| [farming-water-cooking.md](cookbook/farming-water-cooking.md) | [Gardening](cookbook/farming-water-cooking.md#gardening) · [Drinkable water on your own structure](cookbook/farming-water-cooking.md#drinkable-water-on-your-own-structure) · [Cooking pot](cookbook/farming-water-cooking.md#cooking-pot) |
| [ui-localization.md](cookbook/ui-localization.md) | [Native interaction icons (LinkUi)](cookbook/ui-localization.md#native-interaction-icons-linkui) · [UI](cookbook/ui-localization.md#ui) · [Localization](cookbook/ui-localization.md#localization) |
| [npcs.md](cookbook/npcs.md) | [AI (Vail)](cookbook/npcs.md#ai-vail) · [NPC armour and held weapons](cookbook/npcs.md#npc-armour-and-held-weapons) · [Kelvin, Virginia, grab bags and the tactipad](cookbook/npcs.md#kelvin-virginia-grab-bags-and-the-tactipad) · [Actors: hiding bodies, hitboxes and ragdolls](cookbook/npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls) |
| [vehicles-movement.md](cookbook/vehicles-movement.md) | [Vehicles and world props](cookbook/vehicles-movement.md#vehicles-and-world-props) · [Flying the player (taking over the body's physics)](cookbook/vehicles-movement.md#flying-the-player-taking-over-the-bodys-physics) · [Seats, poses and hand IK](cookbook/vehicles-movement.md#seats-poses-and-hand-ik) |
| [ids.md](cookbook/ids.md) | [Useful ids](cookbook/ids.md#useful-ids) |

## Old anchor → new place

Links to `04-game-api-cookbook.md#<anchor>` keep the same anchor in the new file:

- `#player`, `#inventory`, `#items`, `#register-a-new-item`, `#inventory-model-the-3d-mat`, `#held-item`, `#pickup` → `cookbook/player-inventory-items.md`
- `#crafting`, `#custom-blueprint-structures`, `#structures-damage-and-power` → `cookbook/crafting-structures.md`
- `#sound`, `#particles-and-impacts`, `#ballistic-throws`, `#rendering-and-materials` → `cookbook/sound-vfx.md`
- `#world-queries`, `#input` → `cookbook/world-input.md`
- `#gardening`, `#drinkable-water-on-your-own-structure`, `#cooking-pot` → `cookbook/farming-water-cooking.md`
- `#native-interaction-icons-linkui`, `#ui`, `#localization` → `cookbook/ui-localization.md`
- `#ai-vail`, `#npc-armour-and-held-weapons`, `#kelvin-virginia-grab-bags-and-the-tactipad`, `#actors-hiding-bodies-hitboxes-and-ragdolls` → `cookbook/npcs.md`
- `#vehicles-and-world-props`, `#flying-the-player-taking-over-the-bodys-physics`, `#seats-poses-and-hand-ik` → `cookbook/vehicles-movement.md`
- `#useful-ids` → `cookbook/ids.md`
