using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SotfMods
{
    class MainForm : Form
    {
        static readonly Color Back = Color.FromArgb(18, 21, 28), CardBack = Color.FromArgb(29, 34, 45), Muted = Color.FromArgb(150, 162, 182);
        static readonly Color Green = Color.FromArgb(34, 134, 84), Blue = Color.FromArgb(38, 108, 170), Gray = Color.FromArgb(56, 64, 82), Red = Color.FromArgb(150, 46, 46), Amber = Color.FromArgb(240, 180, 70), Good = Color.FromArgb(110, 210, 150);

        readonly bool _canSelfUpdate;
        readonly Panel _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly TableLayoutPanel _cards = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(16, 4, 16, 4) };
        readonly FlowLayoutPanel _actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(12, 6, 12, 12) };
        readonly Label _path = Text("", 9, Muted), _status = Text("", 9.5f, Color.White);
        readonly ProgressBar _bar = new ProgressBar { Dock = DockStyle.Bottom, Height = 6, Style = ProgressBarStyle.Continuous, Visible = false };
        readonly Panel _statusRow = new Panel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(16, 8, 16, 4) };
        readonly Button _cancel, _pick;

        Catalog _catalog;
        Game _game;
        /// <summary>False when only the last known list is left: enough to remove mods, not to install them.</summary>
        bool _canInstall, _busy;

        public string RestartInto { get; private set; }

        static string CatalogFile => Path.Combine(Program.DataDir, "catalog.json");
        static string GameFile => Path.Combine(Program.DataDir, "game.txt");
        static string NoAutoFile => Path.Combine(Program.DataDir, "khong-tu-cap-nhat");

        public MainForm(bool canSelfUpdate)
        {
            _canSelfUpdate = canSelfUpdate;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            base.Text = "SOTF Mods";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Back; ForeColor = Color.White;
            ClientSize = new Size(820, 700); MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;

            _cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(16, 12, 16, 6) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(Text($"SOTF Mods  v{SelfUpdate.Current}", 15, Color.White, FontStyle.Bold), 0, 0);
            header.Controls.Add(_path, 0, 1);
            header.Controls.Add(_pick = Button("Đổi thư mục", Gray, PickGame), 1, 0);
            header.SetRowSpan(_pick, 2);
            _status.Dock = DockStyle.Fill; _status.AutoSize = false;
            // Long messages wrap instead of being cut off
            _status.TextChanged += (s, e) => FitStatus(); _statusRow.SizeChanged += (s, e) => FitStatus();
            _cancel = Button("Hủy tải", Gray, () => { Net.Cancelled = true; _cancel.Enabled = false; Say("Đang hủy...", Amber); });
            _cancel.Dock = DockStyle.Right; _cancel.Visible = false;
            _statusRow.Controls.Add(_status); _statusRow.Controls.Add(_cancel);

            // Docking goes from the last control to the first
            _scroll.Controls.Add(_cards);
            Controls.Add(_scroll); Controls.Add(header); Controls.Add(_statusRow); Controls.Add(_bar); Controls.Add(_actions);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            await Refresh(true);
        }

        /// <summary>Also looks again when the game was moved or installed while the launcher was open.</summary>
        void FindGame()
        {
            if (_game != null && SotfMods.Game.IsValid(_game.Dir)) return;
            var saved = File.Exists(GameFile) ? File.ReadAllText(GameFile).Trim() : null;
            var dir = SotfMods.Game.IsValid(saved) ? saved : SotfMods.Game.Find();
            _game = dir == null ? null : new Game(dir);
        }

        void FitStatus()
        {
            var width = Math.Max(100, _statusRow.ClientSize.Width - _statusRow.Padding.Horizontal - (_cancel.Visible ? _cancel.Width : 0));
            var text = TextRenderer.MeasureText(_status.Text == "" ? "X" : _status.Text, _status.Font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            _statusRow.Height = Math.Max(text, _cancel.Visible ? _cancel.Font.Height + 18 : 0) + _statusRow.Padding.Vertical + 2;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Net.Cancelled = true; Say("Đang dừng lại cho an toàn. Đợi vài giây rồi đóng.", Amber); }
            base.OnFormClosing(e);
        }

        // ---------- State ----------

        /// <summary>On unless the player turned it off. Only mods that are already installed are updated.</summary>
        static bool AutoUpdate
        {
            get => !File.Exists(NoAutoFile);
            set { if (value) File.Delete(NoAutoFile); else File.WriteAllText(NoAutoFile, ""); }
        }

        async Task Refresh(bool checkOnline)
        {
            if (checkOnline)
            {
                await Work("Đang tìm bản mới...", () =>
                {
                    Directory.CreateDirectory(Program.DataDir);
                    FindGame();
                    LoadCatalog();
                    if (_game != null && Directory.Exists(_game.At("_SotfMods_tmp"))) { _game.AssertClosed(); Installer().Recover(); }
                }, "");
                if (_canInstall && _canSelfUpdate && _catalog.launcher.Version > SelfUpdate.Current)
                {
                    string exe = null;
                    if (await Work("Đang cập nhật launcher...", () => exe = SelfUpdate.Apply(_catalog, Report), "")) { RestartInto = exe; Close(); return; }
                }
                var old = Outdated;
                if (_canInstall && AutoUpdate && old.Count > 0)
                {
                    if (_game.IsRunning) Say($"Có {old.Count} bản cập nhật. Tắt game rồi bấm \"Kiểm tra lại\" để cập nhật.", Amber);
                    else if (await Work("", () => Installer().InstallWithDependencies(old.ToArray()), ""))
                        Say("Đã tự cập nhật: " + string.Join(", ", old.Select(m => $"{m.name} v{m.version}")) + ".", Good);
                }
            }
            Draw();
        }

        /// <summary>Online list first, then the package next to the launcher, then the last known list.</summary>
        void LoadCatalog()
        {
            _canInstall = false;
            try
            {
                var json = Net.GetText(Program.FeedUrl);
                _catalog = Catalog.Parse(json);
                _canInstall = true;
                File.WriteAllText(CatalogFile, json);
                return;
            }
            catch (Exception ex) when (!_canInstall) { Program.Log(ex); }
            var pack = Path.Combine(Program.PackDir, "catalog.json");
            if (File.Exists(pack))
            {
                _catalog = Catalog.Parse(File.ReadAllText(pack));
                _catalog.baseUrl = Program.PackDir + "\\";
                _canInstall = true;
                return;
            }
            try { if (_catalog == null && File.Exists(CatalogFile)) _catalog = Catalog.Parse(File.ReadAllText(CatalogFile)); }
            catch (Exception ex) { Program.Log(ex); File.Delete(CatalogFile); }
            throw new IOException("Chưa lấy được danh sách mod. Kiểm tra mạng rồi bấm \"Kiểm tra lại\".");
        }

        Installer Installer() => new Installer(_game, _catalog, Path.Combine(Program.DataDir, "cache"), Report);

        List<Mod> Outdated => _game == null || _catalog == null ? new List<Mod>() : _catalog.mods.Where(m => _game.InstalledVersion(m.id) is Version v && v < m.Version).ToList();
        List<Mod> NotInstalled => _game == null || _catalog == null ? new List<Mod>() : _catalog.mods.Where(m => _game.InstalledVersion(m.id) == null).ToList();

        // ---------- Actions ----------

        async void Install(params Mod[] mods)
        {
            List<Mod> installed = null;
            if (await Work("", () => installed = Installer().InstallWithDependencies(mods), "") && installed != null)
                Say($"Đã cài xong {installed.Count} mod." + (_game.IsPaused ? " Mod đang tạm tắt: bấm \"Bật lại mod\" trước khi chơi." : " Bấm \"Vào game\". Lần đầu mở game sau khi cài có thể mất vài phút, hãy để nó chạy xong."), Good);
            await Refresh(false);
        }

        async void Remove(Mod mod)
        {
            var dependents = Installer().DependentsInstalled(mod);
            if (dependents.Count > 0)
            {
                Say($"Không thể gỡ {mod.name} vì các mod sau đang cần: {string.Join(", ", dependents.Select(d => d.name))}.", Amber);
                return;
            }
            using (var ask = new RemoveDialog("Gỡ " + mod.name, mod.removeNote, "Xóa luôn cài đặt và dữ liệu của mod này"))
            {
                if (ask.ShowDialog(this) != DialogResult.OK) return;
                await Work("Đang gỡ...", () => Installer().Remove(mod, ask.WithData), "Đã gỡ " + mod.name);
            }
            await Refresh(false);
        }

        async void RemoveAll()
        {
            var installed = _catalog.mods.Where(m => _game.InstalledVersion(m.id) != null).ToList();
            var notes = string.Join("\n", installed.Where(m => !string.IsNullOrEmpty(m.removeNote)).Select(m => m.name + ": " + m.removeNote));
            using (var ask = new RemoveDialog("Gỡ tất cả mod", (notes + "\nGỡ cả RedLoader nếu không còn mod nào khác. File save của game không bị xóa.").Trim(), "Xóa luôn cài đặt và dữ liệu của các mod"))
            {
                if (ask.ShowDialog(this) != DialogResult.OK) return;
                bool others = false;
                if (await Work("Đang gỡ...", () =>
                {
                    var inst = Installer();
                    foreach (var m in inst.ResolveRemoveOrder(_catalog.mods)) inst.Remove(m, ask.WithData);
                    if (!(others = inst.OtherModsLeft)) inst.RemoveLoader();
                }, "Đã gỡ hết, game trở về nguyên bản.") && others) Say("Đã gỡ các mod trên. Giữ RedLoader vì còn mod khác trong thư mục Mods.", Color.White);
            }
            await Refresh(false);
        }

        async void TogglePause()
        {
            bool pause = !_game.IsPaused;
            // Playing and saving without a mod can lose the same things as removing it
            var notes = string.Join("\n", _catalog.mods.Where(m => _game.InstalledVersion(m.id) != null && !string.IsNullOrEmpty(m.removeNote)).Select(m => m.name + ": " + m.removeNote));
            if (pause && notes != "" && MessageBox.Show(this, notes + "\n\nVẫn tạm tắt mọi mod?", "Tạm tắt mọi mod", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await Work("", () => _game.SetPaused(pause), pause ? "Đã tạm tắt mọi mod. Game sẽ chạy như nguyên bản." : "Đã bật lại mod.");
            await Refresh(false);
        }

        void Open(string target)
        {
            try { Process.Start(target); }
            catch (System.ComponentModel.Win32Exception) { Say(target.StartsWith("steam:") ? "Không gọi được Steam. Hãy mở Steam rồi bấm lại, hoặc vào game từ Steam." : "Không mở được: " + target, Amber); }
        }

        void Play()
        {
            Open("steam://rungameid/1326470");
            if (_status.ForeColor != Amber) Say("Đang mở game qua Steam...", Color.White);
        }

        void OpenLog()
        {
            var log = _game.At(@"_Redloader\Latest.log");
            if (File.Exists(log)) Open(log); else Say("Chưa có nhật ký. Hãy mở game một lần.", Amber);
        }

        async void PickGame()
        {
            if (_busy) return;
            using (var d = new OpenFileDialog { Title = "Chọn file SonsOfTheForest.exe trong thư mục game", Filter = "Sons Of The Forest|SonsOfTheForest.exe" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _game = new Game(Path.GetDirectoryName(d.FileName));
            }
            Directory.CreateDirectory(Program.DataDir);
            File.WriteAllText(GameFile, _game.Dir);
            await Refresh(!_canInstall);
        }

        /// <summary>Runs one job in the background with the buttons off, and shows how it ended.</summary>
        async Task<bool> Work(string text, Action job, string done)
        {
            _busy = true;
            Net.Cancelled = false;
            EnableButtons(this, false);
            _bar.Visible = true;
            Say(text, Color.White);
            try
            {
                await Task.Run(job);
                Say(done, Color.White);
                return true;
            }
            catch (Exception ex)
            {
                if (!(ex is OperationCanceledException)) Program.Log(ex);
                Say(Explain(ex), Amber);
                return false;
            }
            finally
            {
                _busy = false;
                _bar.Value = 0; _bar.Visible = false; _cancel.Visible = false; FitStatus();
                EnableButtons(this, true);
            }
        }

        /// <summary>Windows errors in words a player can act on. Our own messages pass through.</summary>
        internal static string Explain(Exception ex)
        {
            if (ex is OperationCanceledException) return "Đã hủy. Phần đang tải dở chưa đụng vào game, lần sau sẽ tải tiếp.";
            if (ex is UnauthorizedAccessException) return "Windows không cho ghi vào thư mục game. Tắt launcher, bấm chuột phải vào nó rồi chọn \"Run as administrator\".";
            if (ex is System.Net.WebException web) return (web.Response as System.Net.HttpWebResponse)?.StatusCode == System.Net.HttpStatusCode.NotFound
                ? "File này không còn trên mạng. Bấm \"Kiểm tra lại\" để lấy danh sách mới." : "Tải không được. Kiểm tra mạng rồi thử lại, phần đã tải sẽ được giữ.";
            switch (ex.HResult)
            {
                case unchecked((int)0x80070070): case unchecked((int)0x80070027): return "Ổ đĩa hết chỗ trống. Dọn bớt rồi thử lại.";
                case unchecked((int)0x80070020): case unchecked((int)0x80070021): return "Có chương trình khác đang giữ file của mod. Tắt game và các cửa sổ đang mở thư mục game rồi thử lại.";
                case unchecked((int)0x800700E1): return "Phần mềm diệt virus đã chặn một file. Cho phép thư mục game trong phần mềm đó rồi thử lại.";
            }
            return ex.Message;
        }

        void Report(string text, int percent)
        {
            if (!IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (!_busy || Net.Cancelled) return;
                bool downloading = text.StartsWith("Đang tải ");
                if (_cancel.Visible != downloading) { _cancel.Visible = downloading; _cancel.Enabled = true; FitStatus(); }
                _status.Text = text; _bar.Value = Math.Min(100, Math.Max(0, percent));
            }));
        }

        // Only the buttons: labels on a disabled panel turn black
        void EnableButtons(Control parent, bool on)
        {
            foreach (Control c in parent.Controls) if (c == _cancel) continue; else if (c is Button) c.Enabled = on; else EnableButtons(c, on);
        }

        void Say(string text, Color color) { _status.Text = text; _status.ForeColor = color; }

        // ---------- Drawing ----------

        void Draw()
        {
            _path.Text = _game == null ? "Chưa tìm thấy game." : _game.Dir;
            _pick.Text = _game == null ? "Chọn thư mục game" : "Đổi thư mục";
            var scrolled = -_scroll.AutoScrollPosition.Y;
            _cards.SuspendLayout();
            Clear(_cards); Clear(_actions);
            _cards.RowStyles.Clear();
            var mods = _catalog?.mods ?? new List<Mod>();
            if (_game == null) _cards.Controls.Add(Notice("Chưa tìm thấy Sons Of The Forest", "Bấm nút bên phải rồi chọn file SonsOfTheForest.exe. Trong Steam: chuột phải vào game → Manage → Browse local files để biết nó nằm ở đâu.", "Chọn thư mục game", PickGame));
            if (_game != null && !SotfMods.Game.HasVcRuntime) _cards.Controls.Add(Notice("Máy thiếu Visual C++ của Microsoft", "Mod sẽ không chạy nếu thiếu phần này. Bấm nút bên phải để tải từ Microsoft, cài xong thì bấm \"Kiểm tra lại\".", "Tải từ Microsoft", () => Open("https://aka.ms/vs/17/release/vc_redist.x64.exe")));
            if (mods.Count == 0) _cards.Controls.Add(Notice("Chưa có danh sách mod", "Launcher chưa kết nối được tới nơi chứa mod. Nếu bạn nhận mod dạng file .zip, hãy giải nén hết ra một thư mục rồi mở SotfMods.exe trong đó.", null, null));
            // The shared base installs itself, so it goes last
            foreach (var m in mods.OrderBy(m => IsBase(m))) _cards.Controls.Add(Card(m));
            _cards.ResumeLayout();
            _scroll.AutoScrollPosition = new Point(0, scrolled);

            var todo = NotInstalled.Concat(Outdated).OrderBy(m => m.tools?.Count ?? 0).ToList(); // the TV has big downloads, so it goes last
            bool any = mods.Any(m => _game?.InstalledVersion(m.id) != null);
            if (_game != null)
            {
                bool offer = _canInstall && todo.Count > 0;
                if (offer) _actions.Controls.Add(Big(Outdated.Count == 0 ? $"Cài tất cả ({todo.Count})" : NotInstalled.Count == 0 ? $"Cập nhật tất cả ({todo.Count})" : $"Cài và cập nhật tất cả ({todo.Count})", Green, () => Install(todo.ToArray())));
                _actions.Controls.Add(Big("▶  Vào game", offer ? Blue : Green, Play));
                if (_game.HasLoader) _actions.Controls.Add(Button(_game.IsPaused ? "Bật lại mod" : "Tạm tắt mọi mod", _game.IsPaused ? Green : Gray, TogglePause));
                if (_game.HasLoader && _catalog != null) _actions.Controls.Add(Button("Gỡ tất cả", Gray, RemoveAll));
                if (_game.HasLoader) _actions.Controls.Add(Button("Xem nhật ký lỗi", Gray, OpenLog));
            }
            _actions.Controls.Add(Button("Kiểm tra lại", Gray, async () => await Refresh(true)));
            var auto = new CheckBox { Text = "Tự cập nhật mod khi mở launcher", Checked = AutoUpdate, AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(8, 9, 0, 0) };
            auto.CheckedChanged += (s, e) => AutoUpdate = auto.Checked;
            _actions.Controls.Add(auto);
            if (_status.Text == "" && _game != null)
                Say(_game.IsPaused ? "Mod đang tạm tắt, game chạy như nguyên bản." : Outdated.Count > 0 ? $"Có {Outdated.Count} bản cập nhật." : !any ? "Bấm \"Cài tất cả\", hoặc chọn từng mod ở trên." : "Mod đã cài đều là bản mới nhất.", Color.White);
        }

        bool IsBase(Mod mod) => _catalog.mods.Any(m => m.requires.Contains(mod.id, StringComparer.OrdinalIgnoreCase));

        static Button Big(string text, Color color, Action click)
        {
            var b = Button(text, color, click, 150);
            b.Font = new Font("Segoe UI", 11, FontStyle.Bold); b.Padding = new Padding(10, 5, 10, 5);
            return b;
        }

        /// <summary>A card that tells the player what to do next.</summary>
        static Control Notice(string title, string text, string action, Action click) =>
            Row(new[] { Text(title, 12, Amber, FontStyle.Bold), Text(text, 9.5f, Color.White) }, action == null ? new Button[0] : new[] { Button(action, Green, click, 130) });

        static void Clear(Control parent)
        {
            foreach (var c in parent.Controls.Cast<Control>().ToArray()) c.Dispose();
        }

        Control Card(Mod mod)
        {
            var have = _game?.InstalledVersion(mod.id);
            bool update = have != null && have < mod.Version, broken = have == new Version(0, 0), newer = have != null && have > mod.Version;
            var lines = new List<Label> { Text(mod.name, 12, Color.White, FontStyle.Bold) };
            var state = have == null ? $"Chưa cài  ·  v{mod.version}" : broken ? "Bản cài bị hỏng, hãy cài lại" : update ? $"Có bản mới: v{have} → v{mod.version}" : newer ? $"✓ Đã cài v{have} (mới hơn bản v{mod.version} ở đây)" : $"✓ Đã cài v{have}";
            lines.Add(Text(state, 9.5f, update ? Amber : have == null ? Muted : Good));
            lines.Add(Text(mod.description, 9.5f, Color.White));
            if (!string.IsNullOrEmpty(mod.notes)) lines.Add(Text(mod.notes, 9, Muted));

            var buttons = new List<Button>();
            if (_game != null)
            {
                // Reinstalling over a newer version would quietly go back to the old one
                if (_canInstall && !newer) buttons.Add(Button(have == null ? "Cài" : broken ? "Cài lại" : update ? "Cập nhật" : "Sửa / cài lại", have == null || update ? Green : Gray, () => Install(mod), 130));
                if (have != null && Installer().DependentsInstalled(mod).Count == 0) buttons.Add(Button("Gỡ", Gray, () => Remove(mod), 130));
            }
            return Row(lines, buttons);
        }

        static Control Row(IEnumerable<Label> lines, IEnumerable<Button> actions)
        {
            var card = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, BackColor = CardBack, Padding = new Padding(14, 10, 14, 10), Margin = new Padding(0, 0, 0, 10) };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var text = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty };
            foreach (var l in lines) text.Controls.Add(l);
            // Labels only wrap when they know how wide they may be
            text.SizeChanged += (s, e) => { foreach (Control c in text.Controls) c.MaximumSize = new Size(Math.Max(100, text.Width - 12), 0); };
            card.Controls.Add(text, 0, 0);
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = Padding.Empty };
            foreach (var b in actions) buttons.Controls.Add(b);
            card.Controls.Add(buttons, 1, 0);
            return card;
        }

        internal static new Label Text(string text, float size, Color color, FontStyle style = FontStyle.Regular) => new Label
        {
            Text = text, AutoSize = true, ForeColor = color, UseMnemonic = false, Font = new Font("Segoe UI", size, style), Margin = new Padding(0, 1, 0, 3)
        };

        internal static Button Button(string text, Color color, Action click, int width = 0)
        {
            var b = new Button { Text = text, BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, AutoSize = true, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(4), MinimumSize = new Size(width, 0), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.EnabledChanged += (s, e) => b.BackColor = b.Enabled ? color : Color.FromArgb(120, 128, 142);
            if (click != null) b.Click += (s, e) => click();
            return b;
        }

        /// <summary>Asks before removing; keeping the settings is the default.</summary>
        class RemoveDialog : Form
        {
            readonly CheckBox _data;
            public bool WithData => _data.Checked;

            public RemoveDialog(string title, string note, string dataText)
            {
                AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
                base.Text = title; Font = new Font("Segoe UI", 9.5f); BackColor = Back; ForeColor = Color.White;
                FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
                AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
                var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(16) };
                body.Controls.Add(MainForm.Text(title + "?", 12, Color.White, FontStyle.Bold));
                if (!string.IsNullOrEmpty(note)) { var n = MainForm.Text(note, 9.5f, Amber); n.MaximumSize = new Size(420, 0); body.Controls.Add(n); }
                _data = new CheckBox { Text = dataText, AutoSize = true, Margin = new Padding(0, 10, 0, 10) };
                body.Controls.Add(_data);
                var row = new FlowLayoutPanel { AutoSize = true };
                var ok = MainForm.Button("Gỡ", Red, null, 100); ok.DialogResult = DialogResult.OK;
                var cancel = MainForm.Button("Thôi", Gray, null, 100); cancel.DialogResult = DialogResult.Cancel;
                row.Controls.Add(ok); row.Controls.Add(cancel); body.Controls.Add(row);
                Controls.Add(body); CancelButton = cancel; ActiveControl = cancel;
            }
        }
    }
}
