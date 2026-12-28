using System;

namespace UnityTTD.Core
{
    public class BusStop : Station
    {
        public BusStop(Town town, TileCoord tile) : base(town, tile)
        {
        }

        internal override void Catchment(GameSettings settings, out int lowX, out int lowY, out int highX, out int highY)
        {
            int reach = settings.stopCatchmentTiles;
            lowX = Tile.X - reach;
            lowY = Tile.Y - reach;
            highX = Tile.X + reach;
            highY = Tile.Y + reach;
        }
    }
}
