---
name: sotf-game-test-harness
description: >-
  Run safe automated in-game tests, Blueprint Book screenshots, FPS benchmarks,
  uninstall persistence audits, crash/OOM triage, and hands-on demo save preparation
  for SOTF mods using throwaway save copies (0999...). Use whenever testing a mod
  in Sons Of The Forest or diagnosing a load/runtime crash.
---

# SOTF In-Game Test Harness & Crash Triage Runbook

## 1. Non-Negotiable Safety Protocol
1. Notify the user **before** launching `SonsOfTheForest.exe`.
2. Check `GAME_LOCK.md` is `FREE` and `SonsOfTheForest` is not running; acquire lock before touching `Mods\` or launching, and always restore `FREE` in `finally`.
3. Never touch real saves: copy a source save into a throwaway slot (`SinglePlayer\0999...`), hash all real saves (SHA256) before and after, restore `SonsGameSettings.cfg` and `HKCU\Software\Endnight\SonsOfTheForest`, remove harness/test DLLs from `Mods\`, and delete throwaway saves unless keeping a user demo slot.
4. Wait 3+ seconds between consecutive game launches (8+ seconds if `SotfHouseBlueprints` is installed) so Windows releases ~10 GB private commit memory. When running multi-launch automated tests that do not need heavy unrelated mods, temporarily park `SotfHouseBlueprints.dll` / `SotfHouseBlueprints` with `Move-Item` into a temp folder and always restore in `finally` (avoid `Remove-Item -Recurse` in inline shell commands).

## 2. Zero-Dependency Harness Pattern
- Keep `TestHarness.csproj` free of compile-time references to the mod under test (query recipes/structures via `ConstructionTools.GetRecipe(id)`, `StructureCraftingNode`, `ScrewStructure`, `BlueprintBookController`). The same harness DLL then runs seamlessly in both with-mod and `-NoMod` uninstall tests.
- Standard 4-stage verification chain:
  1. `cycle1` (`-SourceSave ... -KeepSave`): open book & screenshot page, interactive placement (`PlaceStructureInteractive`) on terrain + wooden surface (`TableRecipe`, excluding `HangGlider`), place half-built pair well separated (`>= 3 m`) from finished pair, day/night shots (`HDAdditionalCameraData` copied onto test camera!), measure FPS (VSync off), save, `PauseMenu.QuitToTitleSkipConfirm()`, reload same slot in same session via `SinglePlayerLoadPanel.LoadSlotActivated`, verify 0 duplicate book pages and `0.00 m` persistence.
  2. `reload_and_break` (`-KeepSave`, do NOT save at end): cold restart persistence check, cold FPS, destroy finished items and diff nearby `Sons.Gameplay.PickUp` counts by `_itemId`.
  3. `nomod` (`-NoMod -KeepSave`): baseline FPS without mod, verify clean load with 0 crashes/errors, record what vanished, save without mod.
  4. `reinstalled` (omit `-KeepSave` to clean up): reload with mod reinstalled and record what stays permanently lost → update `removeNote` in `sotf-mod-launcher/mods.json`.
- **Multi-surface `placement_audit` mode:** When verifying interactive placement across surfaces, test:
  1. All ground-placeable items on verified flat meadow (cancel each node immediately after spawning so all items share flat ground — avoid extending grids north past `z >= 1025` near `(1560, 1020)` where terrain drops into a cliff/valley).
  2. Wall-only items rejecting flat ground (`rejected = True`).
  3. Tabletop items on vanilla `TableRecipe` (`dy > 0.55 m`) and stacked on built thin rugs (`dy ≈ 0.02 m`).
  4. Wall/multi-surface items on a static living tree trunk (verify ray hit ignores NPCs/animals) and vanilla `StoneFireplaceRecipe`, plus ceiling suspension under an elevated `TableRecipe`.
  - **IL2CPP destroyed-node gotcha:** Capture `bool nodeSpawned = node != null;` **before** calling `FinishNode(node)` + `WaitForSeconds(...)` (completing a node destroys the `StructureCraftingNode`, turning later `node != null` checks falsely `false`).
  - **Clean framing:** Teleport `LocalPlayer` 3.5–4 m aside out of camera line-of-sight before each `Shot(...)` so player arms/GPS never obstruct the subject.

## 3. Programmatic Blueprint Book Capture
- Equip with `LocalPlayer.Inventory.TryEquip(ItemTools.Identifiers.BlueprintBook, false, false, false)`.
- Setting `_currentPageIndex` + `SwapPageTexture()` alone does NOT refresh labels or pad textures. Run `activeBook.StartCoroutine(activeBook.FlipPageForward(idx))`, then call `SwapPageTexture()`, `UpdateBaseColorMapTexture(_padMaterial)`, `UpdateBaseColorMapTexture(_pageMaterial)`, `UpdatePageLocalization()`, and `UpdatePageObjects()`.

## 4. Hands-On Demo Save & Crash Triage
- To prepare a manual test save for the user: run a short `prepare_demo` mode on a throwaway copy saving into a separate slot (e.g. `0999000010`), stock inventory (`additem 392 15`, `484 30`, `415 10`, `419 6`), remove the harness DLL completely, install target mods (with SHA256 verification), and let the user load that copy slot.
- On any crash/freeze: inspect `_Redloader\Latest.log`, `%USERPROFILE%\AppData\LocalLow\Endnight\SonsOfTheForest\Player-prev.log` (previous crashed session) and `Player.log`, plus `Win32_OperatingSystem` free physical RAM / paging commit (`Could not allocate memory: System out of memory!` indicates commit exhaustion during scene activation, especially when `SotfHouseBlueprints` instantiates 90 prefabs right after a prior game instance closed).
- **Native crashes with zero managed stack trace:** Query Windows Event Viewer (`Get-WinEvent -FilterHashtable @{LogName='Application'; Level=2}` filtered for `SonsOfTheForest|GameAssembly|UnityPlayer|coreclr`) to immediately identify module + exception code:
  - `0xc00000fd` (`GameAssembly.dll`) = Stack Overflow (e.g. Harmony `Prefix` invoking a callback that re-enters the patched method).
  - `0xc0000005` (`GameAssembly.dll` / `coreclr.dll`) = Access violation / null native pointer.
  - `0x80000003` (`UnityPlayer.dll`) = Native breakpoint / OOM abort.

## 5. Reports From Real Play
- **A pass must prove the visible result.** A TV test passed with a black screen because it asked "is playing", not "is there a picture". Assert the state the player sees, and look at the screenshots.
- **Test the wrong moves too:** unfinished floor, weapon in hand, clicking while the ghost is red, opening the tool twice. Aiming perfectly at a perfect floor hid every problem of 0.4.0.
- After a change, compare the text output with the previous run line by line. A lost "blocked" message was the only sign of a regression.
- **While the user's game runs:** do not launch, install or overwrite. Build with `-p:DisableCopyToGame=True`, prepare the harness, then ask them to close the game.
- "Thrown out" is not always a crash. Same process and no Windows error event means a disconnect: ask for the **host's** `Player.log` and `Player-prev.log`, copied before the game is started again.
- Player logs contain Steam IDs and IPs: keep them out of the repo and mask them when printing.
