using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>How the ground under a tile lies.</summary>
    public enum Slope
    {
        Flat,
        /// <summary>Climbs one level going east or west, so road and track can run that way.</summary>
        AlongX,
        /// <summary>Climbs one level going north or south.</summary>
        AlongY,
        /// <summary>One or three corners raised, or a steeper shape. Nothing can be built on it.</summary>
        Other,
    }

    /// <summary>
    /// Something above or below the ground on a tile, such as a bridge or a tunnel. It fills the
    /// levels from Bottom up to, but not including, Top.
    /// </summary>
    public readonly struct TileLayer
    {
        public readonly int Bottom;
        public readonly int Top;
        public readonly bool Road;
        public readonly TrackPieces Track;

        public TileLayer(int bottom, int top, bool road, TrackPieces track)
        {
            if (top <= bottom) throw new ArgumentException("A layer needs some height.");
            Bottom = bottom;
            Top = top;
            Road = road;
            Track = track;
        }

        public bool Overlaps(TileLayer other) => Bottom < other.Top && other.Bottom < Top;
    }

    /// <summary>
    /// Heights. They belong to the corners of tiles, in whole levels from sea level at 0, and two
    /// corners of the same tile next to each other differ by one level at most, as in OpenTTD.
    /// </summary>
    public partial class GameMap
    {
        public const int MaxHeight = 255;

        private static readonly IReadOnlyList<TileLayer> NoLayers = new TileLayer[0];
        private byte[] heights;
        private readonly Dictionary<TileCoord, List<TileLayer>> layers = new Dictionary<TileCoord, List<TileLayer>>();

        /// <summary>Height of a corner. Tile (x, y) has corners (x, y) to (x + 1, y + 1).</summary>
        public int CornerHeight(int x, int y) => heights[y * (Width + 1) + x];

        public bool ContainsCorner(int x, int y) => x >= 0 && y >= 0 && x <= Width && y <= Height;

        /// <summary>
        /// Gives every corner its height at once, as map making does: what SetCornerHeight would do
        /// corner by corner, but marking each tile as changed only once.
        /// </summary>
        internal void SetCornerHeights(int[,] height)
        {
            roadRoutes.Clear();
            for (int y = 0; y <= Height; y++)
            {
                for (int x = 0; x <= Width; x++) heights[y * (Width + 1) + x] = (byte)height[x, y];
            }
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++) changedTiles.Add(new TileCoord(x, y));
            }
        }

        internal void SetCornerHeight(int x, int y, int height)
        {
            roadRoutes.Clear();
            heights[y * (Width + 1) + x] = (byte)height;
            for (int ty = y - 1; ty <= y; ty++)
            {
                for (int tx = x - 1; tx <= x; tx++)
                {
                    if (Contains(new TileCoord(tx, ty))) changedTiles.Add(new TileCoord(tx, ty));
                }
            }
        }

        /// <summary>The height of the tile's lowest corner.</summary>
        public int TileHeight(TileCoord c) => HasFoundation(c) ? HighestCorner(c) - (ramps.ContainsKey(c) ? 1 : 0) : Math.Min(
            Math.Min(CornerHeight(c.X, c.Y), CornerHeight(c.X + 1, c.Y)),
            Math.Min(CornerHeight(c.X, c.Y + 1), CornerHeight(c.X + 1, c.Y + 1)));

        public Slope SlopeAt(TileCoord c)
        {
            if (ramps.TryGetValue(c, out var high)) return high == Side.East || high == Side.West ? Slope.AlongX : Slope.AlongY;
            if (HasFoundation(c)) return Slope.Flat;
            int sw = CornerHeight(c.X, c.Y), se = CornerHeight(c.X + 1, c.Y);
            int nw = CornerHeight(c.X, c.Y + 1), ne = CornerHeight(c.X + 1, c.Y + 1);
            if (sw == se && sw == nw && sw == ne) return Slope.Flat;
            if (sw == nw && se == ne && Math.Abs(sw - se) == 1) return Slope.AlongX;
            if (sw == se && nw == ne && Math.Abs(sw - nw) == 1) return Slope.AlongY;
            return Slope.Other;
        }

        public bool IsFlat(TileCoord c) => SlopeAt(c) == Slope.Flat;

        /// <summary>Height of the ground at any point, in levels. One tile is one unit across.</summary>
        public float SurfaceHeight(float x, float y)
        {
            int tx = Math.Max(0, Math.Min(Width - 1, (int)Math.Floor(x)));
            int ty = Math.Max(0, Math.Min(Height - 1, (int)Math.Floor(y)));
            var tile = new TileCoord(tx, ty);
            float fx = Math.Max(0f, Math.Min(1f, x - tx)), fy = Math.Max(0f, Math.Min(1f, y - ty));
            float south = SurfaceCorner(tile, tx, ty) * (1 - fx) + SurfaceCorner(tile, tx + 1, ty) * fx;
            float north = SurfaceCorner(tile, tx, ty + 1) * (1 - fx) + SurfaceCorner(tile, tx + 1, ty + 1) * fx;
            return south * (1 - fy) + north * fy;
        }

        /// <summary>
        /// Whether a tile's ground is drawn folded from its south-west corner to its north-east
        /// one, which is when those two are level, or else along the other diagonal.
        /// </summary>
        public bool FoldsRising(TileCoord c) => SurfaceCorner(c, c.X, c.Y) == SurfaceCorner(c, c.X + 1, c.Y + 1);

        /// <summary>
        /// The height in levels of what a tile draws under a point: the two flat halves of its
        /// ground, or of its foundation's top, carried on level beyond its edges. Road, track and
        /// the rest are laid on this, so that none of them ends up under a foundation.
        /// </summary>
        public float DrawnHeight(TileCoord c, float x, float y)
        {
            float fx = Math.Max(0f, Math.Min(1f, x - c.X)), fy = Math.Max(0f, Math.Min(1f, y - c.Y));
            int sw = SurfaceCorner(c, c.X, c.Y), se = SurfaceCorner(c, c.X + 1, c.Y);
            int nw = SurfaceCorner(c, c.X, c.Y + 1), ne = SurfaceCorner(c, c.X + 1, c.Y + 1);
            if (FoldsRising(c)) return fx >= fy ? sw + (se - sw) * fx + (ne - se) * fy : sw + (ne - nw) * fx + (nw - sw) * fy;
            return fx + fy <= 1f ? sw + (se - sw) * fx + (nw - sw) * fy : ne + (nw - ne) * (1f - fx) + (se - ne) * (1f - fy);
        }

        public IReadOnlyList<TileLayer> LayersAt(TileCoord c)
        {
            var list = layers.TryGetValue(c, out var spanLayers) ? spanLayers : NoLayers;
            var free = FreeTrackAt(c);
            var road = FreeRoadAt(c);
            if (free.Count == 0 && road.Count == 0) return list;
            var all = new List<TileLayer>(list);
            foreach (var piece in free) all.Add(piece.Layer);
            foreach (var piece in road) all.Add(piece.Layer);
            return all;
        }

        /// <summary>Adds a layer unless it would share a level with one already there.</summary>
        internal bool TryAddLayer(TileCoord c, TileLayer layer)
        {
            if (!layers.TryGetValue(c, out var list)) layers.Add(c, list = new List<TileLayer>());
            foreach (var other in list)
            {
                if (other.Overlaps(layer)) return false;
            }
            list.Add(layer);
            return true;
        }

        internal void RemoveLayer(TileCoord c, TileLayer layer)
        {
            if (!layers.TryGetValue(c, out var list)) return;
            list.Remove(layer);
            if (list.Count == 0) layers.Remove(c);
        }
    }
}
