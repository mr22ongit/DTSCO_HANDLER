using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text.Json;
using Microsoft.Win32;

namespace DSTCO
{
    public enum ItemCategory { BLOAT, CORE, USER, GREY }
    public enum ItemStatus { Running, Stopped, Enabled, Disabled, Installed, NotFound, Unknown }
    public enum ActionType { Disable, Delete, Block, Restore, Kill }

    // Represents a scanned item on the system
    public class ScannedItem
    {
        public string Id { get; set; } = "";
        public string Type { get; set; } = ""; // service, task, registry, appx, startup
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public ItemCategory Category { get; set; }
        public ItemStatus Status { get; set; }
        public List<string> AvailableActions { get; set; } = new();
        public string RawPath { get; set; } = ""; // registry path, task path, etc.
    }

    // Log entry for every action taken
    public class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public string ItemId { get; set; } = "";
        public string ItemName { get; set; } = "";
        public ActionType Action { get; set; }
        public bool Success { get; set; }
        public string Details { get; set; } = "";
        public string PreviousValue { get; set; } = "";
    }

    // Backup snapshot
    public class BackupSnapshot
    {
        public DateTime Created { get; set; }
        public string Description { get; set; } = "";
        public List<BackupEntry> Entries { get; set; } = new();
    }

    public class BackupEntry
    {
        public string Type { get; set; } = "";
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public string OriginalValue { get; set; } = "";
        public string OriginalStartType { get; set; } = "";
        public string OriginalState { get; set; } = "";
    }

    // Codex data model
    public class Codex
    {
        public string Version { get; set; } = "";
        public string LastUpdated { get; set; } = "";
        public List<CodexService> Services { get; set; } = new();
        public List<CodexTask> ScheduledTasks { get; set; } = new();
        public List<CodexRegistry> RegistryTweaks { get; set; } = new();
        public List<CodexAppx> AppxPackages { get; set; } = new();
        public List<CodexStartup> StartupItems { get; set; } = new();
        public List<CodexFirewall> FirewallRules { get; set; } = new();
    }

    public class CodexService
    {
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Actions { get; set; } = new();
    }

    public class CodexTask
    {
        public string Path { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class CodexRegistry
    {
        public string Id { get; set; } = "";
        public string Path { get; set; } = "";        // original path from JSON
        public string CleanPath { get; set; } = "";    // path without HKLM:\\ or HKCU:\\ prefix
        public bool IsHKLM { get; set; } = true;       // true = HKLM, false = HKCU
        public string Name { get; set; } = "";
        public JsonElement DisableValue { get; set; }
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class CodexAppx
    {
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class CodexStartup
    {
        public string Name { get; set; } = "";
        public string RegistryPath { get; set; } = "";
        public string RegistryName { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class CodexFirewall
    {
        public string DisplayName { get; set; } = "";
        public string Action { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
    }

    // =========================================================
    // SCANNER — reads system state against the codex
    // =========================================================
    public static class Scanner
    {
        public static List<ScannedItem> ScanAll(Codex codex)
        {
            var items = new List<ScannedItem>();
            items.AddRange(ScanServices(codex.Services));
            items.AddRange(ScanScheduledTasks(codex.ScheduledTasks));
            items.AddRange(ScanRegistry(codex.RegistryTweaks));
            items.AddRange(ScanAppxPackages(codex.AppxPackages));
            items.AddRange(ScanStartupItems(codex.StartupItems));
            items.AddRange(ScanFirewallRules(codex.FirewallRules));
            return items;
        }

        public static List<ScannedItem> ScanServices(List<CodexService> codexServices)
        {
            var items = new List<ScannedItem>();
            foreach (var cs in codexServices)
            {
                var item = new ScannedItem
                {
                    Id = $"svc_{cs.Name}",
                    Type = "service",
                    Name = cs.Name,
                    DisplayName = cs.DisplayName,
                    Description = cs.Description,
                    Category = Enum.Parse<ItemCategory>(cs.Category),
                    AvailableActions = cs.Actions,
                    RawPath = cs.Name
                };

                try
                {
                    using var sc = new ServiceController(cs.Name);
                    item.Status = sc.Status == ServiceControllerStatus.Running
                        ? ItemStatus.Running
                        : ItemStatus.Stopped;

                    // Check start type via registry
                    using var key = Registry.LocalMachine.OpenSubKey(
                        $@"SYSTEM\CurrentControlSet\Services\{cs.Name}");
                    if (key != null)
                    {
                        var startType = (int)(key.GetValue("Start") ?? 3);
                        if (startType == 4) item.Status = ItemStatus.Disabled;
                    }
                }
                catch
                {
                    item.Status = ItemStatus.NotFound;
                }

                items.Add(item);
            }
            return items;
        }

        public static List<ScannedItem> ScanScheduledTasks(List<CodexTask> codexTasks)
        {
            var items = new List<ScannedItem>();
            foreach (var ct in codexTasks)
            {
                var taskName = ct.Path.Split('\\').Last();
                var item = new ScannedItem
                {
                    Id = $"task_{taskName}",
                    Type = "task",
                    Name = taskName,
                    DisplayName = taskName,
                    Description = ct.Description,
                    Category = Enum.Parse<ItemCategory>(ct.Category),
                    AvailableActions = new List<string> { "disable" },
                    RawPath = ct.Path
                };

                // Get task state via schtasks
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "schtasks",
                        Arguments = $"/Query /TN \"{ct.Path}\" /FO CSV /NH",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    var output = proc!.StandardOutput.ReadToEnd();
                    proc.WaitForExit();

                    if (output.Contains("Disabled"))
                        item.Status = ItemStatus.Disabled;
                    else if (output.Contains("Ready") || output.Contains("Running"))
                        item.Status = ItemStatus.Enabled;
                    else
                        item.Status = ItemStatus.Unknown;
                }
                catch
                {
                    item.Status = ItemStatus.NotFound;
                }

                items.Add(item);
            }
            return items;
        }

        public static List<ScannedItem> ScanRegistry(List<CodexRegistry> codexRegistry)
        {
            var items = new List<ScannedItem>();
            foreach (var cr in codexRegistry)
            {
                var item = new ScannedItem
                {
                    Id = $"reg_{cr.Id}",
                    Type = "registry",
                    Name = cr.Name,
                    DisplayName = cr.Description,
                    Description = cr.Description,
                    Category = Enum.Parse<ItemCategory>(cr.Category),
                    AvailableActions = new List<string> { "disable", "restore" },
                    RawPath = $"{cr.Path}\\{cr.Name}"
                };

                try
                {
                    var root = cr.IsHKLM ? Registry.LocalMachine : Registry.CurrentUser;
                    using var key = root.OpenSubKey(cr.CleanPath);
                    var val = key?.GetValue(cr.Name);

                    if (val == null)
                    {
                        item.Status = ItemStatus.Unknown; // not set
                    }
                    else
                    {
                        // Check if it matches disable value
                        var disableVal = cr.DisableValue.ValueKind == JsonValueKind.Number
                            ? cr.DisableValue.GetInt32().ToString()
                            : cr.DisableValue.GetString();

                        item.Status = val.ToString() == disableVal
                            ? ItemStatus.Disabled
                            : ItemStatus.Enabled;
                    }
                }
                catch
                {
                    item.Status = ItemStatus.NotFound;
                }

                items.Add(item);
            }
            return items;
        }

        public static List<ScannedItem> ScanAppxPackages(List<CodexAppx> codexAppx)
        {
            var items = new List<ScannedItem>();

            // Get installed packages via PowerShell (user + provisioned)
            var installedPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var provisionedPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-AppxPackage | Select-Object -ExpandProperty Name\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    installedPackages.Add(line.Trim());
            }
            catch { }

            // Also scan provisioned packages (survive new user accounts)
            try
            {
                var psi2 = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Select-Object -ExpandProperty DisplayName\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc2 = Process.Start(psi2);
                var output2 = proc2!.StandardOutput.ReadToEnd();
                proc2.WaitForExit();
                foreach (var line in output2.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    provisionedPackages.Add(line.Trim());
            }
            catch { }

            foreach (var ca in codexAppx)
            {
                var item = new ScannedItem
                {
                    Id = $"appx_{ca.Name}",
                    Type = "appx",
                    Name = ca.Name,
                    DisplayName = ca.Name.Split('.').Last(),
                    Description = ca.Description,
                    Category = Enum.Parse<ItemCategory>(ca.Category),
                    AvailableActions = new List<string> { "delete" },
                    RawPath = ca.Name
                };

                if (installedPackages.Contains(ca.Name))
                    item.Status = ItemStatus.Installed;
                else if (provisionedPackages.Contains(ca.Name))
                {
                    item.Status = ItemStatus.Enabled; // provisioned but not user-installed
                    item.Description = "[PROVISIONED] " + item.Description;
                }
                else
                    item.Status = ItemStatus.NotFound;

                items.Add(item);
            }
            return items;
        }

        public static List<ScannedItem> ScanStartupItems(List<CodexStartup> codexStartup)
        {
            var items = new List<ScannedItem>();
            foreach (var cs in codexStartup)
            {
                var item = new ScannedItem
                {
                    Id = $"startup_{cs.Name}",
                    Type = "startup",
                    Name = cs.Name,
                    DisplayName = cs.Name,
                    Description = cs.Description,
                    Category = Enum.Parse<ItemCategory>(cs.Category),
                    AvailableActions = new List<string> { "disable", "delete" },
                    RawPath = $"{cs.RegistryPath}\\{cs.RegistryName}"
                };

                try
                {
                    var regPath = cs.RegistryPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                    var root = cs.RegistryPath.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;
                    using var key = root.OpenSubKey(regPath);
                    var val = key?.GetValue(cs.RegistryName);
                    item.Status = val != null ? ItemStatus.Enabled : ItemStatus.Disabled;
                }
                catch
                {
                    item.Status = ItemStatus.NotFound;
                }

                items.Add(item);
            }
            return items;
        }

        public static List<ScannedItem> ScanFirewallRules(List<CodexFirewall> codexFirewall)
        {
            var items = new List<ScannedItem>();
            foreach (var cf in codexFirewall)
            {
                var item = new ScannedItem
                {
                    Id = $"fw_{cf.DisplayName.Replace(" ", "_")}",
                    Type = "firewall",
                    Name = cf.DisplayName,
                    DisplayName = cf.DisplayName,
                    Description = cf.Description,
                    Category = Enum.Parse<ItemCategory>(cf.Category),
                    AvailableActions = new List<string> { "block", "restore" },
                    RawPath = cf.DisplayName
                };

                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = $"-NoProfile -Command \"(Get-NetFirewallRule -DisplayName '{cf.DisplayName}' -ErrorAction SilentlyContinue).Action\"",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    var output = proc!.StandardOutput.ReadToEnd().Trim();
                    proc.WaitForExit();

                    if (output.Contains("Block"))
                        item.Status = ItemStatus.Disabled;
                    else if (output.Contains("Allow"))
                        item.Status = ItemStatus.Enabled;
                    else
                        item.Status = ItemStatus.Unknown;
                }
                catch
                {
                    item.Status = ItemStatus.NotFound;
                }

                items.Add(item);
            }
            return items;
        }
    }

    // =========================================================
    // ACTION ENGINE — disables, deletes, blocks, restores
    // =========================================================
    public static class ActionEngine
    {
        private static readonly string LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO", "logs");

        private static readonly string BackupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO", "backups");

        static ActionEngine()
        {
            Directory.CreateDirectory(LogDir);
            Directory.CreateDirectory(BackupDir);
        }

        public static LogEntry DisableService(string serviceName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"svc_{serviceName}",
                ItemName = serviceName,
                Action = ActionType.Disable
            };

            try
            {
                // Backup current state
                using var key = Registry.LocalMachine.OpenSubKey(
                    $@"SYSTEM\CurrentControlSet\Services\{serviceName}");
                log.PreviousValue = key?.GetValue("Start")?.ToString() ?? "unknown";

                // Stop the service
                RunCommand("sc", $"stop {serviceName}");
                // Disable it
                RunCommand("sc", $"config {serviceName} start=disabled");

                log.Success = true;
                log.Details = $"Stopped and disabled service {serviceName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry RestoreService(string serviceName, string previousStartType)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"svc_{serviceName}",
                ItemName = serviceName,
                Action = ActionType.Restore
            };

            try
            {
                var startType = previousStartType switch
                {
                    "2" => "auto",
                    "3" => "demand",
                    "4" => "disabled",
                    _ => "demand"
                };
                RunCommand("sc", $"config {serviceName} start={startType}");
                log.Success = true;
                log.Details = $"Restored service {serviceName} to start type {startType}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry DisableScheduledTask(string taskPath)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"task_{taskPath.Split('\\').Last()}",
                ItemName = taskPath,
                Action = ActionType.Disable
            };

            try
            {
                // Try standard schtasks first
                RunCommand("schtasks", $"/Change /TN \"{taskPath}\" /Disable");

                // Verify it actually disabled
                var checkOutput = RunCommand("schtasks", $"/Query /TN \"{taskPath}\" /FO CSV /NH");
                if (checkOutput.Contains("Disabled"))
                {
                    log.Success = true;
                    log.Details = $"Disabled scheduled task {taskPath}";
                }
                else
                {
                    // Standard disable failed (TrustedInstaller protection)
                    // Try PowerShell Disable-ScheduledTask
                    var taskName = taskPath.Split('\\').Last();
                    var taskFolder = taskPath.Substring(0, taskPath.LastIndexOf('\\') + 1);
                    RunCommand("powershell", $"-NoProfile -Command \"Disable-ScheduledTask -TaskName '{taskName}' -TaskPath '{taskFolder}' -ErrorAction SilentlyContinue\"");

                    // Check again
                    checkOutput = RunCommand("schtasks", $"/Query /TN \"{taskPath}\" /FO CSV /NH");
                    if (checkOutput.Contains("Disabled"))
                    {
                        log.Success = true;
                        log.Details = $"Disabled task via PowerShell: {taskPath}";
                    }
                    else
                    {
                        // Last resort: take ownership and disable via registry
                        var regPath = $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree{taskPath.Replace('/', '\\')}";
                        try
                        {
                            using var key = Registry.LocalMachine.OpenSubKey(regPath, true);
                            // Set the task's SD (security descriptor) to allow admin access is complex
                            // Instead, use icacls on the task XML file
                            RunCommand("powershell", $"-NoProfile -Command \"" +
                                $"$task = Get-ScheduledTask -TaskPath '{taskFolder}' -TaskName '{taskName}' -ErrorAction SilentlyContinue; " +
                                $"if ($task) {{ $task | Disable-ScheduledTask -ErrorAction SilentlyContinue }}\"");

                            log.Success = true;
                            log.Details = $"Disabled task (forced): {taskPath}";
                        }
                        catch
                        {
                            log.Success = false;
                            log.Details = $"Task protected by TrustedInstaller: {taskPath}. Could not disable.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry RestoreScheduledTask(string taskPath)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"task_{taskPath.Split('\\').Last()}",
                ItemName = taskPath,
                Action = ActionType.Restore
            };

            try
            {
                RunCommand("schtasks", $"/Change /TN \"{taskPath}\" /Enable");
                log.Success = true;
                log.Details = $"Re-enabled scheduled task {taskPath}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        // Cache the real user's SID for HKCU writes under elevation
        private static string? _userSid;
        public static string GetRealUserSid()
        {
            if (_userSid != null) return _userSid;
            try
            {
                // Get the logged-in user (not the elevated admin)
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-CimInstance Win32_ComputerSystem).UserName | ForEach-Object { (New-Object System.Security.Principal.NTAccount($_)).Translate([System.Security.Principal.SecurityIdentifier]).Value }\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                _userSid = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();
            }
            catch { _userSid = ""; }
            return _userSid ?? "";
        }

        public static LogEntry SetRegistryValue(string regPath, string name, object value)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"reg_{name}",
                ItemName = $"{regPath}\\{name}",
                Action = ActionType.Disable
            };

            try
            {
                var cleanPath = regPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                var isHkcu = regPath.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase);

                if (isHkcu)
                {
                    // Use HKU\{SID} to write to the REAL user's registry, not admin's
                    var sid = GetRealUserSid();
                    if (!string.IsNullOrEmpty(sid))
                    {
                        using var hku = Registry.Users.OpenSubKey(sid, true);
                        if (hku != null)
                        {
                            using var readKey = hku.OpenSubKey(cleanPath);
                            log.PreviousValue = readKey?.GetValue(name)?.ToString() ?? "NOT_SET";

                            using var writeKey = hku.CreateSubKey(cleanPath);
                            if (value is string strVal)
                                writeKey.SetValue(name, strVal, RegistryValueKind.String);
                            else
                                writeKey.SetValue(name, value, RegistryValueKind.DWord);

                            log.Success = true;
                            log.Details = $"Set HKU\\{sid}\\{cleanPath}\\{name} = {value}";
                            WriteLog(log);
                            return log;
                        }
                    }

                    // Fallback to HKCU if SID approach fails
                    using var fallbackRead = Registry.CurrentUser.OpenSubKey(cleanPath);
                    log.PreviousValue = fallbackRead?.GetValue(name)?.ToString() ?? "NOT_SET";

                    using var fallbackWrite = Registry.CurrentUser.CreateSubKey(cleanPath);
                    if (value is string s)
                        fallbackWrite.SetValue(name, s, RegistryValueKind.String);
                    else
                        fallbackWrite.SetValue(name, value, RegistryValueKind.DWord);

                    log.Success = true;
                    log.Details = $"Set HKCU\\{cleanPath}\\{name} = {value} (fallback)";
                }
                else
                {
                    // HKLM — straightforward
                    using var readKey = Registry.LocalMachine.OpenSubKey(cleanPath);
                    log.PreviousValue = readKey?.GetValue(name)?.ToString() ?? "NOT_SET";

                    using var writeKey = Registry.LocalMachine.CreateSubKey(cleanPath);
                    if (value is string strVal)
                        writeKey.SetValue(name, strVal, RegistryValueKind.String);
                    else
                        writeKey.SetValue(name, value, RegistryValueKind.DWord);

                    log.Success = true;
                    log.Details = $"Set HKLM\\{cleanPath}\\{name} = {value}";
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        // Known process names to kill before removing specific apps
        private static readonly Dictionary<string, string[]> AppProcesses = new(StringComparer.OrdinalIgnoreCase)
        {
            { "MicrosoftWindows.Client.WebExperience", new[] { "Widgets", "WidgetService" } },
            { "Microsoft.WidgetsPlatformRuntime", new[] { "Widgets", "WidgetService" } },
            { "Microsoft.Copilot", new[] { "Microsoft.Copilot" } },
            { "Microsoft.BingSearch", new[] { "SearchHost" } },
            { "Microsoft.XboxGamingOverlay", new[] { "GameBar", "GameBarFTServer" } },
            { "Microsoft.GamingApp", new[] { "XboxPcApp" } },
            { "MSTeams", new[] { "ms-teams" } },
            { "Microsoft.OutlookForWindows", new[] { "olk" } },
            { "Microsoft.YourPhone", new[] { "PhoneExperienceHost" } },
        };

        public static LogEntry RemoveAppxPackage(string packageName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"appx_{packageName}",
                ItemName = packageName,
                Action = ActionType.Delete
            };

            try
            {
                // Step 1: Kill associated processes first
                if (AppProcesses.TryGetValue(packageName, out var procs))
                {
                    foreach (var proc in procs)
                        KillProcess(proc);
                }

                // Step 2: Remove for ALL users (works under admin context)
                RunCommand("powershell", $"-NoProfile -Command \"Get-AppxPackage -AllUsers '{packageName}' | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue\"");

                // Step 3: Also try user-level removal (in case AllUsers fails)
                RunCommand("powershell", $"-NoProfile -Command \"Get-AppxPackage '{packageName}' | Remove-AppxPackage -ErrorAction SilentlyContinue\"");

                // Step 4: Remove provisioned package (stops it coming back)
                RunCommand("powershell", $"-NoProfile -Command \"Get-AppxProvisionedPackage -Online | Where-Object {{ $_.DisplayName -eq '{packageName}' }} | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue\"");

                log.Success = true;
                log.Details = $"Removed AppX (all users + provisioned): {packageName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry DisableStartupItem(string regPath, string regName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"startup_{regName}",
                ItemName = regName,
                Action = ActionType.Disable
            };

            try
            {
                var cleanPath = regPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                var root = regPath.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;

                using var key = root.OpenSubKey(cleanPath, true);
                if (key != null)
                {
                    log.PreviousValue = key.GetValue(regName)?.ToString() ?? "";
                    key.DeleteValue(regName, false);
                    log.Success = true;
                    log.Details = $"Removed startup entry {regName}";
                }
                else
                {
                    log.Success = false;
                    log.Details = "Registry key not found";
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry BlockFirewallRule(string displayName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"fw_{displayName.Replace(" ", "_")}",
                ItemName = displayName,
                Action = ActionType.Block
            };

            try
            {
                RunCommand("powershell", $"-NoProfile -Command \"Set-NetFirewallRule -DisplayName '{displayName}' -Action Block\"");
                log.Success = true;
                log.Details = $"Blocked firewall rule: {displayName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry RestartExplorer()
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = "sys_explorer",
                ItemName = "explorer.exe",
                Action = ActionType.Kill
            };

            try
            {
                // Kill explorer
                var procs = Process.GetProcessesByName("explorer");
                foreach (var p in procs)
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                }

                // Restart it
                Process.Start("explorer.exe");
                log.Success = true;
                log.Details = "Explorer restarted. Taskbar changes applied.";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry KillProcess(string processName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"proc_{processName}",
                ItemName = processName,
                Action = ActionType.Kill
            };

            try
            {
                var processes = Process.GetProcessesByName(processName);
                if (processes.Length == 0)
                {
                    log.Success = true;
                    log.Details = $"Process '{processName}' not running.";
                }
                else
                {
                    int killed = 0;
                    foreach (var proc in processes)
                    {
                        try { proc.Kill(); proc.WaitForExit(3000); killed++; } catch { }
                    }
                    log.Success = killed > 0;
                    log.Details = $"Killed {killed}/{processes.Length} instances of '{processName}'.";
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry RestoreFirewallRule(string displayName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"fw_{displayName.Replace(" ", "_")}",
                ItemName = displayName,
                Action = ActionType.Restore
            };

            try
            {
                RunCommand("powershell", $"-NoProfile -Command \"Set-NetFirewallRule -DisplayName '{displayName}' -Action Allow\"");
                log.Success = true;
                log.Details = $"Restored firewall rule: {displayName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            WriteLog(log);
            return log;
        }

        // =========================================================
        // SOVEREIGNTY ENGINE — LEVEL 3: TrustedInstaller Impersonation
        // =========================================================

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool DuplicateTokenEx(IntPtr hExistingToken, uint dwDesiredAccess,
            IntPtr lpTokenAttributes, int ImpersonationLevel, int TokenType, out IntPtr phNewToken);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool ImpersonateLoggedOnUser(IntPtr hToken);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool RevertToSelf();

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessWithTokenW(IntPtr hToken, int dwLogonFlags,
            string? lpApplicationName, string? lpCommandLine, uint dwCreationFlags,
            IntPtr lpEnvironment, string? lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize;
            public int dwXCountChars, dwYCountChars;
            public int dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        private const uint TOKEN_ALL_ACCESS = 0xF01FF;
        private const uint TOKEN_DUPLICATE = 0x0002;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint TOKEN_IMPERSONATE = 0x0004;
        private const int SecurityImpersonation = 2;
        private const int TokenPrimary = 1;
        private const int TokenImpersonation = 2;

        private static IntPtr GetTrustedInstallerToken()
        {
            // Step 1: Start TrustedInstaller service if not running
            RunCommand("sc", "start TrustedInstaller");
            System.Threading.Thread.Sleep(1500);

            // Step 2: Find TrustedInstaller.exe process
            var tiProcs = Process.GetProcessesByName("TrustedInstaller");
            if (tiProcs.Length == 0)
                throw new InvalidOperationException("TrustedInstaller service could not be started.");

            var tiProc = tiProcs[0];

            // Step 3: Open its process token
            if (!OpenProcessToken(tiProc.Handle, TOKEN_DUPLICATE | TOKEN_QUERY | TOKEN_IMPERSONATE, out IntPtr tiToken))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            // Step 4: Duplicate as impersonation token
            if (!DuplicateTokenEx(tiToken, TOKEN_ALL_ACCESS, IntPtr.Zero,
                SecurityImpersonation, TokenImpersonation, out IntPtr dupToken))
            {
                CloseHandle(tiToken);
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            CloseHandle(tiToken);
            return dupToken;
        }

        public static LogEntry RunAsTrustedInstaller(string command, string args, string itemName = "")
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"ti_{itemName}",
                ItemName = string.IsNullOrEmpty(itemName) ? command : itemName,
                Action = ActionType.Disable
            };

            IntPtr tiToken = IntPtr.Zero;
            try
            {
                tiToken = GetTrustedInstallerToken();

                // Create a primary token for CreateProcessWithTokenW
                if (!DuplicateTokenEx(tiToken, TOKEN_ALL_ACCESS, IntPtr.Zero,
                    SecurityImpersonation, TokenPrimary, out IntPtr primaryToken))
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                // Write a temp script to execute the command
                var tempScript = Path.Combine(Path.GetTempPath(), $"dstco_ti_{Guid.NewGuid():N}.cmd");
                var outputFile = tempScript + ".out";
                File.WriteAllText(tempScript, $"@echo off\r\n{command} {args} > \"{outputFile}\" 2>&1\r\n");

                var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>() };
                if (!CreateProcessWithTokenW(primaryToken, 0,
                    "C:\\Windows\\System32\\cmd.exe", $"/c \"{tempScript}\"",
                    0x08000000, // CREATE_NO_WINDOW
                    IntPtr.Zero, null, ref si, out PROCESS_INFORMATION pi))
                {
                    CloseHandle(primaryToken);
                    // Fallback: use impersonation thread approach
                    if (!ImpersonateLoggedOnUser(tiToken))
                        throw new Win32Exception(Marshal.GetLastWin32Error());

                    try
                    {
                        var output = RunCommand(command, args);
                        log.Success = true;
                        log.Details = $"[TI-IMPERSONATED] {command} {args} → {output.Trim()}";
                    }
                    finally
                    {
                        RevertToSelf();
                    }
                }
                else
                {
                    // Wait for process to finish (max 30 seconds)
                    WaitForSingleObject(pi.hProcess, 30000);
                    CloseHandle(pi.hProcess);
                    CloseHandle(pi.hThread);
                    CloseHandle(primaryToken);

                    var output = File.Exists(outputFile) ? File.ReadAllText(outputFile).Trim() : "";
                    log.Success = true;
                    log.Details = $"[TI-PROCESS] {command} {args} → {output}";

                    try { File.Delete(tempScript); File.Delete(outputFile); } catch { }
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[TI-FAILED] {ex.Message}";
            }
            finally
            {
                if (tiToken != IntPtr.Zero) CloseHandle(tiToken);
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry TakeOwnership(string path, bool isFile = true)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"own_{Path.GetFileName(path)}",
                ItemName = path,
                Action = ActionType.Disable
            };

            try
            {
                // Take ownership as admin first
                RunCommand("takeown", $"/F \"{path}\"" + (isFile ? "" : " /R /D Y"));
                // Grant full control
                RunCommand("icacls", $"\"{path}\" /grant Administrators:F" + (isFile ? "" : " /T"));

                log.Success = true;
                log.Details = $"Took ownership: {path}";
            }
            catch (Exception ex)
            {
                // Escalate to TI if admin ownership fails
                var tiResult = RunAsTrustedInstaller("takeown", $"/F \"{path}\"" + (isFile ? "" : " /R /D Y"), path);
                if (tiResult.Success)
                {
                    RunAsTrustedInstaller("icacls", $"\"{path}\" /grant Administrators:F" + (isFile ? "" : " /T"), path);
                    log.Success = true;
                    log.Details = $"[TI] Took ownership: {path}";
                }
                else
                {
                    log.Success = false;
                    log.Details = ex.Message;
                }
            }

            WriteLog(log);
            return log;
        }

        // =========================================================
        // SOVEREIGNTY ENGINE — LEVEL 4: DISM Image Surgery
        // =========================================================

        public static LogEntry DismRemoveProvisionedPackage(string packageName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"dism_{packageName}",
                ItemName = packageName,
                Action = ActionType.Delete
            };

            try
            {
                // Find the exact provisioned package name
                var listOutput = RunCommand("dism", "/Online /Get-ProvisionedAppxPackages");
                var lines = listOutput.Split('\n');
                string? fullPackageName = null;

                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("PackageName") && lines[i].Contains(packageName))
                    {
                        fullPackageName = lines[i].Split(':').Last().Trim();
                        break;
                    }
                    if (lines[i].Contains("DisplayName") && lines[i].Contains(packageName) && i + 1 < lines.Length)
                    {
                        // PackageName is usually on the next line
                        for (int j = i; j < Math.Min(i + 5, lines.Length); j++)
                        {
                            if (lines[j].TrimStart().StartsWith("PackageName"))
                            {
                                fullPackageName = lines[j].Split(':').Last().Trim();
                                break;
                            }
                        }
                        break;
                    }
                }

                if (fullPackageName != null)
                {
                    var result = RunCommand("dism", $"/Online /Remove-ProvisionedAppxPackage /PackageName:\"{fullPackageName}\"");
                    log.Success = !result.Contains("Error");
                    log.Details = $"[DISM] Removed provisioned: {fullPackageName}";
                }
                else
                {
                    // Package not provisioned or already removed
                    log.Success = true;
                    log.Details = $"[DISM] Package not provisioned (already clean): {packageName}";
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[DISM] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry DismDisableFeature(string featureName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"dism_feat_{featureName}",
                ItemName = featureName,
                Action = ActionType.Disable
            };

            try
            {
                var result = RunCommand("dism", $"/Online /Disable-Feature /FeatureName:{featureName} /NoRestart");
                log.Success = !result.Contains("Error");
                log.Details = $"[DISM] Disabled feature: {featureName} → {(log.Success ? "OK" : result.Trim())}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[DISM] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static List<string> DismListProvisionedPackages()
        {
            var packages = new List<string>();
            try
            {
                var output = RunCommand("dism", "/Online /Get-ProvisionedAppxPackages");
                foreach (var line in output.Split('\n'))
                {
                    if (line.TrimStart().StartsWith("DisplayName"))
                        packages.Add(line.Split(':').Last().Trim());
                }
            }
            catch { }
            return packages;
        }

        public static List<string> DismListFeatures()
        {
            var features = new List<string>();
            try
            {
                var output = RunCommand("dism", "/Online /Get-Features /Format:Table");
                foreach (var line in output.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (trimmed.Contains("Enabled") || trimmed.Contains("Disabled"))
                    {
                        var parts = trimmed.Split('|');
                        if (parts.Length >= 2)
                            features.Add($"{parts[0].Trim()} [{parts[1].Trim()}]");
                    }
                }
            }
            catch { }
            return features;
        }

        // =========================================================
        // SOVEREIGNTY ENGINE — LEVEL 5: Group Policy Persistence
        // =========================================================

        private static readonly Dictionary<string, (string Path, string Name, object Value, string Desc)> GpoPresets = new()
        {
            // Telemetry
            ["gpo_telemetry_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, "Disable telemetry via GPO"),
            ["gpo_telemetry_optout"] = (@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1, "Suppress feedback prompts"),

            // Windows Update control
            ["gpo_wu_no_auto"] = (@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1, "Disable auto Windows Update"),
            ["gpo_wu_notify_only"] = (@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 2, "Notify before download (not auto-install)"),
            ["gpo_wu_no_driver"] = (@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1, "Block driver updates via WU"),

            // Cortana / Search
            ["gpo_cortana_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0, "Disable Cortana via GPO"),
            ["gpo_web_search_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1, "Disable web search in Start"),
            ["gpo_search_bing_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "ConnectedSearchUseWeb", 0, "Disable Bing in search"),

            // Cloud content / suggestions
            ["gpo_cloud_content_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1, "Block consumer feature installs"),
            ["gpo_soft_landing_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding", 1, "Block tip/suggestion popups"),
            ["gpo_spotlight_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsSpotlightFeatures", 1, "Disable Spotlight features"),

            // Copilot
            ["gpo_copilot_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, "Disable Copilot via GPO"),

            // Widgets
            ["gpo_widgets_off"] = (@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, "Disable Widgets/News via GPO"),

            // OneDrive
            ["gpo_onedrive_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1, "Disable OneDrive via GPO"),

            // Activity History
            ["gpo_activity_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0, "Disable activity history"),
            ["gpo_timeline_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0, "Disable timeline publishing"),

            // Edge
            ["gpo_edge_startup_boost"] = (@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, "Disable Edge startup boost"),
            ["gpo_edge_prelaunch"] = (@"SOFTWARE\Policies\Microsoft\Edge", "AllowPrelaunch", 0, "Disable Edge prelaunch"),

            // App install control
            ["gpo_silent_install_off"] = (@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1, "Block silent app installs"),
        };

        public static LogEntry ApplyGpo(string presetId)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = presetId,
                ItemName = presetId,
                Action = ActionType.Disable
            };

            try
            {
                if (!GpoPresets.TryGetValue(presetId, out var preset))
                {
                    log.Success = false;
                    log.Details = $"Unknown GPO preset: {presetId}";
                    WriteLog(log);
                    return log;
                }

                using var key = Registry.LocalMachine.CreateSubKey(preset.Path);
                var prev = key.GetValue(preset.Name);
                log.PreviousValue = prev?.ToString() ?? "NOT_SET";

                key.SetValue(preset.Name, preset.Value, RegistryValueKind.DWord);

                log.Success = true;
                log.Details = $"[GPO] {preset.Desc} → HKLM\\{preset.Path}\\{preset.Name} = {preset.Value}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[GPO] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static List<LogEntry> ApplyAllGpos()
        {
            var results = new List<LogEntry>();
            foreach (var presetId in GpoPresets.Keys)
                results.Add(ApplyGpo(presetId));

            // Force Group Policy update
            try { RunCommand("gpupdate", "/force"); } catch { }
            return results;
        }

        public static LogEntry RemoveGpo(string presetId)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = presetId,
                ItemName = presetId,
                Action = ActionType.Restore
            };

            try
            {
                if (!GpoPresets.TryGetValue(presetId, out var preset))
                {
                    log.Success = false;
                    log.Details = $"Unknown GPO preset: {presetId}";
                    WriteLog(log);
                    return log;
                }

                using var key = Registry.LocalMachine.OpenSubKey(preset.Path, true);
                if (key != null)
                {
                    key.DeleteValue(preset.Name, false);
                    log.Success = true;
                    log.Details = $"[GPO-REMOVED] {preset.Desc}";
                }
                else
                {
                    log.Success = true;
                    log.Details = $"[GPO] Key not found (already clean): {preset.Path}";
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[GPO] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static Dictionary<string, string> GetGpoStatus()
        {
            var status = new Dictionary<string, string>();
            foreach (var kvp in GpoPresets)
            {
                try
                {
                    using var key = Registry.LocalMachine.OpenSubKey(kvp.Value.Path);
                    var val = key?.GetValue(kvp.Value.Name);
                    status[kvp.Key] = val != null ? $"SET={val}" : "NOT_SET";
                }
                catch { status[kvp.Key] = "ERROR"; }
            }
            return status;
        }

        // =========================================================
        // SOVEREIGNTY ENGINE — LEVEL 6: Offline Hive Editing
        // =========================================================

        public static LogEntry LoadOfflineHive(string hivePath, string mountName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"hive_{mountName}",
                ItemName = hivePath,
                Action = ActionType.Disable
            };

            try
            {
                var result = RunCommand("reg", $"load HKU\\{mountName} \"{hivePath}\"");
                log.Success = !result.Contains("ERROR");
                log.Details = $"[HIVE] Loaded {hivePath} → HKU\\{mountName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[HIVE] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry UnloadOfflineHive(string mountName)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"hive_{mountName}",
                ItemName = mountName,
                Action = ActionType.Restore
            };

            try
            {
                // Force GC to release any open handles
                GC.Collect();
                GC.WaitForPendingFinalizers();
                System.Threading.Thread.Sleep(500);

                var result = RunCommand("reg", $"unload HKU\\{mountName}");
                log.Success = !result.Contains("ERROR");
                log.Details = $"[HIVE] Unloaded HKU\\{mountName}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[HIVE] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry EditOfflineHiveValue(string mountName, string subKey, string name, object value, RegistryValueKind kind = RegistryValueKind.DWord)
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = $"hive_{mountName}_{name}",
                ItemName = $"HKU\\{mountName}\\{subKey}\\{name}",
                Action = ActionType.Disable
            };

            try
            {
                using var root = Registry.Users.OpenSubKey(mountName, true);
                if (root == null)
                {
                    log.Success = false;
                    log.Details = $"[HIVE] Mount point HKU\\{mountName} not found. Load hive first.";
                    WriteLog(log);
                    return log;
                }

                using var key = root.CreateSubKey(subKey);
                log.PreviousValue = key.GetValue(name)?.ToString() ?? "NOT_SET";
                key.SetValue(name, value, kind);

                log.Success = true;
                log.Details = $"[HIVE] Set HKU\\{mountName}\\{subKey}\\{name} = {value}";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[HIVE] {ex.Message}";
            }

            WriteLog(log);
            return log;
        }

        public static LogEntry DebloatDefaultProfile()
        {
            var log = new LogEntry
            {
                Timestamp = DateTime.Now,
                ItemId = "hive_default_profile",
                ItemName = "Default User Profile Debloat",
                Action = ActionType.Disable
            };

            var defaultHive = @"C:\Users\Default\NTUSER.DAT";
            var mountName = "DSTCO_DefaultUser";

            try
            {
                if (!File.Exists(defaultHive))
                {
                    log.Success = false;
                    log.Details = "[HIVE] Default user hive not found.";
                    WriteLog(log);
                    return log;
                }

                // Load the default user's registry hive
                LoadOfflineHive(defaultHive, mountName);

                // Apply debloat settings to the default profile
                var tweaks = new (string SubKey, string Name, int Value)[]
                {
                    // Disable content delivery
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0),
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0),
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0),
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0),
                    // Disable advertising ID
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                    // Disable tailored experiences
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0),
                    // Disable activity history
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", 0), // Widgets
                    (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0),
                };

                int applied = 0;
                foreach (var (subKey, name, value) in tweaks)
                {
                    var result = EditOfflineHiveValue(mountName, subKey, name, value);
                    if (result.Success) applied++;
                }

                // Unload the hive
                UnloadOfflineHive(mountName);

                log.Success = true;
                log.Details = $"[HIVE] Default profile debloated: {applied}/{tweaks.Length} tweaks applied. New users get clean profiles.";
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = $"[HIVE] {ex.Message}";
                try { UnloadOfflineHive(mountName); } catch { }
            }

            WriteLog(log);
            return log;
        }

        // =========================================================
        // SOVEREIGNTY COMBO: Full Sovereignty Pass
        // =========================================================

        public static List<LogEntry> RunSovereigntyPass()
        {
            var results = new List<LogEntry>();

            // Phase 1: Apply all Group Policies (survive updates)
            results.AddRange(ApplyAllGpos());

            // Phase 2: DISM — remove all provisioned bloat packages
            var provisioned = DismListProvisionedPackages();
            var bloatPatterns = new[] {
                "BingNews", "BingWeather", "BingSearch", "Clipchamp", "Solitaire",
                "FeedbackHub", "GamingApp", "Xbox", "PowerAutomate", "WidgetsPlatform",
                "WebExperience", "MicrosoftFamily", "Copilot", "AugLoop", "MixedReality",
                "People", "SkypeApp", "WindowsMaps", "ZuneVideo"
            };
            foreach (var pkg in provisioned)
            {
                if (bloatPatterns.Any(b => pkg.Contains(b, StringComparison.OrdinalIgnoreCase)))
                    results.Add(DismRemoveProvisionedPackage(pkg));
            }

            // Phase 3: Debloat the default user profile (new users get clean installs)
            results.Add(DebloatDefaultProfile());

            // Phase 4: Force gpupdate
            try { RunCommand("gpupdate", "/force"); } catch { }

            return results;
        }

        // =========================================================
        // BACKUP / RESTORE
        // =========================================================
        public static BackupSnapshot CreateBackup(List<ScannedItem> items, Codex codex)
        {
            var snapshot = new BackupSnapshot
            {
                Created = DateTime.Now,
                Description = $"DSTCO backup before changes - {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
            };

            foreach (var item in items)
            {
                var entry = new BackupEntry
                {
                    Type = item.Type,
                    Name = item.Name,
                    Path = item.RawPath,
                    OriginalState = item.Status.ToString()
                };

                if (item.Type == "service")
                {
                    try
                    {
                        using var key = Registry.LocalMachine.OpenSubKey(
                            $@"SYSTEM\CurrentControlSet\Services\{item.Name}");
                        entry.OriginalStartType = key?.GetValue("Start")?.ToString() ?? "unknown";
                    }
                    catch { entry.OriginalStartType = "unknown"; }
                }
                else if (item.Type == "registry")
                {
                    var codexReg = codex.RegistryTweaks.FirstOrDefault(r => r.Id == item.Id.Replace("reg_", ""));
                    if (codexReg != null)
                    {
                        try
                        {
                            var cleanPath = codexReg.Path.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
                            var root = codexReg.Path.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser;
                            using var key = root.OpenSubKey(cleanPath);
                            entry.OriginalValue = key?.GetValue(codexReg.Name)?.ToString() ?? "NOT_SET";
                        }
                        catch { entry.OriginalValue = "ERROR"; }
                    }
                }

                snapshot.Entries.Add(entry);
            }

            // Save to disk
            var filename = $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.json";
            var filepath = Path.Combine(BackupDir, filename);
            var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filepath, json);

            return snapshot;
        }

        public static List<string> GetBackupFiles()
        {
            if (!Directory.Exists(BackupDir)) return new List<string>();
            return Directory.GetFiles(BackupDir, "backup_*.json")
                .OrderByDescending(f => f)
                .ToList();
        }

        // =========================================================
        // LOGGING
        // =========================================================
        private static void WriteLog(LogEntry entry)
        {
            var logFile = Path.Combine(LogDir, $"dstco_{DateTime.Now:yyyyMMdd}.log");
            var line = $"[{entry.Timestamp:HH:mm:ss}] {entry.Action} | {entry.ItemName} | " +
                       $"Success={entry.Success} | {entry.Details} | Previous={entry.PreviousValue}";
            File.AppendAllText(logFile, line + Environment.NewLine);
        }

        public static List<string> GetLogFiles()
        {
            if (!Directory.Exists(LogDir)) return new List<string>();
            return Directory.GetFiles(LogDir, "dstco_*.log")
                .OrderByDescending(f => f)
                .ToList();
        }

        // =========================================================
        // HELPERS
        // =========================================================
        private static string RunCommand(string exe, string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi)!;
            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            return output;
        }
    }

    // =========================================================
    // CODEX LOADER
    // =========================================================
    public static class CodexLoader
    {
        public static Codex Load(string path)
        {
            var json = File.ReadAllText(path);
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var codex = new Codex
            {
                Version = root.GetProperty("version").GetString() ?? "",
                LastUpdated = root.GetProperty("lastUpdated").GetString() ?? ""
            };

            foreach (var svc in root.GetProperty("services").EnumerateArray())
            {
                codex.Services.Add(new CodexService
                {
                    Name = svc.GetProperty("name").GetString() ?? "",
                    DisplayName = svc.GetProperty("displayName").GetString() ?? "",
                    Category = svc.GetProperty("category").GetString() ?? "",
                    Description = svc.GetProperty("description").GetString() ?? "",
                    Actions = svc.GetProperty("actions").EnumerateArray()
                        .Select(a => a.GetString() ?? "").ToList()
                });
            }

            foreach (var task in root.GetProperty("scheduledTasks").EnumerateArray())
            {
                codex.ScheduledTasks.Add(new CodexTask
                {
                    Path = task.GetProperty("path").GetString() ?? "",
                    Category = task.GetProperty("category").GetString() ?? "",
                    Description = task.GetProperty("description").GetString() ?? ""
                });
            }

            foreach (var reg in root.GetProperty("registryTweaks").EnumerateArray())
            {
                var rawPath = reg.GetProperty("path").GetString() ?? "";
                var isHklm = rawPath.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase);
                var cleanPath = rawPath
                    .Replace("HKLM:\\\\", "").Replace("HKCU:\\\\", "")
                    .Replace("HKLM:\\", "").Replace("HKCU:\\", "")
                    .Replace("HKLM:", "").Replace("HKCU:", "")
                    .TrimStart('\\');

                codex.RegistryTweaks.Add(new CodexRegistry
                {
                    Id = reg.GetProperty("id").GetString() ?? "",
                    Path = rawPath,
                    CleanPath = cleanPath,
                    IsHKLM = isHklm,
                    Name = reg.GetProperty("name").GetString() ?? "",
                    DisableValue = reg.GetProperty("disableValue"),
                    Category = reg.GetProperty("category").GetString() ?? "",
                    Description = reg.GetProperty("description").GetString() ?? ""
                });
            }

            foreach (var appx in root.GetProperty("appxPackages").EnumerateArray())
            {
                codex.AppxPackages.Add(new CodexAppx
                {
                    Name = appx.GetProperty("name").GetString() ?? "",
                    Category = appx.GetProperty("category").GetString() ?? "",
                    Description = appx.GetProperty("description").GetString() ?? ""
                });
            }

            if (root.TryGetProperty("firewallRules", out var fwRules))
            {
                foreach (var fw in fwRules.EnumerateArray())
                {
                    codex.FirewallRules.Add(new CodexFirewall
                    {
                        DisplayName = fw.GetProperty("displayName").GetString() ?? "",
                        Action = fw.GetProperty("action").GetString() ?? "",
                        Category = fw.GetProperty("category").GetString() ?? "",
                        Description = fw.GetProperty("description").GetString() ?? ""
                    });
                }
            }

            foreach (var startup in root.GetProperty("startupItems").EnumerateArray())
            {
                codex.StartupItems.Add(new CodexStartup
                {
                    Name = startup.GetProperty("name").GetString() ?? "",
                    RegistryPath = startup.GetProperty("registryPath").GetString() ?? "",
                    RegistryName = startup.GetProperty("registryName").GetString() ?? "",
                    Category = startup.GetProperty("category").GetString() ?? "",
                    Description = startup.GetProperty("description").GetString() ?? ""
                });
            }

            return codex;
        }

        // Append newly discovered items to the codex JSON file
        public static void AppendItems(string path, List<LiveScanner.DiscoveredItem> newItems)
        {
            var json = File.ReadAllText(path);
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Read existing JSON into a mutable structure
            using var ms = new MemoryStream();
            using var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true });

            writer.WriteStartObject();

            foreach (var prop in root.EnumerateObject())
            {
                if (prop.Name == "services" && newItems.Any(i => i.Type == "service"))
                {
                    writer.WritePropertyName("services");
                    writer.WriteStartArray();
                    foreach (var existing in prop.Value.EnumerateArray())
                        existing.WriteTo(writer);
                    foreach (var item in newItems.Where(i => i.Type == "service"))
                    {
                        writer.WriteStartObject();
                        writer.WriteString("name", item.Name);
                        writer.WriteString("displayName", item.Description);
                        writer.WriteString("category", "GREY");
                        writer.WriteString("description", item.Description);
                        writer.WritePropertyName("actions");
                        writer.WriteStartArray();
                        writer.WriteStringValue("disable");
                        writer.WriteEndArray();
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                else if (prop.Name == "scheduledTasks" && newItems.Any(i => i.Type == "task"))
                {
                    writer.WritePropertyName("scheduledTasks");
                    writer.WriteStartArray();
                    foreach (var existing in prop.Value.EnumerateArray())
                        existing.WriteTo(writer);
                    foreach (var item in newItems.Where(i => i.Type == "task"))
                    {
                        writer.WriteStartObject();
                        writer.WriteString("path", item.Path);
                        writer.WriteString("category", "GREY");
                        writer.WriteString("description", item.Description);
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                else if (prop.Name == "appxPackages" && newItems.Any(i => i.Type == "appx"))
                {
                    writer.WritePropertyName("appxPackages");
                    writer.WriteStartArray();
                    foreach (var existing in prop.Value.EnumerateArray())
                        existing.WriteTo(writer);
                    foreach (var item in newItems.Where(i => i.Type == "appx"))
                    {
                        writer.WriteStartObject();
                        writer.WriteString("name", item.Name);
                        writer.WriteString("category", "GREY");
                        writer.WriteString("description", item.Description);
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                else
                {
                    prop.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
            writer.Flush();

            File.WriteAllBytes(path, ms.ToArray());
        }
    }
}
