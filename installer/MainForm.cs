using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ADVRSetup
{
    public sealed class MainForm : Form
    {
        static readonly string AppVersion = Game.BundledPlugin?.ToString() ?? "?";
        static readonly Color Good = Color.FromArgb(0, 110, 40), Warn = Color.FromArgb(170, 90, 0), Bad = Color.FromArgb(180, 20, 20);

        string _dir;
        Game.State _state;

        // Install tab
        TextBox _dirBox;
        Label _game, _melon, _plugin, _mode, _dotnet, _note;
        Button _install, _apMode, _vanillaMode, _remove, _openFolder, _openLog;
        ProgressBar _progress;
        TextBox _log;

        // YAML tab
        readonly OptionSet _options = OptionSet.Load();
        readonly Dictionary<string, Func<int>> _get = new Dictionary<string, Func<int>>();
        readonly Dictionary<string, Action<int>> _set = new Dictionary<string, Action<int>>();
        readonly Dictionary<string, Control> _controls = new Dictionary<string, Control>();
        TextBox _name, _preview;
        ComboBox _preset;
        Label _nameProblem;
        Button _save;
        bool _applyingPreset;

        public MainForm()
        {
            Text = $"ADVR Archipelago Setup {AppVersion}";
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(980, 720);
            MinimumSize = new Size(820, 600);
            StartPosition = FormStartPosition.CenterScreen;

            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
            tabs.TabPages.Add(BuildInstallTab());
            tabs.TabPages.Add(BuildYamlTab());
            Controls.Add(tabs);

            Load += (_, __) =>
            {
                _dir = Game.Find();
                if (_dir == null) Log("Couldn't find Ancient Dungeon VR in your Steam libraries. Click Browse and pick the game's folder (the one with Ancient_Dungeon.exe).");
                else Log($"Found the game: {_dir}");
                RefreshState();
                ApplyPreset("Default");
            };
        }

        /// <summary>Draws each tab into folder\tab1.png, tab2.png (development check of the layout).</summary>
        public static void Snapshot(string folder)
        {
            using (var f = new MainForm { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) })
            {
                f.Show();
                Application.DoEvents();
                var tabs = f.Controls.OfType<TabControl>().First();
                for (int i = 0; i < tabs.TabPages.Count; i++)
                {
                    tabs.SelectedIndex = i;
                    Application.DoEvents();
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
                        bmp.Save(Path.Combine(folder, $"tab{i + 1}.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                f.Close();
            }
        }

        // ================= Install tab =================

        TabPage BuildInstallTab()
        {
            var page = new TabPage("1. Install") { Padding = new Padding(14) };
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = false };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(new Label
            {
                Text = "Installs everything Ancient Dungeon VR needs to play Archipelago. It works whether or not you already " +
                       "have MelonLoader. Close the game before using the buttons. Nothing here touches your saves.",
                AutoSize = true, MaximumSize = new Size(900, 0), Margin = new Padding(0, 0, 0, 10),
            });

            // Game folder
            var folderRow = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 8) };
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.Controls.Add(new Label { Text = "Game folder:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 0) });
            _dirBox = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
            folderRow.Controls.Add(_dirBox);
            var browse = new Button { Text = "Browse...", AutoSize = true };
            browse.Click += (_, __) => Browse();
            folderRow.Controls.Add(browse);
            var findAgain = new Button { Text = "Find again", AutoSize = true };
            findAgain.Click += (_, __) => { _dir = Game.Find() ?? _dir; RefreshState(); };
            folderRow.Controls.Add(findAgain);
            root.Controls.Add(folderRow);

            // Status
            var status = new GroupBox { Text = "What's installed", AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(10, 6, 10, 8) };
            var lines = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            lines.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lines.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label Line(string title)
            {
                lines.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 3, 12, 3) });
                var value = new Label { AutoSize = true, MaximumSize = new Size(720, 0), Margin = new Padding(0, 3, 0, 3) };
                lines.Controls.Add(value);
                return value;
            }
            _game = Line("Game");
            _melon = Line("MelonLoader");
            _plugin = Line("Archipelago plugin");
            _mode = Line("Mode");
            _dotnet = Line(".NET runtime");
            _note = new Label { AutoSize = true, MaximumSize = new Size(880, 0), ForeColor = Warn, Margin = new Padding(0, 6, 0, 0) };
            lines.Controls.Add(_note);
            lines.SetColumnSpan(_note, 2);
            status.Controls.Add(lines);
            root.Controls.Add(status);

            // Buttons
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 10, 0, 6), WrapContents = true };
            Button Btn(string text, EventHandler click, bool primary = false)
            {
                var b = new Button { Text = text, AutoSize = true, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 0, 8, 6) };
                if (primary) b.Font = new Font(Font, FontStyle.Bold);
                b.Click += click;
                buttons.Controls.Add(b);
                return b;
            }
            _install = Btn("Install", async (_, __) => await Install(), primary: true);
            _apMode = Btn("Archipelago mode", (_, __) => Guarded(() => Game.SetMode(_dir, true, Log)));
            _vanillaMode = Btn("Vanilla mode", (_, __) => Guarded(() => Game.SetMode(_dir, false, Log)));
            _remove = Btn("Remove the plugin", (_, __) =>
            {
                if (MessageBox.Show(this, "Remove the Archipelago plugin from the game? Your saves, backups and settings stay. MelonLoader stays installed.",
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    Guarded(() => Game.RemovePlugin(_dir, Log));
            });
            _openFolder = Btn("Open game folder", (_, __) => Open(_dir));
            _openLog = Btn("Open MelonLoader log", (_, __) => Open(Path.Combine(_dir, "MelonLoader", "Latest.log")));
            root.Controls.Add(buttons);

            // Log
            var logPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
            logPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            logPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _progress = new ProgressBar { Dock = DockStyle.Top, Visible = false, Height = 16 };
            _log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Window };
            logPanel.Controls.Add(_progress);
            logPanel.Controls.Add(_log);
            root.Controls.Add(logPanel);

            page.Controls.Add(root);
            return page;
        }

        void Browse()
        {
            using (var dlg = new FolderBrowserDialog { Description = "Pick the Ancient Dungeon VR folder (the one with Ancient_Dungeon.exe).", ShowNewFolderButton = false })
            {
                if (_dir != null) dlg.SelectedPath = _dir;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!Game.IsGameFolder(dlg.SelectedPath))
                {
                    MessageBox.Show(this, "That folder doesn't have Ancient_Dungeon.exe in it. In Steam: right-click Ancient Dungeon VR > Manage > Browse local files shows the right folder.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _dir = dlg.SelectedPath;
                Log($"Game folder set: {_dir}");
                RefreshState();
            }
        }

        void RefreshState()
        {
            bool found = Game.IsGameFolder(_dir);
            _dirBox.Text = _dir ?? "";
            foreach (var b in new[] { _install, _apMode, _vanillaMode, _remove, _openFolder, _openLog }) b.Enabled = found;
            if (!found)
            {
                Set(_game, "not found: click Browse", Bad);
                foreach (var l in new[] { _melon, _plugin, _mode, _dotnet }) Set(l, "", SystemColors.ControlText);
                _note.Text = "";
                return;
            }
            var s = _state = Game.Read(_dir);
            Set(_game, "found", Good);

            var tested = Game.MelonLoaderTested;
            if (s.MelonLoader == null) Set(_melon, $"not installed: Install downloads MelonLoader {tested} from its official GitHub page", Warn);
            else if (s.MelonLoader < new Version(0, 7, 0)) Set(_melon, $"{s.MelonLoader}: too old for this mod, Install updates it to {tested}", Bad);
            else if (s.MelonLoader < tested) Set(_melon, $"{s.MelonLoader}: older than the tested {tested}, Install offers to update it", Warn);
            else if (s.MelonLoader == tested) Set(_melon, $"{s.MelonLoader} (the version this mod is tested with)", Good);
            else Set(_melon, $"{s.MelonLoader}: newer than the tested {tested}; it should work", Good);

            var bundled = Game.BundledPlugin;
            if (s.Plugin == null) Set(_plugin, $"not installed: Install adds version {bundled}", Warn);
            else if (s.Plugin < bundled) Set(_plugin, $"{s.Plugin}: Install updates it to {bundled}", Warn);
            else if (s.Plugin == bundled) Set(_plugin, $"{s.Plugin} (up to date)", Good);
            else Set(_plugin, $"{s.Plugin}: newer than this setup app ({bundled}); Install would replace it with the older one", Warn);

            if (s.LoaderOn) Set(_mode, "Archipelago: MelonLoader and its mods load with the game", Good);
            else if (s.LoaderOff) Set(_mode, "Vanilla: MelonLoader is switched off, the game runs untouched", Warn);
            else Set(_mode, "no MelonLoader yet", SystemColors.ControlText);

            Set(_dotnet, s.DotNet != null ? $"{s.DotNet} found" : "none found: MelonLoader downloads its own on the first start (needs internet)",
                s.DotNet != null ? Good : SystemColors.ControlText);

            _note.Text = s.OtherMods
                ? "You have other MelonLoader mods. They stay installed. Vanilla mode switches all of them off together with Archipelago; " +
                  "Archipelago mode switches them all on. The Archipelago plugin only acts on save slots you joined to a seed."
                : "";
            _install.Text = s.MelonLoader == null || s.Plugin == null ? "Install" : s.Plugin < bundled || s.MelonLoader < tested ? "Update" : "Reinstall";
            _apMode.Enabled = s.LoaderOff;
            _vanillaMode.Enabled = s.LoaderOn;
            _remove.Enabled = s.Plugin != null;
        }

        static void Set(Label l, string text, Color color) { l.Text = text; l.ForeColor = color; }

        bool GameClosed()
        {
            if (!Game.IsRunning()) return true;
            MessageBox.Show(this, "Ancient Dungeon VR is running. Close the game first, then try again.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        void Guarded(Action action)
        {
            if (!GameClosed()) return;
            try { action(); }
            catch (Exception e) { Fail(e); }
            RefreshState();
        }

        async System.Threading.Tasks.Task Install()
        {
            if (!GameClosed()) return;
            var s = Game.Read(_dir);
            var tested = Game.MelonLoaderTested;
            bool installMelon = s.MelonLoader == null;
            if (s.MelonLoader != null && s.MelonLoader < tested)
            {
                bool tooOld = s.MelonLoader < new Version(0, 7, 0);
                var answer = MessageBox.Show(this,
                    $"MelonLoader {s.MelonLoader} is installed. This mod is built and tested with MelonLoader {tested}." +
                    (tooOld ? " It won't run on your version." : "") +
                    $"\n\nUpdate MelonLoader to {tested}? Your other MelonLoader mods stay, but some may need their own updates for a newer MelonLoader." +
                    (tooOld ? "\n\nNo stops the install." : "\n\nNo keeps your MelonLoader and only installs the plugin."),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes) installMelon = true;
                else if (tooOld) { Log("Install stopped: MelonLoader wasn't updated."); return; }
            }
            SetBusy(true);
            try
            {
                if (installMelon)
                {
                    _progress.Value = 0;
                    _progress.Visible = true;
                    await Game.InstallMelonLoader(_dir, p => BeginInvoke((Action)(() => _progress.Value = Math.Max(0, Math.Min(100, p)))), Log);
                }
                Game.InstallPlugin(_dir, Log);
                var now = Game.Read(_dir);
                if (!now.LoaderOn && now.LoaderOff &&
                    MessageBox.Show(this, "The game is in vanilla mode (MelonLoader off). Switch to Archipelago mode now?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    Game.SetMode(_dir, true, Log);
                Log("Done. Next: make your YAML on the \"2. Make my YAML\" tab and send it to the person generating the seed.");
                if (installMelon)
                    Log("The first start of the game with MelonLoader takes a few minutes: a console window opens and MelonLoader prepares the " +
                        "game (it downloads a few tools). Let it finish; later starts are quick.");
            }
            catch (Exception e) { Fail(e); }
            finally
            {
                _progress.Visible = false;
                SetBusy(false);
                RefreshState();
            }
        }

        void SetBusy(bool busy)
        {
            UseWaitCursor = busy;
            foreach (var b in new[] { _install, _apMode, _vanillaMode, _remove }) b.Enabled = !busy;
        }

        void Fail(Exception e)
        {
            var msg = e is UnauthorizedAccessException
                ? "Windows refused to write to the game folder. Close the game (and anything else using its files) and try again."
                : e.Message;
            Log("Problem: " + msg);
            MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        void Log(string text)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => Log(text))); return; }
            _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
        }

        void Open(string path)
        {
            try
            {
                if (File.Exists(path) || Directory.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                else MessageBox.Show(this, $"Not there yet: {path}\n(MelonLoader writes its log once the game has started with it.)", Text);
            }
            catch (Exception e) { Fail(e); }
        }

        // ================= YAML tab =================

        TabPage BuildYamlTab()
        {
            var page = new TabPage("2. Make my YAML") { Padding = new Padding(14) };
            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

            // Left: name, starting point, options
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(new Label
            {
                Text = "Your YAML tells the seed generator your player name and how you want Ancient Dungeon VR set up. " +
                       "Pick your settings (each one is explained under it), save the file and send it to the person generating the seed.",
                AutoSize = true, MaximumSize = new Size(540, 0), Margin = new Padding(0, 0, 0, 8),
            });

            var top = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.Controls.Add(new Label { Text = "Player name:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font(Font, FontStyle.Bold) });
            _name = new TextBox { MaxLength = 16, Width = 220 };
            _name.TextChanged += (_, __) => UpdatePreview();
            top.Controls.Add(_name);
            top.Controls.Add(new Label());
            _nameProblem = new Label { AutoSize = true, ForeColor = Bad, MaximumSize = new Size(420, 0) };
            top.Controls.Add(_nameProblem);
            top.Controls.Add(new Label { Text = "Starting point:", AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font(Font, FontStyle.Bold) });
            _preset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            _preset.Items.Add("Default");
            foreach (var p in _options.Presets.Keys) _preset.Items.Add(p);
            _preset.Items.Add("Custom");
            _preset.SelectedIndexChanged += (_, __) => { if (!_applyingPreset && (string)_preset.SelectedItem != "Custom") ApplyPreset((string)_preset.SelectedItem); };
            top.Controls.Add(_preset);
            left.Controls.Add(top);

            var scroll = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
            foreach (var g in _options.Groups)
            {
                var box = new GroupBox { Text = g.Title, AutoSize = true, Width = 520, Padding = new Padding(10, 4, 10, 6) };
                var rows = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill };
                foreach (var o in g.Options) rows.Controls.Add(OptionRow(o));
                box.Controls.Add(rows);
                scroll.Controls.Add(box);
            }
            left.Controls.Add(scroll);
            split.Controls.Add(left, 0, 0);

            // Right: preview and save
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(new Label { Text = "Your YAML (this is what gets saved):", AutoSize = true });
            _preview = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), BackColor = SystemColors.Window };
            right.Controls.Add(_preview);
            _save = new Button { Text = "Save my YAML...", AutoSize = true, Padding = new Padding(10, 5, 10, 5), Font = new Font(Font, FontStyle.Bold), Anchor = AnchorStyles.Right, Margin = new Padding(0, 8, 0, 0) };
            _save.Click += (_, __) => SaveYaml();
            right.Controls.Add(_save);
            split.Controls.Add(right, 1, 0);

            page.Controls.Add(split);
            return page;
        }

        Control OptionRow(OptionSet.Option o)
        {
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 4, 0, 6) };
            if (o.IsToggle)
            {
                var check = new CheckBox { Text = o.Name, AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
                check.CheckedChanged += (_, __) => Changed();
                _get[o.Key] = () => check.Checked ? 1 : 0;
                _set[o.Key] = v => check.Checked = v != 0;
                _controls[o.Key] = check;
                row.Controls.Add(check);
            }
            else if (o.IsChoice)
            {
                var line = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                line.Controls.Add(new Label { Text = o.Name, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 6, 8, 0) });
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Margin = new Padding(0, 3, 0, 0) };
                foreach (var c in o.Choices) combo.Items.Add(c.Key == "none" ? "None" : c.Key);
                combo.SelectedIndexChanged += (_, __) => Changed();
                _get[o.Key] = () => combo.SelectedIndex >= 0 ? o.Choices[combo.SelectedIndex].Value : o.Default;
                _set[o.Key] = v => { int i = o.Choices.FindIndex(c => c.Value == v); combo.SelectedIndex = i >= 0 ? i : o.Choices.FindIndex(c => c.Value == o.Default); };
                line.Controls.Add(combo);
                row.Controls.Add(line);
            }
            else
            {
                var line = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                line.Controls.Add(new Label { Text = o.Name, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 6, 8, 0) });
                var bar = new TrackBar { Minimum = o.Min, Maximum = o.Max, Width = 200, TickFrequency = Math.Max(1, (o.Max - o.Min) / 10), AutoSize = false, Height = 30 };
                var num = new NumericUpDown { Minimum = o.Min, Maximum = o.Max, Width = 60, Margin = new Padding(6, 4, 0, 0) };
                bar.ValueChanged += (_, __) => { if (num.Value != bar.Value) num.Value = bar.Value; };
                num.ValueChanged += (_, __) => { if (bar.Value != (int)num.Value) bar.Value = (int)num.Value; Changed(); };
                line.Controls.Add(bar);
                line.Controls.Add(num);
                if (o.Key == "trap_chance") line.Controls.Add(new Label { Text = "%", AutoSize = true, Margin = new Padding(2, 7, 0, 0) });
                _get[o.Key] = () => (int)num.Value;
                _set[o.Key] = v => num.Value = Math.Max(o.Min, Math.Min(o.Max, v));
                row.Controls.Add(line);
            }
            row.Controls.Add(new Label { Text = o.Description, AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = Color.FromArgb(85, 85, 85), Margin = new Padding(18, 0, 0, 0) });
            return row;
        }

        void ApplyPreset(string name)
        {
            _applyingPreset = true;
            try
            {
                _options.Presets.TryGetValue(name, out var preset);
                foreach (var o in _options.All)
                    _set[o.Key](preset != null && preset.TryGetValue(o.Key, out var v) ? v : o.Default);
                _preset.SelectedItem = name;
            }
            finally { _applyingPreset = false; }
            UpdatePreview();
        }

        void Changed()
        {
            if (!_applyingPreset && _preset.SelectedItem as string != "Custom") { _applyingPreset = true; _preset.SelectedItem = "Custom"; _applyingPreset = false; }
            UpdatePreview();
        }

        Dictionary<string, int> Values() => _options.All.ToDictionary(o => o.Key, o => _get[o.Key]());

        void UpdatePreview()
        {
            if (_preview == null || _get.Count == 0) return;
            // Death Link: Give Up Counts only means something with Death Link on.
            var values = Values();
            if (_controls.TryGetValue("death_link_give_up", out var giveUp) && values.TryGetValue("death_link", out var dl)) giveUp.Enabled = dl != 0;
            var name = _name.Text;
            var problem = OptionSet.NameProblem(name);
            _nameProblem.Text = problem ?? "";
            _save.Enabled = problem == null;
            _preview.Text = _options.ToYaml(problem == null ? name : (name.Length == 0 ? "YourName" : name), values, AppVersion);
        }

        void SaveYaml()
        {
            var name = _name.Text;
            if (OptionSet.NameProblem(name) is string problem) { MessageBox.Show(this, problem, Text); return; }
            var safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            using (var dlg = new SaveFileDialog
            {
                Title = "Save your YAML",
                FileName = safe + ".yaml",
                Filter = "YAML file (*.yaml)|*.yaml",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, _options.ToYaml(name, Values(), AppVersion), new System.Text.UTF8Encoding(false));
                    MessageBox.Show(this, $"Saved:\n{dlg.FileName}\n\nSend this file to the person generating the seed. When the room is up, " +
                        $"they'll give you its address (like archipelago.gg:38281); you connect in the game with the player name \"{name}\".",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception e) { Fail(e); }
            }
        }
    }
}
