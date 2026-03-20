using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
// WMI queries handled via PowerShell/CIM instead of System.Management
using System.ServiceProcess;
using Microsoft.Win32;

namespace DSTCO
{
    public class DiagResult
    {
        public string Category { get; set; } = "";
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
        public string Status { get; set; } = "OK"; // OK, WARN, DANGER, INFO
        public string Details { get; set; } = "";
    }

    public static class SystemDiagnostics
    {
        // =========================================================
        // 2. TOP PROCESSES
        // =========================================================
        public static List<DiagResult> GetTopProcesses(int count = 10)
        {
            var results = new List<DiagResult>();
            try
            {
                var procs = Process.GetProcesses()
                    .Where(p => { try { return p.WorkingSet64 > 0; } catch { return false; } })
                    .OrderByDescending(p => { try { return p.WorkingSet64; } catch { return 0L; } })
                    .Take(count);

                foreach (var p in procs)
                {
                    try
                    {
                        results.Add(new DiagResult
                        {
                            Category = "PROCESSES",
                            Name = p.ProcessName,
                            Value = $"{p.WorkingSet64 / (1024 * 1024)}MB RAM | PID:{p.Id} | Threads:{p.Threads.Count}",
                            Status = p.WorkingSet64 > 500_000_000 ? "WARN" : "OK"
                        });
                    }
                    catch { }
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 3. DISK I/O
        // =========================================================
        public static List<DiagResult> GetDiskIO()
        {
            var results = new List<DiagResult>();
            try
            {
                foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
                {
                    var totalGB = drive.TotalSize / (1024.0 * 1024 * 1024);
                    var freeGB = drive.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                    var usedPct = ((totalGB - freeGB) / totalGB) * 100;

                    results.Add(new DiagResult
                    {
                        Category = "DISK",
                        Name = $"{drive.Name} ({drive.DriveFormat})",
                        Value = $"{freeGB:F1}GB free / {totalGB:F1}GB total ({usedPct:F0}% used)",
                        Status = usedPct > 90 ? "DANGER" : usedPct > 75 ? "WARN" : "OK",
                        Details = drive.VolumeLabel
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 4. BOOT TIME
        // =========================================================
        public static DiagResult GetBootTime()
        {
            try
            {
                var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
                var bootTime = DateTime.Now - uptime;
                return new DiagResult
                {
                    Category = "SYSTEM",
                    Name = "Boot Time",
                    Value = $"Booted: {bootTime:yyyy-MM-dd HH:mm} | Uptime: {uptime.Days}d {uptime.Hours}h {uptime.Minutes}m",
                    Status = uptime.TotalDays > 7 ? "WARN" : "OK",
                    Details = uptime.TotalDays > 7 ? "Consider rebooting — uptime over 7 days" : ""
                };
            }
            catch { return new DiagResult { Category = "SYSTEM", Name = "Boot Time", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 5. SERVICE HEALTH — crashed services
        // =========================================================
        public static List<DiagResult> GetServiceHealth()
        {
            var results = new List<DiagResult>();
            try
            {
                foreach (var svc in ServiceController.GetServices())
                {
                    try
                    {
                        // Find services that should be running but aren't
                        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{svc.ServiceName}");
                        var startType = (int)(key?.GetValue("Start") ?? 4);

                        // Auto-start services that are stopped = potential crash
                        if (startType == 2 && svc.Status == ServiceControllerStatus.Stopped)
                        {
                            results.Add(new DiagResult
                            {
                                Category = "SERVICES",
                                Name = svc.ServiceName,
                                Value = $"Auto-start but STOPPED — {svc.DisplayName}",
                                Status = "WARN",
                                Details = "May have crashed or failed to start"
                            });
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 6. EVENT LOG — recent errors
        // =========================================================
        public static List<DiagResult> GetRecentErrors(int maxEntries = 15)
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = $"-NoProfile -Command \"Get-EventLog -LogName System -EntryType Error -Newest {maxEntries} | Select-Object TimeGenerated, Source, Message | Format-List\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                string time = "", source = "", message = "";
                foreach (var line in output.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("TimeGenerated")) time = trimmed.Split(':', 2).Last().Trim();
                    else if (trimmed.StartsWith("Source")) source = trimmed.Split(':', 2).Last().Trim();
                    else if (trimmed.StartsWith("Message"))
                    {
                        message = trimmed.Split(':', 2).Last().Trim();
                        if (message.Length > 120) message = message.Substring(0, 120) + "...";

                        results.Add(new DiagResult
                        {
                            Category = "EVENTS",
                            Name = source,
                            Value = $"[{time}] {message}",
                            Status = "DANGER"
                        });
                    }
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 7. DRIVER INFO
        // =========================================================
        public static List<DiagResult> GetDriverInfo()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceName -ne $null } | Select-Object DeviceName, DriverVersion, Manufacturer, DriverDate | Sort-Object DeviceName | Format-Table -HideTableHeaders -AutoSize | Out-String -Width 500\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;
                    results.Add(new DiagResult
                    {
                        Category = "DRIVERS",
                        Name = trimmed.Length > 60 ? trimmed.Substring(0, 60) : trimmed,
                        Value = trimmed.Length > 60 ? trimmed.Substring(60).Trim() : "",
                        Status = "INFO"
                    });
                }
            }
            catch { }
            return results.Take(50).ToList(); // cap at 50
        }

        // =========================================================
        // 8. BANDWIDTH MONITOR
        // =========================================================
        public static DiagResult GetBandwidth()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"$c = Get-Counter '\\Network Interface(*)\\Bytes Total/sec' -ErrorAction SilentlyContinue; ($c.CounterSamples | Measure-Object -Property CookedValue -Sum).Sum\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                float.TryParse(output, out float bytes);
                var kbps = bytes / 1024;
                return new DiagResult
                {
                    Category = "NETWORK",
                    Name = "Bandwidth",
                    Value = kbps > 1024 ? $"{kbps / 1024:F1}MB/s" : $"{kbps:F0}KB/s",
                    Status = kbps > 10240 ? "WARN" : "OK"
                };
            }
            catch { return new DiagResult { Category = "NETWORK", Name = "Bandwidth", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 9. ACTIVE PORTS
        // =========================================================
        public static List<DiagResult> GetActivePorts()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "netstat", Arguments = "-ano",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                var pidMap = new Dictionary<int, string>();
                foreach (var p in Process.GetProcesses())
                    try { pidMap[p.Id] = p.ProcessName; } catch { }

                var listening = output.Split('\n')
                    .Where(l => l.Contains("LISTENING"))
                    .Take(30);

                foreach (var line in listening)
                {
                    var parts = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 5) continue;
                    int.TryParse(parts.Last(), out int pid);
                    var procName = pidMap.GetValueOrDefault(pid, "unknown");

                    results.Add(new DiagResult
                    {
                        Category = "PORTS",
                        Name = parts[1],
                        Value = $"{procName} (PID:{pid})",
                        Status = "INFO"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 11. PING MONITOR
        // =========================================================
        public static DiagResult GetPingHealth()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "ping", Arguments = "-n 1 -w 2000 8.8.8.8",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                if (output.Contains("time=") || output.Contains("time<"))
                {
                    var timeIdx = output.IndexOf("time");
                    var ms = output.Substring(timeIdx, 15).Trim();
                    return new DiagResult
                    {
                        Category = "NETWORK", Name = "Internet Latency",
                        Value = ms, Status = "OK"
                    };
                }
                return new DiagResult { Category = "NETWORK", Name = "Internet Latency", Value = "TIMEOUT", Status = "DANGER" };
            }
            catch { return new DiagResult { Category = "NETWORK", Name = "Internet Latency", Value = "Error", Status = "DANGER" }; }
        }

        // =========================================================
        // 12. OPEN SHARES
        // =========================================================
        public static List<DiagResult> GetOpenShares()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "net", Arguments = "share",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n').Skip(4))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("The command")) continue;
                    results.Add(new DiagResult
                    {
                        Category = "SECURITY", Name = "Network Share",
                        Value = trimmed, Status = trimmed.Contains("$") ? "INFO" : "WARN"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 14. USER ACCOUNT AUDIT
        // =========================================================
        public static List<DiagResult> GetUserAccounts()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-LocalUser | Select-Object Name, Enabled, LastLogon, PasswordRequired | Format-Table -HideTableHeaders\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;
                    var isAdmin = trimmed.Contains("True");
                    results.Add(new DiagResult
                    {
                        Category = "SECURITY", Name = "User Account",
                        Value = trimmed, Status = "INFO"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 15. SCHEDULED TASK AUDIT — SYSTEM tasks
        // =========================================================
        public static List<DiagResult> GetSuspiciousSystemTasks()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-ScheduledTask | Where-Object { $_.Principal.UserId -eq 'SYSTEM' -and $_.State -eq 'Ready' } | Select-Object TaskName, TaskPath | Format-Table -HideTableHeaders\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(30))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;
                    results.Add(new DiagResult
                    {
                        Category = "SECURITY", Name = "SYSTEM Task",
                        Value = trimmed, Status = "INFO"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 16. USB DEVICE HISTORY
        // =========================================================
        public static List<DiagResult> GetUsbHistory()
        {
            var results = new List<DiagResult>();
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
                if (key == null) return results;

                foreach (var subKeyName in key.GetSubKeyNames().Take(20))
                {
                    using var subKey = key.OpenSubKey(subKeyName);
                    if (subKey == null) continue;

                    foreach (var instanceName in subKey.GetSubKeyNames().Take(5))
                    {
                        using var instance = subKey.OpenSubKey(instanceName);
                        var desc = instance?.GetValue("DeviceDesc")?.ToString() ?? "";
                        if (string.IsNullOrEmpty(desc)) continue;
                        // Clean up device desc
                        var semiIdx = desc.LastIndexOf(';');
                        if (semiIdx >= 0) desc = desc.Substring(semiIdx + 1);

                        results.Add(new DiagResult
                        {
                            Category = "HARDWARE", Name = "USB Device",
                            Value = desc, Status = "INFO"
                        });
                    }
                }
            }
            catch { }
            return results.GroupBy(r => r.Value).Select(g => g.First()).ToList();
        }

        // =========================================================
        // 17. SMART DISK HEALTH
        // =========================================================
        public static List<DiagResult> GetDiskHealth()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-PhysicalDisk | Select-Object FriendlyName, MediaType, HealthStatus, OperationalStatus, Size | Format-Table -HideTableHeaders\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;
                    var isHealthy = trimmed.Contains("Healthy");
                    results.Add(new DiagResult
                    {
                        Category = "HARDWARE", Name = "Disk Health",
                        Value = trimmed,
                        Status = isHealthy ? "OK" : "DANGER"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 19. RAM INFO
        // =========================================================
        public static List<DiagResult> GetRamInfo()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-CimInstance Win32_PhysicalMemory | Select-Object BankLabel, Capacity, Speed, Manufacturer | Format-Table -HideTableHeaders\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;
                    results.Add(new DiagResult
                    {
                        Category = "HARDWARE", Name = "RAM Stick",
                        Value = trimmed, Status = "INFO"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 20. MOTHERBOARD INFO
        // =========================================================
        public static DiagResult GetMotherboardInfo()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"$b = Get-CimInstance Win32_BaseBoard; $bios = Get-CimInstance Win32_BIOS; Write-Output \\\"$($b.Manufacturer) $($b.Product) | BIOS: $($bios.SMBIOSBIOSVersion) ($($bios.ReleaseDate.ToString('yyyy-MM-dd')))\\\"\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                return new DiagResult { Category = "HARDWARE", Name = "Motherboard", Value = output, Status = "INFO" };
            }
            catch { return new DiagResult { Category = "HARDWARE", Name = "Motherboard", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 21. PAGE FAULT RATE
        // =========================================================
        public static DiagResult GetPageFaultRate()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-Counter '\\Memory\\Page Faults/sec' -ErrorAction SilentlyContinue).CounterSamples[0].CookedValue\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                float.TryParse(output, out float rate);
                return new DiagResult
                {
                    Category = "PERFORMANCE", Name = "Page Faults/sec",
                    Value = $"{rate:F0}/sec",
                    Status = rate > 1000 ? "WARN" : "OK",
                    Details = rate > 1000 ? "High page fault rate — system may be thrashing swap" : ""
                };
            }
            catch { return new DiagResult { Category = "PERFORMANCE", Name = "Page Faults", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 22. INTERRUPT RATE
        // =========================================================
        public static DiagResult GetInterruptRate()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-Counter '\\Processor(_Total)\\Interrupts/sec' -ErrorAction SilentlyContinue).CounterSamples[0].CookedValue\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                float.TryParse(output, out float rate);
                return new DiagResult
                {
                    Category = "PERFORMANCE", Name = "Interrupts/sec",
                    Value = $"{rate:F0}/sec",
                    Status = rate > 10000 ? "WARN" : "OK",
                    Details = rate > 10000 ? "High interrupt rate — possible driver or hardware issue" : ""
                };
            }
            catch { return new DiagResult { Category = "PERFORMANCE", Name = "Interrupts", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 23. CONTEXT SWITCH RATE
        // =========================================================
        public static DiagResult GetContextSwitchRate()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-Counter '\\System\\Context Switches/sec' -ErrorAction SilentlyContinue).CounterSamples[0].CookedValue\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                float.TryParse(output, out float rate);
                return new DiagResult
                {
                    Category = "PERFORMANCE", Name = "Context Switches/sec",
                    Value = $"{rate:F0}/sec",
                    Status = rate > 50000 ? "WARN" : "OK",
                    Details = rate > 50000 ? "High context switching — too many threads fighting for CPU" : ""
                };
            }
            catch { return new DiagResult { Category = "PERFORMANCE", Name = "Context Switches", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 24. DISK QUEUE LENGTH
        // =========================================================
        public static DiagResult GetDiskQueueLength()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-Counter '\\PhysicalDisk(_Total)\\Current Disk Queue Length' -ErrorAction SilentlyContinue).CounterSamples[0].CookedValue\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                float.TryParse(output, out float queue);
                return new DiagResult
                {
                    Category = "PERFORMANCE", Name = "Disk Queue",
                    Value = $"{queue:F1}",
                    Status = queue > 2 ? "WARN" : "OK",
                    Details = queue > 2 ? "Disk queue > 2 — disk is a bottleneck" : ""
                };
            }
            catch { return new DiagResult { Category = "PERFORMANCE", Name = "Disk Queue", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 25. SFC SCAN RESULTS
        // =========================================================
        public static DiagResult GetSfcStatus()
        {
            try
            {
                var logPath = @"C:\Windows\Logs\CBS\CBS.log";
                if (!File.Exists(logPath))
                    return new DiagResult { Category = "WINDOWS", Name = "SFC Status", Value = "No CBS log found", Status = "INFO" };

                var lastLines = File.ReadLines(logPath).Reverse().Take(200);
                var violations = lastLines.Count(l => l.Contains("Cannot repair") || l.Contains("corrupt"));
                var repaired = lastLines.Count(l => l.Contains("Successfully repaired"));

                return new DiagResult
                {
                    Category = "WINDOWS", Name = "System File Integrity",
                    Value = $"Violations: {violations} | Repaired: {repaired}",
                    Status = violations > 0 ? "WARN" : "OK",
                    Details = violations > 0 ? "Run 'sfc /scannow' as admin to repair" : "System files intact"
                };
            }
            catch { return new DiagResult { Category = "WINDOWS", Name = "SFC Status", Value = "Cannot read", Status = "INFO" }; }
        }

        // =========================================================
        // 27. PENDING REBOOT
        // =========================================================
        public static DiagResult GetPendingReboot()
        {
            try
            {
                bool pending = false;
                string reason = "";

                // Check Component Based Servicing
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                {
                    if (key != null) { pending = true; reason = "Component servicing"; }
                }

                // Check Windows Update
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                {
                    if (key != null) { pending = true; reason += (reason.Length > 0 ? " + " : "") + "Windows Update"; }
                }

                // Check pending file rename
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager"))
                {
                    var val = key?.GetValue("PendingFileRenameOperations");
                    if (val != null) { pending = true; reason += (reason.Length > 0 ? " + " : "") + "File rename ops"; }
                }

                return new DiagResult
                {
                    Category = "WINDOWS", Name = "Pending Reboot",
                    Value = pending ? $"YES — {reason}" : "No",
                    Status = pending ? "WARN" : "OK"
                };
            }
            catch { return new DiagResult { Category = "WINDOWS", Name = "Pending Reboot", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 28. WINDOWS UPDATE HISTORY
        // =========================================================
        public static List<DiagResult> GetUpdateHistory()
        {
            var results = new List<DiagResult>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 10 | ForEach-Object { \\\"$($_.InstalledOn.ToString('yyyy-MM-dd')) | $($_.HotFixID) | $($_.Description)\\\" }\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd();
                proc.WaitForExit();

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    results.Add(new DiagResult
                    {
                        Category = "WINDOWS", Name = "Update",
                        Value = line.Trim(), Status = "INFO"
                    });
                }
            }
            catch { }
            return results;
        }

        // =========================================================
        // 29. ACTIVATION STATUS
        // =========================================================
        public static DiagResult GetActivationStatus()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-CimInstance SoftwareLicensingProduct | Where-Object { $_.PartialProductKey -ne $null }).LicenseStatus\"",
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                var status = output == "1" ? "Activated" : $"Not activated (status: {output})";
                return new DiagResult
                {
                    Category = "WINDOWS", Name = "Activation",
                    Value = status,
                    Status = output == "1" ? "OK" : "WARN"
                };
            }
            catch { return new DiagResult { Category = "WINDOWS", Name = "Activation", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // 30. LICENSE/EDITION INFO
        // =========================================================
        public static DiagResult GetEditionInfo()
        {
            try
            {
                var edition = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")
                    ?.GetValue("ProductName")?.ToString() ?? "Unknown";
                var build = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")
                    ?.GetValue("CurrentBuild")?.ToString() ?? "";
                var ubr = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")
                    ?.GetValue("UBR")?.ToString() ?? "";

                return new DiagResult
                {
                    Category = "WINDOWS", Name = "Edition",
                    Value = $"{edition} (Build {build}.{ubr})",
                    Status = "INFO"
                };
            }
            catch { return new DiagResult { Category = "WINDOWS", Name = "Edition", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // PROCESS/THREAD/HANDLE COUNTS
        // =========================================================
        public static DiagResult GetSystemCounts()
        {
            try
            {
                var procs = Process.GetProcesses();
                var threads = procs.Sum(p => { try { return p.Threads.Count; } catch { return 0; } });
                var handles = procs.Sum(p => { try { return p.HandleCount; } catch { return 0; } });

                return new DiagResult
                {
                    Category = "SYSTEM", Name = "System Counts",
                    Value = $"Processes: {procs.Length} | Threads: {threads:N0} | Handles: {handles:N0}",
                    Status = procs.Length > 400 ? "WARN" : "OK"
                };
            }
            catch { return new DiagResult { Category = "SYSTEM", Name = "Counts", Value = "Unknown", Status = "INFO" }; }
        }

        // =========================================================
        // MASTER: RUN ALL DIAGNOSTICS
        // =========================================================
        public static List<DiagResult> RunAll()
        {
            var results = new List<DiagResult>();

            // System
            results.Add(GetEditionInfo());
            results.Add(GetBootTime());
            results.Add(GetSystemCounts());
            results.Add(GetActivationStatus());
            results.Add(GetPendingReboot());

            // Hardware
            results.Add(GetMotherboardInfo());
            results.AddRange(GetDiskIO());
            results.AddRange(GetDiskHealth());
            results.AddRange(GetRamInfo());
            results.AddRange(GetUsbHistory());

            // Performance
            results.Add(GetPageFaultRate());
            results.Add(GetInterruptRate());
            results.Add(GetContextSwitchRate());
            results.Add(GetDiskQueueLength());

            // Processes
            results.AddRange(GetTopProcesses());

            // Network
            results.Add(GetBandwidth());
            results.Add(GetPingHealth());
            results.AddRange(GetActivePorts());

            // Security
            results.AddRange(GetOpenShares());
            results.AddRange(GetUserAccounts());

            // Windows
            results.Add(GetSfcStatus());
            results.AddRange(GetUpdateHistory());

            // Services
            results.AddRange(GetServiceHealth());

            return results;
        }
    }
}
