using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Laying and lifting track at its own height (<see cref="FreeTrack"/>): bridges and tunnels
    /// that bend, climb and branch. It takes signals, and stations where level and straight, but no
    /// waypoints or depots.
    /// </summary>
    public partial class Simulation
    {
        /// <summary>
        /// Lays track along a run of neighbouring tiles. It starts at the height of whatever leads
        /// there, climbs by <paramref name="climb"/> levels (or falls, if below zero), one level a
        /// tile as early as it can, and then stays level. Where that runs along the ground it is
        /// ordinary track; elsewhere it is a bridge, a ramp or a tunnel. Stops at the first tile
        /// it cannot build on.
        /// </summary>
        public CommandResult BuildFreeTrack(IReadOnlyList<TileCoord> tiles, int climb, RailType railType = RailType.Rail)
        {
            if (!Available(railType)) return NotYet();
            var path = new List<TileCoord>();
            foreach (var tile in tiles)
            {
                if (path.Count > 0 && path[path.Count - 1].Equals(tile)) continue;
                if (path.Count > 1 && path[path.Count - 2].Equals(tile)) path.RemoveAt(path.Count - 1);
                else if (path.Count > 0 && path[path.Count - 1].ManhattanDistance(tile) != 1) return CommandResult.Fail("Drag from tile to tile.");
                else path.Add(tile);
            }
            if (path.Count < 2) return CommandResult.Fail("Drag from where the track starts to where it ends.");
            foreach (var tile in path)
            {
                if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            }

            // Ground track or a depot at either end is only there to start from or arrive at.
            var first = Track.Toward(path[0], path[1]);
            int height;
            if (GroundWayAt(path[0], first)) height = EdgeHeight(path[0], first);
            else height = StartHeight(path[0], first);
            if (WayAt(path[0], first, height)) path.RemoveAt(0);
            if (path.Count == 0) return CommandResult.Fail("There is already track there.");

            int end = height + climb;
            if (end < 0 || end > GameMap.MaxHeight) return CommandResult.Fail("Track cannot go that low or high.");
            var origin = tiles[0];

            int built = 0;
            for (int i = 0; i < path.Count; i++)
            {
                var tile = path[i];
                // Where this is the first tile laid, the way in is from where the drag began.
                var previous = i > 0 ? path[i - 1] : origin;
                Side entry, exit;
                if (!previous.Equals(tile)) entry = Track.Toward(tile, previous);
                else entry = LeadingIn(tile, Track.Toward(tile, path[i + 1]), height);
                if (i + 1 < path.Count) exit = Track.Toward(tile, path[i + 1]);
                else
                {
                    if (WayAt(tile, entry, height)) break;
                    exit = LeadingIn(tile, entry, height + Math.Sign(end - height));
                }
                if (exit == entry) return CommandResult.Fail("Track cannot double back.");

                var piece = Track.Joining(entry, exit);
                Track.Ends(piece, out var a, out var b);
                int next = height + Math.Sign(end - height);
                int heightA = a == entry ? height : next, heightB = b == entry ? height : next;
                var result = BuildPieceAt(tile, piece, heightA, heightB, railType);
                if (!result.Ok && result.Error != AlreadyThere) return result;
                if (result.Ok) built++;
                height = next;
            }
            if (built == 0) return CommandResult.Fail(AlreadyThere);
            return height == end ? CommandResult.Success : CommandResult.Fail("Drag further to climb that far.");
        }

        private const string AlreadyThere = "There is already track there.";

        /// <summary>Whether ground track, or a depot's door, reaches this side of a tile.</summary>
        private bool GroundWayAt(TileCoord tile, Side side) =>
            depots.TryGetValue(tile, out var door) ? door == side : Track.Touches(Map.TrackAt(tile), side);

        /// <summary>Whether there is already track reaching this side of a tile at this height.</summary>
        private bool WayAt(TileCoord tile, Side side, int height)
        {
            if (GroundWayAt(tile, side)) return EdgeHeight2(tile, side) == 2 * height;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (free.Has(side) && free.HeightAt(side) == height) return true;
            }
            return false;
        }

        /// <summary>The height a drag from this tile towards a side starts at.</summary>
        public int StartHeight(TileCoord tile, Side toward)
        {
            // Raised or sunken track already here, the highest if there are several.
            int best = -1;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (free.Has(toward)) best = Math.Max(best, free.HeightAt(toward));
            }
            if (best >= 0) return best;
            // Track leading in from a neighbour.
            foreach (var side in Track.Sides)
            {
                if (side == toward) continue;
                var near = Track.Next(tile, side);
                if (!Map.Contains(near)) continue;
                var facing = Track.Opposite(side);
                if (GroundWayAt(near, facing)) return EdgeHeight(near, facing);
                foreach (var free in Map.FreeTrackAt(near))
                {
                    if (free.Has(facing)) best = Math.Max(best, free.HeightAt(facing));
                }
                if (best >= 0) return best;
            }
            // The ground, on the side the drag leaves behind.
            int twice = EdgeHeight2(tile, Track.Opposite(toward));
            return twice % 2 == 0 ? twice / 2 : Map.TileHeight(tile);
        }

        /// <summary>
        /// The side by which track at this height would best carry on from a tile: a side other
        /// than the one given where track already leads in, or else straight across.
        /// </summary>
        private Side LeadingIn(TileCoord tile, Side other, int height)
        {
            var straight = Track.Opposite(other);
            if (Leads(tile, straight, height)) return straight;
            foreach (var side in Track.Sides)
            {
                if (side != other && Leads(tile, side, height)) return side;
            }
            return straight;
        }

        private bool Leads(TileCoord tile, Side side, int height)
        {
            var near = Track.Next(tile, side);
            return Map.Contains(near) && WayAt(near, Track.Opposite(side), height);
        }

        /// <summary>Twice the height of the ground where a side of a tile is crossed, so that it is whole.</summary>
        private int EdgeHeight2(TileCoord tile, Side side)
        {
            if (Map.HasFoundation(tile)) return 2 * Map.HighestCorner(tile);
            int x = tile.X, y = tile.Y;
            switch (side)
            {
                case Side.East: return Map.CornerHeight(x + 1, y) + Map.CornerHeight(x + 1, y + 1);
                case Side.North: return Map.CornerHeight(x, y + 1) + Map.CornerHeight(x + 1, y + 1);
                case Side.West: return Map.CornerHeight(x, y) + Map.CornerHeight(x, y + 1);
                default: return Map.CornerHeight(x, y) + Map.CornerHeight(x + 1, y);
            }
        }

        private int EdgeHeight(TileCoord tile, Side side) => EdgeHeight2(tile, side) / 2;

        /// <summary>
        /// Lays one piece with these heights at its two sides (the lower-numbered <see cref="Side"/>
        /// first). One lying along the ground is laid as ordinary track.
        /// </summary>
        public CommandResult BuildPieceAt(TileCoord tile, TrackPieces piece, int heightA, int heightB, RailType railType = RailType.Rail)
        {
            if (!Available(railType)) return NotYet();
            if (Track.Count(piece) != 1) return CommandResult.Fail("Lay one piece of track at a time.");
            if (!Map.Contains(tile)) return CommandResult.Fail("That is outside the map.");
            if (Math.Min(heightA, heightB) < 0 || Math.Max(heightA, heightB) > GameMap.MaxHeight || Math.Abs(heightA - heightB) > 1)
            {
                return CommandResult.Fail("Track cannot go that low or high, or climb that steeply.");
            }
            Track.Ends(piece, out var a, out var b);
            if (EdgeHeight2(tile, a) == 2 * heightA && EdgeHeight2(tile, b) == 2 * heightB
                && (!Map.IsFlat(tile) || heightA == heightB))
            {
                if ((Map.TrackAt(tile) & piece) != 0)
                {
                    return Map.RailTypeAt(tile) == railType ? CommandResult.Fail(AlreadyThere) : CommandResult.Fail("That tile has another kind of rail. Convert it first.");
                }
                return BuildRail(tile, piece, railType);
            }

            var free = new FreeTrack(tile, piece, heightA, heightB, railType, acting.Id);
            if (Map.FreeTrackAt(tile, piece, heightA, heightB) is FreeTrack there)
            {
                return there.RailType == railType && there.Owner == acting.Id ? CommandResult.Fail(AlreadyThere)
                    : CommandResult.Fail("Other track is already there.");
            }
            if (Map.SpanAt(tile) != null) return CommandResult.Fail("A bridge or tunnel ends there.");
            foreach (var layer in Map.LayersAt(tile))
            {
                if (!layer.Overlaps(free.Layer)) continue;
                if (!Meets(tile, free, layer)) return CommandResult.Fail("Something else is at that height.");
            }

            foreach (var other in Map.FreeTrackAt(tile))
            {
                if (!other.Layer.Overlaps(free.Layer)) continue;
                if (other.Signal.HasValue) return CommandResult.Fail("Remove the signal first.");
                if (StationOn(other) != null) return CommandResult.Fail("A station is in the way.");
            }

            bool raised = Map.IsRaised(free), buried = Map.IsBuried(free);
            long cost = RailCost(railType);
            if (raised)
            {
                if (!FitsUnderBridge(tile) && Map[tile] != TileType.TrackRamp) return CommandResult.Fail("Something there is too tall to bridge.");
                // The higher the bridge, the more it costs.
                cost += (long)Settings.bridgeBasePrice * (free.High - Map.TileHeight(tile));
            }
            else if (buried) cost += Settings.tunnelCostPerTile;
            else
            {
                // A ramp, a cutting or the mouth of a tunnel takes the ground.
                if (Map[tile] != TileType.TrackRamp)
                {
                    if (!OpenForCompany(tile) || Map.HasTram(tile)) return CommandResult.Fail("The ramp or tunnel mouth there needs open ground.");
                    cost += Map[tile] == TileType.Trees ? Settings.clearTreesCost : GrassCost(tile);
                }
                cost += Settings.bridgeBasePrice / 2;
            }

            var result = Pay((int)cost);
            if (!result.Ok) return result;
            Map.AddFreeTrack(free);
            if (!raised && !buried && Map[tile] != TileType.TrackRamp)
            {
                if (Map[tile] == TileType.Trees) TreesCleared(tile);
                Map[tile] = TileType.TrackRamp;
            }
            return result;
        }

        /// <summary>Whether a new piece may share a level with a layer: a level junction or crossing with its own track.</summary>
        private bool Meets(TileCoord tile, FreeTrack piece, TileLayer layer)
        {
            if (piece.Sloped) return false;
            foreach (var other in Map.FreeTrackAt(tile))
            {
                if (other.Layer.Bottom != layer.Bottom || other.Layer.Top != layer.Top || other.Piece != layer.Track) continue;
                return !other.Sloped && other.Low == piece.Low && other.Owner == piece.Owner && other.RailType == piece.RailType;
            }
            return false;
        }

        /// <summary>
        /// Lifts one piece of raised or sunken track. As on the ground, a signal on it comes down
        /// first, and a platform goes with its track.
        /// </summary>
        public CommandResult RemoveFreeTrack(TileCoord tile, TrackPieces piece, int heightA, int heightB)
        {
            var free = Map.Contains(tile) ? Map.FreeTrackAt(tile, piece, heightA, heightB) : null;
            if (free == null) return CommandResult.Fail("There is no track there.");
            var allowed = MayChange(free.Owner);
            if (!allowed.Ok) return allowed;
            if (trains.Exists(t => t.Path.Exists(leg => leg.Free == free))) return CommandResult.Fail("A train uses that track.");
            if (StationOn(free) != null) return RemoveStationTile(tile);
            if (free.Signal.HasValue)
            {
                var result = Pay(Settings.removeSignalCost);
                if (!result.Ok) return result;
                free.Signal = null;
                Map.Redraw(tile);
                return result;
            }
            int cost = Price(-Settings.railRefund);
            if (cost > 0 && Company.Money < cost) return CommandResult.Fail($"You need {cost} money for that.");
            Company.Spend(cost);
            TakeUp(free);
            return CommandResult.Success;
        }

        /// <summary>The raised or sunken piece the Remove tool takes: the highest on the tile.</summary>
        public FreeTrack TopFreeTrack(TileCoord tile)
        {
            FreeTrack top = null;
            foreach (var free in Map.FreeTrackAt(tile))
            {
                if (top == null || free.High > top.High) top = free;
            }
            return top;
        }

        private void TakeUp(FreeTrack free)
        {
            var tile = free.Tile;
            Map.RemoveFreeTrack(free);
            if (Map[tile] != TileType.TrackRamp) return;
            foreach (var other in Map.FreeTrackAt(tile))
            {
                if (!Map.IsRaised(other) && !Map.IsBuried(other)) return;
            }
            Map[tile] = TileType.Grass;
        }

        /// <summary>The height of the track at a point of one leg of a train's way, in levels.</summary>
        public float LegHeight(RailLeg leg, float t)
        {
            if (leg.Free != null) return leg.Free.HeightAt(leg.In) + (leg.Free.HeightAt(leg.Out) - leg.Free.HeightAt(leg.In)) * t;
            if (leg.Span != null) return leg.Span.Level;
            Track.Offset(leg.In, out int inX, out int inY);
            Track.Offset(leg.Out, out int outX, out int outY);
            return Map.SurfaceHeight(leg.Tile.X + 0.5f + 0.5f * (inX * (1f - t) + outX * t), leg.Tile.Y + 0.5f + 0.5f * (inY * (1f - t) + outY * t));
        }
    }
}
