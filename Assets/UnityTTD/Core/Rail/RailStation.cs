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

        /// <summary>The height of each platform tile built on raised or sunken track. The rest are on the ground.</summary>
        private readonly Dictionary<TileCoord, int> levels = new Dictionary<TileCoord, int>();

        /// <summary>Called when the tiles of the station change.</summary>
        internal Action TilesChanged;

        public IEnumerable<TileCoord> Tiles => platformLength.Keys;
        /// <summary>The height of the platform on a tile off the ground, or null for one on it.</summary>
        public int? LevelAt(TileCoord tile) => levels.TryGetValue(tile, out var level) ? level : (int?)null;

        /// <summary>Whether a raised or sunken piece is the track of one of these platforms.</summary>
        public bool Holds(FreeTrack free) => !free.Sloped && LevelAt(free.Tile) == free.Low;

        /// <summary>Whether a leg of a train's way runs along one of these platforms, not over or under it.</summary>
        public bool Holds(RailLeg leg)
        {
            if (leg.Span != null || !Covers(leg.Tile)) return false;
            return leg.Free != null ? Holds(leg.Free) : LevelAt(leg.Tile) == null;
        }

        /// <summary>Whether the platform carries on past the end of this leg.</summary>
        internal bool GoesOn(RailLeg leg)
        {
            var next = Track.Next(leg.Tile, leg.Out);
            return Covers(next) && LevelAt(next) == LevelAt(leg.Tile);
        }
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
            levels.Remove(gone);
            minX = minY = int.MaxValue;
            maxX = maxY = int.MinValue;
            foreach (var t in new List<TileCoord>(platformLength.Keys))
            {
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                maxX = Math.Max(maxX, t.X);
                maxY = Math.Max(maxY, t.Y);
                var axis = AxisAt(t, map);
                int dx = axis == TrackPieces.WestEast ? 1 : 0, dy = 1 - dx;
                int length = 1;
                foreach (int way in new[] { -1, 1 })
                {
                    for (var next = t.Offset(dx * way, dy * way); platformLength.ContainsKey(next) && LevelAt(next) == LevelAt(t) && AxisAt(next, map) == axis; next = next.Offset(dx * way, dy * way)) length++;
                }
                platformLength[t] = length;
            }
            TilesChanged?.Invoke();
        }

        /// <summary>Which way the platform on a tile runs.</summary>
        public TrackPieces AxisAt(TileCoord tile, GameMap map)
        {
            if (!levels.ContainsKey(tile)) return map.TrackAt(tile);
            foreach (var free in map.FreeTrackAt(tile))
            {
                if (Holds(free)) return free.Piece;
            }
            return TrackPieces.None;
        }

        internal void AddPlatform(IReadOnlyList<TileCoord> tiles, int? level = null)
        {
            foreach (var t in tiles)
            {
                if (level.HasValue) levels[t] = level.Value;
                platformLength[t] = tiles.Count;
                Cargo?.Cover(t);
                minX = Math.Min(minX, t.X);
                minY = Math.Min(minY, t.Y);
                maxX = Math.Max(maxX, t.X);
                maxY = Math.Max(maxY, t.Y);
            }
            TilesChanged?.Invoke();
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
