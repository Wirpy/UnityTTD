using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public enum CraftState
    {
        /// <summary>Stopped in its ship depot or hangar, where it can be sold.</summary>
        InDepot,
        Moving,
        /// <summary>At a dock or gate, unloading and loading.</summary>
        AtStation,
        /// <summary>There is no way to where it is meant to go.</summary>
        Lost,
    }

    /// <summary>
    /// What ships and aircraft share: a list of orders, a hold with people or one kind of cargo,
    /// and loading, unloading and being paid at stations.
    /// </summary>
    public abstract partial class Craft : IVehicle, IHasOrders
    {
        private const float SliceSeconds = 20 * CargoNetwork.TickSeconds;
        private const int UnitsPerSlice = 10;

        /// <summary>What commands call it by.</summary>
        public int Id { get; internal set; }
        /// <summary>The id of the company that owns it.</summary>
        public int Owner { get; internal set; }
        public CraftType Type { get; internal set; }
        /// <summary>The cargo it was fitted for, or null for passengers.</summary>
        public string CargoId { get; }
        public OrderList Orders { get; } = new OrderList();
        public CraftState State { get; internal set; } = CraftState.InDepot;
        public bool Started { get; internal set; }
        /// <summary>The depot or hangar it has been told to go to and stop in.</summary>
        public TileCoord? HeadingToDepot { get; internal set; }
        /// <summary>The depot or hangar it is in, or left last.</summary>
        public TileCoord Depot { get; internal set; }
        public int Load { get; internal set; }
        public int Price { get; internal set; }
        /// <summary>What it can be sold for. It falls as it ages.</summary>
        public double Value { get; internal set; }
        public int Capacity => CargoId == null ? Type.passengers : Type.cargo;

        public abstract VehicleKind Kind { get; }
        /// <summary>Counts from 1 for each company and kind.</summary>
        public int Number { get; internal set; }
        /// <summary>The group it is in, or 0 for none.</summary>
        public int GroupId { get; internal set; }
        public double ProfitThisYear { get; internal set; }
        public double ProfitLastYear { get; internal set; }
        public int AgeDays => DaysOwned;
        /// <summary>Set while it calls at a depot to be replaced, after which it carries on.</summary>
        internal bool Servicing;
        /// <summary>Deliveries made during a step, taken by the simulation straight after.</summary>
        internal readonly List<Delivery> Delivered = new List<Delivery>();

        internal TileCoord LoadedAt;
        internal float Age;
        internal float Aboard;
        internal float UntilSlice;
        internal int DaysOwned;

        protected Craft(CraftType type, string cargoId, TileCoord depot, int price)
        {
            Type = type;
            CargoId = cargoId;
            Depot = depot;
            Price = price;
            Value = price;
        }

        internal void AgeOneDay()
        {
            if (++DaysOwned % 8 == 0) Value -= Value / 256;
        }

        internal void Grow(float seconds)
        {
            Age += seconds;
            if (Load > 0) Aboard += seconds;
        }

        /// <summary>
        /// One step at a station: unloads anything that came from elsewhere, then takes more on.
        /// Returns true when it is ready to leave, and adds what it earned to <paramref name="earned"/>.
        /// </summary>
        internal bool Serve(float seconds, HubStation station, CargoNetwork cargo, GameSettings settings, ref double earned)
        {
            UntilSlice -= seconds;
            if (UntilSlice > 0f) return false;
            UntilSlice += SliceSeconds;

            bool elsewhere = Load > 0 && !LoadedAt.Equals(station.Tile);
            int distance = LoadedAt.ManhattanDistance(station.Tile);
            var order = Orders.Current;
            bool waitForFull = order != null && order.FullLoad;
            bool unloads = order == null || order.Unload != UnloadChoice.None;
            bool loads = order == null || order.Load != LoadChoice.None;
            int before = Load;

            if (CargoId == null)
            {
                if (elsewhere && unloads)
                {
                    double fare = Fares.ForPassengers(Load, distance, Aboard, settings);
                    Delivered.Add(new Delivery(Delivery.Passengers, LoadedAt, station.Tile, Load, fare));
                    earned += fare;
                    Load = 0;
                    return false;
                }
                // Nobody boards on top of people who are staying aboard from elsewhere.
                if (!loads || (Load > 0 && !LoadedAt.Equals(station.Tile))) return true;
                int years = (int)(Age / (settings.daySeconds * 365f));
                int boarded = station.Board(Math.Min(UnitsPerSlice, Capacity - Load), years,
                    (int)Math.Min(255f, Type.tilesPerSecond * settings.speedPerTilePerSecond));
                Take(station, boarded);
                if (Load >= Capacity) return true;
                return !waitForFull && station.Waiting == 0;
            }

            var type = cargo.Content.Cargo(CargoId);
            if (type == null) return true;
            if (elsewhere && unloads && cargo.Accepts(station.Tile, station.Cargo.Reach, CargoId))
            {
                int delivered = cargo.Deliver(station.Tile, station.Cargo.Reach, CargoId, Math.Min(UnitsPerSlice, Load));
                Load -= delivered;
                double paid = CargoPayment.Income(type.basePayment, distance, delivered,
                    (int)(Aboard / settings.daySeconds), type.fastPeriods, type.slowPeriods);
                if (delivered > 0) Delivered.Add(new Delivery(CargoId, LoadedAt, station.Tile, delivered, paid));
                earned += paid;
                if (delivered > 0) return false;
            }
            // Whatever could not be delivered stays aboard, and nothing is loaded on top of it.
            if (!loads || (Load > 0 && !LoadedAt.Equals(station.Tile))) return true;

            int got = station.Cargo.Load(CargoId, Math.Min(UnitsPerSlice, Capacity - Load),
                Age / (365f * settings.daySeconds), out var waited);
            if (got > 0) Aboard = (Aboard * before + waited * got) / (before + got);
            Take(station, got);
            if (Load >= Capacity) return true;
            return !waitForFull && got < UnitsPerSlice;
        }

        private void Take(HubStation station, int amount)
        {
            if (amount <= 0) return;
            if (Load == 0)
            {
                LoadedAt = station.Tile;
                if (CargoId == null) Aboard = 0f;
            }
            Load += amount;
        }

        /// <summary>A vehicle of either kind that is about to be sent somewhere else drops what it is doing.</summary>
        internal void Arrived()
        {
            UntilSlice = SliceSeconds;
        }
    }
}
