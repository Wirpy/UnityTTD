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
        /// level with the tile it has got to. For a diagonal, <paramref name="fx"/> and
        /// <paramref name="fy"/> say where in the first tile the drag began, 0 to 1 from its
        /// south-west corner, which picks the side of the tile the line runs along.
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
            var first = rising ? (fx >= fy ? TrackPieces.SouthEast : TrackPieces.NorthWest)
                : (fx + fy >= 1f ? TrackPieces.NorthEast : TrackPieces.SouthWest);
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
    }

    public partial class Simulation
    {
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
