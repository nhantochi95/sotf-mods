// Dev only. Runs the mod in a real world, measures frame time with it off/on in alternation, checks that switching off
// gives the original state back, takes screenshots and quits.
using System.Collections; using System.Diagnostics; using System.Text;
using RedLoader; using Sons.Atmosphere; using SonsSdk; using SonsSdk.Attributes; using SotfChristmas; using TheForest; using TheForest.Utils; using TheForest.World; using UnityEngine;
namespace ChristmasTestHarness;
public class ChristmasTestHarness : SonsMod, IOnUpdateReceiver
{
    static readonly string Out = Environment.GetEnvironmentVariable("XMAS_OUT") ?? ".";
    static readonly StringBuilder B = new();
    static readonly List<double> Frames = new();
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static bool _measure, _aim; static double _last;
    static void L(string s) { B.AppendLine(s); RLog.Msg("[XMAS] " + s); File.WriteAllText(Path.Combine(Out, "report.txt"), B.ToString()); }
    public override void OnSceneWasUnloaded(int i, string n) { base.OnSceneWasUnloaded(i, n); RLog.Msg("[XMAS] scene unloaded " + n); }
    protected override void OnInitializeMod() => SdkEvents.OnAfterSpawn.Subscribe(() => Run().RunCoro());
    public void OnUpdate() { var n = Clock.Elapsed.TotalMilliseconds; if (_measure) Frames.Add(n - _last); _last = n; if (_aim) { LocalPlayer.Transform.rotation = Quaternion.Euler(0f, 180f, 0f); LocalPlayer.CamRotator.transform.localRotation = Quaternion.identity; } }
    static void Cmd(string c) { try { DebugConsole.Instance.SendCommand(c); } catch (Exception e) { L("CMD " + c + " " + e.Message); } }
    static void Shot(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(Out, n + ".png"));
    static void Want(ConfigEntry<bool> e, bool v) { if (e.Value != v) ChristmasMod.Instance.Toggle(e); }
    // Every object the season swap can switch on or off, to prove that none changes while the mod is on
    static string Swap()
    {
        int n = 0, on = 0;
        foreach (var x in UnityEngine.Object.FindObjectsOfType<SeasonalAssetSwapper>(true))
            foreach (var s in new[] { x._spring, x._summer, x._autumn, x._winter }) if (s?._components != null) foreach (var c in s._components) if (c) { n++; if (c.gameObject.activeSelf) on++; }
        return $"componentObjects={on}/{n} ";
    }
    static string State()
    {
        var s = SnowHeightManager.Instance; var st = LocalPlayer.Transform.GetComponentInChildren<PlayerStats>();
        var sw = UnityEngine.Object.FindObjectsOfType<SeasonalAssetSwapper>(true); int[] by = new int[4]; foreach (var x in sw) if (x.isActiveAndEnabled) by[(int)x._appliedSeason]++;
        return $"season={SeasonsManager.ActiveSeason} gameplayHeight={s.CurrentSnowHeight:0.00} shaderHeight={Shader.GetGlobalVector(MSColorMapFeature.SnowHeightAngleRangePID)} shaderAmount={Shader.GetGlobalFloat(MSColorMapFeature.SnowAmountPID):0.00} inSnow={(st ? st.IsInSnow() : null)} raining={WeatherSystem.Instance.IsRaining} snowing={WeatherSystem.Instance.IsSnowing} swappers[Sp,Su,Fa,Wi]={string.Join(",", by)}";
    }
    static string Stats() { var f = Frames.OrderBy(x => x).ToList(); return $"n={f.Count} mean={f.Average():0.00}ms median={f[f.Count / 2]:0.00}ms p99={f[(int)(f.Count * .99)]:0.00}ms"; }
    static IEnumerator Run()
    {
        yield return new WaitForSeconds(8f);
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        Cmd("godmode on"); Cmd("locktimeofday 12:00");
        Want(Config.Enabled, false);
        yield return new WaitForSeconds(4f);
        try { LocalPlayer.Inventory.StashHeldItems(false, true); } catch (Exception e) { L("STASH " + e.Message); }
        LocalPlayer.MainRotator.enabled = false; LocalPlayer.CamRotator.enabled = false;
        var spot = LocalPlayer.Transform.position + new Vector3(0f, 0f, -28f);
        if (Physics.Raycast(spot + Vector3.up * 60f, Vector3.down, out var gh, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) spot = gh.point;
        LocalPlayer.Transform.SetPositionAndRotation(spot + Vector3.up * 1.5f, Quaternion.Euler(0f, 180f, 0f)); _aim = true;
        yield return new WaitForSeconds(4f);
        var eye = LocalPlayer.MainCamTr; L($"pos={LocalPlayer.Transform.position} vsync={QualitySettings.vSyncCount} res={Screen.width}x{Screen.height} quality={QualitySettings.GetQualityLevel()} caves={LocalPlayer.IsInCaves}");
        L("BEFORE " + Swap() + State()); Shot("1_day_off");
        yield return new WaitForSeconds(1f);
        try
        {
            var fw = eye.forward; fw.y = 0; fw.Normalize(); var right = Vector3.Cross(Vector3.up, fw);
            Vector3 Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? h.point : p;
            var c = LocalPlayer.Transform.position;
            ChristmasMod.Instance.PlaceTree(Ground(c + fw * 5f), 0f);
            ChristmasMod.Instance.PlaceTree(Ground(c + fw * 8f + right * 4f), 90f);
            var a = Ground(c + fw * 5f - right * 4f) + Vector3.up * 2.4f; var b = Ground(c + fw * 5f + right * 4f) + Vector3.up * 2.4f;
            ChristmasMod.Instance.PlaceString(a, b); ChristmasMod.Instance.PlaceString(b, b + fw * 7f); ChristmasMod.Instance.PlaceString(a, a + fw * 7f);
        } catch (Exception e) { L("PLACE " + e); }
        var sw = Stopwatch.StartNew(); Want(Config.Enabled, true); L($"switch on took {sw.Elapsed.TotalMilliseconds:0.0}ms");
        yield return new WaitForSeconds(8f);
        L("ON     " + Swap() + State()); Shot("2_day_on");
        yield return new WaitForSeconds(1f);
        for (int i = 0; i < 3; i++)
            foreach (var on in new[] { false, true })
            {
                Want(Config.Enabled, on); yield return new WaitForSeconds(2.5f);
                Frames.Clear(); _measure = true; yield return new WaitForSeconds(5f); _measure = false;
                L($"FPS on={on} {Stats()}");
            }
        foreach (var e in new[] { Config.SnowCover, Config.Snowfall, Config.RealLights })
        {
            Want(e, false); yield return new WaitForSeconds(2f); Frames.Clear(); _measure = true; yield return new WaitForSeconds(5f); _measure = false;
            L($"FPS on, without {e.Identifier}: {Stats()}"); Want(e, true); yield return new WaitForSeconds(1f);
        }
        foreach (var p in UnityEngine.Object.FindObjectsOfType<ParticleSystem>()) if (p.transform.root.name.StartsWith("SotfChristmas")) L($"PS {p.name} n={p.particleCount} max={p.main.maxParticles} playing={p.isPlaying} mat={p.GetComponent<ParticleSystemRenderer>()?.sharedMaterial?.shader?.name}");
        Cmd("locktimeofday 23:00"); Want(Config.Music, true);
        yield return new WaitForSeconds(9f); Shot("3_night_on");
        yield return new WaitForSeconds(1f); ChristmasUi.Toggle(); ChristmasUi.SetStatus("Kiểm tra bảng"); yield return new WaitForSeconds(1.5f); Shot("4_panel"); yield return new WaitForSeconds(1f); ChristmasUi.Close();
        var fresh = new DecorStore(new DecorFactory()); fresh.Load(Path.Combine(LoaderEnvironmentDir(), "SotfChristmas")); L("reloaded from file: " + fresh.Count + " decorations"); fresh.Clear();
        L("music file: " + string.Join(",", Directory.GetFiles(Path.Combine(LoaderEnvironmentDir(), "SotfChristmas"), "*").Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length)));
        Want(Config.Music, false); Want(Config.Enabled, false); yield return new WaitForSeconds(2f); Shot("5_night_off"); Cmd("locktimeofday 12:00");
        yield return new WaitForSeconds(5f); L("AFTER  " + Swap() + State()); Shot("6_day_off_again");
        int left = 0; foreach (var g in UnityEngine.Object.FindObjectsOfType<GameObject>(true)) if (g.name.StartsWith("SotfChristmas_")) left++;
        L("leftover objects: " + left); yield return new WaitForSeconds(1f);
        L("DONE"); Application.Quit();
    }
    static string LoaderEnvironmentDir() => RedLoader.Utils.LoaderEnvironment.UserDataDirectory;
}
