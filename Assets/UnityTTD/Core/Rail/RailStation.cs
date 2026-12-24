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

        internal override bool Reaches(TileCoord house, GameSettings settings)
        {
            int reach = settings.stationCatchmentTiles;
            return house.X >= minX - reach && house.X <= maxX + reach && house.Y >= minY - reach && house.Y <= maxY + reach;
        }
    }
}
