using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace DSTCO
{
    // A single step in an action chain
    public class ChainStep
    {
        public string Action { get; set; } = "";       // disable_service, disable_task, set_registry, remove_appx, kill_process, restart_explorer, block_firewall
        public string Target { get; set; } = "";        // service name, task path, process name, etc.
        public string Description { get; set; } = "";   // human readable
        public bool Reversible { get; set; } = true;
        public bool Destructive { get; set; } = false;  // true = deletes something permanently
    }

    // Preview of what will happen before execution
    public class DryRunReport
    {
        public int TotalActions { get; set; }
        public int DisableCount { get; set; }
        public int DeleteCount { get; set; }
        public int RegistryCount { get; set; }
        public int KillCount { get; set; }
        public int FirewallCount { get; set; }
        public bool RequiresExplorerRestart { get; set; }
        public List<ChainStep> Steps { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> SafeItems { get; set; } = new();     // confirmed safe
        public List<string> DestructiveItems { get; set; } = new(); // will be deleted
    }

    public static class ActionChainEngine
    {
        // Known taskbar-related registry names that need explorer restart
        private static readonly string[] TaskbarRegistryNames = {
            "TaskbarDa", "TaskbarMn", "ShowCopilotButton",
            "ShellFeedsTaskbarViewMode", "IsFeedsAvailable",
            "EnableFeeds", "AllowNewsAndInterests"
        };

        // Known processes to kill for specific app removals
        private static readonly Dictionary<string, string[]> AppProcessMap = new(StringComparer.OrdinalIgnoreCase)
        {
            { "MicrosoftWindows.Client.WebExperience", new[] { "Widgets", "WidgetService" } },
            { "Microsoft.WidgetsPlatformRuntime", new[] { "Widgets", "WidgetService" } },
            { "Microsoft.Copilot", new[] { "Microsoft.Copilot" } },
            { "Microsoft.BingSearch", new[] { "SearchHost" } },
            { "Microsoft.XboxGamingOverlay", new[] { "GameBar", "GameBarFTServer" } },
            { "Microsoft.GamingApp", new[] { "XboxPcApp" } },
        };

        // Generate a dry run report for a list of items to disable
        public static DryRunReport PreviewActions(List<ScannedItem> items, Codex? codex = null)
        {
            var report = new DryRunReport();

            foreach (var item in items)
            {
                switch (item.Type)
                {
                    case "service":
                        report.Steps.Add(new ChainStep
                        {
                            Action = "disable_service",
                            Target = item.Name,
                            Description = $"STOP + DISABLE service: {item.Name} ({item.Description})",
                            Reversible = true,
                            Destructive = false
                        });
                        report.DisableCount++;

                        // Check dependency
                        var depWarn = DependencyGraph.AnalyzeDisable(item.Name);
                        if (depWarn.Severity == "DANGER")
                            report.Warnings.Add($"DANGER: {item.Name} — {depWarn.Message}");
                        else if (depWarn.Severity == "WARN")
                            report.Warnings.Add($"WARNING: {item.Name} — {depWarn.Message}");
                        else
                            report.SafeItems.Add($"[service] {item.Name} — safe, no dependents");
                        break;

                    case "task":
                        report.Steps.Add(new ChainStep
                        {
                            Action = "disable_task",
                            Target = item.RawPath,
                            Description = $"DISABLE task: {item.Name}",
                            Reversible = true,
                            Destructive = false
                        });
                        report.DisableCount++;
                        report.SafeItems.Add($"[task] {item.Name} — disabled, not deleted");
                        break;

                    case "registry":
                        report.Steps.Add(new ChainStep
                        {
                            Action = "set_registry",
                            Target = item.RawPath,
                            Description = $"SET registry: {item.Name} = disabled value",
                            Reversible = true,
                            Destructive = false
                        });
                        report.RegistryCount++;

                        if (TaskbarRegistryNames.Any(t => item.Name.Contains(t)))
                            report.RequiresExplorerRestart = true;
                        break;

                    case "appx":
                        // App removal is DESTRUCTIVE
                        report.Steps.Add(new ChainStep
                        {
                            Action = "remove_appx",
                            Target = item.Name,
                            Description = $"DELETE app: {item.Name} (user + provisioned)",
                            Reversible = false,
                            Destructive = true
                        });
                        report.DeleteCount++;
                        report.DestructiveItems.Add($"[app] {item.Name} — WILL BE DELETED (reinstall from Store)");

                        // Add process kills if needed
                        if (AppProcessMap.TryGetValue(item.Name, out var procs))
                        {
                            foreach (var proc in procs)
                            {
                                report.Steps.Add(new ChainStep
                                {
                                    Action = "kill_process",
                                    Target = proc,
                                    Description = $"KILL process: {proc} (required for {item.Name})",
                                    Reversible = false,
                                    Destructive = false
                                });
                                report.KillCount++;
                            }
                        }
                        break;

                    case "firewall":
                        report.Steps.Add(new ChainStep
                        {
                            Action = "block_firewall",
                            Target = item.Name,
                            Description = $"BLOCK firewall rule: {item.Name}",
                            Reversible = true,
                            Destructive = false
                        });
                        report.FirewallCount++;
                        break;
                }
            }

            // Add explorer restart if needed
            if (report.RequiresExplorerRestart)
            {
                report.Steps.Add(new ChainStep
                {
                    Action = "restart_explorer",
                    Target = "explorer.exe",
                    Description = "RESTART explorer.exe (apply taskbar changes)",
                    Reversible = true,
                    Destructive = false
                });
            }

            report.TotalActions = report.Steps.Count;
            return report;
        }

        // Execute all steps in the chain
        public static (int success, int fail) ExecuteChain(List<ChainStep> steps)
        {
            int success = 0, fail = 0;

            foreach (var step in steps)
            {
                bool ok = false;
                switch (step.Action)
                {
                    case "disable_service":
                        ok = ActionEngine.DisableService(step.Target).Success;
                        break;
                    case "disable_task":
                        ok = ActionEngine.DisableScheduledTask(step.Target).Success;
                        break;
                    case "set_registry":
                        // Registry is handled by the normal disable flow
                        ok = true;
                        break;
                    case "remove_appx":
                        ok = ActionEngine.RemoveAppxPackage(step.Target).Success;
                        break;
                    case "kill_process":
                        ok = ActionEngine.KillProcess(step.Target).Success;
                        break;
                    case "block_firewall":
                        ok = ActionEngine.BlockFirewallRule(step.Target).Success;
                        break;
                    case "restart_explorer":
                        ok = ActionEngine.RestartExplorer().Success;
                        break;
                }

                if (ok) success++; else fail++;
            }

            return (success, fail);
        }
    }

    // Protects user-installed apps from accidental deletion
    public static class AppProtection
    {
        // Apps that are NEVER safe to remove (system will break)
        private static readonly HashSet<string> SystemCritical = new(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft.WindowsStore",
            "Microsoft.DesktopAppInstaller",
            "Microsoft.WindowsTerminal",
            "Microsoft.WindowsNotepad",
            "Microsoft.Paint",
            "Microsoft.WindowsCalculator",
            "Microsoft.Windows.Photos",
            "Microsoft.ScreenSketch",
            "Microsoft.WindowsCamera",
            "Microsoft.StorePurchaseApp",
            "Microsoft.VCLibs",
            "Microsoft.NET",
            "Microsoft.UI.Xaml",
            "Microsoft.Services.Store.Engagement",
            "Microsoft.WindowsAppRuntime"
        };

        // Check if an app is safe to remove
        public static (bool safe, string reason) CheckAppSafety(string packageName)
        {
            // Check against system critical list
            foreach (var critical in SystemCritical)
            {
                if (packageName.StartsWith(critical, StringComparison.OrdinalIgnoreCase))
                    return (false, $"SYSTEM CRITICAL: {packageName} is required for Windows to function properly.");
            }

            // Check if it's a runtime/framework dependency
            var lower = packageName.ToLower();
            if (lower.Contains("vclibs") || lower.Contains("framework") ||
                lower.Contains("appruntime") || lower.Contains("ui.xaml") ||
                lower.Contains("dotnet") || lower.Contains("directx"))
                return (false, $"RUNTIME DEPENDENCY: {packageName} is a framework other apps depend on.");

            // Check if it's user-installed (not from Microsoft)
            if (!packageName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) &&
                !packageName.StartsWith("MicrosoftCorporation", StringComparison.OrdinalIgnoreCase) &&
                !packageName.StartsWith("Clipchamp", StringComparison.OrdinalIgnoreCase) &&
                !packageName.StartsWith("MSTeams", StringComparison.OrdinalIgnoreCase))
                return (false, $"USER APP: {packageName} appears to be user-installed. Not Microsoft bloat.");

            return (true, "OK to remove. Can be reinstalled from Microsoft Store.");
        }

        // Check a batch of apps
        public static List<(string name, bool safe, string reason)> CheckBatch(List<string> packageNames)
        {
            return packageNames.Select(p =>
            {
                var (safe, reason) = CheckAppSafety(p);
                return (p, safe, reason);
            }).ToList();
        }
    }
}
