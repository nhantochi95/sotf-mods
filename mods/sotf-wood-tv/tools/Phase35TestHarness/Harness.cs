using System.Collections;
using RedLoader;
using SonsSdk.Attributes;
using Sons.Crafting.Structures;
using Sons.Gameplay;
using Sons.Gui;
using Sons.Weapon;
using SonsSdk;
using SotfCore;
using SotfVietHoa;
using SotfWoodTv;
using SUI;
using TheForest;
using TheForest.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static SUI.SUI;

namespace Phase35TestHarness;

/// <summary>
/// Automated verification for BOTH Phase 3 (4 TV/Speaker blueprints, 2 book pages, multi-TV, speakers, refund)
/// and Phase 5 (SotfVietHoa dynamic Vietnamese SDF font, Menus/Items/Robby/Book/PauseMenu rendering).
/// </summary>
public sealed class HarnessMod : SonsMod, IOnUpdateReceiver
{
    private bool _started;
    private float _beat;

    public void OnUpdate()
    {
        if (!_started || Time.realtimeSinceStartup < _beat) return;
        _beat = Time.realtimeSinceStartup + 5f;
        RLog.Msg($"[P35] beat frame={Time.frameCount} timeScale={Time.timeScale}");
    }

    protected override void OnGameStart()
    {
        if (_started) return;
        _started = true;
        _stack.Push(RunFullAudit());
        Pump().RunCoro();
    }

    // Runs nested steps itself: RedLoader drops a throwing coroutine without a log line, and the static stack keeps the steps alive
    private static readonly Stack<IEnumerator> _stack = new();

    private static IEnumerator Pump()
    {
        while (_stack.Count > 0)
        {
            bool more;
            try { more = _stack.Peek().MoveNext(); }
            catch (Exception ex) { RLog.Error($"[P35] FAIL test script threw: {ex}"); Application.Quit(); yield break; }
            if (!more) { _stack.Pop(); continue; }
            if (_stack.Peek().Current is IEnumerator inner) { _stack.Push(inner); continue; }
            yield return _stack.Peek().Current;
        }
    }

