using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DSTCO
{
    public class MainForm : Form
    {
        private ListView _listView = null!;
        private Button _btnScan = null!;
        private Button _btnDisableSelected = null!;
        private Button _btnDisableAllBloat = null!;
        private Button _btnDeleteSelected = null!;
        private Button _btnRestore = null!;
        private Button _btnEnforcer = null!;
        private Button _btnSelectAll = null!;
        private Button _btnDeselectAll = null!;
        private Button _btnOptions = null!;
        private Button _btnAutoScan = null!;
        private Label _lblStatus = null!;
        private Label _lblStats = null!;
        private ComboBox _cmbFilter = null!;
        private TextBox _txtLog = null!;

        private Codex? _codex;
        private List<ScannedItem> _scannedItems = new();
        private Enforcer _enforcer = new();
        private string _codexPath = "";
        private DstcoSettings _settings = DstcoSettings.Load();
        private System.Windows.Forms.Timer? _autoScanTimer;
        private PluginManager _pluginManager = new();

        // System tray
        private NotifyIcon _trayIcon = null!;
        private ContextMenuStrip _trayMenu = null!;

        // Dashboard
        private Panel _dashPanel = null!;
        private CpBanner _banner = null!;
        private CpStatusBar _barCpu = null!;
        private CpStatusBar _barRam = null!;
        private CpStatusBar _barDisk = null!;
        private CpStatusBar _barNet = null!;
        private CpStatusBar _barBloat = null!;
        private CpStatusBar _barEnforcer = null!;
        private CpStatusBar _barAutoScan = null!;
        private CpStatusBar _barFirewall = null!;
        private SystemMetrics _metrics = new();
        private System.Windows.Forms.Timer _gaugeTimer = null!;

        public MainForm()
        {
            InitializeComponent();
            // Find codex.json next to the exe
            _codexPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "codex.json");
            if (!File.Exists(_codexPath))
            {
                // Try the project directory
                _codexPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "vm_swapspace", "claude_space", "DSTCO", "codex.json");
            }

            _enforcer.OnEnforcementAction += msg =>
            {
                if (InvokeRequired)
                    Invoke(() => AppendLog(msg));
                else
                    AppendLog(msg);
            };

            _pluginManager.OnLog += msg =>
            {
                if (InvokeRequired)
                    Invoke(() => AppendLog(msg));
                else
                    AppendLog(msg);
            };

            // Use settings codex path if available
            if (!string.IsNullOrEmpty(_settings.CodexPath) && File.Exists(_settings.CodexPath))
                _codexPath = _settings.CodexPath;

            // Load plugins
            if (!string.IsNullOrEmpty(_settings.PluginDirectory))
            {
                Directory.CreateDirectory(_settings.PluginDirectory);
                _pluginManager.LoadPlugins(_settings.PluginDirectory);
            }
        }

        private void InitializeComponent()
        {
            Text = "DTSCO_HANDLER";
            Size = new Size(1100, 750);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(10, 10, 12);
            ForeColor = Color.FromArgb(200, 200, 200);
            Font = new Font("Consolas", 9);
            FormBorderStyle = FormBorderStyle.Sizable;

            // === Top panel with buttons (two rows) ===
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 130,
                BackColor = Color.FromArgb(8, 8, 10),
                Padding = new Padding(10)
            };

            // Row 1: Select All, Deselect All, Filter, Options, Auto-Scan
            _btnSelectAll = CreateCpButton("[ SELECT ALL ]", 10, 8, Color.FromArgb(0, 255, 200));
            _btnSelectAll.Click += (s, e) => { foreach (ListViewItem lvi in _listView.Items) lvi.Checked = true; };
            _btnSelectAll.Size = new Size(110, 28);

            _btnDeselectAll = CreateCpButton("[ CLEAR ALL ]", 125, 8, Color.FromArgb(255, 0, 100));
            _btnDeselectAll.Click += (s, e) => { foreach (ListViewItem lvi in _listView.Items) lvi.Checked = false; };
            _btnDeselectAll.Size = new Size(110, 28);

            _cmbFilter = new ComboBox
            {
                Location = new Point(245, 10),
                Width = 120,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(20, 20, 25),
                ForeColor = Color.FromArgb(0, 255, 200),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Consolas", 8)
            };
            _cmbFilter.Items.AddRange(new object[] { "ALL", "BLOAT", "GREY", "SERVICES", "TASKS", "REGISTRY", "APPS", "FIREWALL", "STARTUP" });
            _cmbFilter.SelectedIndex = 0;
            _cmbFilter.SelectedIndexChanged += CmbFilter_Changed;

            _btnOptions = CreateCpButton("[ OPTIONS ]", 375, 8, Color.FromArgb(150, 150, 150));
            _btnOptions.Click += BtnOptions_Click;
            _btnOptions.Size = new Size(100, 28);

            _btnAutoScan = CreateCpButton("[ AUTOSCAN: OFF ]", 480, 8, Color.FromArgb(100, 100, 100));
            _btnAutoScan.Click += BtnAutoScan_Click;
            _btnAutoScan.Size = new Size(140, 28);

            var btnLogs = CreateCpButton("[ LOGS ]", 625, 8, Color.FromArgb(0, 200, 0));
            btnLogs.Click += (s, e) => ShowLogDashboard();
            btnLogs.Size = new Size(80, 28);

            var btnNetMon = CreateCpButton("[ NET MON ]", 710, 8, Color.FromArgb(255, 100, 0));
            btnNetMon.Click += (s, e) => ShowNetMonitor();
            btnNetMon.Size = new Size(95, 28);

            var btnDeepScan = CreateCpButton("[ DEEP SCAN ]", 810, 8, Color.FromArgb(200, 0, 255));
            btnDeepScan.Click += (s, e) => RunDeepScan();
            btnDeepScan.Size = new Size(110, 28);

            var btnHelp = CreateCpButton("[ ? HELP ]", 925, 8, Color.FromArgb(255, 255, 0));
            btnHelp.Click += (s, e) => HelpManual.Show();
            btnHelp.Size = new Size(90, 28);
            btnHelp.BackColor = Color.FromArgb(20, 20, 0);

            // Row 2: Action buttons
            _btnScan = CreateCpButton(">> SCAN SYSTEM", 10, 48, Color.FromArgb(0, 255, 200));
            _btnScan.Click += BtnScan_Click;
            _btnScan.BackColor = Color.FromArgb(0, 30, 25);

            _btnDisableSelected = CreateCpButton(">> DISABLE SEL", 150, 48, Color.FromArgb(255, 180, 0));
            _btnDisableSelected.Click += BtnDisableSelected_Click;
            _btnDisableSelected.BackColor = Color.FromArgb(30, 20, 0);

            _btnDisableAllBloat = CreateCpButton(">> NUKE BLOAT", 290, 48, Color.FromArgb(255, 0, 50));
            _btnDisableAllBloat.Click += BtnDisableAllBloat_Click;
            _btnDisableAllBloat.BackColor = Color.FromArgb(30, 0, 5);

            _btnDeleteSelected = CreateCpButton(">> REMOVE APPS", 425, 48, Color.FromArgb(200, 0, 255));
            _btnDeleteSelected.Click += BtnDeleteSelected_Click;
            _btnDeleteSelected.BackColor = Color.FromArgb(20, 0, 30);

            _btnRestore = CreateCpButton(">> RESTORE", 565, 48, Color.FromArgb(100, 100, 100));
            _btnRestore.Click += BtnRestore_Click;
            _btnRestore.BackColor = Color.FromArgb(15, 15, 15);

            _btnEnforcer = CreateCpButton("[ ENFORCER: OFF ]", 690, 48, Color.FromArgb(100, 100, 100));
            _btnEnforcer.Click += BtnEnforcer_Click;
            _btnEnforcer.BackColor = Color.FromArgb(15, 15, 15);

            var btnHosts = CreateCpButton(">> HOSTS BLOCK", 840, 48, Color.FromArgb(255, 0, 100));
            btnHosts.Click += BtnHostsBlock_Click;
            btnHosts.BackColor = Color.FromArgb(25, 0, 10);

            // Row 3: Plugin buttons
            var btnStartup = CreateCpButton(">> STARTUP", 10, 88, Color.FromArgb(0, 200, 255));
            btnStartup.Click += (s, ev) => ShowStartupOptimizer();
            btnStartup.BackColor = Color.FromArgb(0, 15, 20);

            var btnDiskClean = CreateCpButton(">> DISK CLEAN", 145, 88, Color.FromArgb(0, 255, 150));
            btnDiskClean.Click += (s, ev) => ShowDiskCleaner();
            btnDiskClean.BackColor = Color.FromArgb(0, 20, 12);

            var btnPrivacy = CreateCpButton(">> PRIVACY", 280, 88, Color.FromArgb(255, 0, 200));
            btnPrivacy.Click += (s, ev) => ShowPrivacyHardener();
            btnPrivacy.BackColor = Color.FromArgb(20, 0, 15);

            var btnTerminal = CreateCpButton("[ TERMINAL ]", 420, 88, Color.FromArgb(0, 255, 200));
            btnTerminal.Click += (s, ev) => ShowTerminal();
            btnTerminal.BackColor = Color.FromArgb(0, 15, 12);

            var btnDiag = CreateCpButton(">> DIAGNOSTICS", 560, 88, Color.FromArgb(255, 200, 0));
            btnDiag.Click += (s, ev) => ShowDiagnostics();
            btnDiag.BackColor = Color.FromArgb(20, 15, 0);

            var btnSovereignty = CreateCpButton(">> SOVEREIGNTY", 700, 88, Color.FromArgb(255, 0, 255));
            btnSovereignty.Click += BtnSovereignty_Click;
            btnSovereignty.BackColor = Color.FromArgb(20, 0, 20);

            var btnAi = CreateCpButton("[ AI: OFF ]", 840, 88, Color.FromArgb(100, 100, 100));
            btnAi.Click += (s, ev) =>
            {
                if (AiInterface.IsRunning)
                {
                    AiInterface.Stop();
                    btnAi.Text = "[ AI: OFF ]";
                    btnAi.ForeColor = Color.FromArgb(100, 100, 100);
                    btnAi.BackColor = Color.FromArgb(15, 15, 15);
                    AppendLog("[AI] Interface stopped.");
                }
                else
                {
                    AiInterface.Start();
                    btnAi.Text = "[ AI: ON ]";
                    btnAi.ForeColor = Color.FromArgb(0, 255, 200);
                    btnAi.BackColor = Color.FromArgb(0, 25, 20);
                    AppendLog($"[AI] Interface started. Token: {AiInterface.GetToken()}");
                    AppendLog("[AI] Any AI agent can now send commands via ai_cmd.json");
                }
            };
            btnAi.BackColor = Color.FromArgb(15, 15, 15);

            topPanel.Controls.AddRange(new Control[] {
                _btnSelectAll, _btnDeselectAll, _cmbFilter, _btnOptions, _btnAutoScan, btnLogs, btnNetMon, btnDeepScan, btnHelp,
                _btnScan, _btnDisableSelected, _btnDisableAllBloat,
                _btnDeleteSelected, _btnRestore, _btnEnforcer, btnHosts,
                btnStartup, btnDiskClean, btnPrivacy, btnTerminal, btnDiag, btnSovereignty, btnAi
            });

            // === Main list view ===
            _listView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                CheckBoxes = true,
                BackColor = Color.FromArgb(12, 12, 15),
                ForeColor = Color.FromArgb(180, 180, 180),
                GridLines = false,
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None
            };
            _listView.Columns.Add("", 30);
            _listView.Columns.Add("Type", 70);
            _listView.Columns.Add("Name", 220);
            _listView.Columns.Add("Category", 70);
            _listView.Columns.Add("Status", 80);
            _listView.Columns.Add("Description", 550);

            // Right-click context menu
            var ctxMenu = new ContextMenuStrip { BackColor = Color.FromArgb(20, 20, 25), ForeColor = Color.FromArgb(0, 255, 200) };
            ctxMenu.Renderer = new CpMenuRenderer();

            var mnuDisable = new ToolStripMenuItem(">> DISABLE") { ForeColor = Color.FromArgb(255, 180, 0) };
            mnuDisable.Click += (s, ev) => ContextDisableItem();

            var mnuReEnable = new ToolStripMenuItem(">> RE-ENABLE") { ForeColor = Color.FromArgb(0, 255, 200) };
            mnuReEnable.Click += (s, ev) => ContextReEnableItem();

            var mnuRemove = new ToolStripMenuItem(">> REMOVE APP") { ForeColor = Color.FromArgb(200, 0, 255) };
            mnuRemove.Click += (s, ev) => ContextRemoveApp();

            var mnuSep = new ToolStripSeparator();

            var mnuCopyName = new ToolStripMenuItem("[ COPY NAME ]") { ForeColor = Color.FromArgb(150, 150, 150) };
            mnuCopyName.Click += (s, ev) => {
                var item = GetSelectedItem();
                if (item != null) Clipboard.SetText(item.Name);
            };

            var mnuDetails = new ToolStripMenuItem("[ DETAILS ]") { ForeColor = Color.FromArgb(150, 150, 150) };
            mnuDetails.Click += (s, ev) => ContextShowDetails();

            ctxMenu.Items.AddRange(new ToolStripItem[] { mnuDisable, mnuReEnable, mnuRemove, mnuSep, mnuCopyName, mnuDetails });
            _listView.ContextMenuStrip = ctxMenu;

            // === Bottom panel with log and stats ===
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 160,
                BackColor = Color.FromArgb(5, 5, 8)
            };

            _lblStats = new Label
            {
                Dock = DockStyle.Top,
                Height = 25,
                Text = "// AWAITING SCAN COMMAND...",
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 9, FontStyle.Bold),
                Padding = new Padding(10, 5, 0, 0)
            };

            _txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(5, 5, 8),
                ForeColor = Color.FromArgb(0, 200, 0),
                Font = new Font("Consolas", 8),
                BorderStyle = BorderStyle.None
            };

            _lblStatus = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 20,
                Text = "DTSCO_HANDLER v1.1 // CODEX: NOT LOADED",
                ForeColor = Color.FromArgb(80, 80, 80),
                Font = new Font("Consolas", 8),
                Padding = new Padding(10, 0, 0, 0)
            };

            bottomPanel.Controls.Add(_txtLog);
            bottomPanel.Controls.Add(_lblStats);
            bottomPanel.Controls.Add(_lblStatus);

            // === Cyberpunk Banner ===
            _banner = new CpBanner();

            // === Dashboard panel (right side) ===
            _dashPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 300,
                BackColor = Color.FromArgb(8, 8, 10),
                Padding = new Padding(5),
                AutoScroll = true
            };

            var dashHeader = new Label
            {
                Text = "// SYSTEM STATUS",
                Dock = DockStyle.Top, Height = 22,
                ForeColor = Color.FromArgb(255, 0, 100),
                Font = new Font("Consolas", 9, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(5, 0, 0, 0)
            };

            int sy = 28;
            _barCpu = new CpStatusBar { Label = "CPU", Unit = "%", Location = new Point(5, sy) }; sy += 26;
            _barRam = new CpStatusBar { Label = "RAM", Unit = "%", Location = new Point(5, sy) }; sy += 26;
            _barDisk = new CpStatusBar { Label = "DISK", Unit = "%", Location = new Point(5, sy) }; sy += 26;
            _barNet = new CpStatusBar { Label = "NET OUT", Unit = "KB/s", MaxValue = 1000,
                AccentColor = Color.FromArgb(0, 150, 255), Location = new Point(5, sy) }; sy += 30;

            // Separator
            var sep1 = new Label { Text = "// DTSCO STATUS", Location = new Point(5, sy),
                Size = new Size(280, 18), ForeColor = Color.FromArgb(255, 0, 100),
                Font = new Font("Consolas", 8, FontStyle.Bold) }; sy += 20;

            _barBloat = new CpStatusBar { Label = "BLOAT", Unit = "", MaxValue = 100,
                AccentColor = Color.FromArgb(255, 100, 0), Location = new Point(5, sy) }; sy += 26;
            _barEnforcer = new CpStatusBar { Label = "ENFORCER", IsToggle = true, Location = new Point(5, sy) }; sy += 26;
            _barAutoScan = new CpStatusBar { Label = "AUTOSCAN", IsToggle = true,
                AccentColor = Color.FromArgb(0, 150, 255), Location = new Point(5, sy) }; sy += 26;
            _barFirewall = new CpStatusBar { Label = "FW BLOCK", IsToggle = true,
                AccentColor = Color.FromArgb(255, 150, 0), Location = new Point(5, sy) }; sy += 26;
            var barUpdateGuard = new CpStatusBar { Label = "UPD GUARD", IsToggle = true,
                AccentColor = Color.FromArgb(255, 0, 100), Location = new Point(5, sy) };
            barUpdateGuard.Name = "barUpdateGuard"; sy += 26;

            var barHostsBlk = new CpStatusBar { Label = "HOSTS BLK", IsToggle = true,
                AccentColor = Color.FromArgb(200, 0, 255), Location = new Point(5, sy) };
            barHostsBlk.Name = "barHostsBlk"; sy += 30;

            // System info separator
            var sep2 = new Label { Text = "// SYS INFO", Location = new Point(5, sy),
                Size = new Size(280, 18), ForeColor = Color.FromArgb(255, 200, 0),
                Font = new Font("Consolas", 8, FontStyle.Bold) };
            sep2.Name = "sep2"; sy += 20;

            var barProcs = new CpStatusBar { Label = "PROCS", Unit = "", MaxValue = 500,
                AccentColor = Color.FromArgb(200, 200, 200), Location = new Point(5, sy) };
            barProcs.Name = "barProcs"; sy += 26;

            var barPing = new CpStatusBar { Label = "PING", IsToggle = true,
                AccentColor = Color.FromArgb(0, 255, 200), Location = new Point(5, sy) };
            barPing.Name = "barPing"; sy += 26;

            var barPageFaults = new CpStatusBar { Label = "PG FAULTS", Unit = "/s", MaxValue = 5000,
                AccentColor = Color.FromArgb(255, 100, 0), Location = new Point(5, sy) };
            barPageFaults.Name = "barPageFaults"; sy += 26;

            var barDiskQ = new CpStatusBar { Label = "DISK Q", Unit = "", MaxValue = 10,
                AccentColor = Color.FromArgb(255, 200, 0), Location = new Point(5, sy) };
            barDiskQ.Name = "barDiskQ";

            // Store separator for repositioning
            sep1.Tag = "separator";
            sep1.Name = "sep1";

            _dashPanel.Controls.AddRange(new Control[] {
                dashHeader, _barCpu, _barRam, _barDisk, _barNet,
                sep1, _barBloat, _barEnforcer, _barAutoScan, _barFirewall, barUpdateGuard, barHostsBlk,
                sep2, barProcs, barPing, barPageFaults, barDiskQ
            });

            ApplyGaugeVisibility();

            // Start metrics timer
            _metrics.Initialize();
            _gaugeTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            _gaugeTimer.Tick += UpdateGauges;
            _gaugeTimer.Start();

            // === System Tray ===
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("Show DTSCO_HANDLER", null, (s, ev) => { Show(); WindowState = FormWindowState.Normal; });
            _trayMenu.Items.Add("Scan Now", null, (s, ev) => { Show(); BtnScan_Click(null, EventArgs.Empty); });
            _trayMenu.Items.Add("-");
            _trayMenu.Items.Add("Enforcer ON", null, (s, ev) => {
                if (!_enforcer.IsRunning) BtnEnforcer_Click(null, EventArgs.Empty);
            });
            _trayMenu.Items.Add("Enforcer OFF", null, (s, ev) => {
                if (_enforcer.IsRunning) BtnEnforcer_Click(null, EventArgs.Empty);
            });
            _trayMenu.Items.Add("-");
            _trayMenu.Items.Add("Exit", null, (s, ev) => { _trayIcon.Visible = false; Application.Exit(); });

            _trayIcon = new NotifyIcon
            {
                Icon = IconGenerator.CreateCyberpunkIcon(32),
                Text = "DTSCO_HANDLER - System Guardian",
                ContextMenuStrip = _trayMenu,
                Visible = _settings.MinimizeToTray
            };
            _trayIcon.DoubleClick += (s, ev) => { Show(); WindowState = FormWindowState.Normal; };

            // Set form icon
            Icon = IconGenerator.CreateCyberpunkIcon(64);

            Controls.Add(_listView);
            Controls.Add(_dashPanel);
            Controls.Add(bottomPanel);
            Controls.Add(topPanel);
            Controls.Add(_banner);

            Size = new Size(1400, 750);

            // If started with --minimized flag (startup mode), go straight to tray
            var args = Environment.GetCommandLineArgs();
            if (Array.Exists(args, a => a == "--minimized"))
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                _trayIcon.Visible = true;
                // Auto-start enforcer
                if (_settings.AutoStartEnforcer)
                {
                    _enforcer.Start(_settings.EnforcerIntervalSeconds);
                    _btnEnforcer.Text = "Enforcer: ON";
                    _btnEnforcer.BackColor = Color.FromArgb(0, 150, 0);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                _trayIcon.Visible = true;
                _trayIcon.ShowBalloonTip(2000, "DTSCO_HANDLER",
                    "Running in background. Right-click tray icon for options.", ToolTipIcon.Info);
            }
            else
            {
                _trayIcon.Visible = false;
                _gaugeTimer?.Stop();
                _metrics?.Dispose();
                base.OnFormClosing(e);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_settings.MinimizeToTray && WindowState == FormWindowState.Minimized)
            {
                Hide();
                _trayIcon.Visible = true;
            }
        }

        private Button CreateCpButton(string text, int x, int y, Color accentColor)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(130, 35),
                FlatStyle = FlatStyle.Flat,
                ForeColor = accentColor,
                BackColor = Color.FromArgb(15, 15, 18),
                Font = new Font("Consolas", 8, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(40, accentColor);
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, accentColor);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(50, accentColor);
            return btn;
        }

        // =========================================================
        // SCAN
        // =========================================================
        private void BtnScan_Click(object? sender, EventArgs e)
        {
            try
            {
                _codex = CodexLoader.Load(_codexPath);
                _lblStatus.Text = $"DTSCO_HANDLER v1.1 // CODEX v{_codex.Version} [{_codex.LastUpdated}] // {_codexPath}";
                AppendLog($"Loaded codex v{_codex.Version} with {_codex.Services.Count} services, {_codex.ScheduledTasks.Count} tasks, {_codex.RegistryTweaks.Count} registry tweaks, {_codex.AppxPackages.Count} apps");

                AppendLog("Scanning system...");
                DependencyGraph.Build(_codex);
                _scannedItems = Scanner.ScanAll(_codex);

                // Include plugin scan results
                _pluginManager.SetContext(_codex, _scannedItems);
                var pluginItems = _pluginManager.RunPluginScans();
                if (pluginItems.Count > 0)
                {
                    _scannedItems.AddRange(pluginItems);
                    AppendLog($"Plugins contributed {pluginItems.Count} additional items.");
                }

                PopulateList(_scannedItems);

                var bloatActive = _scannedItems.Count(i => i.Category == ItemCategory.BLOAT &&
                    (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed));
                var greyActive = _scannedItems.Count(i => i.Category == ItemCategory.GREY &&
                    (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed));
                var alreadyDisabled = _scannedItems.Count(i =>
                    i.Status == ItemStatus.Disabled || i.Status == ItemStatus.NotFound);

                _lblStats.Text = $"Found {_scannedItems.Count} items | BLOAT active: {bloatActive} | GREY active: {greyActive} | Already disabled: {alreadyDisabled}";
                AppendLog($"Scan complete. {bloatActive} bloat items active, {greyActive} grey items need your decision.");

                // Windows Update drift detection
                var drifted = UpdateGuard.DetectDrift(_scannedItems);
                if (drifted.Count > 0)
                {
                    AppendLog($"[ALERT] {drifted.Count} items have been RE-ENABLED (likely by Windows Update):");
                    foreach (var d in drifted)
                        AppendLog($"  DRIFT: [{d.Type}] {d.Name} — was disabled, now {d.ActualState}");

                    var fix = MessageBox.Show(
                        $"WINDOWS UPDATE ALERT\n\n" +
                        $"{drifted.Count} items you previously disabled have been re-enabled!\n" +
                        $"This usually happens after a Windows Update.\n\n" +
                        string.Join("\n", drifted.Take(10).Select(d => $"  [{d.Type}] {d.Name}")) +
                        (drifted.Count > 10 ? $"\n  ...and {drifted.Count - 10} more" : "") +
                        "\n\nRe-disable all drifted items now?",
                        "DTSCO_HANDLER // UPDATE GUARD", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                    if (fix == DialogResult.Yes)
                    {
                        ActionEngine.CreateBackup(_scannedItems, _codex);
                        int fixed_count = 0;
                        foreach (var d in drifted)
                        {
                            var item = _scannedItems.FirstOrDefault(s => s.Id == d.ItemId);
                            if (item != null)
                            {
                                var log = ExecuteDisable(item);
                                if (log.Success) fixed_count++;
                            }
                        }
                        AppendLog($"[UPDATE GUARD] Re-disabled {fixed_count}/{drifted.Count} drifted items.");
                        BtnScan_Click(null, EventArgs.Empty);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog($"[ERROR] {ex.Message}");
                MessageBox.Show($"Error loading codex:\n{ex.Message}", "DSTCO Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PopulateList(List<ScannedItem> items)
        {
            _listView.Items.Clear();
            foreach (var item in items)
            {
                var lvi = new ListViewItem { Tag = item };
                lvi.SubItems.Add(item.Type);
                lvi.SubItems.Add(item.Name);
                lvi.SubItems.Add(item.Category.ToString());
                lvi.SubItems.Add(item.Status.ToString());
                lvi.SubItems.Add(item.Description);

                // Color coding — CP theme
                switch (item.Status)
                {
                    case ItemStatus.Running:
                    case ItemStatus.Enabled:
                    case ItemStatus.Installed:
                        lvi.ForeColor = item.Category == ItemCategory.BLOAT
                            ? Color.FromArgb(255, 0, 80)    // neon red/pink for active bloat
                            : Color.FromArgb(255, 180, 0);  // amber for grey
                        if (item.Category == ItemCategory.BLOAT) lvi.Checked = true;
                        break;
                    case ItemStatus.Disabled:
                    case ItemStatus.NotFound:
                        lvi.ForeColor = Color.FromArgb(0, 200, 160); // cyan-green for disabled
                        break;
                    default:
                        lvi.ForeColor = Color.FromArgb(60, 60, 60);
                        break;
                }

                _listView.Items.Add(lvi);
            }
        }

        // =========================================================
        // FILTER
        // =========================================================
        private void CmbFilter_Changed(object? sender, EventArgs e)
        {
            if (_scannedItems.Count == 0) return;

            var filter = _cmbFilter.SelectedItem?.ToString() ?? "All";
            var filtered = filter switch
            {
                "BLOAT" => _scannedItems.Where(i => i.Category == ItemCategory.BLOAT).ToList(),
                "GREY" => _scannedItems.Where(i => i.Category == ItemCategory.GREY).ToList(),
                "SERVICES" => _scannedItems.Where(i => i.Type == "service").ToList(),
                "TASKS" => _scannedItems.Where(i => i.Type == "task").ToList(),
                "REGISTRY" => _scannedItems.Where(i => i.Type == "registry").ToList(),
                "APPS" => _scannedItems.Where(i => i.Type == "appx").ToList(),
                "FIREWALL" => _scannedItems.Where(i => i.Type == "firewall").ToList(),
                "STARTUP" => _scannedItems.Where(i => i.Type == "startup").ToList(),
                _ => _scannedItems
            };
            PopulateList(filtered);
        }

        // =========================================================
        // DISABLE SELECTED
        // =========================================================
        private void BtnDisableSelected_Click(object? sender, EventArgs e)
        {
            if (_codex == null) { AppendLog("Scan first!"); return; }

            var selected = GetCheckedItems();
            if (selected.Count == 0) { AppendLog("Nothing selected."); return; }

            // Run dry run preview
            var report = ActionChainEngine.PreviewActions(selected, _codex);
            var proceed = ShowDryRunPreview(report, "DISABLE SELECTED");
            if (!proceed) return;

            // Backup first
            ActionEngine.CreateBackup(_scannedItems, _codex);
            AppendLog("Backup created.");

            // Execute the chain
            var (success, fail) = ActionChainEngine.ExecuteChain(report.Steps);

            // Add enforcement rules for non-appx items
            foreach (var item in selected.Where(i => i.Type != "appx"))
                AddEnforcementRule(item);

            AppendLog($"Done. {success} succeeded, {fail} failed.");
            BtnScan_Click(null, EventArgs.Empty);
        }

        // =========================================================
        // NUKE ALL BLOAT
        // =========================================================
        private void BtnDisableAllBloat_Click(object? sender, EventArgs e)
        {
            if (_codex == null) { AppendLog("Scan first!"); return; }

            var bloatItems = _scannedItems.Where(i =>
                i.Category == ItemCategory.BLOAT &&
                (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed))
                .ToList();

            if (bloatItems.Count == 0) { AppendLog("No active bloat found."); return; }

            // App safety check — filter out anything dangerous
            var appItems = bloatItems.Where(i => i.Type == "appx").ToList();
            foreach (var app in appItems)
            {
                var (safe, reason) = AppProtection.CheckAppSafety(app.Name);
                if (!safe)
                {
                    bloatItems.Remove(app);
                    AppendLog($"[PROTECTED] Skipped {app.Name}: {reason}");
                }
            }

            // Run dry run preview
            var report = ActionChainEngine.PreviewActions(bloatItems, _codex);
            var proceed = ShowDryRunPreview(report, "NUKE ALL BLOAT");
            if (!proceed) return;

            ActionEngine.CreateBackup(_scannedItems, _codex);
            AppendLog("Backup created. Nuking bloat...");

            // Execute the full chain (includes process kills + explorer restart)
            var (success, fail) = ActionChainEngine.ExecuteChain(report.Steps);

            // Add enforcement rules for non-appx items
            foreach (var item in bloatItems.Where(i => i.Type != "appx"))
                AddEnforcementRule(item);

            AppendLog($"NUKE COMPLETE. {success} succeeded, {fail} failed.");

            // Auto-apply GPO persistence so nuked settings survive updates
            AppendLog("[SOVEREIGNTY] Applying GPO persistence for nuked settings...");
            var gpoLogs = ActionEngine.ApplyAllGpos();
            int gpoOk = gpoLogs.Count(l => l.Success);
            AppendLog($"[SOVEREIGNTY] {gpoOk}/{gpoLogs.Count} GPOs applied. Settings will survive Windows Updates.");

            BtnScan_Click(null, EventArgs.Empty);
        }

        // =========================================================
        // DELETE SELECTED (AppX removal)
        // =========================================================
        private void BtnDeleteSelected_Click(object? sender, EventArgs e)
        {
            if (_codex == null) { AppendLog("Scan first!"); return; }

            var selected = GetCheckedItems().Where(i => i.Type == "appx").ToList();
            if (selected.Count == 0) { AppendLog("No apps selected for removal."); return; }

            // Check for CORE items — warn heavily
            var coreItems = selected.Where(i => i.Category == ItemCategory.CORE).ToList();
            if (coreItems.Count > 0)
            {
                var coreWarn = MessageBox.Show(
                    "WARNING: You selected CORE system items for removal:\n\n" +
                    string.Join("\n", coreItems.Select(i => $"  - {i.Name}")) +
                    "\n\nRemoving these may break your OS. Are you SURE?",
                    "DSTCO - DANGER", MessageBoxButtons.YesNo, MessageBoxIcon.Stop);
                if (coreWarn != DialogResult.Yes) return;
            }

            var result = MessageBox.Show(
                $"Remove {selected.Count} AppX packages?\n\n" +
                string.Join("\n", selected.Select(i => $"  - {i.Name}")) +
                "\n\nThis removes them from your user account. They can be reinstalled from the Store.",
                "DSTCO - Remove Apps", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            ActionEngine.CreateBackup(_scannedItems, _codex);

            foreach (var item in selected)
            {
                AppendLog($"Removing {item.Name}...");
                var log = ActionEngine.RemoveAppxPackage(item.Name);
                AppendLog(log.Success ? $"  Removed {item.Name}" : $"  FAILED: {log.Details}");
            }

            BtnScan_Click(null, EventArgs.Empty);
        }

        // =========================================================
        // RESTORE BACKUP
        // =========================================================
        private void BtnRestore_Click(object? sender, EventArgs e)
        {
            var backups = ActionEngine.GetBackupFiles();
            if (backups.Count == 0)
            {
                MessageBox.Show("No backups found.", "DSTCO");
                return;
            }

            // Show backup selection
            var picker = new Form
            {
                Text = "Select Backup to Restore",
                Size = new Size(500, 300),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White
            };

            var lb = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(35, 35, 35),
                ForeColor = Color.White
            };
            foreach (var b in backups)
                lb.Items.Add(Path.GetFileName(b));

            var btnOk = new Button
            {
                Text = "Restore",
                Dock = DockStyle.Bottom,
                Height = 40,
                BackColor = Color.FromArgb(0, 120, 215),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };

            btnOk.Click += (s, ev) =>
            {
                if (lb.SelectedIndex < 0) return;
                var file = backups[lb.SelectedIndex];
                RestoreFromBackup(file);
                picker.Close();
            };

            picker.Controls.Add(lb);
            picker.Controls.Add(btnOk);
            picker.ShowDialog();
        }

        private void RestoreFromBackup(string backupFile)
        {
            try
            {
                var json = File.ReadAllText(backupFile);
                var snapshot = System.Text.Json.JsonSerializer.Deserialize<BackupSnapshot>(json);
                if (snapshot == null) return;

                AppendLog($"Restoring from backup: {snapshot.Description}");

                foreach (var entry in snapshot.Entries)
                {
                    if (entry.Type == "service" && entry.OriginalStartType != "unknown" && entry.OriginalStartType != "4")
                    {
                        ActionEngine.RestoreService(entry.Name, entry.OriginalStartType);
                        Enforcer.RemoveRule($"svc_{entry.Name}");
                        AppendLog($"  Restored service: {entry.Name}");
                    }
                    else if (entry.Type == "task" && entry.OriginalState != "Disabled")
                    {
                        ActionEngine.RestoreScheduledTask(entry.Path);
                        Enforcer.RemoveRule($"task_{entry.Name}");
                        AppendLog($"  Restored task: {entry.Name}");
                    }
                }

                AppendLog("Restore complete. Re-scanning...");
                BtnScan_Click(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppendLog($"[ERROR] Restore failed: {ex.Message}");
            }
        }

        // =========================================================
        // ENFORCER TOGGLE
        // =========================================================
        private void BtnEnforcer_Click(object? sender, EventArgs e)
        {
            if (_enforcer.IsRunning)
            {
                _enforcer.Stop();
                _btnEnforcer.Text = "[ ENFORCER: OFF ]";
                _btnEnforcer.ForeColor = Color.FromArgb(100, 100, 100);
                _btnEnforcer.BackColor = Color.FromArgb(15, 15, 15);
                AppendLog("Enforcer stopped.");
            }
            else
            {
                _enforcer.Start(_settings.EnforcerIntervalSeconds);
                _btnEnforcer.Text = "[ ENFORCER: ON ]";
                _btnEnforcer.ForeColor = Color.FromArgb(0, 255, 200);
                _btnEnforcer.BackColor = Color.FromArgb(0, 25, 20);
                AppendLog($"Enforcer started. Interval: {FormatInterval(_settings.EnforcerIntervalSeconds)}.");
            }
        }

        // =========================================================
        // SOVEREIGNTY PASS
        // =========================================================
        private void BtnSovereignty_Click(object? sender, EventArgs e)
        {
            var result = MessageBox.Show(
                "SOVEREIGNTY ENGINE\n\n" +
                "This will execute a full system sovereignty pass:\n\n" +
                "  1. Apply 19 Group Policy presets (telemetry, Copilot,\n" +
                "     Widgets, OneDrive, Edge, auto-updates, etc.)\n" +
                "  2. DISM image surgery — remove provisioned bloat\n" +
                "     packages so they never come back after updates\n" +
                "  3. Debloat default user profile — new Windows\n" +
                "     accounts start clean automatically\n" +
                "  4. Force Group Policy update\n\n" +
                "Settings will SURVIVE Windows Updates.\n\n" +
                "Proceed?",
                "DTSCO — SOVEREIGNTY ENGINE",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            AppendLog("[SOVEREIGNTY] Starting full sovereignty pass...");
            Cursor = Cursors.WaitCursor;

            System.Threading.Tasks.Task.Run(() =>
            {
                var logs = ActionEngine.RunSovereigntyPass();
                int ok = logs.Count(l => l.Success);
                int fail = logs.Count(l => !l.Success);

                Invoke(() =>
                {
                    foreach (var log in logs)
                    {
                        var prefix = log.Success ? "[OK]" : "[FAIL]";
                        AppendLog($"  {prefix} {log.Details}");
                    }
                    AppendLog($"[SOVEREIGNTY] Complete. {ok} succeeded, {fail} failed.");
                    Cursor = Cursors.Default;
                });
            });
        }

        // =========================================================
        // OPTIONS DIALOG
        // =========================================================
        private void BtnOptions_Click(object? sender, EventArgs e)
        {
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER Options",
                Size = new Size(500, 780),
                AutoScroll = true,
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false
            };

            var y = 20;

            // === Enforcer Interval ===
            var lblEnforcer = new Label { Text = "Enforcer Check Interval:", Location = new Point(20, y), AutoSize = true };
            y += 25;

            var numVal = new NumericUpDown
            {
                Location = new Point(20, y), Width = 100,
                Minimum = 1, Maximum = 86400,
                Value = Math.Max(1, _settings.EnforcerIntervalSeconds),
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };

            var cmbUnit = new ComboBox
            {
                Location = new Point(130, y), Width = 100,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };
            cmbUnit.Items.AddRange(new object[] { "Seconds", "Minutes", "Hours" });

            // Figure out best unit from current setting
            if (_settings.EnforcerIntervalSeconds >= 3600 && _settings.EnforcerIntervalSeconds % 3600 == 0)
            { numVal.Value = _settings.EnforcerIntervalSeconds / 3600; cmbUnit.SelectedIndex = 2; }
            else if (_settings.EnforcerIntervalSeconds >= 60 && _settings.EnforcerIntervalSeconds % 60 == 0)
            { numVal.Value = _settings.EnforcerIntervalSeconds / 60; cmbUnit.SelectedIndex = 1; }
            else
            { numVal.Value = _settings.EnforcerIntervalSeconds; cmbUnit.SelectedIndex = 0; }

            y += 35;

            // === Codex Path ===
            var lblCodex = new Label { Text = "Codex JSON Path:", Location = new Point(20, y), AutoSize = true };
            y += 25;

            var txtCodex = new TextBox
            {
                Location = new Point(20, y), Width = 350,
                Text = _codexPath,
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };

            var btnBrowse = new Button
            {
                Text = "...", Location = new Point(380, y - 2), Size = new Size(40, 25),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(60, 60, 60)
            };
            btnBrowse.Click += (s, ev) =>
            {
                var ofd = new OpenFileDialog { Filter = "JSON files|*.json", FileName = "codex.json" };
                if (ofd.ShowDialog() == DialogResult.OK) txtCodex.Text = ofd.FileName;
            };
            y += 35;

            // === Auto-Scan Interval ===
            var lblAutoScan = new Label { Text = "Auto-Scan Interval (minutes, 0 = off):", Location = new Point(20, y), AutoSize = true };
            y += 25;

            var numAutoScan = new NumericUpDown
            {
                Location = new Point(20, y), Width = 100,
                Minimum = 0, Maximum = 1440,
                Value = _settings.AutoScanIntervalMinutes,
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };
            y += 35;

            // === Plugin Directory ===
            var lblPlugins = new Label { Text = "Plugin Directory:", Location = new Point(20, y), AutoSize = true };
            y += 25;

            var txtPlugins = new TextBox
            {
                Location = new Point(20, y), Width = 350,
                Text = _settings.PluginDirectory,
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };

            var btnBrowsePlugins = new Button
            {
                Text = "...", Location = new Point(380, y - 2), Size = new Size(40, 25),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(60, 60, 60)
            };
            btnBrowsePlugins.Click += (s, ev) =>
            {
                var fbd = new FolderBrowserDialog();
                if (fbd.ShowDialog() == DialogResult.OK) txtPlugins.Text = fbd.SelectedPath;
            };
            y += 35;

            // === Tray & Startup ===
            var lblTray = new Label { Text = "System Tray & Startup:", Location = new Point(20, y), AutoSize = true };
            y += 22;

            var trayScrollPanel = new Panel
            {
                Location = new Point(20, y),
                Size = new Size(430, 75),
                AutoScroll = true,
                BackColor = Color.FromArgb(25, 25, 30),
                BorderStyle = BorderStyle.FixedSingle
            };

            var chkMinToTray = new CheckBox
            {
                Text = "Minimize to system tray (keeps running in background)",
                Location = new Point(5, 5), AutoSize = true, ForeColor = Color.White,
                Checked = _settings.MinimizeToTray
            };

            var chkStartup = new CheckBox
            {
                Text = "Run at Windows startup (start minimized to tray)",
                Location = new Point(5, 27), AutoSize = true, ForeColor = Color.White,
                Checked = _settings.RunAtStartup
            };

            var chkAutoEnforcer = new CheckBox
            {
                Text = "Auto-start Enforcer on launch",
                Location = new Point(5, 49), AutoSize = true, ForeColor = Color.White,
                Checked = _settings.AutoStartEnforcer
            };

            trayScrollPanel.Controls.AddRange(new Control[] { chkMinToTray, chkStartup, chkAutoEnforcer });
            y += 85;

            // === Dashboard Gauges ===
            var lblGauges = new Label { Text = "Dashboard Gauges:", Location = new Point(20, y), AutoSize = true };
            y += 22;

            // Scrollable panel for gauge checkboxes
            var gaugeScrollPanel = new Panel
            {
                Location = new Point(20, y),
                Size = new Size(430, 80),
                AutoScroll = true,
                BackColor = Color.FromArgb(25, 25, 30),
                BorderStyle = BorderStyle.FixedSingle
            };

            var gaugeNames = new[] { "CPU", "RAM", "DISK", "NET", "BLOAT", "ENFORCER", "LED_ENFORCER", "LED_AUTOSCAN", "LED_FIREWALL" };
            var gaugeChecks = new List<CheckBox>();
            int gy = 5;
            foreach (var gname in gaugeNames)
            {
                var cb = new CheckBox
                {
                    Text = gname, Location = new Point(5, gy),
                    AutoSize = true, ForeColor = Color.White,
                    Checked = _settings.GaugeVisibility.GetValueOrDefault(gname, true),
                    Tag = gname
                };
                gaugeChecks.Add(cb);
                gaugeScrollPanel.Controls.Add(cb);
                gy += 22;
            }
            y += 90;

            // === Enforcer on Boot ===
            var chkEnforcerBoot = new CheckBox
            {
                Text = "Enforce on boot (scheduled task, survives reboot)",
                Location = new Point(20, y), AutoSize = true, ForeColor = Color.White,
                Checked = _settings.EnforcerOnBoot
            };
            y += 25;

            // === Codex Remote Update ===
            var lblCodexUrl = new Label { Text = "Codex Update URL:", Location = new Point(20, y), AutoSize = true };
            y += 22;

            var txtCodexUrl = new TextBox
            {
                Location = new Point(20, y), Width = 300,
                Text = _settings.CodexUpdateUrl,
                BackColor = Color.FromArgb(45, 45, 45), ForeColor = Color.White
            };

            var btnFetchCodex = new Button
            {
                Text = "Fetch", Location = new Point(330, y - 2), Size = new Size(60, 25),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(0, 255, 200), BackColor = Color.FromArgb(15, 15, 18)
            };
            btnFetchCodex.Click += (s, ev) =>
            {
                if (string.IsNullOrWhiteSpace(txtCodexUrl.Text)) return;
                try
                {
                    using var http = new System.Net.Http.HttpClient();
                    var json = http.GetStringAsync(txtCodexUrl.Text).Result;
                    System.Text.Json.JsonDocument.Parse(json);
                    File.WriteAllText(_codexPath, json);
                    AppendLog($"Codex updated from remote: {txtCodexUrl.Text}");
                    MessageBox.Show("Codex updated! Re-scan to see changes.", "DTSCO_HANDLER");
                }
                catch (Exception ex)
                {
                    AppendLog($"[ERROR] Codex fetch failed: {ex.Message}");
                    MessageBox.Show($"Failed: {ex.Message}", "DTSCO_HANDLER", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            y += 40;

            // === Save / Cancel / Export / Import ===
            var btnSave = new Button
            {
                Text = "Save", Location = new Point(20, y), Size = new Size(100, 35),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(0, 120, 215)
            };
            btnSave.Click += (s, ev) =>
            {
                int multiplier = cmbUnit.SelectedIndex switch { 1 => 60, 2 => 3600, _ => 1 };
                _settings.EnforcerIntervalSeconds = (int)numVal.Value * multiplier;
                _settings.CodexPath = txtCodex.Text;
                _settings.AutoScanIntervalMinutes = (int)numAutoScan.Value;
                _settings.PluginDirectory = txtPlugins.Text;
                _settings.MinimizeToTray = chkMinToTray.Checked;
                _settings.RunAtStartup = chkStartup.Checked;
                _settings.AutoStartEnforcer = chkAutoEnforcer.Checked;
                _settings.EnforcerOnBoot = chkEnforcerBoot.Checked;
                _settings.CodexUpdateUrl = txtCodexUrl.Text;
                _trayIcon.Visible = _settings.MinimizeToTray;

                foreach (var cb in gaugeChecks)
                {
                    var key = cb.Tag?.ToString() ?? "";
                    _settings.GaugeVisibility[key] = cb.Checked;
                }
                _settings.Save();

                _codexPath = _settings.CodexPath;
                if (_enforcer.IsRunning)
                {
                    _enforcer.Stop();
                    _enforcer.Start(_settings.EnforcerIntervalSeconds);
                    AppendLog($"Enforcer interval updated: {FormatInterval(_settings.EnforcerIntervalSeconds)}");
                }

                SetupAutoScan();
                ApplyGaugeVisibility();
                AppendLog("Settings saved.");
                dlg.Close();
            };

            var btnCancel = new Button
            {
                Text = "Cancel", Location = new Point(130, y), Size = new Size(100, 35),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(60, 60, 60)
            };
            btnCancel.Click += (s, ev) => dlg.Close();

            var btnExport = new Button
            {
                Text = "Export Config", Location = new Point(250, y), Size = new Size(100, 35),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(0, 255, 200), BackColor = Color.FromArgb(15, 15, 18)
            };
            btnExport.Click += (s, ev) => { ExportDecisions(); };

            var btnImport = new Button
            {
                Text = "Import Config", Location = new Point(360, y), Size = new Size(100, 35),
                FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(255, 180, 0), BackColor = Color.FromArgb(15, 15, 18)
            };
            btnImport.Click += (s, ev) => { ImportDecisions(); dlg.Close(); BtnScan_Click(null, EventArgs.Empty); };

            var allControls = new List<Control> {
                lblEnforcer, numVal, cmbUnit,
                lblCodex, txtCodex, btnBrowse,
                lblAutoScan, numAutoScan,
                lblPlugins, txtPlugins, btnBrowsePlugins,
                lblTray, trayScrollPanel,
                lblGauges, gaugeScrollPanel,
                chkEnforcerBoot,
                lblCodexUrl, txtCodexUrl, btnFetchCodex,
                btnSave, btnCancel, btnExport, btnImport
            };
            dlg.Controls.AddRange(allControls.ToArray());
            dlg.ShowDialog();
        }

        // =========================================================
        // AUTO-SCAN
        // =========================================================
        private void BtnAutoScan_Click(object? sender, EventArgs e)
        {
            if (_autoScanTimer != null && _autoScanTimer.Enabled)
            {
                _autoScanTimer.Stop();
                _btnAutoScan.Text = "[ AUTOSCAN: OFF ]";
                _btnAutoScan.ForeColor = Color.FromArgb(100, 100, 100);
                _btnAutoScan.BackColor = Color.FromArgb(15, 15, 15);
                AppendLog("Auto-scan disabled.");
            }
            else
            {
                if (_settings.AutoScanIntervalMinutes <= 0)
                {
                    MessageBox.Show("Set auto-scan interval in Options first (currently 0).", "DSTCO");
                    return;
                }
                SetupAutoScan();
                _btnAutoScan.Text = "[ AUTOSCAN: ON ]";
                _btnAutoScan.ForeColor = Color.FromArgb(0, 255, 200);
                _btnAutoScan.BackColor = Color.FromArgb(0, 25, 20);
                AppendLog($"Auto-scan enabled. Interval: {_settings.AutoScanIntervalMinutes} min.");
            }
        }

        private void SetupAutoScan()
        {
            _autoScanTimer?.Stop();
            _autoScanTimer?.Dispose();

            if (_settings.AutoScanIntervalMinutes <= 0) return;

            _autoScanTimer = new System.Windows.Forms.Timer
            {
                Interval = _settings.AutoScanIntervalMinutes * 60 * 1000
            };
            _autoScanTimer.Tick += (s, e) =>
            {
                AppendLog("[AUTO-SCAN] Running periodic scan...");
                AutoScanAndUpdate();
            };
            _autoScanTimer.Start();
        }

        private void AutoScanAndUpdate()
        {
            try
            {
                if (_codex == null)
                {
                    _codex = CodexLoader.Load(_codexPath);
                }

                // Run a live system scan to discover NEW items not in codex
                var discoveredNew = LiveScanner.DiscoverNewItems(_codex);
                if (discoveredNew.Count > 0)
                {
                    AppendLog($"[AUTO-SCAN] Found {discoveredNew.Count} new items not in codex.");
                    foreach (var item in discoveredNew)
                    {
                        AppendLog($"  NEW: [{item.Type}] {item.Name} - {item.Description}");
                    }

                    var result = MessageBox.Show(
                        $"Auto-scan found {discoveredNew.Count} new items not in your codex.\n\n" +
                        "Add them to the codex as GREY (you decide what to do with them)?",
                        "DSTCO Auto-Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                    if (result == DialogResult.Yes)
                    {
                        CodexLoader.AppendItems(_codexPath, discoveredNew);
                        AppendLog($"[AUTO-SCAN] Added {discoveredNew.Count} items to codex as GREY.");
                        // Re-scan with updated codex
                        BtnScan_Click(null, EventArgs.Empty);
                    }
                }
                else
                {
                    // Just refresh the list
                    _scannedItems = Scanner.ScanAll(_codex);
                    PopulateList(_scannedItems);
                    AppendLog("[AUTO-SCAN] No new items found. List refreshed.");
                }
            }
            catch (Exception ex)
            {
                AppendLog($"[AUTO-SCAN ERROR] {ex.Message}");
            }
        }

        private string FormatInterval(int seconds)
        {
            if (seconds >= 3600) return $"{seconds / 3600}h";
            if (seconds >= 60) return $"{seconds / 60}m";
            return $"{seconds}s";
        }

        // =========================================================
        // HELPERS
        // =========================================================
        private LogEntry ExecuteDisable(ScannedItem item)
        {
            AppendLog($"Disabling {item.Type}: {item.Name}...");

            // Route plugin items to plugin manager
            if (item.Type.StartsWith("plugin:"))
                return _pluginManager.RunPluginDisable(item);

            // Dependency check for services
            if (item.Type == "service")
            {
                var depWarning = DependencyGraph.AnalyzeDisable(item.Name);
                if (depWarning.Severity == "DANGER")
                {
                    var proceed = MessageBox.Show(
                        $"{depWarning.Message}\n\nDisable anyway?",
                        "DTSCO_HANDLER // DEPENDENCY WARNING",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Stop);
                    if (proceed != DialogResult.Yes)
                        return new LogEntry { Success = false, Details = "Blocked by dependency check" };
                }
                else if (depWarning.Severity == "WARN")
                {
                    var proceed = MessageBox.Show(
                        $"{depWarning.Message}\n\nDisable anyway?",
                        "DTSCO_HANDLER // DEPENDENCY WARNING",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (proceed != DialogResult.Yes)
                        return new LogEntry { Success = false, Details = "Blocked by dependency check" };
                }
            }

            return item.Type switch
            {
                "service" => ActionEngine.DisableService(item.Name),
                "task" => ActionEngine.DisableScheduledTask(item.RawPath),
                "registry" => DisableRegistryItem(item),
                "appx" => ActionEngine.RemoveAppxPackage(item.Name),
                "startup" => DisableStartupItem(item),
                "firewall" => ActionEngine.BlockFirewallRule(item.Name),
                _ => new LogEntry { Success = false, Details = "Unknown type" }
            };
        }

        private LogEntry DisableRegistryItem(ScannedItem item)
        {
            if (_codex == null) return new LogEntry { Success = false, Details = "No codex" };

            var regId = item.Id.Replace("reg_", "");
            var codexReg = _codex.RegistryTweaks.FirstOrDefault(r => r.Id == regId);
            if (codexReg == null) return new LogEntry { Success = false, Details = "Not in codex" };

            object value = codexReg.DisableValue.ValueKind == System.Text.Json.JsonValueKind.Number
                ? codexReg.DisableValue.GetInt32()
                : (object)(codexReg.DisableValue.GetString() ?? "");

            // Use clean path with proper hive
            var hivePath = (codexReg.IsHKLM ? "HKLM:\\" : "HKCU:\\") + codexReg.CleanPath;
            return ActionEngine.SetRegistryValue(hivePath, codexReg.Name, value);
        }

        private LogEntry DisableStartupItem(ScannedItem item)
        {
            if (_codex == null) return new LogEntry { Success = false, Details = "No codex" };

            var startup = _codex.StartupItems.FirstOrDefault(s => s.Name == item.Name);
            if (startup == null) return new LogEntry { Success = false, Details = "Not in codex" };

            return ActionEngine.DisableStartupItem(startup.RegistryPath, startup.RegistryName);
        }

        private void AddEnforcementRule(ScannedItem item)
        {
            if (item.Type == "appx") return; // Can't enforce deleted apps

            var rule = new EnforcementRule
            {
                ItemId = item.Id,
                Type = item.Type,
                Name = item.Name,
                RawPath = item.RawPath,
                DesiredState = "disabled"
            };

            if (item.Type == "registry" && _codex != null)
            {
                var regId = item.Id.Replace("reg_", "");
                var codexReg = _codex.RegistryTweaks.FirstOrDefault(r => r.Id == regId);
                if (codexReg != null)
                {
                    rule.RawPath = codexReg.Path;
                    rule.IsRegistryString = codexReg.DisableValue.ValueKind == System.Text.Json.JsonValueKind.String;
                    rule.DisableValue = codexReg.DisableValue.ValueKind == System.Text.Json.JsonValueKind.Number
                        ? codexReg.DisableValue.GetInt32().ToString()
                        : codexReg.DisableValue.GetString() ?? "";
                }
            }

            Enforcer.AddRule(rule);
        }

        private List<ScannedItem> GetCheckedItems()
        {
            var items = new List<ScannedItem>();
            foreach (ListViewItem lvi in _listView.CheckedItems)
            {
                if (lvi.Tag is ScannedItem si)
                    items.Add(si);
            }
            return items;
        }

        // =========================================================
        // CONTEXT MENU ACTIONS
        // =========================================================
        private ScannedItem? GetSelectedItem()
        {
            if (_listView.SelectedItems.Count == 0) return null;
            return _listView.SelectedItems[0].Tag as ScannedItem;
        }

        private void ContextDisableItem()
        {
            var item = GetSelectedItem();
            if (item == null || _codex == null) return;

            var result = MessageBox.Show($"Disable {item.Type}: {item.Name}?",
                "DTSCO_HANDLER", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            ActionEngine.CreateBackup(_scannedItems, _codex);
            var log = ExecuteDisable(item);
            if (log.Success) AddEnforcementRule(item);
            AppendLog(log.Success ? $"Disabled: {item.Name}" : $"FAILED: {item.Name} - {log.Details}");
            BtnScan_Click(null, EventArgs.Empty);
        }

        private void ContextReEnableItem()
        {
            var item = GetSelectedItem();
            if (item == null) return;

            var result = MessageBox.Show($"Re-enable {item.Type}: {item.Name}?\n\nThis will restore it and remove enforcement.",
                "DTSCO_HANDLER", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes) return;

            LogEntry log;
            switch (item.Type)
            {
                case "service":
                    log = ActionEngine.RestoreService(item.Name, "3"); // demand start
                    Enforcer.RemoveRule($"svc_{item.Name}");
                    break;
                case "task":
                    log = ActionEngine.RestoreScheduledTask(item.RawPath);
                    Enforcer.RemoveRule($"task_{item.Name}");
                    break;
                case "firewall":
                    log = ActionEngine.RestoreFirewallRule(item.Name);
                    Enforcer.RemoveRule($"fw_{item.Name.Replace(" ", "_")}");
                    break;
                default:
                    AppendLog($"Re-enable not supported for type: {item.Type}");
                    return;
            }

            AppendLog(log.Success ? $"Re-enabled: {item.Name}" : $"FAILED: {item.Name} - {log.Details}");
            BtnScan_Click(null, EventArgs.Empty);
        }

        private void ContextRemoveApp()
        {
            var item = GetSelectedItem();
            if (item == null || item.Type != "appx") { AppendLog("Not an app."); return; }

            if (item.Category == ItemCategory.CORE)
            {
                var warn = MessageBox.Show($"WARNING: {item.Name} is marked CORE.\nRemoving may break your OS. Continue?",
                    "DTSCO_HANDLER - DANGER", MessageBoxButtons.YesNo, MessageBoxIcon.Stop);
                if (warn != DialogResult.Yes) return;
            }

            var result = MessageBox.Show($"Remove {item.Name}?", "DTSCO_HANDLER", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result != DialogResult.Yes) return;

            if (_codex != null) ActionEngine.CreateBackup(_scannedItems, _codex);
            var log = ActionEngine.RemoveAppxPackage(item.Name);
            AppendLog(log.Success ? $"Removed: {item.Name}" : $"FAILED: {log.Details}");
            BtnScan_Click(null, EventArgs.Empty);
        }

        private void ContextShowDetails()
        {
            var item = GetSelectedItem();
            if (item == null) return;

            MessageBox.Show(
                $"Name: {item.Name}\n" +
                $"Type: {item.Type}\n" +
                $"Category: {item.Category}\n" +
                $"Status: {item.Status}\n" +
                $"Path: {item.RawPath}\n" +
                $"ID: {item.Id}\n" +
                $"Description: {item.Description}",
                "DTSCO_HANDLER // ITEM DETAILS", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // =========================================================
        // EXPORT / IMPORT USER DECISIONS
        // =========================================================
        private void ExportDecisions()
        {
            var policy = Enforcer.LoadPolicy();
            if (policy.Rules.Count == 0) { AppendLog("No decisions to export."); return; }

            var sfd = new SaveFileDialog
            {
                Filter = "DTSCO Config|*.dtsco.json",
                FileName = $"dtsco_config_{DateTime.Now:yyyyMMdd}.dtsco.json"
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;

            var export = new
            {
                ExportDate = DateTime.Now,
                Version = "1.0",
                Rules = policy.Rules,
                Settings = _settings
            };
            var json = System.Text.Json.JsonSerializer.Serialize(export,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(sfd.FileName, json);
            AppendLog($"Exported {policy.Rules.Count} decisions to {sfd.FileName}");
        }

        private void ImportDecisions()
        {
            var ofd = new OpenFileDialog { Filter = "DTSCO Config|*.dtsco.json" };
            if (ofd.ShowDialog() != DialogResult.OK) return;

            try
            {
                var json = File.ReadAllText(ofd.FileName);
                var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("Rules", out var rulesElement))
                {
                    var rules = System.Text.Json.JsonSerializer.Deserialize<List<EnforcementRule>>(rulesElement.GetRawText());
                    if (rules != null)
                    {
                        var policy = Enforcer.LoadPolicy();
                        foreach (var rule in rules)
                        {
                            policy.Rules.RemoveAll(r => r.ItemId == rule.ItemId);
                            policy.Rules.Add(rule);
                        }
                        Enforcer.SavePolicy(policy);
                        AppendLog($"Imported {rules.Count} decisions from {ofd.FileName}");
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog($"[ERROR] Import failed: {ex.Message}");
            }
        }

        // =========================================================
        // DIAGNOSTICS VIEWER
        // =========================================================
        private void ShowDiagnostics()
        {
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // SYSTEM DIAGNOSTICS",
                Size = new Size(950, 600),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32),
                AutoScroll = true
            };

            var output = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(5, 5, 8),
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None,
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.Both
            };

            void Append(string text, Color color)
            {
                output.SelectionStart = output.TextLength;
                output.SelectionLength = 0;
                output.SelectionColor = color;
                output.AppendText(text);
            }

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(8, 8, 10) };
            var lblTitle = new Label
            {
                Text = "// RUNNING FULL DIAGNOSTICS...",
                Location = new Point(10, 10), AutoSize = true,
                ForeColor = Color.FromArgb(255, 200, 0),
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };
            var btnRefresh = CreateCpButton(">> REFRESH", 750, 5, Color.FromArgb(0, 255, 200));
            btnRefresh.Size = new Size(110, 28);

            topBar.Controls.AddRange(new Control[] { lblTitle, btnRefresh });
            dlg.Controls.Add(output);
            dlg.Controls.Add(topBar);

            Action runDiag = () =>
            {
                output.Clear();
                Append("╔══════════════════════════════════════════════════════════╗\n", Color.FromArgb(0, 255, 200));
                Append("║  DTSCO_HANDLER // FULL SYSTEM DIAGNOSTICS REPORT        ║\n", Color.FromArgb(0, 255, 200));
                Append("╚══════════════════════════════════════════════════════════╝\n\n", Color.FromArgb(0, 255, 200));

                var results = SystemDiagnostics.RunAll();
                string currentCat = "";

                int ok = 0, warn = 0, danger = 0;
                foreach (var r in results)
                {
                    if (r.Status == "OK") ok++;
                    else if (r.Status == "WARN") warn++;
                    else if (r.Status == "DANGER") danger++;
                }

                Append($"  TOTAL: {results.Count} checks | ", Color.FromArgb(150, 150, 150));
                Append($"OK: {ok} ", Color.FromArgb(0, 255, 200));
                Append($"WARN: {warn} ", Color.FromArgb(255, 180, 0));
                Append($"DANGER: {danger}\n\n", Color.FromArgb(255, 0, 50));

                foreach (var r in results)
                {
                    if (r.Category != currentCat)
                    {
                        currentCat = r.Category;
                        Append($"\n  // {currentCat}\n", Color.FromArgb(255, 0, 100));
                    }

                    var statusColor = r.Status switch
                    {
                        "OK" => Color.FromArgb(0, 200, 160),
                        "WARN" => Color.FromArgb(255, 180, 0),
                        "DANGER" => Color.FromArgb(255, 0, 50),
                        _ => Color.FromArgb(100, 100, 100)
                    };

                    var tag = r.Status switch
                    {
                        "OK" => "[OK]    ",
                        "WARN" => "[WARN]  ",
                        "DANGER" => "[DANGER]",
                        _ => "[INFO]  "
                    };

                    Append($"    {tag} ", statusColor);
                    Append($"{r.Name,-25}", Color.FromArgb(200, 200, 200));
                    Append($"{r.Value}\n", Color.FromArgb(150, 150, 150));

                    if (!string.IsNullOrEmpty(r.Details))
                        Append($"           {r.Details}\n", Color.FromArgb(80, 80, 80));
                }

                Append($"\n  // REPORT GENERATED: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n", Color.FromArgb(60, 60, 60));
                lblTitle.Text = $"// {results.Count} CHECKS — OK:{ok} WARN:{warn} DANGER:{danger}";
            };

            btnRefresh.Click += (s, e) => runDiag();
            dlg.Shown += (s, e) => runDiag();
            dlg.ShowDialog();
        }

        // =========================================================
        // DRY RUN PREVIEW
        // =========================================================
        private bool ShowDryRunPreview(DryRunReport report, string operationName)
        {
            var dlg = new Form
            {
                Text = $"DTSCO_HANDLER // PREVIEW: {operationName}",
                Size = new Size(800, 550),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32),
                AutoScroll = true
            };

            var output = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(5, 5, 8),
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None,
                WordWrap = true
            };

            void Append(string text, Color color)
            {
                output.SelectionStart = output.TextLength;
                output.SelectionLength = 0;
                output.SelectionColor = color;
                output.AppendText(text);
            }

            // Header
            Append($"═══ {operationName} — DRY RUN PREVIEW ═══\n\n", Color.FromArgb(0, 255, 200));

            // Summary
            Append("// SUMMARY\n", Color.FromArgb(255, 0, 100));
            Append($"  Total actions:    {report.TotalActions}\n", Color.FromArgb(150, 150, 150));
            Append($"  Disable:          {report.DisableCount} (reversible)\n", Color.FromArgb(0, 200, 160));
            Append($"  Registry:         {report.RegistryCount} (reversible)\n", Color.FromArgb(0, 200, 160));
            Append($"  Firewall:         {report.FirewallCount} (reversible)\n", Color.FromArgb(0, 200, 160));
            if (report.DeleteCount > 0)
                Append($"  DELETE APPS:      {report.DeleteCount} (NOT reversible!)\n", Color.FromArgb(255, 0, 50));
            if (report.KillCount > 0)
                Append($"  Kill processes:   {report.KillCount}\n", Color.FromArgb(255, 180, 0));
            if (report.RequiresExplorerRestart)
                Append($"  Explorer restart: YES (taskbar will flicker)\n", Color.FromArgb(255, 180, 0));
            Append("\n", Color.White);

            // Warnings
            if (report.Warnings.Count > 0)
            {
                Append("// WARNINGS\n", Color.FromArgb(255, 0, 50));
                foreach (var w in report.Warnings)
                    Append($"  !! {w}\n", Color.FromArgb(255, 80, 80));
                Append("\n", Color.White);
            }

            // Destructive items
            if (report.DestructiveItems.Count > 0)
            {
                Append("// WILL BE DELETED (reinstall from Store if needed)\n", Color.FromArgb(255, 0, 50));
                foreach (var d in report.DestructiveItems)
                    Append($"  {d}\n", Color.FromArgb(255, 100, 100));
                Append("\n", Color.White);
            }

            // All steps
            Append("// FULL ACTION LIST\n", Color.FromArgb(255, 0, 100));
            int step = 1;
            foreach (var s in report.Steps)
            {
                var color = s.Destructive ? Color.FromArgb(255, 0, 50) :
                            s.Action == "kill_process" ? Color.FromArgb(255, 180, 0) :
                            Color.FromArgb(0, 200, 160);
                var tag = s.Destructive ? "DEL" : s.Reversible ? "REV" : "ACT";
                Append($"  {step,3}. [{tag}] {s.Description}\n", color);
                step++;
            }

            // Buttons
            bool confirmed = false;

            var btnPanel = new Panel { Dock = DockStyle.Bottom, Height = 45, BackColor = Color.FromArgb(8, 8, 10) };

            var btnConfirm = CreateCpButton(">> EXECUTE", 10, 8, Color.FromArgb(0, 255, 200));
            btnConfirm.Size = new Size(130, 30);
            btnConfirm.Click += (s, e) => { confirmed = true; dlg.Close(); };

            var btnCancel = CreateCpButton("[ CANCEL ]", 150, 8, Color.FromArgb(255, 0, 50));
            btnCancel.Size = new Size(100, 30);
            btnCancel.Click += (s, e) => { dlg.Close(); };

            var lblWarn = new Label
            {
                Text = report.DeleteCount > 0
                    ? $"!! {report.DeleteCount} apps will be PERMANENTLY DELETED"
                    : "All actions are reversible via backup/restore",
                Location = new Point(270, 13), AutoSize = true,
                ForeColor = report.DeleteCount > 0 ? Color.FromArgb(255, 0, 50) : Color.FromArgb(0, 200, 160),
                Font = new Font("Consolas", 9, FontStyle.Bold)
            };

            btnPanel.Controls.AddRange(new Control[] { btnConfirm, btnCancel, lblWarn });

            dlg.Controls.Add(output);
            dlg.Controls.Add(btnPanel);
            dlg.ShowDialog();

            return confirmed;
        }

        // =========================================================
        // INTEGRATED TERMINAL
        // =========================================================
        private void ShowTerminal()
        {
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // TERMINAL",
                Size = new Size(900, 550),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(5, 5, 8),
                Icon = IconGenerator.CreateCyberpunkIcon(32),
                AutoScroll = true
            };

            var terminal = new CpTerminal();
            terminal.OnCommand += cmd =>
            {
                // If a scan/disable command was run, refresh the main list
                if (cmd.Contains("--scan") || cmd.Contains("--disable") || cmd.Contains("--nuke") || cmd.Contains("--enable"))
                {
                    if (_codex != null)
                    {
                        _scannedItems = Scanner.ScanAll(_codex);
                        PopulateList(_scannedItems);
                    }
                }
            };

            dlg.Controls.Add(terminal);
            dlg.Shown += (s, e) => terminal.FocusInput();
            dlg.ShowDialog();
        }

        // =========================================================
        // STARTUP OPTIMIZER
        // =========================================================
        private void ShowStartupOptimizer()
        {
            var entries = StartupOptimizer.ScanStartup();
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // STARTUP OPTIMIZER",
                Size = new Size(800, 450), StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12), ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32), AutoScroll = true
            };

            var lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true,
                BackColor = Color.FromArgb(12, 12, 15), ForeColor = Color.FromArgb(180, 180, 180),
                Font = new Font("Consolas", 8), GridLines = false, BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("", 30); lv.Columns.Add("Impact", 65); lv.Columns.Add("Name", 180);
            lv.Columns.Add("Location", 100); lv.Columns.Add("Size", 70); lv.Columns.Add("Reason", 300);

            foreach (var e in entries)
            {
                var lvi = new ListViewItem { Tag = e };
                lvi.SubItems.Add(e.Impact);
                lvi.SubItems.Add(e.Name);
                lvi.SubItems.Add(e.Location);
                lvi.SubItems.Add($"{e.FileSizeKB}KB");
                lvi.SubItems.Add(e.Reason);
                lvi.ForeColor = e.Impact switch
                {
                    "HIGH" => Color.FromArgb(255, 0, 50),
                    "MEDIUM" => Color.FromArgb(255, 180, 0),
                    _ => Color.FromArgb(0, 200, 160)
                };
                lv.Items.Add(lvi);
            }

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(8, 8, 10) };
            var lblInfo = new Label
            {
                Text = $"// {entries.Count} STARTUP ITEMS — HIGH: {entries.Count(e => e.Impact == "HIGH")} | MED: {entries.Count(e => e.Impact == "MEDIUM")}",
                Location = new Point(10, 10), AutoSize = true,
                ForeColor = Color.FromArgb(0, 200, 255), Font = new Font("Consolas", 10, FontStyle.Bold)
            };
            var btnDisable = CreateCpButton(">> DISABLE CHECKED", 550, 5, Color.FromArgb(255, 180, 0));
            btnDisable.Size = new Size(180, 28);
            btnDisable.Click += (s, ev) =>
            {
                int done = 0;
                foreach (ListViewItem lvi in lv.CheckedItems)
                {
                    if (lvi.Tag is StartupEntry se)
                    {
                        var log = StartupOptimizer.DisableStartupEntry(se);
                        if (log.Success) done++;
                        AppendLog(log.Success ? $"[STARTUP] Disabled: {se.Name}" : $"[STARTUP] FAIL: {se.Name} - {log.Details}");
                    }
                }
                MessageBox.Show($"Disabled {done} startup items.", "DTSCO_HANDLER");
                dlg.Close();
            };
            topBar.Controls.AddRange(new Control[] { lblInfo, btnDisable });
            dlg.Controls.Add(lv); dlg.Controls.Add(topBar); dlg.ShowDialog();
        }

        // =========================================================
        // DISK CLEANER
        // =========================================================
        private void ShowDiskCleaner()
        {
            AppendLog("[DISK] Scanning reclaimable space...");
            var targets = DiskCleaner.Scan();
            long totalMB = targets.Sum(t => t.SizeMB);

            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // DISK CLEANER",
                Size = new Size(750, 450), StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12), ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32), AutoScroll = true
            };

            var lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true,
                BackColor = Color.FromArgb(12, 12, 15), ForeColor = Color.FromArgb(180, 180, 180),
                Font = new Font("Consolas", 8), GridLines = false, BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("", 30); lv.Columns.Add("Category", 75); lv.Columns.Add("Name", 200);
            lv.Columns.Add("Size", 80); lv.Columns.Add("Files", 70); lv.Columns.Add("Path", 270);

            foreach (var t in targets)
            {
                var lvi = new ListViewItem { Tag = t, Checked = true };
                lvi.SubItems.Add(t.Category);
                lvi.SubItems.Add(t.Name);
                lvi.SubItems.Add($"{t.SizeMB}MB");
                lvi.SubItems.Add(t.FileCount.ToString());
                lvi.SubItems.Add(t.Path);
                lvi.ForeColor = t.SizeMB > 500 ? Color.FromArgb(255, 0, 50) :
                                t.SizeMB > 100 ? Color.FromArgb(255, 180, 0) :
                                Color.FromArgb(0, 200, 160);
                lv.Items.Add(lvi);
            }

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(8, 8, 10) };
            var lblInfo = new Label
            {
                Text = $"// {targets.Count} TARGETS — {totalMB}MB RECLAIMABLE",
                Location = new Point(10, 10), AutoSize = true,
                ForeColor = Color.FromArgb(0, 255, 150), Font = new Font("Consolas", 10, FontStyle.Bold)
            };
            var btnClean = CreateCpButton(">> CLEAN CHECKED", 500, 5, Color.FromArgb(255, 0, 50));
            btnClean.Size = new Size(170, 28);
            btnClean.Click += (s, ev) =>
            {
                var confirm = MessageBox.Show($"Delete files from {lv.CheckedItems.Count} targets?",
                    "DTSCO_HANDLER", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes) return;

                long totalFreed = 0;
                foreach (ListViewItem lvi in lv.CheckedItems)
                {
                    if (lvi.Tag is CleanTarget ct)
                    {
                        var (deleted, failed, freedMB) = DiskCleaner.Clean(ct);
                        totalFreed += freedMB;
                        AppendLog($"[DISK] {ct.Name}: deleted={deleted} failed={failed} freed={freedMB}MB");
                    }
                }
                MessageBox.Show($"Freed {totalFreed}MB of disk space.", "DTSCO_HANDLER");
                dlg.Close();
            };
            topBar.Controls.AddRange(new Control[] { lblInfo, btnClean });
            dlg.Controls.Add(lv); dlg.Controls.Add(topBar); dlg.ShowDialog();
        }

        // =========================================================
        // PRIVACY HARDENER
        // =========================================================
        private void ShowPrivacyHardener()
        {
            var tweaks = PrivacyHardener.ScanAll();
            var hardened = tweaks.Count(t => t.IsHardened);

            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // PRIVACY HARDENER",
                Size = new Size(800, 500), StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12), ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32), AutoScroll = true
            };

            var lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true,
                BackColor = Color.FromArgb(12, 12, 15), ForeColor = Color.FromArgb(180, 180, 180),
                Font = new Font("Consolas", 8), GridLines = false, BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("", 30); lv.Columns.Add("Status", 80); lv.Columns.Add("Category", 80);
            lv.Columns.Add("Name", 180); lv.Columns.Add("Description", 380);

            foreach (var t in tweaks)
            {
                var lvi = new ListViewItem { Tag = t };
                lvi.SubItems.Add(t.IsHardened ? "HARDENED" : "EXPOSED");
                lvi.SubItems.Add(t.Category);
                lvi.SubItems.Add(t.Name);
                lvi.SubItems.Add(t.Description);
                lvi.ForeColor = t.IsHardened
                    ? Color.FromArgb(0, 200, 160)
                    : Color.FromArgb(255, 0, 80);
                if (!t.IsHardened) lvi.Checked = true; // Auto-check exposed ones
                lv.Items.Add(lvi);
            }

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(8, 8, 10) };
            var lblInfo = new Label
            {
                Text = $"// {tweaks.Count} TWEAKS — HARDENED: {hardened} | EXPOSED: {tweaks.Count - hardened}",
                Location = new Point(10, 10), AutoSize = true,
                ForeColor = Color.FromArgb(255, 0, 200), Font = new Font("Consolas", 10, FontStyle.Bold)
            };
            var btnHarden = CreateCpButton(">> HARDEN CHECKED", 450, 5, Color.FromArgb(0, 255, 200));
            btnHarden.Size = new Size(170, 28);
            btnHarden.Click += (s, ev) =>
            {
                int done = 0;
                foreach (ListViewItem lvi in lv.CheckedItems)
                {
                    if (lvi.Tag is PrivacyTweak pt && !pt.IsHardened)
                    {
                        if (PrivacyHardener.ApplyTweak(pt)) done++;
                        AppendLog($"[PRIVACY] Applied: {pt.Name}");
                    }
                }
                MessageBox.Show($"Applied {done} privacy tweaks.", "DTSCO_HANDLER");
                dlg.Close();
            };
            var btnRevert = CreateCpButton(">> REVERT CHECKED", 630, 5, Color.FromArgb(255, 100, 0));
            btnRevert.Size = new Size(150, 28);
            btnRevert.Click += (s, ev) =>
            {
                int done = 0;
                foreach (ListViewItem lvi in lv.CheckedItems)
                {
                    if (lvi.Tag is PrivacyTweak pt && pt.IsHardened)
                    {
                        if (PrivacyHardener.RevertTweak(pt)) done++;
                        AppendLog($"[PRIVACY] Reverted: {pt.Name}");
                    }
                }
                MessageBox.Show($"Reverted {done} tweaks to defaults.", "DTSCO_HANDLER");
                dlg.Close();
            };
            topBar.Controls.AddRange(new Control[] { lblInfo, btnHarden, btnRevert });
            dlg.Controls.Add(lv); dlg.Controls.Add(topBar); dlg.ShowDialog();
        }

        // =========================================================
        // HOSTS BLOCKER
        // =========================================================
        private void BtnHostsBlock_Click(object? sender, EventArgs e)
        {
            var blocked = HostsBlocker.GetBlockedDomains();

            var result = MessageBox.Show(
                $"HOSTS FILE BLOCKER\n\n" +
                $"Currently blocking: {blocked.Count} domains\n" +
                $"Available to block: {HostsBlocker.TelemetryDomains.Length} known telemetry domains\n\n" +
                "This adds 0.0.0.0 entries to your Windows hosts file,\n" +
                "blocking telemetry at the DNS level.\n\n" +
                "Block all telemetry domains?",
                "DTSCO_HANDLER // HOSTS BLOCKER",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                try
                {
                    var (added, skipped) = HostsBlocker.BlockAllTelemetry();
                    AppendLog($"[HOSTS] Blocked {added} domains ({skipped} already blocked). DNS flushed.");
                    MessageBox.Show($"Blocked {added} new domains.\n{skipped} were already blocked.\nDNS cache flushed.",
                        "DTSCO_HANDLER");
                }
                catch (Exception ex)
                {
                    AppendLog($"[HOSTS ERROR] {ex.Message}");
                    MessageBox.Show($"Failed: {ex.Message}\n\nMake sure DTSCO is running as admin.",
                        "DTSCO_HANDLER", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else if (result == DialogResult.No && blocked.Count > 0)
            {
                var unblock = MessageBox.Show(
                    $"Remove all {blocked.Count} DTSCO blocks from hosts file?",
                    "DTSCO_HANDLER", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                if (unblock == DialogResult.Yes)
                {
                    try
                    {
                        var removed = HostsBlocker.UnblockAll();
                        AppendLog($"[HOSTS] Removed {removed} domain blocks. DNS flushed.");
                    }
                    catch (Exception ex)
                    {
                        AppendLog($"[HOSTS ERROR] {ex.Message}");
                    }
                }
            }
        }

        // =========================================================
        // DEEP SCAN (LiveScanner V2)
        // =========================================================
        private void RunDeepScan()
        {
            if (_codex == null) { AppendLog("Run a normal scan first to load codex."); return; }

            AppendLog("[DEEP SCAN] Running heuristic analysis...");
            var scored = LiveScannerV2.FullScan(_codex);

            if (scored.Count == 0)
            {
                AppendLog("[DEEP SCAN] No suspicious new items found.");
                MessageBox.Show("Clean — no suspicious new items detected.", "DTSCO_HANDLER // DEEP SCAN");
                return;
            }

            AppendLog($"[DEEP SCAN] Found {scored.Count} suspicious items.");

            // Show results in a CP-styled dialog
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // DEEP SCAN RESULTS",
                Size = new Size(1000, 500),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32),
                AutoScroll = true
            };

            var lv = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                CheckBoxes = true,
                BackColor = Color.FromArgb(12, 12, 15),
                ForeColor = Color.FromArgb(180, 180, 180),
                Font = new Font("Consolas", 8),
                GridLines = false,
                BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("", 30);
            lv.Columns.Add("Score", 50);
            lv.Columns.Add("Category", 65);
            lv.Columns.Add("Type", 60);
            lv.Columns.Add("Name", 180);
            lv.Columns.Add("Sig", 70);
            lv.Columns.Add("Net", 40);
            lv.Columns.Add("Path", 200);
            lv.Columns.Add("Breakdown", 280);

            foreach (var item in scored.OrderByDescending(i => i.Score))
            {
                var lvi = new ListViewItem { Tag = item };
                lvi.SubItems.Add(item.Score.ToString());
                lvi.SubItems.Add(item.SuggestedCategory);
                lvi.SubItems.Add(item.Type);
                lvi.SubItems.Add(item.Name);
                lvi.SubItems.Add(item.SignatureStatus);
                lvi.SubItems.Add(item.HasNetworkActivity ? "YES" : "—");
                lvi.SubItems.Add(item.Type == "task" ? item.TaskFrequency : item.PathClassification);
                lvi.SubItems.Add(item.ScoreBreakdown);

                // Color by score
                if (item.Score >= 80)
                    lvi.ForeColor = Color.FromArgb(255, 0, 50);
                else if (item.Score >= 60)
                    lvi.ForeColor = Color.FromArgb(255, 180, 0);
                else
                    lvi.ForeColor = Color.FromArgb(200, 200, 200);

                // Auto-check high scores
                if (item.Score >= 60) lvi.Checked = true;

                lv.Items.Add(lvi);
            }

            var topBar = new Panel
            {
                Dock = DockStyle.Top, Height = 45,
                BackColor = Color.FromArgb(8, 8, 10)
            };

            var lblInfo = new Label
            {
                Text = $"// {scored.Count} SUSPICIOUS ITEMS — BLOAT: {scored.Count(s => s.SuggestedCategory == "BLOAT")} | GREY: {scored.Count(s => s.SuggestedCategory == "GREY")}",
                Location = new Point(10, 5), AutoSize = true,
                ForeColor = Color.FromArgb(255, 0, 100),
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };

            var btnAddToCodex = CreateCpButton(">> ADD CHECKED TO CODEX", 10, 25, Color.FromArgb(0, 255, 200));
            btnAddToCodex.Size = new Size(220, 28);
            btnAddToCodex.Click += (s, e) =>
            {
                var toAdd = new List<LiveScanner.DiscoveredItem>();
                foreach (ListViewItem lvi in lv.CheckedItems)
                {
                    if (lvi.Tag is ScoredItem si)
                    {
                        toAdd.Add(new LiveScanner.DiscoveredItem
                        {
                            Type = si.Type,
                            Name = si.Name,
                            Description = $"[DEEP SCAN score:{si.Score}] {si.DisplayName} — {si.ScoreBreakdown}",
                            Path = si.TaskPath
                        });
                    }
                }

                if (toAdd.Count == 0) return;

                CodexLoader.AppendItems(_codexPath, toAdd);
                AppendLog($"[DEEP SCAN] Added {toAdd.Count} items to codex.");
                MessageBox.Show($"Added {toAdd.Count} items to codex. Re-scan to see them.", "DTSCO_HANDLER");
                dlg.Close();
            };

            // Fix: place button below label properly
            lblInfo.Location = new Point(10, 3);
            btnAddToCodex.Location = new Point(600, 8);

            topBar.Controls.AddRange(new Control[] { lblInfo, btnAddToCodex });

            dlg.Controls.Add(lv);
            dlg.Controls.Add(topBar);
            dlg.ShowDialog();
        }

        // =========================================================
        // NETWORK MONITOR
        // =========================================================
        private void ShowNetMonitor()
        {
            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // NETWORK MONITOR",
                Size = new Size(950, 550),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32)
            };

            var lv = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                BackColor = Color.FromArgb(12, 12, 15),
                ForeColor = Color.FromArgb(180, 180, 180),
                Font = new Font("Consolas", 8),
                GridLines = false,
                BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("Status", 50);
            lv.Columns.Add("Process", 130);
            lv.Columns.Add("PID", 55);
            lv.Columns.Add("Protocol", 55);
            lv.Columns.Add("Remote Address", 200);
            lv.Columns.Add("State", 90);
            lv.Columns.Add("Reason", 320);

            var topBar = new Panel
            {
                Dock = DockStyle.Top, Height = 40,
                BackColor = Color.FromArgb(8, 8, 10)
            };

            var lblTitle = new Label
            {
                Text = "// ACTIVE CONNECTIONS",
                Location = new Point(10, 10), AutoSize = true,
                ForeColor = Color.FromArgb(255, 0, 100),
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };

            var lblStats = new Label
            {
                Text = "", Location = new Point(280, 12), AutoSize = true,
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 9)
            };

            var btnRefresh = CreateCpButton(">> REFRESH", 700, 5, Color.FromArgb(0, 255, 200));
            btnRefresh.Size = new Size(110, 28);

            var chkSuspicious = new CheckBox
            {
                Text = "SUSPICIOUS ONLY", Location = new Point(550, 10),
                AutoSize = true, ForeColor = Color.FromArgb(255, 100, 0),
                Font = new Font("Consolas", 8, FontStyle.Bold),
                Checked = false
            };

            Action refresh = () =>
            {
                lv.Items.Clear();
                var connections = NetMonitor.ScanConnections();
                var display = chkSuspicious.Checked
                    ? NetMonitor.GetSuspiciousOnly(connections)
                    : NetMonitor.GetAllOutbound(connections);

                var suspicious = connections.Count(c => c.IsSuspicious);
                lblStats.Text = $"Total: {connections.Count} | Outbound: {display.Count} | Suspicious: {suspicious}";

                foreach (var conn in display)
                {
                    var lvi = new ListViewItem(conn.IsSuspicious ? "!!" : "OK");
                    lvi.SubItems.Add(conn.ProcessName);
                    lvi.SubItems.Add(conn.ProcessId.ToString());
                    lvi.SubItems.Add(conn.Protocol);
                    lvi.SubItems.Add(conn.RemoteAddress);
                    lvi.SubItems.Add(conn.State);
                    lvi.SubItems.Add(conn.Reason);

                    lvi.ForeColor = conn.IsSuspicious
                        ? Color.FromArgb(255, 50, 50)
                        : Color.FromArgb(0, 200, 160);

                    lv.Items.Add(lvi);
                }
            };

            btnRefresh.Click += (s, e) => refresh();
            chkSuspicious.CheckedChanged += (s, e) => refresh();

            topBar.Controls.AddRange(new Control[] { lblTitle, lblStats, btnRefresh, chkSuspicious });

            dlg.Controls.Add(lv);
            dlg.Controls.Add(topBar);

            // Initial scan
            refresh();
            dlg.ShowDialog();
        }

        // =========================================================
        // LOG DASHBOARD
        // =========================================================
        private void ShowLogDashboard()
        {
            var logFiles = ActionEngine.GetLogFiles();
            if (logFiles.Count == 0)
            {
                MessageBox.Show("No logs found yet.", "DTSCO_HANDLER");
                return;
            }

            var dlg = new Form
            {
                Text = "DTSCO_HANDLER // LOG DASHBOARD",
                Size = new Size(800, 500),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                Icon = IconGenerator.CreateCyberpunkIcon(32)
            };

            var logList = new ListBox
            {
                Dock = DockStyle.Left, Width = 180,
                BackColor = Color.FromArgb(15, 15, 18),
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None
            };
            foreach (var f in logFiles)
                logList.Items.Add(Path.GetFileName(f));

            var logContent = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                BackColor = Color.FromArgb(5, 5, 8),
                ForeColor = Color.FromArgb(0, 200, 0),
                Font = new Font("Consolas", 8),
                BorderStyle = BorderStyle.None,
                WordWrap = false
            };

            // Stats panel at top
            var statsLabel = new Label
            {
                Dock = DockStyle.Top, Height = 30,
                Text = $"// {logFiles.Count} LOG FILES",
                ForeColor = Color.FromArgb(255, 0, 100),
                Font = new Font("Consolas", 10, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0),
                BackColor = Color.FromArgb(8, 8, 10)
            };

            logList.SelectedIndexChanged += (s, ev) =>
            {
                if (logList.SelectedIndex < 0) return;
                var file = logFiles[logList.SelectedIndex];
                try
                {
                    var content = File.ReadAllText(file);
                    logContent.Text = content;

                    // Count stats
                    var lines = content.Split('\n');
                    var successes = lines.Count(l => l.Contains("Success=True"));
                    var failures = lines.Count(l => l.Contains("Success=False"));
                    statsLabel.Text = $"// {Path.GetFileName(file)} | {lines.Length} entries | {successes} OK | {failures} FAILED";
                }
                catch (Exception ex)
                {
                    logContent.Text = $"Error reading log: {ex.Message}";
                }
            };

            // Auto-select first log
            if (logList.Items.Count > 0) logList.SelectedIndex = 0;

            dlg.Controls.Add(logContent);
            dlg.Controls.Add(logList);
            dlg.Controls.Add(statsLabel);
            dlg.ShowDialog();
        }

        private void AppendLog(string msg)
        {
            _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
        }

        // =========================================================
        // GAUGE UPDATES
        // =========================================================
        private void UpdateGauges(object? sender, EventArgs e)
        {
            // System metrics
            if (_barCpu.Visible) _barCpu.Value = _metrics.GetCpuUsage();
            if (_barRam.Visible) _barRam.Value = _metrics.GetRamUsage();
            if (_barDisk.Visible) _barDisk.Value = _metrics.GetDiskUsage();
            if (_barNet.Visible && DateTime.Now.Second % 5 == 0)
                _barNet.Value = _metrics.GetNetworkOutKBps();

            // DTSCO status
            if (_barBloat.Visible && _scannedItems.Count > 0)
            {
                var bloatDisabled = _scannedItems.Count(i => i.Category == ItemCategory.BLOAT &&
                    (i.Status == ItemStatus.Disabled || i.Status == ItemStatus.NotFound));
                var bloatTotal = Math.Max(1, _scannedItems.Count(i => i.Category == ItemCategory.BLOAT));
                _barBloat.MaxValue = bloatTotal;
                _barBloat.Value = bloatDisabled;
                _barBloat.Unit = $"/{bloatTotal}";
            }

            _barEnforcer.ToggleState = _enforcer.IsRunning;
            _barAutoScan.ToggleState = _autoScanTimer != null && _autoScanTimer.Enabled;
            _barFirewall.ToggleState = _scannedItems.Any(i => i.Type == "firewall" && i.Status == ItemStatus.Disabled);

            // Update guard
            var ugBar = _dashPanel.Controls.Find("barUpdateGuard", false);
            if (ugBar.Length > 0 && ugBar[0] is CpStatusBar ug)
            {
                var policy = Enforcer.LoadPolicy();
                ug.ToggleState = policy.Rules.Count > 0;
            }

            // Hosts blocker
            var hbBar = _dashPanel.Controls.Find("barHostsBlk", false);
            if (hbBar.Length > 0 && hbBar[0] is CpStatusBar hb)
                hb.ToggleState = HostsBlocker.GetBlockedDomains().Count > 0;

            // Process count (update every 5 sec to save CPU)
            if (DateTime.Now.Second % 5 == 0)
            {
                var pcBar = _dashPanel.Controls.Find("barProcs", false);
                if (pcBar.Length > 0 && pcBar[0] is CpStatusBar pc)
                {
                    pc.Value = System.Diagnostics.Process.GetProcesses().Length;
                    pc.Unit = "";
                }

                var pfBar = _dashPanel.Controls.Find("barPageFaults", false);
                if (pfBar.Length > 0 && pfBar[0] is CpStatusBar pf)
                {
                    var diag = SystemDiagnostics.GetPageFaultRate();
                    float.TryParse(diag.Value.Replace("/sec", ""), out float rate);
                    pf.Value = rate;
                }

                var dqBar = _dashPanel.Controls.Find("barDiskQ", false);
                if (dqBar.Length > 0 && dqBar[0] is CpStatusBar dq)
                {
                    var diag = SystemDiagnostics.GetDiskQueueLength();
                    float.TryParse(diag.Value, out float q);
                    dq.Value = q;
                }
            }

            // Ping (update every 10 sec)
            if (DateTime.Now.Second % 10 == 0)
            {
                var pBar = _dashPanel.Controls.Find("barPing", false);
                if (pBar.Length > 0 && pBar[0] is CpStatusBar pg)
                {
                    var diag = SystemDiagnostics.GetPingHealth();
                    pg.ToggleState = diag.Status == "OK";
                }
            }
        }

        private void ApplyGaugeVisibility()
        {
            _barCpu.Visible = _settings.GaugeVisibility.GetValueOrDefault("CPU", true);
            _barRam.Visible = _settings.GaugeVisibility.GetValueOrDefault("RAM", true);
            _barDisk.Visible = _settings.GaugeVisibility.GetValueOrDefault("DISK", true);
            _barNet.Visible = _settings.GaugeVisibility.GetValueOrDefault("NET", true);
            _barBloat.Visible = _settings.GaugeVisibility.GetValueOrDefault("BLOAT", true);
            _barEnforcer.Visible = _settings.GaugeVisibility.GetValueOrDefault("ENFORCER", true);
            _barAutoScan.Visible = _settings.GaugeVisibility.GetValueOrDefault("LED_AUTOSCAN", true);
            _barFirewall.Visible = _settings.GaugeVisibility.GetValueOrDefault("LED_FIREWALL", true);

            // Restack visible bars
            int y = 28;
            var bars = new Control[] { _barCpu, _barRam, _barDisk, _barNet };
            foreach (var bar in bars)
            {
                if (!bar.Visible) continue;
                bar.Location = new Point(5, y);
                y += 26;
            }
            y += 6;
            // Separator label
            var sep = _dashPanel.Controls.Find("sep1", false);
            if (sep.Length > 0)
            {
                sep[0].Location = new Point(5, y);
                y += 20;
            }
            var barUG = _dashPanel.Controls.Find("barUpdateGuard", false);
            var statusBars = new List<Control> { _barBloat, _barEnforcer, _barAutoScan, _barFirewall };
            if (barUG.Length > 0) statusBars.Add(barUG[0]);
            foreach (var bar in statusBars)
            {
                if (!bar.Visible) continue;
                bar.Location = new Point(5, y);
                y += 26;
            }
        }
    }
}
