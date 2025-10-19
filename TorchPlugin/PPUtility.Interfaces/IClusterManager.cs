using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using TorchPlugin.PPUtillity.Cluster;

namespace TorchPlugin.PPUtillity.Interfaces
{
    [UsedImplicitly(ImplicitUseKindFlags.Default, ImplicitUseTargetFlags.WithMembers)]
    public interface IClusterManager : IDisposable
    {
        /// <summary>
        /// Get a list of cluster IDs that the specified entity belongs to.
        /// </summary>
        IEnumerable<int> GetClustersForEntity(long entityId);

        /// <summary>
        /// Get all entity IDs that belong to the specified cluster ID.
        /// </summary>
        IEnumerable<long> GetEntitiesInCluster(int clusterId);

        /// <summary>
        /// Get the collection of processed grid IDs.
        /// </summary>
        IReadOnlyCollection<long> ProcessedGrids { get; }

        /// <summary>
        /// Get statistics about the cluster manager's current state.
        /// </summary>
        /// <returns></returns>
        ClusterStats GetStats();

        /// <summary>
        /// Update the cluster manager's state.
        /// </summary>
        void Update();

        /// <summary>
        /// Get a list of concealed grid IDs.
        /// </summary>
        /// <returns></returns>
        IReadOnlyList<long> GetConcealedGridIds();
        
        /// <summary>
        /// Wake all sleeping clusters.
        /// </summary>
        /// <returns></returns>
        int WakeAll();

        /// <summary>
        /// Put all clusters to sleep.
        /// </summary>
        /// <returns></returns>
        int SleepAll();
    }
}