#define USE_HARMONY

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Xml.Serialization;
using HarmonyLib;
using PPUtility.Concealment;
using PPUtility.Interfaces;
using PPUtility.Utillitys;
using Sandbox.Game;
using Sandbox.ModAPI;
using Shared.Config;
using Shared.Logging;
using Shared.Patches;
using Shared.Plugin;
using Torch;
using Torch.API;
using Torch.API.Managers;
using Torch.API.Plugins;
using Torch.API.Session;
using Torch.Session;
using TorchPlugin.PPUtillity.Cluster;
using TorchPlugin.PPUtillity.Core.Helpers;
using TorchPlugin.PPUtillity.Grid;
using VRage.Game;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.Utils;

namespace TorchPlugin
{
    public class PhysicsPerformanceUtility : TorchPluginBase, IWpfPlugin, ICommonPlugin
    {
        public const string PluginName = "PhysicsPerformanceUtility";
        public static PhysicsPerformanceUtility Instance { get; private set; }
        private IConcealment _concealmentManager;

        public long Tick { get; private set; }
        public int frameCounter = 0;
        private int _scanCounter;
        private HashSet<long> _visitedGrids = new HashSet<long>();
        public ClusterManager ClusterManager { get; private set; }
        private GridIdlePruner _idlePruner;
        private OffThreadManager _offThread;
        private bool _damageHandlerRegistered;
        private bool _damageHandlerCanUnregister;
        private MethodInfo _unregisterBeforeDamageMi;



        public IPluginLogger Log => Logger;
        private static readonly IPluginLogger Logger = new PluginLogger(PluginName);

        public IPluginConfig Config => config?.Data;
        private PersistentConfig<PluginConfig> config;
        public PluginConfig TypedConfig => config?.Data as PluginConfig;
        private static readonly string ConfigFileName = $"{PluginName}.cfg";

        public UserControl GetControl()
        {
            if (control == null)
            {
                try
                {
                    var viewModel = new ConfigViewModel();
            
                    if (TypedConfig != null)
                    {
                        viewModel.Enabled = TypedConfig.Enabled;
                        viewModel.EnableNotifications = TypedConfig.EnableNotifications;
                        viewModel.DebugLogging = TypedConfig.DebugLogging;
                    }
            
                    control = new ConfigView { DataContext = viewModel };
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to create ConfigView");
                    return new UserControl();
                }
            }
            return control;
        }

        private ConfigView control;

        private TorchSessionManager sessionManager;

