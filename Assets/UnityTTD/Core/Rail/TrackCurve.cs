using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A wide curve: one piece covering several tiles that turns a quarter circle. Underneath it
    /// is ordinary track, so paths, signals and reservations work as everywhere else, but it is
    /// drawn and driven as a true arc and allows more speed than a tight bend.
    /// </summary>
    public partial class TrackCurve
    {
        /// <summary>How many tiles wide and long each size is.</summary>
        public static readonly int[] Sizes = { 2, 3, 5 };

        /// <summary>The tiles from start to end, each with the sides it is entered and left by.</summary>
        public IReadOnlyList<RailLeg> Legs { get; }
        public int Size { get; }
        internal Side Heading { get; }
        internal bool Left { get; }
        /// <summary>The pieces this curve laid. Others on its tiles were there before.</summary>
        internal HashSet<(TileCoord, TrackPieces)> Added { get; } = new HashSet<(TileCoord, TrackPieces)>();

        private TrackCurve(List<RailLeg> legs, int size, Side heading, bool left)
        {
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

        /// <summary>
        /// A point on the arc, from 0 at the start to 1 at the end, and the way it is heading there.
        /// Whole numbers are tile centres.
        /// </summary>
        public void Point(float t, out float x, out float y, out float alongX, out float alongY)
        {
            Track.Offset(Heading, out int ux, out int uy);
            Track.Offset((Side)(((int)Heading + (Left ? 1 : 3)) % 4), out int vx, out int vy);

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
