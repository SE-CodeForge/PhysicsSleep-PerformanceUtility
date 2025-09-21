using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using System.Collections.Generic;

namespace Shared.PhysicsSleepManager.Core
{
    public static class GridHelper
    {
        public static bool IsIdle(IMyCubeGrid grid, Config.Config config)
        {
            if (grid.Physics == null) return false;

            if (config.ExcludeGridsByName.Contains(grid.DisplayName)) return false;

            return grid.Physics.LinearVelocity.LengthSquared() < config.LinearVelocityThreshold &&
                   grid.Physics.AngularVelocity.LengthSquared() < config.AngularVelocityThreshold;
        }

        public static bool IsPlayerControlled(IMyCubeGrid grid, IMyCharacter player)
        {
            var cockpits = new List<IMySlimBlock>();
            grid.GetBlocks(cockpits, b => b.FatBlock is IMyCockpit);

            foreach (var block in cockpits)
            {
                var cockpit = block.FatBlock as IMyCockpit;
                if (cockpit?.Pilot != null && cockpit.Pilot == player) 
                    return false;
            }
            return true;
        }
    }
}