using System;

namespace UnityTTD.Core
{
    public class BusStop
    {
        private float waiting;

        /// <summary>The nearest town, which the stop is named after.</summary>
        public Town Town { get; }
        /// <summary>New passengers per second. Depends on the houses nearby.</summary>
        public float Demand { get; internal set; }
        public TileCoord Tile { get; }
        public int Waiting => (int)waiting;

        public BusStop(Town town, TileCoord tile)
        {
            Town = town;
            Tile = tile;
        }

        internal void Generate(float passengers, int maximum) => waiting = Math.Min(maximum, waiting + passengers);

        internal int Board(int space)
        {
            int boarding = Math.Min(space, Waiting);
            waiting -= boarding;
            return boarding;
        }
    }
}
