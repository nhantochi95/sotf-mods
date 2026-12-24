---
name: sotf-mods
description: Build, test, publish and maintain Sons of the Forest (SotF) mods with RedLoader 0.8.6 and SonsSdk. Use whenever the task involves a Sons of the Forest mod or the game's code, RedLoader, SonsSdk, SonsMod, sotf-mods.com, Il2Cpp interop (Il2CppInterop wrappers of a Unity IL2CPP game), HarmonyX patches on game classes, Photon Bolt multiplayer in SotF, or debugging a SotF mod (Latest.log, crashes, desync). Covers environment setup, project scaffolding, finding game APIs, gameplay recipes, performance, multiplayer, in-game testing, packaging, publishing on sotf-mods.com and maintenance.
---

# Sons of the Forest modding

Sons of the Forest is a Unity 2022.2 **IL2CPP** game (Steam AppID 1326470). Mods are C# `net6` dlls loaded by **RedLoader 0.8.6** (a MelonLoader fork) and written against its SDK, **SonsSdk**. Game code is reached through generated interop wrappers, patched with HarmonyX, and networked with Photon Bolt. Mods are shared on **[sotf-mods.com](https://sotf-mods.com/)**.

Everything here was verified in the running game or in the SDK source unless marked *(unverified)*. The game and RedLoader have had no API-breaking updates since early 2025 ([12](references/12-maintenance.md#the-platform-is-frozen-for-now)).

## How to find things (read this, not everything)

1. **Grep [INDEX.md](INDEX.md)** for your error text, API name or task: `grep -i "<word>" INDEX.md`. Each line points to one section.
2. Not there? Pick a file from the routing table below. Every reference starts with `Read when:` and `Sections:` lines: `head -5` it, then read only the section you need (`grep -n "^## " <file>`).
3. To see a technique in a finished mod, grep [13#find-a-technique](references/13-example-mods.md#find-a-technique), then open that mod's page in `references/examples/`.
4. Still not there? Dump the type ([06](references/06-reverse-engineering.md)). Don't guess.

## Golden rules

1. **Never invent an API.** Dump the type ([06](references/06-reverse-engineering.md)) or check it in the running game before calling it. Plausible names are often wrong (`LocalPlayer` is `TheForest.Utils.LocalPlayer`).
2. **Il2Cpp wrappers are not objects.** Compare by `GetInstanceID()`/`Pointer`, cast with `TryCast<T>()` (`is`/`as` don't work), use `new X()` for structs, expect stripped and inlined methods ([05](references/05-il2cpp-gotchas.md)).
3. **No scans per frame or on timers.** `FindObjectsOfType` costs ~135 ms. Use hooks, cached lists, cheap distance gates, and change prefabs once instead of every copy ([08](references/08-performance.md)).
4. **Multiplayer is not optional.** Host-authoritative state, client requests, every peer renders visuals, Bolt prefab ids registered before clients load, dedicated servers supported ([07](references/07-multiplayer.md)).
5. **Show, don't tell.** No HUD message spam; use the game's props, sounds, particles, icons and localization ([10](references/10-quality-and-design.md)).
6. **Test in the real game**, and only touch game instances you started. Never kill the user's game, never test on their saves, restore anything you change ([09](references/09-testing.md)).
7. **Nothing private ships.** No API keys, local paths, user names, emails or Steam names in code, docs, commits, dlls (`DebugType none`) or screenshots. The publish key lives in `SOTF_API_KEY` and is never printed.
8. **Before any release**, go through [09#release-checklist](references/09-testing.md#release-checklist), the one complete checklist.

## Routing: task → file

| Task | Read |
|---|---|
| Install the game, RedLoader, tools; loader won't start | [01-prerequisites](references/01-prerequisites.md) |
| New project, csproj references, manifest, release zip | [02-project-setup](references/02-project-setup.md), [`templates/`](templates) |
| Mod lifecycle, events, config and settings UI, saving, ItemTools, SUI, debug commands | [03-sdk-api](references/03-sdk-api.md) |
| A gameplay recipe (player, items, crafting, structures, sound, VFX, world, input, UI, NPCs, vehicles, ids) | [04-game-api-cookbook](references/04-game-api-cookbook.md) → one file in `references/cookbook/` |
| Casts, delegates, coroutines, injected classes, Harmony, crashes | [05-il2cpp-gotchas](references/05-il2cpp-gotchas.md) |
| Find a game class or method; read other mods | [06-reverse-engineering](references/06-reverse-engineering.md), [`scripts/TypeDump`](scripts/TypeDump) |
| Multiplayer, packets, Bolt prefabs, MP saves, dedicated servers | [07-multiplayer](references/07-multiplayer.md), [`templates/Net.cs`](templates/Net.cs) |
| Frame cost, hitches, load time | [08-performance](references/08-performance.md) |
| Test loop, logs, live bridge, input simulation, MP tests, release checklist | [09-testing](references/09-testing.md), [`scripts/`](scripts) |
| Design, naming, settings, code style | [10-quality-and-design](references/10-quality-and-design.md) |
| Upload to sotf-mods.com, listings, changelog | [11-publishing](references/11-publishing.md) |
| Game/loader updates, versioning, bug reports, clean repo | [12-maintenance](references/12-maintenance.md) |
| How a published mod did something | [13-example-mods](references/13-example-mods.md) → one file in `references/examples/` |

## Templates and scripts

| Path | Use |
|---|---|
| `templates/MyMod.csproj`, `Directory.Build.targets`, `manifest.json` | project with common references, copy-to-game, release zip |
| `templates/MyMod.cs` | skeleton: idempotent setup, saveable, client load skip, throttled tick, debug command |
| `templates/Net.cs` | host-authoritative `Packets.NetEvent`: hello with retry, state in versioned parts, request, `PacketLost` fix |
| `templates/README.template.md`, `CHANGELOG.template.md`, `gitignore.template` | player-facing docs, `.gitignore` |
| `scripts/sotf-test.sh`, `winshot.ps1` | launch / wait / errors / shot / stop tagged test instances; window screenshot |
| `scripts/TypeDump/` | dump types, members, fields and IL from interop or SDK dlls |
| `scripts/live/` | dev-only hot-load bridge (`run.sh`) |
| `scripts/publish-version.py`, `publish-new.py`, `listing.example.json` | upload a version; create a new listing |

[GUIDE.md](GUIDE.md) is the same knowledge as one long walkthrough for human readers; agents should use the index and references instead.
