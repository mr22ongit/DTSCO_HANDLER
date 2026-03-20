using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DSTCO
{
    public class DstcoSettings
    {
        public int EnforcerIntervalSeconds { get; set; } = 900; // 15 min default
        public string CodexPath { get; set; } = "";
        public int AutoScanIntervalMinutes { get; set; } = 0; // 0 = off
        public string PluginDirectory { get; set; } = "";
        public bool MinimizeToTray { get; set; } = false;
        public bool RunAtStartup { get; set; } = false;
        public bool AutoStartEnforcer { get; set; } = false;
        public Dictionary<string, bool> GaugeVisibility { get; set; } = new()
        {
            { "CPU", true }, { "RAM", true }, { "DISK", true }, { "NET", true },
            { "BLOAT", true }, { "ENFORCER", true },
            { "LED_ENFORCER", true }, { "LED_AUTOSCAN", true }, { "LED_FIREWALL", true }
        };

        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO");

        private static readonly string SettingsFile = Path.Combine(SettingsDir, "settings.json");

        public static DstcoSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    return JsonSerializer.Deserialize<DstcoSettings>(json) ?? new DstcoSettings();
                }
            }
            catch { }

            var settings = new DstcoSettings();
            // Set default plugin directory
            settings.PluginDirectory = Path.Combine(SettingsDir, "plugins");
            return settings;
        }

        public void Save()
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFile, json);
            ApplyStartup();
        }

        public bool EnforcerOnBoot { get; set; } = false;
        public string CodexUpdateUrl { get; set; } = "";

        // Add/remove from Windows startup via registry
        private void ApplyStartup()
        {
            try
            {
                var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
                if (key == null) return;

                if (RunAtStartup)
                {
                    var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";
                    key.SetValue("DTSCO_HANDLER", $"\"{exePath}\" --minimized");
                }
                else
                {
                    key.DeleteValue("DTSCO_HANDLER", false);
                }
            }
            catch { }

            ApplyEnforcerOnBoot();
        }

        // Register/remove a scheduled task for boot-time enforcement
        private void ApplyEnforcerOnBoot()
        {
            try
            {
                var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";
                if (EnforcerOnBoot && !string.IsNullOrEmpty(exePath))
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "schtasks",
                        Arguments = $"/Create /TN \"DTSCO_Enforcer\" /TR \"\\\"{exePath}\\\" --enforce-only\" /SC ONLOGON /RL HIGHEST /F",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    System.Diagnostics.Process.Start(psi)?.WaitForExit();
                }
                else
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "schtasks",
                        Arguments = "/Delete /TN \"DTSCO_Enforcer\" /F",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    System.Diagnostics.Process.Start(psi)?.WaitForExit();
                }
            }
            catch { }
        }
    }
}
