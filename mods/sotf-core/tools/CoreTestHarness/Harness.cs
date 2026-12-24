using System.Collections;
using RedLoader;
using Sons.Input;
using SonsSdk;
using SotfCore;
using SotfHouseBlueprints;
using TheForest.Utils;
using UnityEngine;

namespace CoreTestHarness;

/// <summary>
/// Dev-only harness verifying all 5 mods loaded together, opening the SotfCore F6 hub,
/// capturing screenshots of every tab, verifying InputState.Locked is NOT stuck after close,
/// verifying House Designer toggles cleanly, and measuring idle frame time.
/// </summary>
public sealed class HarnessMod : SonsMod
{
    private bool _started;

    protected override void OnGameStart()
    {
        if (_started) return;
        _started = true;
        RunAudit().RunCoro();
    }

    private static IEnumerator RunAudit()
    {
        string outDir = Environment.GetEnvironmentVariable("CORE_OUT") ?? Path.GetTempPath();
        Directory.CreateDirectory(outDir);
        var errors = new List<string>();

        yield return new WaitForSeconds(5f);
        float wait = 0f;
        while (!LocalPlayer.IsInWorld && wait < 30f)
        {
            wait += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        RLog.Msg($"[CoreHarness] InWorld={LocalPlayer.IsInWorld}, RegisteredMods={CoreNet.Mods.Count}, Pages={CoreMenu.RegisteredPageIds.Count}, Hotkeys={CoreHotkeys.All.Count}");
        foreach (var m in CoreNet.Mods)
            RLog.Msg($"[CoreHarness]   Mod: {m.Id} v{m.Version} ({m.SyncStatus})");
        foreach (var p in CoreMenu.RegisteredPageIds)
            RLog.Msg($"[CoreHarness]   Page: {p}");
        foreach (var h in CoreHotkeys.All)
            RLog.Msg($"[CoreHarness]   Hotkey: {h.Id} = {h.KeyLabel} (conflict={h.ConflictWith ?? "none"})");

        if (CoreNet.Mods.Count < 5)
            errors.Add($"Expected >=5 registered mods, got {CoreNet.Mods.Count}");
        if (CoreMenu.RegisteredPageIds.Count < 5)
            errors.Add($"Expected >=5 menu pages, got {CoreMenu.RegisteredPageIds.Count}");
        if (CoreHotkeys.All.Any(h => h.ConflictWith != null))
            errors.Add("Default hotkeys have unexpected conflicts!");

        // 1. Measure idle frame time (120 frames, menu closed)
        var samples = new List<float>(120);
        for (int i = 0; i < 120; i++)
        {
            yield return null;
            samples.Add(Time.unscaledDeltaTime * 1000f);
        }
        samples.Sort();
        float avgMs = samples.Average();
        float p99Ms = samples[(int)(samples.Count * 0.99f)];
        RLog.Msg($"[CoreHarness] Idle FPS (all 5 mods loaded, 120 frames): avg={avgMs:F2} ms, p99={p99Ms:F2} ms");

        // 2. Open unified F6 hub and capture every tab
        bool lockedBefore = InputSystem.GetState(InputState.Locked);
        Core.OpenMenu();
        yield return null;
        yield return null;

        if (!Core.IsMenuOpen)
            errors.Add("Core.OpenMenu() failed to open hub!");

        string[] tabs = { "tv", "christmas", "house", "decor", CoreMenu.SettingsPageId };
        for (int i = 0; i < tabs.Length; i++)
        {
            bool ok = CoreMenu.SelectPage(tabs[i]);
            if (!ok) errors.Add($"Failed to select tab '{tabs[i]}'");
            yield return null;
            yield return null;
            string shot = Path.Combine(outDir, $"tab_{i + 1}_{tabs[i].Replace('.', '_')}.png");
            ScreenCapture.CaptureScreenshot(shot);
            yield return new WaitForSeconds(0.4f);
            RLog.Msg($"[CoreHarness] Captured {Path.GetFileName(shot)} (active={Core.ActivePageId})");
        }

        // 3. Close hub and verify RedLoader 0.8.6 InputActionMapState(Locked) bug did NOT trigger!
        Core.CloseMenu();
        yield return null;
        yield return null;

        bool lockedAfter = InputSystem.GetState(InputState.Locked);
        bool menuAfter = InputSystem.GetState(InputState.Menu);
        RLog.Msg($"[CoreHarness] After CloseMenu: IsOpen={Core.IsMenuOpen}, LockedBefore={lockedBefore}, LockedAfter={lockedAfter}, MenuAfter={menuAfter}");
        if (Core.IsMenuOpen) errors.Add("Core.CloseMenu() left menu open");
        if (!lockedBefore && lockedAfter) errors.Add("SUI input-lock regression: InputState.Locked stuck true after CloseMenu!");
        if (menuAfter) errors.Add("InputState.Menu still true after CloseMenu!");

        // 4. Verify House Designer toggles cleanly
        Designer.Start();
        yield return null;
        bool designerStarted = Designer.Active;
        yield return new WaitForSeconds(0.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "house_prompt.png"));
        yield return new WaitForSeconds(0.4f);
        Designer.Stop();
        yield return null;
        bool designerStopped = !Designer.Active;
        RLog.Msg($"[CoreHarness] House Designer toggle: started={designerStarted}, stopped={designerStopped}");
        if (!designerStarted || !designerStopped) errors.Add("House Designer failed start/stop toggle");

        // 5. Verify hotkeys rebind & conflict detection logic (and revert back to default)
        var tvPaste = CoreHotkeys.All.FirstOrDefault(h => h.Id == "tv.paste_play");
        var houseKey = CoreHotkeys.All.FirstOrDefault(h => h.Id == "house.designer");
        if (tvPaste != null && houseKey != null)
        {
            tvPaste.SetKey(houseKey.Key);
            bool detected = tvPaste.ConflictWith != null && houseKey.ConflictWith != null;
            tvPaste.Reset();
            bool cleared = tvPaste.ConflictWith == null && houseKey.ConflictWith == null;
            RLog.Msg($"[CoreHarness] Hotkey conflict check: detected={detected}, cleared={cleared}");
            if (!detected || !cleared) errors.Add("Hotkey conflict detection or reset failed");
        }

        if (errors.Count == 0)
            RLog.Msg($"[CoreHarness] PASS all checks (5 mods, 5 tabs, 0 conflicts, LockedAfter={lockedAfter}, avg={avgMs:F2}ms, p99={p99Ms:F2}ms)");
        else
            RLog.Error("[CoreHarness] FAIL: " + string.Join(" | ", errors));

        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }
}
