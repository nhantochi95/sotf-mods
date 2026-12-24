# Player, inventory and items

Read when: you read or change the player (position, vitals, camera), add or remove inventory items, or register a new item with its inventory model, held prefab and pickup.

Sections: [Player](#player) · [Inventory](#inventory) · [Items](#items)

## Player

`TheForest.Utils.LocalPlayer` (static, in `Sons.dll`; it is **not** in the `Sons` namespace):

| Member | Notes |
|---|---|
| `IsInWorld` | `CurrentView == World`. False in inventory, book, menus, cutscenes, death |
| `IsInInventory`, `IsInMidAction`, `CurrentView` | |
| `Transform`, `GameObject`, `MainCamTr`, `Animator` | |
| `Inventory` | `TheForest.Items.Inventory.PlayerInventory` |
| `Vitals` | `SetHealth(f)`, `SetStamina(f)`, `SetFullHealth()`, `SetFullness(...)`, `SetHydration(...)` |
| `FpCharacter` | `SetWalkSpeed(f)`, `SetRunSpeed(f)`, `SetSuperJump(f)`, `SetIsInMidAction(bool)` |
| `RobbyInteraction` | the player's tactipad (`PlayerRobbyInteraction`) |
| `Stats.IsRecoveringFromAction` | true for a moment on **every melee swing**, not only while getting up after a knockdown. Never read it alone as "the player is down"; count it only while the player was already down |
| static `TeleportTo(Vector3[, Quaternion])`, `SetLookRotation(...)`, `SetMenuLock(bool enable, bool pauseGame)` | signatures verified; behavior of `TeleportTo` not tested |

- Simple teleport: `LocalPlayer.Transform.position = pos`. Into caves/bunkers use `TheForest.DebugConsole.Instance._gotoCoords("x y z")`: it loads the interior; a direct position change leaves you outside the cave streaming.
- The camera is driven by `SimpleMouseRotator` components on the body (yaw) and camera (pitch). `MainCamTr.LookAt` gets overwritten. See [09-testing](../09-testing.md#aiming-the-camera).
- Console helpers from code: `DebugConsole.Instance._godmode("on")`, `._setTimeOfDay("...")`, `._freecamera("on")`.
- Loading a save puts the player where the save was made.
- Skip vanilla animations by editing data *(from Toni Macaroni's mods, not tested in game)*: the first-look animation on pickup is `ItemData._hasFirstLook` (set false on `ItemDatabaseManager.Items`); eating and drinking: prefix `PlayerConsumeItemAction.ConsumeItem(ItemInstance itemInstance, ref bool shouldPlayConsumeAnimation)` and set the ref to false; opening the inventory: prefix `InventoryCutscene.Play` and raise `_inventoryBagAnimator.speed`, `_layoutGroupsRolloutAnimator.speed` and `LocalPlayer.Animator.speed`. His patch never puts the player animator's speed back: restore it yourself ([Dynamic Hotbar](../examples/dynamic-hotbar.md#items) does). Crafting and building animations: [crafting-structures](crafting-structures.md#crafting). Keep the vanilla values to restore ([10](../10-quality-and-design.md#robustness)).

## Inventory

`PlayerInventory` (verified signatures):

```csharp
Open(); Close(bool forceClose);
AddItem(int id, int count, bool preventAutoEquip, bool wasCrafted, ItemInstance instance);
RemoveItem(int id, int count, bool allowOverflow, bool equipPrevious, bool removeFromQuickSelect, ItemInstance instance, bool instantDestroy);
Owns(int id, ...); AmountOf(int id, bool includeEquipped, bool checkNextSlot); HasRoomFor(int id, int count); GetMaxAmountOf(int id);
DropFakeItem(int id, int count); DropItemFromInventory(int id, out GameObject pickup);
TryEquip(int id, bool pickedUp, bool memorize, bool forceFirstLook); StashRightHandItem(bool, bool, bool); IsRightHandHolding(int id);
```

Common calls: `AddItem(id, n, true, false, null)`, `RemoveItem(id, n, false, false, false, null, false)`, `AmountOf(id, false, false)`.

- Owned items: `Inventory._itemInstanceManager._itemsMap` (keys = item ids). Items from other mods show up too.
- `AmountOf(id, includeEquipped: false, ...)` counts only what is not in your hands. Stones carried in the arms (640) count in `AmountOf` but are not in `_itemInstanceManager`.
- Inventory full: `DropFakeItem(id, n)` drops the overflow as a pickup.
- `DropItemFromInventory(id, out go)` **only spawns the pickup and never removes the item**. In single player / host, `go` is the new pickup; on a client it asks the host and returns `go = null`. Remove the item yourself (`_itemInstanceManager.RemoveItems(id, 1, false)`) when `go != null` or `BoltNetwork.isClient`, and only if the count did not change.
- `TryEquip` can return `false` and still equip, or fail right after other scripted equips: check `RightHandItem` instead of the return value.
- Put the held item away and back: `StashRightHandItem(false, false, true)`, remember `RightHandItem._itemID`, later `TryEquip(id, false, false, false)`.
- Eat or drink by id: `ItemHotkeyController._instance.DoConsumedItemHotkey(-1, id)`. Wear: `TriggerItemHotkeyFromInventory(-1, id)`.
- `_equipmentSlotsIds` is null during `OnGameStart`: guard before iterating.
- `InventoryLayoutItemGroup.OnInteractWithItem` throws unless the 3D mat is open.
- Spawn any item, including ones the game marks as not spawnable: set `itemData._canBeSpawned = true`, call `DebugConsole.Instance._spawnitem(id.ToString())`, put the flag back. Equip: `DebugConsole.Instance._equipitem(...)`. Equippable: `(itemData._type & Sons.Items.Core.Types.Equippable) != 0`. To list items on the title screen, call `ItemDatabaseManager.Initialize()` in `OnSdkInitialized` first *(from Toni Macaroni's mods, not tested in game)*.

Item data (`Sons.Items.Core.ItemDatabaseManager.ItemById(id)` → `ItemData`): `_id`, `_name` (internal, English), `_uiData` (`_title`, `_titlePlural`, `_description`, `_icon`, `_outlineIcon`, `_rightClick`), `_type` flags (`Sons.Items.Core.Types`: `Equippable`, `Droppable`, `CraftingMaterial`, `Craftable`...; write it fully qualified, `Types` is ambiguous), `_guiType`, `_equipmentSlot`, `_weaponType`, `_compatibleAmmo`, `_isVolumeContainer`, `_heldPrefab`, `_pickupPrefab`, `_propPrefab`.

## Items

### Register a new item

- Quick: `ItemTools.CreateAndRegisterItem(id, name, maxAmount, icon, description)` (clones Feather).
- Better: clone a similar item and change it:

```csharp
var item = Object.Instantiate(ItemDatabaseManager.ItemById(477));
item._id = MyId; item._name = "MyClub";
item._uiData._itemId = MyId; item._uiData._title = "My club"; item._uiData._translationKey = null; item._uiData._description = "...";
ItemTools.RegisterItem(item);
```

- **Register in `OnSdkInitialized` and again in `BeforeLoadSave`** (`IOnBeforeLoadSaveReceiver`). Registered only in `OnGameStart`/`OnGameActivated`, the item is dropped from the inventory on a cold start (it works after returning to the menu, which hides the bug).
- Pick an id range far from vanilla ids (vanilla is < 1000) and from other mods.

### Inventory model (the 3D mat)

- `new ItemTools.ItemBuilder(prefab, item).AddInventoryItem(localPos)` in `OnGameStart` (needs `LocalPlayer.Inventory`). It instantiates the prefab, so you can destroy yours afterwards. (Mind the GC bug in [03](../03-sdk-api.md#itemtools-sonssdkitemtools).)
- Meshes must be on layer `LayerMask.NameToLayer("Inventory")` (23) or the `InventoryCamera` doesn't draw them. Each mesh needs a `BoxCollider` for hover.
- Positions are local to `InventoryLayoutGroups`. Free, visible spot: left of the guitar, `x ≈ -2.45`, `z` 1.75 or 2.6. Gun cases open upwards and cover `z > 2.4` for `x` between -1 and 0.6.
- Cloning a vanilla group (`ItemTools.GetInventoryLayoutItemGroup(id)`): vanilla groups have `_startDisabled = true`. On the clone set `_itemId`, `_itemData`, `_startDisabled = false`, `SetActive(true)`, or it never appears. Instantiate while the source is inactive.
- The game toggles the group's `ItemRenderable` **child**, not the group root. Put your model under that child.
- In InWorld/Inventory groups the loaded model is a **sibling** of the `ItemRenderable`, not a child: scaling the renderable does nothing. Postfix `Endnight.Rendering.AssetReferenceRenderable.OnLoadDone`, `TryCast<ItemRenderable>()`, and edit the children of `transform.parent`. In held prefabs the model is a child.
- Renderables load asynchronously (Addressables): the mesh and colliders arrive frames later. Wait until a `Renderer` exists, or better, ask the renderable to call you back: `((AssetReferenceRenderable)renderable).OnRenderableLoaded((UnityAction<Transform>)(Action<Transform>)OnLoaded, false)` gives the loaded root (game method; per instance, no polling). If the renderable already loaded (`_instantiateAsyncOperationHandle.IsValid()`, `IsDone`, `Result != null`), use `Result.transform` at once; otherwise add a listener to `_onRenderableLoaded` *(from Toni Macaroni's mods, not tested in game)*. The listener lives on a vanilla renderable, which keeps it alive; don't hold the delegate only in an injected field ([05](../05-il2cpp-gotchas.md#injected-classes-classinjector)).
- Hide an item's own model but keep its held prefab: `AssetReferenceRenderable._scale = Vector3.zero` and `_applyScale = true` *(from Toni Macaroni's mods, not tested in game)*.
- `ItemRenderable` **overrides** `OnLoadDone`. If a postfix on the base `AssetReferenceRenderable.OnLoadDone` never fires for your renderable, patch `Sons.Items.Core.ItemRenderable.OnLoadDone` instead. The loaded model is `__instance._cachedLoadedObject` (wherever it sits in the hierarchy). Give your renderables a unique `name` to recognise them in the patch.
- Reusing another item's model: copy its group and keep its `_baseRenderable`; the model streams in like the original's. Parts you don't want (the wetsuit 499 comes with `FlippersLeftModel`/`FlippersRightModel`) are hidden with `forceRenderingOff` and their colliders disabled when they load.
- Recolouring on the mat: the inventory shader (`Sons/Gui/SheenModel`) **ignores `_BaseColor`** and reads only the albedo map. Copy the material and replace `_BaseColorMap`/`_MainTex` with a small generated texture (a 64×64 cloth with a faint weave and Perlin noise looks woven); the normal and mask maps keep the folds and seams.

### Held item

- Clone `_heldPrefab` under an inactive `DontDestroyOnLoad` parent, set `HeldItemIdentifier._itemId` and every `ItemRenderable._itemId`.
- Add `new InventoryProps.PropDefinition { _heldLocator = <the base item's>, _itemId = MyId }` to `LocalPlayer.Inventory.InventoryProps._propDefinitions`, or equipping throws in `GetPropDefinitionForItem`.
- **Remote players** use their own `InventoryProps`: do the same in a prefix on `CoopPlayerRemoteSetup.AddHeldItem`, or other players see nothing in your hands.
- Composed models (several vanilla parts): instantiate the parts' `ItemRenderable` **under an inactive parent**, set `_itemId`, `_createRenderableAsChild = true`, `_applyLayerToRoot/_applyLayerToChildren`, `_useSheenMaterial`, then `SetParent(model, false)`. Instantiated active, the part loads with prefab values at its native pose.
- Add behaviour to a held item without cloning it: add your component to `ItemTools.GetHeldPrefab(id)` once ([08](../08-performance.md#pattern-change-the-prefab-not-every-instance)). Inside it, wait for the renderable (above) before reading the item's controller (`GetComponentInChildren<BowWeaponController>(true)`, `RopeGunController`, `FlashlightController`).
- Borrow a weapon's aim preview: copy `RangedWeapon._impactTargetPrefab` and `_trajectoryPathPrefab` from item 474's held prefab onto another ranged weapon (bows 443 and 360), set `_trajectoryOffsetData._positionOffsetDown`, and call `RangedWeapon.ShowImpactLocation(bool)` while `BowWeaponController._isCharging` *(from Toni Macaroni's mods, not tested in game)*.
- Club held prefab layout: root `HeldItemIdentifier` + `ClubWeaponController`; `collide` (`weaponInfo`, Rigidbody, colliders), `LowerColliders`, `ImpactPoint` (move it to your tip), `Renderable`.
- Block the melee swing for your held item: prefix `GenericMeleeWeaponController.AttackButtonDown/AttackHeld/CanStartAttack` and compare `HeldItemIdentifier._itemId`.
- Ground "smash": `ShouldGroundAttack()` runs on click and **every frame during a held swing** (cache in a postfix). If it stays true the combo repeats 4 times from one click: gate with `DoingGroundAttack() && !IsAttackHeld()`. The hit lands ~0.55–0.6 s after `DoGroundAttack()`.
- Mesh sizes (local X×Y×Z m): Rock 393 0.22×0.11×0.23, Stone 640 0.63×0.29×0.44, Rope 403 0.63×0.07×0.13, Stick 392 0.05×0.06×0.71 (along Z), Bone 405 0.11×0.08×0.59. Held frame: +Y up the handle, +Z the striking face.

### Pickup

- `new ItemTools.ItemBuilder(model, item).SetupPickup(model)` clones the DeerHide pickup. The clone stays active in the scene: deactivate it and `DontDestroyOnLoad` it.
- The pickup prefab has a `BoltEntity` (`CoopDynamicPickUp`): in multiplayer a cloned pickup needs its own registered prefab id ([07](../07-multiplayer.md#custom-bolt-prefabs)).
- Plural in the HUD: `item._uiData._titlePlural` + `LocalizationTools.ItemsTable.AddEntry($"I_{id}_PLURAL", text)`; without an entry the game appends "s". The published mods also set `I_{id}` (title) and `I_{id}_DESC` (description) in the same table for translated names.
- Collect from code: `PickUp.Collect()` (runs on the player who picks up). Pickup sound: `GetPickupPrefab(id).GetComponent<PickUp>()._onPickupAudioEvent`.
- Show a vanilla model without a new item: `ItemTools.GetPickupPrefab(id).GetComponent<PickUp>()._itemRenderable`, instantiate under your root, remove its colliders.
