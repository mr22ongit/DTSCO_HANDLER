using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DSTCO
{
    public class CpTerminal : Panel
    {
        private TextBox _input = null!;
        private RichTextBox _output = null!;
        private List<string> _history = new();
        private int _historyIndex = -1;

        public event Action<string>? OnCommand;

        public CpTerminal()
        {
            BackColor = Color.FromArgb(5, 5, 8);
            Dock = DockStyle.Fill;
            AutoScroll = true;

            // Output area
            _output = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(5, 5, 8),
                ForeColor = Color.FromArgb(0, 200, 0),
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            // Input area
            var inputPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                BackColor = Color.FromArgb(10, 10, 14)
            };

            var prompt = new Label
            {
                Text = "DTSCO>",
                Location = new Point(5, 5),
                AutoSize = true,
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };

            _input = new TextBox
            {
                Location = new Point(65, 4),
                Width = 800,
                BackColor = Color.FromArgb(10, 10, 14),
                ForeColor = Color.FromArgb(0, 255, 200),
                Font = new Font("Consolas", 10),
                BorderStyle = BorderStyle.None
            };

            _input.KeyDown += Input_KeyDown;

            inputPanel.Controls.Add(prompt);
            inputPanel.Controls.Add(_input);

            // Resize input width with panel
            inputPanel.Resize += (s, e) =>
            {
                _input.Width = inputPanel.Width - 75;
            };

            Controls.Add(_output);
            Controls.Add(inputPanel);

            // Welcome message
            PrintBanner();
        }

        private void PrintBanner()
        {
            AppendColored("╔══════════════════════════════════════════════════╗\n", Color.FromArgb(0, 255, 200));
            AppendColored("║  ", Color.FromArgb(0, 255, 200));
            AppendColored("DTSCO_HANDLER", Color.FromArgb(0, 255, 200));
            AppendColored(" // INTEGRATED TERMINAL", Color.FromArgb(255, 0, 100));
            AppendColored("         ║\n", Color.FromArgb(0, 255, 200));
            AppendColored("║  ", Color.FromArgb(0, 255, 200));
            AppendColored("Type --help for commands. Tab to autocomplete.", Color.FromArgb(100, 100, 100));
            AppendColored("  ║\n", Color.FromArgb(0, 255, 200));
            AppendColored("╚══════════════════════════════════════════════════╝\n\n", Color.FromArgb(0, 255, 200));
        }

        private void Input_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                var cmd = _input.Text.Trim();
                if (string.IsNullOrEmpty(cmd)) return;

                _history.Add(cmd);
                _historyIndex = _history.Count;

                AppendColored($"DTSCO> ", Color.FromArgb(0, 255, 200));
                AppendColored($"{cmd}\n", Color.White);

                ExecuteCommand(cmd);
                _input.Clear();
            }
            else if (e.KeyCode == Keys.Up)
            {
                e.SuppressKeyPress = true;
                if (_history.Count > 0 && _historyIndex > 0)
                {
                    _historyIndex--;
                    _input.Text = _history[_historyIndex];
                    _input.SelectionStart = _input.Text.Length;
                }
            }
            else if (e.KeyCode == Keys.Down)
            {
                e.SuppressKeyPress = true;
                if (_historyIndex < _history.Count - 1)
                {
                    _historyIndex++;
                    _input.Text = _history[_historyIndex];
                    _input.SelectionStart = _input.Text.Length;
                }
                else
                {
                    _historyIndex = _history.Count;
                    _input.Clear();
                }
            }
            else if (e.KeyCode == Keys.Tab)
            {
                e.SuppressKeyPress = true;
                AutoComplete();
            }
        }

        private static readonly string[] AllCommands = {
            "--help", "--scan", "--deep-scan", "--status", "--list",
            "--disable", "--enable", "--nuke-bloat", "--enforce",
            "--kill", "--restart-explorer",
            "--net-monitor", "--hosts-block", "--hosts-unblock", "--hosts-status",
            "--startup-scan", "--disk-scan", "--disk-clean",
            "--privacy-scan", "--privacy-harden",
            "--deps", "--deps-check",
            "--export", "--import", "--codex-update",
            "--sovereignty", "--gpo-apply", "--gpo-status", "--gpo-remove",
            "--dism-list", "--dism-remove",
            "--ti-run", "--take-ownership", "--debloat-default",
            "--ai-start", "--ai-stop", "--ai-status", "--ai-token",
            "clear", "history"
        };

        private void AutoComplete()
        {
            var partial = _input.Text.Trim().ToLower();
            if (string.IsNullOrEmpty(partial)) return;

            var matches = new List<string>();
            foreach (var cmd in AllCommands)
            {
                if (cmd.StartsWith(partial, StringComparison.OrdinalIgnoreCase))
                    matches.Add(cmd);
            }

            if (matches.Count == 1)
            {
                _input.Text = matches[0] + " ";
                _input.SelectionStart = _input.Text.Length;
            }
            else if (matches.Count > 1)
            {
                AppendColored("\n" + string.Join("  ", matches) + "\n", Color.FromArgb(100, 100, 100));
            }
        }

        private void ExecuteCommand(string cmd)
        {
            // Built-in terminal commands
            if (cmd.ToLower() == "clear")
            {
                _output.Clear();
                PrintBanner();
                return;
            }

            if (cmd.ToLower() == "history")
            {
                for (int i = 0; i < _history.Count; i++)
                    AppendColored($"  {i + 1}. {_history[i]}\n", Color.FromArgb(150, 150, 150));
                AppendColored("\n", Color.White);
                return;
            }

            // Per-command help
            if (cmd.Contains("--help"))
            {
                var parts = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 1 && parts[0] == "--help")
                {
                    ShowMainHelp();
                    return;
                }
                else if (parts.Length == 2)
                {
                    ShowCommandHelp(parts[0]);
                    return;
                }
            }

            // Route to CLI handler
            var args = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (args.Length == 0) return;

            // Capture output by temporarily redirecting
            var oldOut = Console.Out;
            var sw = new System.IO.StringWriter();
            Console.SetOut(sw);

            try
            {
                CliHandler.Run(args);
            }
            catch (Exception ex)
            {
                sw.WriteLine($"ERROR: {ex.Message}");
            }

            Console.SetOut(oldOut);

            var output = sw.ToString();
            if (!string.IsNullOrEmpty(output))
            {
                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var color = GetLineColor(line);
                    AppendColored(line.TrimEnd() + "\n", color);
                }
            }
            AppendColored("\n", Color.White);

            OnCommand?.Invoke(cmd);
        }

        private Color GetLineColor(string line)
        {
            if (line.StartsWith("OK|")) return Color.FromArgb(0, 255, 200);
            if (line.StartsWith("FAIL|") || line.StartsWith("ERROR")) return Color.FromArgb(255, 0, 50);
            if (line.StartsWith("DRIFT|") || line.StartsWith("SUSPICIOUS")) return Color.FromArgb(255, 180, 0);
            if (line.StartsWith("ENFORCED|")) return Color.FromArgb(200, 0, 255);
            if (line.StartsWith("ITEM|")) return Color.FromArgb(150, 150, 150);
            if (line.StartsWith("SCORED|")) return Color.FromArgb(255, 100, 0);
            if (line.Contains("[GPO]") || line.Contains("[DISM]") || line.Contains("[HIVE]") || line.Contains("[TI-")) return Color.FromArgb(255, 0, 255);
            if (line.StartsWith("GPO|")) return Color.FromArgb(200, 0, 255);
            if (line.StartsWith("PROVISIONED|")) return Color.FromArgb(180, 0, 200);
            if (line.StartsWith("SOVEREIGNTY_")) return Color.FromArgb(255, 0, 255);
            if (line.StartsWith("PRIVACY|EXPOSED")) return Color.FromArgb(255, 0, 80);
            if (line.StartsWith("PRIVACY|HARDENED")) return Color.FromArgb(0, 200, 160);
            if (line.StartsWith("//") || line.StartsWith("═")) return Color.FromArgb(0, 255, 200);
            return Color.FromArgb(0, 200, 0);
        }

        private void ShowMainHelp()
        {
            AppendColored("═══════════════════════════════════════════════════\n", Color.FromArgb(0, 255, 200));
            AppendColored(" DTSCO_HANDLER v1.1 — CLI REFERENCE\n", Color.FromArgb(0, 255, 200));
            AppendColored("═══════════════════════════════════════════════════\n\n", Color.FromArgb(0, 255, 200));

            PrintHelpSection("SCANNING", new[] {
                ("--scan", "Scan system against codex, report status"),
                ("--deep-scan", "Heuristic scan for unknown threats (scored)"),
                ("--status", "Quick system status summary"),
                ("--list [filter]", "List items (bloat|grey|active|disabled|all)")
            });

            PrintHelpSection("ACTIONS", new[] {
                ("--disable <name>", "Disable a service/task/app by name"),
                ("--enable <name>", "Re-enable a service/task"),
                ("--nuke-bloat", "Disable ALL active BLOAT items"),
                ("--kill <process>", "Kill a running process by name"),
                ("--restart-explorer", "Restart explorer (apply taskbar changes)")
            });

            PrintHelpSection("NETWORK", new[] {
                ("--net-monitor", "Scan active connections, flag suspicious"),
                ("--hosts-block", "Block telemetry domains in hosts file"),
                ("--hosts-unblock", "Remove all DTSCO blocks from hosts"),
                ("--hosts-status", "Show currently blocked domains")
            });

            PrintHelpSection("PLUGINS", new[] {
                ("--startup-scan", "Analyze startup items + boot impact"),
                ("--disk-scan", "Scan reclaimable disk space"),
                ("--disk-clean", "Clean all temp/cache/logs"),
                ("--privacy-scan", "Check privacy settings status"),
                ("--privacy-harden", "Apply all privacy hardening tweaks")
            });

            PrintHelpSection("DEPENDENCIES", new[] {
                ("--deps <service>", "Show full dependency tree"),
                ("--deps-check <svc>", "Check if safe to disable")
            });

            PrintHelpSection("CONFIG", new[] {
                ("--enforce", "Run one enforcement pass"),
                ("--export <path>", "Export config to file"),
                ("--import <path>", "Import config from file"),
                ("--codex-update <url>", "Fetch codex from remote URL")
            });

            PrintHelpSection("SOVEREIGNTY ENGINE", new[] {
                ("--sovereignty", "Full sovereignty pass (GPO+DISM+hive)"),
                ("--gpo-apply [preset]", "Apply all GPOs or a specific preset"),
                ("--gpo-status", "Show current GPO enforcement status"),
                ("--gpo-remove <preset>", "Remove a specific GPO preset"),
                ("--dism-list", "List provisioned AppX packages"),
                ("--dism-remove <name>", "Remove provisioned package via DISM"),
                ("--ti-run <cmd> [args]", "Run any command as TrustedInstaller"),
                ("--take-ownership <path>", "Take ownership of file/folder"),
                ("--debloat-default", "Debloat default user profile hive")
            });

            PrintHelpSection("AI INTERFACE", new[] {
                ("--ai-start", "Start AI command relay (background watcher)"),
                ("--ai-stop", "Stop AI interface"),
                ("--ai-status", "Check AI interface status + auth token"),
                ("--ai-token", "Print auth token for AI agents")
            });

            PrintHelpSection("TERMINAL", new[] {
                ("clear", "Clear terminal output"),
                ("history", "Show command history"),
                ("<cmd> --help", "Show detailed help for a command")
            });
        }

        private void PrintHelpSection(string title, (string cmd, string desc)[] items)
        {
            AppendColored($"  // {title}\n", Color.FromArgb(255, 0, 100));
            foreach (var (cmd, desc) in items)
            {
                AppendColored($"    {cmd,-25}", Color.FromArgb(0, 255, 200));
                AppendColored($"{desc}\n", Color.FromArgb(150, 150, 150));
            }
            AppendColored("\n", Color.White);
        }

        private void ShowCommandHelp(string cmd)
        {
            var help = cmd.ToLower() switch
            {
                "--scan" => ("SCAN SYSTEM",
                    "Loads the codex, scans all services/tasks/registry/apps/firewall/startup.\n" +
                    "Reports item count, active bloat, grey items, and drift detection.\n" +
                    "Output: ITEM|type|name|category|status|description per item."),

                "--deep-scan" => ("DEEP SCAN",
                    "Heuristic analysis for unknown items NOT in the codex.\n" +
                    "Checks: binary path, digital signature, network activity, file dates, task frequency.\n" +
                    "Scores 0-100. Score >= 80 = BLOAT, >= 40 = GREY, < 40 = ignored.\n" +
                    "Output: SCORED|score|category|type|name|sig|net|breakdown"),

                "--disable" => ("DISABLE",
                    "Usage: --disable <name>\n" +
                    "Disables a service/task/app by exact name. Creates backup first.\n" +
                    "Adds enforcement rule so it stays disabled.\n" +
                    "For apps: removes user package + provisioned package.\n" +
                    "Example: --disable DiagTrack"),

                "--nuke-bloat" => ("NUKE ALL BLOAT",
                    "Disables ALL items categorized as BLOAT in the codex.\n" +
                    "Creates backup first. Adds enforcement rules for all.\n" +
                    "Auto-restarts explorer if taskbar items are affected."),

                "--kill" => ("KILL PROCESS",
                    "Usage: --kill <processname>\n" +
                    "Kills all instances of a process by name (no .exe needed).\n" +
                    "Example: --kill Widgets"),

                "--deps" => ("DEPENDENCY TREE",
                    "Usage: --deps <servicename>\n" +
                    "Shows full dependency chain: what it depends on, what depends on it.\n" +
                    "Shows optimal disable order (dependents first).\n" +
                    "Example: --deps Audiosrv"),

                "--deps-check" => ("DEPENDENCY SAFETY CHECK",
                    "Usage: --deps-check <servicename>\n" +
                    "Checks if it's safe to disable a service.\n" +
                    "Returns: SAFE (no dependents), WARN (non-core dependents), DANGER (core dependents).\n" +
                    "Example: --deps-check Dhcp"),

                "--hosts-block" => ("HOSTS FILE BLOCKER",
                    "Adds 50+ known telemetry domains to Windows hosts file as 0.0.0.0.\n" +
                    "DNS-level block — even if a service restarts, it can't resolve the domain.\n" +
                    "Auto-flushes DNS cache after changes."),

                "--privacy-scan" => ("PRIVACY SCAN",
                    "Checks 19 privacy settings across: ADS, LOCATION, CAMERA, MIC, HISTORY,\n" +
                    "SEARCH, SYNC, SPEECH, INPUT, NETWORK.\n" +
                    "Reports HARDENED vs EXPOSED for each."),

                "--privacy-harden" => ("PRIVACY HARDEN",
                    "Applies all 19 privacy tweaks at once.\n" +
                    "Disables: ad tracking, location, camera/mic background access,\n" +
                    "activity history, bing search, clipboard sync, speech data, and more."),

                "--net-monitor" => ("NETWORK MONITOR",
                    "Scans active TCP/UDP connections via netstat.\n" +
                    "Cross-refs with known telemetry process names.\n" +
                    "Flags suspicious: telemetry processes + system processes phoning out.\n" +
                    "Output: SUSPICIOUS|process|pid|address|state|reason"),

                "--sovereignty" => ("SOVEREIGNTY ENGINE",
                    "Executes a full system sovereignty pass:\n" +
                    "  1. Apply 19 Group Policy presets (telemetry, Copilot, Widgets, etc.)\n" +
                    "  2. DISM image surgery — remove provisioned bloat packages\n" +
                    "  3. Debloat default user profile hive\n" +
                    "  4. Force gpupdate\n" +
                    "Settings survive Windows Updates. This is the nuclear option."),

                "--gpo-apply" => ("GPO APPLY",
                    "Usage: --gpo-apply [preset_id]\n" +
                    "Apply all 19 GPO presets or a specific one.\n" +
                    "Presets: gpo_telemetry_off, gpo_copilot_off, gpo_widgets_off,\n" +
                    "  gpo_onedrive_off, gpo_wu_no_auto, gpo_edge_startup_boost, etc.\n" +
                    "Use --gpo-status to see all presets and their current state."),

                "--gpo-status" => ("GPO STATUS",
                    "Shows the current enforcement state of all 19 GPO presets.\n" +
                    "SET=value means the GPO is active. NOT_SET means not applied."),

                "--ti-run" => ("TRUSTEDINSTALLER RUN",
                    "Usage: --ti-run <command> [args]\n" +
                    "Runs any command under TrustedInstaller's security context.\n" +
                    "TI has higher privileges than SYSTEM — can modify protected files,\n" +
                    "registry keys, and scheduled tasks that even admin can't touch.\n" +
                    "Example: --ti-run schtasks /Change /TN \"\\Microsoft\\...\" /Disable"),

                "--take-ownership" => ("TAKE OWNERSHIP",
                    "Usage: --take-ownership <path> [--dir]\n" +
                    "Takes ownership and grants admin full control.\n" +
                    "If admin takeown fails, auto-escalates to TrustedInstaller.\n" +
                    "Add --dir for recursive directory ownership.\n" +
                    "Example: --take-ownership C:\\Windows\\SystemApps\\Edge"),

                "--dism-list" => ("DISM LIST",
                    "Lists all provisioned AppX packages baked into the Windows image.\n" +
                    "Provisioned = reinstalled for every new user account.\n" +
                    "Remove with --dism-remove to prevent bloat from returning."),

                "--dism-remove" => ("DISM REMOVE",
                    "Usage: --dism-remove <packagename>\n" +
                    "Removes a provisioned package at the Windows image level.\n" +
                    "Package won't reinstall after feature updates.\n" +
                    "Example: --dism-remove Microsoft.BingNews"),

                "--debloat-default" => ("DEBLOAT DEFAULT PROFILE",
                    "Loads C:\\Users\\Default\\NTUSER.DAT and applies debloat tweaks.\n" +
                    "Every new user account created after this gets a clean profile:\n" +
                    "  - No silent app installs\n" +
                    "  - No suggestions/tips\n" +
                    "  - No ad tracking\n" +
                    "  - No Widgets/Copilot buttons\n" +
                    "  - Privacy defaults applied"),

                _ => ("UNKNOWN COMMAND", $"No detailed help available for '{cmd}'.\nType --help for the full command list.")
            };

            AppendColored($"\n  // {help.Item1}\n", Color.FromArgb(255, 0, 100));
            AppendColored($"  {help.Item2}\n\n", Color.FromArgb(150, 150, 150));
        }

        public void AppendColored(string text, Color color)
        {
            _output.SelectionStart = _output.TextLength;
            _output.SelectionLength = 0;
            _output.SelectionColor = color;
            _output.AppendText(text);
            _output.ScrollToCaret();
        }

        public void FocusInput()
        {
            _input.Focus();
        }
    }
}
