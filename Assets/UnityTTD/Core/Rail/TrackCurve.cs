using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A wide curve: one piece covering several tiles that turns a quarter circle. Underneath it
    /// is ordinary track, so paths, signals and reservations work as everywhere else, but it is
    /// drawn and driven as a true arc and allows more speed than a tight bend. An S-bend is the
    /// same idea for moving a line one tile to the side: two gentle turns in one piece.
    /// </summary>
    public partial class TrackCurve
    {
        /// <summary>How many tiles wide and long each size is.</summary>
        public static readonly int[] Sizes = { 2, 3, 4, 5, 6 };

        /// <summary>The tiles from start to end, each with the sides it is entered and left by.</summary>
        public IReadOnlyList<RailLeg> Legs { get; }
        /// <summary>Tiles across a curve, or tiles along an S-bend.</summary>
        public int Size { get; }
        /// <summary>Whether it is an S-bend and not a quarter circle.</summary>
        public bool SBend { get; }
        /// <summary>Whether the drag went straight ahead: plain track, not kept as a curve.</summary>
        public bool Straight { get; private set; }
        /// <summary>How many tiles long an S-bend can be.</summary>
        public static readonly int[] SBendLengths = { 3, 5, 7, 9 };
        internal Side Heading { get; }
        internal bool Left { get; }
        /// <summary>The pieces this curve laid. Others on its tiles were there before.</summary>
        internal HashSet<(TileCoord, TrackPieces)> Added { get; } = new HashSet<(TileCoord, TrackPieces)>();

        private TrackCurve(List<RailLeg> legs, int size, Side heading, bool left, bool sBend = false)
        {
            SBend = sBend;
            Legs = legs;
            Size = size;
            Heading = heading;
            Left = left;
        }

        internal static TrackCurve Plan(TileCoord start, Side heading, bool left, int size)
        {
            var across = (Side)(((int)heading + (left ? 1 : 3)) % 4);
            var back = Track.Opposite(heading);
            var behind = Track.Opposite(across);

            // Straight at both ends and a diagonal staircase between them.
            int straight = size >= 5 ? 2 : 1;
            int corners = 2 * size - 1 - 2 * straight;

            var legs = new List<RailLeg>();
            var tile = start;
            void Add(Side entry, Side exit)
            {
                legs.Add(new RailLeg(tile, entry, exit));
                tile = Track.Next(tile, exit);
            }

            for (int i = 0; i < straight; i++) Add(back, heading);
            for (int i = 0; i < corners; i++)
            {
                if (i % 2 == 0) Add(back, across);
                else Add(behind, heading);
            }
            for (int i = 0; i < straight; i++) Add(behind, across);
            return new TrackCurve(legs, size, heading, left);
        }

        /// <summary>A shift of one tile to the left or right over an odd number of tiles.</summary>
        internal static TrackCurve PlanSBend(TileCoord start, Side heading, bool left, int length)
        {
            var across = (Side)(((int)heading + (left ? 1 : 3)) % 4);
            var back = Track.Opposite(heading);
            var legs = new List<RailLeg>();
            var tile = start;
            void Add(Side entry, Side exit)
            {
                legs.Add(new RailLeg(tile, entry, exit));
                tile = Track.Next(tile, exit);
            }

            for (int i = 0; i < length / 2; i++) Add(back, heading);
            Add(back, across);
            Add(Track.Opposite(across), heading);
            for (int i = 0; i < length / 2; i++) Add(back, heading);
            return new TrackCurve(legs, length, heading, left, true);
        }

        /// <summary>A run of straight track this many tiles long.</summary>
        internal static TrackCurve PlanStraight(TileCoord start, Side heading, int length)
        {
            var legs = new List<RailLeg>();
            var tile = start;
            for (int i = 0; i < length; i++)
            {
                legs.Add(new RailLeg(tile, Track.Opposite(heading), heading));
                tile = Track.Next(tile, heading);
            }
            return new TrackCurve(legs, length, heading, false) { Straight = true };
        }

        /// <summary>
        /// A point on the arc, from 0 at the start to 1 at the end, and the way it is heading there.
        /// Whole numbers are tile centres.
        /// </summary>
        public void Point(float t, out float x, out float y, out float alongX, out float alongY)
        {
            Track.Offset(Heading, out int ux, out int uy);
            Track.Offset((Side)(((int)Heading + (Left ? 1 : 3)) % 4), out int vx, out int vy);

            if (SBend)
            {
                double turn = t * Math.PI;
                float ahead = -0.5f + Size * t, aside = 0.5f - 0.5f * (float)DeterministicMath.Cos(turn);
                float drift = (float)(Math.PI / 2.0 * DeterministicMath.Sin(turn));
                float length = (float)Math.Sqrt(Size * Size + drift * drift);
                var from = Legs[0].Tile;
                x = from.X + ux * ahead + vx * aside;
                y = from.Y + uy * ahead + vy * aside;
                alongX = (ux * Size + vx * drift) / length;
                alongY = (uy * Size + vy * drift) / length;
                return;
            }

            float radius = Size - 0.5f;
            double angle = t * Math.PI / 2.0;
            float sin = (float)DeterministicMath.Sin(angle), cos = (float)DeterministicMath.Cos(angle);
            float u = -0.5f + radius * sin;
            float v = radius - radius * cos;

            var start = Legs[0].Tile;
            x = start.X + ux * u + vx * v;
            y = start.Y + uy * u + vy * v;
            alongX = ux * cos + vx * sin;
            alongY = uy * cos + vy * sin;
        }
    }
}
