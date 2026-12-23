using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum TileType
    {
        Grass,
        Water,
        Trees,
        House,
        Road,
        Rail,
        RailDepot,
        Industry,
        RoadDepot,
    }

    /// <summary>Owns what is on every tile.</summary>
    public class GameMap
    {
        private readonly TileType[] tiles;
        private readonly TrackPieces[] track;

        public int Size { get; }

        public GameMap(int size)
        {
            if (size < 16) throw new ArgumentOutOfRangeException(nameof(size), "The map must be at least 16 tiles wide.");
            Size = size;
            tiles = new TileType[size * size];
            track = new TrackPieces[size * size];
        }

        public bool Contains(TileCoord c) => c.X >= 0 && c.Y >= 0 && c.X < Size && c.Y < Size;

        public TileType this[TileCoord c]
        {
            get => tiles[c.Y * Size + c.X];
            set => tiles[c.Y * Size + c.X] = value;
        }

        /// <summary>Track on a tile. A road tile with track on it is a level crossing.</summary>
        public TrackPieces TrackAt(TileCoord c) => track[c.Y * Size + c.X];

        internal void SetTrack(TileCoord c, TrackPieces pieces) => track[c.Y * Size + c.X] = pieces;

        public IEnumerable<TileCoord> Neighbours(TileCoord c)
        {
            TileCoord[] candidates = { c.Offset(1, 0), c.Offset(-1, 0), c.Offset(0, 1), c.Offset(0, -1) };
            foreach (var n in candidates)
            {
                if (Contains(n)) yield return n;
            }
        }
    }
}
