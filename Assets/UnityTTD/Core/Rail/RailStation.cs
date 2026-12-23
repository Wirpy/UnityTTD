using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>One straight platform, one or more tiles long.</summary>
    public class RailStation : Station
    {
        /// <summary>The last platform tile. The first is <see cref="Station.Tile"/>.</summary>
        public TileCoord End { get; }
        public int Length => Tile.ManhattanDistance(End) + 1;

        public RailStation(Town town, TileCoord first, TileCoord end) : base(town, first)
        {
            End = end;
        }

        public IEnumerable<TileCoord> Tiles
        {
            get
            {
                for (int y = Tile.Y; y <= End.Y; y++)
                {
                    for (int x = Tile.X; x <= End.X; x++) yield return new TileCoord(x, y);
                }
            }
        }

        public bool Covers(TileCoord c) => c.X >= Tile.X && c.X <= End.X && c.Y >= Tile.Y && c.Y <= End.Y;

        internal override bool Reaches(TileCoord house, GameSettings settings)
        {
            int reach = settings.stationCatchmentTiles;
            return house.X >= Tile.X - reach && house.X <= End.X + reach && house.Y >= Tile.Y - reach && house.Y <= End.Y + reach;
        }
    }
}
