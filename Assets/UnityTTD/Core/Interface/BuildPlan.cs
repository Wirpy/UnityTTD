using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Which way a rail or road drag is held to. North is towards larger Y.</summary>
    public enum DragLock
    {
        /// <summary>Follow the mouse, as OpenTTD's autorail and autoroad do.</summary>
        None,
        WestEast,
        SouthNorth,
        /// <summary>A diagonal line rising from south-west to north-east. Rail only.</summary>
        Rising,
        /// <summary>A diagonal line falling from north-west to south-east. Rail only.</summary>
        Falling,
    }

    /// <summary>One piece of track that would be laid.</summary>
    public readonly struct PlanPiece
    {
        public readonly TileCoord Tile;
        public readonly TrackPieces Piece;

        public PlanPiece(TileCoord tile, TrackPieces piece)
        {
            Tile = tile;
            Piece = piece;
        }
    }

    /// <summary>
    /// What a drag would build, worked out without building it, so that it can be shown on the
    /// ground first.
    /// </summary>
    public static class BuildPlan
    {
        /// <summary>The longest run one drag lays.</summary>
        public const int Longest = 4096;

        /// <summary>
        /// The pieces of a line held to one direction, from the tile the drag began on as far as
        /// level with the tile it has got to. A diagonal is one of two zigzags through the first
        /// tile, and as in OpenTTD it is the one on the mouse's side. With the mouse right on the
        /// diagonal, <paramref name="fx"/> and <paramref name="fy"/>, where it is within the tile
        /// <paramref name="end"/> from 0 to 1 from its south-west corner, decide.
        /// </summary>
        public static List<PlanPiece> Run(TileCoord start, TileCoord end, DragLock held, float fx, float fy)
        {
            var pieces = new List<PlanPiece>();
            int dx = end.X - start.X, dy = end.Y - start.Y;
            if (held == DragLock.WestEast || held == DragLock.SouthNorth)
            {
                bool east = held == DragLock.WestEast;
                int far = east ? dx : dy;
                int count = Math.Min(Math.Abs(far), Longest - 1) + 1;
                var piece = east ? TrackPieces.WestEast : TrackPieces.SouthNorth;
                for (int i = 0; i < count; i++)
                {
                    int step = i * Math.Sign(far);
                    pieces.Add(new PlanPiece(start.Offset(east ? step : 0, east ? 0 : step), piece));
                }
                return pieces;
            }
            if (held != DragLock.Rising && held != DragLock.Falling) return pieces;

            bool rising = held == DragLock.Rising;
            int along = rising ? dx + dy : dx - dy;
            bool forward = along >= 0;
            int length = Math.Min(Math.Abs(along), Longest - 1) + 1;
            // A diagonal takes turns between two corner pieces, each leaving by one of two sides.
            int aside = rising ? dx - dy : dx + dy;
            var first = rising ? (aside > 0 || aside == 0 && fx >= fy ? TrackPieces.SouthEast : TrackPieces.NorthWest)
                : (aside > 0 || aside == 0 && fx + fy >= 1f ? TrackPieces.NorthEast : TrackPieces.SouthWest);
            Side across = forward ? Side.East : Side.West;
            Side upright = forward == rising ? Side.North : Side.South;
            Track.Ends(first, out var a, out var b);
            var exit = a == across || a == upright ? a : b;
            var entry = a == exit ? b : a;
            var tile = start;
            for (int i = 0; i < length; i++)
            {
                pieces.Add(new PlanPiece(tile, Track.Joining(entry, exit)));
                tile = Track.Next(tile, exit);
                entry = Track.Opposite(exit);
                exit = exit == across ? upright : across;
            }
            return pieces;
        }

        /// <summary>The tiles of a straight road from where a drag began, held to one direction.</summary>
        public static List<TileCoord> Straight(TileCoord start, TileCoord end, DragLock held)
        {
            var tiles = new List<TileCoord>();
            foreach (var piece in Run(start, end, held == DragLock.SouthNorth ? DragLock.SouthNorth : DragLock.WestEast, 0f, 0f)) tiles.Add(piece.Tile);
            return tiles;
        }

        /// <summary>
        /// The one of the eight ways over the map nearest to the way from one tile to another, as a
        /// step of -1, 0 or 1 each way. Nothing for one tile.
        /// </summary>
        public static (int x, int y) Heading(TileCoord start, TileCoord end)
        {
            int dx = end.X - start.X, dy = end.Y - start.Y, wide = Math.Abs(dx), tall = Math.Abs(dy);
            // Less than 22.5 degrees from an axis counts as along it; its tangent is a little over 2/5.
            int x = wide * 1000 > tall * 414 ? Math.Sign(dx) : 0;
            int y = tall * 1000 > wide * 414 ? Math.Sign(dy) : 0;
            return (x, y);
        }

        /// <summary>The direction that holds rail to a heading.</summary>
        public static DragLock Holding((int x, int y) way) => way.x == 0 && way.y == 0 ? DragLock.None
            : way.y == 0 ? DragLock.WestEast : way.x == 0 ? DragLock.SouthNorth : way.x == way.y ? DragLock.Rising : DragLock.Falling;

        /// <summary>
        /// The way autorail snaps for a drag between two tiles, as in OpenTTD: along an axis once
        /// it runs more than twice as far that way as the other, counting both end tiles, and
        /// otherwise diagonally. None for a single tile.
        /// </summary>
        public static DragLock Towards(TileCoord start, TileCoord end, float fx = 0.5f, float fy = 0.5f)
        {
            int dx = end.X - start.X, dy = end.Y - start.Y, wide = Math.Abs(dx), tall = Math.Abs(dy);
            if (wide == 0 && tall == 0) return DragLock.None;
            if (wide > 2 * tall + 1) return DragLock.WestEast;
            if (tall > 2 * wide + 1) return DragLock.SouthNorth;
            // Two tiles side by side say nothing of which way the bend goes; the mouse does.
            int sx = dx != 0 ? Math.Sign(dx) : fx >= 0.5f ? 1 : -1;
            int sy = dy != 0 ? Math.Sign(dy) : fy >= 0.5f ? 1 : -1;
            return sx == sy ? DragLock.Rising : DragLock.Falling;
        }

        /// <summary>
        /// The pieces autorail lays from the tile the drag began on towards the mouse, which is at
        /// <paramref name="fx"/> and <paramref name="fy"/> within the tile <paramref name="end"/>.
        /// A diagonal reaches as far as the shorter of the two ways, and starts along the longer.
        /// Nothing for a single tile.
        /// </summary>
        public static List<PlanPiece> Autorail(TileCoord start, TileCoord end, float fx, float fy)
        {
            var held = Towards(start, end, fx, fy);
            if (held != DragLock.Rising && held != DragLock.Falling) return Run(start, end, held, fx, fy);

            int dx = end.X - start.X, dy = end.Y - start.Y, wide = Math.Abs(dx), tall = Math.Abs(dy);
            Side east = (dx != 0 ? dx > 0 : fx >= 0.5f) ? Side.East : Side.West;
            Side north = (dy != 0 ? dy > 0 : fy >= 0.5f) ? Side.North : Side.South;
            // Level both ways, the side of the tile the mouse is on says which way to step first.
            bool alongX = wide != tall ? wide > tall : (east == Side.East) == (north == Side.North) ? fx > fy : fx + fy > 1f == (east == Side.East);
            int count = Math.Min(2 * Math.Min(wide, tall) + (wide == tall ? 1 : 2), Longest);

            var pieces = new List<PlanPiece>();
            Side exit = alongX ? east : north, other = alongX ? north : east;
            Side entry = Track.Opposite(other);
            var tile = start;
            for (int i = 0; i < count; i++)
            {
                pieces.Add(new PlanPiece(tile, Track.Joining(entry, exit)));
                tile = Track.Next(tile, exit);
                entry = Track.Opposite(exit);
                (exit, other) = (other, exit);
            }
            return pieces;
        }

        /// <summary>The tiles of the straight or diagonal road that autoroad lays towards the mouse.</summary>
        public static List<TileCoord> Toward(TileCoord start, TileCoord end) => Along(start, end, Heading(start, end));

        /// <summary>
        /// The tiles from <paramref name="start"/> along a heading, as far as brings them nearest to
        /// <paramref name="end"/>.
        /// </summary>
        public static List<TileCoord> Along(TileCoord start, TileCoord end, (int x, int y) way)
        {
            var tiles = new List<TileCoord> { start };
            int long2 = way.x * way.x + way.y * way.y;
            if (long2 == 0) return tiles;
            int reach = ((end.X - start.X) * way.x + (end.Y - start.Y) * way.y) * 2 + long2;
            int count = Math.Min(Math.Max(0, reach / (2 * long2)), Longest - 1);
            for (int i = 1; i <= count; i++) tiles.Add(start.Offset(way.x * i, way.y * i));
            return tiles;
        }
    }

    public partial class Simulation
    {
        /// <summary>
        /// Autorail that starts beside the loose end of a line bends to meet it: a diagonal starts
        /// with the step that takes the line in, and a straight run with the corner that turns it.
        /// </summary>
        public List<PlanPiece> Autorail(TileCoord start, TileCoord end, float fx, float fy)
        {
            var pieces = BuildPlan.Autorail(start, end, fx, fy);
            if (pieces.Count < 2 || !Map.Contains(start) || Map.TrackAt(start) != TrackPieces.None) return pieces;

            // The one side track comes in by. With none, or several, there is nothing to choose.
            int found = 0;
            var from = Side.East;
            foreach (var side in Track.Sides)
            {
                var near = Track.Next(start, side);
                if (!Map.Contains(near) || !Track.Touches(Map.TrackAt(near), Track.Opposite(side))) continue;
                from = side;
                found++;
            }
            if (found != 1) return pieces;

            var exit = Track.Toward(start, pieces[1].Tile);
            if (from == exit || Track.Touches(pieces[0].Piece, from)) return pieces;
            if (pieces[0].Tile.Equals(pieces[1].Tile)) return pieces;

            var held = BuildPlan.Towards(start, end, fx, fy);
            if (held == DragLock.WestEast || held == DragLock.SouthNorth)
            {
                pieces[0] = new PlanPiece(start, Track.Joining(from, exit));
                return pieces;
            }

            // A diagonal: the same line stepping the other way first, if that is the one that meets.
            var other = Track.Opposite(from);
            bool wanted = other == Side.East || other == Side.West
                ? end.X != start.X ? (end.X > start.X) == (other == Side.East) : true
                : end.Y != start.Y ? (end.Y > start.Y) == (other == Side.North) : true;
            if (!wanted || other == exit) return pieces;

            var turned = new List<PlanPiece>();
            Side across = exit, next = other;
            var entry = from;
            var tile = start;
            for (int i = 0; i < pieces.Count; i++)
            {
                turned.Add(new PlanPiece(tile, Track.Joining(entry, next)));
                tile = Track.Next(tile, next);
                entry = Track.Opposite(next);
                (next, across) = (across, next);
            }
            return turned;
        }

        /// <summary>
        /// Where a drag of rail starts or ends on a curve or a bend, the turns into it both ways, so
        /// that a branch follows the curve whichever way a train goes.
        /// </summary>
        public List<PlanPiece> JoinBends(List<PlanPiece> pieces)
        {
            if (pieces.Count < 2) return pieces;
            var joined = new List<PlanPiece>(pieces);
            var last = Turns(pieces[pieces.Count - 1].Tile, pieces[pieces.Count - 2].Tile);
            if (last.Count > 0)
            {
                joined.RemoveAt(joined.Count - 1);
                joined.AddRange(last);
            }
            var first = Turns(pieces[0].Tile, pieces[1].Tile);
            if (first.Count > 0)
            {
                joined.RemoveAt(0);
                joined.InsertRange(0, first);
            }
            return joined;
        }

        /// <summary>The pieces from the side towards <paramref name="from"/> into the bent track on a tile.</summary>
        private List<PlanPiece> Turns(TileCoord tile, TileCoord from)
        {
            var turns = new List<PlanPiece>();
            if (!Map.Contains(tile) || tile.ManhattanDistance(from) != 1) return turns;
            const TrackPieces straight = TrackPieces.WestEast | TrackPieces.SouthNorth;
            var there = Map.TrackAt(tile);
            if (!OnCurve(tile) && (there & ~straight) == 0) return turns;

            var entry = Track.Toward(tile, from);
            var added = TrackPieces.None;
            foreach (var piece in Track.All)
            {
                if ((there & piece) == 0) continue;
                Track.Ends(piece, out var a, out var b);
                foreach (var side in new[] { a, b })
                {
                    if (side != entry) added |= Track.Joining(entry, side);
                }
            }
            foreach (var piece in Track.All)
            {
                if ((added & ~there & piece) != 0) turns.Add(new PlanPiece(tile, piece));
            }
            return turns;
        }

        /// <summary>The pieces that dragging rail along these neighbouring tiles would lay.</summary>
        public List<PlanPiece> PlanRailLine(IReadOnlyList<TileCoord> tiles)
        {
            var path = new List<TileCoord>();
            foreach (var tile in tiles)
            {
                if (path.Count > 0 && path[path.Count - 1].Equals(tile)) continue;
                if (path.Count > 1 && path[path.Count - 2].Equals(tile)) path.RemoveAt(path.Count - 1);
                else if (path.Count == 0 || path[path.Count - 1].ManhattanDistance(tile) == 1) path.Add(tile);
            }
            var plan = new List<PlanPiece>();
            for (int i = 0; i < path.Count; i++)
            {
                if (!Map.Contains(path[i]) || IsDepot(path[i])) continue;
                var piece = path.Count == 1 ? AxisAt(path[i]) : LinePiece(path, i);
                if (piece != TrackPieces.None) plan.Add(new PlanPiece(path[i], piece));
            }
            return plan;
        }
    }
}
