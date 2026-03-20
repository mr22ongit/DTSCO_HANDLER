using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceProcess;

namespace DSTCO
{
    public class DepNode
    {
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public List<string> DependsOn { get; set; } = new();     // services this depends on
        public List<string> DependedBy { get; set; } = new();    // services that depend on this
        public bool IsInCodex { get; set; }
        public string CodexCategory { get; set; } = "";          // BLOAT, CORE, GREY, USER
    }

    public class DepWarning
    {
        public string Severity { get; set; } = "";               // SAFE, WARN, DANGER
        public string TargetService { get; set; } = "";
        public string Message { get; set; } = "";
        public List<string> AffectedServices { get; set; } = new();
    }

    public static class DependencyGraph
    {
        private static Dictionary<string, DepNode> _graph = new(StringComparer.OrdinalIgnoreCase);

        // Build the full dependency graph from live system
        public static void Build(Codex? codex = null)
        {
            _graph.Clear();

            try
            {
                var services = ServiceController.GetServices();

                // First pass: create all nodes
                foreach (var svc in services)
                {
                    var node = new DepNode
                    {
                        Name = svc.ServiceName,
                        DisplayName = svc.DisplayName
                    };

                    if (codex != null)
                    {
                        var codexEntry = codex.Services.FirstOrDefault(c =>
                            c.Name.Equals(svc.ServiceName, StringComparison.OrdinalIgnoreCase));
                        if (codexEntry != null)
                        {
                            node.IsInCodex = true;
                            node.CodexCategory = codexEntry.Category;
                        }
                    }

                    _graph[svc.ServiceName] = node;
                }

                // Second pass: map dependencies
                foreach (var svc in services)
                {
                    if (!_graph.TryGetValue(svc.ServiceName, out var node)) continue;

                    try
                    {
                        // What this service depends on
                        foreach (var dep in svc.ServicesDependedOn)
                        {
                            node.DependsOn.Add(dep.ServiceName);
                        }

                        // What depends on this service
                        foreach (var dep in svc.DependentServices)
                        {
                            node.DependedBy.Add(dep.ServiceName);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        // Check what happens if we disable a service
        public static DepWarning AnalyzeDisable(string serviceName)
        {
            if (_graph.Count == 0) Build();

            var warning = new DepWarning { TargetService = serviceName };

            if (!_graph.TryGetValue(serviceName, out var node))
            {
                warning.Severity = "SAFE";
                warning.Message = "Service not found in graph (probably already removed).";
                return warning;
            }

            // Get all services that would be affected (recursive)
            var affected = GetAllDependents(serviceName);

            if (affected.Count == 0)
            {
                warning.Severity = "SAFE";
                warning.Message = "No other services depend on this. Safe to disable.";
                return warning;
            }

            // Check if any affected service is CORE
            var affectedCore = affected.Where(a =>
                _graph.TryGetValue(a, out var n) && n.CodexCategory == "CORE").ToList();

            var affectedUser = affected.Where(a =>
                _graph.TryGetValue(a, out var n) && n.CodexCategory == "USER").ToList();

            var affectedBloat = affected.Where(a =>
                _graph.TryGetValue(a, out var n) && n.CodexCategory == "BLOAT").ToList();

            warning.AffectedServices = affected;

            if (affectedCore.Count > 0)
            {
                warning.Severity = "DANGER";
                warning.Message = $"DANGER: Disabling {serviceName} will break {affectedCore.Count} CORE services: " +
                    string.Join(", ", affectedCore);
            }
            else if (affectedUser.Count > 0)
            {
                warning.Severity = "WARN";
                warning.Message = $"WARNING: Disabling {serviceName} may affect {affectedUser.Count} user services: " +
                    string.Join(", ", affectedUser);
            }
            else if (affectedBloat.Count > 0)
            {
                warning.Severity = "SAFE";
                warning.Message = $"Safe: {affected.Count} dependent services are all bloat — they'll die too (good).";
            }
            else
            {
                warning.Severity = "WARN";
                warning.Message = $"Unknown impact: {affected.Count} services depend on this but aren't in codex: " +
                    string.Join(", ", affected.Take(5));
            }

            return warning;
        }

        // Get ALL services that depend on this (recursive — full tree)
        public static List<string> GetAllDependents(string serviceName)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>();
            queue.Enqueue(serviceName);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!_graph.TryGetValue(current, out var node)) continue;

                foreach (var dep in node.DependedBy)
                {
                    if (visited.Add(dep))
                        queue.Enqueue(dep);
                }
            }

            return visited.ToList();
        }

        // Get what this service needs to run
        public static List<string> GetAllDependencies(string serviceName)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>();
            queue.Enqueue(serviceName);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (!_graph.TryGetValue(current, out var node)) continue;

                foreach (var dep in node.DependsOn)
                {
                    if (visited.Add(dep))
                        queue.Enqueue(dep);
                }
            }

            return visited.ToList();
        }

        // Get optimal disable order — disable dependents first, then the target
        public static List<string> GetDisableOrder(string serviceName)
        {
            var dependents = GetAllDependents(serviceName);
            // Reverse topological — disable leaf dependents first, then work up
            var order = new List<string>(dependents);
            order.Add(serviceName);
            return order;
        }

        // Batch analysis — check a list of services for conflicts
        public static List<DepWarning> AnalyzeBatch(List<string> serviceNames)
        {
            if (_graph.Count == 0) Build();
            return serviceNames.Select(s => AnalyzeDisable(s)).ToList();
        }

        // Get graph stats
        public static (int totalNodes, int withDependents, int withDependencies, int isolated) GetStats()
        {
            if (_graph.Count == 0) Build();

            int withDependents = _graph.Values.Count(n => n.DependedBy.Count > 0);
            int withDeps = _graph.Values.Count(n => n.DependsOn.Count > 0);
            int isolated = _graph.Values.Count(n => n.DependsOn.Count == 0 && n.DependedBy.Count == 0);

            return (_graph.Count, withDependents, withDeps, isolated);
        }

        // Get a specific node
        public static DepNode? GetNode(string serviceName)
        {
            _graph.TryGetValue(serviceName, out var node);
            return node;
        }

        // Get all nodes
        public static IEnumerable<DepNode> GetAllNodes() => _graph.Values;
    }
}
