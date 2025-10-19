using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox.ModAPI;
using TorchPlugin.PPUtillity.Core.Helpers;
using TorchPlugin.PPUtillity.Grid;
using TorchPlugin.PPUtillity.Interfaces;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRageMath;

namespace TorchPlugin.PPUtillity.Cluster
{
    /// <summary>
    /// Manages clustering of grids and their physics concealment/reveal based on activity.
    /// </summary>
    public sealed class ClusterManager : IClusterManager
    {
        private readonly Dictionary<long, IMyCubeGrid> _currentGrids = new Dictionary<long, IMyCubeGrid>();
        private readonly object _lock = new object();
        private int _tickCounter;
        private int _activeGrids;
        private int _sleepingGrids;
        private int _clusters;
        private long _savedTicks;
        private bool _disposed;

        private readonly HashSet<long> _processedGrids = new HashSet<long>();
        private readonly GridIdlePruner _idlePruner;

        public ClusterManager(int pruneIntervalTicks = 600)
        {
            _idlePruner = new GridIdlePruner(GetActiveLeaderIds, pruneIntervalTicks);
        }

        public IReadOnlyCollection<long> ProcessedGrids
        {
            get
            {
                lock (_lock)
                {
                    return _processedGrids.ToList().AsReadOnly();
                }
            }
        }

        public ClusterStats GetStats()
        {
            lock (_lock)
            {
                return new ClusterStats
                {
                    ActiveGrids = _activeGrids,
                    SleepingGrids = _sleepingGrids,
                    ClusterCount = _clusters,
                    SavedTicks = _savedTicks
                };
            }
        }

