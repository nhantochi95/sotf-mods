# 07. Multiplayer

Read when: making a feature work in co-op or on a dedicated server, sending custom packets, a packet or the state on join is lost or too big, networking a new object (Bolt prefab ids), a client is kicked on join or sees duplicates, or saving data in multiplayer.
Sections: [Roles: single player, host, client, dedicated server](#roles-single-player-host-client-dedicated-server), [Design: host-authoritative](#design-host-authoritative), [Custom packets: `SonsSdk.Networking.Packets`](#custom-packets-sonssdknetworkingpackets), [Packet size, loss and bursts](#packet-size-loss-and-bursts), [Deterministic visuals](#deterministic-visuals), [Game events](#game-events), [Networked objects (Bolt entities)](#networked-objects-bolt-entities), [Timing differences you will hit](#timing-differences-you-will-hit), [Saves in multiplayer](#saves-in-multiplayer), [Remote players' hands](#remote-players-hands), [Dedicated servers](#dedicated-servers), [Testing multiplayer](#testing-multiplayer)

Sons of the Forest uses **Photon Bolt** (`bolt.dll`, `bolt.user.dll`, `Bolt.Unity.dll`, `udpkit.dll`).

## Roles: single player, host, client, dedicated server

| State | `BoltNetwork.isRunning` | `isServer` | `isClient` |
|---|---|---|---|
| Single player | false | false | false |
| Host (listen server) | true | true | false |
| Dedicated server | true | true | false (`LoaderEnvironment.IsDedicatedServer` true, no local player) |
| Client | true | false | true |

- "Authority" checks should be `!BoltNetwork.isClient` (true for SP, host and dedicated server), not `isServer`.
- Players: `PlayerTracker.Instance.AllPlayers` (each has a `BoltEntity`). A dedicated server has no local player: guard every `LocalPlayer` access.
- In single player objects with a `BoltEntity` behave like normal objects and `Object.Instantiate` gives a working clone.
- The F1 console only works in multiplayer with cheats on ([03](03-sdk-api.md#logging-and-commands)).

## Design: host-authoritative

A mod that only works in single player is half a mod: players expect co-op, and a client that lacks a feature, or gets kicked because of your mod, is a bug report. Parity rules:

- Clients get the full feature, not a view-only version: they can build it, use it, see its state and hear it.
- What one player sees, every player sees (held items in remote hands, world props, effects).
- Never let your mod kick players or desync the session; test joining a save that already has your objects.

How to get there:

1. **The host owns the state** (positions, contents, timers, saved data). Clients never write world state directly.
2. **Clients send requests** to the host (`GlobalTargets.OnlyServer`). The host validates them, applies them, and broadcasts the result.
3. **Every player runs the visuals locally** from the state it receives: models, particles, sounds, UI.
4. **Events are idempotent** (sending the full state of one object, not "+1"), so a lost or repeated message can't corrupt anything.
5. **Late joiners ask**: a client sends a "hello" in `OnGameStart` and the host answers with the full state. The host also broadcasts when something changes. **Never broadcast the whole state on a timer** (for example every second): it costs bandwidth for nothing, and heavy raw traffic makes Bolt throw an NRE in `EventChannel.Lost` (see [Packet size, loss and bursts](#packet-size-loss-and-bursts) for the cause and the fix). The hello is lost sometimes too: retry it a few times until the state arrives.
6. Every player needs the mod. Say so in the README and the listing, and degrade gracefully (no exceptions) if a peer lacks it.

Item exchanges (a client gives items to a host-owned object): the client removes the items first and sends the request; the host answers with what it could not use and the client adds those back. When the host itself is the one asking (`from == null` in `Read`), refund locally instead of sending.

**First wins for anything that hands out or costs items** (salvaging a wreck, repairing, swapping a battery): the client only asks; the host checks the object still needs it (still a wreck, still hurt), applies it for everyone and tells only the winner, by player id, to add or remove the items. Doing the inventory change on the client before asking lets two players pressing E within lag both get the parts ([Drones](examples/drones.md) 1.0.3).

**Something a player carries must survive them leaving.** On the host's slow tick, if the holder is missing from the player list two ticks in a row, put the thing down at their last known feet position and broadcast it; while they are present, keep that position up to date so a save never writes `Vector3.zero` ([Joyride](examples/joyride.md) 1.0.9 motors). A process that dies without quitting stays in `PlayerTracker` until Bolt times the connection out (about 2 minutes on LocalCoop), so test leaving with a real quit when you need it fast.

## Custom packets: `SonsSdk.Networking.Packets`

```csharp
public class Net : Packets.NetEvent
{
    public static readonly Net Event = new();
    public override string Id => "MyMod_Net";

    public void Ask()
    {
        var p = NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(0);
        Send(p);
    }

    public override void Read(UdpPacket packet, BoltConnection from) { var kind = packet.ReadByte(); }
}

Packets.Register(Net.Event);
```

A complete example with hello / state / request is in [`templates/Net.cs`](../templates/Net.cs). Facts from the SDK source (0.8.6):

- `Id` is hashed (`GetIdHash()`). Use a unique, prefixed id. `Register` throws if the id is already registered, so register once (idempotent `Setup()`).
- `NewPacket(size, ...)`: `size` is the number of payload bytes you will write. The SDK adds its header. Write with `WriteByte/WriteBool/WriteInt/WriteUInt/WriteLong/WriteFloat...` (`UdpKit.UdpPacket`) and read in the same order. Prefer fixed-size fields; if you send strings, size the packet generously (the string encoding size was not measured).
- Routing:
  - A **client** always sends to the host. The host calls `Read` for `Everyone`, `Others` and `OnlyServer`, then relays the packet: `Everyone` and `AllClients` to every client (including the sender), `Others` to every client except the sender.
  - The **host** sends `Everyone` / `Others` / `AllClients` to every client. **It does not call its own `Read`**: apply the change locally yourself.
  - `NewPacket(size, BoltConnection | uint connectionId)` targets one connection. Use it from the host. *(From a client, the 0.8.6 relay code does not appear to forward these; read from source, not tested.)*
  - In single player `Send` does nothing. Handle the SP path directly (`if (!BoltNetwork.isClient) Apply(...)`).
- `from` in `Read` is the sender's `BoltConnection` on the host, and `null` when the host is the source.
- Map a connection to a player by comparing `entity.source?.ConnectionId` / `entity.controller?.ConnectionId` of each player's `BoltEntity` (see `PlayerOf` in the template).
- `Packets.OnChatReceived` (host side, `Func<ChatEvent, bool>`): return true to swallow a chat message, e.g. for chat commands.
- `TryRelay<T>(packet, from)` reads a `BoltEntity` from the packet and forwards to a component implementing `Packets.IPacketReader`.

## Packet size, loss and bursts

Measured on a dedicated server + client, 2026-12-14 (RedLoader 0.8.6, SonsSdk packets). A SonsSdk packet is **one raw UDP datagram** sent with `conn._udp.Send`, outside Bolt's reliability:

- **Size limit: 2400 bytes in total** (Bolt's `packetSize` 1200 x 2, the receive buffer). Payload + the SDK header (7 bytes, 11 when sent to one connection) up to 2400 arrives whole; anything bigger **vanishes with no error on either side**, in both directions. Keep each packet under about 1000 bytes and split anything whose size grows (lists, per-object state) into numbered parts.
- **No resend.** A lost packet is gone. One-shot messages (a hello on join, "you got this item", "I took these items from my inventory") must be retried until answered, a bounded number of times.
- **Bursts lose packets.** 200 packets of 1000 B in one frame, client to host: 26-34% lost in two of three runs. 50 in one frame, or one per frame, always arrived. Send many parts over several frames (`yield return null` between them).
- **Mods don't share a limit.** Each `Id` is its own hash; there is no shared buffer or queue. Only bandwidth adds up, so a mod that floods can make another mod's packets drop.
- **`PacketLost(null)` errors.** Bolt reports some raw SDK packets as lost (even ones that arrived) with a null packet and throws a `NullReferenceException` in `Bolt.EventChannel.Lost`, logged as "exception thrown while handling lost packet" with a stack trace, on host and client, under heavy traffic. The SDK patches `PacketDelivered` but not `PacketLost`. Fix (harmless if several mods add it; Bolt's own packets are never null):

```csharp
[HarmonyPatch(typeof(BoltConnection), "PacketLost")]
static class SdkPacketLostFix { static bool Prefix(Bolt.Packet packet) => packet != null; }
```

Patterns ([`templates/Net.cs`](../templates/Net.cs) implements the first two, tested with simulated loss):

1. **State in versioned parts.** The host bumps a version on every change and sends `[kind][version][part][parts][n][data]`, one part per frame. The client ignores old versions, collects the parts and applies when all are in.
2. **Hello with bounded retry.** The client sends a hello on join and again every ~2 s, at most ~5 times, until a complete version arrived; the same check runs again when a new version starts arriving and a part goes missing. No timer runs forever.
3. **Requests that cost items get an id and an answer.** The client keeps `(id, items)` pending and resends the same id until the host answers; the host remembers recent ids per player and answers a repeat without applying it twice. Same for host-to-client grants ("add this item"): an id, an ack, a resend, and the client ignores ids it already got.
4. **Absolute, not relative.** Send "printer 3 is now on page 5", not "next page": a lost or repeated message can't shift anything.
5. **On-change broadcasts of one object** can be sent twice (now and ~0.3 s later) when a lost one would leave a client wrong until the next change.

**Testing loss.** A test-only mod that skips a share of packets shows whether the retries work: patch `SonsSdk.Networking.Packets.HandlePacket` (internal static) with a prefix that returns false at random. A prefix on `BoltConnection.PacketReceived` does **not** work: Harmony runs every prefix even after one returns false (that only skips the original), so the SDK's own prefix there still handles the packet. Use a harness to send requests and grants at 50-100 % loss and check the item counts on both sides.

## Deterministic visuals

For effects made of many parts (sprays, throws, debris), never stream per-particle or per-frame data. Send **one small event** with the inputs (origin, aim direction, count, a random seed) and let every peer simulate the same visuals with `new System.Random(seed)`. Only the owner (the host for world state, the acting player for their own feedback) applies gameplay effects such as damage, items or state changes. Validate remote input on the host with sanity bounds (count limits, maximum distance from the sender's player, finite numbers) before applying anything.

## Game events

Vanilla Bolt events can be sent from mods. Example, a client adding ingredients to a blueprint node (what the game does when a player builds):

```csharp
var ev = StructureCraftingNodeAddIngredient.Create(GlobalTargets.OnlyServer);
ev.Target = nodeEntity; ev.IngredientId = 392; ev.Amount = 1; ev.Send();
var done = StructureCraftingNodeComplete.Create(GlobalTargets.OnlyServer);
done.Target = nodeEntity; done.Send();
```

(`TryAddIngredient` called on a client does not send the last ingredient.) Event and state GUIDs are in `SonsSdk.Networking.BoltFactories`.

## Networked objects (Bolt entities)

### What replicates by itself

- Vanilla structures, blueprint nodes and pickups placed through the game's own systems (`StructureCraftingSystem.PlaceStructureNode` on the host, `GardenPlot.TryAddItem` from a client, `PickUp.Collect`).
- `ImpactEffectManager.SpawnSurfaceImpactObject(..., networkRep: true)`.
- Many vanilla calls do **not**: a host calling `GardenPlot.PlantSeed()` directly is local only. Test every call you rely on with a real client.

### Custom Bolt prefabs

A new networked object needs a prefab with a `BoltEntity` and a unique prefab id, registered on **every** peer:

```csharp
static void Network(GameObject prefab, int id, string serializer = null)
{
    var entity = prefab.GetComponent<BoltEntity>() ?? prefab.AddComponent<BoltEntity>();
    entity._prefabId = id;
    entity._sceneGuid = string.Empty;
    if (serializer != null)
    {
        entity._serializerGuid = serializer;
        entity._queryOptionIEntityBehaviour = QueryOptions.GetComponentsInChildren;
    }
    EntityManager.RegisterPrefab(entity);
}
```

- `serializer` is a state GUID from `BoltFactories` (`BoltFactories.<State>`) when you reuse a vanilla state (a cloned device keeps the vanilla behaviour's network code).
- Spawn on the host: `BoltNetwork.isRunning ? BoltNetwork.Instantiate(prefab, pos, rot).gameObject : Object.Instantiate(prefab, pos, rot)`. Remove with `BoltNetwork.Destroy(go)` when the entity is attached, otherwise `Object.Destroy`.
- Pick ids far from vanilla and other mods. `CustomBlueprintManager` takes `recipeId - 1` (node) and `recipeId` (built structure) for itself.
- Don't nest a `BoltEntity` under another entity: `EntityBehaviour.entity` searches parents, and destroying an attached child logs errors.
- Under the hood, registering puts the GameObject into `PrefabDatabase.Instance.Prefabs` and `PrefabDatabase._lookup[prefabId]`; Toni Macaroni's Fancy does those two writes by hand. It does them only when Bolt is running at `OnGameActivated`, which is too late for a client joining a world that already holds such a structure ([below](#clients-receive-entities-while-loading)). Prefab ids can also be authored inside an asset bundle ([02](02-project-setup.md#asset-bundles-with-game-components)).
- A cloned **pickup** also needs its own registered id: the pickup prefab has a `BoltEntity` (`CoopDynamicPickUp`), and when a client drops it the game sends a `DropItem` with that `PrefabId`.

### Clients receive entities while loading

A joining client gets structures, nodes and pickups **during loading, before `OnGameActivated`** and before bunker scenes exist. If your prefab id is not registered yet Bolt logs `Could not find game object for [PrefabId:N]`, then `exception thrown while unpacking data ... disconnecting`: the client connects and is kicked immediately.

Fix: register from a prefix on `Bolt.PrefabDatabase.Find(PrefabId)` for your id range, and make registration independent of scene objects (on a client, find the game's own network prefabs with `Resources.FindObjectsOfTypeAll<T>()` filtered by `!go.scene.IsValid()` and a `BoltEntity`, or build from item data):

```csharp
[HarmonyPatch(typeof(PrefabDatabase), nameof(PrefabDatabase.Find))]
static class FindPatch
{
    static void Prefix(PrefabId id)
    {
        if (Registered || id.Value < FirstId || id.Value > LastId) return;
        try { RegisterPrefabs(); } catch (Exception e) { RLog.Error(e); }
    }
}
```

Custom blueprint recipes must also exist before structures deserialize: prefix the `ScrewStructureManager` deserialize method ([04](cookbook/crafting-structures.md#custom-blueprint-structures)).

### Scene entities

- Many bunker devices are scene `BoltEntity`s with `_detachOnDisable = true`. **Never `SetActive(false)` (or toggle) a Bolt scene entity**, not even to clone it: it detaches for good, spams errors and desyncs or disconnects players. To hide one use `Renderer.forceRenderingOff` and disable its colliders, canvases and lights. To clone one, `Object.Instantiate(go, inactiveParent)`.
- On a client the scene copies are destroyed and replaced by network copies as they attach. Several copies can share the same `SerializedName`. Don't keep references to scene instances across that point, don't sync by index or name; identify by position.
- Some devices behave differently per role in `Start` (host attaches, client destroys its local copy). Learn the per-role flow with a probe before cloning one.

### `DontDestroyOnLoad`

`BoltNetwork.Instantiate` creates the entity in the active scene and then Bolt moves it to `DontDestroyOnLoad`. In multiplayer every built structure and blueprint node lives there. "In DDOL means it's a prefab" is wrong: skip a DDOL object only if it has no attached entity:

```csharp
bool IsPrefab(GameObject root) => root.scene.name == "DontDestroyOnLoad" && !(root.GetComponent<BoltEntity>() is { } e && e.isAttached);
```

## Timing differences you will hit

- **Ask the host only when you can use the answer.** A joining client that says hello in `OnGameStart` can get the host's state before it has found the world objects that state refers to (props of a scene that is still loading). Messages about an object not found yet were dropped while still counted as received, so the join looked complete and moved vehicles showed at their original spots. Send the hello after your own scan succeeded (or keep what you cannot apply yet).
- **Loose pickups are only physical on the machine that owns them.** A pickup dropped by the server or another player is a kinematic body on your client: nothing you move can push it. Logs keep solid colliders there (layer `Prop`), stones have none. A vehicle that tests for obstacles stops dead against such a log, while in single player it would shove it aside: skip colliders whose `attachedRigidbody` is kinematic and belongs to a `Sons.Gameplay.PickUp`.
- **A remote copy of something you teleport every frame throws dynamic bodies.** On the server (low tick rate) the copy of a client-driven vehicle arrives in big steps; a kinematic collider that lands inside a dynamic pickup launches it or pushes it under the terrain. On machines that do not drive it, `Physics.IgnoreCollision` its colliders with the loose bodies around it (and undo it when they are left behind).
- `PlaceStructureNode` on the host in multiplayer: the node appears a few frames later. Wait before looking for it.
- Hooks that run once in SP can run twice in MP (e.g. `GardenPlot.Awake` **and** `Attached` in the same frame). Guard work by instance id.
- Bolt calls `Attached()` on entity behaviours when the entity attaches to the network, after `Awake`. Hook both only if you guard against double work.
- Host-only systems (growth timers, storage) sync on their own schedule (garden growth every 5 s); don't fight them from the client.

- A player's Bolt id (`BoltEntity.networkId.PackedValue`) is the same on every peer, but **only for this session**. After a reload it points to nobody or to another player. Keep it in memory, never in `ICustomSaveable` data. World positions and world-sim `UniqueId`s are safe to save.
- Clients see an actor the host drives as a plain Bolt entity. Find yours by its net id as soon as it exists (in `LateUpdate`) and hide or dress it at once, or clients see the vanilla body for a frame.
- Bolt stops syncing far entities to a client. A test client must stand near the host's action.

## Saves in multiplayer

- The host's save contains the world (`ICustomSaveable` data included).
- **A coop client has its own save** (`Sons.Multiplayer.CoopSaveUtils.SavePlayerData()` / `LoadPlayerData()`, `SaveGameType.MultiplayerClient = 2`). It serializes **every** `ICustomSaveable`, even with `IncludeInPlayerSave => false`, and loads them on join, when `BoltNetwork.isClient` is already true. Host-owned world data must **skip `Load` on clients**, or the client spawns stale duplicates:

```csharp
public void Load(Data d) { if (BoltNetwork.isClient) return; Apply(d); }
```

## Remote players' hands

Other players see your custom held item only if their copy of your avatar has the item's prop: prefix `Sons.Multiplayer.Client.CoopPlayerRemoteSetup.AddHeldItem` and add the `InventoryProps.PropDefinition` to that remote avatar's `_inventoryProps` ([04](cookbook/player-inventory-items.md#held-item)).

## Dedicated servers

- `manifest.json` `"platform": "Universal"` (or `Server`), otherwise the server doesn't load the mod ([02](02-project-setup.md#manifestjson)). Dependencies go in the server's `Libs/`.
- `OnSdkInitialized` is **not** called on a dedicated server (no title scene). Put registration (items, sounds, packets, saveables, update hooks) in an idempotent `Setup()` that is also called from `IOnBeforeLoadSaveReceiver.OnBeforeLoadSave` and `OnGameStart` (see `templates/MyMod.cs`).
- `LoaderEnvironment.IsDedicatedServer` tells you where you are. Guard every `LocalPlayer` access with `!LoaderEnvironment.IsDedicatedServer`.
- `IOnInWorldUpdateReceiver`, `SdkEvents.OnInWorldUpdate` and the obsolete `OnWorldUpdatedCallback` **never fire on a dedicated server** (they need `LocalPlayer.IsInWorld`). Host logic that ticks there must also subscribe to `GlobalEvents.OnUpdate`, gated by a flag you set in `OnGameStart`.
- Some Harmony targets that are fine on a client crash the server at boot (seen: `BaseTrapController.IgnoreActor`). Patch class by class (`harmony.CreateClassProcessor(type).Patch()` in a try/catch, with `HarmonyPatchAll = false`) so you can skip one on the server, and bisect a boot crash by disabling mods one at a time.
- Clients that join a game never read a save, so `OnBeforeLoadSave` doesn't run for them. Register blueprints and other per-world things again from `OnGameStart` too (idempotently), or joining players get none.
- At `OnGameStart` the server has no terrain or colliders yet. Before putting saved objects back, wait until `Terrain.activeTerrain` exists and a downward raycast hits (check twice a second, only until it does), otherwise they fall through to y=0.
- The server has its own hidden player (a Bolt entity at the spawn point). It shows up in `PlayerTracker.AllPlayers` on the server and on every client. Look players up by id; don't count them or pick "the nearest player" from that list without skipping it.
- Server logs: `<ServerDir>/_RedLoader/Latest.log` for `RLog`; game exceptions go to the server's stdout.
- RedLoader 0.8+ does not run on Linux Docker servers ([01](01-prerequisites.md#known-loader-issues-github-issues), issue #44).
- The server's Steam id: `GameServerManager.ServerId` stays 0 on a dedicated server (also with LanOnly off). Use `Steamworks.SteamGameServer.GetSteamID()` once `SteamGameServer.BLoggedOn()` is true (a few seconds after start). Ports, max players and password: `GameServerManager` statics.
- A DS on the same PC as the client: most routers do not loop back, so its public ip:port never answers from inside. Its LAN address answers on the GAME port (`DedicatedServerByIpPortRequest` with the query port or 127.0.0.1 failed); check the returned Steam id is the one you expect.
- Driving the game's join from code: after a failed join the MultiplayerMenu page (its own scene) stays open, `TitleMenu` is not found and `BottomCanvas` is inactive, so pressing title buttons again fails. Close it by clicking any active button named "Back", or reuse the already-open `DedicatedServerBrowser`.
- `"LanOnly": true` (the default in `dedicatedserver.cfg`) still logs on to Steam and gets a Steam id: a mod that lists servers publicly must read `LanOnly` from the cfg itself and skip those (nobody outside the LAN can join).
- Joining a server from a test client by IP: `CoopSteamManager.ShowDedicatedServerJoinByIpDialog("<LAN IP>:<game port>")` then `ModalDialogManager._instance.Current.OnOption1()`. Loopback or the query port fail with NotFound.

## Testing multiplayer

How to run a host and a client, test pitfalls and what to check: [09](09-testing.md#multiplayer-tests).
