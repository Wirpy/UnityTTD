namespace UnityTTD.Core
{
    /// <summary>A place on a road where trucks load or unload. The cargo stays at the industries.</summary>
    public class TruckStop
    {
        public TileCoord Tile { get; }

        public TruckStop(TileCoord tile) => Tile = tile;
    }
}
