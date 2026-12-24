# World queries and input

Read when: you query water, waves, ground, terrain, grass, time or seasons, raycast or search the world, or read the player's input.

Sections: [World queries](#world-queries) · [Input](#input)

## World queries

- Water: `Sons.Physics.WaterUtilities.WorldPositionDepthInWater(pos, ignoreOcean)` (0 on dry ground, ~2.1 at a lake bottom), `IsPointInWaterZone(pos, margin, ignoreOcean)`, `GetSeaLevel()` (14), `CastForWaterHeight`. Water is layer `Water`: `Physics.RaycastAll(..., QueryTriggerInteraction.Collide)`, keep hits on Water or non-triggers, sort by distance.
- Ground surface: `Sons.Gameplay.FootstepManager.Instance.GetUnderfootSurface(pos, false, 0)` (Grass, Dirt, Leaves, Mud...).
- Terrain height: `Terrain.activeTerrain.SampleHeight(p) + terrain.transform.position.y`.
- Raycasts: the first hit is often a `VailBushPusher` or an actor collider; iterate all hits.
- `Physics.SphereCastAll` is stripped: use `Physics.OverlapSphere` along the ray.
- Grass: **never call `AdvancedTerrainGrass.GrassManager.RemoveGrass`**, it edits the terrain detail data for good. The game hides grass by rendering `GrassProjectorRemoveGrass` meshes into an ortho texture around the camera. `EnvironmentCleanupManager.ClearGrass(tr, size)` is temporary (one frame, ~20 m range, one call per frame). Persistent: the planter prefab has a disabled `GrassRemover` MeshRenderer; enable a copy at ground height, scaled to your footprint.
- Distance activators (`Sons.Utils.DistanceActivationBase`) cache position in `OnEnable` (move objects while inactive); renderers turn on within `_activeRadius` (20 m) and off past `_radius` (50 m).
- Hide world decor without touching each object: prefix `DistanceActivatedGroup.OnEnable`, assign a filtered `Il2CppSystem.Collections.Generic.List<GameObject>` to `_targetGameObjects` and deactivate the objects you dropped *(from Toni Macaroni's mods, not tested in game)*.
- `ActiveWorldLocation.Position` / `.Transform`: the player's world pose, valid inside and outside caves *(from Toni Macaroni's mods, not tested in game)*.
- Bunker interiors only render after entering through the door.
- **Waves**: the sea has real swell. `var h = new Crest.SampleHeightHelper(); h.Init(pos, minLength, false, null); h.Sample(out float height, out Vector3 normal)` gives the wave height and slope at a point (re-`Init` each time you sample a new point). A floating hull that uses the flat sea level (`WaterUtilities`) hovers above or sinks into the waves. Sample at the hull's centre and again ahead of the bow to lift the nose over a crest.
- Objects that are not active (props switched off by distance, unused prefabs in the scene) are missed by `FindObjectsOfType`. Use `Resources.FindObjectsOfTypeAll<Transform>()` **once**, filtered by `gameObject.scene` (assets have no valid scene) and name, then cache ([08](../08-performance.md)).
- Time: `VailWorldSimulation.TimeInHours`. Seasons are 5 days; `SeasonsManager.LockSeason(s)`, restore with `LockSeason(prev); UnlockSeason()`.

## Input

- Game actions: `Sons.Input.InputSystem.InputMapping.@default.PrimaryAction` (left mouse), `.SecondaryAction` (right), `.Take` (press E), `.Open` (hold E), `.Reload`... Use `WasPerformedThisFrame()`, `IsPressed()`, `WasPressedThisFrame()`, `WasReleasedThisFrame()`, and check `LocalPlayer.IsInWorld`.
- Reading the game's own actions respects the player's rebinding. Prefer them over raw keys.
- Default keys worth knowing: `Crouch` is **Left Ctrl** (not C), `Run` is Shift, `Jump` is Space, `Vertical`/`Horizontal` are W/S and A/D composites (read them with `ReadValue<float>()`).
- Input states: `Sons.Input.InputSystem.GetState/SetState(InputState, bool)` (`Menu`, `Locked`, `StructureCrafting`, `Console`...).
- Callbacks that take `InputAction.CallbackContext`: see [05](../05-il2cpp-gotchas.md#how-the-wrappers-behave) (Il2Cpp structs: `new`, never `default`).
- Typed text: `Keyboard.current.add_onTextInput((Il2CppSystem.Action<char>)OnChar)`. Handle Backspace from the text event or `backspaceKey`, not both.
- Hotkeys of your own (`KeybindConfigEntry.Notify`, [03](../03-sdk-api.md#config-and-settings-ui)): ignore the press while the console is open (`DebugConsole.Instance._showConsole`) and while `LocalPlayer._instance` is null *(from Toni Macaroni's mods, not tested in game)*.
- A raw action for a key the game has no action for: `new InputAction("name", InputActionType.Button, "<Keyboard>/q")` (`InputActionType.Value` with `"<Mouse>/scroll"`, read with `ReadValue<Vector2>()`); `Enable()` it while needed, `Disable()` after. Binding paths are Unity Input System paths. Prefer the game's actions when one fits (rebinding). One of his mods polls legacy `UnityEngine.Input.GetKeyDown` instead; that is not confirmed to work in the current build, so don't.

### Modal tool modes (CustomState)

`SonsSdk.CustomState` turns your feature into a mode that owns some game inputs, e.g. a placement tool *(members checked in the SDK; usage from Toni Macaroni's mods, not tested in game)*:

- Subclass it and fill `ActionsToDisable` (e.g. `DefaultInputs.TogglePauseMenu`, `PrimaryAction`, `Reload`), optionally `UisToToggle` (prompt ids switched with `UiManager.SetActive`) and `CustomActions` (your own `InputAction`s). Override `OnStart`, `OnUpdate`, `OnEnd`; call `Start()` / `End()`, check `IsActive`.
- `Start()` disables `ActionsToDisable`, shows `UisToToggle`, enables `CustomActions`, calls `OnStart` and subscribes to `GlobalEvents.OnUpdate`; `End()` undoes each step. While active, Esc can cancel your tool instead of opening the pause menu, and `OnUpdate` runs every frame (poll your actions with `WasPerformedThisFrame()`).
- **SDK bug (0.8.x, checked in the SDK):** `CustomState.End()` calls `GlobalEvents.OnUpdate.Subscribe` where it should unsubscribe. Subscribing twice is deduped and the internal tick skips `OnUpdate` while `!IsActive`, so nothing visible breaks, but every state ever started stays subscribed (one call per frame each, and the object is never freed). Keep one long-lived instance per mode instead of creating a new one per use.
- Prompts with text for the mode's keys: [ui-localization](ui-localization.md#custom-prompts-with-text).

- **Where saves are.** The game reads only `Saves/<SteamID64>/` of the signed-in account, or `Saves/NoSteamUser/` when Steam is not connected to it (offline, not running). Ask the game: `Sons.Save.SaveGameManager.GetProfileSavePath()` (in `Sons.Save.dll`) after it reaches the title; `GetData<GameStateData>(type, id)` returns null for a save in the other folder, and `LoadMenu.LoadSlotActivated` then throws a null reference.
