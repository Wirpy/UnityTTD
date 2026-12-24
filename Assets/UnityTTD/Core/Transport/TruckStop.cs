namespace UnityTTD.Core
{
    /// <summary>A place on a road where trucks load or unload.</summary>
    public class TruckStop
    {
        public TileCoord Tile { get; }
        /// <summary>The id of the company that built it.</summary>
        public int Owner { get; internal set; }
        /// <summary>What is waiting here, and the station's rating.</summary>
        public CargoStation Cargo { get; }

        public TruckStop(CargoStation cargo)
        {
            Cargo = cargo;
            Tile = cargo.Tile;
        }
    }
}
