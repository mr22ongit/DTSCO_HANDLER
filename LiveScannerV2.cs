using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using Microsoft.Win32;

namespace DSTCO
{
    public class ScoredItem
    {
        public string Type { get; set; } = "";       // service, task
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string BinaryPath { get; set; } = "";
        public string PathClassification { get; set; } = "";
        public string SignatureStatus { get; set; } = "";
        public DateTime FileCreated { get; set; }
        public bool CreatedAfterUpdate { get; set; }
        public bool HasNetworkActivity { get; set; }
        public string TaskFrequency { get; set; } = "";
        public int Score { get; set; }
        public string ScoreBreakdown { get; set; } = "";
        public string SuggestedCategory { get; set; } = "GREY";
        public string TaskPath { get; set; } = "";    // for tasks
    }

    public static class LiveScannerV2
    {
        // =========================================================
        // 4. FIND ALL NEW MICROSOFT SERVICES NOT IN CODEX
        // =========================================================
        public static List<ScoredItem> DiscoverNewServices(Codex codex)
        {
            var known = new HashSet<string>(codex.Services.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
            var items = new List<ScoredItem>();

            try
            {
                var services = ServiceController.GetServices();
                foreach (var svc in services)
                {
                    if (known.Contains(svc.ServiceName)) continue;

                    // 5. Check binary path
                    var binaryPath = GetServiceBinaryPath(svc.ServiceName);
                    var pathClass = ClassifyPath(binaryPath);

                    // Skip user-installed apps (Program Files, not Windows)
                    if (pathClass == "USER_APP") continue;

                    // Only keep Microsoft/system services
                    if (pathClass != "SYSTEM" && pathClass != "SUSPICIOUS" && pathClass != "UNKNOWN") continue;

                    items.Add(new ScoredItem
                    {
                        Type = "service",
                        Name = svc.ServiceName,
                        DisplayName = svc.DisplayName,
                        BinaryPath = binaryPath,
                        PathClassification = pathClass
                    });
                }
            }
            catch { }

            return items;
        }

        // =========================================================
        // 5. GET + CLASSIFY SERVICE BINARY PATH
        // =========================================================
        public static string GetServiceBinaryPath(string serviceName)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(
                    $@"SYSTEM\CurrentControlSet\Services\{serviceName}");
                var imagePath = key?.GetValue("ImagePath")?.ToString() ?? "";

                // Strip quotes and arguments
                imagePath = imagePath.Trim('"');
                var spaceIdx = imagePath.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase);
                if (spaceIdx > 0) imagePath = imagePath.Substring(0, spaceIdx + 4);

                // Expand environment variables
                imagePath = Environment.ExpandEnvironmentVariables(imagePath);

