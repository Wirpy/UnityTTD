using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A ship. It sails from tile to tile over water, and ships pass through each other.</summary>
    public class Ship : Craft
    {
        public override VehicleKind Kind => VehicleKind.Ship;

        /// <summary>The tiles it is sailing along; with one tile, it is lying there.</summary>
        internal readonly List<TileCoord> Path = new List<TileCoord>();
        /// <summary>How far along the path it is, in tiles of the path.</summary>
        internal float Position;
        internal float Retry;

        internal Ship(CraftType type, string cargoId, TileCoord depot, int price) : base(type, cargoId, depot, price)
        {
            Path.Add(depot);
        }

        /// <summary>Where it is: between two tiles, this far (0 to 1) from the first of them.</summary>
        public void GetSegment(out TileCoord from, out TileCoord to, out float fraction)
        {
            int index = System.Math.Min((int)Position, System.Math.Max(0, Path.Count - 2));
            from = Path[index];
            to = Path[System.Math.Min(index + 1, Path.Count - 1)];
            fraction = Position - index;
        }

        public TileCoord Tile => Path[System.Math.Min((int)(Position + 0.5f), Path.Count - 1)];

        internal bool Uses(TileCoord tile)
        {
            GetSegment(out var from, out var to, out _);
            return from.Equals(tile) || to.Equals(tile);
        }
    }
}
