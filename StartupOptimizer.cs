using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace DSTCO
{
    public class StartupEntry
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public string Location { get; set; } = ""; // HKCU_Run, HKLM_Run, StartupFolder
        public string Status { get; set; } = ""; // Enabled, Disabled
        public long FileSizeKB { get; set; }
        public string Impact { get; set; } = ""; // LOW, MEDIUM, HIGH
        public string Reason { get; set; } = "";
    }

    public static class StartupOptimizer
    {
        // Known high-impact startup items
        private static readonly Dictionary<string, string> KnownImpact = new(StringComparer.OrdinalIgnoreCase)
        {
            { "OneDrive", "HIGH" }, { "OneDriveSetup", "HIGH" },
            { "Steam", "MEDIUM" }, { "EpicGamesLauncher", "MEDIUM" },
            { "Spotify", "MEDIUM" }, { "Discord", "MEDIUM" },
            { "Teams", "HIGH" }, { "Outlook", "HIGH" },
            { "SecurityHealth", "LOW" }, { "RtHDVCpl", "LOW" },
            { "iCUE", "MEDIUM" }, { "CorsairGamingAudio", "LOW" },
            { "NvBackend", "MEDIUM" }, { "AMDRSServ", "MEDIUM" },
        };

        public static List<StartupEntry> ScanStartup()
        {
            var entries = new List<StartupEntry>();

            // HKCU Run
            entries.AddRange(ScanRegistryRun(
                Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU_Run"));

            // HKLM Run
            entries.AddRange(ScanRegistryRun(
                Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM_Run"));

            // HKCU RunOnce
            entries.AddRange(ScanRegistryRun(
                Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU_RunOnce"));

            // Shell:Startup folder
            var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if (Directory.Exists(startupFolder))
            {
                foreach (var file in Directory.GetFiles(startupFolder))
                {
                    var name = System.IO.Path.GetFileNameWithoutExtension(file);
                    entries.Add(new StartupEntry
                    {
                        Name = name,
                        Path = file,
                        Location = "StartupFolder",
                        Status = "Enabled",
                        FileSizeKB = new FileInfo(file).Length / 1024
                    });
                }
            }

            // Classify impact
            foreach (var entry in entries)
            {
                var nameKey = KnownImpact.Keys.FirstOrDefault(k =>
                    entry.Name.Contains(k, StringComparison.OrdinalIgnoreCase));

                if (nameKey != null)
                {
                    entry.Impact = KnownImpact[nameKey];
                    entry.Reason = $"Known {entry.Impact.ToLower()} impact: {nameKey}";
                }
                else
                {
                    // Estimate by file size and type
                    entry.Impact = entry.FileSizeKB > 5000 ? "HIGH" :
                                   entry.FileSizeKB > 1000 ? "MEDIUM" : "LOW";
                    entry.Reason = $"Estimated by binary size ({entry.FileSizeKB}KB)";
                }
            }

            return entries.OrderByDescending(e => e.Impact switch
            {
                "HIGH" => 3, "MEDIUM" => 2, _ => 1
            }).ToList();
        }

        private static List<StartupEntry> ScanRegistryRun(RegistryKey root, string path, string location)
        {
            var entries = new List<StartupEntry>();
            try
            {
                using var key = root.OpenSubKey(path);
                if (key == null) return entries;

                foreach (var name in key.GetValueNames())
                {
                    var value = key.GetValue(name)?.ToString() ?? "";
                    var exePath = ExtractExePath(value);
                    long size = 0;

                    try
                    {
                        if (File.Exists(exePath))
                            size = new FileInfo(exePath).Length / 1024;
                    }
                    catch { }

                    entries.Add(new StartupEntry
                    {
                        Name = name,
                        Path = value,
                        Location = location,
                        Status = "Enabled",
                        FileSizeKB = size
                    });
                }
            }
            catch { }
            return entries;
        }

        private static string ExtractExePath(string value)
        {
            var path = value.Trim('"');
            var exeIdx = path.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0) path = path.Substring(0, exeIdx + 4);
            return Environment.ExpandEnvironmentVariables(path.Trim('"'));
        }

        public static LogEntry DisableStartupEntry(StartupEntry entry)
        {
            var log = new LogEntry { Timestamp = DateTime.Now, ItemName = entry.Name, Action = ActionType.Disable };

            try
            {
                if (entry.Location == "StartupFolder")
                {
                    if (File.Exists(entry.Path))
                    {
                        var disabled = entry.Path + ".disabled";
                        File.Move(entry.Path, disabled);
                        log.Success = true;
                        log.Details = $"Renamed to .disabled";
                    }
                }
                else
                {
                    var isHklm = entry.Location.StartsWith("HKLM");
                    var root = isHklm ? Registry.LocalMachine : Registry.CurrentUser;
                    var regPath = entry.Location.Contains("RunOnce")
                        ? @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"
                        : @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

                    using var key = root.OpenSubKey(regPath, true);
                    if (key != null)
                    {
                        log.PreviousValue = key.GetValue(entry.Name)?.ToString() ?? "";
                        key.DeleteValue(entry.Name, false);
                        log.Success = true;
                        log.Details = $"Removed from {entry.Location}";
                    }
                }
            }
            catch (Exception ex)
            {
                log.Success = false;
                log.Details = ex.Message;
            }

            return log;
        }
    }
}
