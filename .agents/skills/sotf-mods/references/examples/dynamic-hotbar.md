# Dynamic Hotbar

Switch between the items on your number keys with the mouse wheel. A rounded bar with the key items fades in at the bottom centre while you switch, names the selected item, then fades out. Putting an item away and drawing the next plays at double speed.

**Repo** [ChoqueCastroLD/sotf-dynamic-hotbar](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar) · **Version** 1.1.0 · **Multiplayer** client side: only players who want it need it. Every switch goes through the game's own hotkey path, so other players see a normal item change. Also works in single player.

## Contents

[Files](#files) · [Input](#input) · [Items](#items) · [Harmony](#harmony) · [UI](#ui) · [Reusable lessons](#reusable-lessons)

## Files

- [`Mod.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Mod.cs): the `SonsMod` entry point; calls `Hotbar.Boot` from `OnSdkInitialized`.
- [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs): everything else: the wheel tick, when the wheel is left alone, slot stepping and committing, quick hands, the hotkey postfix, and the UI (build, layout, animation, rounded sprites).
- [`DynamicHotbar.csproj`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/DynamicHotbar.csproj), [`manifest.json`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/manifest.json), [`README.md`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/README.md).

## Input

| Technique | Where | How it works |
|---|---|---|
| **Input** · Reading the wheel | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.Tick` | One read per frame: `Mouse.current.scroll.ReadValue().y` (±120 per notch on this Input System; newer ones report ±1). `Hotbar.Scroll` adds deltas up and steps once per full notch, so smooth-scrolling mice and touchpads don't jump. No action in the game's input map is bound to the wheel during play, so there is nothing to rebind or block. Nothing else runs per frame unless the wheel moved, a switch is pending or the bar is visible. |
| **Input** · When to leave the wheel alone | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.CanWheel`, `Hotbar.OtherModHasWheel` | Only in `PlayerInventory.PlayerViews.World` with the cursor hidden, `LocalPlayer.IsInWorld`, not `IsGliding` or `IsInGolfCart`, not swimming, under water, on a rope or climbing (`AnimControl._isSwimming/onRope/cliffClimb`), and none of the blocking `Sons.Input.InputSystem.GetState` states (menu, inventory, chat, console, text input, radial, construction, structure crafting, vehicle, cutscene, modal dialog...), and the game's own `ItemHotkey.Hotkey1` action enabled. Not `IsConstructing` (true whenever a stick, log or stone is in hand) and not `IsInMidAction` (the wheel should work mid swing; the commit waits instead). Items that zoom or tune with the wheel (GPS 529/657, tracker 412, binoculars 341, action camera 637, radio 590, walkie-talkie 486, books 552/589, bunker map 693) keep it. Other mods are detected with no hard reference: [Drones](drones.md) `Drones.Pilot.Fpv` and [Joyride](joyride.md) `Joyride.Rider.Seated` by reflection, [Wingsuit](wingsuit.md) through its `wingsuit.api` AppDomain data (`Flying`). |

## Items

| Technique | Where | How it works |
|---|---|---|
| **Items** · Hotkey slots and switching | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.Usable`, `Hotbar.Step`, `Hotbar.Commit`, `Hotbar.CurrentSlot` | `ItemHotkeyController._instance._hotkeySaveData.RightHandItemIds/LeftHandItemIds` are 10-entry lists; key N is index N (key 0 is index 0), shown in the order 1..9, 0. Slots are usable if the player owns or holds the right-hand item (`inv.AmountOf`) and it is not food or drink (`_uiData._leftClick` eat/drink/take): `CanEquipItemInRightHand` is true for consumables, and `TriggerItemHotkey` on one eats it. The list is built from the item type only, because `CanEquipItemInRightHand` is false for everything while a torch is being lit. Scrolling moves a pending index with wraparound; 160 ms after the last notch, once the hands are free (`!IsInMidAction`, `_currentEquipState == Idle`, `CanEquipItemInRightHand`, waited for up to 1.5 s), `TriggerItemHotkey(index)` runs, which is the game's own key handler (it animates, syncs and respects every vanilla rule). |
| **Items** · Quick hands | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.ArmQuick`, `Hotbar.QuickHands` | Shovel to axe takes 0.86 s because the put-away animation is long. `LocalPlayer.Animator.speed = 2` from the moment the hotkey fires brings it to ~0.46 s (waiting for the hand state to leave Idle first missed the whole put-away: it does not leave Idle on this path). It is set only if the speed was 1, and restored to 1 (only if still 2) 0.25 s after the held item changes, 0.7 s if it never changes (the game refused), or after 1.2 s. Stashing instantly with `StashRightHandItem` did not shorten anything. |

## Harmony

| Technique | Where | How it works |
|---|---|---|
| **Harmony** · Number keys show the bar too | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.KeyPressed` | A plain typed postfix `Postfix(int index)` on `ItemHotkeyController.TriggerItemHotkey(int)`. A counter set around the mod's own call tells its own switches from the player's key presses. |

## UI

| Technique | Where | How it works |
|---|---|---|
| **UI** · A fading bar | [`Hotbar.cs`](https://github.com/ChoqueCastroLD/sotf-dynamic-hotbar/blob/main/Hotbar.cs) `Hotbar.Build`, `Hotbar.Layout`, `Hotbar.Animate`, `Hotbar.Rounded` | A `ScreenSpaceOverlay` canvas (sort order 25, `CanvasScaler` 1920×1080 match height) with a `CanvasGroup` for the fade. Rounded slots are nine-sliced sprites drawn once into a `Texture2D`. Icons are the vanilla `_uiData._icon` (white, reads well on dark). Layout is rebuilt only when the hotkey ids change. The selection stays on the chosen slot until the held item really changes (or 1.5 s), so it does not jump back while the old item is still being put away. The name pill is sized from `TMP.GetPreferredValues`. |

## Reusable lessons

- **Drive the game's own action instead of copying it.** Calling `TriggerItemHotkey` gives the real animations, network sync and edge cases (pressing the held item's key puts it away) for free.
- **Il2Cpp Harmony: keep patches typed and plain.** Prefixes using `__args` or `__originalMethod` on Il2Cpp methods crashed the game, and so did throwing every frame inside an input prefix. Typed parameters (`int index`, `InputSystem.Action axis` read through `axis._actionId`) work.
- **Animator speed is shared state.** Change it only from the value you expect and put it back only if it still holds your value, with a time cap, so another mod or a cutscene never gets stuck fast. ×2 was stable over many switches; one ×3 test crashed.
- **Find silent exits with a trace flag.** A public static `Trace` bool turned on by the harness through reflection logged every refused or empty step, which showed the lost notches came from `CanEquipItemInRightHand` while the lighter lit a torch.
- **A batchmode co-op client cannot equip items at all**, not even with the game's `TryEquip`, so equip features can only be checked on the host or a real client.
