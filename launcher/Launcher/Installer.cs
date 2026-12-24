using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace SotfMods
{
    /// <summary>Installs and removes mods. Everything is downloaded and checked first; the game folder then changes completely or not at all.</summary>
    public class Installer
    {
        readonly Game _game;
        readonly Catalog _catalog;
        readonly string _cache;
        readonly Net.Progress _progress;

        public Installer(Game game, Catalog catalog, string cache, Net.Progress progress)
        {
            _game = game; _catalog = catalog; _cache = cache; _progress = progress;
        }

        string Work => _game.At("_SotfMods_tmp");
        string Staged => Path.Combine(Work, "new");
        string Old => Path.Combine(Work, "old");

        /// <summary>
        /// Expands requested mods to include any missing or outdated required dependencies, ordered dependencies-first.
        /// </summary>
        public List<Mod> ResolveInstallOrder(IEnumerable<Mod> requested)
        {
            var requestedIds = new HashSet<string>(requested.Select(m => m.id), StringComparer.OrdinalIgnoreCase);
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ordered = new List<Mod>();

            void AddMod(Mod m, bool force)
            {
                if (added.Contains(m.id)) return;
                foreach (var reqId in m.requires)
                {
                    var req = _catalog.Find(reqId);
                    if (req == null) throw new InvalidDataException($"{m.name} cần mod {reqId} nhưng không có trong danh sách.");
                    var have = _game.InstalledVersion(req.id);
                    bool needReq = force && (have == null || have < req.Version || requestedIds.Contains(req.id));
                    if (needReq) AddMod(req, force: true);
                }
                if (added.Add(m.id)) ordered.Add(m);
            }

            foreach (var m in requested) AddMod(m, force: true);
            return ordered;
        }

        /// <summary>Orders mods dependents-first so removing all mods uninstalls child mods before SotfCore.</summary>
        public List<Mod> ResolveRemoveOrder(IEnumerable<Mod> mods)
        {
            var list = ResolveInstallOrder(mods);
            list.Reverse();
            return list;
        }

        /// <summary>Returns installed mods that declare <paramref name="mod"/> in their <c>requires</c> list.</summary>
        public List<Mod> DependentsInstalled(Mod mod) => _catalog.mods
            .Where(m => !string.Equals(m.id, mod.id, StringComparison.OrdinalIgnoreCase)
                && m.requires.Contains(mod.id, StringComparer.OrdinalIgnoreCase)
                && _game.InstalledVersion(m.id) != null)
            .ToList();

        /// <summary>Installs, updates or repairs the given mods along with any missing/outdated required dependencies.</summary>
        public List<Mod> InstallWithDependencies(params Mod[] mods)
        {
            var plan = ResolveInstallOrder(mods);
            foreach (var m in plan) Install(m);
            return plan;
        }

        /// <summary>Installs, updates or repairs a single mod (dependencies should already be installed, or call InstallWithDependencies).</summary>
        public void Install(Mod mod)
        {
            _game.AssertClosed();
            var zip = Path.Combine(_cache, mod.file);
            Net.Download(_catalog.baseUrl + mod.file, mod.sha256, zip, mod.name, _progress);
            Run(() =>
            {
                Extract(zip, name => name.StartsWith($@"Mods\{mod.id}\", StringComparison.OrdinalIgnoreCase) || name.Equals($@"Mods\{mod.id}.dll", StringComparison.OrdinalIgnoreCase));
                if (!File.Exists(Path.Combine(Staged, $@"Mods\{mod.id}.dll"))) throw new InvalidDataException(mod.name + ": gói cài thiếu file.");
                foreach (var tool in mod.tools) PrepareTool(tool);
                if (!_game.HasLoader || Version.TryParse(_catalog.loader.version, out var wanted) && _game.LoaderVersion < wanted) PrepareLoader();
                return new string[0];
            });
            File.Delete(zip);
        }

        /// <summary>Removes a mod. Refuses if another installed mod still requires it. Settings, saved data and the watch party code stay unless <paramref name="withData"/>.</summary>
        public void Remove(Mod mod, bool withData)
        {
            _game.AssertClosed();
            var dependents = DependentsInstalled(mod);
            if (dependents.Count > 0)
                throw new InvalidOperationException($"Không thể gỡ {mod.name} vì các mod sau đang cần: {string.Join(", ", dependents.Select(d => d.name))}. Hãy gỡ các mod đó trước.");
            Run(() =>
            {
                var files = new List<string> { $@"Mods\{mod.id}.dll", $@"Mods\{mod.id}.pdb" };
                files.AddRange(FilesIn($@"Mods\{mod.id}"));
                var data = mod.data.Select(Paths.Check).SelectMany(d => Directory.Exists(_game.At(d)) ? FilesIn(d) : new[] { d });
                var keep = mod.keep.Select(Paths.Check).ToList();
                return withData ? files.Concat(data) : files.Where(f => !keep.Contains(f, StringComparer.OrdinalIgnoreCase));
            });
        }

        public bool OtherModsLeft => Directory.Exists(_game.At("Mods")) && Directory.EnumerateFiles(_game.At("Mods"), "*.dll").Any();

        /// <summary>Takes RedLoader out, which leaves the game as Steam installed it (apart from settings in UserData).</summary>
        public void RemoveLoader()
        {
            _game.AssertClosed();
            if (OtherModsLeft) throw new InvalidOperationException("Vẫn còn mod khác cần RedLoader.");
            Run(() => new[] { "version.dll", "version.dll.off", "doorstop_config.ini" }.Concat(FilesIn("_Redloader")));
        }

        // ---------- All or nothing ----------

        /// <summary><paramref name="prepare"/> fills the staging folder and returns the files to delete.</summary>
        void Run(Func<IEnumerable<string>> prepare)
        {
            Recover();
            Directory.CreateDirectory(Staged);
            try
            {
                var delete = prepare().ToList();
                var add = Directory.EnumerateFiles(Staged, "*", SearchOption.AllDirectories).Select(f => f.Substring(Staged.Length + 1)).ToList();
                _game.AssertClosed(); // a long download gives plenty of time to start the game
                _progress?.Invoke("Đang chép file...", 100);
                // Written before the first change: if the launcher is killed from here on, the next start undoes the rest
                File.WriteAllLines(Path.Combine(Work, "added.txt"), add);
                foreach (var f in delete.Concat(add)) if (File.Exists(_game.At(f))) Move(_game.At(f), Path.Combine(Old, f));
                foreach (var f in add) Move(Path.Combine(Staged, f), _game.At(f));
                File.Delete(Path.Combine(Work, "added.txt"));
                foreach (var f in delete) DeleteEmptyParents(f);
            }
            catch
            {
                Recover();
                throw;
            }
            try { Directory.Delete(Work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } // swept next time
        }

        /// <summary>Undoes a change that did not finish.</summary>
        public void Recover()
        {
            if (!Directory.Exists(Work)) return;
            var journal = Path.Combine(Work, "added.txt");
            if (File.Exists(journal))
            {
                foreach (var f in File.ReadAllLines(journal))
                    if (!File.Exists(Path.Combine(Staged, f)) && File.Exists(_game.At(f))) File.Delete(_game.At(f));
                if (Directory.Exists(Old))
                    foreach (var f in Directory.EnumerateFiles(Old, "*", SearchOption.AllDirectories).ToList()) Move(f, _game.At(f.Substring(Old.Length + 1)));
            }
            Directory.Delete(Work, true);
        }

        static void Move(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.SetAttributes(from, FileAttributes.Normal);
            File.Move(from, to);
        }

        void DeleteEmptyParents(string file)
        {
            for (var dir = Path.GetDirectoryName(file); !string.IsNullOrEmpty(dir) && !dir.Equals("Mods", StringComparison.OrdinalIgnoreCase) && !dir.Equals("UserData", StringComparison.OrdinalIgnoreCase); dir = Path.GetDirectoryName(dir))
            {
                var full = _game.At(dir);
                if (!Directory.Exists(full)) continue;
                if (Directory.EnumerateFileSystemEntries(full).Any()) return;
                Directory.Delete(full);
            }
        }

        IEnumerable<string> FilesIn(string relative) => Directory.Exists(_game.At(relative))
            ? Directory.EnumerateFiles(_game.At(relative), "*", SearchOption.AllDirectories).Select(f => f.Substring(_game.Dir.Length + 1)).ToArray()
            : new string[0];

        // ---------- Staging ----------

        void Extract(string zip, Func<string, bool> allowed)
        {
            using (var archive = ZipFile.OpenRead(zip))
                foreach (var entry in archive.Entries)
                {
                    if (entry.Name == "") continue; // folder
                    var name = Paths.Check(entry.FullName);
                    if (!allowed(name)) throw new InvalidDataException("Gói cài chứa file lạ: " + name);
                    var target = Path.Combine(Staged, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                }
        }

        void PrepareLoader()
        {
            var zip = Path.Combine(_cache, "Redloader.zip");
            Net.Download(_catalog.loader.url, _catalog.loader.sha256, zip, "RedLoader", _progress);
            _progress?.Invoke("Đang giải nén RedLoader...", 100);
            Extract(zip, name => name.StartsWith(@"_Redloader\", StringComparison.OrdinalIgnoreCase) || name == "version.dll" || name == "doorstop_config.ini");
            if (_game.IsPaused) File.Move(Path.Combine(Staged, "version.dll"), Path.Combine(Staged, "version.dll.off")); // stay paused
            File.Delete(zip);
        }

        void PrepareTool(Tool tool)
        {
            var relative = Paths.Check(tool.file);
            var name = Path.GetFileName(relative);
            var installed = _game.At(relative);
            if (File.Exists(installed))
            {
                if (string.IsNullOrEmpty(tool.updateArgs)) return;
                _progress?.Invoke($"Đang cập nhật {name}...", 100);
                RunQuietly(installed, tool.updateArgs); // no network: the present copy stays usable
                return;
            }
            var sums = Net.GetText(tool.sumUrl);
            var pattern = string.IsNullOrEmpty(tool.sumName) ? "([0-9a-fA-F]{64})" : @"(?m)^([0-9a-fA-F]{64})\s+\*?" + Regex.Escape(tool.sumName) + @"\s*$";
            var sum = Regex.Match(sums, pattern);
            if (!sum.Success) throw new InvalidDataException("Không lấy được mã kiểm tra của " + name);
            var file = Path.Combine(_cache, name + ".download");
            Net.Download(tool.url, sum.Groups[1].Value, file, name, _progress);

            var target = Path.Combine(Staged, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (string.IsNullOrEmpty(tool.entry)) File.Copy(file, target);
            else
                using (var archive = ZipFile.OpenRead(file))
                {
                    var entry = archive.Entries.FirstOrDefault(e => e.Name.Equals(tool.entry, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException("Không thấy " + tool.entry);
                    entry.ExtractToFile(target);
                }
            File.Delete(file);
        }

        static void RunQuietly(string exe, string args)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }))
                    if (!p.WaitForExit(120000)) p.Kill();
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { }
        }
    }
}
