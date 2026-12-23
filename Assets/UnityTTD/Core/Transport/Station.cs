using System;

namespace UnityTTD.Core
{
    /// <summary>Somewhere passengers wait: a bus stop or a train station.</summary>
    public abstract class Station
    {
        private float waiting;

        /// <summary>The nearest town, which the station is named after.</summary>
        public Town Town { get; }
        public TileCoord Tile { get; }
        /// <summary>New passengers per second. Depends on the houses nearby.</summary>
        public float Demand { get; internal set; }
        public int Waiting => (int)waiting;

        protected Station(Town town, TileCoord tile)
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
