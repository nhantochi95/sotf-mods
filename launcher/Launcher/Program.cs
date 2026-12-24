using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SotfMods
{
    static class Program
    {
        /// <summary>Always the newest release. SOTF_MODS_FEED points the launcher at another catalog for testing.</summary>
        public static readonly string FeedUrl = Environment.GetEnvironmentVariable("SOTF_MODS_FEED") ?? "https://github.com/nhantochi95/sotf-mods/releases/latest/download/catalog.json";

        public static readonly string DataDir = Environment.GetEnvironmentVariable("SOTF_MODS_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SotfMods");

        /// <summary>A folder next to the exe with catalog.json and the mod files (publish.ps1 -Pack), used when nothing is online.</summary>
        public static readonly string PackDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "goi");

        public static string LogFile => Path.Combine(DataDir, "launcher.log");

        public static void Log(Exception ex)
        {
            try { Directory.CreateDirectory(DataDir); File.AppendAllText(LogFile, $"{DateTime.Now:s} {ex}\r\n\r\n"); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);

        /// <summary>Started twice: bring the open window to the front instead of doing nothing.</summary>
        static void ShowRunning()
        {
            var me = Process.GetCurrentProcess();
            var other = Process.GetProcessesByName(me.ProcessName).FirstOrDefault(p => p.Id != me.Id && p.MainWindowHandle != IntPtr.Zero);
            if (other == null) return;
            ShowWindow(other.MainWindowHandle, 9); // restore if minimized
            SetForegroundWindow(other.MainWindowHandle);
        }

        [STAThread]
        static void Main(string[] args)
        {
            // After a self update the old process needs a moment to go away
            using (var mutex = new Mutex(false, "SotfMods.Launcher"))
            {
                try { if (!mutex.WaitOne(args.Contains(SelfUpdate.DoneArg) ? 10000 : 0)) { ShowRunning(); return; } }
                catch (AbandonedMutexException) { }
                Application.ThreadException += (s, e) => { Log(e.Exception); MessageBox.Show("Launcher gặp lỗi:\n" + e.Exception.Message + "\n\nChi tiết: " + LogFile, "SOTF Mods", MessageBoxButtons.OK, MessageBoxIcon.Warning); };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                SelfUpdate.DeleteOld();
                var form = new MainForm(canSelfUpdate: !args.Contains(SelfUpdate.DoneArg));
                Application.Run(form);
                mutex.ReleaseMutex();
                if (form.RestartInto != null) Process.Start(form.RestartInto, SelfUpdate.DoneArg);
            }
        }
    }

    /// <summary>Replaces the running exe. Windows allows renaming a running program but not overwriting it.</summary>
    static class SelfUpdate
    {
        public const string DoneArg = "--updated";

        static string Exe => Assembly.GetExecutingAssembly().Location;
        public static Version Current => Trim(Assembly.GetExecutingAssembly().GetName().Version);
        static Version Trim(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        public static void DeleteOld()
        {
            try { File.Delete(Exe + ".old"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <returns>The path to start.</returns>
        public static string Apply(Catalog catalog, Net.Progress progress)
        {
            var fresh = Path.Combine(Program.DataDir, "cache", catalog.launcher.file);
            Net.Download(catalog.baseUrl + catalog.launcher.file, catalog.launcher.sha256, fresh, "launcher mới", progress);
            if (Trim(AssemblyName.GetAssemblyName(fresh).Version) != catalog.launcher.Version) throw new InvalidDataException("Bản launcher tải về không đúng số bản.");
            var exe = Exe;
            File.Delete(exe + ".old");
            File.Move(exe, exe + ".old");
            try { File.Copy(fresh, exe); }
            catch { File.Delete(exe); File.Move(exe + ".old", exe); throw; }
            File.Delete(fresh);
            return exe;
        }
    }
}
