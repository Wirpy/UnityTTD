using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>The four edges of a tile. North is towards larger Y.</summary>
    public enum Side
    {
        East,
        North,
        West,
        South,
    }

    /// <summary>
    /// The six pieces of track a tile can hold, as in OpenTTD: two straight ones and four that
    /// cut a corner. Each joins two sides. A tile can hold several.
    /// </summary>
    [Flags]
    public enum TrackPieces : byte
    {
        None = 0,
        WestEast = 1,
        SouthNorth = 2,
        NorthEast = 4,
        NorthWest = 8,
        SouthWest = 16,
        SouthEast = 32,
    }

    /// <summary>One tile of a train's route: the side it comes in by and the side it leaves by.</summary>
    public readonly struct RailLeg
    {
        public readonly TileCoord Tile;
        public readonly Side In;
        public readonly Side Out;
        /// <summary>The bridge or tunnel this leg is part of, between its ends; else null.</summary>
        public readonly Span Span;
        /// <summary>The raised or sunken piece this leg runs on; else null.</summary>
        public readonly FreeTrack Free;

        /// <summary>A leg on ordinary track, rather than on a bridge, ramp or tunnel between or above tiles.</summary>
        public bool OnGround => Span == null && Free == null;

        public RailLeg(TileCoord tile, Side entry, Side exit, FreeTrack free) : this(tile, entry, exit)
        {
            Free = free;
        }

        /// <summary>Whether two legs on the same tile are at heights where trains could meet.</summary>
        internal bool SameLevel(RailLeg other) => Span == other.Span
            && (Free == null ? other.Free == null : other.Free != null && Free.Layer.Overlaps(other.Free.Layer));

        public RailLeg(TileCoord tile, Side entry, Side exit, Span span = null)
        {
            Free = null;
            Span = span;
            Tile = tile;
            In = entry;
            Out = exit;
        }

        public TrackPieces Piece => Track.Joining(In, Out);

        /// <summary>The same stretch run the other way.</summary>
        internal RailLeg Backwards() => Free != null ? new RailLeg(Tile, Out, In, Free) : new RailLeg(Tile, Out, In, Span);
    }

    public static class Track
    {
        public static readonly Side[] Sides = { Side.East, Side.North, Side.West, Side.South };

        public static readonly TrackPieces[] All =
        {
            TrackPieces.WestEast, TrackPieces.SouthNorth, TrackPieces.NorthEast,
            TrackPieces.NorthWest, TrackPieces.SouthWest, TrackPieces.SouthEast,
        };

        public static Side Opposite(Side side) => (Side)(((int)side + 2) % 4);

        /// <summary>A side as a step on the map.</summary>
        public static void Offset(Side side, out int x, out int y)
        {
            x = side == Side.East ? 1 : side == Side.West ? -1 : 0;
            y = side == Side.North ? 1 : side == Side.South ? -1 : 0;
        }

        public static TileCoord Next(TileCoord tile, Side side)
        {
            Offset(side, out int x, out int y);
            return tile.Offset(x, y);
        }

        /// <summary>Which side of a tile faces its neighbour.</summary>
        public static Side Toward(TileCoord from, TileCoord to)
        {
            if (to.X != from.X) return to.X > from.X ? Side.East : Side.West;
            return to.Y > from.Y ? Side.North : Side.South;
        }

        /// <summary>The piece joining two different sides.</summary>
        public static TrackPieces Joining(Side a, Side b)
        {
            int pair = (1 << (int)a) | (1 << (int)b);
            switch (pair)
            {
                case 1 | 4: return TrackPieces.WestEast;
                case 2 | 8: return TrackPieces.SouthNorth;
                case 1 | 2: return TrackPieces.NorthEast;
                case 2 | 4: return TrackPieces.NorthWest;
                case 4 | 8: return TrackPieces.SouthWest;
                case 1 | 8: return TrackPieces.SouthEast;
                default: return TrackPieces.None;
            }
        }

        /// <summary>The two sides a single piece joins.</summary>
        public static void Ends(TrackPieces piece, out Side a, out Side b)
        {
            foreach (var first in Sides)
            {
                foreach (var second in Sides)
                {
                    if (first >= second || Joining(first, second) != piece) continue;
                    a = first;
                    b = second;
                    return;
                }
            }
            throw new ArgumentException("Not a single piece of track.", nameof(piece));
        }

        public static bool Touches(TrackPieces pieces, Side side)
        {
            foreach (var other in Sides)
            {
                if (other != side && (pieces & Joining(side, other)) != 0) return true;
            }
            return false;
        }

        public static int Count(TrackPieces pieces)
        {
            int count = 0;
            foreach (var piece in All)
            {
                if ((pieces & piece) != 0) count++;
            }
            return count;
        }

        /// <summary>The piece that runs closest to a point on a tile, both counted 0 to 1 from the south-west corner.</summary>
        public static TrackPieces Nearest(TrackPieces pieces, float x, float y)
        {
            var best = TrackPieces.None;
            float closest = float.MaxValue;
            foreach (var piece in All)
            {
                if ((pieces & piece) == 0) continue;
                Ends(piece, out var a, out var b);
                Offset(a, out int ax, out int ay);
                Offset(b, out int bx, out int by);
                float fromX = 0.5f + ax * 0.5f, fromY = 0.5f + ay * 0.5f;
                float alongX = (bx - ax) * 0.5f, alongY = (by - ay) * 0.5f;
                float at = ((x - fromX) * alongX + (y - fromY) * alongY) / (alongX * alongX + alongY * alongY);
                at = Math.Max(0f, Math.Min(1f, at));
                float dx = x - fromX - alongX * at, dy = y - fromY - alongY * at;
                float distance = dx * dx + dy * dy;
                if (distance >= closest) continue;
                closest = distance;
                best = piece;
            }
            return best;
        }

        /// <summary>Trains cannot turn 90 degrees between one tile and the next.</summary>
        public static bool IsRightAngle(RailLeg first, RailLeg second)
        {
            Direction(first, out int ax, out int ay);
            Direction(second, out int bx, out int by);
            return ax * bx + ay * by <= 0;
        }

        private static void Direction(RailLeg leg, out int x, out int y)
        {
            Offset(leg.Out, out int outX, out int outY);
            Offset(leg.In, out int inX, out int inY);
            x = outX - inX;
            y = outY - inY;
        }

        /// <summary>Whether two pieces on one tile meet. Only the two side-by-side diagonal pairs do not.</summary>
        internal static bool Overlap(TrackPieces a, TrackPieces b)
        {
            var both = a | b;
            return both != (TrackPieces.NorthEast | TrackPieces.SouthWest) && both != (TrackPieces.NorthWest | TrackPieces.SouthEast);
        }

        internal static IEnumerable<Side> Exits(TrackPieces pieces, Side entry)
        {
            foreach (var exit in Sides)
            {
                if (exit != entry && (pieces & Joining(entry, exit)) != 0) yield return exit;
            }
        }
    }
}
