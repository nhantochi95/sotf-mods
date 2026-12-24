using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace SotfMods
{
    /// <summary>The game folder: where it is and what is installed in it.</summary>
    public class Game
    {
        public readonly string Dir;
        public Game(string dir) => Dir = dir.TrimEnd('\\');

        public string At(string relative) => Path.Combine(Dir, relative);
        public static bool IsValid(string dir) => !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "SonsOfTheForest.exe"));

        public static string Find()
        {
            var libraries = new List<string>();
            var steam = (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\');
            if (steam != null)
            {
                libraries.Add(steam);
                var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf)) libraries.AddRange(Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            }
            return libraries.Select(l => Path.Combine(l, @"steamapps\common\Sons Of The Forest")).FirstOrDefault(IsValid);
        }

        public bool IsRunning
        {
            get
            {
                bool running = false;
                foreach (var p in Process.GetProcessesByName("SonsOfTheForest"))
                    using (p)
                    {
                        // A game whose path Windows will not tell counts as this one
                        try { running |= p.MainModule.FileName.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase); }
                        catch (System.ComponentModel.Win32Exception) { running = true; }
                        catch (InvalidOperationException) { } // just closed
                    }
                return running;
            }
        }

        public Version InstalledVersion(string id)
        {
            if (!File.Exists(At($@"Mods\{id}.dll"))) return null;
            try
            {
                var manifest = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(At($@"Mods\{id}\manifest.json")));
                return new Version((string)manifest["version"]);
            }
            catch { return new Version(0, 0); } // damaged install: offer the update
        }

        public bool HasLoader => File.Exists(At(@"_Redloader\net6\RedLoader.dll")) && (File.Exists(At("version.dll")) || IsPaused);

        /// <summary>Null when there is no RedLoader, or its version can not be read.</summary>
        public Version LoaderVersion
        {
            get
            {
                var dll = At(@"_Redloader\net6\RedLoader.dll");
                return File.Exists(dll) && Version.TryParse(FileVersionInfo.GetVersionInfo(dll).FileVersion, out var v) ? v : null;
            }
        }

        /// <summary>RedLoader does not start without Microsoft's Visual C++ runtime.</summary>
        public static bool HasVcRuntime
        {
            get
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64")) return key?.GetValue("Installed") is int i && i == 1;
            }
        }

        /// <summary>The game starts without any mod while RedLoader's entry file is renamed.</summary>
        public bool IsPaused => File.Exists(At("version.dll.off")) && !File.Exists(At("version.dll"));

        public void SetPaused(bool paused)
        {
            AssertClosed();
            if (paused == IsPaused) return;
            if (paused) { File.Delete(At("version.dll.off")); File.Move(At("version.dll"), At("version.dll.off")); }
            else File.Move(At("version.dll.off"), At("version.dll"));
        }

        public void AssertClosed()
        {
            if (IsRunning) throw new InvalidOperationException("Game đang mở. Hãy tắt game rồi thử lại.");
        }
    }
}
