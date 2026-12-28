using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A station with one or more straight platforms side by side or end to end.</summary>
    public partial class RailStation : Station
    {
        private readonly Dictionary<TileCoord, int> platformLength = new Dictionary<TileCoord, int>();
        private int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;

        public RailStation(Town town, TileCoord first) : base(town, first)
        {
        }

        /// <summary>What cargo waits here, and its ratings.</summary>
        public CargoStation Cargo { get; internal set; }

        public IEnumerable<TileCoord> Tiles => platformLength.Keys;
        public bool Covers(TileCoord tile) => platformLength.ContainsKey(tile);
        /// <summary>How long the platform under this tile is.</summary>
        public int PlatformLength(TileCoord tile) => platformLength.TryGetValue(tile, out var length) ? length : 1;

        /// <summary>Whether the station would be at most this wide and long with these tiles added.</summary>
        internal bool FitsWithin(IEnumerable<TileCoord> extra, int spread)
        {
            int left = minX, bottom = minY, right = maxX, top = maxY;
            foreach (var t in extra)
            {
                left = Math.Min(left, t.X);
                bottom = Math.Min(bottom, t.Y);
                right = Math.Max(right, t.X);
                top = Math.Max(top, t.Y);
            }
            return right - left < spread && top - bottom < spread;
        }

        /// <summary>Takes a tile out, and measures the platforms left again from the track on them.</summary>
        internal void RemoveTile(TileCoord gone, GameMap map)
        {
            platformLength.Remove(gone);
            minX = minY = int.MaxValue;
            maxX = maxY = int.MinValue;
            foreach (var t in new List<TileCoord>(platformLength.Keys))
            {
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                maxX = Math.Max(maxX, t.X);
                maxY = Math.Max(maxY, t.Y);
                var axis = map.TrackAt(t);
                int dx = axis == TrackPieces.WestEast ? 1 : 0, dy = 1 - dx;
                int length = 1;
                foreach (int way in new[] { -1, 1 })
                {
                    for (var next = t.Offset(dx * way, dy * way); platformLength.ContainsKey(next) && map.TrackAt(next) == axis; next = next.Offset(dx * way, dy * way)) length++;
                }
                platformLength[t] = length;
            }
        }

        internal void AddPlatform(IReadOnlyList<TileCoord> tiles)
        {
            foreach (var t in tiles)
            {
                platformLength[t] = tiles.Count;
                Cargo?.Cover(t);
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                maxX = Math.Max(maxX, t.X);
                maxY = Math.Max(maxY, t.Y);
            }
        }

        internal override void Catchment(GameSettings settings, out int lowX, out int lowY, out int highX, out int highY)
        {
            int reach = settings.stationCatchmentTiles;
            lowX = minX - reach;
            lowY = minY - reach;
            highX = maxX + reach;
            highY = maxY + reach;
        }
    }
}
