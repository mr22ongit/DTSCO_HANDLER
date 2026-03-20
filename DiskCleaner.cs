using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSTCO
{
    public class CleanTarget
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public long SizeMB { get; set; }
        public int FileCount { get; set; }
        public string Category { get; set; } = ""; // TEMP, CACHE, LOGS, UPDATES, PREFETCH
        public bool Safe { get; set; } = true; // safe to delete without consequences
    }

    public static class DiskCleaner
    {
        public static List<CleanTarget> Scan()
        {
            var targets = new List<CleanTarget>();

            // Windows Temp
            AddTarget(targets, "Windows Temp",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
                "TEMP");

            // User Temp
            AddTarget(targets, "User Temp",
                Path.GetTempPath(),
                "TEMP");

            // Prefetch
            AddTarget(targets, "Prefetch",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch"),
                "PREFETCH");

            // Windows Update cache
            AddTarget(targets, "Windows Update Cache",
                @"C:\Windows\SoftwareDistribution\Download",
                "UPDATES");

            // Windows old update cleanup
            AddTarget(targets, "Delivery Optimization",
                @"C:\Windows\SoftwareDistribution\DeliveryOptimization",
                "UPDATES");

            // Installer cache
            AddTarget(targets, "Installer Cache",
                @"C:\Windows\Installer\$PatchCache$",
                "CACHE");

            // Log files
            AddTarget(targets, "Windows Logs",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs"),
                "LOGS");

            // CBS Logs
            AddTarget(targets, "CBS Logs",
                @"C:\Windows\Logs\CBS",
                "LOGS");

            // DISM logs
            AddTarget(targets, "DISM Logs",
                @"C:\Windows\Logs\DISM",
                "LOGS");

            // Crash dumps
            AddTarget(targets, "Crash Dumps",
                @"C:\Windows\Minidump",
                "LOGS");

            // User crash dumps
            AddTarget(targets, "User Crash Dumps",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps"),
                "LOGS");

            // Thumbnail cache
            AddTarget(targets, "Thumbnail Cache",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Microsoft", "Windows", "Explorer"),
                "CACHE", "thumbcache_*.db");

            // Font cache
            AddTarget(targets, "Font Cache",
                @"C:\Windows\ServiceProfiles\LocalService\AppData\Local\FontCache",
                "CACHE");

            // Edge cache
            AddTarget(targets, "Edge Cache",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Microsoft", "Edge", "User Data", "Default", "Cache"),
                "CACHE");

            // Recycle Bin size estimate
            try
            {
                var recyclePath = @"C:\$Recycle.Bin";
                if (Directory.Exists(recyclePath))
                {
                    var size = GetDirectorySize(recyclePath);
                    targets.Add(new CleanTarget
                    {
                        Name = "Recycle Bin",
                        Path = recyclePath,
                        SizeMB = size / (1024 * 1024),
                        Category = "TEMP",
                        Safe = true
                    });
                }
            }
            catch { }

            return targets.Where(t => t.SizeMB > 0 || t.FileCount > 0)
                          .OrderByDescending(t => t.SizeMB).ToList();
        }

        private static void AddTarget(List<CleanTarget> targets, string name, string path,
            string category, string searchPattern = "*")
        {
            if (!Directory.Exists(path)) return;

            try
            {
                var size = searchPattern == "*"
                    ? GetDirectorySize(path)
                    : GetPatternSize(path, searchPattern);

                var count = searchPattern == "*"
                    ? GetFileCount(path)
                    : GetPatternCount(path, searchPattern);

                targets.Add(new CleanTarget
                {
                    Name = name,
                    Path = path,
                    SizeMB = size / (1024 * 1024),
                    FileCount = count,
                    Category = category,
                    Safe = true
                });
            }
            catch { }
        }

        private static long GetDirectorySize(string path)
        {
            long size = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { size += new FileInfo(file).Length; } catch { }
                }
            }
            catch { }
            return size;
        }

        private static long GetPatternSize(string path, string pattern)
        {
            long size = 0;
            try
            {
                foreach (var file in Directory.EnumerateFiles(path, pattern))
                {
                    try { size += new FileInfo(file).Length; } catch { }
                }
            }
            catch { }
            return size;
        }

        private static int GetFileCount(string path)
        {
            try { return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Count(); }
            catch { return 0; }
        }

        private static int GetPatternCount(string path, string pattern)
        {
            try { return Directory.EnumerateFiles(path, pattern).Count(); }
            catch { return 0; }
        }

        // Clean a specific target
        public static (int deleted, int failed, long freedMB) Clean(CleanTarget target)
        {
            int deleted = 0, failed = 0;
            long freed = 0;

            if (target.Path == @"C:\$Recycle.Bin")
            {
                // Empty recycle bin via shell
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = "-NoProfile -Command \"Clear-RecycleBin -Force -ErrorAction SilentlyContinue\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    System.Diagnostics.Process.Start(psi)?.WaitForExit();
                    return (1, 0, target.SizeMB);
                }
                catch { return (0, 1, 0); }
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(target.Path, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        var size = fi.Length;
                        fi.Delete();
                        deleted++;
                        freed += size;
                    }
                    catch { failed++; }
                }

                // Try to delete empty subdirectories
                try
                {
                    foreach (var dir in Directory.EnumerateDirectories(target.Path, "*", SearchOption.AllDirectories)
                        .OrderByDescending(d => d.Length))
                    {
                        try
                        {
                            if (!Directory.EnumerateFileSystemEntries(dir).Any())
                                Directory.Delete(dir);
                        }
                        catch { }
                    }
                }
                catch { }
            }
            catch { }

            return (deleted, failed, freed / (1024 * 1024));
        }
    }
}
