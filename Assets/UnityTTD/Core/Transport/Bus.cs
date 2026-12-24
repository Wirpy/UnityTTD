using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>Carries passengers back and forth between two bus stops.</summary>
    public partial class Bus : RoadVehicle
    {
        private readonly BusStop first;
        private readonly BusStop last;
        private bool atStop = true;
        private bool atFar;
        private float untilLoad;
        private float age;
        private float aboard;

        public BusStop From => first;
        public BusStop To => last;
        public int Passengers { get; private set; }

        public Bus(List<TileCoord> route, BusStop first, BusStop last, double value = 0) : base(route, value)
        {
            this.first = first;
            this.last = last;
        }


        protected override float TilesPerSecond(GameSettings settings) => settings.busTilesPerSecond;

        protected override void Age(float seconds)
        {
            age += seconds;
            aboard += seconds;
        }

        /// <summary>Takes people on a few at a time, and leaves when full or nobody is left.</summary>
        protected override bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref double earned)
        {
            if (!atStop) return false;

            untilLoad -= seconds;
            if (untilLoad > 0f) return true;
            untilLoad += settings.busLoadStepSeconds;

            var stop = atFar ? last : first;
            int years = (int)(age / (settings.daySeconds * 365f));
            int boarded = stop.Board(Math.Min(settings.busLoadAmount, settings.busCapacity - Passengers), years,
                (int)Math.Min(255f, settings.busTilesPerSecond * settings.speedPerTilePerSecond));
            if (Passengers == 0) aboard = 0f;
            Passengers += boarded;

            if (Passengers >= settings.busCapacity || stop.Waiting == 0) atStop = false;
            return true;
        }

        protected override double Arrive(bool atFarEnd, GameSettings settings)
        {
            double fare = Fares.ForPassengers(Passengers, first.Tile.ManhattanDistance(last.Tile), aboard, settings);
            // The bus has come from the other end.
            Delivered = new Delivery(Delivery.Passengers, (atFarEnd ? first : last).Tile, (atFarEnd ? last : first).Tile, Passengers);
            Passengers = 0;
            atFar = atFarEnd;
            atStop = true;
            untilLoad = settings.busLoadStepSeconds;
            return fare;
        }
    }
}
