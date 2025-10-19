using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using Torch.Commands;
using Torch.Commands.Permissions;
using TorchPlugin.PPUtillity.Grid;
using VRage.Game.ModAPI;
using VRageMath;

namespace TorchPlugin.Command
{
    [Category("ppu")]
    public class ConcealmentCommands : CommandModule
    {
        private PhysicsPerformanceUtility Plugin => PhysicsPerformanceUtility.Instance;

        /// <summary>
        /// Check whether the looked-at or named grid would conceal when no players are nearby.
        /// </summary>
        /// <param name="gridName"></param>
        [Command("doesconceal", "Check whether the looked-at or named grid would conceal when no players are nearby")]
        [Permission(MyPromoteLevel.None)]
        public void DoesConceal(string gridName = "")
        {
            var player = Context.Player;
            if (player == null) { Context.Respond("[PPU] No player context."); return; }

            IMyCubeGrid target = null;

            if (string.IsNullOrWhiteSpace(gridName))
            {
                var list = GetLookAtGrids(player);
                if (list.Count == 1) target = list[0];
                else if (list.Count == 0) { Context.Respond("No grid found under crosshair."); return; }
                else { Context.Respond("Multiple grids found; please look at a single grid or pass a name."); return; }
            }
            else
            {
                target = MyEntities.GetEntities().OfType<IMyCubeGrid>().FirstOrDefault(g => g.DisplayName == gridName);
                if (target == null) { Context.Respond("No such grid."); return; }
                if (!target.BigOwners.Contains(player.IdentityId)) { Context.Respond("You do not own that grid."); return; }
            }

            var (willConceal, reason) = CanConceal(target);
            if (willConceal)
                Context.Respond("Grid will conceal when no players are nearby (" + reason + ").");
            else
                Context.Respond("Grid will not conceal: " + reason);
        }

        /// <summary>
        /// Admin command to check concealment for any grid, regardless of ownership.
        /// </summary>
        /// <param name="gridName"></param>
        [Command("doesconcealmod", "Admin: check concealment for any grid (no ownership required)")]
        [Permission(MyPromoteLevel.Admin)]
        public void DoesConcealMod(string gridName = "")
        {
            var player = Context.Player;
            if (player == null) { Context.Respond("[PPU] No player context."); return; }

            IMyCubeGrid target = null;

            if (string.IsNullOrWhiteSpace(gridName))
            {
                var list = GetLookAtGrids(player);
                if (list.Count == 1) target = list[0];
                else if (list.Count == 0) { Context.Respond("No grid found under crosshair."); return; }
                else { Context.Respond("Multiple grids found; please look at a single grid or pass a name."); return; }
            }
            else
            {
                target = MyEntities.GetEntities().OfType<IMyCubeGrid>().FirstOrDefault(g => g.DisplayName == gridName);
                if (target == null) { Context.Respond("No such grid."); return; }
            }

            var (willConceal, reason) = CanConceal(target);
            if (willConceal)
                Context.Respond("Grid will conceal when no players are nearby (" + reason + ").");
            else
                Context.Respond("Grid will not conceal: " + reason);
        }
        
        /// <summary>
        /// Reveal all grids command (admin only).
        /// </summary>
        [Command("reveal all", "Reveal all grids (admin)")]
        [Permission(MyPromoteLevel.Admin)]
        public void RevealAll()
        {
            try
            {
                var ids = MyEntities.GetEntities().OfType<IMyCubeGrid>().Select(g => g.EntityId).ToList();
                ConcealmentWrapper.RevealEntities(ids);
                Context.Respond("Reveal requested for all grids.");
            }
            catch
            {
                Context.Respond("Reveal failed (best-effort).");
            }
        }
        
        /// <summary>
        /// Conceal all grids command (admin only).
        /// </summary>
        [Command("conceal all", "Conceal all grids (admin)")]
        [Permission(MyPromoteLevel.Admin)]
        public void ConcealAll()
        {
            try
            {
                var ids = MyEntities.GetEntities().OfType<IMyCubeGrid>().Select(g => g.EntityId).ToList();
                ConcealmentWrapper.ConcealEntities(ids);
                Context.Respond("Conceal requested for all grids.");
            }
            catch
            {
                Context.Respond("Conceal failed (best-effort).");
            }
        }

       /// <summary>
        /// Determine if a grid can conceal based on player proximity and idle status.
        /// </summary>
        /// <param name="grid"></param>
        /// <returns></returns>
        private (bool willConceal, string reason) CanConceal(IMyCubeGrid grid)
        {
            try
            {
                if (grid == null) return (false, "no-grid");
                if (grid.Physics == null) return (false, "no physics");

                var cfg = Plugin?.TypedConfig;
                var playerDistance = 1000.0;
                if (cfg != null)
                {
                    var prop = cfg.GetType().GetProperty("PlayerProximity");
                    if (prop != null)
                    {
                        try { playerDistance = Convert.ToDouble(prop.GetValue(cfg)); } catch { /* ignore */ }
                    }
                }

                var playerDistSq = playerDistance * playerDistance;
                var pos = grid.GetPosition();

                var players = new List<IMyPlayer>();
                try { MyAPIGateway.Players.GetPlayers(players); } catch { players.Clear(); }

                foreach (var p in players)
                {
                    try
                    {
                        var ch = p?.Character;
                        if (ch == null) continue;
                        if (Vector3D.DistanceSquared(ch.GetPosition(), pos) <= playerDistSq)
                            return (false, "player nearby");
                    }
                    catch { /* skip player errors */ }
                }

                if (cfg != null)
                {
                    try
                    {
                        var idle = GridUtils.IsGridIdle(grid, out var _, cfg);
                        return (idle, idle ? "idle" : "active");
                    }
                    catch
                    {
                        // fall through to velocity check
                    }
                }

                var lv = grid.Physics.LinearVelocity.Length();
                var av = grid.Physics.AngularVelocity.Length();
                if (lv <= 0.01 && av <= 0.01) return (true, "idle (velocity fallback)");
                return (false, "active (velocity fallback)");
            }
            catch
            {
                return (false, "error");
            }
        }

        private List<IMyCubeGrid> GetLookAtGrids(IMyPlayer player)
        {
            var outList = new List<IMyCubeGrid>();
            try
            {
                var charEnt = player?.Character;
                if (charEnt == null) return outList;

                var head = charEnt.GetHeadMatrix(true);
                var origin = head.Translation;
                var forward = head.Forward;
                var rayEnd = origin + forward * 500f;
                var ray = new RayD(origin + forward.Normalized(), rayEnd);

                foreach (var e in MyEntities.GetEntities().OfType<IMyCubeGrid>())
                {
                    try
                    {
                        var aabb = e.PositionComp?.WorldAABB ?? new BoundingBoxD();
                        var hit = ray.Intersects(aabb);
                        if (hit.HasValue) outList.Add(e);
                    }
                    catch { /* ignore per-grid */ }
                }
            }
            catch
            {
                // ignored
            }

            return outList;
        }
    }
}
