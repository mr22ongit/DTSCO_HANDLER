using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSTCO
{
    // Blocks telemetry domains by adding 0.0.0.0 entries to Windows hosts file
    // This is a DNS-level block — even if a service restarts, it can't resolve the domain
    public static class HostsBlocker
    {
        private static readonly string HostsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "drivers", "etc", "hosts");

        private static readonly string Marker = "# DTSCO_HANDLER BLOCK";
        private static readonly string MarkerEnd = "# DTSCO_HANDLER BLOCK END";

        // Known telemetry domains to block
        public static readonly string[] TelemetryDomains = {
            // Core telemetry
            "telemetry.microsoft.com",
            "vortex.data.microsoft.com",
            "vortex-win.data.microsoft.com",
            "settings-win.data.microsoft.com",
            "watson.telemetry.microsoft.com",
            "watson.microsoft.com",
            "umwatsonc.events.data.microsoft.com",
            "v10.events.data.microsoft.com",
            "v10.vortex-win.data.microsoft.com",
            "v20.events.data.microsoft.com",
            "us.vortex-win.data.microsoft.com",
            "us-v20.events.data.microsoft.com",
            "eu-v20.events.data.microsoft.com",
            "oca.telemetry.microsoft.com",
            "self.events.data.microsoft.com",
            "nw-umwatson.events.data.microsoft.com",
            "kmwatsonc.events.data.microsoft.com",
            "ceuswatcab01.blob.core.windows.net",
            "ceuswatcab02.blob.core.windows.net",

            // Activity / timeline
            "activity.windows.com",
            "edge.activity.windows.com",

            // Advertising
            "arc.msn.com",
            "ris.api.iris.microsoft.com",
            "pre.footprintpredict.com",
            "ads.msn.com",
            "adnxs.com",
            "ad.doubleclick.net",
            "ads1.msn.com",
            "a.ads1.msn.com",
            "a.ads2.msn.com",

            // Bing / Cortana
            "bingapis.com",
            "www.bing.com",
            "r.bat.bing.com",

            // Copilot
            "copilot.microsoft.com",
            "sydney.bing.com",

            // Diagnostics
            "diagnostics.office.com",
            "browser.events.data.msn.com",

            // Social
            "i1.services.social.microsoft.com",

            // Edge config
            "config.edge.skype.com",

            // OneDrive telemetry
            "vortex.data.microsoft.com",
            "sqm.telemetry.microsoft.com",

            // Feedback
            "feedback.microsoft.com",
            "feedback.windows.com",
            "feedback.search.microsoft.com"
        };

        // Get current blocked domains from hosts file
        public static List<string> GetBlockedDomains()
        {
            var blocked = new List<string>();
            if (!File.Exists(HostsPath)) return blocked;

            try
            {
                var lines = File.ReadAllLines(HostsPath);
                bool inBlock = false;

                foreach (var line in lines)
                {
                    if (line.Trim() == Marker) { inBlock = true; continue; }
                    if (line.Trim() == MarkerEnd) { inBlock = false; continue; }

                    if (inBlock && line.StartsWith("0.0.0.0"))
                    {
                        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2) blocked.Add(parts[1]);
                    }
                }
            }
            catch { }

            return blocked;
        }

        // Add domains to hosts file
        public static (int added, int skipped) BlockDomains(string[] domains)
        {
            try
            {
                var existing = GetBlockedDomains();
                var existingSet = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

                // Also check for non-DTSCO entries
                var allLines = File.Exists(HostsPath) ? File.ReadAllLines(HostsPath).ToList() : new List<string>();
                var allBlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in allLines)
                {
                    if (line.StartsWith("0.0.0.0") || line.StartsWith("127.0.0.1"))
                    {
                        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2) allBlocked.Add(parts[1]);
                    }
                }

                var toAdd = domains.Where(d => !allBlocked.Contains(d)).ToArray();
                if (toAdd.Length == 0) return (0, domains.Length);

                // Remove old DTSCO block if exists
                RemoveDtscoBlock(allLines);

                // Add new block
                allLines.Add("");
                allLines.Add(Marker);
                foreach (var domain in existingSet.Union(toAdd))
                    allLines.Add($"0.0.0.0 {domain}");
                allLines.Add(MarkerEnd);

                File.WriteAllLines(HostsPath, allLines);

                // Flush DNS cache
                FlushDns();

                return (toAdd.Length, domains.Length - toAdd.Length);
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to modify hosts file (need admin): {ex.Message}");
            }
        }

        // Block all known telemetry domains
        public static (int added, int skipped) BlockAllTelemetry()
        {
            return BlockDomains(TelemetryDomains);
        }

        // Unblock specific domains
        public static int UnblockDomains(string[] domains)
        {
            try
            {
                var allLines = File.ReadAllLines(HostsPath).ToList();
                var toRemove = new HashSet<string>(domains, StringComparer.OrdinalIgnoreCase);
                int removed = 0;

                // Rebuild DTSCO block without the removed domains
                var blocked = GetBlockedDomains();
                var remaining = blocked.Where(d => !toRemove.Contains(d)).ToList();
                removed = blocked.Count - remaining.Count;

                RemoveDtscoBlock(allLines);

                if (remaining.Count > 0)
                {
                    allLines.Add("");
                    allLines.Add(Marker);
                    foreach (var domain in remaining)
                        allLines.Add($"0.0.0.0 {domain}");
                    allLines.Add(MarkerEnd);
                }

                File.WriteAllLines(HostsPath, allLines);
                FlushDns();

                return removed;
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to modify hosts file: {ex.Message}");
            }
        }

        // Remove all DTSCO blocks from hosts file
        public static int UnblockAll()
        {
            try
            {
                var blocked = GetBlockedDomains();
                var allLines = File.ReadAllLines(HostsPath).ToList();
                RemoveDtscoBlock(allLines);
                File.WriteAllLines(HostsPath, allLines);
                FlushDns();
                return blocked.Count;
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to modify hosts file: {ex.Message}");
            }
        }

        private static void RemoveDtscoBlock(List<string> lines)
        {
            bool inBlock = false;
            lines.RemoveAll(line =>
            {
                if (line.Trim() == Marker) { inBlock = true; return true; }
                if (line.Trim() == MarkerEnd) { inBlock = false; return true; }
                return inBlock;
            });
        }

        private static void FlushDns()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "ipconfig",
                    Arguments = "/flushdns",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                System.Diagnostics.Process.Start(psi)?.WaitForExit();
            }
            catch { }
        }
    }
}