        /// <summary>
        /// Main update method to be called periodically (e.g., each server tick).
        /// Performs clustering, evaluates grid activity, and manages physics concealment/reveal.
        /// </summary>
        public void Update()
        {
            var config = PhysicsPerformanceUtility.Instance?.TypedConfig;
            if (config == null || !config.EnableClustering)
                return;

            PruneResult pruneResult = null;
            try
            {
                _idlePruner.TryRun(out pruneResult);
            }
            catch
            {
                // best-effort; swallow exceptions
            }

            var postLockReveal = new HashSet<long>();
            var postLockConceal = new HashSet<long>();

            var clustersToProcess = new List<List<IMyCubeGrid>>();

            Dictionary<long, IMyCubeGrid> gridSnapshot = null;

            lock (_lock)
            {
                if (++_tickCounter % config.TickInterval != 0)
                    return;

                _processedGrids.Clear();
                _activeGrids = 0;
                _sleepingGrids = 0;
                _clusters = 0;

                RefreshGrids(config);

                var clusters = FindClusters(config);

                config.GridsDueForConcealment.Clear();
                config.ActiveConcealedGrids.Clear();

                foreach (var cluster in clusters)
                {
                    var gridIds = cluster.Select(g => g.EntityId).ToList();
                    foreach (var id in gridIds)
                        _processedGrids.Add(id);

                    _clusters++;

                    var clusterActive = !IsClusterIdle(cluster[0], config);
                    if (clusterActive)
                    {
                        postLockReveal.UnionWith(gridIds);

                        foreach (var grid in cluster)
                        {
                            if (grid.Physics != null && !grid.Physics.Enabled)
                            {
                                try { grid.Physics.Enabled = true; } catch { /* ignore */ }
                                _activeGrids++;
                            }
                        }
                    }
                    else
                    {
                        clustersToProcess.Add(cluster);
                    }
                }

                foreach (var grid in _currentGrids.Values)
                {
                    if (_processedGrids.Contains(grid.EntityId))
                        continue;

                    if (grid.Physics != null)
                    {
                        if (!grid.Physics.Enabled)
                        {
                            config.ActiveConcealedGrids.Add(grid.DisplayName);
                        }
                        else if (!IsGridActive(grid, config))
                        {
                            config.GridsDueForConcealment.Add(grid.DisplayName);
                        }
                    }
                }
                
                if (pruneResult != null)
                {
                    foreach (var id in pruneResult.RevealIds)
                    {
                        if (_currentGrids.TryGetValue(id, out var grid) && grid.Physics != null)
                        {
                            if (!grid.Physics.Enabled)
                            {
                                try { grid.Physics.Enabled = true; } catch { /* ignore */ }
                            }
                            postLockReveal.Add(id);
                        }
                    }

                    foreach (var id in pruneResult.ConcealIds)
                    {
                        if (_currentGrids.TryGetValue(id, out var grid) && grid.Physics != null)
                        {
                            if (grid.Physics.Enabled)
                            {
                                try { grid.Physics.Enabled = false; } catch { /* ignore */ }
                                _savedTicks += config.TickInterval;
                            }
                            postLockConceal.Add(id);
                        }
                    }
                }

                if (clustersToProcess.Count > 0)
                {
                    gridSnapshot = clustersToProcess
                        .SelectMany(c => c)
                        .GroupBy(g => g.EntityId)
                        .ToDictionary(g => g.Key, g => g.First());
                }
                else
                {
                    gridSnapshot = new Dictionary<long, IMyCubeGrid>();
                }
            } 

            if (clustersToProcess.Count > 0)
            {
                var idsToSleep = new HashSet<long>();
                var idsToReveal = new HashSet<long>();

                void DoLeaderChecks()
                {
                    try
                    {
                        foreach (var cluster in clustersToProcess)
                        {
                            var leaderMap = new Dictionary<long, List<IMyCubeGrid>>();
                            foreach (var grid in cluster)
                            {
                                long leaderId;
                                try
                                {
                                    leaderId = GridUtils.GetLeaderId(grid);
                                }
                                catch
                                {
                                    leaderId = grid.EntityId;
                                }

                                if (!leaderMap.TryGetValue(leaderId, out var list))
                                {
                                    list = new List<IMyCubeGrid>();
                                    leaderMap[leaderId] = list;
                                }
                                list.Add(grid);
                            }

                            foreach (var kvp in leaderMap)
                            {
                                var leaderId = kvp.Key;

                                gridSnapshot.TryGetValue(leaderId, out var leaderGrid);
                                if (leaderGrid == null)
                                    leaderGrid = kvp.Value.FirstOrDefault();

                                var leaderIdle = false;
                                try
                                {
                                    if (leaderGrid != null && leaderGrid.Physics != null)
                                    {
                                        leaderIdle = GridUtils.IsGridIdle(leaderGrid, out var _, config);
                                    }
                                }
                                catch
                                {
                                    leaderIdle = false;
                                }

                                if (leaderIdle)
                                {
                                    foreach (var g in kvp.Value)
                                        idsToSleep.Add(g.EntityId);
                                }
                                else
                                {
                                    foreach (var g in kvp.Value)
                                        idsToReveal.Add(g.EntityId);
                                }
                            }
                        }
                    }
                    catch
                    {
                        // best-effort
                    }
                }

                var utils = MyAPIGateway.Utilities;
                if (utils != null)
                {
                    var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    try
                    {
                        utils.InvokeOnGameThread((Action)(() =>
                        {
                            DoLeaderChecks();
                            tcs.TrySetResult(true);
                        }));

                        const int gameThreadTimeoutMs = 500;
                        var completed = tcs.Task.Wait(gameThreadTimeoutMs);
                        if (!completed && config.DebugLogging)
                        {
                            try
                            {
                                MyAPIGateway.Utilities.ShowMessage("PPU", "Warning: Leader checks timed out on game thread");
                            }
                            catch { /* ignore */ }
                        }
                    }
                    catch
                    {
                        try { DoLeaderChecks(); } catch { /* ignore */ }
                    }
                }
                else
                {
                    try { DoLeaderChecks(); } catch { /* ignore */ }
                }

                lock (_lock)
                {
                    if (idsToSleep.Count > 0)
                    {
                        postLockConceal.UnionWith(idsToSleep);

                        foreach (var id in idsToSleep)
                        {
                            if (_currentGrids.TryGetValue(id, out var grid))
                            {
                                if (grid.Physics?.Enabled == true)
                                {
                                    try { grid.Physics.Enabled = false; } catch { /* ignore */ }
                                    _savedTicks += config.TickInterval;
                                }
                                _sleepingGrids++;
                            }
                        }
                    }

                    if (idsToReveal.Count > 0)
                    {
                        postLockReveal.UnionWith(idsToReveal);

                        foreach (var id in idsToReveal)
                        {
                            if (_currentGrids.TryGetValue(id, out var grid))
                            {
                                if (grid.Physics != null && !grid.Physics.Enabled)
                                {
                                    try { grid.Physics.Enabled = true; } catch { /* ignore */ }
                                }
                                _activeGrids++;
                            }
                        }
                    }
                }
            }

            if (postLockConceal.Count > 0)
                InvokeConcealment(conceal: postLockConceal.ToList());

            if (postLockReveal.Count > 0)
                InvokeConcealment(reveal: postLockReveal.ToList());
        }
        
