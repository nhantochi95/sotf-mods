# 01. Prerequisites and environment

Read when: installing RedLoader or the dev tools, looking up game facts (AppID, Unity version, save and log locations), or RedLoader does not load at all.
Sections: [The game](#the-game), [RedLoader](#redloader), [Tools](#tools), [Community references](#community-references)

Everything below was checked against RedLoader 0.8.6 and the current Steam build of Sons of the Forest (late 2026).

## The game

| Fact | Value |
|---|---|
| Steam AppID | `1326470` (dedicated server: `2465200`) |
| Engine | Unity 2022.2.16f1, IL2CPP (no managed game code, only native `GameAssembly.dll`) |
| Render pipeline | HDRP |
| Last content patch | 15 Jan 2025. The game is effectively frozen, so APIs stay stable |
| Default install | `C:\Program Files (x86)\Steam\steamapps\common\Sons Of The Forest` (called `<GameDir>` / `$GAME` from here on) |
| Saves | `%USERPROFILE%\AppData\LocalLow\Endnight\SonsOfTheForest\Saves\<steamid>\SinglePlayer\<slot>` (multiplayer saves sit next to `SinglePlayer`) |
| Unity logs | `%USERPROFILE%\AppData\LocalLow\Endnight\SonsOfTheForest\Player.log`, `Player-prev.log` (which log to read when: [09](09-testing.md#log-files)) |
| Game settings | same folder as `Player.log`: `SonsGameSettings.cfg` (JSON, rewritten when the game exits) |
| PlayerPrefs | `HKCU\Software\Endnight\SonsOfTheForest` (shared by every copy of the game on the PC) |

## RedLoader

RedLoader is the mod loader (a MelonLoader fork with a Sons-specific SDK, `SonsSdk`). Source: https://github.com/ToniMacaroni/RedLoader, docs: https://tonimacaroni.github.io/RedLoader/.

- Latest version **0.8.6** (26 Feb 2025). Last commit Mar 2025: the project is inactive, so treat 0.8.6 as the final target. What to do if the game or loader updates anyway: [12](12-maintenance.md#the-platform-is-frozen-for-now).
- **0.8.0 was a rewrite.** Mods built against 0.7.x need to be rebuilt and usually changed.
- 0.8.2 added manifest limits for loader/game version and made the console hidden by default.
- 0.8.6 added a bigger `ItemBuilder`, a script loader (do not use it, see [09](09-testing.md#the-live-bridge)), `_Redloader/info.json` and a ReShade fix.

### Install

1. Download `Redloader.zip` from the GitHub releases.
2. Extract it into `<GameDir>`. You get `_Redloader/`, `version.dll` and `doorstop_config.ini` (Unity Doorstop injects the loader through `version.dll`).
3. Start the game once. The first start generates the interop assemblies (235 dlls in `_Redloader/Game`) and takes a few minutes.

The RedManager installer (linked from the RedLoader docs) does the same and can also install extras such as UnityExplorer.

### Folder layout after install

```
<GameDir>/
  _Redloader/             (shows as _Redloader or _RedLoader; Windows is case insensitive)
    net6/                 RedLoader.dll, SonsSdk.dll, 0Harmony.dll, Il2CppInterop.*.dll ...
    Game/                 generated interop dlls of the game: Sons.dll, Endnight.dll, bolt.dll, UnityEngine.*.dll ...
    info.json             {"version":"0.8.6"}
    Latest.log            this session's log (overwritten on every start)
    ErrorLog.log          fatal loader errors
  Mods/                   <Name>.dll + <Name>/manifest.json (folder name = assembly name)
  Libs/                   shared libraries (LoaderEnvironment.LibsDirectory)
  UserData/               _Redloader.cfg and each mod's .cfg
  Scripts/                script loader folder (unused)
```

### `UserData/_Redloader.cfg`

```
[core]
show_console = false          # true opens the loader console window
redirect_unity_logs = false   # true copies Unity's log into Latest.log
readable_exceptions = false
enable_script_loader = false  # leave it false
dump_assemblies = false
[il2cppinteropmanager]
update_interop_assemblies = true
```

Command line: `--enable-console` also opens the console. Other SDK command line options: [03](03-sdk-api.md#command-line-and-boot-file-verified-in-sdkentrypoint).

### Known loader issues (GitHub issues)

| Issue | Symptom | Fix |
|---|---|---|
| #49 | First starts take ~9 minutes | Windows Defender cloud-scans the 235 interop dlls. Add a Defender exclusion for `<GameDir>` |
| #48 | After some July 2026 Windows updates RedLoader stops loading (no MODS button on the title screen) | Open; check the issue for workarounds |
| #46 | Antivirus false positives | Exclusion |
| #44 | 0.8+ does not run on Linux Docker dedicated servers | None |

Native crashes (Event Viewer, crash dumps): [05](05-il2cpp-gotchas.md#native-crashes).

## Tools

| Tool | Why | Notes |
|---|---|---|
| .NET SDK (6 or newer; 10 works) | build mods | mods target `net6`. `winget install Microsoft.DotNet.SDK.10` |
| `RedLoader.Templates` 1.2.7 | project template | `dotnet new install RedLoader.Templates@1.2.7` ([02](02-project-setup.md#option-a-the-official-template)) |
| dnSpyEx | browse game signatures | the original dnSpy is archived; use https://github.com/dnSpyEx/dnSpy |
| ilspycmd | decompile from the command line (SDK, loader) | `dotnet tool install -g ilspycmd` |
| TypeDump | fast signature dumps of interop dlls | in this skill: [`scripts/TypeDump`](../scripts/TypeDump) ([06](06-reverse-engineering.md#typedump-in-this-skill)) |
| UnityExplorer_Sons 4.9.4 | runtime scene explorer, inspector, C# REPL, freecam | works on 0.8.6. Files: `Mods/UnityExplorer.dll`, `Mods/UnityExplorer/manifest.json`, `Libs/UniverseLib.IL2CPP.Interop.dll`. F7 toggles it. Adds ~10 s to startup. Never ship it as a dependency. Usage: [06](06-reverse-engineering.md#unityexplorer) |
| Git Bash (Windows) | run the helper scripts | `scripts/*.sh` assume Git Bash |
| Python 3 | publish scripts | standard library only |

## Community references

- RedLoader docs (articles): https://tonimacaroni.github.io/RedLoader/
- Community tutorials: https://imaxel0.github.io/sotf-mods-tutorials/ (SUI chapter 6, AssetBundles chapter 7, Harmony chapter 8). Known mistakes there: `LocalPlayer` lives in `TheForest.Utils`, not `Sons`; debug commands must be `static`; the manual steps to add `Sons.dll` are no longer needed with the template.
- Mod hosting: https://sotf-mods.com/ ([11](11-publishing.md))
