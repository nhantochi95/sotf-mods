# Example mods: a technique dictionary

Thirteen complete, published mods with open source (MIT), written with the rules in this skill. Find the technique below, open the mod's page in `examples/`, read the named class or method in its repo, and adapt it. Each page lists the files, the techniques by category (what, where, how) and the lessons worth reusing.

- Built for RedLoader 0.8.6 and the current game. The versions named are the ones described; `main` may have moved on, so methods are named rather than line numbers.
- Read the code before copying it. Ids, timings and offsets are tuned for that mod, and anything you reuse still follows the golden rules: verify the API, test in the real game, keep it multiplayer-safe ([SKILL.md](../SKILL.md)).
- The general recipes are in the [cookbook](04-game-api-cookbook.md), [multiplayer](07-multiplayer.md) and [performance](08-performance.md) references; these pages show them inside a whole mod.
- The SDK author's own mods are a second source of techniques: [Learning from Toni Macaroni's mods](#learning-from-toni-macaronis-mods).

## Mods

| Mod | What it is | Main techniques |
|---|---|---|
| [Garden Beds](examples/garden-beds.md) | Hoes that till garden beds, watering, compost bins and a compost-throwing cooking pot | cloned items, sunken vanilla planters, custom blueprints, patches, host-authoritative NetEvent, seed-replayed cosmetics |
| [Gone Fishing](examples/gone-fishing.md) | A craftable fishing rod: cast, tease, strike and fight fish, rare catches and a trophy mount | cloned items and held models, Harmony, water detection, fishing line, cosmetic networking, per-player save |
| [Captives](examples/captives.md) | Bind cannibals, lead them on a leash, break them into thralls that follow, guard, fight and gather | Vail NPC control, give-items tray, Tactipad menu, rope, NPC gear, snapshot networking, saving |
| [Bring the Printer](examples/bring-the-printer.md) | Rebuild a working bunker 3D printer at your base, wired to a solar panel | custom blueprints and items, Bolt entities, electricity, reused game device, book page generator |
| [Quick Inventory](examples/quick-inventory.md) | A fast 2D inventory with icons, filters, search and a crafting cloth on the game's recipes | 2D UI (canvas, TextMeshPro, scroll, pooling, drag and drop), input lock, recipe database, client-only |
| [Cryptids of the Forest](examples/cryptids.md) | Two cryptid minibosses (Slender Man, Bigfoot) on the game's own AI bodies, ragdolls and trees | borrowed Vail actors, custom skinned meshes, DamageNode hits, ragdolls, trees, generated sounds |
| [Joyride](examples/joyride.md) | Drive the island's excavators and boats, fuelled with vodka, with passengers | adopted scene props, articulated models, seats and hand IK, Crest boats, procedural meshes, LCD panels |
| [Drones](examples/drones.md) | A craftable FPV drone with flight modes and real explosives to drop | second camera FPV, island tree map, damage, game particles and explosives, owner-sent poses |
| [Dynamic Hotbar](examples/dynamic-hotbar.md) | Mouse-wheel switching between number-key items with a fading bar | hotkey slots, wheel input, faster equip animations, HUD bar |
| [Water Wells](examples/water-wells.md) | Dig a well, upgrade it (stone wall, windlass) and drink or fill containers from it | blueprint with no book page, per-blueprint hooks, InteractableWaterNode, digging, water material |
| [Wingsuit](examples/wingsuit.md) | A craftable wingsuit that flies like an elytra | owning player movement, body poses and cloth wings, speed feedback, mod-to-mod API |
| [Minimap](examples/minimap.md) | Modern Minimap: a low-poly 3D minimap and a full-screen pause-menu map | CommandBuffer rendering, tree and structure tracking, fog of war bitmask, pause-menu UI |
| [Optifine](examples/optifine.md) | Shorter loading screens by zeroing fixed waits, plus load and frame benchmarks | zeroing a private wait field, load timeline CSV, frame-time benchmark |

## Find a technique

| You need | Look at |
|---|---|
| Clone a vanilla item (tool, food, material) with held, pickup, inventory-mat and crafting-preview models | [Garden Beds](examples/garden-beds.md#items) (hoes), [Gone Fishing](examples/gone-fishing.md#items) (rod, rare fish), [Drones](examples/drones.md#items) (controller from the binoculars) |
| Create an item from scratch with embedded icons (`ItemTools.CreateAndRegisterItem`) | [Bring the Printer](examples/bring-the-printer.md#custom-items), [Cryptids of the Forest](examples/cryptids.md#items), [Drones](examples/drones.md#items) |
| Build a held model from other items' meshes, bend or pose it every frame | [Garden Beds](examples/garden-beds.md#items), [Gone Fishing](examples/gone-fishing.md#items) |
| Crafting recipes, making a vanilla item an ingredient | [Gone Fishing](examples/gone-fishing.md#items), [Garden Beds](examples/garden-beds.md#items) |
| Craft from code with the game's recipe database | [Quick Inventory](examples/quick-inventory.md#crafting) |
| Custom blueprint structure, ghost fix-up, book page, SDK GC pin | [Bring the Printer](examples/bring-the-printer.md#custom-blueprint-structures), [Garden Beds](examples/garden-beds.md#structures) (compost bins), [Water Wells](examples/water-wells.md#structures) (a blueprint with no book page, placed by the mod) |
| Place or reshape a vanilla structure from code | [Garden Beds](examples/garden-beds.md#structures) (sunken planters) |
| Electricity: wiring, power state, a device that runs on solar | [Bring the Printer](examples/bring-the-printer.md#powerelectricity) |
| Reuse a real game device (bunker printer) on your own structure | [Bring the Printer](examples/bring-the-printer.md#3d-printer-station) |
| Take over a vanilla held item (cooking pot) or tool action (melee ground swing, shovel) | [Garden Beds](examples/garden-beds.md#patches) |
| Block a cloned weapon's swing, add a trophy mount slot | [Gone Fishing](examples/gone-fishing.md#harmony) |
| Take control of a Vail NPC (AI off, root-motion walking, poses, scripted melee) | [Captives](examples/captives.md#npc-control), [Joyride](examples/joyride.md) |
| Make Kelvin and Virginia ignore something, intercept NPC item gives | [Captives](examples/captives.md#companions), [Joyride](examples/joyride.md) |
| Reuse the give-items tray as a container | [Garden Beds](examples/garden-beds.md#patches), [Captives](examples/captives.md#interaction) |
| Tactipad order menu, GPS markers on NPCs | [Captives](examples/captives.md) |
| A full 2D UI: canvas, TextMeshPro, scroll views, pooling, drag and drop, input lock through SUI | [Quick Inventory](examples/quick-inventory.md#ui) |
| Take over a vanilla UI key | [Quick Inventory](examples/quick-inventory.md#harmony) |
| World-space prompts (`LinkUi`) with custom icons | [Garden Beds](examples/garden-beds.md#input--ui), [Gone Fishing](examples/gone-fishing.md#ui), [Captives](examples/captives.md#interaction), [Joyride](examples/joyride.md), [Drones](examples/drones.md#input--ui) |
| Water: detection, Crest wave height, water particles | [Gone Fishing](examples/gone-fishing.md#water), [Garden Beds](examples/garden-beds.md), [Joyride](examples/joyride.md#water), [Drones](examples/drones.md) (drowning) |
| Ballistic throws without rigidbodies, a particle system built in code | [Garden Beds](examples/garden-beds.md#physics--throws) |
| A rope or line that renders in HDRP (`LineRenderer` from a game prefab) | [Gone Fishing](examples/gone-fishing.md#casting--line), [Captives](examples/captives.md#rope-and-leash), [Cryptids of the Forest](examples/cryptids.md) |
| FMOD: one-shots, a looping 3D sound with pitch, muting a vanilla event | [Gone Fishing](examples/gone-fishing.md#sound), [Garden Beds](examples/garden-beds.md#sound-fmod), [Captives](examples/captives.md#sound-fmod), [Cryptids of the Forest](examples/cryptids.md#sound), [Joyride](examples/joyride.md#sound-fmod), [Drones](examples/drones.md#sound-fmod) |
| Tint textures and show state with materials | [Gone Fishing](examples/gone-fishing.md#vfx), [Garden Beds](examples/garden-beds.md#vfx), [Joyride](examples/joyride.md) |
| Growth, weather, seasons and rain catchers | [Garden Beds](examples/garden-beds.md#game-systems) |
| Host-authoritative `NetEvent` with a kind byte, client requests, host refunds | [Garden Beds](examples/garden-beds.md#networking), [Captives](examples/captives.md#networking), [Bring the Printer](examples/bring-the-printer.md#networking), [Cryptids of the Forest](examples/cryptids.md#networking), [Joyride](examples/joyride.md#networking), [Drones](examples/drones.md#networking) |
| Periodic snapshots, chunked deltas, sync on join | [Captives](examples/captives.md#networking), [Garden Beds](examples/garden-beds.md#networking), [Cryptids of the Forest](examples/cryptids.md#networking), [Joyride](examples/joyride.md#networking), [Drones](examples/drones.md#networking) |
| Cosmetic-only sync, visuals replayed from a seed | [Gone Fishing](examples/gone-fishing.md#networking), [Garden Beds](examples/garden-beds.md#networking) |
| Bolt prefabs from game prefabs, registration before a client asks | [Bring the Printer](examples/bring-the-printer.md#bolt-networked-entities), [Gone Fishing](examples/gone-fishing.md#items) |
| Dedicated server support | [Gone Fishing](examples/gone-fishing.md#networking), [Bring the Printer](examples/bring-the-printer.md#multiplayer-edge-cases) |
| World save and per-player save (`ICustomSaveable`), restoring lost structures | [Garden Beds](examples/garden-beds.md#saving), [Bring the Printer](examples/bring-the-printer.md#saving), [Captives](examples/captives.md#saving), [Gone Fishing](examples/gone-fishing.md#saving), [Cryptids of the Forest](examples/cryptids.md#saving), [Joyride](examples/joyride.md#saving), [Drones](examples/drones.md#saving) (a mod item kept in the hands across a save) |
| Localization in up to 16 languages | [Garden Beds](examples/garden-beds.md#localization), [Quick Inventory](examples/quick-inventory.md#localization), [Joyride](examples/joyride.md), [Drones](examples/drones.md), [Wingsuit](examples/wingsuit.md) |
| Hooks and caches instead of scans, throttled ticks, error dedupe | all thirteen |
| Tick at render start so visuals follow the hand | [Gone Fishing](examples/gone-fishing.md#performance) |
| Debug commands and test hooks | [Gone Fishing](examples/gone-fishing.md#debug), [Bring the Printer](examples/bring-the-printer.md#debug-commands), [Captives](examples/captives.md#performance-and-debug), [Cryptids of the Forest](examples/cryptids.md), [Joyride](examples/joyride.md#debug--lifecycle), [Drones](examples/drones.md#debug--lifecycle) (`drones_tune` for public statics) |
| Generate a book page image with Pillow | [Bring the Printer](examples/bring-the-printer.md#book-page-image-generator) |
| A boss or custom creature on a borrowed, hidden Vail actor (AI off, the game's health, hit boxes and network entity kept) | [Cryptids of the Forest](examples/cryptids.md#npc) |
| Load your own skinned mesh, skeleton and animation clips from an embedded binary and play them without an Animator | [Cryptids of the Forest](examples/cryptids.md#npc) |
| Make bullets and melee hit a custom model by moving the actor's own `DamageNode`s onto its bones | [Cryptids of the Forest](examples/cryptids.md#combat) |
| Hide a pooled actor body safely (`forceRenderingOff`) and give it back only once the game takes it | [Cryptids of the Forest](examples/cryptids.md#npc) |
| Throw real ragdolls (corpses, deer), hang bodies from a hand or a branch with a joint, keep bosses from ragdolling | [Cryptids of the Forest](examples/cryptids.md#physics--ragdolls) |
| Fell, smash, copy or raise forest trees from code, on a budget | [Cryptids of the Forest](examples/cryptids.md#world) |
| Spawn a Vail actor and get the instance back, remove a leftover one after a load | [Cryptids of the Forest](examples/cryptids.md) |
| Generate sounds in code (FMOD Core `createSound` from a WAV buffer), silence the forest ambience with an FMOD snapshot | [Cryptids of the Forest](examples/cryptids.md#sound) |
| Drive the game's own scene props: find them in a scene, adopt them under your own kinematic rig, keep streamed ones alive | [Joyride](examples/joyride.md#vehicles) |
| Articulate an existing model's hierarchy (swing, boom, arm, hydraulic rams) and stop it at the ground and solid things | [Joyride](examples/joyride.md#excavator) |
| Seat the player: golf-cart sitting poses, a frozen body, hand IK on levers or a tiller, other players and NPCs in seats | [Joyride](examples/joyride.md#seats) |
| A hull that rides the Crest swell (wave height and slope, bow wave, planing) | [Joyride](examples/joyride.md#water) |
| Carry a world object in both hands (not an inventory item), put it down or fit it, with the host deciding | [Joyride](examples/joyride.md#water) |
| A controls legend that shows the player's own key bindings | [Joyride](examples/joyride.md#ui), [Drones](examples/drones.md#ui), [Wingsuit](examples/wingsuit.md#ui) (shown before the action, while falling) |
| A self-lit in-world screen drawn into a `Texture2D` (HDRP/Unlit, emissive) | [Joyride](examples/joyride.md#ui), [Drones](examples/drones.md#ui) (on a held item) |
| Procedural meshes in code (track belts, wheels, a ship's wheel) | [Joyride](examples/joyride.md#visuals) |
| A first-person view from another object: a second HDRP camera, the main camera's `cullingMask` set to 0, the HUD hidden, the body held | [Drones](examples/drones.md#fpv) |
| Collide with every tree on the island at any height (a tree map built from `WorldObjectLocator` data) | [Drones](examples/drones.md#trees) |
| Switch held items from code through the number-key path, read the hotkey slots | [Dynamic Hotbar](examples/dynamic-hotbar.md#items) |
| Read the mouse wheel, and leave it to items and mods that use it | [Dynamic Hotbar](examples/dynamic-hotbar.md#input) |
| Faster equip animations (animator speed, restored safely) | [Dynamic Hotbar](examples/dynamic-hotbar.md#items) |
| A fading HUD bar with procedural rounded sprites and vanilla item icons | [Dynamic Hotbar](examples/dynamic-hotbar.md#ui) |
| Hook every placed blueprint (not only the prefab) and match it to your own data | [Water Wells](examples/water-wells.md#structures) |
| Drink and fill containers at your own structure (`InteractableWaterNode` events wired by hand), a water level that goes down and refills | [Water Wells](examples/water-wells.md#water) |
| Count shovel digs in one spot and grow a dirt heap | [Water Wells](examples/water-wells.md#terrain) |
| Retune a game water material (the `Streams` shader) | [Water Wells](examples/water-wells.md#water) |
| Make cannibals curious with a noise (the game's own `EventStimuli`) | [Drones](examples/drones.md#game-systems) |
| Reuse the game's particle effects (campfire smoke, electrical sparks, the grenade blast), scaled and retuned | [Drones](examples/drones.md#particles--vfx) |
| Take damage from bullets, arrows, blades and blasts (a `DamageNode` on your own object), hurt creatures you fly into | [Drones](examples/drones.md#damage) |
| A held two-handed mod item on a vanilla pose (the binoculars), and the animator item id reset when it is put away | [Drones](examples/drones.md#items) |
| Drop the game's real grenades, molotovs and time bombs from code (`impactObject` primed where it lands) | [Drones](examples/drones.md#payloads) |
| A screen-space flight display: static on cuts, a predicted drop marker | [Drones](examples/drones.md#ui) |
| Take over the player's movement (own the rigidbody velocity, gravity and fall damage off, your own landing judged) | [Wingsuit](examples/wingsuit.md#player) |
| Pose other players' bodies (hand IK on your own grips, the hips leaned after IK) and build cloth wings between the bones each frame | [Wingsuit](examples/wingsuit.md#bodies) |
| Show another item's model as yours on the backpack and crafting mats, recolour it on the sheen shader | [Wingsuit](examples/wingsuit.md#items) |
| Speed feedback: wind layers, field of view, camera shake, air streaks, near-miss whooshes | [Wingsuit](examples/wingsuit.md#feedback) |
| Let other mods call yours without a reference (`AppDomain.SetData` with delegates) | [Wingsuit](examples/wingsuit.md#interop) |
| Time a load from the click to the player in the world, phase by phase, and log it to a CSV | [Optifine](examples/optifine.md#measuring) |
| Benchmark frame times uncapped (1% and 0.1% lows, worst frame) and catch each hitch with the GC delta that caused it | [Optifine](examples/optifine.md#measuring) |
| Remove a fixed wait from a vanilla component by zeroing its private field in a postfix | [Optifine](examples/optifine.md#loading) |
| Draw your own 3D view into a texture with a `CommandBuffer` (no second camera), per-vertex-coloured meshes on a simple unlit shader | [Minimap](examples/minimap.md#rendering) |
| Read every tree on the island once and keep it current from the game's own felled / regrown events | [Minimap](examples/minimap.md#world) |
| Follow structures as they are built and torn down (`RegisterStructureCreatedAction`, `ScrewStructureManager.Register`) | [Minimap](examples/minimap.md#world) |
| A panel inside the pause menu, with mouse input (click, drag, wheel) | [Minimap](examples/minimap.md#ui) |
| A bitmask of explored cells saved with the world and merged between players | [Minimap](examples/minimap.md#fog) |
| Move a vanilla HUD element out of the way and put it back exactly | [Minimap](examples/minimap.md) |
| Cheap per-vertex maths: plain floats instead of `Vector3`/`Color` methods (each one is a native call) | [Minimap](examples/minimap.md#rendering) |
| Follow the game's snow and winter (`SnowHeightManager.GetSnowDepthAtHeight`, `SeasonsManager.ActiveSeason`) and repaint when they change | [Minimap](examples/minimap.md) |
| Change a prefab once so every instance carries your component or material | [08#pattern-change-the-prefab-not-every-instance](08-performance.md#pattern-change-the-prefab-not-every-instance) (Toni Macaroni: Illuminate, BowTrajectory, EnemyTracker, StrippedWood) |
| Settings page details: 0..10 slider default, dropdowns, `OnSettingsUiClosed`, live apply with multipliers | [03#config-and-settings-ui](03-sdk-api.md#config-and-settings-ui) (Toni Macaroni: VirginiaCombat, Illuminate, Tattoo, Sorter) |
| Harmony patches turned on and off by a setting (`ConfiguredPatcher`) | [05#patches-toggled-from-settings-configuredpatcher](05-il2cpp-gotchas.md#patches-toggled-from-settings-configuredpatcher) (Toni Macaroni: AnimAndCutsceneControl, RedCensor) |
| A prompt with text and any key glyph (world-space LinkUi or HUD) | [ui-localization#custom-prompts-with-text](cookbook/ui-localization.md#custom-prompts-with-text) (Toni Macaroni: Illuminate, Sorter, BuildShare) |
| SUI observables, bindings, pooled list cells, sliding panels | [ui-localization#sui-idioms](cookbook/ui-localization.md#sui-idioms) (Toni Macaroni: ItemSpawner, BuildShare, RedEffect) |
| A modal tool mode that blocks game inputs (`CustomState`) | [world-input#modal-tool-modes-customstate](cookbook/world-input.md#modal-tool-modes-customstate) (Toni Macaroni: QuickBuilds, BuildShare) |
| HDRP post-processing, sun, ocean fog, grass distance, tree billboards | [sound-vfx#post-processing-and-atmosphere](cookbook/sound-vfx.md#post-processing-and-atmosphere) (Toni Macaroni: RedEffect) |
| HDRP light range, intensity, flicker and emissive colour on vanilla lights | [sound-vfx#lights-hdrp](cookbook/sound-vfx.md#lights-hdrp) (Toni Macaroni: Illuminate) |
| Outline highlight, Shapes markers, Bezier paths, debug boxes | [sound-vfx#debug-and-highlight-visuals](cookbook/sound-vfx.md#debug-and-highlight-visuals) (Toni Macaroni: BuildShare, QuickBuilds) |
| Build vanilla walls and beams from code, copy and export a player build, relocate any structure | [crafting-structures#building-copying-and-relocating-from-code](cookbook/crafting-structures.md#building-copying-and-relocating-from-code) (Toni Macaroni: QuickBuilds, BuildShare, Relocator) |
| Blueprints and book pages without `CustomBlueprintManager`, a book page that starts a tool | [crafting-structures#custom-blueprint-structures](cookbook/crafting-structures.md#custom-blueprint-structures) (Toni Macaroni: Fancy, QuickBuilds) |
| Asset bundles that carry the game's own components (recipes, Bolt entities, storage) | [02#asset-bundles-with-game-components](02-project-setup.md#asset-bundles-with-game-components) (Toni Macaroni: Fancy, CargoGolfCart, Zippy) |
| Rewrite an NPC's AI through its state sets, block an actor type, GPS icons on enemies | [npcs#ai-vail](cookbook/npcs.md#ai-vail) (Toni Macaroni: VirginiaCombat, RedCensor, EnemyTracker) |
| Re-skin or retexture characters (`SkinnedMeshBoneRemapCache`, blood repointing, outfit paths) | [npcs#actors-hiding-bodies-hitboxes-and-ragdolls](cookbook/npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls) (Toni Macaroni: AltV, Tattoo) |
| Wait for a held item's model to load without polling (`OnRenderableLoaded`) | [player-inventory-items#inventory-model-the-3d-mat](cookbook/player-inventory-items.md#inventory-model-the-3d-mat) (Toni Macaroni: Zippy, Illuminate) |
| Injected components with `Il2CppValueField` / `Il2CppReferenceField` that survive `Instantiate` | [05#injected-classes-classinjector](05-il2cpp-gotchas.md#injected-classes-classinjector) (Toni Macaroni: Illuminate) |
| Save Unity structs (`Vector3`, `Quaternion`, `Color`), store in `Load` and apply later | [03#saving-mod-data-icustomsaveable](03-sdk-api.md#saving-mod-data-icustomsaveable) (Toni Macaroni: BuildShare, QuickBuilds, Illuminate) |

## Learning from Toni Macaroni's mods

Toni Macaroni wrote RedLoader and SonsSdk. His released mods ([profile on sotf-mods.com](https://sotf-mods.com/profile/tonimacaroni)) show how the SDK is meant to be used, and several techniques from them are now in this skill, each marked *(from Toni Macaroni's mods, not tested in game)*. Credit for those techniques is his; the skill describes them in its own words and copies no code.

Read them with care:

- They target older loaders (0.6.x) and game 1.0.0. Nothing from them was tested by us in game unless the skill says so.
- **None of them handles multiplayer** (no packets, Bolt events or client registration). Several register prefabs only in `OnGameActivated`, which gets clients kicked ([07](07-multiplayer.md#clients-receive-entities-while-loading)). Keep our multiplayer rules ([07](07-multiplayer.md)).
- Some add components with `AddComponent` on every world load or re-add book pages every load: use `AddOrGet` and idempotent setup ([08](08-performance.md#pattern-change-the-prefab-not-every-instance)). One runs a per-frame `Update` on every shelf prompt ([08](08-performance.md#performance-rules)).
- A few use HUD toasts or legacy `UnityEngine.Input` polling; this skill does not recommend either ([10](10-quality-and-design.md#show-dont-tell), [world-input](cookbook/world-input.md#input)).

No public source repositories for these mods were found; the descriptions come from the released dlls. All are on the [profile page](https://sotf-mods.com/profile/tonimacaroni).

| Mod | What it shows |
|---|---|
| AltV | Re-skinning Virginia with a bundle mesh re-bound by bone path, and repointing her blood renderers ([npcs](cookbook/npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls)) |
| AnimAndCutsceneControl | Skipping vanilla animations by editing data, and settings-driven patches with `ConfiguredPatcher` ([player](cookbook/player-inventory-items.md#player), [05](05-il2cpp-gotchas.md#patches-toggled-from-settings-configuredpatcher)) |
| BowTrajectory | A component on a held prefab, and borrowing item 474's aim preview for bows ([player-inventory-items](cookbook/player-inventory-items.md#held-item)) |
| BuildShare (alpha) | Copying and exporting player builds with the game's serializer, `CustomState` placement, prompts with text, SUI forms ([crafting-structures](cookbook/crafting-structures.md#building-copying-and-relocating-from-code)) |
| CargoGolfCart | Game storage prefabs from a bundle parented on the golf cart, cart tuning ([vehicles-movement](cookbook/vehicles-movement.md#vehicles-and-world-props)) |
| Cattofact | Settings dropdown filled from PNG files in the mod folder, re-texturing a cutscene and an item ([03](03-sdk-api.md#paths-loaderenvironment-and-datapath)) |
| EnemyTracker | `GPSLocator` components with a custom icon set on actor pool prefabs ([npcs](cookbook/npcs.md#ai-vail)) |
| Fancy | Blueprints authored in a Unity project with the game's components, book pages without the SDK helper ([02](02-project-setup.md#asset-bundles-with-game-components)) |
| Illuminate | Components on light prefabs with `Il2CppReferenceField`, HDRP light knobs, a custom LinkUi with text, live settings ([sound-vfx](cookbook/sound-vfx.md#lights-hdrp)) |
| ItemSpawner | A searchable item grid with pooled cells and observables; spawning non-spawnable items ([ui-localization](cookbook/ui-localization.md#sui-idioms)) |
| QuickBuilds | Building walls and beams from code, a `CustomState` tool started from a book page, Shapes and PathCreator markers ([crafting-structures](cookbook/crafting-structures.md#building-copying-and-relocating-from-code)) |
| RedCensor | Blocking actor spawns and gore by patches, screen-space markers on bones, user-replaceable image ([npcs](cookbook/npcs.md#ai-vail), [ui-localization](cookbook/ui-localization.md#screen-space-markers-that-follow-bones)) |
| RedEffect | HDRP volume overrides, sun, ocean fog, grass and tree billboards, a settings panel with sliding animation ([sound-vfx](cookbook/sound-vfx.md#post-processing-and-atmosphere)) |
| Relocator | Making any structure category relocatable, backing up vanilla values before changing them ([crafting-structures](cookbook/crafting-structures.md#building-copying-and-relocating-from-code), [10](10-quality-and-design.md#robustness)) |
| Sorter | Moving inventory items into shelves through storage hook points, custom world prompts with the player's key glyph ([crafting-structures](cookbook/crafting-structures.md#structures-damage-and-power)) |
| StrippedWood | Re-texturing building logs once through their element profile prefabs, linear normal maps ([sound-vfx](cookbook/sound-vfx.md#rendering-and-materials)) |
| Tattoo | Retexturing NPCs and clothes from user PNGs, runtime dropdown refresh, `[ModPanelAction]` ([npcs](cookbook/npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls)) |
| VirginiaCombat | Rewriting Virginia's combat through AI state sets, `OnSettingsUiClosed` ([npcs](cookbook/npcs.md#ai-vail)) |
| WaterfallSoundControl | Changing the volume of FMOD emitters placed in streamed scenes ([sound-vfx](cookbook/sound-vfx.md#sound)) |
| Zippy | An embedded bundle with a lazy accessor class, `OnRenderableLoaded` on the rope gun, modulating a vanilla FMOD loop ([03](03-sdk-api.md#assetloaders)) |
