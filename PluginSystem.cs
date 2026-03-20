using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace DSTCO
{
    // Plugin interface — any DLL implementing this can extend DSTCO
    public interface IDstcoPlugin
    {
        string Name { get; }
        string Description { get; }
        string Version { get; }

        // Called when plugin is loaded
        void Initialize(IPluginHost host);

        // Called during scan — plugin can return additional items
        List<ScannedItem> OnScan();

        // Called when user triggers disable on a plugin-provided item
        LogEntry OnDisable(ScannedItem item);

        // Called when user triggers restore on a plugin-provided item
        LogEntry OnRestore(ScannedItem item);
    }

    // Host interface — what plugins can access from DSTCO
    public interface IPluginHost
    {
        void Log(string message);
        Codex? GetCodex();
        List<ScannedItem> GetScannedItems();
        string GetSettingsDirectory();
    }

    // Manages plugin loading and lifecycle
    public class PluginManager : IPluginHost
    {
        private readonly List<IDstcoPlugin> _plugins = new();
        private Codex? _codex;
        private List<ScannedItem> _scannedItems = new();

        public event Action<string>? OnLog;

        public List<IDstcoPlugin> LoadedPlugins => _plugins;

        public void LoadPlugins(string pluginDirectory)
        {
            _plugins.Clear();
            if (!Directory.Exists(pluginDirectory)) return;

            foreach (var dll in Directory.GetFiles(pluginDirectory, "*.dll"))
            {
                try
                {
                    var assembly = Assembly.LoadFrom(dll);
                    var pluginTypes = assembly.GetTypes()
                        .Where(t => typeof(IDstcoPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

                    foreach (var type in pluginTypes)
                    {
                        var plugin = (IDstcoPlugin)Activator.CreateInstance(type)!;
                        plugin.Initialize(this);
                        _plugins.Add(plugin);
                        Log($"[PLUGIN] Loaded: {plugin.Name} v{plugin.Version}");
                    }
                }
                catch (Exception ex)
                {
                    Log($"[PLUGIN ERROR] Failed to load {Path.GetFileName(dll)}: {ex.Message}");
                }
            }
        }

        public List<ScannedItem> RunPluginScans()
        {
            var items = new List<ScannedItem>();
            foreach (var plugin in _plugins)
            {
                try
                {
                    var pluginItems = plugin.OnScan();
                    foreach (var item in pluginItems)
                    {
                        item.Type = $"plugin:{plugin.Name}";
                    }
                    items.AddRange(pluginItems);
                }
                catch (Exception ex)
                {
                    Log($"[PLUGIN ERROR] {plugin.Name}.OnScan failed: {ex.Message}");
                }
            }
            return items;
        }

        public LogEntry RunPluginDisable(ScannedItem item)
        {
            var pluginName = item.Type.Replace("plugin:", "");
            var plugin = _plugins.FirstOrDefault(p => p.Name == pluginName);
            if (plugin == null) return new LogEntry { Success = false, Details = "Plugin not found" };
            return plugin.OnDisable(item);
        }

        public LogEntry RunPluginRestore(ScannedItem item)
        {
            var pluginName = item.Type.Replace("plugin:", "");
            var plugin = _plugins.FirstOrDefault(p => p.Name == pluginName);
            if (plugin == null) return new LogEntry { Success = false, Details = "Plugin not found" };
            return plugin.OnRestore(item);
        }

        public void SetContext(Codex? codex, List<ScannedItem> items)
        {
            _codex = codex;
            _scannedItems = items;
        }

        // IPluginHost implementation
        public void Log(string message) => OnLog?.Invoke(message);
        public Codex? GetCodex() => _codex;
        public List<ScannedItem> GetScannedItems() => _scannedItems;
        public string GetSettingsDirectory() => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "vm_swapspace", "claude_space", "DSTCO");
    }
}
