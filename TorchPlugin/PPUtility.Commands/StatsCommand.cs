using Torch.Commands;
using Torch.Commands.Permissions;
using VRage.Game.ModAPI;

namespace TorchPlugin.Command
{
    /// <summary>
    /// Commands for displaying physics performance stats and managing sleeping grids.
    /// </summary>
    // ReSharper disable once UnusedType.Global
    [Category("ppu")]
    public class StatsCommands : CommandModule
    {
        [Command("stats", "Show physics performance stats")]
        [Permission(MyPromoteLevel.None)]
        public void Stats()
        {
            var cm = PhysicsPerformanceUtility.Instance.ClusterManager;
            if (cm == null)
            {
                Context.Respond("[PPU] ClusterManager not initialized.");
                return;
            }

            var stats = cm.GetStats();
            Context.Respond($"[PPU] Active: {stats.ActiveGrids}, Sleeping: {stats.SleepingGrids}, " +
                            $"Clusters: {stats.ClusterCount}, Saved Ticks: {stats.SavedTicks}");
        }
        
        /// <summary>
        /// Wake all sleeping grids.
        /// </summary>
        [Command("wakeall", "Wake all sleeping grids")]
        [Permission(MyPromoteLevel.Admin)]
        public void WakeAll()
        {
            var cm = PhysicsPerformanceUtility.Instance.ClusterManager;
            if (cm == null)
            {
                Context.Respond("[PPU] ClusterManager not initialized.");
                return;
            }

            var count = cm.WakeAll();
            Context.Respond($"[PPU] Woke {count} grids.");
        }

        /// <summary>
        /// Force all idle grids to sleep.
        /// </summary>
        [Command("sleepall", "Force all idle grids to sleep")]
        [Permission(MyPromoteLevel.Admin)]
        public void SleepAll()
        {
            var cm = PhysicsPerformanceUtility.Instance?.ClusterManager;
            if (cm == null)
            {
                Context.Respond("[PPU] ClusterManager not initialized.");
                return;
            }

            var count = cm.SleepAll();
            Context.Respond($"[PPU] Forced {count} grids to sleep.");
        }
    }
}