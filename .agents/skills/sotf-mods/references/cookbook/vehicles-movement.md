# Vehicles, player movement and seats

Read when: you move story props or vehicles, fell trees, take over the player's physics (flying, a jetpack), or seat players and NPCs with poses and hand IK.

Sections: [Vehicles and world props](#vehicles-and-world-props) · [Flying the player (taking over the body's physics)](#flying-the-player-taking-over-the-bodys-physics) · [Seats, poses and hand IK](#seats-poses-and-hand-ik)

## Vehicles and world props

- **Cargo on a moved (not physics-driven) vehicle stays behind.** A hull placed with `SetPositionAndRotation` each frame drags nothing along: things dropped on its deck hang in the air and fall. Twice a second while it moves, collect the bodies resting on it (overlap box over the deck, then a ray down from each body's centre that hits one of the vehicle's colliders) and apply the vehicle's step to them each frame: `rb.position` and `rb.rotation` and the transform (a dynamic body is put back otherwise). Skip players and actors, and in multiplayer bodies whose `BoltEntity` you do not own: each machine carries what it owns and Bolt shows the rest. Make test pickups real with `pickup.SetDynamic(true)`: a pickup prefab instantiated as it is has no solid collider and never falls. *(Tested: SP, dedicated server + client; Joyride 1.0.13.)*
- Most big story props (excavators, boats, yachts, trailers, golf cart wrecks) live in the scene `SonsStorySpots`, as roots or under group objects (`Excavators`, `Yachts`). They are not static-batched: moving the placeholder moves model and colliders together.
- Streamed props load their model through `Endnight.Rendering.AssetReferenceRenderable` on the placeholder. Far ones are switched off by a `Sons.DistanceActivatedGroup`; remove your GameObject from its `_targetGameObjects` list to keep it alive while you drive it away.
- Pivots lie: a yacht's root is ~250 m from its hull. Use a child that sits on the model (`YachtDistanceLOD`) for position and bounds.
- Some props start wedged in merged rock colliders (`MergedCollisionPartNNN`) or with a buried keel. Ignore the colliders touched where you found the prop until it is clear of that spot.
- Models that look articulated often are: the excavator is `...BottomAMeshLOD0` > `MainExcavatorMeshLOD0` > `BoomMeshLOD0` > `ArmMeshLOD0`, while cab interior, lamps and collision are siblings of the main mesh, so rotate every non-"Bottom" child about the main mesh's local position. Parts that are one fused mesh (a yacht's two steering wheels, track belts) cannot move: hide that renderer and draw procedural replacements.
- A kinematic rig is far easier to sync than physics: keep your own position, yaw and speed, and set the transform. **Keep the heading in a yaw field**: deriving it from a tilted object's `eulerAngles` every frame drifts and flips.
- Trees: only the host fells them (`TreeSwapper.InstantCutForceFall`); the game syncs the fall. A felled tree bursts into 100+ physics pieces: budget how many your feature fells ([08](../08-performance.md)).
- Terrain holes: the shovel's `CreateTerrainDigHole` only works through the held shovel's own controller. The `ShovelAnimController` you can find from a mod is a prefab asset, and holes made through it land at the world origin. Building dig nodes by hand (`SetPositionNormal`, `RegisterLocation`, `AddToClusters`) was discarded by the game. Treat digging from a mod as not possible.
- There is no gasoline item in the game. Joyride uses vodka (414) as fuel.
- Golf cart tuning and cargo *(from Toni Macaroni's mods, not tested in game)*: `GolfCartController._definition` (`TorqueCurveMultiplier`, `SteeringMaxAngle`, `GravityForce`) and the four `_front/_rear Left/Right` `WheelCollider.radius`. Storage on the cart: parent storage prefabs (a game shelf and log holder exported into a bundle, [02](../02-project-setup.md#asset-bundles-with-game-components)) under the cart at fixed offsets. Disable the passenger seat by moving its `GenericInteraction` to the parent's layer and turning off its `_idleGui` `LinkUiElement`. Whether storage contents on a moving parent sync in multiplayer is untested.

## Flying the player (taking over the body's physics)

From the Wingsuit mod; the same pattern suits anything that moves the player itself (a jetpack, a zipline of your own):

- Own the velocity in a postfix on `FirstPersonCharacter.FixedUpdate` (compare `__instance.Pointer` with `LocalPlayer.FpCharacter.Pointer`): integrate your forces and set `_rigidbody.velocity`. A prefix that saves the velocity tells you what the world did between steps: a big difference is a collision (ground, tree, wall).
- While you own it: `SetDisabledGravity(true)`, `Rigidbody.useGravity = false`, `fallShakeBlock = true`, `SetCanJump(false)`; restore all four when you let go.
- The game's fall damage: a prefix on `FirstPersonCharacter.DoFallDamage` returning false while you fly and for a second after, then judge the landing yourself and hurt with `LocalPlayer.Stats.Hit(...)` and `AnimControl.StartKnockdown(KnockdownType.Crash)`.
- Hands free: `Inventory.StashHeldItems(true, true)`, `LockEquipmentSlot(RightHand/LeftHand)`, `BlockTogglingInventory = true`; afterwards unlock and `EquipPreviouslyHeldItems()`.
- Don't take over when something else moves the player: `IsGliding`, `IsInGolfCart`, `InWater`, `IsInCaves`, `IsInInventory`, a kinematic rigidbody, `MovementLocked`, `IsInMidAction`, a knockdown, the knight V, the zipline and hanging animator bools (`zipLineAttach`, `hangingBool`).
- Obstacles: the hang glider's own `PlayerHangGliderAction._hangGliderSettings.ObstacleLayers` plus `Terrain`, `Default`, `Prop`, `TreeTrunk`.
- Other players' bodies: hands through `IkTargetsController.BeginHandIK(..., relativeTo)` on your own grip transforms and `SetLeft/RightElbowTarget`; the whole body leaned by rotating `Hips` in a postfix on `IkTargetsController.LateUpdate`.

## Seats, poses and hand IK

- Player sitting poses are animator bools: `DrivingGolfCart`, `PassengerGolfCart`, `sittingBool`, `couchBool`. They only show with the `fullBodyActions` layer weight at 1, set every `LateUpdate`. `sittingBool`/`couchBool` only hold while the player is grounded; on a moving seat use the golf cart poses. Hips sit ~0.86 m (cart poses, feet 0.37 m) or ~0.66 m (`sittingBool`) above the root.
- **Steady seated camera**: if you put the player on a moving seat every frame while physics still pulls it down, the camera shakes and sinks. While seated, hold the body: `FpCharacter.SetDisabledGravity(true)`, `fallShakeBlock = true`, and on the player's `Rigidbody` zero the velocity, set `isKinematic = true` and `interpolation = None` (restore all of it when the player gets off).
- Kelvin and Virginia: the `SitChair` bool plus holding their brain (prefix `ChooseNextAction`). Their root is at their feet: seat them ~0.57 m above the player's seat root.
- Hands on controls: `IkTargetsController` is on a **child** of the player (`TryFindFor` on the root fails). `BeginHandIK(0, 0.3f, Vector3.zero, Quaternion.identity, right, true, 1, grip)` plus `SetLeftElbowTarget` / `SetRightElbowTarget`. The game drops the IK whenever it likes: re-assert it about twice a second, and compare the current grip with yours by `.Pointer` (an Il2Cpp wrapper `!=` is always true, which re-grabs every time).
