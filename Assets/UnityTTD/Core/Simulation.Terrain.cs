using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What the lie of the land allows, and raising and lowering it.</summary>
    public partial class Simulation
    {
        private const string NeedsFlat = "The ground has to be flat there.";
        private const string WrongSlope = "Road and track can only climb straight up or down a slope.";

        /// <summary>
        /// Raises (+1) or lowers (-1) one corner of the ground, taking the corners around it along
        /// so that no step is higher than one level. Refused if anything built or water would move.
        /// </summary>
        public CommandResult ChangeHeight(int x, int y, int change)
        {
            if (change != 1 && change != -1) return CommandResult.Fail("Change the land one level at a time.");
            if (!Map.ContainsCorner(x, y)) return CommandResult.Fail("That is outside the map.");
            int target = Map.CornerHeight(x, y) + change;
            if (target < 0) return CommandResult.Fail("That is already at sea level.");
            if (target > GameMap.MaxHeight) return CommandResult.Fail("That is as high as land can go.");

            var moved = PlanHeightChange(x, y, target);
            if (moved == null) return CommandResult.Fail("Something is in the way.");

            var result = Pay(Settings.terraformCost * moved.Count);
            if (!result.Ok) return result;
            foreach (var corner in moved) Map.SetCornerHeight(corner.Key.Item1, corner.Key.Item2, corner.Value);
            return result;
        }

        /// <summary>
        /// Every corner that would move, and its new height, if this one corner went to the target.
        /// Null if something built or water would move with them.
        /// </summary>
        private Dictionary<(int, int), int> PlanHeightChange(int x, int y, int target, bool forTown = false)
        {
            var moved = new Dictionary<(int, int), int> { { (x, y), target } };
            var open = new Queue<(int, int)>();
            open.Enqueue((x, y));
            while (open.Count > 0)
            {
                var (cx, cy) = open.Dequeue();
                int height = moved[(cx, cy)];
                for (int ny = cy - 1; ny <= cy + 1; ny++)
                {
                    for (int nx = cx - 1; nx <= cx + 1; nx++)
                    {
                        if (!Map.ContainsCorner(nx, ny)) continue;
                        int near = moved.TryGetValue((nx, ny), out var already) ? already : Map.CornerHeight(nx, ny);
                        int allowed = Math.Max(height - 1, Math.Min(height + 1, near));
                        if (allowed == near) continue;
                        moved[(nx, ny)] = allowed;
                        open.Enqueue((nx, ny));
                    }
                }
            }

            foreach (var (cx, cy) in moved.Keys)
            {
                for (int ty = cy - 1; ty <= cy; ty++)
                {
                    for (int tx = cx - 1; tx <= cx; tx++)
                    {
                        var tile = new TileCoord(tx, ty);
                        if (!Map.Contains(tile)) continue;
                        // A town cannot move land a company has bought.
                        if (!OpenForCompany(tile) || forTown && Map[tile] == TileType.OwnedLand || Map.LayersAt(tile).Count > 0)
                        {
                            return null;
                        }
                    }
                }
            }
            return moved;
        }

        /// <summary>Whether straight road or track running the given way fits the ground.</summary>
        private bool SlopeTakes(TileCoord tile, bool alongX, bool alongY)
        {
            switch (Map.SlopeAt(tile))
            {
                case Slope.Flat: return true;
                case Slope.AlongX: return !alongY;
                case Slope.AlongY: return !alongX;
                default: return false;
            }
        }

        /// <summary>
        /// Whether adding or removing a road tile keeps road on slopes, there and beside it, from
        /// turning or running across the slope.
        /// </summary>
        private bool RoadFitsSlopes(TileCoord changed, TileCoord? added = null, TileCoord? removed = null)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var tile = changed.Offset(dx, dy);
                    if (!Map.Contains(tile) || tile.Equals(removed) || (Map[tile] != TileType.Road && !tile.Equals(added))) continue;
                    if (!RoadTileFits(tile, added, removed)) return false;
                }
            }
            return true;
        }

        private bool RoadTileFits(TileCoord tile, TileCoord? added, TileCoord? removed)
        {
            if (Map.IsFlat(tile)) return true;
            if (Map.SlopeAt(tile) == Slope.Other) return false;
            foreach (var next in Map.RoadLinks(tile, added, removed))
            {
                if (!SlopeTakes(tile, next.X != tile.X, next.Y != tile.Y)) return false;
            }
            return true;
        }

        /// <summary>Only the two straight pieces can climb, each up its own kind of slope.</summary>
        private bool TrackFitsSlope(TileCoord tile, TrackPieces piece)
        {
            if (Map.IsFlat(tile)) return true;
            if (OnCurve(tile)) return false;
            if (piece == TrackPieces.WestEast) return Map.SlopeAt(tile) == Slope.AlongX;
            if (piece == TrackPieces.SouthNorth) return Map.SlopeAt(tile) == Slope.AlongY;
            return false;
        }
    }
}
