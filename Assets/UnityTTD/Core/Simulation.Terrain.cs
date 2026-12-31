using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>What the lie of the land allows, and raising and lowering it.</summary>
    public partial class Simulation
    {
        private const string NeedsFlat = "The ground has to be flat there.";
        private const string WrongSlope = "Road and track can only climb straight up or down a slope.";

        /// <summary>Whether a refusal is one that levelling the land might get round.</summary>
        internal static bool GroundRefuses(string error) => error == WrongSlope || error == Cliff;

        /// <summary>The first place along a line of road where a step in the ground parts it, if any.</summary>
        internal CommandResult StepInRoad(IReadOnlyList<TileCoord> tiles)
        {
            for (int i = 1; i < tiles.Count; i++)
            {
                TileCoord a = tiles[i - 1], b = tiles[i];
                if (!Map.Contains(a) || !Map.Contains(b) || a.ManhattanDistance(b) != 1) continue;
                if (Map[a] != TileType.Road || Map[b] != TileType.Road || Map.Joins(a, b)) continue;
                return CommandResult.Fail(Cliff).Where(Map.HasFoundation(a) ? a : b);
            }
            return CommandResult.Success;
        }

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

            var stopped = new List<TileCoord>();
            var moved = PlanHeightChange(x, y, target, stopped: stopped);
            if (moved == null) return CommandResult.Fail(stopped.Count > 0 ? InTheWay(stopped[0]) : "Something is in the way.");

            int drained = 0;
            foreach (var tile in Touched(moved))
            {
                if (Map[tile] == TileType.Water) drained++;
            }
            var result = Pay(Settings.terraformCost * moved.Count + Settings.clearWaterCost * drained);
            if (!result.Ok) return result;
            MoveCorners(moved);
            return result;
        }

        /// <summary>
        /// Moves the corners. What stands on them stays at its height, with a foundation wherever
        /// the ground no longer comes up to it, and lowered open land is left for the sea to find.
        /// </summary>
        private void MoveCorners(Dictionary<(int, int), int> moved)
        {
            var built = new List<TileCoord>();
            foreach (var tile in Touched(moved))
            {
                // Water that the ground comes up under is land from now on.
                if (Map[tile] == TileType.Water)
                {
                    Map.SetOwner(tile, Nobody);
                    Map[tile] = TileType.Grass;
                }
                if (!GameMap.IsBare(Map[tile])) built.Add(tile);
            }
            var down = new List<(int, int)>();
            foreach (var corner in moved)
            {
                if (corner.Value == 0 && Map.CornerHeight(corner.Key.Item1, corner.Key.Item2) > 0) down.Add(corner.Key);
                Map.SetCornerHeight(corner.Key.Item1, corner.Key.Item2, corner.Value);
            }
            foreach (var tile in built)
            {
                Map.SetFoundation(tile, false);
                if (!Map.IsFlat(tile)) Map.SetFoundation(tile, true);
            }
            foreach (var (x, y) in down) MarkLowLand(x, y);
        }

        /// <summary>The tiles that have any of these corners.</summary>
        private IEnumerable<TileCoord> Touched(Dictionary<(int, int), int> moved)
        {
            var seen = new HashSet<TileCoord>();
            foreach (var (cx, cy) in moved.Keys)
            {
                for (int ty = cy - 1; ty <= cy; ty++)
                {
                    for (int tx = cx - 1; tx <= cx; tx++)
                    {
                        var tile = new TileCoord(tx, ty);
                        if (Map.Contains(tile) && seen.Add(tile)) yield return tile;
                    }
                }
            }
        }

        /// <summary>
        /// Whether the ground can move under what is built on a tile. As in OpenTTD, it may if the
        /// thing stays level and at the same height: the tile's highest corner does not move, and
        /// no corner ends up more than a level below it.
        /// </summary>
        private bool CanMoveUnder(TileCoord tile, Dictionary<(int, int), int> moved)
        {
            var type = Map[tile];
            int owner;
            switch (type)
            {
                case TileType.House:
                case TileType.Industry:
                case TileType.Statue:
                case TileType.Headquarters:
                    owner = Nobody;
                    break;
                case TileType.Road:
                case TileType.RoadDepot:
                    owner = type == TileType.Road ? Map.RoadOwnerAt(tile) : Map.OwnerAt(tile);
                    break;
                case TileType.Rail:
                case TileType.RailDepot:
                case TileType.TramDepot:
                    owner = Map.OwnerAt(tile);
                    break;
                case TileType.Tramway:
                    owner = Map.TramOwnerAt(tile);
                    break;
                case TileType.Airport:
                    owner = AirportAt(tile).Owner;
                    break;
                default:
                    return false;
            }
            if (!Map.IsFlat(tile) || Map.SpanAt(tile) != null || OnCurve(tile)) return false;
            if (type == TileType.Headquarters && companies.Exists(c => c != Company && c.Headquarters.HasValue && Covers(c.Headquarters.Value, tile))) return false;
            if (owner != Nobody && !MayChange(owner).Ok) return false;

            int before = Map.HighestCorner(tile), highest = int.MinValue, lowest = int.MaxValue;
            for (int y = tile.Y; y <= tile.Y + 1; y++)
            {
                for (int x = tile.X; x <= tile.X + 1; x++)
                {
                    int height = moved.TryGetValue((x, y), out var to) ? to : Map.CornerHeight(x, y);
                    highest = Math.Max(highest, height);
                    lowest = Math.Min(lowest, height);
                }
            }
            return highest == before && highest - lowest <= 1;
        }

        private static bool Covers(TileCoord headquarters, TileCoord tile) =>
            tile.X >= headquarters.X && tile.Y >= headquarters.Y && tile.X < headquarters.X + 2 && tile.Y < headquarters.Y + 2;

        /// <summary>
        /// Every corner that would move, and its new height, if this one corner went to the target.
        /// Null if something built or water would move with them.
        /// </summary>
        private Dictionary<(int, int), int> PlanHeightChange(int x, int y, int target, bool forTown = false, List<TileCoord> stopped = null)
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

            foreach (var tile in Touched(moved))
            {
                bool blocks = Map.LayersAt(tile).Count > 0;
                // A town cannot move land a company has bought, nor what is built.
                if (!blocks && OpenForCompany(tile)) blocks = forTown && Map[tile] == TileType.OwnedLand;
                else if (!blocks) blocks = forTown || !Reclaimable(tile) && !CanMoveUnder(tile, moved);
                if (!blocks) continue;
                stopped?.Add(tile);
                return null;
            }
            return moved;
        }

        /// <summary>Says what on a tile is stopping the player, and what to do about it where that is simple.</summary>
        private string InTheWay(TileCoord tile)
        {
            if (Map.LayersAt(tile).Count > 0) return "A bridge or tunnel is in the way.";
            switch (Map[tile])
            {
                case TileType.Water:
                    if (DockAt(tile) != null || buoys.Contains(tile)) return "A dock or buoy is in the way.";
                    if (ships.Exists(s => s.Uses(tile))) return "A ship is in the way.";
                    return Map.IsCanal(tile) ? "A canal is in the way. Demolish it first."
                        : IsSea(tile) ? "Something is in the way." : "A river is in the way. Demolish it first.";
                case TileType.House: return "A house is in the way.";
                case TileType.Industry: return "An industry is in the way.";
                case TileType.Road:
                case TileType.RoadRamp: return "A road is in the way.";
                case TileType.Rail: return "Track is in the way.";
                case TileType.Tramway: return "A tramway is in the way.";
                case TileType.RoadDepot:
                case TileType.RailDepot:
                case TileType.TramDepot:
                case TileType.ShipDepot: return "A depot is in the way.";
                case TileType.Airport: return "An airport is in the way.";
                case TileType.OwnedLand: return "Bought land is in the way.";
                default: return "Something is in the way.";
            }
        }

        /// <summary>Flat water at height 0 is the sea, which ground can be raised out of as it is.</summary>
        private bool IsSea(TileCoord tile) => Map.IsFlat(tile) && Map.TileHeight(tile) == 0;

        /// <summary>Open sea or coast at sea level, which raising the ground turns into land. Not canals.</summary>
        private bool Reclaimable(TileCoord tile) =>
            Map[tile] == TileType.Water && !Map.IsCanal(tile) && Map.IsFlat(tile) && Map.TileHeight(tile) == 0
            && !Map.UnderBridge(tile) && Map.LayersAt(tile).Count == 0 && DockAt(tile) == null && !buoys.Contains(tile)
            && !ships.Exists(s => s.Uses(tile));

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
                    if (!RoadTileFits(tile, added, removed) && !LiesAcross(tile)) return false;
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

        /// <summary>
        /// A straight piece climbs up its own kind of slope. A piece that cuts a corner lies on any
        /// slope but a steep one, climbing gently, so that track can bend and run diagonally over
        /// hills without steps.
        /// </summary>
        private bool TrackFitsSlope(TileCoord tile, TrackPieces piece)
        {
            if (Map.IsFlat(tile)) return true;
            if (OnCurve(tile)) return false;
            if (piece == TrackPieces.WestEast) return Map.SlopeAt(tile) == Slope.AlongX;
            if (piece == TrackPieces.SouthNorth) return Map.SlopeAt(tile) == Slope.AlongY;
            return !Steep(tile);
        }

        /// <summary>Whether two corners of a tile's ground are more than a level apart.</summary>
        private bool Steep(TileCoord tile) => Map.HighestCorner(tile) - Math.Min(
            Math.Min(Map.CornerHeight(tile.X, tile.Y), Map.CornerHeight(tile.X + 1, tile.Y)),
            Math.Min(Map.CornerHeight(tile.X, tile.Y + 1), Map.CornerHeight(tile.X + 1, tile.Y + 1))) > 1;

        private static bool IsStraight(TrackPieces piece) =>
            piece == TrackPieces.WestEast || piece == TrackPieces.SouthNorth;
    }
}
