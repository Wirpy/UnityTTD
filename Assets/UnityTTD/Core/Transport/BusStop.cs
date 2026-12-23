using System;

namespace UnityTTD.Core
{
    public class BusStop
    {
        private float waiting;
        private float sincePickup;
        private float sinceRating;
        private int vehicleAgeYears;

        /// <summary>The nearest town, which the stop is named after.</summary>
        public Town Town { get; }
        public TileCoord Tile { get; }
        public int Waiting => (int)waiting;
        /// <summary>0 to 255. A better rated stop gets more passengers.</summary>
        public int Rating { get; private set; } = StationRating.Initial;
        /// <summary>Nobody queues at a stop until a bus has called there.</summary>
        public bool Served { get; private set; }

        public BusStop(Town town, TileCoord tile)
        {
            Town = town;
            Tile = tile;
        }

        internal void Generate(float passengers, int maximum) => waiting = Math.Min(maximum, waiting + passengers);

        internal void Tick(float seconds, GameSettings settings)
        {
            if (!Served) return;
            sincePickup += seconds;
            sinceRating += seconds;
            if (sinceRating < settings.periodSeconds) return;
            sinceRating -= settings.periodSeconds;
            Rating = StationRating.Next(Rating, (int)(sincePickup / settings.periodSeconds), Waiting, vehicleAgeYears);
        }

        /// <summary>A bus is here and takes on up to this many people.</summary>
        internal int Board(int space, int busAgeYears)
        {
            Served = true;
            sincePickup = 0f;
            vehicleAgeYears = busAgeYears;
            int boarding = Math.Min(space, Waiting);
            waiting -= boarding;
            return boarding;
        }
    }
}
