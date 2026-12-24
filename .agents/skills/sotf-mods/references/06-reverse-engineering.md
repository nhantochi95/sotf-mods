# 06. Finding your way around the game code

Read when: you need a game type, method, field, id or event and don't know its name or dll, want to know whether a patch target is ever called, or need to inspect the live scene or another mod's code.
Sections: [1. Static: signatures](#1-static-signatures), [2. Dynamic: the running game](#2-dynamic-the-running-game), [3. Data you can enumerate](#3-data-you-can-enumerate), [4. Other mods](#4-other-mods), [5. Write it down](#5-write-it-down)

The interop dlls in `<GameDir>/_RedLoader/Game` hold **signatures only**. Method bodies are stubs that call into native code (`il2cpp_runtime_invoke`); the real logic lives in `GameAssembly.dll`. So you learn the game from names, fields, attributes and runtime observation, not from decompiled logic.

Rule: **never cite or call an API you have not seen in a dump or in the running game.** Names that "sound right" are often wrong (`LocalPlayer` lives in `TheForest.Utils`, not `Sons`; the cooking pot's module type is `Sons.Inventory.VolumeContainerItemInstanceModule`).

## 1. Static: signatures

### TypeDump (in this skill)

[`scripts/TypeDump`](../scripts/TypeDump) is a tiny dnlib program. Build once: `dotnet build -c Release scripts/TypeDump`.

```
TD="dotnet scripts/TypeDump/bin/Release/net6.0/TypeDump.dll"
G="$GAME/_RedLoader/Game"
$TD "$G/Sons.dll" PlayerInventory LocalPlayer      members (methods with parameter names, properties, fields) of these types
$TD "$G/Sons.dll" -f Cooking                       types and fields whose name contains "Cooking"
$TD "$G/Sons.dll" -m TryAddIngredient              methods whose name contains it, with their type
$TD "$GAME/_RedLoader/net6/SonsSdk.dll" -il ItemBuilder.SetupPickup   IL of managed methods (useful for the SDK, not for game stubs)
```

Type names are matched by simple name (`PlayerInventory`, not the full name). Enums print their values.

Which dll? Most gameplay is in `Sons.dll`; also look in `Sons.Item`, `Sons.Construction`, `Sons.Gui`, `Sons.Electricity`, `Sons.Atmosphere`, `Sons.Weapon`, `Sons.Physics`, `Sons.Ai.Vail`, `Sons.Multiplayer`, `Endnight`, `bolt`. Loop over them with `-f` when you don't know (one dll at a time; each load takes a second or two). See the table in [02](02-project-setup.md#references).

### dnSpyEx / ILSpy

- dnSpyEx (GUI) to browse namespaces and see attributes. Open the `_RedLoader/Game` dlls.
- `ilspycmd -t <Full.Type.Name> -r "$G" "$G/Sons.dll"` decompiles one type of the interop (signatures + stubs + attributes).
- `ilspycmd -p -o out "$GAME/_RedLoader/net6/SonsSdk.dll"` decompiles the SDK into a project. **The SDK and RedLoader are managed code**: read them to learn exactly what an SDK helper does (event timing, what `ItemBuilder` clones, which hooks the SDK patches). Many facts in this skill were found that way.

### Attributes that tell you about native code

Il2CppInterop adds two attributes to every method:

```csharp
[CallerCount(0)]
[CachedScanResults(RefRangeStart = 0, RefRangeEnd = 0, XrefRangeStart = 125457, XrefRangeEnd = 125467, ...)]
public unsafe void CheckStructureImpact(Collider other)
```

`CallerCount` is the number of direct native call sites found. **`CallerCount(0)` is a warning sign**: the method may be inlined everywhere (a Harmony patch will never fire), or only called virtually, by a delegate/UnityEvent, or by Unity messages. `weaponInfo.CheckStructureImpact` has `CallerCount(0)` and indeed patching it does nothing ([05](05-il2cpp-gotchas.md#harmony)). Check it before you build a feature on a patch, then confirm with a log line in the running game.

What the generated names in a dump mean (`_field`, `_k__BackingField`, `d__12`, `Il2CppSystem.*`): table in [05](05-il2cpp-gotchas.md#how-the-wrappers-behave).

### Native method bodies (not tried in this skill)

When names and probes are not enough, the real logic can be read from `GameAssembly.dll` with the game's `global-metadata.dat`:

- **Cpp2IL** outputs analysed pseudo-assembly (ISIL) and, for simple methods, approximate C#.
- **Il2CppDumper** + **Ghidra** (or IDA) with the dumper's script names every function and gives readable pseudo-C.

You get control flow and which fields a method reads, not the original C#. Work one method at a time (for example whether a check reads `_alwaysRelevant`) and confirm the conclusion in the running game. Never recompile: patch with Harmony. Someone else's "decompiled" `.cs` of the interop dlls is stubs only (`il2cpp_runtime_invoke`), not bodies.

## 2. Dynamic: the running game

### UnityExplorer

UnityExplorer_Sons 4.9.4 (install and files: [01](01-prerequisites.md#tools)). Scene explorer (including `DontDestroyOnLoad`), inspector with live field editing, C# console, method hooks, freecam. Use it to:

- find the object hierarchy of a prefab or structure (which child has the collider, the renderer, the `BoltEntity`),
- read field values to learn what they mean (`_startDisabled`, `_activeRadius`, layers),
- try a call before writing code.

Remove it from `Mods/` when you are done.

### Probes and the live bridge

When you need to know *when* something runs or *what* a value is during an action, write a probe: a small test mod or a live script that patches the method with a logging postfix, runs the action, and prints the result. See [09-testing](09-testing.md). Typical questions a probe answers in minutes:

- Is this method called at all? (inlining, wrong overload)
- Which of `Awake`, `Start`, `OnEnable`, `Attached` runs first, and how many times (single player vs multiplayer)?
- What does the game pass to it (log arguments)?
- What is the object's hierarchy after the async model load?

The F1 console's SDK and vanilla commands (`dump`, `xfreecam`, `_gotoCoords`...) are listed in [03](03-sdk-api.md#logging-and-commands).

## 3. Data you can enumerate

| What | How |
|---|---|
| Items | `ItemDatabaseManager.Items` / `ItemById(id)`; `SonsSdk.ItemTools.Identifiers` has named constants; console `dump items` |
| Characters, prefabs | console `dump characters`, `dump prefabs` ([03](03-sdk-api.md#logging-and-commands)) |
| Recipes | `CraftingSystem._recipeDatabase._recipes` (craft), `StructureCraftingSystem` recipes (blueprints), `CustomBlueprintManager.GetProcessedRecipes()` |
| FMOD events | `FMOD_StudioSystem.DumpAllEvents()` or `System.getBankList` → `getEventList` → `getPath` ([04](cookbook/sound-vfx.md#sound)) |
| Addressables | `AssetLoaders.PrintAllAddressables()` |
| Localization keys | `LocalizationTools.*Table` (string tables: Items, Menus, Hints...) |
| Interaction icon ids | `UiManager._instance._elements` |
| Bolt prefabs / serializers | `dumpboltserializers`, `BoltFactories`, `Bolt.PrefabDatabase` |
| Locales | `StreamingAssets/aa/catalog.json` |
| Audio sample names | FMOD banks in `StreamingAssets/*.bank` (FSB5 inside; a tool like vgmstream can list them) |
| Your mod's save data | `ModSaveData.json` inside the save slot's `SaveData.zip` |

Don't enumerate every object with `Resources.FindObjectsOfTypeAll<Object>()`: ask for a specific type ([08](08-performance.md#measured-costs-redloader-086-a-normal-save)).

## 4. Other mods

- Read other mods' public API by referencing their dll ([02](02-project-setup.md#references)) or by decompiling them with ilspycmd. Respect their licenses.
- **Reviewing a mod before you install or host it.** Extract each zip into its own new folder (a mod is normally just `Mods/<Name>.dll` + `Mods/<Name>/manifest.json`; anything else needs a reason), decompile with `ilspycmd -p -o out <dll>` and search the source for: `Process`, `WebClient`/`HttpClient`/`UnityWebRequest`/`Socket` and URLs, `File.`/`Directory.`, `Registry`, `Environment.`, `Assembly.Load`, `FromBase64String`, `DllImport`/`Marshal`, `AppDomain`, `Reflection.Emit`, `PlayerPrefs`, `Application.OpenURL`. A gameplay mod needs none of these (reflection on game types is fine). Then list the Harmony targets and compare them with the description, and check the per-frame code for scene scans.
- To find a type of another mod at runtime use `AppDomain.CurrentDomain.GetAssemblies()` ([05](05-il2cpp-gotchas.md#finding-types-at-runtime)).

## 5. Write it down

Keep a running notes file in your project with every verified fact (type, field, what it does, how you checked). It is the cheapest insurance against repeating an hour of probing, and it is how this skill was built.