        /// <summary>
        /// Invokes concealment or reveal of entities on the game thread.
        /// </summary>
        /// <param name="reveal"></param>
        /// <param name="conceal"></param>
        private void InvokeConcealment(List<long> reveal = null, List<long> conceal = null)
        {
            void ExecuteConcealment()
            {
                try
                {
                    if (conceal != null && conceal.Count > 0)
                        ConcealmentWrapper.ConcealEntities(conceal);
                }
                catch { /* ignore */ }

                try
                {
                    if (reveal != null && reveal.Count > 0)
                        ConcealmentWrapper.RevealEntities(reveal);
                }
                catch { /* ignore */ }
            }

            try
            {
                var utils = MyAPIGateway.Utilities;
                if (utils != null)
                {
                    utils.InvokeOnGameThread((Action)ExecuteConcealment);
                }
                else
                {
                    ExecuteConcealment();
                }
            }
            catch
            {
                // best-effort
            }
        }

        /// <summary>
        /// Refreshes the current grid list, applying exclusion filters from the config.
        /// </summary>
        /// <param name="config"></param>
        private void RefreshGrids(PluginConfig config)
        {
            _currentGrids.Clear();

            var entities = new HashSet<IMyEntity>();
            MyAPIGateway.Entities.GetEntities(entities, e => e is IMyCubeGrid);

            foreach (var entity in entities)
            {
                var grid = entity as IMyCubeGrid;
                if (grid?.Physics == null) continue;

                if (config?.ExcludeGridsByName?.Contains(grid.DisplayName) == true) continue;
                if (config?.ExcludeGridsById?.Contains(grid.EntityId) == true) continue;

                _currentGrids[grid.EntityId] = grid;
            }
        }

        /// <summary>
        /// Finds clusters of grids based on spatial proximity using a grid-based bucketing approach.
        /// </summary>
        /// <param name="config"></param>
        /// <returns></returns>
        private List<List<IMyCubeGrid>> FindClusters(PluginConfig config)
        {
            var clusters = new List<List<IMyCubeGrid>>();
            var visited = new HashSet<long>();
            var clusterRadius = Math.Max(1.0, config.ClusterRadius);
            var clusterRadiusSq = clusterRadius * clusterRadius;

            var cellSize = clusterRadius;

            (int, int, int) GetBucketKey(Vector3D p)
            {
                return (
                    (int)Math.Floor(p.X / cellSize),
                    (int)Math.Floor(p.Y / cellSize),
                    (int)Math.Floor(p.Z / cellSize)
                );
            }

            var buckets = new Dictionary<(int, int, int), List<IMyCubeGrid>>();
            foreach (var grid in _currentGrids.Values)
            {
                var key = GetBucketKey(grid.GetPosition());
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<IMyCubeGrid>();
                    buckets[key] = list;
                }
                list.Add(grid);
            }

            foreach (var grid in _currentGrids.Values)
            {
                if (visited.Contains(grid.EntityId)) continue;

                var cluster = new List<IMyCubeGrid>();
                var queue = new Queue<IMyCubeGrid>();
                queue.Enqueue(grid);
                visited.Add(grid.EntityId);

                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    cluster.Add(current);

                    var p = current.GetPosition();
                    var baseKey = GetBucketKey(p);

                    for (var dx = -1; dx <= 1; dx++)
                    for (var dy = -1; dy <= 1; dy++)
                    for (var dz = -1; dz <= 1; dz++)
                    {
                        var neighborKey = (baseKey.Item1 + dx, baseKey.Item2 + dy, baseKey.Item3 + dz);
                        if (!buckets.TryGetValue(neighborKey, out var candidates)) continue;

                        foreach (var other in candidates)
                        {
                            if (visited.Contains(other.EntityId)) continue;

                            var distanceSq = Vector3D.DistanceSquared(p, other.GetPosition());
                            if (distanceSq <= clusterRadiusSq)
                            {
                                queue.Enqueue(other);
                                visited.Add(other.EntityId);
                            }
                        }
                    }
                }

                if (cluster.Count > 1)
                {
                    clusters.Add(cluster);
                }
            }

