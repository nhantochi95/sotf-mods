# Sound, effects and rendering

Read when: you play or stop game sounds, spawn particles or impact effects, compute throw arcs, or change materials, shaders, cameras, screens or screenshots.

Sections: [Sound](#sound) · [Particles and impacts](#particles-and-impacts) · [Ballistic throws](#ballistic-throws) · [Rendering and materials](#rendering-and-materials) · [Post-processing and atmosphere](#post-processing-and-atmosphere)

## Sound

- **Your own FMOD bank** *(from userxtds's Brown Bears, not tested by us)*: build a bank in FMOD Studio, ship `Name.strings.bank` and `Name.bank` with the mod, and load both (strings first) with `FMODUnity.RuntimeManager.StudioSystem.loadBankFile(path, LOAD_BANK_FLAGS.NORMAL, out bank)` (result 70 means it is already loaded). Then `studio.getEvent("event:/...", out description)`, `description.loadSampleData()`, and per sound `description.createInstance(out instance)`, `instance.set3DAttributes(RuntimeUtils.To3DAttributes(position))`, `start()`, `release()`. Unload the banks when the mod stops. To reuse the game's own events without knowing their paths, walk `studio.getBankList` → `bank.getEventList` → `description.getPath` and match by name (they find the moose footsteps this way). A prefix on `FMOD_AnimationEventHandler.playFMODEvent` / `playFMODEventWithTimeOut` / `playFMODEventLocal` (string) lets animation events of your own model play your sounds.
The game uses FMOD Studio. `FMOD_StudioSystem` is in the **global namespace** (`FMOD.Unity.dll`).

```csharp
if (FMOD_StudioSystem.TryGetInstance(out var fmod, false))
    fmod.PlayOneShot("event:/physics/water/water_impact_small", pos, null);

var loop = fmod.GetEvent("event:/player/foley/climb/rope_slide");
loop.start(); loop.setPitch(1.2f); loop.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(pos));
loop.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT); loop.release();
```

- Overloads: `PlayOneShot(string, Vector3, ProcessEventInstanceDelegate)` and `PlayOneShot(string, Vector3, float volume, delegate)`. `ShouldBeCulled(path, pos)` explains silent one-shots far from the listener.
- List all events: `fmod.DumpAllEvents()`, or `fmod.System.getBankList` → `bank.getEventList` → `ev.getPath` (~85 banks, ~5700 events). Check `GetEventDescription(path, true).isOneshot` before `PlayOneShot`: loops must be stopped.
- Keep looping voice instances and `stop(ALLOWFADEOUT)` before starting another.
- Useful paths: `event:/SotF Events/player sounds/Impacts/Destroy_Plastic_Small`, `event:/physics/devices/break_laptop`, `event:/physics/water/water_impact_soft`, `event:/combat/weapons/stick/stick_dirt`, `event:/player/actions/casting_fishing_line`, `event:/player/foley/whoosh/stick_whoosh`, `event:/SotF Events/player sounds/Inv/Pickups/pickup_Fish`.
- `PlayOneShot` returns the `EventInstance`. Keep it and call `stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT)` to cut a long one-shot short (e.g. a pour sound when the pour ends).
- Sounds the game started itself (animation events, vanilla actions) can be found and stopped: `fmod.GetEventDescription(path, false)`, then `desc.getInstanceCount(out n)` / `desc.getInstanceList(out arr)`, and `stop` the instances.
- **Reusing a vanilla animation for another purpose** (an animator bool + `FpCharacter.SetIsInMidAction(true)`) usually also plays the vanilla action's sound events. To silence them, take the instance list of that event before triggering the animation, take it again right after, and stop only the new handles.
- Pause a loop instead of stopping it when it should resume (`instance.setPaused(!moving)`), and follow an object with `set3DAttributes(transform.To3DAttributes())`. To modulate a vanilla loop (pitch by progress), a prefix that replaces the method that drives it and returns false works *(from Toni Macaroni's mods, not tested in game)*.
- **Ambient sounds placed in the world** (waterfalls, streams) are `SonsFMODEventEmitter` components in streamed scenes, e.g. under the root `WaterfallSounds` of scene `Site02StreamsAndLakes` (`SceneManager.GetSceneByName(...).GetRootGameObjects()`). Change the volume with `_baseVolume`, then `Stop(); Play();` if `IsPlaying()` so it takes effect. Scene and root names may change with game updates *(from Toni Macaroni's mods, not tested in game)*.
- Custom audio files: `SoundTools.RegisterSound` ([03](../03-sdk-api.md#soundtools)).
- Engines: the golf cart's motor event is an electric hum with no rpm parameter (only `Motor_Load` and `GolfCart_Velocity` 0..1). For a combustion engine use the heavy cannibal's engine loop (`mutant_heavy_engine_idle_loop`, find its full path with `DumpAllEvents`); the outboard's own loop is `BoatEngine._idleEngineEvent`.
- **Check loudness without ears**: `instance.getChannelGroup(out var g)` then `g.getAudibility(out var a)` gives the final audibility after distance and mixing. Compare it with a vanilla loop at the same distance. For a real check, record the PC output (WASAPI loopback, e.g. Python `soundcard`) and A/B your sound on and off against the game's ambience. Master-bus metering from a mod returned nothing. Timbre still needs a human ear.

## Particles and impacts

- Vanilla impact effects: `Sons.Weapon.ImpactEffectManager.SpawnSurfaceImpactObject(ParticleType.Sparks | WaterImpact | Dirt, pos, rot, Vector3.zero, networkRep)` (also overloads with `SurfaceType`/`Transform`). `networkRep: true` replicates.
- Your own `ParticleSystem` needs the reference `UnityEngine.ParticleSystemModule` in the csproj.
- Parts of the `ParticleSystem` API are stripped. What works: configure the system once, then emit by hand with `ps.Emit(position, velocity, size, lifetime, Color32)` (the overload used in testing).
- Materials: reuse a game material instead of making one. Find it **once at setup** with `Resources.FindObjectsOfTypeAll<Material>()` by name (e.g. a water drip material) and keep it; with `ParticleSystemRenderer.renderMode = Stretch` it gives streaks like pouring water. Never search per frame or per emit (~145 ms, [08](../08-performance.md)).
- Create the system lazily on first use and cache it (first creation ~15 ms).
- Block gore and blood (prefixes returning false) *(from Toni Macaroni's mods, not tested in game)*, re-verify the targets: `GibSystem.TriggerGib` (explosion gibs), `DismembermentController.DismembermentDefinition.ApplyDismemberDamage`, `CharacterBloodRevealProxy.OnImpact` (blood textures), `ImpactEffectManager.SpawnImpactOfType` filtered on `particleType == ParticleType.Blood`.
- Reuse the game's own effects: find the prefab once with `Resources.FindObjectsOfTypeAll<ParticleSystem>()` (keep those whose `gameObject.scene` is not valid), instantiate a copy and retune it. The campfire smoke is `SmokeParticle` under `FireSphereParticles`, sparks `ElectricalSparks`, the grenade blast `Bomb.Explosion` on item 382's `impactObject`. Set start size, speed, lifetime and gravity through the `MainModule` `*Multiplier` properties. A multiplier cannot lift a rate curve that is 0: set `emission.rateOverTime = new ParticleSystem.MinMaxCurve(v)`. The campfire smoke pulls hard under gravity (a small negative `gravityModifierMultiplier` makes it rise) and caps `maxParticles` low for a dense plume ([13](../examples/drones.md)).

## Ballistic throws

- Launch velocity for a target and an angle, analytically: with horizontal distance `d`, height difference `h`, angle `θ` and gravity `g = -Physics.gravity.y`, `v² = g·d² / (2·cos²θ·(d·tanθ - h))` (no solution when the denominator is ≤ 0: raise the angle or clamp the range).
- Landing point: step the arc in 0.1 s segments (`p(t) = p0 + v·t + ½·Physics.gravity·t²`) and `Physics.Raycast` each segment. Skip your own colliders (check the hit's root). Cheaper and deterministic compared with simulating rigidbodies.
- In multiplayer send the launch parameters, not the trajectory ([07](../07-multiplayer.md#deterministic-visuals)).

## Rendering and materials

- `Application.onBeforeRender` is stripped. For objects that must follow the hand without jitter use `RenderPipelineManager.add_beginContextRendering(DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Il2CppSystem.Collections.Generic.List<Camera>>>(OnRender))` in try/catch, keep the delegate in a static, run once per frame (`Time.frameCount`), with a `GlobalEvents.OnLateUpdate` fallback.
- Inventory/pickup item meshes use `Sons/Gui/SheenModel`: `_BaseColor` and `MaterialPropertyBlock` are ignored, only `_BaseColorMap` counts. Tint = `Graphics.Blit(src, rt, new Material(Shader.Find("UI/Default")) { color = c })` into an sRGB `RenderTexture`, then `SetTexture("_BaseColorMap", rt)`; cache per texture+color. `_albedoMultiplier` (default 0.01) is touchy: keep ≤ ×1.25.
- Kill the pickup glint on a visual copy: `m.SetFloat("_range", 0)` after the model loads.
- Other shaders take `material.SetColor("_BaseColor", c)`.
- Offscreen HDRP render (icons): instantiate the pickup prefab under an inactive holder, `ItemRenderable._useSheenMaterial = false`, reparent active, wait for a `Renderer`. Camera: `CopyFrom(Camera.main)`, add `HDAdditionalCameraData` and copy it from the main camera, `clearColorMode = Color`, `cullingMask = 1 << 31` (model on layer 31), `targetTexture`, `enabled = false`, `Render()` over several frames, then `ReadPixels`.
- Textures for the game's Lit materials: `_BaseColorMap`, `_NormalMap`, `_NormalScale`, `_Occlusion`; cache ids with `Shader.PropertyToID`. **Normal maps must be linear**: `new Texture2D(2, 2, TextureFormat.RGBA32, false, true)` + `LoadImage(bytes)`. `AssetLoaders.LoadTexture` gives an sRGB texture, fine for albedo only *(from Toni Macaroni's mods, not tested in game)*. Re-texturing every instance at once: change the prefab's `sharedMaterial` ([08](../08-performance.md#pattern-change-the-prefab-not-every-instance)).
- Capture the main view into a `Texture2D` (thumbnails): `Sons.Save.SaveGameManager.CaptureFromCamera(w, h, texture)`, the way the game makes save thumbnails. Simpler than a second camera, but only the main view *(from Toni Macaroni's mods, not tested in game)*.
- Trajectory-style line: copy the `LineRenderer` of item 474's `RangedWeapon._trajectoryPathPrefab`. Set width with a constant `widthCurve` (1,1) + `widthMultiplier`; setting `startWidth` afterwards breaks it.
- Screenshots: `ScreenCapture.CaptureScreenshot(path)`. For a custom view create your own `Camera` with a higher `depth` and `cullingMask = Camera.main.cullingMask`.
- **One world camera at a time in play.** A second HDRP camera rendering the world into a `RenderTexture` during play (a live picture-in-picture, `Render()` 15 times a second) made the game's lighting flicker; draw such screens into a `Texture2D` instead (self-lit screen below). For a view that takes over the screen (an FPV drone), copy the main camera (`CopyFrom` + `HDAdditionalCameraData.CopyTo`), give it a higher `depth`, and set the main camera's `cullingMask` to 0 until you switch back ([13](../examples/drones.md)).

- **Self-lit screen** (a gauge or monitor on a machine): a `Quad` with an `HDRP/Unlit` material, the picture in `_UnlitColorMap` and also in `_EmissiveColorMap` (keyword `_EMISSIVE_COLOR_MAP`), `_EmissiveColor = Color.white * 900`, `_EmissiveExposureWeight = 1`. Draw into a `Texture2D` (`FilterMode.Point`) with `SetPixels32` + `Apply(false)`, and only when what it shows changes. It reads in a dark cab and in daylight. Lit shaders such as the eye shader cannot emit (no `_EMISSIVE_COLOR` keyword): a glow needs an unlit HDR mesh.
- The fur shader's gloss property is `Smoothness` (no underscore, default 0.85). Lower it on a custom furry model or it sparkles.
- Re-skin a character with your own skinned mesh: [npcs](npcs.md#actors-hiding-bodies-hitboxes-and-ragdolls).
- Photos with the real game render (sea, fog, exposure): a second `Camera` with `CopyFrom(Camera.main)`, a copied `HDAdditionalCameraData`, a higher `depth`, every `Canvas` disabled for the shot, then `ScreenCapture`. For close detail checks (eyes, a model's parts) render your own camera into a `RenderTexture` instead: the player's camera keeps landing inside fur or terrain.

### Lights (HDRP)

From Toni Macaroni's mods, not tested in game.

- Range and brightness live on `HDAdditionalLightData`: `fadeDistance` (render distance) and `intensity`. Set those, not `Light.intensity`. Torches also take `Light.colorTemperature`; flicker range is `Sons.Lighting.LightFlicker._minIntensity/_maxIntensity`.
- Emissive colour: `_EmissiveColorLDR` (light bulb), `_EmissiveColor` and `_UnlitColor` with an HDR factor (plasma lighter).
- The light bulb's intensity is overwritten by the electric logic when it starts: set yours a frame later.
- Item lights exist twice (`_localPlayerLight`, `_remotePlayerLight` on `PlasmaLighterController`), plus `UL_FastLight` copies: change all of them. The flashlight is `FlashlightController._light` / `_maxLightIntensity`. Wait for the item's renderable before reading them ([player-inventory-items](player-inventory-items.md#inventory-model-the-3d-mat)).
- Apply settings as `original * multiplier` with the originals stored per instance ([03](../03-sdk-api.md#config-and-settings-ui)).

### Debug and highlight visuals

From Toni Macaroni's mods, not tested in game. Useful for test probes, and for show-don't-tell highlights in a finished mod.

- `go.AddComponent<MeshOutliner>().SetColor(color)` draws the game's own outline around a mesh; `Destroy` it to remove.
- The game ships the **Shapes** library (`ShapesRuntime.dll`, namespace `Shapes`): `Disc` (`Radius`, `Thickness`, `Color`, `Type = Ring`, `Geometry = DiscGeometry.Billboard`, `ZTest = CompareFunction.Always`), `Line`, `Cuboid`. Always-visible markers with no assets. The SDK's `PreviewBox` uses it ([03](../03-sdk-api.md#small-helpers)).
- It also ships **PathCreator** (Bezier paths): `new BezierPath(points)` (an Il2Cpp `IEnumerable<Vector3>`, [05](../05-il2cpp-gotchas.md#how-the-wrappers-behave)), `GetPointAtDistance` / `GetRotationAtDistance(d, EndOfPathInstruction.Stop)` for placing things along a curve.
- Re-check that both assemblies still ship before relying on them.

## Post-processing and atmosphere

From Toni Macaroni's RedEffect, not tested in game. API names compiled against the game; behaviour after game updates unverified.

- The main HDRP volume: `Sons.PostProcessing.PostProcessingManager._instance._volumeTarget.profile` (`VolumeProfile`). Get an override with `profile.TryGet<Bloom>(out var bloom)`; also `Fog`, `ScreenSpaceAmbientOcclusion`, `ScreenSpaceReflection`, `ContactShadows`, `HDShadowSettings`, `MicroShadowing`, `ChromaticAberration`, `ColorAdjustments`, `FilmGrain`, `Tonemapping`, `WhiteBalance` (`UnityEngine.Rendering.HighDefinition`).
- Set a parameter with `bloom.intensity.Override(v)` (sets the value and `overrideState`). Store the original `overrideState` and `value` to restore. Clamped parameters expose `.min` / `.max` for slider ranges.
- Build this in `OnGameStart`; on a later world, point your code at the new profile instead of rebuilding the UI.
- Sun: `Sons.Atmosphere.SunLightManager._instance._sunLight` (`color`, `intensity`; intensities are in the 100,000 range).
- Ocean fog: `Crest.OceanRenderer.Instance._material.SetVector("_DepthFogDensity", new Vector4(v, v, v, v))`.
- Grass density and distance: `AdvancedTerrainGrass.GrassManager._instance.RefreshGrassRenderingSettings(density, distance, ...)`, passing the manager's current values for the other arguments. (Never `RemoveGrass`: [world-input](world-input.md#world-queries).)
- Tree billboards: `Sons.Lodding.CustomBillboardManager.CustomBillboards` → `CustomBillboard._billboardType` (`LodSettingsTypeEnum.Trees` / `SmallTree`) and `._materialInstance`. Many share a material: dedupe with a set (by instance id, [05](../05-il2cpp-gotchas.md#how-the-wrappers-behave)), store the defaults once, then scale `_NormalScale`, `_Cutoff`, `_Occlusion`, `_ThicknessRemap`.