    private static IEnumerator RunFullAudit()
    {
        string outDir = Environment.GetEnvironmentVariable("P35_OUT") ?? Path.GetTempPath();
        Directory.CreateDirectory(outDir);
        var errors = new List<string>();

        yield return new WaitForSeconds(5f);
        float wait = 0f;
        while (!LocalPlayer.IsInWorld && wait < 30f)
        {
            wait += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        // ---- 1. PHASE 5: VietHoa Localization & Vietnamese Font Check ----
        yield return new WaitForSeconds(1.5f); // let deferred 1s font/table apply complete
        string viSingle = LocalizationTools.MenusTable?.GetEntry("SINGLE_PLAYER")?.Value ?? "";
        string viStick = LocalizationTools.ItemsTable?.GetEntry("STICK")?.Value ?? "";
        string viRobby = LocalizationTools.RobbyTable?.GetEntry("FOLLOW_ME")?.Value ?? "";
        RLog.Msg($"[P35] VietHoa: FontReady={VietnameseFontPatcher.IsReady} ({VietnameseFontPatcher.ActiveFontSource}), LoadedKeys={LocalizationApplier.LoadedKeyCount}, SINGLE_PLAYER='{viSingle}', STICK='{viStick}', FOLLOW_ME='{viRobby}'");

        if (!VietnameseFontPatcher.IsReady) errors.Add("Vietnamese fallback TMP font failed to initialize");
        if (LocalizationApplier.LoadedKeyCount < 1600) errors.Add($"Expected >=1600 VietHoa keys, got {LocalizationApplier.LoadedKeyCount}");
        if (!viSingle.Contains("Chơi", StringComparison.OrdinalIgnoreCase)) errors.Add($"MenusTable.SINGLE_PLAYER not Vietnamese: '{viSingle}'");
        if (!viStick.Contains("Cành", StringComparison.OrdinalIgnoreCase)) errors.Add($"ItemsTable.STICK not Vietnamese: '{viStick}'");

        // Render a crisp temporary diacritic stress banner ("Ặ Ễ Ữ Ợ") and capture PauseMenu in Vietnamese!
        var fontTestPanel = (SPanelOptions)RegisterNewPanel("P35.VietHoaFontBanner", enableInput: false)
            .OverrideSorting(260)
            .Anchor(AnchorType.TopCenter).Pivot(0.5f, 1f).Position(0, -18)
            .Size(960, 48)
            .Background(new Color(0.05f, 0.06f, 0.09f, 1f), EBackground.Round8)
            .Padding(14, 14, 6, 6);
        var fontLbl = SLabel.Text("<b>KIỂM TRA PHÔNG TIẾNG VIỆT:</b>  Ặ Ễ Ữ Ợ ặ ễ ữ ợ Đ đ  ·  Chơi đơn · Túi đồ · Sách bản vẽ · Lò sưởi · Bảng lệnh Kelvin")
            .FontSize(17).FontColor(Color.white).Size(height: 36);
        if (fontLbl.TextObject != null) fontLbl.TextObject.alignment = TextAlignmentOptions.Center;
        fontTestPanel.Add(fontLbl);
        fontTestPanel.Active(true);

        // Open Pause Menu to verify vanilla SOTF menu buttons render Vietnamese cleanly with zero boxes
        var pauseMenu = UnityEngine.Object.FindObjectOfType<PauseMenu>(true);
        if (pauseMenu != null)
        {
            pauseMenu.Open();
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "viethoa_pause_menu.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            pauseMenu.Close();
            yield return new WaitForSecondsRealtime(0.4f);
            RLog.Msg("[P35] Captured viethoa_pause_menu.png");
        }
        fontTestPanel.Active(false);

        // ---- 2. PHASE 3: TV Blueprint Book Pages (2 pages "TV & RẠP" with live game icons) ----
        try
        {
            DebugConsole.Instance.SendCommand("godmode on");
            DebugConsole.Instance.SendCommand("enemies off");
            DebugConsole.Instance.SendCommand("locktimeofday 12:00");
        }
        catch { }
        yield return new WaitForSeconds(0.4f);

        LocalPlayer.Inventory.TryEquip(ItemTools.Identifiers.BlueprintBook, false, false, false);
        yield return new WaitForSeconds(2.2f);
        BlueprintBookController? activeBook = null;
        foreach (var b in UnityEngine.Object.FindObjectsOfType<BlueprintBookController>())
        {
            if (b != null && b.gameObject.activeInHierarchy) { activeBook = b; break; }
        }
        if (activeBook == null || activeBook._pages?._pages == null)
        {
            errors.Add("Active BlueprintBookController not found");
        }
        else
        {
            var pages = activeBook._pages._pages;
            int foundTvPages = 0;
            for (int idx = 0; idx < pages.Count; idx++)
            {
                var p = pages[idx];
                if (p?._topRecipe == null) continue;
                int tid = p._topRecipe._id;
                if (tid != TvCatalog.TvSmallId && tid != TvCatalog.TvCinemaId) continue;

                foundTvPages++;
                activeBook.StartCoroutine(activeBook.FlipPageForward(idx));
                yield return new WaitForSeconds(1.0f);
                activeBook._currentPageIndex = idx;
                activeBook.SwapPageTexture();
                if (activeBook._padMaterial != null) activeBook.UpdateBaseColorMapTexture(activeBook._padMaterial);
                if (activeBook._pageMaterial != null) activeBook.UpdateBaseColorMapTexture(activeBook._pageMaterial);
                activeBook.UpdatePageLocalization();
                activeBook.UpdatePageObjects();
                yield return new WaitForSeconds(0.5f);

                string shotName = tid == TvCatalog.TvSmallId ? "tv_book_page_1.png" : "tv_book_page_2.png";
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, shotName));
                yield return new WaitForSeconds(0.4f);
                string tName = activeBook._topBlueprintName?.text ?? "";
                string bName = activeBook._bottomBlueprintName?.text ?? "";
                RLog.Msg($"[P35] Captured {shotName} (idx={idx}, title='{activeBook._title?.text}', top='{tName}', bot='{bName}')");
                if (string.IsNullOrWhiteSpace(tName) || string.IsNullOrWhiteSpace(bName))
                    errors.Add($"Blank recipe label on {shotName}: top='{tName}', bot='{bName}'");
            }
            if (foundTvPages != 2) errors.Add($"Expected 2 TV book pages, found {foundTvPages}");
        }
        try { LocalPlayer.Inventory.StashHeldItems(false, true); } catch { }
        yield return new WaitForSeconds(0.7f);

