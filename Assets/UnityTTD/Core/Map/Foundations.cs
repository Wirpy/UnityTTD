using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A foundation gives a sloping tile a level top, as high as its highest corner, to build on.
    /// It goes when the tile is open ground again.
    /// </summary>
    public partial class GameMap
    {
        private readonly SortedSet<TileCoord> foundations = new SortedSet<TileCoord>(TileOrder.ByRow);

        public bool HasFoundation(TileCoord c) => foundations.Contains(c);

        internal void SetFoundation(TileCoord c, bool there)
        {
            if (there) foundations.Add(c);
            else foundations.Remove(c);
            if (freeRoad.Count > 0) roadRoutes.Clear();
        }

        public int HighestCorner(TileCoord c) => System.Math.Max(
            System.Math.Max(CornerHeight(c.X, c.Y), CornerHeight(c.X + 1, c.Y)),
            System.Math.Max(CornerHeight(c.X, c.Y + 1), CornerHeight(c.X + 1, c.Y + 1)));

        /// <summary>
        /// Whether what is built on two tiles that touch, side by side or corner to corner, meets at
        /// the same height. Bare ground always does; a foundation can leave a step.
        /// </summary>
        public bool Joins(TileCoord a, TileCoord b)
        {
            if (!HasFoundation(a) && !HasFoundation(b)) return true;
            // The corners the two share: two along a side, or one.
            for (int y = System.Math.Max(a.Y, b.Y); y <= System.Math.Min(a.Y, b.Y) + 1; y++)
            {
                for (int x = System.Math.Max(a.X, b.X); x <= System.Math.Min(a.X, b.X) + 1; x++)
                {
                    if (SurfaceCorner(a, x, y) != SurfaceCorner(b, x, y)) return false;
                }
            }
            return true;
        }

        /// <summary>The height at one corner of what is built on a tile.</summary>
        private int SurfaceCorner(TileCoord tile, int x, int y) => HasFoundation(tile) ? HighestCorner(tile) : CornerHeight(x, y);
    }
}
