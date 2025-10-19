using System;
using System.Diagnostics;
using System.Reflection;
using Shared.Config;
using Shared.Plugin;
using Torch.Commands;
using Torch.Commands.Permissions;
using VRage.Game.ModAPI;

namespace TorchPlugin
{
    /// <summary>
    /// Commands for managing the PhysicsPerformanceUtility plugin.
    /// </summary>
    [Category("ppu cmd")]
    public class Commands : CommandModule
    {
        private static IPluginConfig Config => PhysicsPerformanceUtility.Instance?.Config ?? Common.Config;
        private static PhysicsPerformanceUtility Plugin => PhysicsPerformanceUtility.Instance;

        private void Respond(string message) => Context?.Respond(message);

        private void RespondWithHelp()
        {
            Respond("PhysicsPerformanceUtility commands:");
            Respond(@"  !ppu cmd help");
            Respond(@"  !ppu cmd info");
            Respond(@"    Prints the current configuration settings.");
            Respond(@"  !ppu cmd enable");
            Respond(@"    Enables the plugin");
            Respond(@"  !ppu cmd disable");
            Respond(@"    Disables the plugin");
            Respond(@"  !ppu cmd subcmd <name> <value>");
            Respond(@"    TODO Your subcommand");
        }

        private void RespondWithInfo()
        {
            var cfg = Config;
            var enabled = cfg != null ? Format(cfg.Enabled) : "Unknown";
            Respond($"{PhysicsPerformanceUtility.PluginName} plugin is enabled: {enabled}");
            // TODO: add additional settings here as they become available
        }

        private static string Format(bool value) => value ? "Yes" : "No";

        [Command("ppu cmd help", "PhysicsPerformanceUtility: Help")]
        [Permission(MyPromoteLevel.None)]
        public void Help() => RespondWithHelp();

        [Command("ppu cmd info", "PhysicsPerformanceUtility: Prints the current settings")]
        [Permission(MyPromoteLevel.None)]
        public void Info() => RespondWithInfo();

        [Command("ppu cmd enable", "PhysicsPerformanceUtility: Enables the plugin")]
        [Permission(MyPromoteLevel.Admin)]
        public void Enable()
        {
            var cfg = Config;
            if (cfg == null)
            {
                Respond("Configuration not available.");
                return;
            }

            if (cfg.Enabled)
            {
                RespondWithInfo();
                return;
            }

            cfg.Enabled = true;
            SaveConfigIfPossible();
            RespondWithInfo();
        }

        [Command("ppu cmd disable", "PhysicsPerformanceUtility: Disables the plugin")]
        [Permission(MyPromoteLevel.Admin)]
        public void Disable()
        {
            var cfg = Config;
            if (cfg == null)
            {
                Respond("Configuration not available.");
                return;
            }

            if (!cfg.Enabled)
            {
                RespondWithInfo();
                return;
            }

            cfg.Enabled = false;
            SaveConfigIfPossible();
            RespondWithInfo();
        }

        [Command("ppu cmd subcmd", "PhysicsPerformanceUtility: TODO: Subcommand")]
        [Permission(MyPromoteLevel.Admin)]
        public void SubCmd(string name, string value)
        {
            Respond($"Subcommand received: {name} = {value}");
            RespondWithInfo();
        }

        private static readonly object _saveCacheLock = new object();
        private static Type _cachedCfgType;
        private static MethodInfo _cachedCfgSaveMethod;
        private static Type _cachedPluginType;
        private static MethodInfo _cachedPluginSaveMethod;

        private static void SaveConfigIfPossible()
        {
            try
            {
                var cfg = Config;
                if (cfg != null)
                {
                    var cfgType = cfg.GetType();
                    if (_cachedCfgType != cfgType)
                    {
                        lock (_saveCacheLock)
                        {
                            if (_cachedCfgType != cfgType)
                            {
                                _cachedCfgType = cfgType;
                                _cachedCfgSaveMethod = FindSaveMethod(cfgType);
                            }
                        }
                    }

                    if (_cachedCfgSaveMethod != null)
                    {
                        _cachedCfgSaveMethod.Invoke(cfg, null);
                        return;
                    }
                }

                var plugin = Plugin;
                if (plugin != null)
                {
                    var pluginType = plugin.GetType();
                    if (_cachedPluginType != pluginType)
                    {
                        lock (_saveCacheLock)
                        {
                            if (_cachedPluginType != pluginType)
                            {
                                _cachedPluginType = pluginType;
                                _cachedPluginSaveMethod = FindSaveMethod(pluginType);
                            }
                        }
                    }

                    if (_cachedPluginSaveMethod != null)
                    {
                        _cachedPluginSaveMethod.Invoke(plugin, null);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"SaveConfigIfPossible failed: {ex.Message}");
            }
        }

        private static MethodInfo FindSaveMethod(Type type)
        {
            return type.GetMethod("Save", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)
                   ?? type.GetMethod("SaveConfig", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)
                   ?? type.GetMethod("SaveChanges", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        }
    }
}
