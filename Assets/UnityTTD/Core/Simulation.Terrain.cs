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
        /// so that no step is higher than one level. Water in the way goes with it. Refused if anything
        /// built would move.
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

            int water = 0;
            foreach (var tile in Touched(moved))
            {
                if (Map[tile] == TileType.Water) water += DrainCost(tile);
            }
            var result = Pay(Settings.terraformCost * moved.Count + water);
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
                // Water and bog pools go when the ground under them is moved.
                if (Map[tile] == TileType.Water) Drain(tile);
                else if (Map.CoverAt(tile) == GroundCover.Bog) Map.SetCover(tile, GroundCover.None);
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
                else if (!blocks) blocks = forTown || !Drainable(tile) && !CanMoveUnder(tile, moved);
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
                    return Map.IsCanal(tile) ? "Another company's canal is in the way." : "Something is in the way.";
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

        /// <summary>
        /// Water that the land tools may take away: sea, river, lake, or a canal the company may
        /// change. OpenTTD only fills in the sea this way; we let every kind of water go.
        /// </summary>
        private bool Drainable(TileCoord tile) =>
            Map[tile] == TileType.Water && (!Map.IsCanal(tile) || MayChange(Map.OwnerAt(tile)).Ok)
            && !Map.UnderBridge(tile) && Map.LayersAt(tile).Count == 0 && DockAt(tile) == null && !buoys.Contains(tile)
            && !ships.Exists(s => s.Uses(tile));

        private int DrainCost(TileCoord tile) => Map.IsCanal(tile) ? Settings.removeCanalCost : Settings.clearWaterCost;

        /// <summary>Turns water into open ground. The town minds losing a river or lake.</summary>
        private void Drain(TileCoord tile)
        {
            if (!Map.IsCanal(tile) && !IsSea(tile)) AuthorityAt(tile)?.ChangeRating(acting.Id, -25, Town.LowestRating);
            Map.SetCanal(tile, false);
            Map.SetOwner(tile, Nobody);
            Map[tile] = TileType.Grass;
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

        /// <summary>
        /// Road fits a tile if every side it leaves by is level as built, so that it never lies tilted
        /// sideways. Road that runs corner to corner needs a flat top.
        /// </summary>
        private bool RoadTileFits(TileCoord tile, TileCoord? added, TileCoord? removed)
        {
            if (Map.IsFlat(tile)) return true;
            bool linked = false, cornerwise = false;
            foreach (var next in Map.RoadLinks(tile, added, removed))
            {
                if (next.X != tile.X && next.Y != tile.Y) cornerwise = true;
                else if (!LevelAsBuilt(tile, Track.Toward(tile, next))) return false;
                else linked = true;
            }
            // Road running only corner to corner may climb over any ground.
            if (cornerwise) return !linked && OnBareSlope(tile);
            return linked || Map.SlopeAt(tile) != Slope.Other;
        }

        /// <summary>Track fits the ground as it is built if both sides it joins are level.</summary>
        private bool TrackFitsSlope(TileCoord tile, TrackPieces piece)
        {
            if (Map.IsFlat(tile)) return true;
            if (OnBareSlope(tile) && (piece & StraightPieces) == 0) return true;
            if (OnCurve(tile)) return false;
            Track.Ends(piece, out var a, out var b);
            return LevelAsBuilt(tile, a) && LevelAsBuilt(tile, b);
        }

        /// <summary>The two corners at the ends of a side of a tile.</summary>
        private static void CornersOf(TileCoord tile, Side side, out (int x, int y) a, out (int x, int y) b)
        {
            int x = side == Side.East ? tile.X + 1 : tile.X, y = side == Side.North ? tile.Y + 1 : tile.Y;
            bool upright = side == Side.East || side == Side.West;
            a = (x, y);
            b = upright ? (x, y + 1) : (x + 1, y);
        }

        private bool LevelAsBuilt(TileCoord tile, Side side)
        {
            CornersOf(tile, side, out var a, out var b);
            return Map.SurfaceCorner(tile, a.x, a.y) == Map.SurfaceCorner(tile, b.x, b.y);
        }

        private bool LevelInTheGround(TileCoord tile, Side side)
        {
            CornersOf(tile, side, out var a, out var b);
            return Map.CornerHeight(a.x, a.y) == Map.CornerHeight(b.x, b.y);
        }

        /// <summary>Whether a side of a tile reaches as high as the tile does.</summary>
        private bool ReachesTop(TileCoord tile, Side side)
        {
            CornersOf(tile, side, out var a, out var b);
            return Math.Max(Map.CornerHeight(a.x, a.y), Map.CornerHeight(b.x, b.y)) == Map.HighestCorner(tile);
        }

        /// <summary>What goes under road or track on a tile.</summary>
        private readonly struct Bed
        {
            public readonly bool Founded;
            /// <summary>The side a ramp climbs to, if the foundation is one.</summary>
            public readonly Side? Ramp;

            public Bed(bool founded, Side? ramp = null)
            {
                Founded = founded;
                Ramp = ramp;
            }

            public bool Same(Bed other) => Founded == other.Founded && Ramp == other.Ramp;
        }

        private Bed BedAt(TileCoord tile) => new Bed(Map.HasFoundation(tile), Map.RampAt(tile));

        private void Lay(TileCoord tile, Bed bed)
        {
            if (bed.Ramp is Side high) Map.SetRamp(tile, high);
            else Map.SetFoundation(tile, bed.Founded);
        }

        /// <summary>
        /// What it takes for ways leaving by these sides, and through these corners, to lie on a
        /// tile, as in OpenTTD: nothing where every side is level already; a ramp for a straight
        /// way where one corner stands highest; a level top if every side and corner used reaches
        /// that height. Null if none of these does. Every way then crosses a side at the height of
        /// its higher corner, so neighbours always meet.
        /// </summary>
        private Bed? BedFor(TileCoord tile, ICollection<Side> sides, ICollection<(int x, int y)> corners = null)
        {
            int through = corners?.Count ?? 0;
            bool asItIs = through == 0 || Map.HighestCorner(tile) == LowestCorner(tile);
            bool level = true;
            foreach (var side in sides)
            {
                asItIs &= LevelInTheGround(tile, side);
                level &= ReachesTop(tile, side);
            }
            if (through > 0)
            {
                foreach (var (x, y) in corners) level &= Map.CornerHeight(x, y) == Map.HighestCorner(tile);
            }
            if (asItIs) return new Bed(false);
            if (through == 0 && sides.Count == 2)
            {
                bool alongX = sides.Contains(Side.East) && sides.Contains(Side.West);
                bool alongY = sides.Contains(Side.North) && sides.Contains(Side.South);
                if ((alongX || alongY) && Map.RampSide(tile, alongX) is Side high) return new Bed(true, high);
            }
            return level ? new Bed(true) : (Bed?)null;
        }

        private int LowestCorner(TileCoord tile) => Math.Min(
            Math.Min(Map.CornerHeight(tile.X, tile.Y), Map.CornerHeight(tile.X + 1, tile.Y)),
            Math.Min(Map.CornerHeight(tile.X, tile.Y + 1), Map.CornerHeight(tile.X + 1, tile.Y + 1)));

        /// <summary>
        /// Whether a tile is sloping ground with nothing built up on it. Diagonal track and road
        /// can lie on any such tile: they cross each side in its middle, where the ground on both
        /// sides of it is the same height, so a line climbs it bit by bit without a step.
        /// </summary>
        private bool OnBareSlope(TileCoord tile) => !Map.HasFoundation(tile) && !Map.IsFlat(tile);

        /// <summary>Whether the ground of a tile slopes, whatever may be built up on it.</summary>
        private bool IsBareSlope(TileCoord tile)
        {
            int low = LowestCorner(tile);
            return Map.HighestCorner(tile) != low;
        }

        private const TrackPieces StraightPieces = TrackPieces.WestEast | TrackPieces.SouthNorth;

        /// <summary>
        /// What it takes for these pieces to lie on a tile. Corner pieces on a hillside lie on the
        /// ground, which OpenTTD does not allow; <paramref name="climbing"/> false keeps to its rules.
        /// </summary>
        private Bed? TrackBed(TileCoord tile, TrackPieces pieces, bool climbing = true)
        {
            if (climbing && (pieces & StraightPieces) == 0 && OnBareSlope(tile)) return new Bed(false);
            var sides = new HashSet<Side>();
            foreach (var piece in Track.All)
            {
                if ((pieces & piece) == 0) continue;
                Track.Ends(piece, out var a, out var b);
                sides.Add(a);
                sides.Add(b);
            }
            return BedFor(tile, sides);
        }

        /// <summary>The bed for a road tile as it will be with one more road beside it, or itself.</summary>
        private Bed? RoadBed(TileCoord tile, TileCoord added)
        {
            var sides = new HashSet<Side>();
            var corners = new HashSet<(int x, int y)>();
            foreach (var next in Map.RoadLinks(tile, added, anyHeight: true))
            {
                if (next.X != tile.X && next.Y != tile.Y) corners.Add((Math.Max(tile.X, next.X), Math.Max(tile.Y, next.Y)));
                else sides.Add(Track.Toward(tile, next));
            }
            if (sides.Count == 0 && corners.Count == 0) return new Bed(Map.SlopeAt(tile) == Slope.Other && !Map.HasFoundation(tile));
            // Also where it stands on a foundation from before it had anywhere to go.
            if (sides.Count == 0 && corners.Count > 0 && IsBareSlope(tile)) return new Bed(false);
            // A road that ends on a slope carries on across the tile, as in OpenTTD.
            if (sides.Count == 1 && corners.Count == 0)
            {
                var straight = new HashSet<Side>(sides);
                foreach (var side in sides) straight.Add(Track.Opposite(side));
                // Where it cannot go straight on, it may yet turn off from here.
                if (BedFor(tile, straight) is Bed carried) return carried;
            }
            return BedFor(tile, sides, corners);
        }
    }
}
