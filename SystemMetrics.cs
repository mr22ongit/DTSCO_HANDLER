using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DSTCO
{
    // Collects real-time system metrics for gauges
    public class SystemMetrics : IDisposable
    {
        private PerformanceCounter? _cpuCounter;
        private bool _initialized;

        public void Initialize()
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _cpuCounter.NextValue(); // First call always returns 0
                _initialized = true;
            }
            catch
            {
                _initialized = false;
            }
        }

        public float GetCpuUsage()
        {
            if (!_initialized || _cpuCounter == null) return 0;
            try { return _cpuCounter.NextValue(); }
            catch { return 0; }
        }

        public float GetRamUsage()
        {
            try
            {
                var memStatus = new MEMORYSTATUSEX();
                memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                GlobalMemoryStatusEx(ref memStatus);
                return memStatus.dwMemoryLoad;
            }
            catch { return 0; }
        }

        public float GetRamUsedGB()
        {
            try
            {
                var memStatus = new MEMORYSTATUSEX();
                memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                GlobalMemoryStatusEx(ref memStatus);
                float totalGB = memStatus.ullTotalPhys / (1024f * 1024f * 1024f);
                float availGB = memStatus.ullAvailPhys / (1024f * 1024f * 1024f);
                return totalGB - availGB;
            }
            catch { return 0; }
        }

        public float GetRamTotalGB()
        {
            try
            {
                var memStatus = new MEMORYSTATUSEX();
                memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                GlobalMemoryStatusEx(ref memStatus);
                return memStatus.ullTotalPhys / (1024f * 1024f * 1024f);
            }
            catch { return 0; }
        }

        public float GetDiskUsage()
        {
            try
            {
                var drive = new System.IO.DriveInfo("C");
                float total = drive.TotalSize / (1024f * 1024f * 1024f);
                float free = drive.AvailableFreeSpace / (1024f * 1024f * 1024f);
                return ((total - free) / total) * 100;
            }
            catch { return 0; }
        }

        public float GetNetworkOutKBps()
        {
            // Simple approach: read network bytes sent
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -Command \"(Get-Counter '\\Network Interface(*)\\Bytes Sent/sec' -ErrorAction SilentlyContinue).CounterSamples | Measure-Object -Property CookedValue -Sum | Select-Object -ExpandProperty Sum\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                var output = proc!.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit();

                if (float.TryParse(output, out float bytes))
                    return bytes / 1024f; // Convert to KB/s
            }
            catch { }
            return 0;
        }

        public void Dispose()
        {
            _cpuCounter?.Dispose();
        }

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }
    }
}
