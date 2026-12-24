# 08. Performance

Read when: the game stutters or loses fps with your mod, a hitch repeats every second, loading got slower, or you are about to scan for objects, poll every frame or write a tight loop.
Sections: [Measured costs (RedLoader 0.8.6, a normal save)](#measured-costs-redloader-086-a-normal-save), [Performance rules](#performance-rules), [Pattern: hook-fed list with a throttled tick](#pattern-hook-fed-list-with-a-throttled-tick), [Pattern: change the prefab, not every instance](#pattern-change-the-prefab-not-every-instance), [Measuring frame time and hitches](#measuring-frame-time-and-hitches), [Hot loops](#hot-loops), [Load time](#load-time)

The game already runs close to the limit on many PCs. A mod that costs 1 ms per frame, or causes a 100 ms hitch once a second, gets noticed and uninstalled. Players describe periodic scans as "stutter like a clock". The bar: no measurable frame cost while the feature is idle, no periodic hitches.

## Measured costs (RedLoader 0.8.6, a normal save)

| Operation | Cost |
|---|---|
| Loaded objects in a typical world | ~2.3 million |
| `Resources.FindObjectsOfTypeAll<T>()` | ~145 ms per call |
| `Object.FindObjectsOfType<T>()` | ~135 ms per call |
| `Resources.FindObjectsOfTypeAll<Object>()` | creates wrappers for every object (~2.3 million); memory commit jumps by many GB and can exhaust memory. Never: ask for a specific type |
| One Il2Cpp interop call (property get, method call) | ~1 µs |
| UI refresh of 231 items, naive vs cached | 9.15 ms → 0.79 ms |
| Unity struct maths through interop: `Vector3.Cross` + `normalized` + add | ~0.6 µs |
| `Color.linear` / `Mathf.Clamp01` | ~0.3 µs / ~0.09 µs |
| `transform.position` / `Terrain.SampleHeight` | ~0.47 µs / ~0.23 µs |
| A mesh-building loop (128 m map chunk), Unity maths vs plain floats | ~3 ms → ~0.3 ms |

## Performance rules

1. **No scans on a timer or per frame.** No `FindObjectsOfType`, `FindObjectsOfTypeAll`, `GetComponentsInChildren` over the world, `GameObject.Find` loops in `OnUpdate` or in a "every N seconds" check.
2. **Learn about objects through hooks.** A Harmony postfix on the object's `Start` / `Awake` / `Attached` / setup method adds the instance to your list and sets a dirty flag. Do **one** full scan when your feature activates (during loading) to pick up what already existed. Often you need no hook at all: put your component on the prefab ([below](#pattern-change-the-prefab-not-every-instance)).
3. **Keep lists clean**: drop destroyed entries (`x == null`) when you iterate, key by `GetInstanceID()` ([05](05-il2cpp-gotchas.md#how-the-wrappers-behave)).
4. **Gate per-frame work cheaply.** Check `sqrMagnitude` to the player every 0.25 s; only when the player is near (or holding your tool) run raycasts, LINQ, `GetComponentsInChildren`, `ToArray()`.
5. **Reset once on state change**, not every frame (hide a prompt when leaving range, not "hide it every frame while out of range").
6. **Cache everything derived from game data** per id (`ItemData` lookups, icons, localized titles, materials). Every interop call costs.
7. **Don't repaint UI that didn't change.** Compare the new state with the last one per element. Moving elements go on their own nested `Canvas`.
8. **Allocate nothing in hot paths**: no LINQ, no closures, no string formatting per frame. Reuse lists and arrays (`Physics.RaycastNonAlloc`, `Physics.OverlapSphereNonAlloc`; both are in the interop, test them once since some physics queries are stripped natively). The hit buffer must be an `Il2CppStructArray<RaycastHit>`, not a managed array ([05](05-il2cpp-gotchas.md#other-traps-all-observed)).
9. **Network on change, not on a timer** ([07](07-multiplayer.md#design-host-authoritative)).
10. **Budget expensive world effects.** A felled tree bursts into 100+ physics pieces: allow a couple, then one every few seconds. A custom furry model's hair cards were 86% of its triangles; halving them was invisible in game.
11. **Never `FindObjectsOfType<MeshRenderer>`** (or any renderer type) at runtime: it froze the game for 1-2 s.
12. **Prefer the game's callbacks over polling input**: if you must read input every frame, read the game's `InputAction` (`WasPressedThisFrame`), which is cheap, and return early when `!LocalPlayer.IsInWorld`.
13. **Tick only while active.** Subscribe `GlobalEvents.OnUpdate` when a feature starts (a tool mode, a grabbed object) and unsubscribe when it ends; a component's `Update` can be `enabled` only while needed. Features a setting turns off should not be patched at all ([05](05-il2cpp-gotchas.md#patches-toggled-from-settings-configuredpatcher)).

## Pattern: hook-fed list with a throttled tick

```csharp
static readonly List<Thing> Things = new();
static bool _dirty = true;
static float _next;

[HarmonyPatch(typeof(Thing), nameof(Thing.Start))]
static class OnThingStart { static void Postfix(Thing __instance) { Things.Add(__instance); _dirty = true; } }

static void InitialScan() { foreach (var t in Object.FindObjectsOfType<Thing>()) Things.Add(t); }

static void OnUpdate()
{
    if (Time.time < _next) return;
    _next = Time.time + 0.25f;
    var p = LocalPlayer.Transform.position;
    for (var i = Things.Count - 1; i >= 0; i--)
    {
        var t = Things[i];
        if (t == null) { Things.RemoveAt(i); continue; }
        if ((t.transform.position - p).sqrMagnitude < 25f) Near(t);
    }
}
```

The template's `Tick` in [`templates/MyMod.cs`](../templates/MyMod.cs) follows the same idea.

## Pattern: change the prefab, not every instance

Every placed, loaded or spawned copy of a game object is made from a template. Edit the template once and every copy inherits the change: no hook, no scan, nothing per frame. This is how the SDK author attaches behaviour in most of his mods *(from Toni Macaroni's mods, not tested in game)*.

- Templates: held items `ItemTools.GetHeldPrefab(id)` or `ItemDatabaseManager.ItemById(id)._heldPrefab`; structures `ConstructionTools.GetRecipe(id)._builtPrefab` / `_structureNodePrefab`, or every `_builtPrefab` in `ScrewStructureManager._instance._database._recipes`; building pieces `ConstructionTools.GetProfile(id)._prefab` (change `sharedMaterial` to re-texture logs); actors `ActorTools.GetPrefab(VailActorTypeId)` or the pools in `VailWorldSimulation._instance._actorPools._poolsByType` (`.id`, `.prefab`), filtered by `VailTypes.GetActorClass(id)` ([03](03-sdk-api.md#actortools-and-constructiontools)).
- What to change: add your `[RegisterTypeInIl2Cpp]` component (it runs `Awake`/`Start` on each copy; [05](05-il2cpp-gotchas.md#injected-classes-classinjector)), swap a material, change data such as AI state sets ([npcs](cookbook/npcs.md#ai-vail)). For live settings, the component adds itself to a static list in `Awake` and removes itself in `OnDestroy`.
- When: `OnGameActivated` or `BeforeLoadSave`, after the world's prefabs exist and before instances spawn. Existing instances also need the change: one pass over your registry or `ActorTools.GetActors(type)`, not a scan.
- **Make it idempotent.** Use `go.AddOrGet<T>()`, never a bare `AddComponent<T>()`: if the prefabs survive into a second world load, the bare call stacks a second copy (one of his mods does this). Book pages and recipes must not be appended again on every load either.
- Registration that clients and dedicated servers need (items, recipes, Bolt prefabs) still follows the idempotent `Setup()` rule ([03](03-sdk-api.md#sdkevents-sonssdksdkevents), [07](07-multiplayer.md#clients-receive-entities-while-loading)), not "only in `OnGameActivated`".

## Measuring frame time and hitches

- Wrap the suspect code in a `System.Diagnostics.Stopwatch` and log the average of many runs. In a live probe: `var sw = Stopwatch.StartNew(); for (...) Run(); Log(sw.Elapsed.TotalMilliseconds / n);`.
- Frame time: compare `Time.unscaledDeltaTime` (or your own `Time.realtimeSinceStartup` deltas) with your mod on and off, in the same spot, same view direction.
- A hitch once per second means a timer with a scan; a constant cost means per-frame work; a hitch on opening a menu means UI building.
- Memory: watch the process commit in Task Manager while repeating an action; a steady climb is a leak (objects or textures created and never destroyed).
- **Measure in a clean state.** Other heavy processes on the machine (builds, a second game copy, encoders) inflate frame times. Compare mod on vs off in the same session, same place, same view.
- Example: a pouring effect (particles + sound) cost 0.3–0.7 ms per frame while active. Creating its `ParticleSystem` the first time took ~15 ms, so it is created lazily on first use and cached, never per pour.

A game running in the background (a dev instance without focus) is capped at about 30 fps, so frame times measured there are not real. Measure with the game focused.

## Hot loops

- Rank candidates (nearest object, nearest target) by **squared distance**: `(a - b).sqrMagnitude` compared with `r * r`. No `Vector3.Distance`, no `Mathf.Sqrt`, no `OrderBy`/LINQ per frame.
- Keep the best candidate in locals while iterating instead of building and sorting a list.
- Cache `transform` positions you read many times per frame in a local.
- In loops that run thousands of times (mesh building, per-vertex colours) do the maths on plain `float`s: under Il2CppInterop every `Vector3`, `Color` and `Mathf` method is a native call. Write cross products, dot products, lerps and clamps by hand, build colours with object initializers, and use a lookup table for sRGB → linear. Example: the Minimap mod's `World.cs` and `Chunks.cs` ([13](examples/minimap.md)).

## Load time

Heavy work belongs in loading (`OnGameStart`, `BeforeLoadSave`), not in the first seconds of gameplay, and never in the mod constructor. Load textures, bundles and sounds once and keep them ([03](03-sdk-api.md#assetloaders)). Time each step with `TimingLogger` ([03](03-sdk-api.md#small-helpers)).

Loading is the one place where players feel every second, and mods add to it. Measured on a save with 15 mods:

- **Don't scan everything while the world loads.** `Resources.FindObjectsOfTypeAll<Transform>()` returns about 600,000 objects during a load. To find a few named objects, walk `SceneManager.GetSceneAt(i).GetRootGameObjects()` and follow known paths instead.
- **Time-slice big setup loops.** Inside a coroutine, check a `Stopwatch` every 256 items and `yield return null` once more than 4 ms have passed. The loading screen keeps drawing, and the work fits into frames the engine was idle in anyway.
- **Skip restores that have nothing to restore.** `yield break` at once when the saved list is empty. Many players never use every feature.
- **Pure maths can go to a worker thread.** Procedural audio or meshes built from `System.MathF`, `System.Random` and arrays can be made with `Task.Run` at the title screen. Hand only the finished bytes to Unity or FMOD on the main thread. Never touch Il2Cpp objects, including `UnityEngine.Mathf`, from that thread.
- **Synchronous loads stall everything.** `Resources.Load` and Addressables `WaitForCompletion` flush every pending async load. Prefetching assets at the title screen gave no gain, because the engine's preload thread is the critical path.
- **The game paces its loading screen.** During a load it runs vsync 2, a 30 fps cap and `Application.backgroundLoadingPriority = BelowNormal`, so Unity integrates the world only a few ms per frame. Lifting those three for the load only, and restoring the values the game last set once the player is in the world, made loads 14 s shorter (61.9 → 47.8 s). See the Optifine mod's `Unlock.cs`. If your mod changes pacing, track what the game writes during the load and restore exactly that.
