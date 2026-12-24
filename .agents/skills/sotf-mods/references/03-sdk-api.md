# 03. RedLoader / SonsSdk API

Read when: using a `SonsMod` callback, receiver interface or `SdkEvents`, logging, console/debug commands, config and settings UI, saving mod data, launch options, or any SonsSdk helper (ItemTools, SoundTools, SonsTools, LinkUi, LocalizationTools, AssetLoaders, Packets, CustomBlueprintManager, SUI).
Sections: [SonsMod lifecycle](#sonsmod-lifecycle), [Logging and commands](#logging-and-commands), [Paths: LoaderEnvironment and DataPath](#paths-loaderenvironment-and-datapath), [Config and settings UI](#config-and-settings-ui), [Saving mod data (ICustomSaveable)](#saving-mod-data-icustomsaveable), [Command line and boot file (verified in `SdkEntryPoint`)](#command-line-and-boot-file-verified-in-sdkentrypoint), [SDK tools (verified signatures)](#sdk-tools-verified-signatures)

Signatures below were read from the decompiled `SonsSdk.dll` / `RedLoader.dll` of 0.8.6 or dumped with TypeDump. Items marked *(not exercised)* exist with that signature but were not used in a shipped mod. Items marked *(from Toni Macaroni's mods, not tested in game)* come from the released mods of the RedLoader/SonsSdk author, written for older loaders (0.6.x); *(checked in the SDK)* means the behaviour was read in the decompiled 0.8.6 SDK ([13](13-example-mods.md#learning-from-toni-macaronis-mods)).

## SonsMod lifecycle

```csharp
public class MyMod : SonsMod
{
    public MyMod()
    {
        HarmonyPatchAll = true;
    }

    protected override void OnInitializeMod() { }
    protected override void OnSdkInitialized() { }
    protected override void OnGameStart() { }
    protected override void OnSonsSceneInitialized(ESonsScene scene) { }
}
```

| Callback | When | Use it for |
|---|---|---|
| constructor | mod load | flags: `HarmonyPatchAll = true`, assign `OnUpdateCallback` etc. |
| `OnInitializeMod()` | early, no game objects yet | config entries |
| `OnSdkInitialized()` | **once**, when the SDK is ready on the title screen. **Not called on a dedicated server** ([07](07-multiplayer.md#dedicated-servers)) | register items, sounds, saves, packets, UI |
| `OnGameStart()` | **every** time a world is loaded, the player exists | per-session setup that needs `LocalPlayer` |
| `OnSonsSceneInitialized(ESonsScene)` | each Sons scene (`Title`, `Loading`, `Game`) | reset state on `Title` |
| `OnSceneWasLoaded/Initialized/Unloaded(int, string)` | raw Unity scenes | rarely needed |

`HarmonyPatchAll = true` applies every `[HarmonyPatch]` class in the assembly.

Where the SDK author puts things *(from Toni Macaroni's mods, not tested in game)*: config entries in `OnInitializeMod`; the settings page, bundles, textures and UI in `OnSdkInitialized`; edits of world data and prefabs in `OnGameActivated` (`IOnGameActivatedReceiver` or `SdkEvents.OnGameActivated.Subscribe`); edits of things under `LocalPlayer` in `OnAfterSpawn` (the player hierarchy is rebuilt on every spawn). His mods register only there; anything clients or a dedicated server also need still goes in the idempotent `Setup()` [below](#sdkevents-sonssdksdkevents).

Loops: assign in the constructor `OnUpdateCallback`, `OnLateUpdateCallback`, `OnFixedUpdateCallback`, `OnGUICallback`, or subscribe from anywhere:

```csharp
GlobalEvents.OnUpdate.Subscribe(Tick);
GlobalEvents.OnLateUpdate.Subscribe(Late);
GlobalEvents.OnUpdate.Unsubscribe(Tick);
```

`RedLoader.GlobalEvents` also has `OnFixedUpdate`, `OnGUI`, `OnApplicationQuit`, `OnSceneWasLoaded`... `Subscribe(action, priority, unsubscribeOnFirstInvocation)` (priority and the flag are optional).

Receiver interfaces (namespace `SonsSdk.Attributes`): implement them on the mod class and RedLoader subscribes them for you.

| Interface | Method | Fires |
|---|---|---|
| `IOnUpdateReceiver` | `OnUpdate()` | every frame (`GlobalEvents.OnUpdate`) |
| `IOnInWorldUpdateReceiver` | `OnInWorldUpdate()` | every frame **only while `LocalPlayer.IsInWorld`** (never on a dedicated server) |
| `IOnAfterSpawnReceiver` | `OnAfterSpawn()` | after the player spawns |
| `IOnGameActivatedReceiver` | `OnGameActivated()` | when the game world is activated |
| `IOnBeforeLoadSaveReceiver` | `OnBeforeLoadSave()` | prefix of `SaveGameManager.Load` |
| `IOnAfterLoadSaveReceiver` | `OnAfterLoadSave()` | postfix of `SaveGameManager.Load` |

`OnWorldUpdatedCallback` (field) is obsolete; use `IOnInWorldUpdateReceiver`.

**`IsInWorld` is false** in the inventory, the blueprint book, menus, cutscenes (the intro takes ~45 s), and after death. Logic that must keep running (power, links, timers) belongs in `GlobalEvents.OnUpdate`, with your own cheap guards. Using `IOnInWorldUpdateReceiver` for background logic is a common bug: it stops while the inventory, book or menus are open.

### SdkEvents (`SonsSdk.SdkEvents`)

`OnGameStart`, `OnSdkInitialized`, `OnSdkLateInitialized`, `OnInWorldUpdate`, `OnAfterSpawn`, `OnItemPickup` (`ItemInstanceAndCount`), `OnItemCrafted` (`int` id), `OnItemConsumed` (`ItemInstance`), `OnArmorEquipped`, `BeforeLoadSave`, `AfterLoadSave`, `BeforeSaveLoading`, `AfterSaveLoading` (`bool savePlayerOnly`), `OnGameActivated`, `OnWorldSimActorAdded/Removed` (`WorldSimActor`), `OnSonsSceneInitialized` (`ESonsScene`), `OnWorldExited`, `OnPauseMenuAvailable/Opened/Closed` (`PauseMenu`), `OnCheatsEnabledChanged` (`bool`).

Naming trap, verified in the decompiled source:
- `BeforeLoadSave` / `AfterLoadSave` wrap **loading** (`SaveGameManager.Load`).
- `BeforeSaveLoading` / `AfterSaveLoading` wrap **saving** (`SaveGameManager.Save`). In 0.8.6 both are Harmony **prefixes**, so `AfterSaveLoading` also fires before the save is written: don't use it to clean up after a save, treat it as "before save".

Register things (items, sounds, saveables, packets) from an idempotent `Setup()` called from several callbacks, as in `templates/MyMod.cs`: `OnSdkInitialized` does not run on a dedicated server and joining clients never run `OnBeforeLoadSave` ([07](07-multiplayer.md#dedicated-servers)).

## Logging and commands

```csharp
RLog.Msg("text"); RLog.Warning("text"); RLog.Error("text");
Log("text");
SonsTools.ShowMessage("text", 3f);
```

- `RLog` writes to `_RedLoader/Latest.log` (and the console if open). Prefix your lines (`[MyMod]`) so they are easy to grep.
- `SonsTools.ShowMessage` is a HUD toast and is **not** logged. Don't use it for player feedback in a finished mod ([10](10-quality-and-design.md#show-dont-tell)).
- Debug command for the F1 console:

```csharp
[DebugCommand("mymod")]
static void Command(string args) => RLog.Msg("[MyMod] " + args);
```

Keep the method **`static`**: that is the safe rule. The SDK also collects instance methods, but invokes every command with a null instance *(checked in the SDK)*, so an instance command only works while its body touches no instance state. Namespace `SonsSdk.Attributes`. `RegisterCommand(string, Func<string, bool>)` is the non-attribute variant.

F1 opens the console. It is usable in single player; in multiplayer it is blocked unless cheats are enabled (`OnCheatsEnabledChanged`).

Built-in SDK commands: `dump items|characters|prefabs` (writes `<arg>.txt` into the working directory, normally `<GameDir>`), `dumpboltserializers`, `getsaveid`, `xfreecam`, `togglegrass`, `noforest`, `clearpickups`, `gotopickup`, `placestructure`, `finishblueprints`, `cancelblueprints`, `playcutscene`, `aighostplayer`, `saveconsolepos`, `virginiasentiment`, `virginiavisit`.

Vanilla commands are methods on `TheForest.DebugConsole` with a leading underscore (`_godmode`, `_setTimeOfDay`, `_gotoCoords`, `_freecamera`); call them from code with `DebugConsole.Instance._x("args")`. `<GameDir>/boot.txt` runs commands on every game start ([below](#command-line-and-boot-file-verified-in-sdkentrypoint)).

`[ModPanelAction("Label")]` on an instance method `(SBgButtonOptions)` adds a button to your mod's panel in the MODS menu *(used in Toni Macaroni's released mods, e.g. a "Reload" button; not tested by us)*.

## Paths: LoaderEnvironment and DataPath

`RedLoader.Utils.LoaderEnvironment`: `GameRootDirectory`, `ModsDirectory`, `LibsDirectory`, `UserDataDirectory`, `ScriptDirectory`, `IsDedicatedServer`, `RedloaderVersion`. `SonsMod.DataPath` is the mod's data folder (`Mods/<Name>/`, where `[AssetBundle]` files are read from).

- `DataPath` is a `PathObject`: the `/` operator joins parts (`DataPath / "Textures" / "a.png"`), with `DirectoryExists()` and `GetFiles(pattern)`. From a static class use `LoaderEnvironment.GetModDataPath(Assembly.GetExecutingAssembly())` *(names checked in the SDK)*.
- User-replaceable assets: look for a file (`censor.png`, `Slot*.png`) in the data folder at startup, load it with `AssetLoaders.LoadTexture(path)` (`.ToSprite()` turns it into a sprite) and fall back to a built-in look when it is missing. Players can then reskin without recompiling, and a string setting with options can list the files ([below](#config-and-settings-ui)) *(from Toni Macaroni's mods, not tested in game)*.

## Config and settings UI

```csharp
public static class Config
{
    public static ConfigCategory Category;
    public static ConfigEntry<bool> Enabled;
    public static ConfigEntry<float> Range;
    public static KeybindConfigEntry Key;

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("MyMod", "My Mod", "MyMod.cfg");
        Enabled = Category.CreateEntry("enabled", true, "Enabled", "Turns the mod on or off.");
        Range = Category.CreateEntry("range", 10f, "Range", "Meters.");
        Range.SetRange(1f, 50f);
        Key = Category.CreateKeybindEntry("key", EInputKey.j, "Open", "Opens the window.");
    }
}
```

Call `Config.Init()` from `OnInitializeMod`, then in `OnSdkInitialized`:

```csharp
SettingsRegistry.CreateSettings(this, null, typeof(Config));
Config.Key.Notify(OnKeyPressed);
```

- Files go to `UserData/MyMod.cfg` (TOML).
- `SettingsRegistry` (namespace `SUI`) builds the settings page in the MODS menu for `ConfigEntry<float|int|bool|string|Color>` fields and keybinds. Overloads take `changesNeedRestart` and an `Action` called when the page closes: `CreateSettings(this, null, typeof(Config), changesNeedRestart: false, OnClosed)`. Attributes `SettingsUiHeader`, `SettingsUiIgnore`, `SettingsUiInclude`, `SettingsUiSpacing`, `SettingsUiMode` tune the page.
- Widgets per type *(checked in the SDK, `SettingsRegistry.GenerateUi`)*: `float`/`int` → slider with range `Min ?? 0` to `Max ?? 10`, so **a number without `SetRange` is clamped to a 0..10 slider**; `string` → textbox, or a dropdown after `entry.SetOptions(list)` (there is no enum widget: use a string entry with options); `bool` → toggle; `KeybindConfigEntry` → rebind widget with revert; `Color` → colour wheel. The description becomes the tooltip.
- The page writes `entry.Value` on every widget change (live) and follows `OnValueChanged` back, so the close callback is for heavy re-applying, not for reading values.
- A static method named `OnSettingsUiClosed()` on the settings type is found by name and called when the page closes, after the callback argument; a field of type `SettingsRegistry.SettingsEntry` on that type receives the created entry *(checked in the SDK)*.
- `[SettingsUiHeader("Torches", TextAlignmentOptions.MidlineLeft, true)]` on the first entry of a group draws a header (or an explanation line) above it. Several `CreateFileCategory(id, name, "Same.cfg")` calls can share one file; each category shows as a collapsible divider.
- `ConfigEntry<T>.Value`, `.DefaultValue`, `.Min`/`.Max`, `ResetToDefault()`, `.OnValueChanged` (a RedLoader event: `entry.OnValueChanged.Subscribe((oldValue, newValue) => ...)`, not `+=`). `ConfigSystem.Save()` writes all files.
- Live settings on objects that already exist: keep a static list of your instances (add in `Awake`, remove in `OnDestroy`), store each one's original values once, and apply `original * multiplier` so changes never compound *(from Toni Macaroni's mods, not tested in game)*.
- Tweaking the generated widgets: `SettingsRegistry.GetEntry(modId).GetElementForEntry(entry)` returns the `SUiElement`; `SettingsEntry.SetCharacterLimit(entry, n, disableAutoSizing)` raises a textbox limit *(checked in the SDK)*. To refill a dropdown at runtime, find the `SonsDropdown` under `element.Root` and call `ClearOptions()`, `AddOptions(Il2Cpp List<string>)`, `SetValue(index)` *(from Toni Macaroni's mods, not tested in game)*.
- `CreateKeybindEntry(id, EInputKey key, name, desc)` (an overload takes an input path string such as `"<Mouse>/middleButton"`) and `KeybindConfigEntry.Notify(Action performed, Action released = null)`. `KeybindConfigEntry.FullPath` is the bound input path (for key glyphs, [ui-localization](cookbook/ui-localization.md#custom-prompts-with-text)). `Notify` is used in Toni Macaroni's released mods and gives players a rebind widget in the settings page; our example mods read the game's own `InputMapping` actions instead ([world-input](cookbook/world-input.md#input)). Guard the handler: ignore it while the console is open or out of the world ([world-input](cookbook/world-input.md#input)).
- Harmony patches that a setting turns on and off, at zero cost while off: `ConfiguredPatcher` ([05](05-il2cpp-gotchas.md#patches-toggled-from-settings-configuredpatcher)).

## Saving mod data (ICustomSaveable)

```csharp
public class MyMod : SonsMod, ICustomSaveable<MyMod.Data>
{
    public class Data { public int Version = 1; public List<float> Values = new(); }
    public string Name => "MyMod";
    public bool IncludeInPlayerSave => false;
    public Data Save() => _state;
    public void Load(Data data) { if (BoltNetwork.isClient) return; _state = data ?? new Data(); }
}
```

- Register once with `SonsSaveTools.Register(this)`. It uses `Dictionary.Add` keyed by `Name`, so **registering twice throws**: guard it (idempotent `Setup()`).
- Data is JSON (`LoaderUtils.JsonSerialize`, a Newtonsoft fork) inside the save's `SaveData.zip` as `ModSaveData.json`. Store plain types (floats, ints, strings, lists, nested classes). `Vector2`, `Vector3`, `Vector4`, `Quaternion` and `Color` work too: `LoaderUtils.JsonSerializerSettings` registers converters for them *(checked in the SDK)*, and you can pass those settings to `JsonConvert` for your own JSON files. Unity objects (GameObject, Component) do not. Never store Bolt ids ([07](07-multiplayer.md#timing-differences-you-will-hit)).
- Don't key saved data by world position (`Dictionary<Vector3, ...>`): a float that drifts by an epsilon no longer matches. Use your own ids, or match positions with a tolerance.
- Add a `Version` field and migrate old data on load instead of discarding it. Accept missing or older data: removing or downgrading your mod must not corrupt a save. Never rename `Name` after release ([12](12-maintenance.md#versioning)).
- `Load` is only called when the save contains data for your `Name`. **Reset your state** when you go back to the title screen (`OnSonsSceneInitialized(ESonsScene.Title)`), or data from the last world leaks into a new game.
- Store in `Load`, apply later: `Load` only keeps the data; objects pick up their entry when they appear (in their `Awake`), with one more pass in `AfterLoadSave` for those that already exist. To rebuild once the world is live, `SdkEvents.OnInWorldUpdate.Subscribe(FirstInWorld, 0, unsubscribeOnFirstInvocation: true)` *(from Toni Macaroni's mods, not tested in game)*; it never fires on a dedicated server, so use the `OnUpdate` pattern there ([07](07-multiplayer.md#dedicated-servers)).
- In multiplayer, host-owned world data must **skip `Load` on clients** (the `BoltNetwork.isClient` check above): coop clients have their own save that holds every `ICustomSaveable`. Details: [07](07-multiplayer.md#saves-in-multiplayer).

## Command line and boot file (verified in `SdkEntryPoint`)

- `--savegame <id>` loads single player save slot `<id>` as soon as the SDK is initialized. The fastest way into a world for tests (~80 s to `OnGameStart` on a normal PC).
- `--sdk.loadintomain` loads a new world without a save. It works on 0.8.6 even though the string is not in the loader dlls. It was not faster than `--savegame` (122 s vs 78 s to `OnGameStart`).
- `<GameDir>/boot.txt`: each line is sent as a console command on every `OnGameStart` (e.g. `godmode on`).
- `--enable-console` opens the loader console ([01](01-prerequisites.md#userdata_redloadercfg)).
- The game loads the player where the save was made, not where `Save` was called.

## SDK tools (verified signatures)

### ItemTools (`SonsSdk.ItemTools`)

```csharp
ItemData CreateAndRegisterItem(int id, string name, int maxAmount = 10, Texture2D icon = null, string description = null)
void RegisterItem(ItemData item, bool autoTranslationEntry = true)
bool IsItemRegistered(int id)
Transform GetHeldPrefab(int id); Transform GetPickupPrefab(int id); Transform GetPropPrefab(int id)
(Texture icon, Texture outline) GetIcon(int id)
GetInventoryLayoutItemGroup(int id); GetIngredientLayoutItemGroup(int id); GetCraftingResultLayoutItemGroup(int id)
GetCraftingRecipe(int id)
```

- `new ItemTools.ItemBuilder(GameObject prefab, ItemData item, bool isOneToOne = false)` with `.AddInventoryItem(params Vector3[] positions)`, `.AddIngredientItem(params Vector3[])`, `.AddCraftingResultItem(params Vector3[])`, `.SetupHeld(Vector3? pos = null, Quaternion? rot = null)` *(parameter types inferred)*, `.SetupPickup(GameObject)`, `.SetGroupName(string)`, and `.Recipe` (a `RecipeBuilder` that already has the item as result).
- `new ItemTools.RecipeBuilder().AddIngredient(int id, int count, bool isReusable = false).AddResult(int id).Animation(ItemTools.CraftAnimations.CraftedClub).BuildAndAdd()`; `BuildRecipe()` returns the recipe without adding it. Animations: `CraftedAxe`, `CraftedClub`, `CraftedSpear`.
- `ItemTools.Identifiers` has constants (`BlueprintBook`, `DeerHide`...).
- Items must be registered in `OnSdkInitialized` **and** again in `BeforeLoadSave` (registered only in `OnGameStart`, the item vanishes from the inventory on a cold start), see [04](cookbook/player-inventory-items.md#items).
- **0.8.6 bug:** `ItemBuilder.AddInventoryItem` crashes the game natively when the inventory opens unless you apply the workaround in [05](05-il2cpp-gotchas.md#injected-classes-classinjector).

### SoundTools

```csharp
SoundTools.RegisterSound(string id, string filepath, bool use3d = false)
SoundTools.RegisterSound(string id, byte[] data, bool use3d = false)
SoundTools.PlaySound(string id, float? volume = null, float? pitch = null)
SoundTools.PlaySound(string id, Vector3 pos, float? maxDist = null, float? volume = null, float? pitch = null)
SoundTools.LoadBank(...); SoundTools.SetupRedirect(string src, string dst); SoundTools.BindSound(GameObject go, string id)
```

Register in `OnSdkInitialized`. For the game's own sounds use FMOD directly ([04](cookbook/sound-vfx.md#sound)).

### SonsTools

`ShowMessage(msg, duration = 3)`, `MenuMode(bool)`, `GetPositionInFrontOfPlayer(dist[, height])`, `GetPlayerDistance(...)`, `IsPlayerInDistance(...)`, `TryGetSaveGameIds(out List<uint>, SaveGameType = SinglePlayer)`, `GetLatestSaveGameId(...)`, `ShowMessageBox(title, message)`, `CastToTerrain(...)`, `GetSteamId()`.

### SonsUiTools (native interaction icons)

`AddLinkUi(GameObject go, string id, float distance = 15, bool refresh = false)` and `CreateLinkUi(Transform parent, string id, float distance = 15, bool refresh = false)`. Pass `refresh: true`, otherwise the id arrives after `OnEnable` and nothing shows. Ids: [04](cookbook/ui-localization.md#native-interaction-icons-linkui).

Your own prompts with text: `RegisterCustomLinkUi(container, id, transformType = Auto, maxPooled = 1)` (world space) and `RegisterCustom2DUi(container, id, type)` (HUD), toggled with `Sons.Gui.UiManager.SetActive(id, bool)`. `SonsSdk.InputIconManager.AddInputIcon(path, parent)` adds the game's glyph for an input path. Recipe: [ui-localization](cookbook/ui-localization.md#custom-prompts-with-text).

`SonsInteractionTools.CreateInteraction<T>(parent, radius = 0.1f)` creates a child on layer `PickUp` with a trigger `SphereCollider` and your component, which then receives `GrabEnter`/`GrabExit` from the player's grabber *(names checked in the SDK; usage from Toni Macaroni's mods, not tested in game)*.

### LocalizationTools

Tables (`StringTable`): `ItemsTable`, `BindingsTable`, `BlueprintBookTable`, `CookingTable`, `HintsTable`, `MenusTable`, `MenuTooltipsTable`, `RobbyTable`, `ScreenPromptsTable`, `SettingsTooltipsTable`, `SubtitlesTable`, `TutorialsTable`. `LocalizationTools.ItemsTable.AddEntry(key, text)`.

### AssetLoaders

`LoadTextureFromAssembly(Assembly asm, string resourcePath)`, `LoadTexture(byte[])`, `LoadTexture(string path)` (sRGB: fine for albedo and UI, not for normal maps, see [sound-vfx](cookbook/sound-vfx.md#rendering-and-materials)), `LoadBundleFromAssembly(asm, name)` (prepends `<AssemblyName>.` to `name`, then `AssetBundle.LoadFromMemory`; *checked in the SDK*), `LoadDataFromAssembly(asm, name)`, `LoadAsset<T>(name)`, `LoadPrefab(name)`, `InstantiatePrefab(name)`, `PrintAllAddressables()`. Load textures, bundles and sounds once and keep them; set `hideFlags = HideFlags.HideAndDontSave` on textures you keep. Embedding resources in the dll: [02](02-project-setup.md#release-packaging).

AssetBundles: `[AssetBundle("file")]` on a static class with `[AssetReference("PrefabName")] public static GameObject X { get; set; }`, bundle file in the mod folder. A single-dll alternative: embed the bundle (`<EmbeddedResource Include="Resources\mymod" LogicalName="MyMod.Resources.mymod" />`), load it once with `LoadBundleFromAssembly(asm, "Resources.mymod")`, and expose each asset through a lazy static property that calls `bundle.LoadAsset("x").Cast<T>()` on first use and sets `HideAndDontSave` *(from Toni Macaroni's mods, not tested in game)*. Bundles that carry the game's own components: [02](02-project-setup.md#asset-bundles-with-game-components). If a bundle model renders black, set `renderer.material.shader = Shader.Find("Sons/HDRPLit")` *(from the community tutorial, not verified)*.

### Networking and entities

`SonsSdk.Networking.Packets` (custom packets), `EntityManager.RegisterPrefab(BoltEntity | GameObject, serializer = null)` / `UnregisterPrefab`, `NetUtils`, `BoltFactories`. See [07-multiplayer](07-multiplayer.md).

### ActorTools and ConstructionTools

Signatures checked in the SDK; usage from Toni Macaroni's mods, not tested in game.

- `ActorTools.GetPrefab(VailActorTypeId)`: the pool prefab of an actor type (throws `NotInWorldException` before the world exists). Also `Spawn(id, pos, variation)`, `GetActors(id)`, `GetClosestActor(pos)`, `GetRobby()`, `GetActorTypesOfClass(classId)`, and `worldSimActor.GetVailActor()`.
- `ConstructionTools.GetRecipe(id | name)` (a `StructureRecipe`: `_builtPrefab`, `_structureNodePrefab`), `GetProfile(elementProfileId)._prefab` (building pieces), `PlaceStructureInteractive(recipe)` (puts a recipe on the player's placement cursor).
- Changing these prefabs once instead of every instance: [08](08-performance.md#pattern-change-the-prefab-not-every-instance).

### Small helpers

Names checked in the SDK; most are used throughout Toni Macaroni's mods.

- GameObject: `go.AddOrGet<T>()` (idempotent add), `go.Destroy<T>()` (remove a component), `obj.TryDestroy()` (null-safe), `go.SetParentAndZero(parent)`, `go.DontDestroyOnLoad().HideAndDontSave()` (chainable), `go.Instantiate()`, `transform.FindGet<T>("child/path")`.
- Debug drawing: `DebugTools.CreatePrimitive(PrimitiveType, pos?, color?)` (already HDRP-lit), `DebugTools.GetHdrpMaterial(color?)`, `CreateDisc`, `CreateCuboid`, `LineDrawer`, `new PreviewBox(color)` with `.Set(center, size, rot)`, `.SetActive()`, `.Dispose()`. More visual helpers: [sound-vfx](cookbook/sound-vfx.md#debug-and-highlight-visuals).
- Timing: `RedLoader.Utils.TimingLogger`: `using (TimingLogger.StartNew("Load")) { ... }`, or `.Restart("step")` / `.Stop("step")` between steps, for load-time measurement ([08](08-performance.md#load-time)).
- `RLog.Msg(System.Drawing.Color.Orange, msg)` writes a coloured log line. `MelonEvent<T>` (RedLoader) is a typed event with `Subscribe`/`Invoke` for events inside your mod.
- `[Conditional("DEBUG")]` on test helpers removes their calls from Release builds.

### CustomState

`SonsSdk.CustomState`: a modal tool mode that blocks game inputs. Recipe and its SDK bug: [world-input](cookbook/world-input.md#modal-tool-modes-customstate).

### Blueprints

`SonsSdk.Building.CustomBlueprintManager`: `SetupObjectAsCraftingNode(new ScrewStructureRegistration(prefab, recipeId, name))`, `CreateBookPage(recipe, null, texture)`, `OnCraftingNodeCreated` event, `GetProcessedRecipes()`. See [04](cookbook/crafting-structures.md#custom-blueprint-structures) and the crash workaround in [05](05-il2cpp-gotchas.md#injected-classes-classinjector).

### SUI (UI toolkit)

`using static SUI.SUI;` gives a fluent builder (`SPanel`, `SLabel`, `SMenuButton`, `.Text()`, `.Notify()`...). Panels:

```csharp
SPanelOptions RegisterNewPanel(string id, bool enableInput = false, <nullable key> toggleKey = null)
SPanelOptions RegisterNewPanel(string id, Transform parent, bool enableInput = false, <nullable key> toggleKey = null)
bool TogglePanel(string id); SPanelOptions TogglePanel(string id, bool show); SPanelOptions GetPanel(string id)
SUI.SUIViewport (Canvas); SUI.AddButtonToTitleMenu(Func<...> generator, string id, int index)
```

`RegisterNewPanel(id, true)` has an input-lock bug: read [04](cookbook/ui-localization.md#ui) before using it. The community tutorial chapter 6 covers the builder syntax; observables, bindings, pooled cells and panel animation as the SDK author writes them: [ui-localization](cookbook/ui-localization.md#sui-idioms).
