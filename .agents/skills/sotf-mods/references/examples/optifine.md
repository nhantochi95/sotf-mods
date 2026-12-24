# Optifine

Shorter loading screens: the game's loader waits a few fixed seconds after the world is already loaded (0.2 s before each scene step, 1 s before cleanup, 3 s before the final trigger), and Optifine sets those waits to zero. Measured with alternating launches on the same save: 47.9 s to 45.6 s. It also logs every load time and has a frame-time benchmark. Every other engine knob tested (loading priority, upload slices, worker counts, GC, physics sync) gave no gain and was left out: the game already sets them well.

**Repo** [ChoqueCastroLD/sotf-optifine](https://github.com/ChoqueCastroLD/sotf-optifine) · **Version** 1.0.0 · **Multiplayer** optional per player; each machine skips its own waits.

## Contents

[Files](#files) · [Loading](#loading) · [Measuring](#measuring) · [Lessons](#lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Mod.cs): the entry point, settings, debug commands (`optifine_bench`, `optifine_load`, `optifine_dump`).
- [`Config.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Config.cs): `trim_waits` and `load_report`.
- [`Load.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Load.cs): the load timeline and the patches that zero the waits.
- [`Bench.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Bench.cs): the frame-time benchmark and hitch catcher.
- [`Engine.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Engine.cs), [`Core.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Core.cs): a dump of the engine settings the game chose; boot, logging, CSV output.

## Loading

| Technique | Where | How it works |
|---|---|---|
| **Loading** · Zero a fixed wait | [`Load.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Load.cs) | Postfixes on `LoadScene.Initialize` (sets `_delay` and `_cleanupDelay` to 0) and `MainSceneLoadingTrigger.OnEnable` (`_completeWaitTrigger` to 0). `LoadScene.Initialize` runs every frame, so the timeline marks it only once per load. |

## Measuring

| Technique | Where | How it works |
|---|---|---|
| **Measuring** · Load timeline | [`Load.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Load.cs) `Load.LastReport` | A stopwatch from the load click (or launch) to `LocalPlayer.IsInWorld`, with the phases in between, written to the log and appended to `Mods/SotfOptifine/load.csv` with the settings that were on. Compare by alternating launches, and throw away the first, cold one. |
| **Measuring** · Frame benchmark | [`Bench.cs`](https://github.com/ChoqueCastroLD/sotf-optifine/blob/main/Bench.cs) `Bench.Start` | Lifts the frame cap while measuring and restores it after; reports average fps, 1% and 0.1% lows, worst frame and median CPU/GPU times from `FrameTimingManager`. Each frame over 50 ms is logged with the game's and the mod's GC counts since the last one, which is how a 20 s `FindObjectsOfTypeAll` hitch in another mod was found. |

## Lessons

**Lessons**: measure before claiming a speed-up, with A/B runs taken in turns; most "optimisation" settings are already set by the game, so a mod that only flips them changes nothing. One mod's periodic `Resources.FindObjectsOfTypeAll` (about 150 ms) cost more than any engine setting could give back.
