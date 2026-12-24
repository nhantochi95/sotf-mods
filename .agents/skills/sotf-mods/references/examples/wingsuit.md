# Wingsuit

Craft a wingsuit (5 cloth, 2 duct tape, 2 rope) and carry it in the backpack. Fall from anywhere a few metres high, press Jump, and fly where you look, like a game elytra: look down to dive, up to climb on your speed (never more than 10 m above where the wings opened), Sprint to push, Ctrl to brake, Jump to fold and reopen. Landings, hard landings, crashes and splashes are judged by speed and angle; the wind, view and cloth react to speed. Other players see the wings and the pose.

**Repo** [ChoqueCastroLD/sotf-wingsuit](https://github.com/ChoqueCastroLD/sotf-wingsuit) · **Version** 1.1.1 · **Multiplayer** every player needs it; each player flies their own suit and the others see it. Also works in single player.

## Contents

[Files](#files) · [Player](#player) · [Bodies](#bodies) · [Rendering](#rendering) · [Items](#items) · [Crafting](#crafting) · [Feedback](#feedback) · [UI](#ui) · [Network](#network) · [Interop](#interop) · [Reusable lessons](#reusable-lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Mod.cs): the `SonsMod` entry point, settings (`ConfigSystem`), the debug commands (`wingsuit_give`, `wingsuit_drop`, `wingsuit_tune` for every public static number).
- [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Core.cs): boot, world enter/leave, the tick and late tick, error dedupe, ground height, FMOD one-shots and loops, players by id.
- [`Flight.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flight.cs): `Tune` (all the numbers) and `Flight`: noticing a fall worth opening for, the physics of the glide, steering, landing and its outcome.
- [`Flyers.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flyers.cs): every flyer, local and remote: skeleton binding, the prone body, arms, legs and lifted head set bone by bone after the animation.
- [`Wings.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Wings.cs): the cloth wings, a mesh rebuilt each frame between wrist, hip and knee, and their material.
- [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Fx.cs): wind, field of view, camera shake, air streaks, near misses, landing and crash effects.
- [`Legend.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Legend.cs): the one-line "Jump: open wings" prompt with the player's own binding.
- [`Trails.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Trails.cs): wingtip vapour trails (one world-space particle system borrowing the campfire smoke material) and the audible altimeter.
- [`Suit.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Suit.cs): the item, its place on the backpack mat, the recipe and the crafting-mat result, the dye.
- [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Net.cs): one `NetEvent`: the flyer's pose ten times a second, the end of a flight; the host passes both on.
- [`Api.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Api.cs): functions for other mods through `AppDomain` data.
- [`Lang.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Lang.cs): the texts in 16 languages.

## Player

| Technique | Where | How it works |
|---|---|---|
| **Player** · Owning the movement | [`Flight.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flight.cs) `Flight.Begin`, `Physics_`, `Flight.Step`, `Flight.End` | A postfix on `FirstPersonCharacter.FixedUpdate` integrates gravity, lift and drag (lift and drag grow with speed squared, lift capped at 2.5 g) and sets the rigidbody velocity. Gravity, jumping and the fall shake are off while flying and restored at the end. |
| **Player** · Collisions from the velocity | `Physics_` prefix, `Flight.Step`, `Flight.Touchdown` | The prefix saves the velocity before the game's step; the difference from what was set last step is what the world did. Near the ground it is a landing; a big knock in the air is a crash; a small one a scrape, and the flight goes on. |
| **Player** · Landing outcomes and damage | `Flight.Touchdown`, `Flight.Damage`, `NoFallDamage` | A prefix on `DoFallDamage` skips the game's fall damage while flying and 1.5 s after. Slow and shallow (or flared) is a clean landing that runs out; faster is a hard landing or crash, hurt with `Stats.Hit` and `StartKnockdown(Crash)`. Water ends the flight with a splash. |
| **Player** · When the suit may open | `Flight.Tick`, `Flight.Busy` | Tracks the peak height while airborne; offers to open after a 3 m drop, falling faster than 5 m/s, with 6 m of air below (a raycast ten times a second). Never while gliding, driving, swimming, in a cave, in the inventory, knocked down, on a zipline or hanging. |
| **Player** · Hands free | `Flight.Hands` | `StashHeldItems`, both equipment slots locked and the inventory toggle blocked; on landing everything is unlocked and `EquipPreviouslyHeldItems` gives back what was held. |
| **Player** · A climb that cannot gain height | [`Flight.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flight.cs) `Tune.Ceiling`, `Tune.Soft` | The flight remembers the height where the wings opened; climbing lift fades over the last `Soft` metres below `Ceiling` (10 m) above it, so zoom climbs trade speed for a little height but can't be chained into gaining altitude. |

## Bodies

| Technique | Where | How it works |
|---|---|---|
| **Bodies** · A pose set bone by bone | [`Flyers.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flyers.cs) `Flyer.Body`, `Flyer.Limbs`, `Flyers.Late` | In the mod's own late update (once per frame, guarded by `Time.frameCount`), `Hips` turns about the head (your own) or chest (others) to lie along the velocity, nose up by an angle of attack, rolled with the bank. Then each arm and leg bone is aimed with `FromToRotation(next - bone, wanted) * bone.rotation` (the least turn keeps the twist) in body axes, eased toward the pose for dive, glide and brake. If the animator did not rewrite `Hips` that frame, the stored local pose is restored first so the turn never stacks. |
| **Bodies** · Why not the hand IK | `Flyer.Body` | `IkTargetsController` disables itself when no hand IK is running, so a postfix on its `LateUpdate` stops firing; and its targets are solved for the upright body before your rotation. Plain FK after the animation is simpler and works for every player. |
| **Bodies** · First person in a prone body | `Flyer.LiftHead` | The camera (`LookObject/MainCameraFP`) follows the head bone with an offset in the head's frame, so a face-down head puts the view inside the chest. Turning `Neck` and `Head` so the head's forward matches the camera's forward puts the view back in front of the face; your own arms reach further forward (`Pose.FpSweep`) so the hands ride the bottom corners of the view. |

## Rendering

| Technique | Where | How it works |
|---|---|---|
| **Rendering** · Cloth wings | [`Wings.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Wings.cs) `WingMesh.Build`, `WingMesh.Side`, `WingMesh.Tail`, `Wings.Material` | A double-sided mesh rebuilt every frame from wrist, elbow, shoulder, hip and knee; the trailing edge billows and flutters with speed. The material is a copy of the tarp's (`TarpDeformableMat`, HDRP Lit) tinted dark red. The mesh object is parented to the player's root and the vertices are stored in that root's local space: remote bodies are moved by the network after the mod's late update, so a mesh built in world space trailed metres behind other flyers. |

## Items

| Technique | Where | How it works |
|---|---|---|
| **Items** · A copied spot on the backpack mat | [`Suit.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Suit.cs) `Suit.Group`, `Loaded`, `Suit.Dye`, `Suit.ClothTex` | The wetsuit's layout group is copied beside it. A postfix on `ItemRenderable.OnLoadDone` (the base class patch did not fire) finds the loaded model in `_cachedLoadedObject`, hides the flippers and swaps the albedo map for a generated red cloth texture: the `Sons/Gui/SheenModel` shader ignores `_BaseColor`. |

## Crafting

| Technique | Where | How it works |
|---|---|---|
| **Crafting** · Another item's model as the result | `Suit.Recipe`, `Suit.Result` | Recipe from cloth, tape and rope (the tarp cannot go on the mat). The club's result group is copied and its renderables pointed at the wetsuit's `_baseRenderable`, variations off, turned 90° before loading so it lies flat. |

## Feedback

| Technique | Where | How it works |
|---|---|---|
| **Feedback** · Speed you can feel | [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Fx.cs) `Wind.Update`, `Fx.Late`, `Fx.Fov`, `Fx.Streaks`, `Fx.Probe` | Three FMOD loops (glider rush, intense wind, tent flaps) with volume and pitch from speed and gusts. `FovManager` widens the view up to 14°; the game's camera shaker scaled with speed (only if the player's shake setting is on); a particle system of streaks above 25 m/s. Two sphere casts ten times a second play a whoosh when something passes close, not straight ahead. |
| **Feedback** · Trails and altimeter | [`Trails.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Trails.cs) `Trails.Late`, `Altimeter.Tick` | Puffs are emitted evenly along each wingtip's path since the last frame (so a fast flyer leaves a line), above a speed or in a hard pull-up, for every flyer. The altimeter beeps faster and higher as time-to-impact (clearance over sink rate) drops below 7 s. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI** · Prompt before the action | [`Legend.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Legend.cs) `Legend.Build`, `Legend.Tick` | One small key badge and a localised "open wings" line, shown while a fall is worth opening for and gone the moment the wings open: the flight itself needs no panel because you fly where you look. |

## Network

| Technique | Where | How it works |
|---|---|---|
| **Network** · Pose stream | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Net.cs) `Net.Pose`, `Net.Handle`, [`Flyers.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Flyers.cs) `Flyers.Heard`, `Flyers.Ended` | The flyer sends velocity, bank, flare and tuck ten times a second (clients to the host, the host to others); receivers build the remote flyer on the first packet and play its wind, wings and pose; the end message plays the landing effect. Alone, nothing is sent. |

## Interop

| Technique | Where | How it works |
|---|---|---|
| **Interop** · An API without a reference | [`Api.cs`](https://github.com/ChoqueCastroLD/sotf-wingsuit/blob/main/Api.cs) `Api.Publish` | `AppDomain.CurrentDomain.SetData("wingsuit.api", dictionary of delegates)`: `HasSuit`, `Flying`, `Deploy(velocity)`, `OnFlying(callback)`. Another mod (a plane, a balloon) reads it with `GetData` and casts the delegates. |

## Reusable lessons

- **Judge collisions from the velocity the game changed.** Setting the velocity in `FixedUpdate` and comparing with the next step's start finds every hit without extra raycasts.
- **Show the key before the moment.** The legend appears while falling, so the player knows Jump opens the suit before they need it.
- **Patch the class that implements the method.** A postfix on a base method that a subclass overrides never runs for that subclass.
- **Check that a material can be an ingredient.** The tarp looked right for a cloth suit but is not a crafting material; the recipe changed to cloth, tape and rope.
- **A pose after the animation is just bone rotations.** Aim each bone at a direction in body axes with the least turn; don't fight the game's IK when it is not running.
- **Check what the camera hangs from before tilting a body.** A face-down head took the first-person view with it.
- **Make every number tunable from the console.** `wingsuit_tune` lists and sets every public static field; glide ratio, landing speeds and the pose were tuned with the game open.