                return imagePath;
            }
            catch { return ""; }
        }

        public static string ClassifyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "UNKNOWN";

            var lower = path.ToLower();

            if (lower.Contains(@"\windows\system32") || lower.Contains(@"\windows\syswow64") ||
                lower.Contains(@"\windows\servicing"))
                return "SYSTEM";

            if (lower.Contains(@"\program files") || lower.Contains(@"\program files (x86)"))
                return "USER_APP";

            if (lower.Contains(@"\windows\temp") || lower.Contains(@"\appdata") ||
                lower.Contains(@"\temp\") || lower.Contains(@"\tmp\"))
                return "SUSPICIOUS";

            if (lower.Contains(@"\windows\"))
                return "SYSTEM";

            return "OTHER";
        }

        // =========================================================
        // 8. CHECK FILE CREATION/MODIFY DATE
        // =========================================================
        public static void CheckFileDates(List<ScoredItem> items)
        {
            var lastUpdateDate = GetLastWindowsUpdateDate();

            foreach (var item in items)
            {
                if (string.IsNullOrEmpty(item.BinaryPath)) continue;

                try
                {
                    if (File.Exists(item.BinaryPath))
                    {
                        item.FileCreated = File.GetCreationTime(item.BinaryPath);
                        item.CreatedAfterUpdate = lastUpdateDate != DateTime.MinValue &&
                                                   item.FileCreated > lastUpdateDate;
                    }
                }
                catch { }
            }
        }

        private static DateTime GetLastWindowsUpdateDate()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 1).InstalledOn.ToString('o')\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                if (DateTime.TryParse(output, out var dt)) return dt;
            }
            catch { }
            return DateTime.MinValue;
        }

        // =========================================================
        // 9. CHECK TASK FREQUENCY
        // =========================================================
        public static List<ScoredItem> DiscoverNewTasks(Codex codex)
        {
            var known = new HashSet<string>(codex.ScheduledTasks.Select(t => t.Path), StringComparer.OrdinalIgnoreCase);
            var items = new List<ScoredItem>();

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks",
                    Arguments = "/Query /FO CSV /NH /V",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    try
                    {
                        // CSV format: "TaskName","Next Run Time","Status","Logon Mode","Last Run Time","Last Result","Author","Task To Run","Start In","Comment","Scheduled Task State","Idle Time","Power Management","Run As User","Delete Task If Not Rescheduled","Stop Task If Runs X Hours and X Mins","Schedule","Schedule Type","Start Time","Start Date","End Date","Days","Months","Repeat: Every","Repeat: Until: Time","Repeat: Until: Duration","Repeat: Stop If Still Running"
                        var parts = ParseCsvLine(line);
                        if (parts.Length < 2) continue;

                        var taskPath = parts[0].Trim('"');
                        if (known.Contains(taskPath)) continue;
                        if (!taskPath.StartsWith("\\Microsoft\\Windows\\", StringComparison.OrdinalIgnoreCase)) continue;

                        var taskName = taskPath.Split('\\').Last();
                        var scheduleType = parts.Length > 17 ? parts[17].Trim('"') : "";
                        var repeatEvery = parts.Length > 23 ? parts[23].Trim('"') : "";

                        var freq = ClassifyFrequency(scheduleType, repeatEvery);

                        items.Add(new ScoredItem
                        {
                            Type = "task",
                            Name = taskName,
                            DisplayName = taskName,
                            TaskPath = taskPath,
                            TaskFrequency = freq
                        });
                    }
                    catch { }
                }
            }
            catch { }

            // Deduplicate by path
            return items.GroupBy(i => i.TaskPath).Select(g => g.First()).ToList();
        }

        private static string ClassifyFrequency(string scheduleType, string repeatEvery)
        {
            var lower = (scheduleType + " " + repeatEvery).ToLower();

            if (lower.Contains("minute") || lower.Contains("0:01") || lower.Contains("0:05"))
                return "AGGRESSIVE";
            if (lower.Contains("hour") || lower.Contains("1:00"))
                return "HOURLY";
            if (lower.Contains("daily") || lower.Contains("logon") || lower.Contains("boot"))
                return "DAILY";
            if (lower.Contains("weekly"))
                return "WEEKLY";
            if (lower.Contains("monthly") || lower.Contains("idle"))
                return "MONTHLY";

            return "UNKNOWN";
        }

        private static string[] ParseCsvLine(string line)
        {
            var result = new List<string>();
            bool inQuotes = false;
            var current = new System.Text.StringBuilder();

            foreach (var c in line)
            {
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (c == ',' && !inQuotes) { result.Add(current.ToString()); current.Clear(); continue; }
                current.Append(c);
            }
            result.Add(current.ToString());
            return result.ToArray();
        }

        // =========================================================
        // 6. CROSS-REF WITH NETWORK ACTIVITY
        // =========================================================
        public static void CheckNetworkActivity(List<ScoredItem> items)
        {
            try
            {
                var connections = NetMonitor.ScanConnections();
                var activePids = new HashSet<int>(connections.Select(c => c.ProcessId));

                // Build service name → PID map
                var svcPids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = "-NoProfile -Command \"Get-CimInstance Win32_Service | Where-Object { $_.ProcessId -gt 0 } | Select-Object Name, ProcessId | Format-Table -HideTableHeaders\"",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    var output = proc!.StandardOutput.ReadToEnd();
                    proc.WaitForExit();

                    foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && int.TryParse(parts.Last(), out int pid))
                            svcPids[parts[0]] = pid;
                    }
                }
                catch { }

                foreach (var item in items.Where(i => i.Type == "service"))
                {
                    if (svcPids.TryGetValue(item.Name, out int svcPid))
                    {
                        item.HasNetworkActivity = activePids.Contains(svcPid);
                    }
                }
            }
            catch { }
        }

        // =========================================================
        // 7. CHECK DIGITAL SIGNATURE
        // =========================================================
        public static void CheckSignatures(List<ScoredItem> items)
        {
            foreach (var item in items.Where(i => !string.IsNullOrEmpty(i.BinaryPath)))
            {
                try
                {
                    var path = item.BinaryPath;
                    if (!File.Exists(path)) { item.SignatureStatus = "FILE_NOT_FOUND"; continue; }

                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = $"-NoProfile -Command \"(Get-AuthenticodeSignature '{path}').Status\"",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    var output = proc!.StandardOutput.ReadToEnd().Trim();
                    proc.WaitForExit();

                    item.SignatureStatus = output switch
                    {
                        "Valid" => "SIGNED",
                        "NotSigned" => "UNSIGNED",
                        "HashMismatch" => "TAMPERED",
                        _ => output
                    };
                }
                catch
                {
                    item.SignatureStatus = "ERROR";
                }
            }
        }

        // =========================================================
        // 10. HEURISTIC SCORING
        // =========================================================
        public static void ScoreAll(List<ScoredItem> items)
        {
            foreach (var item in items)
            {
                int score = 0;
                var breakdown = new List<string>();

                // Path classification
                switch (item.PathClassification)
                {
                    case "SUSPICIOUS":
                        score += 30; breakdown.Add("path:suspicious+30");
                        break;
                    case "UNKNOWN":
                        score += 20; breakdown.Add("path:unknown+20");
                        break;
                }

                // Signature
                switch (item.SignatureStatus)
                {
                    case "UNSIGNED":
                        score += 25; breakdown.Add("sig:unsigned+25");
                        break;
                    case "TAMPERED":
                        score += 40; breakdown.Add("sig:tampered+40");
                        break;
                }

                // Network activity
                if (item.HasNetworkActivity)
                {
                    score += 25; breakdown.Add("net:active+25");
                }

                // Created after update
                if (item.CreatedAfterUpdate)
                {
                    score += 15; breakdown.Add("date:post-update+15");
                }

                // Recent file (last 7 days)
                if (item.FileCreated > DateTime.Now.AddDays(-7) && item.FileCreated > DateTime.MinValue)
                {
                    score += 10; breakdown.Add("date:recent+10");
                }

                // Task frequency
                switch (item.TaskFrequency)
                {
                    case "AGGRESSIVE":
                        score += 20; breakdown.Add("freq:aggressive+20");
                        break;
                    case "HOURLY":
                        score += 15; breakdown.Add("freq:hourly+15");
                        break;
                    case "DAILY":
                        score += 10; breakdown.Add("freq:daily+10");
                        break;
                }

                // Being a new unknown Microsoft service is inherently suspicious
                score += 10; breakdown.Add("new:unknown+10");

                // Clamp to 100
                item.Score = Math.Min(score, 100);
                item.ScoreBreakdown = string.Join(" | ", breakdown);

                // Classify
                if (item.Score >= 80)
                    item.SuggestedCategory = "BLOAT";
                else if (item.Score >= 40)
                    item.SuggestedCategory = "GREY";
                else
                    item.SuggestedCategory = "IGNORE";
            }
        }

        // =========================================================
        // MASTER: RUN ALL CHECKS
        // =========================================================
        public static List<ScoredItem> FullScan(Codex codex)
        {
            // Track A: services → paths → dates
            var services = DiscoverNewServices(codex);
            CheckFileDates(services);

            // Track B: tasks
            var tasks = DiscoverNewTasks(codex);

            // Merge
            var all = new List<ScoredItem>();
            all.AddRange(services);
            all.AddRange(tasks);

            if (all.Count == 0) return all;

            // Track C: network cross-ref (services only)
            CheckNetworkActivity(all);

            // Track D: signatures (services only)
            CheckSignatures(all);

            // Final: scoring
            ScoreAll(all);

            // Filter out low-score items
            return all.Where(i => i.SuggestedCategory != "IGNORE").ToList();
        }
    }
}
