using System;

namespace UnityTTD.Core
{
    public class BusStop : Station
    {
        public BusStop(Town town, TileCoord tile) : base(town, tile)
        {
        }

        internal override bool Reaches(TileCoord house, GameSettings settings) =>
            Math.Abs(Tile.X - house.X) <= settings.stopCatchmentTiles && Math.Abs(Tile.Y - house.Y) <= settings.stopCatchmentTiles;
    }
}
