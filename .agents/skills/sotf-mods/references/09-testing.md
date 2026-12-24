# 09. Testing in the real game

Read when: launching, driving or screenshotting the game for a test, running code in the running game without a restart (live bridge), testing multiplayer with one PC, reading logs, or checking a mod before release.
Sections: [Safety rules (non-negotiable)](#safety-rules-non-negotiable), [The test loop](#the-test-loop), [Test mods (automated checks)](#test-mods-automated-checks), [The live bridge](#the-live-bridge), [Driving the game](#driving-the-game), [Multiplayer tests](#multiplayer-tests), [Release checklist](#release-checklist)

Compiling proves nothing: most bugs in SotF mods only show up in the running game (Il2Cpp casts, async model loads, inlined methods, multiplayer timing). An agent can drive the game itself: launch it, load a save, run a probe, read the log, take a screenshot, close it.

## Safety rules (non-negotiable)

1. **Only close game instances you started.** The user may be playing. Tag your launches (the helper adds `--agent-test` to the command line) and kill only processes whose command line carries the tag. Never `taskkill /IM SonsOfTheForest.exe`.
2. **Don't launch if the game is already running** and it isn't yours: ask, or wait.
3. **Never test on the user's saves.** Copy a save to a dedicated test slot (`Saves/<steamid>/SinglePlayer/<testId>`) and load that.
4. **Restore shared state**: the language PlayerPref (a probe that changes `LocalizationSettings.SelectedLocale` makes the player's own game open in that language: set it back, then `PlayerPrefs.Save()`), `SonsGameSettings.cfg`, anything a probe changed.
5. **Clean up**: remove probe dlls from `Mods/`, live dlls from `Scripts/`, dev-only mods (UnityExplorer, the live bridge) before you hand the game back, and leave no test files in the mod's repo.

## The test loop

```
scripts/sotf-test.sh launch <testSlot>       start a tagged instance and load the save
scripts/sotf-test.sh wait                    wait for "=== Game Scene Initialized ===" in Latest.log
scripts/sotf-test.sh errors                  exceptions and errors of this run
scripts/sotf-test.sh shot out.png            screenshot of the game window
scripts/sotf-test.sh stop                    kill tagged instances only
```

`GAME`, `STEAM` and `RES` env vars override the defaults ([`scripts/sotf-test.sh`](../scripts/sotf-test.sh)). A typical cycle:

1. `dotnet build` (copies the dll to `Mods/`). **Mods are not hot-reloaded**: a new build takes effect on the next start, so close your own test instance (never a game the user started), build, start again. For quick experiments without restarting use [the live bridge](#the-live-bridge).
2. Launch with `--savegame <slot>` (RedLoader loads the single player slot directly; launch options and timings: [03](03-sdk-api.md#command-line-and-boot-file-verified-in-sdkentrypoint)).
3. Exercise the feature (probe, live script or input simulation).
4. Read `Latest.log`; screenshot if the result is visual.
5. Stop your instance.

Startup shortcut: `<GameDir>/boot.txt` ([03](03-sdk-api.md#command-line-and-boot-file-verified-in-sdkentrypoint)).

### Log files

| File | What |
|---|---|
| `<GameDir>/_RedLoader/Latest.log` | RedLoader and mod output (`RLog`, `Log`), managed exceptions. Overwritten each start |
| `<GameDir>/_RedLoader/ErrorLog.log` | fatal loader errors; check it when the game dies without a trace |
| `%USERPROFILE%/AppData/LocalLow/Endnight/SonsOfTheForest/Player.log` | Unity's log (`redirect_unity_logs` copies it into Latest.log) |
| Event Viewer → Application (1000/1026) | native crashes |

`grep` for your log prefix (`[mymod]`, `[test]`, `[live]`, [03](03-sdk-api.md#logging-and-commands)). Check that the log file's modification time is newer than your launch before trusting it.

## Test mods (automated checks)

A separate test mod that references your mod's dll (`<Reference>` to `Mods/MyMod.dll`, `Private=false`) and runs a coroutine in `OnGameStart`:

```csharp
protected override void OnGameStart() => Run().RunCoro();
static IEnumerator Run()
{
    yield return new WaitForSeconds(10f);
    var ok = MyMod.Something() == expected;
    RLog.Msg(ok ? "[test] PASS something" : "[test] FAIL something");
    Application.Quit();
}
```

Then `grep "\[test\]" Latest.log`. Build test mods with `-p:DisableCopyToGame=True` except when you run them, and delete them from `Mods/` afterwards. Never ship them.

Saving from a test: `Sons.Save.SaveGameManager.Save(SaveGameType.SinglePlayer, name, slotId)`. A full save/load round trip is: change state → save → quit → launch with the same slot → check state.

## The live bridge

Restarting costs 1–2 minutes. The live bridge runs new code in the running game in ~5 s:

- [`scripts/live/LiveBridge`](../scripts/live/LiveBridge) is a dev-only mod. Every 30 frames it checks `<GameDir>/Scripts/Live.dll`; when the file changes it `Assembly.Load`s it and calls `Live.Start()` on the main thread.
- [`scripts/live/Live`](../scripts/live/Live): write the experiment in `Body()` (an `IEnumerator`, so `yield return new WaitForSeconds(...)` works). `Log(x)` prints `[live] x`; exceptions print `[live] EXC`. Helpers: `Look`, `Aim`, `Shot`, `KeySet`, `Press`, `LeftClick`, `Click(label)`, `Ground`, `Find`, `Dump`, `Field`. Output files go to `%TEMP%/sotf-live`.
- `scripts/live/Live/run.sh` (game running): builds, moves the dll into `Scripts/` atomically, waits for `[live] done` and prints the new log lines. Env: `GAME`, `PAT` (extra regex to show), `WAIT` (seconds).

Facts:

- Loading the same assembly name repeatedly works. Your **mods** are not reloaded: a mod change still needs a restart.
- Whatever a live script leaves alive (Harmony patches, objects, coroutines, event subscriptions) stays alive. Undo it in the script. Harmony ids per run, and what must never be patched or built live (`LayoutItem`, `AssetReferenceRenderable`, recipes): [05](05-il2cpp-gotchas.md#harmony-in-hot-reloaded-probes).
- The live script can reference `public` members of your mods (`Mods/*.dll`).
- Large probes (hundreds of lines, many patches) can kill the game with `Internal CLR error`. After ~30 reloads in one session coreclr may crash: restart then.
- Some sessions are much less forgiving: during the Wingsuit work, loading the live script a **second** time after a launch crashed the game every time, and so did `Assembly.Load` of a rebuilt mod dll. What worked: load the live script **once** per launch and make it a long-running command loop that reads a command file (`tp x z`, `shot name`, `con <console command>`...), so every new test is a line in a file, not a reload.
- The live script compiles its **own copy** of any source file you include from your mod, so its statics are not the mod's. To read or set the running mod's state, use reflection on the mod's assembly (`typeof(MyMod.SomeType).Assembly.GetType(...)`), or reference the mod dll and touch only `public` members.
- **Tune with the game open.** Make offsets, speeds and volumes `public static` in the mod, and let a live script set them from a small text file (`Name=x,y,z`) it reads on every run. Seat positions, hand grips and panel placement are then tuned in seconds instead of one restart (2-4 minutes, more in co-op) per try. Batch code changes before a restart.
- Measure model parts with orthographic views: a live camera set to `orthographic` with a known `orthographicSize`, looking down each axis, gives sizes in metres from a screenshot.
- **Don't use RedLoader's own script loader** (`enable_script_loader`, `Scripts/` + `RedScript`): it requires a pdb, and with one it crashed at startup with `Internal CLR error (0x80131506)` in `RedScriptManager.GetTypesSafe`.

## Driving the game

### Moving and setting up

- Teleport: `LocalPlayer.Transform.position = p` (caves/bunkers: `DebugConsole.Instance._gotoCoords("x y z")`). Snap to the terrain (`Terrain.activeTerrain.SampleHeight`) or you land in tree tops.
- `DebugConsole.Instance._godmode("on")`, `._setTimeOfDay("...")`; vitals with `LocalPlayer.Vitals.SetFullHealth()`. Godmode refills hydration and other vitals by itself: turn it off before testing anything that changes them.
- Skip the intro cutscene: `CutsceneManager.SkipActiveCutscene()` (`IsInWorld` is false during it).
- Spawn a named character for a test: `CharacterManager.Instance.DebugAddCharacter("misspuffy")` (also `"creepyvirginia"`, `"fatfemale"`, `"FemaleCannibal 3"`); `GetDefinition(name)._variations.Count` gives its variations. Spawn any item, including ones marked not spawnable: [player-inventory-items](cookbook/player-inventory-items.md#inventory) *(from Toni Macaroni's mods, not tested in game)*.
- Draw markers, lines and boxes in the world to see what your code computes: [sound-vfx](cookbook/sound-vfx.md#debug-and-highlight-visuals).
- Night tests spawn creepy mutants that attack nearby actors: `ForceDeath()` actors with `ClassId == 2` for deterministic results.
- Item models load asynchronously: after spawning, wait (or loop) until a `Renderer` exists and bounds are non-zero before measuring or scaling.

### Aiming the camera

The view is driven by `SimpleMouseRotator` on the player body (yaw) and camera (pitch); `Camera.main.LookAt` gets overwritten. To look at a point set both rotations and then `r._originalRotation = Quaternion.identity; r.GrabCurrentRotation();` (the rotator adds the saved original rotation). `Live.Look(target)` does this; `Live.Aim(target)` turns with queued mouse deltas like a player.

### Input simulation

- The game uses the Unity Input System. Queue device state:

```csharp
InputSystem.QueueStateEvent(Mouse.current, new MouseState { buttons = 1 });
yield return new WaitForSeconds(0.1f);
InputSystem.QueueStateEvent(Mouse.current, new MouseState());
```

- **Bring the game window to the foreground first** (`SetForegroundWindow` from user32 on the game's window; Windows ignores it when the calling shell is not in the foreground, and then mouse and keys go nowhere. What works: `$s = New-Object -ComObject WScript.Shell; $s.SendKeys('%'); $s.AppActivate($gamePid)`), or make input work unfocused: `InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus` and re-enable devices (`InputSystem.EnableDevice`). Without that a background game ignores queued input.
- Mouse deltas: `new MouseState { delta = new Vector2(dx, dy) }` per frame.
- Keyboard: plain keyboard state events were not picked up; `Live.KeySet` writes the key bit directly into a `StateEvent` of `Keyboard.current`. Typed text: `InputSystem.QueueTextEvent(Keyboard.current, c)`. As a last resort, OS-level `keybd_event` with the key's scan code (focused window only).
- UI buttons: invoke them directly (`button.onClick.Invoke()`); `Live.Click("Label")` finds a button by its TextMeshPro label.
- Hover without a real mouse: `InputState.Change(Mouse.current.position, new Vector2(x, y))` moves the Input System pointer; the UI's `OnPointerEnter` and your own `RectangleContainsScreenPoint` checks both follow it.

### Screenshots

- From inside: `ScreenCapture.CaptureScreenshot(path)` (`UnityEngine.ScreenCaptureModule`), then wait ~0.5 s for the file.
- For a custom angle, create your own `Camera` with a higher `depth` and `cullingMask = Camera.main.cullingMask`; for the inventory, `CopyFrom` the highest-depth camera (`InventoryCamera`). Freecam plus moving `Camera.main` can leave the view stuck.
- From outside: [`scripts/winshot.ps1`](../scripts/winshot.ps1) captures the game window with `PrintWindow` (`sotf-test.sh shot`).
- **A visible test game without a visible window**: start a second game copy on a hidden Windows desktop (`CreateDesktop` + `CreateProcess` with `STARTUPINFO.lpDesktop`). It renders normally, never takes focus or shows on the user's screen, and `PrintWindow` or `ScreenCapture` still work. Keep a process holding a handle to the desktop (e.g. a PowerShell `OpenDesktop` + sleep): when nothing holds it, the desktop can vanish while the game starts and the game exits before writing a log. Pass the game's arguments as a named `-b` parameter to the PowerShell script: a positional value that starts with `-` is taken for a parameter name and dropped.
- For screenshots at a size other than the window's, `Screen.SetResolution(1920, 1080, FullScreenMode.Windowed)` then `ScreenCapture.CaptureScreenshot` (the options scene can put its own resolution back).
- Bunker interiors only render after entering through the door: use outdoor spots for visual checks.
- Look at your screenshots. "The log says it worked" and "it looks right" are different checks.
- For detail checks (a model's eyes, a screen on a machine) render your own camera into a `RenderTexture` and save that: shots from the player's camera keep landing inside fur, foliage or terrain.

### Checking sound loudness

Loudness can be checked without a human: `EventInstance.getChannelGroup` + `getAudibility` gives the final level after distance and mix, and a WASAPI loopback recording of the PC output (Python `soundcard`) with your sound switched on and off gives the dB difference over the game's ambience. Leave timbre ("does it sound right?") to a person.

### Staging NPC photos

For store screenshots and collages of NPCs (armour levels, weapons, squads), render your own camera into a `RenderTexture` from a live script:
- Switch the actor's brain off, freeze the pose (hold one idle bool for a long time), clear any target it would turn to, and place it with `SetPositionAndRotation(pos, rot, true)`.
- Exclude the player's layer from the camera mask and hide the player's renderers; include layer 28 if held item models should show.
- Wait ~0.4 s after changing models or armour before rendering: models stream in.
- Shoot one setting at a time in an empty spot and compose the grid outside the game (PIL), with labels.
- Check bodies before a series: female bodies are topless at armour 0, so start a female row at the first armour level.

## Multiplayer tests

You need a host and a client. Options, from easiest:

1. **Host only, automated**: start hosting from code by clicking the menu: `MultiplayerButton` → `HostButton` → `ContinueButton` → `SavedSlot.OnButton()` → `StartHostButton` → `StartGameButton` (`onClick.Invoke()`, ~5 s between steps). Tests the host path only.
2. **A second PC or a second Steam account** joining normally. The most realistic.
3. **Two copies of the game on one PC** (advanced): a hard-linked copy of the game folder runs as the client in `-batchmode` with `-logFile <path>` (`-nographics` crashes on world load), the host starts first through Steam. Because both copies use the same Steam account, this needs a test-only mod that connects Bolt over plain UDP and accepts the duplicated SteamID; the stock game won't do it. Two instances need a lot of VRAM: lower `QualitySettings.globalTextureMipmapLimit` (e.g. 3) on both before loading the world, Ultra Low graphics.
4. **Local dedicated server** (app 2465200 via SteamCMD): mods need `platform` `Universal`; join by IP ([07](07-multiplayer.md#dedicated-servers)).

Co-op test pitfalls:

- Build the host's and the client's live scripts one after the other (about 15 s apart): parallel builds of the same project collide.
- Keep a headless client near the host's action: Bolt stops syncing far entities ([07](07-multiplayer.md#timing-differences-you-will-hit)).
- A batchmode client can't equip, aim or open menus. Test its actions by calling your mod's own client request path from a live script through reflection (the same function the prompt calls), then check the host and the client logs.
- A batchmode client's camera does not turn when you set the player's rotation or `MainRotator` angles. To test "is the player looking at X", move the player so that the camera's current forward points at X.
- **Tests that must not touch the game you play:** the template's `Directory.Build.targets` copies every build into the real game's `Mods` (the dll, pdb and manifest). Build test versions with `-p:DisableCopyToGame=True` and copy the dll by hand to the test copy and the dedicated server only. A dedicated server (LAN only) plus the batchmode client copy runs with no window at all, so the PC stays usable.
- A live script loads only when its dll changes after the game started: rebuild it once the client is in the world.
- Turn godmode on on both sides first: a host that dies right after loading (cannibals, a fall, a save made in a dangerous spot) stops every in-world tick.

What to check, every time:

- [ ] The client sees everything the host sees (models, states, sounds, prompts), and vice versa.
- [ ] The client can **use** the feature (build, interact, give items), not just watch.
- [ ] A client joining a save that already contains your objects is not kicked (`Could not find game object for [PrefabId` in the client log means an unregistered prefab id).
- [ ] Save on the host, reload, join again: nothing duplicated, nothing lost (client saves too, [07](07-multiplayer.md#saves-in-multiplayer)).
- [ ] No exception spam in either log.

## Release checklist

The one checklist to run before every release (copy it into the release notes or PR). Each line links to where the rule is explained.

Testing ([the test loop](#the-test-loop)):

- [ ] Fresh world and an existing save.
- [ ] Save → quit to desktop → load (cold start), and save → main menu → load (warm start). They behave differently (item registration, statics that survive). Nothing duplicated or lost.
- [ ] Inventory full, player death, night, inside a cave if relevant.
- [ ] Another language (then restore it).
- [ ] Mod settings changed at runtime.
- [ ] `Latest.log` clean of your exceptions after a 10–15 minute session (GC-related crashes show up late, [05](05-il2cpp-gotchas.md#injected-classes-classinjector)).
- [ ] SDK GC workarounds applied if you use `SetupObjectAsCraftingNode` (custom blueprints) or `ItemBuilder.AddInventoryItem` ([05](05-il2cpp-gotchas.md#injected-classes-classinjector)).
- [ ] No measurable frame cost while the feature is idle, no periodic stutter: frame time with the feature active vs mod removed ([08](08-performance.md#measuring-frame-time-and-hitches)).

Multiplayer ([above](#multiplayer-tests), [07](07-multiplayer.md)):

- [ ] Works in single player, as host and as client, and the client can use the feature (build, interact), not just see it. Minimum: host + one client, both joining a save that already contains your objects, plus building/using the feature from the client.
- [ ] A client joining a save that already has your objects isn't kicked or disconnected.
- [ ] The whole multiplayer list above passes.
- [ ] Dedicated server, if you claim support ([07](07-multiplayer.md#dedicated-servers)).

Design ([10](10-quality-and-design.md)):

- [ ] No HUD text spam; state shown in the world with vanilla icons, sounds and models.
- [ ] Every visible string localized (items, blueprint page titles), with an English fallback.

Build and package ([02](02-project-setup.md#release-packaging)):

- [ ] Release build with `DebugType none`; `strings MyMod.dll | grep -i users` finds nothing (no local paths in the dll).
- [ ] `manifest.json`: new `version` (SemVer), `loaderVersion` `0.8.6`, correct `platform`, `id` unchanged ([02](02-project-setup.md#manifestjson)).
- [ ] Zip layout correct: no pdb, no interop or Harmony dlls, no dev mods, no test files.

Docs and cleanup:

- [ ] README (what it does, how it works in game, settings, languages, multiplayer, install) and a player-facing changelog ([10](10-quality-and-design.md#player-facing-docs), [11](11-publishing.md#changelog)).
- [ ] Test mods, probe dlls, development mods and test saves removed from `Mods/`, `Scripts/` and the repo; the user's game state and settings restored ([safety rules](#safety-rules-non-negotiable)).
- [ ] Repo checked for keys, local paths, emails and Steam names before pushing ([12](12-maintenance.md#keeping-the-public-repo-clean)).
