using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using ClientPlugin.Settings;
using ClientPlugin.Settings.Layouts;
using HarmonyLib;
using Sandbox.Graphics.GUI;
using Sandbox.ModAPI;
using Shared.Config;
using Shared.Logging;
using Shared.Patches;
using Shared.PhysicsSleepManager.Core;
using Shared.Plugin;
using VRage.FileSystem;
using VRage.Game;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.Plugins;

namespace ClientPlugin
{
    // ReSharper disable once UnusedType.Global
    public class PhysicsSleepClient : IPlugin, ICommonPlugin
    {
        public const string Name = "PhysicsPerformanceUtility";
        public static PhysicsSleepClient Instance { get; private set; }
        private SettingsGenerator settingsGenerator;
        public long Tick { get; private set; }
        private static bool failed;
        public int FrameCounter;

        public IPluginLogger Log => Logger;
        private static readonly IPluginLogger Logger = new PluginLogger(Name);

        public IPluginConfig Config => config?.Data;
        private PersistentConfig<Shared.Config.Config> config;
        private static readonly string ConfigFileName = $"{Name}.cfg";

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Init(object gameInstance)
        {
#if DEBUG
            // Allow the debugger some time to connect once the plugin assembly is loaded
            Thread.Sleep(100);
#endif

            Instance = this;
            Instance.settingsGenerator = new SettingsGenerator();

            Log.Info("Loading");

            MyAPIGateway.Utilities.ShowNotification("[physics performance utility] Loading...", 2000, MyFontEnum.Green);;

            var configPath = Path.Combine(MyFileSystem.UserDataPath, ConfigFileName);
            config = PersistentConfig<Shared.Config.Config>.Load(Log, configPath);

            var gameVersion = MyFinalBuildConstants.APP_VERSION_STRING.ToString();
            Common.SetPlugin(this, gameVersion, MyFileSystem.UserDataPath);

            if (!PatchHelpers.HarmonyPatchAll(Log, new Harmony(Name)))
            {
                failed = true;
                return;
            }

            MyAPIGateway.Utilities.ShowNotification("[physics performance utility] Initialized", 2000, MyFontEnum.Green);

            Log.Debug("Successfully loaded");
        }

        public void Dispose()
        {
            try
            {
                // TODO: Save state and close resources here, called when the game exists (not guaranteed!)
                // IMPORTANT: Do NOT call harmony.UnpatchAll() here! It may break other plugins.
                try
                {
                    config?.Dispose();
                }
                catch
                {
                    // ignored
                }
            }
            catch (Exception ex)
            {
                Log.Critical(ex, "Dispose failed");
            }

            Instance = null;
        }

        public void Update()
        {
            if (MyAPIGateway.Session?.Player?.Character == null) return;
            FrameCounter++;
            if (FrameCounter % 120 != 0) return; // Update every 120 frames (~2 seconds at 60 FPS)

            var entities = new List<IMyEntity>();
            MyAPIGateway.Entities.GetEntities(new HashSet<IMyEntity>(entities), e => e is IMyCubeGrid);

            // Cast the persistent config data to the concrete Config type once
            var cfg = config?.Data as Shared.Config.Config;

            foreach (var entity in entities)
            {
                var grid = entity as IMyCubeGrid;
                if (grid?.Physics == null || grid.IsStatic) continue;
                if (GridHelper.IsPlayerControlled(grid, MyAPIGateway.Session.Player.Character)) continue;

                if (GridHelper.IsIdle(grid, cfg))
                {
                    grid.Physics.Enabled = false;
                    if (cfg?.EnableNotifications == true)
                        MyAPIGateway.Utilities.ShowNotification($"[physics performance utility] {grid.DisplayName} put to sleep");
                }
            }

            if (failed)
                return;

            try
            {
                CustomUpdate();
                Tick++;
            }
            catch (Exception ex)
            {
                Log.Critical(ex, "Update failed");
                failed = true;
            }
        }

        private void CustomUpdate()
        {
            // TODO: Put your update code here. It is called on every simulation frame!
            PatchHelpers.PatchUpdates();
        }

        // ReSharper disable once UnusedMember.Global
        public void OpenConfigDialog()
        {
            Instance.settingsGenerator.SetLayout<Simple>();
            MyGuiSandbox.AddScreen(Instance.settingsGenerator.Dialog);
        }
    }
}