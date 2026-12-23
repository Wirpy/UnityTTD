using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Loads at one truck stop, delivers at the other and comes back. Cargo goes on and off a
    /// few units at a time. With full load set, it waits at the first stop until it is full.
    /// </summary>
    public class Truck : RoadVehicle
    {
        private const int UnitsPerSlice = 5;
        private const float SliceSeconds = 20 * CargoNetwork.TickSeconds;

        private readonly CargoNetwork cargo;
        private float untilSlice;
        private float cargoSeconds;
        private float ageSeconds;
        private bool unloading;
        private float daySeconds = 2f;

        public TruckStop From { get; }
        public TruckStop To { get; }
        public string CargoId { get; }
        public bool FullLoad { get; }
        public int Load { get; private set; }

        public Truck(List<TileCoord> route, TruckStop from, TruckStop to, string cargoId, bool fullLoad, CargoNetwork cargo) : base(route)
        {
            From = from;
            To = to;
            CargoId = cargoId;
            FullLoad = fullLoad;
            this.cargo = cargo;
        }

        /// <summary>What it sells for: a little less for every day since it was bought.</summary>
        public double Value(double price) => Math.Floor(price * Math.Pow(255.0 / 256.0, (int)(ageSeconds / daySeconds)));

        protected override float TilesPerSecond(GameSettings settings) => settings.truckTilesPerSecond;
        protected override float LoadSeconds(GameSettings settings) => 0f;

        internal override void Age(float seconds)
        {
            ageSeconds += seconds;
            if (Load > 0) cargoSeconds += seconds;
        }

        protected override bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref float earned)
        {
            daySeconds = settings.daySeconds;
            if (!atFirstEnd && !unloading) return false;

            untilSlice -= seconds;
            if (untilSlice > 0f) return true;
            untilSlice = SliceSeconds;

            if (unloading)
            {
                earned = Unload(settings);
                return unloading;
            }

            int wanted = Math.Min(UnitsPerSlice, settings.truckCapacity - Load);
            int got = From.Cargo.Load(CargoId, wanted, ageSeconds / (365f * daySeconds), out var age);
            if (got > 0)
            {
                cargoSeconds = (cargoSeconds * Load + age * got) / (Load + got);
                Load += got;
            }

            if (Load >= settings.truckCapacity) return false;
            if (FullLoad) return true;
            return got == wanted; // More is waiting.
        }

        private float Unload(GameSettings settings)
        {
            int slice = Math.Min(UnitsPerSlice, Load);
            int delivered = cargo.Deliver(To.Tile, To.Cargo.Reach, CargoId, slice);
            Load -= delivered;
            unloading = Load > 0 && delivered > 0;

            var type = cargo.Content.Cargo(CargoId);
            return (float)CargoPayment.Income(type.basePayment, From.Tile.ManhattanDistance(To.Tile), delivered,
                (int)(cargoSeconds / settings.daySeconds), type.fastPeriods, type.slowPeriods);
        }

        protected override float Arrive(bool atFarEnd, GameSettings settings)
        {
            unloading = atFarEnd && Load > 0;
            return 0f;
        }
    }
}
