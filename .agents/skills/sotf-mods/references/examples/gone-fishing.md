# Gone Fishing

Craft an improvised fishing rod with a golf-ball bobber, cast it into lakes, rivers or the ocean, tease and strike fish, fight them to shore, catch rare species and junk, and hang rare fish on a trophy mount.

**Repo** [ChoqueCastroLD/sotf-gone-fishing](https://github.com/ChoqueCastroLD/sotf-gone-fishing) · **Version** 2.5.4 · **Multiplayer** every player needs it, and a dedicated server too (it only relays line packets). Catches stay local; only the line visuals are synced.

## Contents

[Files](#files) · [Setup](#setup) · [Items](#items) · [Harmony](#harmony) · [Water](#water) · [Input](#input) · [Casting & line](#casting--line) · [UI](#ui) · [Networking](#networking) · [Saving](#saving) · [Localization](#localization) · [Sound](#sound) · [VFX](#vfx) · [Performance](#performance) · [Debug](#debug) · [Reusable lessons](#reusable-lessons)

## Files

- [`GoneFishing.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.cs): the `SonsMod` entry point. It holds the lifecycle, the `ICustomSaveable` save, packet registration, the render-hook tick with error containment, and the `givefishing` command.
- [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs): item ids and rare species, item/prefab cloning, hand props, inventory and crafting layout groups, the recipe, and all Harmony patches (remote props, trophy mount, tint, swing block).
- [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs): the local angler. Bait and catch tables, the cast/float/fight/land state machine, fish AI, held-rod pose and bend, input, prompts, HUD messages, inventory rewards and the save data class.
- [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs): visuals for one angler (line, bobber, bait, fish) plus shared helpers: item-model props, water raycast, Crest wave height, FMOD sounds, water ripple VFX and texture tinting.
- [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Net.cs): a `Packets.NetEvent` that broadcasts the local line state at 10 Hz and draws remote anglers.
- [`GoneFishing.csproj`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.csproj): a net6 library that references the RedLoader, SonsSdk, Il2CppInterop, HarmonyX and game assemblies through `$(GameDir)` (including Crest, FMOD.Unity, bolt, udpkit, Sons.Multiplayer and Unity.Localization).
- [`Directory.Build.targets`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Directory.Build.targets): copies the DLL and manifest into `Mods/` after each build. A Release build also writes an install zip to `ReleaseBuild/`.
- [`manifest.json`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/manifest.json): RedLoader manifest (`id` GoneFishing, `version` 2.5.3, `loaderVersion` 0.8.6, `platform` Universal so it also loads on a dedicated server).
- [`README.md`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/README.md): player guide covering the recipe, controls, bait and rare-fish tables, and install steps (including the dedicated server).

## Setup

| Technique | Where | How it works |
|---|---|---|
| **Setup**: idempotent mod lifecycle | [`GoneFishing.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.cs) `GoneFishing` ctor, `Setup`, `OnGameStart` | The ctor sets `HarmonyPatchAll = true`, which auto-applies the nested `[HarmonyPatch]` classes. A one-shot `Setup()` is called from `OnSdkInitialized`, `OnBeforeLoadSave` and `OnGameStart` and registers the items, the save, the packet and the tick hooks; `SdkEvents.OnSonsSceneInitialized` with `ESonsScene.Title` resets rod state, save data and remote anglers. |

## Items

| Technique | Where | How it works |
|---|---|---|
| **Items**: clone a vanilla ItemData | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Register`, `Catalog.Clone` | Runs `Object.Instantiate(ItemDatabaseManager.ItemById(392 stick / 436 fish))`, rewrites `_id`, `_name`, `_editorName` and `_uiData._itemId/_title/_titlePlural/_description`, sets `_translationKey = null`, then calls `ItemTools.RegisterItem`. The rod (7400) gets `_maxAmount = 1`, rare fish (7401–7404) get `_isPerishable = false`, and everything is guarded by `ItemDatabaseManager._instance` and `ItemTools.IsItemRegistered(RodId)`. |
| **Items**: held and pickup prefab clones, networked pickups | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Prefab`, `Catalog.Mark` | `_heldPrefab` and `_pickupPrefab` are instantiated under an inactive `DontDestroyOnLoad` root so the clones never run in the scene. Then `HeldItemIdentifier._itemId`, `PickUp._itemId` (with `_itemDataCached = null`) and every child `ItemRenderable._itemId` are rewritten and the renderable is scaled. Rare-fish pickups also get a unique `BoltEntity._prefabId` (7400400 + i) registered with `SonsSdk.Networking.EntityManager.RegisterPrefab`. |
| **Items**: hand props for local and remote players | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Props`, `Catalog.Prop`, `RemotePatch` | Adds an `InventoryProps.PropDefinition { _itemId, _heldLocator }`, with the locator copied from the stick or fish, to `LocalPlayer.Inventory.InventoryProps._propDefinitions`. A Harmony Prefix on `Sons.Multiplayer.Client.CoopPlayerRemoteSetup.AddHeldItem` does the same for `__instance._inventoryProps`, so other players' avatars show the rod in hand. |
| **Items**: find, pose and bend the held model | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.HeldRod`, `Equip`, `Bend`, `Tip` | Finds the held instance under `InventoryProps._rightHeldParent` by `HeldItemIdentifier._itemId`. The largest `MeshFilter` is the shaft, and the tip is whichever end of the bounds' long axis (`Tackle.LongAxis`) is farther from `MainCamTr`. Each frame it forces a fixed `localRotation`/`localPosition`, bends the rod toward the lure with `Quaternion.FromToRotation` scaled by tension while keeping the butt in place, and restores the original pose when the rod is put away. |
| **Items**: visual-only item models as props | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.Model`, `Strip`, `Local`, `Fit`, `HangFromTop`; [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Dress` | `Model(id)` instantiates `PickUp._itemRenderable` from `ItemTools.GetPickupPrefab(id)`. `Strip` destroys its `Collider`s and `Rigidbody`s and zeroes the material `_range` float. Renderables load asynchronously, so sizing waits until `Local` (bounds built from mesh corners) is non-zero before `Fit` scales to a size in meters; `Dress` uses this to wrap wire (418) and duct tape (419) along the shaft on the shaft's layer. |
| **Items**: inventory-mat model | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Group`, `Catalog.Copy` | Copies `ItemTools.GetInventoryLayoutItemGroup(like)`, sets `InventoryLayoutItemGroup._itemId`, `_itemData` and `_startDisabled = false`, offsets `localPosition` and re-marks the renderables. `Copy` deactivates the source before `Object.Instantiate`, edits the inactive copy, then activates it, so `Awake` sees the new id. |
| **Items**: crafting recipe and result preview | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Recipe` | Builds the recipe with `new ItemTools.RecipeBuilder().AddIngredient(392,2).AddIngredient(524,1).AddIngredient(418,2).AddIngredient(419,2).AddResult(RodId).Animation(ItemTools.CraftAnimations.CraftedSpear).BuildAndAdd()`, skipped if `GameState.CraftingSystem._recipeDatabase._recipes` already has it (the recipe database survives a scene change, the mat preview does not). The preview copies `ItemTools.GetCraftingResultLayoutItemGroup(474)` and rewrites `CraftingResultLayoutItemGroup._itemId`, `ItemLocatorTag._itemId/_name` and `ItemRenderable._baseRenderable`. |
| **Items**: make a vanilla item a crafting ingredient | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Recipe`, `Catalog.Hover`, `Catalog.Tick` | The golf ball gets `_type \|= Types.CraftingMaterial \| Types.Craftable` and `_rightClick = RightClickCommands.Combine`. The game's unused `UnusedIngredientLayoutGroups/GolfBallIngredientLayoutGroup` is moved under `_ingredientLayoutGroups` (and added to `_ingredientLayoutItemGroups` if crafting is already initialized). Its model has no collider, so `Hover` adds a `SphereCollider` and an `Endnight.Utilities.MouseEventsProxy` whose new `UnityEvent`s call `IngredientLayoutItem.OnMouseEnter/Exit/Over` through `(UnityAction)` casts. |

## Harmony

| Technique | Where | How it works |
|---|---|---|
| **Harmony**: trophy-mount support | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `TrophyPatch` | Prefix on `ItemStorageHookPoint.Awake`. If `_itemLayoutGroups` has the deer-head (651) `InWorldLayoutItemGroup`, it copies that group once per rare species, sets `_itemId` and swaps `ItemRenderable._baseRenderable` to the fish mesh, so the existing trophy mount accepts rare fish without any new building code. |
| **Harmony**: recolor items on async model load | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `TintPatch` | Postfix on `AssetReferenceRenderable.OnLoadDone`. It calls `__instance.TryCast<ItemRenderable>()`, looks up the species by `_itemId`, then runs `Tackle.Paint` on every material. Inside a trophy group (`GetComponentInParent<InWorldLayoutItemGroup>`) it also rotates and scales the sibling models once, marking them with a `Trophy` name suffix. |
| **Harmony**: block the inherited melee swing | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `SwingPatch` | A `[HarmonyPatch]` class whose `TargetMethods()` returns `AccessTools.Method(typeof(GenericMeleeWeaponController), n)` for `AttackButtonDown`, `AttackHeld` and `CanStartAttack`. The Prefix returns `false` when `HeldItemIdentifier._itemId == RodId`, so the rod, cloned from the stick, keeps the stick's holding setup but never swings. |

## Water

| Technique | Where | How it works |
|---|---|---|
| **Water**: water detection and surface height | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.WaterAt`, `Nearest`, `Surface` | Casts `Physics.RaycastAll` from 25 m above, 60 m down, with `QueryTriggerInteraction.Collide`. It keeps non-trigger hits plus hits on the `LayerMask.NameToLayer("Water")` layer, drops the player and its own `GoneFishing*` objects, and counts water only if the nearest hit is on the Water layer, so terrain and shore win. `Surface` samples Crest waves (`Crest.OceanRenderer.Instance`, `Crest.SampleHeightHelper.Init/Sample`) and uses them if within 1.5 m of the raycast height; otherwise it adds a small sine bob. |

## Input

| Technique | Where | How it works |
|---|---|---|
| **Input**: hold, tap, reload and take | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Tick`, `Floating`, `Hanging` | `InputSystem.InputMapping.@default.PrimaryAction.IsPressed()` is turned into press/release edges plus a hold timer: a tap under 0.25 s twitches the bobber, a hold charges or reels. `Reload.WasPerformedThisFrame()` cycles bait or ties a new bobber, `Take.WasPerformedThisFrame()` collects the catch, and all of it is gated by `LocalPlayer.IsInWorld`. |

## Casting & line

| Technique | Where | How it works |
|---|---|---|
| **Casting & line**: ballistic cast with hit sweep | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Charging`, `Flying` | Power charges over 1.1 s into a velocity along `LocalPlayer.MainCamTr.forward` plus lift. `Flying` adds `Physics.gravity` by hand each frame, clamps horizontal range to `Gear.CastRange` (28 m), and checks each step with `Physics.RaycastAll` + `Tackle.Nearest`, ignoring the player and skipping the first 0.12 s. A Water-layer hit switches to `Floating`, any other hit plays a plop and reels back. |
| **Casting & line**: game-styled fishing line | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle` ctor, `Draw`, `Tint` | Instantiates the `LineRenderer` from `RangedWeapon._trajectoryPathPrefab` on item 474's held prefab (set to `useWorldSpace` with a flat `widthCurve`). `Draw` runs the line through the rod guide points (`Rod.Line`), a 20-point sine sag arc scaled by distance × (1 − tension) and the hook; it sets `widthMultiplier` and `_material.SetColor("_UnlitColor")` from a white→yellow→orange→red tension ramp (flashing above 0.95, green while countering). |
| **Casting & line**: fish AI and catch roll | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Floating`, `Arrive`, `Flee`, `Roll`, `Kg` | A `Visit` state machine (None → Approaching → Nibbling → Biting or Fleeing). `Arrive` rolls fish, rare or junk from the selected `Bait` weights and places the fish at a random `WaterAt` point 3.5–6 m away (12 tries). Nibbles dip the bobber; striking early spooks the fish and striking late loses the bait. Weight is `Mathf.Pow(Random.value, 2.2 - bias*1.4)` scaled by bait size, and rare species are picked by `Species.Weight`. |
| **Casting & line**: fight, tension, line length | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Fighting`, `NewRun`, `Snap`, `Land`, `Drag`, `Pull` | Countering is the `Vector3.SignedAngle` between the line and the flattened camera forward, compared with the side the fish is running to. It drives tension (Perlin jitter, bursts, jumps), stamina drain, and a snap after 0.7 s at tension ≥ 0.95, which sets `Saved.BobberLost`. The line length is stored in `_length`: walking away drags the bobber (`Drag`), and the fish lands when within 2.8 m or when reeled into the shore within 6 m. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI**: world-space key prompts | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Prompt`, `Label`, `BaitIcon` | `SonsUiTools.CreateLinkUi(null, "screen.swapAmmo"` or `"screen.take", 5f, true)` creates the prompt. `Label` deactivates the object, calls `LinkUiElement.SetApplyTexture/SetTexture/SetText`, then reactivates it so the change applies; the bait prompt is moved in front of `MainCamTr` each frame. `BaitIcon` swaps the `RawImage.texture` under `GetUiGameObject()` to the golf ball's `_uiData._icon` and restores the original texture afterwards. |
| **UI**: HUD messages and inventory changes | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Message`, `Reward`, `Give`, `UseBait`, `TieBall` | Messages use `HudGui._instance.DisplayGeneralMessage(text, 3, ItemUiData)` with the item icon. Inventory uses `AmountOf(id,false,false)`, `RemoveItem(id,1,false,false,false,null,false)` and `AddItem(id,1,true,false,null)`, falling back to `DropFakeItem(id,1)` when full; the heaviest catch per species is kept in `Saved.Records`. |

## Networking

| Technique | Where | How it works |
|---|---|---|
| **Networking**: one cosmetic packet kind | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Net.cs) `Net.Send`, `Net.Tick`, `Net.Fx` | `Net : Packets.NetEvent` (`Id = "GoneFishing_Line"`, registered with `Packets.Register(Net.Event)`) calls `NewPacket(78, GlobalTargets.Others)`. It writes the sender id, a flag byte, a one-shot splash byte, five Vector3s, tension, fish id and bait id, exactly 78 bytes. It sends at 10 Hz only while the line is out, plus one final "hidden" packet; nothing is host-authoritative, because bites, catches and items stay local. |
| **Networking**: receive, dedicated server, remote anglers | [`Net.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Net.cs) `Net.Read`, `Net.Tick`, `Net.Clear` | `Read` consumes the whole payload, then drops its own echo (`Self`, a random int per session) and returns early on `RedLoader.Utils.LoaderEnvironment.IsDedicatedServer`. Each remote angler gets its own `Tackle`, interpolated toward the last packet with `Mathf.Clamp01(Time.deltaTime*10f)`. Splashes are replayed from the splash byte, and a remote angler is removed after 3 s of silence or a not-visible flag. |

## Saving

| Technique | Where | How it works |
|---|---|---|
| **Saving**: per-player save | [`GoneFishing.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.cs) `Save`, `Load`, `OnBeforeLoadSave`; [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Data` | The mod implements `ICustomSaveable<Rod.Data>` (`Name`, `IncludeInPlayerSave => true`, `Load` falls back when data is null) and registers with `SonsSaveTools.Register(this)`. `Rod.Data` is a plain class with `BobberLost` and a `Records` dictionary. `IOnBeforeLoadSaveReceiver.OnBeforeLoadSave` calls `Catalog.Register` so the custom ids exist before the saved inventory loads. |

## Localization

| Technique | Where | How it works |
|---|---|---|
| **Localization**: item name and description | [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Name`, `Catalog.Clone` | Chooses English or Spanish from `LocalizationSettings.SelectedLocale?.Identifier.Code?.StartsWith("es")`. It writes the text to `_uiData._title/_titlePlural/_description` and to `LocalizationTools.ItemsTable.AddEntry` for `I_7400`, `I_7400_PLURAL` and `I_7400_DESC`, and runs again in `Init`. Rare fish only get an English `I_{id}_PLURAL` entry. |

## Sound

| Technique | Where | How it works |
|---|---|---|
| **Sound**: FMOD one-shots and a looping reel | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.Sound`, `PickupSound`, `Loop` | One-shots use `FMOD_StudioSystem.TryGetInstance(out var fmod, false)` + `fmod.PlayOneShot(path, pos, null)` with game event paths (`event:/player/actions/casting_fishing_line`, `event:/physics/water/water_impact_small`, `.../Fish/fish_jump_out`, `event:/ambient/fauna/fish_flapping`); pickups reuse the item's `PickUp._onPickupAudioEvent`. The reel loop gets an `EventInstance` from `fmod.GetEvent(...)` and calls `start()`, then each frame `set3DAttributes(RuntimeUtils.To3DAttributes(pos))` and `setPitch(tension)`, and finally `stop(STOP_MODE.ALLOWFADEOUT)` + `release()`. |

## VFX

| Technique | Where | How it works |
|---|---|---|
| **VFX**: water ripples and splashes | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.Ripple`, `Splash` | Calls `ImpactEffectManager.SpawnSurfaceImpactObject(ImpactEffectManager.ParticleType.WaterImpact, point, Quaternion.LookRotation(Vector3.up), Vector3.zero, false)` to spawn the game's water particles, and `Splash` adds a sound. Ripples from a dragged bobber are limited to one per 0.3 s (`Rod.Move`, `Retrieving`), and `Net.Fx` queues a splash for the next packet. |
| **VFX**: tint an item texture | [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.Paint` | Draws `_BaseColorMap` with `Graphics.Blit` through a tinted `Shader.Find("UI/Default")` material into a cached sRGB `RenderTexture` (keyed by texture name + color, `DontDestroyOnLoad`). It then calls `SetTexture("_BaseColorMap", rt)` and scales `_albedoMultiplier` for over-bright colors; textures that already `TryCast<RenderTexture>()` are skipped so repeat calls don't stack. |

## Performance

| Technique | Where | How it works |
|---|---|---|
| **Performance**: tick at render start and contain errors | [`GoneFishing.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.cs) `Setup`, `Tick`, `Safe` | `RenderPipelineManager.add_beginContextRendering` gets a delegate from `DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Il2CppSystem.Collections.Generic.List<Camera>>>`, kept in a static field, so the rod pose and line run after the hand has moved; `GlobalEvents.OnLateUpdate` is the fallback. `Tick` runs once per frame, only on frames that `OnWorldUpdatedCallback` marked, and `Safe` wraps each tick in try/catch, logging each distinct message once with `RLog.Error`. |
| **Performance**: early exits and throttles | [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Tick`, `Reset`; [`Tackle.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Tackle.cs) `Tackle.Strip` | Returns early unless `LocalPlayer.Inventory.IsRightHandHolding(RodId)`. `Reset` runs only when the rod is put away (`_armed`) and also collects a hanging catch, and the held-rod transform is searched for again only when the cached one is inactive. `Strip` and the bobber repaint run every 20 frames, the ingredient hover check every 30, packets at 10 Hz, and every prop/layout/recipe addition first checks if it already exists. |

## Debug

| Technique | Where | How it works |
|---|---|---|
| **Debug**: give command and test hooks | [`GoneFishing.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/GoneFishing.cs) `GoneFishing.Give`; [`Catalog.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Catalog.cs) `Catalog.Give`; [`Rod.cs`](https://github.com/ChoqueCastroLD/sotf-gone-fishing/blob/main/Rod.cs) `Rod.Forced` | `[DebugCommand("givefishing")]` on a static method adds the rod, 2 golf balls and 3 of each bait with `LocalPlayer.Inventory.AddItem`. The public statics `Rod.Forced` (next catch), `Rod.HoldOverride` (attack button) and `Rod.AimOverride` (counter angle) let scripted tests run the minigame without real input. |

## Reusable lessons

- **Clone, change the ids, register early, and only add what is missing.** Clone a similar vanilla `ItemData` and rewrite the id on every component that carries one (`HeldItemIdentifier`, `PickUp`, `ItemRenderable`, layout groups, `BoltEntity._prefabId`). Register in `OnBeforeLoadSave` so saved inventories find the items, and check before every addition: some game databases (recipes) survive a scene change, scene objects (mat previews, props) do not.
- **Edit copies while they are inactive.** `Catalog.Copy` deactivates the source, instantiates, edits the inactive copy, then activates it, so the game's `Awake` sees your item id. That is how the inventory, crafting-result and trophy groups are reused without writing new UI.
- **Run visuals attached to the hand at render start.** Use `RenderPipelineManager.add_beginContextRendering` with a `DelegateSupport.ConvertDelegate` delegate stored in a static field, a once-per-frame guard and a LateUpdate fallback, and wrap each tick in a try/catch that logs each distinct error once.
- **Sync visuals, not results, when results are local.** Catches go into each player's own inventory, so one fixed-size `NetEvent` at 10 Hz is enough: a random sender id to drop echoes, smoothing and a timeout on the receiving side, no visuals on a dedicated server, but the mod installed there so packets are relayed.
- **Reuse game assets instead of shipping your own.** FMOD event paths, `ImpactEffectManager` water particles, a weapon's trajectory `LineRenderer`, pickup renderables as props, and `Graphics.Blit` tinting of `_BaseColorMap`. Detect water with a downward `RaycastAll` that includes triggers and checks the Water layer, plus Crest `SampleHeightHelper` for waves.