            return clusters;
        }

        /// <summary>
        /// Retrieves the active leader IDs using GridHelpers.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<long> GetActiveLeaderIds()
        {
            return GridHelpers.GetActiveLeaderIds() ?? Enumerable.Empty<long>();
        }

        /// <summary>
        /// Determines if a grid is considered active based on its velocity thresholds.
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="config"></param>
        /// <returns></returns>
        private bool IsGridActive(IMyCubeGrid grid, PluginConfig config)
        {
            if (grid.Physics == null) return false;

            var linearSq = grid.Physics.LinearVelocity.LengthSquared();
            var angularSq = grid.Physics.AngularVelocity.LengthSquared();
            var linearThresholdSq = config.LinearVelocityThreshold * config.LinearVelocityThreshold;
            var angularThresholdSq = config.AngularVelocityThreshold * config.AngularVelocityThreshold;

            return linearSq > linearThresholdSq || angularSq > angularThresholdSq;
        }

        /// <summary>
        /// Determines if a cluster (based on its leader grid) is idle.
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="config"></param>
        /// <returns></returns>
        private bool IsClusterIdle(IMyCubeGrid grid, PluginConfig config)
        {
            if (grid.Physics == null) return false;

            var linearVelocity = grid.Physics.LinearVelocity.Length();
            var angularVelocity = grid.Physics.AngularVelocity.Length();

            return linearVelocity <= config.IdleThreshold && angularVelocity <= config.IdleThreshold;
        }

        /// <summary>
        /// Gets the list of currently concealed grid IDs.
        /// </summary>
        /// <returns></returns>
        public IReadOnlyList<long> GetConcealedGridIds()
        {
            lock (_lock)
            {
                return _currentGrids.Values
                    .Where(g => ConcealmentWrapper.IsConcealed(g.EntityId))
                    .Select(g => g.EntityId)
                    .ToList();
            }
        }

        /// <summary>
        /// Gets the cluster indices that the specified entity belongs to.
        /// </summary>
        /// <param name="entityId"></param>
        /// <returns></returns>
        public IEnumerable<int> GetClustersForEntity(long entityId)
        {
            var config = PhysicsPerformanceUtility.Instance?.TypedConfig;
            if (config == null) return Enumerable.Empty<int>();

            lock (_lock)
            {
                var clusters = FindClusters(config);
                var result = new List<int>();
                for (var i = 0; i < clusters.Count; i++)
                {
                    if (clusters[i].Any(g => g.EntityId == entityId))
                        result.Add(i);
                }
                return result;
            }
        }

        /// <summary>
        /// Gets the entity IDs that belong to the specified cluster index.
        /// </summary>
        /// <param name="clusterId"></param>
        /// <returns></returns>
        public IEnumerable<long> GetEntitiesInCluster(int clusterId)
        {
            var config = PhysicsPerformanceUtility.Instance?.TypedConfig;
            if (config == null) return Enumerable.Empty<long>();

            lock (_lock)
            {
                var clusters = FindClusters(config);
                if (clusterId < 0 || clusterId >= clusters.Count) return Enumerable.Empty<long>();

                return clusters[clusterId].Select(g => g.EntityId).ToList();
            }
        }

        /// <summary>
        /// Sends a message to all admins on the server.
        /// </summary>
        /// <param name="message"></param>
        private void SendAdminMessage(string message)
        {
            var players = new List<IMyPlayer>();
            MyAPIGateway.Players.GetPlayers(players);

            foreach (var player in players)
            {
                if (player.PromoteLevel == MyPromoteLevel.Admin || player.PromoteLevel == MyPromoteLevel.Owner)
                {
                    MyAPIGateway.Utilities.ShowMessage("PPU", message);
                }
            }
        }

        /// <summary>
        /// Wakes all sleeping grids.
        /// </summary>
        /// <returns></returns>
        public int WakeAll()
        {
            lock (_lock)
            {
                var count = 0;
                foreach (var grid in _currentGrids.Values)
                {
                    if (grid.Physics != null && !grid.Physics.Enabled)
                    {
                        try { grid.Physics.Enabled = true; } catch { /* ignore */ }
                        count++;
                    }
                }
                SendAdminMessage($"Woke {count} grids");
                return count;
            }
        }

        /// <summary>
        /// Puts all grids to sleep.
        /// </summary>
        /// <returns></returns>
        public int SleepAll()
        {
            lock (_lock)
            {
                var config = PhysicsPerformanceUtility.Instance?.TypedConfig;
                var count = 0;
                foreach (var grid in _currentGrids.Values)
                {
                    if (grid.Physics != null && grid.Physics.Enabled && !IsGridActive(grid, config))
                    {
                        try { grid.Physics.Enabled = false; } catch { /* ignore */ }
                        count++;
                    }
                }
                SendAdminMessage($"Put {count} grids to sleep");
                return count;
            }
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
                try { _idlePruner?.Dispose(); } catch { /* ignore */ }
            }

            _disposed = true;
        }

        ~ClusterManager()
        {
            Dispose(false);
        }
    }

    /// <summary>
    /// Result of a prune operation, containing IDs to reveal and conceal.
    /// </summary>
    public class PruneResult
    {
        public List<long> RevealIds { get; } = new List<long>();
        public List<long> ConcealIds { get; } = new List<long>();
    }
}
