using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;

namespace TorchPlugin.PPUtillity.Grid
{
    public static class GridUtils
    {
        private static readonly Dictionary<long, int> _idleCounters = new Dictionary<long, int>();
        private static readonly object _idleLock = new object();

        /// <summary>
        /// Determines if a grid (and its connected cluster) is idle based on velocity, player control, thruster activity, and weapon activity.
        /// Uses pooled temporary lists for block queries and tracks idle ticks per cluster leader id.
        /// </summary>
        public static bool IsGridIdle(IMyCubeGrid grid, out List<IMyCubeGrid> cluster, PluginConfig config)
        {
            cluster = new List<IMyCubeGrid>();

            var groupsApi = MyAPIGateway.GridGroups;
            if (groupsApi != null)
            {
                groupsApi.GetGroup(grid, GridLinkTypeEnum.Logical, cluster);
            }

            if (cluster.Count == 0)
                cluster.Add(grid);

            var leaderId = cluster[0].EntityId;

            foreach (var g in cluster)
            {
                var phys = g.Physics;
                if (phys == null)
                {
                    ResetIdleCounter(leaderId);
                    return false;
                }

                if (phys.LinearVelocity.Length() > config.LinearVelocityThreshold)
                {
                    ResetIdleCounter(leaderId);
                    if (config.DebugLogging)
                        MyAPIGateway.Utilities.ShowMessage("PPU", $"{g.DisplayName} active: Linear velocity too high");
                    return false;
                }

                if (phys.AngularVelocity.Length() > config.AngularVelocityThreshold)
                {
                    ResetIdleCounter(leaderId);
                    if (config.DebugLogging)
                        MyAPIGateway.Utilities.ShowMessage("PPU", $"{g.DisplayName} active: Angular velocity too high");
                    return false;
                }

                // Player controllers (pooled)
                var controllers = ListPool<IMySlimBlock>.Get();
                try
                {
                    g.GetBlocks(controllers, b =>
                    {
                        var fat = b.FatBlock as IMyShipController;
                        return fat != null && fat.IsUnderControl;
                    });

                    if (controllers.Count > 0)
                    {
                        ResetIdleCounter(leaderId);
                        if (config.DebugLogging)
                            MyAPIGateway.Utilities.ShowMessage("PPU", $"{g.DisplayName} active: Player control detected");
                        return false;
                    }
                }
                finally
                {
                    ListPool<IMySlimBlock>.Release(controllers);
                }

                // Thrusters (pooled)
                var thrusters = ListPool<IMySlimBlock>.Get();
                try
                {
                    g.GetBlocks(thrusters, b => b.FatBlock is IMyThrust);
                    foreach (var thrusterBlock in thrusters)
                    {
                        var thruster = thrusterBlock.FatBlock as IMyThrust;
                        if (thruster != null && thruster.CurrentThrust > 1f)
                        {
                            ResetIdleCounter(leaderId);
                            if (config.DebugLogging)
                                MyAPIGateway.Utilities.ShowMessage("PPU", $"{g.DisplayName} active: Thruster firing");
                            return false;
                        }
                    }
                }
                finally
                {
                    ListPool<IMySlimBlock>.Release(thrusters);
                }

                // Weapons (pooled)
                var weapons = ListPool<IMySlimBlock>.Get();
                try
                {
                    g.GetBlocks(weapons, b => b.FatBlock is IMyUserControllableGun);
                    foreach (var weaponBlock in weapons)
                    {
                        var gun = weaponBlock.FatBlock as IMyUserControllableGun;
                        if (gun != null && gun.IsShooting)
                        {
                            ResetIdleCounter(leaderId);
                            if (config.DebugLogging)
                                MyAPIGateway.Utilities.ShowMessage("PPU", $"{g.DisplayName} active: Weapon firing");
                            return false;
                        }
                    }
                }
                finally
                {
                    ListPool<IMySlimBlock>.Release(weapons);
                }
            }

            lock (_idleLock)
            {
                if (!_idleCounters.ContainsKey(leaderId))
                    _idleCounters[leaderId] = 0;

                _idleCounters[leaderId]++;

                return _idleCounters[leaderId] >= config.IdleTicksBeforeSleep;
            }
        }

        /// <summary>
        /// Reset the idle counter for the cluster leader (thread-safe).
        /// </summary>
        private static void ResetIdleCounter(long leaderId)
        {
            lock (_idleLock)
            {
                _idleCounters[leaderId] = 0;
            }
        }

        /// <summary>
        /// Removes idle-counter entries that are not present in the provided active leader id set.
        /// Call periodically to avoid unbounded growth.
        /// </summary>
        public static void PruneIdleCounters(IEnumerable<long> activeLeaderIds)
        {
            lock (_idleLock)
            {
                var keep = new HashSet<long>(activeLeaderIds);
                var toRemove = new List<long>();

                foreach (var key in _idleCounters.Keys)
                {
                    if (!keep.Contains(key))
                        toRemove.Add(key);
                }

                foreach (var r in toRemove)
                    _idleCounters.Remove(r);
            }
        }

        /// <summary>
        /// Returns the logical cluster leader id for the provided grid (best-effort).
        /// </summary>
        public static long GetLeaderId(IMyCubeGrid grid)
        {
            var group = new List<IMyCubeGrid>();
            var groupsApi = MyAPIGateway.GridGroups;
            if (groupsApi != null)
            {
                groupsApi.GetGroup(grid, GridLinkTypeEnum.Logical, group);
            }

            if (group.Count == 0)
                return grid.EntityId;

            return group[0].EntityId;
        }
    }
}
