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
    public abstract partial class Craft
    {
        private const float SliceSeconds = 20 * CargoNetwork.TickSeconds;
        private const int UnitsPerSlice = 10;

        /// <summary>What commands call it by.</summary>
        public int Id { get; internal set; }
        /// <summary>The id of the company that owns it.</summary>
        public int Owner { get; internal set; }
        public CraftType Type { get; }
        /// <summary>The cargo it was fitted for, or null for passengers.</summary>
        public string CargoId { get; }
        public OrderList Orders { get; } = new OrderList();
        public CraftState State { get; internal set; } = CraftState.InDepot;
        public bool Started { get; internal set; }
        /// <summary>The depot or hangar it has been told to go to and stop in.</summary>
        public TileCoord? HeadingToDepot { get; internal set; }
        /// <summary>The depot or hangar it is in, or left last.</summary>
        public TileCoord Depot { get; internal set; }
        public int Load => (int)CargoPacket.Total(Hold);
        public int Price { get; }
        /// <summary>What it can be sold for. It falls as it ages.</summary>
        public double Value { get; internal set; }
        public int Capacity => CargoId == null ? Type.passengers : Type.cargo;

        /// <summary>The people or cargo aboard, by where they came from.</summary>
        internal readonly List<CargoPacket> Hold = new List<CargoPacket>();
        internal float Age;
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
            CargoPacket.Age(Hold, seconds);
        }

        /// <summary>
        /// One step at a station: unloads what is to come off here, then takes more on. Returns
        /// true when it is ready to leave, and adds what it earned to <paramref name="earned"/>.
        /// </summary>
        internal bool Serve(float seconds, HubStation station, CargoNetwork cargo, GameSettings settings, CallPlan plan, ref double earned)
        {
            UntilSlice -= seconds;
            if (UntilSlice > 0f) return false;
            UntilSlice += SliceSeconds;

            var order = Orders.Current;
            bool waitForFull = order != null && order.FullLoad;
            var choice = order?.Unload ?? UnloadChoice.IfAccepted;
            bool loads = order == null || order.Load != LoadChoice.None;
            int years = (int)(Age / (settings.daySeconds * 365f));
            bool transfersToo = plan.Routed && choice != UnloadChoice.Transfer;

            if (CargoId == null)
            {
                bool off = false;
                for (int i = 0; i < Hold.Count; i++)
                {
                    var packet = Hold[i];
                    var move = plan.Unloading(packet, station.Tile, choice, true);
                    if (move == PacketMove.Keep) continue;
                    if (move == PacketMove.Transfer) station.Receive(packet);
                    else earned += Fares.ForPassengers((int)packet.Units, packet.Origin.ManhattanDistance(station.Tile), packet.Seconds, settings);
                    Hold.RemoveAt(i--);
                    off = true;
                }
                if (off) return false;
                if (!loads) return true;
                int space = Math.Min(UnitsPerSlice, Capacity - Load);
                int boarded = station.Board(Hold, space, years,
                    (int)Math.Min(255f, Type.tilesPerSecond * settings.speedPerTilePerSecond), transfersToo, plan.Boards);
                if (Load >= Capacity) return true;
                return !waitForFull && (station.Waiting == 0 || (plan.Routed && boarded < space));
            }

            var type = cargo.Content.Cargo(CargoId);
            if (type == null) return true;
            bool accepted = cargo.Accepts(station.Cargo, CargoId);
            var slice = new List<CargoPacket>();
            float taken = CargoPacket.Move(Hold, slice, Math.Min(UnitsPerSlice, Load),
                p => plan.Unloading(p, station.Tile, choice, accepted) != PacketMove.Keep);
            foreach (var packet in slice)
            {
                if (plan.Unloading(packet, station.Tile, choice, accepted) == PacketMove.Transfer)
                {
                    station.Cargo.Receive(CargoId, packet);
                    continue;
                }
                int delivered = cargo.Deliver(station.Cargo, CargoId, (int)packet.Units);
                earned += CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile), delivered,
                    (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods);
            }
            if (taken > 0f) return false;
            // Without destinations, nothing is loaded on top of what could not be delivered.
            if (!loads || (!plan.Routed && Hold.Exists(p => !p.Origin.Equals(station.Tile)))) return true;

            int wanted = Math.Min(UnitsPerSlice, Capacity - Load);
            int got = station.Cargo.Load(CargoId, Hold, wanted, years, transfersToo, boards: plan.Boards);
            if (Load >= Capacity) return true;
            return !waitForFull && got < UnitsPerSlice;
        }

        /// <summary>A vehicle of either kind that is about to be sent somewhere else drops what it is doing.</summary>
        internal void Arrived()
        {
            UntilSlice = SliceSeconds;
        }
    }
}
