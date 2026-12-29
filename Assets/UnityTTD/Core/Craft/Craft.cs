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
        public string CargoId { get; internal set; }
        public OrderList Orders { get; } = new OrderList();
        public CraftState State { get; internal set; } = CraftState.InDepot;
        public bool Started { get; internal set; }
        /// <summary>The depot or hangar it has been told to go to and stop in.</summary>
        public TileCoord? HeadingToDepot { get; internal set; }
        /// <summary>The depot or hangar it is in, or left last.</summary>
        public TileCoord Depot { get; internal set; }
        public int Load => (int)CargoPacket.Total(Hold);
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
        /// <summary>A broken down ship lies still; an aircraft with a fault flies slowly to a hangar.</summary>
        public bool BrokenDown => Upkeep.BrokenDown;
        /// <summary>0 to 100. Falls with use; a visit to a depot or hangar restores it.</summary>
        public int ReliabilityPercent => Upkeep.ReliabilityPercent;
        internal readonly Upkeep Upkeep = new Upkeep();
        public string Name => Upkeep.Name;
        public int ServiceIntervalDays => Upkeep.Interval;
        public int AgeDays => DaysOwned;
        /// <summary>Set while it calls at a depot to be replaced, after which it carries on.</summary>
        internal bool Servicing;
        /// <summary>Deliveries made during a step, taken by the simulation straight after.</summary>
        internal readonly List<Delivery> Delivered = new List<Delivery>();

        /// <summary>The people or cargo aboard, by where they came from.</summary>
        internal readonly List<CargoPacket> Hold = new List<CargoPacket>();
        /// <summary>The mail a passenger aircraft carries besides its people.</summary>
        internal readonly List<CargoPacket> MailHold = new List<CargoPacket>();
        public int MailCapacity => CargoId == null ? Type.mail : 0;
        public int MailLoad => (int)CargoPacket.Total(MailHold);
        /// <summary>Set once it puts something off here to be moved on, so it does not take it straight back.</summary>
        private bool transferred;
        private bool mailTransferred;
        internal float Age;
        /// <summary>Everything it has been credited with for handing cargo on, for the sum shown on the map.</summary>
        public double HandedOnTotal { get; private set; }

        internal double HandedOn(double share)
        {
            HandedOnTotal += share;
            return share;
        }

        /// <summary>Feeder shares to add to its profit, less those paid out of it, taken straight after a step.</summary>
        internal double FeederCredit;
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
            CargoPacket.Age(MailHold, seconds);
        }

        /// <summary>
        /// One step at a station: unloads what is to come off here, then takes more on. Returns
        /// true when it is ready to leave, and adds what it earned to <paramref name="earned"/>.
        /// </summary>
        internal bool Serve(float seconds, HubStation station, CargoNetwork cargo, GameSettings settings, CallPlan plan, ref double earned, CallPlan mailPlan = null)
        {
            UntilSlice -= seconds;
            if (UntilSlice > 0f) return false;
            UntilSlice += SliceSeconds;

            var order = Orders.Current;
            bool waitForFull = order != null && order.FullLoad;
            var choice = order?.Unload ?? UnloadChoice.IfAccepted;
            bool loads = order == null || order.Load != LoadChoice.None;
            int years = (int)(Age / (settings.daySeconds * 365f));
            bool transfersToo = plan.Routed ? choice != UnloadChoice.Transfer : !transferred;

            if (CargoId == null)
            {
                // Mail moves alongside the people, who alone decide when it leaves.
                bool mailOff = MailCapacity > 0 && ServeMail(station, cargo, settings, mailPlan ?? CallPlan.Plain, choice, loads, years, ref earned);
                bool off = false;
                for (int i = 0; i < Hold.Count; i++)
                {
                    var packet = Hold[i];
                    var move = plan.Unloading(packet, station.Tile, choice, plan.Accepted);
                    if (move == PacketMove.Keep) continue;
                    if (move == PacketMove.Transfer)
                    {
                        FeederCredit += HandedOn(packet.Transfer(Fares.ForPassengers((int)packet.Units,
                            packet.Origin.ManhattanDistance(station.Tile), packet.Seconds, settings), settings));
                        station.Receive(packet);
                        transferred = true;
                    }
                    else
                    {
                        double fare = Fares.ForPassengers((int)packet.Units, packet.Origin.ManhattanDistance(station.Tile), packet.Seconds, settings);
                        Delivered.Add(new Delivery(Delivery.Passengers, packet.Origin, station.Tile, (int)packet.Units, fare));
                        earned += fare;
                        FeederCredit -= packet.FeederShare;
                    }
                    Hold.RemoveAt(i--);
                    off = true;
                }
                if (off || mailOff) return false;
                if (!loads) return true;
                int space = Math.Min(UnitsPerSlice, Capacity - Load);
                int boarded = station.Board(Hold, space, years,
                    (int)Math.Min(255f, Type.tilesPerSecond * settings.speedPerTilePerSecond), transfersToo, plan.Boards);
                if (this is Ship) station.CalledByShip();
                if (Load >= Capacity) return true;
                return !waitForFull && (station.Waiting == 0 || (plan.Routed && boarded < space));
            }

            var type = cargo.Content.Cargo(CargoId);
            if (type == null) return true;
            bool accepted = cargo.Accepts(station.Cargo, CargoId);
            var slice = new List<CargoPacket>();
            float taken = CargoPacket.Move(Hold, slice, Math.Min(UnitsPerSlice, Load),
                p => plan.Unloading(p, station.Cargo.Place, choice, accepted) != PacketMove.Keep);
            foreach (var packet in slice)
            {
                if (plan.Unloading(packet, station.Cargo.Place, choice, accepted) == PacketMove.Transfer)
                {
                    FeederCredit += HandedOn(packet.Transfer(CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile),
                        (int)packet.Units, (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods, settings.cargoAgeing), settings));
                    station.Cargo.Receive(CargoId, packet);
                    transferred = true;
                    continue;
                }
                int delivered = cargo.Deliver(station.Cargo, CargoId, (int)packet.Units);
                double paid = CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile), delivered,
                    (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods, settings.cargoAgeing);
                if (delivered > 0) Delivered.Add(new Delivery(CargoId, packet.Origin, station.Tile, delivered, paid));
                earned += paid;
                if (packet.Units >= 1f) FeederCredit -= packet.FeederShare * delivered / (int)packet.Units;
            }
            if (taken > 0f) return false;
            // Without destinations, nothing is loaded on top of what could not be delivered.
            if (!loads || (!plan.Routed && Hold.Exists(p => !p.Origin.Equals(CargoId == null ? station.Tile : station.Cargo.Place)))) return true;

            int wanted = Math.Min(UnitsPerSlice, Capacity - Load);
            int got = station.Cargo.Load(CargoId, Hold, wanted, years, transfersToo, boards: plan.Boards);
            if (this is Ship) station.Cargo.CalledByShip(CargoId);
            if (Load >= Capacity) return true;
            return !waitForFull && got < UnitsPerSlice;
        }

        /// <summary>Unloads or loads some mail. True while there is still mail coming off.</summary>
        private bool ServeMail(HubStation station, CargoNetwork cargo, GameSettings settings, CallPlan plan,
            UnloadChoice choice, bool loads, int years, ref double earned)
        {
            var type = cargo.Content.Cargo("mail");
            if (type == null) return false;
            bool accepted = cargo.Accepts(station.Cargo, type.id);
            var slice = new List<CargoPacket>();
            float taken = CargoPacket.Move(MailHold, slice, Math.Min(UnitsPerSlice, MailLoad),
                p => plan.Unloading(p, station.Cargo.Place, choice, accepted) != PacketMove.Keep);
            foreach (var packet in slice)
            {
                if (plan.Unloading(packet, station.Cargo.Place, choice, accepted) == PacketMove.Transfer)
                {
                    station.Cargo.Receive(type.id, packet);
                    mailTransferred = true;
                    continue;
                }
                int delivered = cargo.Deliver(station.Cargo, type.id, (int)packet.Units);
                double paid = CargoPayment.Income(type.basePayment, packet.Origin.ManhattanDistance(station.Tile), delivered,
                    (int)(packet.Seconds / settings.daySeconds), type.fastPeriods, type.slowPeriods, settings.cargoAgeing);
                if (delivered > 0) Delivered.Add(new Delivery(type.id, packet.Origin, station.Tile, delivered, paid));
                earned += paid;
            }
            if (taken > 0f) return true;
            if (!loads || MailLoad >= MailCapacity) return false;
            station.Cargo.Load(type.id, MailHold, Math.Min(UnitsPerSlice, MailCapacity - MailLoad), years,
                plan.Routed ? choice != UnloadChoice.Transfer : !mailTransferred, boards: plan.Boards);
            if (this is Ship) station.Cargo.CalledByShip(type.id);
            return false;
        }

        /// <summary>A vehicle of either kind that is about to be sent somewhere else drops what it is doing.</summary>
        internal void Arrived()
        {
            UntilSlice = SliceSeconds;
            transferred = mailTransferred = false;
        }
    }
}
