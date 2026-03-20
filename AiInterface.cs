using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace DSTCO
{
    // =========================================================
    // AI INTERFACE — Universal AI-to-DSTCO bridge
    // =========================================================
    // Protocol: file-based command relay with JSON messaging
    // Any AI agent (Claude, GPT, Copilot, custom) can connect
    // by writing to the command file and reading the response file.
    //
    // FLOW:
    //   AI writes  → {root}/ai_cmd.json   (AiRequest)
    //   DSTCO reads → executes → writes → {root}/ai_out.json (AiResponse)
    //   AI reads   → ai_out.json
    //
    // DISCOVERY:
    //   AI reads {root}/ai_manifest.json for capabilities + schema
    //
    // AUTH:
    //   Requests must include a token matching ai_token.txt
    //   First run generates a random token. Share it with the AI.

    public class AiRequest
    {
        public string Token { get; set; } = "";
        public string Command { get; set; } = "";
        public string[] Args { get; set; } = Array.Empty<string>();
        public string RequestId { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }

    public class AiResponse
    {
        public string RequestId { get; set; } = "";
        public string Status { get; set; } = ""; // OK, ERROR, UNAUTHORIZED
        public string Command { get; set; } = "";
        public string[] Output { get; set; } = Array.Empty<string>();
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public double ExecutionMs { get; set; }
    }

    public class AiManifest
    {
        public string Name { get; set; } = "DTSCO_HANDLER";
        public string Version { get; set; } = "2.0";
        public string Protocol { get; set; } = "file-relay-v1";
        public string Description { get; set; } = "Windows system sovereignty engine with AI interface";
        public string CmdFile { get; set; } = "";
        public string OutFile { get; set; } = "";
        public string TokenFile { get; set; } = "";
        public List<AiCapability> Capabilities { get; set; } = new();
    }

    public class AiCapability
    {
        public string Command { get; set; } = "";
        public string Description { get; set; } = "";
        public string[] Args { get; set; } = Array.Empty<string>();
        public bool ReadOnly { get; set; }
        public bool Dangerous { get; set; }
        public string Category { get; set; } = "";
    }

    public static class AiInterface
    {
        private static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO");

        // Layer 1: JSON protocol (smart AI)
        private static readonly string CmdFile = Path.Combine(Root, "ai_cmd.json");
        private static readonly string OutFile = Path.Combine(Root, "ai_out.json");
        // Layer 2: Simple text relay (dumb AI / scripts)
        private static readonly string SimpleCmdFile = Path.Combine(Root, "cli_cmd.txt");
        private static readonly string SimpleOutFile = Path.Combine(Root, "cli_output.txt");
        // Shared
        private static readonly string ManifestFile = Path.Combine(Root, "ai_manifest.json");
        private static readonly string TokenFile = Path.Combine(Root, "ai_token.txt");
        private static readonly string LogFile = Path.Combine(Root, "logs", "ai_interface.log");

        private static string? _token;
        private static bool _running;
        private static Thread? _watchThread;

        public static string GetToken()
        {
            if (_token != null) return _token;

            if (File.Exists(TokenFile))
            {
                _token = File.ReadAllText(TokenFile).Trim();
            }
            else
            {
                _token = Guid.NewGuid().ToString("N")[..16];
                Directory.CreateDirectory(Root);
                File.WriteAllText(TokenFile, _token);
            }
            return _token;
        }

        public static void GenerateManifest()
        {
            var manifest = new AiManifest
            {
                CmdFile = CmdFile,
                OutFile = OutFile,
                TokenFile = TokenFile,
                Capabilities = GetCapabilities()
            };

            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ManifestFile, json);
        }

        private static List<AiCapability> GetCapabilities()
        {
            return new List<AiCapability>
            {
                // Scanning (read-only)
                new() { Command = "scan", Description = "Full system scan against codex", Category = "SCAN", ReadOnly = true },
                new() { Command = "deep-scan", Description = "Heuristic scan for unknown threats", Category = "SCAN", ReadOnly = true },
                new() { Command = "status", Description = "Quick system status summary", Category = "SCAN", ReadOnly = true },
                new() { Command = "list", Description = "List items by filter", Args = new[] { "filter: bloat|grey|active|disabled|all" }, Category = "SCAN", ReadOnly = true },
                new() { Command = "diagnostics", Description = "Full system diagnostics report", Category = "SCAN", ReadOnly = true },

                // Actions
                new() { Command = "disable", Description = "Disable a service/task/app", Args = new[] { "name" }, Category = "ACTION" },
                new() { Command = "enable", Description = "Re-enable a service/task", Args = new[] { "name" }, Category = "ACTION" },
                new() { Command = "nuke-bloat", Description = "Disable ALL active bloat items", Category = "ACTION", Dangerous = true },
                new() { Command = "kill", Description = "Kill a running process", Args = new[] { "processname" }, Category = "ACTION" },
                new() { Command = "restart-explorer", Description = "Restart explorer.exe", Category = "ACTION" },
                new() { Command = "enforce", Description = "Run one enforcement pass", Category = "ACTION" },

                // Network
                new() { Command = "net-monitor", Description = "Scan active connections", Category = "NETWORK", ReadOnly = true },
                new() { Command = "hosts-block", Description = "Block telemetry in hosts file", Category = "NETWORK" },
                new() { Command = "hosts-unblock", Description = "Remove DSTCO blocks from hosts", Category = "NETWORK" },
                new() { Command = "hosts-status", Description = "Show blocked domains", Category = "NETWORK", ReadOnly = true },

                // Tools
                new() { Command = "startup-scan", Description = "Analyze startup items", Category = "TOOLS", ReadOnly = true },
                new() { Command = "disk-scan", Description = "Scan reclaimable disk space", Category = "TOOLS", ReadOnly = true },
                new() { Command = "disk-clean", Description = "Clean temp/cache/logs", Category = "TOOLS" },
                new() { Command = "privacy-scan", Description = "Check privacy settings", Category = "TOOLS", ReadOnly = true },
                new() { Command = "privacy-harden", Description = "Apply privacy hardening", Category = "TOOLS" },

                // Dependencies
                new() { Command = "deps", Description = "Show dependency tree", Args = new[] { "servicename" }, Category = "DEPS", ReadOnly = true },
                new() { Command = "deps-check", Description = "Check if safe to disable", Args = new[] { "servicename" }, Category = "DEPS", ReadOnly = true },

                // Sovereignty
                new() { Command = "sovereignty", Description = "Full sovereignty pass (GPO+DISM+hive)", Category = "SOVEREIGNTY", Dangerous = true },
                new() { Command = "gpo-apply", Description = "Apply GPO presets", Args = new[] { "preset_id (optional, omit for all)" }, Category = "SOVEREIGNTY" },
                new() { Command = "gpo-status", Description = "Show GPO enforcement status", Category = "SOVEREIGNTY", ReadOnly = true },
                new() { Command = "gpo-remove", Description = "Remove a GPO preset", Args = new[] { "preset_id" }, Category = "SOVEREIGNTY" },
                new() { Command = "dism-list", Description = "List provisioned packages", Category = "SOVEREIGNTY", ReadOnly = true },
                new() { Command = "dism-remove", Description = "Remove provisioned package", Args = new[] { "packagename" }, Category = "SOVEREIGNTY" },
                new() { Command = "ti-run", Description = "Run command as TrustedInstaller", Args = new[] { "command", "args" }, Category = "SOVEREIGNTY", Dangerous = true },
                new() { Command = "take-ownership", Description = "Take ownership of file/folder", Args = new[] { "path", "--dir (optional)" }, Category = "SOVEREIGNTY" },
                new() { Command = "debloat-default", Description = "Debloat default user profile", Category = "SOVEREIGNTY" },

                // Config
                new() { Command = "export", Description = "Export config", Args = new[] { "path" }, Category = "CONFIG" },
                new() { Command = "import", Description = "Import config", Args = new[] { "path" }, Category = "CONFIG" },
                new() { Command = "codex-update", Description = "Update codex from URL", Args = new[] { "url" }, Category = "CONFIG" },

                // Meta
                new() { Command = "ping", Description = "Check if AI interface is alive", Category = "META", ReadOnly = true },
                new() { Command = "capabilities", Description = "Return full capability list", Category = "META", ReadOnly = true },
            };
        }

        public static void Start()
        {
            if (_running) return;
            _running = true;

            GetToken();
            GenerateManifest();

            // Clean stale files
            if (File.Exists(CmdFile)) File.Delete(CmdFile);

            _watchThread = new Thread(WatchLoop) { IsBackground = true, Name = "AiInterface" };
            _watchThread.Start();

            AiLog("AI Interface started. Token: " + _token);
        }

        public static void Stop()
        {
            _running = false;
            AiLog("AI Interface stopped.");
        }

        public static bool IsRunning => _running;

        private static void WatchLoop()
        {
            while (_running)
            {
                try
                {
                    if (File.Exists(CmdFile))
                    {
                        string json;
                        try
                        {
                            json = File.ReadAllText(CmdFile);
                            File.Delete(CmdFile);
                        }
                        catch { Thread.Sleep(100); continue; }

                        if (string.IsNullOrWhiteSpace(json)) continue;

                        AiRequest? request;
                        try
                        {
                            request = JsonSerializer.Deserialize<AiRequest>(json,
                                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        }
                        catch (Exception ex)
                        {
                            WriteResponse(new AiResponse
                            {
                                Status = "ERROR",
                                Output = new[] { $"Invalid JSON: {ex.Message}" }
                            });
                            continue;
                        }

                        if (request == null) continue;

                        // Auth check
                        if (request.Token != _token)
                        {
                            WriteResponse(new AiResponse
                            {
                                RequestId = request.RequestId,
                                Status = "UNAUTHORIZED",
                                Command = request.Command,
                                Output = new[] { "Invalid token. Read ai_token.txt for the correct token." }
                            });
                            AiLog($"UNAUTHORIZED request: {request.Command}");
                            continue;
                        }

                        // Execute
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        var output = ExecuteCommand(request.Command, request.Args);
                        sw.Stop();

                        WriteResponse(new AiResponse
                        {
                            RequestId = request.RequestId,
                            Status = "OK",
                            Command = request.Command,
                            Output = output,
                            ExecutionMs = sw.ElapsedMilliseconds
                        });

                        AiLog($"Executed: {request.Command} [{sw.ElapsedMilliseconds}ms]");
                    }
                }
                catch (Exception ex)
                {
                    AiLog($"Watch loop error: {ex.Message}");
                }

                // === LAYER 2: Simple text relay (no auth, no JSON, just raw commands) ===
                try
                {
                    if (File.Exists(SimpleCmdFile))
                    {
                        string rawCmd;
                        try
                        {
                            rawCmd = File.ReadAllText(SimpleCmdFile).Trim();
                            File.Delete(SimpleCmdFile);
                        }
                        catch { Thread.Sleep(100); continue; }

                        if (!string.IsNullOrEmpty(rawCmd))
                        {
                            AiLog($"[SIMPLE] Executing: {rawCmd}");

                            // Parse as CLI args
                            var parts = rawCmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            var command = parts[0].TrimStart('-');
                            var cmdArgs = parts.Length > 1 ? parts[1..] : Array.Empty<string>();

                            var sw = System.Diagnostics.Stopwatch.StartNew();
                            var output = ExecuteCommand(command, cmdArgs);
                            sw.Stop();

                            // Write plain text output
                            File.WriteAllText(SimpleOutFile, string.Join("\n", output) + "\n");
                            AiLog($"[SIMPLE] Done: {rawCmd} [{sw.ElapsedMilliseconds}ms]");
                        }
                    }
                }
                catch (Exception ex)
                {
                    AiLog($"[SIMPLE] Error: {ex.Message}");
                    try { File.WriteAllText(SimpleOutFile, $"ERROR|{ex.Message}\n"); } catch { }
                }

                Thread.Sleep(300);
            }
        }

        private static string[] ExecuteCommand(string command, string[] args)
        {
            // Meta commands handled directly
            if (command == "ping")
                return new[] { "PONG", $"DTSCO_HANDLER|v2.0|uptime={Environment.TickCount64 / 1000}s" };

            if (command == "capabilities")
            {
                var caps = GetCapabilities();
                var lines = new List<string> { $"CAPABILITIES|total={caps.Count}" };
                foreach (var cap in caps)
                {
                    var flags = (cap.ReadOnly ? "R" : "W") + (cap.Dangerous ? "!" : "");
                    lines.Add($"{cap.Category}|{cap.Command}|{flags}|{cap.Description}");
                }
                return lines.ToArray();
            }

            // Route to CLI handler — build args array
            var cliArgs = new List<string> { $"--{command}" };
            if (args != null) cliArgs.AddRange(args);

            // Capture console output
            var oldOut = Console.Out;
            var sw = new System.IO.StringWriter();
            Console.SetOut(sw);

            try
            {
                CliHandler.Run(cliArgs.ToArray());
            }
            catch (Exception ex)
            {
                sw.WriteLine($"ERROR|{ex.Message}");
            }

            Console.SetOut(oldOut);

            var output = sw.ToString();
            return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.TrimEnd('\r'))
                .ToArray();
        }

        private static void WriteResponse(AiResponse response)
        {
            response.Timestamp = DateTime.Now;
            var json = JsonSerializer.Serialize(response, new JsonSerializerOptions { WriteIndented = true });

            // Retry write in case of file lock
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    File.WriteAllText(OutFile, json);
                    return;
                }
                catch { Thread.Sleep(100); }
            }
        }

        private static void AiLog(string msg)
        {
            try
            {
                var dir = Path.GetDirectoryName(LogFile);
                if (dir != null) Directory.CreateDirectory(dir);
                File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\n");
            }
            catch { }
        }
    }
}
