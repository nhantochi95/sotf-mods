# 02. Project setup, build and packaging

Read when: creating a mod project, building it, a game type "does not exist" (missing assembly reference), writing `manifest.json`, or making the release zip.
Sections: [Option A: the official template](#option-a-the-official-template), [Option B: the files in this skill](#option-b-the-files-in-this-skill), [References](#references), [manifest.json](#manifestjson), [Release packaging](#release-packaging), [Asset bundles with game components](#asset-bundles-with-game-components), [Repository hygiene](#repository-hygiene)

## Option A: the official template

```
dotnet new install RedLoader.Templates@1.2.7
dotnet new sotfmod -n MyMod -g "<GameDir>" -o MyMod -c false
cd MyMod
dotnet build -c Release
```

- `-g` sets `GameDir`, `-c false` drops the template's comments.
- It generates `MyMod.cs`, `Config.cs`, `MyModUi.cs`, `MyMod.csproj`, `MyMod.csproj.user` (holds `GameDir`, keep it out of git), `MyMod.sln`, `Directory.Build.targets`, `run/RunGame.run.xml` and `manifest.json`.
- Delete `Config.cs`, `*Ui.cs` and the run config if the mod doesn't need them.
- The generated `manifest.json` has a `$schema` URL that returns 404. Remove that line.
- The template's `Directory.Build.targets` is Apache-2.0 (RedLoader.Templates). It copies the build to `<GameDir>/Mods` and makes the release zip.

## Option B: the files in this skill

[`templates/`](../templates) has a minimal, MIT-licensed project that builds with 0 warnings against RedLoader 0.8.6:

| File | What it does |
|---|---|
| `MyMod.csproj` | net6, references the loader and the common game dlls with `Private=false`, `DebugType none` in Release, a default `GameDir` |
| `Directory.Build.targets` | after every build copies `MyMod.dll` (+pdb) to `<GameDir>/Mods/` and `manifest.json` to `<GameDir>/Mods/MyMod/`; in Release also writes `ReleaseBuild/MyMod.zip` |
| `manifest.json` | the manifest |
| `MyMod.cs` | a `SonsMod` with an idempotent `Setup()`, a save, a throttled tick and a debug command |
| `Net.cs` | a host-authoritative `Packets.NetEvent` |
| `gitignore.template` | rename to `.gitignore` |
| `README.template.md`, `CHANGELOG.template.md` | player-facing docs |

Rename `MyMod` everywhere (file names, namespace, manifest `id`, `Net.Id`).

```
dotnet build -p:GameDir="<GameDir>"                         debug build, copied to the game
dotnet build -c Release -p:GameDir="<GameDir>"              release build + ReleaseBuild/MyMod.zip
dotnet build -p:DisableCopyToGame=True                      build only (the game folder is not touched)
dotnet build -c Release -p:SolutionDir="<project folder>\"  release without a .sln
```

Mods are not hot-reloaded: a new build takes effect on the next start. How to restart safely and how to experiment without restarting: [09](09-testing.md#the-test-loop).

## References

The interop dlls in `<GameDir>/_RedLoader/Game` are generated on your machine. Never commit or ship them. Reference them with `HintPath` and `<Private>false</Private>` so they are not copied to the output:

```xml
<Reference Include="Sons.Ai.Vail"><HintPath>$(GameDir)\_RedLoader\Game\Sons.Ai.Vail.dll</HintPath><Private>false</Private></Reference>
```

Where common types live (verified):

| Type | Assembly |
|---|---|
| `TheForest.Utils.LocalPlayer`, most gameplay (`Resin3dPrinter`, `CookingPotController`, `GenericMeleeWeaponController`) | `Sons.dll` |
| `Sons.Items.Core.ItemData`, `Sons.Items.Core.ItemDatabaseManager` | `Sons.Item.dll` |
| `Sons.Input.InputSystem` (game wrapper) | `Sons.Input.dll` |
| `UnityEngine.InputSystem.*` (Unity Input System) | `Unity.InputSystem.dll` |
| `Sons.Save.SaveGameManager` | `Sons.Save.dll` |
| `Sons.Ai.Vail.VailActor` | `Sons.Ai.Vail.dll` |
| `Sons.Gameplay.StatusEffects` | `Sons.Gameplay.StatusEffects.dll` |
| `Sons.Physics.WaterUtilities` | `Sons.Physics.dll` |
| `Sons.Weapon.*` (`DamageNode`, `ImpactEffectManager`, impact interfaces) | `Sons.Weapon.dll` |
| `BoltNetwork`, `BoltEntity` | `bolt.dll`, `bolt.user.dll`, `Bolt.Unity.dll` |
| `UdpKit.UdpPacket` (needed by `Packets.NetEvent.Read`) | `udpkit.dll` |
| `FMOD_StudioSystem` (global namespace), `FMODUnity.RuntimeUtils` | `FMOD.Unity.dll` |
| `UnityEngine.Localization.Settings.LocalizationSettings` | `Unity.Localization.dll` |
| `ImageConversion.LoadImage` | `UnityEngine.ImageConversionModule.dll` |
| `ScreenCapture` | `UnityEngine.ScreenCaptureModule.dll` |
| `ParticleSystem`, `ParticleSystemRenderer` | `UnityEngine.ParticleSystemModule.dll` |
| TextMeshPro (`TMPro.TextMeshProUGUI`) | `Unity.TextMeshPro.dll` |
| `Sons.Crafting.Structures.*` (`StructureCraftingSystem`, `StructureCraftingNode`, `ScrewStructureDestruction`, `ScrewStructureManager`), `Sons.Crafting.CraftingSystem`, `Sons.Gameplay.Gardening.GardenPlot`, `Sons.Gameplay.PickUp`, `Sons.Player.InventoryProps`, `HudGui` | `Sons.dll` |
| `Construction.StructureDestructionManager`, `Construction.ScrewStructureLinker`, `Construction.EnvironmentCleanupManager` | `Sons.Construction.dll` |
| `Sons.Gui.UiManager`, `Sons.Gui.Input.LinkUiElement`, `Sons.Gui.RobbyWorldUi` | `Sons.Gui.dll` |
| `Sons.Electricity.PowerGrid` | `Sons.Electricity.dll` |
| `Sons.Atmosphere.SeasonsManager` | `Sons.Atmosphere.dll` |
| `Sons.Items.Core.ItemRenderable` | `Sons.Item.dll` |
| `Endnight.Rendering.AssetReferenceRenderable` | `Endnight.dll` |
| `Bolt.PrefabDatabase` | `bolt.dll` |

When a type is missing, search for it with TypeDump (`-f <name>`) across `_RedLoader/Game/*.dll` ([06](06-reverse-engineering.md#typedump-in-this-skill)). Don't `grep -r` the whole game folder: it is huge and slow.

**Other mods' dlls.** To read the public API of another mod (for compatibility, or from a test mod), reference `$(GameDir)\Mods\Other.dll` with `Private=false` and declare it in `dependencies` only if your mod cannot run without it. Respect the other mod's license.

## manifest.json

Read from `Mods/<AssemblyName>/manifest.json`, so the folder name must match the dll name. Fields (`SonsSdk/ManifestData.cs`):

| Field | Notes |
|---|---|
| `id` | required in practice. Unique, no spaces. Shown in the MODS menu when `name` is empty. Never change it after release |
| `name`, `author` | shown in the MODS menu of the title screen (with `version`) |
| `description`, `url` | metadata (`url` can point to the source repo) |
| `version` | required in practice. SemVer ([12](12-maintenance.md#versioning)) |
| `type` | `Mod` or `Library`. A `Library` placed in `Mods/` logs an error: libraries go to `Libs/` |
| `platform` | default `Client`. `Client` is not loaded on a dedicated server, `Server` is not loaded on a client, any other value (use `Universal`) loads on both ([07](07-multiplayer.md#dedicated-servers)) |
| `loaderVersion` | **validated**: the mod is refused if it is higher than the installed loader. Use `0.8.6` |
| `gameVersion` | not validated |
| `dependencies` | array of mod ids that must be present |
| `priority` | int, load/callback order |
| `logColor` | color of the mod's log prefix |

Leave out `$schema`.

## Release packaging

The release zip must extract into `<GameDir>` directly:

```
MyMod.zip
  Mods/MyMod.dll
  Mods/MyMod/manifest.json
  Mods/MyMod/...            (optional data files: asset bundles, sounds)
```

- No pdb, no interop dlls, no `0Harmony.dll`, no `UnityExplorer`, no dev or test mods, no test files. Keep it small: dll + manifest + required data files.
- **Set `<DebugType Condition="'$(Configuration)' == 'Release'">none</DebugType>`.** A normal Release build embeds the full pdb path (which contains the Windows user name) into the dll. Check with `strings MyMod.dll | grep -i users` (or `strings ReleaseBuild/*.zip`) before publishing: it must find nothing.
- Embedded resources (PNG atlases, sound files) are fine: `<EmbeddedResource Include="Assets\icons.png" />`, read with `AssetLoaders.LoadTextureFromAssembly(asm, "MyMod.Assets.icons.png")` or `Assembly.GetManifestResourceStream`.

## Asset bundles with game components

How the SDK author ships complex structures, storage and UI prefabs *(from Toni Macaroni's bundles, inspected; the Unity-side tooling is inferred, not tested by us)*:

- Build the bundle in **Unity 2022.2.16f1** (the game's version) in a project that holds stand-in scripts for the game's classes, with the **same assembly names** (`Sons`, `Endnight`, `bolt`, `Sons.Construction`, `Sons.Gui`, `Sons.Item`...), namespaces, class names and serialized field names. Project rippers produce such stubs; his projects also hold game prefabs exported from the game and edited.
- On load, Unity binds those scripts to the live Il2Cpp classes. A `StructureRecipe` ScriptableObject comes out of `bundle.LoadAsset("x").Cast<StructureRecipe>()` fully filled (id, ingredients, place mode, node and built prefabs, Bolt prefab id, book image, sound), and its prefabs already carry `StructureCraftingNode`, `StructureCraftingNodeIngredient`, `ScrewStructure`, `ScrewStructureDestruction`, a `BoltEntity` with `_prefabId`, `ItemStorageController` hook points, `LinkUiElement`s or TextMeshPro text. Fields you would otherwise set by hand (and get wrong) are authored visually.
- Materials should use the game's shaders; a model that renders black needs a game shader ([03](03-sdk-api.md#assetloaders)).
- Embed the bundle in the dll and load it with `AssetLoaders.LoadBundleFromAssembly` ([03](03-sdk-api.md#assetloaders)).
- His mods register those recipes and prefabs only in `OnGameActivated`. Keep our rules: register before structures deserialize and before a client receives entities ([crafting-structures](cookbook/crafting-structures.md#custom-blueprint-structures), [07](07-multiplayer.md#clients-receive-entities-while-loading)).

## Repository hygiene

`.gitignore` (template: [`templates/gitignore.template`](../templates/gitignore.template)): `bin/ obj/ ReleaseBuild/ *.zip *.user *.pdb .vs/ .idea/ .run/`. Never commit `*.csproj.user` (it holds the local game path), interop dlls, API keys, logs, saves, or screenshots that show a Steam name. Keep test probes and dev-only mods out of the published zip. The check to run before every push: [12](12-maintenance.md#keeping-the-public-repo-clean).
