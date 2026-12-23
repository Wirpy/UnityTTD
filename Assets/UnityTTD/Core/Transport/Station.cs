using System;

namespace UnityTTD.Core
{
    /// <summary>Somewhere passengers wait: a bus stop or a train station.</summary>
    public abstract class Station
    {
        private float waiting;
        private float sincePickup;
        private float sinceRating;
        private int vehicleAgeYears;
        private int vehicleSpeed;

        /// <summary>The nearest town, which the station is named after.</summary>
        public Town Town { get; }
        public TileCoord Tile { get; }
        public int Waiting => (int)waiting;
        /// <summary>0 to 255. A better rated station gets more passengers.</summary>
        public int Rating { get; private set; } = StationRating.Initial;
        /// <summary>Nobody queues at a station until a vehicle has called there.</summary>
        public bool Served { get; private set; }

        protected Station(Town town, TileCoord tile)
        {
            Town = town;
            Tile = tile;
        }

        /// <summary>Whether a house on this tile is close enough to use the station.</summary>
        internal abstract bool Reaches(TileCoord house, GameSettings settings);

        internal void Generate(float passengers, int maximum) => waiting = Math.Min(maximum, waiting + passengers);

        internal void Tick(float seconds, GameSettings settings)
        {
            if (!Served) return;
            sincePickup += seconds;
            sinceRating += seconds;
            if (sinceRating < settings.periodSeconds) return;
            sinceRating -= settings.periodSeconds;
            Rating = StationRating.Next(Rating, (int)(sincePickup / settings.periodSeconds), Waiting, vehicleAgeYears, vehicleSpeed);
            waiting = Math.Max(0f, waiting - StationRating.GivingUp(Rating, Waiting));
        }

        /// <summary>A vehicle is here and takes on up to this many people.</summary>
        internal int Board(int space, int vehicleAge, int speed = 0)
        {
            Served = true;
            sincePickup = 0f;
            vehicleAgeYears = vehicleAge;
            vehicleSpeed = speed;
            int boarding = Math.Min(space, Waiting);
            waiting -= boarding;
            return boarding;
        }
    }
}
