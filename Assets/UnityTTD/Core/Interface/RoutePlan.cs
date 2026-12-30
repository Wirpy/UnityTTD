using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// The tiles of a line of track or road through points picked on the map. Each stretch is a
    /// straight run and a diagonal one, so that it bends an eighth of a turn at a time.
    /// </summary>
    public static class RoutePlan
    {
        /// <summary>
        /// The tiles through the points in order. For track each tile is beside the one before, as a
        /// drag of rail is; road steps cornerwise, as a drag of road does.
        /// </summary>
        public static List<TileCoord> Through(IReadOnlyList<TileCoord> points, bool road)
        {
            var tiles = new List<TileCoord>();
            if (points.Count == 0) return tiles;
            tiles.Add(points[0]);
            for (int i = 1; i < points.Count && tiles.Count < BuildPlan.Longest; i++) Stretch(tiles, points[i], road);
            if (tiles.Count > BuildPlan.Longest) tiles.RemoveRange(BuildPlan.Longest, tiles.Count - BuildPlan.Longest);
            return tiles;
        }

        /// <summary>
        /// The number of the point before which a new one belongs, to lie on the stretch that
        /// passes over this tile, or -1 if the line does not pass over it.
        /// </summary>
        public static int StretchAt(IReadOnlyList<TileCoord> points, TileCoord tile, bool road)
        {
            var tiles = new List<TileCoord>();
            if (points.Count == 0) return -1;
            tiles.Add(points[0]);
            for (int i = 1; i < points.Count; i++)
            {
                int before = tiles.Count;
                Stretch(tiles, points[i], road);
                for (int t = before; t < tiles.Count; t++)
                {
                    if (tiles[t].Equals(tile) && !tile.Equals(points[i])) return i;
                }
            }
            return -1;
        }

        private static void Stretch(List<TileCoord> tiles, TileCoord to, bool road)
        {
            var from = tiles[tiles.Count - 1];
            int dx = to.X - from.X, dy = to.Y - from.Y, sx = Math.Sign(dx), sy = Math.Sign(dy);
            int wide = Math.Abs(dx), tall = Math.Abs(dy), slant = Math.Min(wide, tall), straight = Math.Abs(wide - tall);
            bool alongX = wide >= tall;
            // Going on cornerwise if the line so far ends that way, so that there is one bend fewer.
            bool slantFirst = EndsSlanted(tiles, sx, sy);

            void Step(int x, int y) => tiles.Add(tiles[tiles.Count - 1].Offset(x, y));
            void Straight()
            {
                for (int i = 0; i < straight; i++) Step(alongX ? sx : 0, alongX ? 0 : sy);
            }
            void Slant()
            {
                for (int i = 0; i < slant; i++)
                {
                    if (road) Step(sx, sy);
                    else
                    {
                        // Turn about, starting across the way the straight run goes.
                        bool xFirst = slantFirst ? alongX : !alongX;
                        Step(xFirst ? sx : 0, xFirst ? 0 : sy);
                        Step(xFirst ? 0 : sx, xFirst ? sy : 0);
                    }
                }
            }

            if (slantFirst)
            {
                Slant();
                Straight();
            }
            else
            {
                Straight();
                Slant();
            }
        }

        private static bool EndsSlanted(List<TileCoord> tiles, int sx, int sy)
        {
            int n = tiles.Count;
            if (n < 2) return false;
            TileCoord a = tiles[n - 2], b = tiles[n - 1];
            int x = b.X - a.X, y = b.Y - a.Y;
            if (x != 0 && y != 0) return x == sx && y == sy;
            if (n < 3) return false;
            var c = tiles[n - 3];
            int wx = b.X - c.X, wy = b.Y - c.Y;
            return Math.Abs(wx) == 1 && Math.Abs(wy) == 1 && wx == sx && wy == sy;
        }
    }
}
