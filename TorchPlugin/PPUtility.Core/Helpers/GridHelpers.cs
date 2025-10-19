using System.Collections.Generic;
using Sandbox.ModAPI;
using TorchPlugin.PPUtillity.Grid;
using VRage.Game.ModAPI;
using VRage.ModAPI;

namespace TorchPlugin.PPUtillity.Core.Helpers
{
    /// <summary>
    /// Helper methods for grid operations.
    /// </summary>
    public static class GridHelpers
    {
        public static IEnumerable<long> GetActiveLeaderIds()
        {
            var leaders = new HashSet<long>();
            try
            {
                var entities = new HashSet<IMyEntity>();
                MyAPIGateway.Entities.GetEntities(entities, e => e is IMyCubeGrid);

                var groupsApi = MyAPIGateway.GridGroups;
                var cluster = ListPool<IMyCubeGrid>.Get();

                foreach (var e in entities)
                {
                    if (!(e is IMyCubeGrid grid)) continue;

                    cluster.Clear();
                    if (groupsApi != null)
                        groupsApi.GetGroup(grid, GridLinkTypeEnum.Logical, cluster);

                    leaders.Add(cluster.Count == 0 ? grid.EntityId : cluster[0].EntityId);
                }

                ListPool<IMyCubeGrid>.Release(cluster);
            }
            catch
            {
                // swallow; pruning is best-effort
            }

            return leaders;
        }
    }
}
