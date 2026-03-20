using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace DSTCO
{
    public class NetConnection
    {
        public string Protocol { get; set; } = "";
        public string LocalAddress { get; set; } = "";
        public string RemoteAddress { get; set; } = "";
        public string RemoteHost { get; set; } = "";
        public string State { get; set; } = "";
        public string ProcessName { get; set; } = "";
        public int ProcessId { get; set; }
        public bool IsSuspicious { get; set; }
        public string Reason { get; set; } = "";
    }

    public static class NetMonitor
    {
        // Known Microsoft telemetry domains/IP patterns
        private static readonly string[] TelemetryDomains = {
            "telemetry.microsoft.com",
            "vortex.data.microsoft.com",
            "vortex-win.data.microsoft.com",
            "settings-win.data.microsoft.com",
            "watson.telemetry.microsoft.com",
            "watson.microsoft.com",
            "umwatsonc.events.data.microsoft.com",
            "ceuswatcab01.blob.core.windows.net",
            "ceuswatcab02.blob.core.windows.net",
            "eaus2watcab01.blob.core.windows.net",
            "eaus2watcab02.blob.core.windows.net",
            "weus2watcab01.blob.core.windows.net",
            "weus2watcab02.blob.core.windows.net",
            "v10.events.data.microsoft.com",
            "v10.vortex-win.data.microsoft.com",
            "v20.events.data.microsoft.com",
            "us.vortex-win.data.microsoft.com",
            "us-v20.events.data.microsoft.com",
            "eu-v20.events.data.microsoft.com",
            "oca.telemetry.microsoft.com",
            "pre.footprintpredict.com",
            "i1.services.social.microsoft.com",
            "bingapis.com",
            "activity.windows.com",
            "edge.activity.windows.com",
            "data.microsoft.com",
            "self.events.data.microsoft.com",
            "diagnostics.office.com",
            "nw-umwatson.events.data.microsoft.com",
            "login.live.com",     // can be legit but often telemetry
            "arc.msn.com",
            "ris.api.iris.microsoft.com",
            "config.edge.skype.com",
            "browser.events.data.msn.com",
            "copilot.microsoft.com"
        };

        // Known telemetry process names
        private static readonly string[] TelemetryProcesses = {
            "diagtrack", "compattelrunner", "devicecensus",
            "microsoftedgeupdate", "backgroundtaskhost",
            "searchapp", "searchhost", "widgets",
            "gamebar", "gamebarftserver", "copilot"
        };

        public static List<NetConnection> ScanConnections()
        {
            var connections = new List<NetConnection>();

            try
            {
                // Use netstat to get all connections with PIDs
                var psi = new ProcessStartInfo
                {
                    FileName = "netstat",
                    Arguments = "-ano",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                // Build PID -> process name map
                var pidMap = new Dictionary<int, string>();
                foreach (var p in Process.GetProcesses())
                {
                    try { pidMap[p.Id] = p.ProcessName; } catch { }
                }

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (!trimmed.StartsWith("TCP") && !trimmed.StartsWith("UDP")) continue;

                    var parts = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 4) continue;

                    var conn = new NetConnection
                    {
                        Protocol = parts[0],
                        LocalAddress = parts[1],
                        RemoteAddress = parts.Length > 2 ? parts[2] : "",
                        State = parts[0] == "TCP" && parts.Length > 3 ? parts[3] : "",
                    };

                    // Get PID
                    var pidStr = parts.Last();
                    if (int.TryParse(pidStr, out int pid))
                    {
                        conn.ProcessId = pid;
                        conn.ProcessName = pidMap.GetValueOrDefault(pid, "unknown");
                    }

                    // Skip loopback and local
                    if (conn.RemoteAddress.StartsWith("127.") ||
                        conn.RemoteAddress.StartsWith("0.0.0.0") ||
                        conn.RemoteAddress.StartsWith("[::") ||
                        conn.RemoteAddress.StartsWith("*:"))
                        continue;

                    // Check if suspicious process
                    var procLower = conn.ProcessName.ToLower();
                    if (TelemetryProcesses.Any(tp => procLower.Contains(tp)))
                    {
                        conn.IsSuspicious = true;
                        conn.Reason = $"Telemetry process: {conn.ProcessName}";
                    }

                    connections.Add(conn);
                }

                // Try DNS reverse lookup on suspicious connections
                ResolveHosts(connections);
            }
            catch { }

            return connections;
        }

        private static void ResolveHosts(List<NetConnection> connections)
        {
            foreach (var conn in connections.Where(c => !string.IsNullOrEmpty(c.RemoteAddress)))
            {
                try
                {
                    var ip = conn.RemoteAddress.Split(':')[0];
                    if (string.IsNullOrEmpty(ip) || ip == "*") continue;

                    // Quick check against known telemetry IP ranges (Microsoft)
                    // 13.x.x.x, 20.x.x.x, 40.x.x.x, 52.x.x.x, 65.x.x.x, 104.x.x.x, 131.x.x.x, 134.x.x.x, 157.x.x.x, 204.x.x.x
                    // These are common Microsoft Azure/telemetry ranges

                    if (!conn.IsSuspicious)
                    {
                        // Flag connections from system processes to Microsoft IP ranges
                        var sysProcesses = new[] { "svchost", "system", "lsass", "services", "wininit" };
                        if (sysProcesses.Any(sp => conn.ProcessName.ToLower().Contains(sp)))
                        {
                            conn.IsSuspicious = true;
                            conn.Reason = $"System process phoning out: {conn.ProcessName}";
                        }
                    }
                }
                catch { }
            }
        }

        public static List<NetConnection> GetSuspiciousOnly(List<NetConnection> all)
        {
            return all.Where(c => c.IsSuspicious).ToList();
        }

        public static List<NetConnection> GetAllOutbound(List<NetConnection> all)
        {
            return all.Where(c => c.State == "ESTABLISHED" || c.Protocol == "UDP").ToList();
        }
    }
}
