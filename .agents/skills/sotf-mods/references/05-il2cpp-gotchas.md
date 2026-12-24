# 05. Il2Cpp interop, Harmony and known traps

Read when: code compiles but crashes or misbehaves in game (`InvalidCastException`, `==` on game objects, delegates, `Method unstripping failed`), writing a Harmony patch or one that never fires, using `ClassInjector`, or the game dies natively with no managed exception.
Sections: [How the wrappers behave](#how-the-wrappers-behave), [Delegates and events](#delegates-and-events), [Coroutines](#coroutines), [Injected classes (ClassInjector)](#injected-classes-classinjector), [Harmony](#harmony), [Finding types at runtime](#finding-types-at-runtime), [Other traps (all observed)](#other-traps-all-observed), [Native crashes](#native-crashes)

The game is IL2CPP: its code is native and you talk to it through generated C# wrappers (Il2CppInterop, in `_RedLoader/Game`). Most "it compiles but crashes" bugs come from forgetting that.

## How the wrappers behave

- **`List<T>.Contains` / `HashSet<T>` of game objects do not dedupe.** Every lookup (`collider.attachedRigidbody`, `GetComponent`, array elements) hands out a new wrapper for the same native object, and managed collections compare wrappers. A `List<Rigidbody>.Contains(rb)` check let one body in four times (once per collider), and it was then moved four times per frame. Key by `obj.Pointer` (`HashSet<IntPtr>`) or `GetInstanceID()`.
- **`...NonAlloc` physics queries need Il2Cpp arrays.** `Physics.OverlapBoxNonAlloc(..., new Collider[64], ...)` compiles (the managed array converts implicitly), but the game fills a temporary copy: your array stays empty and the count is still right. Declare the buffers as `Il2CppReferenceArray<Collider>` / `Il2CppStructArray<RaycastHit>` (`new(64)`).
- Every game object you hold is a **managed wrapper around a native pointer**. `GetComponent`, `Transform.Find`, `transform.root`, list indexers... return a **new wrapper on every call**.
  - `==` between two wrappers of the same object may be false. `List<Transform>.Contains`, `HashSet<T>`, dictionary keys, `Distinct()` compare wrappers, not objects. Key by `GetInstanceID()` or compare `.Pointer`.
  - Unity's overloaded `==` on `UnityEngine.Object` still works for null/destroyed checks (`go == null`). Use it rather than `is null` or `?.` on Unity objects: a destroyed object is not a C# null.
- Casting: `obj.TryCast<T>()` (null if it isn't a `T`) and `obj.Cast<T>()` (throws). C# `is`/`as` only see the wrapper's declared type, so a `Component` that is natively an `ItemRenderable` needs `TryCast<ItemRenderable>()`.
- Names you see in the interop dlls (compiler-generated names are kept):

| You see | Meaning |
|---|---|
| `_field` property (`_itemsMap`, `_recipeDatabase`) | a private field of the game class, exposed as a public property with the same name, readable and writable |
| `Name_k__BackingField` / `_Name_k__BackingField` | auto-property backing field |
| `NativeMethodInfoPtr_X_Private_...` | interop plumbing, ignore |
| `Sons_Save_ISaveGameSerializer_<...>_OnDeserialize` | explicit interface implementation; patch it by this string name ([below](#harmony)) |
| `<Method>d__12` nested types | compiled coroutines/iterators |
| `Il2CppSystem.*` types | the game's copy of the BCL (different from `System.*`) |

- Collections from the game are `Il2CppSystem.Collections.Generic.List<T>` / `Dictionary<K,V>`, arrays are `Il2CppReferenceArray<T>` / `Il2CppStructArray<T>`. `foreach` works. For LINQ, copy into a `System.Collections.Generic.List` (`for` + add), or run it on the list's backing array `list._items` (an `Il2CppReferenceArray<T>`, which is `IEnumerable<T>`). **`_items.Length` is the capacity, not `Count`**: the tail holds nulls, so filter `x != null` or `Take(list.Count)` first.
- An API that wants an Il2Cpp `IEnumerable<T>` can take a list re-wrapped by pointer: `new Il2CppSystem.Collections.Generic.IEnumerable<Vector3>(list.Pointer)` *(from Toni Macaroni's mods, not tested in game)*.
- Each interop call costs about **1 µs**. Hot code that touches `ItemData`, transforms or components in loops must cache what it derives ([08](08-performance.md)).
- Il2Cpp structs: `default(X)` gives a wrapper over nothing and NREs when the game reads it. Use `new X()` (`new InputAction.CallbackContext()`, `new ScriptableRenderContext()`...).

## Delegates and events

- Most game and Unity events want Il2Cpp delegate types. Cast a lambda or method group to the wrapper type and the interop converts it:

```csharp
button.onClick.AddListener((UnityEngine.Events.UnityAction)OnClick);
node.RegisterImpactCallback((Action<IImpactSender, IImpactData>)OnImpact);
Keyboard.current.add_onTextInput((Il2CppSystem.Action<char>)OnChar);
```

- When there is no implicit conversion (generic Il2Cpp `Action<...>` with Il2Cpp collection arguments), use `DelegateSupport.ConvertDelegate<TIl2CppDelegate>(managedDelegate)` and keep the result in a static field so it stays alive.
- Generic Unity events and Il2Cpp `Action`s take a two-step cast from a method group: `(UnityAction<Transform>)(Action<Transform>)OnLoaded`, `node.OnStructureComplete += (Il2CppSystem.Action)(System.Action)OnDone` *(from Toni Macaroni's mods, not tested in game)*.
- C# events of game and Unity classes are exposed as `add_X` / `remove_X` methods (`Keyboard.current.add_onTextInput`, `RenderPipelineManager.add_beginContextRendering`).
- Some Unity APIs are stripped from the native build but still appear in the interop dlls (`Application.add_onBeforeRender`, `Physics.SphereCastAll`). Calling one throws `NotSupportedException: Method unstripping failed`. Wrap first use in try/catch and use an alternative ([04](cookbook/sound-vfx.md#rendering-and-materials)).

## Coroutines

RedLoader runs managed `IEnumerator`s on a global behaviour:

```csharp
using RedLoader;
IEnumerator Later() { yield return null; yield return new WaitForSeconds(1f); DoIt(); }
var token = Later().RunCoro();
token.Stop();
```

`yield return null` waits one frame, `WaitForSeconds` works. Coroutines are the usual way to "wait a frame" after placing or instantiating something.

## Injected classes (ClassInjector)

You can register your own `MonoBehaviour`: put `[RegisterTypeInIl2Cpp]` on the class (RedLoader registers it at load) or call `ClassInjector.RegisterTypeInIl2Cpp<T>()`, with the constructor `public T(IntPtr ptr) : base(ptr) {}`. The SDK does so internally, and it is the SDK author's normal pattern: Toni Macaroni's mods add such components to game prefabs and point their fields at objects of the same hierarchy (children, the parent's components) or objects the scene keeps alive. That is safe. The danger is narrower: **an injected object must never be the only owner of a native object.**

- **Injected classes have no GC descriptor.** Native references held only by an injected object (a field, an `Il2CppReferenceField`, inherited `UnityEvent`s) are invisible to the IL2CPP garbage collector. After a few GCs the referenced object is freed and the next use is a native crash, minutes into a session. Two such bugs exist in SonsSdk 0.8.6 and both have workarounds:
  1. `CustomBlueprintManager.SetupObjectAsCraftingNode` adds `PrefabComponentEnabler`: pin `ComponentsToEnable.Get()` in a static list ([04](cookbook/crafting-structures.md#custom-blueprint-structures)). Symptom: Unity asks for ~42 GB (`TempOverflow`) when a structure is placed, then the game dies.
  2. `ItemBuilder.AddInventoryItem` adds `CustomItemRenderable`, whose `UnityEvent`s get freed: crash in `UnityEventBase.PrepareInvoke/AddCall` when the inventory opens. Fix: assign new events to `__onRenderableLoaded_k__BackingField` and `__onRenderableUnloaded_k__BackingField` and keep them in a static list. Reproduce with `Il2CppSystem.GC.Collect()` then `LocalPlayer.Inventory.Open()`.
- So: reference only objects the hierarchy or scene owns, or also keep them in a static managed collection (below). Plain C# classes driven by `GlobalEvents.OnUpdate` / receivers, holding game objects in static lists and fed by Harmony hooks, avoid the question entirely.
- Data that must survive `Object.Instantiate` goes into `Il2CppValueField<T>` / `Il2CppReferenceField<T>` (`.Get()` / `.Set()`): plain C# fields of an injected component are not copied to the clone. Fill them on the prefab; each clone then reads its own values, and a reference to a child of the prefab points at the clone's own child *(from Toni Macaroni's mods, not tested in game)*. The GC rule above still applies to their referents.
- Adding your component to a prefab once so every instance carries it: [08](08-performance.md#pattern-change-the-prefab-not-every-instance) (use `AddOrGet<T>()`).
- Keeping a managed wrapper alive in a static collection keeps its native object alive (the wrapper holds a GC handle). That is how both fixes above work.

## Harmony

RedLoader ships HarmonyX. Set `HarmonyPatchAll = true` in the mod constructor to apply every `[HarmonyPatch]` class in the assembly when the mod registers.

```csharp
[HarmonyPatch(typeof(ScrewStructureDestruction), nameof(ScrewStructureDestruction.DestroyStructure))]
static class OnDestroy
{
    static void Prefix(ScrewStructureDestruction __instance) { }
}

[HarmonyPatch(typeof(ScrewStructureManager), "Sons_Save_ISaveGameSerializer_Sons_Crafting_Structures_ScrewStructureManager_ScrewStructuresData__OnDeserialize")]
static class BeforeStructuresLoad
{
    static void Prefix() => Setup();
}
```

- Prefix returning `bool`: `false` skips the original. Set `__result` to choose the return value.
- Postfix with `ref T __result` changes the result. `__instance` and arguments by name work as usual. Read game fields through the wrapper properties (`__instance._field`).
- Overloads: give the argument types (`new[] { typeof(int), typeof(bool) }`) or use `[HarmonyPatch(typeof(T), nameof(T.M), typeof(int))]`.
- **Inlined methods can't be patched.** IL2CPP inlines small methods into their callers: the patch applies, nothing ever calls it. Example: `weaponInfo.CheckStructureImpact`; patch `StructureDestructionManager.Damage` instead. Check `CallerCount` in the dump before you rely on a patch ([06](06-reverse-engineering.md#attributes-that-tell-you-about-native-code)). If a patch never fires, check with a log line whether it is called at all, then patch the caller.
- Every call to a patched method crosses from native into managed code. Patches on hot methods (per frame, per raycast) must be tiny: filter early, never allocate.
- Prefer prefix/postfix. **Transpilers are risky**: you patch generated wrapper IL, not the native code.
- **Keep parameters typed.** Patches that take `object[] __args` or `MethodBase __originalMethod` on Il2Cpp methods crashed the game; so did a prefix on a per-frame input method that threw every call. Declare the real parameter types (an Il2Cpp struct such as `Sons.Input.InputSystem.Action` works and its fields can be read), wrap the body in try/catch and log once.
- Some targets that are fine on a client crash a dedicated server at boot; patch class by class there ([07](07-multiplayer.md#dedicated-servers)). `HarmonyInstance.PatchAll(typeof(MyPatches))` applies one class.

### Patches toggled from settings (ConfiguredPatcher)

`new Harmony.ConfiguredPatcher<TOwner>(harmony)` (namespace `Harmony`, in RedLoader.dll) applies patches by name: `patcher.Prefix<TTarget>("TargetMethod", "MyPatchMethod", shouldPatch, params Type[] args)` and `Postfix<TTarget>(...)`, where the patch methods are **private static** methods on `TOwner`. Re-run it from the settings close callback ([03](03-sdk-api.md#config-and-settings-ui)): `UnpatchAll()`, then patch only what is enabled. A disabled feature then costs nothing, with no `if (!enabled) return` prefix on a hot method *(API checked in the SDK; usage from Toni Macaroni's mods, not tested in game)*.

- **`UnpatchAll()` is `harmony.UnpatchSelf()`** *(checked in the SDK)*: it removes every patch of that Harmony instance, including the `[HarmonyPatch]` classes applied by `HarmonyPatchAll = true`. Give the toggled patches their own instance: `new HarmonyLib.Harmony("mymod.toggles")`.
- A missing target throws `MissingMethodException` while patching: wrap each patch in try/catch.

### Harmony in hot-reloaded probes

- Patches applied from a live-loaded probe ([09](09-testing.md#the-live-bridge)) stay active until the probe removes them, also after you load a new probe assembly, and stale patches can make the IL compilation of new patches on the same method fail. Give every probe run a fresh Harmony id (e.g. `"probe." + DateTime.Now.Ticks`), remember the previous id, and call `Harmony.UnpatchID(oldId)` before patching again.
- Patching `LayoutItem` / `AssetReferenceRenderable` methods or building recipes (`RecipeBuilder.BuildAndAdd`) live crashed the game: do those at mod load only.

## Finding types at runtime

- `AccessTools.TypeByName(...)` crashed the game twice (`Internal CLR error 0x80131506` inside MonoMod `CompileMethodHook`). Find types through the loaded assemblies:

```csharp
var t = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "OtherMod").GetType("OtherMod.SomeType");
```

- `GameObject.Find` only finds active objects. `Resources.FindObjectsOfTypeAll<T>()` finds inactive objects and prefabs too, but costs ~145 ms ([08](08-performance.md#measured-costs-redloader-086-a-normal-save)). Tell prefabs from scene instances with `!go.scene.IsValid()` (and see [07](07-multiplayer.md#dontdestroyonload) for Bolt entities in `DontDestroyOnLoad`).

## Other traps (all observed)

SDK, multiplayer and test traps live in their own files: registering twice, `IOnInWorldUpdateReceiver` stopping in menus, items registered in `OnGameStart`, `AfterSaveLoading` running before the save ([03](03-sdk-api.md)); `SetActive(false)` on a Bolt scene entity ([07](07-multiplayer.md#scene-entities)); a probe changing the language ([09](09-testing.md#safety-rules-non-negotiable)); the pdb path in Release builds ([02](02-project-setup.md#release-packaging)).

| Trap | What happens | Do this |
|---|---|---|
| `Physics.RaycastNonAlloc` with a managed `RaycastHit[]` | the hits are copied into a temporary IL2CPP array and never come back, so the buffer stays empty | allocate the buffer once as `Il2CppStructArray<RaycastHit>` and pass that ([Gone Fishing](examples/gone-fishing.md) 2.5.4 `Tackle.WaterAt`) |
| `Object.Instantiate` of an active prefab with `Awake` side effects | `Awake` runs immediately with the original's values | instantiate under an inactive parent, set fields, then activate |
| Moving an object with a `DistanceActivationBase` while it is active | it keeps the old position | move it while inactive |
| Raycast "first hit" | often a `VailBushPusher` or actor trigger | iterate all hits |
| Linear color space UI | alpha 0.97 looks transparent | alpha 1 |
| Calling methods of an inactive system (`CraftingSystem` with the mat closed, `OnInteractWithItem`) | NRE inside the game | do it by hand ([04](cookbook/crafting-structures.md#crafting)) |
| `PlaceStructureNode` from code | `InputState.StructureCrafting` stays on, player stuck | restore with `GetState`/`SetState` |
| C# cast of a wrapper to a subtype, e.g. `(RectTransform)transform` | `InvalidCastException` | `GetComponent<RectTransform>()` or `.TryCast<T>()` |
| `wrapperA != wrapperB` to check "still the same object" | always true, so the code re-runs every time | compare `.Pointer` |
| `FindObjectsOfType` to find props | inactive objects are skipped | `Resources.FindObjectsOfTypeAll<Transform>()` once, filtered by `gameObject.scene` (not during a load, [08](08-performance.md#load-time)) |
| `emission.rateOverTimeMultiplier` on a game particle system whose rate curve is 0 | nothing is emitted (0 × anything) | `emission.rateOverTime = new ParticleSystem.MinMaxCurve(v)`; other `MainModule` values through their `*Multiplier` properties ([04](cookbook/sound-vfx.md#particles-and-impacts)) |
| `CommandBuffer.SetViewProjectionMatrices(view, GL.GetGPUProjectionMatrix(proj, true))` | the image is flipped and the depth test reversed (near things hidden) | pass the raw `proj`: the command buffer converts it itself |
| `CommandBuffer.ClearRenderTarget` colour vs vertex colours | with `.gamma` the clear came out lighter than vertex colours of the same value | pass the same linear value as the vertex colours, and check by sampling a screenshot |
| `WorldObjectLocatorManager.RecordState` to fell a tree from code | only records the state; nothing changes in the world | `WorldObjectLocator.SetState(state, refresh, keepAlive, fromSave)` on the locator |
| `mesh.vertices` / `colors32` / `triangles` read or written element by element | every access copies the whole array across interop | fill managed arrays or lists, assign once with `mesh.vertices = arr` |
| Setting `outlineWidth` on a `TextMeshProUGUI` made in code | `NullReferenceException` (its material is not ready) | put the text on a dark plate, or set the outline later on a material copy |

## Native crashes

A native crash leaves `Latest.log` cut off mid-line, sometimes with nothing in `ErrorLog.log`.

1. Look at the last lines of `Latest.log`, `ErrorLog.log` and `Player.log`.
2. Windows Event Viewer → Windows Logs → Application, event IDs 1000 and 1026: faulting module (`GameAssembly.dll`, `UnityPlayer.dll`, `coreclr.dll`) and offset.
3. If it happens minutes into a session and moves around, suspect a GC-freed reference ([injected classes](#injected-classes-classinjector)): force `Il2CppSystem.GC.Collect()` (and `System.GC.Collect()`) in a probe, then repeat the action. If that makes it crash at once, you found it.
4. Advanced: an offset in `GameAssembly.dll` can be mapped to a method by building an RVA → method table at runtime (enumerate classes and methods with the `il2cpp_class_get_methods` export and record each method pointer minus the module base), then looking up the crash offset from the dump. Crash dumps, if enabled, are in `%LOCALAPPDATA%\CrashDumps`.
5. `coreclr.dll` crashes after many live reloads in one session are the live bridge, not your mod ([09](09-testing.md#the-live-bridge)).
