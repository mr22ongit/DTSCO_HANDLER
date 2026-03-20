using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DSTCO
{
    public static class CliHandler
    {
        private static Codex? _codex;
        private static string _codexPath = "";

        public static int Run(string[] args)
        {
            if (args.Length == 0 || args[0] == "--help")
                return ShowHelp();

            // Find codex
            _codexPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "codex.json");
            if (!File.Exists(_codexPath))
            {
                _codexPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "vm_swapspace", "claude_space", "DSTCO", "codex.json");
            }

            var settings = DstcoSettings.Load();
            if (!string.IsNullOrEmpty(settings.CodexPath) && File.Exists(settings.CodexPath))
                _codexPath = settings.CodexPath;

            var cmd = args[0].ToLower();

            return cmd switch
            {
                "--scan" => CmdScan(),
                "--deep-scan" => CmdDeepScan(),
                "--disable" => CmdDisable(args),
                "--enable" => CmdEnable(args),
                "--nuke-bloat" => CmdNukeBloat(),
                "--status" => CmdStatus(),
                "--list" => CmdList(args),
                "--enforce" => CmdEnforce(),
                "--export" => CmdExport(args),
                "--import" => CmdImport(args),
                "--net-monitor" => CmdNetMonitor(),
                "--codex-update" => CmdCodexUpdate(args),
                "--hosts-block" => CmdHostsBlock(),
                "--hosts-unblock" => CmdHostsUnblock(),
                "--hosts-status" => CmdHostsStatus(),
                "--startup-scan" => CmdStartupScan(),
                "--disk-scan" => CmdDiskScan(),
                "--disk-clean" => CmdDiskClean(),
                "--privacy-scan" => CmdPrivacyScan(),
                "--privacy-harden" => CmdPrivacyHarden(),
                "--kill" => CmdKill(args),
                "--restart-explorer" => CmdRestartExplorer(),
                "--diagnostics" => CmdDiagnostics(),
                "--deps" => CmdDeps(args),
                "--deps-check" => CmdDepsCheck(args),
                "--enforce-only" => CmdEnforce(),
                "--sovereignty" => CmdSovereignty(),
                "--gpo-apply" => CmdGpoApply(args),
                "--gpo-status" => CmdGpoStatus(),
                "--gpo-remove" => CmdGpoRemove(args),
                "--dism-list" => CmdDismList(),
                "--dism-remove" => CmdDismRemove(args),
                "--ti-run" => CmdTiRun(args),
                "--take-ownership" => CmdTakeOwnership(args),
                "--debloat-default" => CmdDebloatDefault(),
                "--ai-start" => CmdAiStart(),
                "--ai-stop" => CmdAiStop(),
                "--ai-status" => CmdAiStatus(),
                "--ai-token" => CmdAiToken(),
                _ => ShowHelp()
            };
        }

        private static bool LoadCodex()
        {
            try
            {
                _codex = CodexLoader.Load(_codexPath);
                return true;
            }
            catch (Exception ex)
            {
                Out($"ERROR: Failed to load codex: {ex.Message}");
                return false;
            }
        }

        // =========================================================
        // COMMANDS
        // =========================================================

        private static int CmdScan()
        {
            if (!LoadCodex()) return 1;

            var items = Scanner.ScanAll(_codex!);
            var bloatActive = items.Count(i => i.Category == ItemCategory.BLOAT &&
                (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed));
            var greyActive = items.Count(i => i.Category == ItemCategory.GREY &&
                (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed));
            var disabled = items.Count(i => i.Status == ItemStatus.Disabled || i.Status == ItemStatus.NotFound);

            Out($"SCAN_COMPLETE");
            Out($"TOTAL={items.Count}");
            Out($"BLOAT_ACTIVE={bloatActive}");
            Out($"GREY_ACTIVE={greyActive}");
            Out($"DISABLED={disabled}");

            // Drift detection
            var drifted = UpdateGuard.DetectDrift(items);
            if (drifted.Count > 0)
            {
                Out($"DRIFT_DETECTED={drifted.Count}");
                foreach (var d in drifted)
                    Out($"DRIFT|{d.Type}|{d.Name}|expected={d.ExpectedState}|actual={d.ActualState}");
            }

            // Output all items
            foreach (var item in items)
                Out($"ITEM|{item.Type}|{item.Name}|{item.Category}|{item.Status}|{item.Description}");

            return 0;
        }

        private static int CmdDeepScan()
        {
            if (!LoadCodex()) return 1;

            Out("DEEP_SCAN_RUNNING...");
            var scored = LiveScannerV2.FullScan(_codex!);

            Out($"DEEP_SCAN_COMPLETE");
            Out($"SUSPICIOUS_ITEMS={scored.Count}");

            foreach (var item in scored.OrderByDescending(i => i.Score))
                Out($"SCORED|{item.Score}|{item.SuggestedCategory}|{item.Type}|{item.Name}|{item.SignatureStatus}|net={item.HasNetworkActivity}|{item.ScoreBreakdown}");

            return 0;
        }

        private static int CmdDisable(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --disable requires a name. Usage: --disable <servicename>"); return 1; }
            if (!LoadCodex()) return 1;

            var name = args[1];
            var items = Scanner.ScanAll(_codex!);
            var item = items.FirstOrDefault(i => i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (item == null) { Out($"ERROR: Item '{name}' not found in scan results."); return 1; }

            ActionEngine.CreateBackup(items, _codex!);

            LogEntry log = item.Type switch
            {
                "service" => ActionEngine.DisableService(item.Name),
                "task" => ActionEngine.DisableScheduledTask(item.RawPath),
                "registry" => DisableRegistryFromCli(item),
                "appx" => ActionEngine.RemoveAppxPackage(item.Name),
                "firewall" => ActionEngine.BlockFirewallRule(item.Name),
                _ => new LogEntry { Success = false, Details = $"Unsupported type: {item.Type}" }
            };

            if (log.Success)
            {
                // Add enforcement rule
                var rule = new EnforcementRule
                {
                    ItemId = item.Id, Type = item.Type,
                    Name = item.Name, RawPath = item.RawPath,
                    DesiredState = "disabled"
                };
                Enforcer.AddRule(rule);
                Out($"OK|DISABLED|{item.Type}|{item.Name}");
                return 0;
            }
            else
            {
                Out($"FAIL|{item.Name}|{log.Details}");
                return 1;
            }
        }

        private static int CmdEnable(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --enable requires a name."); return 1; }

            var name = args[1];

            // Try to restore service
            var log = ActionEngine.RestoreService(name, "3"); // demand start
            Enforcer.RemoveRule($"svc_{name}");

            if (log.Success)
            {
                Out($"OK|ENABLED|service|{name}");
                return 0;
            }

            // Try as task
            log = ActionEngine.RestoreScheduledTask($"\\Microsoft\\Windows\\{name}");
            Enforcer.RemoveRule($"task_{name}");

            Out(log.Success ? $"OK|ENABLED|task|{name}" : $"FAIL|{name}|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdNukeBloat()
        {
            if (!LoadCodex()) return 1;

            var items = Scanner.ScanAll(_codex!);
            var bloat = items.Where(i => i.Category == ItemCategory.BLOAT &&
                (i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed))
                .ToList();

            if (bloat.Count == 0) { Out("OK|NO_ACTIVE_BLOAT"); return 0; }

            ActionEngine.CreateBackup(items, _codex!);

            // Use action chain for proper sequencing (process kills, explorer restart)
            var report = ActionChainEngine.PreviewActions(bloat, _codex);
            Out($"ACTIONS_PLANNED={report.TotalActions}|disable={report.DisableCount}|delete={report.DeleteCount}|kill={report.KillCount}");

            // Execute registry items directly (action chain doesn't handle codex context)
            int regSuccess = 0, regFail = 0;
            foreach (var item in bloat.Where(i => i.Type == "registry"))
            {
                var log = DisableRegistryFromCli(item);
                if (log.Success) regSuccess++; else regFail++;
                Out($"{(log.Success ? "OK" : "FAIL")}|registry|{item.Name}");
            }

            // Execute the chain for everything else
            var (chainSuccess, chainFail) = ActionChainEngine.ExecuteChain(report.Steps);

            // Add enforcement rules for non-appx items
            foreach (var item in bloat.Where(i => i.Type != "appx"))
            {
                var rule = new EnforcementRule
                {
                    ItemId = item.Id, Type = item.Type,
                    Name = item.Name, RawPath = item.RawPath,
                    DesiredState = "disabled"
                };
                Enforcer.AddRule(rule);
            }

            foreach (var step in report.Steps)
                Out($"{(step.Destructive ? "DEL" : "OK")}|{step.Action}|{step.Target}");

            Out($"NUKE_COMPLETE|success={chainSuccess + regSuccess}|fail={chainFail + regFail}");
            return 0;
        }

        private static int CmdStatus()
        {
            if (!LoadCodex()) return 1;

            var items = Scanner.ScanAll(_codex!);
            var policy = Enforcer.LoadPolicy();

            Out($"CODEX_VERSION={_codex!.Version}");
            Out($"CODEX_PATH={_codexPath}");
            Out($"TOTAL_ITEMS={items.Count}");
            Out($"BLOAT_ACTIVE={items.Count(i => i.Category == ItemCategory.BLOAT && i.Status != ItemStatus.Disabled && i.Status != ItemStatus.NotFound)}");
            Out($"GREY_ACTIVE={items.Count(i => i.Category == ItemCategory.GREY && i.Status != ItemStatus.Disabled && i.Status != ItemStatus.NotFound)}");
            Out($"ENFORCEMENT_RULES={policy.Rules.Count}");
            Out($"DRIFT={UpdateGuard.DetectDrift(items).Count}");

            return 0;
        }

        private static int CmdList(string[] args)
        {
            if (!LoadCodex()) return 1;

            var filter = args.Length > 1 ? args[1].ToLower() : "all";
            var items = Scanner.ScanAll(_codex!);

            var filtered = filter switch
            {
                "bloat" => items.Where(i => i.Category == ItemCategory.BLOAT).ToList(),
                "grey" => items.Where(i => i.Category == ItemCategory.GREY).ToList(),
                "active" => items.Where(i => i.Status == ItemStatus.Running || i.Status == ItemStatus.Enabled || i.Status == ItemStatus.Installed).ToList(),
                "disabled" => items.Where(i => i.Status == ItemStatus.Disabled || i.Status == ItemStatus.NotFound).ToList(),
                _ => items
            };

            Out($"LIST|filter={filter}|count={filtered.Count}");
            foreach (var item in filtered)
                Out($"{item.Type}|{item.Name}|{item.Category}|{item.Status}");

            return 0;
        }

        private static int CmdEnforce()
        {
            var policy = Enforcer.LoadPolicy();
            if (policy.Rules.Count == 0) { Out("OK|NO_RULES"); return 0; }

            int enforced = 0;
            foreach (var rule in policy.Rules)
            {
                try
                {
                    switch (rule.Type)
                    {
                        case "service":
                            using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                                $@"SYSTEM\CurrentControlSet\Services\{rule.Name}"))
                            {
                                if (key != null)
                                {
                                    var startType = (int)(key.GetValue("Start") ?? 3);
                                    if (startType != 4)
                                    {
                                        ActionEngine.DisableService(rule.Name);
                                        Out($"ENFORCED|service|{rule.Name}");
                                        enforced++;
                                    }
                                }
                            }
                            break;
                        case "task":
                            ActionEngine.DisableScheduledTask(rule.RawPath);
                            enforced++;
                            Out($"ENFORCED|task|{rule.Name}");
                            break;
                    }
                }
                catch { }
            }

            Out($"ENFORCE_COMPLETE|rules={policy.Rules.Count}|enforced={enforced}");
            return 0;
        }

        private static int CmdExport(string[] args)
        {
            var path = args.Length > 1 ? args[1] : "dtsco_config.dtsco.json";
            var policy = Enforcer.LoadPolicy();
            var settings = DstcoSettings.Load();

            var export = new { ExportDate = DateTime.Now, Version = "1.0", Rules = policy.Rules, Settings = settings };
            var json = JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);

            Out($"OK|EXPORTED|rules={policy.Rules.Count}|path={path}");
            return 0;
        }

        private static int CmdImport(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --import requires a file path."); return 1; }
            var path = args[1];
            if (!File.Exists(path)) { Out($"ERROR: File not found: {path}"); return 1; }

            try
            {
                var json = File.ReadAllText(path);
                var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("Rules", out var rulesEl))
                {
                    var rules = JsonSerializer.Deserialize<List<EnforcementRule>>(rulesEl.GetRawText());
                    if (rules != null)
                    {
                        var policy = Enforcer.LoadPolicy();
                        foreach (var rule in rules)
                        {
                            policy.Rules.RemoveAll(r => r.ItemId == rule.ItemId);
                            policy.Rules.Add(rule);
                        }
                        Enforcer.SavePolicy(policy);
                        Out($"OK|IMPORTED|rules={rules.Count}");
                        return 0;
                    }
                }
                Out("ERROR: No rules found in file.");
                return 1;
            }
            catch (Exception ex)
            {
                Out($"ERROR: {ex.Message}");
                return 1;
            }
        }

        private static int CmdNetMonitor()
        {
            var connections = NetMonitor.ScanConnections();
            var suspicious = NetMonitor.GetSuspiciousOnly(connections);
            var outbound = NetMonitor.GetAllOutbound(connections);

            Out($"NET_SCAN|total={connections.Count}|outbound={outbound.Count}|suspicious={suspicious.Count}");

            foreach (var conn in suspicious)
                Out($"SUSPICIOUS|{conn.ProcessName}|pid={conn.ProcessId}|{conn.RemoteAddress}|{conn.State}|{conn.Reason}");

            return 0;
        }

        private static int CmdCodexUpdate(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --codex-update requires a URL."); return 1; }

            try
            {
                using var http = new System.Net.Http.HttpClient();
                var json = http.GetStringAsync(args[1]).Result;
                JsonDocument.Parse(json); // validate
                File.WriteAllText(_codexPath, json);
                Out($"OK|CODEX_UPDATED|path={_codexPath}");
                return 0;
            }
            catch (Exception ex)
            {
                Out($"ERROR: {ex.Message}");
                return 1;
            }
        }

        private static int CmdHostsBlock()
        {
            try
            {
                var (added, skipped) = HostsBlocker.BlockAllTelemetry();
                Out($"OK|HOSTS_BLOCKED|added={added}|skipped={skipped}|dns_flushed=true");
                return 0;
            }
            catch (Exception ex) { Out($"ERROR: {ex.Message}"); return 1; }
        }

        private static int CmdHostsUnblock()
        {
            try
            {
                var removed = HostsBlocker.UnblockAll();
                Out($"OK|HOSTS_UNBLOCKED|removed={removed}|dns_flushed=true");
                return 0;
            }
            catch (Exception ex) { Out($"ERROR: {ex.Message}"); return 1; }
        }

        private static int CmdHostsStatus()
        {
            var blocked = HostsBlocker.GetBlockedDomains();
            Out($"HOSTS_STATUS|blocked={blocked.Count}|available={HostsBlocker.TelemetryDomains.Length}");
            foreach (var d in blocked) Out($"BLOCKED|{d}");
            return 0;
        }

        // Registry disable with codex context
        private static LogEntry DisableRegistryFromCli(ScannedItem item)
        {
            if (_codex == null) return new LogEntry { Success = false, Details = "No codex loaded" };

            var regId = item.Id.Replace("reg_", "");
            var codexReg = _codex.RegistryTweaks.FirstOrDefault(r => r.Id == regId);
            if (codexReg == null) return new LogEntry { Success = false, Details = $"Registry ID '{regId}' not found in codex" };

            object value = codexReg.DisableValue.ValueKind == System.Text.Json.JsonValueKind.Number
                ? codexReg.DisableValue.GetInt32()
                : (object)(codexReg.DisableValue.GetString() ?? "");

            var hivePath = (codexReg.IsHKLM ? "HKLM:\\" : "HKCU:\\") + codexReg.CleanPath;
            return ActionEngine.SetRegistryValue(hivePath, codexReg.Name, value);
        }

        private static int CmdDiagnostics()
        {
            Out("DIAGNOSTICS_RUNNING...");
            var results = SystemDiagnostics.RunAll();

            int ok = results.Count(r => r.Status == "OK");
            int warn = results.Count(r => r.Status == "WARN");
            int danger = results.Count(r => r.Status == "DANGER");

            Out($"DIAGNOSTICS_COMPLETE|total={results.Count}|ok={ok}|warn={warn}|danger={danger}");

            string currentCat = "";
            foreach (var r in results)
            {
                if (r.Category != currentCat)
                {
                    currentCat = r.Category;
                    Out($"// {currentCat}");
                }
                Out($"DIAG|{r.Status}|{r.Name}|{r.Value}");
                if (!string.IsNullOrEmpty(r.Details))
                    Out($"  >> {r.Details}");
            }

            return 0;
        }

        private static int CmdRestartExplorer()
        {
            var log = ActionEngine.RestartExplorer();
            Out(log.Success ? $"OK|EXPLORER_RESTARTED" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdKill(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --kill requires a process name."); return 1; }
            var log = ActionEngine.KillProcess(args[1]);
            Out(log.Success ? $"OK|KILLED|{args[1]}|{log.Details}" : $"FAIL|{args[1]}|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdDeps(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --deps requires a service name."); return 1; }

            LoadCodex();
            DependencyGraph.Build(_codex);

            var name = args[1];
            var node = DependencyGraph.GetNode(name);
            if (node == null) { Out($"ERROR: Service '{name}' not found."); return 1; }

            Out($"SERVICE={node.Name}|display={node.DisplayName}");
            Out($"DEPENDS_ON={string.Join(",", node.DependsOn)}");
            Out($"DEPENDED_BY={string.Join(",", node.DependedBy)}");

            var allDeps = DependencyGraph.GetAllDependencies(name);
            var allDependents = DependencyGraph.GetAllDependents(name);
            Out($"FULL_DEPENDENCY_CHAIN={string.Join(",", allDeps)}");
            Out($"FULL_DEPENDENT_CHAIN={string.Join(",", allDependents)}");
            Out($"DISABLE_ORDER={string.Join(" -> ", DependencyGraph.GetDisableOrder(name))}");

            return 0;
        }

        private static int CmdDepsCheck(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --deps-check requires a service name."); return 1; }

            LoadCodex();
            DependencyGraph.Build(_codex);

            var warning = DependencyGraph.AnalyzeDisable(args[1]);
            Out($"DEPS_CHECK|{warning.Severity}|{warning.TargetService}|affected={warning.AffectedServices.Count}");
            Out($"MESSAGE={warning.Message}");
            if (warning.AffectedServices.Count > 0)
                Out($"AFFECTED={string.Join(",", warning.AffectedServices)}");

            return 0;
        }

        private static int CmdStartupScan()
        {
            var entries = StartupOptimizer.ScanStartup();
            Out($"STARTUP_ITEMS={entries.Count}");
            foreach (var e in entries)
                Out($"STARTUP|{e.Impact}|{e.Name}|{e.Location}|{e.FileSizeKB}KB|{e.Reason}");
            return 0;
        }

        private static int CmdDiskScan()
        {
            var targets = DiskCleaner.Scan();
            long totalMB = targets.Sum(t => t.SizeMB);
            Out($"DISK_SCAN|targets={targets.Count}|total_reclaimable={totalMB}MB");
            foreach (var t in targets)
                Out($"DISK|{t.Category}|{t.Name}|{t.SizeMB}MB|{t.FileCount}_files|{t.Path}");
            return 0;
        }

        private static int CmdDiskClean()
        {
            var targets = DiskCleaner.Scan();
            if (targets.Count == 0) { Out("OK|NOTHING_TO_CLEAN"); return 0; }

            int totalDeleted = 0, totalFailed = 0;
            long totalFreed = 0;

            foreach (var t in targets)
            {
                var (deleted, failed, freedMB) = DiskCleaner.Clean(t);
                totalDeleted += deleted;
                totalFailed += failed;
                totalFreed += freedMB;
                Out($"CLEANED|{t.Name}|deleted={deleted}|failed={failed}|freed={freedMB}MB");
            }

            Out($"DISK_CLEAN_COMPLETE|deleted={totalDeleted}|failed={totalFailed}|freed={totalFreed}MB");
            return 0;
        }

        private static int CmdPrivacyScan()
        {
            var tweaks = PrivacyHardener.ScanAll();
            var hardened = tweaks.Count(t => t.IsHardened);
            Out($"PRIVACY_SCAN|total={tweaks.Count}|hardened={hardened}|exposed={tweaks.Count - hardened}");
            foreach (var t in tweaks)
                Out($"PRIVACY|{(t.IsHardened ? "HARDENED" : "EXPOSED")}|{t.Category}|{t.Name}|{t.Description}");
            return 0;
        }

        private static int CmdPrivacyHarden()
        {
            var (applied, failed) = PrivacyHardener.HardenAll();
            Out($"PRIVACY_HARDENED|applied={applied}|failed={failed}");
            return 0;
        }

        // =========================================================
        // SOVEREIGNTY COMMANDS
        // =========================================================

        private static int CmdSovereignty()
        {
            Out("SOVEREIGNTY_PASS_RUNNING...");
            var logs = ActionEngine.RunSovereigntyPass();
            int ok = logs.Count(l => l.Success);
            int fail = logs.Count(l => !l.Success);

            foreach (var log in logs)
                Out($"{(log.Success ? "OK" : "FAIL")}|{log.Details}");

            Out($"SOVEREIGNTY_COMPLETE|success={ok}|fail={fail}");
            return 0;
        }

        private static int CmdGpoApply(string[] args)
        {
            if (args.Length > 1)
            {
                var log = ActionEngine.ApplyGpo(args[1]);
                Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
                return log.Success ? 0 : 1;
            }

            var logs = ActionEngine.ApplyAllGpos();
            int ok = logs.Count(l => l.Success);
            Out($"GPO_APPLIED|total={logs.Count}|success={ok}|fail={logs.Count - ok}");
            return 0;
        }

        private static int CmdGpoStatus()
        {
            var status = ActionEngine.GetGpoStatus();
            Out($"GPO_STATUS|total={status.Count}");
            foreach (var kvp in status)
                Out($"GPO|{kvp.Key}|{kvp.Value}");
            return 0;
        }

        private static int CmdGpoRemove(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --gpo-remove requires a preset ID. Use --gpo-status to list."); return 1; }
            var log = ActionEngine.RemoveGpo(args[1]);
            Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdDismList()
        {
            Out("DISM_PROVISIONED_PACKAGES:");
            var packages = ActionEngine.DismListProvisionedPackages();
            Out($"TOTAL={packages.Count}");
            foreach (var pkg in packages)
                Out($"PROVISIONED|{pkg}");
            return 0;
        }

        private static int CmdDismRemove(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --dism-remove requires a package name."); return 1; }
            var log = ActionEngine.DismRemoveProvisionedPackage(args[1]);
            Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdTiRun(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --ti-run requires a command. Usage: --ti-run <command> [args]"); return 1; }
            var cmd = args[1];
            var cmdArgs = args.Length > 2 ? string.Join(" ", args.Skip(2)) : "";
            var log = ActionEngine.RunAsTrustedInstaller(cmd, cmdArgs, cmd);
            Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdTakeOwnership(string[] args)
        {
            if (args.Length < 2) { Out("ERROR: --take-ownership requires a path."); return 1; }
            var isDir = args.Length > 2 && args[2].Equals("--dir", StringComparison.OrdinalIgnoreCase);
            var log = ActionEngine.TakeOwnership(args[1], !isDir);
            Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        private static int CmdDebloatDefault()
        {
            Out("DEBLOATING_DEFAULT_PROFILE...");
            var log = ActionEngine.DebloatDefaultProfile();
            Out(log.Success ? $"OK|{log.Details}" : $"FAIL|{log.Details}");
            return log.Success ? 0 : 1;
        }

        // =========================================================
        // AI INTERFACE COMMANDS
        // =========================================================

        private static int CmdAiStart()
        {
            if (AiInterface.IsRunning) { Out("AI_INTERFACE|ALREADY_RUNNING"); return 0; }
            AiInterface.Start();
            Out($"AI_INTERFACE|STARTED|token={AiInterface.GetToken()}");
            Out("AI is now watching for commands. Use --ai-token to get the auth token.");
            Out("Manifest written to ai_manifest.json — any AI can read it for capability discovery.");

            // Keep running in foreground for CLI mode
            Out("Press Ctrl+C to stop.");
            while (AiInterface.IsRunning)
                System.Threading.Thread.Sleep(1000);
            return 0;
        }

        private static int CmdAiStop()
        {
            AiInterface.Stop();
            Out("AI_INTERFACE|STOPPED");
            return 0;
        }

        private static int CmdAiStatus()
        {
            Out($"AI_INTERFACE|running={AiInterface.IsRunning}|token={AiInterface.GetToken()}");
            return 0;
        }

        private static int CmdAiToken()
        {
            Out(AiInterface.GetToken());
            return 0;
        }

        private static int ShowHelp()
        {
            Out("DTSCO_HANDLER v1.1 — CLI Interface");
            Out("═══════════════════════════════════");
            Out("  --scan                   Scan system, report status");
            Out("  --deep-scan              Heuristic scan for unknown threats");
            Out("  --disable <name>         Disable a service/task/app by name");
            Out("  --enable <name>          Re-enable a service/task");
            Out("  --nuke-bloat             Disable all active BLOAT items");
            Out("  --status                 Quick system status summary");
            Out("  --list [bloat|grey|all]  List items by category");
            Out("  --enforce                Run one enforcement pass");
            Out("  --export <path>          Export config to file");
            Out("  --import <path>          Import config from file");
            Out("  --net-monitor            Scan network connections");
            Out("  --codex-update <url>     Fetch codex from remote URL");
            Out("  --hosts-block            Block all telemetry in hosts file");
            Out("  --hosts-unblock          Remove all DTSCO blocks from hosts");
            Out("  --hosts-status           Show currently blocked domains");
            Out("  --startup-scan           Analyze startup items + impact");
            Out("  --disk-scan              Scan reclaimable disk space");
            Out("  --disk-clean             Clean all temp/cache/logs");
            Out("  --privacy-scan           Check privacy settings status");
            Out("  --privacy-harden         Apply all privacy hardening tweaks");
            Out("  --kill <process>         Kill a running process by name");
            Out("  --diagnostics            Full system diagnostics report");
            Out("  --restart-explorer       Restart explorer (apply taskbar changes)");
            Out("  --deps <service>         Show dependency tree for a service");
            Out("  --deps-check <service>   Check if safe to disable a service");
            Out("  --help                   Show this help");
            Out("");
            Out("  // SOVEREIGNTY ENGINE");
            Out("  --sovereignty            Full sovereignty pass (GPO+DISM+hive)");
            Out("  --gpo-apply [preset]     Apply all GPOs or a specific preset");
            Out("  --gpo-status             Show current GPO enforcement status");
            Out("  --gpo-remove <preset>    Remove a specific GPO preset");
            Out("  --dism-list              List provisioned AppX packages");
            Out("  --dism-remove <name>     Remove provisioned package via DISM");
            Out("  --ti-run <cmd> [args]    Run command as TrustedInstaller");
            Out("  --take-ownership <path>  Take ownership of file/folder");
            Out("  --debloat-default        Debloat default user profile hive");
            Out("");
            Out("  // AI INTERFACE");
            Out("  --ai-start               Start AI command relay (foreground)");
            Out("  --ai-stop                Stop AI interface");
            Out("  --ai-status              Check AI interface status + token");
            Out("  --ai-token               Print auth token for AI agents");
            Out("");
            Out("No args = launch GUI mode");
            return 0;
        }

        private static readonly string OutputFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO", "cli_output.txt");

        private static readonly List<string> _outputBuffer = new();

        private static void Out(string msg)
        {
            Console.WriteLine(msg);
            _outputBuffer.Add(msg);
            // Write to file after each line so results are always accessible
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(OutputFile)!);
                File.WriteAllLines(OutputFile, _outputBuffer);
            }
            catch { }
        }
    }
}