        // Quick interactive wall-TV flat-ground rejection check
        try
        {
            var placeAct = LocalPlayer.SpecialActions?.GetComponentInChildren<TheForest.Player.Actions.PlayerStructurePlaceAction>();
            if (placeAct != null)
            {
                foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true)) r.enabled = false;
                LocalPlayer.Transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                LocalPlayer.CamRotator.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
                ConstructionTools.PlaceStructureInteractive(TvCatalog.TvWallId);
            }
        }
        catch { }
        yield return new WaitForSeconds(0.5f);
        try
        {
            var placeAct = LocalPlayer.SpecialActions?.GetComponentInChildren<TheForest.Player.Actions.PlayerStructurePlaceAction>();
            var op = placeAct?._defaultPlaceOperation;
            if (op != null && op._recipe != null && op._recipe._id == TvCatalog.TvWallId)
            {
                bool groundValid = op.ShowGhostAsValid;
                RLog.Msg($"[P35] Wall-TV flat-ground placement check: ShowGhostAsValid={groundValid}, surface='{TvPlacementPatch.LastSurfaceKind}' (expected False)");
                if (groundValid) errors.Add("Wall TV (772020) was unexpectedly allowed on flat ground");
                if (placeAct!.InPlacementMode) placeAct.ExitPlacementMode();
            }
        }
        catch { }
        yield return new WaitForSeconds(0.3f);

        // ---- 3. PHASE 3: Build All 4 TV & Speaker Blueprints + Verify Multi-TV, Speaker Boost & Refund ----
        var sys = StructureCraftingSystem._instance;
        var basePos = LocalPlayer.Transform.position + LocalPlayer.Transform.forward * 5.0f;
        var terrain = Terrain.activeTerrain;
        float GroundY(Vector3 p) => terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : p.y;

        Vector3 right = Vector3.Cross(Vector3.up, LocalPlayer.Transform.forward).normalized;
        Vector3 fwd = new Vector3(LocalPlayer.Transform.forward.x, 0f, LocalPlayer.Transform.forward.z).normalized;
        Quaternion facePlayer = Quaternion.LookRotation(-fwd, Vector3.up);

        // Build vanilla wooden table + TV Để Bàn on top of table
        Vector3 tablePos = basePos - right * 3.1f;
        tablePos.y = GroundY(tablePos);
        var tableRecipe = ConstructionTools.GetRecipe("TableRecipe");
        if (tableRecipe != null)
        {
            sys.PlaceStructureNode(tableRecipe, tablePos, facePlayer, false, default, true, false, null);
            yield return null;
        }
        Vector3 tvSmallPos = tablePos + Vector3.up * 0.96f;
        var rSmall = ConstructionTools.GetRecipe(TvCatalog.TvSmallId);
        var rWall = ConstructionTools.GetRecipe(TvCatalog.TvWallId);
        var rCinema = ConstructionTools.GetRecipe(TvCatalog.TvCinemaId);
        var rSpeaker = ConstructionTools.GetRecipe(TvCatalog.TvSpeakerId);

        if (rSmall == null || rWall == null || rCinema == null || rSpeaker == null)
        {
            errors.Add($"Missing TV recipes: small={rSmall != null}, wall={rWall != null}, cinema={rCinema != null}, spk={rSpeaker != null}");
        }
        else
        {
            Vector3 cinemaPos = basePos + fwd * 2.4f;
            cinemaPos.y = GroundY(cinemaPos);

            Vector3 wallTvPos = basePos + right * 3.3f;
            wallTvPos.y = GroundY(wallTvPos) + 1.35f;

            Vector3 spkPos = basePos - right * 1.65f - fwd * 0.35f;
            spkPos.y = GroundY(spkPos);

            sys.PlaceStructureNode(rSmall, tvSmallPos, facePlayer, false, default, true, false, null);
            sys.PlaceStructureNode(rWall, wallTvPos, facePlayer, false, default, true, false, null);
            sys.PlaceStructureNode(rCinema, cinemaPos, facePlayer, false, default, true, false, null);
            sys.PlaceStructureNode(rSpeaker, spkPos, facePlayer, false, default, true, false, null);
            yield return new WaitForSeconds(0.8f);

            TvWorldManager.SyncFromWorld();
            var (_, maxDist, spkCount) = TvWorldManager.ComputeAudioDistances(cinemaPos);
            RLog.Msg($"[P35] Built world structures: TVs={TvWorldManager.BuiltTvCount}, Speakers={TvWorldManager.BuiltSpeakerCount}, CinemaAudioMaxDist={maxDist:F1}m (nearbySpeakers={spkCount})");

            if (TvWorldManager.BuiltTvCount < 3) errors.Add($"Expected >=3 built TVs, got {TvWorldManager.BuiltTvCount}");
            if (TvWorldManager.BuiltSpeakerCount < 1) errors.Add($"Expected >=1 built speaker, got {TvWorldManager.BuiltSpeakerCount}");
            if (spkCount < 1 || maxDist <= SotfWoodTv.Config.MaxAudioDistance.Value) errors.Add($"External speaker boost failed: spk={spkCount}, maxDist={maxDist}");

            // Capture daytime view of all 4 Blender TV & Speaker models using HDRP camera
            Vector3 savedPlayerPos = LocalPlayer.Transform.position;
            LocalPlayer.Transform.position = basePos - right * 8.5f;
            yield return new WaitForSeconds(0.25f);
            yield return CaptureStudioShot(
                basePos - fwd * 5.2f + Vector3.up * 2.15f,
                basePos + fwd * 0.6f + Vector3.up * 1.15f,
                Path.Combine(outDir, "tv_all_models_day.png"));
            LocalPlayer.Transform.position = savedPlayerPos;
            yield return new WaitForSeconds(0.2f);

            // Capture upgraded F6 -> TV tab showing built TV switcher & speaker boost
            Core.OpenMenu(SotfWoodTvUi.PageId);
            yield return new WaitForSecondsRealtime(0.45f);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "tv_hub_ui.png"));
            yield return new WaitForSecondsRealtime(0.4f);
            Core.CloseMenu();
            yield return new WaitForSecondsRealtime(0.3f);

            // Real player view: the shared [E] pill on the TV, then a local clip with four coloured corners (P35_CLIP)
            yield return LookAtStructure(cinemaPos, 3.6f, 2.1f); // above the demo reindeer
            CheckPrompt("cinema", "Điều khiển", errors);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "prompt_tv.png"));
            yield return new WaitForSeconds(0.4f);

            string clip = Environment.GetEnvironmentVariable("P35_CLIP") ?? "";
            if (clip.StartsWith("https://") || File.Exists(clip))
            {
                foreach (var (name, pos, back, up) in new[] { ("cinema", cinemaPos, 3.6f, 2.1f), ("small", tvSmallPos, 2.2f, 0.35f), ("wall", wallTvPos, 2.4f, 0.1f) })
                {
                    var tv = NearTv(pos);
                    if (tv == null) { errors.Add("No TV near " + name); continue; }
                    TvWorldManager.SelectTv(tv);
                    yield return LookAtStructure(pos, back, up);
                    bool started = SotfWoodTvMod.Instance.Play(clip, false);
                    float t0 = Time.realtimeSinceStartup;
                    yield return new WaitForSeconds(0.5f);
                    if (!HasPicture()) CheckPrompt(name + " while loading", "Đang tải", errors);
                    while (Time.realtimeSinceStartup - t0 < 60f && !HasPicture()) yield return null;
                    float loadSec = Time.realtimeSinceStartup - t0;
                    if (!HasPicture()) errors.Add($"No picture on {name} after {loadSec:F0} s");
                    yield return new WaitForSeconds(12f);
                    RLog.Msg($"[P35] Video on {name} ({tv.Def.DisplayName}): started={started}, picture={HasPicture()}, first picture after {loadSec:F1} s");
                    CheckPrompt(name + " with picture", "Đang phát", errors);
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"video_{name}.png"));
                    yield return new WaitForSeconds(0.5f);
                }
                var play = new List<float>(300);
                for (int i = 0; i < 300; i++) { yield return null; play.Add(Time.unscaledDeltaTime * 1000f); }
                play.Sort();
                RLog.Msg($"[P35] FPS while playing (300 frames): avg={play.Average():F2} ms, p99={play[297]:F2} ms");
                SotfWoodTvMod.Instance.StopFromUi();
            }

            // Decor prompt on whatever decor the demo save already holds
            yield return new WaitForSeconds(0.5f);
            RLog.Msg($"[P35] Alive after stopping the video (frame {Time.frameCount})");
            ScrewStructure? decor = null;
            try { decor = FindBuilt(771020); }
            catch (Exception ex) { RLog.Error($"[P35] FindBuilt: {ex}"); }
            RLog.Msg($"[P35] Gift box found: {decor != null}");
            if (decor == null) RLog.Warning("[P35] No gift box in this save, decor prompt not checked");
            else
            {
                yield return LookAtStructure(decor.transform.position, 1.6f, 0.15f);
                CheckPrompt("gift box", "[E]", errors);
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "prompt_decor.png"));
                yield return new WaitForSeconds(0.3f);
                CoreHud.Toast("Thông báo thử: Ặ Ễ Ữ Ợ Đ", 3f);
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "prompt_and_toast.png"));
                yield return new WaitForSeconds(0.4f);
            }

            // Verify destruction refund on one built speaker
            int pickupsBefore = UnityEngine.Object.FindObjectsOfType<PickUp>().Length;
            ScrewStructure? spkStruct = null;
            var mgrList = ScrewStructureManager._instance?._structures;
            if (mgrList != null)
            {
                for (int i = 0; i < mgrList.Count; i++)
                {
                    var ss = mgrList[i]?.TryCast<ScrewStructure>();
                    if (ss != null && ss._recipe != null && ss._recipe._id == TvCatalog.TvSpeakerId)
                    {
                        spkStruct = ss;
                        break;
                    }
                }
            }
            if (spkStruct != null)
            {
                var dest = spkStruct.GetComponent<ScrewStructureDestruction>();
                if (dest != null)
                {
                    dest.DestroyStructure();
                    yield return new WaitForSeconds(0.8f);
                    int pickupsAfter = UnityEngine.Object.FindObjectsOfType<PickUp>().Length;
                    RLog.Msg($"[P35] Speaker destruction refund check: pickups {pickupsBefore} -> {pickupsAfter} (+{pickupsAfter - pickupsBefore})");
                    if (pickupsAfter <= pickupsBefore) errors.Add("Destroying built TV speaker did not spawn refunded pickups");
                }
            }
        }

        // ---- 4. Measure 1080p Idle FPS with ALL mods loaded (including SotfVietHoa + SotfWoodTv v2.0 + SotfDecor) ----
        var samples = new List<float>(120);
        for (int i = 0; i < 120; i++)
        {
            yield return null;
            samples.Add(Time.unscaledDeltaTime * 1000f);
        }
        samples.Sort();
        float avgMs = samples.Average();
        float p99Ms = samples[(int)(samples.Count * 0.99f)];
        RLog.Msg($"[P35] Idle FPS (120 frames, SotfCore+TVv2+Decor+Xmas+VietHoa): avg={avgMs:F2} ms, p99={p99Ms:F2} ms");

        if (errors.Count == 0)
            RLog.Msg($"[P35] PASS all Phase 3 & Phase 5 checks (VietHoa={LocalizationApplier.LoadedKeyCount} keys, Font={VietnameseFontPatcher.ActiveFontSource}, TVs={TvWorldManager.BuiltTvCount}, avg={avgMs:F2}ms, p99={p99Ms:F2}ms)");
        else
            RLog.Error("[P35] FAIL: " + string.Join(" | ", errors));

        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    private static ScrewStructure? FindBuilt(int recipeId)
    {
        var built = ScrewStructureManager._instance?._structures;
        for (int i = 0; built != null && i < built.Count; i++)
        {
            var ss = built[i]?.TryCast<ScrewStructure>();
            if (ss != null && ss._recipe != null && ss._recipe._id == recipeId) return ss;
        }
        return null;
    }

    // IsTvCurrentlyPlaying is also true while downloading, so ask for a real uploaded frame
    private static bool HasPicture()
        => new[] { "_isPlaying", "_uploadedFirstFrame" }.All(f => (bool)typeof(SotfWoodTvMod)
            .GetField(f, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(SotfWoodTvMod.Instance)!);

    private static TvWorldInstance? NearTv(Vector3 pos)
        => TvWorldManager.FindByRecipeAndPos(TvCatalog.TvCinemaId, pos, 0.6f) ?? TvWorldManager.FindByRecipeAndPos(TvCatalog.TvSmallId, pos, 0.6f) ?? TvWorldManager.FindByRecipeAndPos(TvCatalog.TvWallId, pos, 0.6f);

    /// <summary>Puts the player in front of a structure (its +Z side when it has one) and aims at it.</summary>
    private static IEnumerator LookAtStructure(Vector3 pos, float back, float up)
    {
        var near = NearTv(pos);
        var front = near != null && Vector3.Distance(near.Position, pos) < 0.5f ? near.ScreenQuad.transform.forward : Vector3.back;
        front.y = 0f; front.Normalize();
        var stand = pos + front * back;
        var terrain = Terrain.activeTerrain;
        stand.y = terrain.SampleHeight(stand) + terrain.transform.position.y + 0.1f;
        foreach (var r in LocalPlayer.Transform.GetComponentsInChildren<SimpleMouseRotator>(true)) r.enabled = false;
        LocalPlayer.Transform.position = stand;
        yield return new WaitForSeconds(0.6f);
        for (int i = 0; i < 4; i++)
        {
            var d = pos + Vector3.up * up - LocalPlayer.MainCamTr.position;
            LocalPlayer.Transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
            LocalPlayer.CamRotator.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, 0f, 0f);
            yield return null;
        }
        yield return new WaitForSeconds(0.6f);
    }

    private static void CheckPrompt(string what, string expected, List<string> errors)
    {
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        string text = typeof(CoreHud).GetField("_promptText", F)?.GetValue(null) as string ?? "";
        var panel = (typeof(CoreHud).GetField("_prompt", F)?.GetValue(null) as SPanelOptions)?.Root;
        var label = (typeof(CoreHud).GetField("_promptLbl", F)?.GetValue(null) as SLabelOptions)?.TextObject;
        float off = panel != null && label != null
            ? Mathf.Abs(panel.transform.TransformPoint(panel.GetComponent<RectTransform>().rect.center).y - label.transform.TransformPoint(label.textBounds.center).y) : -1f;
        RLog.Msg($"[P35] Prompt on {what}: '{text}', text centre off by {off:F1} px, cursor={Cursor.visible}");
        if (!text.Contains(expected)) errors.Add($"Prompt on {what} missing: '{text}'");
        if (off > 6f) errors.Add($"Prompt text on {what} not centred ({off:F1} px)");
    }

    private static IEnumerator CaptureStudioShot(Vector3 camPos, Vector3 lookAt, string path)
    {
        var mainCam = Camera.main ?? LocalPlayer.MainCam;
        var go = new GameObject("P35_ShotCam");
        var cam = go.AddComponent<Camera>();
        if (mainCam != null)
        {
            cam.CopyFrom(mainCam);
            try { mainCam.GetComponent<HDAdditionalCameraData>()?.CopyTo(go.AddComponent<HDAdditionalCameraData>()); } catch { }
        }
        go.transform.position = camPos;
        go.transform.LookAt(lookAt);
        cam.fieldOfView = 58f;
        cam.nearClipPlane = 0.05f;

        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        for (int i = 0; i < 35; i++) yield return null;

        try
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
            UnityEngine.Object.Destroy(tex);
        }
        catch (Exception ex)
        {
            RLog.Warning($"[P35] CaptureStudioShot failed: {ex.Message}");
        }

        UnityEngine.Object.Destroy(go);
        rt.Release();
        RLog.Msg($"[P35] Captured {Path.GetFileName(path)}");
    }
}
