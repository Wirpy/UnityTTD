using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// A foundation gives a sloping tile a top to build on, as high as its highest corner. It is
    /// level, or, under straight road or track on a slope with one corner higher than the rest, a
    /// ramp one level down to the far side, as in OpenTTD. It goes when the tile is open ground again.
    /// </summary>
    public partial class GameMap
    {
        private readonly SortedSet<TileCoord> foundations = new SortedSet<TileCoord>(TileOrder.ByRow);

        /// <summary>The foundations that are ramps, and the side each climbs to.</summary>
        private readonly SortedDictionary<TileCoord, Side> ramps = new SortedDictionary<TileCoord, Side>(TileOrder.ByRow);

        public bool HasFoundation(TileCoord c) => foundations.Contains(c);

        /// <summary>The side a tile's ramp climbs to, or null if it has none.</summary>
        public Side? RampAt(TileCoord c) => ramps.TryGetValue(c, out var high) ? high : (Side?)null;

        internal void SetFoundation(TileCoord c, bool there)
        {
            if (there) foundations.Add(c);
            else foundations.Remove(c);
            ramps.Remove(c);
            if (freeRoad.Count > 0) roadRoutes.Clear();
        }

        internal void SetRamp(TileCoord c, Side high)
        {
            SetFoundation(c, true);
            ramps[c] = high;
        }

        /// <summary>
        /// The side a ramp would climb to under road or track running along x, or along y. Null
        /// unless just one corner of the ground is the highest.
        /// </summary>
        internal Side? RampSide(TileCoord c, bool alongX)
        {
            int top = HighestCorner(c), found = 0;
            Side high = Side.East;
            for (int y = c.Y; y <= c.Y + 1; y++)
            {
                for (int x = c.X; x <= c.X + 1; x++)
                {
                    if (CornerHeight(x, y) != top) continue;
                    found++;
                    high = alongX ? (x > c.X ? Side.East : Side.West) : (y > c.Y ? Side.North : Side.South);
                }
            }
            return found == 1 ? high : (Side?)null;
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
        public int SurfaceCorner(TileCoord tile, int x, int y)
        {
            if (!HasFoundation(tile)) return CornerHeight(x, y);
            int top = HighestCorner(tile);
            if (!ramps.TryGetValue(tile, out var high)) return top;
            bool raised = high == Side.East ? x > tile.X : high == Side.West ? x == tile.X
                : high == Side.North ? y > tile.Y : y == tile.Y;
            return raised ? top : top - 1;
        }
    }
}
