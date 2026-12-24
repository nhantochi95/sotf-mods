# Quick Inventory

A fast 2D replacement for the inventory key: a bag grid with painted icons, category filters, type-to-search and tooltips, plus a 2D crafting cloth that crafts from the game's own recipes.

**Repo** [ChoqueCastroLD/sotf-quick-inventory](https://github.com/ChoqueCastroLD/sotf-quick-inventory) · **Version** 1.0.5 · **Multiplayer** client-side only. Each player can use it alone; it has no network code of its own.

## Contents

[Files](#files) · [Lifecycle](#lifecycle) · [UI](#ui) · [Assets](#assets) · [Inventory](#inventory) · [Crafting](#crafting) · [Actions](#actions) · [Harmony](#harmony) · [Input](#input) · [Localization](#localization) · [Feedback](#feedback) · [Performance](#performance) · [Multiplayer](#multiplayer) · [Reusable lessons](#reusable-lessons)

## Files

- [`QuickInventory.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/QuickInventory.cs): the `SonsMod` entry point (Harmony auto-patching, scene and game-start hooks), the `Safe` error wrapper, and the Harmony prefix on `PlayerInventory.ToggleInventoryCallback`.
- [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs): the window. Builds the canvas, the bag grid with pooled slots, category filters and sections, search and tooltips, handles keyboard, cursor and input-lock, and runs open/close.
- [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs): the crafting cloth. Holds virtual piles, ghost ingredients, the result plate, the recipe book and drag and drop.
- [`Craft.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Craft.cs): the `Recipe` model, a cache of the game's recipe database, and craft execution with rollback.
- [`Actions.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Actions.cs): left, right and middle-click item actions, sent through the game's equip, hotkey and drop code.
- [`Icons.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Icons.cs): loads the embedded icon atlas and looks up item id → UV rect, falling back to the game's own icon.
- [`Skin.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Skin.cs): the color palette and sprites/textures generated in code (rounded 9-slice, stitch, weave, cog, glow, lens, cross).
- [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Fx.cs): tweens, springs, glides, shake, a pool of flying icons, and FMOD UI sounds.
- [`Lang.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Lang.cs): UI strings for 16 languages and locale detection.
- [`Assets/icons.txt`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Assets/icons.txt): the atlas index. Line 1 is the cell size (128), then one `itemId cellIndex` line per item. The image itself is `Assets/icons.png`.
- [`QuickInventory.csproj`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/QuickInventory.csproj): net6 project referencing the `_RedLoader` assemblies. It embeds `icons.png`/`icons.txt` as `EmbeddedResource` and sets defaults for `GameDir` and `SolutionDir`, so a csproj-only Release build still writes `ReleaseBuild/`.
- [`Directory.Build.targets`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Directory.Build.targets): copies the DLL and manifest to `Mods` after build (skip with `DisableCopyToGame`). A Release build also writes an install zip.
- [`manifest.json`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/manifest.json): RedLoader manifest (id `QuickInventory`, version 1.0.1, loaderVersion 0.8.6, type Mod).
- [`README.md`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/README.md): player guide covering controls, features, languages, compatibility, performance, multiplayer and build steps.

## Lifecycle

| Technique | Where | How it works |
|---|---|---|
| **Lifecycle**: build early, reset on scene load, log safely | [`QuickInventory.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/QuickInventory.cs) `QuickInventory` ctor, `OnSdkInitialized`, `OnGameStart`, `Safe` | The constructor sets `HarmonyPatchAll = true` so nested `[HarmonyPatch]` classes apply automatically. `SdkEvents.OnSonsSceneInitialized.Subscribe(_ => Grid.Reset())` resets state on every scene load, and `OnGameStart` calls `Grid.Warm(LocalPlayer.Inventory)` so the UI is built and hooked before the first key press. `Safe` wraps every callback in try/catch and logs each distinct exception message once with `RLog.Error`, so the update loop can't spam the log. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI**: root canvas and layout | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Build`, `Grid.Open`, `Grid.Rect`, `Grid.Place` | A `DontDestroyOnLoad` GameObject carries a `Canvas` (ScreenSpaceOverlay, `sortingOrder = 500`), a `CanvasScaler` (ScaleWithScreenSize, 1920x1080), a `GraphicRaycaster` and a `CanvasGroup` for fading. `Open` sets `matchWidthOrHeight = 1` on screens wider than 16:9, and every element is a bare `RectTransform` placed with anchors and offsets (no LayoutGroups). |
| **UI**: TextMeshPro with the game font | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Text`, `Grid.Font`, `Grid.SetTip` | The font comes from `GameResources.GetFont("RobotoCondensed-Regular SDF")`, then `"Roboto-Regular SDF"`, then `TMP_Settings.defaultFontAsset`. Rich text is on but typed text is wrapped in `<noparse>`, and the tooltip box is sized with `TextMeshProUGUI.GetPreferredValues(text, width, 0)`. |
| **UI**: scroll views | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Build`; [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs) `Mat.Build` | Each view is `RectMask2D` + `ScrollRect` (vertical, `MovementType.Clamped`, `scrollSensitivity`), and the content height is set by hand via `sizeDelta`. Child slots that have an `EventTrigger` pass the mouse wheel on with `_scroll.OnScroll(e)`, because the trigger would otherwise swallow the scroll event. |
| **UI**: pointer events through EventTrigger (Il2Cpp) | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Events`, `Grid.Drags`, `Grid.On` | Adds `EventTrigger.Entry { eventID }` with `callback.AddListener((UnityAction<BaseEventData>)(...))` and casts with `e.Cast<PointerEventData>()` to read `button`/`scrollDelta`. A click is ignored while `p.dragging` is true. |
| **UI**: running hover-exit on close | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Events`, `Grid.Unhover` | PointerExit never fires when the canvas is deactivated. So each active exit callback is stored in a `Dictionary<IntPtr, Action>` keyed by `go.Pointer`, and `Close`/`Reset` run them all. |
| **UI**: nested canvases | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Build`; [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs) `Mat.Build` | The FX layer and the tooltip each get their own `Canvas` so they draw on top, and the tooltip uses `CanvasGroup.blocksRaycasts = false` so it never eats clicks. The result plate has its own `Canvas` plus `GraphicRaycaster` so it can still be clicked. |
| **UI**: pooling and skipping unchanged slots | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Refresh`, `Grid.ShowSlot`, `NewSlot`, `NewHead`; [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs) `ShowPiles`, `ShowBook`, `NewPile`, `NewTile` | Slot, Head, Pile and Tile objects are created on demand and reused by index; unused ones are `SetActive(false)`. Each `Slot` keeps a `Last` tuple (id, count, free, equipped, fresh, hover, x, y) and makes no writes when it is unchanged; the icon is only re-set when the id changes. |
| **UI**: skin textures generated in code | [`Skin.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Skin.cs) `Skin.Make`, `Sliced`, `Tex`, `Box`, `Frame`, `Overlay` | Rounded rects are drawn as SDF alpha into a `Texture2D` (`HideFlags.HideAndDontSave`; `Apply(false, true)` drops the CPU copy) and turned into 9-slice sprites with `Sprite.Create(..., SpriteMeshType.FullRect, border)`. The stitched rim uses `Image.Type.Tiled`, the tarp weave uses `TextureWrapMode.Repeat` with `RawImage.uvRect` tiling, and no asset bundle is needed. |

## Assets

| Technique | Where | How it works |
|---|---|---|
| **Assets**: embedded icon atlas | [`Icons.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Icons.cs) `Icons.Load` | Reads `Assembly.GetManifestResourceStream("QuickInventory.Assets.icons.png")` (and `.txt`) and loads it with `ImageConversion.LoadImage` into a mipmapped `Texture2D(2, 2, RGBA32, true)`. It sets `ignoreMipmapLimit = true` so the game's texture-quality setting can't blur the icons, then `Apply(false, true)` with Trilinear filtering, Clamp wrap and aniso 2. Loaded once. |
| **Assets**: atlas index to UV, with fallback | [`Icons.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Icons.cs) `Icons.Set`; [`Assets/icons.txt`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Assets/icons.txt) | Each `itemId cellIndex` line becomes a `Rect` UV with V flipped (`1 - (row + 1) * size / h`), and `Set` assigns `RawImage.texture` + `uvRect`. Items not in the atlas (other mods) fall back to `ItemDatabaseManager.ItemById(id)._uiData._icon` with a full UV rect. |

## Inventory

| Technique | Where | How it works |
|---|---|---|
| **Inventory**: listing what the player carries | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Refresh` | Iterates the keys of `PlayerInventory._itemInstanceManager._itemsMap` plus `_equipmentSlotsIds` (equipped items). It counts with `AmountOf(id, true, false)`, reads carry limits with `GetMaxAmountOf(id)` and gets data with `ItemDatabaseManager.TryFindItemById`. `Known`/`Fresh` HashSets, seeded after the first refresh, drive the "new item" dot. |
| **Inventory**: names, descriptions and look-alike tags | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Title`, `Grid.Describe`, `Grid.Tag` | Names come from `ItemData._uiData.GetTitleLocalized()` (fallback `_name`), and descriptions from `GetDescription()`, dropped when it returns a raw `ITEM_` key. Notes that look alike get a suffix built from the internal `_name` (`EmailPrintout*`, `PersonalNote*`, `HolovilleNotice*`, `*Printout`), split with a camel-case regex and cached per id. |
| **Inventory**: categorizing items | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Group`, `Grid.Sub`, `Grid.Mask`, `Grid.Kind` | Classifies by `ItemData._type` (`Sons.Items.Core.Types` flags: Weapon, RangedWeapon, Extension, Equippable, Ammo, Clothing, Armor, Edible, CraftingMaterial, Droppable, UniqueItem, Axe), plus `_guiType`, `_equipmentSlot`, `_weaponType` and `_compatibleAmmo`, with a few name overrides. A bitmask puts dual-use tools in two tabs, and results are cached in `Kinds`/`Sections`. |

## Crafting

| Technique | Where | How it works |
|---|---|---|
| **Crafting**: reading the game's recipe database | [`Craft.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Craft.cs) `Craft.Load` | Reads SonsSdk `GameState.CraftingSystem._recipeDatabase._recipes` and keeps recipes with `_recipeType == CraftingRecipe.Type.CraftNewItem`, non-empty `_ingredients` (`ItemId`, `Count`, `IsReusable`) and one distinct `_resultingItems` id (result count = number of entries). It skips `_useContainerDataForResultingItems` recipes and reloads whenever the list count changes, which is how recipes from other mods show up. |
| **Crafting**: making the item | [`Craft.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Craft.cs) `Craft.Make`, `Craft.Check`, `Craft.Undo` | First checks amounts and `inv.HasRoomFor(result, count)`. Then it calls `inv.RemoveItem(id, need, false, false, false, null, false)` for each non-reusable ingredient and `inv.AddItem(result, count, true, true, null)`, re-adding anything already removed if a step fails. It uses only the game's recipe data, not the 3D mat itself. |
| **Crafting**: the cloth, matching and recipe book | [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs) `Mat.Refresh`, `Fits`, `Fill`, `Want`, `Make`, `ShowBook`, `Hint` | Items on the cloth are only reserved in a `Dictionary<int,int>` (nothing leaves the inventory until the craft) and are clamped to `AmountOf` on each refresh. The best `Fits` recipe is shown (complete first, then fewest missing, then fewest parts), missing parts show as ghost piles, `Make(all)` loops up to 99 crafts, and hovering a bag item tints the book recipes that use it. |
| **Crafting**: drag and drop | [`Mat.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Mat.cs) `Mat.BeginDrag`, `Mat.Tick`, `Mat.EndDrag`, `Mat.Over` | The drag starts on an EventTrigger `BeginDrag`. From then on a pooled ghost icon follows `Mouse.current.position`, and the drop happens when `Mouse.current.leftButton.isPressed` turns false (no EndDrag/Drop events needed). The drop target is tested with `RectTransformUtility.RectangleContainsScreenPoint(_cloth, mouse, null)` (null camera for an Overlay canvas). |

## Actions

| Technique | Where | How it works |
|---|---|---|
| **Actions**: equip, eat, wear, use | [`Actions.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Actions.cs) `Actions.Left`, `Actions.Right`, `LeftLabel`, `RightLabel` | Switches on `ItemData._uiData._leftClick` (`ItemUiData.LeftClickCommands`) and `_rightClick` (`RightClickCommands`): equip → `inv.TryEquip(id, false, true, false)`, eat/drink → `ItemHotkeyController._instance.DoConsumedItemHotkey(-1, id)`, wear/other → `TriggerItemHotkeyFromInventory(-1, id)`, unequip → `inv.UnequipItemAtSlot(d._equipmentSlot, ...)`, Combine/Open/Remove → `inv.Open()` (3D mat). These are the same paths the hotkeys use, so modded items behave the same, and the enum names double as localized tooltip labels. |
| **Actions**: dropping one item | [`Actions.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Actions.cs) `Actions.CanDrop`, `Actions.Drop` | Requires `Types.Droppable`, `!inv.BlockDrop` and `AmountOf(id, false, false) > 0` (which leaves out the item in your hands). `inv.DropItemFromInventory(id, out GameObject go)` only spawns the pickup, and on clients it asks the host and returns null. So if the count did not change and `go` exists or `BoltNetwork.isClient`, it calls `_itemInstanceManager.RemoveItems(id, 1, false)` itself. |

## Harmony

| Technique | Where | How it works |
|---|---|---|
| **Harmony**: taking over the inventory key | [`QuickInventory.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/QuickInventory.cs) `QuickInventory.Toggle.Prefix` (on `PlayerInventory.ToggleInventoryCallback`) | Returns false while `Grid.Busy` (open, closing, or inside the 0.4 s guard window). The original runs when `CurrentView != PlayerInventory.PlayerViews.World` or `IsInventoryToggleBlocked()`, so the 3D mat still closes normally; otherwise the prefix opens the 2D grid and skips the original. |

## Input

| Technique | Where | How it works |
|---|---|---|
| **Input**: cursor and game-input lock through an SUI panel | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.MenuMode` | Registers an empty SonsSdk panel with `SUI.SUI.RegisterNewPanel(Id, hold.transform, true, null)` under a temporary inactive holder, reparents its root to `SUI.SUI.SUIViewport` and destroys the holder. `SUI.SUI.TogglePanel(Id, on)` then switches cursor and input mode while the real UI is a custom canvas. If a scene reload destroyed the root, the old entry is removed from `SUI.SUI._panels` first. |
| **Input**: close key that follows rebinding | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.FindKeys`, `Grid.Tick`, `Grid.Live` | Finds the `OpenInventory` action in `UnityEngine.InputSystem.InputSystem.ListEnabledActions()` and collects its `controls` with `TryCast<ButtonControl>()`. Printable keys (`KeyControl.keyCode` Space or `Backquote..Digit0`) close the window only while the search is empty; otherwise they type. `device is { added: true }` skips unplugged devices. |
| **Input**: typing into the search | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.HookKeyboard`, `Grid.OnText`, `Grid.Edit` | Subscribes once per keyboard (checked by `Pointer`) with `Keyboard.current.add_onTextInput((Il2CppSystem.Action<char>)(...))`, queues the characters and applies them in `Tick`. Backspace repeat is done by hand (0.45 s delay, then every 0.04 s), Enter/numpad Enter crafts, and Delete clears the search or, if it is empty, the cloth. |
| **Input**: closing without leaking the key or a stuck lock | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Close`, `Grid.Release`, `Grid.CloseKeyHeld`, `Grid.Watch` | Menu mode stays on until Esc or the inventory key is released, then `_guardUntil` (0.4 s) makes the prefix swallow toggles. For 1.5 s `Watch` clears a leftover lock with `Sons.Input.InputSystem.SetState(InputState.Locked, false)`, but only if `GetState(InputState.Locked)` is set with no Menu/Inventory/Console state and `!Sons.Gui.PauseMenu.IsActive`. `Close(true)` (handing off to the 3D mat or the note reader) skips that check. |

## Localization

| Technique | Where | How it works |
|---|---|---|
| **Localization**: 16 languages | [`Lang.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Lang.cs) `Lang.Load`, `Lang.L`; [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Relang` | Reads `LocalizationSettings.SelectedLocale.Identifier.Code` (Unity.Localization) and picks a pipe-separated pack by full code, then by base code (`pt-BR` → `pt`; `zh-Hant` has its own pack). Packs are en, es, de, fr, it, pt, ru, pl, ja, ko, zh, zh-Hant, tr, cs, sv, fi; a pack with the wrong string count logs a warning, and `L(en)` falls back to English. `Relang` runs on every open but clears the name caches only when the locale changed. |

## Feedback

| Technique | Where | How it works |
|---|---|---|
| **Feedback**: game UI sounds | [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Fx.cs) `Fx.Sound` | `FMOD_StudioSystem.TryGetInstance(out var fmod, false)`, then `fmod.PlayOneShot(path, LocalPlayer.MainCamTr.position, null)`. Events used: `event:/ui/menu/select_mini`, `event:/ui/menu/back`, `event:/ui/ingame/ui_remove`, `event:/ui/ingame/ui_cog_spin`, `event:/ui/ingame/ui_crafting_complete2`. |
| **Feedback**: animation without coroutines | [`Fx.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Fx.cs) `Fx.Run`, `Scale`, `Move`, `Fly`, `Shake`, `Tick`, `Clear` | Lists of tweens, springs and glides are stepped from the mod's own tick using `Time.unscaledTime`, and springs are keyed by `RectTransform.Pointer`. Flying icons come from a `RawImage` pool. On close, `Clear` runs pending tweens to the end, in up to 4 passes because `Done` callbacks can queue more. |

## Performance

| Technique | Where | How it works |
|---|---|---|
| **Performance**: tick only while open, refresh on change | [`Grid.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Grid.cs) `Grid.Open`, `Grid.Hook`, `Grid.Tick` | `GlobalEvents.OnUpdate.Subscribe(Tick)` happens on open, and the tick unsubscribes once closed and the stuck-lock check has expired. `OnItemAddedEvent`/`OnItemRemovedEvent`/`OnItemEquippedEvent`/`OnItemUnequippedEvent.AddListener((UnityAction<Sons.Inventory.ItemInstance, int>)...)`, hooked once per inventory `Pointer`, only set `_dirty`. `Refresh` runs on the next tick only if `_dirty` is set. |

## Multiplayer

| Technique | Where | How it works |
|---|---|---|
| **Multiplayer**: client-side only | [`Craft.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Craft.cs) `Craft.Make`; [`Actions.cs`](https://github.com/ChoqueCastroLD/sotf-quick-inventory/blob/main/Actions.cs) `Actions.Drop` | There are no NetEvents or Bolt entities. Crafting edits only the local `PlayerInventory`, as crafting on the 3D mat does, and item actions reuse the game's own equip/hotkey/drop code. The only network check is `BoltNetwork.isClient` in `Drop`. |

## Reusable lessons

- To take over a vanilla UI key, use a Harmony prefix on `PlayerInventory.ToggleInventoryCallback` that returns false only in the state you handle. On close, wait for the key to be released and add a short guard window so the key doesn't reopen the vanilla UI. Add a short watchdog that clears a leftover `InputState.Locked`.
- You can register an empty SonsSdk `SUI` panel only for its cursor and input-lock switching (`RegisterNewPanel` + `TogglePanel`) and still draw your own uGUI/TextMeshPro canvas. Build it once at `OnGameStart` and reset it on `OnSonsSceneInitialized`.
- Use the game's own code paths and data instead of copying them: `ItemHotkeyController`, `TryEquip`, `UnequipItemAtSlot`, the `ItemUiData` click commands, and `GameState.CraftingSystem._recipeDatabase` (re-cached when its count changes). Modded items and recipes then work with no extra code. Still check side effects in game: `DropItemFromInventory` does not reduce the item count.
- For a cheap UI, subscribe `GlobalEvents.OnUpdate` only while it is open, let inventory UnityEvents set a dirty flag, reuse pooled views by index, and skip any slot whose last-state tuple is unchanged.
- Il2Cpp interop: compare and key game objects by `.Pointer`. Cast delegates explicitly (`UnityAction<...>`, and `Il2CppSystem.Action<char>` with `add_onTextInput`), and use `TryCast<T>()`/`Cast<T>()` to downcast. Ship images as `EmbeddedResource`, load them with `ImageConversion.LoadImage`, and set `ignoreMipmapLimit = true` so UI textures stay sharp at low texture quality.
