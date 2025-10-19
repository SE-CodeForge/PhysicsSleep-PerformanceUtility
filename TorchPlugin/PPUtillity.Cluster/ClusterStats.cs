

namespace TorchPlugin.PPUtillity.Cluster
{
    /// <summary>
    /// Statistics about the cluster manager's current state.
    /// </summary>
    public struct ClusterStats
    {
        public int ActiveGrids { get; set; }
        public int SleepingGrids { get; set; }
        public int ClusterCount { get; set; }
        public long SavedTicks { get; set; }
    }
    
}
