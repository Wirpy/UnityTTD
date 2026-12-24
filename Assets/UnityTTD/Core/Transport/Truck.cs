using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Loads at one truck stop, delivers at the other and comes back. Cargo goes on and off a
    /// few units at a time. With full load set, it waits at the first stop until it is full.
    /// </summary>
    public partial class Truck : RoadVehicle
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
        public string CargoId { get; private set; }
        public bool FullLoad { get; }
        public int Load { get; private set; }

        public Truck(List<TileCoord> route, TruckStop from, TruckStop to, string cargoId, bool fullLoad, CargoNetwork cargo, double value) : base(route, value)
        {
            From = from;
            To = to;
            CargoId = cargoId;
            FullLoad = fullLoad;
            this.cargo = cargo;
        }

        protected override float TilesPerSecond(GameSettings settings) => settings.truckTilesPerSecond;

        protected override void Age(float seconds)
        {
            ageSeconds += seconds;
            if (Load > 0) cargoSeconds += seconds;
        }

        protected override bool HeldAtStop(float seconds, bool atFirstEnd, GameSettings settings, ref double earned)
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

        private double Unload(GameSettings settings)
        {
            int slice = Math.Min(UnitsPerSlice, Load);
            int delivered = cargo.Deliver(To.Tile, To.Cargo.Reach, CargoId, slice);
            Load -= delivered;
            unloading = Load > 0 && delivered > 0;

            var type = cargo.Content.Cargo(CargoId);
            Delivered = new Delivery(CargoId, From.Tile, To.Tile, delivered);
            return CargoPayment.Income(type.basePayment, From.Tile.ManhattanDistance(To.Tile), delivered,
                (int)(cargoSeconds / settings.daySeconds), type.fastPeriods, type.slowPeriods);
        }

        protected override double Arrive(bool atFarEnd, GameSettings settings)
        {
            unloading = atFarEnd && Load > 0;
            return 0;
        }
    }
}
