using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.ServiceProcess;
using System.Text.Json;

namespace DSTCO
{
    // Scans the LIVE system to discover items NOT yet in the codex
    public static class LiveScanner
    {
        // Known Microsoft telemetry/bloat keywords to flag suspicious items
        private static readonly string[] SuspiciousKeywords = {
            "telemetry", "diagnostic", "feedback", "ceip", "compat",
            "flighting", "experienc", "collect", "consent", "delivery",
            "copilot", "cortana", "bing", "xbox", "gamebar",
            "widget", "recall", "suggested", "recommend", "tips"
        };

        public struct DiscoveredItem
        {
            public string Type { get; set; }     // service, task, appx
            public string Name { get; set; }
            public string Description { get; set; }
            public string Path { get; set; }     // for tasks
        }

        public static List<DiscoveredItem> DiscoverNewItems(Codex codex)
        {
            var discovered = new List<DiscoveredItem>();

            discovered.AddRange(DiscoverNewServices(codex));
            discovered.AddRange(DiscoverNewTasks(codex));
            discovered.AddRange(DiscoverNewAppx(codex));

            return discovered;
        }

        private static List<DiscoveredItem> DiscoverNewServices(Codex codex)
        {
            var known = new HashSet<string>(codex.Services.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
            var discovered = new List<DiscoveredItem>();

            try
            {
                var services = ServiceController.GetServices();
                foreach (var svc in services)
                {
                    if (known.Contains(svc.ServiceName)) continue;

                    // Check if it looks suspicious
                    var nameLower = svc.ServiceName.ToLower();
                    var displayLower = svc.DisplayName.ToLower();
                    if (SuspiciousKeywords.Any(k => nameLower.Contains(k) || displayLower.Contains(k)))
                    {
                        discovered.Add(new DiscoveredItem
                        {
                            Type = "service",
                            Name = svc.ServiceName,
                            Description = $"[AUTO-DISCOVERED] {svc.DisplayName}"
                        });
                    }
                }
            }
            catch { }

            return discovered;
        }

        private static List<DiscoveredItem> DiscoverNewTasks(Codex codex)
        {
            var known = new HashSet<string>(codex.ScheduledTasks.Select(t => t.Path), StringComparer.OrdinalIgnoreCase);
            var discovered = new List<DiscoveredItem>();

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks",
                    Arguments = "/Query /FO CSV /NH",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = line.Trim().Trim('"').Split("\",\"");
                    if (parts.Length < 1) continue;

                    var taskPath = parts[0].Trim('"');
                    if (known.Contains(taskPath)) continue;

                    // Only flag Microsoft telemetry tasks
                    if (!taskPath.StartsWith("\\Microsoft\\Windows\\", StringComparison.OrdinalIgnoreCase)) continue;

                    var taskNameLower = taskPath.ToLower();
                    if (SuspiciousKeywords.Any(k => taskNameLower.Contains(k)))
                    {
                        discovered.Add(new DiscoveredItem
                        {
                            Type = "task",
                            Name = taskPath.Split('\\').Last(),
                            Description = $"[AUTO-DISCOVERED] {taskPath}",
                            Path = taskPath
                        });
                    }
                }
            }
            catch { }

            return discovered;
        }

        private static List<DiscoveredItem> DiscoverNewAppx(Codex codex)
        {
            var known = new HashSet<string>(codex.AppxPackages.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);
            var discovered = new List<DiscoveredItem>();

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-AppxPackage | Select-Object Name | Format-Table -HideTableHeaders\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var name = line.Trim();
                    if (string.IsNullOrEmpty(name) || known.Contains(name)) continue;

                    // Only flag Microsoft packages that look like bloat
                    if (!name.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase)) continue;

                    var nameLower = name.ToLower();
                    if (SuspiciousKeywords.Any(k => nameLower.Contains(k)))
                    {
                        discovered.Add(new DiscoveredItem
                        {
                            Type = "appx",
                            Name = name,
                            Description = $"[AUTO-DISCOVERED] {name}"
                        });
                    }
                }
            }
            catch { }

            return discovered;
        }
    }
}
