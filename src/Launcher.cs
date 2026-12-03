// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VellumRelay {
    internal sealed class Launcher : Form {
        static readonly Color Ink = Color.FromArgb(224, 232, 241), Muted = Color.FromArgb(159, 177, 195),
            Canvas = Color.FromArgb(17, 26, 42), PanelColor = Color.FromArgb(26, 39, 57), Accent = Color.FromArgb(96, 224, 205);
        readonly Store store;
        readonly Preferences prefs;
        readonly Timer poll = new Timer { Interval = 1000 };
        readonly ListBox library = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
        readonly Label message = new Label { Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        readonly Label live = new Label { Dock = DockStyle.Top, Height = 30, ForeColor = Accent };
        readonly ComboBox current = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 },
                          earlier = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
        readonly DataGridView columns = new DataGridView {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = PanelColor, BorderStyle = BorderStyle.None
        };
        readonly TextBox name = new TextBox(), exe = new TextBox(), runtime = new TextBox(), args = new TextBox();
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(15, 7) };
        readonly Button launch = ButtonFor("Launch", true), stop = ButtonFor("Stop session");
        Process watcher;
        string active;
        bool restoring, updating;
        Profile Selected { get { return library.SelectedItem as Profile; } }

        public Launcher(Store store, string legacy) {
            this.store = store;
            prefs = store.Load(legacy);
            Text = "VellumRelay";
            ClientSize = new Size(1080, 675);
            MinimumSize = new Size(970, 580);
            Font = new Font("Segoe UI", 10);
            BackColor = Canvas;
            ForeColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;

            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(24, 16, 24, 10) };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            Controls.Add(shell);
            var wordmark = Heading("VellumRelay", 25, Accent, 49);
            var brand = new Panel { Dock = DockStyle.Fill };
            brand.Controls.Add(new Label {
                Text = "WINDOWS APPLICATION LAUNCHER", Dock = DockStyle.Bottom, Height = 28, ForeColor = Muted, Font = new Font("Segoe UI Semibold", 9) });
            brand.Controls.Add(wordmark);
            shell.SetColumnSpan(brand, 2);
            shell.Controls.Add(brand, 0, 0);

            var sidebar = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = PanelColor, Margin = new Padding(0, 5, 16, 0) };
            library.BackColor = PanelColor;
            library.ForeColor = Ink;
            var add = ButtonFor("Add application");
            add.Dock = DockStyle.Bottom;
            add.Click += delegate {
                var p = new Profile();
                prefs.Profiles.Add(p);
                SaveSettings();
                LoadLibrary(p.Id);
            };
            sidebar.Controls.Add(library);
            sidebar.Controls.Add(add);
            sidebar.Controls.Add(Heading("Library", 16, Ink, 46));
            shell.Controls.Add(sidebar, 0, 1);
            tabs.TabPages.Add(ProfileTab());
            tabs.TabPages.Add(HistoryTab());
            tabs.TabPages.Add(SettingsTab());
            shell.Controls.Add(tabs, 1, 1);
            message.Dock = DockStyle.Fill;
            message.ForeColor = Muted;
            shell.SetColumnSpan(message, 2);
            shell.Controls.Add(message, 0, 2);

            library.SelectedIndexChanged += delegate { if (!updating) ShowProfile(); };
            launch.Click += delegate { RunAction(StartSelected); };
            stop.Click += delegate { RunAction(delegate { if (active != null) File.WriteAllText(Path.Combine(active, "stop.request"), "stop"); }); };
            poll.Tick += delegate { RunAction(RefreshActive); };
            tabs.Selecting += delegate { if (active == null) RunAction(RefreshHistory); };
            LoadLibrary(prefs.Selected);
            RefreshHistory();
            message.Text = "Choose a profile to launch, or add an authorized Windows application.";
        }

        static Label Heading(string text, int size, Color color, int height) {
            return new Label { Text = text, Font = new Font("Segoe UI Semibold", size), Dock = DockStyle.Top,
                Height = height, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft };
        }
        static Button ButtonFor(string text, bool primary = false) {
            var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(110, 35),
                FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : Color.FromArgb(47, 64, 82), ForeColor = primary ? Canvas : Ink };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
        static TabPage Page(string title) {
            return new TabPage(title) { BackColor = PanelColor, ForeColor = Ink, Padding = new Padding(20) };
        }
        static FlowLayoutPanel Flow(params Control[] controls) {
            var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(0, 8, 0, 8) };
            row.Controls.AddRange(controls);
            return row;
        }
        static void Configure(TextBox input) {
            input.Dock = DockStyle.Fill;
            input.BackColor = Canvas;
            input.ForeColor = Ink;
            input.BorderStyle = BorderStyle.FixedSingle;
        }
        TabPage ProfileTab() {
            var page = Page("Application");
            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(body);
            body.Controls.Add(Heading("Application profile", 21, Ink, 48));
            AddField(body, "Display name", name);
            AddField(body, "Windows executable", exe, Browse(exe));
            AddField(body, "Optional runtime executable", runtime, Browse(runtime));
            AddField(body, "Command-line arguments", args);
            var save = ButtonFor("Save profile");
            var remove = ButtonFor("Remove profile");
            save.Click += delegate { RunAction(delegate {
                var p = Selected;
                if (p == null) return;
                p.Name = String.IsNullOrWhiteSpace(name.Text) ? "Application" : name.Text.Trim();
                if (!p.Synthetic) {
                    p.Executable = exe.Text.Trim();
                    p.Runtime = runtime.Text.Trim();
                    p.Arguments = args.Text;
                }
                SaveSettings();
                LoadLibrary(p.Id);
                Notify("Profile saved.");
            }); };
            remove.Click += delegate { RunAction(delegate {
                if (Selected == null || Selected.Synthetic) return;
                prefs.Profiles.Remove(Selected); SaveSettings(); LoadLibrary("");
            }); };
            body.Controls.Add(Flow(launch, stop, save, remove));
            body.Controls.Add(live);
            return page;
        }
        static void AddField(TableLayoutPanel body, string caption, TextBox input, Button browse = null) {
            body.Controls.Add(Heading(caption, 10, Muted, 25));
            Configure(input);
            var line = new TableLayoutPanel { Dock = DockStyle.Top, Height = 42, ColumnCount = 2, Margin = new Padding(0) };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.Controls.Add(input, 0, 0);
            if (browse != null) line.Controls.Add(browse, 1, 0);
            body.Controls.Add(line);
        }
        Button Browse(TextBox target) {
            var button = ButtonFor("Browse");
            button.Click += delegate {
                if (target.ReadOnly) return;
                using (var dialog = new OpenFileDialog { Filter = "Windows applications (*.exe)|*.exe", CheckFileExists = true })
                    if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.FileName;
            };
            return button;
        }
        TabPage HistoryTab() {
            var page = Page("History");
            columns.EnableHeadersVisualStyles = false;
            columns.GridColor = Canvas;
            columns.ColumnHeadersDefaultCellStyle.BackColor = PanelColor;
            columns.ColumnHeadersDefaultCellStyle.ForeColor = Accent;
            columns.DefaultCellStyle.BackColor = PanelColor;
            columns.DefaultCellStyle.ForeColor = Ink;
            columns.Columns.Add("metric", "Measurement");
            columns.Columns.Add("current", "Selected session");
            columns.Columns.Add("past", "Comparison");
            var json = ButtonFor("Export JSON");
            var markdown = ButtonFor("Export Markdown");
            json.Click += delegate { RunAction(delegate { Export(false); }); };
            markdown.Click += delegate { RunAction(delegate { Export(true); }); };
            current.SelectedIndexChanged += delegate { if (!updating) RunAction(RefreshComparison); };
            earlier.SelectedIndexChanged += delegate { if (!updating) RunAction(RefreshComparison); };
            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            split.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
            split.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            split.Controls.Add(Heading("Session diagnostics", 21, Ink, 42), 0, 0);
            split.Controls.Add(Flow(current, earlier, json, markdown), 0, 1);
            split.Controls.Add(columns, 0, 2);
            page.Controls.Add(split);
            return page;
        }
        TabPage SettingsTab() {
            var page = Page("Settings");
            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            var guard = new ComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            var mode = new ComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            var seconds = new NumericUpDown { Minimum = 5, Maximum = 120, Value = prefs.FixtureSeconds, Width = 125 };
            guard.Items.AddRange(new[] { "standard", "adaptive" }); guard.SelectedItem = prefs.Guard;
            mode.Items.AddRange(new[] { "normal", "gaming", "maximum" }); mode.SelectedItem = prefs.Mode;
            var save = ButtonFor("Save settings", true);
            save.Click += delegate { RunAction(delegate {
                prefs.Guard = (string)guard.SelectedItem; prefs.Mode = (string)mode.SelectedItem;
                prefs.FixtureSeconds = (int)seconds.Value; SaveSettings(); Notify("Settings saved.");
            }); };
            var backup = ButtonFor("Back up folder");
            var restore = ButtonFor("Restore ZIP");
            var cache = ButtonFor("Clear profile cache");
            backup.Click += delegate { RunAction(Backup); };
            restore.Click += delegate { RunAction(Restore); };
            cache.Click += delegate { RunAction(delegate {
                if (Selected == null || active != null) return;
                if (MessageBox.Show(this, "Clear the selected application's VellumRelay-managed cache?", Text, MessageBoxButtons.OKCancel) == DialogResult.OK)
                    store.ClearCache(Selected);
            }); };
            body.Controls.Add(Heading("Preferences", 21, Ink, 48));
            body.Controls.Add(new Label { Text = Hardware(), AutoSize = true, ForeColor = Accent, MaximumSize = new Size(660, 0) });
            body.Controls.Add(Flow(LabelFor("Memory protection"), guard));
            body.Controls.Add(Flow(LabelFor("Launch mode"), mode));
            body.Controls.Add(Flow(LabelFor("Fixture duration (seconds)"), seconds));
            body.Controls.Add(save);
            body.Controls.Add(Heading("Local data", 15, Ink, 45));
            body.Controls.Add(Flow(backup, restore, cache));
            page.Controls.Add(body);
            return page;
        }
        static Label LabelFor(string text) { return new Label { Text = text, Width = 215, Height = 33, TextAlign = ContentAlignment.MiddleLeft }; }
        static string Hardware() {
            string cpu = (string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "Windows PC");
            string gpu = "Graphics adapter unavailable";
            using (var map = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\VIDEO")) {
                var path = map == null ? null : map.GetValue(@"\Device\Video0") as string;
                if (path != null && path.StartsWith(@"\Registry\Machine\", StringComparison.OrdinalIgnoreCase))
                    using (var key = Registry.LocalMachine.OpenSubKey(path.Substring(18)))
                        if (key != null) gpu = key.GetValue("DriverDesc", gpu).ToString();
            }
            ulong memory;
            var ram = GetPhysicallyInstalledSystemMemory(out memory) ? (memory / (1024.0 * 1024)).ToString("0.#") + " GiB installed" : "RAM unavailable";
            return cpu.Trim() + "  ·  " + gpu + "  ·  " + ram;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool GetPhysicallyInstalledSystemMemory(out ulong kib);

        void StartSelected() {
            if (Selected == null || active != null) return;
            SaveSettings();
            if (!Selected.Synthetic) {
                Selected.Executable = exe.Text.Trim(); Selected.Runtime = runtime.Text.Trim(); Selected.Arguments = args.Text;
                SaveSettings();
            }
            watcher = store.Start(Selected, prefs, out active);
            launch.Enabled = false; stop.Enabled = true;
            if (prefs.Mode == "maximum") { Close(); return; }
            restoring = prefs.Mode == "gaming";
            if (restoring) Hide();
            poll.Interval = restoring ? 3000 : 1000;
            poll.Start();
            Notify("Starting session…");
        }
        void RefreshActive() {
            if (active == null) return;
            if (watcher.HasExited) {
                watcher.Dispose(); watcher = null; active = null; poll.Stop();
                launch.Enabled = Selected != null; stop.Enabled = false;
                live.Text = "";
                RefreshHistory();
                if (restoring) { restoring = false; Show(); Activate(); }
                Notify("Session finished. Open History for its outcome.");
            } else if (Visible) {
                var r = store.Report(active, true);
                live.Text = r.ContainsKey("available_mib") ? "Available RAM  " + r["available_mib"] + " MiB   ·   System commit  " +
                    r["commit_mib"] + " / " + r["commit_limit_mib"] + " MiB" : "Starting…";
            }
        }
        void SaveSettings() { store.Save(prefs); }
        void LoadLibrary(string select) {
            updating = true;
            library.Items.Clear();
            foreach (var p in prefs.Profiles) library.Items.Add(p);
            library.SelectedItem = prefs.Profiles.FirstOrDefault(p => p.Id == select) ?? prefs.Profiles.FirstOrDefault();
            updating = false;
            ShowProfile();
        }
        void ShowProfile() {
            var p = Selected;
            name.Text = p == null ? "" : p.Name;
            exe.Text = p == null || p.Synthetic ? "Bundled original fixture" : p.Executable;
            runtime.Text = p == null ? "" : p.Runtime;
            args.Text = p == null ? "" : p.Arguments;
            exe.ReadOnly = runtime.ReadOnly = args.ReadOnly = p == null || p.Synthetic;
            launch.Enabled = p != null && active == null;
            stop.Enabled = active != null;
            prefs.Selected = p == null ? "" : p.Id;
        }
        sealed class Item {
            public string Path, Label;
            public override string ToString() { return Label; }
        }
        void RefreshHistory() {
            updating = true;
            current.Items.Clear();
            earlier.Items.Clear();
            earlier.Items.Add("No comparison");
            foreach (var path in store.Sessions().Where(p => File.Exists(Path.Combine(p, "session.txt")))) {
                var metadata = store.Read<Session>(Path.Combine(path, "metadata.json"));
                if (metadata == null) continue;
                var item = new Item { Path = path, Label = metadata.StartedUtc.ToLocalTime().ToString("g") + "  " + metadata.Name };
                current.Items.Add(item);
                earlier.Items.Add(item);
            }
            if (current.Items.Count != 0) current.SelectedIndex = 0;
            earlier.SelectedIndex = earlier.Items.Count > 2 ? 2 : 0;
            updating = false;
            RefreshComparison();
        }
        void RefreshComparison() {
            columns.Rows.Clear();
            var item = current.SelectedItem as Item;
            if (item == null) return;
            var a = store.Report(item.Path);
            var b = earlier.SelectedItem as Item;
            var other = b == null ? null : store.Report(b.Path);
            var leading = new[] { "workload", "reason", "launcher_session_seconds", "recorded_log_seconds", "rendering",
                "reference_checks", "frame_p50_ms", "frame_p95_ms", "frame_p99_ms", "sustained_fps", "min_available_mib", "guard_activated" };
            foreach (var key in leading.Where(a.ContainsKey).Concat(a.Keys.Except(leading))) {
                object value;
                var label = key.Replace('_', ' ');
                columns.Rows.Add(Char.ToUpperInvariant(label[0]) + label.Substring(1), Display(a[key]),
                    other != null && other.TryGetValue(key, out value) ? Display(value) : "—");
            }
        }
        static string Display(object value) {
            if (value is double) return ((double)value).ToString("0.###");
            return value == null ? "Unavailable" : value.ToString();
        }
        internal void CapturePage(string path, int tab) {
            tabs.SelectedIndex = tab;
            Application.DoEvents();
            using (var image = new Bitmap(Width, Height)) {
                DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                image.Save(path);
            }
        }
        internal void Benchmark(string mode, bool run) {
            if (mode != "normal" && mode != "gaming" && mode != "maximum") throw new ArgumentException("Invalid benchmark mode.");
            prefs.Mode = mode;
            prefs.FixtureSeconds = 20;
            if (run) Shown += delegate { BeginInvoke(new Action(StartSelected)); };
        }
        void Export(bool markdown) {
            var item = current.SelectedItem as Item;
            if (item == null) { Notify("Launch a profile to create a diagnostic report."); return; }
            using (var dialog = new SaveFileDialog { Filter = markdown ? "Markdown (*.md)|*.md" : "JSON (*.json)|*.json",
                FileName = markdown ? "vellumrelay-session.md" : "vellumrelay-session.json" }) {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var report = store.Report(item.Path);
                var text = markdown ? "# VellumRelay session\r\n\r\n" + String.Join("\r\n", report.Select(v => "- **" +
                    v.Key.Replace('_', ' ') + "** — " + Display(v.Value))) : store.Json(report);
                File.WriteAllText(dialog.FileName, text);
                Notify("Diagnostic report exported.");
            }
        }
        void Backup() {
            using (var folder = new FolderBrowserDialog())
            using (var file = new SaveFileDialog { Filter = "ZIP backup (*.zip)|*.zip", FileName = "save-backup.zip" }) {
                if (folder.ShowDialog(this) == DialogResult.OK && file.ShowDialog(this) == DialogResult.OK) {
                    Store.Backup(folder.SelectedPath, file.FileName); Notify("Save folder archived.");
                }
            }
        }
        void Restore() {
            using (var file = new OpenFileDialog { Filter = "VellumRelay ZIP backup (*.zip)|*.zip" })
            using (var target = new SaveFileDialog { Filter = "Restored folder name (*.*)|*.*", FileName = "Restored backup", AddExtension = false }) {
                if (file.ShowDialog(this) == DialogResult.OK && target.ShowDialog(this) == DialogResult.OK) {
                    Store.Restore(file.FileName, target.FileName); Notify("Save files restored into a new folder.");
                }
            }
        }
        void Notify(string text) { message.Text = text; }
        void RunAction(Action action) {
            try { action(); }
            catch (Exception ex) { Notify(ex.Message); }
        }
        [STAThread] static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs error) {
                MessageBox.Show(error.Exception.Message, "VellumRelay");
            };
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VellumRelay");
            var legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SixM", "config.json");
            if (args.Length != 0 && args[0] == "--self-test") return Validation.Run(args, legacy);
            if (args.Length == 4 && args[0] == "--benchmark") {
                var test = new Launcher(new Store(Path.GetFullPath(args[2])), "");
                test.Benchmark(args[1], args[3] == "run");
                Application.Run(test);
                return 0;
            }
            Application.Run(new Launcher(new Store(root), legacy));
            return 0;
        }
    }
}
