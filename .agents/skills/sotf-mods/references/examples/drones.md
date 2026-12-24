# Drones

Craft an FPV drone and its controller. Fly it through its own camera, send it to hover, follow you, circle a spot, watch from high above or come back, and drop grenades, molotovs and time bombs on whatever is below. It hits trees at any height, breaks in crashes, drowns in water, can be shot down, and the cannibals hear it and come to look.

**Repo** [ChoqueCastroLD/sotf-drones](https://github.com/ChoqueCastroLD/sotf-drones) · **Version** 1.0.4 · **Multiplayer** every player needs it. Host-authoritative `NetEvent`: the host decides who picks up or takes over a drone and runs everything done to creatures; each player flies their own drone and sends its pose, and the host relays it. Also works in single player. Dedicated servers are not covered (unverified).

## Contents

[Files](#files) · [Items](#items) · [Flight](#flight) · [Trees](#trees) · [FPV](#fpv) · [UI](#ui) · [Damage](#damage) · [Wrecks](#wrecks) · [Particles / VFX](#particles--vfx) · [Payloads](#payloads) · [Game systems](#game-systems) · [Sound (FMOD)](#sound-fmod) · [Input / UI](#input--ui) · [Networking](#networking) · [Saving](#saving) · [Debug / lifecycle](#debug--lifecycle) · [Reusable lessons](#reusable-lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Mod.cs): the `SonsMod` entry point (`ICustomSaveable<Data>`, `IOnBeforeLoadSaveReceiver`) and the 15 `[DebugCommand]`s.
- [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Core.cs): boot/stop, the update and late-update ticks, the player list, terrain and water helpers, the `Solid` and `Creatures` layer masks; `Tunables` (`drones_tune`).
- [`Items.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Items.cs): the drone item (from scratch) and the controller (cloned from the binoculars), models copied from the island's own drone and controller props, inventory mat, recipes, the held-pose fix; `Assets` loads the embedded PNGs.
- [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs): one drone: modes, flight, collisions, damage, wreck physics, the hit box, arms and propellers, status lights, rotor sound, network following.
- [`Fleet.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fleet.cs): every drone in the world: launching, the look-at prompt (pick up, attach, battery, repair, salvage), orphaned drones, save data.
- [`Pilot.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Pilot.cs): the local player with the controller: launching, mode changes, and the FPV camera with its input.
- [`Hand.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Hand.cs): the controller's self-lit LCD, drawn pixel by pixel into a `Texture2D`.
- [`Osd.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Osd.cs): the screen-space flight display (frame, mode, battery, signal bars, stats, payload, drop marker, static).
- [`Legend.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Legend.cs): the controls box above the minimap, with the player's bindings and the mode icon.
- [`Payload.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Payload.cs): grenades, molotovs and time bombs: hanging models, falling, priming the real thing, kamikaze.
- [`Trees.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Trees.cs): the island-wide tree map and the sphere-against-tree test.
- [`Ai.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Ai.cs): the noise that makes cannibals notice a flying drone.
- [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fx.cs): the prompt, FMOD loops and one-shots, item models without colliders, the game's smoke, sparks and blast.
- [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Net.cs): the one `NetEvent` with a message byte.
- [`Commands.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Commands.cs): the console commands (give, status, recall, here, mode, land, charge, fix, hurt, arm, pickup, infinite, clear, tune).
- [`Lang.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Lang.cs): 16 string packs chosen by the Unity Localization locale.
- [`Drones.csproj`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drones.csproj): net6 project; references come from `$(GameDir)`, `Assets\*.png` are `EmbeddedResource`s, `SolutionDir` defaults to the project folder for the `Directory.Build.targets` copy/zip targets.
- [`manifest.json`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/manifest.json): RedLoader manifest (`id` Drones, `version` 1.0.1, `loaderVersion` 0.8.6, `type` Mod).
- [`README.md`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/README.md): player guide (crafting, controller, modes, flying, damage, payloads, battery, console commands, build instructions).

## Items

| Technique | Where | How it works |
|---|---|---|
| **Items** · An item from scratch and one cloned from the binoculars | [`Items.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Items.cs) `Items.Register`, `Items.Name` | The drone is `ItemTools.CreateAndRegisterItem(7480, "Drone", 2, Assets.Tex("drone"), ...)` with `CraftingMaterial` and `Droppable` cleared from `_type`. The controller is `Object.Instantiate(ItemDatabaseManager.ItemById(341))` (the binoculars) with `_id`, `_name`, `_maxAmount = 1`, `_uiData._itemId` set, `_translationKey` nulled and `Droppable` cleared. Its `_heldPrefab` is a copy with `HeldItemIdentifier._itemId` set, every `BinocularsItemController` destroyed and each `ItemRenderable` replaced by an empty `DronesModel` container. Called from `OnSdkInitialized`, `OnBeforeLoadSave` and at world entry, guarded by `ItemTools.IsItemRegistered`. |
| **Items** · Models copied from the island's own props | [`Items.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Items.cs) `Items.Capture`, `Items.Copy`, `Items.Dress` | The game has a drone and a controller lying in the world but no items for them. `Capture` finds scene transforms named `DroneModel` and `ControllerModel` with `Resources.FindObjectsOfTypeAll<Transform>()` (filtered by `gameObject.scene.IsValid()`), and `Copy` rebuilds only their `MeshFilter`/`MeshRenderer`s with the hierarchy kept, so the drone's `DroneArmsModel1..4` and their propellers can still move. `Dress` puts an instance in every `DronesModel` container (held prefab, inventory mat, crafting result) with shadows off. |
| **Items** · Inventory mat and crafting preview from the club's | [`Items.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Items.cs) `Items.Group`, `Items.Hitboxes`, `Items.HideClub`, `Items.Recipes` | The club's (477) inventory and crafting-result layout groups are cloned with the source deactivated, given the new ids and offsets, and their `ItemRenderable`s get the model plus `BoxCollider`s for hover. A postfix on `AssetReferenceRenderable` `"OnLoadDone"` sets `forceRenderingOff` on the club that still streams in. The `_onRenderableLoaded/_onRenderableUnloaded` backing-field events are created and kept in a static list (GC pin). Recipes use `ItemTools.RecipeBuilder` with `CraftAnimations.CraftedClub`, skipped if a recipe for that result exists. |
| **Items** · A two-handed mod item on the binoculars pose | [`Items.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Items.cs) `Items.Tick`, `Items.Props`, `Items.RemoteProps` | The arms pick their pose from the Animator int `RightHandHeldItemId` (and float `RightHandHeldItemIdFloat`). Every frame, when it reads the controller's id it is rewritten to 341 so the hands hold the controller like binoculars. The game only clears that pose while it still reads the controller's id, so once the controller is put away and the id still reads 341 (with no binoculars in hand) the mod writes back the real held id. The binoculars' `PropDefinition._heldLocator` is reused for the local `InventoryProps` and, in a prefix on `CoopPlayerRemoteSetup.AddHeldItem`, for remote players. |

## Flight

| Technique | Where | How it works |
|---|---|---|
| **Flight** · Modes and owner-side simulation | [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Simulate`, `Drone.Seek`, `Drone.SetMode`, `Drone.Carried` | `Mode` is a byte enum (Landed, Hover, Follow, Orbit, Bird, Return, Manual, Land, Broken). Only the owner simulates: each mode yields a wanted velocity (`Seek` caps it), the velocity moves toward it at `Accel`, and yaw and camera pitch turn at fixed rates. Automatic modes keep `AutoClear` (3 m) above `Floor` (ground or water); manual flight keeps 0.9 m unless descending. Arms unfold before the rotors spin and fold after they stop; the battery drains by `dt / BatterySeconds` (1.5× on boost), and an empty one forces `Land`. Launch and pick-up are short scripted arcs (`Toss`, `Grab`), not physics. Under 0.6 health it lurches with Perlin noise. |
| **Flight** · Sweep, slide and knocks without a rigidbody | [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Move`, `Drone.Bang`, `Drone.Knock`, `Drone.Sense` | Each step is a `Physics.SphereCast` (radius 0.28) first against `Core.Creatures` (the `Character` layer), then against `Core.Solid` (every layer except players, characters, triggers, pickups, water, UI and a few others). On a hit it stops at the contact, removes 1.25× the into-normal velocity, slides 60% of the rest along the surface if a second cast is clear, and in automatic modes climbs at 3 m/s. A knock above 4 m/s into the surface is heard and shakes the FPV view; above `Scrape` (5) it hurts, above `Crash` (15.5) the drone blows up. Ground is one down-raycast per frame; water is `WaterUtilities.WorldPositionDepthInWater`, sampled every 0.4 s, or every frame within 2 m of it. |

## Trees

| Technique | Where | How it works |
|---|---|---|
| **Trees** · An island-wide tree map | [`Trees.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Trees.cs) `Trees.Fill`, `Trees.KindOf`, `Trees.Hit` | `WorldObjectLocatorManager.TryGetInstance(out m)` then `m.GetAllTreesFromLocators()` gives every tree's `Position` and `_scale`, read in a coroutine 4000 per frame into arrays and a 16 m grid. Each kind (keyed by the locator's `_data.Pointer`) is measured once from `GetActiveSpawnPrefab(0)`: height and crown from all mesh bounds, trunk from its thinnest-under-0.7 m `CapsuleCollider`; spruces get a cone crown from 15% of the height, other trees a round one from 35%, and only half the drawn crown width (`Branches`) counts as solid. `Hit` checks the 3×3 cells round the drone, returns depth and a level push-out normal, and skips trees whose `GetState()` is not `WorldObjectState.Default` (felled or burnt). |

## FPV

| Technique | Where | How it works |
|---|---|---|
| **FPV** · A second camera that takes over the view | [`Pilot.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Pilot.cs) `Pilot.Cam`, `Pilot.Enter`, `Pilot.Exit`, `Pilot.Lock`, `Pilot.Hud`, `Pilot.Late` | A `Camera` made once with `CopyFrom(Camera.main)`, an `HDAdditionalCameraData` filled with `CopyTo` from the main camera's, `depth + 10`, near clip 0.04 and FOV 84, placed at the drone's camera point every late update. On entering, the main camera's `cullingMask` is saved and set to 0, so only one camera draws the world; `FpCharacter.LockView(true, true, false)` and `MovementLocked` hold the body, and `Sons.Gui.UiManager.SetShowHud(false)` hides the player's HUD. The body is put back on its x/z every late update. Opening the inventory, losing health, putting the controller away, signal loss or the drone's end restores everything. |
| **FPV** · Flight input | [`Pilot.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Pilot.cs) `Pilot.Fly`, `Pilot.Axis` | Reads the game's own actions on `Sons.Input.InputSystem.InputMapping.@default`: `Horizontal`/`Vertical` (with a keyboard fallback if `ReadValue<float>` throws), `Jump`/`Crouch` to climb, `Run` to boost, `Mouse.current.delta` plus a gamepad right stick to turn and tilt, `Take` to go back. A short click on `PrimaryAction` drops one payload; held past 1.1 s with explosives aboard, it detonates everything. Input is ignored for 0.15 s after entering. `Pilot.Auto` lets a test harness fly without a keyboard. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI** · Flight display with static | [`Osd.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Osd.cs) `Osd.Build`, `Osd.Tick`, `Osd.Marker` | A `ScreenSpaceOverlay` canvas (`CanvasScaler` 1920×1080, match height) with corner marks, TextMeshPro stats in the game's `RobotoCondensed-Regular SDF`, a battery bar and signal bars. Cuts in and out (and a weak link or a knock) show a full-screen `RawImage` of a 192×108 noise texture made once from a seeded `System.Random`, moved by a random `uvRect` every frame. The drop marker solves the fall time to the ground from the drone's velocity and projects the landing point with `WorldToViewportPoint` on the FPV camera. |
| **UI** · Self-lit LCD on a held item | [`Hand.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Hand.cs) `Hand.Attach`, `Hand.Lcd`, `Hand.Draw`, `Hand.Face` | The game makes a new copy of the held model each time it is equipped, so `Attach` compares `RightHandItem.ItemObject.Pointer` and re-parents a collider-less `Quad` under the copy's `ControllerModelA`. The material is `HDRP/Unlit` with the texture in `_UnlitColorMap` and `_EmissiveColorMap` (`_EMISSIVE_COLOR_MAP`, `_EmissiveColor = white × 30`, `_EmissiveExposureWeight = 1`). A 172×92 point-filtered `Texture2D` is redrawn 20 times a second with `SetPixels32` + `Apply(false)`: a 3×5 pixel font, signal and battery/speed bars, a compass whose needle points at the drone, a power-on segment test, and nothing in the corners under the controller's buttons. |
| **UI** · Controls legend with the player's bindings | [`Legend.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Legend.cs) `Legend.Key`, `Legend.Build`, `Legend.Tick` | The same approach as [Joyride](joyride.md): a box bottom right, 330 px up, keys from `InputActionRebindingExtensions.GetBindingDisplayString(action, DontIncludeInteractions, "MouseandKeyboardScheme")` cached and refreshed every 5 s. It shows only while the controller is in hand or the drone is flown, lists only the actions that apply right now (launch, fly, mode, drop; or the flight keys), and pulses when the mode changes. |

## Damage

| Technique | Where | How it works |
|---|---|---|
| **Damage** · Bullets, arrows, blades and blasts | [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Hitbox`, `Drone.Shot`, `Drone.Hurt`; [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Net.cs) `Net.Hurt` | A trigger `SphereCollider` (0.3 m) on the `ImpactDetect` layer carries a `DamageNode` (`_collider` set, built inactive then activated) and `RegisterImpactCallback`. The callback reads `IImpactData.OriginalRawDamage/RemainingRawDamage`: 5 or more destroys the drone, less hurts it by `damage / 30`. Shots land on every machine's copy, so `Net.Hurt` sends the damage to the owner, who alone applies it; a blast at zero health explodes, anything else leaves a wreck. |
| **Damage** · Flying into creatures | [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Move`; [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Net.cs) `Net.Strike`, `Net.Wound`, `Net.ActorNear` | A sphere-cast hit on the `Character` layer with a `VailActor` in its parents deals `speed × 2.6` to the actor, and the drone always takes damage too (or explodes at crash speed); it bounces off. The host calls `VailActor.DamageActor(damage, false)` directly; a client sends the actor's position and the damage, and the host finds the nearest actor within 2.5 m through `VailActorManager.GetActiveActors()` and caps damage at 200. |

## Wrecks

| Technique | Where | How it works |
|---|---|---|
| **Wrecks** · Fall, slide and rest | [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Break`, `Drone.Wreck`, `Drone.Pose` | A broken drone falls under gravity, sinks slowly in water, and on the ground damps its sideways speed with `exp(-9 dt)`. It comes to rest when it is low (within 8 cm of the ray's ground) or the last sweep touched an upward-facing surface (`_touch`, set in `Move` when `hit.normal.y > 0.25`), and its sideways speed is under 1.5 m/s. `_touch` is cleared before every wreck step and in `Break`. The wreck rolls onto its side, smokes for 40 s and sparks for 2.5 s; it can be taped back together (`Net.Fix`) unless drowned, or salvaged for a circuit board and wire. |

## Particles / VFX

| Technique | Where | How it works |
|---|---|---|
| **Particles / VFX** · The game's smoke, sparks and blast, retuned | [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fx.cs) `Fx.Preload`, `Fx.Attach`, `Fx.Amount`, `Fx.Blast` | Found once at world entry with `Resources.FindObjectsOfTypeAll<ParticleSystem>()` (prefab assets only): `SmokeParticle` whose root is `FireSphereParticles` (the campfire), `ElectricalSparks`, and `Bomb.Explosion` from the grenade's (382) `impactObject`. Copies are parented to the drone, set to loop in world space; smoke gets `startSizeMultiplier`, `startSpeedMultiplier`, `startLifetimeMultiplier`, a small negative `gravityModifierMultiplier` (-0.05) so it rises, `maxParticles = 600`, and a cloned material darkened with `_BaseColor`, `_MultiplyAlpha`, `_FadeStart` and `_InverseFade`. Thickness is set with `emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate)`. The blast is scaled to 0.45 with `Explode._radius` and `_explosiveForceMultiplier` reduced, and its `Explode` disabled on machines that only show it. |

## Payloads

| Technique | Where | How it works |
|---|---|---|
| **Payloads** · The game's real explosives | [`Payload.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Payload.cs) `Payload.Drop`, `Payload.Tick`, `Payload.Prime`, `Payload.Kamikaze` | Hanging and falling items are the pickup's `_itemRenderable` without colliders (`Fx.Model`). A dropped one falls analytically with the drone's velocity, raycasting each step against solids and characters, or stops in water. Where it lands, the owner spawns `ItemById(ammo)._ammoProperties.ProjectileInfo.impactObject` (grenade 381→382, molotov 388→389, time bomb 417) with `BoltNetwork.Instantiate` online: a `Molotov` gets `isLit = true` and `BreakBottle()`, a grenade's `Bomb.Explode()` is called at once, a time bomb keeps its own fuse. Other players see only a cosmetic copy fall (`Net.Drop`). |

## Game systems

| Technique | Where | How it works |
|---|---|---|
| **Game systems** · Cannibals hear the drone | [`Ai.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Ai.cs) `Ai.Find`, `Ai.Tick`, `Ai.Emit` | The prefab `EventStimuli` named `MediumNoiseEventStimuli` is found once with `Resources.FindObjectsOfTypeAll<EventStimuli>()` (scene not valid = asset). On the host, every 2.5 s, a copy is instantiated at each flying drone whose rotors are at least half speed, `Fire()`d unless `_autoFire`, and destroyed after 4 s. The game's own AI then reacts as to any noise; the mod scripts nothing about the response. |

## Sound (FMOD)

| Technique | Where | How it works |
|---|---|---|
| **Sound (FMOD)** · Rotor loops and knocks from game events | [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fx.cs) `Fx.Loop`, `Fx.Stop`, `Fx.Bump`; [`Drone.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Drone.cs) `Drone.Sound` | Two loops per spinning drone, the hummingbird hover loop and `event:/SotF Events/props/6Fan_Fast`, started with `GetEvent` + `start()`, moved with `set3DAttributes`, with volume and pitch from rotor speed and load; stopped with `ALLOWFADEOUT` + `release()`. While flown in FPV they are placed at the main camera (where the player's ears are) at 45% volume. Knocks use `GolfCartControllerDefinition.ImpactGeneralEvent`, louder and lower the harder the hit. |

## Input / UI

| Technique | Where | How it works |
|---|---|---|
| **Input / UI** · One look-at prompt for every action | [`Fleet.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fleet.cs) `Fleet.Focus`; [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fx.cs) `Fx.Prompt` | The drone nearest the view ray within 3.2 m gets one `SonsUiTools.CreateLinkUi(null, "screen.take", 4.5f, true)` prompt, whose icon (the item in hand, tape, batteries, a circuit board or the drone icon) and text are swapped only when they change. Priority: repair (with tape), salvage (wrecks), attach the held explosive, replace the battery (landed, under 60%), pick up. `Take.WasPerformedThisFrame()` runs it. |

## Networking

| Technique | Where | How it works |
|---|---|---|
| **Networking** · Owner-sent poses through the host | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Net.cs) `Net.Handle`, `Net.Pose`, `Net.Picked`, `Net.Own`, `Net.PlayerOf`; [`Fleet.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fleet.cs) `Fleet.Tick`, `Fleet.Orphan` | `Net : Packets.NetEvent` (`Id = "Drones_Net"`) with 13 message bytes; `Out` is `OnlyServer` from a client and `Others` from the host. The owner sends pose, velocity, mode, rotor, battery and health at 12 Hz while its rotors turn or it is being launched or packed (1 Hz otherwise); the host relays, and others extrapolate up to 0.5 s and lerp at `exp(-12 dt)`. Pick-up and take-over requests go to the host, which identifies the sender with `PlayerOf(BoltConnection)` and gives the drone to the first to ask. A drone whose owner has been gone 4 s is landed by the host and becomes nobody's. A joining client sends `Hello` and the host re-sends every drone. Drops are replayed as cosmetics; a blast hurts only on the machine that sent it. |

## Saving

| Technique | Where | How it works |
|---|---|---|
| **Saving** · World save plus the item in the hands | [`Fleet.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Fleet.cs) `Fleet.Save`, `Fleet.Load`, `Fleet.Open` | `DronesMod : ICustomSaveable<Data>`, `IncludeInPlayerSave = false`. Each drone saves position, yaw, battery, payload, health, wet and broken; one still in the air is saved at its floor height, so it is on the ground when loaded. `Data.Ctrl` and `Data.Held` record whether the player had the controller and held it, because the game forgets a mod item that is in the hands when the game is saved; `Open` adds it back and `TryEquip`s it. A client keeps only its controller; the drones are the host's. |

## Debug / lifecycle

| Technique | Where | How it works |
|---|---|---|
| **Debug / lifecycle** · Commands, tuning, a reload-safe boot | [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Mod.cs); [`Commands.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Commands.cs); [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-drones/blob/main/Core.cs) `Core.Boot`, `Tunables.Set` | `drones_*` commands act on your drone, else the nearest one: give, status, recall, here (unstick), mode, land, charge, fix, hurt (amount or boom), arm, pickup, infinite battery, clear (host only). `drones_tune <Class.Field> <value>` sets any static float, int, bool or vector by reflection, so tuning needs no rebuild. `Boot` stores its `Stop` in `AppDomain.CurrentDomain.SetData("drones.stop", ...)` and calls a previous one first; exceptions are logged once per message. |

## Reusable lessons

- **Game trees are not solid where a flying thing needs them.** Tree colliders exist only near players and only round the lower trunk. Anything that flies over the island needs its own picture of the trees: `WorldObjectLocatorManager.GetAllTreesFromLocators()` gives them all, one prefab per kind gives the size, a 16 m grid keeps lookups local, and `GetState()` drops felled ones.
- **Use one camera at a time.** 1.0.0 showed the drone's picture on the controller with a second HDRP camera (copied `HDAdditionalCameraData`) calling `Render()` into a `RenderTexture` 15 times a second, and the game's lighting flickered. 1.0.1 replaced it with a drawn LCD face. The FPV view is a second camera too, but while it draws, the main camera's `cullingMask` is 0.
- **Undo what you borrow from a vanilla pose.** Remapping the controller's animator item id onto the binoculars gives a finished two-handed pose for free, but the game only clears that pose for the id it expects. Watch for the item being stashed and write the real held id back, or the hands stay posed.
- **The game forgets a mod item held in the hands at save time.** Keep it in your own save (`Data.Ctrl`, `Data.Held`) and give it back and re-equip it on load. [Garden Beds](garden-beds.md) 2.1.1 does the same for its hoes.
- **Let the game's AI react on its own.** One `MediumNoiseEventStimuli` copy per flying drone every few seconds makes cannibals stop, investigate and call others, each in their own way, with no scripted behaviour and only on the host.
- **Particle interop has gaps; work with the game's systems.** Set start size, speed, lifetime and gravity through the `MainModule` `*Multiplier` properties. A multiplier cannot lift a rate curve that is 0, so set `emission.rateOverTime = new ParticleSystem.MinMaxCurve(v)`. The campfire smoke's own gravity pull is strong: a small negative `gravityModifierMultiplier` makes it rise, and its `maxParticles` must be raised for a dense plume. Its material, cloned and darkened (`_BaseColor`, `_MultiplyAlpha`), makes it read as black smoke.
- **A body at rest needs a contact flag, and the flag needs clearing.** A wreck lying on a rock or a slope sits a little above the ray's ground and keeps jittering, so the sweep records `_touch` when it meets an upward-facing surface and that counts as resting. `Break` clears it: a contact left over from flight would otherwise hold the wreck in the air.
- **Compare Il2Cpp objects by `Pointer`.** The controller's live held copy (`ItemObject.Pointer`), the player list and the tree-kind cache (`_data.Pointer`) all compare or key by pointer, never by wrapper equality.
