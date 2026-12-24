# 10. Quality, polish and design

Read when: deciding how a feature should look, sound and feel in game (no HUD spam, vanilla assets, names, settings, bosses and companions), making it robust against errors and uninstalls, or writing the README and screenshots.
Sections: [Show, don't tell](#show-dont-tell), [Use the game's own assets](#use-the-games-own-assets), [Names and text](#names-and-text), [Multiplayer parity](#multiplayer-parity), [Settings and controls](#settings-and-controls), [Bosses and companions](#bosses-and-companions), [Robustness](#robustness), [Performance and footprint](#performance-and-footprint), [Player-facing docs](#player-facing-docs), [Code style](#code-style)

Players judge a mod in the first minute: does it feel like part of the game? These rules come from mods that were published, played and fixed.

## Show, don't tell

Sons of the Forest has almost no HUD and no magic. Match that.

- **No HUD message spam.** No "Item placed!", "Not enough resin", "Mod loaded" text popping up. `HudGui.DisplayGeneralMessage` and `SonsTools.ShowMessage` are for rare, important cases (or debugging). A message every time the player does something is a bug.
- **Show state in the world**: a prop that fills up, a model that changes, a light that turns on, particles, a sound. A compost bin shows its content level; a working machine hums; a full container looks full.
- **No magic mechanics.** Things happen because of a physical cause the player can see (an item in a slot, a wire, water, time passing), not because a menu says so. Prefer "build it and use it" over "press K to get items".
- Use the game's own **interaction icons** (LinkUi: take, use, open, swap) instead of custom text prompts ([04](cookbook/ui-localization.md#native-interaction-icons-linkui)).
- Feedback that something can't happen: a vanilla "fail" sound or simply nothing, not a paragraph.

- **Scenery stays scenery.** A wreck (a burnt golf cart, a broken kayak) that suddenly drives breaks the world. Make functional only the props that look like they could work.
- **Retire what is not up to the rest.** If one part of a mod (a vehicle, a mode) can't be made as good as the others, switch it off and leave it out of the listing rather than ship it half done. Keep the code behind a flag so it can come back.
- Controls a player needs while doing something (driving, working a machine) can be shown, briefly and in the game's style: a small box listing only the keys that apply now, with the player's own bindings and in their language, gone the moment they stop. A gauge on the machine itself (fuel, mode) beats a HUD number.

## Use the game's own assets

- Compose models from vanilla parts (sticks, rope, rocks, bones, structure pieces) and tint with the game's own shader rules ([04](cookbook/sound-vfx.md#rendering-and-materials)). They match the art style and lighting for free.
- Sounds: pick FMOD events the game already has (~5700 of them, [04](cookbook/sound-vfx.md#sound)) before shipping audio files.
- Particles: vanilla impact effects and materials (`SpawnSurfaceImpactObject`, a game water material for pours).
- Animations: reuse vanilla player animations (and silence their vanilla sounds if the meaning differs).
- Crafting and building through the game's systems: recipes on the crafting mat, structures as blueprints in the book with a page, ingredients added one by one like vanilla.

## Names and text

- Every visible string is localized: items through `LocalizationTools.ItemsTable.AddEntry`, **blueprint book page titles and blueprint names too** (they resolve in the Items table; add the names to the BlueprintBook table as well, [crafting-structures](cookbook/crafting-structures.md#custom-blueprint-structures)), plurals with `I_<id>_PLURAL` ([04](cookbook/ui-localization.md#localization)).
- The game has 16 languages. Ship at least English and fall back to it. Re-apply titles when the language changes.
- Use the game's tone: short, concrete names ("Compost Bin", not "Advanced Organic Recycler 3000").
- Internal `_name` and ids stay in English and never change after release ([12](12-maintenance.md#versioning)).

## Multiplayer parity

Clients get the full feature, every player sees the same thing, and the mod never kicks anyone: the rules and how to build it are in [07](07-multiplayer.md#design-host-authoritative).

## Settings and controls

- Good defaults; few options. Expose only what players actually want to tune.
- Use the SDK's settings UI (`SettingsRegistry.CreateSettings`) and config files, not custom menus.
- Prefer the game's own input actions (respects rebinding) over new hotkeys. If you add a key, make it a `KeybindConfigEntry`.
- Changing a setting at runtime should apply without a restart when possible.

## Bosses and companions

- Bosses never ragdoll: a ragdolled boss looks like a bug and can be pushed around. Give them a death of their own (crumble, burn, fall) and remove the body.
- Never make a living Kelvin or Virginia ragdoll ([04](cookbook/npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls)). Carry or fling them whole.

## Robustness

- Never throw from a hook or a per-frame callback: wrap the body in `try/catch`, log the first error with context, keep running.
- Filter Harmony patches by **your** ids/objects early; don't change vanilla behaviour for vanilla items.
- **Back up vanilla data before you change it.** When a setting flips fields on shared game data (recipes, `ItemData`, AI state sets, materials), record each original value once in a dictionary keyed by id or name, and have the "off" path write that value back instead of a guessed default. Toggles then undo cleanly in-session and across save reloads *(from Toni Macaroni's mods, not tested in game)*.
- Other mods add items too: never assume every id in the inventory is vanilla, and pick unique id ranges.
- Removing your mod must not corrupt a save. Keep mod data in your own `ICustomSaveable`, versioned, accepting missing or older data ([03](03-sdk-api.md#saving-mod-data-icustomsaveable)).
- Nothing your mod adds should survive as a broken object after uninstall (vanilla structures with your data attached are fine; unknown prefab ids are not).

## Performance and footprint

- Frame cost and hitches: [08](08-performance.md).
- No dependencies players have to hunt for. Don't require UnityExplorer or dev tools.
- Small zip: [02](02-project-setup.md#release-packaging).

## Player-facing docs

- README: what it does in one sentence, how it works in game (how to craft, where to find it), settings, languages, multiplayer support ("Works in single player and multiplayer. Every player needs the mod."), install, and a short FAQ if needed. Template: [`templates/README.template.md`](../templates/README.template.md).
- Screenshots that show the feature in the game world, in good light, without HUD clutter, and without anyone's Steam name.
- Changelog in player language: what changed for them, not class names ([11](11-publishing.md#changelog)).

## Code style

- Small, focused files; one feature per class. Delete dead code and probes.
- Clear names over comments.
- Keep verified facts about the game in your notes (see [06](06-reverse-engineering.md#5-write-it-down)), not in code comments.
