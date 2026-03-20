using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace DSTCO
{
    // Stores user decisions for enforcement
    public class EnforcementPolicy
    {
        public DateTime LastUpdated { get; set; }
        public List<EnforcementRule> Rules { get; set; } = new();
    }

    public class EnforcementRule
    {
        public string ItemId { get; set; } = "";
        public string Type { get; set; } = ""; // service, task, registry, appx
        public string Name { get; set; } = "";
        public string RawPath { get; set; } = "";
        public string DesiredState { get; set; } = ""; // disabled, removed, etc.
        public string DisableValue { get; set; } = ""; // for registry items
        public bool IsRegistryString { get; set; } // true if DisableValue is a string type
    }

    // The Enforcer runs periodically to ensure disabled items stay disabled
    public class Enforcer
    {
        private static readonly string PolicyDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO");

        private static readonly string PolicyFile = Path.Combine(PolicyDir, "enforcement_policy.json");

        private Timer? _timer;
        private bool _running;

        public event Action<string>? OnEnforcementAction;

        // Save a new enforcement policy
        public static void SavePolicy(EnforcementPolicy policy)
        {
            Directory.CreateDirectory(PolicyDir);
            policy.LastUpdated = DateTime.Now;
            var json = JsonSerializer.Serialize(policy, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(PolicyFile, json);
        }

        // Load existing policy
        public static EnforcementPolicy LoadPolicy()
        {
            if (!File.Exists(PolicyFile))
                return new EnforcementPolicy();

            var json = File.ReadAllText(PolicyFile);
            return JsonSerializer.Deserialize<EnforcementPolicy>(json) ?? new EnforcementPolicy();
        }

        // Add a rule to the policy
        public static void AddRule(EnforcementRule rule)
        {
            var policy = LoadPolicy();
            // Replace existing rule for same item
            policy.Rules.RemoveAll(r => r.ItemId == rule.ItemId);
            policy.Rules.Add(rule);
            SavePolicy(policy);
        }

        // Remove a rule (user re-enabled something)
        public static void RemoveRule(string itemId)
        {
            var policy = LoadPolicy();
            policy.Rules.RemoveAll(r => r.ItemId == itemId);
            SavePolicy(policy);
        }

        // Start periodic enforcement (interval in seconds for fine control)
        public void Start(int intervalSeconds = 900)
        {
            if (_running) return;
            _running = true;
            _timer = new Timer(EnforceAll, null, TimeSpan.Zero, TimeSpan.FromSeconds(intervalSeconds));
        }

        public void Stop()
        {
            _running = false;
            _timer?.Dispose();
            _timer = null;
        }

        public bool IsRunning => _running;

        // Check all rules and re-enforce any that drifted
        private void EnforceAll(object? state)
        {
            var policy = LoadPolicy();
            if (policy.Rules.Count == 0) return;

            foreach (var rule in policy.Rules)
            {
                try
                {
                    switch (rule.Type)
                    {
                        case "service":
                            EnforceService(rule);
                            break;
                        case "task":
                            EnforceTask(rule);
                            break;
                        case "registry":
                            EnforceRegistry(rule);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    OnEnforcementAction?.Invoke($"[ERROR] Failed to enforce {rule.Name}: {ex.Message}");
                }
            }
        }

        private void EnforceService(EnforcementRule rule)
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\{rule.Name}");
            if (key == null) return;

            var startType = (int)(key.GetValue("Start") ?? 3);
            if (startType != 4) // 4 = disabled
            {
                ActionEngine.DisableService(rule.Name);
                OnEnforcementAction?.Invoke($"[ENFORCED] Re-disabled service: {rule.Name}");
            }
        }

        private void EnforceTask(EnforcementRule rule)
        {
            // Quick check via schtasks
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks",
                Arguments = $"/Query /TN \"{rule.RawPath}\" /FO CSV /NH",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = System.Diagnostics.Process.Start(psi);
            var output = proc!.StandardOutput.ReadToEnd();
            proc.WaitForExit();

            if (output.Contains("Ready") || output.Contains("Running"))
            {
                ActionEngine.DisableScheduledTask(rule.RawPath);
                OnEnforcementAction?.Invoke($"[ENFORCED] Re-disabled task: {rule.Name}");
            }
        }

        private void EnforceRegistry(EnforcementRule rule)
        {
            // RawPath = "HKLM:\SOFTWARE\Policies\..." (key path with hive prefix)
            // Name = registry value name (e.g. "AllowTelemetry")
            var subKey = rule.RawPath.Replace("HKLM:\\", "").Replace("HKCU:\\", "");
            var root = rule.RawPath.StartsWith("HKLM")
                ? Microsoft.Win32.Registry.LocalMachine
                : Microsoft.Win32.Registry.CurrentUser;

            using var key = root.OpenSubKey(subKey);
            var currentVal = key?.GetValue(rule.Name)?.ToString();

            if (currentVal != rule.DisableValue)
            {
                object value = rule.IsRegistryString
                    ? rule.DisableValue
                    : int.Parse(rule.DisableValue);

                // RawPath already has the hive prefix that SetRegistryValue expects
                ActionEngine.SetRegistryValue(rule.RawPath, rule.Name, value);
                OnEnforcementAction?.Invoke($"[ENFORCED] Re-applied registry: {rule.Name}");
            }
        }
    }
}
