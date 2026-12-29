using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    /// <summary>
    /// Carries one kind of cargo between the truck stops in its orders. Cargo goes on and off a few
    /// units at a time.
    /// </summary>
    public partial class Truck : RoadVehicle
    {
        private const int UnitsPerSlice = 5;
        private const float SliceSeconds = 20 * CargoNetwork.TickSeconds;

        private readonly CargoNetwork cargo;
        private readonly List<CargoPacket> aboard = new List<CargoPacket>();
        private float untilSlice;
        private float ageSeconds;
        private bool unloading;
        /// <summary>Set when cargo was put off to wait on this call, so it is not taken straight back.</summary>
        private bool transferred;
        private float daySeconds = 2f;

        public string CargoId { get; private set; }
        public RoadVehicleType Type { get; internal set; } = RoadVehicleType.FirstTruck;
        public int Capacity => Type.capacity;
        public int Load => (int)CargoPacket.Total(aboard);

        public Truck(List<TileCoord> way, string cargoId, CargoNetwork cargo, double value) : base(way, value)
        {
            CargoId = cargoId;
            this.cargo = cargo;
        }

        protected override float TilesPerSecond(GameSettings settings) => Type.tilesPerSecond;
        protected override float LoadShare(GameSettings settings) => Math.Min(1f, Load / (float)Capacity);

        protected override void Age(float seconds)
        {
            ageSeconds += seconds;
            CargoPacket.Age(aboard, seconds);
        }

        protected override bool Busy(float seconds, Order order, GameSettings settings, ref double earned)
        {
            daySeconds = settings.daySeconds;
            var station = cargo.StationAt(order.Tile);
            if (station == null) return false;
            if (!unloading)
            {
                if (order.Refit.Length > 0) RefitAt(station, order.Refit);
                if (order.Load == LoadChoice.None || Load >= Capacity) return false;
                // Nothing to wait for where the cargo never comes from.
                if (!order.FullLoad && station.Waiting(CargoId) == 0 && !cargo.Supplies(station, CargoId)) return false;
            }

            untilSlice -= seconds;
            if (untilSlice > 0f) return true;
            untilSlice = SliceSeconds;

            if (unloading)
            {
                earned += Unload(station, order, settings);
                return unloading || (order.Load != LoadChoice.None && Load < Capacity);
            }

            int wanted = Math.Min(UnitsPerSlice, Capacity - Load);
            var plan = PlanCall?.Invoke(order) ?? CallPlan.Plain;
            bool transfersToo = plan.Routed ? order.Unload != UnloadChoice.Transfer : !transferred;
            int got = station.Load(CargoId, aboard, wanted, ageSeconds / (365f * daySeconds), transfersToo,
                (int)Math.Min(255f, Type.tilesPerSecond * settings.speedPerTilePerSecond), plan.Boards);

            if (Load >= Capacity) return false;
            if (order.FullLoad) return true;
            return got == wanted; // More is waiting.
        }

        /// <summary>Changes what an empty truck carries, at a stop whose order says so.</summary>
        private void RefitAt(CargoStation station, string wanted)
        {
            if (Load > 0) return;
            if (wanted == Order.AnyCargo)
            {
                // Keep what it has while there is some of that to take.
                if (station.Waiting(CargoId) > 0) return;
                wanted = cargo.MostWaiting(station) ?? CargoId;
            }
            if (wanted == CargoId || cargo.Content.Cargo(wanted) == null) return;
            CargoId = wanted;
        }

        private double Unload(CargoStation station, Order order, GameSettings settings)
        {
            var plan = PlanCall?.Invoke(order) ?? CallPlan.Plain;
            bool accepted = cargo.Accepts(station, CargoId);
            var slice = new List<CargoPacket>();
            float taken = CargoPacket.Move(aboard, slice, Math.Min(UnitsPerSlice, Load),
                p => plan.Unloading(p, station.Place, order.Unload, accepted) != PacketMove.Keep);
            unloading = taken > 0f && Load > 0;
            if (taken <= 0f) return 0;

            var type = cargo.Content.Cargo(CargoId);
            double income = 0;
            foreach (var packet in slice)
            {
                if (plan.Unloading(packet, station.Place, order.Unload, accepted) == PacketMove.Transfer)
                {
                    FeederCredit += HandedOn(packet.Transfer(CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile),
                        (int)packet.Units, (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods, settings.cargoAgeing), settings));
                    station.Receive(CargoId, packet);
                    transferred = true;
                    continue;
                }
                int delivered = cargo.Deliver(station, CargoId, (int)packet.Units);
                double paid = CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile), delivered,
                    (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods, settings.cargoAgeing);
                Delivered.Add(new Delivery(CargoId, packet.Origin, station.Tile, delivered, paid));
                income += paid;
                if (packet.Units >= 1f) FeederCredit -= packet.FeederShare * delivered / (int)packet.Units;
            }
            return income;
        }

        protected override void RefitInDepot(Order order)
        {
            if (order.Refit == CargoId || cargo.Content.Cargo(order.Refit) == null) return;
            aboard.Clear();
            CargoId = order.Refit;
        }

        protected override double Arrive(Order order, GameSettings settings)
        {
            unloading = order.Unload != UnloadChoice.None && Load > 0;
            transferred = false;
            return 0;
        }
    }
}
