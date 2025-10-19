using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using TorchPlugin.PPUtillity.Cluster;
using VRage.Game.ModAPI;
using VRage.ModAPI;

namespace TorchPlugin.PPUtillity.Grid
{
    /// <summary>
    /// Periodically computes which grids should be revealed or concealed based on active leader IDs.
    /// Does not change physics or call conceal/reveal APIs; returns a PruneResult for the caller to apply under its own lock.
    /// </summary>
    public class GridIdlePruner : IDisposable
    {
        private readonly Func<IEnumerable<long>> _getActiveLeaderIds;
        private readonly int _intervalTicks;
        private int _tickCounter;
        private bool _disposed;

        public GridIdlePruner(Func<IEnumerable<long>> getActiveLeaderIds, int pruneIntervalTicks = 600)
        {
            _getActiveLeaderIds = getActiveLeaderIds ?? throw new ArgumentNullException(nameof(getActiveLeaderIds));
            _intervalTicks = Math.Max(1, pruneIntervalTicks);
            _tickCounter = 0;
        }

        /// <summary>
        /// If the interval has elapsed, computes and returns a PruneResult with reveal/conceal id lists.
        /// Returns false if it's not time to run; otherwise true and sets result (caller must apply changes).
        /// </summary>
        public bool TryRun(out PruneResult result)
        {
            result = null;
            try
            {
                if (++_tickCounter % _intervalTicks != 0) return false;

                result = RunPruneCycle();
                return true;
            }
            catch
            {
                result = null;
                return false;
            }
        }

        /// <summary>
        /// Performs a prune cycle: determines which grids to reveal or conceal based on active leader IDs.
        /// </summary>
        /// <returns></returns>
        private PruneResult RunPruneCycle()
        {
            var pruneResult = new PruneResult();

            var activeLeaders = new HashSet<long>(_getActiveLeaderIds() ?? Array.Empty<long>());

            var entities = new HashSet<IMyEntity>();
            MyAPIGateway.Entities.GetEntities(entities, e => e is IMyCubeGrid);

            var groupsApi = MyAPIGateway.GridGroups;
            var cluster = new List<IMyCubeGrid>(8);

            foreach (var e in entities)
            {
                if (!(e is IMyCubeGrid grid)) continue;
                if (grid.Physics == null || grid.IsStatic) continue;

                try
                {
                    cluster.Clear();
                    if (groupsApi != null)
                        groupsApi.GetGroup(grid, GridLinkTypeEnum.Logical, cluster);

                    var leaderId = cluster.Count == 0 ? grid.EntityId : cluster[0].EntityId;

                    if (activeLeaders.Contains(leaderId))
                    {
                        pruneResult.RevealIds.Add(grid.EntityId);
                    }
                    else
                    {
                        pruneResult.ConcealIds.Add(grid.EntityId);
                    }
                }
                catch
                {
                    // ignore per-grid failures; continue
                }
            }

            // Note: Keep GridUtils' idle counters in sync / pruned
            try
            {
                GridUtils.PruneIdleCounters(activeLeaders);
            }
            catch
            {
                // best-effort; ignore failures
            }

            return pruneResult;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                // nothing to dispose currently
            }
            _disposed = true;
        }

        ~GridIdlePruner()
        {
            Dispose(false);
        }
    }
}
