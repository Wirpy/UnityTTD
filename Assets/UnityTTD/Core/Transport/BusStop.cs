using System;

namespace UnityTTD.Core
{
    public class BusStop
    {
        private float waiting;

        public Town Town { get; }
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
