using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DSTCO
{
    public static class HelpManual
    {
        public static void Show()
        {
            var form = new Form
            {
                Text = "DTSCO_HANDLER — COMMAND MANUAL",
                Size = new Size(900, 700),
                StartPosition = FormStartPosition.CenterScreen,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(200, 200, 200),
                AutoScroll = false
            };

            var rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(10, 10, 12),
                ForeColor = Color.FromArgb(0, 200, 0),
                Font = new Font("Consolas", 9.5f),
                BorderStyle = BorderStyle.None,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false
            };

            // Search bar
            var searchPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 35,
                BackColor = Color.FromArgb(15, 15, 18)
            };

            var searchLabel = new Label
            {
                Text = "SEARCH:",
                Location = new Point(10, 8),
                AutoSize = true,
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };

            var searchBox = new TextBox
            {
                Location = new Point(85, 6),
                Width = 300,
                BackColor = Color.FromArgb(20, 20, 24),
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var searchBtn = new Button
            {
                Text = "FIND",
                Location = new Point(395, 5),
                Size = new Size(60, 25),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 30, 25),
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 9, FontStyle.Bold)
            };
            searchBtn.FlatAppearance.BorderColor = Color.FromArgb(0, 255, 200);

            int lastSearchPos = 0;
            searchBtn.Click += (s, e) =>
            {
                var term = searchBox.Text.Trim();
                if (string.IsNullOrEmpty(term)) return;
                int pos = rtb.Find(term, lastSearchPos, RichTextBoxFinds.None);
                if (pos >= 0)
                {
                    rtb.SelectionStart = pos;
                    rtb.SelectionLength = term.Length;
                    rtb.SelectionBackColor = Color.FromArgb(255, 255, 0);
                    rtb.SelectionColor = Color.Black;
                    rtb.ScrollToCaret();
                    lastSearchPos = pos + term.Length;
                }
                else
                {
                    lastSearchPos = 0;
                    MessageBox.Show("No more matches.", "Search");
                }
            };

            searchBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; searchBtn.PerformClick(); }
                if (e.KeyCode == Keys.Escape) { lastSearchPos = 0; }
            };

            searchPanel.Controls.AddRange(new Control[] { searchLabel, searchBox, searchBtn });
            form.Controls.Add(rtb);
            form.Controls.Add(searchPanel);

            // Build manual content
            BuildManual(rtb);

            rtb.SelectionStart = 0;
            rtb.ScrollToCaret();
            form.Show();
        }

        private static void A(RichTextBox r, string text, Color color, bool bold = false)
        {
            r.SelectionStart = r.TextLength;
            r.SelectionLength = 0;
            r.SelectionColor = color;
            r.SelectionFont = new Font("Consolas", bold ? 11f : 9.5f, bold ? FontStyle.Bold : FontStyle.Regular);
            r.AppendText(text);
        }

        private static void Title(RichTextBox r, string text)
        {
            A(r, "\n", Color.White);
            A(r, $"{'═',0}{new string('═', 70)}\n", Color.FromArgb(0, 255, 200));
            A(r, $"  {text}\n", Color.FromArgb(0, 255, 200), true);
            A(r, $"{new string('═', 70)}\n\n", Color.FromArgb(0, 255, 200));
        }

        private static void Section(RichTextBox r, string text)
        {
            A(r, $"\n  // {text}\n", Color.FromArgb(255, 0, 100), true);
            A(r, $"  {new string('─', 50)}\n", Color.FromArgb(50, 50, 50));
        }

        private static void Cmd(RichTextBox r, string cmd, string desc)
        {
            A(r, $"    {cmd,-30}", Color.FromArgb(0, 255, 200));
            A(r, $"{desc}\n", Color.FromArgb(150, 150, 150));
        }

        private static void Ex(RichTextBox r, string label, string command, string explanation)
        {
            A(r, $"    {label}: ", Color.FromArgb(255, 180, 0));
            A(r, $"{command}\n", Color.White);
            if (!string.IsNullOrEmpty(explanation))
                A(r, $"      → {explanation}\n", Color.FromArgb(100, 100, 100));
        }

        private static void Note(RichTextBox r, string text)
        {
            A(r, $"    ⚠ {text}\n", Color.FromArgb(255, 80, 80));
        }

        private static void Info(RichTextBox r, string text)
        {
            A(r, $"    {text}\n", Color.FromArgb(120, 120, 120));
        }

        private static void BuildManual(RichTextBox r)
        {
            // =====================================================
            // HEADER
            // =====================================================
            A(r, @"
   +===========================================================+
   |                                                           |
   |   DDDD   TTTTT  SSSS   CCC    OOO                        |
   |   D   D    T   S      C   C  O   O                       |
   |   D   D    T    SSS   C      O   O                       |
   |   D   D    T       S  C   C  O   O                       |
   |   DDDD     T   SSSS    CCC    OOO                        |
   |                                                           |
   |       DTSCO_HANDLER v2.0 -- COMMAND MANUAL                |
   |       Windows System Sovereignty Engine                   |
   |                                                           |
   +===========================================================+

", Color.FromArgb(0, 255, 200));

            A(r, "  Welcome to DTSCO_HANDLER.\n", Color.White, true);
            A(r, "  This manual covers every command, every switch, and gives you\n", Color.FromArgb(150, 150, 150));
            A(r, "  examples from absolute beginner to full system sovereignty.\n\n", Color.FromArgb(150, 150, 150));
            A(r, "  Use the SEARCH bar above to find any command or keyword.\n", Color.FromArgb(100, 100, 100));
            A(r, "  Commands work in the built-in TERMINAL or from your system CLI.\n\n", Color.FromArgb(100, 100, 100));

            // =====================================================
            // PART 1: QUICK REFERENCE (all commands listed)
            // =====================================================
            Title(r, "PART 1 — QUICK REFERENCE (ALL COMMANDS)");

            Section(r, "SCANNING");
            Cmd(r, "--scan", "Full system scan against codex database");
            Cmd(r, "--deep-scan", "Heuristic scan for unknown suspicious items");
            Cmd(r, "--status", "Quick system status summary");
            Cmd(r, "--list [filter]", "List items (bloat|grey|active|disabled|all)");
            Cmd(r, "--diagnostics", "Full system diagnostics report");

            Section(r, "ACTIONS");
            Cmd(r, "--disable <name>", "Disable a service, task, app, or firewall rule");
            Cmd(r, "--enable <name>", "Re-enable a previously disabled item");
            Cmd(r, "--nuke-bloat", "Disable ALL active bloat items at once");
            Cmd(r, "--kill <process>", "Kill a running process by name");
            Cmd(r, "--restart-explorer", "Restart explorer.exe (applies taskbar changes)");
            Cmd(r, "--enforce", "Run one enforcement pass (re-disable drifted items)");

            Section(r, "NETWORK");
            Cmd(r, "--net-monitor", "Scan active network connections");
            Cmd(r, "--hosts-block", "Block 50+ telemetry domains in hosts file");
            Cmd(r, "--hosts-unblock", "Remove all DSTCO blocks from hosts file");
            Cmd(r, "--hosts-status", "Show currently blocked domains");

            Section(r, "TOOLS");
            Cmd(r, "--startup-scan", "Analyze startup items and their boot impact");
            Cmd(r, "--disk-scan", "Scan for reclaimable disk space");
            Cmd(r, "--disk-clean", "Clean all temp files, caches, and logs");
            Cmd(r, "--privacy-scan", "Check 19 privacy settings");
            Cmd(r, "--privacy-harden", "Apply all privacy hardening tweaks");

            Section(r, "DEPENDENCIES");
            Cmd(r, "--deps <service>", "Show full dependency tree for a service");
            Cmd(r, "--deps-check <service>", "Check if it's safe to disable a service");

            Section(r, "SOVEREIGNTY ENGINE");
            Cmd(r, "--sovereignty", "Full sovereignty pass (GPO + DISM + hive debloat)");
            Cmd(r, "--gpo-apply [preset]", "Apply all GPOs or a specific preset");
            Cmd(r, "--gpo-status", "Show GPO enforcement status");
            Cmd(r, "--gpo-remove <preset>", "Remove a specific GPO preset");
            Cmd(r, "--dism-list", "List provisioned AppX packages in Windows image");
            Cmd(r, "--dism-remove <name>", "Remove a provisioned package via DISM");
            Cmd(r, "--ti-run <cmd> [args]", "Run any command as TrustedInstaller");
            Cmd(r, "--take-ownership <path>", "Take ownership of a protected file or folder");
            Cmd(r, "--debloat-default", "Debloat the default user profile registry hive");

            Section(r, "AI INTERFACE");
            Cmd(r, "--ai-start", "Start AI command relay (foreground watcher)");
            Cmd(r, "--ai-stop", "Stop AI interface");
            Cmd(r, "--ai-status", "Check AI interface status and auth token");
            Cmd(r, "--ai-token", "Print the auth token for AI agents");

            Section(r, "CONFIG");
            Cmd(r, "--enforce", "Run one enforcement pass");
            Cmd(r, "--export <path>", "Export current config to .dtsco.json file");
            Cmd(r, "--import <path>", "Import config from .dtsco.json file");
            Cmd(r, "--codex-update <url>", "Fetch and update codex from a remote URL");

            Section(r, "TERMINAL BUILT-INS");
            Cmd(r, "clear", "Clear the terminal screen");
            Cmd(r, "history", "Show command history");
            Cmd(r, "<command> --help", "Show detailed help for any command");

            // =====================================================
            // PART 2: DETAILED REFERENCE (expanded switches)
            // =====================================================
            Title(r, "PART 2 — DETAILED REFERENCE (ALL SWITCHES)");

            // --scan
            Section(r, "--scan");
            Info(r, "Loads the codex, scans all services, scheduled tasks, registry keys,");
            Info(r, "AppX packages, startup items, and firewall rules on your system.");
            Info(r, "Compares current state against the codex database.");
            Info(r, "Also runs drift detection (items that Windows re-enabled).");
            A(r, "\n", Color.White);
            Info(r, "No switches. Scans everything.");
            A(r, "\n", Color.White);
            Info(r, "OUTPUT FORMAT:");
            Info(r, "  SCAN_COMPLETE");
            Info(r, "  TOTAL=<n>           Total items in codex");
            Info(r, "  BLOAT_ACTIVE=<n>    Bloat items still running/enabled");
            Info(r, "  GREY_ACTIVE=<n>     Grey items still running/enabled");
            Info(r, "  DISABLED=<n>        Items successfully disabled");
            Info(r, "  DRIFT_DETECTED=<n>  Items Windows re-enabled");
            Info(r, "  ITEM|type|name|category|status|description  (per item)");
            A(r, "\n", Color.White);

            // --deep-scan
            Section(r, "--deep-scan");
            Info(r, "Runs heuristic analysis on items NOT in the codex.");
            Info(r, "Checks: binary path, digital signature, network activity,");
            Info(r, "file creation date, scheduled frequency → generates score 0-100.");
            A(r, "\n", Color.White);
            Info(r, "No switches. Scans everything unknown.");
            A(r, "\n", Color.White);
            Info(r, "SCORING:");
            Info(r, "  Score >= 80   →  Categorized as BLOAT");
            Info(r, "  Score 40-79   →  Categorized as GREY");
            Info(r, "  Score < 40    →  Ignored (probably safe)");
            A(r, "\n", Color.White);
            Info(r, "OUTPUT FORMAT:");
            Info(r, "  SCORED|score|category|type|name|signature|net=bool|breakdown");
            A(r, "\n", Color.White);

            // --status
            Section(r, "--status");
            Info(r, "Quick summary without listing every item.");
            Info(r, "Shows: codex version, item counts, enforcement rules, drift count.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --list
            Section(r, "--list [filter]");
            Info(r, "Lists items from the codex. Optional filter:");
            A(r, "\n", Color.White);
            Info(r, "FILTERS:");
            Info(r, "  bloat      Only show BLOAT category items");
            Info(r, "  grey       Only show GREY category items");
            Info(r, "  active     Only show items currently running/enabled/installed");
            Info(r, "  disabled   Only show items that are disabled/not found");
            Info(r, "  all        Show everything (default if no filter)");
            A(r, "\n", Color.White);

            // --diagnostics
            Section(r, "--diagnostics");
            Info(r, "Runs a full system health check. Tests:");
            Info(r, "  - CPU, RAM, disk usage");
            Info(r, "  - Windows Update status");
            Info(r, "  - Defender status");
            Info(r, "  - Network connectivity");
            Info(r, "  - Registry integrity");
            Info(r, "  - Service health");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --disable
            Section(r, "--disable <name>");
            Info(r, "Disables a single item by its exact name.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <name>     The exact name of the service, task path, app name,");
            Info(r, "             or firewall rule to disable.");
            A(r, "\n", Color.White);
            Info(r, "BEHAVIOR BY TYPE:");
            Info(r, "  service    → Stops the service, sets start type to Disabled");
            Info(r, "  task       → Disables via schtasks, falls back to PowerShell,");
            Info(r, "               then tries registry ownership if TI-protected");
            Info(r, "  appx       → Kills associated processes, removes for all users,");
            Info(r, "               removes provisioned package to prevent reinstall");
            Info(r, "  registry   → Sets the codex-defined disable value");
            Info(r, "  firewall   → Changes rule action to Block");
            A(r, "\n", Color.White);
            Info(r, "Always creates a backup before making changes.");
            Info(r, "Adds an enforcement rule so the item stays disabled.");
            A(r, "\n", Color.White);

            // --enable
            Section(r, "--enable <name>");
            Info(r, "Re-enables a previously disabled item.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <name>     The name of the item to re-enable.");
            A(r, "\n", Color.White);
            Info(r, "Tries service restore first (demand start), then task restore.");
            Info(r, "Removes the enforcement rule for that item.");
            A(r, "\n", Color.White);

            // --nuke-bloat
            Section(r, "--nuke-bloat");
            Info(r, "The big red button. Disables ALL active BLOAT items.");
            A(r, "\n", Color.White);
            Info(r, "WHAT IT DOES:");
            Info(r, "  1. Scans system for all active bloat");
            Info(r, "  2. Creates a backup of current state");
            Info(r, "  3. Runs dry-run preview (GUI) or action chain (CLI)");
            Info(r, "  4. Kills processes before removing apps");
            Info(r, "  5. Disables services, tasks, registry keys");
            Info(r, "  6. Removes AppX packages (user + provisioned)");
            Info(r, "  7. Blocks firewall rules");
            Info(r, "  8. Restarts explorer if taskbar items changed");
            Info(r, "  9. Adds enforcement rules for all disabled items");
            Info(r, "  10. Applies GPO persistence (sovereignty)");
            A(r, "\n", Color.White);
            Note(r, "This is destructive. A backup is always created first.");
            Note(r, "CORE items are protected and will not be nuked.");
            A(r, "\n", Color.White);

            // --kill
            Section(r, "--kill <process>");
            Info(r, "Kills all instances of a process by name.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <process>  Process name without .exe extension");
            A(r, "\n", Color.White);

            // --restart-explorer
            Section(r, "--restart-explorer");
            Info(r, "Kills explorer.exe and restarts it.");
            Info(r, "Required after changing taskbar settings (Widgets, Copilot, etc.).");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --enforce
            Section(r, "--enforce");
            Info(r, "Runs one enforcement pass. Checks all enforcement rules");
            Info(r, "and re-disables anything Windows turned back on.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --net-monitor
            Section(r, "--net-monitor");
            Info(r, "Scans all active TCP/UDP connections via netstat.");
            Info(r, "Cross-references with known telemetry process names.");
            Info(r, "Flags suspicious connections (telemetry phoning home).");
            A(r, "\n", Color.White);
            Info(r, "OUTPUT:");
            Info(r, "  SUSPICIOUS|processname|pid=N|address|state|reason");
            A(r, "\n", Color.White);

            // --hosts-block
            Section(r, "--hosts-block");
            Info(r, "Adds 50+ known Microsoft telemetry domains to the Windows");
            Info(r, "hosts file, pointing them to 0.0.0.0 (DNS-level block).");
            Info(r, "Automatically flushes DNS cache after changes.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --hosts-unblock
            Section(r, "--hosts-unblock");
            Info(r, "Removes all DSTCO-added entries from the hosts file.");
            Info(r, "Only removes lines marked with the DSTCO comment tag.");
            Info(r, "Flushes DNS cache after changes.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --hosts-status
            Section(r, "--hosts-status");
            Info(r, "Shows which telemetry domains are currently blocked.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --startup-scan
            Section(r, "--startup-scan");
            Info(r, "Scans registry startup locations for auto-start programs.");
            Info(r, "Reports impact level (HIGH/MEDIUM/LOW) based on file size,");
            Info(r, "known bloat patterns, and resource usage.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --disk-scan
            Section(r, "--disk-scan");
            Info(r, "Scans common temp/cache/log directories for reclaimable space.");
            Info(r, "Shows: category, name, size in MB, file count, path.");
            Info(r, "Does NOT delete anything — use --disk-clean for that.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --disk-clean
            Section(r, "--disk-clean");
            Info(r, "Deletes all reclaimable files found by disk scan.");
            Info(r, "Targets: Windows Temp, User Temp, Prefetch, Thumbnails,");
            Info(r, "browser caches, Windows Update cache, error reports.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --privacy-scan
            Section(r, "--privacy-scan");
            Info(r, "Checks 19 privacy settings across multiple categories:");
            Info(r, "  ADS, LOCATION, CAMERA, MIC, HISTORY, SEARCH,");
            Info(r, "  SYNC, SPEECH, INPUT, NETWORK");
            Info(r, "Reports HARDENED or EXPOSED for each setting.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --privacy-harden
            Section(r, "--privacy-harden");
            Info(r, "Applies all 19 privacy tweaks at once.");
            Info(r, "Disables: ad tracking, location services, camera/mic background");
            Info(r, "access, activity history, Bing search, clipboard sync, speech");
            Info(r, "data collection, input personalization, WiFi sense.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --deps
            Section(r, "--deps <service>");
            Info(r, "Shows the full dependency tree for a Windows service.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <service>  Service name (e.g., Audiosrv, Dhcp, Dnscache)");
            A(r, "\n", Color.White);
            Info(r, "OUTPUT:");
            Info(r, "  DEPENDS_ON=<list>           Services this one needs");
            Info(r, "  DEPENDED_BY=<list>          Services that need this one");
            Info(r, "  FULL_DEPENDENCY_CHAIN       All transitive dependencies");
            Info(r, "  FULL_DEPENDENT_CHAIN        All transitive dependents");
            Info(r, "  DISABLE_ORDER               Safe order to disable");
            A(r, "\n", Color.White);

            // --deps-check
            Section(r, "--deps-check <service>");
            Info(r, "Safety check before disabling a service.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <service>  Service name to check");
            A(r, "\n", Color.White);
            Info(r, "SEVERITY LEVELS:");
            Info(r, "  SAFE    — No dependents. Safe to disable.");
            Info(r, "  WARN    — Has non-core dependents. Proceed with caution.");
            Info(r, "  DANGER  — Has core/system dependents. May break things.");
            A(r, "\n", Color.White);

            // --sovereignty
            Section(r, "--sovereignty");
            Info(r, "Executes a full system sovereignty pass. This is the nuclear option.");
            A(r, "\n", Color.White);
            Info(r, "PHASES:");
            Info(r, "  Phase 1: Apply all 19 Group Policy presets");
            Info(r, "  Phase 2: DISM — remove all provisioned bloat packages");
            Info(r, "  Phase 3: Debloat default user profile hive");
            Info(r, "  Phase 4: Force Group Policy update (gpupdate /force)");
            A(r, "\n", Color.White);
            Info(r, "All settings applied this way SURVIVE Windows Updates.");
            Info(r, "No switches. Runs all phases automatically.");
            A(r, "\n", Color.White);

            // --gpo-apply
            Section(r, "--gpo-apply [preset_id]");
            Info(r, "Applies Group Policy presets via registry.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  [preset_id]  Optional. If omitted, applies ALL 19 presets.");
            A(r, "\n", Color.White);
            Info(r, "AVAILABLE PRESETS:");
            Info(r, "  gpo_telemetry_off        Disable telemetry");
            Info(r, "  gpo_telemetry_optout     Suppress feedback prompts");
            Info(r, "  gpo_wu_no_auto           Disable auto Windows Update");
            Info(r, "  gpo_wu_notify_only       Notify before download (no auto-install)");
            Info(r, "  gpo_wu_no_driver         Block driver updates via WU");
            Info(r, "  gpo_cortana_off          Disable Cortana");
            Info(r, "  gpo_web_search_off       Disable web search in Start menu");
            Info(r, "  gpo_search_bing_off      Disable Bing in Windows Search");
            Info(r, "  gpo_cloud_content_off    Block consumer feature installs");
            Info(r, "  gpo_soft_landing_off     Block tip/suggestion popups");
            Info(r, "  gpo_spotlight_off        Disable Spotlight features");
            Info(r, "  gpo_copilot_off          Disable Windows Copilot");
            Info(r, "  gpo_widgets_off          Disable Widgets/News panel");
            Info(r, "  gpo_onedrive_off         Disable OneDrive sync");
            Info(r, "  gpo_activity_off         Disable activity history");
            Info(r, "  gpo_timeline_off         Disable timeline publishing");
            Info(r, "  gpo_edge_startup_boost   Disable Edge startup preload");
            Info(r, "  gpo_edge_prelaunch       Disable Edge prelaunch");
            Info(r, "  gpo_silent_install_off   Block silent app installs");
            A(r, "\n", Color.White);

            // --gpo-status
            Section(r, "--gpo-status");
            Info(r, "Shows the current state of all 19 GPO presets.");
            Info(r, "SET=<value> means the GPO is active. NOT_SET means not applied.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --gpo-remove
            Section(r, "--gpo-remove <preset_id>");
            Info(r, "Removes a specific GPO preset (deletes the registry value).");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <preset_id>  The preset to remove (e.g., gpo_copilot_off)");
            Info(r, "               Use --gpo-status to see available preset IDs.");
            A(r, "\n", Color.White);

            // --dism-list
            Section(r, "--dism-list");
            Info(r, "Lists all provisioned AppX packages baked into the Windows image.");
            Info(r, "Provisioned = reinstalled for every new user account.");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --dism-remove
            Section(r, "--dism-remove <name>");
            Info(r, "Removes a provisioned package at the Windows image level.");
            Info(r, "Package won't come back after feature updates.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <name>  Package display name (e.g., Microsoft.BingNews)");
            A(r, "\n", Color.White);

            // --ti-run
            Section(r, "--ti-run <command> [args]");
            Info(r, "Runs any command under TrustedInstaller's security context.");
            Info(r, "TI has HIGHER privileges than SYSTEM or Administrator.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <command>  The executable or command to run");
            Info(r, "  [args]     Optional arguments");
            A(r, "\n", Color.White);
            Info(r, "HOW IT WORKS:");
            Info(r, "  1. Starts the TrustedInstaller service");
            Info(r, "  2. Opens its process token");
            Info(r, "  3. Duplicates the token for impersonation");
            Info(r, "  4. Creates a new process under that token");
            Info(r, "  5. Waits for completion and returns output");
            A(r, "\n", Color.White);
            Note(r, "This is extremely powerful. You can modify ANY file or registry");
            Note(r, "key on the system, including ones protected from Administrators.");
            A(r, "\n", Color.White);

            // --take-ownership
            Section(r, "--take-ownership <path> [--dir]");
            Info(r, "Takes ownership and grants full admin control of a file or folder.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <path>   Full path to the file or folder");
            Info(r, "  --dir    Add this flag for recursive directory ownership");
            A(r, "\n", Color.White);
            Info(r, "If admin-level takeown fails, automatically escalates to");
            Info(r, "TrustedInstaller for the operation.");
            A(r, "\n", Color.White);

            // --debloat-default
            Section(r, "--debloat-default");
            Info(r, "Loads C:\\Users\\Default\\NTUSER.DAT (the default user profile hive)");
            Info(r, "and applies debloat tweaks. Every new user account created after");
            Info(r, "this starts with a clean, debloated profile.");
            A(r, "\n", Color.White);
            Info(r, "TWEAKS APPLIED:");
            Info(r, "  - SilentInstalledAppsEnabled = 0");
            Info(r, "  - SoftLandingEnabled = 0");
            Info(r, "  - SystemPaneSuggestionsEnabled = 0");
            Info(r, "  - PreInstalledAppsEnabled = 0");
            Info(r, "  - SubscribedContent-338389Enabled = 0");
            Info(r, "  - SubscribedContent-310093Enabled = 0");
            Info(r, "  - Advertising ID Enabled = 0");
            Info(r, "  - TailoredExperiences = 0");
            Info(r, "  - TaskbarDa (Widgets) = 0");
            Info(r, "  - ShowCopilotButton = 0");
            Info(r, "No switches.");
            A(r, "\n", Color.White);

            // --ai-start/stop/status/token
            Section(r, "--ai-start / --ai-stop / --ai-status / --ai-token");
            Info(r, "Controls the AI Interface — a command relay that lets AI agents");
            Info(r, "(Claude, GPT, Copilot, or custom) send commands to DSTCO.");
            A(r, "\n", Color.White);
            Info(r, "TWO LAYERS:");
            Info(r, "  Layer 1 (Smart): JSON protocol via ai_cmd.json / ai_out.json");
            Info(r, "    - Requires auth token from ai_token.txt");
            Info(r, "    - Structured request/response with RequestId");
            Info(r, "    - 36 discoverable capabilities");
            A(r, "\n", Color.White);
            Info(r, "  Layer 2 (Simple): Text relay via cli_cmd.txt / cli_output.txt");
            Info(r, "    - No auth required");
            Info(r, "    - Just write a CLI command, read the output");
            Info(r, "    - For basic scripts or simple AI agents");
            A(r, "\n", Color.White);
            Info(r, "  --ai-start   Starts the watcher (foreground in CLI, background in GUI)");
            Info(r, "  --ai-stop    Stops the watcher");
            Info(r, "  --ai-status  Shows running state + auth token");
            Info(r, "  --ai-token   Prints just the token (for piping to other tools)");
            A(r, "\n", Color.White);
            Info(r, "MANIFEST FILE: ai_manifest.json");
            Info(r, "  Any AI can read this to discover all capabilities, their");
            Info(r, "  categories, arguments, and danger levels.");
            A(r, "\n", Color.White);

            // --export / --import
            Section(r, "--export <path> / --import <path>");
            Info(r, "Export or import DSTCO configuration.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <path>  File path for the .dtsco.json config file");
            A(r, "\n", Color.White);
            Info(r, "Exported file contains: enforcement rules + settings.");
            Info(r, "Can be shared between machines for identical configs.");
            A(r, "\n", Color.White);

            // --codex-update
            Section(r, "--codex-update <url>");
            Info(r, "Fetches a new codex.json from a remote URL and replaces the local one.");
            A(r, "\n", Color.White);
            Info(r, "ARGUMENTS:");
            Info(r, "  <url>  Direct URL to a valid codex.json file");
            A(r, "\n", Color.White);
            Note(r, "Validates JSON before saving. Invalid JSON is rejected.");
            A(r, "\n", Color.White);

            // =====================================================
            // PART 3: EXAMPLES (noob to chad)
            // =====================================================
            Title(r, "PART 3 — EXAMPLES (NOOB TO CHAD)");

            A(r, "  Difficulty levels:\n", Color.FromArgb(150, 150, 150));
            A(r, "    [NOOB]     ", Color.FromArgb(0, 200, 0));
            A(r, "First time using CLI. Copy-paste these.\n", Color.FromArgb(100, 100, 100));
            A(r, "    [BASIC]    ", Color.FromArgb(0, 200, 255));
            A(r, "You know what a command is. Starting to explore.\n", Color.FromArgb(100, 100, 100));
            A(r, "    [INTER]    ", Color.FromArgb(255, 180, 0));
            A(r, "Comfortable with CLI. Combining commands.\n", Color.FromArgb(100, 100, 100));
            A(r, "    [ADV]      ", Color.FromArgb(255, 100, 0));
            A(r, "You understand Windows internals.\n", Color.FromArgb(100, 100, 100));
            A(r, "    [CHAD]     ", Color.FromArgb(255, 0, 100));
            A(r, "System sovereignty. You own the machine.\n\n", Color.FromArgb(100, 100, 100));

            // === SCANNING EXAMPLES ===
            Section(r, "SCANNING EXAMPLES");

            Ex(r, "[NOOB] ", "--scan", "Just scan. See what's on your system. This changes nothing.");
            Ex(r, "[NOOB] ", "--status", "Quick summary. How many bloat items are active?");
            Ex(r, "[NOOB] ", "--list", "List every single item DSTCO knows about.");
            Ex(r, "[BASIC]", "--list bloat", "Only show items categorized as bloat.");
            Ex(r, "[BASIC]", "--list grey", "Show grey items — stuff that MIGHT be bloat.");
            Ex(r, "[BASIC]", "--list active", "Show only items currently running or enabled.");
            Ex(r, "[BASIC]", "--list disabled", "Show only items you've already dealt with.");
            Ex(r, "[INTER]", "--deep-scan", "Find stuff NOT in the codex. Unknown suspicious items.");
            Ex(r, "[INTER]", "--diagnostics", "Full system health check. CPU, RAM, disk, services.");
            Ex(r, "[ADV]  ", "--scan then check DRIFT lines", "After scanning, look for DRIFT_DETECTED. These are items Windows re-enabled behind your back.");
            A(r, "\n", Color.White);

            // === DISABLING EXAMPLES ===
            Section(r, "DISABLING EXAMPLES");

            Ex(r, "[NOOB] ", "--disable DiagTrack", "Disable the main Microsoft telemetry service. This is the #1 thing to disable.");
            Ex(r, "[NOOB] ", "--disable SysMain", "Disable Superfetch. Stops constant disk thrashing.");
            Ex(r, "[NOOB] ", "--disable WSearch", "Disable Windows Search indexer. Saves disk I/O.");
            Ex(r, "[BASIC]", "--disable dmwappushservice", "Disable WAP push telemetry routing service.");
            Ex(r, "[BASIC]", "--disable DoSvc", "Disable Delivery Optimization (P2P update sharing). Stops your PC from uploading updates to strangers.");
            Ex(r, "[BASIC]", "--disable XblAuthManager", "Disable Xbox Live auth. Useless if you don't use Xbox Live.");
            Ex(r, "[BASIC]", "--disable XblGameSave", "Disable Xbox cloud game saves.");
            Ex(r, "[BASIC]", "--disable XboxGipSvc", "Disable Xbox accessory management.");
            Ex(r, "[BASIC]", "--disable XboxNetApiSvc", "Disable Xbox Live networking.");
            Ex(r, "[BASIC]", "--disable PushToInstall", "Disable remote app installation from Microsoft Store.");
            Ex(r, "[INTER]", "--disable Microsoft.BingNews", "Remove Bing News app.");
            Ex(r, "[INTER]", "--disable Microsoft.BingWeather", "Remove Bing Weather app.");
            Ex(r, "[INTER]", "--disable Microsoft.Copilot", "Remove Windows Copilot.");
            Ex(r, "[INTER]", "--disable Microsoft.WidgetsPlatformRuntime", "Kill the Widgets platform.");
            Ex(r, "[INTER]", "--disable MicrosoftWindows.Client.WebExperience", "Kill the Widgets panel engine.");
            Ex(r, "[INTER]", "--disable Microsoft.XboxGamingOverlay", "Remove Xbox Game Bar.");
            Ex(r, "[INTER]", "--disable Clipchamp.Clipchamp", "Remove Clipchamp video editor nobody asked for.");
            Ex(r, "[INTER]", "--disable Microsoft.WindowsFeedbackHub", "Remove Feedback Hub.");
            Ex(r, "[INTER]", "--disable Microsoft.MicrosoftSolitaireCollection", "Remove Solitaire (it has ads).");
            Ex(r, "[ADV]  ", "--disable Microsoft.PowerAutomateDesktop", "Remove Power Automate Desktop.");
            Ex(r, "[ADV]  ", "--disable MicrosoftCorporationII.MicrosoftFamily", "Remove Family Safety app.");
            Ex(r, "[ADV]  ", "--disable Microsoft.GamingApp", "Remove Xbox Gaming App entirely.");
            A(r, "\n", Color.White);

            // === ENABLING / RESTORING EXAMPLES ===
            Section(r, "ENABLING / RESTORING EXAMPLES");

            Ex(r, "[NOOB] ", "--enable DiagTrack", "Re-enable telemetry if something broke. (It won't, but just in case.)");
            Ex(r, "[NOOB] ", "--enable WSearch", "Re-enable Windows Search if you miss search functionality.");
            Ex(r, "[BASIC]", "--enable SysMain", "Re-enable Superfetch. Might help if you have an SSD and notice slowdowns.");
            Ex(r, "[INTER]", "--enable DoSvc", "Re-enable Delivery Optimization if Windows Update stops working.");
            A(r, "\n", Color.White);

            // === NUKE EXAMPLES ===
            Section(r, "NUKE EXAMPLES");

            Ex(r, "[NOOB] ", "--nuke-bloat", "THE BIG BUTTON. Disables everything categorized as BLOAT. Creates backup first. One command, done.");
            Ex(r, "[BASIC]", "After --nuke-bloat, run --scan", "Verify everything got disabled. Check BLOAT_ACTIVE should be 0 or near 0.");
            Ex(r, "[BASIC]", "After --nuke-bloat, run --enforce", "Make sure nothing drifted back immediately.");
            Ex(r, "[INTER]", "--nuke-bloat then --sovereignty", "Nuke bloat, then lock it down with GPO so it can never come back.");
            Ex(r, "[CHAD] ", "--nuke-bloat then --sovereignty then --hosts-block then --privacy-harden", "The full treatment. Nuke, lock GPO, block DNS, harden privacy. Your system is a fortress.");
            A(r, "\n", Color.White);

            // === PROCESS MANAGEMENT EXAMPLES ===
            Section(r, "PROCESS MANAGEMENT EXAMPLES");

            Ex(r, "[NOOB] ", "--kill Widgets", "Kill the Widgets process right now.");
            Ex(r, "[NOOB] ", "--kill SearchHost", "Kill Windows Search if it's eating CPU.");
            Ex(r, "[BASIC]", "--kill GameBar", "Kill Game Bar overlay.");
            Ex(r, "[BASIC]", "--kill WidgetService", "Kill the Widget background service.");
            Ex(r, "[BASIC]", "--restart-explorer", "Restart explorer. Use after changing taskbar items.");
            Ex(r, "[INTER]", "--kill OneDrive", "Kill OneDrive sync process.");
            Ex(r, "[INTER]", "--kill PhoneExperienceHost", "Kill Phone Link / Your Phone background process.");
            Ex(r, "[INTER]", "--kill ms-teams", "Kill Microsoft Teams.");
            Ex(r, "[ADV]  ", "--kill Microsoft.Copilot", "Kill Copilot process directly.");
            A(r, "\n", Color.White);

            // === NETWORK EXAMPLES ===
            Section(r, "NETWORK EXAMPLES");

            Ex(r, "[NOOB] ", "--hosts-status", "Check which telemetry domains are blocked. Read-only.");
            Ex(r, "[NOOB] ", "--hosts-block", "Block 50+ telemetry domains. Instant, reversible.");
            Ex(r, "[BASIC]", "--hosts-unblock", "Unblock all if something breaks. (Unlikely but safe.)");
            Ex(r, "[INTER]", "--net-monitor", "See what's phoning home RIGHT NOW. Look for SUSPICIOUS lines.");
            Ex(r, "[ADV]  ", "--net-monitor then --kill <suspicious process>", "Find who's phoning home, then kill them.");
            Ex(r, "[ADV]  ", "--hosts-block then --net-monitor", "Block telemetry at DNS level, then verify nothing gets through.");
            Ex(r, "[CHAD] ", "--hosts-block then --gpo-apply gpo_telemetry_off then --privacy-harden", "Triple-layer telemetry kill: DNS block + GPO disable + privacy registry tweaks.");
            A(r, "\n", Color.White);

            // === PRIVACY EXAMPLES ===
            Section(r, "PRIVACY EXAMPLES");

            Ex(r, "[NOOB] ", "--privacy-scan", "See which privacy settings are exposed. Changes nothing.");
            Ex(r, "[NOOB] ", "--privacy-harden", "Apply all 19 privacy tweaks at once.");
            Ex(r, "[BASIC]", "--privacy-scan (after --privacy-harden)", "Verify everything shows HARDENED.");
            Ex(r, "[INTER]", "--privacy-harden then --gpo-apply", "Harden privacy then lock it with GPO so Windows can't undo it.");
            A(r, "\n", Color.White);

            // === DISK / STARTUP EXAMPLES ===
            Section(r, "DISK & STARTUP EXAMPLES");

            Ex(r, "[NOOB] ", "--disk-scan", "See how much space you can reclaim. Read-only.");
            Ex(r, "[NOOB] ", "--disk-clean", "Delete all temp files, caches, old logs. Free up space.");
            Ex(r, "[BASIC]", "--startup-scan", "See what starts when your PC boots. Look for HIGH impact items.");
            Ex(r, "[INTER]", "--startup-scan then --disable <startup_item>", "Find heavy startup items, then disable them.");
            Ex(r, "[ADV]  ", "--disk-clean then --disk-scan", "Clean, then verify 0 reclaimable. Confirm it worked.");
            A(r, "\n", Color.White);

            // === DEPENDENCY EXAMPLES ===
            Section(r, "DEPENDENCY EXAMPLES");

            Ex(r, "[BASIC]", "--deps-check DiagTrack", "Is it safe to disable DiagTrack? (Yes, SAFE — nothing depends on it.)");
            Ex(r, "[BASIC]", "--deps-check Dhcp", "Is it safe to disable DHCP? (DANGER — lots of things depend on it.)");
            Ex(r, "[INTER]", "--deps Audiosrv", "See the full dependency tree for the Audio service.");
            Ex(r, "[INTER]", "--deps-check WSearch", "Check Windows Search dependencies. (SAFE for most users.)");
            Ex(r, "[ADV]  ", "--deps RpcSs", "See what depends on RPC. (Answer: EVERYTHING. Don't disable this.)");
            Ex(r, "[ADV]  ", "--deps-check WinDefend", "Check Defender dependencies before touching it.");
            Ex(r, "[CHAD] ", "For each bloat service, run --deps-check first", "Systematic approach: check safety, then disable. Never blind-nuke a service.");
            A(r, "\n", Color.White);

            // === SOVEREIGNTY EXAMPLES ===
            Section(r, "SOVEREIGNTY EXAMPLES");

            Ex(r, "[BASIC]", "--gpo-status", "See which Group Policies are active. Read-only.");
            Ex(r, "[BASIC]", "--gpo-apply", "Apply ALL 19 GPO presets. Settings survive Windows Updates.");
            Ex(r, "[INTER]", "--gpo-apply gpo_copilot_off", "Just disable Copilot via GPO. One preset, surgical.");
            Ex(r, "[INTER]", "--gpo-apply gpo_wu_no_auto", "Stop Windows Update from auto-downloading. You choose when to update.");
            Ex(r, "[INTER]", "--gpo-apply gpo_widgets_off", "Kill Widgets via GPO. Can't come back.");
            Ex(r, "[INTER]", "--gpo-apply gpo_onedrive_off", "Disable OneDrive via GPO.");
            Ex(r, "[INTER]", "--gpo-apply gpo_edge_startup_boost", "Stop Edge from preloading at boot.");
            Ex(r, "[INTER]", "--gpo-apply gpo_silent_install_off", "Stop Windows from silently installing apps you didn't ask for.");
            Ex(r, "[INTER]", "--gpo-remove gpo_wu_no_auto", "Changed your mind? Remove that one GPO. Windows Update is auto again.");
            Ex(r, "[ADV]  ", "--dism-list", "See what's baked into the Windows image. These come back after feature updates.");
            Ex(r, "[ADV]  ", "--dism-remove Microsoft.BingNews", "Remove BingNews at the image level. Won't come back. Ever.");
            Ex(r, "[ADV]  ", "--dism-remove Microsoft.WidgetsPlatformRuntime", "Kill Widgets at the image level.");
            Ex(r, "[ADV]  ", "--debloat-default", "Debloat the default user profile. New accounts start clean.");
            Ex(r, "[ADV]  ", "--sovereignty", "THE FULL SOVEREIGNTY PASS. GPO + DISM + hive debloat + gpupdate. All at once.");
            Ex(r, "[CHAD] ", "--nuke-bloat then --sovereignty then --hosts-block then --privacy-harden then --enforce", "The DSTCO FINAL FORM. Everything disabled, GPO locked, DNS blocked, privacy hardened, enforcer running.");
            A(r, "\n", Color.White);

            // === TRUSTEDINSTALLER EXAMPLES ===
            Section(r, "TRUSTEDINSTALLER EXAMPLES");

            Ex(r, "[ADV]  ", "--ti-run schtasks /Change /TN \"\\Microsoft\\Windows\\Diagnosis\\Scheduled\" /Disable", "Disable a TrustedInstaller-protected scheduled task.");
            Ex(r, "[ADV]  ", "--ti-run reg add \"HKLM\\SOFTWARE\\Policies\\Microsoft\\Edge\" /v StartupBoostEnabled /t REG_DWORD /d 0 /f", "Write a registry key as TrustedInstaller.");
            Ex(r, "[ADV]  ", "--take-ownership C:\\Windows\\SystemApps\\Microsoft.Windows.Search_cw5n1h2txyewy", "Take ownership of Windows Search app folder.");
            Ex(r, "[ADV]  ", "--take-ownership C:\\Windows\\SystemApps\\MicrosoftWindows.Client.CBS_cw5n1h2txyewy --dir", "Take ownership of a whole system app directory.");
            Ex(r, "[CHAD] ", "--ti-run cmd /c \"del /f /q C:\\Windows\\System32\\CompatTelRunner.exe\"", "Delete the compatibility telemetry runner. TI privilege required.");
            Ex(r, "[CHAD] ", "--ti-run icacls \"C:\\Windows\\System32\\DiagTrack\" /deny Everyone:(F)", "Deny ALL access to the DiagTrack folder. Not even SYSTEM can touch it.");
            Ex(r, "[CHAD] ", "--ti-run sc config TrustedInstaller start=disabled", "ULTIMATE POWER MOVE: Disable TrustedInstaller itself after you're done. Nothing can modify system files anymore. (WARNING: This blocks Windows Updates too.)");
            Note(r, "TI commands are irreversible if you don't back up first. Know what you're doing.");
            A(r, "\n", Color.White);

            // === AI INTERFACE EXAMPLES ===
            Section(r, "AI INTERFACE EXAMPLES");

            Ex(r, "[BASIC]", "--ai-status", "Check if AI interface is running and get the auth token.");
            Ex(r, "[BASIC]", "--ai-token", "Print just the token. Useful for piping to scripts.");
            Ex(r, "[INTER]", "Click [AI: OFF] button in GUI", "Toggle AI interface on. AI agents can now send commands.");
            A(r, "\n", Color.White);
            Info(r, "  FOR AI AGENTS — JSON Protocol:");
            Info(r, "  Write to ai_cmd.json:");
            A(r, "    {\"Token\":\"<token>\",\"Command\":\"scan\",\"Args\":[],\"RequestId\":\"001\"}\n", Color.White);
            Info(r, "  Read from ai_out.json:");
            A(r, "    {\"Status\":\"OK\",\"Command\":\"scan\",\"Output\":[...],\"ExecutionMs\":500}\n", Color.White);
            A(r, "\n", Color.White);
            Info(r, "  FOR SCRIPTS — Simple Text Relay:");
            Info(r, "  Write to cli_cmd.txt:   --status");
            Info(r, "  Read from cli_output.txt:   TOTAL_ITEMS=135...");
            A(r, "\n", Color.White);
            Ex(r, "[ADV]  ", "Read ai_manifest.json", "Discover all 36 capabilities, their categories, args, and danger levels.");
            Ex(r, "[CHAD] ", "Build a bot that reads ai_manifest.json, connects via JSON protocol, and autonomously manages the system", "This is what DSTCO was built for. AI-driven system sovereignty.");
            A(r, "\n", Color.White);

            // === CONFIG EXAMPLES ===
            Section(r, "CONFIG & EXPORT EXAMPLES");

            Ex(r, "[NOOB] ", "--export my_config.dtsco.json", "Save your current setup to a file. Backup your rules.");
            Ex(r, "[NOOB] ", "--import my_config.dtsco.json", "Load a previously saved config.");
            Ex(r, "[BASIC]", "--export C:\\Users\\me\\Desktop\\dstco_backup.dtsco.json", "Export to a specific path.");
            Ex(r, "[INTER]", "--codex-update https://example.com/codex.json", "Update your codex from a remote source. New bloat definitions.");
            Ex(r, "[ADV]  ", "Export on one machine, import on another", "Share your debloat config across multiple PCs.");
            A(r, "\n", Color.White);

            // === ENFORCEMENT EXAMPLES ===
            Section(r, "ENFORCEMENT EXAMPLES");

            Ex(r, "[NOOB] ", "--enforce", "Run one enforcement pass. Re-disables anything Windows turned back on.");
            Ex(r, "[BASIC]", "Click [ENFORCER: OFF] button", "Toggle the enforcer watchdog. Runs continuously in the background.");
            Ex(r, "[INTER]", "--scan then check DRIFT lines", "After a Windows Update, scan for drift. Items with DRIFT were re-enabled.");
            Ex(r, "[INTER]", "After a Windows Update, run --enforce", "Immediately re-disable everything that drifted.");
            Ex(r, "[ADV]  ", "--enforce then --gpo-apply then --sovereignty", "After a major Windows Update: enforce rules, re-apply GPO, run sovereignty pass.");
            Ex(r, "[CHAD] ", "Set enforcer to run every 60 seconds via Options", "Aggressive enforcement. Windows re-enables something? Gone in 60 seconds.");
            A(r, "\n", Color.White);

            // === WORKFLOW EXAMPLES ===
            Section(r, "COMPLETE WORKFLOW EXAMPLES");

            A(r, "\n", Color.White);
            A(r, "  // WORKFLOW 1: First-time setup (Noob-friendly)\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "--scan", "See what's on your system");
            Ex(r, "Step 2", "--status", "Check how many bloat items are active");
            Ex(r, "Step 3", "--nuke-bloat", "Disable all bloat with one command");
            Ex(r, "Step 4", "--scan", "Verify bloat is gone");
            Ex(r, "Step 5", "--privacy-harden", "Lock down privacy settings");
            Ex(r, "Step 6", "--hosts-block", "Block telemetry at DNS level");
            Ex(r, "Done!", "", "Your system is clean. Takes about 2 minutes total.");
            A(r, "\n", Color.White);

            A(r, "  // WORKFLOW 2: Post-update recovery\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "--scan", "Check what Windows Update re-enabled");
            Ex(r, "Step 2", "Look for DRIFT_DETECTED lines", "These are items that drifted back");
            Ex(r, "Step 3", "--enforce", "Re-disable all drifted items");
            Ex(r, "Step 4", "--gpo-apply", "Re-apply GPO to prevent future drift");
            Ex(r, "Step 5", "--dism-list", "Check if any provisioned packages came back");
            Ex(r, "Step 6", "--sovereignty", "Full sovereignty pass if many things drifted");
            A(r, "\n", Color.White);

            A(r, "  // WORKFLOW 3: New PC setup (Chad-level)\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "--sovereignty", "Full sovereignty pass: GPO + DISM + hive debloat");
            Ex(r, "Step 2", "--nuke-bloat", "Nuke all bloat");
            Ex(r, "Step 3", "--privacy-harden", "Harden all 19 privacy settings");
            Ex(r, "Step 4", "--hosts-block", "DNS-level telemetry block");
            Ex(r, "Step 5", "--disk-clean", "Clean up install residue");
            Ex(r, "Step 6", "--startup-scan", "Check startup items, disable heavy ones");
            Ex(r, "Step 7", "Set Enforcer to 5 minutes via Options", "Continuous protection");
            Ex(r, "Step 8", "--export fresh_install.dtsco.json", "Save this config for future PCs");
            Ex(r, "Done!", "", "System is sovereign. Windows serves you, not Microsoft.");
            A(r, "\n", Color.White);

            A(r, "  // WORKFLOW 4: Investigate a suspicious process\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "--net-monitor", "See all active connections");
            Ex(r, "Step 2", "Find SUSPICIOUS lines", "Note the process name and remote address");
            Ex(r, "Step 3", "--deps-check <service>", "Check if it's safe to disable");
            Ex(r, "Step 4", "--disable <service>", "Disable it");
            Ex(r, "Step 5", "--kill <process>", "Kill the running process");
            Ex(r, "Step 6", "--hosts-block", "Block its telemetry domains");
            Ex(r, "Step 7", "--net-monitor", "Verify it's no longer phoning home");
            A(r, "\n", Color.White);

            A(r, "  // WORKFLOW 5: Help a non-technical friend\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "Export your config: --export friend_config.dtsco.json", "");
            Ex(r, "Step 2", "Give them the DSTCO exe + codex.json + your config file", "");
            Ex(r, "Step 3", "Tell them: --import friend_config.dtsco.json", "Applies your rules to their PC");
            Ex(r, "Step 4", "Tell them: --enforce", "Enforces all the rules");
            Ex(r, "Or just", "--nuke-bloat", "If they want the simple one-button approach");
            A(r, "\n", Color.White);

            A(r, "  // WORKFLOW 6: AI-managed system (Future)\n", Color.FromArgb(255, 0, 100), true);
            Ex(r, "Step 1", "Click [AI: ON] in DSTCO GUI", "Enable AI interface");
            Ex(r, "Step 2", "Give your AI the auth token from --ai-token", "");
            Ex(r, "Step 3", "AI reads ai_manifest.json", "Discovers all capabilities");
            Ex(r, "Step 4", "AI sends {Command:\"scan\"} to ai_cmd.json", "Gets system state");
            Ex(r, "Step 5", "AI decides what to disable based on scan results", "");
            Ex(r, "Step 6", "AI sends {Command:\"disable\",Args:[\"DiagTrack\"]}", "Disables items");
            Ex(r, "Step 7", "AI monitors via periodic {Command:\"status\"}", "Ongoing protection");
            A(r, "\n", Color.White);

            // === GLOSSARY ===
            Title(r, "GLOSSARY");

            Section(r, "TERMS");
            Info(r, "BLOAT      Items categorized as unnecessary/harmful. Safe to disable.");
            Info(r, "CORE       System-critical items. Protected from accidental removal.");
            Info(r, "USER       Items you installed yourself. Never auto-disabled.");
            Info(r, "GREY       Ambiguous items. Might be useful to some people.");
            Info(r, "CODEX      The JSON database of all known items and their categories.");
            Info(r, "DRIFT      When Windows re-enables something you disabled.");
            Info(r, "ENFORCE    Re-applying disabled state to drifted items.");
            Info(r, "GPO        Group Policy Object. Registry-based system policy.");
            Info(r, "DISM       Deployment Image Servicing and Management. Image-level tool.");
            Info(r, "TI         TrustedInstaller. Highest privilege on Windows.");
            Info(r, "HIVE       A registry file (NTUSER.DAT, SOFTWARE, SYSTEM, etc.).");
            Info(r, "PROVISIONED  AppX packages baked into the Windows image.");
            Info(r, "SOVEREIGNTY  Full system control via GPO + DISM + TI + hive editing.");
            A(r, "\n", Color.White);

            Section(r, "CATEGORY CODES");
            Info(r, "B = BLOAT    C = CORE    U = USER    G = GREY");
            A(r, "\n", Color.White);

            Section(r, "STATUS CODES");
            Info(r, "Running    Service is active");
            Info(r, "Stopped    Service exists but is not running");
            Info(r, "Enabled    Task/rule is enabled");
            Info(r, "Disabled   Item is disabled (mission accomplished)");
            Info(r, "Installed  AppX package is installed");
            Info(r, "NotFound   Item doesn't exist on this system (already removed)");
            Info(r, "Unknown    Could not determine status");
            A(r, "\n", Color.White);

            Section(r, "GPO PRESET IDS");
            Info(r, "gpo_telemetry_off       gpo_telemetry_optout     gpo_wu_no_auto");
            Info(r, "gpo_wu_notify_only      gpo_wu_no_driver         gpo_cortana_off");
            Info(r, "gpo_web_search_off      gpo_search_bing_off      gpo_cloud_content_off");
            Info(r, "gpo_soft_landing_off    gpo_spotlight_off         gpo_copilot_off");
            Info(r, "gpo_widgets_off         gpo_onedrive_off          gpo_activity_off");
            Info(r, "gpo_timeline_off        gpo_edge_startup_boost    gpo_edge_prelaunch");
            Info(r, "gpo_silent_install_off");
            A(r, "\n\n", Color.White);

            // === FOOTER ===
            A(r, @"
    ╔═══════════════════════════════════════════════════════════════╗
    ║                                                               ║
    ║   DTSCO_HANDLER v2.0 — System Sovereignty Engine              ║
    ║   github.com/mr22ongit/DTSCO_HANDLER                         ║
    ║                                                               ║
    ║   Your system. Your rules. Your sovereignty.                  ║
    ║                                                               ║
    ╚═══════════════════════════════════════════════════════════════╝

", Color.FromArgb(0, 255, 200));
        }
    }
}
