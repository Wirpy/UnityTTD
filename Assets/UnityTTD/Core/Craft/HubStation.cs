using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>A station for ships or aircraft. It handles both passengers and cargo.</summary>
    public abstract class HubStation : Station
    {
        /// <summary>The cargo side: what is waiting and how the station is rated for it.</summary>
        public CargoStation Cargo { get; }
        /// <summary>The corner of the ground the station covers, and how far it goes from there.</summary>
        public TileCoord Corner { get; }
        public int Width { get; }
        public int Depth { get; }
        private readonly int catchment;

        protected HubStation(Town town, CargoStation cargo, TileCoord corner, int width, int depth, int catchment) : base(town, cargo.Tile)
        {
            Cargo = cargo;
            Corner = corner;
            Width = width;
            Depth = depth;
            this.catchment = catchment;
        }

        public IEnumerable<TileCoord> Tiles
        {
            get
            {
                for (int y = 0; y < Depth; y++)
                {
                    for (int x = 0; x < Width; x++) yield return Corner.Offset(x, y);
                }
            }
        }

        public bool Covers(TileCoord tile) =>
            tile.X >= Corner.X && tile.Y >= Corner.Y && tile.X < Corner.X + Width && tile.Y < Corner.Y + Depth;

        internal override void Catchment(GameSettings settings, out int lowX, out int lowY, out int highX, out int highY)
        {
            lowX = Corner.X - catchment;
            lowY = Corner.Y - catchment;
            highX = Corner.X + Width + catchment - 1;
            highY = Corner.Y + Depth + catchment - 1;
        }
    }

    /// <summary>A quay on land with a berth in the water beside it.</summary>
    public class Dock : HubStation
    {
        /// <summary>Where ships lie while they load.</summary>
        public TileCoord Berth { get; }

        internal Dock(Town town, CargoStation cargo, TileCoord berth, int catchment) : base(town, cargo, cargo.Tile, 1, 1, catchment)
        {
            Berth = berth;
        }
    }
}
