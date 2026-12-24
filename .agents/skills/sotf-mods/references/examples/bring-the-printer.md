# Bring the Printer

Break a bunker 3D printer for parts, take its laptop, and rebuild a working 3D printer at your base from the blueprint book, wired to a solar panel.

**Repo** [ChoqueCastroLD/bringtheprinter](https://github.com/ChoqueCastroLD/bringtheprinter) · **Version** 1.4.7 · **Multiplayer** every player needs it. Host-authoritative: the host spawns devices, decides breaks and respawns and owns the save; clients send requests.

## Contents

[Files](#files) · [Custom blueprint structures](#custom-blueprint-structures) · [Custom items](#custom-items) · [Reusing game prefabs/models](#reusing-game-prefabsmodels) · [Bolt networked entities](#bolt-networked-entities) · [Power/electricity](#powerelectricity) · [3D printer station](#3d-printer-station) · [Harmony patches](#harmony-patches) · [Networking](#networking) · [Saving](#saving) · [Localization](#localization) · [Performance](#performance) · [Multiplayer edge cases](#multiplayer-edge-cases) · [Notable gotchas solved](#notable-gotchas-solved) · [Debug commands](#debug-commands) · [Book page image generator](#book-page-image-generator) · [Reusable lessons](#reusable-lessons)

## Files

- [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs): `SonsMod` entry point. Holds the lifecycle hooks (`OnSdkInitialized`, `OnBeforeLoadSave`, `OnGameActivated`, `OnGameStart`), the `ICustomSaveable` glue, packet registration, the `GlobalEvents.OnUpdate` tick and the debug commands.
- [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs): custom blueprint structures. Holds the recipes, the ingredient meshes, the book page, the built prefab cloned from the Leg Lamp, the crafting-node fix-ups, the SDK GC pin and save/restore of unfinished blueprints.
- [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs): everything else. Items, pickups, inventory models, Bolt prefab registration, bunker station break and respawn, rebuilt devices, power and wiring, laptop linking, focus, packets, save data and all Harmony patches.
- [`tools/book_page.py`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/tools/book_page.py): Pillow script that draws the blueprint book page texture.
- `Resources/*.png`: embedded `BookPage.png` (book page) plus `PrinterIcon.png` and `LaptopIcon.png` (item icons).
- [`BringThePrinter.csproj`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.csproj): net6 project. References the RedLoader, SonsSdk, Il2Cpp and game assemblies (including `bolt`, `udpkit`, `Sons.Electricity`, `FMOD.Unity`), sets a `GameDir` property and embeds `Resources\*.png`.
- [`Directory.Build.targets`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Directory.Build.targets): copies the build into the game's `Mods` folder and creates the Release zip.
- [`manifest.json`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/manifest.json): RedLoader manifest (id `BringThePrinter`, version 1.4.7, `loaderVersion` 0.8.6, platform `Universal`).
- [`README.md`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/README.md): player guide, recipe table, multiplayer notes, console commands and build instructions.

## Custom blueprint structures

| Technique | Where | How it works |
|---|---|---|
| **Custom blueprint structures:** a recipe whose ingredients are the model's meshes | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Registration` | Builds a new GameObject from a mesh copy of the device (`Printers.Model`) and adds a `StructureCraftingNodeIngredient` to each `MeshRenderer`, with mesh `Body` first so it takes the Parts item, then 416×2, 418×4 and 419×2. After `OnValidate()` it sets `_itemId` and `_requiresAllPreviousIngredients = true`, marks the prefab `DontDestroyOnLoad().HideAndDontSave()` and wraps it in `new ScrewStructureRegistration(prefab, recipeId, name)`; the whole laptop model is one ingredient. |
| SDK registration, recipe lookup and a two-recipe book page | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Register`, `Blueprint.Recipe` | Calls `CustomBlueprintManager.SetupObjectAsCraftingNode(reg)` once per game session, finds each `StructureRecipe` by `_id` in `CustomBlueprintManager.GetProcessedRecipes()` and sets `_alignToSurface = false` so the ghost does not turn red on slopes. `CustomBlueprintManager.CreateBookPage(printerRecipe, laptopRecipe, texture)` is called only if no page in `ItemTools.GetHeldPrefab(ItemTools.Identifiers.BlueprintBook).GetComponent<BlueprintBookController>()._pages._pages` already has our `_topRecipe`. |
| Ghost / crafting node fix-up | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.OnNodeCreated` | Subscribed through `CustomBlueprintManager.OnCraftingNodeCreated`, it adds a `StructureGhostSwapper` to every `MeshRenderer` and calls `.Enable(false)`, so each part shows the blueprint look until it is added. It also resizes the node's `BoxCollider` to the combined renderer bounds and moves `StructureInteractionObjects/UiLocator` to the box center, so the add-ingredient prompt sits on the object. |
| SDK GC crash pin | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Pin` | Adds `UnityUtils.PrefabComponentEnabler.ComponentsToEnable.Get()` to a static `List<Il2CppSystem.Object> Kept` for `_builtPrefab`, `_structureNodePrefab` and every node created. The SDK's injected component holds that list where the IL2CPP GC cannot see it, so without the managed reference a later placement crashes the game natively. |
| Built structure cloned from a vanilla lamp | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Built` | Calls `EntityManager.UnregisterPrefab` on the SDK's built prefab, then instantiates Leg Lamp (recipe 85, found with `StructureCraftingSystem.TryGetInstance` and `_recipeDatabase.TryGetRecipeById`) under the inactive holder. It destroys `Renderables`, `Collision`, `DeviceSwitch`, `StructureDynamicParentColliderLodCallbacks` and the colliders, then sets `ElectricDeviceScrewStructure._recipe`, a `BoxCollider` from `Printers.LocalBounds`, a corner `WireHookPoint`, `ScrewStructureDestruction` HP ×0.45 (laptop 1 HP) with `_impactParticleType = HitStone`, and a new Bolt id; it skips all this if `_builtPrefab` already has `ElectricDeviceScrewStructure`. |

## Custom items

| Technique | Where | How it works |
|---|---|---|
| **Custom items:** parts, laptop and embedded icons | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.RegisterItem`, `Printers.Texture`; [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs) `BringThePrinter.OnBeforeLoadSave` | `ItemTools.CreateAndRegisterItem(id, name, 10, icon, description)` registers ids 7390 and 7391, guarded by `ItemDatabaseManager._instance` and `ItemTools.IsItemRegistered`. It then sets `_uiData._outlineIcon` and `_titlePlural` and clears `Types.CraftingMaterial`; icons are loaded with `AssetLoaders.LoadTextureFromAssembly(asm, "Resources.X.png")` plus `HideFlags.HideAndDontSave`, and items are registered in `OnSdkInitialized` and again in `IOnBeforeLoadSaveReceiver.OnBeforeLoadSave` so they exist before a cold-started save restores the inventory. |
| Networked world pickup | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Pickup`, `Printers.SpawnPickup` | Puts the copied model on the layer of the DeerHide pickup's `Sons.Gameplay.PickUp._itemRenderable` and runs `new ItemTools.ItemBuilder(model, ItemDatabaseManager.ItemById(id)).SetupPickup(model)`. The result is renamed (a name check makes this idempotent), parented to the holder and registered as Bolt prefab 7390745/7390746; `SpawnPickup` raycasts down to the ground and spawns it with a random yaw. |
| Inventory mat model and event pin | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.AddInventoryModel`, `Printers.Models` | `ItemBuilder.AddInventoryItem(position)` takes a model on layer `Inventory` with one `BoxCollider` per renderer so it can be clicked on the mat, and the laptop's `ItemTools.GetInventoryLayoutItemGroup(id)` is rotated 180°. Each `Endnight.Rendering.AssetReferenceRenderable` gets new `__onRenderableLoaded_k__BackingField` and `__onRenderableUnloaded_k__BackingField` events kept in the static `Pinned` list, which works around the SDK 0.8.6 GC crash when the inventory opens. |

## Reusing game prefabs/models

| Technique | Where | How it works |
|---|---|---|
| **Reusing game prefabs/models:** mesh-only copy and local bounds | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Model`, `Printers.LocalBounds` | `Model` rebuilds any source as bare `MeshFilter`/`MeshRenderer` children (shared mesh and materials, pose relative to the source root, a chosen layer), skipping meshes named `Broken` and duplicates; it feeds the blueprint, pickup and inventory models. `LocalBounds` transforms the 8 corners of each `sharedMesh.bounds` into root space to size colliders and place the wire hook. |

## Bolt networked entities

| Technique | Where | How it works |
|---|---|---|
| **Bolt networked entities:** register cloned game prefabs, spawn and destroy | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Holder`, `Printers.Device`, `Printers.Network`, `Printers.Spawn`, `Printers.Destroy` | Bunker `Resin3dPrinter`/`Resin3dPrinterLaptop` clones go under an inactive `DontDestroyOnLoad` holder, and `Network` gets or adds a `BoltEntity`, sets `_prefabId`, `_sceneGuid = ""` and, for stateful devices, `_serializerGuid = BoltFactories.Resin3dPrinterState` with `_queryOptionIEntityBehaviour = QueryOptions.GetComponentsInChildren`, then calls `EntityManager.RegisterPrefab`. `Spawn` uses `BoltNetwork.Instantiate` when `BoltNetwork.isRunning` (otherwise `Object.Instantiate`) plus `SetActive(true)`, and `Destroy` calls `BoltNetwork.Destroy` only if `entity.isAttached`; ids 7390741–7390746 cover built structures, devices and pickups. |
| Prefab registration while a client is still loading | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.FindPatch.Prefix`, `Printers.Activate`, `Printers.PrefabTemplate` | A prefix on `Bolt.PrefabDatabase.Find(PrefabId)` runs `Activate()` when the id falls in the mod's range (`PrinterRecipeId - 1`, the SDK node id, up to `LaptopPickup`) and nothing is registered yet. With no bunker loaded, `Activate` builds the prefabs from the non-scene `Resin3dPrinter`/`Resin3dPrinterLaptop` prefabs that carry a `BoltEntity` (`Resources.FindObjectsOfTypeAll` with `!scene.IsValid()`); otherwise Bolt drops the joining client. |
| Never `SetActive(false)` scene Bolt entities | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Show`, `Printers.Enable`, `Printers.Active` | Bunker devices are Bolt entities with `_detachOnDisable`, so a broken one is hidden instead: `Renderer.forceRenderingOff` is set and enabled `Collider`, `Canvas` and `Light` components are turned off and stored in `Hidden`, keyed by `gameObject.Pointer`. `Enable` uses `TryCast<Collider>()`/`TryCast<Behaviour>()` because `Collider` is not a `Behaviour`. |

## Power/electricity

| Technique | Where | How it works |
|---|---|---|
| **Power/electricity:** electric device through lamp components | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Built`; [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Track` | The lamp clone keeps `ElectricLight` (with `_lights` and `_lightRenderers` cleared and `_powerDrain` 20 printer / 5 laptop), `PowerFlowIndicator` and `ElectricDevicePoweredOff` (lists emptied), so the wire tool, solar panels and batteries treat it like a lamp. `Track` forces `structure._device.ToggleState(true)` (there is no switch) and fills any null `ElectricLight._materialPropertyBlock`. |
| Power state drives the device | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Power`, `Printers.Built.Powered` | Every 0.25 s it reads `PowerFlowIndicator._hasPower && !_isOverloaded`; when that changes it calls `GrabExit`, toggles the device's `Canvas`es, trigger colliders and `Light`s and plays an FMOD on/off sound. The host pauses and resumes a running job with `Resin3dPrinter.PausePrint()`/`ResumePrint()` and tracks `Held` so a print the player paused is not resumed. |
| Wire-graph walk | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Wired`, `Printers.Connect` | A BFS over `Wire._connectedWires` (`TryCast<Wire>()`, visited set by `Pointer`) never passes through another `ElectricDevice` or `PowerSource`, so a laptop links only printers wired straight to it, sorted by x and z. Two powered laptops wired together or sharing a printer are marked `Jammed` and lose their links; this runs once per second. |

## 3D printer station

| Technique | Where | How it works |
|---|---|---|
| **3D printer station:** breakable bunker devices and respawn | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Breakable`, `Printers.Hit`, `Printers.Break`, `Printers.DropLaptop`, `Printers.Distance` | Gets or adds a `DamageNode` on the first non-trigger collider (`_autoFindCollider = false`, `SetUseBreak(true)`, `SetBreakAmount(36 or 1)`, `RepairBreak()`) and hooks `RegisterImpactCallback`/`RegisterBreakCallback` with explicit `(Action<IImpactSender, IImpactData>)` casts; hits play `FMOD_StudioSystem.PlayOneShot` and `ImpactEffectManager.SpawnSurfaceImpactObject(ParticleType.Sparks, ...)`. A break hides the device and drops a pickup, the laptop refuses (`RepairBreak`) while `IsPrinting`, and both respawn once the nearest player in `PlayerTracker.Instance.AllPlayers` is more than 60 m away. |
| Real game device on an invisible structure | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Track`, `Printers.Attach`, `Printers.Adopt`, `Printers.Prune` | The host spawns the networked device clone at the structure's pose, gives the printer a unique `_printerName` (`BringThePrinter_x_y_z`), clears the inherited `_connectedLaptop`/`_connectedPrinter`, restores saved state and calls `UpdateUI(true)`. Clients `Adopt` network-spawned devices by position (under 0.1 m), and `Prune` drops entries whose structure is gone and destroys the device on the host. |
| Laptop-to-printer link, cycling and print-all | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Select`, `Printers.Cycle`, `Printers.PrintAllPatch.Postfix` | `Select` sets `Resin3dPrinterLaptop._connectedPrinter` and `Resin3dPrinter._connectedLaptop` and resets `_networkPrinterSet`/`_networkPrinterLaptopSet = false`, so the game's own printer sync re-sends the link; R (`InputSystem.InputMapping.@default.Reload.WasPerformedThisFrame()`) cycles printers and shows `HudGui._instance.DisplayGeneralMessage`. A postfix on `Resin3dPrinterLaptop.StartPrint` (and `OnStart3dPrintJob`) calls `StartPrint(false)` on every free linked printer with `CurrentResinVolume >= job.RequiredResin`, behind a `_busy` re-entrancy flag, then restores the original selection. |
| Manual focus/grab | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Focus`, `Printers.Looked`, `Printers.Hits` | `Physics.RaycastAll` from `LocalPlayer.MainCamTr` (2.5 m, `QueryTriggerInteraction.Collide`, skipping the player and stopping at the first solid hit) leads to `GrabEnter()`/`GrabExit()` on the device itself. A hit on the structure's enclosing `BoxCollider` counts as the device, and an unpowered device returns nothing, so it cannot be used without power. |

## Harmony patches

| Technique | Where | How it works |
|---|---|---|
| **Harmony patches** on game classes | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `LoadPatch`, `DestroyPatch`, `HitPatch`, `GridSoundPatch`, `StartPatch`, `PrinterSeenPatch`, `LaptopSeenPatch` | With `HarmonyPatchAll = true` in the mod constructor, a prefix on `ScrewStructureManager.Sons_Save_ISaveGameSerializer_Sons_Crafting_Structures_ScrewStructureManager_ScrewStructuresData__OnDeserialize` (patched by string name) runs `Activate`, a prefix on `ScrewStructureDestruction.DestroyStructure` drops the item and destroys the device on the host, and a postfix on `ScrewStructureDestruction.IImpactReceiver_OnImpact` plays sparks. A prefix on `PowerGrid.StartPowerUpOrDownEvent` returns false for our devices, a postfix on `ElectricDeviceScrewStructure.Start` calls `Track`, and postfixes on `Resin3dPrinter`/`Resin3dPrinterLaptop` `.Start`, `.Attached` and `.SetupPrinterFromNetwork` record devices as they appear. |

## Networking

| Technique | Where | How it works |
|---|---|---|
| **Networking:** custom packets | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Sync`, `Printers.Switch`; [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs) `BringThePrinter.Setup` | Both subclass `SonsSdk.Networking.Packets.NetEvent` with a string `Id`, build with `NewPacket(size, GlobalTargets.OnlyServer / Everyone)`, write with `UdpPacket.WriteFloat/WriteInt/WriteBool`, branch on `BoltNetwork.isServer` in `Read(UdpPacket, BoltConnection)`, and are registered with `Packets.Register`. `Sync` carries a client request (0 = send state, 1 = break printer, 2 = take laptop) or the host's station list; `Switch` forwards a client's R press. |
| Host-authoritative bunker state | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Broken`, `Printers.Requested`, `Printers.Broadcast`, `Printers.Apply`, `Printers.StationAt` | A client's break callback undoes the break locally with `RepairBreak()` and sends a request; the host breaks the device, spawns the pickup and broadcasts `(printer position, printerOn, laptopOn)` only when a string key of that state changes. Stations are matched by printer position (under 1 m) because the clients' network copies share one `SerializedName`; clients keep the last state in `_remote` and re-apply it to copies that appear later, and a joining client sends kind 0 to force a resend. |

## Saving

| Technique | Where | How it works |
|---|---|---|
| **Saving:** custom world save | [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs) `BringThePrinter.Save/Load`; [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Store`, `Printers.Restore`, `Printers.RestoreBuilt` | `ICustomSaveable<Printers.Data>` with `IncludeInPlayerSave => false` (the host's world save), registered with `SonsSaveTools.Register(this)`, stores each printer's `CurrentResinVolume`, `_timeInCurrentPrintJob`, `IsPrinting`, `HasCompletedPrintsOnTheBed` and `_printedItemBlueprint.Id`, plus dropped items. On load it finds the `PrintedItemBlueprint` by `Id`, calls `LoadBlueprint` and `StartPrint(time)` (a finished job uses `TotalPrintTime`) and then `RefillResin(0, true)` on the host to sync; `RestoreBuilt` respawns any saved structure the game's own save did not restore. |
| Unfinished blueprints | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Save`, `Blueprint.Nodes`, `Blueprint.RestoreRoutine` | Only at save time, it collects our placed `StructureCraftingNode`s (`Resources.FindObjectsOfTypeAll` filtered to real scenes, not `DontDestroyOnLoad`) with position, yaw and `CountAddedIngredients()`. Restore calls `StructureCraftingSystem.PlaceStructureNode(recipe, pos, rot)`, waits one frame and then calls `SetAddedIngredients(added, true)`, skipping nodes already within 0.05 m. |

## Localization

| Technique | Where | How it works |
|---|---|---|
| **Localization:** book page title and blueprint names | [`Blueprint.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Blueprint.cs) `Blueprint.Register`; [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Pickup` | `LocalizationTools.ItemsTable.AddEntry("BLUEPRINT_PAGE_3D_PRINTER", "3D Printer")` plus setting the new page's `_pageTitleLocalizationId` gives the page its title, and every recipe with a non-empty `_localizationId` gets an entry so the book shows "3D Printer" and "Printer Laptop" instead of keys. Pickups add `I_{id}_PLURAL` entries. |

## Performance

| Technique | Where | How it works |
|---|---|---|
| **Performance:** hooks instead of scene scans, throttled tick | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Seen`, `Printers.Tick`, `Printers.Update`, `Printers.Near`; [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs) `BringThePrinter.Tick` | The `*SeenPatch` postfixes fill `KnownPrinters`/`KnownLaptops` (deduplicated by `Pointer`) and set a `_dirty` flag, so `Resources.FindObjectsOfTypeAll<Resin3dPrinter>` runs only once, in `Activate` (about 150 ms with the game's roughly 2M objects). One `GlobalEvents.OnUpdate` handler updates state every 0.25 s, runs wire walks, station refresh and respawn every 1 s, raycasts per frame only while `Near()` (squared distance) is true, and logs each distinct exception message once. |

## Multiplayer edge cases

| Technique | Where | How it works |
|---|---|---|
| **Multiplayer edge cases** and dedicated server | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.RefreshStations`, `Printers.Models`, `Printers.Idle`, `Printers.Init` | On clients, bunker printers arrive or get replaced as network copies after `Activate`, so `RefreshStations` adds new ones, drops destroyed ones and re-applies `_remote`, and `Models` builds inventory models from a station that still exists. On a dedicated server (`LoaderEnvironment.IsDedicatedServer`) the tick runs without `LocalPlayer`, skips inventory models, and `Idle` enables each `Resin3dPrinter`/`Resin3dPrinterLaptop` only while it has a linked partner. |

## Notable gotchas solved

| Technique | Where | How it works |
|---|---|---|
| **Notable gotchas solved** | [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.Dedupe`, `Printers.Sound`, `Printers.Clear` | Other mods that add printable items in `Laptop.Start` add them again to clones of a laptop whose `Start` already ran, so `Dedupe` removes duplicate ids and destroyed entries from `_availableBlueprints` and clamps `_currentBlueprintIndex`. The `Electrical_Pulse` FMOD one-shot is cut after 1.5 s with `EventInstance.stop(STOP_MODE.ALLOWFADEOUT)`, and all static state is reset on `SdkEvents.OnSonsSceneInitialized` when the scene is `ESonsScene.Title`. |

## Debug commands

| Technique | Where | How it works |
|---|---|---|
| **Debug commands** | [`BringThePrinter.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/BringThePrinter.cs) `BringThePrinter.SpawnPrinter`, `BringThePrinter.BreakPrinter`; [`Printers.cs`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/Printers.cs) `Printers.SpawnDebug`, `Printers.BreakDebug` | `[DebugCommand("spawnprinter")]` and `[DebugCommand("breakprinter")]` sit on static `(string args)` methods of the mod class. Spawn places both built prefabs at `SonsTools.GetPositionInFrontOfPlayer(2f, 0f)` (host or single player only), and break raycasts the bunker station in view and calls `DamageNode.ForceBreak()`. |

## Book page image generator

| Technique | Where | How it works |
|---|---|---|
| **Book page image generator** | [`tools/book_page.py`](https://github.com/ChoqueCastroLD/bringtheprinter/blob/main/tools/book_page.py) `printer`, `laptop`, `tinted` | The Pillow script runs as `book_page.py <base page png> <out png> <icons dir>`: it paints over a base page and draws the printer and laptop as flat vector art at 4× supersampling, with ink outlines and a blurred shadow, then downscales with LANCZOS. `tinted()` turns the game's `icon416/418/419.png` into flat-colored silhouettes with an ink border (flood fill from outside, then `MaxFilter` dilation) and writes the `x1/x2/x4/x2` counts; the output is embedded as `Resources/BookPage.png`. |

## Reusable lessons

- **Hidden vanilla structure, real game device on top:** clone a vanilla structure that already does what you need (the Leg Lamp gives wiring, power, destruction and saving), strip its visuals, and spawn the real game object (`Resin3dPrinter`) as a networked Bolt entity at its pose. You get the game's UI, logic and state sync for free.
- **Bolt prefabs from game prefabs:** clone under an inactive `DontDestroyOnLoad` holder, set `_prefabId`, `_sceneGuid` and `_serializerGuid`, call `EntityManager.RegisterPrefab`, and add a `PrefabDatabase.Find` prefix. That way registration happens before a joining client asks for your ids.
- **Keep SDK-injected references alive in static lists** (`PrefabComponentEnabler.ComponentsToEnable`, the `CustomItemRenderable` UnityEvents). Never `SetActive(false)` a scene Bolt entity; hide its renderers, colliders, canvases and lights instead.
- **Find objects with Harmony postfixes** on `Start`/`Attached`/`SetupPrinterFromNetwork` into cached lists, scan the scene at most once, throttle the tick (0.25 s / 1 s), and raycast every frame only when the player is near a target.
- **Host-authoritative packets keyed by world position:** the client undoes its local effect and sends a request kind, and the host applies it and broadcasts state only when it changes. Reuse the game's own sync by resetting its "already sent" flags (`_networkPrinterSet = false`) instead of writing your own.