        private bool initialized;
        private bool failed;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override void Init(ITorchBase torch)
        {
            base.Init(torch);

#if DEBUG
            Thread.Sleep(100);
#endif

            if (torch == null)
            {
                Log.Error("Init called with null torch instance.");
                failed = true;
                return;
            }

            Instance = this;
            ClusterManager = new ClusterManager();
            _idlePruner = new GridIdlePruner(GridHelpers.GetActiveLeaderIds, pruneIntervalTicks: 600);

            Log.Info("Performance utility initialized.");

            try
            {
                var configPath = Path.Combine(StoragePath, ConfigFileName);
                config = PersistentConfig<PluginConfig>.Load(Log, configPath);
                if (config == null)
                {
                    Log.Warning("Config load returned null; using defaults.");
                }

                var gameVersionNumber = MyPerGameSettings.BasicGameInfo.GameVersion ?? 0;
                var gameVersion = new StringBuilder(MyBuildNumbers.ConvertBuildNumberFromIntToString(gameVersionNumber))
                    .ToString();
                Common.SetPlugin(this, gameVersion, StoragePath);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to complete early Init steps; continuing with best-effort initialization.");
            }

#if USE_HARMONY
            try
            {
                if (!PatchHelpers.HarmonyPatchAll(Log, new Harmony(Name)))
                {
                    failed = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Harmony patching failed during Init.");
            }
#endif

            try
            {
                sessionManager = torch.Managers?.GetManager<TorchSessionManager>();
                if (sessionManager != null)
                    sessionManager.SessionStateChanged += SessionStateChanged;
                else
                    Log.Warning("TorchSessionManager not available during Init; will attempt to attach later.");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to attach SessionStateChanged handler.");
            }

            initialized = true;
        }
        
        public void InitOffThreadManager()
        {
            if (_offThread != null) return;
            _offThread = new OffThreadManager(maxPerCycle: 100, updateIntervalSeconds: 5, logger: Log);
            _offThread.Start();
        }
        
        public void DisposeOffThreadManager()
        {
            try
            {
                if (_offThread != null)
                    DisposeOffThreadManagerAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error stopping OffThreadManager");
            }
            finally
            {
                _offThread = null;
            }
        }
        
        public async Task DisposeOffThreadManagerAsync()
        {
            try
            {
                if (_offThread != null)
                {
                    await _offThread.DisposeAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error stopping OffThreadManager async");
            }
            finally
            {
                _offThread = null;
            }
        }

        private void SessionStateChanged(ITorchSession session, TorchSessionState newstate)
        {
            switch (newstate)
            {
                case TorchSessionState.Loading:
                    Log.Debug("Loading");
                    break;

                case TorchSessionState.Loaded:
                    Log.Debug("Loaded");
                    RegisterGameHandlers();
                    InitOffThreadManager(); 
                    break;

                case TorchSessionState.Unloading:
                    Log.Debug("Unloading");
                    UnregisterGameHandlers();
                    DisposeOffThreadManager();
                    break;

                case TorchSessionState.Unloaded:
                    Log.Debug("Unloaded");
                    UnregisterGameHandlers();
                    DisposeOffThreadManager(); 
                    break;
            }
        }

        private void RegisterGameHandlers()
        {
            try
            {
                _concealmentManager = ConcealmentWrapper.Instance ?? new ConcealmentManager();
                ConcealmentWrapper.Instance = _concealmentManager;
                
                if (MyAPIGateway.Session == null)
                {
                    Log.Warning("MyAPIGateway.Session is null; cannot register game handlers.");
                    return;
                }

                var damageSystem = MyAPIGateway.Session.DamageSystem;
                if (damageSystem != null)
                {
                    damageSystem.RegisterBeforeDamageHandler(0, OnBeforeDamage);
                    _damageHandlerRegistered = true;

                    _unregisterBeforeDamageMi = damageSystem.GetType().GetMethod("UnregisterBeforeDamageHandler");
                    _damageHandlerCanUnregister = _unregisterBeforeDamageMi != null;

                    if (!_damageHandlerCanUnregister)
                    {
                        Log.Debug("UnregisterBeforeDamageHandler not found on DamageSystem; will skip unregister on unload.");
                    }
                }
                else
                {
                    Log.Warning("Session.DamageSystem is null; damage handler not registered.");
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Exception while registering game handlers.");
                _damageHandlerRegistered = false;
                _damageHandlerCanUnregister = false;
                _unregisterBeforeDamageMi = null;
            }
        }

        private void UnregisterGameHandlers()
        {
            try
            {
                if (MyAPIGateway.Session == null)
                    return;

                var damageSystem = MyAPIGateway.Session.DamageSystem;
                if (damageSystem == null)
                    return;
                
                _concealmentManager = null;
                ConcealmentWrapper.Instance = null;

                if (!_damageHandlerRegistered)
                {
                    _damageHandlerCanUnregister = false;
                    _unregisterBeforeDamageMi = null;
                    return;
                }

                if (!_damageHandlerCanUnregister)
                {
                    _damageHandlerRegistered = false;
                    _unregisterBeforeDamageMi = null;
                    return;
                }

                var mi = _unregisterBeforeDamageMi ?? damageSystem.GetType().GetMethod("UnregisterBeforeDamageHandler");
                if (mi == null)
                {
                    Log.Debug("UnregisterBeforeDamageHandler not found on DamageSystem at unload; skipping unregister.");
                    _damageHandlerRegistered = false;
                    _damageHandlerCanUnregister = false;
                    _unregisterBeforeDamageMi = null;
                    return;
                }

                var parameters = mi.GetParameters();
                try
                {
                    if (parameters.Length == 2)
                    {
                        var delType = parameters[1].ParameterType;
                        var del = Delegate.CreateDelegate(delType, this, nameof(OnBeforeDamage));
                        mi.Invoke(damageSystem, new object[] { 0, del });
                    }
                    else if (parameters.Length == 1)
                    {
                        var pType = parameters[0].ParameterType;
                        if (pType == typeof(int) || pType == typeof(uint) || pType == typeof(long))
                        {
                            mi.Invoke(damageSystem, new object[] { 0 });
                        }
                        else
                        {
                            var del = Delegate.CreateDelegate(pType, this, nameof(OnBeforeDamage));
                            mi.Invoke(damageSystem, new object[] { del });
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to unregister damage handler via reflection.");
                }
                finally
                {
                    _damageHandlerRegistered = false;
                    _damageHandlerCanUnregister = false;
                    _unregisterBeforeDamageMi = null;
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Exception while unregistering game handlers.");
            }
        }
        
        public override void Dispose()
        {
            if (initialized)
            {
                Log.Debug("Disposing");

                try
                {
                    if (sessionManager != null)
                        sessionManager.SessionStateChanged -= SessionStateChanged;
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error detaching SessionStateChanged.");
                }

                UnregisterGameHandlers();
                sessionManager = null;

                DisposeOffThreadManager(); 

                try
                {
                    _idlePruner = null;

                    if (ClusterManager != null)
                    {
                        try
                        {
                            ClusterManager.Dispose();
                        }
                        catch (Exception ex)
                        {
                            Log.Warning(ex, "Error disposing ClusterManager.");
                        }
                        ClusterManager = null;
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error disposing cluster/pruner.");
                }

                try
                {
                    config?.Dispose();
                }
                catch (Exception e)
                {
                    Log.Warning(e, "Error disposing config.");
                }

                Log.Debug("Disposed");
            }

            Instance = null;

            base.Dispose();
        }


        private void OnBeforeDamage(object target, ref MyDamageInformation info)
        {
            var grid = target as IMyCubeGrid;
            if (grid?.Physics == null || grid.IsStatic) return;

            if (grid.Physics.IsStatic) return;
            {
                grid.Physics.Enabled = true;
                if (TypedConfig?.EnableNotifications == true)
                    MyAPIGateway.Utilities.ShowNotification(
                        $"[physics performance utility] {grid.DisplayName} woken up by damage");
            }
        }

        public override void Update()
        {
            if (failed)
                return;
            
            if (_idlePruner != null)
            {
                try { _idlePruner.TryRun(out _); } catch { /* best-effort */ }
            }

            try
            {
                CustomUpdate();
                Tick++;
            }
            catch (Exception e)
            {
                Log.Critical(e, "Update failed");
                failed = true;
            }
        }
        
        public void SaveConfig()
        {
            try
            {
                if (config?.Data == null)
                {
                    Log.Warning("Config data is null, cannot save");
                    return;
                }

                var configPath = Path.Combine(StoragePath, ConfigFileName);
        
                var xmlSerializer = new XmlSerializer(typeof(PluginConfig));
                using (var writer = new StreamWriter(configPath))
                {
                    xmlSerializer.Serialize(writer, config.Data);
                }
        
                Log.Info("Configuration saved successfully");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to save configuration");
            }
        }
        
        private void CustomUpdate()
        {
            if (++_scanCounter % (TypedConfig?.TickInterval ?? 60) != 0)
                return;

            _visitedGrids.Clear();

            var entities = new HashSet<IMyEntity>();
            MyAPIGateway.Entities.GetEntities(entities, e => e is IMyCubeGrid);

            foreach (var entity in entities)
            {
                if (!(entity is IMyCubeGrid grid) || grid.Physics == null || grid.IsStatic)
                    continue;

                if (!_visitedGrids.Add(grid.EntityId))
                    continue;

                try
                {
                    var linear = grid.Physics.LinearVelocity.Length();
                    var angular = grid.Physics.AngularVelocity.Length();
                    var snap = new GridSnapshot(grid.EntityId, grid.DisplayName, linear, angular, DateTime.UtcNow);
                    _offThread?.EnqueueSnapshot(snap);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to create/enqueue GridSnapshot.");
                }
                if (GridUtils.IsGridIdle(grid, out _, TypedConfig))
                {
                    _concealmentManager?.Conceal(new[] { grid.EntityId });
                }
                else
                {
                    _concealmentManager?.Reveal(new[] { grid.EntityId });
                }

            }

            ClusterManager?.Update();

            if (TypedConfig?.EnableNotifications == true)
            {
                var notificationEntities = new HashSet<IMyEntity>();
                MyAPIGateway.Entities.GetEntities(notificationEntities, e => e is IMyCubeGrid);

                foreach (var entity in notificationEntities)
                {
                    if (!(entity is IMyCubeGrid grid))
                        continue;

                    if (grid.Physics == null || grid.Physics.IsStatic)
                        continue;

                    if (!_visitedGrids.Add(grid.EntityId))
                        continue;

                    if (grid.Physics.Enabled)
                        MyAPIGateway.Utilities.ShowNotification(
                            $"[PPU] {grid.DisplayName} re-activated", 1500);
                    else
                        MyAPIGateway.Utilities.ShowNotification(
                            $"[PPU] {grid.DisplayName} put to sleep", 1500, MyFontEnum.Green);
                }
            }

            _offThread?.ExecuteMainThreadActions();

            PatchHelpers.PatchUpdates();
        }
    }
}
