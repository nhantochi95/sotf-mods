# Gardening, drinkable water and the cooking pot

Read when: you work with planters, seeds or the shovel, make water drinkable on your own structure, or change the cooking pot.

Sections: [Gardening](#gardening) · [Drinkable water on your own structure](#drinkable-water-on-your-own-structure) · [Cooking pot](#cooking-pot)

## Gardening

- Native planter: `StructureCraftingSystem.TryGetInstance(out sys)`, recipe `_id == 40` (PlanterFloor), `sys.PlaceStructureNode(...)` on the host. Each has one `GardenPlot`; players plant with `GardenPlot.TryAddItem(ItemInstance)`.
- Growth data `GardenPlot._validPlantData` (`_seedItemId`, `_timeToGrowGameDays`, `_harvestType`, `_grownPlantPrefab`). Fast-grow: `_growTimeSecondsRemaining = 0.5f`.
- Multiplayer: the host owns growth and syncs `_growTimeSecondsRemaining` every 5 s. A host calling `PlantSeed()` directly does not replicate; `TryAddItem` from a client does. `PickUp.Collect` runs on the harvesting player.
- `GardenPlot.Awake` and `Attached` both run in the same frame in multiplayer (only `Awake` in SP): guard by instance id.
- Seeds: 596 Aloe, 597 Arrowleaf, 598 Blackberry, 599 Blueberry, 600 Devil's club, 601 Fireweed, 602 Guarana, 603 Horsetail, 604 Salmonberry, 605 Chicory, 606 Yarrow, 724 Twinberry, 725 Snowberry; mushrooms 397–400. Winter pauses growth on every planter.
- Shovel: `ShovelAnimController.TryDig(...)` on click, `CreateTerrainDigHole(GameObject, ref Vector3, ref Quaternion)` on impact (prefix false cancels the hole). To count digs, postfix it with `ref Vector3 position` and keep only `__instance.transform.IsChildOf(LocalPlayer.Transform)`: it also runs for other players' shovels. In multiplayer a client sends the position to the host, which decides.

## Drinkable water on your own structure

- The prompts come from an `InteractableWaterNode`. Copy the rain catcher's (`RainCatcher._waterNode` on recipe 56's `_builtPrefab`); its `_statRecipe` (`Sons.Items.Core.StatRecipe`) is clean water, about +50 hydration per drink.
- **A copied node shows the prompts but does nothing on E**: lakes use one shared scene node (`DrinkableWaterNode(Clone)`) that `PlayerDrinkPondAction` moves around and listens to. On a copy `OnTakeEvent` and `OnUseEvent` are null, and a null event in that input callback can abort the game. Wire them yourself:

```csharp
var pond = LocalPlayer.Transform.GetComponentInChildren<TheForest.Player.Actions.PlayerDrinkPondAction>(true);
var refill = LocalPlayer.Transform.GetComponentInChildren<TheForest.Player.Actions.PlayerRefillContainerAction>(true);
node.OnTakeEvent = (Il2CppSystem.Action)new Action(() => pond.DrinkFrom(node));
node.OnUseEvent = (Il2CppSystem.Action)new Action(() => { if (node.HasValidContainerEquipped(out _)) refill.RefillContainer(node, false); });
```

  With a pot or flask in hand, E fires `OnTakeEvent`, not `OnUseEvent`: in the take handler, refill instead of drinking when `node.HasValidContainerEquipped(out _)`. On a raised node (a structure, not a lake) the pot fill animation (`PlayerACookingPotFillWithWaterHigh`) can loop forever without filling; ~2.2 s after `RefillContainer`, call `refill.CompleteRefill()` if `refill._refillInProgress` is still true.
- **Never Harmony-patch `InteractableWaterNode.OnTakeAction` / `OnUseAction`.** The native detour crashes the game (breakpoint exception in GameAssembly) when other nodes run them, e.g. the one a cooking pot on a fire carries. Every node listens for the keys wherever the player is, so to keep a copied node from answering far away, switch its GameObject on only while a player is within a few metres (checked a few times a second, not every frame). When copying a lake node, take the root `DrinkableWaterNode(Clone)` (no parent), not the pot-on-fire ones under `FireElement`.

  Add your own cooldown (~2.5 s): the events fire again while the animation plays. Hide the node (`TrySetActive(false)`) when there is no water left.
- Water surface: `RainCatcher._liquidSurfaceModel` (a `Cylinder` mesh, shader `Sons/Water/Streams 10 2020 HLSL SSR`, with refraction and SSR). Over a dark bottom it reads as brown mud. For deep, clear water use a `new Material(src)` with `_UnderwaterFogColor` (0.015, 0.03, 0.03), `_UnderwaterFogDensity` 4, `_DeepWaterTint` (0, 0.02, 0.03), `_Smoothness` 0.98, `_Specular` 0.8 grey, `_NormalMaxStrength` 1, `_NormalMinStrength` 0.3: it turns dark and reflects the sky.
- Testing hydration: dev saves with `godmode on` refill vitals by themselves. Call `DebugConsole.Instance._godmode("off")` and `LocalPlayer.Vitals.SetHydration(30)` before checking that a drink works.

## Cooking pot

Item 517, `CookingPotController`:
- `OnActivated` is not called on equip; `UpdateStewVisuals()` and `ModuleRefreshed` are. Cache the held instance in an `UpdateStewVisuals` postfix filtered with `transform.IsChildOf(LocalPlayer.Transform)`.
- Liquid: `_module` (`Sons.Inventory.VolumeContainerItemInstanceModule`: `CurrentVolume`, `MaxVolume`, `SetContents(float, StatRecipe)`, `SetContentsFromFactor`, `Empty(float)`), `_fullVolumeHeight` 0.15 / `_emptyVolumeHeight` 0 in pot space.
- Left click doesn't reliably reach `OnTryDrink`; read `PrimaryAction.IsPressed()` while your pot is held and prefix `OnTryDrink`, `PlayerRefillContainerAction.RefillContainer` and `OnDumpOut` to replace them. Call `OnDumpOut(new InputAction.CallbackContext())`, not `default`.
- Native dump: `_playerAnimator.SetBool("EmptyItem", true)` + `FpCharacter.SetIsInMidAction(true)`; the clip lasts ~2.46 s and resets itself. Vanilla empties the pot ~2.1 s in.
- That animation plays `event:/SotF Events/player sounds/Cooking/cooking_Pot_WaterEmpty` (~2.5 s) by itself. If you reuse it to dump something that isn't water, stop the new instances of that event (see [Sound](sound-vfx.md#sound)).
- What's in the pot: `_module.Recipe` (`StatRecipe`, null when empty). Water is `CleanWater` or `DirtyWaterStatRecipe` (check `Recipe.name`).
- `OnDumpOut` fires on the button press. To tell a tap from a hold, start a coroutine there that waits ~0.25–0.3 s while `SecondaryAction.IsPressed()`.
