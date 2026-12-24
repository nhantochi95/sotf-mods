using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using SotfMods;

/// <summary>Runs the real installer against a mock game folder and a small local web server. Touches no real game.</summary>
static class Tests
{
    static string _root, _web;
    static int _failed;
    static bool _cutOnce;

    static void Main()
    {
        _root = Path.Combine(Path.GetTempPath(), "SotfModsTest_" + Guid.NewGuid().ToString("N"));
        _web = Path.Combine(_root, "web");
        Directory.CreateDirectory(_web);
        var http = new HttpListener();
        http.Prefixes.Add("http://localhost:48123/");
        http.Start();
        new Thread(() => { try { while (true) Serve(http.GetContext()); } catch (HttpListenerException) { } }) { IsBackground = true }.Start();
        try { All(); }
        finally { http.Stop(); Directory.Delete(_root, true); }
        Console.WriteLine(_failed == 0 ? "ALL PASSED" : _failed + " FAILED");
        Environment.Exit(_failed);
    }

    static void All()
    {
        var dir = Path.Combine(_root, "game");
        Put("SonsOfTheForest.exe", "game"); Put("Saves/mysave.zip", "save"); Put("Mods/Other/x.txt", "other");
        Zip("rl.zip", ("_Redloader/net6/RedLoader.dll", "rl"), ("version.dll", "v"), ("doorstop_config.ini", "d"), ("Mods/", null));
        Zip("tool.zip", ("ffmpeg-7/bin/tool.exe", "TOOL"));
        File.WriteAllText(Path.Combine(_web, "tool.zip.sha256"), Sha("tool.zip"));
        var v1 = MakeCatalog("1.0.0", "one", "0.1.0", "core1");
        var v2 = MakeCatalog("1.1.0", "two", "0.2.0", "core2");
        var game = new Game(dir);
        var before = Snapshot(dir);

        // Installing A automatically installs SotfCore first via requires
        var installed = Setup(game, v1).InstallWithDependencies(v1.Find("A"));
        Check("requires: SotfCore auto-installed before A", installed.Select(m => m.id).SequenceEqual(new[] { "SotfCore", "A" })
            && Has("Mods/SotfCore.dll", "core core1") && game.InstalledVersion("SotfCore") == new Version(0, 1, 0));
        Check("install: mod, tool and loader present", Has("Mods/A.dll", "dll one") && Has("Mods/A/bin/tool.exe", "TOOL") && Has("version.dll", "v") && game.HasLoader && game.InstalledVersion("A") == new Version(1, 0, 0));
        Check("no temporary folder left", !Directory.Exists(Path.Combine(dir, "_SotfMods_tmp")));

        // Refuses removing SotfCore while A still requires it
        Fails("refuses removing SotfCore while dependent A is installed", () => Setup(game, v1).Remove(v1.Find("SotfCore"), false));

        Put("UserData/A.cfg", "settings"); Put("UserData/A/decor.json", "decor"); Put("Mods/A/room.txt", "room"); Put("Mods/A.pdb", "pdb");
        _cutOnce = true;
        // Updating A also auto-updates outdated SotfCore first
        var updated = Setup(game, v2).InstallWithDependencies(v2.Find("A"));
        Check("update auto-updates outdated SotfCore + resumes cut download", updated.Select(m => m.id).SequenceEqual(new[] { "SotfCore", "A" })
            && Has("Mods/SotfCore.dll", "core core2") && game.InstalledVersion("SotfCore") == new Version(0, 2, 0)
            && Has("Mods/A.dll", "dll two") && game.InstalledVersion("A") == new Version(1, 1, 0) && !_cutOnce);
        Check("update keeps settings, room code, tool", Has("UserData/A.cfg", "settings") && Has("Mods/A/room.txt", "room") && Has("Mods/A/bin/tool.exe", "TOOL"));

        var good = Snapshot(dir);
        var bad = MakeCatalog("1.2.0", "three", "0.2.0", "core2"); bad.Find("A").sha256 = new string('0', 64);
        Fails("wrong checksum refused", () => Setup(game, bad).Install(bad.Find("A"))); Same("... and nothing changed", good, dir);

        Zip("A-9.zip", ("Mods/A.dll", "x"), ("Mods/A/manifest.json", "{\"version\":\"9.0\"}"), ("Mods/../../evil.txt", "evil"));
        bad.Find("A").file = "A-9.zip"; bad.Find("A").sha256 = Sha("A-9.zip");
        Fails("path outside the game refused", () => Setup(game, bad).Install(bad.Find("A"))); Same("... and nothing changed", good, dir);
        Zip("A-9.zip", ("Mods/A.dll", "x"), ("Mods/B.dll", "foreign")); bad.Find("A").sha256 = Sha("A-9.zip");
        Fails("file of another mod refused", () => Setup(game, bad).Install(bad.Find("A"))); Same("... and nothing changed", good, dir);

        var next = MakeCatalog("1.3.0", "four", "0.2.0", "core2");
        using (File.Open(Path.Combine(dir, "Mods/A/manifest.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Fails("locked file: update fails", () => Setup(game, next).Install(next.Find("A")));
        Same("... and is rolled back completely", good, dir);

        // Killed half way: dll replaced, manifest not yet
        var work = Path.Combine(dir, "_SotfMods_tmp");
        Directory.CreateDirectory(work + "/new/Mods/A"); Directory.CreateDirectory(work + "/old/Mods/A");
        File.WriteAllText(work + "/added.txt", "Mods\\A.dll\r\nMods\\A\\manifest.json");
        File.Move(dir + "/Mods/A.dll", work + "/old/Mods/A.dll"); File.Move(dir + "/Mods/A/manifest.json", work + "/old/Mods/A/manifest.json");
        File.WriteAllText(dir + "/Mods/A.dll", "half"); File.WriteAllText(work + "/new/Mods/A/manifest.json", "half");
        Setup(game, v2).Recover(); Same("killed half way: next start restores", good, dir);

        game.SetPaused(true); Check("pause", game.IsPaused && !File.Exists(dir + "/version.dll") && game.HasLoader);
        game.SetPaused(false); Same("resume", good, dir);

        // Cancelled download: nothing changes, and the next try works
        Net.Cancelled = true;
        Fails("cancel stops the install", () => Setup(game, next).Install(next.Find("A"))); Same("... and nothing changed", good, dir);
        Net.Cancelled = false;

        // Package next to the launcher instead of the web
        var pack = Path.Combine(_root, "goi"); Directory.CreateDirectory(pack);
        foreach (var f in Directory.GetFiles(_web, "*.zip")) File.Copy(f, Path.Combine(pack, Path.GetFileName(f)));
        next.baseUrl = pack + "\\"; foreach (var f in Directory.GetFiles(Path.Combine(_root, "cache"))) File.Delete(f);
        File.WriteAllText(Path.Combine(pack, "A-1.3.0.zip"), "damaged");
        Fails("damaged file in the package refused", () => Setup(game, next).Install(next.Find("A"))); Same("... and nothing changed", good, dir);
        File.Copy(Path.Combine(_web, "A-1.3.0.zip"), Path.Combine(pack, "A-1.3.0.zip"), true);
        Setup(game, next).Install(next.Find("A")); Check("install from the package", Has("Mods/A.dll", "dll four"));

        // RedLoader damaged while mods are paused: repaired, still paused
        game.SetPaused(true); File.Delete(dir + "/_Redloader/net6/RedLoader.dll");
        Setup(game, next).Install(next.Find("A"));
        Check("loader repaired and still paused", File.Exists(dir + "/_Redloader/net6/RedLoader.dll") && game.IsPaused && game.HasLoader);
        game.SetPaused(false);

        Setup(game, v2).Remove(v2.Find("A"), false);
        Check("remove keeps settings, saved data, room code", !File.Exists(dir + "/Mods/A.dll") && !File.Exists(dir + "/Mods/A.pdb") && !Directory.Exists(dir + "/Mods/A/bin") && Has("Mods/A/room.txt", "room") && Has("UserData/A.cfg", "settings") && Has("UserData/A/decor.json", "decor"));
        // Now SotfCore has no installed dependents, so removing it succeeds
        Setup(game, v2).Remove(v2.Find("SotfCore"), false);
        Check("SotfCore removable once dependents are removed", !File.Exists(dir + "/Mods/SotfCore.dll"));

        Put("Mods/Foreign.dll", "f");
        Fails("loader stays while another mod needs it", () => Setup(game, v2).RemoveLoader());
        File.Delete(dir + "/Mods/Foreign.dll");

        // Install all & Remove all (topological orders)
        var inst = Setup(game, v2);
        var planAll = inst.InstallWithDependencies(v2.mods.ToArray());
        Check("install all installs SotfCore before A", planAll.Select(m => m.id).SequenceEqual(new[] { "SotfCore", "A" }));
        var remOrder = inst.ResolveRemoveOrder(v2.mods);
        Check("remove all orders A before SotfCore", remOrder.Select(m => m.id).SequenceEqual(new[] { "A", "SotfCore" }));
        foreach (var m in remOrder) inst.Remove(m, true);
        inst.RemoveLoader();
        Same("remove all with data: game exactly as before", before, dir);

        Fails("http outside this computer refused", () => Net.GetText("http://example.com/"));
        Fails("bad id in catalog refused", () => Catalog.Parse("{\"baseUrl\":\"x\",\"launcher\":{\"file\":\"a\"},\"loader\":{},\"mods\":[{\"id\":\"..\\\\x\",\"file\":\"a\"}]}"));
        Fails("bad data path in catalog refused", () => Catalog.Parse("{\"baseUrl\":\"x\",\"launcher\":{\"file\":\"a\"},\"loader\":{},\"mods\":[{\"id\":\"x\",\"file\":\"a\",\"data\":[\"../Saves\"]}]}"));
        Fails("missing requires target refused", () => Catalog.Parse("{\"baseUrl\":\"x\",\"launcher\":{\"file\":\"a\"},\"loader\":{},\"mods\":[{\"id\":\"A\",\"file\":\"a\",\"requires\":[\"NoSuchMod\"]}]}"));
        Fails("self-dependency refused", () => Catalog.Parse("{\"baseUrl\":\"x\",\"launcher\":{\"file\":\"a\"},\"loader\":{},\"mods\":[{\"id\":\"A\",\"file\":\"a\",\"requires\":[\"A\"]}]}"));
        Fails("cyclic dependency refused", () => Catalog.Parse("{\"baseUrl\":\"x\",\"launcher\":{\"file\":\"a\"},\"loader\":{},\"mods\":[{\"id\":\"A\",\"file\":\"a\",\"requires\":[\"B\"]},{\"id\":\"B\",\"file\":\"b\",\"requires\":[\"A\"]}]}"));

        void Put(string f, string text) { var p = Path.Combine(dir, f); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, text); }
        bool Has(string f, string text) { var p = Path.Combine(dir, f); return File.Exists(p) && File.ReadAllText(p) == text; }
    }

    static Installer Setup(Game g, Catalog c) => new Installer(g, c, Path.Combine(_root, "cache"), null);

    static Catalog MakeCatalog(string version, string text, string coreVer, string coreText)
    {
        // Random filler makes the zip big enough to be cut off in the middle
        var filler = new byte[300000]; new Random(1).NextBytes(filler);
        var coreZip = $"SotfCore-{coreVer}.zip";
        if (!File.Exists(Path.Combine(_web, coreZip)))
            Zip(coreZip, ("Mods/SotfCore.dll", "core " + coreText), ("Mods/SotfCore/manifest.json", $"{{\"version\":\"{coreVer}\"}}"));
        Zip($"A-{version}.zip", ("Mods/A.dll", "dll " + text), ("Mods/A/manifest.json", $"{{\"version\":\"{version}\"}}"), ("Mods/A/filler.txt", Convert.ToBase64String(filler)));
        return Catalog.Parse($@"{{""baseUrl"":""http://localhost:48123/"",""launcher"":{{""version"":""1.1.0"",""file"":""L.exe"",""sha256"":""""}},
          ""loader"":{{""version"":""1"",""url"":""http://localhost:48123/rl.zip"",""sha256"":""{Sha("rl.zip")}""}},
          ""mods"":[
            {{""id"":""SotfCore"",""name"":""SotfCore"",""version"":""{coreVer}"",""file"":""SotfCore-{coreVer}.zip"",""sha256"":""{Sha($"SotfCore-{coreVer}.zip")}"",""requires"":[],""data"":[""UserData/SotfCore.cfg""],""keep"":[],""tools"":[]}},
            {{""id"":""A"",""name"":""A"",""version"":""{version}"",""file"":""A-{version}.zip"",""sha256"":""{Sha($"A-{version}.zip")}"",""requires"":[""SotfCore""],""data"":[""UserData/A.cfg"",""UserData/A""],""keep"":[""Mods/A/room.txt""],
              ""tools"":[{{""file"":""Mods/A/bin/tool.exe"",""url"":""http://localhost:48123/tool.zip"",""sumUrl"":""http://localhost:48123/tool.zip.sha256"",""entry"":""tool.exe""}}]}}
          ]}}");
    }

    static void Serve(HttpListenerContext c)
    {
        var file = Path.Combine(_web, c.Request.Url.AbsolutePath.TrimStart('/'));
        if (!File.Exists(file)) { c.Response.StatusCode = 404; c.Response.Close(); return; }
        var bytes = File.ReadAllBytes(file); int from = 0;
        if (c.Request.Headers["Range"] is string range) { from = int.Parse(range.Replace("bytes=", "").TrimEnd('-')); c.Response.StatusCode = 206; }
        c.Response.ContentLength64 = bytes.Length - from;
        try
        {
            if (_cutOnce && file.EndsWith(".zip") && file.Contains("A-")) { _cutOnce = false; c.Response.OutputStream.Write(bytes, 0, bytes.Length / 2); c.Response.OutputStream.Flush(); Thread.Sleep(200); c.Response.Abort(); return; }
            c.Response.OutputStream.Write(bytes, from, bytes.Length - from); c.Response.Close();
        }
        catch (HttpListenerException) { }
    }

    static void Zip(string name, params (string path, string text)[] files)
    {
        var p = Path.Combine(_web, name); File.Delete(p);
        using (var z = ZipFile.Open(p, ZipArchiveMode.Create))
            foreach (var f in files) { var e = z.CreateEntry(f.path); if (f.text != null) using (var w = new StreamWriter(e.Open())) w.Write(f.text); }
    }

    static string Sha(string name) => Net.Sha256(Path.Combine(_web, name));
    static string Snapshot(string dir) => string.Join("\n", Directory.EnumerateFileSystemEntries(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Select(f => f + (File.Exists(f) ? Net.Sha256(f) : "/")).Where(l => !l.EndsWith("\\UserData/") && !l.EndsWith("\\Mods/")));
    static void Check(string name, bool ok) { if (!ok) _failed++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); }
    static void Same(string name, string snapshot, string dir) => Check(name, Snapshot(dir) == snapshot);
    static void Fails(string name, Action a) { try { a(); Check(name, false); } catch (Exception ex) { Check(name + "  [" + ex.Message + "]", true); } }
}
